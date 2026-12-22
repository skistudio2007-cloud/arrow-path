using System;
using System.Collections.Generic;
using ArrowGo.Core;
using ArrowGo.Levels;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArrowGo.Gameplay
{
    public enum BoardGestureState
    {
        Idle = 0,
        PossibleTap = 1,
        Dragging = 2,
        Pinching = 3,
        Settling = 4
    }

    public struct BoardFitResult
    {
        public float orthoSize;
        public Vector2 cameraCenter;
        public Rect playablePx;
        public Bounds contentBounds;
    }

    /// <summary>
    /// Controls the orthographic puzzle board camera with EXACT safe-area + arrow-mesh-bounds fitting,
    /// a 5-state DPI-aware gesture machine (Idle / PossibleTap / Dragging / Pinching / Settling),
    /// clean 2->1 pinch-release re-anchoring (zero jump or accidental tap), elastic overscroll damping
    /// (45px @ 0.35x matching Board.tsx) with smooth spring settle-back, camera recovery clamping,
    /// real Solver-backed hold-for-trajectory guide, tap hit-testing, and bounded arrow visual pooling.
    /// </summary>
    public sealed class BoardController : MonoBehaviour
    {
        private Camera _cam;
        private Transform _boardRoot;
        private GridDotsMesh _gridDots;
        private TrajectoryRenderer _trajectory;
        private PuzzleSolver _solver;
        private Func<bool[]> _removedMaskProvider;

        private Material _arrowMat;
        private Material _dashMat;
        private Material _dotMat;

        private BoundedPool<ArrowVisual> _arrowPool;
        private readonly List<ArrowVisual> _activeArrows = new List<ArrowVisual>(160);
        private readonly SnakeGeometryScratch _scratch = new SnakeGeometryScratch();

        private LevelData _level;
        private bool _isDarkMode;
        private ArrowThemeMode _arrowTheme;
        private string _boardThemeOverride;
        private bool _showTrajectoryGuide = true;
        private int _blockedTargetIdx = -1;
        private float _blockedTargetClearAt;

        // Camera framing & gesture state
        private float _baseOrthoSize = 260f;
        private Vector2 _restCameraPos = Vector2.zero;
        private float _zoom = 1f;
        private Vector2 _panOffset = Vector2.zero;
        private bool _inputLocked = true;
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private Rect _lastSafeArea = Rect.zero;
        private Bounds _contentBounds;

        // Explicit 5-state gesture machine matching Board.tsx semantics
        private BoardGestureState _gestureState = BoardGestureState.Idle;
        private int _activeFingerId = -1;
        private Vector2 _pointerDownScreen;
        private Vector2 _lastPointerScreen;
        private Vector2 _dragStartPan;
        private Vector2 _rawPanUnclamped;
        private float _pointerDownTime;
        private float _suppressTapUntil;
        private int _heldArrowIndex = -1;
        private bool _holdTrajectoryShown;
        private float _prevPinchDist;
        private Vector2 _prevPinchMid;

        // Public read-only inspection & test state
        public BoardGestureState GestureState => _gestureState;
        public float CurrentZoom => _zoom;
        public Vector2 CurrentPanOffset => _panOffset;
        public Vector2 CurrentCameraPosition => _cam != null ? (Vector2)_cam.transform.position : Vector2.zero;

        public event Action<int> OnArrowTapped;
        public event Action OnBoardEmptyTickComplete;

        public IReadOnlyList<ArrowVisual> ActiveArrows => _activeArrows;
        public Bounds CurrentContentBounds => _contentBounds;
        public float BaseOrthoSize => _baseOrthoSize;
        public bool HasFlyingArrows
        {
            get
            {
                for (int i = 0; i < _activeArrows.Count; i++)
                {
                    if (_activeArrows[i].State == ArrowVisualState.FlyingEscaping)
                        return true;
                }
                return false;
            }
        }

        public void Initialize(Camera boardCamera, PuzzleSolver solver = null, Func<bool[]> removedMaskProvider = null)
        {
            _cam = boardCamera;
            _solver = solver ?? new PuzzleSolver();
            _removedMaskProvider = removedMaskProvider;

            Shader vecShader = Shader.Find("ArrowGo/VectorUnlit");
            Shader dotShader = Shader.Find("ArrowGo/GridDotUnlit");

            _arrowMat = new Material(vecShader);
            _arrowMat.SetFloat("_DashScale", 0f);

            _dashMat = new Material(vecShader);
            _dashMat.SetFloat("_DashScale", 0.085f);
            _dashMat.SetFloat("_DashDuty", 0.52f);

            _dotMat = new Material(dotShader);

            var rootGo = new GameObject("BoardRoot");
            rootGo.transform.SetParent(transform, false);
            _boardRoot = rootGo.transform;

            var dotsGo = new GameObject("GridDots");
            dotsGo.transform.SetParent(_boardRoot, false);
            _gridDots = dotsGo.AddComponent<GridDotsMesh>();
            _gridDots.EnsureInitialized(_dotMat);

            var trajGo = new GameObject("TrajectoryGuide");
            trajGo.transform.SetParent(_boardRoot, false);
            _trajectory = trajGo.AddComponent<TrajectoryRenderer>();
            _trajectory.EnsureInitialized(_dashMat);

            _arrowPool = new BoundedPool<ArrowVisual>(
                maxCapacity: 160,
                factory: CreatePooledArrow,
                onRelease: a => a.ResetToPool(),
                onDestroy: a => { if (a != null) Destroy(a.gameObject); },
                prewarmCount: 48);
        }

        public void SetSolverBridge(PuzzleSolver solver, Func<bool[]> removedMaskProvider)
        {
            _solver = solver;
            _removedMaskProvider = removedMaskProvider;
        }

        private ArrowVisual CreatePooledArrow()
        {
            var go = new GameObject("PooledArrow");
            go.transform.SetParent(_boardRoot, false);
            var av = go.AddComponent<ArrowVisual>();
            av.EnsureInitialized(_arrowMat);
            go.SetActive(false);
            return av;
        }

        public void SetBoardVisible(bool visible)
        {
            if (_boardRoot != null)
                _boardRoot.gameObject.SetActive(visible);
            _inputLocked = !visible;
            if (!visible)
                _trajectory?.Hide();
        }

        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
            if (locked) _trajectory?.Hide();
        }

        public void LoadLevel(
            LevelData level,
            bool[] alreadyRemoved,
            bool darkMode,
            ArrowThemeMode arrowTheme,
            string boardThemeOverride,
            bool showTrajectoryGuide,
            bool playArrangeWave = true)
        {
            ReturnAllArrowsToPool();

            _level = level;
            _isDarkMode = darkMode;
            _arrowTheme = arrowTheme;
            _boardThemeOverride = boardThemeOverride;
            _showTrajectoryGuide = showTrajectoryGuide;
            _blockedTargetIdx = -1;

            _zoom = 1f;
            _panOffset = Vector2.zero;
            _rawPanUnclamped = Vector2.zero;
            _gestureState = BoardGestureState.Idle;
            _activeFingerId = -1;
            _suppressTapUntil = 0f;
            _trajectory?.Hide();
            _inputLocked = false;

            if (level == null || level.arrows == null) return;

            int totalArrows = level.arrows.Length;
            for (int i = 0; i < totalArrows; i++)
            {
                var av = _arrowPool.Rent();
                av.Bind(
                    level.arrows[i],
                    i,
                    totalArrows,
                    level.rows,
                    level.cols,
                    GameConstants.BaseCellSize,
                    GetArrowBaseColor(i),
                    _arrowTheme,
                    _isDarkMode,
                    _scratch,
                    playArrangeWave: playArrangeWave);

                if (alreadyRemoved != null && i < alreadyRemoved.Length && alreadyRemoved[i])
                {
                    av.ResetToPool();
                }
                _activeArrows.Add(av);
            }

            UpdateBoardColorsAndCameraFrame();
        }

        public void UpdateAppearance(bool darkMode, ArrowThemeMode arrowTheme, string boardThemeOverride, bool showTrajectory)
        {
            _isDarkMode = darkMode;
            _arrowTheme = arrowTheme;
            _boardThemeOverride = boardThemeOverride;
            _showTrajectoryGuide = showTrajectory;
            UpdateBoardColorsAndCameraFrame();

            for (int i = 0; i < _activeArrows.Count; i++)
            {
                var av = _activeArrows[i];
                if (av != null && av.State != ArrowVisualState.Removed)
                {
                    av.UpdateThemeColors(GetArrowBaseColor(i), _arrowTheme, _isDarkMode, _scratch);
                }
            }
        }

        public Color GetCurrentBackgroundColor()
        {
            if (_level == null)
                return _isDarkMode ? GameConstants.Hex("#090D16") : GameConstants.Hex("#EDF1FA");

            string themeName = string.IsNullOrEmpty(_boardThemeOverride) ? _level.theme : _boardThemeOverride;
            var pal = GameConstants.GetBoardTheme(themeName);
            return _isDarkMode ? pal.bgDark : pal.bgLight;
        }

        /// <summary>
        /// Pure deterministic math helper computing clip-free orthographic camera framing
        /// for any screen resolution, Android safe-area insets, and arrow world bounds.
        /// Verified across 720x1594, 720x1600, 1080x2400, 1080x1920, 1080x2340 in EditMode tests.
        /// </summary>
        public static BoardFitResult ComputeSafeBoardFit(
            float screenWidth,
            float screenHeight,
            Rect safeAreaPx,
            Bounds contentBounds,
            float headerDp = 74f,
            float footerDp = 66f,
            float sidePadDp = 16f,
            float breathingFactor = 0f)
        {
            float w = Mathf.Max(100f, screenWidth);
            float h = Mathf.Max(100f, screenHeight);
            Rect sa = (safeAreaPx.width > 10f && safeAreaPx.height > 10f)
                ? safeAreaPx
                : new Rect(0f, 0f, w, h);

            // Match CanvasScaler (referenceResolution=390x844, match=0.5)
            float uiScale = Mathf.Pow(w / 390f, 0.5f) * Mathf.Pow(h / 844f, 0.5f);
            float sidePx = sidePadDp * uiScale;
            float topPx = headerDp * uiScale;
            float botPx = footerDp * uiScale;

            float playLeft = sa.xMin + sidePx;
            float playRight = sa.xMax - sidePx;
            float playBottom = sa.yMin + botPx;
            float playTop = sa.yMax - topPx;
            float playW = Mathf.Max(60f, playRight - playLeft);
            float playH = Mathf.Max(60f, playTop - playBottom);
            Rect playRect = new Rect(playLeft, playBottom, playW, playH);

            float contentW = Mathf.Max(40f, contentBounds.size.x);
            float contentH = Mathf.Max(40f, contentBounds.size.y);

            // Small boards (e.g. Level 1 8x8 -> ~318u) match original Board.tsx breathing room (~73% phone width)
            // instead of enlarging excessively; dense boards (24x24 / 26x26) fit tightly with crisp margins.
            float autoBreath = breathingFactor > 0.1f
                ? breathingFactor
                : (contentW <= 440f ? 1.12f : 1.05f);

            float orthoForW = (contentW * 0.5f) * (h / playW);
            float orthoForH = (contentH * 0.5f) * (h / playH);
            float orthoSize = Mathf.Max(orthoForW, orthoForH) * autoBreath;
            // Enforce minimum ortho floor so tiny grids never appear gigantic on tall phones
            float minRefOrtho = Mathf.Max(185f, (360f * 0.5f) * (h / Mathf.Min(playW, 448f * uiScale)));
            orthoSize = Mathf.Max(orthoSize, minRefOrtho * 0.88f);

            // Align content center with playable rect center (accounting for notches/header/footer asymmetry!)
            Vector2 playCenterPx = playRect.center;
            float shiftX = (playCenterPx.x - w * 0.5f) / h * (2f * orthoSize);
            float shiftY = (playCenterPx.y - h * 0.5f) / h * (2f * orthoSize);
            Vector2 camCenter = new Vector2(contentBounds.center.x - shiftX, contentBounds.center.y - shiftY);

            return new BoardFitResult
            {
                orthoSize = orthoSize,
                cameraCenter = camCenter,
                playablePx = playRect,
                contentBounds = contentBounds
            };
        }

        private Bounds ComputeFullBoardBounds()
        {
            float cell = GameConstants.BaseCellSize;
            float gridW = _level.cols * cell;
            float gridH = _level.rows * cell;
            float extra = SnakeGeometry2D.GetStrokeWidth(cell) * 0.5f + SnakeGeometry2D.GetArrowHeadSize(cell) * 0.62f + 4f;
            Bounds b = new Bounds(Vector3.zero, new Vector3(gridW + extra * 2f, gridH + extra * 2f, 1f));

            for (int i = 0; i < _activeArrows.Count; i++)
            {
                var av = _activeArrows[i];
                if (av != null && av.Data != null && av.State != ArrowVisualState.Removed)
                {
                    b.Encapsulate(av.ComputeVisualBounds());
                }
            }
            return b;
        }

        private void UpdateBoardColorsAndCameraFrame()
        {
            if (_level == null || _cam == null) return;

            string themeName = string.IsNullOrEmpty(_boardThemeOverride) ? _level.theme : _boardThemeOverride;
            var pal = GameConstants.GetBoardTheme(themeName);

            _cam.backgroundColor = _isDarkMode ? pal.bgDark : pal.bgLight;
            _gridDots.Rebuild(_level.rows, _level.cols, GameConstants.BaseCellSize, _isDarkMode ? pal.dotDark : pal.dotLight);

            float w = (_cam != null && _cam.targetTexture != null) ? _cam.targetTexture.width : Screen.width;
            float h = (_cam != null && _cam.targetTexture != null) ? _cam.targetTexture.height : Screen.height;
            Rect sa = (_cam != null && _cam.targetTexture != null) ? new Rect(0f, 0f, w, h) : Screen.safeArea;
            _lastScreenSize = new Vector2Int((int)w, (int)h);
            _lastSafeArea = sa;
            _contentBounds = ComputeFullBoardBounds();

            var fit = ComputeSafeBoardFit(w, h, sa, _contentBounds);
            _baseOrthoSize = fit.orthoSize;
            _restCameraPos = fit.cameraCenter;
            ApplyCameraTransform();
        }

        private Color32 GetArrowBaseColor(int index)
        {
            if (_arrowTheme == ArrowThemeMode.Palette)
            {
                var data = (_level != null && _level.arrows != null && index < _level.arrows.Length) ? _level.arrows[index] : null;
                int stableIdx = GameConstants.GetArrowStablePaletteIndex(data != null ? data.id : "", index);
                return GameConstants.MulticolorPalette[stableIdx];
            }
            if (_arrowTheme == ArrowThemeMode.Multicolor)
            {
                var stops = GameConstants.RainbowGradientPalettes[index % GameConstants.RainbowGradientPalettes.Length];
                return stops[stops.Length - 1];
            }
            string themeName = _level != null
                ? (string.IsNullOrEmpty(_boardThemeOverride) ? _level.theme : _boardThemeOverride)
                : "nordic";
            var pal = GameConstants.GetBoardTheme(themeName);
            return _isDarkMode ? pal.arrowDark : pal.arrowLight;
        }

        public void TriggerArrowEscape(int arrowIndex)
        {
            if (arrowIndex < 0 || arrowIndex >= _activeArrows.Count) return;
            _trajectory?.Hide();
            ClearBlockedTarget();

            var av = _activeArrows[arrowIndex];
            // Guarantee arrow flies 100% past outer phone bezel even when zoomed out
            float aspect = _cam != null ? Mathf.Max(0.32f, _cam.aspect) : 0.45f;
            float visibleHalfH = _baseOrthoSize / Mathf.Max(0.5f, _zoom);
            float visibleHalfW = visibleHalfH * aspect;
            float minReach = Mathf.Max(visibleHalfW, visibleHalfH) * 2.5f + 220f;
            av.SetExitDistanceForScreen(minReach);
            av.StartEscapeFlight();
        }

        public void TriggerArrowBounce(int arrowIndex, int blockingArrowIndex = -1, int blockingSteps = 1)
        {
            if (arrowIndex < 0 || arrowIndex >= _activeArrows.Count) return;
            _trajectory?.Hide();
            ClearBlockedTarget();

            if (blockingArrowIndex >= 0 && blockingArrowIndex < _activeArrows.Count && blockingArrowIndex != arrowIndex)
            {
                _blockedTargetIdx = blockingArrowIndex;
                _blockedTargetClearAt = Time.unscaledTime + 0.50f;
                _activeArrows[blockingArrowIndex].SetBlockedTarget(true, _scratch);
            }

            float hitPx = Mathf.Max(8f, (blockingSteps - 0.5f) * GameConstants.BaseCellSize);
            _activeArrows[arrowIndex].StartBounceCollision(hitPx);
        }

        private void ClearBlockedTarget()
        {
            if (_blockedTargetIdx >= 0 && _blockedTargetIdx < _activeArrows.Count)
            {
                _activeArrows[_blockedTargetIdx]?.SetBlockedTarget(false, _scratch);
            }
            _blockedTargetIdx = -1;
        }

        public void HighlightHintArrow(int arrowIndex)
        {
            for (int i = 0; i < _activeArrows.Count; i++)
            {
                _activeArrows[i].SetHinted(i == arrowIndex, _scratch);
            }
        }

        public void RestoreArrowForUndo(int arrowIndex)
        {
            if (arrowIndex < 0 || arrowIndex >= _activeArrows.Count) return;
            _activeArrows[arrowIndex].ReappearForUndo(_scratch);
        }

        public void TriggerVictoryDotsWave()
        {
            _trajectory?.Hide();
            _gridDots?.TriggerVictoryWave();
        }

        public void ResetZoomAndPan()
        {
            _zoom = 1f;
            _panOffset = Vector2.zero;
            _rawPanUnclamped = Vector2.zero;
            _gestureState = BoardGestureState.Idle;
            _activeFingerId = -1;
            ApplyCameraTransform();
        }

        /// <summary>Camera recovery guard ensuring corrupted or NaN zoom/pan can never strand the board off-screen.</summary>
        public void RecoverCameraIfInvalid()
        {
            if (float.IsNaN(_zoom) || float.IsInfinity(_zoom) || _zoom < GameConstants.MinZoom * 0.5f || _zoom > GameConstants.MaxZoom * 2f)
                _zoom = 1f;
            else
                _zoom = Mathf.Clamp(_zoom, GameConstants.MinZoom, GameConstants.MaxZoom);

            if (float.IsNaN(_panOffset.x) || float.IsInfinity(_panOffset.x) || float.IsNaN(_panOffset.y) || float.IsInfinity(_panOffset.y))
                _panOffset = Vector2.zero;

            GetScrollBoundsWorld(_zoom, out float maxX, out float maxY);
            float hardLimX = maxX + GameConstants.MaxOverscroll + 40f;
            float hardLimY = maxY + GameConstants.MaxOverscroll + 40f;
            if (Mathf.Abs(_panOffset.x) > hardLimX || Mathf.Abs(_panOffset.y) > hardLimY)
                _panOffset = Vector2.zero;

            ApplyCameraTransform();
        }

        /// <summary>Test/diagnostic API simulating real pointer & pinch sequences through the exact gesture state machine.</summary>
        public void SimInjectCorruptedCamera(float badZoom, Vector2 badPan)
        {
            _zoom = badZoom;
            _panOffset = badPan;
            RecoverCameraIfInvalid();
        }
        public void SimPointerDown(int fingerId, Vector2 screenPos) => BeginPointer(fingerId, screenPos);
        public void SimPointerMove(Vector2 screenPos) => MovePointer(screenPos);
        public void SimPointerUp(Vector2 screenPos, bool cancelled = false) => EndPointer(screenPos, cancelled);
        public void SimPinchBegin(Vector2 p0, Vector2 p1)
        {
            _gestureState = BoardGestureState.Pinching;
            _activeFingerId = -1;
            _trajectory?.Hide();
            _prevPinchDist = Mathf.Max(5f, Vector2.Distance(p0, p1));
            _prevPinchMid = (p0 + p1) * 0.5f;
        }
        public void SimPinchUpdate(Vector2 p0, Vector2 p1) => UpdatePinch(p0, p1);
        public void SimPinchReleaseToSingle(int remainingFingerId, Vector2 remainingScreenPos)
        {
            // Exact 2->1 handoff: re-anchor cleanly so camera NEVER jumps and NO tap fires!
            _gestureState = BoardGestureState.Dragging;
            _activeFingerId = remainingFingerId;
            _lastPointerScreen = remainingScreenPos;
            _pointerDownScreen = remainingScreenPos;
            _dragStartPan = _panOffset;
            _rawPanUnclamped = _panOffset;
            _suppressTapUntil = Time.unscaledTime + GameConstants.PostGestureTapSuppressSec;
        }
        public Vector2 WorldToScreen2D(Vector2 worldPos)
        {
            if (_cam == null) return Vector2.zero;
            Vector3 s = _cam.WorldToScreenPoint(new Vector3(worldPos.x, worldPos.y, 0f));
            return new Vector2(s.x, s.y);
        }

        public void ReturnAllArrowsToPool()
        {
            _trajectory?.Hide();
            ClearBlockedTarget();
            for (int i = 0; i < _activeArrows.Count; i++)
            {
                _arrowPool?.Return(_activeArrows[i]);
            }
            _activeArrows.Clear();
        }

        private void Update()
        {
            if (_boardRoot == null || !_boardRoot.gameObject.activeSelf || _level == null)
                return;

            float cw = (_cam != null && _cam.targetTexture != null) ? _cam.targetTexture.width : Screen.width;
            float ch = (_cam != null && _cam.targetTexture != null) ? _cam.targetTexture.height : Screen.height;
            Rect csa = (_cam != null && _cam.targetTexture != null) ? new Rect(0f, 0f, cw, ch) : Screen.safeArea;
            if ((int)cw != _lastScreenSize.x || (int)ch != _lastScreenSize.y || csa != _lastSafeArea)
            {
                UpdateBoardColorsAndCameraFrame();
            }

            if (_blockedTargetIdx >= 0 && Time.unscaledTime >= _blockedTargetClearAt)
            {
                ClearBlockedTarget();
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _gridDots?.StepVictoryWave(dt);

            bool anyFlyingFinished = false;
            for (int i = 0; i < _activeArrows.Count; i++)
            {
                var av = _activeArrows[i];
                if (av != null && av.StepAnimation(dt, _scratch, out bool justDone))
                {
                    if (justDone) anyFlyingFinished = true;
                }
            }

            if (anyFlyingFinished && !HasFlyingArrows)
            {
                OnBoardEmptyTickComplete?.Invoke();
            }

            if (_gestureState == BoardGestureState.Settling)
            {
                GetScrollBoundsWorld(_zoom, out float maxX, out float maxY);
                Vector2 target = new Vector2(
                    Mathf.Clamp(_panOffset.x, -maxX, maxX),
                    Mathf.Clamp(_panOffset.y, -maxY, maxY));
                _panOffset = Vector2.Lerp(_panOffset, target, 1f - Mathf.Exp(-14f * dt));
                if ((_panOffset - target).sqrMagnitude < 0.08f)
                {
                    _panOffset = target;
                    _rawPanUnclamped = target;
                    _gestureState = BoardGestureState.Idle;
                }
                ApplyCameraTransform();
            }

            if (!_inputLocked)
            {
                HandleInput();
            }
        }

        private void HandleInput()
        {
            if (Input.touchCount >= 2)
            {
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);

                if (_gestureState != BoardGestureState.Pinching)
                {
                    _gestureState = BoardGestureState.Pinching;
                    _activeFingerId = -1;
                    _heldArrowIndex = -1;
                    _trajectory?.Hide();
                    _prevPinchDist = Mathf.Max(5f, Vector2.Distance(t0.position, t1.position));
                    _prevPinchMid = (t0.position + t1.position) * 0.5f;
                }
                else
                {
                    UpdatePinch(t0.position, t1.position);
                }
                _suppressTapUntil = Time.unscaledTime + GameConstants.PostGestureTapSuppressSec;
                return;
            }

            // Clean 2 -> 1 pinch exit handoff: re-anchor remaining finger immediately without jump or tap!
            if (_gestureState == BoardGestureState.Pinching)
            {
                if (Input.touchCount == 1)
                {
                    Touch rem = Input.GetTouch(0);
                    SimPinchReleaseToSingle(rem.fingerId, rem.position);
                }
                else
                {
                    _activeFingerId = -1;
                    BeginSettleOrIdle();
                }
                return;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f && !IsPointerOverUI(-1))
            {
                ApplyZoomDelta(scroll > 0 ? 1.08f : 0.92f, Input.mousePosition, clampHard: true);
            }

            if (Input.touchCount == 1)
            {
                Touch touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began)
                {
                    if (!IsPointerOverUI(touch.fingerId))
                        BeginPointer(touch.fingerId, touch.position);
                }
                else if (touch.fingerId == _activeFingerId && (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary))
                {
                    MovePointer(touch.position);
                }
                else if (touch.fingerId == _activeFingerId && (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled))
                {
                    EndPointer(touch.position, touch.phase == TouchPhase.Canceled);
                }
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                if (!IsPointerOverUI(-1))
                    BeginPointer(-1, Input.mousePosition);
            }
            else if (Input.GetMouseButton(0) && (_gestureState == BoardGestureState.PossibleTap || _gestureState == BoardGestureState.Dragging))
            {
                MovePointer(Input.mousePosition);
            }
            else if (Input.GetMouseButtonUp(0) && (_gestureState == BoardGestureState.PossibleTap || _gestureState == BoardGestureState.Dragging))
            {
                EndPointer(Input.mousePosition, cancelled: false);
            }
        }

        private void UpdatePinch(Vector2 p0, Vector2 p1)
        {
            float dist = Vector2.Distance(p0, p1);
            Vector2 mid = (p0 + p1) * 0.5f;
            if (_prevPinchDist > 5f && dist > 5f && _cam != null)
            {
                // Lock world point beneath previous midpoint -> zoom -> re-align beneath new midpoint (simultaneous zoom+pan!)
                Vector2 worldAnchorBefore = ScreenToWorld2D(_prevPinchMid);
                float scaleDelta = dist / _prevPinchDist;
                _zoom = Mathf.Clamp(_zoom * scaleDelta, GameConstants.MinZoom, GameConstants.MaxZoom);
                ApplyCameraTransform();
                Vector2 worldAnchorAfter = ScreenToWorld2D(mid);
                _panOffset += (worldAnchorBefore - worldAnchorAfter);
                ApplyOverscrollDamping();
                ApplyCameraTransform();
            }
            _prevPinchDist = dist;
            _prevPinchMid = mid;
        }

        private static bool IsPointerOverUI(int fingerId)
        {
            if (EventSystem.current == null) return false;
            return fingerId >= 0
                ? EventSystem.current.IsPointerOverGameObject(fingerId)
                : EventSystem.current.IsPointerOverGameObject();
        }

        private void BeginPointer(int fingerId, Vector2 screenPos)
        {
            _activeFingerId = fingerId;
            _gestureState = BoardGestureState.PossibleTap;
            _pointerDownScreen = screenPos;
            _lastPointerScreen = screenPos;
            _dragStartPan = _panOffset;
            _rawPanUnclamped = _panOffset;
            _pointerDownTime = Time.unscaledTime;
            _holdTrajectoryShown = false;
            _heldArrowIndex = FindNearestInteractiveArrow(ScreenToWorld2D(screenPos));
        }

        private void MovePointer(Vector2 screenPos)
        {
            if (_gestureState != BoardGestureState.PossibleTap && _gestureState != BoardGestureState.Dragging)
                return;

            float movedFromStart = Vector2.Distance(screenPos, _pointerDownScreen);
            if (_gestureState == BoardGestureState.PossibleTap && movedFromStart > GameConstants.GetDragThresholdPx())
            {
                _gestureState = BoardGestureState.Dragging;
                _heldArrowIndex = -1;
                _trajectory?.Hide();
            }

            if (_gestureState == BoardGestureState.Dragging)
            {
                Vector2 wPrev = ScreenToWorld2D(_lastPointerScreen);
                Vector2 wCurr = ScreenToWorld2D(screenPos);
                _rawPanUnclamped += (wPrev - wCurr);
                _panOffset = ComputeDampedPan(_rawPanUnclamped, _zoom);
                ApplyCameraTransform();
            }
            else if (_showTrajectoryGuide && !_holdTrajectoryShown && _heldArrowIndex >= 0 &&
                     (Time.unscaledTime - _pointerDownTime) >= 0.12f)
            {
                ShowTrajectoryForArrow(_heldArrowIndex);
            }

            _lastPointerScreen = screenPos;
        }

        public void ShowTrajectoryForArrow(int arrowIndex)
        {
            if (arrowIndex < 0 || arrowIndex >= _activeArrows.Count || _level == null) return;
            var av = _activeArrows[arrowIndex];
            if (av == null || !av.IsInteractive) return;

            _holdTrajectoryShown = true;
            Vector2 start = av.HeadWorldPos;
            Vector2 dirVec = av.HeadDirVec;

            bool blocked = false;
            int steps = 0;
            if (_solver != null && _removedMaskProvider != null)
            {
                bool canEscape = _solver.CheckArrowEscape(_level, arrowIndex, _removedMaskProvider(), out _, out steps);
                blocked = !canEscape;
            }

            Vector2 end = blocked
                ? start + dirVec * Mathf.Max(GameConstants.BaseCellSize * 0.45f, (steps - 0.35f) * GameConstants.BaseCellSize)
                : start + dirVec * Mathf.Max(_baseOrthoSize * 3.0f, 1100f);

            _trajectory?.Show(start, end, blocked, _isDarkMode);
        }

        public void HideTrajectory() => _trajectory?.Hide();

        private void EndPointer(Vector2 screenPos, bool cancelled)
        {
            _trajectory?.Hide();
            bool wasDragging = _gestureState == BoardGestureState.Dragging;
            bool validTap = !cancelled && _gestureState == BoardGestureState.PossibleTap && Time.unscaledTime >= _suppressTapUntil;

            _activeFingerId = -1;
            _heldArrowIndex = -1;

            if (wasDragging)
            {
                _suppressTapUntil = Time.unscaledTime + GameConstants.PostGestureTapSuppressSec;
                BeginSettleOrIdle();
                return;
            }

            _gestureState = BoardGestureState.Idle;
            if (!validTap) return;

            Vector2 worldTap = ScreenToWorld2D(screenPos);
            int tapped = FindNearestInteractiveArrow(worldTap);
            if (tapped >= 0)
            {
                OnArrowTapped?.Invoke(tapped);
            }
        }

        private void BeginSettleOrIdle()
        {
            GetScrollBoundsWorld(_zoom, out float maxX, out float maxY);
            bool overscrolled = Mathf.Abs(_panOffset.x) > maxX + 0.25f || Mathf.Abs(_panOffset.y) > maxY + 0.25f;
            _gestureState = overscrolled ? BoardGestureState.Settling : BoardGestureState.Idle;
            if (!overscrolled)
                _rawPanUnclamped = _panOffset;
        }

        private void ApplyZoomDelta(float scaleFactor, Vector2 screenPivot, bool clampHard = false)
        {
            if (_cam == null) return;
            Vector2 before = ScreenToWorld2D(screenPivot);
            _zoom = Mathf.Clamp(_zoom * scaleFactor, GameConstants.MinZoom, GameConstants.MaxZoom);
            ApplyCameraTransform();
            Vector2 after = ScreenToWorld2D(screenPivot);
            _panOffset += (before - after);
            if (clampHard) ClampPanOffsetHard();
            else ApplyOverscrollDamping();
            ApplyCameraTransform();
        }

        /// <summary>Exact Board.tsx:176-199 scroll bounds translated into orthographic world units.</summary>
        private void GetScrollBoundsWorld(float zoom, out float maxX, out float maxY)
        {
            if (_level == null || _cam == null) { maxX = 0f; maxY = 0f; return; }
            float ortho = _baseOrthoSize / Mathf.Max(0.5f, zoom);
            float vpW = ortho * 2f * Mathf.Max(0.32f, _cam.aspect);
            float vpH = ortho * 2f;
            float contentW = _level.cols * GameConstants.BaseCellSize;
            float contentH = _level.rows * GameConstants.BaseCellSize;
            float slackX = Mathf.Max(75f, vpW * 0.18f);
            float slackY = Mathf.Max(85f, vpH * 0.18f);
            maxX = Mathf.Max(0f, (contentW - vpW) * 0.5f) + slackX;
            maxY = Mathf.Max(0f, (contentH - vpH) * 0.5f) + slackY;
        }

        private Vector2 ComputeDampedPan(Vector2 raw, float zoom)
        {
            GetScrollBoundsWorld(zoom, out float maxX, out float maxY);
            float x = DampAxis(raw.x, maxX);
            float y = DampAxis(raw.y, maxY);
            return new Vector2(x, y);
        }

        private static float DampAxis(float v, float limit)
        {
            if (v > limit) return limit + Mathf.Min(GameConstants.MaxOverscroll, (v - limit) * 0.35f);
            if (v < -limit) return -limit - Mathf.Min(GameConstants.MaxOverscroll, (-limit - v) * 0.35f);
            return v;
        }

        private void ApplyOverscrollDamping()
        {
            _panOffset = ComputeDampedPan(_panOffset, _zoom);
            _rawPanUnclamped = _panOffset;
        }

        private void ClampPanOffsetHard()
        {
            GetScrollBoundsWorld(_zoom, out float maxX, out float maxY);
            _panOffset.x = Mathf.Clamp(_panOffset.x, -maxX, maxX);
            _panOffset.y = Mathf.Clamp(_panOffset.y, -maxY, maxY);
            _rawPanUnclamped = _panOffset;
        }

        private void ApplyCameraTransform()
        {
            if (_cam == null) return;
            if (float.IsNaN(_zoom) || float.IsInfinity(_zoom) || _zoom <= 0.1f) _zoom = 1f;
            if (float.IsNaN(_panOffset.x) || float.IsInfinity(_panOffset.x) || float.IsNaN(_panOffset.y) || float.IsInfinity(_panOffset.y)) _panOffset = Vector2.zero;
            if (float.IsNaN(_baseOrthoSize) || float.IsInfinity(_baseOrthoSize) || _baseOrthoSize <= 10f) _baseOrthoSize = 260f;
            _cam.orthographicSize = _baseOrthoSize / Mathf.Clamp(_zoom, GameConstants.MinZoom, GameConstants.MaxZoom);
            _cam.transform.position = new Vector3(_restCameraPos.x + _panOffset.x, _restCameraPos.y + _panOffset.y, -10f);
        }

        private Vector2 ScreenToWorld2D(Vector2 screenPos)
        {
            float zDist = _cam != null ? -_cam.transform.position.z : 10f;
            Vector3 w = _cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
            return new Vector2(w.x, w.y);
        }

        private int FindNearestInteractiveArrow(Vector2 worldPos)
        {
            float hitRadius = Mathf.Max(30f, GameConstants.BaseCellSize * 0.92f);
            float bestDistSq = hitRadius * hitRadius;
            int bestIdx = -1;

            for (int i = 0; i < _activeArrows.Count; i++)
            {
                var av = _activeArrows[i];
                if (av == null || !av.IsInteractive) continue;
                float dSq = SnakeGeometry2D.DistanceToPolylineSq(worldPos, av.SmoothPoints);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void OnDestroy()
        {
            ReturnAllArrowsToPool();
            _arrowPool?.Clear();
            if (_arrowMat != null) Destroy(_arrowMat);
            if (_dashMat != null) Destroy(_dashMat);
            if (_dotMat != null) Destroy(_dotMat);
        }
    }
}

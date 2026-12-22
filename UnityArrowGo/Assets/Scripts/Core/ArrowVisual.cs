using System.Collections.Generic;
using UnityEngine;

namespace ArrowGo.Core
{
    public enum ArrowVisualState
    {
        Idle = 0,
        FlyingEscaping = 1,
        BouncingBlocked = 2,
        Shaking = 3,
        Removed = 4
    }

    /// <summary>
    /// Pooled renderable arrow entity matching MazeArrowRenderer.tsx:
    /// - Draw-in cascade wave on level load (0->1 pathLength over 0.28s + arrowhead spring pop)
    /// - Dynamic 3-stop FLIGHT_PALETTES gradient during escape (NO premature alpha fade!)
    /// - 5-palette rainbow gradient theme inside each individual arrow
    /// - 460ms elastic recoil bounce + scale squash + red collision halo
    /// - Pulsing blue hint halo behind hinted arrow
    /// - Exact world Bounds calculation for guaranteed clip-free camera fitting on narrow phones
    /// </summary>
    public sealed class ArrowVisual : MonoBehaviour
    {
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;

        private ArrowData _data;
        private int _index;
        private int _totalArrows = 1;
        private int _rows;
        private int _cols;
        private float _cellSize;
        private float _totalBodyLength;
        private float _totalExtendedLength;

        private readonly List<Vector2> _rawPoints = new List<Vector2>(32);
        private readonly List<Vector2> _smoothPoints = new List<Vector2>(96);
        private readonly List<float> _baseLengths = new List<float>(96);
        private readonly List<Vector2> _extendedPoints = new List<Vector2>(104);
        private readonly List<float> _extendedLengths = new List<float>(104);

        private Color32 _baseColor;
        private Color32[] _staticGradientStops;
        private readonly Color32[] _flightGradientStops = new Color32[3];
        private Color32 _shadowColor;
        private ArrowThemeMode _themeMode;
        private bool _isBlocked;
        private bool _isBlockedTarget;
        private bool _isHinted;
        private ArrowVisualState _state = ArrowVisualState.Idle;
        private float _animElapsed;
        private float _animDuration;
        private float _arrangeElapsed;
        private float _arrangeDelay;
        private bool _arrangeActive;
        private float _exitDist;
        private FlightPalette _flightPalette;
        private bool _isDarkMode;

        private static readonly Color32 ColorBlockedLight = new Color32(220, 38, 38, 255);
        private static readonly Color32 ColorBlockedDark = new Color32(239, 68, 68, 255);
        private static readonly Color32 ColorHintLight = new Color32(37, 99, 235, 255);
        private static readonly Color32 ColorHintDark = new Color32(56, 189, 248, 255);

        public ArrowData Data => _data;
        public int Index => _index;
        public ArrowVisualState State => _state;
        public bool IsInteractive => _state == ArrowVisualState.Idle || _state == ArrowVisualState.Shaking;
        public List<Vector2> SmoothPoints => _smoothPoints;
        public Vector2 HeadWorldPos => _smoothPoints.Count > 0 ? _smoothPoints[_smoothPoints.Count - 1] : Vector2.zero;
        public Vector2 HeadDirVec => _data != null ? GameConstants.DirectionPixelDelta(_data.dir) : Vector2.up;

        public void EnsureInitialized(Material sharedMaterial)
        {
            if (_meshFilter != null) return;
            _meshFilter = gameObject.AddComponent<MeshFilter>();
            _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            _meshRenderer.sharedMaterial = sharedMaterial;
            _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
            _meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            _mesh = new Mesh { name = "PooledArrowMesh" };
            _mesh.MarkDynamic();
            _meshFilter.sharedMesh = _mesh;
        }

        public void Bind(
            ArrowData data,
            int index,
            int totalArrows,
            int rows,
            int cols,
            float cellSize,
            Color32 baseColor,
            ArrowThemeMode themeMode,
            bool isDarkMode,
            SnakeGeometryScratch scratch,
            bool playArrangeWave = true)
        {
            _data = data;
            _index = index;
            _totalArrows = Mathf.Max(1, totalArrows);
            _rows = rows;
            _cols = cols;
            _cellSize = cellSize;
            _baseColor = baseColor;
            _themeMode = themeMode;
            _isDarkMode = isDarkMode;
            // Exact MazeArrowRenderer.tsx:566 shadow policy: ZERO shadow on light mode or dense (>35) boards
            _shadowColor = (!isDarkMode || _totalArrows > 35)
                ? new Color32(0, 0, 0, 0)
                : new Color32(0, 0, 0, 120);

            _staticGradientStops = themeMode == ArrowThemeMode.Multicolor
                ? GameConstants.RainbowGradientPalettes[index % GameConstants.RainbowGradientPalettes.Length]
                : null;

            _flightPalette = GameConstants.GetArrowFlightPalette(data.id, index, themeMode);
            _flightGradientStops[0] = _flightPalette.light;
            _flightGradientStops[1] = _flightPalette.mid;
            _flightGradientStops[2] = _flightPalette.dark;

            _isBlocked = false;
            _isBlockedTarget = false;
            _isHinted = false;
            _state = ArrowVisualState.Idle;
            _animElapsed = 0f;
            _animDuration = 0f;
            _meshRenderer.sortingOrder = 10 + index;

            SnakeGeometry2D.PopulateRawPoints(data, rows, cols, cellSize, _rawPoints);
            float cornerRadius = SnakeGeometry2D.GetCornerRadius(cellSize);
            SnakeGeometry2D.BuildSmoothPoints(_rawPoints, cornerRadius, _smoothPoints);
            _totalBodyLength = SnakeGeometry2D.ComputeCumulativeLengths(_smoothPoints, _baseLengths);

            float boardExtent = Mathf.Max(rows, cols) * cellSize;
            _exitDist = Mathf.Max(boardExtent * 1.65f, 1400f);

            SnakeGeometry2D.BuildExtendedPath(_smoothPoints, HeadDirVec, _exitDist, _extendedPoints);
            _totalExtendedLength = SnakeGeometry2D.ComputeCumulativeLengths(_extendedPoints, _extendedLengths);

            // Stagger arrange wave across all arrows matching MazeArrowRenderer.tsx
            float totalWave = _totalArrows > 30 ? 0.62f : Mathf.Min(0.48f, _totalArrows * 0.028f);
            _arrangeDelay = _totalArrows > 1 ? ((float)index / (_totalArrows - 1)) * totalWave : 0f;
            _arrangeElapsed = 0f;
            _arrangeActive = playArrangeWave;

            transform.localPosition = Vector3.zero;
            transform.localScale = Vector3.one;
            gameObject.SetActive(true);

            if (playArrangeWave)
            {
                RebuildArrangeFrame(0f, scratch);
            }
            else
            {
                RebuildStaticMesh(scratch);
            }
        }

        public Bounds ComputeVisualBounds()
        {
            if (_smoothPoints.Count == 0) return new Bounds(Vector3.zero, Vector3.one * _cellSize);
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < _smoothPoints.Count; i++)
            {
                var p = _smoothPoints[i];
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.y > maxY) maxY = p.y;
            }
            float pad = SnakeGeometry2D.GetStrokeWidth(_cellSize) * 0.5f + SnakeGeometry2D.GetArrowHeadSize(_cellSize) * 0.68f + 4f;
            Vector2 center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            Vector2 size = new Vector2((maxX - minX) + pad * 2f, (maxY - minY) + pad * 2f);
            return new Bounds(center, size);
        }

        public void SetExitDistanceForScreen(float minExitReach)
        {
            if (minExitReach <= _exitDist) return;
            _exitDist = minExitReach;
            SnakeGeometry2D.BuildExtendedPath(_smoothPoints, HeadDirVec, _exitDist, _extendedPoints);
            _totalExtendedLength = SnakeGeometry2D.ComputeCumulativeLengths(_extendedPoints, _extendedLengths);
        }

        public void ReappearForUndo(SnakeGeometryScratch scratch)
        {
            _state = ArrowVisualState.Idle;
            _isBlocked = false;
            _isBlockedTarget = false;
            _isHinted = false;
            _arrangeActive = false;
            transform.localPosition = Vector3.zero;
            transform.localScale = Vector3.one;
            _meshRenderer.sortingOrder = 10 + _index;
            gameObject.SetActive(true);
            RebuildStaticMesh(scratch);
        }

        public void UpdateThemeColors(Color32 baseColor, ArrowThemeMode themeMode, bool isDarkMode, SnakeGeometryScratch scratch)
        {
            _baseColor = baseColor;
            _themeMode = themeMode;
            _isDarkMode = isDarkMode;
            // Exact MazeArrowRenderer.tsx:566 shadow policy: ZERO shadow on light mode or dense (>35) boards
            _shadowColor = (!isDarkMode || _totalArrows > 35)
                ? new Color32(0, 0, 0, 0)
                : new Color32(0, 0, 0, 120);

            _staticGradientStops = themeMode == ArrowThemeMode.Multicolor
                ? GameConstants.RainbowGradientPalettes[_index % GameConstants.RainbowGradientPalettes.Length]
                : null;

            _flightPalette = GameConstants.GetArrowFlightPalette(_data != null ? _data.id : "", _index, themeMode);
            _flightGradientStops[0] = _flightPalette.light;
            _flightGradientStops[1] = _flightPalette.mid;
            _flightGradientStops[2] = _flightPalette.dark;

            if (_state == ArrowVisualState.Idle && !_arrangeActive)
            {
                RebuildStaticMesh(scratch);
            }
        }

        public void SetBlockedTarget(bool blockedTarget, SnakeGeometryScratch scratch)
        {
            if (_isBlockedTarget == blockedTarget) return;
            _isBlockedTarget = blockedTarget;
            if (_state == ArrowVisualState.Idle && !_arrangeActive)
                RebuildStaticMesh(scratch);
        }

        public void SetBlocked(bool blocked, SnakeGeometryScratch scratch)
        {
            if (_isBlocked == blocked) return;
            _isBlocked = blocked;
            if (_state == ArrowVisualState.Idle && !_arrangeActive)
                RebuildStaticMesh(scratch);
        }

        public void SetHinted(bool hinted, SnakeGeometryScratch scratch)
        {
            if (_isHinted == hinted) return;
            _isHinted = hinted;
            if (_state == ArrowVisualState.Idle && !_arrangeActive)
                RebuildStaticMesh(scratch);
        }

        public void StartEscapeFlight()
        {
            if (_state == ArrowVisualState.FlyingEscaping || _state == ArrowVisualState.Removed) return;
            _arrangeActive = false;
            _state = ArrowVisualState.FlyingEscaping;
            _isHinted = false;
            _isBlocked = false;
            _isBlockedTarget = false;
            _animElapsed = 0f;
            float totalSlide = _totalBodyLength + _exitDist;
            // Exact original MazeArrowRenderer duration formula: clamp(totalDist / 2400, 0.52, 0.62)
            _animDuration = Mathf.Clamp(totalSlide / 2400f, 0.52f, 0.62f);
            _meshRenderer.sortingOrder = 100 + _index;
            transform.localPosition = Vector3.zero;
            transform.localScale = Vector3.one;
        }

        public void StartBounceCollision(float hitDistancePx = 0f)
        {
            if (_state == ArrowVisualState.FlyingEscaping || _state == ArrowVisualState.Removed) return;
            _arrangeActive = false;
            _state = ArrowVisualState.BouncingBlocked;
            _isBlocked = true;
            _animElapsed = 0f;
            _animDuration = 0.46f;
            _meshRenderer.sortingOrder = 80 + _index;
        }

        public void ResetToPool()
        {
            _state = ArrowVisualState.Removed;
            _arrangeActive = false;
            _data = null;
            _mesh?.Clear();
            transform.localPosition = Vector3.zero;
            transform.localScale = Vector3.one;
            gameObject.SetActive(false);
        }

        public bool StepAnimation(float dt, SnakeGeometryScratch scratch, out bool justFinishedFlight)
        {
            justFinishedFlight = false;
            if (_state == ArrowVisualState.Removed) return false;

            if (_state == ArrowVisualState.Idle)
            {
                if (_arrangeActive)
                {
                    _arrangeElapsed += dt;
                    float localT = _arrangeElapsed - _arrangeDelay;
                    if (localT < 0f)
                    {
                        RebuildArrangeFrame(0f, scratch);
                        return true;
                    }
                    float drawP = Mathf.Clamp01(localT / 0.28f);
                    float easedDraw = 1f - Mathf.Pow(1f - drawP, 3f);
                    float headP = Mathf.Clamp01((localT - 0.05f) / 0.26f);
                    // Crisp elastic spring overshoot on arrowhead pop
                    float headScale = headP <= 0f ? 0f : (headP >= 1f ? 1f : 1f + Mathf.Exp(-6f * headP) * Mathf.Sin(headP * Mathf.PI * 2.2f) * 0.28f - (1f - headP) * (1f - headP));
                    RebuildArrangeFrame(easedDraw, scratch, Mathf.Clamp(headScale, 0f, 1.3f));

                    if (localT >= 0.34f)
                    {
                        _arrangeActive = false;
                        RebuildStaticMesh(scratch);
                    }
                    return true;
                }

                if (_isHinted)
                {
                    // Pulsing blue hint halo behind arrow (strokeWidth + 4..10, alpha 0.2..0.7)
                    float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
                    float extraW = Mathf.Lerp(4f, 10f, wave);
                    byte haloAlpha = (byte)Mathf.RoundToInt(Mathf.Lerp(51f, 178f, wave));
                    Color32 col = _isDarkMode ? ColorHintDark : ColorHintLight;
                    Color32 halo = new Color32(59, 130, 246, haloAlpha);
                    SnakeGeometry2D.BuildArrowMesh(
                        _mesh, scratch, _smoothPoints, HeadDirVec,
                        SnakeGeometry2D.GetStrokeWidth(_cellSize), SnakeGeometry2D.GetArrowHeadSize(_cellSize),
                        col, _shadowColor, new Vector2(0f, -1.4f), null, halo, extraW, 1f);
                    return true;
                }

                transform.localScale = Vector3.one;
                return false;
            }

            _animElapsed += dt;

            if (_state == ArrowVisualState.BouncingBlocked)
            {
                float p = Mathf.Clamp01(_animElapsed / _animDuration);
                // Exact MazeArrowRenderer.tsx keyframe bounce distances & times [0, 0.18, 0.44, 0.70, 0.88, 1]
                float forwardDist = Mathf.Clamp(_cellSize * 0.35f, 10f, 16f);
                float reboundDist = Mathf.Clamp(_cellSize * 0.48f, 14f, 22f);
                float secondaryDist = Mathf.Clamp(_cellSize * 0.18f, 4f, 8f);

                float[] kfT = { 0f, 0.18f, 0.44f, 0.70f, 0.88f, 1f };
                float[] kfD = { 0f, forwardDist, -reboundDist, secondaryDist, -2f, 0f };
                float[] kfS = { 1f, 1.08f, 0.92f, 1.04f, 0.98f, 1f };

                float disp = 0f, sc = 1f;
                for (int k = 0; k < kfT.Length - 1; k++)
                {
                    if (p <= kfT[k + 1])
                    {
                        float seg = (p - kfT[k]) / (kfT[k + 1] - kfT[k]);
                        float ease = 1f - (1f - seg) * (1f - seg);
                        disp = Mathf.Lerp(kfD[k], kfD[k + 1], ease);
                        sc = Mathf.Lerp(kfS[k], kfS[k + 1], ease);
                        break;
                    }
                }

                Vector2 d = HeadDirVec * disp;
                transform.localPosition = new Vector3(d.x, d.y, 0f);
                transform.localScale = new Vector3(sc, sc, 1f);

                Color32 activeCol = _isDarkMode ? ColorBlockedDark : ColorBlockedLight;
                Color32 redHalo = new Color32(239, 68, 68, (byte)Mathf.RoundToInt(165f * (1f - p * 0.45f)));
                SnakeGeometry2D.BuildArrowMesh(
                    _mesh, scratch, _smoothPoints, HeadDirVec,
                    SnakeGeometry2D.GetStrokeWidth(_cellSize), SnakeGeometry2D.GetArrowHeadSize(_cellSize),
                    activeCol, null, Vector2.zero, null, redHalo, 7f, 1f);

                if (p >= 1f)
                {
                    transform.localPosition = Vector3.zero;
                    transform.localScale = Vector3.one;
                    _state = ArrowVisualState.Idle;
                    _meshRenderer.sortingOrder = 10 + _index;
                    RebuildStaticMesh(scratch);
                }
                return true;
            }

            if (_state == ArrowVisualState.FlyingEscaping)
            {
                float p = Mathf.Clamp01(_animElapsed / _animDuration);
                // Slow smooth start -> continuous high-speed acceleration off-screen (MazeArrowRenderer: 0.35*p^2 + 0.65*p^3)
                float p2 = p * p;
                float eased = 0.35f * p2 + 0.65f * p2 * p;
                float slideDist = eased * (_totalBodyLength + _exitDist);

                float startD = slideDist;
                float endD = Mathf.Min(_totalBodyLength + slideDist, _totalExtendedLength);
                SnakeGeometry2D.SlicePolyline(_extendedPoints, _extendedLengths, startD, endD, scratch.SlicedPoints, out Vector2 tangent);

                // Solid opacity ALL the way until completely off-screen (NO premature alpha fade!)
                Color32 solidTint = new Color32(255, 255, 255, 255);
                Color32[] stops;
                if (_themeMode == ArrowThemeMode.Multicolor)
                {
                    stops = _staticGradientStops;
                }
                else if (_themeMode == ArrowThemeMode.Palette)
                {
                    stops = null;
                    solidTint = _baseColor;
                }
                else
                {
                    stops = _flightGradientStops;
                }

                SnakeGeometry2D.BuildArrowMesh(
                    _mesh, scratch, scratch.SlicedPoints, tangent,
                    SnakeGeometry2D.GetStrokeWidth(_cellSize), SnakeGeometry2D.GetArrowHeadSize(_cellSize),
                    solidTint, null, Vector2.zero, stops, null, 0f, 1f);

                if (p >= 1f)
                {
                    _state = ArrowVisualState.Removed;
                    justFinishedFlight = true;
                    gameObject.SetActive(false);
                }
                return true;
            }

            return false;
        }

        private void RebuildArrangeFrame(float drawProgress, SnakeGeometryScratch scratch, float headScale = 0f)
        {
            if (drawProgress <= 0.01f)
            {
                _mesh.Clear();
                return;
            }

            float endD = _totalBodyLength * drawProgress;
            SnakeGeometry2D.SlicePolyline(_smoothPoints, _baseLengths, 0f, endD, scratch.SlicedPoints, out Vector2 tangent);

            Color32 col = _baseColor;
            col.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(drawProgress * 1.4f) * 255f);
            Color32 sh = _shadowColor;
            sh.a = (byte)Mathf.RoundToInt(_shadowColor.a * drawProgress);

            SnakeGeometry2D.BuildArrowMesh(
                _mesh, scratch, scratch.SlicedPoints,
                drawProgress >= 0.96f ? HeadDirVec : tangent,
                SnakeGeometry2D.GetStrokeWidth(_cellSize), SnakeGeometry2D.GetArrowHeadSize(_cellSize),
                col, sh, new Vector2(0f, -1.4f), _staticGradientStops, null, 0f, headScale);
        }

        private void RebuildStaticMesh(SnakeGeometryScratch scratch)
        {
            Color32 col = _baseColor;
            Color32[] grad = _staticGradientStops;
            Color32? halo = null;
            float haloW = 0f;

            if (_isBlocked || _isBlockedTarget)
            {
                col = _isDarkMode ? ColorBlockedDark : ColorBlockedLight;
                grad = null;
                halo = new Color32(239, 68, 68, 125);
                haloW = 7f;
            }
            else if (_isHinted)
            {
                col = _isDarkMode ? ColorHintDark : ColorHintLight;
                grad = null;
                halo = new Color32(59, 130, 246, 110);
                haloW = 8f;
            }

            SnakeGeometry2D.BuildArrowMesh(
                _mesh, scratch, _smoothPoints, HeadDirVec,
                SnakeGeometry2D.GetStrokeWidth(_cellSize), SnakeGeometry2D.GetArrowHeadSize(_cellSize),
                col, _shadowColor, new Vector2(0f, -1.4f), grad, halo, haloW, 1f);
        }
    }
}

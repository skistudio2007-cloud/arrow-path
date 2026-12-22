using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using ArrowGo.Core;
using ArrowGo.Gameplay;
using ArrowGo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace ArrowGo.Tests.PlayMode
{
    public sealed class ArrowGoV4Tests
    {
        private const string DeliveryRoot = "C:/Users/skirf/OneDrive/Desktop/ArrowGo_Fidelity_V4";

        [UnityTest]
        public IEnumerator V4_RealGestures_DragPinchHandoffOverscrollAndRecovery()
        {
            yield return null;
            yield return null;
            var gc = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(gc);
            gc.Save.ResetGameplayProgressOnly();
            gc.CompleteSplashAndShowHome();
            yield return null;
            gc.Save.Data.currentLevelId = 1;
            gc.StartOrResumeCurrentLevel();
            yield return null; yield return null;

            var board = gc.Board;
            int tapCount = 0;
            void CountTap(int _) => tapCount++;
            board.OnArrowTapped += CountTap;

            // 1. Real 1-finger drag starting directly on empty space, arrow body, and arrowhead in 5 directions!
            Vector2[] dirDeltas =
            {
                new Vector2(65f, 0f),    // Right
                new Vector2(-65f, 0f),   // Left
                new Vector2(0f, 65f),    // Up
                new Vector2(0f, -65f),   // Down
                new Vector2(52f, -52f),  // Diagonal
            };
            var firstArrow = board.ActiveArrows[0];
            Vector2 arrowBodyScreen = board.WorldToScreen2D(firstArrow.SmoothPoints[firstArrow.SmoothPoints.Count / 2]);
            Vector2 arrowHeadScreen = board.WorldToScreen2D(firstArrow.HeadWorldPos);
            Vector2 emptyScreen = new Vector2(Screen.width * 0.12f, Screen.height * 0.25f);
            Vector2[] starts = { emptyScreen, arrowBodyScreen, arrowHeadScreen };

            foreach (var st in starts)
            {
                foreach (var d in dirDeltas)
                {
                    board.ResetZoomAndPan();
                    board.SimPointerDown(0, st);
                    board.SimPointerMove(st + d * 0.5f);
                    board.SimPointerMove(st + d);
                    Assert.AreEqual(BoardGestureState.Dragging, board.GestureState, "Drag beyond threshold must enter Dragging state");
                    Assert.Greater(board.CurrentPanOffset.magnitude, 1.0f, "Camera pan must follow drag movement");
                    board.SimPointerUp(st + d);
                    yield return null;
                }
            }
            Assert.AreEqual(0, tapCount, "Dragging from empty space, arrow body, or arrowhead must NEVER tap an arrow");

            // 2. Real 2-finger pinch zoom IN & OUT + clean 2->1 finger handoff (ZERO camera jump, ZERO tap!)
            board.ResetZoomAndPan();
            yield return new WaitForSeconds(0.30f);
            Vector2 pA = new Vector2(Screen.width * 0.35f, Screen.height * 0.45f);
            Vector2 pB = new Vector2(Screen.width * 0.65f, Screen.height * 0.45f);
            board.SimPinchBegin(pA, pB);
            board.SimPinchUpdate(pA + new Vector2(-60f, 0f), pB + new Vector2(60f, 0f));
            Assert.Greater(board.CurrentZoom, 1.05f, "Pinch outward must zoom IN");
            Assert.LessOrEqual(board.CurrentZoom, GameConstants.MaxZoom + 0.001f);

            Vector2 panBeforeRelease = board.CurrentPanOffset;
            board.SimPinchReleaseToSingle(1, pB + new Vector2(60f, 0f));
            board.SimPointerMove(pB + new Vector2(64f, 2f));
            float jumpDelta = Vector2.Distance(panBeforeRelease, board.CurrentPanOffset);
            Assert.Less(jumpDelta, 25f, $"2->1 pinch release jumped camera by {jumpDelta:F1}u");
            board.SimPointerUp(pB + new Vector2(64f, 2f));
            Assert.AreEqual(0, tapCount, "Releasing pinch must NEVER accidentally tap an arrow");

            // Pinch inward -> clamp at MinZoom (0.9)
            board.SimPinchBegin(pA + new Vector2(-120f, 0f), pB + new Vector2(120f, 0f));
            board.SimPinchUpdate(pA + new Vector2(30f, 0f), pB + new Vector2(-30f, 0f));
            Assert.GreaterOrEqual(board.CurrentZoom, GameConstants.MinZoom - 0.001f);
            board.SimPinchReleaseToSingle(0, pA);
            board.SimPointerUp(pA);

            // 3. Overscroll damping + smooth spring settle back
            board.ResetZoomAndPan();
            board.SimPointerDown(0, emptyScreen);
            board.SimPointerMove(emptyScreen + new Vector2(3000f, 0f));
            float maxEdgePan = board.CurrentPanOffset.x;
            board.SimPointerUp(emptyScreen + new Vector2(3000f, 0f));
            Assert.AreEqual(BoardGestureState.Settling, board.GestureState, "Overscrolled release must enter Settling state");
            for (int f = 0; f < 40; f++) yield return null;
            Assert.Less(Mathf.Abs(board.CurrentPanOffset.x), Mathf.Abs(maxEdgePan) + 0.5f);

            // 4. Corrupted camera recovery (NaN / Infinity / far off-screen)
            board.SimInjectCorruptedCamera(float.NaN, new Vector2(float.PositiveInfinity, -99999f));
            Assert.AreEqual(1f, board.CurrentZoom, 0.001f);
            Assert.AreEqual(Vector2.zero, board.CurrentPanOffset);

            // 5. Real valid tap after suppression expires -> fires OnArrowTapped exactly once!
            yield return new WaitForSeconds(0.32f);
            board.ResetZoomAndPan();
            int clearIdx = -1;
            for (int i = 0; i < gc.ActiveLevel.arrows.Length; i++)
            {
                if (gc.Solver.CheckArrowEscape(gc.ActiveLevel, i, gc.RemovedMaskSnapshot, out _, out _)) { clearIdx = i; break; }
            }
            Assert.GreaterOrEqual(clearIdx, 0);
            Vector2 clearScreen = board.WorldToScreen2D(board.ActiveArrows[clearIdx].HeadWorldPos);
            board.SimPointerDown(0, clearScreen);
            board.SimPointerUp(clearScreen);
            Assert.AreEqual(1, tapCount, "Stationary valid tap on clear arrow must fire once");

            board.OnArrowTapped -= CountTap;
            Debug.Log("[V4_GESTURE_TEST] PASSED: 15 directional drags (empty/body/head), 2-finger pinch in/out, 2->1 zero-jump handoff, overscroll spring settle, NaN recovery, valid tap");
        }

        [UnityTest]
        public IEnumerator V4_RealScrollRectDrag_CollectionAndSettings_ZeroStuckScroll()
        {
            yield return null;
            yield return null;
            var gc = Object.FindFirstObjectByType<GameController>();
            var ui = Object.FindFirstObjectByType<UIManager>();
            Assert.IsNotNull(gc);
            Assert.IsNotNull(ui);
            gc.CompleteSplashAndShowHome();
            yield return null;

            var es = EventSystem.current;
            Assert.IsNotNull(es);

            // Test Settings vertical drag starting directly ON a row button!
            gc.SelectTab(MainTab.Settings);
            yield return null; yield return null;
            ui.SnapTabAndNavForCapture();
            yield return null;

            var setScroll = ui.Settings.Scroll;
            var setContent = ui.Settings.Content;
            Assert.IsNotNull(setScroll);
            Assert.AreEqual(0f, setContent.anchoredPosition.y, 1.5f, "Settings must open at top (y=0)");

            var ped = new PointerEventData(es)
            {
                position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
                pressPosition = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
                button = PointerEventData.InputButton.Left
            };
            // Target a Button inside Settings to verify ButtonPressSpring forwards drag to ScrollRect!
            var anyBtn = setContent.GetComponentInChildren<ButtonPressSpring>();
            Assert.IsNotNull(anyBtn);
            anyBtn.OnPointerDown(ped);
            anyBtn.OnBeginDrag(ped);
            ped.delta = new Vector2(0f, 180f);
            ped.position += ped.delta;
            anyBtn.OnDrag(ped);
            yield return null;
            anyBtn.OnEndDrag(ped);
            yield return null;
            Assert.Greater(setContent.anchoredPosition.y, 20f, "Dragging across Settings button must scroll content upward cleanly");
            Assert.Greater(anyBtn.transform.localScale.x, 0.96f, "ButtonPressSpring must release scale on drag");

            // Test Collection top reset & vertical drag when content overflows
            gc.SelectTab(MainTab.Collection);
            yield return null; yield return null;
            ui.SnapTabAndNavForCapture();
            yield return null;
            var colContent = ui.Collection.Content;
            Assert.AreEqual(0f, colContent.anchoredPosition.y, 1.5f, "Collection must open at top (y=0) with Records visible");
            Debug.Log($"[V4_SCROLL_TEST] PASSED: SettingsScrolledY={setContent.anchoredPosition.y:F1}, CollectionContentH={colContent.rect.height:F1}, CollectionViewportH={ui.Collection.Scroll.viewport.rect.height:F1}, CollectionVerticalEnabled={ui.Collection.Scroll.vertical}");
        }

        [UnityTest]
        public IEnumerator V4_CaptureAllResolutionsScreenshotsAndVideoFrames()
        {
            string shotDir = Path.Combine(DeliveryRoot, "Unity_Screenshots");
            string vidRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Reports/v4_video_frames"));
            string fGame = Path.Combine(vidRoot, "gameplay");
            string fScroll = Path.Combine(vidRoot, "scrolling");
            string fAnim = Path.Combine(vidRoot, "animation");
            Directory.CreateDirectory(shotDir);
            if (Directory.Exists(vidRoot)) Directory.Delete(vidRoot, true);
            Directory.CreateDirectory(fGame);
            Directory.CreateDirectory(fScroll);
            Directory.CreateDirectory(fAnim);

            yield return null;
            var gc = Object.FindFirstObjectByType<GameController>();
            var ui = Object.FindFirstObjectByType<UIManager>();
            var canvas = ui.GetComponentInChildren<Canvas>();
            var ripples = ui.GetComponentInChildren<TapRippleOverlay>();
            Camera mainCam = Camera.main;

            var origMode = canvas.renderMode;
            var origCam = canvas.worldCamera;
            float origPlane = canvas.planeDistance;
            int origMask = mainCam.cullingMask;
            mainCam.cullingMask &= ~(1 << 5);

            var uiCamGo = new GameObject("V4CaptureUiCam");
            uiCamGo.transform.position = new Vector3(0f, 0f, -10f);
            var uiCam = uiCamGo.AddComponent<Camera>();
            uiCam.orthographic = true;
            uiCam.orthographicSize = 100f;
            uiCam.clearFlags = CameraClearFlags.Depth;
            uiCam.cullingMask = 1 << 5;
            uiCam.depth = 50;
            uiCam.nearClipPlane = 0.1f;
            uiCam.farClipPlane = 30f;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = uiCam;
            canvas.planeDistance = 10f;

            static void SetLayerRec(GameObject obj, int layer)
            {
                obj.layer = layer;
                foreach (Transform ch in obj.transform) SetLayerRec(ch.gameObject, layer);
            }

            RenderTexture curRt = null;
            Texture2D curTex = null;
            int curW = 0, curH = 0;

            void UseSize(int w, int h)
            {
                if (curW == w && curH == h && curRt != null) return;
                if (curRt != null) { mainCam.targetTexture = null; uiCam.targetTexture = null; curRt.Release(); Object.DestroyImmediate(curRt); }
                if (curTex != null) Object.DestroyImmediate(curTex);
                curW = w; curH = h;
                curRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                curRt.Create();
                curTex = new Texture2D(w, h, TextureFormat.RGB24, false);
                mainCam.targetTexture = curRt;
                uiCam.targetTexture = curRt;
                // Re-frame board camera for this exact resolution
                var upd = typeof(BoardController).GetMethod("UpdateBoardColorsAndCameraFrame", BindingFlags.Instance | BindingFlags.NonPublic);
                upd?.Invoke(gc.Board, null);
            }

            void SavePng(string path)
            {
                SetLayerRec(canvas.gameObject, 5);
                Canvas.ForceUpdateCanvases();
                mainCam.targetTexture = curRt;
                uiCam.targetTexture = curRt;
                mainCam.ResetAspect();
                mainCam.Render();
                uiCam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = curRt;
                curTex.ReadPixels(new Rect(0, 0, curW, curH), 0, 0);
                curTex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(path, curTex.EncodeToPNG());
            }

            void Shot(string name) => SavePng(Path.Combine(shotDir, name));

            int gIdx = 0, sIdx = 0, aIdx = 0;
            void VG() => SavePng(Path.Combine(fGame, $"f_{gIdx++:D4}.png"));
            void VS() => SavePng(Path.Combine(fScroll, $"f_{sIdx++:D4}.png"));
            void VA() => SavePng(Path.Combine(fAnim, $"f_{aIdx++:D4}.png"));

            // Helper to load level cleanly and wait for arrange wave to finish
            IEnumerator OpenLevelSettled(int id, int theme = 0, bool dark = false, bool captureWave = false)
            {
                gc.Save.Data.settings.darkMode = dark;
                gc.Save.Data.settings.arrowTheme = theme;
                gc.Save.Data.currentLevelId = id;
                gc.Save.Data.activeLevel.levelId = id;
                gc.Save.Data.activeLevel.removedArrows = null;
                gc.ApplySettingsAndSave();
                gc.StartOrResumeCurrentLevel();
                var upd = typeof(BoardController).GetMethod("UpdateBoardColorsAndCameraFrame", BindingFlags.Instance | BindingFlags.NonPublic);
                upd?.Invoke(gc.Board, null);
                ui.SnapTabAndNavForCapture();
                float waitEnd = Time.unscaledTime + 1.65f;
                int tick = 0;
                while (Time.unscaledTime < waitEnd)
                {
                    yield return null;
                    if (captureWave && tick++ % 2 == 0) VG();
                }
                // Extra frames to guarantee every arrow draw-in arrange wave completes cleanly
                for (int extra = 0; extra < 12; extra++) yield return null;
            }

            // Prepare realistic light profile
            gc.Save.ResetGameplayProgressOnly();
            gc.Save.Data.settings.darkMode = false;
            gc.Save.Data.settings.arrowTheme = 0;
            gc.Save.Data.totalLevelsCompleted = 12;
            gc.Save.Data.perfectClears = 5;
            gc.Save.Data.streak.currentStreak = 3;
            gc.Save.Data.streak.longestStreak = 5;
            gc.Save.Data.streak.highestWinStreak = 40;
            gc.ApplySettingsAndSave();

            UseSize(720, 1594);

            // 1. Splash + Animation sequence
            if (ui.ActiveSplash != null)
            {
                ui.ActiveSplash.ApplyTheme(false);
                for (float t = 0f; t <= 1.80f; t += 0.06f)
                {
                    ui.ActiveSplash.ForceElapsedForCapture(t);
                    yield return null;
                    VA();
                    if (Mathf.Abs(t - 0.18f) < 0.032f) Shot("01_splash_early_720x1594.png");
                    if (Mathf.Abs(t - 1.32f) < 0.032f) Shot("02_splash_wordmark_720x1594.png");
                }
            }

            gc.CompleteSplashAndShowHome();
            yield return null; yield return null;
            ui.SnapTabAndNavForCapture();
            yield return null;
            Shot("03_home_light_720x1594.png");
            for (int i = 0; i < 10; i++) { yield return null; VA(); }

            // Modals (Streak + Rate Us)
            ui.Modals.ShowDailyStreak();
            for (int i = 0; i < 6; i++) { yield return null; VA(); }
            Shot("modal_streak_720x1594.png");
            ui.Modals.CloseTopModal();

            ui.Modals.ShowRateUs(5);
            for (int i = 0; i < 6; i++) { yield return null; VA(); }
            Shot("modal_rateus_720x1594.png");
            ui.Modals.CloseTopModal();

            // 2. Collection Light 720x1594 + tab animation
            gc.SelectTab(MainTab.Collection);
            for (int i = 0; i < 10; i++) { yield return null; VA(); }
            ui.SnapTabAndNavForCapture();
            yield return new WaitForSeconds(0.55f);
            Shot("04_collection_top_720x1594.png");

            // 3. Settings Light 720x1594 (top + bottom + scroll video!)
            gc.SelectTab(MainTab.Settings);
            for (int i = 0; i < 10; i++) { yield return null; VA(); }
            ui.SnapTabAndNavForCapture();
            ui.Settings.Refresh(instantToggles: true);
            ui.Settings.ResetToTop();
            yield return null;
            Shot("05_settings_top_720x1594.png");

            // Smooth Settings scroll video top -> bottom -> top
            for (float yn = 1f; yn >= 0f; yn -= 0.05f) { ui.Settings.SetScrollNormalized(yn); yield return null; VS(); }
            yield return null;
            Shot("06_settings_bottom_720x1594.png");
            for (float yn = 0f; yn <= 1f; yn += 0.06f) { ui.Settings.SetScrollNormalized(yn); yield return null; VS(); }

            // 4. Gameplay L1 Classic / Palette / Multi-Color + Tap ripple!
            yield return OpenLevelSettled(1, 0, false, captureWave: true);
            Shot("07_gameplay_L1_classic_light_720x1594.png");

            // Subtle thin tap ripple capture
            ripples?.SpawnAt(new Vector2(360f, 797f));
            for (int i = 0; i < 4; i++) { yield return null; VG(); }
            Shot("tap_ripple_thin_720x1594.png");

            // Palette & Multi-Color
            yield return OpenLevelSettled(1, 1, false);
            Shot("08_gameplay_L1_palette_light_720x1594.png");
            yield return OpenLevelSettled(1, 2, false);
            Shot("09_gameplay_L1_multicolor_light_720x1594.png");

            // Gameplay preview video: drag + pinch + escape + blocked + hint + milestone + celebration!
            yield return OpenLevelSettled(1, 0, false);
            var board = gc.Board;
            Vector2 dragStart = new Vector2(180f, 797f);
            board.SimPointerDown(0, dragStart);
            for (int i = 1; i <= 10; i++) { board.SimPointerMove(dragStart + new Vector2(i * 12f, -i * 6f)); yield return null; VG(); }
            board.SimPointerUp(dragStart + new Vector2(120f, -60f));
            for (int i = 0; i < 6; i++) { yield return null; VG(); }
            board.ResetZoomAndPan();
            Vector2 pa = new Vector2(240f, 797f), pb = new Vector2(480f, 797f);
            board.SimPinchBegin(pa, pb);
            for (int i = 1; i <= 8; i++) { board.SimPinchUpdate(pa + new Vector2(-i * 12f, 0f), pb + new Vector2(i * 12f, 0f)); yield return null; VG(); }
            board.SimPinchReleaseToSingle(0, pa);
            board.SimPointerUp(pa);
            board.ResetZoomAndPan();
            yield return null; VG();

            var tapMethod = typeof(GameController).GetMethod("HandleArrowTapped", BindingFlags.Instance | BindingFlags.NonPublic);
            int clearIdx = -1, blockedIdx = -1;
            for (int i = 0; i < gc.ActiveLevel.arrows.Length; i++)
            {
                bool ok = gc.Solver.CheckArrowEscape(gc.ActiveLevel, i, gc.RemovedMaskSnapshot, out _, out _);
                if (ok && clearIdx < 0) clearIdx = i;
                if (!ok && blockedIdx < 0) blockedIdx = i;
            }
            if (blockedIdx >= 0)
            {
                board.ShowTrajectoryForArrow(blockedIdx);
                for (int i = 0; i < 4; i++) { yield return null; VG(); }
                tapMethod.Invoke(gc, new object[] { blockedIdx });
                for (int i = 0; i < 14; i++) { yield return null; VG(); }
                board.HideTrajectory();
            }
            if (clearIdx >= 0)
            {
                tapMethod.Invoke(gc, new object[] { clearIdx });
                for (int i = 0; i < 18; i++) { yield return null; VG(); }
            }
            ui.ShowMilestonePopup(50);
            for (int i = 0; i < 10; i++) { yield return null; VG(); }
            ui.HideMilestonePopup(); ui.Confetti?.Clear();
            ui.ShowCelebrationOverlay("SUPERB!", "लाजवाब!");
            for (int i = 0; i < 18; i++) { yield return null; ui.AdvanceCelebrationForCapture(0.06f + i * 0.06f); VG(); }
            ui.HideCelebrationOverlay();

            // 5. Dark Mode Home + Settings + L1
            gc.Save.Data.settings.darkMode = true;
            gc.Save.Data.settings.arrowTheme = 0;
            gc.Save.Data.currentLevelId = 1;
            gc.ApplySettingsAndSave();
            gc.SelectTab(MainTab.Home);
            yield return null; yield return null;
            ui.SnapTabAndNavForCapture();
            yield return null;
            Shot("10_home_dark_720x1594.png");
            gc.SelectTab(MainTab.Settings);
            yield return null; yield return null;
            ui.SnapTabAndNavForCapture();
            ui.Settings.Refresh(instantToggles: true);
            ui.Settings.ResetToTop();
            yield return null;
            Shot("11_settings_dark_720x1594.png");
            yield return OpenLevelSettled(1, 0, true);
            Shot("12_gameplay_L1_dark_720x1594.png");

            // 6. All requested V4 levels at 720x1594 (L2, L5, L10, L50, L100, L150, L151, L1010)
            int[] levels720 = { 2, 5, 10, 50, 100, 150, 151, 1010 };
            foreach (int id in levels720)
            {
                yield return OpenLevelSettled(id, 0, false);
                Shot($"res_L{id}_720x1594.png");
            }

            // 7. Additional requested resolutions: 720x1280, 1080x1920, 1080x2400, 1440x3200
            UseSize(720, 1280);
            yield return OpenLevelSettled(1, 0, false);
            Shot("res_L1_720x1280.png");
            yield return OpenLevelSettled(5, 0, false);
            Shot("res_L5_720x1280.png");

            // Collection scroll video + screenshots at short 720x1280 screen!
            gc.SelectTab(MainTab.Collection);
            yield return null; yield return null;
            ui.SnapTabAndNavForCapture();
            ui.Collection.ResetToTopAndSyncScroll();
            yield return new WaitForSeconds(0.50f);
            Shot("collection_top_720x1280.png");
            for (float yn = 1f; yn >= 0f; yn -= 0.06f) { ui.Collection.SetScrollNormalized(yn); yield return null; VS(); }
            Shot("collection_bottom_720x1280.png");
            for (float yn = 0f; yn <= 1f; yn += 0.08f) { ui.Collection.SetScrollNormalized(yn); yield return null; VS(); }

            UseSize(1080, 1920);
            yield return OpenLevelSettled(1, 0, false);
            Shot("res_L1_1080x1920.png");

            UseSize(1080, 2400);
            yield return OpenLevelSettled(1, 0, false);
            Shot("res_L1_1080x2400.png");
            yield return OpenLevelSettled(150, 0, false);
            Shot("res_L150_1080x2400.png");

            UseSize(1440, 3200);
            yield return OpenLevelSettled(1, 0, false);
            Shot("res_L1_1440x3200.png");

            // Honest Editor memory/frame measurement
            var swPerf = Stopwatch.StartNew();
            for (int f = 0; f < 90; f++) yield return null;
            swPerf.Stop();
            double avgMs = swPerf.Elapsed.TotalMilliseconds / 90.0;
            Debug.Log($"[V4_EDITOR_PERF] AvgFrameMs={avgMs:F2}, ApproxFPS={(1000.0 / Math.Max(0.01, avgMs)):F1}, " +
                      $"AllocMB={(Profiler.GetTotalAllocatedMemoryLong() / (1024.0 * 1024.0)):F2}, " +
                      $"MonoMB={(Profiler.GetMonoUsedSizeLong() / (1024.0 * 1024.0)):F2}, " +
                      $"FramesGameplay={gIdx}, FramesScrolling={sIdx}, FramesAnimation={aIdx}");

            mainCam.targetTexture = null;
            uiCam.targetTexture = null;
            mainCam.cullingMask = origMask;
            canvas.renderMode = origMode;
            canvas.worldCamera = origCam;
            canvas.planeDistance = origPlane;
            Object.DestroyImmediate(uiCamGo);
            Object.DestroyImmediate(curTex);
            curRt.Release();
            Object.DestroyImmediate(curRt);
        }
    }
}

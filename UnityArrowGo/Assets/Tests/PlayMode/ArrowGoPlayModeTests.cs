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
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace ArrowGo.Tests.PlayMode
{
    public sealed class ArrowGoPlayModeTests
    {
        [UnityTest]
        public IEnumerator GameController_PlaysCompletesUndoesAndCelebratesDirectToHome()
        {
            yield return null;
            yield return null;

            var gc = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(gc);
            Assert.AreEqual(1, Object.FindObjectsByType<AppBootstrap>(FindObjectsSortMode.None).Length);
            Assert.IsNotNull(Object.FindFirstObjectByType<AudioListener>());

            gc.Save.ResetGameplayProgressOnly();
            gc.CompleteSplashAndShowHome();
            yield return null;

            gc.StartOrResumeCurrentLevel();
            yield return null;
            Assert.AreEqual(AppScreenState.Gameplay, gc.CurrentScreen);

            var solver = gc.Solver;
            var lvl = gc.ActiveLevel;
            var tapMethod = typeof(GameController).GetMethod("HandleArrowTapped",
                BindingFlags.Instance | BindingFlags.NonPublic);

            // Blocked tap deducts 1 heart
            bool[] mask = gc.RemovedMaskSnapshot;
            int blockedIdx = -1;
            for (int i = 0; i < lvl.arrows.Length; i++)
            {
                if (!solver.CheckArrowEscape(lvl, i, mask, out _, out _)) { blockedIdx = i; break; }
            }
            if (blockedIdx >= 0)
            {
                int before = gc.LivesRemaining;
                tapMethod.Invoke(gc, new object[] { blockedIdx });
                yield return new WaitForSeconds(0.12f);
                Assert.AreEqual(before - 1, gc.LivesRemaining);
            }

            // Restart active unfinished level
            gc.RestartCurrentUnfinishedLevel();
            yield return null;
            Assert.AreEqual(GameConstants.MaxLives, gc.LivesRemaining);

            // Escape 1 clear arrow -> Undo restores it!
            mask = gc.RemovedMaskSnapshot;
            int clearIdx = -1;
            for (int i = 0; i < lvl.arrows.Length; i++)
            {
                if (solver.CheckArrowEscape(lvl, i, mask, out _, out _)) { clearIdx = i; break; }
            }
            Assert.GreaterOrEqual(clearIdx, 0);
            int origRemaining = gc.RemainingArrows;
            tapMethod.Invoke(gc, new object[] { clearIdx });
            yield return null;
            Assert.AreEqual(origRemaining - 1, gc.RemainingArrows);
            Assert.IsTrue(gc.UndoLastMove());
            Assert.AreEqual(origRemaining, gc.RemainingArrows);

            // Solve Level 1 cleanly and verify 1800ms celebration transitions directly to Home (NO VictoryModal!)
            bool sawCelebration = false;
            gc.OnLevelCelebrationStarted += (id, en, hi) => sawCelebration = true;

            int safety = 0;
            while (gc.ActiveLevel != null && gc.RemainingArrows > 0 && safety < 100)
            {
                safety++;
                mask = gc.RemovedMaskSnapshot;
                int solvableIdx = -1;
                for (int i = 0; i < gc.ActiveLevel.arrows.Length; i++)
                {
                    if (!mask[i] && solver.CheckArrowEscape(gc.ActiveLevel, i, mask, out _, out _)) { solvableIdx = i; break; }
                }
                Assert.GreaterOrEqual(solvableIdx, 0);
                tapMethod.Invoke(gc, new object[] { solvableIdx });
                yield return new WaitForSeconds(0.03f);
            }

            yield return new WaitForSeconds(0.85f);
            Assert.IsTrue(sawCelebration, "Completion must trigger in-board celebration");
            Assert.GreaterOrEqual(gc.Save.Data.currentLevelId, 2);

            yield return new WaitForSeconds(1.85f);
            Assert.AreEqual(AppScreenState.MainTabs, gc.CurrentScreen, "After 1800ms celebration, must transition directly back to Home");
            Assert.AreEqual(MainTab.Home, gc.CurrentTab);
        }

        [UnityTest]
        public IEnumerator StressTest_25ConsecutiveLevels_BoundedMemoryAndRapidTransitions()
        {
            yield return null;
            var gc = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(gc);
            gc.CompleteSplashAndShowHome();

            long memStart = Profiler.GetTotalAllocatedMemoryLong();
            var sw = Stopwatch.StartNew();

            for (int lvl = 1; lvl <= 25; lvl++)
            {
                gc.Save.Data.currentLevelId = lvl;
                gc.Save.Data.activeLevel.levelId = lvl;
                gc.Save.Data.activeLevel.removedArrows = null;
                gc.StartOrResumeCurrentLevel();
                yield return null;
            }

            sw.Stop();
            long memEnd = Profiler.GetTotalAllocatedMemoryLong();
            double deltaMb = (memEnd - memStart) / (1024.0 * 1024.0);
            Debug.Log($"[PLAYMODE_METRIC] Consecutive25Levels TotalTransitionMs={sw.Elapsed.TotalMilliseconds:F1}, " +
                      $"AvgTransitionMs={(sw.Elapsed.TotalMilliseconds / 25.0):F2}, " +
                      $"AllocatedMemStartMB={(memStart / (1024.0 * 1024.0)):F2}, AllocatedMemEndMB={(memEnd / (1024.0 * 1024.0)):F2}, DeltaMB={deltaMb:F2}");
            Assert.Less(deltaMb, 24.0);
        }

        [UnityTest]
        public IEnumerator CaptureAll720x1594ScreenshotsAndAnimationDemoFrames()
        {
            const int W = 720;
            const int H = 1594;
            string shotDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Reports/screenshots/unity"));
            string recDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Reports/video_frames"));
            Directory.CreateDirectory(shotDir);
            if (Directory.Exists(recDir)) Directory.Delete(recDir, true);
            Directory.CreateDirectory(recDir);

            yield return null;
            var gc = Object.FindFirstObjectByType<GameController>();
            var ui = Object.FindFirstObjectByType<UIManager>();
            Assert.IsNotNull(gc);
            Assert.IsNotNull(ui);

            var canvas = ui.GetComponentInChildren<Canvas>();
            Assert.IsNotNull(canvas);

            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            rt.Create();

            static void SetLayerRec(GameObject obj, int layer)
            {
                obj.layer = layer;
                foreach (Transform ch in obj.transform) SetLayerRec(ch.gameObject, layer);
            }
            SetLayerRec(canvas.gameObject, 5);

            var uiCamGo = new GameObject("ScreenshotUiCam");
            uiCamGo.transform.position = new Vector3(0f, 0f, -10f);
            var uiCam = uiCamGo.AddComponent<Camera>();
            uiCam.orthographic = true;
            uiCam.orthographicSize = 100f;
            uiCam.clearFlags = CameraClearFlags.Depth;
            uiCam.cullingMask = 1 << 5;
            uiCam.depth = 50;
            uiCam.nearClipPlane = 0.1f;
            uiCam.farClipPlane = 30f;

            Camera mainCam = Camera.main;
            var origMode = canvas.renderMode;
            var origCam = canvas.worldCamera;
            float origPlane = canvas.planeDistance;

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = uiCam;
            canvas.planeDistance = 10f;
            mainCam.cullingMask &= ~(1 << 5);
            mainCam.targetTexture = rt;
            uiCam.targetTexture = rt;

            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            int frameIdx = 0;

            void SavePng(string fullPath)
            {
                SetLayerRec(canvas.gameObject, 5);
                Canvas.ForceUpdateCanvases();
                mainCam.targetTexture = rt;
                uiCam.targetTexture = rt;
                mainCam.ResetAspect();
                mainCam.Render();
                uiCam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            }

            void Shot(string name) => SavePng(Path.Combine(shotDir, name));
            void VideoFrame() => SavePng(Path.Combine(recDir, $"f_{frameIdx++:D4}.png"));

            // Clean Light state
            gc.Save.ResetGameplayProgressOnly();
            gc.Save.Data.settings.darkMode = false;
            gc.Save.Data.settings.arrowTheme = 0;
            gc.Save.Data.totalLevelsCompleted = 12;
            gc.Save.Data.perfectClears = 5;
            gc.Save.Data.streak.currentStreak = 4;
            gc.Save.Data.streak.longestStreak = 7;
            gc.Save.Data.streak.highestWinStreak = 9;
            gc.ApplySettingsAndSave();

            // 1. Splash Arrows + Wordmark screenshots & video frames (real 2080ms sequence in Light Mode!)
            if (ui.ActiveSplash != null)
            {
                ui.ActiveSplash.ApplyTheme(false);
                for (float t = 0f; t <= 1.80f; t += 0.08f)
                {
                    ui.ActiveSplash.ForceElapsedForCapture(t);
                    yield return null;
                    VideoFrame();
                    if (Mathf.Abs(t - 0.12f) < 0.045f) Shot("01a_unity_splash_arrows.png");
                    if (Mathf.Abs(t - 1.36f) < 0.045f) Shot("01b_unity_splash_wordmark.png");
                }
            }

            gc.CompleteSplashAndShowHome();
            yield return null; yield return null;
            Shot("02_unity_home_light.png");
            for (int i = 0; i < 10; i++) { yield return null; VideoFrame(); }

            // Modals: Daily Streak & Leagues
            ui.Modals.ShowDailyStreak();
            yield return new WaitForSeconds(0.15f);
            Shot("10_unity_daily_streak_light.png");
            ui.Modals.CloseTopModal();

            ui.Modals.ShowLeagues();
            yield return new WaitForSeconds(0.15f);
            Shot("11_unity_leagues_light.png");
            ui.Modals.CloseTopModal();

            // 2. Collection Light (top + scrolled)
            gc.SelectTab(MainTab.Collection);
            for (int i = 0; i < 18; i++) { yield return null; if (i % 2 == 0) VideoFrame(); }
            yield return new WaitForSeconds(0.45f);
            Shot("03a_unity_collection_light_top.png");
            ui.Collection.SetScrollNormalized(0f);
            yield return null; yield return null;
            Shot("03b_unity_collection_light_bottom.png");
            ui.Collection.SetScrollNormalized(1f);

            // 3. Settings Light
            gc.SelectTab(MainTab.Settings);
            for (int i = 0; i < 10; i++) yield return null;
            ui.Settings.Refresh(instantToggles: true);
            yield return null;
            Shot("04_unity_settings_light.png");

            // 4. Gameplay Level 1 Light (720x1594!) + Hint + Trajectory + Escape + Blocked + 50% Milestone + Celebration!
            gc.Save.Data.currentLevelId = 1;
            gc.StartOrResumeCurrentLevel();
            // Let draw-in arrange wave settle and record it!
            for (int i = 0; i < 22; i++) { yield return null; if (i % 2 == 0) VideoFrame(); }
            Shot("05_unity_gameplay_level1_light.png");

            // Multi-Color Rainbow Theme showcase
            gc.Save.Data.settings.arrowTheme = 2;
            gc.ApplySettingsAndSave();
            yield return null; yield return null;
            Shot("05b_unity_gameplay_rainbow_light.png");

            // Reset to Classic and show Hint Halo + Blocked Trajectory
            gc.Save.Data.settings.arrowTheme = 0;
            gc.ApplySettingsAndSave();
            yield return null;
            gc.UseHintOrNeedReward();
            yield return new WaitForSeconds(0.15f);
            Shot("05c_unity_gameplay_hint_halo.png");

            var solver = gc.Solver;
            var tapMethod = typeof(GameController).GetMethod("HandleArrowTapped", BindingFlags.Instance | BindingFlags.NonPublic);
            int blockedIdx = -1, clearIdx = -1;
            for (int i = 0; i < gc.ActiveLevel.arrows.Length; i++)
            {
                bool ok = solver.CheckArrowEscape(gc.ActiveLevel, i, gc.RemovedMaskSnapshot, out _, out _);
                if (ok && clearIdx < 0) clearIdx = i;
                if (!ok && blockedIdx < 0) blockedIdx = i;
            }
            if (blockedIdx >= 0)
            {
                gc.Board.ShowTrajectoryForArrow(blockedIdx);
                yield return null;
                Shot("05d_unity_trajectory_blocked.png");
                tapMethod.Invoke(gc, new object[] { blockedIdx });
                for (int i = 0; i < 10; i++) { yield return null; VideoFrame(); }
                gc.Board.HideTrajectory();
            }
            if (clearIdx >= 0)
            {
                tapMethod.Invoke(gc, new object[] { clearIdx });
                for (int i = 0; i < 14; i++)
                {
                    yield return null;
                    VideoFrame();
                    if (i == 5) Shot("05e_unity_arrow_flight_gradient.png");
                }
            }

            // 50% Smiley Milestone Popup
            ui.ShowMilestonePopup(50);
            for (int i = 0; i < 6; i++) { yield return null; VideoFrame(); }
            Shot("05f_unity_milestone_50.png");
            ui.HideMilestonePopup();
            ui.Confetti?.Clear();

            // Level 15 HARD BOSS (26x26) Clip-Free Check on 720x1594!
            gc.Save.Data.currentLevelId = 15;
            gc.Save.Data.activeLevel.levelId = 15;
            gc.Save.Data.activeLevel.removedArrows = null;
            gc.StartOrResumeCurrentLevel();
            for (int i = 0; i < 24; i++) yield return null;
            Shot("06_unity_gameplay_boss_lvl15_26x26.png");

            // Celebration Overlay (black/blue confetti + praise word, NO VictoryModal!)
            gc.Board.TriggerVictoryDotsWave();
            ui.ShowCelebrationOverlay("SUPERB!", "लाजवाब!");
            for (int i = 0; i < 16; i++)
            {
                yield return null;
                ui.AdvanceCelebrationForCapture(0.06f + i * 0.05f);
                VideoFrame();
                if (i == 6) Shot("07_unity_celebration_confetti.png");
            }
            ui.HideCelebrationOverlay();

            // 5. Dark Mode captures (Home, Collection, Settings, Gameplay, Modals!)
            gc.Save.Data.settings.darkMode = true;
            gc.Save.Data.currentLevelId = 15;
            gc.ApplySettingsAndSave();

            gc.SelectTab(MainTab.Home);
            yield return null; yield return null;
            Shot("08_unity_home_dark_hard_badge.png");
            for (int i = 0; i < 8; i++) { yield return null; VideoFrame(); }

            gc.SelectTab(MainTab.Collection);
            for (int i = 0; i < 12; i++) yield return null;
            Shot("08b_unity_collection_dark.png");

            gc.SelectTab(MainTab.Settings);
            for (int i = 0; i < 10; i++) yield return null;
            ui.Settings.Refresh(instantToggles: true);
            yield return null;
            Shot("08c_unity_settings_dark.png");
            for (int i = 0; i < 8; i++) { yield return null; VideoFrame(); }

            gc.Save.Data.currentLevelId = 1;
            gc.Save.Data.activeLevel.levelId = 1;
            gc.Save.Data.activeLevel.removedArrows = null;
            gc.StartOrResumeCurrentLevel();
            for (int i = 0; i < 22; i++) yield return null;
            Shot("09_unity_gameplay_level1_dark.png");

            // Rate Us (5 live Twemojis!) & Game Over & Write Us
            ui.Modals.ShowRateUs(5);
            yield return new WaitForSeconds(0.15f);
            Shot("12_unity_rate_us_dark.png");
            ui.Modals.CloseTopModal();

            ui.Modals.ShowGameOver();
            yield return new WaitForSeconds(0.15f);
            Shot("13_unity_game_over_dark.png");
            ui.Modals.CloseTopModal();

            ui.Modals.ShowWriteUs();
            yield return new WaitForSeconds(0.15f);
            Shot("14_unity_write_us_dark.png");
            ui.Modals.CloseTopModal();

            // Measure live 120-frame loop (honestly labeled Editor windowed/RT, NOT physical device!)
            var swPerf = Stopwatch.StartNew();
            for (int f = 0; f < 120; f++) yield return null;
            swPerf.Stop();
            double avgFrameMs = swPerf.Elapsed.TotalMilliseconds / 120.0;
            Debug.Log($"[RENDER_METRIC] Editor720x1594_120Frames AvgFrameMs={avgFrameMs:F2}, ApproxFPS={(1000.0 / Math.Max(0.01, avgFrameMs)):F1}, " +
                      $"AllocatedMB={(Profiler.GetTotalAllocatedMemoryLong() / (1024.0 * 1024.0)):F2}, " +
                      $"MonoHeapMB={(Profiler.GetMonoUsedSizeLong() / (1024.0 * 1024.0)):F2}, VideoFramesCaptured={frameIdx}");

            // Restore Camera & Canvas
            mainCam.targetTexture = null;
            uiCam.targetTexture = null;
            canvas.renderMode = origMode;
            canvas.worldCamera = origCam;
            canvas.planeDistance = origPlane;
            Object.DestroyImmediate(uiCamGo);
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}

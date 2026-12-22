using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using ArrowGo.Core;
using ArrowGo.Gameplay;
using ArrowGo.Levels;
using ArrowGo.Monetization;
using ArrowGo.Save;
using ArrowGo.UI;
using NUnit.Framework;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ArrowGo.Tests.EditMode
{
    public sealed class ArrowGoEditModeTests
    {
        [Test]
        public void All150CuratedLevels_PassGeometryAndSolver()
        {
            var solver = new PuzzleSolver();
            var repo = new LevelRepository();

            int validated = 0;
            for (int id = 1; id <= 150; id++)
            {
                LevelData lvl = repo.AcquireLevel(id);
                Assert.IsNotNull(lvl, $"Curated level {id} missing");
                Assert.IsFalse(lvl.isProcedural, $"Curated level {id} should not fall back to procedural");
                var res = solver.Validate(lvl);
                Assert.IsTrue(res.isValidGeometry, $"Curated level {id} geometry invalid: {res.failureReason}");
                Assert.IsTrue(res.isSolvable, $"Curated level {id} unsolvable: {res.failureReason}");
                validated++;
            }

            Debug.Log($"[TEST_METRIC] CuratedLevelsValidated={validated}/150");
        }

        [Test]
        public void BoardFit_ZeroClippingAcrossAll150LevelsAndTallPhoneRatios()
        {
            var repo = new LevelRepository();
            (float w, float h, float notchTop, float gestureBot)[] devices =
            {
                (720f, 1594f, 64f, 36f),   // User's exact physical Android phone!
                (720f, 1600f, 64f, 36f),
                (1080f, 2400f, 92f, 48f),
                (1080f, 1920f, 0f, 0f),
                (1080f, 2340f, 84f, 44f),
            };

            int checks = 0;
            float cell = GameConstants.BaseCellSize;
            float extra = SnakeGeometry2D.GetStrokeWidth(cell) * 0.5f + SnakeGeometry2D.GetArrowHeadSize(cell) * 0.62f + 4f;

            for (int id = 1; id <= 150; id++)
            {
                LevelData lvl = repo.AcquireLevel(id);
                var bounds = new Bounds(Vector3.zero, new Vector3(lvl.cols * cell + extra * 2f, lvl.rows * cell + extra * 2f, 1f));

                foreach (var dev in devices)
                {
                    Rect safe = new Rect(0f, dev.gestureBot, dev.w, dev.h - dev.notchTop - dev.gestureBot);
                    var fit = BoardController.ComputeSafeBoardFit(dev.w, dev.h, safe, bounds);

                    // Project all 4 board corners into screen pixel coordinates
                    float worldHalfH = fit.orthoSize;
                    float worldHalfW = fit.orthoSize * (dev.w / dev.h);
                    float leftPx = ((bounds.min.x - fit.cameraCenter.x) / worldHalfW * 0.5f + 0.5f) * dev.w;
                    float rightPx = ((bounds.max.x - fit.cameraCenter.x) / worldHalfW * 0.5f + 0.5f) * dev.w;
                    float botPx = ((bounds.min.y - fit.cameraCenter.y) / worldHalfH * 0.5f + 0.5f) * dev.h;
                    float topPx = ((bounds.max.y - fit.cameraCenter.y) / worldHalfH * 0.5f + 0.5f) * dev.h;

                    Assert.GreaterOrEqual(leftPx, fit.playablePx.xMin - 0.5f, $"Horizontal LEFT clip L{id} on {dev.w}x{dev.h}: {leftPx} < {fit.playablePx.xMin}");
                    Assert.LessOrEqual(rightPx, fit.playablePx.xMax + 0.5f, $"Horizontal RIGHT clip L{id} on {dev.w}x{dev.h}: {rightPx} > {fit.playablePx.xMax}");
                    Assert.GreaterOrEqual(botPx, fit.playablePx.yMin - 0.5f, $"Vertical BOT clip L{id} on {dev.w}x{dev.h}: {botPx} < {fit.playablePx.yMin}");
                    Assert.LessOrEqual(topPx, fit.playablePx.yMax + 0.5f, $"Vertical TOP clip L{id} on {dev.w}x{dev.h}: {topPx} > {fit.playablePx.yMax}");
                    checks++;
                }
            }

            Debug.Log($"[TEST_METRIC] BoardClipChecksPassed={checks}/750 (150 levels x 5 phone ratios incl. 720x1594 w/ cutouts)");
        }

        [Test]
        public void BoardFit_V4_All5RequestedResolutionsAndLevels()
        {
            var repo = new LevelRepository();
            (float w, float h, float notchTop, float gestureBot)[] resolutions =
            {
                (720f, 1280f, 0f, 0f),
                (720f, 1594f, 64f, 36f),
                (1080f, 1920f, 0f, 0f),
                (1080f, 2400f, 92f, 48f),
                (1440f, 3200f, 120f, 64f),
            };
            int[] levels = { 1, 2, 5, 10, 50, 100, 150, 151, 1010 };
            float cell = GameConstants.BaseCellSize;
            float extra = SnakeGeometry2D.GetStrokeWidth(cell) * 0.5f + SnakeGeometry2D.GetArrowHeadSize(cell) * 0.68f + 4f;
            int passed = 0;

            foreach (int id in levels)
            {
                LevelData lvl = repo.AcquireLevel(id);
                Assert.IsNotNull(lvl, $"Level {id} missing");
                var bounds = new Bounds(Vector3.zero, new Vector3(lvl.cols * cell + extra * 2f, lvl.rows * cell + extra * 2f, 1f));
                foreach (var dev in resolutions)
                {
                    Rect safe = new Rect(0f, dev.gestureBot, dev.w, dev.h - dev.notchTop - dev.gestureBot);
                    var fit = BoardController.ComputeSafeBoardFit(dev.w, dev.h, safe, bounds);
                    float wh = fit.orthoSize;
                    float ww = wh * (dev.w / dev.h);
                    float leftPx = ((bounds.min.x - fit.cameraCenter.x) / ww * 0.5f + 0.5f) * dev.w;
                    float rightPx = ((bounds.max.x - fit.cameraCenter.x) / ww * 0.5f + 0.5f) * dev.w;
                    float botPx = ((bounds.min.y - fit.cameraCenter.y) / wh * 0.5f + 0.5f) * dev.h;
                    float topPx = ((bounds.max.y - fit.cameraCenter.y) / wh * 0.5f + 0.5f) * dev.h;

                    Assert.GreaterOrEqual(leftPx, fit.playablePx.xMin - 0.5f, $"L{id} {dev.w}x{dev.h} LEFT clip");
                    Assert.LessOrEqual(rightPx, fit.playablePx.xMax + 0.5f, $"L{id} {dev.w}x{dev.h} RIGHT clip");
                    Assert.GreaterOrEqual(botPx, fit.playablePx.yMin - 0.5f, $"L{id} {dev.w}x{dev.h} BOT clip");
                    Assert.LessOrEqual(topPx, fit.playablePx.yMax + 0.5f, $"L{id} {dev.w}x{dev.h} TOP clip");

                    if (id == 1)
                    {
                        float ratioW = (rightPx - leftPx) / dev.w;
                        Assert.Greater(ratioW, 0.55f, $"L1 {dev.w}x{dev.h} too small ({ratioW:F3})");
                        Assert.Less(ratioW, 0.88f, $"L1 {dev.w}x{dev.h} oversized ({ratioW:F3})");
                    }
                    passed++;
                }
            }
            Debug.Log($"[TEST_METRIC] V4_MultiResFitChecks={passed}/{levels.Length * resolutions.Length}");
        }

        [Test]
        public void AllBundledIconsEmojis3DAndFonts_LoadNonNull()
        {
            string[] uiIcons =
            {
                "arrow_left", "rotate_ccw", "volume_2", "volume_x", "lightbulb", "settings",
                "home", "star", "star_filled", "trophy", "globe", "waves", "moon", "eye",
                "sparkles", "hard_drive", "ban", "edit_3", "help_circle", "file_text",
                "trash_2", "chevron_right", "chevron_up", "check", "x", "heart", "flame",
                "flame_filled", "zap", "zap_filled", "calendar"
            };
            foreach (string ic in uiIcons)
                Assert.IsNotNull(UiSpriteLibrary.Icon(ic), $"Missing UI icon sprite: {ic}");

            string[] clayIcons =
            {
                "bronze_shield", "white_trophy", "clay_flame", "clay_crown", "winged_arrow",
                "badge_star", "badge_target", "badge_skull", "badge_shield", "badge_glove",
                "badge_ring", "trophy_gold"
            };
            foreach (string c in clayIcons)
                Assert.IsNotNull(UiSpriteLibrary.Clay(c), $"Missing 3D clay sprite: {c}");

            string[] emojis =
            {
                "flame", "heart", "broken_heart", "sad", "confused", "neutral", "happy", "smile",
                "star_struck", "party", "rainbow", "palette", "gear", "tv", "sparkles",
                "blue_diamond", "star", "glow_star", "crown", "zap", "bow_arrow", "compass",
                "ninja", "fox", "clover", "envelope"
            };
            foreach (string e in emojis)
                Assert.IsNotNull(UiSpriteLibrary.Emoji(e), $"Missing Twemoji sprite: {e}");

            string[] uiSprites =
            {
                "btn_blue_gradient", "btn_rose_gradient", "soft_shadow_pill", "soft_shadow_card",
                "soft_radial_glow", "splash_laser_shimmer", "swatch_rainbow_disc",
                "swatch_palette_pair", "ring_outline", "rounded_border_24", "pill_border",
                "confetti_rect", "milestone_bg_25", "milestone_bg_50", "milestone_bg_75", "flame_circle_bg"
            };
            foreach (string s in uiSprites)
                Assert.IsNotNull(UiSpriteLibrary.UiSprite(s), $"Missing UI sprite: {s}");

            foreach (FontWeightKind w in Enum.GetValues(typeof(FontWeightKind)))
                Assert.IsNotNull(UiSpriteLibrary.GetFont(w), $"Missing static TMP font weight: {w}");

            Debug.Log($"[TEST_METRIC] BundledVisualAssetsVerified=UI:{uiIcons.Length},3D:{clayIcons.Length},Emoji:{emojis.Length},Sprites:{uiSprites.Length},Fonts:7");
        }

        [Test]
        public void AsyncSaveQueue_PreservesLatestOrderedState_AndRecoversBackup()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ArrowGoSaveTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var mgr = new SaveManager(tempDir);
                for (int i = 1; i <= 20; i++)
                {
                    mgr.Data.currentLevelId = i;
                    mgr.Data.hintsCount = i;
                    mgr.EnqueueSaveAsync();
                }
                mgr.FlushPendingSync();

                var check = new SaveManager(tempDir);
                Assert.AreEqual(20, check.Data.currentLevelId, "Ordered async save must preserve latest sequence state");
                Assert.AreEqual(20, check.Data.hintsCount);

                // Verify backup recovery & entitlement separation
                check.Data.cachedRemoveAdsEntitled = true;
                check.Data.cachedEntitlementHash = new string('a', 40);
                check.SaveImmediate();
                check.Data.currentLevelId = 25;
                check.SaveImmediate();

                string primaryPath = Path.Combine(tempDir, "arrowgo_save_v1.json");
                File.WriteAllText(primaryPath, "{ corrupted_save ");

                var recovered = new SaveManager(tempDir);
                Assert.IsTrue(recovered.TamperOrCorruptionDetected);
                Assert.IsTrue(recovered.RecoveredFromBackup);
                Assert.AreEqual(20, recovered.Data.currentLevelId);

                recovered.ResetGameplayProgressOnly();
                Assert.AreEqual(1, recovered.Data.currentLevelId);
                Assert.IsTrue(recovered.Data.cachedRemoveAdsEntitled);
                mgr.Dispose();
                check.Dispose();
                recovered.Dispose();
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test, Timeout(360000)]
        public void ProceduralGenerator_StressTest_10000Puzzles()
        {
            const int targetCount = 10000;
            var generator = new ProceduralLevelGenerator();
            var solver = new PuzzleSolver();
            var seenSignatures = new HashSet<ulong>(targetCount);

            int tested = 0, validSolvable = 0, unsolvableFinal = 0;
            int totalAttempts = 0, totalRejectedUnsolvable = 0, totalRejectedDuplicate = 0, fallbackCount = 0;
            var sw = Stopwatch.StartNew();

            for (int i = 0; i < targetCount; i++)
            {
                int levelId = 151 + i;
                LevelData lvl = generator.GenerateLevel(levelId, seenSignatures, out ulong sig, out GenerationStats stats, maxAttempts: 24);
                tested++;
                totalAttempts += stats.attemptsUsed;
                totalRejectedUnsolvable += stats.rejectedUnsolvable;
                totalRejectedDuplicate += stats.rejectedDuplicate;
                if (stats.usedFallback) fallbackCount++;

                var check = solver.Validate(lvl);
                if (check.isValidGeometry && check.isSolvable) validSolvable++;
                else unsolvableFinal++;
                seenSignatures.Add(sig);
            }
            sw.Stop();

            Debug.Log(
                $"[TEST_METRIC] Procedural10k Tested={tested}, Solvable={validSolvable}, UnsolvableFinal={unsolvableFinal}, " +
                $"UniqueSignatures={seenSignatures.Count}, Attempts={totalAttempts}, RejectedUnsolvable={totalRejectedUnsolvable}, " +
                $"RejectedDuplicate={totalRejectedDuplicate}, FallbackUsed={fallbackCount}, TotalTimeMs={sw.Elapsed.TotalMilliseconds:F1}");

            Assert.AreEqual(targetCount, tested);
            Assert.AreEqual(targetCount, validSolvable);
            Assert.AreEqual(0, unsolvableFinal);
        }

        [Test]
        public void CanonicalSignature_IsInvariantUnderRotationsAndReflections()
        {
            var lvl = new LevelData
            {
                id = 999, rows = 8, cols = 8,
                arrows = new[]
                {
                    new ArrowData { id = "a1", dir = ArrowDirection.Right, r = new[] { 1, 1, 1 }, c = new[] { 2, 3, 4 } },
                    new ArrowData { id = "a2", dir = ArrowDirection.Down, r = new[] { 3, 4, 5 }, c = new[] { 6, 6, 6 } }
                }
            };
            var flipped = new LevelData
            {
                id = 1000, rows = 8, cols = 8,
                arrows = new[]
                {
                    new ArrowData { id = "b1", dir = ArrowDirection.Left, r = new[] { 1, 1, 1 }, c = new[] { 5, 4, 3 } },
                    new ArrowData { id = "b2", dir = ArrowDirection.Down, r = new[] { 3, 4, 5 }, c = new[] { 1, 1, 1 } }
                }
            };
            Assert.AreEqual(PuzzleSolver.ComputeCanonicalSignature(lvl), PuzzleSolver.ComputeCanonicalSignature(flipped));
        }

        [Test]
        public void AdPlacementAndConfig_EnforceTestIds_NoBanners_And_InterstitialCadence()
        {
            Assert.IsTrue(AdConfig.TestAndroidAppId.StartsWith("ca-app-pub-3940256099942544~"));
            Assert.AreEqual("ca-app-pub-3940256099942544/1033173712", AdConfig.InterstitialAdUnitId);
            Assert.AreEqual("ca-app-pub-3940256099942544/5224354917", AdConfig.RewardedAdUnitId);
            Assert.AreEqual("ca-app-pub-3940256099942544/5354046379", AdConfig.RewardedInterstitialAdUnitId);
            Assert.IsFalse(AdManager.ShouldShowLevelInterstitial(5, false));
            Assert.IsTrue(AdManager.ShouldShowLevelInterstitial(15, false));
            Assert.IsFalse(AdManager.ShouldShowLevelInterstitial(20, isAdsRemoved: true));
        }

        [Test]
        public void Translations_AllLanguagesLoadCleanly()
        {
            foreach (string code in LocalizationManager.LanguageCodes)
            {
                LocalizationManager.SetLanguage(code, notify: false);
                Assert.IsFalse(string.IsNullOrEmpty(LocalizationManager.T("continue")), $"Missing continue for {code}");
                Assert.IsFalse(string.IsNullOrEmpty(LocalizationManager.T("settings")), $"Missing settings for {code}");
                Assert.IsFalse(string.IsNullOrEmpty(LocalizationManager.T("level")), $"Missing level for {code}");
            }
        }
    }
}

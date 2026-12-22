# Test Results (v2 — 2026-12-20)

## Environment Note
- **Unity Editor:** `6000.3.19f1` (Windows 11 x64, 16 GB RAM)
- **Connected Android Physical Devices (`adb devices`):** **0** (all physical-device checks are honestly marked **`UNVERIFIED`**)

## EditMode Automated Tests (`editmode_v2.xml`) — 8 / 8 PASSED (`113.29s`)

| Test | Result | Evidence |
|---|---|---|
| `All150CuratedLevels_PassGeometryAndSolver` | PASS | `CuratedLevelsValidated=150/150` |
| `BoardFit_ZeroClippingAcrossAll150LevelsAndTallPhoneRatios` | PASS | `BoardClipChecksPassed=750/750` (150 levels × `720×1594`, `720×1600`, `1080×2400`, `1080×1920`, `1080×2340` w/ cutouts) |
| `AllBundledIconsEmojis3DAndFonts_LoadNonNull` | PASS | `UI:31, 3D:12, Emoji:26, Sprites:16, Fonts:7` all loaded non-null |
| `AsyncSaveQueue_PreservesLatestOrderedState_AndRecoversBackup` | PASS | Ordered sequence `1..20` persisted cleanly; corrupt primary recovered from `.bak`; entitlement cache preserved across reset |
| `ProceduralGenerator_StressTest_10000Puzzles` | PASS | `Tested=10000, Solvable=10000, UnsolvableFinal=0, UniqueSignatures=10000, FallbackUsed=0, TotalTimeMs=110492.9` |
| `CanonicalSignature_IsInvariantUnderRotationsAndReflections` | PASS | D4 symmetry hash matched |
| `AdPlacementAndConfig_EnforceTestIds_NoBanners_And_InterstitialCadence` | PASS | Google official test IDs only; interstitial cadence `>=15 && %5==0` |
| `Translations_AllLanguagesLoadCleanly` | PASS | All 6 languages (`en`, `hi`, `es`, `fr`, `de`, `ja`) verified |

## PlayMode Automated Tests (`playmode_final.xml`) — 3 / 3 PASSED (`14.5s`)

| Test | Result | Evidence |
|---|---|---|
| `GameController_PlaysCompletesUndoesAndCelebratesDirectToHome` | PASS | Blocked tap loses 1 life, restart restores, active-level Undo restores escaped arrow, Level 1 solve triggers in-board celebration (no `VictoryModal`) and returns directly to Home after `1800ms` |
| `StressTest_25ConsecutiveLevels_BoundedMemoryAndRapidTransitions` | PASS | `TotalTransitionMs=206.0, AvgTransitionMs=8.24, AllocatedMemStartMB=151.41, AllocatedMemEndMB=151.91, DeltaMB=0.50` |
| `CaptureAll720x1594ScreenshotsAndAnimationDemoFrames` | PASS | 17 PNG screenshots (`720×1594`) + 115 frames encoded into `Reports/unity_gameplay_demo.mp4` (`423,123 B`); `Editor720x1594_120Frames AvgFrameMs=8.27, ApproxFPS=120.9, AllocatedMB=154.16, MonoHeapMB=19.81` |

## APK / Binary Verification

| Check | Result |
|---|---|
| `BuildTestingApkArm64` | PASS (`35,987,051 B`, 0 errors, 15 warnings) |
| `BuildReleaseAab` | PASS (`35,733,821 B`, 0 errors, 2 warnings, **unsigned**) |
| `aapt2 dump xmltree` launcher check | PASS (`com.unity3d.player.UnityPlayerGameActivity`, `exported=true`, `MAIN`, `LAUNCHER`, `unityplayer.UnityActivity`, `android.app.lib_name`, `com.arrowgo.puzzle`) |
| `zipalign -c -P 16 4` | PASS (ExitCode `0`) |

## Physical Android Device Checks — `UNVERIFIED`

Because `adb devices` returned **0 devices**, the following remain **`UNVERIFIED`** on real hardware:
- App drawer icon visibility & cold launch on physical phone
- Real-device FPS, frame pacing, RAM, CPU/GPU, battery, thermals
- Multi-touch pinch-to-zoom & pan feel on capacitive screen
- Physical speaker SFX latency & Android `VibrationEffect` haptics
- Live AdMob test-ad fill & UMP consent flow on network
- Google Play Billing `remove_ads` test purchase & restore (requires Play Console setup & licensed test account)

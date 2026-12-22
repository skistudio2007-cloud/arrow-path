# Changed Files Log (Unity Migration Correction v2)

Original React/Capacitor project (`src/`, `android/`) and `c:\Users\skirf\Downloads\arrow-path-backup-original\` were **NOT modified**.

## New Assets (`UnityArrowGo/Assets/Resources/`)
- `Icons/UI/*.png` — 41 Lucide UI icons (ISC, `LICENSE_LUCIDE.md`)
- `Icons/3D/*.png` — 12 ThreeDIcons 3D clay sprites + `trophy_gold.png`
- `Emoji/*.png` — 28 Twemoji v15.1.0 sprites (CC-BY 4.0, `LICENSE_TWEMOJI.md`)
- `Sprites/*.png` — 18 UI gradient, shadow, border, swatch, milestone, and flame-circle sprites
- `Fonts/Cinzel-SemiBold.ttf`, `Cinzel-Bold.ttf`, `Outfit-Medium.ttf`, `Outfit-SemiBold.ttf`, `Outfit-Bold.ttf`, `Outfit-ExtraBold.ttf`, `Outfit-Black.ttf` (static weights; removed orphaned variable `Cinzel.ttf.meta` & `Outfit.ttf.meta`)
- `Audio/sfx_keyboard_ok.wav`, `sfx_keyboard_blocked.wav`, `sfx_yay.wav`

## New C# Scripts (`UnityArrowGo/Assets/Scripts/UI/`)
- `UiSpriteLibrary.cs` — cached offline loader for icons, 3D clay, Twemoji, UI sprites, and 7 static TTF `TMP_FontAsset`s (+ Devanagari/CJK fallback)
- `TapRippleOverlay.cs` — 6-pooled GPU tap ripple (`0.32 → 1.45` over `300ms`)
- `AnimatedToggleSwitch.cs` — `48×28` animated pill toggle switch (replaces `"ON"/"OFF"` text buttons)
- `ConfettiSystem.cs` — zero-GC pooled Canvas confetti (black/blue celebration + milestone micro-confetti)
- `CollectionView.cs` — full 3-column illustrated 3D clay Records, Milestones & Trophies (Light & Dark)

## Modified Configuration & Core Scripts
- `Assets/Plugins/Android/AndroidManifest.xml` — added `<supports-screens>`, `android:label`, `android:icon`, exported `com.unity3d.player.UnityPlayerGameActivity` with `MAIN` + `LAUNCHER`, `unityplayer.UnityActivity=true`, `android.app.lib_name=game`
- `Assets/Editor/ArrowGoProjectBuilder.cs` — added `ConfigureUiSpriteImports()` with 9-slice borders & fixed manifest writer
- `Assets/Scripts/Audio/AudioHapticsManager.cs` — added `KeyboardOk`, `KeyboardBlocked`, `Yay` clips + `PlayKeyboardSound()` & `PlayYay()`
- `Assets/Scripts/Save/SaveManager.cs` — ordered single-writer async save queue (`EnqueueSaveAsync`, monotonic sequence ID, main-thread cached HMAC key, `FlushPendingSync()`)
- `Assets/Scripts/Core/GameModels.cs` — 8 `FLIGHT_PALETTES`, 5 rainbow `GRADIENT_PALETTES`, 10-color `MULTICOLOR_PALETTE`, `IsHardBossLevel`, `GetArrowStablePaletteIndex`, `GetArrowFlightPalette`
- `Assets/Scripts/Core/SnakeGeometry2D.cs` — multi-stop arc-length vertex gradients, halo glow pass, arrowhead scale pop, blocker dot marker
- `Assets/Scripts/Core/ArrowVisual.cs` — domino draw-in wave, dynamic 3-stop flight gradient (no early fade), `460ms` elastic recoil + scale squash, pulsing blue hint halo, `ComputeVisualBounds()`, `ReappearForUndo()`
- `Assets/Scripts/Core/GridDotsMesh.cs` — `0.65s` center-out disappearing dot ripple wave
- `Assets/Scripts/Core/TrajectoryRenderer.cs` — real clear (slate) / blocked (red + impact dot) dashed line
- `Assets/Scripts/Gameplay/BoardController.cs` — `ComputeSafeBoardFit(...)` (safe area + actual arrow bounds + `targetTexture` size support), dynamic exit distance, blocker flash, Solver-backed trajectory guide, Undo restore
- `Assets/Scripts/Gameplay/GameController.cs` — exact **`+1` hint** & **`+1` life** rewards, active-level Undo stack, async save calls, keyboard SFX, 25/50/75% milestones, exact `1800ms` completion directly to Home + Level 5 Rate Us scheduling
- `Assets/Scripts/UI/ProceduralUiSprites.cs` — added anti-aliased `ArrowHeadRight` sprite for splash arrows
- `Assets/Scripts/UI/ThemeStyleHelper.cs` — static TTF weight routing, `ButtonPressSpring`, `AddTextWeighted`, `AddSpriteIcon`, `AddEmojiImage`, `AddBorderOverlay`
- `Assets/Scripts/UI/SplashView.cs` — fixed empty card with 3 crisp Image-based escaping arrows above card, `A R R O W` spring reveal, laser capsule loading bar, `2080ms` sequence, `ApplyTheme()`
- `Assets/Scripts/UI/SettingsView.cs` — full Lucide icons, animated toggle switches (`instantToggles` snap), expandable Language & Board Theme pickers, arrow theme swatches, live `Rate us` Twemoji preview, Play Billing + Restore, honest `Device Progress` (wrapped 92dp card), inline Reset confirm
- `Assets/Scripts/UI/ModalsController.cs` — removed `VictoryModal`; upgraded DailyStreak, Leagues (3D Bronze Shield + Twemoji leaderboard), RateUs (5 live Twemojis + WriteUs handoff), WriteUs (dark mode fixed), GameOver (rose-pink `+1 Life`, fallback text fixed), HowToPlay, Privacy/UMP, RewardedOptIn (`+1 Hint`), Toast
- `Assets/Scripts/UI/UIManager.cs` — Home screen (flame, gold trophy `#12`, rose dot, vertical level slide preserving alpha, `HARD LEVEL` badge, glowing `Continue`), spring-sliding `BottomNavBar` (snapped on first frame), Gameplay HUD (`4px` progress bar `StretchFill` fixed, 3 Twemoji hearts, bulb/TV `+1`, Undo, Reset View), smiley milestone popup, `1800ms` in-board celebration overlay + confetti

## Modified Tests
- `Assets/Tests/EditMode/ArrowGo.EditModeTests.asmdef` & `ArrowGoEditModeTests.cs`
- `Assets/Tests/PlayMode/ArrowGo.PlayModeTests.asmdef` & `ArrowGoPlayModeTests.cs`

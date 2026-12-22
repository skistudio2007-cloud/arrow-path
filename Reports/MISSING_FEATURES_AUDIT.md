# Arrow Go — Original vs Current Unity Missing-Feature & Visual Gap Audit

Date: 2026-12-20  
Source of Truth: Original React/Capacitor project (`src/`, `index.html`, `Reports/screenshots/original/*.png`)  
Target: Native Unity 2D C# (`UnityArrowGo/`)

> **Critical Root Causes Identified in First Unity Migration**
> 1. **Android Launcher Stripped:** `Assets/Plugins/Android/AndroidManifest.xml` omitted `<activity android:name="com.unity3d.player.UnityPlayerGameActivity">` and its `MAIN`/`LAUNCHER` `<intent-filter>`. Because Unity 6 treats `Assets/Plugins/Android/AndroidManifest.xml` as overriding the template, `aapt2 dump xmltree` on `ArrowGo-testing-arm64.apk` confirmed **zero `UnityPlayer` activity and zero `MAIN`/`LAUNCHER` filters**.
> 2. **Splash Empty White Rectangle:** `SplashView.cs` spawned world-space `SplashArrowsWorld` behind an **opaque** full-screen `Image` backdrop (`#F5F8FE`), completely hiding all 3 escaping arrows behind a white screen.
> 3. **Board Horizontal Clipping on Tall/Narrow Phones (720×1594):** `BoardController.cs` computed ortho fit from `_cam.aspect` during load without computing actual arrow mesh bounds + arrowhead/stroke padding + exact viewport pixel ratio inside safe-area HUD bands, and only checked `_cam.aspect` in `Update()` rather than `Screen.width`/`Screen.height` + safe-area playable rect (`720/1594 = 0.4517`).
> 4. **Unacceptable Prototype UI:** Plain text substituted for 3D clay icons, emojis, animated switches, Lucide icons, gradients, shadows, confetti, and animated completion flow.

---

## Screen-by-Screen Detailed Gap Checklist

### 1. Splash Screen (`SplashScreen.tsx` vs `SplashView.cs`)
- [ ] **MISSING:** White rounded floating board card (`rounded-3xl`, soft blue shadow) with **3 visible escaping arrows** rendered *above* the backdrop (Up `#0f172a`, Right `#0f172a`, Follower Right `#4f46e5`/`#818cf8`) with exact stagger (`0.16s`, `0.34s`, `0.50s`), duration (`0.54s`/`0.58s`), slight recoil start, and smooth exit fade.
- [ ] **MISSING:** Ambient soft radial bloom glow circles (light blue/indigo tint) matching `SplashScreen.tsx`.
- [ ] **MISSING:** Spring letter-by-letter reveal for `A R R O W` (`Cinzel` 600, `0.04 + idx * 0.05` delay).
- [ ] **MISSING:** `— PATH PUZZLE —` hairline rule fade-in, accurate hybrid subtitle, and **indeterminate animated laser capsule loading bar** (`120px` wide pill with sweeping indigo shimmer).
- [ ] **MISSING:** Exact `2080ms` sequence timing (`780ms` arrange + sound, `1150ms` settle, `1700ms` outro fade, `2080ms` complete) and dark/light radial gradient parity.

### 2. Home Screen (`HomeScreen.tsx` vs `UIManager.cs`)
- [ ] **MISSING:** Bundled animated **flame emoji (`🔥`)** sprite in Streak pill (pulsing scale/rotate), proper pill border + tinted bg (`#f0f3fa` light / `#1e293b` dark).
- [ ] **MISSING:** Bundled golden filled **Trophy icon** + `#12` rank + **pulsing rose indicator dot** inside amber/orange gradient pill (`#fefce8 -> #fff7ed`).
- [ ] **MISSING:** Proper static font weights (**Outfit 500/600/700/800/900** & **Cinzel 600/700** instead of thin default variable TTF weight 400).
- [ ] **MISSING:** Vibrant cobalt gradient **`Continue`** pill (`#5367fc -> #475bf7`), **soft blue drop shadow**, breathing pulse (`1.0 -> 1.025 -> 1.0`), and spring press/release feedback (`scale 0.94`).
- [ ] **MISSING:** **Animated vertical slide level number transition** (`350ms` hold -> `480ms` ease-out old number up / new number up from below) when returning from a completed level!
- [ ] **MISSING:** `HARD LEVEL` rose/red pulsing badge with flame emoji on boss levels (`id < 2000 && id % 15 == 0`).
- [ ] **MISSING:** Animated **BottomNavBar** with **smooth spring-sliding active pill indicator** (`layoutId="active-bottom-tab-pill"`), icon scale bounce, crisp Lucide `Home`/`Star`/`Settings` icons, top hairline divider, and safe-area padding.
- [ ] **MISSING:** Global **Tap Ripple Overlay** (`TapRippleOverlay.tsx`: lightweight 6-pooled GPU circle ring expanding `0.32 -> 1.4` over `300ms` on any tap!).

### 3. Gameplay Screen & Board (`Board.tsx`, `Header.tsx`, `App.tsx` vs `BoardController.cs`, `UIManager.cs`)
- [ ] **CRITICAL BUG:** Horizontal board clipping on `720×1594` (aspect `0.4517`). Must calculate **actual rendered arrow mesh bounds** (`Bounds` incl. stroke half-width + arrowhead tip/wings + shadow margin), convert the **playable safe-area rect between HUD header & footer** into exact camera viewport/ortho size, and refit cleanly on load + any screen/safeArea/orientation change.
- [ ] **MISSING:** Bundled **heart emojis (`❤️`)** with dimmed grayscale loss transition + shake feedback, **amber lightbulb button** with orange count badge (or red/amber `📺 +1` badge when `hints == 0`), crisp Lucide `ArrowLeft`, `RotateCcw`, `Volume2`/`VolumeX`, `Settings`, `Lock` icons.
- [ ] **MISSING:** **Smooth bottom footer** with hairline top divider, translucent surface, non-replayable progress pill (preserving Point 2: NO replay of completed levels!), live `{N} arrows left` counter, and crisp `Reset View` button.
- [ ] **MISSING:** **Arrow draw-in arrange cascade wave** on level load (`pathLength 0 -> 1` staggered across arrows, `0.28s` + `0.05s` head pop spring!).
- [ ] **MISSING:** **Per-arrow `gradient` flight theme** (tail `#light` -> mid `#mid` -> head `#dark` along the active arrow's sliced tail-to-head vector using all **8 `FLIGHT_PALETTES`** in `flightThemes.ts`!) instead of solid flat color during flight!
- [ ] **MISSING:** **5 `GRADIENT_PALETTES`** rainbow per-arrow theme (`gradient` mode matching `MazeArrowRenderer.tsx`) + **10-color `MULTICOLOR_PALETTE`** + `Classic` mono!
- [ ] **MISSING:** Solid continuous tail-following escape flight with **NO premature alpha fade** (`MazeArrowRenderer` line 303: *"remains completely visible, connected and solid until fully exiting off-screen"*), exact `520–620ms` duration, exact `0.35*p^2 + 0.65*p^3` easing, and exit distance computed past the actual outer screen corners!
- [ ] **MISSING:** **Exact `460ms` elastic collision bounce-back recoil** (`[0, +forwardDist, -reboundDist, +secondaryDist, -2, 0]` + subtle scale squash/stretch + vibrant red glow halo!).
- [ ] **MISSING:** **Pulsing blue hint halo stroke** behind hinted arrow (`strokeWidth + 4..10`, opacity `0.2 -> 0.7 -> 0.2`) and blocked target highlight (`blockedTargetId`).
- [ ] **MISSING:** **Blocked/clear Trajectory Guide** checking actual ray collision (`TrajectoryLine.tsx`: dashed slate `#64748b` when clear, dashed red `#ef4444` when blocked stopping at obstacle cell + impact dot!).
- [ ] **MISSING:** **25% / 50% / 75% Round Smiley Emoji Milestone Pops** (`😊`, `😄`, `🥳`) with glowing gradient ring, percentage badge below, and micro-confetti burst!
- [ ] **MISSING:** **Global Undo? / Note:** Point 2 strictly requires completed levels non-replayable; original Undo/Restart on *current unfinished level* — keep unfinished-level Restart (`↻`) and add clean current-level Undo (`RotateCcw` matching footer balance, only inside the active unfinished level!).
- [ ] **MISSING:** **Exact Rewarded Hint/Life amounts**: original `App.tsx` grants **`+1` hint** (not `+2`!) and **`+1` life** (or refill `>= 1` -> `+1` heart; let's verify exact `handleRewardGranted`: `life -> Math.max(1, prev + 1)` and `hint -> prev + 1`)!
- [ ] **MISSING:** **Mechanical keyboard arrow tap sound (`playKeyboardSound`)** matching `src/utils/audio.ts`!

### 4. Level Completion Sequence (`App.tsx` vs `ModalsController.cs`)
- [ ] **MISMATCH:** Current Unity shows a generic `VictoryModal` popup that was **NOT** used in the original active completion flow (`setIsVictory(false); setShowWinningAnimation(true);`).
- [ ] **MISSING:** Original **~1800ms celebration sequence** right on the cleared board:
  1. Center radial burst rings (blue + dark slate expanding GPU rings).
  2. Center soft blue radial glow bloom.
  3. **Disappearing grid dots ripple wave** from board center outward (`0.65s` pop/scale/fade!).
  4. **5 floating sparkle/star emoji sprites** (`✨`, `🔷`, `⭐`, `✨`, `🌟`).
  5. **Central zoomed praise word** (`GOOD!`, `FANTASTIC!`, `SUPERB!`, `WOW!`, `AMAZING!` — Hindi localized when `hi`!).
  6. **Particle Confetti burst** (`#0a0a0a`, `#1e293b`, `#2563eb`, `#3b82f6`, `#1d4ed8`, `#60a5fa`, `#ffffff`, black & blue celebration theme matching `App.tsx` line 596!).
  7. After **`1800ms`**, advance `currentLevelId` -> show interstitial if `level >= 15 && level % 5 == 0 && !adsRemoved` -> transition **directly back to Home screen** with the **animated level number increment** (`slideFromLevelId -> currentLevelId`), plus **Level 5 Rate Us prompt** (420ms after arriving on Home!).
  8. Completed levels remain strictly non-replayable.

### 5. Collection Screen (`CollectionScreen.tsx` + `ThreeDIcons.tsx` vs `UIManager.cs`)
- [ ] **REPLACED BY PLAIN TEXT — MUST FULLY RESTORE:**
  - **Records section** (`#4f67eb` header + horizontal divider line) with **3-column illustrated card grid**:
    1. *Longest Streak* — **3D Flame on Pedestal icon** + value pill + date
    2. *Highest Win Streak* — **3D Crown on Pillow & Pedestal icon** + value pill + date
    3. *Perfect Solves* — **3D Winged Upward Arrow on Pedestal icon** + value pill + date
  - **Milestones section** (`#4f67eb` header + horizontal divider line) with **3-column clay badge grid**:
    1. *Level Milestones* — **3D Clay Star badge** + pill `50` + `X of 10`
    2. *Flawless Milestones* — **3D Clay Target badge** + pill `50` + `X of 10`
    3. *Unstoppable* — **3D Clay Skull Shield** (locked silver/unlocked)
    4. *League Climber* — **3D Clay Shield** (locked/unlocked)
    5. *League Fighter* — **3D Clay Boxing Gloves** (locked/unlocked)
    6. *League Winner* — **3D Clay Hexagon Ring** (locked/unlocked)
  - **Trophies section** (`#4f67eb` header + divider + year `2026`) with **3-column White Clay Trophy showcase cards**!
  - Full **ScrollRect** scrolling, subtle float/bobbing icon animations, stagger entrance animations, press bounce, AND **proper Dark Mode styling** (fixing the faded/low-contrast light styling too!).

### 6. Settings Screen (`SettingsScreen.tsx` vs `SettingsView.cs`)
- [ ] **MISSING:** Graphical Lucide icons on **every row** (`Globe`, `Waves`, `Volume2`, `Moon`, `Eye`, `Sparkles`, `HardDrive`, `Ban`, `RotateCcw`, `Star`, `Edit3`, `HelpCircle`, `FileText`, `Info`, `Trash2`, `ChevronRight`) + Settings gear & 🎨 palette icons.
- [ ] **MISSING:** Proper **animated sliding pill toggle switches** (`48x28` pill track `#5266fc`/`#c4cfdf` + white sliding circular knob with spring easing — NO ugly `"ON"`/`"OFF"` text buttons!).
- [ ] **MISSING:** Inline expandable **Language Picker** (6 languages in 2-col grid with checkmark) and **Board Theme Picker** (Auto Rotate + 8 color swatch themes).
- [ ] **MISSING:** Proper **Arrow Theme** preview icons (`Classic` dark dot, `Palette` overlapping blue/emerald dots, `Multi-Color` rainbow disc + `🌈` sprite).
- [ ] **MISSING:** Proper **Rate Us** row preview (`😢 → 🤩` bundled Twemoji sprites, or saved user rating emoji).
- [ ] **MISSING:** Hairline row separators (`#edf1f9` light / `#222e46` dark), subtle card borders & shadows, smooth **light ↔ dark theme transition** (interpolating colors smoothly over `~0.25s`), crisp legible text sizes and high contrast on both light & dark cards.
- [ ] **MISSING:** Inline Reset Confirmation pill pair (`Cancel` / `Confirm Reset`) matching original Settings row + readable Privacy Modal with offline/AdMob/UMP/Play Billing copy & UMP Privacy Options button.
- [ ] **PRESERVE:** Real Google Play Billing `Remove Interstitial Ads` card (`remove_ads`, live localized store price, `"Remove interstitial ads forever. Optional rewarded ads remain available."`, `Restore Purchases`).

### 7. Modals (`DailyStreakModal`, `LeaguesModal`, `RateUsModal`, `WriteUsModal`, `GameOverModal`, `HowToPlayModal`)
- [ ] **DailyStreakModal:** Glowing orange gradient flame circle, `7-Day Calendar Streak Track` with orange checkmarks / today highlight ring, `Daily Habit Active` amber zap card, crisp rounded button.
- [ ] **LeaguesModal:** Floating 3D **Bronze Shield** icon, Division 1 banner, green **Promotion Zone** bar, 7-row leaderboard with bundled emoji avatars (`👑`, `⚡`, `🏹`, `🧭`, `🥷`, `🦊`, `🍀`), highlighted blue player row, star pts, `Play & Climb Leaderboard` CTA.
- [ ] **RateUsModal:** Live **5-emoji selector** (`😢`, `😕`, `😐`, `😊`, `🤩`) with colored ring/bg highlight, scale bounce, localized label/subtext, honest offline in-game feedback copy, optional feedback link to Write Us for ratings ≤ 3.
- [ ] **WriteUsModal:** Mail badge icon, 4 topic selector pills, `TMP_InputField` message box, copyable `support@arrowgo.app` row, `Send Feedback` button.
- [ ] **GameOverModal:** `💔` icon card, `Out of Lives`, rose-pink gradient `Watch Ad (+1 Life)` button (`📺` + heart + `FREE`), secondary `Restart Level` button.
- [ ] **HowToPlayModal:** Numbered steps `1–3` + red heart icon step, mathematical solvability badge, dark/light support.

### 8. Emoji & Icon System
- [ ] **MISSING:** Zero bundled offline emojis & icons; previous code relied on plain ASCII/Unicode/crude pixel stamps. Must bundle **Twemoji v15.1.0** PNG sprites + **Lucide SVG→PNG** icons + **`ThreeDIcons.tsx` SVG→PNG** 3D clay/metallic illustrations + **`TMP_SpriteAsset`** for inline emoji text!

### 9. Async Save & Performance (`SaveManager.cs`, `GameController.cs`)
- [ ] **BUG / PERF ISSUE:** `SaveImmediate()` performs synchronous disk write (`File.WriteAllText`, `File.Copy`, `File.Delete`, `File.Move`, `SHA256`, `HMACSHA256`) on the **main thread after EVERY single arrow tap** (`HandleArrowTapped` -> `PersistUnfinishedSnapshot` -> `SaveImmediate`).
- [ ] **FIX:** Implement **ordered single-writer asynchronous save queue** (`SaveAsync()` serializing a immutable snapshot + monotonic sequence counter onto a dedicated background writer task with atomic `.tmp -> replace` + `.bak` recovery), while keeping `FlushPendingSync()` on `OnApplicationPause(true)` / `OnApplicationQuit()` so the latest player progress is NEVER lost!
- [ ] **OPTIMIZE:** Zero-allocation runtime updates, pooled particles/confetti & tap ripples, avoid rebuilding `ArrowVisual` static mesh on idle frames.

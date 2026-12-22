# Performance Comparison (v2 — Honest Measured vs Unverified)

| Metric | Old WebView/React | Unity v2 (Measured) | Test Method / Environment |
|---|---|---|---|
| APK Size (ARM64) | Not measured in this run | **35.99 MB** (`35,987,051 B`) | Built Unity IL2CPP ARM64 testing APK |
| Release AAB Size (ARM64, unsigned) | N/A | **34.08 MB** (`35,733,821 B`) | Built Unity IL2CPP ARM64 AAB |
| 16 KB Page Alignment | N/A | **PASS (`zipalign -c -P 16 4`, exit 0)** | Android SDK `zipalign` |
| Editor 720×1594 Avg Frame Time | N/A | **8.27 ms** (`~120.9 FPS`) | Unity Editor PlayMode 120-frame RT loop (desktop, NOT phone!) |
| Editor 25-Level Transition Avg | N/A | **8.24 ms/level** (`206.0 ms` total) | Unity Editor PlayMode (`playmode_final.log`) |
| Editor 25-Level Memory Delta | N/A | **+0.50 MB** (`151.41 → 151.91 MB`) | Unity `Profiler.GetTotalAllocatedMemoryLong()` |
| Editor Mono Heap Used | N/A | **19.81 MB** | Unity `Profiler.GetMonoUsedSizeLong()` |
| 10,000 Procedural Generation Time | N/A | **110.49 s** (`11.05 ms/puzzle` avg, 100% solvable, 0 fallbacks) | EditMode single-threaded stress test |
| Save I/O During Gameplay Tap | Sync `localStorage` | **Async single-writer queue** (no main-thread file write per move) | `SaveManager.cs` (`FlushPendingSync` on pause/quit) |
| Physical Android Cold Startup | **NOT MEASURED** | **UNVERIFIED** | No physical phone connected via `adb` |
| Physical Android Warm Startup / Resume | **NOT MEASURED** | **UNVERIFIED** | No physical phone connected via `adb` |
| Physical Android FPS / Frame Spikes | **NOT MEASURED** | **UNVERIFIED** | No physical phone connected via `adb` |
| Physical Android RAM / Battery / Thermals | **NOT MEASURED** | **UNVERIFIED** | No physical phone connected via `adb` |

> **Important:** Desktop Unity Editor measurements above are reported strictly as **Editor measurements** and must NOT be treated as physical low-end/mid-range Android phone measurements. Connect an Android device via USB Debugging to capture real `adb shell dumpsys meminfo` / GPU profiling data.

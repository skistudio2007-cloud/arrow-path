# 🏹 Arrow Go - Minimalist Puzzle Game

A minimalist, highly satisfying puzzle game where you tap arrows to glide them off the board in the correct unblocking order.

## 🌐 Play Online (Web Demo)
Play the React web version directly in your browser:  
👉 **[https://skistudio2007-cloud.github.io/arrow-path/](https://skistudio2007-cloud.github.io/arrow-path/)**

---

## 📱 Android Downloads (Unity 6.3 LTS V4 — Latest Build)

Native **Unity 6.3 LTS (`6000.3.19f1`) C# ARM64 IL2CPP** build (`com.arrowgo.puzzle`, `v1.0.1`, code `2`, `minSdk 25`, `targetSdk 35`, 16 KB page aligned):

🚀 **Direct Instant Download (Recommended for Android Phones)**:
- [📥 **Download ArrowGo.apk (Direct Fast CDN, ~34.3 MB)**](https://raw.githubusercontent.com/skistudio2007-cloud/arrow-path/main/ArrowGo.apk)
- [📥 **Download Mirror (arrow-go.apk)**](https://raw.githubusercontent.com/skistudio2007-cloud/arrow-path/main/arrow-go.apk)

| File | Purpose | Direct Download Link | GitHub Release / Raw Link |
| :--- | :--- | :--- | :--- |
| **`ArrowGo.apk`** | Native Unity V4 Testing APK (ARM64) | [⚡ Direct CDN Download](https://raw.githubusercontent.com/skistudio2007-cloud/arrow-path/main/ArrowGo.apk) | [GitHub Release Asset](https://github.com/skistudio2007-cloud/arrow-path/releases/download/latest-apk/ArrowGo.apk) |
| **`arrow-go.apk`** | Native Unity V4 APK Mirror | [⚡ Mirror CDN Download](https://raw.githubusercontent.com/skistudio2007-cloud/arrow-path/main/arrow-go.apk) | [GitHub Release Asset](https://github.com/skistudio2007-cloud/arrow-path/releases/download/latest-apk/arrow-go.apk) |
| **`arrow-go.aab`** | Native Unity V4 App Bundle (**unsigned**) | [⚡ Direct CDN Download](https://raw.githubusercontent.com/skistudio2007-cloud/arrow-path/main/arrow-go.aab) | [GitHub Release Asset](https://github.com/skistudio2007-cloud/arrow-path/releases/download/latest-apk/arrow-go.aab) |

> 🏷️ **GitHub Releases**: [View `latest-apk` Release Tag](https://github.com/skistudio2007-cloud/arrow-path/releases/tag/latest-apk)  
> ⚠️ `arrow-go.aab` is **unsigned** — sign it with your Google Play upload keystore before uploading to Play Console.  
> 🛠️ Editable Unity project source lives inside [`UnityArrowGo/`](UnityArrowGo/), with technical audit & verification reports inside [`Reports/`](Reports/).

---

## 🛠️ Tech Stack & Features
- **Android Native App (Latest V4)**: Unity 6.3 LTS (`6000.3.19f1`), C#, ARM64 IL2CPP, offline-first atomic save with backup recovery, Google Mobile Ads (**test IDs only** in this testing build), Google Play Billing (`remove_ads`, interstitial-only).
- **Web Demo**: React 19, TypeScript, Vite, Tailwind CSS, Motion (deployed via GitHub Pages).
- **Gameplay**: 150 curated onboarding puzzles + deterministic procedural puzzles from Level 151+, smooth 1-finger pan & 2-finger pinch zoom, trajectory guide on hold, Classic / Palette / Multi-Color arrow themes, Light & Dark modes, daily streak, milestones, trophies, and 6 languages.

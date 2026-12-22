# Arrow Go Unity — Build & Testing Instructions

## 1. Prerequisites
- **Unity Editor:** `Unity 6000.3.19f1` (Unity 6.3 LTS) with **Android Build Support** (bundled OpenJDK 17, Android SDK, NDK, IL2CPP).
- **Project Location:** `c:\Users\skirf\Downloads\arrow-path\UnityArrowGo`
- **Original Project Backup:** `c:\Users\skirf\Downloads\arrow-path-backup-original` (original Capacitor/React workspace remains untouched in root).

## 2. Package & SDK Versions
- `com.unity.ugui`: `2.0.0` (TextMeshPro integrated)
- `com.unity.purchasing`: `5.6.2` (Google Play Billing v7+ integration)
- `com.unity.2d.sprite`: `1.0.0`
- `com.unity.test-framework`: `1.4.6`
- `com.unity.services.core`: `1.19.1` (transitive for IAP 5)
- `com.unity.nuget.newtonsoft-json`: `3.2.2`
- Google Mobile Ads Unity Plugin: `v11.7.0` (bundled UMP Consent SDK)
- External Dependency Manager for Unity (EDM4U): `v1.2.190`

## 3. Opening in Unity Editor
1. Open Unity Hub -> **Add -> Add project from disk** -> select `c:\Users\skirf\Downloads\arrow-path\UnityArrowGo`.
2. Launch with Unity `6000.3.19f1`.
3. Open scene `Assets/Scenes/Main.unity` and press **Play**.
4. Optional menu setup: **ArrowGo -> 1. Configure Project & Main Scene**.

## 4. Command-Line Builds (Windows PowerShell)

### Configure Project & Scene
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.19f1\Editor\Unity.exe" `
  -batchmode -nographics -quit `
  -projectPath "c:\Users\skirf\Downloads\arrow-path\UnityArrowGo" `
  -executeMethod ArrowGo.Editor.ArrowGoProjectBuilder.ConfigureProjectAndScene `
  -logFile "build_config.log"
```

### Build ARM64 Testing APK (`UnityBuilds/ArrowGo-testing-arm64.apk`)
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.19f1\Editor\Unity.exe" `
  -batchmode -nographics -quit `
  -projectPath "c:\Users\skirf\Downloads\arrow-path\UnityArrowGo" `
  -executeMethod ArrowGo.Editor.ArrowGoProjectBuilder.BuildTestingApkArm64 `
  -logFile "build_apk.log"
```

### Build Unsigned ARM64 AAB (`UnityBuilds/ArrowGo-unsigned-release.aab`)
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.19f1\Editor\Unity.exe" `
  -batchmode -nographics -quit `
  -projectPath "c:\Users\skirf\Downloads\arrow-path\UnityArrowGo" `
  -executeMethod ArrowGo.Editor.ArrowGoProjectBuilder.BuildReleaseAab `
  -logFile "build_aab.log"
```

### Build Signed Production AAB (When Keystore Is Provided)
1. Never commit `.jks`/`.keystore` files or passwords into Git.
2. In **Project Settings -> Player -> Android -> Publishing Settings**, select your production **Custom Keystore** (matching the original upload key for `com.arrowgo.puzzle`), keystore password, key alias, and key password — or supply `PlayerSettings.Android.keystoreName` / `keystorePass` / `keyaliasName` / `keyaliasPass` via environment variables in CI.
3. Inject real production AdMob App ID (`Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset` or via **Assets -> Google Mobile Ads -> Settings**) and call `AdConfig.ConfigureProductionIds(interstitialId, rewardedId, rewardedInterstitialId)` before release compilation.

## 5. Running Automated Tests

### EditMode Suite (incl. 150 Curated Validation + 10,000 Procedural Benchmark)
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.19f1\Editor\Unity.exe" `
  -batchmode -nographics `
  -projectPath "c:\Users\skirf\Downloads\arrow-path\UnityArrowGo" `
  -runTests -testPlatform EditMode `
  -testResults "editmode_results.xml" `
  -logFile "editmode.log"
```

### PlayMode Suite (Gameplay Loop, 25-Level Leak Stress Test, Render Capture)
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.19f1\Editor\Unity.exe" `
  -batchmode `
  -projectPath "c:\Users\skirf\Downloads\arrow-path\UnityArrowGo" `
  -runTests -testPlatform PlayMode `
  -testResults "playmode_results.xml" `
  -logFile "playmode.log"
```

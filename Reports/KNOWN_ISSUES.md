# Known Issues & Remaining Manual Setup (v2)

1. **Physical Android Device Testing (`UNVERIFIED` — External Hardware Required)**
   - `adb devices` returned 0 connected devices. Physical-device cold startup, FPS/frame-time, RAM, battery/thermals, capacitive touch/pinch feel, launcher icon appearance, and vibration haptics still need on-device verification by installing `ArrowGo-testing-arm64.apk`.
2. **Release Signing Keystore (External Credentials Required)**
   - `ArrowGo-unsigned-release.aab` is intentionally unsigned (no fake or debug signing key was used). Sign with your real upload keystore before uploading to Google Play Console.
3. **Production AdMob IDs (Currently Official Google Test IDs Only)**
   - `AdConfig.cs` and `GoogleMobileAdsSettings.asset` intentionally use Google's official test App ID and test ad units only. Swap in production AdMob IDs + verify UMP consent forms in Play Console before launch.
4. **Google Play Billing `remove_ads` Verification (Play Console Access Required)**
   - `BillingManager.cs` integrates Unity Purchasing `5.6.2` for non-consumable `remove_ads` (interstitials only). End-to-end live purchase, restore after reinstall, and refund/revocation flows require configuring `remove_ads` + regional pricing in Google Play Console and testing with licensed test accounts (hence `"Connecting..."` appears offline in Editor screenshots).
5. **Minor Translation Polish**
   - `adUnavailableDesc` was missing in `translations.json`; added a safe English fallback string in `ModalsController.cs`. Adding localized strings for all 6 languages is recommended in a future localization pass.
6. **Build Warnings (Non-Blocking)**
   - `build_apk_v2.log` had 0 errors and 15 warnings (e.g., `TMP_Text.enableWordWrapping` deprecation in Unity 6.3, recommended future cleanup to `textWrappingMode`).
7. **Notice About `Reports/unity_gameplay_demo.mp4`**
   - Recorded from 115 real Unity PlayMode rendered frames at `720×1594` (20 fps, silent — no audio capture in headless PlayMode camera capture).

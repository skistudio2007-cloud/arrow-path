using UnityEngine;

namespace ArrowGo.Monetization
{
    /// <summary>
    /// Centralized AdMob configuration.
    /// IMPORTANT (Point 7): Development builds strictly use Google's official Test App ID and Test Ad Unit IDs.
    /// Production IDs must be supplied only at release signing time via a ScriptableObject/CI configuration.
    /// Banner ads are intentionally omitted (completely removed).
    /// </summary>
    public static class AdConfig
    {
        // Official Google Mobile Ads Test IDs
        public const string TestAndroidAppId = "ca-app-pub-3940256099942544~3347511713";
        public const string TestAndroidInterstitialId = "ca-app-pub-3940256099942544/1033173712";
        public const string TestAndroidRewardedId = "ca-app-pub-3940256099942544/5224354917";
        public const string TestAndroidRewardedInterstitialId = "ca-app-pub-3940256099942544/5354046379";

        // Centralized production override point (kept empty during dev builds so live IDs are never embedded prematurely)
        private static string _prodInterstitialId = string.Empty;
        private static string _prodRewardedId = string.Empty;
        private static string _prodRewardedInterstitialId = string.Empty;

        public static bool UseProductionIds =>
            !Debug.isDebugBuild &&
            !string.IsNullOrEmpty(_prodInterstitialId) &&
            !string.IsNullOrEmpty(_prodRewardedId);

        public static string InterstitialAdUnitId =>
            UseProductionIds ? _prodInterstitialId : TestAndroidInterstitialId;

        public static string RewardedAdUnitId =>
            UseProductionIds ? _prodRewardedId : TestAndroidRewardedId;

        public static string RewardedInterstitialAdUnitId =>
            UseProductionIds ? _prodRewardedInterstitialId : TestAndroidRewardedInterstitialId;

        public static void ConfigureProductionIds(
            string interstitialId,
            string rewardedId,
            string rewardedInterstitialId)
        {
            _prodInterstitialId = interstitialId ?? string.Empty;
            _prodRewardedId = rewardedId ?? string.Empty;
            _prodRewardedInterstitialId = rewardedInterstitialId ?? string.Empty;
        }
    }
}

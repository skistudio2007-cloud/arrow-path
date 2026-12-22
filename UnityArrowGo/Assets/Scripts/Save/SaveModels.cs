using System;

namespace ArrowGo.Save
{
    [Serializable]
    public sealed class PlayerSettingsData
    {
        public bool soundEnabled = true;
        public bool musicEnabled = false;
        public bool hapticsEnabled = true;
        public bool showTrajectory = true;
        public bool darkMode = false;
        public int arrowTheme = 0; // 0=Classic, 1=Palette, 2=Multicolor
        public string boardThemeOverride = ""; // empty = Auto Rotate
        public string language = "en";
    }

    [Serializable]
    public sealed class StreakData
    {
        public int currentStreak = 1;
        public int longestStreak = 1;
        public int highestWinStreak = 0;
        public int currentWinStreak = 0;
        public string lastPlayedDate = "";
        public int weekActiveMask = 1; // Sun..Sat 7-bit bitmask
    }

    [Serializable]
    public sealed class ActiveUnfinishedLevelState
    {
        public int levelId = 1;
        public long seed = 0;
        public bool[] removedArrows = Array.Empty<bool>();
        public int movesTaken = 0;
        public int mistakesMade = 0;
        public int livesRemaining = 3;
    }

    [Serializable]
    public sealed class SaveGameData
    {
        public int version = 1;
        public int currentLevelId = 1;
        public int highestCompletedLevel = 0;
        public int totalLevelsCompleted = 0;
        public int totalStarsEarned = 0;
        public int threeStarLevelsCount = 0;
        public int perfectClears = 0;
        public int hintsCount = 3;

        public PlayerSettingsData settings = new PlayerSettingsData();
        public StreakData streak = new StreakData();
        public ActiveUnfinishedLevelState activeLevel = new ActiveUnfinishedLevelState();

        public int userRating = 0;
        public bool hasPromptedRateUs = false;
        public bool legacyMigrationAttempted = false;

        // Cached Play Store entitlement for offline grace (verified by BillingManager when connected)
        public bool cachedRemoveAdsEntitled = false;
        public string cachedEntitlementHash = "";
        public long cachedEntitlementTimestampUtc = 0;

        // Compact canonical puzzle signatures seen recently
        public ulong[] recentSignatures = Array.Empty<ulong>();
    }

    [Serializable]
    internal sealed class SignedSaveEnvelope
    {
        public int version = 1;
        public string payload = "";
        public string hmac = "";
    }
}

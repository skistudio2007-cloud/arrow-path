using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ArrowGo.Save
{
    /// <summary>
    /// Best-effort one-time migration from the previous Capacitor Android WebView build's localStorage LevelDB.
    /// Runs safely offline without throwing if the app is a fresh install or storage layout differs.
    /// </summary>
    public static class LegacyWebViewMigrator
    {
        public static bool TryMigrateInto(SaveGameData target)
        {
            try
            {
                string filesDir = Application.persistentDataPath; // /data/user/0/com.arrowgo.puzzle/files
                string appRoot = Directory.GetParent(filesDir)?.FullName;
                if (string.IsNullOrEmpty(appRoot)) return false;

                string levelDbDir = Path.Combine(appRoot, "app_webview", "Default", "Local Storage", "leveldb");
                if (!Directory.Exists(levelDbDir)) return false;

                string[] files = Directory.GetFiles(levelDbDir);
                if (files.Length == 0) return false;

                var sb = new StringBuilder(65536);
                foreach (string file in files)
                {
                    if (!file.EndsWith(".ldb", StringComparison.OrdinalIgnoreCase) &&
                        !file.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                        continue;

                    byte[] bytes = File.ReadAllBytes(file);
                    sb.Append(ExtractPrintableAscii(bytes));
                    sb.Append('\n');
                }

                string corpus = sb.ToString();
                bool migratedAnything = false;

                var levelMatch = Regex.Match(corpus, @"arrowmaze_current_level_id[^\d]{1,16}(\d{1,5})");
                if (levelMatch.Success && int.TryParse(levelMatch.Groups[1].Value, out int lvl) && lvl >= 1)
                {
                    target.currentLevelId = lvl;
                    target.highestCompletedLevel = Math.Max(0, lvl - 1);
                    target.totalLevelsCompleted = target.highestCompletedLevel;
                    target.activeLevel.levelId = lvl;
                    migratedAnything = true;
                }

                var hintsMatch = Regex.Match(corpus, @"arrowgo_hints_count[^\d]{1,16}(\d{1,4})");
                if (hintsMatch.Success && int.TryParse(hintsMatch.Groups[1].Value, out int hints))
                {
                    target.hintsCount = Math.Max(0, hints);
                    migratedAnything = true;
                }

                var perfectMatch = Regex.Match(corpus, @"arrowgo_perfect_clears[^\d]{1,16}(\d{1,5})");
                if (perfectMatch.Success && int.TryParse(perfectMatch.Groups[1].Value, out int perfect))
                {
                    target.perfectClears = Math.Max(0, perfect);
                    migratedAnything = true;
                }

                var langMatch = Regex.Match(corpus, @"arrowgo_language[^a-zA-Z]{1,16}(en|hi|es|fr|de|ja)\b");
                if (langMatch.Success)
                {
                    target.settings.language = langMatch.Groups[1].Value;
                    migratedAnything = true;
                }

                return migratedAnything;
            }
            catch
            {
                return false;
            }
        }

        private static string ExtractPrintableAscii(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length / 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                if (b >= 32 && b <= 126) sb.Append((char)b);
                else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
            }
            return sb.ToString();
        }
    }
}

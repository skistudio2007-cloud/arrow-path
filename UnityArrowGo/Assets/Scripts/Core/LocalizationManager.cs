using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowGo.Core
{
    [Serializable]
    internal sealed class TranslationEntry
    {
        public string key;
        public string value;
    }

    [Serializable]
    internal sealed class TranslationLanguageBundle
    {
        public string code;
        public TranslationEntry[] entries;
    }

    [Serializable]
    internal sealed class TranslationsRoot
    {
        public TranslationLanguageBundle[] languages;
    }

    public static class LocalizationManager
    {
        public static readonly string[] LanguageCodes = { "en", "hi", "es", "fr", "de", "ja" };
        public static readonly string[] LanguageLabels =
        {
            "English (US)", "हिन्दी (Hindi)", "Español (Spanish)",
            "Français (French)", "Deutsch (German)", "日本語 (Japanese)"
        };

        private static Dictionary<string, Dictionary<string, string>> _tables;
        public static string CurrentLanguage { get; private set; } = "en";
        public static event Action OnLanguageChanged;

        public static void Initialize(string savedLanguage)
        {
            LoadIfNeeded();
            SetLanguage(savedLanguage, notify: false);
        }

        private static void LoadIfNeeded()
        {
            if (_tables != null) return;
            _tables = new Dictionary<string, Dictionary<string, string>>(8);

            var asset = Resources.Load<TextAsset>("Data/translations");
            if (asset == null) return;

            var root = JsonUtility.FromJson<TranslationsRoot>(asset.text);
            Resources.UnloadAsset(asset);
            if (root?.languages == null) return;

            foreach (var bundle in root.languages)
            {
                if (string.IsNullOrEmpty(bundle?.code) || bundle.entries == null) continue;
                var map = new Dictionary<string, string>(bundle.entries.Length);
                foreach (var e in bundle.entries)
                {
                    if (!string.IsNullOrEmpty(e.key))
                        map[e.key] = e.value ?? "";
                }
                _tables[bundle.code] = map;
            }
        }

        public static void SetLanguage(string code, bool notify = true)
        {
            LoadIfNeeded();
            string resolved = ResolveCode(code);
            if (CurrentLanguage == resolved && !notify) return;
            CurrentLanguage = resolved;
            if (notify) OnLanguageChanged?.Invoke();
        }

        public static string ResolveCode(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "en";
            string c = raw.Trim().ToLowerInvariant();
            if (c == "hi" || c.Contains("hindi")) return "hi";
            if (c == "es" || c.Contains("spanish")) return "es";
            if (c == "fr" || c.Contains("french")) return "fr";
            if (c == "de" || c.Contains("german")) return "de";
            if (c == "ja" || c.Contains("japanese")) return "ja";
            return "en";
        }

        public static string T(string key)
        {
            LoadIfNeeded();
            if (_tables != null &&
                _tables.TryGetValue(CurrentLanguage, out var dict) &&
                dict.TryGetValue(key, out string val) &&
                !string.IsNullOrEmpty(val))
            {
                return val;
            }

            if (_tables != null &&
                _tables.TryGetValue("en", out var en) &&
                en.TryGetValue(key, out string enVal))
            {
                return enVal;
            }

            // Aliases reconciling legacy Unity lookup keys with original translations.json keys
            if (key == "adClosedEarly") return T("adClosedEarlyMsg");
            if (key == "adUnavailableDesc") return T("adUnavailableMsg");

            return key;
        }
    }
}

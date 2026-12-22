using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ArrowGo.UI
{
    public enum FontWeightKind
    {
        OutfitMedium,
        OutfitSemiBold,
        OutfitBold,
        OutfitExtraBold,
        OutfitBlack,
        CinzelSemiBold,
        CinzelBold
    }

    /// <summary>
    /// Cached offline loader for all baked Lucide UI icons (ISC), ThreeDIcons 3D clay sprites,
    /// Twemoji v15.1.0 sprites (CC-BY 4.0), UI gradient/shadow sprites, and static-weight TTF TMP fonts.
    /// Zero dependence on OS emoji fonts or external web requests.
    /// </summary>
    public static class UiSpriteLibrary
    {
        private static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(128);
        private static readonly Dictionary<FontWeightKind, TMP_FontAsset> _fontCache = new Dictionary<FontWeightKind, TMP_FontAsset>(8);
        private static TMP_FontAsset _devanagariFallback;
        private static TMP_FontAsset _osFallback;
        private static bool _fallbacksBuilt;

        public static Sprite Icon(string name) => LoadCached($"Icons/UI/{name}");
        public static Sprite Clay(string name) => LoadCached($"Icons/3D/{name}");
        public static Sprite Emoji(string name) => LoadCached($"Emoji/{name}");
        public static Sprite UiSprite(string name) => LoadCached($"Sprites/{name}");

        private static Sprite LoadCached(string resourcePath)
        {
            if (_spriteCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var spr = Resources.Load<Sprite>(resourcePath);
            if (spr != null)
            {
                _spriteCache[resourcePath] = spr;
            }
            return spr;
        }

        public static TMP_FontAsset GetFont(FontWeightKind weight)
        {
            EnsureFallbacks();
            if (_fontCache.TryGetValue(weight, out var existing) && existing != null)
                return existing;

            string path = weight switch
            {
                FontWeightKind.OutfitMedium    => "Fonts/Outfit-Medium",
                FontWeightKind.OutfitSemiBold  => "Fonts/Outfit-SemiBold",
                FontWeightKind.OutfitBold      => "Fonts/Outfit-Bold",
                FontWeightKind.OutfitExtraBold => "Fonts/Outfit-ExtraBold",
                FontWeightKind.OutfitBlack     => "Fonts/Outfit-Black",
                FontWeightKind.CinzelSemiBold  => "Fonts/Cinzel-SemiBold",
                FontWeightKind.CinzelBold      => "Fonts/Cinzel-Bold",
                _                              => "Fonts/Outfit-Bold"
            };

            Font ttf = Resources.Load<Font>(path);
            if (ttf == null)
                return TMP_Settings.defaultFontAsset;

            var tmp = TMP_FontAsset.CreateFontAsset(ttf);
            if (tmp != null)
            {
                tmp.name = $"{weight}_Dynamic";
                tmp.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                var fb = new List<TMP_FontAsset>(2);
                if (_devanagariFallback != null) fb.Add(_devanagariFallback);
                if (_osFallback != null) fb.Add(_osFallback);
                tmp.fallbackFontAssetTable = fb;
                _fontCache[weight] = tmp;
            }
            return tmp ?? TMP_Settings.defaultFontAsset;
        }

        private static void EnsureFallbacks()
        {
            if (_fallbacksBuilt) return;
            _fallbacksBuilt = true;

            Font devTtf = Resources.Load<Font>("Fonts/NotoSansDevanagari");
            if (devTtf != null)
            {
                _devanagariFallback = TMP_FontAsset.CreateFontAsset(devTtf);
                if (_devanagariFallback != null)
                {
                    _devanagariFallback.name = "Devanagari_Dynamic";
                    _devanagariFallback.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                }
            }

            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Noto Sans CJK JP", "Roboto", "Segoe UI", "Arial Unicode MS", "Droid Sans Fallback" }, 32);
                if (osFont != null)
                {
                    _osFallback = TMP_FontAsset.CreateFontAsset(osFont);
                    if (_osFallback != null)
                    {
                        _osFallback.name = "OS_CJK_Fallback";
                        _osFallback.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                    }
                }
            }
            catch { }
        }

        public static void ClearCaches()
        {
            _spriteCache.Clear();
        }
    }
}

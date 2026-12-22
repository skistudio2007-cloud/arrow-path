using System.Collections.Generic;
using UnityEngine;

namespace ArrowGo.UI
{
    public enum UiIconKind
    {
        Back,
        Restart,
        Hint,
        SoundOn,
        SoundOff,
        Settings,
        Home,
        Star,
        Flame,
        Trophy,
        Heart,
        Close,
        Globe,
        Vibrate,
        Eye,
        Palette,
        Shield,
        Mail,
        Help,
        Lock,
        Sparkles,
        Check
    }

    /// <summary>
    /// Generates crisp, anti-aliased SDF rounded sprites and minimalist stroke icons once at boot.
    /// Zero external sprite clutter and minimal RAM footprint (&lt; 400 KB).
    /// </summary>
    public static class ProceduralUiSprites
    {
        private static Sprite _rounded24;
        private static Sprite _rounded16;
        private static Sprite _pill;
        private static Sprite _circle;
        private static Sprite _arrowHead;
        private static Sprite _tapRippleThin;
        private static Sprite _thinPillBorder;
        private static Sprite _thinCardBorder;
        private static Sprite _thinModalBorder;
        private static readonly Dictionary<UiIconKind, Sprite> _icons = new Dictionary<UiIconKind, Sprite>();
        private static readonly List<Texture2D> _createdTextures = new List<Texture2D>();
        private static readonly List<Sprite> _createdSprites = new List<Sprite>();

        public static Sprite Rounded24 => _rounded24 ??= CreateRoundedRectSprite("UI_Rounded24", 96, 24);
        public static Sprite Rounded16 => _rounded16 ??= CreateRoundedRectSprite("UI_Rounded16", 72, 16);
        public static Sprite Pill => _pill ??= CreateRoundedRectSprite("UI_Pill", 96, 47);
        public static Sprite Circle => _circle ??= CreateCircleSprite("UI_Circle", 64);
        public static Sprite ArrowHeadRight => _arrowHead ??= CreateArrowHeadSprite("UI_ArrowHeadRight", 96);
        /// <summary>Razor-thin circle ripple matching TapRippleOverlay.tsx (2px border, 0.08 fill alpha).</summary>
        public static Sprite TapRippleThin => _tapRippleThin ??= CreateTapRippleSprite("UI_TapRippleThin", 96);
        /// <summary>Crisp 1px-feel sliced pill border (replaces thick blurry pill_border).</summary>
        public static Sprite ThinPillBorder => _thinPillBorder ??= CreateRoundedBorderSprite("UI_ThinPillBorder", 96, 46, 3.0f);
        /// <summary>Crisp 1px-feel sliced card border (16dp radius).</summary>
        public static Sprite ThinCardBorder => _thinCardBorder ??= CreateRoundedBorderSprite("UI_ThinCardBorder", 96, 18, 2.5f);
        /// <summary>Crisp 1px-feel sliced modal border (24dp radius).</summary>
        public static Sprite ThinModalBorder => _thinModalBorder ??= CreateRoundedBorderSprite("UI_ThinModalBorder", 96, 26, 2.5f);

        public static Sprite GetIcon(UiIconKind kind)
        {
            if (_icons.TryGetValue(kind, out Sprite cached) && cached != null)
                return cached;
            Sprite s = BuildIcon(kind);
            _icons[kind] = s;
            return s;
        }

        private static Sprite CreateRoundedRectSprite(string name, int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float r = Mathf.Min(radius, half - 1f);
            float boxHalf = half - r - 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - boxHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - boxHalf);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float a = Mathf.Clamp01(0.5f - dist);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            _createdTextures.Add(tex);

            int border = Mathf.Min(size / 2 - 2, radius + 2);
            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = name;
            _createdSprites.Add(sprite);
            return sprite;
        }

        private static Sprite CreateCircleSprite(string name, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float rad = half - 1f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) - rad;
                    float a = Mathf.Clamp01(0.5f - dist);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            _createdTextures.Add(tex);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            _createdSprites.Add(sprite);
            return sprite;
        }

        private static Sprite CreateTapRippleSprite(string name, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float outerR = half - 1.5f;
            float borderW = 5.4f; // ~2px CSS border when rendered at 30dp
            float innerR = outerR - borderW;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                    float outerMask = Mathf.Clamp01(outerR + 0.7f - d);
                    float ringMask = Mathf.Clamp01(d - (innerR - 0.7f));
                    // 1.0 on thin border ring, subtle 0.16 translucent fill inside
                    float a = outerMask * Mathf.Lerp(0.16f, 1.0f, ringMask);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _createdTextures.Add(tex);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            _createdSprites.Add(sprite);
            return sprite;
        }

        private static Sprite CreateRoundedBorderSprite(string name, int size, int radius, float thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float r = Mathf.Min(radius, half - 1f);
            float boxHalf = half - r - 1.0f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - boxHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - boxHalf);
                    float sdf = Mathf.Sqrt(dx * dx + dy * dy) - r; // 0 at outer edge, negative inside
                    float outer = Mathf.Clamp01(0.55f - sdf);
                    float inner = Mathf.Clamp01(sdf + thickness + 0.55f);
                    float a = outer * inner;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _createdTextures.Add(tex);
            int border = Mathf.Min(size / 2 - 2, radius + 3);
            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = name;
            _createdSprites.Add(sprite);
            return sprite;
        }

        private static Sprite CreateArrowHeadSprite(string name, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[size * size];
            // Right-pointing sleek notched arrowhead matching buildArrowHeadAtPoint()
            Vector2 tip = new Vector2(0.92f, 0.50f);
            Vector2 topW = new Vector2(0.08f, 0.90f);
            Vector2 notch = new Vector2(0.30f, 0.50f);
            Vector2 botW = new Vector2(0.08f, 0.10f);

            static float PointToSeg(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                return Vector2.Distance(p, a + ab * t);
            }
            static float Cross2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
            static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                float d1 = Cross2(b - a, p - a);
                float d2 = Cross2(c - b, p - b);
                float d3 = Cross2(a - c, p - c);
                bool hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
                bool hasPos = d1 > 0f || d2 > 0f || d3 > 0f;
                return !(hasNeg && hasPos);
            }

            float aa = 1.6f / size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    bool inside = InTri(p, tip, topW, notch) || InTri(p, tip, notch, botW);
                    float edgeDist = Mathf.Min(
                        Mathf.Min(PointToSeg(p, tip, topW), PointToSeg(p, topW, notch)),
                        Mathf.Min(PointToSeg(p, notch, botW), PointToSeg(p, botW, tip)));
                    float a = inside ? 1f : Mathf.Clamp01(1f - edgeDist / aa);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            _createdTextures.Add(tex);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            _createdSprites.Add(sprite);
            return sprite;
        }

        private static Sprite BuildIcon(UiIconKind kind)
        {
            const int S = 64;
            float[] canvas = new float[S * S];

            void StampSegment(float x0, float y0, float x1, float y1, float thick)
            {
                Vector2 a = new Vector2(x0, y0) * S;
                Vector2 b = new Vector2(x1, y1) * S;
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float r = thick * S;

                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        Vector2 p = new Vector2(x, y);
                        float t = lenSq > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
                        float d = Vector2.Distance(p, a + ab * t) - r;
                        float cov = Mathf.Clamp01(0.6f - d);
                        int idx = y * S + x;
                        if (cov > canvas[idx]) canvas[idx] = cov;
                    }
                }
            }

            void StampRing(float cx, float cy, float rad, float thick)
            {
                Vector2 c = new Vector2(cx, cy) * S;
                float r = rad * S;
                float hw = thick * S;
                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        float d = Mathf.Abs(Vector2.Distance(new Vector2(x, y), c) - r) - hw;
                        float cov = Mathf.Clamp01(0.6f - d);
                        int idx = y * S + x;
                        if (cov > canvas[idx]) canvas[idx] = cov;
                    }
                }
            }

            void StampDisc(float cx, float cy, float rad)
            {
                Vector2 c = new Vector2(cx, cy) * S;
                float r = rad * S;
                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), c) - r;
                        float cov = Mathf.Clamp01(0.6f - d);
                        int idx = y * S + x;
                        if (cov > canvas[idx]) canvas[idx] = cov;
                    }
                }
            }

            const float lw = 0.042f;
            switch (kind)
            {
                case UiIconKind.Back:
                    StampSegment(0.24f, 0.50f, 0.78f, 0.50f, lw);
                    StampSegment(0.24f, 0.50f, 0.48f, 0.74f, lw);
                    StampSegment(0.24f, 0.50f, 0.48f, 0.26f, lw);
                    break;
                case UiIconKind.Restart:
                    StampRing(0.50f, 0.50f, 0.27f, 0.036f);
                    // Carve slight gap at top-left
                    for (int y = (int)(S * 0.52f); y < S; y++)
                        for (int x = 0; x < (int)(S * 0.46f); x++)
                            if (x + (S - y) < S * 0.75f) canvas[y * S + x] *= 0f;
                    StampSegment(0.24f, 0.68f, 0.41f, 0.68f, lw * 0.9f);
                    StampSegment(0.24f, 0.68f, 0.24f, 0.52f, lw * 0.9f);
                    break;
                case UiIconKind.Hint:
                    StampRing(0.50f, 0.60f, 0.21f, 0.036f);
                    StampSegment(0.41f, 0.26f, 0.59f, 0.26f, lw);
                    StampSegment(0.43f, 0.18f, 0.57f, 0.18f, lw * 0.85f);
                    StampSegment(0.50f, 0.36f, 0.50f, 0.44f, lw * 0.8f);
                    break;
                case UiIconKind.SoundOn:
                    StampSegment(0.24f, 0.42f, 0.24f, 0.58f, 0.06f);
                    StampSegment(0.24f, 0.42f, 0.46f, 0.26f, lw);
                    StampSegment(0.24f, 0.58f, 0.46f, 0.74f, lw);
                    StampSegment(0.46f, 0.26f, 0.46f, 0.74f, lw);
                    StampSegment(0.62f, 0.38f, 0.66f, 0.50f, lw * 0.85f);
                    StampSegment(0.66f, 0.50f, 0.62f, 0.62f, lw * 0.85f);
                    StampSegment(0.76f, 0.30f, 0.81f, 0.50f, lw * 0.85f);
                    StampSegment(0.81f, 0.50f, 0.76f, 0.70f, lw * 0.85f);
                    break;
                case UiIconKind.SoundOff:
                    StampSegment(0.24f, 0.42f, 0.24f, 0.58f, 0.06f);
                    StampSegment(0.46f, 0.26f, 0.46f, 0.74f, lw);
                    StampSegment(0.58f, 0.38f, 0.78f, 0.62f, lw);
                    StampSegment(0.58f, 0.62f, 0.78f, 0.38f, lw);
                    break;
                case UiIconKind.Settings:
                    StampRing(0.50f, 0.50f, 0.14f, 0.036f);
                    StampRing(0.50f, 0.50f, 0.27f, 0.034f);
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * Mathf.PI / 3f;
                        StampSegment(
                            0.50f + Mathf.Cos(ang) * 0.27f, 0.50f + Mathf.Sin(ang) * 0.27f,
                            0.50f + Mathf.Cos(ang) * 0.36f, 0.50f + Mathf.Sin(ang) * 0.36f, 0.044f);
                    }
                    break;
                case UiIconKind.Home:
                    StampSegment(0.20f, 0.52f, 0.50f, 0.79f, lw);
                    StampSegment(0.50f, 0.79f, 0.80f, 0.52f, lw);
                    StampSegment(0.28f, 0.52f, 0.28f, 0.22f, lw);
                    StampSegment(0.72f, 0.52f, 0.72f, 0.22f, lw);
                    StampSegment(0.28f, 0.22f, 0.72f, 0.22f, lw);
                    break;
                case UiIconKind.Star:
                    for (int i = 0; i < 5; i++)
                    {
                        float a0 = Mathf.PI * 0.5f + i * 2f * Mathf.PI / 5f;
                        float a1 = Mathf.PI * 0.5f + (i + 2) * 2f * Mathf.PI / 5f;
                        StampSegment(
                            0.50f + Mathf.Cos(a0) * 0.34f, 0.48f + Mathf.Sin(a0) * 0.34f,
                            0.50f + Mathf.Cos(a1) * 0.34f, 0.48f + Mathf.Sin(a1) * 0.34f, 0.042f);
                    }
                    StampDisc(0.50f, 0.48f, 0.16f);
                    break;
                case UiIconKind.Heart:
                    StampDisc(0.35f, 0.60f, 0.18f);
                    StampDisc(0.65f, 0.60f, 0.18f);
                    StampSegment(0.21f, 0.54f, 0.50f, 0.22f, 0.11f);
                    StampSegment(0.79f, 0.54f, 0.50f, 0.22f, 0.11f);
                    StampDisc(0.50f, 0.46f, 0.17f);
                    break;
                case UiIconKind.Flame:
                    StampDisc(0.50f, 0.38f, 0.21f);
                    StampSegment(0.50f, 0.79f, 0.33f, 0.42f, 0.08f);
                    StampSegment(0.50f, 0.79f, 0.67f, 0.42f, 0.08f);
                    break;
                case UiIconKind.Trophy:
                    StampSegment(0.28f, 0.76f, 0.72f, 0.76f, lw);
                    StampSegment(0.28f, 0.76f, 0.35f, 0.46f, lw);
                    StampSegment(0.72f, 0.76f, 0.65f, 0.46f, lw);
                    StampSegment(0.35f, 0.46f, 0.65f, 0.46f, lw);
                    StampSegment(0.50f, 0.46f, 0.50f, 0.24f, lw);
                    StampSegment(0.34f, 0.22f, 0.66f, 0.22f, lw);
                    break;
                case UiIconKind.Close:
                    StampSegment(0.28f, 0.28f, 0.72f, 0.72f, lw);
                    StampSegment(0.28f, 0.72f, 0.72f, 0.28f, lw);
                    break;
                case UiIconKind.Lock:
                    StampRing(0.50f, 0.64f, 0.16f, 0.036f);
                    StampSegment(0.30f, 0.26f, 0.70f, 0.26f, 0.08f);
                    StampSegment(0.30f, 0.44f, 0.70f, 0.44f, 0.08f);
                    break;
                case UiIconKind.Check:
                    StampSegment(0.24f, 0.50f, 0.42f, 0.31f, lw * 1.15f);
                    StampSegment(0.42f, 0.31f, 0.78f, 0.69f, lw * 1.15f);
                    break;
                default:
                    StampRing(0.50f, 0.50f, 0.26f, 0.036f);
                    StampDisc(0.50f, 0.50f, 0.08f);
                    break;
            }

            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = $"Icon_{kind}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[S * S];
            for (int i = 0; i < px.Length; i++)
            {
                px[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(canvas[i]) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _createdTextures.Add(tex);

            var spr = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            spr.name = tex.name;
            _createdSprites.Add(spr);
            return spr;
        }
    }
}

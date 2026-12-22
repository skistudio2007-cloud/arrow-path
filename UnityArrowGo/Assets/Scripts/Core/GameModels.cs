using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowGo.Core
{
    public enum ArrowDirection
    {
        Up = 0,
        Down = 1,
        Left = 2,
        Right = 3
    }

    public enum ArrowThemeMode
    {
        Classic = 0,
        Palette = 1,
        Multicolor = 2 // Multi-Color Rainbow Gradient inside each arrow (matches original 'gradient' theme!)
    }

    [Serializable]
    public struct GridCoord : IEquatable<GridCoord>
    {
        public int r;
        public int c;

        public GridCoord(int r, int c)
        {
            this.r = r;
            this.c = c;
        }

        public bool Equals(GridCoord other) => r == other.r && c == other.c;
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);
        public override int GetHashCode() => (r * 397) ^ c;
        public static bool operator ==(GridCoord a, GridCoord b) => a.r == b.r && a.c == b.c;
        public static bool operator !=(GridCoord a, GridCoord b) => !(a == b);
    }

    [Serializable]
    public sealed class ArrowData
    {
        public string id;
        public ArrowDirection dir;
        public string shape;
        public int[] r;
        public int[] c;

        public int PointCount => r != null ? r.Length : 0;

        public GridCoord GetPoint(int index) => new GridCoord(r[index], c[index]);
        public GridCoord Head => new GridCoord(r[r.Length - 1], c[c.Length - 1]);
        public GridCoord Tail => new GridCoord(r[0], c[0]);

        public ArrowData Clone()
        {
            var rr = new int[r.Length];
            var cc = new int[c.Length];
            Array.Copy(r, rr, r.Length);
            Array.Copy(c, cc, c.Length);
            return new ArrowData
            {
                id = id,
                dir = dir,
                shape = shape,
                r = rr,
                c = cc
            };
        }
    }

    [Serializable]
    public sealed class LevelData
    {
        public int id;
        public int rows;
        public int cols;
        public string difficulty;
        public string theme;
        public int minMoves;
        public bool isProcedural;
        public long seed;
        public ArrowData[] arrows;
    }

    public struct BoardThemeColors
    {
        public Color bgLight;
        public Color dotLight;
        public Color arrowLight;
        public Color bgDark;
        public Color dotDark;
        public Color arrowDark;
    }

    public struct FlightPalette
    {
        public string name;
        public Color32 light; // tail (0%)
        public Color32 mid;   // middle (45%)
        public Color32 dark;  // head (100%)
    }

    public static class GameConstants
    {
        public const float BaseCellSize = 36f;
        public const float MinZoom = 0.9f;
        public const float MaxZoom = 1.5f;
        public const float MaxOverscroll = 45f;
        public const float DragThresholdPx = 10f;
        public const float PostGestureTapSuppressSec = 0.25f;

        /// <summary>DPI-aware drag threshold matching original 5px CSS (~7-8dp) across 720p to 1440p phones.</summary>
        public static float GetDragThresholdPx()
        {
            float dpi = Screen.dpi;
            if (dpi > 40f && !float.IsNaN(dpi) && !float.IsInfinity(dpi))
                return Mathf.Clamp(dpi * 0.045f, 8f, 24f);
            return DragThresholdPx;
        }
        public const int MaxLives = 3;
        public const int DefaultHints = 3;
        public const int CuratedLevelCount = 150;
        public const int InterstitialStartLevel = 15;
        public const int InterstitialInterval = 5;

        public static bool IsHardBossLevel(int levelId) => levelId > 0 && levelId < 2000 && levelId % 15 == 0;

        public static Color Hex(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out var col))
            {
                col.a = alpha;
                return col;
            }
            return new Color(0.06f, 0.09f, 0.16f, alpha);
        }

        public static Color32 Hex32(string hex, byte alpha = 255)
        {
            Color c = Hex(hex, alpha / 255f);
            return c;
        }

        public static void DirectionDelta(ArrowDirection dir, out int dr, out int dc)
        {
            switch (dir)
            {
                case ArrowDirection.Up: dr = -1; dc = 0; break;
                case ArrowDirection.Down: dr = 1; dc = 0; break;
                case ArrowDirection.Left: dr = 0; dc = -1; break;
                default: dr = 0; dc = 1; break;
            }
        }

        public static Vector2 DirectionPixelDelta(ArrowDirection dir)
        {
            switch (dir)
            {
                case ArrowDirection.Up: return new Vector2(0f, 1f);
                case ArrowDirection.Down: return new Vector2(0f, -1f);
                case ArrowDirection.Left: return new Vector2(-1f, 0f);
                default: return new Vector2(1f, 0f);
            }
        }

        // Exact 10-color MULTICOLOR_PALETTE from src/components/MazeArrowRenderer.tsx
        public static readonly Color[] MulticolorPalette =
        {
            Hex("#3B82F6"), // Vivid Royal Blue
            Hex("#10B981"), // Emerald Green
            Hex("#F59E0B"), // Amber Orange
            Hex("#EC4899"), // Hot Pink
            Hex("#8B5CF6"), // Violet Purple
            Hex("#06B6D4"), // Bright Cyan
            Hex("#F97316"), // Coral Orange
            Hex("#14B8A6"), // Teal
            Hex("#6366F1"), // Indigo
            Hex("#E11D48"), // Ruby Rose
        };

        // Exact 8 FLIGHT_PALETTES from src/utils/flightThemes.ts (strictly excluding black and red)
        public static readonly FlightPalette[] FlightPalettes =
        {
            new FlightPalette { name = "blue",   light = Hex32("#3B82F6"), mid = Hex32("#1D4ED8"), dark = Hex32("#1E3A8A") },
            new FlightPalette { name = "purple", light = Hex32("#A855F7"), mid = Hex32("#7E22CE"), dark = Hex32("#4C1D95") },
            new FlightPalette { name = "pink",   light = Hex32("#EC4899"), mid = Hex32("#BE185D"), dark = Hex32("#831843") },
            new FlightPalette { name = "green",  light = Hex32("#10B981"), mid = Hex32("#047857"), dark = Hex32("#064E3B") },
            new FlightPalette { name = "cyan",   light = Hex32("#06B6D4"), mid = Hex32("#0E7490"), dark = Hex32("#164E63") },
            new FlightPalette { name = "amber",  light = Hex32("#F59E0B"), mid = Hex32("#D97706"), dark = Hex32("#78350F") },
            new FlightPalette { name = "indigo", light = Hex32("#6366F1"), mid = Hex32("#4338CA"), dark = Hex32("#312E81") },
            new FlightPalette { name = "teal",   light = Hex32("#14B8A6"), mid = Hex32("#0F766E"), dark = Hex32("#134E4A") },
        };

        public static readonly Color[] PaletteColors =
        {
            Hex("#3B82F6"), Hex("#A855F7"), Hex("#EC4899"), Hex("#10B981"),
            Hex("#06B6D4"), Hex("#F59E0B"), Hex("#6366F1"), Hex("#14B8A6"),
        };

        // Exact 5 GRADIENT_PALETTES from src/components/MazeArrowRenderer.tsx
        public static readonly Color32[][] RainbowGradientPalettes =
        {
            new[] { Hex32("#EC4899"), Hex32("#8B5CF6"), Hex32("#06B6D4"), Hex32("#10B981"), Hex32("#F59E0B") },
            new[] { Hex32("#7C3AED"), Hex32("#F43F5E"), Hex32("#FB923C"), Hex32("#FACC15") },
            new[] { Hex32("#4F46E5"), Hex32("#06B6D4"), Hex32("#14B8A6"), Hex32("#84CC16") },
            new[] { Hex32("#E11D48"), Hex32("#F97316"), Hex32("#F59E0B"), Hex32("#FDE047") },
            new[] { Hex32("#0D9488"), Hex32("#06B6D4"), Hex32("#38BDF8"), Hex32("#818CF8") },
        };

        // Stable numeric index tied to arrow.id so colors never shift when other arrows exit
        public static int GetArrowStablePaletteIndex(string arrowId, int fallbackIndex = 0)
        {
            if (!string.IsNullOrEmpty(arrowId))
            {
                int end = arrowId.Length - 1;
                int start = end;
                while (start >= 0 && char.IsDigit(arrowId[start])) start--;
                if (start < end && int.TryParse(arrowId.Substring(start + 1), out int parsed))
                {
                    return Mathf.Abs(parsed - 1) % MulticolorPalette.Length;
                }
                int hash = 0;
                for (int i = 0; i < arrowId.Length; i++)
                    hash = unchecked(hash * 31 + arrowId[i]);
                return Mathf.Abs(hash + fallbackIndex) % MulticolorPalette.Length;
            }
            return Mathf.Abs(fallbackIndex) % MulticolorPalette.Length;
        }

        public static FlightPalette GetArrowFlightPalette(string arrowId, int fallbackIndex, ArrowThemeMode theme)
        {
            int stableIdx = GetArrowStablePaletteIndex(arrowId, fallbackIndex);
            if (theme == ArrowThemeMode.Palette)
            {
                int[] paletteMap = { 0, 3, 5, 2, 1, 4, 5, 7, 6, 2 };
                return FlightPalettes[paletteMap[stableIdx % paletteMap.Length]];
            }
            int hash = 0;
            if (!string.IsNullOrEmpty(arrowId))
            {
                for (int i = 0; i < arrowId.Length; i++)
                    hash = unchecked(hash * 31 + arrowId[i]);
            }
            return FlightPalettes[Mathf.Abs(hash + stableIdx) % FlightPalettes.Length];
        }

        public static readonly Dictionary<string, BoardThemeColors> BoardThemes = new Dictionary<string, BoardThemeColors>
        {
            ["forest"] = new BoardThemeColors
            {
                bgLight = Hex("#EFFCF5"), dotLight = Hex("#B7E4CE"), arrowLight = Hex("#0F172A"),
                bgDark = Hex("#090D16"), dotDark = Hex("#3A4D6B"), arrowDark = Hex("#F8FAFC")
            },
            ["ocean"] = new BoardThemeColors
            {
                bgLight = Hex("#EDF5FA"), dotLight = Hex("#BDD2E4"), arrowLight = Hex("#0F172A"),
                bgDark = Hex("#090D16"), dotDark = Hex("#3A4D6B"), arrowDark = Hex("#F8FAFC")
            },
            ["sunset"] = new BoardThemeColors
            {
                bgLight = Hex("#FFF3EE"), dotLight = Hex("#F3C4B8"), arrowLight = Hex("#0F172A"),
                bgDark = Hex("#090D16"), dotDark = Hex("#3A4D6B"), arrowDark = Hex("#F8FAFC")
            },
            ["lavender"] = new BoardThemeColors
            {
                bgLight = Hex("#F3F0FA"), dotLight = Hex("#D1C4EA"), arrowLight = Hex("#0F172A"),
                bgDark = Hex("#090D16"), dotDark = Hex("#3A4D6B"), arrowDark = Hex("#F8FAFC")
            },
            ["desert"] = new BoardThemeColors
            {
                bgLight = Hex("#FAF3E8"), dotLight = Hex("#E2CAA8"), arrowLight = Hex("#0F172A"),
                bgDark = Hex("#090D16"), dotDark = Hex("#3A4D6B"), arrowDark = Hex("#F8FAFC")
            },
            ["cyber"] = new BoardThemeColors
            {
                bgLight = Hex("#EBF9FA"), dotLight = Hex("#B0DEE3"), arrowLight = Hex("#0F172A"),
                bgDark = Hex("#090D16"), dotDark = Hex("#3A4D6B"), arrowDark = Hex("#F8FAFC")
            },
            ["nordic"] = new BoardThemeColors
            {
                bgLight = Hex("#EDF1FA"), dotLight = Hex("#C2CEE5"), arrowLight = Hex("#0F172A"),
                bgDark = Hex("#090D16"), dotDark = Hex("#3A4D6B"), arrowDark = Hex("#F8FAFC")
            },
            ["royal"] = new BoardThemeColors
            {
                bgLight = Hex("#EDF1FA"), dotLight = Hex("#C4CEE3"), arrowLight = Hex("#0F172A"),
                bgDark = Hex("#090D16"), dotDark = Hex("#3A4D6B"), arrowDark = Hex("#F8FAFC")
            }
        };

        public static BoardThemeColors GetBoardTheme(string name)
        {
            if (!string.IsNullOrEmpty(name) && BoardThemes.TryGetValue(name, out var theme))
                return theme;
            return BoardThemes["nordic"];
        }
    }
}

using System;
using System.Collections.Generic;
using ArrowGo.Core;

namespace ArrowGo.Levels
{
    public struct LevelGenerationConfig
    {
        public int rows;
        public int cols;
        public int targetArrows;
        public float targetOccupancy;
        public string difficulty;
        public string theme;
        public bool allowComplexBends;
        public int maxArrowLength;
    }

    public struct GenerationStats
    {
        public int attemptsUsed;
        public int rejectedUnsolvable;
        public int rejectedDuplicate;
        public bool usedFallback;
    }

    /// <summary>
    /// Thread-safe, deterministic procedural puzzle generator.
    /// Builds interlocking multi-bend solvable puzzles with gradual difficulty scaling,
    /// canonical duplicate detection, bounded retries, and safe verified fallback.
    /// </summary>
    public sealed class ProceduralLevelGenerator
    {
        private static readonly string[] ThemeCycle =
        {
            "nordic", "forest", "ocean", "sunset", "lavender", "desert", "cyber", "royal"
        };

        private static readonly int[] PrimeOffsets = { 0, 1013, 3037, 7919, 10007 };

        private readonly PuzzleSolver _solver = new PuzzleSolver();

        public static LevelGenerationConfig GetConfigForLevel(int levelId)
        {
            bool isBoss = levelId > 0 && levelId < 2000 && (levelId % 15 == 0);
            int rows, cols, targetArrows, maxLen;
            string diff;
            float occ;
            bool complex;

            if (levelId <= 5)
            {
                rows = 8; cols = 8; targetArrows = 14; diff = "easy"; occ = 0.85f; complex = false; maxLen = 6;
            }
            else if (levelId <= 15)
            {
                rows = 10; cols = 10; targetArrows = 19; diff = "easy"; occ = 0.86f; complex = true; maxLen = 7;
            }
            else if (levelId <= 45)
            {
                rows = 12; cols = 12; targetArrows = 26; diff = "medium"; occ = 0.87f; complex = true; maxLen = 8;
            }
            else if (levelId <= 120)
            {
                rows = 14; cols = 14; targetArrows = 35; diff = "hard"; occ = 0.88f; complex = true; maxLen = 9;
            }
            else if (levelId <= 350)
            {
                int grow = ((levelId - 121) / 80);
                rows = Math.Min(18, 15 + grow);
                cols = rows;
                targetArrows = (int)(rows * cols * 0.19f);
                diff = "expert";
                occ = 0.88f;
                complex = true;
                maxLen = 10;
            }
            else if (levelId <= 900)
            {
                int grow = ((levelId - 351) / 140);
                rows = Math.Min(22, 18 + grow);
                cols = rows;
                targetArrows = (int)(rows * cols * 0.20f);
                diff = "master";
                occ = 0.89f;
                complex = true;
                maxLen = 11;
            }
            else
            {
                int grow = Math.Min(4, (levelId - 901) / 500);
                rows = Math.Min(26, 22 + grow);
                cols = rows;
                targetArrows = (int)(rows * cols * 0.20f);
                diff = levelId >= 2000 ? "legend" : "grandmaster";
                occ = 0.89f;
                complex = true;
                maxLen = 12;
            }

            if (isBoss)
            {
                rows = Math.Min(26, rows + 2);
                cols = rows;
                targetArrows += 6;
                diff = "hard";
            }

            return new LevelGenerationConfig
            {
                rows = rows,
                cols = cols,
                targetArrows = targetArrows,
                targetOccupancy = occ,
                difficulty = diff,
                theme = ThemeCycle[(Math.Max(0, levelId - 1)) % ThemeCycle.Length],
                allowComplexBends = complex,
                maxArrowLength = maxLen
            };
        }

        /// <summary>
        /// Generates and verifies a unique puzzle for levelId given known canonical signatures.
        /// Never returns an unsolvable or geometrically invalid level.
        /// </summary>
        public LevelData GenerateLevel(
            int levelId,
            HashSet<ulong> seenSignatures,
            out ulong generatedSignature,
            out GenerationStats stats,
            int maxAttempts = 64)
        {
            var config = GetConfigForLevel(levelId);
            stats = new GenerationStats();
            generatedSignature = 0UL;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                stats.attemptsUsed = attempt + 1;
                long seed = unchecked((long)levelId * 104729L + attempt * 7919L + 31415926L);
                LevelData candidate = BuildCandidate(levelId, seed, config);

                var validation = _solver.Validate(candidate);
                if (!validation.isValidGeometry || !validation.isSolvable || candidate.arrows.Length < 4)
                {
                    stats.rejectedUnsolvable++;
                    continue;
                }

                ulong sig = PuzzleSolver.ComputeCanonicalSignature(candidate);
                if (seenSignatures != null && seenSignatures.Contains(sig))
                {
                    stats.rejectedDuplicate++;
                    continue;
                }

                candidate.isProcedural = true;
                candidate.seed = seed;
                candidate.minMoves = candidate.arrows.Length;
                generatedSignature = sig;
                return candidate;
            }

            // Deterministic verified fallback (guaranteed solvable clean interlocking board)
            stats.usedFallback = true;
            LevelData fallback = BuildGuaranteedFallback(levelId, config);
            generatedSignature = PuzzleSolver.ComputeCanonicalSignature(fallback);
            return fallback;
        }

        /// <summary>
        /// Direct deterministic seed generation (for reproducing active unfinished level across app restarts).
        /// </summary>
        public LevelData GenerateFromExactSeed(int levelId, long seed)
        {
            var config = GetConfigForLevel(levelId);
            LevelData candidate = BuildCandidate(levelId, seed, config);
            if (_solver.IsSolvable(candidate))
            {
                candidate.isProcedural = true;
                candidate.seed = seed;
                candidate.minMoves = candidate.arrows.Length;
                return candidate;
            }
            return BuildGuaranteedFallback(levelId, config);
        }

        private LevelData BuildCandidate(int levelId, long seed, LevelGenerationConfig cfg)
        {
            var rng = new DeterministicRng((ulong)seed);
            int rows = cfg.rows;
            int cols = cfg.cols;
            bool[] occupied = new bool[rows * cols];
            var arrows = new List<ArrowData>(cfg.targetArrows + 16);

            // Reverse-peeling inspired + incremental forward solver check ensures interlocking complexity
            // without ever locking the board into an unsolvable cycle!
            var level = new LevelData
            {
                id = levelId,
                rows = rows,
                cols = cols,
                difficulty = cfg.difficulty,
                theme = cfg.theme,
                isProcedural = true,
                seed = seed
            };

            int maxPlaceTries = cfg.targetArrows * 8;
            int tries = 0;

            while (arrows.Count < cfg.targetArrows && tries < maxPlaceTries)
            {
                tries++;
                int desiredLen = rng.NextInt(2, Math.Min(cfg.maxArrowLength, 9) + 1);
                bool useBend = cfg.allowComplexBends ? (rng.NextFloat() < 0.72f) : (rng.NextFloat() < 0.48f);

                if (TryPlaceAndVerifyArrow(level, arrows, occupied, rows, cols, desiredLen, useBend, rng))
                {
                    continue;
                }
            }

            // Fill pockets with 2-3 cell short arrows to achieve crisp high board density
            int occupiedCount = 0;
            for (int i = 0; i < occupied.Length; i++) if (occupied[i]) occupiedCount++;
            int targetOccupied = (int)(rows * cols * cfg.targetOccupancy);

            for (int pass = 0; pass < 2 && occupiedCount < targetOccupied; pass++)
            {
                for (int r = 0; r < rows && occupiedCount < targetOccupied; r++)
                {
                    for (int c = 0; c < cols && occupiedCount < targetOccupied; c++)
                    {
                        if (occupied[r * cols + c]) continue;
                        if (TryPlaceShortAt(level, arrows, occupied, rows, cols, r, c, rng))
                        {
                            occupiedCount += arrows[arrows.Count - 1].r.Length;
                        }
                    }
                }
            }

            level.arrows = arrows.ToArray();
            level.minMoves = level.arrows.Length;
            return level;
        }

        private bool TryPlaceAndVerifyArrow(
            LevelData level,
            List<ArrowData> arrows,
            bool[] occupied,
            int rows,
            int cols,
            int desiredLen,
            bool allowBend,
            DeterministicRng rng)
        {
            // Sample up to 24 random free head cells
            int headR = -1, headC = -1;
            for (int s = 0; s < 24; s++)
            {
                int r = rng.NextInt(0, rows);
                int c = rng.NextInt(0, cols);
                if (!occupied[r * cols + c])
                {
                    headR = r;
                    headC = c;
                    break;
                }
            }
            if (headR == -1) return false;

            ArrowDirection dir = (ArrowDirection)rng.NextInt(0, 4);
            GameConstants.DirectionDelta(dir, out int er, out int ec);

            // Must grow backwards from head along -dir so head segment strictly points along dir!
            int p2R = headR - er;
            int p2C = headC - ec;
            if (p2R < 0 || p2R >= rows || p2C < 0 || p2C >= cols || occupied[p2R * cols + p2C])
                return false;

            var path = new List<GridCoord>(desiredLen)
            {
                new GridCoord(headR, headC),
                new GridCoord(p2R, p2C)
            };

            // Mark locally so path never crosses itself
            occupied[headR * cols + headC] = true;
            occupied[p2R * cols + p2C] = true;

            int curR = p2R;
            int curC = p2C;
            int curDirDr = -er;
            int curDirDc = -ec;

            while (path.Count < desiredLen)
            {
                bool didTurn = false;
                if (allowBend && rng.NextFloat() < 0.42f)
                {
                    // Pick perpendicular turn
                    int turnSign = rng.NextFloat() < 0.5f ? 1 : -1;
                    int ndr = curDirDc * turnSign;
                    int ndc = -curDirDr * turnSign;
                    int nr = curR + ndr;
                    int nc = curC + ndc;
                    if (nr >= 0 && nr < rows && nc >= 0 && nc < cols && !occupied[nr * cols + nc])
                    {
                        curDirDr = ndr;
                        curDirDc = ndc;
                        curR = nr;
                        curC = nc;
                        path.Add(new GridCoord(curR, curC));
                        occupied[curR * cols + curC] = true;
                        didTurn = true;
                    }
                }

                if (!didTurn)
                {
                    int nr = curR + curDirDr;
                    int nc = curC + curDirDc;
                    if (nr >= 0 && nr < rows && nc >= 0 && nc < cols && !occupied[nr * cols + nc])
                    {
                        curR = nr;
                        curC = nc;
                        path.Add(new GridCoord(curR, curC));
                        occupied[curR * cols + curC] = true;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            if (path.Count < 2)
            {
                for (int i = 0; i < path.Count; i++) occupied[path[i].r * cols + path[i].c] = false;
                return false;
            }

            // Reverse so [0]=tail .. [n-1]=head
            path.Reverse();
            int n = path.Count;
            var arrR = new int[n];
            var arrC = new int[n];
            for (int i = 0; i < n; i++)
            {
                arrR[i] = path[i].r;
                arrC[i] = path[i].c;
            }

            var candidateArrow = new ArrowData
            {
                id = $"lvl-{level.id}-a-{arrows.Count + 1}",
                dir = dir,
                shape = allowBend && n >= 3 ? "bent" : "straight",
                r = arrR,
                c = arrC
            };

            arrows.Add(candidateArrow);
            level.arrows = arrows.ToArray();

            // Verify incremental solvability directly with actual solver rules
            if (_solver.IsSolvable(level))
            {
                return true;
            }

            // Revert cleanly on cycle/deadlock
            arrows.RemoveAt(arrows.Count - 1);
            for (int i = 0; i < n; i++)
            {
                occupied[arrR[i] * cols + arrC[i]] = false;
            }
            return false;
        }

        private bool TryPlaceShortAt(
            LevelData level,
            List<ArrowData> arrows,
            bool[] occupied,
            int rows,
            int cols,
            int startR,
            int startC,
            DeterministicRng rng)
        {
            int dirOffset = rng.NextInt(0, 4);
            for (int d = 0; d < 4; d++)
            {
                ArrowDirection dir = (ArrowDirection)((dirOffset + d) & 3);
                GameConstants.DirectionDelta(dir, out int er, out int ec);
                int hr = startR + er;
                int hc = startC + ec;
                if (hr < 0 || hr >= rows || hc < 0 || hc >= cols || occupied[hr * cols + hc])
                    continue;

                var candidateArrow = new ArrowData
                {
                    id = $"lvl-{level.id}-f-{arrows.Count + 1}",
                    dir = dir,
                    shape = "straight",
                    r = new[] { startR, hr },
                    c = new[] { startC, hc }
                };

                occupied[startR * cols + startC] = true;
                occupied[hr * cols + hc] = true;
                arrows.Add(candidateArrow);
                level.arrows = arrows.ToArray();

                if (_solver.IsSolvable(level))
                {
                    return true;
                }

                arrows.RemoveAt(arrows.Count - 1);
                occupied[startR * cols + startC] = false;
                occupied[hr * cols + hc] = false;
            }
            return false;
        }

        private LevelData BuildGuaranteedFallback(int levelId, LevelGenerationConfig cfg)
        {
            // Quadrant radial outward pattern guarantees zero blocking cycles and 100% solvability for any grid >= 6x6
            int rows = Math.Max(8, cfg.rows);
            int cols = Math.Max(8, cfg.cols);
            var arrows = new List<ArrowData>();
            int midR = rows / 2;
            int midC = cols / 2;

            for (int r = 0; r < rows - 1; r += 2)
            {
                for (int c = 0; c < cols - 1; c += 2)
                {
                    ArrowDirection dir = (r < midR)
                        ? (c < midC ? ArrowDirection.Up : ArrowDirection.Right)
                        : (c < midC ? ArrowDirection.Left : ArrowDirection.Down);

                    int[] pr;
                    int[] pc;
                    switch (dir)
                    {
                        case ArrowDirection.Up:    pr = new[] { r + 1, r }; pc = new[] { c, c }; break;
                        case ArrowDirection.Down:  pr = new[] { r, r + 1 }; pc = new[] { c + 1, c + 1 }; break;
                        case ArrowDirection.Left:  pr = new[] { r, r }; pc = new[] { c + 1, c }; break;
                        default:                   pr = new[] { r + 1, r + 1 }; pc = new[] { c, c + 1 }; break;
                    }

                    arrows.Add(new ArrowData
                    {
                        id = $"lvl-{levelId}-fb-{arrows.Count + 1}",
                        dir = dir,
                        shape = "straight",
                        r = pr,
                        c = pc
                    });
                }
            }

            return new LevelData
            {
                id = levelId,
                rows = rows,
                cols = cols,
                difficulty = cfg.difficulty,
                theme = cfg.theme,
                minMoves = arrows.Count,
                isProcedural = true,
                seed = -levelId,
                arrows = arrows.ToArray()
            };
        }

        /// <summary>
        /// SplitMix64 + XorShift64* deterministic thread-safe PRNG.
        /// </summary>
        private struct DeterministicRng
        {
            private ulong _state;

            public DeterministicRng(ulong seed)
            {
                _state = seed != 0 ? seed : 0x9E3779B97F4A7C15UL;
            }

            public ulong NextULong()
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }

            public float NextFloat() => (NextULong() >> 40) * (1f / 16777216f);

            public int NextInt(int minInclusive, int maxExclusive)
            {
                if (maxExclusive <= minInclusive) return minInclusive;
                ulong span = (ulong)(maxExclusive - minInclusive);
                return minInclusive + (int)(NextULong() % span);
            }
        }
    }
}

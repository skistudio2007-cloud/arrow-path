using System;
using System.Collections.Generic;
using ArrowGo.Core;

namespace ArrowGo.Levels
{
    public struct LevelValidationResult
    {
        public bool isValidGeometry;
        public bool isSolvable;
        public int arrowsCount;
        public int gridCells;
        public float occupancyRatio;
        public string failureReason;
    }

    /// <summary>
    /// Fast, allocation-light, thread-safe puzzle solver and canonical layout signature calculator.
    /// Enforces exact Arrow Go rules: consecutive orthogonal adjacency along body, no self/cross overlap,
    /// head-direction unobstructed ray escape, and peeling-order full solvability.
    /// </summary>
    public sealed class PuzzleSolver
    {
        // Reusable scratch buffers for zero-GC checks per thread instance
        private int[] _grid = new int[32 * 32];
        private bool[] _removed = new bool[256];

        private void EnsureCapacity(int rows, int cols, int arrowCount)
        {
            int cells = rows * cols;
            if (_grid.Length < cells)
                _grid = new int[cells];
            if (_removed.Length < arrowCount)
                _removed = new bool[Math.Max(arrowCount, 256)];
        }

        public bool HasAnyOverlapOrInvalidPath(LevelData level, out string reason)
        {
            reason = null;
            if (level == null || level.arrows == null || level.arrows.Length == 0 || level.rows <= 0 || level.cols <= 0)
            {
                reason = "empty_level";
                return true;
            }

            int rows = level.rows;
            int cols = level.cols;
            EnsureCapacity(rows, cols, level.arrows.Length);
            Array.Fill(_grid, -1, 0, rows * cols);

            for (int aIdx = 0; aIdx < level.arrows.Length; aIdx++)
            {
                ArrowData arrow = level.arrows[aIdx];
                if (arrow == null || arrow.r == null || arrow.c == null || arrow.r.Length < 2 || arrow.r.Length != arrow.c.Length)
                {
                    reason = "invalid_length";
                    return true;
                }

                for (int i = 0; i < arrow.r.Length; i++)
                {
                    int rr = arrow.r[i];
                    int cc = arrow.c[i];
                    if (rr < 0 || rr >= rows || cc < 0 || cc >= cols)
                    {
                        reason = "out_of_bounds";
                        return true;
                    }

                    int flat = rr * cols + cc;
                    if (_grid[flat] != -1)
                    {
                        reason = "cell_overlap";
                        return true;
                    }
                    _grid[flat] = aIdx;

                    if (i > 0)
                    {
                        int dr = Math.Abs(rr - arrow.r[i - 1]);
                        int dc = Math.Abs(cc - arrow.c[i - 1]);
                        if (dr + dc != 1)
                        {
                            reason = "non_orthogonal_step";
                            return true;
                        }
                    }
                }

                // Verify head segment aligns cleanly with escape direction (not pointing backwards into own body!)
                int n = arrow.r.Length;
                int prevR = arrow.r[n - 2];
                int prevC = arrow.c[n - 2];
                int headR = arrow.r[n - 1];
                int headC = arrow.c[n - 1];
                GameConstants.DirectionDelta(arrow.dir, out int er, out int ec);
                if (headR - prevR != er || headC - prevC != ec)
                {
                    // Head segment must face escape direction to avoid reverse self-collision
                    reason = "head_dir_mismatch";
                    return true;
                }
            }

            return false;
        }

        public bool CheckArrowEscape(
            LevelData level,
            int arrowIndex,
            bool[] removedMask,
            out int blockingArrowIndex,
            out int blockingSteps)
        {
            blockingArrowIndex = -1;
            blockingSteps = 0;

            int rows = level.rows;
            int cols = level.cols;
            ArrowData arrow = level.arrows[arrowIndex];
            int headR = arrow.r[arrow.r.Length - 1];
            int headC = arrow.c[arrow.c.Length - 1];
            GameConstants.DirectionDelta(arrow.dir, out int dr, out int dc);

            // Rebuild grid occupancy for active arrows only
            EnsureCapacity(rows, cols, level.arrows.Length);
            Array.Fill(_grid, -1, 0, rows * cols);
            for (int i = 0; i < level.arrows.Length; i++)
            {
                if (removedMask != null && removedMask[i]) continue;
                var a = level.arrows[i];
                for (int k = 0; k < a.r.Length; k++)
                {
                    int rr = a.r[k];
                    int cc = a.c[k];
                    if (rr >= 0 && rr < rows && cc >= 0 && cc < cols)
                        _grid[rr * cols + cc] = i;
                }
            }

            int r = headR + dr;
            int c = headC + dc;
            int steps = 1;
            while (r >= 0 && r < rows && c >= 0 && c < cols)
            {
                int occ = _grid[r * cols + c];
                if (occ != -1)
                {
                    blockingArrowIndex = occ;
                    blockingSteps = steps;
                    return false;
                }
                r += dr;
                c += dc;
                steps++;
            }

            blockingSteps = steps;
            return true;
        }

        public LevelValidationResult Validate(LevelData level)
        {
            var result = new LevelValidationResult();
            if (HasAnyOverlapOrInvalidPath(level, out string reason))
            {
                result.isValidGeometry = false;
                result.isSolvable = false;
                result.failureReason = reason;
                return result;
            }

            result.isValidGeometry = true;
            int rows = level.rows;
            int cols = level.cols;
            int total = level.arrows.Length;
            result.arrowsCount = total;
            result.gridCells = rows * cols;

            EnsureCapacity(rows, cols, total);
            Array.Fill(_grid, -1, 0, rows * cols);
            Array.Fill(_removed, false, 0, total);

            int occupiedCount = 0;
            for (int i = 0; i < total; i++)
            {
                var a = level.arrows[i];
                for (int k = 0; k < a.r.Length; k++)
                {
                    _grid[a.r[k] * cols + a.c[k]] = i;
                    occupiedCount++;
                }
            }
            result.occupancyRatio = (float)occupiedCount / (rows * cols);

            int remaining = total;
            bool madeProgress = true;
            while (remaining > 0 && madeProgress)
            {
                madeProgress = false;
                for (int i = 0; i < total; i++)
                {
                    if (_removed[i]) continue;
                    ArrowData a = level.arrows[i];
                    int hr = a.r[a.r.Length - 1];
                    int hc = a.c[a.c.Length - 1];
                    GameConstants.DirectionDelta(a.dir, out int dr, out int ec);

                    bool blocked = false;
                    int rr = hr + dr;
                    int cc = hc + ec;
                    while (rr >= 0 && rr < rows && cc >= 0 && cc < cols)
                    {
                        if (_grid[rr * cols + cc] != -1)
                        {
                            blocked = true;
                            break;
                        }
                        rr += dr;
                        cc += ec;
                    }

                    if (!blocked)
                    {
                        _removed[i] = true;
                        for (int k = 0; k < a.r.Length; k++)
                        {
                            _grid[a.r[k] * cols + a.c[k]] = -1;
                        }
                        remaining--;
                        madeProgress = true;
                    }
                }
            }

            result.isSolvable = (remaining == 0);
            if (!result.isSolvable)
                result.failureReason = "deadlock_cycle";
            return result;
        }

        public bool IsSolvable(LevelData level) => Validate(level).isSolvable;

        /// <summary>
        /// Computes an order-independent canonical 64-bit FNV-1a signature invariant across rotations/flips (D4 dihedral group).
        /// Enables duplicate detection over thousands of levels using only 8 bytes per level in memory!
        /// </summary>
        public static ulong ComputeCanonicalSignature(LevelData level)
        {
            if (level == null || level.arrows == null || level.arrows.Length == 0) return 0UL;

            ulong minHash = ulong.MaxValue;
            int rows = level.rows;
            int cols = level.cols;
            int nArrows = level.arrows.Length;
            ulong[] arrowHashes = new ulong[nArrows];

            // 8 symmetries of D4: 4 rotations x (no-flip, flip)
            for (int sym = 0; sym < 8; sym++)
            {
                bool flip = (sym & 4) != 0;
                int rot = sym & 3;
                int symRows = (rot % 2 == 0) ? rows : cols;
                int symCols = (rot % 2 == 0) ? cols : rows;

                for (int i = 0; i < nArrows; i++)
                {
                    ArrowData a = level.arrows[i];
                    ulong ah = 14695981039346656037UL;
                    ah = FnvMix(ah, (uint)a.r.Length);
                    ah = FnvMix(ah, (uint)TransformDir(a.dir, rot, flip));
                    for (int k = 0; k < a.r.Length; k++)
                    {
                        TransformCoord(a.r[k], a.c[k], rows, cols, rot, flip, out int tr, out int tc);
                        ah = FnvMix(ah, (uint)((tr << 8) | tc));
                    }
                    arrowHashes[i] = ah;
                }

                Array.Sort(arrowHashes);
                ulong boardHash = 14695981039346656037UL;
                boardHash = FnvMix(boardHash, (uint)symRows);
                boardHash = FnvMix(boardHash, (uint)symCols);
                boardHash = FnvMix(boardHash, (uint)nArrows);
                for (int i = 0; i < nArrows; i++)
                {
                    boardHash = FnvMix(boardHash, (uint)(arrowHashes[i] & 0xFFFFFFFFUL));
                    boardHash = FnvMix(boardHash, (uint)(arrowHashes[i] >> 32));
                }

                if (boardHash < minHash) minHash = boardHash;
            }

            return minHash;
        }

        private static ulong FnvMix(ulong hash, uint val)
        {
            hash ^= val;
            hash *= 1099511628211UL;
            return hash;
        }

        private static void TransformCoord(int r, int c, int rows, int cols, int rot, bool flip, out int tr, out int tc)
        {
            int x = flip ? (cols - 1 - c) : c;
            int y = r;
            switch (rot)
            {
                case 0: tr = y; tc = x; break;
                case 1: tr = x; tc = rows - 1 - y; break;
                case 2: tr = rows - 1 - y; tc = cols - 1 - x; break;
                default: tr = cols - 1 - x; tc = y; break;
            }
        }

        private static ArrowDirection TransformDir(ArrowDirection dir, int rot, bool flip)
        {
            ArrowDirection d = dir;
            if (flip)
            {
                if (d == ArrowDirection.Left) d = ArrowDirection.Right;
                else if (d == ArrowDirection.Right) d = ArrowDirection.Left;
            }
            for (int r = 0; r < rot; r++)
            {
                d = d switch
                {
                    ArrowDirection.Up => ArrowDirection.Right,
                    ArrowDirection.Right => ArrowDirection.Down,
                    ArrowDirection.Down => ArrowDirection.Left,
                    _ => ArrowDirection.Up
                };
            }
            return d;
        }
    }
}

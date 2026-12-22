using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ArrowGo.Core;
using UnityEngine;

namespace ArrowGo.Levels
{
    /// <summary>
    /// Hybrid level orchestrator (Curated onboarding 1..150 + Procedural 151+):
    /// - Keeps ONLY active level and 1 preloaded next level in memory (Point 2).
    /// - Releases completed level resources immediately.
    /// - Tracks compact 64-bit canonical signatures without keeping old puzzle objects.
    /// </summary>
    public sealed class LevelRepository
    {
        private readonly ProceduralLevelGenerator _generator = new ProceduralLevelGenerator();
        private readonly PuzzleSolver _solver = new PuzzleSolver();
        private readonly HashSet<ulong> _seenSignatures = new HashSet<ulong>();
        private readonly Queue<ulong> _signatureOrder = new Queue<ulong>();
        private const int MaxSignatureHistory = 2048;

        private LevelData _preloadedNext;
        private int _preloadedNextId = -1;
        private CancellationTokenSource _preloadCts;
        private readonly object _lock = new object();

        public void SeedHistory(ulong[] savedSignatures)
        {
            if (savedSignatures == null) return;
            lock (_lock)
            {
                for (int i = 0; i < savedSignatures.Length; i++)
                {
                    if (_seenSignatures.Add(savedSignatures[i]))
                        _signatureOrder.Enqueue(savedSignatures[i]);
                }
                TrimHistoryLocked();
            }
        }

        public ulong[] ExportHistorySnapshot(int maxCount = 512)
        {
            lock (_lock)
            {
                int count = Math.Min(_signatureOrder.Count, maxCount);
                var all = _signatureOrder.ToArray();
                if (all.Length <= count) return all;
                var tail = new ulong[count];
                Array.Copy(all, all.Length - count, tail, 0, count);
                return tail;
            }
        }

        /// <summary>
        /// Synchronously loads or generates the requested level, using the preloaded cache if ready.
        /// </summary>
        public LevelData AcquireLevel(int levelId, long savedSeedIfProcedural = 0)
        {
            lock (_lock)
            {
                if (_preloadedNext != null && _preloadedNextId == levelId &&
                    (savedSeedIfProcedural == 0 || _preloadedNext.seed == savedSeedIfProcedural))
                {
                    LevelData ready = _preloadedNext;
                    _preloadedNext = null;
                    _preloadedNextId = -1;
                    return ready;
                }
            }

            if (levelId >= 1 && levelId <= GameConstants.CuratedLevelCount)
            {
                LevelData curated = LoadCuratedFromResources(levelId);
                if (curated != null && _solver.IsSolvable(curated))
                {
                    RecordSignature(PuzzleSolver.ComputeCanonicalSignature(curated));
                    return curated;
                }
            }

            if (savedSeedIfProcedural != 0)
            {
                LevelData resumed = _generator.GenerateFromExactSeed(levelId, savedSeedIfProcedural);
                RecordSignature(PuzzleSolver.ComputeCanonicalSignature(resumed));
                return resumed;
            }

            HashSet<ulong> snapshot;
            lock (_lock) snapshot = new HashSet<ulong>(_seenSignatures);

            LevelData generated = _generator.GenerateLevel(levelId, snapshot, out ulong sig, out _);
            RecordSignature(sig);
            return generated;
        }

        /// <summary>
        /// Prepares the upcoming level on a background thread so next-level transition is instantaneous (0 loading screen).
        /// </summary>
        public void PreloadNextInBackground(int nextLevelId)
        {
            lock (_lock)
            {
                if (_preloadedNextId == nextLevelId && _preloadedNext != null)
                    return;
            }

            _preloadCts?.Cancel();
            _preloadCts?.Dispose();
            _preloadCts = new CancellationTokenSource();
            var ct = _preloadCts.Token;

            // Load curated JSON on main thread quickly if <= 150, else generate strictly off main thread!
            if (nextLevelId >= 1 && nextLevelId <= GameConstants.CuratedLevelCount)
            {
                LevelData curated = LoadCuratedFromResources(nextLevelId);
                if (curated != null && _solver.IsSolvable(curated))
                {
                    lock (_lock)
                    {
                        _preloadedNext = curated;
                        _preloadedNextId = nextLevelId;
                    }
                    RecordSignature(PuzzleSolver.ComputeCanonicalSignature(curated));
                    return;
                }
            }

            HashSet<ulong> snapshot;
            lock (_lock) snapshot = new HashSet<ulong>(_seenSignatures);

            Task.Run(() =>
            {
                if (ct.IsCancellationRequested) return;
                LevelData generated = _generator.GenerateLevel(nextLevelId, snapshot, out ulong sig, out _);
                if (ct.IsCancellationRequested) return;

                lock (_lock)
                {
                    _preloadedNext = generated;
                    _preloadedNextId = nextLevelId;
                }
                RecordSignature(sig);
            }, ct);
        }

        public void ReleaseCurrentCaches()
        {
            _preloadCts?.Cancel();
            lock (_lock)
            {
                _preloadedNext = null;
                _preloadedNextId = -1;
            }
        }

        private LevelData LoadCuratedFromResources(int levelId)
        {
            string resPath = $"Levels/lvl_{levelId:D3}";
            TextAsset asset = Resources.Load<TextAsset>(resPath);
            if (asset == null) return null;

            LevelData data = JsonUtility.FromJson<LevelData>(asset.text);
            Resources.UnloadAsset(asset);
            if (data != null)
            {
                data.id = levelId;
                data.isProcedural = false;
                if (data.minMoves <= 0 && data.arrows != null)
                    data.minMoves = data.arrows.Length;
            }
            return data;
        }

        private void RecordSignature(ulong sig)
        {
            if (sig == 0UL) return;
            lock (_lock)
            {
                if (_seenSignatures.Add(sig))
                {
                    _signatureOrder.Enqueue(sig);
                    TrimHistoryLocked();
                }
            }
        }

        private void TrimHistoryLocked()
        {
            while (_signatureOrder.Count > MaxSignatureHistory)
            {
                ulong oldest = _signatureOrder.Dequeue();
                _seenSignatures.Remove(oldest);
            }
        }
    }
}

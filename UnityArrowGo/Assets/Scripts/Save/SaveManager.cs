using System;
using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ArrowGo.Save
{
    /// <summary>
    /// Offline-first atomic save manager with:
    /// - Versioned schema + migration hooks
    /// - Ordered single-writer asynchronous save queue (zero main-thread disk stalls per tap)
    /// - Monotonic sequence number so stale writes can never overwrite newer progress
    /// - Atomic write (.tmp -> main) + local .bak backup recovery
    /// - HMAC-SHA256 integrity tag computed using main-thread-cached device salt
    /// - Synchronous FlushPendingSync() for OnApplicationPause(true) / OnApplicationQuit()
    /// - Zero cloud dependencies
    /// </summary>
    public sealed class SaveManager : IDisposable
    {
        public const int CurrentSchemaVersion = 1;
        private const string SaveFileName = "arrowgo_save_v1.json";
        private const string BackupFileName = "arrowgo_save_v1.json.bak";
        private const string TempFileName = "arrowgo_save_v1.json.tmp";

        private static readonly byte[] IntegrityPepper =
            Encoding.UTF8.GetBytes("ArrowGo.OfflineSave.v1::com.arrowgo.puzzle");

        private struct PendingWrite
        {
            public long sequenceId;
            public string payloadJson;
        }

        private readonly string _savePath;
        private readonly string _backupPath;
        private readonly string _tempPath;
        private readonly byte[] _hmacKey;

        // Ordered single-writer queue state
        private readonly object _writeLock = new object();
        private readonly ConcurrentQueue<PendingWrite> _queue = new ConcurrentQueue<PendingWrite>();
        private long _nextSeqId;
        private long _lastCompletedSeqId;
        private long _lastScheduledSeqId;
        private int _workerRunning;
        private Task _activeWorker = Task.CompletedTask;
        private bool _disposed;

        public SaveGameData Data { get; private set; }
        public bool RecoveredFromBackup { get; private set; }
        public bool TamperOrCorruptionDetected { get; private set; }
        public long LastCompletedSequenceId => Interlocked.Read(ref _lastCompletedSeqId);
        public long EnqueuedSequenceId => Interlocked.Read(ref _nextSeqId);
        public int AsyncWriteCount => _asyncWriteCount;
        private int _asyncWriteCount;

        public SaveManager(string baseDirectory = null)
        {
            string dir = string.IsNullOrEmpty(baseDirectory) ? Application.persistentDataPath : baseDirectory;
            Directory.CreateDirectory(dir);
            _savePath = Path.Combine(dir, SaveFileName);
            _backupPath = Path.Combine(dir, BackupFileName);
            _tempPath = Path.Combine(dir, TempFileName);

            // Cache Unity-only values safely on construction (main thread)
            string deviceSalt;
            string appId;
            try
            {
                deviceSalt = SystemInfo.deviceUniqueIdentifier;
                appId = Application.identifier;
            }
            catch
            {
                deviceSalt = "fallback-device";
                appId = "com.arrowgo.puzzle";
            }
            using (var sha = SHA256.Create())
            {
                _hmacKey = sha.ComputeHash(Encoding.UTF8.GetBytes($"{IntegrityPepper.Length}:{appId}:{deviceSalt}"));
            }

            Data = LoadOrCreate();
        }

        private SaveGameData LoadOrCreate()
        {
            RecoveredFromBackup = false;
            TamperOrCorruptionDetected = false;

            if (TryReadVerified(_savePath, out var primary))
            {
                MigrateIfNeeded(primary);
                return primary;
            }

            if (File.Exists(_savePath))
                TamperOrCorruptionDetected = true;

            if (TryReadVerified(_backupPath, out var backup))
            {
                RecoveredFromBackup = true;
                MigrateIfNeeded(backup);
                SaveImmediate(backup);
                return backup;
            }

            var fresh = CreateFreshDefault();

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!fresh.legacyMigrationAttempted)
            {
                LegacyWebViewMigrator.TryMigrateInto(fresh);
                fresh.legacyMigrationAttempted = true;
            }
#else
            fresh.legacyMigrationAttempted = true;
#endif

            EnsureDailyStreakToday(fresh);
            SaveImmediate(fresh);
            return fresh;
        }

        private bool TryReadVerified(string path, out SaveGameData data)
        {
            data = null;
            if (!File.Exists(path)) return false;

            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw)) return false;

                var env = JsonUtility.FromJson<SignedSaveEnvelope>(raw);
                if (env == null || string.IsNullOrEmpty(env.payload) || string.IsNullOrEmpty(env.hmac))
                    return false;

                string expectedMac = ComputeHmac(env.payload);
                if (!FixedTimeEquals(expectedMac, env.hmac))
                    return false;

                data = JsonUtility.FromJson<SaveGameData>(env.payload);
                return data != null && data.currentLevelId >= 1;
            }
            catch
            {
                return false;
            }
        }

        private static SaveGameData CreateFreshDefault()
        {
            return new SaveGameData
            {
                version = CurrentSchemaVersion,
                currentLevelId = 1,
                hintsCount = 3,
                settings = new PlayerSettingsData(),
                streak = new StreakData
                {
                    currentStreak = 1,
                    longestStreak = 1,
                    lastPlayedDate = DateTime.Now.ToString("yyyy-MM-dd")
                },
                activeLevel = new ActiveUnfinishedLevelState { levelId = 1, livesRemaining = 3 }
            };
        }

        private static void MigrateIfNeeded(SaveGameData data)
        {
            if (data.settings == null) data.settings = new PlayerSettingsData();
            if (data.streak == null) data.streak = new StreakData();
            if (data.activeLevel == null) data.activeLevel = new ActiveUnfinishedLevelState { levelId = data.currentLevelId };
            if (data.currentLevelId < 1) data.currentLevelId = 1;
            if (data.hintsCount < 0) data.hintsCount = 0;
            data.version = CurrentSchemaVersion;
            EnsureDailyStreakToday(data);
        }

        public static void EnsureDailyStreakToday(SaveGameData data)
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            int dowBit = 1 << (int)DateTime.Now.DayOfWeek;

            if (string.IsNullOrEmpty(data.streak.lastPlayedDate))
            {
                data.streak.currentStreak = Math.Max(1, data.streak.currentStreak);
                data.streak.longestStreak = Math.Max(data.streak.longestStreak, data.streak.currentStreak);
                data.streak.lastPlayedDate = today;
                data.streak.weekActiveMask |= dowBit;
                return;
            }

            if (data.streak.lastPlayedDate == today)
            {
                data.streak.weekActiveMask |= dowBit;
                return;
            }

            if (DateTime.TryParse(data.streak.lastPlayedDate, out DateTime prev))
            {
                int dayDiff = (DateTime.Now.Date - prev.Date).Days;
                if (dayDiff == 1)
                    data.streak.currentStreak += 1;
                else if (dayDiff > 1)
                    data.streak.currentStreak = 1;

                data.streak.longestStreak = Math.Max(data.streak.longestStreak, data.streak.currentStreak);
                data.streak.lastPlayedDate = today;
                data.streak.weekActiveMask |= dowBit;
            }
        }

        /// <summary>
        /// Snapshots current state into an immutable JSON payload on the caller thread and writes
        /// asynchronously on a single ordered background writer thread. Stale snapshots are skipped
        /// automatically when a newer sequence ID is already queued.
        /// </summary>
        public void EnqueueSaveAsync(SaveGameData target = null)
        {
            if (_disposed) return;
            if (target != null) Data = target;
            if (Data == null) return;

            string payload = JsonUtility.ToJson(Data);
            long seq = Interlocked.Increment(ref _nextSeqId);
            Interlocked.Exchange(ref _lastScheduledSeqId, seq);

            _queue.Enqueue(new PendingWrite { sequenceId = seq, payloadJson = payload });
            StartWorkerIfIdle();
        }

        private void StartWorkerIfIdle()
        {
            if (Interlocked.CompareExchange(ref _workerRunning, 1, 0) == 0)
            {
                _activeWorker = Task.Run(DrainQueueLoop);
            }
        }

        private void DrainQueueLoop()
        {
            try
            {
                while (true)
                {
                    if (!TryDequeueLatest(out PendingWrite latest))
                    {
                        Interlocked.Exchange(ref _workerRunning, 0);
                        // Double-check against race where an item arrived right before setting 0
                        if (!_queue.IsEmpty && Interlocked.CompareExchange(ref _workerRunning, 1, 0) == 0)
                            continue;
                        break;
                    }

                    WriteAtomicInternal(latest.sequenceId, latest.payloadJson);
                    Interlocked.Increment(ref _asyncWriteCount);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Async save worker error: {ex.Message}");
                Interlocked.Exchange(ref _workerRunning, 0);
            }
        }

        private bool TryDequeueLatest(out PendingWrite latest)
        {
            latest = default;
            bool found = false;
            while (_queue.TryDequeue(out PendingWrite item))
            {
                if (!found || item.sequenceId >= latest.sequenceId)
                {
                    latest = item;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// Blocks cleanly until any queued async write finishes and synchronously writes the latest Data snapshot.
        /// Call only on critical lifecycle transitions (OnApplicationPause, OnApplicationQuit, Reset, Tests).
        /// </summary>
        public void FlushPendingSync()
        {
            if (Data == null) return;

            string payload = JsonUtility.ToJson(Data);
            long seq = Interlocked.Increment(ref _nextSeqId);
            Interlocked.Exchange(ref _lastScheduledSeqId, seq);

            // Wait for any in-flight write to release the file lock cleanly
            try { _activeWorker?.Wait(2000); } catch { }

            // Drain stale queued items so we never regress state
            while (_queue.TryDequeue(out _)) { }

            WriteAtomicInternal(seq, payload);
        }

        public void SaveImmediate(SaveGameData target = null)
        {
            if (target != null) Data = target;
            FlushPendingSync();
        }

        private void WriteAtomicInternal(long sequenceId, string payload)
        {
            lock (_writeLock)
            {
                if (sequenceId < _lastCompletedSeqId)
                    return;

                try
                {
                    var env = new SignedSaveEnvelope
                    {
                        version = CurrentSchemaVersion,
                        payload = payload,
                        hmac = ComputeHmac(payload)
                    };
                    string serialized = JsonUtility.ToJson(env);

                    if (File.Exists(_savePath))
                    {
                        File.Copy(_savePath, _backupPath, true);
                    }

                    File.WriteAllText(_tempPath, serialized, Encoding.UTF8);
                    if (File.Exists(_savePath))
                        File.Delete(_savePath);
                    File.Move(_tempPath, _savePath);

                    Interlocked.Exchange(ref _lastCompletedSeqId, sequenceId);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SaveManager] Failed atomic save: {ex.Message}");
                }
            }
        }

        public void ResetGameplayProgressOnly()
        {
            bool adsCache = Data.cachedRemoveAdsEntitled;
            string adsHash = Data.cachedEntitlementHash;
            long adsTime = Data.cachedEntitlementTimestampUtc;
            var keptSettings = Data.settings;

            Data = CreateFreshDefault();
            Data.settings = keptSettings ?? new PlayerSettingsData();
            Data.legacyMigrationAttempted = true;
            Data.cachedRemoveAdsEntitled = adsCache;
            Data.cachedEntitlementHash = adsHash;
            Data.cachedEntitlementTimestampUtc = adsTime;
            FlushPendingSync();
        }

        private string ComputeHmac(string payload)
        {
            using var hmac = new HMACSHA256(_hmacKey);
            byte[] digest = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            return Convert.ToBase64String(digest);
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _activeWorker?.Wait(2000); } catch { }
        }
    }
}

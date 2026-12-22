using System;
using System.Collections;
using System.Collections.Generic;
using ArrowGo.Audio;
using ArrowGo.Core;
using ArrowGo.Levels;
using ArrowGo.Monetization;
using ArrowGo.Save;
using UnityEngine;

namespace ArrowGo.Gameplay
{
    public enum AppScreenState
    {
        Splash,
        MainTabs,
        Gameplay
    }

    public enum MainTab
    {
        Home = 0,
        Collection = 1,
        Settings = 2
    }

    /// <summary>
    /// Root gameplay orchestrator coordinating ordered async save queue, level transitions,
    /// solver checks, exact original rewards (+1 hint, +1 life), 25%/50%/75% smiley milestones,
    /// exact ~1800ms completion sequence directly back to Home with level number slide + Level 5 Rate Us prompt,
    /// active-level Undo (never completed-level replay), AdMob placement timing, and Play Billing entitlements.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        public SaveManager Save { get; private set; }
        public LevelRepository Levels { get; private set; }
        public PuzzleSolver Solver { get; private set; }
        public BoardController Board { get; private set; }
        public AudioHapticsManager Audio { get; private set; }
        public AdManager Ads { get; private set; }
        public BillingManager Billing { get; private set; }

        public AppScreenState CurrentScreen { get; private set; } = AppScreenState.Splash;
        public MainTab CurrentTab { get; private set; } = MainTab.Home;
        public LevelData ActiveLevel { get; private set; }

        private bool[] _removedMask;
        private readonly Stack<int> _undoStack = new Stack<int>(64);
        private int _remainingArrows;
        private int _livesRemaining;
        private int _movesTaken;
        private int _mistakesMade;
        private int _comboCount;
        private float _lastEscapeTime;
        private bool _levelCompletedPendingTransition;
        private bool _celebrationRunning;
        private readonly HashSet<int> _shownMilestones = new HashSet<int>();
        private Coroutine _celebrationCoroutine;

        public int SlideFromLevelId { get; private set; } = -1;
        public bool ShouldScheduleRateUsAfterLevel5 { get; private set; }

        public int LivesRemaining => _livesRemaining;
        public int RemainingArrows => _remainingArrows;
        public int MovesTaken => _movesTaken;
        public int HintsCount => Save != null ? Save.Data.hintsCount : 3;
        public int CurrentLevelId => Save != null ? Save.Data.currentLevelId : 1;
        public bool CanUndoActiveMove => _undoStack.Count > 0 && !_levelCompletedPendingTransition && !_celebrationRunning;
        public bool[] RemovedMaskSnapshot => _removedMask;

        public event Action OnGameStateChanged;
        public event Action OnLevelVictory;
        public event Action<int, string, string> OnLevelCelebrationStarted; // clearedId, praiseEn, praiseHi
        public event Action OnLevelCelebrationEnded;
        public event Action<int> OnMilestoneReached; // 25, 50, 75
        public event Action OnRateUsPromptScheduled;
        public event Action OnGameOver;
        public event Action<string> OnToastRequested;

        public void Bootstrap(
            BoardController board,
            AudioHapticsManager audioMgr,
            AdManager adMgr,
            BillingManager billingMgr)
        {
            Board = board;
            Audio = audioMgr;
            Ads = adMgr;
            Billing = billingMgr;

            Save = new SaveManager();
            Solver = new PuzzleSolver();
            Levels = new LevelRepository();
            Levels.SeedHistory(Save.Data.recentSignatures);

            Board.SetSolverBridge(Solver, () => _removedMask);
            LocalizationManager.Initialize(Save.Data.settings.language);
            ApplyAudioAndDisplaySettings();

            Board.OnArrowTapped += HandleArrowTapped;
            Board.OnBoardEmptyTickComplete += HandleFlightBatchCompleted;

            Billing.Initialize(Save, Ads);
            Ads.InitializeAsync(Billing.IsAdsRemoved);

            Levels.PreloadNextInBackground(Save.Data.currentLevelId + 1);
            OnGameStateChanged?.Invoke();
        }

        public void ClearSlideFromLevelId()
        {
            SlideFromLevelId = -1;
        }

        public void ConsumeRateUsSchedule()
        {
            ShouldScheduleRateUsAfterLevel5 = false;
        }

        public void CompleteSplashAndShowHome()
        {
            if (CurrentScreen != AppScreenState.Splash) return;
            var sp = FindFirstObjectByType<ArrowGo.UI.SplashView>();
            if (sp != null) Destroy(sp.gameObject);
            CurrentScreen = AppScreenState.MainTabs;
            CurrentTab = MainTab.Home;
            Board.SetBoardVisible(false);
            OnGameStateChanged?.Invoke();
        }

        public void SelectTab(MainTab tab)
        {
            if (_celebrationCoroutine != null)
            {
                StopCoroutine(_celebrationCoroutine);
                _celebrationCoroutine = null;
                _celebrationRunning = false;
                OnLevelCelebrationEnded?.Invoke();
            }

            Audio?.PlaySfx(SfxType.Tap, 0.7f);
            Audio?.TriggerHaptic(HapticType.LightTap);
            CurrentScreen = AppScreenState.MainTabs;
            CurrentTab = tab;
            Board.SetBoardVisible(false);
            OnGameStateChanged?.Invoke();
        }

        public void StartOrResumeCurrentLevel()
        {
            if (_celebrationCoroutine != null)
            {
                StopCoroutine(_celebrationCoroutine);
                _celebrationCoroutine = null;
                _celebrationRunning = false;
                OnLevelCelebrationEnded?.Invoke();
            }

            Audio?.PlaySfx(SfxType.Tap, 0.75f);
            Audio?.TriggerHaptic(HapticType.LightTap);

            int targetId = Save.Data.currentLevelId;
            bool resumeUnfinished = Save.Data.activeLevel != null &&
                                    Save.Data.activeLevel.levelId == targetId &&
                                    Save.Data.activeLevel.removedArrows != null &&
                                    Save.Data.activeLevel.removedArrows.Length > 0 &&
                                    Save.Data.activeLevel.livesRemaining > 0;

            long savedSeed = resumeUnfinished ? Save.Data.activeLevel.seed : 0;
            LevelData level = Levels.AcquireLevel(targetId, savedSeed);

            ActiveLevel = level;
            _levelCompletedPendingTransition = false;
            _celebrationRunning = false;
            _comboCount = 0;
            _undoStack.Clear();
            _shownMilestones.Clear();

            int count = level.arrows.Length;
            _removedMask = new bool[count];

            if (resumeUnfinished && Save.Data.activeLevel.removedArrows.Length == count)
            {
                Array.Copy(Save.Data.activeLevel.removedArrows, _removedMask, count);
                _movesTaken = Save.Data.activeLevel.movesTaken;
                _mistakesMade = Save.Data.activeLevel.mistakesMade;
                _livesRemaining = Mathf.Clamp(Save.Data.activeLevel.livesRemaining, 1, GameConstants.MaxLives);
            }
            else
            {
                _movesTaken = 0;
                _mistakesMade = 0;
                _livesRemaining = GameConstants.MaxLives;
                PersistUnfinishedSnapshotAsync();
            }

            _remainingArrows = 0;
            for (int i = 0; i < count; i++)
            {
                if (!_removedMask[i]) _remainingArrows++;
            }

            if (_remainingArrows == 0)
            {
                Array.Fill(_removedMask, false);
                _remainingArrows = count;
                _livesRemaining = GameConstants.MaxLives;
                _movesTaken = 0;
                _mistakesMade = 0;
            }

            // Pre-mark already-passed milestones so resuming at 60% doesn't spam 25% & 50%
            int cleared = count - _remainingArrows;
            float pct = (float)cleared / Mathf.Max(1, count) * 100f;
            if (pct >= 25f) _shownMilestones.Add(25);
            if (pct >= 50f) _shownMilestones.Add(50);
            if (pct >= 75f) _shownMilestones.Add(75);

            CurrentScreen = AppScreenState.Gameplay;
            Board.SetBoardVisible(true);
            Board.LoadLevel(
                ActiveLevel,
                _removedMask,
                Save.Data.settings.darkMode,
                (ArrowThemeMode)Save.Data.settings.arrowTheme,
                Save.Data.settings.boardThemeOverride,
                Save.Data.settings.showTrajectory,
                playArrangeWave: true);

            Levels.PreloadNextInBackground(targetId + 1);
            OnGameStateChanged?.Invoke();
        }

        public void RestartCurrentUnfinishedLevel()
        {
            if (ActiveLevel == null) return;
            if (_celebrationCoroutine != null)
            {
                StopCoroutine(_celebrationCoroutine);
                _celebrationCoroutine = null;
                _celebrationRunning = false;
                OnLevelCelebrationEnded?.Invoke();
            }

            Audio?.PlaySfx(SfxType.Tap, 0.7f);
            Audio?.TriggerHaptic(HapticType.LightTap);

            _levelCompletedPendingTransition = false;
            int count = ActiveLevel.arrows.Length;
            _removedMask = new bool[count];
            _remainingArrows = count;
            _movesTaken = 0;
            _mistakesMade = 0;
            _livesRemaining = GameConstants.MaxLives;
            _comboCount = 0;
            _undoStack.Clear();
            _shownMilestones.Clear();

            PersistUnfinishedSnapshotAsync();
            Board.SetBoardVisible(true);
            Board.LoadLevel(
                ActiveLevel,
                _removedMask,
                Save.Data.settings.darkMode,
                (ArrowThemeMode)Save.Data.settings.arrowTheme,
                Save.Data.settings.boardThemeOverride,
                Save.Data.settings.showTrajectory,
                playArrangeWave: true);

            OnGameStateChanged?.Invoke();
        }

        public bool UndoLastMove()
        {
            if (!CanUndoActiveMove || ActiveLevel == null) return false;
            int idx = _undoStack.Pop();
            if (idx < 0 || idx >= _removedMask.Length || !_removedMask[idx]) return false;

            _removedMask[idx] = false;
            _remainingArrows++;
            Board.RestoreArrowForUndo(idx);
            Audio?.PlaySfx(SfxType.Pop, 0.65f, 0.9f);
            Audio?.TriggerHaptic(HapticType.LightTap);
            PersistUnfinishedSnapshotAsync();
            OnGameStateChanged?.Invoke();
            return true;
        }

        private void HandleArrowTapped(int arrowIndex)
        {
            if (CurrentScreen != AppScreenState.Gameplay || ActiveLevel == null || _levelCompletedPendingTransition || _celebrationRunning)
                return;
            if (_livesRemaining <= 0) return;
            if (arrowIndex < 0 || arrowIndex >= ActiveLevel.arrows.Length || _removedMask[arrowIndex])
                return;

            Board.HighlightHintArrow(-1);
            _movesTaken++;

            if (Solver.CheckArrowEscape(ActiveLevel, arrowIndex, _removedMask, out int blockerIdx, out int blockingSteps))
            {
                _removedMask[arrowIndex] = true;
                _undoStack.Push(arrowIndex);
                _remainingArrows--;

                float now = Time.unscaledTime;
                _comboCount = (now - _lastEscapeTime) < 1.35f ? _comboCount + 1 : 0;
                _lastEscapeTime = now;

                // Original tactile keyboard click + whoosh
                Audio?.PlayKeyboardSound(false);
                Audio?.PlaySfx(SfxType.Whoosh, 0.72f);
                if (_comboCount >= 2)
                    Audio?.PlayCombo(_comboCount - 1);
                Audio?.TriggerHaptic(HapticType.Success);

                Board.TriggerArrowEscape(arrowIndex);
                PersistUnfinishedSnapshotAsync();
                CheckMilestones();
                OnGameStateChanged?.Invoke();

                if (_remainingArrows == 0)
                {
                    _levelCompletedPendingTransition = true;
                }
            }
            else
            {
                _mistakesMade++;
                _livesRemaining = Mathf.Max(0, _livesRemaining - 1);
                _comboCount = 0;

                Audio?.PlaySfx(SfxType.Bump, 0.85f);
                Audio?.PlayKeyboardSound(true);
                Audio?.TriggerHaptic(HapticType.Error);

                Board.TriggerArrowBounce(arrowIndex, blockerIdx, blockingSteps);
                PersistUnfinishedSnapshotAsync();
                OnGameStateChanged?.Invoke();

                if (_livesRemaining <= 0)
                {
                    Audio?.PlaySfx(SfxType.Fail, 0.85f);
                    OnGameOver?.Invoke();
                }
            }
        }

        private void CheckMilestones()
        {
            if (ActiveLevel == null || ActiveLevel.arrows == null) return;
            int total = ActiveLevel.arrows.Length;
            if (total < 4 || _remainingArrows <= 0) return;

            int cleared = total - _remainingArrows;
            int pct = Mathf.FloorToInt((float)cleared / total * 100f);
            int[] thresholds = { 75, 50, 25 };
            foreach (int th in thresholds)
            {
                if (pct >= th && !_shownMilestones.Contains(th))
                {
                    _shownMilestones.Add(th);
                    // Mark lower ones too so we never fire twice on tiny boards
                    foreach (int t2 in thresholds) if (t2 <= th) _shownMilestones.Add(t2);
                    Audio?.PlayYay();
                    OnMilestoneReached?.Invoke(th);
                    break;
                }
            }
        }

        private void HandleFlightBatchCompleted()
        {
            if (_levelCompletedPendingTransition && _remainingArrows == 0 && !_celebrationRunning)
            {
                CompleteCurrentLevel();
            }
        }

        private void CompleteCurrentLevel()
        {
            _celebrationRunning = true;
            _undoStack.Clear();
            Board.SetInputLocked(true);
            Board.TriggerVictoryDotsWave();

            int clearedId = ActiveLevel.id;
            int minMoves = Math.Max(ActiveLevel.arrows.Length, ActiveLevel.minMoves);
            int stars = _movesTaken <= minMoves ? 3 : (_movesTaken <= Mathf.CeilToInt(minMoves * 1.35f) ? 2 : 1);

            // Pick praise word matching App.tsx
            string[] praiseEnList;
            string[] praiseHiList;
            if (_movesTaken <= minMoves)
            {
                praiseEnList = new[] { "SUPERB!", "FANTASTIC!", "WOW!" };
                praiseHiList = new[] { "लाजवाब!", "शानदार!", "वाह!" };
            }
            else if (stars == 2)
            {
                praiseEnList = new[] { "FANTASTIC!", "AMAZING!", "SUPERB!" };
                praiseHiList = new[] { "शानदार!", "अद्भुत!", "लाजवाब!" };
            }
            else
            {
                praiseEnList = new[] { "GOOD!", "WOW!" };
                praiseHiList = new[] { "बहुत खूब!", "वाह!" };
            }
            int pick = UnityEngine.Random.Range(0, praiseEnList.Length);

            Save.Data.highestCompletedLevel = Math.Max(Save.Data.highestCompletedLevel, clearedId);
            Save.Data.totalLevelsCompleted++;
            Save.Data.totalStarsEarned += stars;
            if (stars == 3) Save.Data.threeStarLevelsCount++;

            if (_mistakesMade == 0 && _livesRemaining == GameConstants.MaxLives)
            {
                Save.Data.perfectClears++;
                Save.Data.streak.currentWinStreak++;
                Save.Data.streak.highestWinStreak = Math.Max(Save.Data.streak.highestWinStreak, Save.Data.streak.currentWinStreak);
            }
            else
            {
                Save.Data.streak.currentWinStreak = 0;
            }

            SaveManager.EnsureDailyStreakToday(Save.Data);
            Save.Data.currentLevelId = clearedId + 1;
            SlideFromLevelId = clearedId;
            Save.Data.activeLevel = new ActiveUnfinishedLevelState
            {
                levelId = Save.Data.currentLevelId,
                livesRemaining = GameConstants.MaxLives
            };
            Save.Data.recentSignatures = Levels.ExportHistorySnapshot();
            Save.EnqueueSaveAsync();

            Audio?.PlaySfx(SfxType.Success, 0.95f);
            Audio?.TriggerHaptic(HapticType.Success);

            OnLevelCelebrationStarted?.Invoke(clearedId, praiseEnList[pick], praiseHiList[pick]);
            OnLevelVictory?.Invoke();

            // Exact App.tsx 1800ms celebration -> interstitial check -> Home screen w/ level slide + Level 5 Rate Us
            _celebrationCoroutine = StartCoroutine(FinishCelebrationRoutine(clearedId));
        }

        private IEnumerator FinishCelebrationRoutine(int clearedId)
        {
            yield return new WaitForSecondsRealtime(1.80f);
            _celebrationCoroutine = null;
            _celebrationRunning = false;
            OnLevelCelebrationEnded?.Invoke();

            Board.ReturnAllArrowsToPool();
            ActiveLevel = null;

            void GoHome()
            {
                CurrentScreen = AppScreenState.MainTabs;
                CurrentTab = MainTab.Home;
                Board.SetBoardVisible(false);
                OnGameStateChanged?.Invoke();

                if (clearedId == 5 && !Save.Data.hasPromptedRateUs)
                {
                    ShouldScheduleRateUsAfterLevel5 = true;
                    OnRateUsPromptScheduled?.Invoke();
                }
            }

            if (clearedId >= GameConstants.InterstitialStartLevel &&
                clearedId % GameConstants.InterstitialInterval == 0 &&
                !Billing.IsAdsRemoved)
            {
                Ads.TryShowInterstitialForLevel(clearedId, GoHome);
            }
            else
            {
                GoHome();
            }
        }

        public void ProceedToNextLevelAfterVictory()
        {
            if (_celebrationCoroutine != null)
            {
                StopCoroutine(_celebrationCoroutine);
                _celebrationCoroutine = null;
                _celebrationRunning = false;
                OnLevelCelebrationEnded?.Invoke();
            }

            if (ActiveLevel == null)
            {
                StartOrResumeCurrentLevel();
                return;
            }

            int justClearedId = ActiveLevel.id;
            Board.ReturnAllArrowsToPool();
            ActiveLevel = null;

            Ads.TryShowInterstitialForLevel(justClearedId, StartOrResumeCurrentLevel);
        }

        public bool UseHintOrNeedReward()
        {
            if (CurrentScreen != AppScreenState.Gameplay || ActiveLevel == null || _remainingArrows <= 0 || _celebrationRunning)
                return false;

            if (Save.Data.hintsCount <= 0)
                return false;

            for (int i = 0; i < ActiveLevel.arrows.Length; i++)
            {
                if (_removedMask[i]) continue;
                if (Solver.CheckArrowEscape(ActiveLevel, i, _removedMask, out _, out _))
                {
                    Save.Data.hintsCount--;
                    Save.EnqueueSaveAsync();
                    Audio?.PlaySfx(SfxType.Hint, 0.9f);
                    Audio?.TriggerHaptic(HapticType.LightTap);
                    Board.HighlightHintArrow(i);
                    OnGameStateChanged?.Invoke();
                    return true;
                }
            }
            return false;
        }

        // Exact original rewarded amount: +1 life!
        public void ReviveWithRewardedAd(Action<bool> onResult)
        {
            Ads.ShowRewarded(
                onRewardEarned: _ =>
                {
                    _livesRemaining = Mathf.Clamp(_livesRemaining + 1, 1, GameConstants.MaxLives);
                    PersistUnfinishedSnapshotAsync();
                    Audio?.PlaySfx(SfxType.Reward, 0.9f);
                    Audio?.TriggerHaptic(HapticType.Success);
                    OnGameStateChanged?.Invoke();
                    OnToastRequested?.Invoke("+1 Life");
                    onResult?.Invoke(true);
                },
                onUnavailableOrClosedWithoutReward: reason =>
                {
                    string key = reason == "ad_closed_early" ? "adClosedEarly" : "adUnavailableDesc";
                    OnToastRequested?.Invoke(LocalizationManager.T(key));
                    onResult?.Invoke(false);
                });
        }

        // Exact original rewarded amount: +1 hint!
        public void GrantHintsViaRewardedAd(bool useRewardedInterstitial, Action<bool> onResult)
        {
            void Grant()
            {
                Save.Data.hintsCount += 1;
                Save.EnqueueSaveAsync();
                Audio?.PlaySfx(SfxType.Reward, 0.9f);
                OnGameStateChanged?.Invoke();
                OnToastRequested?.Invoke("+1 Hint");
                onResult?.Invoke(true);
            }

            void Fail(string reason)
            {
                OnToastRequested?.Invoke(LocalizationManager.T("adUnavailableDesc"));
                onResult?.Invoke(false);
            }

            if (useRewardedInterstitial)
                Ads.ShowRewardedInterstitial(_ => Grant(), Fail);
            else
                Ads.ShowRewarded(_ => Grant(), Fail);
        }

        public void ApplySettingsAndSave()
        {
            ApplyAudioAndDisplaySettings();
            if (CurrentScreen == AppScreenState.Gameplay && Board != null)
            {
                Board.UpdateAppearance(
                    Save.Data.settings.darkMode,
                    (ArrowThemeMode)Save.Data.settings.arrowTheme,
                    Save.Data.settings.boardThemeOverride,
                    Save.Data.settings.showTrajectory);
            }
            Save.EnqueueSaveAsync();
            OnGameStateChanged?.Invoke();
        }

        public void ApplyAudioAndDisplaySettings()
        {
            if (Save?.Data?.settings == null) return;
            var s = Save.Data.settings;
            if (Audio != null)
            {
                Audio.SoundEnabled = s.soundEnabled;
                Audio.MusicEnabled = s.musicEnabled;
                Audio.HapticsEnabled = s.hapticsEnabled;
            }
            LocalizationManager.SetLanguage(s.language);
        }

        private void PersistUnfinishedSnapshotAsync()
        {
            if (Save == null || ActiveLevel == null) return;
            Save.Data.activeLevel = new ActiveUnfinishedLevelState
            {
                levelId = ActiveLevel.id,
                seed = ActiveLevel.seed,
                removedArrows = (bool[])_removedMask.Clone(),
                movesTaken = _movesTaken,
                mistakesMade = _mistakesMade,
                livesRemaining = _livesRemaining
            };
            Save.EnqueueSaveAsync();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                if (ActiveLevel != null && _removedMask != null && !_celebrationRunning)
                {
                    Save.Data.activeLevel = new ActiveUnfinishedLevelState
                    {
                        levelId = ActiveLevel.id,
                        seed = ActiveLevel.seed,
                        removedArrows = (bool[])_removedMask.Clone(),
                        movesTaken = _movesTaken,
                        mistakesMade = _mistakesMade,
                        livesRemaining = _livesRemaining
                    };
                }
                Save?.FlushPendingSync();
            }
        }

        private void OnApplicationQuit()
        {
            if (ActiveLevel != null && _removedMask != null && !_celebrationRunning)
            {
                Save.Data.activeLevel = new ActiveUnfinishedLevelState
                {
                    levelId = ActiveLevel.id,
                    seed = ActiveLevel.seed,
                    removedArrows = (bool[])_removedMask.Clone(),
                    movesTaken = _movesTaken,
                    mistakesMade = _mistakesMade,
                    livesRemaining = _livesRemaining
                };
            }
            Save?.FlushPendingSync();
            Save?.Dispose();
            Levels?.ReleaseCurrentCaches();
        }
    }
}

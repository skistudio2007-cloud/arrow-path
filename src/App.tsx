import { useState, useEffect, useCallback, useRef, useMemo, lazy, Suspense } from 'react';
import { LayoutGrid, RotateCcw } from 'lucide-react';
import { AnimatePresence, motion } from 'motion/react';
import { fireConfetti, resetConfetti } from './utils/confettiHelper';
import { Board } from './components/Board';
import { Header } from './components/Header';
import { HomeScreen } from './components/HomeScreen';
import { CollectionScreen } from './components/CollectionScreen';
import { SettingsScreen } from './components/SettingsScreen';
import { BottomNavBar, TabType } from './components/BottomNavBar';
import { VictoryModal } from './components/VictoryModal';
import { GameOverModal } from './components/GameOverModal';
import { LevelSelectModal } from './components/LevelSelectModal';
import type { RewardType } from './components/RewardedAdModal';
import { shouldTriggerInterstitial, IS_DEBUG_WEB_BUILD } from './utils/admob';

const DebugRewardedAdModal =
  import.meta.env.DEV || import.meta.env.MODE === 'debug'
    ? lazy(() =>
        import('./components/RewardedAdModal').then((m) => ({
          default: m.RewardedAdModal,
        }))
      )
    : null;

const DebugInterstitialAdModal =
  import.meta.env.DEV || import.meta.env.MODE === 'debug'
    ? lazy(() =>
        import('./components/InterstitialAdModal').then((m) => ({
          default: m.InterstitialAdModal,
        }))
      )
    : null;
import {
  showRewardedVideoAd,
  showInterstitialAd,
  hasVerifiedAdRemoval,
  IS_BILLING_CONFIGURED,
  detectNativeDebugBuild,
  isDebugAdsUiAllowed,
} from './utils/admobService';

import { HowToPlayModal } from './components/HowToPlayModal';
import { DailyStreakModal } from './components/DailyStreakModal';
import { SplashScreen } from './components/SplashScreen';
import { LeaguesModal } from './components/LeaguesModal';
import { RateUsModal } from './components/RateUsModal';
import { WriteUsModal } from './components/WriteUsModal';
import { TapRippleOverlay } from './components/TapRippleOverlay';
import { GameSettings } from './components/SettingsModal';
import { LevelData, MazeArrow } from './types';
import { soundManager } from './utils/audio';
import { LanguageCode, resolveLanguageCode, t } from './utils/translations';
import {
  TOTAL_LEVELS,
  getLevelById,
  checkArrowEscape,
  getSolvableArrows,
  THEMES,
  DIR_VECTORS,
} from './utils/levels';
import {
  StreakData,
  loadStreakData,
  recordDailyActivity,
  saveStreakData,
} from './utils/streak';
import {
  PlayerStats,
  computeCollectionBadges,
} from './utils/collection';

const DEFAULT_SETTINGS: GameSettings = {
  soundEnabled: true,
  hapticsEnabled: true,
  showTrajectory: true,
  darkMode: false,
  themeOverride: null,
  arrowTheme: 'classic',
};

export default function App() {
  // Screen & Navigation States
  const [showSplash, setShowSplash] = useState<boolean>(true);
  const [currentScreen, setCurrentScreen] = useState<'tabs' | 'game'>('tabs');
  const [activeTab, setActiveTab] = useState<TabType>('home');

  const [completedLevels, setCompletedLevels] = useState<Record<number, number>>(() => {
    try {
      const saved = localStorage.getItem('arrowmaze_completed_levels');
      return saved ? JSON.parse(saved) : {};
    } catch {
      return {};
    }
  });

  const [currentLevelId, setCurrentLevelId] = useState<number>(() => {
    try {
      const saved = localStorage.getItem('arrowmaze_current_level_id');
      if (saved) {
        const parsed = parseInt(saved, 10);
        if (parsed >= 1 && parsed <= TOTAL_LEVELS) return parsed;
      }
    } catch {
      // Fallback
    }
    return 1;
  });

  // Settings State
  const [settings, setSettings] = useState<GameSettings>(() => {
    try {
      const saved = localStorage.getItem('arrowgo_settings');
      if (saved) {
        return { ...DEFAULT_SETTINGS, ...JSON.parse(saved) };
      }
    } catch {
      // Fallback
    }
    return DEFAULT_SETTINGS;
  });

  // Language State
  const [currentLanguage, setCurrentLanguage] = useState<LanguageCode>(() => {
    try {
      const saved = localStorage.getItem('arrowgo_language');
      return resolveLanguageCode(saved);
    } catch {
      return 'en';
    }
  });

  const handleSelectLanguage = useCallback((lang: LanguageCode) => {
    setCurrentLanguage(lang);
    try {
      localStorage.setItem('arrowgo_language', lang);
    } catch {
      // Ignore
    }
  }, []);

  // Daily Streak State
  const [streakData, setStreakData] = useState<StreakData>(() => loadStreakData());

  // Record daily activity once on app launch
  useEffect(() => {
    const res = recordDailyActivity();
    setStreakData(res.data);
  }, []);

  // Perfect Clears State (clearing a level with 3 lives intact)
  const [perfectClears, setPerfectClears] = useState<number>(() => {
    try {
      const saved = localStorage.getItem('arrowgo_perfect_clears');
      return saved ? parseInt(saved, 10) : 0;
    } catch {
      return 0;
    }
  });

  const [currentLevel, setCurrentLevel] = useState<LevelData>(() => {
    let id = 1;
    try {
      const saved = localStorage.getItem('arrowmaze_current_level_id');
      if (saved) {
        const parsed = parseInt(saved, 10);
        if (parsed >= 1 && parsed <= TOTAL_LEVELS) id = parsed;
      }
    } catch {
      // Fallback
    }
    return getLevelById(id);
  });
  const [activeArrows, setActiveArrows] = useState<MazeArrow[]>(() => [...currentLevel.arrows]);
  const activeArrowsRef = useRef<MazeArrow[]>(currentLevel.arrows);
  useEffect(() => {
    activeArrowsRef.current = activeArrows;
  }, [activeArrows]);
  const activeArrowIdsRef = useRef<Set<string>>(new Set(currentLevel.arrows.map((a) => a.id)));
  const [lives, setLives] = useState<number>(3);
  const maxLives = 3;
  const [moves, setMoves] = useState<number>(0);
  const movesRef = useRef<number>(0);
  const [history, setHistory] = useState<{ arrows: MazeArrow[]; lives: number }[]>([]);
  const [flyingArrowIds, setFlyingArrowIds] = useState<Set<string>>(new Set());
  const flyingArrowIdsRef = useRef<Set<string>>(new Set());
  const currentLevelRef = useRef(currentLevel);
  useEffect(() => {
    currentLevelRef.current = currentLevel;
  }, [currentLevel]);
  const currentLevelIdRef = useRef<number>(currentLevelId);
  useEffect(() => {
    currentLevelIdRef.current = currentLevelId;
  }, [currentLevelId]);
  const handleLevelCompleteRef = useRef<(finalMoves: number) => void>(() => {});
  const [shakingArrowId, setShakingArrowId] = useState<string | null>(null);
  const [blockedTargetId, setBlockedTargetId] = useState<string | null>(null);
  const [hintArrowId, setHintArrowId] = useState<string | null>(null);
  const [isVictory, setIsVictory] = useState<boolean>(false);
  const [showWinningAnimation, setShowWinningAnimation] = useState<boolean>(false);
  const [praiseWord, setPraiseWord] = useState<{ en: string; hi: string }>({ en: 'SUPERB!', hi: 'लाजवाब!' });
  const [slideFromLevelId, setSlideFromLevelId] = useState<number | null>(null);
  const winningAnimTimeoutRef = useRef<number | null>(null);
  const [isGameOver, setIsGameOver] = useState<boolean>(false);
  const [soundEnabled, setSoundEnabled] = useState<boolean>(soundManager.enabled);
  const [isLoadingLevel, setIsLoadingLevel] = useState<boolean>(false);

  // Modals & In-Game Features
  const [isLevelSelectOpen, setIsLevelSelectOpen] = useState<boolean>(false);
  const [isHowToPlayOpen, setIsHowToPlayOpen] = useState<boolean>(false);
  const [isStreakOpen, setIsStreakOpen] = useState<boolean>(false);
  const [isLeaguesOpen, setIsLeaguesOpen] = useState<boolean>(false);
  const [isRateUsOpen, setIsRateUsOpen] = useState<boolean>(false);
  const [isWriteUsOpen, setIsWriteUsOpen] = useState<boolean>(false);
  const [writeUsMoodRating, setWriteUsMoodRating] = useState<number | null>(null);
  const [userRating, setUserRating] = useState<number | null>(() => {
    try {
      const saved = localStorage.getItem('arrowgo_user_rating');
      if (saved) {
        const parsed = parseInt(saved, 10);
        if (parsed >= 1 && parsed <= 5) return parsed;
      }
    } catch {}
    return null;
  });
  const rateUsTimeoutRef = useRef<number | null>(null);

  // Dynamic In-Game Combo Tracking
  const [comboCount, setComboCount] = useState<number>(0);
  const lastEscapeTimeRef = useRef<number>(0);
  const comboTimerRef = useRef<number | null>(null);

  // 25%, 50%, 75% Round Shape Smiley Emoji Milestones
  const [activeMilestone, setActiveMilestone] = useState<{
    percent: 25 | 50 | 75;
    emoji: string;
    gradient: string;
    glow: string;
  } | null>(null);
  const [achievedMilestones, setAchievedMilestones] = useState<Set<number>>(new Set());
  const milestoneTimeoutRef = useRef<number | null>(null);


  // Hint Banking & Rewarded Video Ads
  const [hintsCount, setHintsCount] = useState<number>(() => {
    try {
      const saved = localStorage.getItem('arrowgo_hints_count');
      return saved !== null ? Math.max(0, parseInt(saved, 10)) : 3;
    } catch {
      return 3;
    }
  });
  const [activeAdReward, setActiveAdReward] = useState<RewardType | null>(null);
  const [activeInterstitialLevel, setActiveInterstitialLevel] = useState<number | null>(null);
  const [rewardToast, setRewardToast] = useState<string | null>(null);
  const rewardToastTimerRef = useRef<number | null>(null);

  const showTimedToast = useCallback((msg: string, durationMs = 2800) => {
    setRewardToast(msg);
    if (rewardToastTimerRef.current) {
      clearTimeout(rewardToastTimerRef.current);
    }
    rewardToastTimerRef.current = window.setTimeout(() => {
      rewardToastTimerRef.current = null;
      setRewardToast(null);
    }, durationMs);
  }, []);

  // Verified ad removal status (false until real billing + Remove Ads product exist)
  const isAdsRemoved = hasVerifiedAdRemoval();

  // Detect native Android BuildConfig.DEBUG so release APKs never show test-ad UI
  const [nativeDebugBuild, setNativeDebugBuild] = useState<boolean | null>(
    IS_DEBUG_WEB_BUILD ? true : null
  );
  useEffect(() => {
    let active = true;
    detectNativeDebugBuild().then((isDebug) => {
      if (active) setNativeDebugBuild(isDebug);
    });
    return () => {
      active = false;
    };
  }, []);
  const showTestAdsSection = isDebugAdsUiAllowed(nativeDebugBuild);

  // Sync sound manager enabled state with settings
  const handleUpdateSettings = useCallback((newSettings: GameSettings) => {
    setSettings(newSettings);
    try {
      localStorage.setItem('arrowgo_settings', JSON.stringify(newSettings));
    } catch {
      // Ignore
    }
    soundManager.enabled = newSettings.soundEnabled;
    setSoundEnabled(newSettings.soundEnabled);
  }, []);

  // Initialize sound manager from settings
  useEffect(() => {
    soundManager.enabled = settings.soundEnabled;
    setSoundEnabled(settings.soundEnabled);
  }, [settings.soundEnabled]);

  // Dark mode effect on root document
  useEffect(() => {
    if (settings.darkMode) {
      document.documentElement.classList.add('dark');
    } else {
      document.documentElement.classList.remove('dark');
    }
  }, [settings.darkMode]);

  // Compute player stats for Collection / Records
  const playerStats: PlayerStats = useMemo(() => {
    let completedCount = 0;
    let totalStars = 0;
    let highestLevel = currentLevelId;

    for (const key of Object.keys(completedLevels)) {
      completedCount++;
      const val = completedLevels[key];
      if (typeof val === 'number') totalStars += val;
      const numKey = Number(key);
      if (numKey > highestLevel) highestLevel = numKey;
    }

    return {
      completedCount,
      totalStars,
      currentStreak: streakData.currentStreak,
      maxStreak: streakData.maxStreak,
      perfectClears,
      highestLevel,
    };
  }, [completedLevels, currentLevelId, streakData, perfectClears]);

  // Reset all progress
  const handleResetProgress = useCallback(() => {
    try {
      localStorage.removeItem('arrowmaze_completed_levels');
      localStorage.setItem('arrowmaze_current_level_id', '1');
      localStorage.removeItem('arrowgo_perfect_clears');
    } catch {
      // Ignore
    }
    setCompletedLevels({});
    setCurrentLevelId(1);
    setPerfectClears(0);
    const lvl1 = getLevelById(1);
    setCurrentLevel(lvl1);
    setActiveArrows([...lvl1.arrows]);
    activeArrowsRef.current = [...lvl1.arrows];
    activeArrowIdsRef.current = new Set(lvl1.arrows.map((a) => a.id));
    setLives(3);
    setMoves(0);
    movesRef.current = 0;
    setHistory([]);
    setFlyingArrowIds(new Set());
    setIsVictory(false);
    setIsGameOver(false);
    setCurrentScreen('tabs');
    setActiveTab('home');
  }, []);

  // Initialize or load a level
  const triggerMilestone = useCallback((percent: 25 | 50 | 75) => {
    let shouldTrigger = false;
    setAchievedMilestones((prev) => {
      if (prev.has(percent)) return prev;
      shouldTrigger = true;
      const next = new Set(prev);
      next.add(percent);
      return next;
    });

    if (!shouldTrigger) return;

    const milestoneConfig = {
      25: {
        percent: 25 as const,
        emoji: '😊',
        gradient: 'from-amber-100 via-yellow-200 to-amber-300 border-amber-300/90',
        glow: 'rgba(245, 158, 11, 0.45)',
      },
      50: {
        percent: 50 as const,
        emoji: '😄',
        gradient: 'from-orange-100 via-amber-200 to-orange-400 border-orange-300/90',
        glow: 'rgba(249, 115, 22, 0.5)',
      },
      75: {
        percent: 75 as const,
        emoji: '🥳',
        gradient: 'from-pink-100 via-rose-200 to-amber-300 border-rose-300/90',
        glow: 'rgba(236, 72, 153, 0.5)',
      },
    }[percent];

    setActiveMilestone(milestoneConfig);

    // Celebratory micro-confetti around round smiley
    try {
      if (typeof window !== 'undefined') {
        fireConfetti({
          particleCount: 16,
          spread: 55,
          origin: { y: 0.26 },
          colors:
            percent === 25
              ? ['#f59e0b', '#fbbf24', '#fcd34d']
              : percent === 50
              ? ['#f97316', '#fb923c', '#fdba74']
              : ['#ec4899', '#f43f5e', '#a855f7'],
          disableForReducedMotion: true,
        });
      }
    } catch {
      // Ignore
    }

    if (milestoneTimeoutRef.current) {
      clearTimeout(milestoneTimeoutRef.current);
    }
    milestoneTimeoutRef.current = window.setTimeout(() => {
      setActiveMilestone(null);
    }, 1600);
  }, []);

  // Initialize or load a level
  const loadLevel = useCallback((level: LevelData, playSound = false) => {
    setCurrentLevel(level);
    setActiveArrows([...level.arrows]);
    activeArrowsRef.current = [...level.arrows];
    activeArrowIdsRef.current = new Set(level.arrows.map((a) => a.id));
    setLives(3);
    setMoves(0);
    movesRef.current = 0;
    setHistory([]);
    setFlyingArrowIds(new Set());
    flyingArrowIdsRef.current.clear();
    setShakingArrowId(null);
    setBlockedTargetId(null);
    setHintArrowId(null);
    setIsVictory(false);
    setIsGameOver(false);
    setAchievedMilestones(new Set());
    setActiveMilestone(null);
    try {
      resetConfetti();
    } catch {}
    if (winningAnimTimeoutRef.current) {
      clearTimeout(winningAnimTimeoutRef.current);
      winningAnimTimeoutRef.current = null;
    }
    if (milestoneTimeoutRef.current) {
      clearTimeout(milestoneTimeoutRef.current);
      milestoneTimeoutRef.current = null;
    }
    if (playSound) {
      soundManager.playArrange();
    }
  }, []);

  // When currentLevelId changes in 3000 level campaign
  useEffect(() => {
    if (currentLevel.id === currentLevelId) {
      return;
    }
    const targetLevel = getLevelById(currentLevelId);
    loadLevel(targetLevel, false);
    try {
      localStorage.setItem('arrowmaze_current_level_id', String(targetLevel.id));
    } catch {
      // Ignore
    }
  }, [currentLevelId, currentLevel.id, loadLevel]);

  // Handle arrow click/tap
  const handleArrowClick = (arrow: MazeArrow) => {
    if (isVictory || isGameOver || flyingArrowIdsRef.current.has(arrow.id)) return;

    // Filter out arrows that are currently in flight using synchronous ref so unblocked arrows escape with 0ms delay
    const nonFlyingArrows = activeArrowsRef.current.filter((a) => !flyingArrowIdsRef.current.has(a.id));

    const { canEscape, blockedBy } = checkArrowEscape(
      arrow,
      nonFlyingArrows,
      currentLevel.rows,
      currentLevel.cols
    );

    if (!canEscape) {
      // Collision / Blocked - play tactile mechanical key click + deep physical bounce bonk!
      setComboCount(0);
      soundManager.playBump();
      soundManager.playKeyboardSound(true);
      if (settings.hapticsEnabled && typeof navigator !== 'undefined' && navigator.vibrate) {
        navigator.vibrate([30, 45, 25]);
      }
      setShakingArrowId(arrow.id);
      setBlockedTargetId(blockedBy ? blockedBy.id : null);

      // Deduct a heart
      setLives((prev) => {
        const next = prev - 1;
        if (next <= 0) {
          setTimeout(() => setIsGameOver(true), 420);
        }
        return Math.max(0, next);
      });

      setTimeout(() => {
        setShakingArrowId(null);
        setBlockedTargetId(null);
      }, 460);
      return;
    }

    // Success: Pure crisp premium mechanical keyboard click sound!
    soundManager.playKeyboardSound(false);
    if (settings.hapticsEnabled && typeof navigator !== 'undefined' && navigator.vibrate) {
      navigator.vibrate(20);
    }

    const now = Date.now();
    const timeSinceLast = now - lastEscapeTimeRef.current;
    lastEscapeTimeRef.current = now;

    let nextCombo = 1;
    if (timeSinceLast < 1800) {
      nextCombo = comboCount + 1;
    }
    setComboCount(nextCombo);

    if (comboTimerRef.current) {
      clearTimeout(comboTimerRef.current);
    }
    comboTimerRef.current = window.setTimeout(() => {
      setComboCount(0);
    }, 1800);

    setHistory((prev) => [
      ...prev,
      { arrows: activeArrows.filter((a) => !flyingArrowIds.has(a.id)), lives },
    ]);
    setMoves((prev) => {
      const next = prev + 1;
      movesRef.current = next;
      return next;
    });
    setHintArrowId(null);

    // Trigger flight animation
    flyingArrowIdsRef.current.add(arrow.id);
    setFlyingArrowIds((prev) => new Set(prev).add(arrow.id));

    // Fallback safety timeout ensuring arrow cleanup even if the tab is throttled or in background
    setTimeout(() => {
      handleArrowFlightComplete(arrow.id);
    }, 2500);
  };

  const handleLevelComplete = (finalMoves: number) => {
    soundManager.playSuccess();

    // Pick dynamic praise word (GOOD, FANTASTIC, SUPERB, WOW, AMAZING)
    const minMoves = currentLevel.minMoves || currentLevel.arrows.length;
    let stars = 1;
    if (finalMoves <= minMoves) {
      stars = 3;
    } else if (finalMoves <= Math.ceil(minMoves * 1.35)) {
      stars = 2;
    }

    const PRAISES = [
      { en: 'GOOD!', hi: 'बहुत खूब!' },
      { en: 'FANTASTIC!', hi: 'शानदार!' },
      { en: 'SUPERB!', hi: 'लाजवाब!' },
      { en: 'WOW!', hi: 'वाह!' },
      { en: 'AMAZING!', hi: 'अद्भुत!' },
    ];
    let picked = PRAISES[2]; // default SUPERB!
    if (finalMoves <= minMoves) {
      picked = [PRAISES[2], PRAISES[1], PRAISES[3]][Math.floor(Math.random() * 3)];
    } else if (stars === 2) {
      picked = [PRAISES[1], PRAISES[4], PRAISES[2]][Math.floor(Math.random() * 3)];
    } else {
      picked = [PRAISES[0], PRAISES[3]][Math.floor(Math.random() * 2)];
    }
    setPraiseWord(picked);

    // Trigger full celebration pop & animation on the completed level with Black and Blue theme
    setShowWinningAnimation(true);
    setIsVictory(false);
    const celebrationColors = ['#0a0a0a', '#1e293b', '#2563eb', '#3b82f6', '#1d4ed8', '#60a5fa', '#ffffff'];
    try {
      fireConfetti({
        particleCount: 35,
        spread: 70,
        origin: { x: 0.5, y: 0.5 },
        colors: celebrationColors,
        disableForReducedMotion: true,
      });
    } catch {
      // Ignore
    }

    if (winningAnimTimeoutRef.current) {
      clearTimeout(winningAnimTimeoutRef.current);
    }

    // Check perfect clear (3 lives intact)
    if (lives === 3) {
      setPerfectClears((prev) => {
        const updated = prev + 1;
        try {
          localStorage.setItem('arrowgo_perfect_clears', String(updated));
        } catch {
          // Ignore
        }
        return updated;
      });
    }

    // Update streak activity
    const streakRes = recordDailyActivity();
    setStreakData(streakRes.data);
    saveStreakData(streakRes.data);

    setCompletedLevels((prev) => {
      const prevStars = prev[currentLevel.id] || 0;
      const updated = {
        ...prev,
        [currentLevel.id]: Math.max(prevStars, stars),
      };
      try {
        localStorage.setItem('arrowmaze_completed_levels', JSON.stringify(updated));
      } catch {
        // Ignore
      }
      return updated;
    });

    const completedLevelNum = currentLevelId;

    // Show full celebration animation (~1800ms) on the completed level,
    // and then smoothly transition directly to Home screen
    winningAnimTimeoutRef.current = window.setTimeout(() => {
      try {
        resetConfetti();
      } catch {
        // Ignore
      }
      setShowWinningAnimation(false);
      setIsVictory(false);

      // Advance level so Home screen displays newly unlocked level with smooth number slide
      if (completedLevelNum < TOTAL_LEVELS) {
        const nextId = completedLevelNum + 1;
        setSlideFromLevelId(completedLevelNum);
        setCurrentLevelId(nextId);
        try {
          localStorage.setItem('arrowmaze_current_level_id', String(nextId));
        } catch {
          // Ignore
        }
      }

      // Transition directly to Home screen
      const scheduleRateUsAfterLevel5 = () => {
        if (completedLevelNum === 5) {
          let alreadyPrompted = false;
          try {
            alreadyPrompted = localStorage.getItem('arrowgo_rate_us_prompted') === 'true';
          } catch {}
          if (!alreadyPrompted) {
            if (rateUsTimeoutRef.current) {
              clearTimeout(rateUsTimeoutRef.current);
            }
            rateUsTimeoutRef.current = window.setTimeout(() => {
              rateUsTimeoutRef.current = null;
              setIsRateUsOpen(true);
            }, 420);
          }
        }
      };

      if (shouldTriggerInterstitial(completedLevelNum) && !hasVerifiedAdRemoval()) {
        showInterstitialAd(
          () => {
            setCurrentScreen('tabs');
            setActiveTab('home');
            scheduleRateUsAfterLevel5();
          },
          IS_DEBUG_WEB_BUILD
            ? () => {
                setActiveInterstitialLevel(completedLevelNum);
              }
            : undefined
        );
      } else {
        setCurrentScreen('tabs');
        setActiveTab('home');
        scheduleRateUsAfterLevel5();
      }
    }, 1800);
  };

  useEffect(() => {
    handleLevelCompleteRef.current = handleLevelComplete;
  });

  // Safe arrow cleanup callback triggered ONLY when the arrow's entire body & tail have crossed 100% off-screen
  const handleArrowFlightComplete = useCallback((arrowId: string) => {
    try {
      flyingArrowIdsRef.current.delete(arrowId);
      if (!activeArrowIdsRef.current.has(arrowId)) return;
      activeArrowIdsRef.current.delete(arrowId);
      activeArrowsRef.current = activeArrowsRef.current.filter((a) => a.id !== arrowId);
      const isLevelFinished = activeArrowIdsRef.current.size === 0;

      // Pure state update removing escaped arrow from active grid
      setActiveArrows((prev) => prev.filter((a) => a.id !== arrowId));

      setFlyingArrowIds((prev) => {
        const next = new Set(prev);
        next.delete(arrowId);
        return next;
      });

      // Safely compute and trigger progress milestones outside state reducer
      const total = currentLevelRef.current.arrows.length;
      const remainingCount = activeArrowIdsRef.current.size;
      const cleared = total - remainingCount;
      if (total >= 4 && remainingCount > 0) {
        if (cleared >= Math.ceil(total * 0.75)) {
          triggerMilestone(75);
        } else if (cleared >= Math.ceil(total * 0.50)) {
          triggerMilestone(50);
        } else if (cleared >= Math.ceil(total * 0.25)) {
          triggerMilestone(25);
        }
      }

      if (isLevelFinished) {
        handleLevelCompleteRef.current?.(movesRef.current);
      }
    } catch (err) {
      console.error('Error in handleArrowFlightComplete:', err);
    }
  }, [triggerMilestone]);

  const handleUndo = () => {
    if (history.length === 0 || isVictory || isGameOver || flyingArrowIds.size > 0 || flyingArrowIdsRef.current.size > 0) return;
    soundManager.playTap();
    flyingArrowIdsRef.current.clear();
    const previous = history[history.length - 1];
    setActiveArrows(previous.arrows);
    activeArrowIdsRef.current = new Set(previous.arrows.map((a) => a.id));
    setLives(previous.lives);
    setHistory((prev) => prev.slice(0, -1));
    setMoves((prev) => {
      const next = Math.max(0, prev - 1);
      movesRef.current = next;
      return next;
    });
    setHintArrowId(null);
    const restoredCleared = currentLevel.arrows.length - previous.arrows.length;
    setAchievedMilestones((prev) => {
      const next = new Set(prev);
      if (restoredCleared < Math.ceil(currentLevel.arrows.length * 0.75)) next.delete(75);
      if (restoredCleared < Math.ceil(currentLevel.arrows.length * 0.50)) next.delete(50);
      if (restoredCleared < Math.ceil(currentLevel.arrows.length * 0.25)) next.delete(25);
      return next;
    });
  };

  const handleRestart = () => {
    soundManager.playTap();
    setIsVictory(false);
    setShowWinningAnimation(false);
    if (winningAnimTimeoutRef.current) {
      clearTimeout(winningAnimTimeoutRef.current);
      winningAnimTimeoutRef.current = null;
    }
    loadLevel(currentLevel, true);
  };

  const handleNextLevel = () => {
    soundManager.playTap();
    setIsVictory(false);
    setShowWinningAnimation(false);
    if (winningAnimTimeoutRef.current) {
      clearTimeout(winningAnimTimeoutRef.current);
      winningAnimTimeoutRef.current = null;
    }

    const completedLevelNum = currentLevelId;
    if (completedLevelNum < TOTAL_LEVELS) {
      const nextId = completedLevelNum + 1;
      setSlideFromLevelId(completedLevelNum);
      setCurrentLevelId(nextId);
      const nextLevel = getLevelById(nextId);
      loadLevel(nextLevel, true);
      try {
        localStorage.setItem('arrowmaze_current_level_id', String(nextId));
      } catch {
        // Ignore
      }

      if (shouldTriggerInterstitial(completedLevelNum) && !hasVerifiedAdRemoval()) {
        showInterstitialAd(
          () => {},
          IS_DEBUG_WEB_BUILD
            ? () => {
                setActiveInterstitialLevel(completedLevelNum);
              }
            : undefined
        );
      }
    } else {
      setCurrentScreen('tabs');
      setActiveTab('home');
    }
  };

  const handleGoHome = () => {
    soundManager.playTap();
    setIsVictory(false);
    setShowWinningAnimation(false);
    if (winningAnimTimeoutRef.current) {
      clearTimeout(winningAnimTimeoutRef.current);
      winningAnimTimeoutRef.current = null;
    }
    setCurrentScreen('tabs');
    setActiveTab('home');
  };

  const handleRevive = () => {
    soundManager.playTap();
    setLives(3);
    setIsGameOver(false);
  };

  const handlePreviousLevel = () => {
    soundManager.playTap();
    setIsVictory(false);
    if (currentLevelId > 1) {
      const prevId = currentLevelId - 1;
      setCurrentLevelId(prevId);
      const prevLevel = getLevelById(prevId);
      loadLevel(prevLevel, false);
      try {
        localStorage.setItem('arrowmaze_current_level_id', String(prevId));
      } catch {
        // Ignore
      }
    } else {
      handleRestart();
    }
  };

  const handleHint = () => {
    if (hintsCount <= 0) {
      handleWatchAdForHint();
      return;
    }

    soundManager.playHint();
    setHintsCount((prev) => {
      const next = Math.max(0, prev - 1);
      try {
        localStorage.setItem('arrowgo_hints_count', String(next));
      } catch {
        // Ignore
      }
      return next;
    });

    const staticArrows = activeArrows.filter((a) => !flyingArrowIds.has(a.id));
    const escapable = getSolvableArrows(staticArrows, currentLevel.rows, currentLevel.cols);
    if (escapable.length > 0) {
      setHintArrowId(escapable[0].id);
      setTimeout(() => {
        setHintArrowId((curr) => (curr === escapable[0].id ? null : curr));
      }, 3500);
    }
  };

  const handleWatchAdForLife = () => {
    showRewardedVideoAd({
      onReward: () => handleRewardGranted('life'),
      onUnavailable: () => showTimedToast(t(currentLanguage, 'adUnavailableMsg'), 2800),
      onClosedEarly: () => showTimedToast(t(currentLanguage, 'adClosedEarlyMsg'), 2600),
      fallbackToModal: IS_DEBUG_WEB_BUILD ? () => setActiveAdReward('life') : undefined,
    });
  };

  const handleWatchAdForHint = () => {
    showRewardedVideoAd({
      onReward: () => handleRewardGranted('hint'),
      onUnavailable: () => showTimedToast(t(currentLanguage, 'adUnavailableMsg'), 2800),
      onClosedEarly: () => showTimedToast(t(currentLanguage, 'adClosedEarlyMsg'), 2600),
      fallbackToModal: IS_DEBUG_WEB_BUILD ? () => setActiveAdReward('hint') : undefined,
    });
  };

  const handleRewardGranted = (type: RewardType) => {
    if (type === 'life') {
      setLives((prev) => Math.max(1, prev + 1));
      setIsGameOver(false);
      soundManager.playReward();
      showTimedToast(t(currentLanguage, 'extraLifeGranted'), 3000);
    } else if (type === 'hint') {
      // Exactly 1 hint added to inventory
      setHintsCount((prev) => {
        const next = prev + 1;
        try {
          localStorage.setItem('arrowgo_hints_count', String(next));
        } catch {
          // Ignore
        }
        return next;
      });
      soundManager.playReward();
      showTimedToast(t(currentLanguage, 'freeHintAdded'), 3000);
    }
  };

  const handleToggleSound = () => {
    const newState = soundManager.toggleSound();
    setSoundEnabled(newState);
    handleUpdateSettings({
      ...settings,
      soundEnabled: newState,
    });
  };

  const handleClearSlide = useCallback(() => {
    setSlideFromLevelId(null);
  }, []);

  const handlePlayLevel = useCallback((lvlId: number) => {
    soundManager.playTap();
    if (rateUsTimeoutRef.current) {
      clearTimeout(rateUsTimeoutRef.current);
      rateUsTimeoutRef.current = null;
    }
    setIsVictory(false);
    setShowWinningAnimation(false);
    setCurrentLevelId(lvlId);
    const targetLevel = getLevelById(lvlId);
    loadLevel(targetLevel, false);
    setCurrentScreen('game');
  }, [loadLevel]);

  // Determine active theme (overridden theme or current level's theme)
  const activeTheme = useMemo(() => {
    if (settings.themeOverride) {
      const matched = THEMES.find((t) => t.id === settings.themeOverride);
      if (matched) return matched;
    }
    return currentLevel.theme;
  }, [settings.themeOverride, currentLevel.theme]);

  const themeBg = activeTheme?.bgClass || 'bg-[#edf1fa]';

  return (
    <div className={`w-full h-full min-h-[100dvh] h-[100dvh] overflow-hidden ${
      settings.darkMode ? 'bg-[#090d16] text-white' : 'bg-[#edf1fa] text-neutral-900'
    } flex flex-col items-center justify-start antialiased font-sans`}>
      <TapRippleOverlay isDarkMode={settings.darkMode} />
      {/* App Opening Animation (Splash Screen) */}
      <AnimatePresence>
        {showSplash && (
          <SplashScreen
            onComplete={() => setShowSplash(false)}
            isDarkMode={settings.darkMode}
          />
        )}
      </AnimatePresence>

      {currentScreen === 'tabs' ? (
        /* MAIN TABS CONTAINER (Mobile app frame) */
        <div className={`w-full max-w-md sm:max-w-lg min-h-screen min-h-[100dvh] h-[100dvh] mx-auto flex flex-col justify-between relative ${
          settings.darkMode ? 'bg-[#090d16]' : 'bg-[#edf1fa]'
        } overflow-hidden`}>
          {/* Active Tab Screen with AnimatePresence */}
          <AnimatePresence mode="wait">
            {activeTab === 'home' && (
              <HomeScreen
                key="tab-home"
                currentLevelId={currentLevelId}
                slideFromLevelId={slideFromLevelId}
                onClearSlide={handleClearSlide}
                streakData={streakData}
                lang={currentLanguage}
                onPlayLevel={handlePlayLevel}
                onOpenStreak={() => setIsStreakOpen(true)}
                onOpenLeagues={() => {
                  soundManager.playTap();
                  setIsLeaguesOpen(true);
                }}
                isDarkMode={settings.darkMode}
              />
            )}

            {activeTab === 'collection' && (
              <CollectionScreen key="tab-collection" stats={playerStats} lang={currentLanguage} />
            )}

            {activeTab === 'settings' && (
              <SettingsScreen
                key="tab-settings"
                settings={settings}
                currentLanguage={currentLanguage}
                userRating={userRating}
                isBillingConfigured={IS_BILLING_CONFIGURED}
                showTestAdsSection={showTestAdsSection}
                onSelectLanguage={handleSelectLanguage}
                onUpdateSettings={handleUpdateSettings}
                onResetProgress={handleResetProgress}
                onOpenHowToPlay={() => setIsHowToPlayOpen(true)}
                onOpenRateUs={() => {
                  soundManager.playTap();
                  setIsRateUsOpen(true);
                }}
                onOpenWriteUs={() => {
                  soundManager.playTap();
                  setWriteUsMoodRating(userRating);
                  setIsWriteUsOpen(true);
                }}
                onBackToGame={() => setCurrentScreen('game')}
                onTestRewardedAd={showTestAdsSection ? () => handleWatchAdForHint() : undefined}
                onTestInterstitialAd={
                  showTestAdsSection
                    ? () => {
                        showInterstitialAd(
                          () => {
                            showTimedToast('🎬 Interstitial Ad Completed!', 2500);
                          },
                          IS_DEBUG_WEB_BUILD ? () => setActiveInterstitialLevel(15) : undefined
                        );
                      }
                    : undefined
                }
              />
            )}
          </AnimatePresence>

          {/* Bottom Navigation Bar */}
          <BottomNavBar
            activeTab={activeTab}
            lang={currentLanguage}
            isDarkMode={settings.darkMode}
            onSelectTab={(tab) => {
              soundManager.playTap();
              setActiveTab(tab);
            }}
          />
        </div>
      ) : (
        /* ACTIVE LEVEL GAMEPLAY SCREEN */
        <main
          className={`min-h-screen min-h-[100dvh] h-[100dvh] w-full max-w-md sm:max-w-lg mx-auto ${
            settings.darkMode ? 'bg-[#0d111c] text-white' : `${themeBg} text-black`
          } flex flex-col justify-between antialiased selection:bg-neutral-200 relative overflow-hidden transition-colors duration-500 shadow-xl`}
        >
          {/* Top Header */}
          <Header
            currentLevel={{
              ...currentLevel,
              theme: activeTheme,
            }}
            lives={lives}
            maxLives={maxLives}
            moves={moves}
            soundEnabled={soundEnabled}
            canUndo={history.length > 0}
            remainingArrowsCount={activeArrows.filter((a) => !flyingArrowIds.has(a.id)).length}
            comboCount={comboCount}
            hintsCount={hintsCount}
            lang={currentLanguage}
            isDarkMode={settings.darkMode}
            hasRemovedAds={isAdsRemoved}
            onGoHome={() => setCurrentScreen('tabs')}
            onPreviousLevel={handlePreviousLevel}
            onRestartLevel={handleRestart}
            onToggleSound={handleToggleSound}
            onHint={handleHint}
            onWatchAdForHint={handleWatchAdForHint}
            onOpenSettings={() => {
              setCurrentScreen('tabs');
              setActiveTab('settings');
            }}
          />

          {/* Main Board Arena */}
          <section className="flex-1 flex flex-col items-center justify-center px-2 sm:px-4 w-full min-h-0 relative overflow-hidden">
            {/* Compact Round Shape Animated Smiley Emoji with % Display Below */}
            <AnimatePresence>
              {activeMilestone && (
                <motion.div
                  key={`milestone-smiley-${activeMilestone.percent}`}
                  initial={{ opacity: 0, scale: 0.3, y: 15 }}
                  animate={{
                    opacity: 1,
                    scale: [0.3, 1.15, 1],
                    y: 0,
                  }}
                  exit={{
                    opacity: 0,
                    scale: 0.4,
                    y: -15,
                    transition: { duration: 0.22 },
                  }}
                  transition={{ type: 'spring', stiffness: 500, damping: 25 }}
                  className="absolute top-2 sm:top-3 z-50 pointer-events-none flex flex-col items-center justify-center select-none"
                >
                  <div
                    className={`w-11 h-11 sm:w-12 sm:h-12 rounded-full flex items-center justify-center bg-gradient-to-br ${activeMilestone.gradient} shadow-lg border-2 border-white/95 backdrop-blur-md relative`}
                    style={{
                      boxShadow: `0 6px 18px -2px ${activeMilestone.glow}, inset 0 2px 6px rgba(255,255,255,0.7)`,
                    }}
                  >
                    <motion.span
                      animate={{
                        scale: [1, 1.18, 1],
                      }}
                      transition={{ duration: 0.55, ease: 'easeInOut', repeat: Infinity }}
                      className="text-xl sm:text-2xl select-none filter drop-shadow-xs leading-none inline-block"
                    >
                      {activeMilestone.emoji}
                    </motion.span>
                  </div>
                  {/* 25%, 50%, 75% Percentage Display Below Emoji */}
                  <span className="mt-1 font-outfit font-black text-[10px] sm:text-[11px] tracking-wider text-neutral-800 dark:text-neutral-100 bg-white/95 dark:bg-slate-800/95 px-2 py-0.5 rounded-full shadow-xs border border-neutral-200/80 dark:border-slate-700/80 tabular-nums leading-none">
                    {activeMilestone.percent}%
                  </span>
                </motion.div>
              )}
            </AnimatePresence>

            {isLoadingLevel ? (
              <div className="flex flex-col items-center justify-center gap-3 py-16 animate-pulse">
                <div className="w-9 h-9 rounded-full border-3 border-neutral-200 dark:border-slate-700 border-t-neutral-800 dark:border-t-white animate-spin" />
                <span className="text-xs font-bold text-neutral-500 dark:text-neutral-400 tracking-wider uppercase">
                  {t(currentLanguage, 'loadingPuzzle')}
                </span>
              </div>
            ) : (
              <Board
                levelId={currentLevel.id}
                rows={currentLevel.rows}
                cols={currentLevel.cols}
                arrows={activeArrows}
                theme={activeTheme}
                flyingArrowIds={flyingArrowIds}
                shakingArrowId={shakingArrowId}
                blockedTargetId={blockedTargetId}
                hintArrowId={hintArrowId}
                showTrajectory={settings.showTrajectory}
                onArrowClick={handleArrowClick}
                onFlightComplete={handleArrowFlightComplete}
                isVictory={isVictory || showWinningAnimation}
                isDarkMode={settings.darkMode}
                arrowTheme={settings.arrowTheme}
              />
            )}

            {/* Polished Winning Celebration Animation Overlay (GPU-Accelerated 60 FPS) */}
            <AnimatePresence>
              {showWinningAnimation && (
                <motion.div
                  key="winning-celebration"
                  initial={{ opacity: 0 }}
                  animate={{ opacity: 1 }}
                  exit={{ opacity: 0 }}
                  transition={{ duration: 0.18 }}
                  className="absolute inset-0 z-40 pointer-events-none flex items-center justify-center overflow-hidden"
                >
                  {/* Expanding success burst rings (Clean GPU transform, Black & Blue Theme) */}
                  <motion.div
                    initial={{ scale: 0.35, opacity: 0.9 }}
                    animate={{ scale: 2.2, opacity: 0 }}
                    transition={{ duration: 0.95, ease: [0.16, 1, 0.3, 1] }}
                    className="absolute w-44 h-44 rounded-full border-2 border-blue-500/80 pointer-events-none"
                  />
                  <motion.div
                    initial={{ scale: 0.25, opacity: 0.85 }}
                    animate={{ scale: 1.7, opacity: 0 }}
                    transition={{ duration: 0.85, delay: 0.08, ease: [0.16, 1, 0.3, 1] }}
                    className="absolute w-32 h-32 rounded-full border-2 border-slate-900/70 pointer-events-none"
                  />

                  {/* Soft ambient center glow using hardware-accelerated radial gradient (NO expensive blur filter!) */}
                  <motion.div
                    initial={{ scale: 0.5, opacity: 0 }}
                    animate={{ scale: [0.5, 1.25, 0.95], opacity: [0, 0.65, 0] }}
                    transition={{ duration: 0.95, ease: 'easeOut' }}
                    className="absolute w-60 h-60 rounded-full bg-[radial-gradient(circle,rgba(37,99,235,0.35)_0%,rgba(56,189,248,0.18)_40%,transparent_70%)] pointer-events-none"
                  />

                  {/* Crisp celebration sparkles floating upward (Zero SVG Filter Overhead) */}
                  {[
                    { x: -55, y: -42, delay: 0.05, size: 22, char: '✨', color: '#2563eb' },
                    { x: 55, y: -38, delay: 0.12, size: 20, char: '🔷', color: '#1d4ed8' },
                    { x: -42, y: 38, delay: 0.08, size: 20, char: '⭐', color: '#0f172a' },
                    { x: 46, y: 40, delay: 0.15, size: 22, char: '✨', color: '#60a5fa' },
                    { x: 0, y: -58, delay: 0.04, size: 24, char: '🌟', color: '#2563eb' },
                  ].map((sparkle, idx) => (
                    <motion.span
                      key={idx}
                      initial={{
                        opacity: 0,
                        scale: 0.2,
                        x: sparkle.x * 0.4,
                        y: sparkle.y * 0.4,
                      }}
                      animate={{
                        opacity: [0, 1, 1, 0],
                        scale: [0.2, 1.2, 1, 0.3],
                        x: sparkle.x,
                        y: sparkle.y - 24,
                      }}
                      transition={{
                        duration: 0.95,
                        delay: sparkle.delay,
                        ease: [0.22, 1, 0.36, 1],
                      }}
                      className="absolute select-none leading-none pointer-events-none"
                      style={{ fontSize: sparkle.size, color: sparkle.color }}
                    >
                      {sparkle.char}
                    </motion.span>
                  ))}

                  {/* Central Celebration Pop (Zoom Spring Animation, Fast, Crisp, Zero-Lag) */}
                  <motion.div
                    initial={{ scale: 0.15, opacity: 0 }}
                    animate={{ scale: [0.15, 1.12, 1], opacity: 1 }}
                    exit={{ scale: 1.1, opacity: 0 }}
                    transition={{ duration: 0.4, ease: [0.22, 1.25, 0.36, 1] }}
                    className="relative z-10 flex flex-col items-center justify-center select-none pointer-events-none"
                  >
                    <div className="flex items-center justify-center px-4 py-2">
                      <span
                        className="text-3xl sm:text-4xl md:text-5xl font-black tracking-wider uppercase select-none bg-gradient-to-r from-blue-700 via-sky-500 to-slate-900 dark:from-blue-400 dark:via-sky-300 dark:to-white bg-clip-text text-transparent"
                        style={{
                          textShadow: '0 4px 14px rgba(37,99,235,0.4)',
                        }}
                      >
                        {currentLanguage === 'hi' ? (praiseWord?.hi || 'लाजवाब!') : (praiseWord?.en || 'SUPERB!')}
                      </span>
                    </div>
                  </motion.div>
                </motion.div>
              )}
            </AnimatePresence>
          </section>

          {/* Clean, Minimal Bottom Action Bar */}
          <footer className={`w-full max-w-md sm:max-w-lg mx-auto px-4 sm:px-5 pt-2 pb-[max(0.75rem,env(safe-area-inset-bottom))] flex items-center justify-between z-20 border-t ${
            settings.darkMode
              ? 'border-slate-800/80 bg-slate-900/60 text-white'
              : 'border-neutral-200/80 bg-white/60 text-neutral-900'
          } backdrop-blur-xs shrink-0`}>
            {/* Level Select */}
            <button
              type="button"
              id="btn-level-select"
              onClick={() => setIsLevelSelectOpen(true)}
              title="All 3,000 Levels"
              className={`flex items-center gap-1.5 px-3.5 py-1.5 rounded-xl ${
                settings.darkMode
                  ? 'bg-slate-800 hover:bg-slate-700 text-neutral-200 border-slate-700/60'
                  : 'bg-neutral-100 hover:bg-neutral-200 text-neutral-700 border-neutral-200/80'
              } active:scale-95 transition-all text-xs font-semibold cursor-pointer border`}
            >
              <LayoutGrid className={`w-3.5 h-3.5 stroke-[2.2] ${settings.darkMode ? 'text-neutral-300' : 'text-neutral-600'}`} />
              <span>{t(currentLanguage, 'levels')}</span>
            </button>

            {/* Remaining Arrows Count */}
            <span className={`text-xs font-semibold tabular-nums ${settings.darkMode ? 'text-neutral-400' : 'text-neutral-500'}`}>
              {activeArrows.filter((a) => !flyingArrowIds.has(a.id)).length} {t(currentLanguage, 'arrowsLeft')}
            </span>

            {/* Undo */}
            <button
              type="button"
              id="btn-undo"
              onClick={handleUndo}
              disabled={history.length === 0 || flyingArrowIds.size > 0}
              title="Undo Move"
              className={`flex items-center gap-1 px-3.5 py-1.5 rounded-xl ${
                settings.darkMode
                  ? 'bg-slate-800 hover:bg-slate-700 text-neutral-200 border-slate-700/60'
                  : 'bg-neutral-100 hover:bg-neutral-200 text-neutral-700 border-neutral-200/80'
              } active:scale-95 transition-all text-xs font-semibold disabled:opacity-40 disabled:pointer-events-none cursor-pointer border`}
            >
              <RotateCcw className={`w-3.5 h-3.5 stroke-[2.2] ${settings.darkMode ? 'text-neutral-300' : 'text-neutral-600'}`} />
              <span>{t(currentLanguage, 'undo')}</span>
            </button>
          </footer>

          {/* Gameplay Modals */}
          <VictoryModal
            isOpen={isVictory}
            level={currentLevel}
            moves={moves}
            hasNextLevel={currentLevelId < TOTAL_LEVELS}
            lang={currentLanguage}
            onNextLevel={handleNextLevel}
            onReplay={handleRestart}
            onGoHome={handleGoHome}
          />

          <GameOverModal
            isOpen={isGameOver}
            lang={currentLanguage}
            onRestart={handleRestart}
            onWatchAdForLife={handleWatchAdForLife}
            hasRemovedAds={isAdsRemoved}
          />

          {/* Simulated Ad Modals (rendered only in debug/dev builds) */}
          {DebugRewardedAdModal && (
            <Suspense fallback={null}>
              <DebugRewardedAdModal
                isOpen={activeAdReward !== null}
                rewardType={activeAdReward || 'life'}
                onClose={() => setActiveAdReward(null)}
                onRewardGranted={handleRewardGranted}
              />
            </Suspense>
          )}

          {DebugInterstitialAdModal && (
            <Suspense fallback={null}>
              <DebugInterstitialAdModal
                isOpen={activeInterstitialLevel !== null}
                levelNumber={activeInterstitialLevel || 15}
                lang={currentLanguage}
                onClose={() => {
                  setActiveInterstitialLevel(null);
                  setCurrentScreen('tabs');
                  setActiveTab('home');
                }}
              />
            </Suspense>
          )}
        </main>
      )}

      {/* Global Modals */}
      <LevelSelectModal
        isOpen={isLevelSelectOpen}
        currentLevelId={currentLevel.id}
        completedLevels={completedLevels}
        lang={currentLanguage}
        onSelectLevel={(lvl) => {
          handlePlayLevel(lvl.id);
          setIsLevelSelectOpen(false);
        }}
        onClose={() => setIsLevelSelectOpen(false)}
      />

      <HowToPlayModal
        isOpen={isHowToPlayOpen}
        onClose={() => setIsHowToPlayOpen(false)}
      />

      <DailyStreakModal
        isOpen={isStreakOpen}
        streakData={streakData}
        onClose={() => setIsStreakOpen(false)}
      />

      <LeaguesModal
        isOpen={isLeaguesOpen}
        onClose={() => setIsLeaguesOpen(false)}
        onPlay={() => {
          setIsLeaguesOpen(false);
          handlePlayLevel(currentLevelId);
        }}
        completedCount={Object.keys(completedLevels).length}
        totalStars={playerStats.totalStars}
      />

      <RateUsModal
        isOpen={isRateUsOpen}
        isDarkMode={settings.darkMode}
        lang={currentLanguage}
        onClose={() => setIsRateUsOpen(false)}
        onSubmitted={(rating) => {
          setUserRating(rating);
          showTimedToast(t(currentLanguage, 'ratingThanks'), 2800);
        }}
        onOpenWriteUs={(rating) => {
          setWriteUsMoodRating(rating);
          setIsWriteUsOpen(true);
        }}
      />

      <WriteUsModal
        isOpen={isWriteUsOpen}
        isDarkMode={settings.darkMode}
        initialMoodRating={writeUsMoodRating}
        onClose={() => setIsWriteUsOpen(false)}
        onSent={() => {
          showTimedToast('✉️ Feedback ready to send!', 2800);
        }}
      />

      {/* Global Floating Toast */}
      <AnimatePresence>
        {rewardToast && (
          <motion.div
            initial={{ opacity: 0, y: -24, scale: 0.9 }}
            animate={{ opacity: 1, y: 0, scale: 1 }}
            exit={{ opacity: 0, y: -24, scale: 0.9 }}
            className="fixed top-5 left-1/2 -translate-x-1/2 z-[60] bg-neutral-900/95 text-white font-bold text-xs px-4 py-2 rounded-full shadow-2xl backdrop-blur-md flex items-center gap-2 border border-neutral-700/80 pointer-events-none"
          >
            <span>{rewardToast}</span>
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
}

using System;
using System.Collections;
using ArrowGo.Core;
using ArrowGo.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowGo.UI
{
    /// <summary>
    /// Complete native Unity UI orchestrator matching Arrow Go's original visual design:
    /// - SplashView (fixed 3 escaping arrows + wordmark + laser bar)
    /// - HomeScreen (flame emoji, trophy #12 + rose dot, Cinzel ARROW, vertical level slide, HARD LEVEL badge, glowing Continue CTA)
    /// - CollectionView (full illustrated 3D clay Records, Milestones & Trophies)
    /// - SettingsView (Lucide icons, animated toggle switches, swatches, expandable pickers, Play Billing)
    /// - Animated sliding-pill BottomNavBar
    /// - Gameplay HUD (progress hairline, bordered circles, 3 Twemoji hearts, bulb/TV +1 hint badge, Undo, Reset View)
    /// - 25%/50%/75% smiley milestone popup + micro-confetti
    /// - Exact ~1800ms in-board celebration (2 burst rings, blue bloom, 5 sparkle Twemojis, zoomed praise word, black/blue confetti, NO VictoryModal!)
    /// - Global 6-pooled TapRippleOverlay
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        private GameController _game;
        private Canvas _canvas;
        private RectTransform _safeRoot;
        private ModalsController _modals;
        private SplashView _splash;
        private CollectionView _collectionViewComp;
        private SettingsView _settingsView;
        private TapRippleOverlay _tapRipples;
        private ConfettiSystem _confetti;

        public ModalsController Modals => _modals;
        public SplashView ActiveSplash => _splash;
        public CollectionView Collection => _collectionViewComp;
        public SettingsView Settings => _settingsView;
        public ConfettiSystem Confetti => _confetti;

        // Tab views + Bottom Bar
        private GameObject _mainTabsRoot;
        private GameObject _homeView;
        private CanvasGroup _homeCg;
        private GameObject _collectionTab;
        private CanvasGroup _collectionCg;
        private GameObject _settingsTab;
        private CanvasGroup _settingsCg;
        private CanvasGroup _gameplayHudCg;
        private MainTab _lastRenderedTab = MainTab.Home;
        private AppScreenState _lastRenderedScreen = AppScreenState.Splash;
        private float _tabTransitionElapsed = 1f;
        private float _hudTransitionElapsed = 1f;
        private readonly float[] _heartDisplayAlive = { 1f, 1f, 1f };
        private GameObject _bottomNavBar;
        private Image _navBarBg;
        private Image _navBarTopLine;
        private RectTransform _navSlidingPill;
        private Image _navSlidingPillImg;
        private float _navPillX;
        private bool _navPillSnapped;

        // Home screen widgets
        private Image _homeBg;
        private Button _streakPillBtn;
        private Image _streakPillBg;
        private Image _streakPillBorder;
        private RectTransform _homeFlameRt;
        private TMP_Text _streakPillText;
        private Button _leaguePillBtn;
        private Image _leaguePillBg;
        private Image _leaguePillBorder;
        private RectTransform _homeTrophyRt;
        private TMP_Text _leaguePillText;
        private Image _leagueRoseDot;
        private TMP_Text _homeBrandTitle;
        private Image _homeSubLineL;
        private Image _homeSubLineR;
        private TMP_Text _homeSubTitle;
        private TMP_Text _homeLevelPrefix;
        private RectTransform _homeLevelNumClip;
        private TMP_Text _homeLevelNumCur;
        private TMP_Text _homeLevelNumNext;
        private GameObject _homeHardBadge;
        private Button _homeContinueBtn;
        private Image _homeContinueShadow;
        private TMP_Text _homeContinueLabel;
        private RectTransform _homeContinueRt;

        // Level vertical slide animation state
        private int _displayedHomeLevel = 1;
        private int _slideTargetLevel = -1;
        private float _slideTimer = -1f;
        private bool _slidingNow;

        // Bottom nav
        private readonly Button[] _navBtns = new Button[3];
        private readonly Image[] _navIcons = new Image[3];
        private readonly TMP_Text[] _navLabels = new TMP_Text[3];

        // Gameplay HUD
        private GameObject _gameplayHudRoot;
        private Image _hudProgressTrack;
        private Image _hudProgressFill;
        private TMP_Text _hudLevelTitle;
        private GameObject _hudHardPill;
        private readonly Image[] _hudHearts = new Image[3];
        private readonly Image[] _hudHeartGlows = new Image[3];
        private Button _hudBackBtn;
        private Button _hudRestartBtn;
        private Button _hudHintBtn;
        private Image _hudHintBadgeBg;
        private Image _hudHintTvIcon;
        private TMP_Text _hudHintBadgeText;
        private Button _hudSoundBtn;
        private Image _hudSoundIcon;
        private Button _hudSettingsBtn;
        private Button _hudUndoBtn;
        private TMP_Text _hudUndoLabel;
        private Image _hudLockPillBg;
        private TMP_Text _hudBottomLockText;
        private TMP_Text _hudBottomArrowsText;
        private Button _hudZoomResetBtn;

        // 25% / 50% / 75% Smiley Milestone Popup
        private GameObject _milestoneGo;
        private CanvasGroup _milestoneCg;
        private Image _milestoneBg;
        private Image _milestoneEmoji;
        private TMP_Text _milestonePctTxt;
        private float _milestoneElapsed;
        private bool _milestoneActive;

        // 1800ms In-Board Celebration Overlay (NO VictoryModal!)
        private GameObject _celebGo;
        private CanvasGroup _celebCg;
        private Image _celebGlow;
        private Image _celebRingBlue;
        private Image _celebRingDark;
        private TMP_Text _celebPraiseTxt;
        private readonly RectTransform[] _celebSparkles = new RectTransform[5];
        private readonly Image[] _celebSparkleImgs = new Image[5];
        private float _celebElapsed;
        private bool _celebActive;

        private Coroutine _rateUsDelayCoroutine;

        public void Initialize(GameController game)
        {
            _game = game;

            var canvasGo = new GameObject("MainUICanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390f, 844f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            _safeRoot = UiFactory.CreateRect("SafeAreaRoot", canvasGo.transform);
            UiFactory.StretchFill(_safeRoot);
            _safeRoot.gameObject.AddComponent<SafeAreaFitter>();

            _modals = gameObject.AddComponent<ModalsController>();
            _modals.Initialize(game, canvasGo.transform);

            BuildMainTabs();
            BuildGameplayHud();
            BuildMilestonePopup();
            BuildCelebrationOverlay();

            _confetti = gameObject.AddComponent<ConfettiSystem>();
            _confetti.Initialize(canvasGo.transform);

            _tapRipples = gameObject.AddComponent<TapRippleOverlay>();
            _tapRipples.Initialize(canvasGo.transform, _canvas);

            _game.OnGameStateChanged += RefreshUI;
            _game.OnGameOver += () => _modals.ShowGameOver();
            _game.OnToastRequested += msg => _modals.ShowToast(msg);
            _game.OnMilestoneReached += ShowMilestonePopup;
            _game.OnLevelCelebrationStarted += (lvl, en, hi) => ShowCelebrationOverlay(en, hi);
            _game.OnLevelCelebrationEnded += HideCelebrationOverlay;
            _game.OnRateUsPromptScheduled += ScheduleLevel5RateUs;

            // Upgraded native SplashView (exact 3 escaping arrows inside card!)
            var splashGo = new GameObject("SplashView");
            _splash = splashGo.AddComponent<SplashView>();
            _splash.BuildAndStart(
                canvasGo.transform,
                _game.Save.Data.settings.darkMode,
                _game.Audio,
                () => _game.CompleteSplashAndShowHome());

            _displayedHomeLevel = _game.CurrentLevelId;
            RefreshUI();
        }

        private void BuildMainTabs()
        {
            _mainTabsRoot = UiFactory.CreateRect("MainTabsRoot", _safeRoot).gameObject;
            UiFactory.StretchFill((RectTransform)_mainTabsRoot.transform);

            BuildHomeTab();

            // COLLECTION TAB (Full illustrated 3D clay cards!)
            var colRt = UiFactory.CreateRect("CollectionTab", _mainTabsRoot.transform);
            UiFactory.StretchFill(colRt);
            _collectionTab = colRt.gameObject;
            _collectionCg = _collectionTab.AddComponent<CanvasGroup>();
            _collectionViewComp = _collectionTab.AddComponent<CollectionView>();
            _collectionViewComp.Build(colRt, _game);

            // SETTINGS TAB (Full Lucide icons + animated toggles + swatches!)
            var setRt = UiFactory.CreateRect("SettingsTab", _mainTabsRoot.transform);
            UiFactory.StretchFill(setRt);
            _settingsTab = setRt.gameObject;
            _settingsCg = _settingsTab.AddComponent<CanvasGroup>();
            _settingsView = _settingsTab.AddComponent<SettingsView>();
            _settingsView.Build(setRt, _game, _modals);

            BuildBottomNavBar();
        }

        private void BuildHomeTab()
        {
            var homeRt = UiFactory.CreateRect("HomeTab", _mainTabsRoot.transform);
            UiFactory.StretchFill(homeRt);
            _homeBg = homeRt.gameObject.AddComponent<Image>();
            _homeView = homeRt.gameObject;
            _homeCg = _homeView.AddComponent<CanvasGroup>();

            // Top Streak Pill (compact 30dp height matching HomeScreen.tsx)
            var spRt = UiFactory.CreateRect("StreakPillBtn", homeRt);
            spRt.anchorMin = new Vector2(0f, 1f); spRt.anchorMax = new Vector2(0f, 1f);
            spRt.pivot = new Vector2(0f, 1f); spRt.anchoredPosition = new Vector2(16f, -16f);
            spRt.sizeDelta = new Vector2(128f, 30f);
            _streakPillBg = UiFactory.AddRoundedImage(spRt.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#F0F3FA"), pillHeightDp: 30f);
            _streakPillBorder = UiFactory.AddBorderOverlay(spRt, ProceduralUiSprites.ThinPillBorder, GameConstants.Hex("#E1E7F5"), pillHeightDp: 30f);
            _streakPillBtn = spRt.gameObject.AddComponent<Button>();
            _streakPillBtn.targetGraphic = _streakPillBg;
            _streakPillBtn.transition = Selectable.Transition.None;
            spRt.gameObject.AddComponent<ButtonPressSpring>();
            _streakPillBtn.onClick.AddListener(() => _modals.ShowDailyStreak());

            var flameImg = UiFactory.AddEmojiImage(spRt, "Flame", "flame", 16f);
            _homeFlameRt = flameImg.rectTransform;
            _homeFlameRt.anchorMin = new Vector2(0f, 0.5f); _homeFlameRt.anchorMax = new Vector2(0f, 0.5f);
            _homeFlameRt.anchoredPosition = new Vector2(18f, 0f);

            _streakPillText = UiFactory.AddTextWeighted(spRt, "Txt", "1 Day Streak", 11.8f, GameConstants.Hex("#384461"), TextAlignmentOptions.Left, FontWeightKind.OutfitSemiBold);
            _streakPillText.rectTransform.anchorMin = new Vector2(0f, 0f); _streakPillText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _streakPillText.rectTransform.offsetMin = new Vector2(31f, 0f); _streakPillText.rectTransform.offsetMax = new Vector2(-10f, 0f);

            // Top League Pill (compact 80x30 matching HomeScreen.tsx)
            var lpRt = UiFactory.CreateRect("LeaguePillBtn", homeRt);
            lpRt.anchorMin = new Vector2(1f, 1f); lpRt.anchorMax = new Vector2(1f, 1f);
            lpRt.pivot = new Vector2(1f, 1f); lpRt.anchoredPosition = new Vector2(-16f, -16f);
            lpRt.sizeDelta = new Vector2(80f, 30f);
            _leaguePillBg = UiFactory.AddRoundedImage(lpRt.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#FFFBEB"), pillHeightDp: 30f);
            _leaguePillBorder = UiFactory.AddBorderOverlay(lpRt, ProceduralUiSprites.ThinPillBorder, GameConstants.Hex("#FDE68A"), pillHeightDp: 30f);
            _leaguePillBtn = lpRt.gameObject.AddComponent<Button>();
            _leaguePillBtn.targetGraphic = _leaguePillBg;
            _leaguePillBtn.transition = Selectable.Transition.None;
            lpRt.gameObject.AddComponent<ButtonPressSpring>();
            _leaguePillBtn.onClick.AddListener(() => _modals.ShowLeagues());

            var trophyImg = UiFactory.AddSpriteIcon(lpRt, "Trophy", UiSpriteLibrary.Clay("trophy_gold"), 18f, Color.white);
            _homeTrophyRt = trophyImg.rectTransform;
            _homeTrophyRt.anchorMin = new Vector2(0f, 0.5f); _homeTrophyRt.anchorMax = new Vector2(0f, 0.5f);
            _homeTrophyRt.anchoredPosition = new Vector2(20f, 0f);

            _leaguePillText = UiFactory.AddTextWeighted(lpRt, "Txt", "#12", 12.8f, GameConstants.Hex("#78350F"), TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            _leaguePillText.rectTransform.anchorMin = new Vector2(0.32f, 0f); _leaguePillText.rectTransform.anchorMax = new Vector2(0.84f, 1f);
            _leaguePillText.rectTransform.offsetMin = Vector2.zero; _leaguePillText.rectTransform.offsetMax = Vector2.zero;

            var dotRt = UiFactory.CreateRect("RoseDot", lpRt);
            dotRt.anchorMin = new Vector2(1f, 0.5f); dotRt.anchorMax = new Vector2(1f, 0.5f);
            dotRt.anchoredPosition = new Vector2(-14f, 0f); dotRt.sizeDelta = new Vector2(6.5f, 6.5f);
            _leagueRoseDot = dotRt.gameObject.AddComponent<Image>();
            _leagueRoseDot.sprite = ProceduralUiSprites.Circle;
            _leagueRoseDot.color = GameConstants.Hex("#F43F5E");
            _leagueRoseDot.raycastTarget = false;

            // Center Branding: Cinzel ARROW + — PATH PUZZLE —
            _homeBrandTitle = UiFactory.AddTextWeighted(homeRt, "HomeBrand", "ARROW", 44f, GameConstants.Hex("#0F172A"),
                TextAlignmentOptions.Center, FontWeightKind.CinzelSemiBold);
            _homeBrandTitle.characterSpacing = 14f;
            SetCenterAnchored(_homeBrandTitle.rectTransform, 0f, 88f, 340f, 60f);

            var subRow = UiFactory.CreateRect("SubRow", homeRt);
            SetCenterAnchored(subRow, 0f, 44f, 240f, 22f);
            _homeSubLineL = AddSubHairline(subRow, -78f);
            _homeSubLineR = AddSubHairline(subRow, 78f);
            _homeSubTitle = UiFactory.AddTextWeighted(subRow, "HomeSub", "PATH PUZZLE", 11f, GameConstants.Hex("#475569"),
                TextAlignmentOptions.Center, FontWeightKind.OutfitMedium);
            _homeSubTitle.characterSpacing = 12f;
            UiFactory.StretchFill(_homeSubTitle.rectTransform);

            // Animated vertical-sliding Level Number indicator
            var lvlRow = UiFactory.CreateRect("LevelIndicatorRow", homeRt);
            SetCenterAnchored(lvlRow, 0f, -14f, 220f, 40f);
            _homeLevelPrefix = UiFactory.AddTextWeighted(lvlRow, "Prefix", "Level", 22.5f, GameConstants.Hex("#4F46E5"),
                TextAlignmentOptions.Right, FontWeightKind.OutfitBold);
            _homeLevelPrefix.rectTransform.anchorMin = new Vector2(0f, 0f); _homeLevelPrefix.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            _homeLevelPrefix.rectTransform.offsetMin = Vector2.zero; _homeLevelPrefix.rectTransform.offsetMax = new Vector2(-4f, 0f);

            _homeLevelNumClip = UiFactory.CreateRect("NumClip", lvlRow);
            _homeLevelNumClip.anchorMin = new Vector2(0.56f, 0f); _homeLevelNumClip.anchorMax = new Vector2(0.95f, 1f);
            _homeLevelNumClip.offsetMin = Vector2.zero; _homeLevelNumClip.offsetMax = Vector2.zero;
            _homeLevelNumClip.gameObject.AddComponent<RectMask2D>();

            _homeLevelNumCur = UiFactory.AddTextWeighted(_homeLevelNumClip, "NumCur", "1", 23.5f, GameConstants.Hex("#4F46E5"),
                TextAlignmentOptions.Left, FontWeightKind.OutfitBlack);
            UiFactory.StretchFill(_homeLevelNumCur.rectTransform);
            _homeLevelNumCur.rectTransform.offsetMin = new Vector2(6f, 0f);

            _homeLevelNumNext = UiFactory.AddTextWeighted(_homeLevelNumClip, "NumNext", "2", 23.5f, GameConstants.Hex("#4F46E5"),
                TextAlignmentOptions.Left, FontWeightKind.OutfitBlack);
            UiFactory.StretchFill(_homeLevelNumNext.rectTransform);
            _homeLevelNumNext.rectTransform.offsetMin = new Vector2(6f, 0f);
            _homeLevelNumNext.alpha = 0f;

            // Boss HARD LEVEL badge (shown when level < 2000 && level % 15 == 0)
            var hbRt = UiFactory.CreateRect("HardLevelBadge", homeRt);
            SetCenterAnchored(hbRt, 0f, -50f, 118f, 24f);
            UiFactory.AddRoundedImage(hbRt.gameObject, UiSpriteLibrary.UiSprite("btn_rose_gradient") ?? ProceduralUiSprites.Pill, Color.white);
            var hfl = UiFactory.AddEmojiImage(hbRt, "Fl", "flame", 12f);
            hfl.rectTransform.anchorMin = new Vector2(0.16f, 0.5f); hfl.rectTransform.anchorMax = new Vector2(0.16f, 0.5f);
            var hTxt = UiFactory.AddTextWeighted(hbRt, "Txt", "HARD LEVEL", 10f, Color.white, TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            hTxt.rectTransform.anchorMin = new Vector2(0.26f, 0f); hTxt.rectTransform.anchorMax = new Vector2(0.95f, 1f);
            hTxt.rectTransform.offsetMin = Vector2.zero; hTxt.rectTransform.offsetMax = Vector2.zero;
            _homeHardBadge = hbRt.gameObject;
            _homeHardBadge.SetActive(false);

            // Big Glowing Cobalt Continue Button (with soft shadow + breathing pulse!)
            var contWrap = UiFactory.CreateRect("ContinueWrap", homeRt);
            contWrap.anchorMin = new Vector2(0.5f, 0f); contWrap.anchorMax = new Vector2(0.5f, 0f);
            contWrap.anchoredPosition = new Vector2(0f, 134f); contWrap.sizeDelta = new Vector2(280f, 60f);
            _homeContinueRt = contWrap;

            var shRt = UiFactory.CreateRect("BtnGlowShadow", contWrap);
            shRt.anchorMin = Vector2.zero; shRt.anchorMax = Vector2.one;
            shRt.offsetMin = new Vector2(-18f, -20f); shRt.offsetMax = new Vector2(18f, 4f);
            _homeContinueShadow = shRt.gameObject.AddComponent<Image>();
            _homeContinueShadow.sprite = UiSpriteLibrary.UiSprite("soft_shadow_pill") ?? ProceduralUiSprites.Pill;
            _homeContinueShadow.type = Image.Type.Sliced;
            _homeContinueShadow.color = new Color(1f, 1f, 1f, 0.85f);
            _homeContinueShadow.raycastTarget = false;

            _homeContinueBtn = UiFactory.AddPillButton(contWrap, "ContinueBtn", "Continue", Color.white, Color.white, 17.5f,
                out _homeContinueLabel, UiSpriteLibrary.UiSprite("btn_blue_gradient"), FontWeightKind.OutfitExtraBold);
            UiFactory.ApplyPillCap(_homeContinueBtn.GetComponent<Image>(), 60f);
            UiFactory.StretchFill(_homeContinueBtn.GetComponent<RectTransform>());
            _homeContinueBtn.onClick.AddListener(() => _game.StartOrResumeCurrentLevel());
        }

        private static Image AddSubHairline(Transform parent, float x)
        {
            var rt = UiFactory.CreateRect("Hairline", parent);
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f); rt.sizeDelta = new Vector2(16f, 1.2f);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = GameConstants.Hex("#94A3B8");
            img.raycastTarget = false;
            return img;
        }

        private void BuildBottomNavBar()
        {
            var navRt = UiFactory.CreateRect("BottomNavBar", _mainTabsRoot.transform);
            navRt.anchorMin = new Vector2(0f, 0f); navRt.anchorMax = new Vector2(1f, 0f);
            navRt.pivot = new Vector2(0.5f, 0f); navRt.anchoredPosition = Vector2.zero;
            navRt.sizeDelta = new Vector2(0f, 70f);
            _navBarBg = navRt.gameObject.AddComponent<Image>();
            _navBarBg.color = GameConstants.Hex("#EDF1FA", 0.96f);
            _bottomNavBar = navRt.gameObject;

            var topLine = UiFactory.CreateRect("TopBorder", navRt);
            topLine.anchorMin = new Vector2(0f, 1f); topLine.anchorMax = new Vector2(1f, 1f);
            topLine.pivot = new Vector2(0.5f, 1f); topLine.sizeDelta = new Vector2(0f, 1f);
            _navBarTopLine = topLine.gameObject.AddComponent<Image>();
            _navBarTopLine.color = GameConstants.Hex("#D8E0F0");
            _navBarTopLine.raycastTarget = false;

            // Smooth spring-gliding active pill indicator matching BottomNavBar.tsx (w-14 h-8 = 56x32dp)
            _navSlidingPill = UiFactory.CreateRect("SlidingActivePill", navRt);
            _navSlidingPill.anchorMin = new Vector2(0.5f, 0.65f); _navSlidingPill.anchorMax = new Vector2(0.5f, 0.65f);
            _navSlidingPill.sizeDelta = new Vector2(56f, 32f);
            _navSlidingPillImg = UiFactory.AddRoundedImage(_navSlidingPill.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#DBE4FB"), pillHeightDp: 32f);
            _navSlidingPillImg.raycastTarget = false;

            string[] lucideIcons = { "home", "star", "settings" };
            string[] names = { "Home", "Collection", "Settings" };

            for (int i = 0; i < 3; i++)
            {
                int tabIdx = i;
                var bRt = UiFactory.CreateRect($"NavBtn_{names[i]}", navRt);
                bRt.anchorMin = new Vector2(i / 3f, 0f); bRt.anchorMax = new Vector2((i + 1) / 3f, 1f);
                bRt.offsetMin = Vector2.zero; bRt.offsetMax = Vector2.zero;

                var hit = bRt.gameObject.AddComponent<Image>(); hit.color = Color.clear;
                var btn = bRt.gameObject.AddComponent<Button>(); btn.targetGraphic = hit;
                btn.transition = Selectable.Transition.None;
                bRt.gameObject.AddComponent<ButtonPressSpring>().pressedScale = 0.88f;
                btn.onClick.AddListener(() =>
                {
                    _game.SelectTab((MainTab)tabIdx);
                    if (tabIdx == (int)MainTab.Collection) _collectionViewComp?.PlayEntranceAnimation();
                });

                var ic = UiFactory.AddSpriteIcon(bRt, "Icon", UiSpriteLibrary.Icon(lucideIcons[i]), 21f, GameConstants.Hex("#6B7694"));
                ic.rectTransform.anchorMin = new Vector2(0.5f, 0.65f); ic.rectTransform.anchorMax = new Vector2(0.5f, 0.65f);

                var lbl = UiFactory.AddTextWeighted(bRt, "Txt", names[i], 11f, GameConstants.Hex("#65718E"),
                    TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
                lbl.rectTransform.anchorMin = new Vector2(0f, 0.08f); lbl.rectTransform.anchorMax = new Vector2(1f, 0.40f);
                lbl.rectTransform.offsetMin = Vector2.zero; lbl.rectTransform.offsetMax = Vector2.zero;

                _navBtns[i] = btn;
                _navIcons[i] = ic;
                _navLabels[i] = lbl;
            }
        }

        private void BuildGameplayHud()
        {
            var hudRt = UiFactory.CreateRect("GameplayHudRoot", _safeRoot);
            UiFactory.StretchFill(hudRt);
            _gameplayHudRoot = hudRt.gameObject;
            _gameplayHudCg = _gameplayHudRoot.AddComponent<CanvasGroup>();

            // Top Progress Hairline (non-blocking raycast!)
            var progBg = UiFactory.CreateRect("ProgressTrack", hudRt);
            progBg.anchorMin = new Vector2(0f, 1f); progBg.anchorMax = new Vector2(1f, 1f);
            progBg.anchoredPosition = new Vector2(0f, -2f); progBg.sizeDelta = new Vector2(0f, 4f);
            _hudProgressTrack = progBg.gameObject.AddComponent<Image>();
            _hudProgressTrack.color = GameConstants.Hex("#CBD5E1", 0.45f);
            _hudProgressTrack.raycastTarget = false;

            var progFillRt = UiFactory.CreateRect("ProgressFill", progBg);
            UiFactory.StretchFill(progFillRt);
            progFillRt.pivot = new Vector2(0f, 0.5f);
            _hudProgressFill = progFillRt.gameObject.AddComponent<Image>();
            _hudProgressFill.sprite = null;
            _hudProgressFill.color = GameConstants.Hex("#5266FC");
            _hudProgressFill.raycastTarget = false;

            // Left Buttons: Back + Restart
            _hudBackBtn = CreateCircleIconBtn(hudRt, "BackBtn", "arrow_left", new Vector2(0f, 1f), new Vector2(30f, -36f), () => _game.SelectTab(MainTab.Home));
            _hudRestartBtn = CreateCircleIconBtn(hudRt, "RestartBtn", "rotate_ccw", new Vector2(0f, 1f), new Vector2(76f, -36f), () => _game.RestartCurrentUnfinishedLevel());

            // Center Level Title + Optional Hard Pill + 3 Bundled Twemoji Hearts
            _hudLevelTitle = UiFactory.AddTextWeighted(hudRt, "HudLevelTitle", "Level 1", 16.5f, GameConstants.Hex("#0F172A"),
                TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            _hudLevelTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f); _hudLevelTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _hudLevelTitle.rectTransform.anchoredPosition = new Vector2(0f, -24f); _hudLevelTitle.rectTransform.sizeDelta = new Vector2(140f, 24f);

            var hPill = UiFactory.CreateRect("HudHardPill", hudRt);
            hPill.anchorMin = new Vector2(0.5f, 1f); hPill.anchorMax = new Vector2(0.5f, 1f);
            hPill.anchoredPosition = new Vector2(0f, -64f); hPill.sizeDelta = new Vector2(54f, 16f);
            var hpBg = UiFactory.AddRoundedImage(hPill.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#F43F5E"), pillHeightDp: 16f);
            hpBg.raycastTarget = false;
            var hpt = UiFactory.AddTextWeighted(hPill, "Txt", "HARD", 8.5f, Color.white, TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            UiFactory.StretchFill(hpt.rectTransform);
            _hudHardPill = hPill.gameObject;
            _hudHardPill.SetActive(false);

            for (int i = 0; i < 3; i++)
            {
                var hRt = UiFactory.CreateRect($"Heart_{i}", hudRt);
                hRt.anchorMin = new Vector2(0.5f, 1f); hRt.anchorMax = new Vector2(0.5f, 1f);
                hRt.anchoredPosition = new Vector2((i - 1) * 19f, -46f); hRt.sizeDelta = new Vector2(15.5f, 15.5f);
                _hudHeartGlows[i] = hRt.gameObject.AddComponent<Image>();
                _hudHeartGlows[i].sprite = UiSpriteLibrary.Emoji("heart");
                _hudHeartGlows[i].preserveAspect = true;
                _hudHeartGlows[i].raycastTarget = false;
                _hudHearts[i] = _hudHeartGlows[i];
            }

            // Right Buttons: Hint (amber border + count / TV+1), Sound, Settings
            _hudHintBtn = CreateCircleIconBtn(hudRt, "HintBtn", "lightbulb", new Vector2(1f, 1f), new Vector2(-122f, -36f), () =>
            {
                if (_game.HintsCount > 0)
                {
                    _game.UseHintOrNeedReward();
                }
                else
                {
                    bool useRewarded = _game.Ads.CanShowRewarded;
                    bool useRewardedInter = !useRewarded && _game.Ads.CanShowRewardedInterstitial;
                    if (!useRewarded && !useRewardedInter)
                    {
                        _modals.ShowToast(LocalizationManager.T("adUnavailableDesc"));
                        return;
                    }
                    _modals.ShowRewardedOptIn(accepted =>
                    {
                        if (accepted)
                            _game.GrantHintsViaRewardedAd(useRewardedInterstitial: useRewardedInter, _ => { });
                    });
                }
            });
            var hintBrd = _hudHintBtn.transform.Find("Border")?.GetComponent<Image>();
            if (hintBrd != null) hintBrd.color = GameConstants.Hex("#FCD34D");

            var badgeGo = UiFactory.CreateRect("HintCountBadge", _hudHintBtn.transform);
            badgeGo.anchorMin = new Vector2(1f, 1f); badgeGo.anchorMax = new Vector2(1f, 1f);
            badgeGo.anchoredPosition = new Vector2(-2f, -2f); badgeGo.sizeDelta = new Vector2(20f, 18f);
            _hudHintBadgeBg = UiFactory.AddRoundedImage(badgeGo.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#F59E0B"));
            _hudHintTvIcon = UiFactory.AddEmojiImage(badgeGo, "Tv", "tv", 10f);
            _hudHintTvIcon.rectTransform.anchorMin = new Vector2(0.28f, 0.5f); _hudHintTvIcon.rectTransform.anchorMax = new Vector2(0.28f, 0.5f);
            _hudHintTvIcon.gameObject.SetActive(false);
            _hudHintBadgeText = UiFactory.AddTextWeighted(badgeGo, "Count", "3", 10f, Color.white, TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            UiFactory.StretchFill(_hudHintBadgeText.rectTransform);

            _hudSoundBtn = CreateCircleIconBtn(hudRt, "SoundBtn", "volume_2", new Vector2(1f, 1f), new Vector2(-76f, -36f), () =>
            {
                _game.Save.Data.settings.soundEnabled = !_game.Save.Data.settings.soundEnabled;
                _game.ApplySettingsAndSave();
            });
            _hudSoundIcon = _hudSoundBtn.transform.Find("Icon").GetComponent<Image>();

            _hudSettingsBtn = CreateCircleIconBtn(hudRt, "HudSettingsBtn", "settings", new Vector2(1f, 1f), new Vector2(-30f, -36f), () =>
            {
                _game.SelectTab(MainTab.Settings);
            });

            // Bottom Footer (Active Unfinished Undo + Arrows Left + Reset View — crisp 1px pill borders!)
            var lockPill = UiFactory.CreateRect("BottomLockBadge", hudRt);
            lockPill.anchorMin = new Vector2(0f, 0f); lockPill.anchorMax = new Vector2(0f, 0f);
            lockPill.anchoredPosition = new Vector2(58f, 26f); lockPill.sizeDelta = new Vector2(84f, 32f);
            _hudLockPillBg = UiFactory.AddRoundedImage(lockPill.gameObject, ProceduralUiSprites.Pill, Color.white, pillHeightDp: 32f);
            UiFactory.AddBorderOverlay(lockPill, ProceduralUiSprites.ThinPillBorder, GameConstants.Hex("#E2E8F0"), pillHeightDp: 32f);
            _hudUndoBtn = lockPill.gameObject.AddComponent<Button>();
            _hudUndoBtn.targetGraphic = _hudLockPillBg;
            lockPill.gameObject.AddComponent<ButtonPressSpring>();
            _hudUndoBtn.onClick.AddListener(() => _game.UndoLastMove());

            var uIc = UiFactory.AddSpriteIcon(lockPill, "UIc", UiSpriteLibrary.Icon("rotate_ccw"), 13f, GameConstants.Hex("#64748B"));
            uIc.rectTransform.anchorMin = new Vector2(0.24f, 0.5f); uIc.rectTransform.anchorMax = new Vector2(0.24f, 0.5f);
            _hudUndoLabel = UiFactory.AddTextWeighted(lockPill, "UndoTxt", "Undo", 12f, GameConstants.Hex("#64748B"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            _hudUndoLabel.rectTransform.anchorMin = new Vector2(0.38f, 0f); _hudUndoLabel.rectTransform.anchorMax = new Vector2(0.95f, 1f);
            _hudUndoLabel.rectTransform.offsetMin = Vector2.zero; _hudUndoLabel.rectTransform.offsetMax = Vector2.zero;
            _hudBottomLockText = _hudUndoLabel;

            _hudBottomArrowsText = UiFactory.AddTextWeighted(hudRt, "ArrowsLeftTxt", "16 arrows left", 13f, GameConstants.Hex("#475569"),
                TextAlignmentOptions.Center, FontWeightKind.OutfitBold);
            _hudBottomArrowsText.rectTransform.anchorMin = new Vector2(0.5f, 0f); _hudBottomArrowsText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _hudBottomArrowsText.rectTransform.anchoredPosition = new Vector2(0f, 26f); _hudBottomArrowsText.rectTransform.sizeDelta = new Vector2(148f, 26f);

            _hudZoomResetBtn = UiFactory.AddPillButton(hudRt, "ZoomResetBtn", "Reset View", Color.white, GameConstants.Hex("#475569"), 11.8f, out _);
            UiFactory.ApplyPillCap(_hudZoomResetBtn.GetComponent<Image>(), 32f);
            var zrRt = _hudZoomResetBtn.GetComponent<RectTransform>();
            zrRt.anchorMin = new Vector2(1f, 0f); zrRt.anchorMax = new Vector2(1f, 0f);
            zrRt.anchoredPosition = new Vector2(-61f, 26f); zrRt.sizeDelta = new Vector2(90f, 32f);
            UiFactory.AddBorderOverlay(zrRt, ProceduralUiSprites.ThinPillBorder, GameConstants.Hex("#E2E8F0"), pillHeightDp: 32f);
            _hudZoomResetBtn.onClick.AddListener(() => _game.Board.ResetZoomAndPan());
        }

        private Button CreateCircleIconBtn(RectTransform parent, string name, string lucideName, Vector2 anchor, Vector2 pos, Action onClick)
        {
            var rt = UiFactory.CreateRect(name, parent);
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(38f, 38f);
            var bg = UiFactory.AddRoundedImage(rt.gameObject, ProceduralUiSprites.Circle, Color.white);
            UiFactory.AddBorderOverlay(rt, ProceduralUiSprites.ThinPillBorder, GameConstants.Hex("#E2E8F0"), pillHeightDp: 38f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            rt.gameObject.AddComponent<ButtonPressSpring>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var img = UiFactory.AddSpriteIcon(rt, "Icon", UiSpriteLibrary.Icon(lucideName), 18f, GameConstants.Hex("#0F172A"));
            img.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            return btn;
        }

        // 25% / 50% / 75% SMILEY MILESTONE POPUP
        private void BuildMilestonePopup()
        {
            var rt = UiFactory.CreateRect("MilestonePopup", _safeRoot);
            rt.anchorMin = new Vector2(0.5f, 0.80f); rt.anchorMax = new Vector2(0.5f, 0.80f);
            rt.sizeDelta = new Vector2(76f, 76f);
            _milestoneCg = rt.gameObject.AddComponent<CanvasGroup>();
            _milestoneBg = rt.gameObject.AddComponent<Image>();
            _milestoneBg.sprite = UiSpriteLibrary.UiSprite("milestone_bg_50");
            _milestoneBg.raycastTarget = false;

            _milestoneEmoji = UiFactory.AddEmojiImage(rt, "Emoji", "smile", 40f);
            _milestoneEmoji.rectTransform.anchorMin = new Vector2(0.5f, 0.56f); _milestoneEmoji.rectTransform.anchorMax = new Vector2(0.5f, 0.56f);

            var pctPill = UiFactory.CreateRect("PctPill", rt);
            pctPill.anchorMin = new Vector2(0.5f, 0.08f); pctPill.anchorMax = new Vector2(0.5f, 0.08f);
            pctPill.sizeDelta = new Vector2(40f, 18f);
            UiFactory.AddRoundedImage(pctPill.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#0F172A", 0.88f));
            _milestonePctTxt = UiFactory.AddTextWeighted(pctPill, "Txt", "50%", 10f, Color.white, TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            UiFactory.StretchFill(_milestonePctTxt.rectTransform);

            _milestoneGo = rt.gameObject;
            _milestoneGo.SetActive(false);
        }

        public void ShowMilestonePopup(int percent)
        {
            _milestoneActive = true;
            _milestoneElapsed = 0f;
            string bgName = percent >= 75 ? "milestone_bg_75" : (percent >= 50 ? "milestone_bg_50" : "milestone_bg_25");
            string emName = percent >= 75 ? "party" : (percent >= 50 ? "smile" : "happy");
            _milestoneBg.sprite = UiSpriteLibrary.UiSprite(bgName);
            _milestoneEmoji.sprite = UiSpriteLibrary.Emoji(emName);
            _milestonePctTxt.text = $"{percent}%";
            _milestoneGo.transform.SetAsLastSibling();
            _milestoneGo.SetActive(true);
            _confetti?.Burst(16, ConfettiSystem.MilestonePalette, 220f, new Vector2(0f, 180f));
        }

        public void HideMilestonePopup()
        {
            _milestoneActive = false;
            if (_milestoneGo != null) _milestoneGo.SetActive(false);
        }

        // EXACT 1800ms IN-BOARD CELEBRATION (NO generic VictoryModal!)
        private void BuildCelebrationOverlay()
        {
            var rt = UiFactory.CreateRect("CelebrationOverlay", _safeRoot);
            UiFactory.StretchFill(rt);
            _celebCg = rt.gameObject.AddComponent<CanvasGroup>();
            _celebCg.blocksRaycasts = false;

            var glowRt = UiFactory.CreateRect("BlueGlowBloom", rt);
            glowRt.anchorMin = new Vector2(0.5f, 0.5f); glowRt.anchorMax = new Vector2(0.5f, 0.5f);
            glowRt.sizeDelta = new Vector2(360f, 360f);
            _celebGlow = glowRt.gameObject.AddComponent<Image>();
            _celebGlow.sprite = UiSpriteLibrary.UiSprite("soft_radial_glow");
            _celebGlow.color = GameConstants.Hex("#3B82F6", 0.35f);
            _celebGlow.raycastTarget = false;

            var rbRt = UiFactory.CreateRect("BurstRingBlue", rt);
            rbRt.anchorMin = new Vector2(0.5f, 0.5f); rbRt.anchorMax = new Vector2(0.5f, 0.5f);
            rbRt.sizeDelta = new Vector2(180f, 180f);
            _celebRingBlue = rbRt.gameObject.AddComponent<Image>();
            _celebRingBlue.sprite = UiSpriteLibrary.UiSprite("ring_outline");
            _celebRingBlue.color = GameConstants.Hex("#3B82F6", 0.8f);
            _celebRingBlue.raycastTarget = false;

            var rdRt = UiFactory.CreateRect("BurstRingDark", rt);
            rdRt.anchorMin = new Vector2(0.5f, 0.5f); rdRt.anchorMax = new Vector2(0.5f, 0.5f);
            rdRt.sizeDelta = new Vector2(140f, 140f);
            _celebRingDark = rdRt.gameObject.AddComponent<Image>();
            _celebRingDark.sprite = UiSpriteLibrary.UiSprite("ring_outline");
            _celebRingDark.color = GameConstants.Hex("#0F172A", 0.7f);
            _celebRingDark.raycastTarget = false;

            string[] sparkleNames = { "sparkles", "blue_diamond", "star", "sparkles", "glow_star" };
            for (int i = 0; i < 5; i++)
            {
                var sp = UiFactory.AddEmojiImage(rt, $"Sparkle_{i}", sparkleNames[i], 30f);
                sp.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); sp.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                _celebSparkles[i] = sp.rectTransform;
                _celebSparkleImgs[i] = sp;
            }

            _celebPraiseTxt = UiFactory.AddTextWeighted(rt, "PraiseWord", "SUPERB!", 44f, GameConstants.Hex("#0F172A"),
                TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            _celebPraiseTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); _celebPraiseTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _celebPraiseTxt.rectTransform.sizeDelta = new Vector2(360f, 80f);

            _celebGo = rt.gameObject;
            _celebGo.SetActive(false);
        }

        public void ShowCelebrationOverlay(string praiseEn, string praiseHi)
        {
            bool dark = _game.Save.Data.settings.darkMode;
            bool isHi = _game.Save.Data.settings.language == "hi";
            _celebPraiseTxt.text = isHi ? praiseHi : praiseEn;
            _celebPraiseTxt.color = dark ? Color.white : GameConstants.Hex("#0F172A");
            _celebRingDark.color = dark ? new Color(1f, 1f, 1f, 0.7f) : GameConstants.Hex("#0F172A", 0.72f);
            _celebActive = true;
            _celebElapsed = 0f;
            _celebCg.alpha = 1f;
            _celebGo.transform.SetAsLastSibling();
            _celebGo.SetActive(true);
            _confetti?.Burst(42, ConfettiSystem.CelebrationPalette, 410f, Vector2.zero);
        }

        public void HideCelebrationOverlay()
        {
            _celebActive = false;
            _celebGo.SetActive(false);
            _confetti?.Clear();
        }

        public void AdvanceCelebrationForCapture(float sec)
        {
            _celebElapsed = sec;
            ApplyCelebrationFrame();
        }

        public void SnapTabAndNavForCapture()
        {
            _tabTransitionElapsed = 1f;
            _hudTransitionElapsed = 1f;
            if (_homeCg != null) { _homeCg.alpha = 1f; ((RectTransform)_homeCg.transform).anchoredPosition = Vector2.zero; }
            if (_collectionCg != null) { _collectionCg.alpha = 1f; ((RectTransform)_collectionCg.transform).anchoredPosition = Vector2.zero; }
            if (_settingsCg != null) { _settingsCg.alpha = 1f; ((RectTransform)_settingsCg.transform).anchoredPosition = Vector2.zero; }
            if (_gameplayHudCg != null) _gameplayHudCg.alpha = 1f;
            if (_navSlidingPill != null && _bottomNavBar != null)
            {
                float barW = ((RectTransform)_bottomNavBar.transform).rect.width;
                if (barW > 10f)
                {
                    _navPillX = ((int)_game.CurrentTab - 1) * (barW / 3f);
                    _navPillSnapped = true;
                    _navSlidingPill.anchoredPosition = new Vector2(_navPillX, 0f);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                bool act = ((int)_game.CurrentTab == i);
                _navIcons[i].rectTransform.localScale = Vector3.one * (act ? 1.12f : 1f);
                _navIcons[i].rectTransform.anchoredPosition = new Vector2(0f, act ? 1.5f : 0f);
            }
        }

        private void ScheduleLevel5RateUs()
        {
            if (_rateUsDelayCoroutine != null) StopCoroutine(_rateUsDelayCoroutine);
            _rateUsDelayCoroutine = StartCoroutine(DelayedRateUsRoutine());
        }

        private IEnumerator DelayedRateUsRoutine()
        {
            yield return new WaitForSecondsRealtime(0.42f);
            _rateUsDelayCoroutine = null;
            if (_game.ShouldScheduleRateUsAfterLevel5 && !_game.Save.Data.hasPromptedRateUs)
            {
                _game.ConsumeRateUsSchedule();
                _modals.ShowRateUs();
            }
        }

        public void RefreshUI()
        {
            if (_game == null || _game.Save == null) return;
            var save = _game.Save.Data;
            bool dark = save.settings.darkMode;
            var pal = ThemeStyleHelper.GetPalette(dark);
            _tapRipples?.SetDarkMode(dark);

            bool showSplash = _game.CurrentScreen == AppScreenState.Splash;
            bool showTabs = _game.CurrentScreen == AppScreenState.MainTabs;
            bool showHud = _game.CurrentScreen == AppScreenState.Gameplay;

            _mainTabsRoot.SetActive(showTabs);
            _gameplayHudRoot.SetActive(showHud);
            if (showSplash) return;

            if (showTabs)
            {
                bool tabChanged = _lastRenderedScreen != AppScreenState.MainTabs || _lastRenderedTab != _game.CurrentTab;
                if (tabChanged)
                {
                    _tabTransitionElapsed = 0f;
                    if (_game.CurrentTab == MainTab.Collection) _collectionViewComp?.ResetToTopAndSyncScroll();
                    if (_game.CurrentTab == MainTab.Settings) _settingsView?.ResetToTop();
                }
                _lastRenderedTab = _game.CurrentTab;
                _lastRenderedScreen = AppScreenState.MainTabs;

                _homeView.SetActive(_game.CurrentTab == MainTab.Home);
                _collectionTab.SetActive(_game.CurrentTab == MainTab.Collection);
                _settingsTab.SetActive(_game.CurrentTab == MainTab.Settings);

                // Bottom Nav Bar
                _navBarBg.color = dark ? GameConstants.Hex("#0F1523", 0.96f) : GameConstants.Hex("#EDF1FA", 0.96f);
                _navBarTopLine.color = dark ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#D8E0F0");
                _navSlidingPillImg.color = dark ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#DBE4FB");

                string[] navKeys = { "home", "collection", "settings" };
                for (int i = 0; i < 3; i++)
                {
                    bool active = ((int)_game.CurrentTab == i);
                    _navIcons[i].color = active ? (dark ? GameConstants.Hex("#818CF8") : GameConstants.Hex("#3B52D9")) : (dark ? GameConstants.Hex("#94A3B8") : GameConstants.Hex("#6B7694"));
                    _navLabels[i].text = LocalizationManager.T(navKeys[i]);
                    _navLabels[i].color = active ? (dark ? GameConstants.Hex("#818CF8") : GameConstants.Hex("#2E42B6")) : (dark ? GameConstants.Hex("#94A3B8") : GameConstants.Hex("#65718E"));
                }

                // Home Screen
                _homeBg.color = pal.screenBg;
                _streakPillBg.color = dark ? GameConstants.Hex("#1E293B", 0.92f) : GameConstants.Hex("#F0F3FA");
                _streakPillBorder.color = dark ? GameConstants.Hex("#334155") : GameConstants.Hex("#E1E7F5");
                _streakPillText.text = $"{Mathf.Max(1, save.streak.currentStreak)} {LocalizationManager.T("dayStreak")}";
                _streakPillText.color = dark ? GameConstants.Hex("#E2E8F0") : GameConstants.Hex("#384461");

                _leaguePillBg.color = dark ? GameConstants.Hex("#451A03", 0.55f) : GameConstants.Hex("#FFFBEB");
                _leaguePillBorder.color = dark ? GameConstants.Hex("#92400E") : GameConstants.Hex("#FDE68A");
                int rank = save.currentLevelId >= 1000 ? 1 : (save.currentLevelId >= 400 ? 2 : (save.currentLevelId >= 150 ? 4 : (save.currentLevelId >= 75 ? 7 : (save.currentLevelId >= 25 ? 10 : 12))));
                _leaguePillText.text = $"#{rank}";
                _leaguePillText.color = dark ? GameConstants.Hex("#FDE68A") : GameConstants.Hex("#78350F");

                _homeBrandTitle.color = pal.textPrimary;
                _homeSubTitle.color = dark ? GameConstants.Hex("#94A3B8") : GameConstants.Hex("#475569");
                _homeSubLineL.color = dark ? GameConstants.Hex("#475569") : GameConstants.Hex("#94A3B8");
                _homeSubLineR.color = dark ? GameConstants.Hex("#475569") : GameConstants.Hex("#94A3B8");

                Color lvlColor = dark ? GameConstants.Hex("#818CF8") : GameConstants.Hex("#4F46E5");
                _homeLevelPrefix.color = lvlColor;
                _homeLevelPrefix.text = LocalizationManager.T("level");
                _homeLevelNumCur.color = new Color(lvlColor.r, lvlColor.g, lvlColor.b, _homeLevelNumCur.alpha);
                _homeLevelNumNext.color = new Color(lvlColor.r, lvlColor.g, lvlColor.b, _homeLevelNumNext.alpha);

                // Level increment slide animation trigger when returning from victory!
                if (_game.SlideFromLevelId > 0 && _game.SlideFromLevelId != _game.CurrentLevelId)
                {
                    _displayedHomeLevel = _game.SlideFromLevelId;
                    _slideTargetLevel = _game.CurrentLevelId;
                    _slideTimer = 0f;
                    _slidingNow = false;
                    _homeLevelNumCur.text = _displayedHomeLevel.ToString();
                    _homeLevelNumNext.text = _slideTargetLevel.ToString();
                    _homeLevelNumCur.rectTransform.anchoredPosition = Vector2.zero;
                    _homeLevelNumNext.alpha = 0f;
                    _game.ClearSlideFromLevelId();
                }
                else if (_slideTargetLevel < 0)
                {
                    _displayedHomeLevel = _game.CurrentLevelId;
                    _homeLevelNumCur.text = _displayedHomeLevel.ToString();
                    _homeLevelNumCur.alpha = 1f;
                    _homeLevelNumCur.rectTransform.anchoredPosition = Vector2.zero;
                    _homeLevelNumNext.alpha = 0f;
                }

                _homeHardBadge.SetActive(GameConstants.IsHardBossLevel(_displayedHomeLevel));

                string contLabel = LocalizationManager.T("continue");
                _homeContinueLabel.text = string.IsNullOrEmpty(contLabel) ? "Continue" : char.ToUpper(contLabel[0]) + contLabel.Substring(1);

                if (_game.CurrentTab == MainTab.Collection) _collectionViewComp?.Refresh();
                if (_game.CurrentTab == MainTab.Settings) _settingsView?.Refresh();
            }

            if (showHud && _game.ActiveLevel != null)
            {
                if (_lastRenderedScreen != AppScreenState.Gameplay)
                {
                    _hudTransitionElapsed = 0f;
                    for (int h = 0; h < 3; h++) _heartDisplayAlive[h] = h < _game.LivesRemaining ? 1f : 0f;
                }
                _lastRenderedScreen = AppScreenState.Gameplay;

                int total = Mathf.Max(1, _game.ActiveLevel.arrows.Length);
                int cleared = total - _game.RemainingArrows;
                _hudProgressTrack.color = dark ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#CBD5E1", 0.50f);
                _hudProgressFill.rectTransform.localScale = new Vector3((float)cleared / total, 1f, 1f);

                _hudLevelTitle.text = $"{LocalizationManager.T("level")} {_game.ActiveLevel.id}";
                _hudLevelTitle.color = pal.textPrimary;
                _hudHardPill.SetActive(GameConstants.IsHardBossLevel(_game.ActiveLevel.id));

                for (int i = 0; i < 3; i++)
                {
                    bool alive = i < _game.LivesRemaining;
                    float a = _heartDisplayAlive[i];
                    _hudHearts[i].color = Color.Lerp(new Color(0.55f, 0.58f, 0.65f, 0.25f), Color.white, a);
                    _hudHearts[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.0f, a);
                }

                if (_game.HintsCount > 0)
                {
                    _hudHintBadgeBg.color = GameConstants.Hex("#F59E0B");
                    _hudHintBadgeBg.rectTransform.sizeDelta = new Vector2(18f, 18f);
                    _hudHintTvIcon.gameObject.SetActive(false);
                    _hudHintBadgeText.text = _game.HintsCount.ToString();
                    _hudHintBadgeText.rectTransform.offsetMin = Vector2.zero;
                }
                else
                {
                    _hudHintBadgeBg.color = GameConstants.Hex("#6366F1");
                    _hudHintBadgeBg.rectTransform.sizeDelta = new Vector2(28f, 18f);
                    _hudHintTvIcon.gameObject.SetActive(true);
                    _hudHintBadgeText.text = "+1";
                    _hudHintBadgeText.rectTransform.offsetMin = new Vector2(10f, 0f);
                }

                _hudSoundIcon.sprite = UiSpriteLibrary.Icon(save.settings.soundEnabled ? "volume_2" : "volume_x");

                var btnArr = new[] { _hudBackBtn, _hudRestartBtn, _hudHintBtn, _hudSoundBtn, _hudSettingsBtn };
                foreach (var b in btnArr)
                {
                    b.GetComponent<Image>().color = pal.cardBg;
                    var brd = b.transform.Find("Border")?.GetComponent<Image>();
                    if (brd != null) brd.color = b == _hudHintBtn ? GameConstants.Hex("#FCD34D") : pal.borderColor;
                    if (b != _hudHintBtn)
                        b.transform.Find("Icon").GetComponent<Image>().color = pal.textPrimary;
                }
                _hudHintBtn.transform.Find("Icon").GetComponent<Image>().color = pal.amberGold;

                _hudBottomArrowsText.text = $"{_game.RemainingArrows} {LocalizationManager.T("arrowsLeft")}";
                _hudBottomArrowsText.color = pal.textSecondary;

                bool canUndo = _game.CanUndoActiveMove;
                _hudUndoBtn.interactable = canUndo;
                _hudLockPillBg.color = pal.cardBg;
                _hudUndoLabel.color = canUndo ? pal.textPrimary : pal.textMuted;
                _hudLockPillBg.transform.Find("UIc").GetComponent<Image>().color = canUndo ? pal.textPrimary : pal.textMuted;
                _hudLockPillBg.transform.Find("Border").GetComponent<Image>().color = pal.borderColor;

                _hudZoomResetBtn.GetComponent<Image>().color = pal.cardBg;
                _hudZoomResetBtn.GetComponentInChildren<TMP_Text>().color = pal.textPrimary;
                _hudZoomResetBtn.transform.Find("Border").GetComponent<Image>().color = pal.borderColor;
            }
        }

        private void ApplyCelebrationFrame()
        {
            float p = Mathf.Clamp01(_celebElapsed / 1.80f);
            float pRing = Mathf.Clamp01(_celebElapsed / 0.85f);
            float easeOut = 1f - Mathf.Pow(1f - pRing, 3f);

            _celebRingBlue.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 2.4f, easeOut);
            var rb = _celebRingBlue.color; rb.a = (1f - pRing) * 0.85f; _celebRingBlue.color = rb;

            float pDark = Mathf.Clamp01((_celebElapsed - 0.08f) / 0.82f);
            _celebRingDark.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.3f, 2.1f, 1f - Mathf.Pow(1f - pDark, 3f));
            var rd = _celebRingDark.color; rd.a = (1f - pDark) * 0.72f; _celebRingDark.color = rd;

            float gp = Mathf.Clamp01(_celebElapsed / 0.65f);
            _celebGlow.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.75f, gp);
            var gc = _celebGlow.color; gc.a = (1f - p) * 0.42f; _celebGlow.color = gc;

            // Zoomed praise word pop
            float wp = Mathf.Clamp01(_celebElapsed / 0.34f);
            float spring = wp >= 1f ? 1f : 1f + Mathf.Exp(-6f * wp) * Mathf.Sin(wp * Mathf.PI * 2.1f) * 0.25f - (1f - wp) * (1f - wp);
            _celebPraiseTxt.rectTransform.localScale = Vector3.one * Mathf.Max(0.2f, spring);
            _celebPraiseTxt.alpha = _celebElapsed > 1.35f ? Mathf.Clamp01(1f - (_celebElapsed - 1.35f) / 0.42f) : 1f;

            // 5 floating Twemoji sparkles/stars radiating outward
            Vector2[] dirs =
            {
                new Vector2(-112f, 84f), new Vector2(118f, 92f), new Vector2(-132f, -48f),
                new Vector2(126f, -64f), new Vector2(0f, 128f)
            };
            for (int i = 0; i < 5; i++)
            {
                float st = Mathf.Clamp01((_celebElapsed - i * 0.04f) / 1.15f);
                float se = 1f - Mathf.Pow(1f - st, 2.5f);
                _celebSparkles[i].anchoredPosition = dirs[i] * se + new Vector2(0f, Mathf.Sin(st * Mathf.PI) * 14f);
                _celebSparkles[i].localScale = Vector3.one * Mathf.Lerp(0.3f, 1.1f, Mathf.Sin(st * Mathf.PI));
                _celebSparkles[i].localRotation = Quaternion.Euler(0f, 0f, st * (i % 2 == 0 ? 35f : -35f));
                var sc = _celebSparkleImgs[i].color; sc.a = st > 0.72f ? Mathf.Clamp01(1f - (st - 0.72f) / 0.28f) : 1f; _celebSparkleImgs[i].color = sc;
            }

            _celebCg.alpha = _celebElapsed > 1.48f ? Mathf.Clamp01(1f - (_celebElapsed - 1.48f) / 0.32f) : 1f;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Time.unscaledTime;

            // Home idle micro-animations (Flame pulse, Trophy wiggle, Rose dot pulse, Continue breathing!)
            if (_homeView != null && _homeView.activeInHierarchy)
            {
                if (_homeFlameRt != null)
                {
                    float fs = 1f + 0.14f * (0.5f + 0.5f * Mathf.Sin(t * 3.5f));
                    _homeFlameRt.localScale = Vector3.one * fs;
                    _homeFlameRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3.5f) * 5f);
                }
                if (_homeTrophyRt != null)
                    _homeTrophyRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2.5f) * 4.5f);
                if (_leagueRoseDot != null)
                {
                    var dc = _leagueRoseDot.color;
                    dc.a = 0.55f + 0.45f * Mathf.Sin(t * 4.2f);
                    _leagueRoseDot.color = dc;
                }
                if (_homeContinueRt != null)
                {
                    float bs = 1f + 0.025f * (0.5f + 0.5f * Mathf.Sin(t * 2.85f));
                    _homeContinueRt.localScale = Vector3.one * bs;
                    if (_homeContinueShadow != null)
                    {
                        var sc = _homeContinueShadow.color;
                        sc.a = 0.65f + 0.25f * (0.5f + 0.5f * Mathf.Sin(t * 2.85f));
                        _homeContinueShadow.color = sc;
                    }
                }

                // Vertical slide level number transition (350ms hold -> 480ms slide!)
                if (_slideTargetLevel > 0)
                {
                    _slideTimer += dt;
                    if (!_slidingNow && _slideTimer >= 0.35f)
                    {
                        _slidingNow = true;
                        _slideTimer = 0f;
                    }
                    else if (_slidingNow)
                    {
                        float p = Mathf.Clamp01(_slideTimer / 0.48f);
                        float ease = 1f - Mathf.Pow(1f - p, 4f);
                        _homeLevelNumCur.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 34f, ease));
                        _homeLevelNumCur.alpha = 1f - ease;
                        _homeLevelNumNext.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-34f, 0f, ease));
                        _homeLevelNumNext.alpha = ease;
                        if (p >= 1f)
                        {
                            _displayedHomeLevel = _slideTargetLevel;
                            _slideTargetLevel = -1;
                            _slidingNow = false;
                            _homeLevelNumCur.text = _displayedHomeLevel.ToString();
                            _homeLevelNumCur.rectTransform.anchoredPosition = Vector2.zero;
                            _homeLevelNumCur.alpha = 1f;
                            _homeLevelNumNext.alpha = 0f;
                            _homeHardBadge.SetActive(GameConstants.IsHardBossLevel(_displayedHomeLevel));
                        }
                    }
                }
            }

            // Smooth 0.28s ease-out tab transition (y: +8 -> 0 + fade) matching original TSX screens
            if (_game != null && _game.CurrentScreen == AppScreenState.MainTabs && _tabTransitionElapsed < 0.28f)
            {
                _tabTransitionElapsed += dt;
                float p = Mathf.Clamp01(_tabTransitionElapsed / 0.28f);
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                CanvasGroup cg = _game.CurrentTab == MainTab.Home ? _homeCg : (_game.CurrentTab == MainTab.Collection ? _collectionCg : _settingsCg);
                RectTransform rt = cg != null ? (RectTransform)cg.transform : null;
                if (cg != null) cg.alpha = ease;
                if (rt != null) rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-8f, 0f, ease));
            }
            if (_game != null && _game.CurrentScreen == AppScreenState.Gameplay && _gameplayHudCg != null)
            {
                if (_hudTransitionElapsed < 0.22f)
                {
                    _hudTransitionElapsed += dt;
                    _gameplayHudCg.alpha = Mathf.Clamp01(_hudTransitionElapsed / 0.22f);
                }
                for (int i = 0; i < 3; i++)
                {
                    float goal = i < _game.LivesRemaining ? 1f : 0f;
                    if (Mathf.Abs(_heartDisplayAlive[i] - goal) > 0.005f)
                    {
                        _heartDisplayAlive[i] = Mathf.MoveTowards(_heartDisplayAlive[i], goal, dt / 0.30f);
                        float a = _heartDisplayAlive[i];
                        _hudHearts[i].color = Color.Lerp(new Color(0.55f, 0.58f, 0.65f, 0.25f), Color.white, a);
                        _hudHearts[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.0f, a);
                    }
                }
            }

            // Smooth spring-gliding Bottom Nav active pill + active icon scale(1.12) & lift!
            if (_navSlidingPill != null && _bottomNavBar != null && _bottomNavBar.activeInHierarchy)
            {
                float barW = ((RectTransform)_bottomNavBar.transform).rect.width;
                if (barW > 10f)
                {
                    float targetX = ((int)_game.CurrentTab - 1) * (barW / 3f);
                    if (!_navPillSnapped)
                    {
                        _navPillX = targetX;
                        _navPillSnapped = true;
                    }
                    else
                    {
                        _navPillX = Mathf.Lerp(_navPillX, targetX, 1f - Mathf.Exp(-18f * dt));
                    }
                    _navSlidingPill.anchoredPosition = new Vector2(_navPillX, 0f);
                }
                for (int i = 0; i < 3; i++)
                {
                    bool act = ((int)_game.CurrentTab == i);
                    float targetS = act ? 1.12f : 1.0f;
                    float targetY = act ? 1.5f : 0f;
                    var icRt = _navIcons[i].rectTransform;
                    icRt.localScale = Vector3.Lerp(icRt.localScale, Vector3.one * targetS, 1f - Mathf.Exp(-18f * dt));
                    icRt.anchoredPosition = Vector2.Lerp(icRt.anchoredPosition, new Vector2(0f, targetY), 1f - Mathf.Exp(-18f * dt));
                }
            }

            // Smiley Milestone Popup animation
            if (_milestoneActive)
            {
                _milestoneElapsed += dt;
                float p = Mathf.Clamp01(_milestoneElapsed / 0.25f);
                float pop = p >= 1f ? 1f : 1f + Mathf.Exp(-7f * p) * Mathf.Sin(p * Mathf.PI * 2.2f) * 0.25f;
                _milestoneGo.transform.localScale = Vector3.one * Mathf.Max(0.2f, pop);
                _milestoneCg.alpha = _milestoneElapsed > 1.1f ? Mathf.Clamp01(1f - (_milestoneElapsed - 1.1f) / 0.35f) : 1f;
                if (_milestoneElapsed >= 1.45f) { _milestoneActive = false; _milestoneGo.SetActive(false); }
            }

            // In-board 1800ms Celebration Overlay animation
            if (_celebActive)
            {
                _celebElapsed += dt;
                ApplyCelebrationFrame();
            }

            // Native Android Back Button handling
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_modals.HasOpenModal) _modals.CloseTopModal();
                else if (_game.CurrentScreen == AppScreenState.Gameplay) _game.SelectTab(MainTab.Home);
                else if (_game.CurrentScreen == AppScreenState.MainTabs && _game.CurrentTab != MainTab.Home) _game.SelectTab(MainTab.Home);
                else MoveAndroidAppToBackground();
            }
        }

        private static void MoveAndroidAppToBackground()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity?.Call<bool>("moveTaskToBack", true);
            }
            catch { }
#endif
        }

        private static void SetCenterAnchored(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}

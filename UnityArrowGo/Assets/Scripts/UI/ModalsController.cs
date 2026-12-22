using System;
using ArrowGo.Core;
using ArrowGo.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowGo.UI
{
    /// <summary>
    /// Complete graphical modals using bundled Lucide icons, 3D clay badges, and Twemoji PNGs:
    /// DailyStreakModal, LeaguesModal, RateUsModal (5 live emojis + WriteUs handoff), WriteUsModal,
    /// GameOverModal (+1 Life rose-pink gradient CTA), HowToPlayModal, PrivacyModal (UMP),
    /// RewardedOptInModal (+1 Hint), and ToastBanner. NO generic VictoryModal popup!
    /// </summary>
    public sealed class ModalsController : MonoBehaviour
    {
        private GameController _game;
        private RectTransform _modalRoot;
        private Image _dimmer;

        private GameObject _activeModal;
        private GameObject _gameOverPanel;
        private GameObject _howToPlayPanel;
        private GameObject _streakPanel;
        private GameObject _leaguesPanel;
        private GameObject _rateUsPanel;
        private GameObject _writeUsPanel;
        private GameObject _privacyPanel;
        private GameObject _rewardedOptInPanel;

        // Toast
        private GameObject _toastGo;
        private CanvasGroup _toastCg;
        private TMP_Text _toastText;
        private float _toastHideAt;

        // Dynamic Game Over refs
        private Button _reviveBtn;
        private Image _reviveBtnImg;
        private TMP_Text _reviveBtnLabel;
        private TMP_Text _gameOverSubtitle;

        // Dynamic Daily Streak refs
        private TMP_Text _streakCountText;
        private TMP_Text _streakBestText;
        private TMP_Text _streakNextDayText;
        private readonly Image[] _dayTileBgs = new Image[7];
        private readonly Image[] _dayTileIcons = new Image[7];
        private readonly TMP_Text[] _dayTileNames = new TMP_Text[7];
        private RectTransform _streakFlameCircle;

        // Dynamic Leagues refs
        private RectTransform _leaguesShieldRt;
        private readonly TMP_Text[] _leagueScores = new TMP_Text[7];

        // Dynamic Rate Us refs
        private GameObject _ratePickView;
        private GameObject _rateDoneView;
        private Image _rateHeroCircle;
        private Image _rateHeroBorder;
        private Image _rateHeroEmoji;
        private TMP_Text _rateHeroSub;
        private Image _rateDoneEmoji;
        private TMP_Text _rateDoneDesc;
        private Button _rateWriteBtn;
        private Button _rateSubmitBtn;
        private Image _rateSubmitImg;
        private TMP_Text _rateSubmitTxt;
        private readonly Image[] _rateBtnBgs = new Image[5];
        private readonly Image[] _rateBtnBorders = new Image[5];
        private int _pendingRateValue;

        // Write Us refs
        private TMP_InputField _writeInput;
        private readonly Image[] _topicBgs = new Image[4];
        private readonly TMP_Text[] _topicLabels = new TMP_Text[4];
        private int _selectedTopic;

        private Action<bool> _rewardedOptInCallback;

        public bool HasOpenModal => _activeModal != null && _activeModal.activeSelf;

        private static readonly string[] RateEmojiNames = { "sad", "confused", "neutral", "happy", "star_struck" };
        private static readonly string[] RateLabels = { "Awful", "Poor", "Okay", "Happy", "Amazing!" };
        private static readonly string[] RateDescs = { "We're sorry — tell us what broke", "We can do better!", "Good, room to improve", "Glad you enjoy Arrow Go!", "Thanks for the love!" };
        private static readonly string[] RateRingHex = { "#FB7185", "#FB923C", "#FBBF24", "#38BDF8", "#5266FC" };
        private static readonly string[] RateBgLight = { "#FFE4E6", "#FFEDD5", "#FEF3C7", "#E0F2FE", "#E0E7FF" };

        public void Initialize(GameController game, Transform canvasRoot)
        {
            _game = game;

            _modalRoot = UiFactory.CreateRect("ModalsOverlay", canvasRoot);
            UiFactory.StretchFill(_modalRoot);
            _modalRoot.gameObject.AddComponent<SafeAreaFitter>();

            var dimGo = UiFactory.CreateRect("ModalDimmer", _modalRoot);
            UiFactory.StretchFill(dimGo);
            _dimmer = dimGo.gameObject.AddComponent<Image>();
            _dimmer.color = new Color(0.03f, 0.05f, 0.10f, 0.54f);
            var dimBtn = dimGo.gameObject.AddComponent<Button>();
            dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(CloseTopModal);
            dimGo.gameObject.SetActive(false);

            BuildGameOverPanel();
            BuildHowToPlayPanel();
            BuildStreakPanel();
            BuildLeaguesPanel();
            BuildRateUsPanel();
            BuildWriteUsPanel();
            BuildPrivacyPanel();
            BuildRewardedOptInPanel();
            BuildToast(canvasRoot);
        }

        private GameObject CreateCardModal(string name, float width, float height)
        {
            var rt = UiFactory.CreateRect(name, _modalRoot);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);

            // Soft drop shadow
            var sh = UiFactory.CreateRect("Shadow", rt);
            sh.anchorMin = Vector2.zero; sh.anchorMax = Vector2.one;
            sh.offsetMin = new Vector2(-18f, -24f); sh.offsetMax = new Vector2(18f, 12f);
            var shImg = sh.gameObject.AddComponent<Image>();
            shImg.sprite = UiSpriteLibrary.UiSprite("soft_shadow_card") ?? ProceduralUiSprites.Rounded24;
            shImg.type = Image.Type.Sliced;
            shImg.color = new Color(0f, 0f, 0f, 0.25f);
            shImg.raycastTarget = false;

            UiFactory.AddRoundedImage(rt.gameObject, ProceduralUiSprites.Rounded24, Color.white);
            UiFactory.AddBorderOverlay(rt, ProceduralUiSprites.ThinModalBorder, GameConstants.Hex("#E2E8F0"));
            rt.gameObject.SetActive(false);
            return rt.gameObject;
        }

        private Button AddCloseXButton(Transform parent)
        {
            var rt = UiFactory.CreateRect("CloseXBtn", parent);
            rt.anchorMin = new Vector2(1f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, -24f);
            rt.sizeDelta = new Vector2(30f, 30f);
            var bg = UiFactory.AddRoundedImage(rt.gameObject, ProceduralUiSprites.Circle, GameConstants.Hex("#F1F5F9"));
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(CloseTopModal);
            var xIc = UiFactory.AddSpriteIcon(rt, "X", UiSpriteLibrary.Icon("x"), 15f, GameConstants.Hex("#64748B"));
            xIc.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); xIc.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            return btn;
        }

        private void ApplyCardTheme(GameObject panel)
        {
            bool dark = _game.Save.Data.settings.darkMode;
            var pal = ThemeStyleHelper.GetPalette(dark);
            var bg = panel.GetComponent<Image>();
            if (bg != null) bg.color = pal.cardBg;
            var brd = panel.transform.Find("Border")?.GetComponent<Image>();
            if (brd != null) brd.color = pal.borderColor;
            var closeBg = panel.transform.Find("CloseXBtn")?.GetComponent<Image>();
            if (closeBg != null) closeBg.color = dark ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#F1F5F9");
            var closeX = panel.transform.Find("CloseXBtn/X")?.GetComponent<Image>();
            if (closeX != null) closeX.color = dark ? GameConstants.Hex("#CBD5E1") : GameConstants.Hex("#64748B");
        }

        public void CloseTopModal()
        {
            if (_activeModal != null)
            {
                _activeModal.SetActive(false);
                _activeModal = null;
            }
            if (_dimmer != null) _dimmer.gameObject.SetActive(false);
        }

        private void OpenModal(GameObject panel)
        {
            if (_activeModal != null && _activeModal != panel)
                _activeModal.SetActive(false);

            ApplyCardTheme(panel);
            _dimmer.transform.SetAsLastSibling();
            panel.transform.SetAsLastSibling();
            _dimmer.gameObject.SetActive(true);
            panel.SetActive(true);
            panel.transform.localScale = Vector3.one * 0.96f;
            _activeModal = panel;
        }

        // 1. GAME OVER MODAL (Rose-pink gradient +1 Life CTA!)
        private void BuildGameOverPanel()
        {
            _gameOverPanel = CreateCardModal("GameOverModal", 336f, 360f);
            var rt = _gameOverPanel.transform;
            AddCloseXButton(rt);

            var heartCircle = UiFactory.CreateRect("HeartCircle", rt);
            heartCircle.anchorMin = new Vector2(0.5f, 1f); heartCircle.anchorMax = new Vector2(0.5f, 1f);
            heartCircle.anchoredPosition = new Vector2(0f, -66f); heartCircle.sizeDelta = new Vector2(72f, 72f);
            UiFactory.AddRoundedImage(heartCircle.gameObject, ProceduralUiSprites.Circle, GameConstants.Hex("#FFE4E6"));
            var broken = UiFactory.AddEmojiImage(heartCircle, "BrokenHeart", "broken_heart", 42f);
            broken.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); broken.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            var title = UiFactory.AddTextWeighted(rt, "Title", "OUT OF HEARTS", 21f, GameConstants.Hex("#1E2746"), TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            SetBox(title.rectTransform, 0f, 52f, 286f, 34f);

            _gameOverSubtitle = UiFactory.AddTextWeighted(rt, "SubDesc", "Watch a short optional ad to earn +1 heart and keep playing.", 13.5f,
                GameConstants.Hex("#64748B"), TextAlignmentOptions.Center, FontWeightKind.OutfitMedium);
            _gameOverSubtitle.enableWordWrapping = true;
            SetBox(_gameOverSubtitle.rectTransform, 0f, 8f, 276f, 48f);

            // Rose-pink gradient CTA: Watch Ad +1 Life FREE
            var revRt = UiFactory.CreateRect("PrimaryReviveBtn", rt);
            SetBox(revRt, 0f, -58f, 280f, 54f);
            _reviveBtnImg = UiFactory.AddRoundedImage(revRt.gameObject, UiSpriteLibrary.UiSprite("btn_rose_gradient") ?? ProceduralUiSprites.Pill, Color.white);
            _reviveBtn = revRt.gameObject.AddComponent<Button>();
            _reviveBtn.targetGraphic = _reviveBtnImg;
            _reviveBtn.transition = Selectable.Transition.None;
            revRt.gameObject.AddComponent<ButtonPressSpring>();

            var tvIc = UiFactory.AddEmojiImage(revRt, "Tv", "tv", 20f);
            tvIc.rectTransform.anchorMin = new Vector2(0.14f, 0.5f); tvIc.rectTransform.anchorMax = new Vector2(0.14f, 0.5f);

            _reviveBtnLabel = UiFactory.AddTextWeighted(revRt, "Lbl", "Watch Ad  +1 Life", 15f, Color.white, TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            _reviveBtnLabel.rectTransform.anchorMin = new Vector2(0.20f, 0f); _reviveBtnLabel.rectTransform.anchorMax = new Vector2(0.80f, 1f);
            _reviveBtnLabel.rectTransform.offsetMin = Vector2.zero; _reviveBtnLabel.rectTransform.offsetMax = Vector2.zero;

            var freePill = UiFactory.CreateRect("FreePill", revRt);
            freePill.anchorMin = new Vector2(0.87f, 0.5f); freePill.anchorMax = new Vector2(0.87f, 0.5f);
            freePill.sizeDelta = new Vector2(46f, 20f);
            UiFactory.AddRoundedImage(freePill.gameObject, ProceduralUiSprites.Pill, new Color(1f, 1f, 1f, 0.25f));
            var fpTxt = UiFactory.AddTextWeighted(freePill, "Txt", "FREE", 9.5f, Color.white, TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            UiFactory.StretchFill(fpTxt.rectTransform);

            _reviveBtn.onClick.AddListener(() =>
            {
                _game.ReviveWithRewardedAd(success =>
                {
                    if (success) CloseTopModal();
                    else ShowGameOver();
                });
            });

            var restartBtn = UiFactory.AddPillButton(rt, "RestartBtn", "Restart Level", GameConstants.Hex("#EDF1FA"), GameConstants.Hex("#1E2746"), 14f, out _);
            SetBox(restartBtn.GetComponent<RectTransform>(), 0f, -120f, 280f, 44f);
            restartBtn.onClick.AddListener(() =>
            {
                CloseTopModal();
                _game.RestartCurrentUnfinishedLevel();
            });

            var homeBtn = UiFactory.AddPillButton(rt, "HomeBtn", "Back to Home", Color.clear, GameConstants.Hex("#64748B"), 13f, out _);
            SetBox(homeBtn.GetComponent<RectTransform>(), 0f, -158f, 180f, 30f);
            homeBtn.onClick.AddListener(() =>
            {
                CloseTopModal();
                _game.SelectTab(MainTab.Home);
            });
        }

        public void ShowGameOver()
        {
            bool dark = _game.Save.Data.settings.darkMode;
            var pal = ThemeStyleHelper.GetPalette(dark);
            _gameOverPanel.transform.Find("Title").GetComponent<TMP_Text>().color = pal.textPrimary;
            _gameOverSubtitle.color = pal.textSecondary;
            var rst = _gameOverPanel.transform.Find("RestartBtn");
            if (rst != null)
            {
                rst.GetComponent<Image>().color = dark ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#EDF1FA");
                rst.GetComponentInChildren<TMP_Text>().color = pal.textPrimary;
            }

            bool adReady = _game.Ads.CanShowRewarded;
            _reviveBtn.interactable = adReady;
            _reviveBtnImg.sprite = adReady ? (UiSpriteLibrary.UiSprite("btn_rose_gradient") ?? ProceduralUiSprites.Pill) : ProceduralUiSprites.Pill;
            _reviveBtnImg.color = adReady ? Color.white : GameConstants.Hex("#94A3B8");
            _reviveBtnLabel.text = adReady ? "Watch Ad  +1 Life" : "Ad Unavailable";
            var freePill = _reviveBtn.transform.Find("FreePill");
            if (freePill != null) freePill.gameObject.SetActive(adReady);
            string unavail = LocalizationManager.T("adUnavailableDesc");
            if (string.IsNullOrEmpty(unavail) || unavail == "adUnavailableDesc")
                unavail = "Optional rewarded ad is unavailable right now. You can restart this level or return home.";
            _gameOverSubtitle.text = adReady
                ? "Watch a short optional ad to earn +1 heart and continue this level."
                : unavail;
            OpenModal(_gameOverPanel);
        }

        // 2. DAILY STREAK MODAL (orange flame circle, 7-day calendar track, zap habit card!)
        private void BuildStreakPanel()
        {
            _streakPanel = CreateCardModal("DailyStreakModal", 336f, 448f);
            var rt = _streakPanel.transform;
            AddCloseXButton(rt);

            _streakFlameCircle = UiFactory.CreateRect("FlameCircle", rt);
            _streakFlameCircle.anchorMin = new Vector2(0.5f, 1f); _streakFlameCircle.anchorMax = new Vector2(0.5f, 1f);
            _streakFlameCircle.anchoredPosition = new Vector2(0f, -68f); _streakFlameCircle.sizeDelta = new Vector2(82f, 82f);
            var fcBg = _streakFlameCircle.gameObject.AddComponent<Image>();
            fcBg.sprite = UiSpriteLibrary.UiSprite("flame_circle_bg") ?? ProceduralUiSprites.Circle;
            var flIc = UiFactory.AddSpriteIcon(_streakFlameCircle, "Flame", UiSpriteLibrary.Icon("flame_filled"), 40f, Color.white);
            flIc.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); flIc.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            _streakCountText = UiFactory.AddTextWeighted(rt, "Title", "1 Day Streak!", 26f, GameConstants.Hex("#0F172A"), TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            SetBox(_streakCountText.rectTransform, 0f, 88f, 290f, 36f);

            var sub = UiFactory.AddTextWeighted(rt, "SubDesc", "Solve at least 1 puzzle every day to keep your streak glowing.", 12.5f,
                GameConstants.Hex("#64748B"), TextAlignmentOptions.Center, FontWeightKind.OutfitMedium);
            sub.enableWordWrapping = true;
            SetBox(sub.rectTransform, 0f, 50f, 272f, 36f);

            // 7-day calendar box
            var calBox = UiFactory.CreateRect("CalendarBox", rt);
            SetBox(calBox, 0f, -18f, 292f, 92f);
            UiFactory.AddRoundedImage(calBox.gameObject, ProceduralUiSprites.Rounded16, GameConstants.Hex("#F8FAFC"));
            UiFactory.AddBorderOverlay(calBox, UiSpriteLibrary.UiSprite("rounded_border_24") ?? ProceduralUiSprites.Rounded16, GameConstants.Hex("#E2E8F0"));

            var calIc = UiFactory.AddSpriteIcon(calBox, "CalIc", UiSpriteLibrary.Icon("calendar"), 13f, GameConstants.Hex("#64748B"));
            calIc.rectTransform.anchorMin = new Vector2(0f, 1f); calIc.rectTransform.anchorMax = new Vector2(0f, 1f);
            calIc.rectTransform.anchoredPosition = new Vector2(18f, -16f);

            var calTitle = UiFactory.AddTextWeighted(calBox, "CalLbl", "LAST 7 DAYS", 10f, GameConstants.Hex("#94A3B8"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            calTitle.rectTransform.anchorMin = new Vector2(0f, 1f); calTitle.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            calTitle.rectTransform.pivot = new Vector2(0f, 1f); calTitle.rectTransform.anchoredPosition = new Vector2(30f, -9f);
            calTitle.rectTransform.sizeDelta = new Vector2(0f, 18f);

            _streakBestText = UiFactory.AddTextWeighted(calBox, "BestLbl", "Best: 1 Days", 10.5f, GameConstants.Hex("#64748B"), TextAlignmentOptions.Right, FontWeightKind.OutfitBold);
            _streakBestText.rectTransform.anchorMin = new Vector2(0.45f, 1f); _streakBestText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _streakBestText.rectTransform.pivot = new Vector2(1f, 1f); _streakBestText.rectTransform.anchoredPosition = new Vector2(-12f, -9f);
            _streakBestText.rectTransform.sizeDelta = new Vector2(0f, 18f);

            string[] days = { "S", "M", "T", "W", "T", "F", "S" };
            for (int i = 0; i < 7; i++)
            {
                var tile = UiFactory.CreateRect($"Day_{i}", calBox);
                float fx = 1f / 7f;
                tile.anchorMin = new Vector2(i * fx, 0f); tile.anchorMax = new Vector2((i + 1) * fx, 1f);
                tile.offsetMin = new Vector2(4f, 10f); tile.offsetMax = new Vector2(-4f, -29f);
                _dayTileBgs[i] = UiFactory.AddRoundedImage(tile.gameObject, ProceduralUiSprites.Rounded16, Color.white);
                _dayTileNames[i] = UiFactory.AddTextWeighted(tile, "D", days[i], 10f, GameConstants.Hex("#64748B"), TextAlignmentOptions.Center, FontWeightKind.OutfitBold);
                _dayTileNames[i].rectTransform.anchorMin = new Vector2(0f, 0.56f); _dayTileNames[i].rectTransform.anchorMax = new Vector2(1f, 0.96f);
                _dayTileNames[i].rectTransform.offsetMin = Vector2.zero; _dayTileNames[i].rectTransform.offsetMax = Vector2.zero;
                _dayTileIcons[i] = UiFactory.AddSpriteIcon(tile, "I", UiSpriteLibrary.Icon("check"), 14f, Color.white);
                _dayTileIcons[i].rectTransform.anchorMin = new Vector2(0.5f, 0.30f); _dayTileIcons[i].rectTransform.anchorMax = new Vector2(0.5f, 0.30f);
            }

            // Amber Habit Card with Zap Icon
            var hab = UiFactory.CreateRect("HabitCard", rt);
            SetBox(hab, 0f, -104f, 292f, 56f);
            UiFactory.AddRoundedImage(hab.gameObject, ProceduralUiSprites.Rounded16, GameConstants.Hex("#FFFBEB"));
            UiFactory.AddBorderOverlay(hab, UiSpriteLibrary.UiSprite("rounded_border_24") ?? ProceduralUiSprites.Rounded16, GameConstants.Hex("#FDE68A"));

            var zBox = UiFactory.CreateRect("ZapBox", hab);
            zBox.anchorMin = new Vector2(0f, 0.5f); zBox.anchorMax = new Vector2(0f, 0.5f);
            zBox.anchoredPosition = new Vector2(28f, 0f); zBox.sizeDelta = new Vector2(34f, 34f);
            UiFactory.AddRoundedImage(zBox.gameObject, ProceduralUiSprites.Rounded16, GameConstants.Hex("#FEF3C7"));
            var zapIc = UiFactory.AddSpriteIcon(zBox, "Zap", UiSpriteLibrary.Icon("zap_filled"), 18f, GameConstants.Hex("#D97706"));
            zapIc.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); zapIc.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            var hTitle = UiFactory.AddTextWeighted(hab, "HT", "Daily Habit Active", 12.5f, GameConstants.Hex("#78350F"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            hTitle.rectTransform.anchorMin = new Vector2(0f, 0.50f); hTitle.rectTransform.anchorMax = new Vector2(0.95f, 0.88f);
            hTitle.rectTransform.offsetMin = new Vector2(54f, 0f); hTitle.rectTransform.offsetMax = Vector2.zero;

            _streakNextDayText = UiFactory.AddTextWeighted(hab, "HS", "Play tomorrow to reach 2 days!", 11f, GameConstants.Hex("#92400E"), TextAlignmentOptions.Left, FontWeightKind.OutfitMedium);
            _streakNextDayText.rectTransform.anchorMin = new Vector2(0f, 0.14f); _streakNextDayText.rectTransform.anchorMax = new Vector2(0.95f, 0.50f);
            _streakNextDayText.rectTransform.offsetMin = new Vector2(54f, 0f); _streakNextDayText.rectTransform.offsetMax = Vector2.zero;

            var okBtn = UiFactory.AddPillButton(rt, "PrimaryKeepGoing", "Keep It Going!", GameConstants.Hex("#0F172A"), Color.white, 14f, out _);
            SetBox(okBtn.GetComponent<RectTransform>(), 0f, -172f, 292f, 48f);
            okBtn.onClick.AddListener(CloseTopModal);
        }

        public void ShowDailyStreak()
        {
            var s = _game.Save.Data.streak;
            bool dark = _game.Save.Data.settings.darkMode;
            var pal = ThemeStyleHelper.GetPalette(dark);
            _streakCountText.text = $"{s.currentStreak} <color=#EA580C>Day Streak!</color>";
            _streakCountText.color = pal.textPrimary;
            _streakBestText.text = $"Best: {Mathf.Max(s.longestStreak, s.currentStreak)} Days";
            _streakNextDayText.text = $"Play tomorrow to reach {s.currentStreak + 1} days!";

            int todayDow = (int)DateTime.Now.DayOfWeek;
            for (int i = 0; i < 7; i++)
            {
                bool done = (s.weekActiveMask & (1 << i)) != 0;
                bool isToday = i == todayDow;
                if (done)
                {
                    _dayTileBgs[i].color = GameConstants.Hex("#F97316");
                    _dayTileNames[i].color = Color.white;
                    _dayTileIcons[i].sprite = UiSpriteLibrary.Icon("check");
                    _dayTileIcons[i].color = Color.white;
                }
                else if (isToday)
                {
                    _dayTileBgs[i].color = dark ? GameConstants.Hex("#1E293B") : Color.white;
                    _dayTileNames[i].color = GameConstants.Hex("#EA580C");
                    _dayTileIcons[i].sprite = UiSpriteLibrary.Icon("flame_filled");
                    _dayTileIcons[i].color = GameConstants.Hex("#F97316");
                }
                else
                {
                    _dayTileBgs[i].color = dark ? GameConstants.Hex("#1E293B") : Color.white;
                    _dayTileNames[i].color = GameConstants.Hex("#94A3B8");
                    _dayTileIcons[i].sprite = ProceduralUiSprites.Circle;
                    _dayTileIcons[i].color = GameConstants.Hex("#CBD5E1");
                    _dayTileIcons[i].rectTransform.sizeDelta = new Vector2(6f, 6f);
                    continue;
                }
                _dayTileIcons[i].rectTransform.sizeDelta = new Vector2(14f, 14f);
            }

            _streakPanel.transform.Find("CalendarBox").GetComponent<Image>().color = dark ? GameConstants.Hex("#0F1523") : GameConstants.Hex("#F8FAFC");
            _streakPanel.transform.Find("PrimaryKeepGoing").GetComponent<Image>().color = dark ? GameConstants.Hex("#5266FC") : GameConstants.Hex("#0F172A");
            OpenModal(_streakPanel);
        }

        // 3. LEAGUES MODAL (3D Bronze Shield, Promotion Zone, 7-row Emoji Leaderboard!)
        private void BuildLeaguesPanel()
        {
            _leaguesPanel = CreateCardModal("LeaguesModal", 344f, 578f);
            var rt = _leaguesPanel.transform;
            AddCloseXButton(rt);

            var sh = UiFactory.AddSpriteIcon(rt, "BronzeShield", UiSpriteLibrary.Clay("bronze_shield"), 64f, Color.white);
            _leaguesShieldRt = sh.rectTransform;
            _leaguesShieldRt.anchorMin = new Vector2(0.5f, 1f); _leaguesShieldRt.anchorMax = new Vector2(0.5f, 1f);
            _leaguesShieldRt.anchoredPosition = new Vector2(0f, -46f);

            var divPill = UiFactory.CreateRect("DivPill", rt);
            divPill.anchorMin = new Vector2(0.5f, 1f); divPill.anchorMax = new Vector2(0.5f, 1f);
            divPill.anchoredPosition = new Vector2(0f, -92f); divPill.sizeDelta = new Vector2(180f, 20f);
            UiFactory.AddRoundedImage(divPill.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#FEF3C7"));
            var dpTxt = UiFactory.AddTextWeighted(divPill, "Txt", "DIVISION 1 • WEEKLY SEASON", 9.2f, GameConstants.Hex("#B85E3D"), TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            UiFactory.StretchFill(dpTxt.rectTransform);

            var title = UiFactory.AddTextWeighted(rt, "Title", "Bronze League", 22f, GameConstants.Hex("#1E2746"), TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f); title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -118f); title.rectTransform.sizeDelta = new Vector2(260f, 30f);

            var promo = UiFactory.CreateRect("PromoBar", rt);
            promo.anchorMin = new Vector2(0.5f, 1f); promo.anchorMax = new Vector2(0.5f, 1f);
            promo.anchoredPosition = new Vector2(0f, -154f); promo.sizeDelta = new Vector2(308f, 30f);
            UiFactory.AddRoundedImage(promo.gameObject, ProceduralUiSprites.Rounded16, GameConstants.Hex("#ECFDF5"));
            UiFactory.AddBorderOverlay(promo, UiSpriteLibrary.UiSprite("rounded_border_24") ?? ProceduralUiSprites.Rounded16, GameConstants.Hex("#A7F3D0"));
            var upIc = UiFactory.AddSpriteIcon(promo, "Up", UiSpriteLibrary.Icon("chevron_up"), 14f, GameConstants.Hex("#059669"));
            upIc.rectTransform.anchorMin = new Vector2(0f, 0.5f); upIc.rectTransform.anchorMax = new Vector2(0f, 0.5f); upIc.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            var pTxt = UiFactory.AddTextWeighted(promo, "Txt", "Promotion Zone (Top 3)", 11f, GameConstants.Hex("#065F46"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            pTxt.rectTransform.anchorMin = new Vector2(0f, 0f); pTxt.rectTransform.anchorMax = new Vector2(0.66f, 1f); pTxt.rectTransform.offsetMin = new Vector2(26f, 0f); pTxt.rectTransform.offsetMax = Vector2.zero;
            var rPill = UiFactory.AddTextWeighted(promo, "Badge", "Rank #3", 10f, GameConstants.Hex("#047857"), TextAlignmentOptions.Right, FontWeightKind.OutfitBold);
            rPill.rectTransform.anchorMin = new Vector2(0.65f, 0f); rPill.rectTransform.anchorMax = new Vector2(1f, 1f); rPill.rectTransform.offsetMin = Vector2.zero; rPill.rectTransform.offsetMax = new Vector2(-12f, 0f);

            string[] names = { "ApexArrow", "ZenMaster", "You (Player)", "PathFinder", "ShadowMove", "EchoPuzzler", "LuckyStrike" };
            string[] avatars = { "crown", "zap", "bow_arrow", "compass", "ninja", "fox", "clover" };

            for (int i = 0; i < 7; i++)
            {
                bool isUser = i == 2;
                var row = UiFactory.CreateRect($"Row_{i}", rt);
                row.anchorMin = new Vector2(0.5f, 1f); row.anchorMax = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -198f - i * 44f);
                row.sizeDelta = new Vector2(308f, 38f);
                UiFactory.AddRoundedImage(row.gameObject, isUser ? (UiSpriteLibrary.UiSprite("btn_blue_gradient") ?? ProceduralUiSprites.Rounded16) : ProceduralUiSprites.Rounded16, Color.white);
                if (!isUser) UiFactory.AddBorderOverlay(row, UiSpriteLibrary.UiSprite("rounded_border_24") ?? ProceduralUiSprites.Rounded16, GameConstants.Hex("#E4EBF7"));

                // Rank badge
                var rb = UiFactory.CreateRect("Rank", row);
                rb.anchorMin = new Vector2(0f, 0.5f); rb.anchorMax = new Vector2(0f, 0.5f);
                rb.anchoredPosition = new Vector2(20f, 0f); rb.sizeDelta = new Vector2(22f, 22f);
                Color badgeCol = i == 0 ? GameConstants.Hex("#FEF3C7") : (i == 1 ? GameConstants.Hex("#E2E8F0") : (isUser ? new Color(1f, 1f, 1f, 0.25f) : GameConstants.Hex("#F1F5F9")));
                UiFactory.AddRoundedImage(rb.gameObject, ProceduralUiSprites.Circle, badgeCol);
                var rNum = UiFactory.AddTextWeighted(rb, "N", (i + 1).ToString(), 10.5f, isUser ? Color.white : GameConstants.Hex("#475569"), TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
                UiFactory.StretchFill(rNum.rectTransform);

                var av = UiFactory.AddEmojiImage(row, "Av", avatars[i], 20f);
                av.rectTransform.anchorMin = new Vector2(0f, 0.5f); av.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                av.rectTransform.anchoredPosition = new Vector2(48f, 0f);

                var nm = UiFactory.AddTextWeighted(row, "Name", names[i], 12.2f, isUser ? Color.white : GameConstants.Hex("#1E2746"), TextAlignmentOptions.Left, FontWeightKind.OutfitExtraBold);
                nm.rectTransform.anchorMin = new Vector2(0f, 0f); nm.rectTransform.anchorMax = new Vector2(0.66f, 1f);
                nm.rectTransform.offsetMin = new Vector2(66f, 0f); nm.rectTransform.offsetMax = Vector2.zero;

                var star = UiFactory.AddSpriteIcon(row, "Star", UiSpriteLibrary.Icon("star_filled"), 13f, isUser ? GameConstants.Hex("#FEF08A") : GameConstants.Hex("#F59E0B"));
                star.rectTransform.anchorMin = new Vector2(1f, 0.5f); star.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                star.rectTransform.anchoredPosition = new Vector2(-66f, 0f);

                _leagueScores[i] = UiFactory.AddTextWeighted(row, "Score", "0 pts", 11.5f, isUser ? Color.white : GameConstants.Hex("#334155"), TextAlignmentOptions.Right, FontWeightKind.OutfitBold);
                _leagueScores[i].rectTransform.anchorMin = new Vector2(0.65f, 0f); _leagueScores[i].rectTransform.anchorMax = new Vector2(1f, 1f);
                _leagueScores[i].rectTransform.offsetMin = Vector2.zero; _leagueScores[i].rectTransform.offsetMax = new Vector2(-12f, 0f);
            }

            var playBtn = UiFactory.AddPillButton(rt, "PlayClimbBtn", "Play & Climb Leaderboard", Color.white, Color.white, 13.8f, out _, UiSpriteLibrary.UiSprite("btn_blue_gradient"), FontWeightKind.OutfitExtraBold);
            SetBox(playBtn.GetComponent<RectTransform>(), 0f, -248f, 308f, 48f);
            playBtn.onClick.AddListener(() => { CloseTopModal(); _game.StartOrResumeCurrentLevel(); });
        }

        public void ShowLeagues()
        {
            var save = _game.Save.Data;
            int userScore = save.totalLevelsCompleted * 25 + save.totalStarsEarned * 10 + 120;
            int[] scores =
            {
                Mathf.Max(userScore + 280, 780),
                Mathf.Max(userScore + 95, 620),
                userScore,
                Mathf.Max(userScore - 60, 410),
                Mathf.Max(userScore - 140, 330),
                Mathf.Max(userScore - 210, 260),
                Mathf.Max(userScore - 300, 190)
            };
            for (int i = 0; i < 7; i++) _leagueScores[i].text = $"{scores[i]} pts";

            bool dark = save.settings.darkMode;
            _leaguesPanel.transform.Find("Title").GetComponent<TMP_Text>().color = dark ? Color.white : GameConstants.Hex("#1E2746");
            OpenModal(_leaguesPanel);
        }

        // 4. RATE US MODAL (5 Live Twemojis Sad -> Happy + WriteUs handoff for <=3!)
        private void BuildRateUsPanel()
        {
            _rateUsPanel = CreateCardModal("RateUsModal", 340f, 386f);
            var rt = _rateUsPanel.transform;
            AddCloseXButton(rt);

            _ratePickView = UiFactory.CreateRect("PickView", rt).gameObject;
            UiFactory.StretchFill((RectTransform)_ratePickView.transform);
            Transform p = _ratePickView.transform;

            var heroRt = UiFactory.CreateRect("HeroCircle", p);
            heroRt.anchorMin = new Vector2(0.5f, 1f); heroRt.anchorMax = new Vector2(0.5f, 1f);
            heroRt.anchoredPosition = new Vector2(0f, -64f); heroRt.sizeDelta = new Vector2(76f, 76f);
            _rateHeroCircle = UiFactory.AddRoundedImage(heroRt.gameObject, ProceduralUiSprites.Circle, GameConstants.Hex("#EDF2FD"));
            _rateHeroBorder = UiFactory.AddBorderOverlay(heroRt, UiSpriteLibrary.UiSprite("ring_outline") ?? ProceduralUiSprites.Circle, GameConstants.Hex("#D3DFF8"));
            _rateHeroEmoji = UiFactory.AddEmojiImage(heroRt, "HeroEmoji", "happy", 46f);
            _rateHeroEmoji.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); _rateHeroEmoji.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            var title = UiFactory.AddTextWeighted(p, "Title", "Rate Your Experience", 19.5f, GameConstants.Hex("#1E2746"), TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            SetBox(title.rectTransform, 0f, 68f, 290f, 30f);

            _rateHeroSub = UiFactory.AddTextWeighted(p, "HeroSub", "How are you enjoying Arrow Go?", 12f, GameConstants.Hex("#64748B"), TextAlignmentOptions.Center, FontWeightKind.OutfitSemiBold);
            SetBox(_rateHeroSub.rectTransform, 0f, 40f, 290f, 22f);

            var note = UiFactory.AddTextWeighted(p, "Note", "Feedback is saved on this device only.", 10f, GameConstants.Hex("#8C99B5"), TextAlignmentOptions.Center, FontWeightKind.OutfitSemiBold);
            SetBox(note.rectTransform, 0f, 20f, 280f, 18f);

            for (int i = 0; i < 5; i++)
            {
                int val = i + 1;
                var bRt = UiFactory.CreateRect($"RateBtn_{val}", p);
                SetBox(bRt, (i - 2) * 58f, -26f, 52f, 54f);
                _rateBtnBgs[i] = UiFactory.AddRoundedImage(bRt.gameObject, ProceduralUiSprites.Rounded16, Color.white);
                _rateBtnBorders[i] = UiFactory.AddBorderOverlay(bRt, UiSpriteLibrary.UiSprite("rounded_border_24") ?? ProceduralUiSprites.Rounded16, GameConstants.Hex("#E2E9F7"));
                var btn = bRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = _rateBtnBgs[i];
                btn.transition = Selectable.Transition.None;
                bRt.gameObject.AddComponent<ButtonPressSpring>().pressedScale = 0.88f;
                var em = UiFactory.AddEmojiImage(bRt, "E", RateEmojiNames[i], 30f);
                em.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); em.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                btn.onClick.AddListener(() =>
                {
                    _game.Audio?.PlaySfx(ArrowGo.Audio.SfxType.Tap, 0.7f);
                    _pendingRateValue = val;
                    UpdateRateSelectionVisuals();
                });
            }

            var sadL = UiFactory.AddTextWeighted(p, "SadL", "SAD", 10f, GameConstants.Hex("#8C99B5"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            SetBox(sadL.rectTransform, -104f, -66f, 70f, 18f);
            var hapL = UiFactory.AddTextWeighted(p, "HapL", "HAPPY", 10f, GameConstants.Hex("#8C99B5"), TextAlignmentOptions.Right, FontWeightKind.OutfitBold);
            SetBox(hapL.rectTransform, 104f, -66f, 70f, 18f);

            var subRt = UiFactory.CreateRect("SubmitRateBtn", p);
            SetBox(subRt, 0f, -112f, 286f, 46f);
            _rateSubmitImg = UiFactory.AddRoundedImage(subRt.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#E3E9F6"));
            _rateSubmitBtn = subRt.gameObject.AddComponent<Button>();
            _rateSubmitBtn.targetGraphic = _rateSubmitImg;
            subRt.gameObject.AddComponent<ButtonPressSpring>();
            _rateSubmitTxt = UiFactory.AddTextWeighted(subRt, "Txt", "Save Feedback", 14f, GameConstants.Hex("#98A4BE"), TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            UiFactory.StretchFill(_rateSubmitTxt.rectTransform);
            _rateSubmitBtn.onClick.AddListener(() =>
            {
                if (_pendingRateValue <= 0) return;
                _game.Save.Data.userRating = _pendingRateValue;
                _game.Save.Data.hasPromptedRateUs = true;
                _game.Save.EnqueueSaveAsync();
                _game.Audio?.PlaySfx(_pendingRateValue >= 4 ? ArrowGo.Audio.SfxType.Success : ArrowGo.Audio.SfxType.Tap, 0.8f);
                ShowRateDoneState();
            });

            var laterBtn = UiFactory.AddPillButton(p, "LaterBtn", "Maybe Later", Color.clear, GameConstants.Hex("#7C89A6"), 12.5f, out _);
            SetBox(laterBtn.GetComponent<RectTransform>(), 0f, -158f, 180f, 30f);
            laterBtn.onClick.AddListener(() =>
            {
                _game.Save.Data.hasPromptedRateUs = true;
                _game.Save.EnqueueSaveAsync();
                CloseTopModal();
            });

            // Thank You View
            _rateDoneView = UiFactory.CreateRect("DoneView", rt).gameObject;
            UiFactory.StretchFill((RectTransform)_rateDoneView.transform);
            Transform d = _rateDoneView.transform;
            var doneCirc = UiFactory.CreateRect("DoneCircle", d);
            doneCirc.anchorMin = new Vector2(0.5f, 1f); doneCirc.anchorMax = new Vector2(0.5f, 1f);
            doneCirc.anchoredPosition = new Vector2(0f, -76f); doneCirc.sizeDelta = new Vector2(82f, 82f);
            UiFactory.AddRoundedImage(doneCirc.gameObject, ProceduralUiSprites.Circle, GameConstants.Hex("#D1FAE5"));
            _rateDoneEmoji = UiFactory.AddEmojiImage(doneCirc, "DoneE", "star_struck", 48f);
            _rateDoneEmoji.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); _rateDoneEmoji.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            var dTitle = UiFactory.AddTextWeighted(d, "Title", "Thank You!", 21f, GameConstants.Hex("#1E2746"), TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            SetBox(dTitle.rectTransform, 0f, 44f, 260f, 32f);
            _rateDoneDesc = UiFactory.AddTextWeighted(d, "Desc", "Your in-game feedback has been saved on this device.", 12.5f, GameConstants.Hex("#64748B"), TextAlignmentOptions.Center, FontWeightKind.OutfitMedium);
            _rateDoneDesc.enableWordWrapping = true;
            SetBox(_rateDoneDesc.rectTransform, 0f, 2f, 268f, 44f);

            _rateWriteBtn = UiFactory.AddPillButton(d, "WriteFbBtn", "Write Feedback", GameConstants.Hex("#5266FC"), Color.white, 13.5f, out _, UiSpriteLibrary.UiSprite("btn_blue_gradient"));
            SetBox(_rateWriteBtn.GetComponent<RectTransform>(), 0f, -66f, 268f, 44f);
            _rateWriteBtn.onClick.AddListener(() => { CloseTopModal(); ShowWriteUs(); });

            var contBtn = UiFactory.AddPillButton(d, "ContBtn", "Continue Playing", GameConstants.Hex("#5266FC"), Color.white, 14f, out _);
            SetBox(contBtn.GetComponent<RectTransform>(), 0f, -122f, 268f, 44f);
            contBtn.onClick.AddListener(CloseTopModal);

            _rateDoneView.SetActive(false);
        }

        private void UpdateRateSelectionVisuals()
        {
            bool dark = _game.Save.Data.settings.darkMode;
            for (int i = 0; i < 5; i++)
            {
                bool sel = (_pendingRateValue == i + 1);
                _rateBtnBgs[i].color = sel ? GameConstants.Hex(dark ? "#1E293B" : RateBgLight[i]) : (dark ? GameConstants.Hex("#1E293B", 0.7f) : Color.white);
                _rateBtnBorders[i].color = sel ? GameConstants.Hex(RateRingHex[i]) : (dark ? GameConstants.Hex("#334155") : GameConstants.Hex("#E2E9F7"));
                _rateBtnBgs[i].transform.localScale = sel ? Vector3.one * 1.1f : Vector3.one;
            }
            if (_pendingRateValue >= 1 && _pendingRateValue <= 5)
            {
                int idx = _pendingRateValue - 1;
                _rateHeroEmoji.sprite = UiSpriteLibrary.Emoji(RateEmojiNames[idx]);
                _rateHeroCircle.color = GameConstants.Hex(dark ? "#1E293B" : RateBgLight[idx]);
                _rateHeroBorder.color = GameConstants.Hex(RateRingHex[idx]);
                _rateHeroSub.text = $"{RateLabels[idx]} — {RateDescs[idx]}";
                _rateHeroSub.color = GameConstants.Hex(RateRingHex[idx]);
                _rateSubmitBtn.interactable = true;
                _rateSubmitImg.sprite = UiSpriteLibrary.UiSprite("btn_blue_gradient") ?? ProceduralUiSprites.Pill;
                _rateSubmitImg.color = Color.white;
                _rateSubmitTxt.color = Color.white;
            }
            else
            {
                _rateHeroEmoji.sprite = UiSpriteLibrary.Emoji("happy");
                _rateHeroSub.text = "How are you enjoying Arrow Go?";
                _rateHeroSub.color = dark ? GameConstants.Hex("#94A3B8") : GameConstants.Hex("#64748B");
                _rateSubmitBtn.interactable = false;
                _rateSubmitImg.sprite = ProceduralUiSprites.Pill;
                _rateSubmitImg.color = dark ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#E3E9F6");
                _rateSubmitTxt.color = dark ? GameConstants.Hex("#64748B") : GameConstants.Hex("#98A4BE");
            }
        }

        private void ShowRateDoneState()
        {
            _ratePickView.SetActive(false);
            _rateDoneView.SetActive(true);
            int idx = Mathf.Clamp(_pendingRateValue - 1, 0, 4);
            _rateDoneEmoji.sprite = UiSpriteLibrary.Emoji(RateEmojiNames[idx]);
            _rateDoneDesc.text = _pendingRateValue >= 4
                ? "Your rating is saved locally on this device. Thank you!"
                : "Your feedback is saved locally. Want to share details?";
            _rateWriteBtn.gameObject.SetActive(_pendingRateValue <= 3);
        }

        public void ShowRateUs(int preselectRating = 0)
        {
            _pendingRateValue = preselectRating > 0 ? preselectRating : _game.Save.Data.userRating;
            _ratePickView.SetActive(true);
            _rateDoneView.SetActive(false);
            bool dark = _game.Save.Data.settings.darkMode;
            _ratePickView.transform.Find("Title").GetComponent<TMP_Text>().color = dark ? Color.white : GameConstants.Hex("#1E2746");
            _rateDoneView.transform.Find("Title").GetComponent<TMP_Text>().color = dark ? Color.white : GameConstants.Hex("#1E2746");
            UpdateRateSelectionVisuals();
            OpenModal(_rateUsPanel);
        }

        // 5. WRITE US MODAL (Topic Pills, InputField, Copy Email, Send)
        private void BuildWriteUsPanel()
        {
            _writeUsPanel = CreateCardModal("WriteUsModal", 340f, 430f);
            var rt = _writeUsPanel.transform;
            AddCloseXButton(rt);

            var env = UiFactory.AddEmojiImage(rt, "Env", "envelope", 34f);
            env.rectTransform.anchorMin = new Vector2(0.5f, 1f); env.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            env.rectTransform.anchoredPosition = new Vector2(0f, -44f);

            var title = UiFactory.AddTextWeighted(rt, "Title", "Write to Us", 20f, GameConstants.Hex("#1E2746"), TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            SetBox(title.rectTransform, 0f, 134f, 260f, 30f);

            string[] topics = { "Feedback", "Bug", "Feature", "Other" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var tb = UiFactory.CreateRect($"Topic_{i}", rt);
                SetBox(tb, (i - 1.5f) * 74f, 92f, 68f, 30f);
                _topicBgs[i] = UiFactory.AddRoundedImage(tb.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#F1F5F9"));
                var btn = tb.gameObject.AddComponent<Button>(); btn.targetGraphic = _topicBgs[i];
                _topicLabels[i] = UiFactory.AddTextWeighted(tb, "Lbl", topics[i], 10.8f, GameConstants.Hex("#475569"), TextAlignmentOptions.Center, FontWeightKind.OutfitBold);
                UiFactory.StretchFill(_topicLabels[i].rectTransform);
                btn.onClick.AddListener(() => { _selectedTopic = idx; RefreshTopicPills(); });
            }
            RefreshTopicPills();

            // Input Field
            var inBg = UiFactory.CreateRect("MsgBox", rt);
            SetBox(inBg, 0f, 6f, 292f, 114f);
            UiFactory.AddRoundedImage(inBg.gameObject, ProceduralUiSprites.Rounded16, GameConstants.Hex("#F8FAFC"));
            UiFactory.AddBorderOverlay(inBg, UiSpriteLibrary.UiSprite("rounded_border_24") ?? ProceduralUiSprites.Rounded16, GameConstants.Hex("#CBD5E1"));

            _writeInput = inBg.gameObject.AddComponent<TMP_InputField>();
            var txtGo = UiFactory.CreateRect("Text", inBg);
            txtGo.anchorMin = Vector2.zero; txtGo.anchorMax = Vector2.one;
            txtGo.offsetMin = new Vector2(12f, 10f); txtGo.offsetMax = new Vector2(-12f, -10f);
            var txtComp = txtGo.gameObject.AddComponent<TextMeshProUGUI>();
            txtComp.font = UiSpriteLibrary.GetFont(FontWeightKind.OutfitMedium);
            txtComp.fontSize = 13f; txtComp.color = GameConstants.Hex("#0F172A");

            var phGo = UiFactory.CreateRect("Placeholder", inBg);
            phGo.anchorMin = Vector2.zero; phGo.anchorMax = Vector2.one;
            phGo.offsetMin = new Vector2(12f, 10f); phGo.offsetMax = new Vector2(-12f, -10f);
            var phComp = phGo.gameObject.AddComponent<TextMeshProUGUI>();
            phComp.font = UiSpriteLibrary.GetFont(FontWeightKind.OutfitMedium);
            phComp.text = "Tell us what you think or report an issue...";
            phComp.fontSize = 12.5f; phComp.color = GameConstants.Hex("#94A3B8");
            _writeInput.textComponent = txtComp;
            _writeInput.placeholder = phComp;
            _writeInput.lineType = TMP_InputField.LineType.MultiLineNewline;

            // Email + copy row
            var emBtn = UiFactory.AddPillButton(rt, "CopyEmailBtn", "Copy  support@arrowgo.app", GameConstants.Hex("#EDF1FA"), GameConstants.Hex("#334155"), 11.8f, out _);
            SetBox(emBtn.GetComponent<RectTransform>(), 0f, -86f, 292f, 38f);
            emBtn.onClick.AddListener(() => { GUIUtility.systemCopyBuffer = "support@arrowgo.app"; ShowToast("Copied: support@arrowgo.app"); });

            var sendBtn = UiFactory.AddPillButton(rt, "SendBtn", "Save Draft / Open Email", Color.white, Color.white, 13.8f, out _, UiSpriteLibrary.UiSprite("btn_blue_gradient"), FontWeightKind.OutfitExtraBold);
            SetBox(sendBtn.GetComponent<RectTransform>(), 0f, -142f, 292f, 46f);
            sendBtn.onClick.AddListener(() =>
            {
                string body = _writeInput.text ?? "";
                GUIUtility.systemCopyBuffer = $"[Arrow Go] {body}";
                ShowToast("Message copied! Email support@arrowgo.app");
                CloseTopModal();
            });
        }

        private void RefreshTopicPills()
        {
            for (int i = 0; i < 4; i++)
            {
                bool sel = i == _selectedTopic;
                _topicBgs[i].color = sel ? GameConstants.Hex("#5266FC") : GameConstants.Hex("#F1F5F9");
                _topicLabels[i].color = sel ? Color.white : GameConstants.Hex("#475569");
            }
        }

        public void ShowWriteUs()
        {
            bool dark = _game.Save.Data.settings.darkMode;
            var pal = ThemeStyleHelper.GetPalette(dark);
            _writeUsPanel.transform.Find("Title").GetComponent<TMP_Text>().color = pal.textPrimary;
            var msgBox = _writeUsPanel.transform.Find("MsgBox");
            if (msgBox != null)
            {
                msgBox.GetComponent<Image>().color = dark ? GameConstants.Hex("#0F1523") : GameConstants.Hex("#F8FAFC");
                msgBox.Find("Border").GetComponent<Image>().color = pal.borderColor;
                msgBox.Find("Text").GetComponent<TMP_Text>().color = pal.textPrimary;
                msgBox.Find("Placeholder").GetComponent<TMP_Text>().color = pal.textMuted;
            }
            var copyBtn = _writeUsPanel.transform.Find("CopyEmailBtn");
            if (copyBtn != null)
            {
                copyBtn.GetComponent<Image>().color = dark ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#EDF1FA");
                copyBtn.GetComponentInChildren<TMP_Text>().color = pal.textPrimary;
            }
            RefreshTopicPills();
            OpenModal(_writeUsPanel);
        }

        // 6. HOW TO PLAY MODAL
        private void BuildHowToPlayPanel()
        {
            _howToPlayPanel = CreateCardModal("HowToPlayModal", 340f, 396f);
            var rt = _howToPlayPanel.transform;
            AddCloseXButton(rt);

            var title = UiFactory.AddTextWeighted(rt, "Title", "How to Play", 21f, GameConstants.Hex("#1E2746"), TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            SetBox(title.rectTransform, 0f, 146f, 260f, 32f);

            string[] steps =
            {
                "Tap any clear arrow to glide it off the board.",
                "Arrows only move in the direction their head points.",
                "Hitting another arrow costs 1 heart.",
                "Hold an arrow to preview its path. Pinch to zoom."
            };
            string[] icons = { "sparkles", "arrow_left", "heart", "eye" };
            for (int i = 0; i < 4; i++)
            {
                var row = UiFactory.CreateRect($"Step_{i}", rt);
                SetBox(row, 0f, 84f - i * 54f, 294f, 44f);
                UiFactory.AddRoundedImage(row.gameObject, ProceduralUiSprites.Rounded16, GameConstants.Hex("#F8FAFF"));
                var num = UiFactory.CreateRect("Num", row);
                num.anchorMin = new Vector2(0f, 0.5f); num.anchorMax = new Vector2(0f, 0.5f);
                num.anchoredPosition = new Vector2(22f, 0f); num.sizeDelta = new Vector2(24f, 24f);
                UiFactory.AddRoundedImage(num.gameObject, ProceduralUiSprites.Circle, i == 2 ? GameConstants.Hex("#FFE4E6") : GameConstants.Hex("#E0E7FF"));
                var nIc = i == 2
                    ? UiFactory.AddEmojiImage(num, "I", "heart", 14f)
                    : UiFactory.AddSpriteIcon(num, "I", UiSpriteLibrary.Icon(icons[i]), 13f, GameConstants.Hex("#5266FC"));
                nIc.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); nIc.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

                var st = UiFactory.AddTextWeighted(row, "Txt", steps[i], 12.2f, GameConstants.Hex("#334155"), TextAlignmentOptions.Left, FontWeightKind.OutfitSemiBold);
                st.enableWordWrapping = true;
                st.rectTransform.anchorMin = new Vector2(0f, 0f); st.rectTransform.anchorMax = new Vector2(1f, 1f);
                st.rectTransform.offsetMin = new Vector2(44f, 2f); st.rectTransform.offsetMax = new Vector2(-10f, -2f);
            }

            var okBtn = UiFactory.AddPillButton(rt, "PrimaryGotIt", "Got It!", Color.white, Color.white, 14.5f, out _, UiSpriteLibrary.UiSprite("btn_blue_gradient"), FontWeightKind.OutfitExtraBold);
            SetBox(okBtn.GetComponent<RectTransform>(), 0f, -152f, 286f, 46f);
            okBtn.onClick.AddListener(CloseTopModal);
        }

        public void ShowHowToPlay() => OpenModal(_howToPlayPanel);

        // 7. PRIVACY MODAL
        private void BuildPrivacyPanel()
        {
            _privacyPanel = CreateCardModal("PrivacyModal", 344f, 412f);
            var rt = _privacyPanel.transform;
            AddCloseXButton(rt);

            var title = UiFactory.AddTextWeighted(rt, "Title", "Privacy & Data Safety", 19.5f, GameConstants.Hex("#1E2746"), TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            SetBox(title.rectTransform, 0f, 156f, 290f, 32f);

            var body = UiFactory.AddTextWeighted(rt, "Body",
                LocalizationManager.T("privacyNotice") + "\n\n" +
                "• No account or cloud login required.\n" +
                "• Clearing app data or uninstalling removes local offline progress.\n" +
                "• Google Play purchases restore via your Play account.",
                13f, GameConstants.Hex("#475569"), TextAlignmentOptions.Left, FontWeightKind.OutfitMedium);
            body.enableWordWrapping = true;
            SetBox(body.rectTransform, 0f, 24f, 296f, 198f);

            var ump = UiFactory.AddPillButton(rt, "UmpBtn", "Ad Privacy Options (UMP)", GameConstants.Hex("#EDF1FA"), GameConstants.Hex("#1E2746"), 12.8f, out _);
            SetBox(ump.GetComponent<RectTransform>(), 0f, -104f, 288f, 42f);
            ump.onClick.AddListener(() => _game.Ads.ShowPrivacyOptionsForm(ok => ShowToast(ok ? "Privacy preferences updated." : "Unavailable offline.")));

            var okBtn = UiFactory.AddPillButton(rt, "ClosePriv", "Close", Color.white, Color.white, 14f, out _, UiSpriteLibrary.UiSprite("btn_blue_gradient"), FontWeightKind.OutfitExtraBold);
            SetBox(okBtn.GetComponent<RectTransform>(), 0f, -158f, 288f, 44f);
            okBtn.onClick.AddListener(CloseTopModal);
        }

        public void ShowPrivacy() => OpenModal(_privacyPanel);

        // 8. REWARDED OPT-IN (+1 HINT — exact original amount!)
        private void BuildRewardedOptInPanel()
        {
            _rewardedOptInPanel = CreateCardModal("RewardedOptInModal", 336f, 310f);
            var rt = _rewardedOptInPanel.transform;
            AddCloseXButton(rt);

            var bulbCirc = UiFactory.CreateRect("BulbCirc", rt);
            bulbCirc.anchorMin = new Vector2(0.5f, 1f); bulbCirc.anchorMax = new Vector2(0.5f, 1f);
            bulbCirc.anchoredPosition = new Vector2(0f, -56f); bulbCirc.sizeDelta = new Vector2(62f, 62f);
            UiFactory.AddRoundedImage(bulbCirc.gameObject, ProceduralUiSprites.Circle, GameConstants.Hex("#FEF3C7"));
            var bIc = UiFactory.AddSpriteIcon(bulbCirc, "Bulb", UiSpriteLibrary.Icon("lightbulb"), 30f, GameConstants.Hex("#D97706"));
            bIc.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); bIc.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            var title = UiFactory.AddTextWeighted(rt, "Title", "Get +1 Hint", 20f, GameConstants.Hex("#1E2746"), TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            SetBox(title.rectTransform, 0f, 38f, 260f, 30f);

            var desc = UiFactory.AddTextWeighted(rt, "Desc", "Out of hints! Watch an optional short ad to earn +1 hint?", 13f, GameConstants.Hex("#64748B"), TextAlignmentOptions.Center, FontWeightKind.OutfitMedium);
            desc.enableWordWrapping = true;
            SetBox(desc.rectTransform, 0f, -2f, 276f, 44f);

            var watchBtn = UiFactory.AddPillButton(rt, "WatchBtn", "Watch Optional Ad", Color.white, Color.white, 14f, out _, UiSpriteLibrary.UiSprite("btn_blue_gradient"), FontWeightKind.OutfitExtraBold);
            SetBox(watchBtn.GetComponent<RectTransform>(), 0f, -66f, 276f, 46f);
            watchBtn.onClick.AddListener(() => { CloseTopModal(); _rewardedOptInCallback?.Invoke(true); });

            var noBtn = UiFactory.AddPillButton(rt, "NoBtn", "No Thanks", GameConstants.Hex("#EDF1FA"), GameConstants.Hex("#334155"), 13.5f, out _);
            SetBox(noBtn.GetComponent<RectTransform>(), 0f, -120f, 276f, 40f);
            noBtn.onClick.AddListener(() => { CloseTopModal(); _rewardedOptInCallback?.Invoke(false); });
        }

        public void ShowRewardedOptIn(Action<bool> onDecision)
        {
            _rewardedOptInCallback = onDecision;
            OpenModal(_rewardedOptInPanel);
        }

        private void BuildToast(Transform canvasRoot)
        {
            var rt = UiFactory.CreateRect("ToastBanner", canvasRoot);
            rt.anchorMin = new Vector2(0.5f, 0.14f); rt.anchorMax = new Vector2(0.5f, 0.14f);
            rt.sizeDelta = new Vector2(310f, 40f);
            _toastCg = rt.gameObject.AddComponent<CanvasGroup>();
            UiFactory.AddRoundedImage(rt.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#0F172A", 0.94f));
            _toastText = UiFactory.AddTextWeighted(rt, "ToastTxt", "", 12.8f, Color.white, TextAlignmentOptions.Center, FontWeightKind.OutfitBold);
            UiFactory.StretchFill(_toastText.rectTransform);
            _toastGo = rt.gameObject;
            _toastGo.SetActive(false);
        }

        public void ShowToast(string message)
        {
            if (string.IsNullOrEmpty(message) || _toastGo == null) return;
            _toastText.text = message;
            _toastHideAt = Time.unscaledTime + 2.4f;
            _toastCg.alpha = 1f;
            _toastGo.transform.SetAsLastSibling();
            _toastGo.SetActive(true);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_activeModal != null && _activeModal.activeSelf)
            {
                _activeModal.transform.localScale = Vector3.Lerp(_activeModal.transform.localScale, Vector3.one, 1f - Mathf.Exp(-18f * dt));
            }
            if (_streakFlameCircle != null && _streakPanel.activeSelf)
            {
                float s = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 3.14f);
                _streakFlameCircle.localScale = Vector3.one * s;
                _streakFlameCircle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 2.5f) * 3f);
            }
            if (_leaguesShieldRt != null && _leaguesPanel.activeSelf)
            {
                _leaguesShieldRt.anchoredPosition = new Vector2(0f, -46f + Mathf.Sin(Time.unscaledTime * 2.2f) * 3f);
            }
            if (_toastGo != null && _toastGo.activeSelf)
            {
                float rem = _toastHideAt - Time.unscaledTime;
                if (rem <= 0f) _toastGo.SetActive(false);
                else if (rem < 0.3f) _toastCg.alpha = rem / 0.3f;
            }
        }

        private static void SetBox(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}

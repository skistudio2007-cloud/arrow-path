using System;
using System.Collections.Generic;
using ArrowGo.Core;
using ArrowGo.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowGo.UI
{
    /// <summary>
    /// Full illustrated 1:1 recreation of CollectionScreen.tsx + ThreeDIcons.tsx:
    /// - 3-column Records cards (Longest Streak flame pedestal, Highest Win Streak crown pedestal, Perfect Solves winged arrow)
    /// - 3x2 Milestones grid (Level Milestones star, Flawless Milestones target, Unstoppable skull, League Climber shield, League Fighter glove, League Winner ring)
    /// - Trophies 2026 showcase (3 clay trophy cards)
    /// - Smooth idle bobbing + stagger fade-in + full Light & Dark mode support!
    /// </summary>
    public sealed class CollectionView : MonoBehaviour
    {
        private GameController _game;
        private Image _bgImage;
        private ScrollRect _scroll;
        private RectTransform _content;

        private readonly List<Image> _cardBgs = new List<Image>(16);
        private readonly List<Image> _cardBorders = new List<Image>(16);
        private readonly List<Image> _dividers = new List<Image>(4);
        private readonly List<RectTransform> _dividerRts = new List<RectTransform>(4);
        private readonly List<TMP_Text> _sectionTitles = new List<TMP_Text>(4);
        private readonly List<TMP_Text> _cardTitles = new List<TMP_Text>(12);
        private readonly List<TMP_Text> _cardSubs = new List<TMP_Text>(12);
        private readonly List<Image> _valuePillBgs = new List<Image>(6);
        private readonly List<TMP_Text> _valuePillTexts = new List<TMP_Text>(6);

        private readonly List<RectTransform> _bobbingIcons = new List<RectTransform>(12);
        private readonly List<RectTransform> _cardsForStagger = new List<RectTransform>(12);
        private readonly List<CanvasGroup> _cardGroups = new List<CanvasGroup>(12);

        private TMP_Text _valLongestStreak;
        private TMP_Text _valWinStreak;
        private TMP_Text _valPerfectSolves;
        private TMP_Text _dateLongest;
        private TMP_Text _dateWinStreak;
        private TMP_Text _datePerfect;

        private TMP_Text _tierLevelText;
        private TMP_Text _tierFlawlessText;
        private Image _imgBadgeStar;
        private Image _imgBadgeTarget;
        private Image _imgBadgeSkull;
        private Image _imgBadgeShield;
        private Image _imgBadgeGlove;
        private Image _imgBadgeRing;
        private TMP_Text _lblStar;
        private TMP_Text _lblTarget;
        private TMP_Text _lblSkull;
        private TMP_Text _lblShield;
        private TMP_Text _lblGlove;
        private TMP_Text _lblRing;
        private TMP_Text _yearText;

        private TMP_Text _secRecordsTitle;
        private TMP_Text _secMilestonesTitle;
        private TMP_Text _secTrophiesTitle;
        private TMP_Text _lblRecStreak;
        private TMP_Text _lblRecWinStreak;
        private TMP_Text _lblRecPerfect;

        private float _entranceTime;
        private bool _staggerPlaying;
        public ScrollRect Scroll => _scroll;
        public RectTransform Content => _content;

        public void Build(RectTransform parentTab, GameController game)
        {
            _game = game;
            _bgImage = parentTab.gameObject.AddComponent<Image>();

            var scrollGo = UiFactory.CreateRect("CollectionScroll", parentTab);
            scrollGo.anchorMin = Vector2.zero;
            scrollGo.anchorMax = Vector2.one;
            scrollGo.offsetMin = new Vector2(0f, 70f);
            scrollGo.offsetMax = Vector2.zero;

            _scroll = scrollGo.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.inertia = true;
            _scroll.decelerationRate = 0.135f;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.elasticity = 0.08f;
            _scroll.scrollSensitivity = 28f;

            var viewport = UiFactory.CreateRect("Viewport", scrollGo);
            UiFactory.StretchFill(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            _scroll.viewport = viewport;

            _content = UiFactory.CreateRect("Content", viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = new Vector2(0f, 760f);
            _scroll.content = _content;

            float y = -16f;

            // 1. RECORDS SECTION
            _secRecordsTitle = AddSectionHeader("Records", y);
            y -= 40f;

            float cardH = 148f;
            float gap = 10f;
            float padX = 16f;
            var rCard0 = BuildRecordCard(0, padX, gap, y, cardH, "clay_flame", "Longest Streak", out _valLongestStreak, out _dateLongest, out _lblRecStreak);
            var rCard1 = BuildRecordCard(1, padX, gap, y, cardH, "clay_crown", "Highest Win Streak", out _valWinStreak, out _dateWinStreak, out _lblRecWinStreak);
            var rCard2 = BuildRecordCard(2, padX, gap, y, cardH, "winged_arrow", "Perfect Solves", out _valPerfectSolves, out _datePerfect, out _lblRecPerfect);
            _cardsForStagger.Add(rCard0); _cardsForStagger.Add(rCard1); _cardsForStagger.Add(rCard2);
            y -= (cardH + 24f);

            // 2. MILESTONES SECTION (3x2 grid)
            _secMilestonesTitle = AddSectionHeader("Milestones", y);
            y -= 40f;

            float mH = 136f;
            var m0 = BuildMilestoneCard(0, 0, padX, gap, y, mH, "badge_star", "Level Milestones", "50", true, out _imgBadgeStar, out _lblStar, out _tierLevelText);
            var m1 = BuildMilestoneCard(1, 0, padX, gap, y, mH, "badge_target", "Flawless Milestones", "50", true, out _imgBadgeTarget, out _lblTarget, out _tierFlawlessText);
            var m2 = BuildMilestoneCard(2, 0, padX, gap, y, mH, "badge_skull", "Unstoppable", null, false, out _imgBadgeSkull, out _lblSkull, out _);
            y -= (mH + gap);

            var m3 = BuildMilestoneCard(0, 1, padX, gap, y, mH, "badge_shield", "League Climber", null, false, out _imgBadgeShield, out _lblShield, out _);
            var m4 = BuildMilestoneCard(1, 1, padX, gap, y, mH, "badge_glove", "League Fighter", null, false, out _imgBadgeGlove, out _lblGlove, out _);
            var m5 = BuildMilestoneCard(2, 1, padX, gap, y, mH, "badge_ring", "League Winner", null, false, out _imgBadgeRing, out _lblRing, out _);
            _cardsForStagger.AddRange(new[] { m0, m1, m2, m3, m4, m5 });
            y -= (mH + 24f);

            // 3. TROPHIES SECTION
            _secTrophiesTitle = AddSectionHeader("Trophies", y);
            y -= 30f;

            _yearText = UiFactory.AddTextWeighted(_content, "YearLabel", DateTime.Now.Year.ToString(), 12.2f,
                GameConstants.Hex("#2E3A59"), TextAlignmentOptions.Left, FontWeightKind.OutfitBlack);
            _yearText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _yearText.rectTransform.anchorMax = new Vector2(0f, 1f);
            _yearText.rectTransform.pivot = new Vector2(0f, 1f);
            _yearText.rectTransform.anchoredPosition = new Vector2(padX, y);
            _yearText.rectTransform.sizeDelta = new Vector2(120f, 20f);
            _cardTitles.Add(_yearText);
            y -= 24f;

            for (int i = 0; i < 3; i++)
            {
                var tc = BuildTrophyCard(i, padX, gap, y, 112f);
                _cardsForStagger.Add(tc);
            }

            y -= 130f;
            _content.sizeDelta = new Vector2(0f, Mathf.Abs(y) + 20f);
            _content.anchoredPosition = Vector2.zero;
        }

        public void ResetToTopAndSyncScroll()
        {
            if (_content == null || _scroll == null) return;
            _scroll.StopMovement();
            _content.anchoredPosition = Vector2.zero;
            SyncScrollability();
        }

        public void SyncScrollability()
        {
            if (_scroll == null || _scroll.viewport == null || _content == null) return;
            float vpH = _scroll.viewport.rect.height;
            float cH = _content.rect.height;
            bool needsScroll = vpH > 10f && cH > vpH + 1f;
            _scroll.vertical = needsScroll;
            if (!needsScroll)
            {
                _scroll.StopMovement();
                _content.anchoredPosition = Vector2.zero;
            }
        }

        private TMP_Text AddSectionHeader(string title, float topY)
        {
            var row = UiFactory.CreateRect($"Header_{title}", _content);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, topY);
            row.sizeDelta = new Vector2(-32f, 28f);

            var lbl = UiFactory.AddTextWeighted(row, "Title", title, 18f, GameConstants.Hex("#4F67EB"),
                TextAlignmentOptions.Left, FontWeightKind.OutfitExtraBold);
            lbl.enableWordWrapping = false;
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.65f, 1f);
            lbl.rectTransform.offsetMin = Vector2.zero;
            lbl.rectTransform.offsetMax = Vector2.zero;
            _sectionTitles.Add(lbl);

            var divRt = UiFactory.CreateRect("Divider", row);
            divRt.anchorMin = new Vector2(0f, 0.5f);
            divRt.anchorMax = new Vector2(1f, 0.5f);
            divRt.offsetMin = new Vector2(96f, -0.75f);
            divRt.offsetMax = new Vector2(0f, 0.75f);
            var divImg = divRt.gameObject.AddComponent<Image>();
            divImg.color = GameConstants.Hex("#E2E8F5");
            divImg.raycastTarget = false;
            _dividers.Add(divImg);
            _dividerRts.Add(divRt);
            return lbl;
        }

        private RectTransform BuildCardShell(string name, int col, float padX, float gap, float topY, float height)
        {
            // 3 columns inside padded container width
            float colFrac = 1f / 3f;
            var rt = UiFactory.CreateRect(name, _content);
            rt.anchorMin = new Vector2(col * colFrac, 1f);
            rt.anchorMax = new Vector2((col + 1) * colFrac, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            float leftInset = col == 0 ? padX : gap * 0.5f;
            float rightInset = col == 2 ? padX : gap * 0.5f;
            rt.offsetMin = new Vector2(leftInset, topY - height);
            rt.offsetMax = new Vector2(-rightInset, topY);

            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            _cardGroups.Add(cg);

            // Subtle card shadow
            var shRt = UiFactory.CreateRect("Shadow", rt);
            shRt.anchorMin = Vector2.zero;
            shRt.anchorMax = Vector2.one;
            shRt.offsetMin = new Vector2(-6f, -9f);
            shRt.offsetMax = new Vector2(6f, 4f);
            var sh = shRt.gameObject.AddComponent<Image>();
            sh.sprite = UiSpriteLibrary.UiSprite("soft_shadow_card") ?? ProceduralUiSprites.Rounded24;
            sh.type = Image.Type.Sliced;
            sh.color = new Color(0.06f, 0.09f, 0.16f, 0.08f);
            sh.raycastTarget = false;

            var bg = UiFactory.AddRoundedImage(rt.gameObject, ProceduralUiSprites.Rounded16, GameConstants.Hex("#F8FAFF"));
            _cardBgs.Add(bg);

            var brd = UiFactory.AddBorderOverlay(rt, ProceduralUiSprites.ThinCardBorder, GameConstants.Hex("#E7EDF8"));
            _cardBorders.Add(brd);

            rt.gameObject.AddComponent<ButtonPressSpring>().pressedScale = 0.96f;
            return rt;
        }

        private RectTransform BuildRecordCard(
            int col, float padX, float gap, float topY, float height,
            string claySpriteName, string label,
            out TMP_Text valueTxt, out TMP_Text dateTxt, out TMP_Text titleTxt)
        {
            var card = BuildCardShell($"RecCard_{col}", col, padX, gap, topY, height);

            var iconWrap = UiFactory.CreateRect("IconWrap", card);
            iconWrap.anchorMin = new Vector2(0.5f, 0.66f);
            iconWrap.anchorMax = new Vector2(0.5f, 0.66f);
            iconWrap.sizeDelta = new Vector2(66f, 66f);
            var iconImg = UiFactory.AddSpriteIcon(iconWrap, "ClayIcon", UiSpriteLibrary.Clay(claySpriteName), 64f, Color.white);
            iconImg.rectTransform.anchoredPosition = Vector2.zero;
            _bobbingIcons.Add(iconWrap);

            // Value pill overlapping bottom of 3D pedestal
            var pill = UiFactory.CreateRect("ValuePill", iconWrap);
            pill.anchorMin = new Vector2(0.5f, 0.08f);
            pill.anchorMax = new Vector2(0.5f, 0.08f);
            pill.sizeDelta = new Vector2(40f, 22f);
            var pBg = UiFactory.AddRoundedImage(pill.gameObject, ProceduralUiSprites.Pill, Color.white, pillHeightDp: 22f);
            _valuePillBgs.Add(pBg);
            UiFactory.AddBorderOverlay(pill, ProceduralUiSprites.ThinPillBorder, GameConstants.Hex("#CBD5E1", 0.72f), pillHeightDp: 22f);
            valueTxt = UiFactory.AddTextWeighted(pill, "Val", "0", 12.5f, GameConstants.Hex("#2E3A59"),
                TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
            UiFactory.StretchFill(valueTxt.rectTransform);
            _valuePillTexts.Add(valueTxt);

            titleTxt = UiFactory.AddTextWeighted(card, "Title", label, 11f, GameConstants.Hex("#2E3A59"),
                TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            titleTxt.enableWordWrapping = true;
            titleTxt.rectTransform.anchorMin = new Vector2(0.06f, 0.17f);
            titleTxt.rectTransform.anchorMax = new Vector2(0.94f, 0.40f);
            titleTxt.rectTransform.offsetMin = Vector2.zero;
            titleTxt.rectTransform.offsetMax = Vector2.zero;
            _cardTitles.Add(titleTxt);

            dateTxt = UiFactory.AddTextWeighted(card, "Date", "", 9.5f, GameConstants.Hex("#8694B2"),
                TextAlignmentOptions.Center, FontWeightKind.OutfitMedium);
            dateTxt.rectTransform.anchorMin = new Vector2(0.05f, 0.05f);
            dateTxt.rectTransform.anchorMax = new Vector2(0.95f, 0.18f);
            dateTxt.rectTransform.offsetMin = Vector2.zero;
            dateTxt.rectTransform.offsetMax = Vector2.zero;
            _cardSubs.Add(dateTxt);

            return card;
        }

        private RectTransform BuildMilestoneCard(
            int col, int row, float padX, float gap, float topY, float height,
            string badgeName, string title, string badgeNum, bool hasTier,
            out Image badgeImg, out TMP_Text titleTxt, out TMP_Text tierTxt)
        {
            var card = BuildCardShell($"MsCard_{row}_{col}", col, padX, gap, topY, height);

            var iconWrap = UiFactory.CreateRect("BadgeWrap", card);
            iconWrap.anchorMin = new Vector2(0.5f, 0.65f);
            iconWrap.anchorMax = new Vector2(0.5f, 0.65f);
            iconWrap.sizeDelta = new Vector2(68f, 68f);
            badgeImg = UiFactory.AddSpriteIcon(iconWrap, "BadgeIcon", UiSpriteLibrary.Clay(badgeName), 68f, Color.white);
            badgeImg.rectTransform.anchoredPosition = Vector2.zero;

            if (!string.IsNullOrEmpty(badgeNum))
            {
                var numPill = UiFactory.CreateRect("NumPill", iconWrap);
                numPill.anchorMin = new Vector2(0.5f, 0.08f);
                numPill.anchorMax = new Vector2(0.5f, 0.08f);
                numPill.sizeDelta = new Vector2(30f, 20f);
                var npBg = UiFactory.AddRoundedImage(numPill.gameObject, ProceduralUiSprites.Pill, Color.white, pillHeightDp: 20f);
                _valuePillBgs.Add(npBg);
                var nt = UiFactory.AddTextWeighted(numPill, "Num", badgeNum, 10.5f, GameConstants.Hex("#2E3A59"),
                    TextAlignmentOptions.Center, FontWeightKind.OutfitBlack);
                UiFactory.StretchFill(nt.rectTransform);
                _valuePillTexts.Add(nt);
            }

            titleTxt = UiFactory.AddTextWeighted(card, "Title", title, 10.8f, GameConstants.Hex("#2E3A59"),
                TextAlignmentOptions.Center, FontWeightKind.OutfitExtraBold);
            titleTxt.enableWordWrapping = true;
            titleTxt.rectTransform.anchorMin = new Vector2(0.05f, hasTier ? 0.16f : 0.09f);
            titleTxt.rectTransform.anchorMax = new Vector2(0.95f, hasTier ? 0.39f : 0.34f);
            titleTxt.rectTransform.offsetMin = Vector2.zero;
            titleTxt.rectTransform.offsetMax = Vector2.zero;
            _cardTitles.Add(titleTxt);

            tierTxt = null;
            if (hasTier)
            {
                tierTxt = UiFactory.AddTextWeighted(card, "Tier", "1 of 10", 9.8f, GameConstants.Hex("#8694B2"),
                    TextAlignmentOptions.Center, FontWeightKind.OutfitSemiBold);
                tierTxt.rectTransform.anchorMin = new Vector2(0.05f, 0.05f);
                tierTxt.rectTransform.anchorMax = new Vector2(0.95f, 0.17f);
                tierTxt.rectTransform.offsetMin = Vector2.zero;
                tierTxt.rectTransform.offsetMax = Vector2.zero;
                _cardSubs.Add(tierTxt);
            }

            return card;
        }

        private RectTransform BuildTrophyCard(int col, float padX, float gap, float topY, float height)
        {
            var card = BuildCardShell($"TrophyCard_{col}", col, padX, gap, topY, height);
            var tImg = UiFactory.AddSpriteIcon(card, "TrophyIcon", UiSpriteLibrary.Clay("white_trophy"), 64f, new Color(1f, 1f, 1f, 0.88f));
            tImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            tImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            tImg.rectTransform.anchoredPosition = Vector2.zero;
            return card;
        }

        public void PlayEntranceAnimation()
        {
            _entranceTime = 0f;
            _staggerPlaying = true;
            for (int i = 0; i < _cardGroups.Count; i++)
            {
                _cardGroups[i].alpha = 0f;
                _cardsForStagger[i].localScale = Vector3.one * 0.94f;
            }
        }

        public void Refresh()
        {
            if (_game == null || _game.Save == null) return;
            var save = _game.Save.Data;
            bool dark = save.settings.darkMode;
            var pal = ThemeStyleHelper.GetPalette(dark);

            _bgImage.color = pal.screenBg;

            Color cardBg = dark ? GameConstants.Hex("#151D2F") : GameConstants.Hex("#F8FAFF");
            Color cardBrd = dark ? GameConstants.Hex("#26324B") : GameConstants.Hex("#E7EDF8");
            Color divCol = dark ? GameConstants.Hex("#1F2A40") : GameConstants.Hex("#E2E8F5");
            Color secCol = dark ? GameConstants.Hex("#818CF8") : GameConstants.Hex("#4F67EB");
            Color titleCol = dark ? GameConstants.Hex("#F8FAFC") : GameConstants.Hex("#2E3A59");
            Color mutedCol = dark ? GameConstants.Hex("#64748B") : GameConstants.Hex("#8694B2");

            foreach (var b in _cardBgs) b.color = cardBg;
            foreach (var br in _cardBorders) br.color = cardBrd;
            foreach (var d in _dividers) d.color = divCol;
            foreach (var st in _sectionTitles) st.color = secCol;
            foreach (var ct in _cardTitles) ct.color = titleCol;
            foreach (var cs in _cardSubs) cs.color = mutedCol;
            foreach (var pb in _valuePillBgs) pb.color = dark ? GameConstants.Hex("#1E293B") : Color.white;
            foreach (var pt in _valuePillTexts) pt.color = titleCol;

            _secRecordsTitle.text = LocalizationManager.T("records");
            _secMilestonesTitle.text = LocalizationManager.T("milestones");
            _secTrophiesTitle.text = "Trophies";
            for (int i = 0; i < _sectionTitles.Count && i < _dividerRts.Count; i++)
            {
                float w = Mathf.Clamp(_sectionTitles[i].preferredWidth + 12f, 52f, 220f);
                _dividerRts[i].offsetMin = new Vector2(w, -0.75f);
                _dividerRts[i].offsetMax = new Vector2(0f, 0.75f);
            }
            SyncScrollability();
            _lblRecStreak.text = LocalizationManager.T("longestStreak");
            _lblRecWinStreak.text = LocalizationManager.T("highestWinStreak");
            _lblRecPerfect.text = LocalizationManager.T("perfectSolves");
            _lblStar.text = LocalizationManager.T("levelMilestones");
            _lblTarget.text = LocalizationManager.T("flawlessMilestones");

            string today = DateTime.Now.ToString("MMM d, yyyy");
            _valLongestStreak.text = Mathf.Max(1, save.streak.longestStreak).ToString();
            _valWinStreak.text = Mathf.Max(0, save.streak.highestWinStreak).ToString();
            _valPerfectSolves.text = Mathf.Max(0, save.perfectClears).ToString();
            _dateLongest.text = today;
            _dateWinStreak.text = today;
            _datePerfect.text = today;

            int levelTier = Mathf.Min(10, save.totalLevelsCompleted / 25 + 1);
            int flawlessTier = Mathf.Min(10, save.perfectClears / 5 + 1);
            _tierLevelText.text = $"{levelTier} of 10";
            _tierFlawlessText.text = $"{flawlessTier} of 10";

            bool lvlUnlocked = save.totalLevelsCompleted >= 50;
            bool flwUnlocked = save.perfectClears >= 10;
            bool unstop = save.streak.longestStreak >= 14;
            bool climber = save.currentLevelId >= 25;
            bool fighter = save.currentLevelId >= 75;
            bool winner = save.currentLevelId >= 150;

            SetBadgeVisual(_imgBadgeStar, _lblStar, lvlUnlocked || save.totalLevelsCompleted >= 1, titleCol, mutedCol);
            SetBadgeVisual(_imgBadgeTarget, _lblTarget, flwUnlocked || save.perfectClears >= 1, titleCol, mutedCol);
            SetBadgeVisual(_imgBadgeSkull, _lblSkull, unstop, titleCol, mutedCol);
            SetBadgeVisual(_imgBadgeShield, _lblShield, climber, titleCol, mutedCol);
            SetBadgeVisual(_imgBadgeGlove, _lblGlove, fighter, titleCol, mutedCol);
            SetBadgeVisual(_imgBadgeRing, _lblRing, winner, titleCol, mutedCol);
            _yearText.text = DateTime.Now.Year.ToString();
        }

        private static void SetBadgeVisual(Image icon, TMP_Text lbl, bool unlocked, Color activeCol, Color mutedCol)
        {
            icon.color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.72f);
            lbl.color = unlocked ? activeCol : mutedCol;
        }

        public void SetScrollNormalized(float yNorm)
        {
            if (_scroll != null) _scroll.verticalNormalizedPosition = Mathf.Clamp01(yNorm);
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < _bobbingIcons.Count; i++)
            {
                float yOff = Mathf.Sin(t * (2.0f + i * 0.25f) + i * 1.1f) * 2.5f;
                var rt = _bobbingIcons[i];
                rt.anchorMin = new Vector2(0.5f, 0.66f);
                rt.anchorMax = new Vector2(0.5f, 0.66f);
                rt.anchoredPosition = new Vector2(0f, yOff);
            }

            if (_staggerPlaying)
            {
                _entranceTime += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                bool anyPending = false;
                for (int i = 0; i < _cardGroups.Count; i++)
                {
                    float local = (_entranceTime - i * 0.045f) / 0.26f;
                    float p = Mathf.Clamp01(local);
                    _cardGroups[i].alpha = p;
                    float ease = 1f - Mathf.Pow(1f - p, 3f);
                    _cardsForStagger[i].localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, ease);
                    if (p < 1f) anyPending = true;
                }
                if (!anyPending) _staggerPlaying = false;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using ArrowGo.Audio;
using ArrowGo.Core;
using ArrowGo.Gameplay;
using ArrowGo.Monetization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowGo.UI
{
    /// <summary>
    /// High-fidelity 1:1 recreation of src/components/SettingsScreen.tsx (V4):
    /// - Compact 46-48dp rows, crisp 1px ThinCardBorder, zero giant gaps, exact 6-card order
    /// - Card 1: Language (2-col expandable grid), Vibrations, Sounds, Dark mode
    /// - Card 2: Trajectory Guide, Arrow Theme (Classic / Palette / Multi-Color 🌈), Board Theme (2-col expandable grid)
    /// - Card 3: Honest offline Device Progress card
    /// - Card 4: Approved Play Billing Remove Interstitial Ads + Restore Purchases
    /// - Card 5: Rate us (sad -> star_struck), Write us (support@arrowgo.app), How to Play
    /// - Card 6: Privacy, Terms of Service (restored!), Reset Progress (inline Clear Data -> Cancel/Confirm)
    /// </summary>
    public sealed class SettingsView : MonoBehaviour
    {
        private GameController _game;
        private ModalsController _modals;

        private Image _bgImage;
        private ScrollRect _scroll;
        private RectTransform _content;

        private TMP_Text _headerTitle;
        private Button _backGameBtn;

        private readonly List<Image> _cardBgs = new List<Image>(8);
        private readonly List<Image> _cardBorders = new List<Image>(8);
        private readonly List<Image> _dividers = new List<Image>(18);
        private readonly List<Image> _rowIcons = new List<Image>(20);
        private readonly List<TMP_Text> _primaryTexts = new List<TMP_Text>(32);
        private readonly List<TMP_Text> _secondaryTexts = new List<TMP_Text>(24);

        // Card 1
        private TMP_Text _langValueText;
        private Image _langChevron;
        private bool _langOpen;
        private AnimatedToggleSwitch _vibToggle;
        private AnimatedToggleSwitch _soundToggle;
        private AnimatedToggleSwitch _darkToggle;

        // Card 2
        private AnimatedToggleSwitch _trajToggle;
        private TMP_Text _arrowThemeSub;
        private readonly Button[] _arrowThemeBtns = new Button[3];
        private readonly Image[] _arrowThemeBgs = new Image[3];
        private readonly Image[] _arrowThemeBorders = new Image[3];
        private readonly TMP_Text[] _arrowThemeLabels = new TMP_Text[3];
        private Image _classicDot;

        private TMP_Text _boardThemeValueText;
        private Image _boardChevron;
        private bool _boardOpen;

        // Card 4: IAP
        private TMP_Text _removeAdsDescText;
        private Button _buyRemoveAdsBtn;
        private TMP_Text _buyRemoveAdsLabel;
        private Button _restorePurchasesBtn;
        private TMP_Text _restoreLabel;

        // Card 5 & 6
        private Image _ratePreviewEmojiA;
        private Image _ratePreviewEmojiB;
        private TMP_Text _ratePreviewArrow;
        private Image _clearDataBg;
        private TMP_Text _clearDataLbl;
        private bool _resetOpen;

        public ScrollRect Scroll => _scroll;
        public RectTransform Content => _content;

        private readonly (string id, string label, string hex)[] _boardThemes =
        {
            ("", "Auto Rotate", "#5266FC"),
            ("forest", "Forest", "#10B981"),
            ("ocean", "Ocean", "#3B82F6"),
            ("sunset", "Sunset", "#F97316"),
            ("lavender", "Lavender", "#8B5CF6"),
            ("desert", "Desert", "#D97706"),
            ("cyber", "Cyber", "#06B6D4"),
            ("nordic", "Nordic", "#64748B"),
            ("royal", "Royal", "#4F46E5"),
        };

        public void Build(RectTransform parentTab, GameController game, ModalsController modals)
        {
            _game = game;
            _modals = modals;
            _bgImage = parentTab.gameObject.AddComponent<Image>();

            var scrollGo = UiFactory.CreateRect("SettingsScroll", parentTab);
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
            _scroll.content = _content;

            BuildDynamicContent();

            _game.Billing.OnBillingStateChanged += Refresh;
            _game.Billing.OnStatusMessage += msg => _modals.ShowToast(msg);
        }

        public void ResetToTop()
        {
            if (_scroll != null) _scroll.StopMovement();
            if (_content != null) _content.anchoredPosition = Vector2.zero;
        }

        private void ClearContent()
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);
            _cardBgs.Clear(); _cardBorders.Clear(); _dividers.Clear();
            _rowIcons.Clear(); _primaryTexts.Clear(); _secondaryTexts.Clear();
        }

        private void BuildDynamicContent()
        {
            ClearContent();
            const float rowH = 47f;
            const float cardGap = 12f;
            bool dark = _game.Save.Data.settings.darkMode;
            float y = -12f;

            // Header row: Gear emoji + Settings + crisp cobalt ← Game pill
            var hdr = UiFactory.CreateRect("SettingsHeader", _content);
            hdr.anchorMin = new Vector2(0f, 1f); hdr.anchorMax = new Vector2(1f, 1f);
            hdr.pivot = new Vector2(0.5f, 1f); hdr.anchoredPosition = new Vector2(0f, y);
            hdr.sizeDelta = new Vector2(-32f, 38f);

            var gear = UiFactory.AddEmojiImage(hdr, "GearEmoji", "gear", 20f);
            gear.rectTransform.anchorMin = new Vector2(0f, 0.5f); gear.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            gear.rectTransform.anchoredPosition = new Vector2(10f, 0f);

            _headerTitle = UiFactory.AddTextWeighted(hdr, "Title", "Settings", 20f, GameConstants.Hex("#1E2746"),
                TextAlignmentOptions.Left, FontWeightKind.OutfitExtraBold);
            _headerTitle.rectTransform.anchorMin = new Vector2(0f, 0f); _headerTitle.rectTransform.anchorMax = new Vector2(0.65f, 1f);
            _headerTitle.rectTransform.offsetMin = new Vector2(28f, 0f); _headerTitle.rectTransform.offsetMax = Vector2.zero;
            _primaryTexts.Add(_headerTitle);

            var backRt = UiFactory.CreateRect("BackGameBtn", hdr);
            backRt.anchorMin = new Vector2(1f, 0.5f); backRt.anchorMax = new Vector2(1f, 0.5f);
            backRt.anchoredPosition = new Vector2(-42f, 0f); backRt.sizeDelta = new Vector2(84f, 30f);
            var backBg = UiFactory.AddRoundedImage(backRt.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#5266FC"), pillHeightDp: 30f);
            _backGameBtn = backRt.gameObject.AddComponent<Button>();
            _backGameBtn.targetGraphic = backBg;
            _backGameBtn.transition = Selectable.Transition.None;
            backRt.gameObject.AddComponent<ButtonPressSpring>();
            _backGameBtn.onClick.AddListener(() => _game.StartOrResumeCurrentLevel());

            var bIcon = UiFactory.AddSpriteIcon(backRt, "Arrow", UiSpriteLibrary.Icon("arrow_left"), 13.5f, Color.white);
            bIcon.rectTransform.anchorMin = new Vector2(0.24f, 0.5f); bIcon.rectTransform.anchorMax = new Vector2(0.24f, 0.5f);
            var bTxt = UiFactory.AddTextWeighted(backRt, "Txt", "Game", 12.5f, Color.white, TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            bTxt.rectTransform.anchorMin = new Vector2(0.37f, 0f); bTxt.rectTransform.anchorMax = new Vector2(0.96f, 1f);
            bTxt.rectTransform.offsetMin = Vector2.zero; bTxt.rectTransform.offsetMax = Vector2.zero;

            y -= 48f;

            // CARD 1: General Controls (Language, Vibrations, Sounds, Dark mode)
            int langRows = Mathf.CeilToInt(LocalizationManager.LanguageCodes.Length / 2f);
            float langPanelH = _langOpen ? (langRows * 42f + 16f) : 0f;
            float sec1H = rowH * 4f + langPanelH;
            var sec1 = AddCard("GeneralCard", y, sec1H);
            float ry = 0f;

            AddNavRow(sec1, "LangRow", ry, rowH, "globe", LocalizationManager.T("language"), out _langValueText, out _langChevron, () =>
            {
                _langOpen = !_langOpen;
                RebuildPreservingScroll();
            });
            _langChevron.sprite = UiSpriteLibrary.Icon(_langOpen ? "chevron_up" : "chevron_right");
            ry += rowH;

            if (_langOpen)
            {
                Build2ColLanguagePicker(sec1, ry, langPanelH, dark);
                ry += langPanelH;
            }
            AddDivider(sec1, ry);
            AddToggleRow(sec1, "VibRow", ry, rowH, "waves", LocalizationManager.T("vibrations"), out _vibToggle, () =>
            {
                bool next = !_game.Save.Data.settings.hapticsEnabled;
                _game.Save.Data.settings.hapticsEnabled = next;
                _game.ApplySettingsAndSave();
                if (next) _game.Audio?.TriggerHaptic(HapticType.LightTap);
                _modals.ShowToast(LocalizationManager.T(next ? "vibrationsEnabled" : "vibrationsDisabled"));
            });
            ry += rowH; AddDivider(sec1, ry);
            AddToggleRow(sec1, "SoundRow", ry, rowH, "volume_2", LocalizationManager.T("sounds"), out _soundToggle, () =>
            {
                bool next = !_game.Save.Data.settings.soundEnabled;
                _game.Save.Data.settings.soundEnabled = next;
                _game.ApplySettingsAndSave();
                if (next) _game.Audio?.PlaySfx(SfxType.Tap, 0.8f);
                _modals.ShowToast(LocalizationManager.T(next ? "soundsEnabled" : "soundsDisabled"));
            });
            ry += rowH; AddDivider(sec1, ry);
            AddToggleRow(sec1, "DarkRow", ry, rowH, "moon", LocalizationManager.T("darkMode"), out _darkToggle, () =>
            {
                bool next = !_game.Save.Data.settings.darkMode;
                _game.Save.Data.settings.darkMode = next;
                _game.ApplySettingsAndSave();
                _modals.ShowToast(LocalizationManager.T(next ? "darkModeEnabled" : "lightModeEnabled"));
            });
            y -= (sec1H + cardGap);

            // CARD 2: Gameplay & Themes (Trajectory, Arrow Theme 3-swatch, Board Theme 2-col picker)
            int btRows = Mathf.CeilToInt(_boardThemes.Length / 2f);
            float boardPanelH = _boardOpen ? (btRows * 40f + 16f) : 0f;
            const float trajRowH = 58f;
            const float arrowThemeBlockH = 114f; // Tight — no giant empty gap!
            float sec2H = trajRowH + arrowThemeBlockH + rowH + boardPanelH;
            var sec2 = AddCard("AppearanceCard", y, sec2H);
            ry = 0f;

            AddToggleRowWithSub(sec2, "TrajRow", ry, trajRowH, "eye", LocalizationManager.T("trajectoryGuide"), "Show dotted path on hold", out _trajToggle, () =>
            {
                bool next = !_game.Save.Data.settings.showTrajectory;
                _game.Save.Data.settings.showTrajectory = next;
                _game.ApplySettingsAndSave();
                _modals.ShowToast(LocalizationManager.T(next ? "trajectoryEnabled" : "trajectoryDisabled"));
            });
            ry += trajRowH; AddDivider(sec2, ry);

            // Arrow Theme Header + 3 Swatch Cards
            var atHdr = UiFactory.CreateRect("ArrowThemeHeader", sec2);
            atHdr.anchorMin = new Vector2(0f, 1f); atHdr.anchorMax = new Vector2(1f, 1f);
            atHdr.pivot = new Vector2(0.5f, 1f); atHdr.anchoredPosition = new Vector2(0f, -ry - 10f);
            atHdr.sizeDelta = new Vector2(0f, 36f);
            var palEmoji = UiFactory.AddEmojiImage(atHdr, "PalEmoji", "palette", 18f);
            palEmoji.rectTransform.anchorMin = new Vector2(0f, 0.5f); palEmoji.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            palEmoji.rectTransform.anchoredPosition = new Vector2(24f, 0f);

            var atLbl = UiFactory.AddTextWeighted(atHdr, "Lbl", "Arrow Theme", 14.2f, GameConstants.Hex("#2C3858"),
                TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            atLbl.rectTransform.anchorMin = new Vector2(0f, 0.45f); atLbl.rectTransform.anchorMax = new Vector2(0.95f, 1f);
            atLbl.rectTransform.offsetMin = new Vector2(44f, 0f); atLbl.rectTransform.offsetMax = Vector2.zero;
            _primaryTexts.Add(atLbl);

            _arrowThemeSub = UiFactory.AddTextWeighted(atHdr, "Sub", "Classic: Clean minimalist arrows", 11f,
                GameConstants.Hex("#8694B2"), TextAlignmentOptions.Left, FontWeightKind.OutfitMedium);
            _arrowThemeSub.rectTransform.anchorMin = new Vector2(0f, 0f); _arrowThemeSub.rectTransform.anchorMax = new Vector2(0.95f, 0.48f);
            _arrowThemeSub.rectTransform.offsetMin = new Vector2(44f, 0f); _arrowThemeSub.rectTransform.offsetMax = Vector2.zero;
            _secondaryTexts.Add(_arrowThemeSub);

            float swatchY = -ry - 52f;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var bRt = UiFactory.CreateRect($"ArrowTheme_{i}", sec2);
                float f = 1f / 3f;
                bRt.anchorMin = new Vector2(i * f, 1f); bRt.anchorMax = new Vector2((i + 1) * f, 1f);
                bRt.pivot = new Vector2(0.5f, 1f);
                bRt.offsetMin = new Vector2(i == 0 ? 14f : 4f, swatchY - 48f);
                bRt.offsetMax = new Vector2(i == 2 ? -14f : -4f, swatchY);
                var bg = UiFactory.AddRoundedImage(bRt.gameObject, ProceduralUiSprites.Rounded16, Color.white);
                var brd = UiFactory.AddBorderOverlay(bRt, ProceduralUiSprites.ThinCardBorder, GameConstants.Hex("#D8E1F0"));
                var btn = bRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.None;
                bRt.gameObject.AddComponent<ButtonPressSpring>();
                btn.onClick.AddListener(() =>
                {
                    _game.Save.Data.settings.arrowTheme = idx;
                    _game.ApplySettingsAndSave();
                });

                if (i == 0)
                {
                    _classicDot = UiFactory.AddSpriteIcon(bRt, "Dot", ProceduralUiSprites.Circle, 12f, GameConstants.Hex("#1E293B"));
                    _classicDot.rectTransform.anchorMin = new Vector2(0.24f, 0.5f); _classicDot.rectTransform.anchorMax = new Vector2(0.24f, 0.5f);
                    var lbl = UiFactory.AddTextWeighted(bRt, "Lbl", "Classic", 12f, Color.white, TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
                    lbl.rectTransform.anchorMin = new Vector2(0.37f, 0f); lbl.rectTransform.anchorMax = new Vector2(0.95f, 1f);
                    lbl.rectTransform.offsetMin = Vector2.zero; lbl.rectTransform.offsetMax = Vector2.zero;
                    _arrowThemeLabels[i] = lbl;
                }
                else if (i == 1)
                {
                    var pair = UiFactory.AddSpriteIcon(bRt, "Pair", UiSpriteLibrary.UiSprite("swatch_palette_pair"), 20f, Color.white);
                    pair.rectTransform.anchorMin = new Vector2(0.24f, 0.5f); pair.rectTransform.anchorMax = new Vector2(0.24f, 0.5f);
                    var lbl = UiFactory.AddTextWeighted(bRt, "Lbl", "Palette", 12f, Color.white, TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
                    lbl.rectTransform.anchorMin = new Vector2(0.39f, 0f); lbl.rectTransform.anchorMax = new Vector2(0.95f, 1f);
                    lbl.rectTransform.offsetMin = Vector2.zero; lbl.rectTransform.offsetMax = Vector2.zero;
                    _arrowThemeLabels[i] = lbl;
                }
                else
                {
                    var disc = UiFactory.AddSpriteIcon(bRt, "Disc", UiSpriteLibrary.UiSprite("swatch_rainbow_disc"), 14f, Color.white);
                    disc.rectTransform.anchorMin = new Vector2(0.17f, 0.5f); disc.rectTransform.anchorMax = new Vector2(0.17f, 0.5f);
                    var lbl = UiFactory.AddTextWeighted(bRt, "Lbl", "Multi-\nColor", 10.6f, Color.white, TextAlignmentOptions.Center, FontWeightKind.OutfitBold);
                    lbl.lineSpacing = -8f;
                    lbl.rectTransform.anchorMin = new Vector2(0.26f, 0.08f); lbl.rectTransform.anchorMax = new Vector2(0.79f, 0.92f);
                    lbl.rectTransform.offsetMin = Vector2.zero; lbl.rectTransform.offsetMax = Vector2.zero;
                    var rb = UiFactory.AddEmojiImage(bRt, "Rb", "rainbow", 14f);
                    rb.rectTransform.anchorMin = new Vector2(0.84f, 0.34f); rb.rectTransform.anchorMax = new Vector2(0.84f, 0.34f);
                    _arrowThemeLabels[i] = lbl;
                }
                _arrowThemeBtns[i] = btn;
                _arrowThemeBgs[i] = bg;
                _arrowThemeBorders[i] = brd;
            }

            ry += arrowThemeBlockH; AddDivider(sec2, ry);
            AddNavRow(sec2, "BoardThemeRow", ry, rowH, "sparkles", LocalizationManager.T("boardTheme"), out _boardThemeValueText, out _boardChevron, () =>
            {
                _boardOpen = !_boardOpen;
                RebuildPreservingScroll();
            });
            _boardChevron.sprite = UiSpriteLibrary.Icon(_boardOpen ? "chevron_up" : "chevron_right");
            ry += rowH;

            if (_boardOpen)
            {
                Build2ColBoardThemePicker(sec2, ry, boardPanelH, dark);
            }
            y -= (sec2H + cardGap);

            // CARD 3: Honest Local Progress Info (exact original order matching SettingsScreen.tsx!)
            var secProg = AddCard("DeviceProgressCard", y, 86f);
            var dpIc = UiFactory.AddSpriteIcon(secProg, "Icon", UiSpriteLibrary.Icon("hard_drive"), 19f, GameConstants.Hex("#425070"));
            dpIc.rectTransform.anchorMin = new Vector2(0f, 0.5f); dpIc.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            dpIc.rectTransform.anchoredPosition = new Vector2(24f, 6f);
            _rowIcons.Add(dpIc);

            var dpTitle = UiFactory.AddTextWeighted(secProg, "Title", LocalizationManager.T("deviceProgressTitle"), 14.2f, GameConstants.Hex("#2C3858"),
                TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            dpTitle.rectTransform.anchorMin = new Vector2(0f, 0.55f); dpTitle.rectTransform.anchorMax = new Vector2(0.95f, 0.90f);
            dpTitle.rectTransform.offsetMin = new Vector2(44f, 0f); dpTitle.rectTransform.offsetMax = Vector2.zero;
            _primaryTexts.Add(dpTitle);

            var dpDesc = UiFactory.AddTextWeighted(secProg, "Desc", LocalizationManager.T("deviceProgressDesc"), 10.8f, GameConstants.Hex("#8694B2"),
                TextAlignmentOptions.Left, FontWeightKind.OutfitMedium);
            dpDesc.enableWordWrapping = true;
            dpDesc.rectTransform.anchorMin = new Vector2(0f, 0.10f); dpDesc.rectTransform.anchorMax = new Vector2(0.94f, 0.54f);
            dpDesc.rectTransform.offsetMin = new Vector2(44f, 0f); dpDesc.rectTransform.offsetMax = Vector2.zero;
            _secondaryTexts.Add(dpDesc);
            y -= (86f + cardGap);

            // CARD 4: Remove Interstitial Ads (approved Play Billing remove_ads!)
            var secIap = AddCard("RemoveAdsCard", y, 124f);
            var iapIc = UiFactory.AddSpriteIcon(secIap, "Icon", UiSpriteLibrary.Icon("ban"), 18f, GameConstants.Hex("#425070"));
            iapIc.rectTransform.anchorMin = new Vector2(0f, 1f); iapIc.rectTransform.anchorMax = new Vector2(0f, 1f);
            iapIc.rectTransform.anchoredPosition = new Vector2(24f, -24f);
            _rowIcons.Add(iapIc);

            var iapTitle = UiFactory.AddTextWeighted(secIap, "Title", "Remove Interstitial Ads", 14.2f, GameConstants.Hex("#2C3858"),
                TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            iapTitle.rectTransform.anchorMin = new Vector2(0f, 1f); iapTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            iapTitle.rectTransform.pivot = new Vector2(0f, 1f); iapTitle.rectTransform.anchoredPosition = new Vector2(44f, -12f);
            iapTitle.rectTransform.sizeDelta = new Vector2(-60f, 22f);
            _primaryTexts.Add(iapTitle);

            _removeAdsDescText = UiFactory.AddTextWeighted(secIap, "Desc", LocalizationManager.T("removeAdsDesc"), 10.8f,
                GameConstants.Hex("#8694B2"), TextAlignmentOptions.Left, FontWeightKind.OutfitMedium);
            _removeAdsDescText.enableWordWrapping = true;
            _removeAdsDescText.rectTransform.anchorMin = new Vector2(0f, 1f); _removeAdsDescText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _removeAdsDescText.rectTransform.pivot = new Vector2(0f, 1f); _removeAdsDescText.rectTransform.anchoredPosition = new Vector2(44f, -34f);
            _removeAdsDescText.rectTransform.sizeDelta = new Vector2(-60f, 30f);
            _secondaryTexts.Add(_removeAdsDescText);

            _buyRemoveAdsBtn = UiFactory.AddPillButton(secIap, "BuyRemoveAdsBtn", "Loading...", GameConstants.Hex("#5266FC"), Color.white, 12.2f, out _buyRemoveAdsLabel);
            UiFactory.ApplyPillCap(_buyRemoveAdsBtn.GetComponent<Image>(), 34f);
            var buyRt = _buyRemoveAdsBtn.GetComponent<RectTransform>();
            buyRt.anchorMin = new Vector2(0f, 1f); buyRt.anchorMax = new Vector2(0.50f, 1f);
            buyRt.offsetMin = new Vector2(14f, -108f); buyRt.offsetMax = new Vector2(-5f, -74f);
            _buyRemoveAdsBtn.onClick.AddListener(() => _game.Billing.PurchaseRemoveAds());

            _restorePurchasesBtn = UiFactory.AddPillButton(secIap, "RestoreBtn", "Restore Purchases", GameConstants.Hex("#EDF1FA"), GameConstants.Hex("#2C3858"), 11.8f, out _restoreLabel);
            UiFactory.ApplyPillCap(_restorePurchasesBtn.GetComponent<Image>(), 34f);
            var resRt = _restorePurchasesBtn.GetComponent<RectTransform>();
            resRt.anchorMin = new Vector2(0.50f, 1f); resRt.anchorMax = new Vector2(1f, 1f);
            resRt.offsetMin = new Vector2(5f, -108f); resRt.offsetMax = new Vector2(-14f, -74f);
            UiFactory.AddBorderOverlay(resRt, ProceduralUiSprites.ThinPillBorder, GameConstants.Hex("#E2E8F5"), pillHeightDp: 34f);
            _restorePurchasesBtn.onClick.AddListener(() =>
            {
                _game.Billing.RestorePurchases((ok, msg) =>
                {
                    _modals.ShowToast(ok ? "Purchases restored!" : "No prior purchases found.");
                    Refresh();
                });
            });
            y -= (124f + cardGap);

            // CARD 5: Feedback & Help (Rate us, Write us, How to Play)
            var secFb = AddCard("FeedbackCard", y, rowH * 3f);
            ry = 0f;
            AddRateUsRow(secFb, ry, rowH);
            ry += rowH; AddDivider(secFb, ry);
            AddNavRow(secFb, "WriteRow", ry, rowH, "edit_3", LocalizationManager.T("writeUs"), out var writeVal, out _, () => _modals.ShowWriteUs());
            writeVal.text = "support@arrowgo.app";
            writeVal.fontSize = 11f;
            ry += rowH; AddDivider(secFb, ry);
            AddNavRow(secFb, "HelpRow", ry, rowH, "help_circle", LocalizationManager.T("howToPlay"), out var helpVal, out _, () => _modals.ShowHowToPlay());
            helpVal.text = "";
            y -= (rowH * 3f + cardGap);

            // CARD 6: Legal & Danger Zone (Privacy, Terms of Service [RESTORED!], Reset Progress w/ inline Clear Data!)
            var secLegal = AddCard("LegalCard", y, rowH * 3f);
            ry = 0f;
            AddNavRow(secLegal, "PrivacyRow", ry, rowH, "file_text", LocalizationManager.T("privacy"), out var privVal, out _, () => _modals.ShowPrivacy());
            privVal.text = "";
            ry += rowH; AddDivider(secLegal, ry);

            // RESTORED: Terms of Service row matching SettingsScreen.tsx:550-556
            AddSimpleRow(secLegal, "TermsRow", ry, rowH, "info", LocalizationManager.T("termsOfService"), () =>
            {
                _modals.ShowToast(LocalizationManager.T("termsNotice"));
            });
            ry += rowH; AddDivider(secLegal, ry);

            BuildResetProgressRow(secLegal, ry, rowH, dark);
            y -= (rowH * 3f + 22f);

            _content.sizeDelta = new Vector2(0f, Mathf.Abs(y));
            Refresh(instantToggles: true);
        }

        private void Build2ColLanguagePicker(RectTransform card, float topOffset, float height, bool dark)
        {
            var lp = UiFactory.CreateRect("LangPicker", card);
            lp.anchorMin = new Vector2(0f, 1f); lp.anchorMax = new Vector2(1f, 1f);
            lp.pivot = new Vector2(0.5f, 1f); lp.anchoredPosition = new Vector2(0f, -topOffset);
            lp.sizeDelta = new Vector2(0f, height);
            var lpBg = lp.gameObject.AddComponent<Image>();
            lpBg.color = dark ? GameConstants.Hex("#0F1523", 0.85f) : GameConstants.Hex("#EDF2FB");

            for (int i = 0; i < LocalizationManager.LanguageCodes.Length; i++)
            {
                string code = LocalizationManager.LanguageCodes[i];
                string label = LocalizationManager.LanguageLabels[i].Split(' ')[0];
                bool active = _game.Save.Data.settings.language == code;
                int col = i % 2;
                int row = i / 2;

                var chip = UiFactory.CreateRect($"LangOpt_{code}", lp);
                chip.anchorMin = new Vector2(col * 0.5f, 1f); chip.anchorMax = new Vector2((col + 1) * 0.5f, 1f);
                chip.pivot = new Vector2(0.5f, 1f);
                chip.offsetMin = new Vector2(col == 0 ? 12f : 4f, -row * 42f - 44f);
                chip.offsetMax = new Vector2(col == 1 ? -12f : -4f, -row * 42f - 8f);
                var cBg = UiFactory.AddRoundedImage(chip.gameObject, ProceduralUiSprites.Rounded16,
                    active ? (dark ? GameConstants.Hex("#1E293B") : Color.white) : (dark ? GameConstants.Hex("#151D2F", 0.8f) : new Color(1f, 1f, 1f, 0.65f)));
                if (active)
                    UiFactory.AddBorderOverlay(chip, ProceduralUiSprites.ThinCardBorder, GameConstants.Hex("#5266FC"));
                var btn = chip.gameObject.AddComponent<Button>();
                btn.targetGraphic = cBg;
                chip.gameObject.AddComponent<ButtonPressSpring>();
                btn.onClick.AddListener(() =>
                {
                    _game.Save.Data.settings.language = code;
                    _langOpen = false;
                    _game.ApplySettingsAndSave();
                    _modals.ShowToast($"{LocalizationManager.T("language")}: {label}");
                    RebuildPreservingScroll();
                });

                var lt = UiFactory.AddTextWeighted(chip, "Txt", label, 12.2f,
                    active ? GameConstants.Hex("#5266FC") : (dark ? GameConstants.Hex("#E2E8F0") : GameConstants.Hex("#3D4A6B")),
                    TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
                lt.rectTransform.anchorMin = new Vector2(0f, 0f); lt.rectTransform.anchorMax = new Vector2(0.84f, 1f);
                lt.rectTransform.offsetMin = new Vector2(12f, 0f); lt.rectTransform.offsetMax = Vector2.zero;
                if (active)
                {
                    var chk = UiFactory.AddSpriteIcon(chip, "Check", UiSpriteLibrary.Icon("check"), 14f, GameConstants.Hex("#5266FC"));
                    chk.rectTransform.anchorMin = new Vector2(1f, 0.5f); chk.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                    chk.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
                }
            }
        }

        private void Build2ColBoardThemePicker(RectTransform card, float topOffset, float height, bool dark)
        {
            var bp = UiFactory.CreateRect("BoardPicker", card);
            bp.anchorMin = new Vector2(0f, 1f); bp.anchorMax = new Vector2(1f, 1f);
            bp.pivot = new Vector2(0.5f, 1f); bp.anchoredPosition = new Vector2(0f, -topOffset);
            bp.sizeDelta = new Vector2(0f, height);
            var bpBg = bp.gameObject.AddComponent<Image>();
            bpBg.color = dark ? GameConstants.Hex("#0F1523", 0.85f) : GameConstants.Hex("#EDF2FB");

            for (int i = 0; i < _boardThemes.Length; i++)
            {
                var th = _boardThemes[i];
                int col = i % 2;
                int row = i / 2;
                bool sel = (_game.Save.Data.settings.boardThemeOverride ?? "") == th.id;

                var chip = UiFactory.CreateRect($"BT_{th.id}", bp);
                chip.anchorMin = new Vector2(col * 0.5f, 1f); chip.anchorMax = new Vector2((col + 1) * 0.5f, 1f);
                chip.pivot = new Vector2(0.5f, 1f);
                chip.offsetMin = new Vector2(col == 0 ? 12f : 4f, -row * 40f - 42f);
                chip.offsetMax = new Vector2(col == 1 ? -12f : -4f, -row * 40f - 8f);
                var cBg = UiFactory.AddRoundedImage(chip.gameObject, ProceduralUiSprites.Rounded16,
                    sel ? (dark ? GameConstants.Hex("#1E293B") : Color.white) : (dark ? GameConstants.Hex("#151D2F", 0.8f) : new Color(1f, 1f, 1f, 0.65f)));
                if (sel)
                    UiFactory.AddBorderOverlay(chip, ProceduralUiSprites.ThinCardBorder, GameConstants.Hex("#5266FC"));
                var cb = chip.gameObject.AddComponent<Button>();
                cb.targetGraphic = cBg;
                chip.gameObject.AddComponent<ButtonPressSpring>();
                cb.onClick.AddListener(() =>
                {
                    _game.Save.Data.settings.boardThemeOverride = th.id;
                    _boardOpen = false;
                    _game.ApplySettingsAndSave();
                    _modals.ShowToast($"{LocalizationManager.T("boardTheme")}: {th.label}");
                    RebuildPreservingScroll();
                });

                var dot = UiFactory.AddSpriteIcon(chip, "Dot", ProceduralUiSprites.Circle, 11f, GameConstants.Hex(th.hex));
                dot.rectTransform.anchorMin = new Vector2(0f, 0.5f); dot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                dot.rectTransform.anchoredPosition = new Vector2(14f, 0f);
                var ct = UiFactory.AddTextWeighted(chip, "Txt", th.label, 12f,
                    sel ? GameConstants.Hex("#5266FC") : (dark ? GameConstants.Hex("#E2E8F0") : GameConstants.Hex("#3D4A6B")),
                    TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
                ct.rectTransform.anchorMin = new Vector2(0f, 0f); ct.rectTransform.anchorMax = new Vector2(0.94f, 1f);
                ct.rectTransform.offsetMin = new Vector2(26f, 0f); ct.rectTransform.offsetMax = Vector2.zero;
            }
        }

        private void BuildResetProgressRow(RectTransform card, float topOffset, float height, bool dark)
        {
            var rt = UiFactory.CreateRect("ResetRow", card);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -topOffset);
            rt.sizeDelta = new Vector2(0f, height);

            Color rose = dark ? GameConstants.Hex("#FB7185") : GameConstants.Hex("#E11D48");
            var ic = UiFactory.AddSpriteIcon(rt, "Icon", UiSpriteLibrary.Icon("trash_2"), 18f, rose);
            ic.rectTransform.anchorMin = new Vector2(0f, 0.5f); ic.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            ic.rectTransform.anchoredPosition = new Vector2(24f, 0f);

            var lhs = UiFactory.AddTextWeighted(rt, "Lbl", LocalizationManager.T("resetProgress"), 14f, rose, TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            lhs.rectTransform.anchorMin = new Vector2(0f, 0f); lhs.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            lhs.rectTransform.offsetMin = new Vector2(44f, 0f); lhs.rectTransform.offsetMax = Vector2.zero;

            _clearDataBg = null;
            _clearDataLbl = null;
            if (!_resetOpen)
            {
                var clearBtn = UiFactory.AddPillButton(rt, "ClearDataBtn", LocalizationManager.T("clearData"),
                    dark ? GameConstants.Hex("#4C0519", 0.7f) : GameConstants.Hex("#FFF1F2"), rose, 11.5f, out _clearDataLbl, ProceduralUiSprites.Rounded16);
                _clearDataBg = clearBtn.GetComponent<Image>();
                var cRt = clearBtn.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(1f, 0.5f); cRt.anchorMax = new Vector2(1f, 0.5f);
                cRt.anchoredPosition = new Vector2(-56f, 0f); cRt.sizeDelta = new Vector2(84f, 28f);
                clearBtn.onClick.AddListener(() => { _resetOpen = true; RebuildPreservingScroll(); });
            }
            else
            {
                var cancel = UiFactory.AddPillButton(rt, "CancelReset", LocalizationManager.T("cancel"),
                    dark ? GameConstants.Hex("#334155") : GameConstants.Hex("#E5E7EB"),
                    dark ? Color.white : GameConstants.Hex("#374151"), 11f, out _, ProceduralUiSprites.Rounded16);
                var cRt = cancel.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(1f, 0.5f); cRt.anchorMax = new Vector2(1f, 0.5f);
                cRt.anchoredPosition = new Vector2(-132f, 0f); cRt.sizeDelta = new Vector2(62f, 28f);
                cancel.onClick.AddListener(() => { _resetOpen = false; RebuildPreservingScroll(); });

                var confirm = UiFactory.AddPillButton(rt, "ConfirmReset", "Confirm",
                    GameConstants.Hex("#E11D48"), Color.white, 11f, out _, ProceduralUiSprites.Rounded16);
                var cfRt = confirm.GetComponent<RectTransform>();
                cfRt.anchorMin = new Vector2(1f, 0.5f); cfRt.anchorMax = new Vector2(1f, 0.5f);
                cfRt.anchoredPosition = new Vector2(-54f, 0f); cfRt.sizeDelta = new Vector2(80f, 28f);
                confirm.onClick.AddListener(() =>
                {
                    _game.Save.ResetGameplayProgressOnly();
                    _resetOpen = false;
                    _game.ApplySettingsAndSave();
                    _modals.ShowToast(LocalizationManager.T("progressResetDone"));
                    RebuildPreservingScroll();
                });
            }
        }

        private void RebuildPreservingScroll()
        {
            float pos = _scroll != null ? _scroll.verticalNormalizedPosition : 1f;
            BuildDynamicContent();
            if (_scroll != null) _scroll.verticalNormalizedPosition = pos;
        }

        public void SetScrollNormalized(float yNorm)
        {
            if (_scroll != null)
            {
                _scroll.StopMovement();
                _scroll.verticalNormalizedPosition = Mathf.Clamp01(yNorm);
            }
        }

        public void Refresh() => Refresh(instantToggles: false);

        public void Refresh(bool instantToggles)
        {
            if (_game == null || _game.Save == null || _content == null) return;
            var s = _game.Save.Data.settings;
            var pal = ThemeStyleHelper.GetPalette(s.darkMode);

            if (_bgImage != null) _bgImage.color = pal.screenBg;
            if (_headerTitle != null) _headerTitle.text = LocalizationManager.T("settings");

            Color cardBg = s.darkMode ? GameConstants.Hex("#151D2F") : GameConstants.Hex("#F8FAFF");
            Color brdCol = s.darkMode ? GameConstants.Hex("#26324B") : GameConstants.Hex("#E5EBF7");
            Color divCol = s.darkMode ? GameConstants.Hex("#1F2A40") : GameConstants.Hex("#EDF1F9");
            Color textPri = s.darkMode ? GameConstants.Hex("#F8FAFC") : GameConstants.Hex("#2C3858");
            Color textSec = s.darkMode ? GameConstants.Hex("#94A3B8") : GameConstants.Hex("#8A98B4");
            Color iconCol = s.darkMode ? GameConstants.Hex("#94A3B8") : GameConstants.Hex("#425070");

            foreach (var c in _cardBgs) c.color = cardBg;
            foreach (var br in _cardBorders) br.color = brdCol;
            foreach (var d in _dividers) d.color = divCol;
            foreach (var ic in _rowIcons) ic.color = iconCol;
            foreach (var t in _primaryTexts) t.color = textPri;
            foreach (var t in _secondaryTexts) t.color = textSec;

            if (_langValueText != null)
            {
                int lIdx = Array.IndexOf(LocalizationManager.LanguageCodes, s.language);
                _langValueText.text = lIdx >= 0 ? LocalizationManager.LanguageLabels[lIdx].Split(' ')[0] : "English";
            }

            _vibToggle?.SetState(s.hapticsEnabled, s.darkMode, instantToggles);
            _soundToggle?.SetState(s.soundEnabled, s.darkMode, instantToggles);
            _darkToggle?.SetState(s.darkMode, s.darkMode, instantToggles);
            _trajToggle?.SetState(s.showTrajectory, s.darkMode, instantToggles);

            string[] descs =
            {
                "Classic: Clean minimalist arrows",
                "Palette: Distinct vibrant color per arrow",
                "Multi-Color: Flowing rainbow gradient arrows"
            };
            if (_arrowThemeSub != null) _arrowThemeSub.text = descs[Mathf.Clamp(s.arrowTheme, 0, 2)];

            for (int i = 0; i < 3; i++)
            {
                bool active = s.arrowTheme == i;
                if (_arrowThemeBgs[i] != null)
                    _arrowThemeBgs[i].color = active ? pal.accentBlue : (s.darkMode ? GameConstants.Hex("#1E293B") : Color.white);
                if (_arrowThemeBorders[i] != null)
                    _arrowThemeBorders[i].color = active ? pal.accentBlue : (s.darkMode ? GameConstants.Hex("#334155") : GameConstants.Hex("#D8E1F0"));
                if (_arrowThemeLabels[i] != null)
                    _arrowThemeLabels[i].color = active ? Color.white : (s.darkMode ? GameConstants.Hex("#E2E8F0") : GameConstants.Hex("#425070"));
            }
            if (_classicDot != null)
                _classicDot.color = s.arrowTheme == 0 ? Color.white : (s.darkMode ? Color.white : GameConstants.Hex("#1E293B"));

            if (_boardThemeValueText != null)
            {
                string cur = s.boardThemeOverride ?? "";
                _boardThemeValueText.text = string.IsNullOrEmpty(cur) ? "Auto Rotate" : char.ToUpper(cur[0]) + cur.Substring(1);
            }

            int savedRating = _game.Save.Data.userRating;
            string[] ratingEmojis = { "sad", "confused", "neutral", "happy", "star_struck" };
            if (_ratePreviewEmojiA != null && _ratePreviewEmojiB != null && _ratePreviewArrow != null)
            {
                if (savedRating >= 1 && savedRating <= 5)
                {
                    _ratePreviewEmojiA.sprite = UiSpriteLibrary.Emoji(ratingEmojis[savedRating - 1]);
                    _ratePreviewEmojiB.gameObject.SetActive(false);
                    _ratePreviewArrow.text = $"{savedRating}/5";
                }
                else
                {
                    _ratePreviewEmojiA.sprite = UiSpriteLibrary.Emoji("sad");
                    _ratePreviewEmojiB.sprite = UiSpriteLibrary.Emoji("star_struck");
                    _ratePreviewEmojiB.gameObject.SetActive(true);
                    _ratePreviewArrow.text = "→";
                }
            }

            if (_restorePurchasesBtn != null)
            {
                _restorePurchasesBtn.GetComponent<Image>().color = s.darkMode ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#EDF1FA");
                var rb = _restorePurchasesBtn.transform.Find("Border")?.GetComponent<Image>();
                if (rb != null) rb.color = brdCol;
                _restoreLabel.color = textPri;
                _restoreLabel.text = LocalizationManager.T("restorePurchases");
            }
            if (_clearDataBg != null && _clearDataLbl != null)
            {
                Color roseCol = s.darkMode ? GameConstants.Hex("#FB7185") : GameConstants.Hex("#E11D48");
                _clearDataBg.color = s.darkMode ? GameConstants.Hex("#4C0519", 0.7f) : GameConstants.Hex("#FFF1F2");
                _clearDataLbl.color = roseCol;
            }
            var resetLbl = _content.Find("LegalCard/ResetRow/Lbl")?.GetComponent<TMP_Text>();
            if (resetLbl != null) resetLbl.color = s.darkMode ? GameConstants.Hex("#FB7185") : GameConstants.Hex("#E11D48");
            var resetIc = _content.Find("LegalCard/ResetRow/Icon")?.GetComponent<Image>();
            if (resetIc != null) resetIc.color = s.darkMode ? GameConstants.Hex("#FB7185") : GameConstants.Hex("#E11D48");

            if (_buyRemoveAdsBtn != null)
            {
                var state = _game.Billing.CurrentState;
                var img = _buyRemoveAdsBtn.GetComponent<Image>();
                img.sprite = ProceduralUiSprites.Pill;
                switch (state)
                {
                    case PurchaseUiState.Owned:
                        _buyRemoveAdsBtn.interactable = false;
                        img.color = pal.emeraldGreen;
                        _buyRemoveAdsLabel.text = "Purchased ✓";
                        break;
                    case PurchaseUiState.Purchasing:
                        _buyRemoveAdsBtn.interactable = false;
                        img.color = pal.accentBlueDark;
                        _buyRemoveAdsLabel.text = "Processing...";
                        break;
                    case PurchaseUiState.Available:
                        _buyRemoveAdsBtn.interactable = true;
                        img.color = pal.accentBlue;
                        string price = _game.Billing.LocalizedPrice;
                        _buyRemoveAdsLabel.text = string.IsNullOrEmpty(price) ? "Remove Ads" : $"Buy  {price}";
                        break;
                    case PurchaseUiState.Connecting:
                        _buyRemoveAdsBtn.interactable = false;
                        img.color = s.darkMode ? GameConstants.Hex("#475569") : GameConstants.Hex("#8A98B4");
                        _buyRemoveAdsLabel.text = "Connecting...";
                        break;
                    default:
                        _buyRemoveAdsBtn.interactable = true;
                        img.color = s.darkMode ? GameConstants.Hex("#475569") : GameConstants.Hex("#8A98B4");
                        _buyRemoveAdsLabel.text = "Store Unavailable";
                        break;
                }
            }
        }

        private RectTransform AddCard(string name, float topY, float height)
        {
            var rt = UiFactory.CreateRect(name, _content);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topY);
            rt.sizeDelta = new Vector2(-32f, height);

            var bg = UiFactory.AddRoundedImage(rt.gameObject, ProceduralUiSprites.Rounded16, GameConstants.Hex("#F8FAFF"));
            _cardBgs.Add(bg);
            var brd = UiFactory.AddBorderOverlay(rt, ProceduralUiSprites.ThinCardBorder, GameConstants.Hex("#E5EBF7"));
            _cardBorders.Add(brd);
            return rt;
        }

        private void AddDivider(RectTransform card, float topY)
        {
            var d = UiFactory.CreateRect("Div", card);
            d.anchorMin = new Vector2(0f, 1f); d.anchorMax = new Vector2(1f, 1f);
            d.pivot = new Vector2(0.5f, 1f); d.anchoredPosition = new Vector2(0f, -topY);
            d.sizeDelta = new Vector2(-28f, 1f);
            var img = d.gameObject.AddComponent<Image>();
            img.color = GameConstants.Hex("#EDF1F9");
            img.raycastTarget = false;
            _dividers.Add(img);
        }

        private void AddNavRow(RectTransform card, string name, float topOffset, float height, string iconName, string title,
            out TMP_Text valueText, out Image chevron, Action onClick)
        {
            var rt = UiFactory.CreateRect(name, card);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -topOffset);
            rt.sizeDelta = new Vector2(0f, height);
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            var btn = rt.gameObject.AddComponent<Button>(); btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            rt.gameObject.AddComponent<ButtonPressSpring>().pressedScale = 0.985f;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var ic = UiFactory.AddSpriteIcon(rt, "Icon", UiSpriteLibrary.Icon(iconName), 18f, GameConstants.Hex("#425070"));
            ic.rectTransform.anchorMin = new Vector2(0f, 0.5f); ic.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            ic.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            _rowIcons.Add(ic);

            var lhs = UiFactory.AddTextWeighted(rt, "Lbl", title, 14f, GameConstants.Hex("#2C3858"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            lhs.rectTransform.anchorMin = new Vector2(0f, 0f); lhs.rectTransform.anchorMax = new Vector2(0.60f, 1f);
            lhs.rectTransform.offsetMin = new Vector2(44f, 0f); lhs.rectTransform.offsetMax = Vector2.zero;
            _primaryTexts.Add(lhs);

            valueText = UiFactory.AddTextWeighted(rt, "Val", "", 12.6f, GameConstants.Hex("#8A98B4"), TextAlignmentOptions.Right, FontWeightKind.OutfitSemiBold);
            valueText.rectTransform.anchorMin = new Vector2(0.45f, 0f); valueText.rectTransform.anchorMax = new Vector2(1f, 1f);
            valueText.rectTransform.offsetMin = Vector2.zero; valueText.rectTransform.offsetMax = new Vector2(-32f, 0f);
            _secondaryTexts.Add(valueText);

            chevron = UiFactory.AddSpriteIcon(rt, "Chevron", UiSpriteLibrary.Icon("chevron_right"), 14f, GameConstants.Hex("#8694B2"));
            chevron.rectTransform.anchorMin = new Vector2(1f, 0.5f); chevron.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            chevron.rectTransform.anchoredPosition = new Vector2(-18f, 0f);
            _rowIcons.Add(chevron);
        }

        private void AddSimpleRow(RectTransform card, string name, float topOffset, float height, string iconName, string title, Action onClick)
        {
            var rt = UiFactory.CreateRect(name, card);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -topOffset);
            rt.sizeDelta = new Vector2(0f, height);
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            var btn = rt.gameObject.AddComponent<Button>(); btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            rt.gameObject.AddComponent<ButtonPressSpring>().pressedScale = 0.985f;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var ic = UiFactory.AddSpriteIcon(rt, "Icon", UiSpriteLibrary.Icon(iconName), 18f, GameConstants.Hex("#425070"));
            ic.rectTransform.anchorMin = new Vector2(0f, 0.5f); ic.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            ic.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            _rowIcons.Add(ic);

            var lhs = UiFactory.AddTextWeighted(rt, "Lbl", title, 14f, GameConstants.Hex("#2C3858"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            lhs.rectTransform.anchorMin = new Vector2(0f, 0f); lhs.rectTransform.anchorMax = new Vector2(0.95f, 1f);
            lhs.rectTransform.offsetMin = new Vector2(44f, 0f); lhs.rectTransform.offsetMax = Vector2.zero;
            _primaryTexts.Add(lhs);
        }

        private void AddRateUsRow(RectTransform card, float topOffset, float height)
        {
            var rt = UiFactory.CreateRect("RateRow", card);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -topOffset);
            rt.sizeDelta = new Vector2(0f, height);
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            var btn = rt.gameObject.AddComponent<Button>(); btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            rt.gameObject.AddComponent<ButtonPressSpring>().pressedScale = 0.985f;
            btn.onClick.AddListener(() => _modals.ShowRateUs());

            var ic = UiFactory.AddSpriteIcon(rt, "Icon", UiSpriteLibrary.Icon("star"), 18f, GameConstants.Hex("#425070"));
            ic.rectTransform.anchorMin = new Vector2(0f, 0.5f); ic.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            ic.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            _rowIcons.Add(ic);

            var lhs = UiFactory.AddTextWeighted(rt, "Lbl", LocalizationManager.T("rateUs"), 14f, GameConstants.Hex("#2C3858"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            lhs.rectTransform.anchorMin = new Vector2(0f, 0f); lhs.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            lhs.rectTransform.offsetMin = new Vector2(44f, 0f); lhs.rectTransform.offsetMax = Vector2.zero;
            _primaryTexts.Add(lhs);

            _ratePreviewEmojiA = UiFactory.AddEmojiImage(rt, "EmojiA", "sad", 16f);
            _ratePreviewEmojiA.rectTransform.anchorMin = new Vector2(1f, 0.5f); _ratePreviewEmojiA.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _ratePreviewEmojiA.rectTransform.anchoredPosition = new Vector2(-78f, 0f);

            _ratePreviewArrow = UiFactory.AddTextWeighted(rt, "Arrow", "→", 11f, GameConstants.Hex("#8A98B4"), TextAlignmentOptions.Center, FontWeightKind.OutfitBold);
            _ratePreviewArrow.rectTransform.anchorMin = new Vector2(1f, 0.5f); _ratePreviewArrow.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _ratePreviewArrow.rectTransform.anchoredPosition = new Vector2(-58f, 0f);
            _ratePreviewArrow.rectTransform.sizeDelta = new Vector2(28f, 20f);
            _secondaryTexts.Add(_ratePreviewArrow);

            _ratePreviewEmojiB = UiFactory.AddEmojiImage(rt, "EmojiB", "star_struck", 16f);
            _ratePreviewEmojiB.rectTransform.anchorMin = new Vector2(1f, 0.5f); _ratePreviewEmojiB.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _ratePreviewEmojiB.rectTransform.anchoredPosition = new Vector2(-39f, 0f);

            var chev = UiFactory.AddSpriteIcon(rt, "Chevron", UiSpriteLibrary.Icon("chevron_right"), 14f, GameConstants.Hex("#8694B2"));
            chev.rectTransform.anchorMin = new Vector2(1f, 0.5f); chev.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            chev.rectTransform.anchoredPosition = new Vector2(-18f, 0f);
            _rowIcons.Add(chev);
        }

        private void AddToggleRow(RectTransform card, string name, float topOffset, float height, string iconName, string title, out AnimatedToggleSwitch sw, Action onToggle)
        {
            var rt = UiFactory.CreateRect(name, card);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -topOffset);
            rt.sizeDelta = new Vector2(0f, height);

            var ic = UiFactory.AddSpriteIcon(rt, "Icon", UiSpriteLibrary.Icon(iconName), 18f, GameConstants.Hex("#425070"));
            ic.rectTransform.anchorMin = new Vector2(0f, 0.5f); ic.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            ic.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            _rowIcons.Add(ic);

            var lhs = UiFactory.AddTextWeighted(rt, "Lbl", title, 14f, GameConstants.Hex("#2C3858"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            lhs.rectTransform.anchorMin = new Vector2(0f, 0f); lhs.rectTransform.anchorMax = new Vector2(0.75f, 1f);
            lhs.rectTransform.offsetMin = new Vector2(44f, 0f); lhs.rectTransform.offsetMax = Vector2.zero;
            _primaryTexts.Add(lhs);

            sw = AnimatedToggleSwitch.Create(rt, "Toggle", onToggle);
            var sRt = sw.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1f, 0.5f); sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.anchoredPosition = new Vector2(-38f, 0f);
        }

        private void AddToggleRowWithSub(RectTransform card, string name, float topOffset, float height, string iconName, string title, string sub, out AnimatedToggleSwitch sw, Action onToggle)
        {
            var rt = UiFactory.CreateRect(name, card);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -topOffset);
            rt.sizeDelta = new Vector2(0f, height);

            var ic = UiFactory.AddSpriteIcon(rt, "Icon", UiSpriteLibrary.Icon(iconName), 18f, GameConstants.Hex("#425070"));
            ic.rectTransform.anchorMin = new Vector2(0f, 0.5f); ic.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            ic.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            _rowIcons.Add(ic);

            var lhs = UiFactory.AddTextWeighted(rt, "Lbl", title, 14f, GameConstants.Hex("#2C3858"), TextAlignmentOptions.Left, FontWeightKind.OutfitBold);
            lhs.rectTransform.anchorMin = new Vector2(0f, 0.46f); lhs.rectTransform.anchorMax = new Vector2(0.74f, 0.88f);
            lhs.rectTransform.offsetMin = new Vector2(44f, 0f); lhs.rectTransform.offsetMax = Vector2.zero;
            _primaryTexts.Add(lhs);

            var subTxt = UiFactory.AddTextWeighted(rt, "Sub", sub, 10.8f, GameConstants.Hex("#8694B2"), TextAlignmentOptions.Left, FontWeightKind.OutfitMedium);
            subTxt.rectTransform.anchorMin = new Vector2(0f, 0.14f); subTxt.rectTransform.anchorMax = new Vector2(0.74f, 0.48f);
            subTxt.rectTransform.offsetMin = new Vector2(44f, 0f); subTxt.rectTransform.offsetMax = Vector2.zero;
            _secondaryTexts.Add(subTxt);

            sw = AnimatedToggleSwitch.Create(rt, "Toggle", onToggle);
            var sRt = sw.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1f, 0.5f); sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.anchoredPosition = new Vector2(-38f, 0f);
        }
    }
}

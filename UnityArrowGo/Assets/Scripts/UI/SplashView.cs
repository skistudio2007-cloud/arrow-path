using System;
using ArrowGo.Audio;
using ArrowGo.Core;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ArrowGo.UI
{
    /// <summary>
    /// Native Unity 1:1 recreation of original SplashScreen.tsx:
    /// - Radial backdrop + soft ambient glow blooms (no dots!)
    /// - Floating frosted white rounded card with 3 crisp Image-based escaping arrows rendered directly ABOVE card
    /// - Exact letter-by-letter spring reveal of "A R R O W" (Cinzel SemiBold)
    /// - "— PATH PUZZLE —" + "150 PUZZLES ACROSS 3,000 LEVELS"
    /// - Sweeping indigo laser capsule loading bar
    /// - Exact 2080ms timing sequence (780ms arrange + sound, 1150ms settle, 1700ms outro, 2080ms complete)
    /// </summary>
    public sealed class SplashView : MonoBehaviour
    {
        private CanvasGroup _canvasGroup;
        private Image _backdrop;
        private Image _centerGlow;
        private Image _blueBloom;
        private RectTransform _cardRt;
        private Image _cardImg;
        private Image _cardShadow;
        private Image _cardPulseGlow;

        private struct SplashArrowRef
        {
            public RectTransform rt;
            public CanvasGroup cg;
            public Image shaft;
            public Image head;
            public Vector2 basePos;
            public Vector2 dir;
            public float delay;
            public float dur;
            public float travel;
            public bool isAccent;
        }

        private readonly SplashArrowRef[] _arrows = new SplashArrowRef[3];
        private readonly TMP_Text[] _letters = new TMP_Text[5];
        private RectTransform _pathPuzzleRow;
        private CanvasGroup _pathPuzzleGroup;
        private Image _ppLineL;
        private Image _ppLineR;
        private TMP_Text _ppTxt;
        private TMP_Text _taglineText;
        private RectTransform _laserTrackRt;
        private Image _laserTrackImg;
        private CanvasGroup _laserGroup;
        private RectTransform _laserSweepRt;
        private Image _laserSweepImg;

        private bool _isDarkMode;
        private float _elapsed;
        private bool _arrangedPlayed;
        private bool _completed;
        private Action _onDone;
        private AudioHapticsManager _audio;

        public void BuildAndStart(
            Transform uiParent,
            bool isDarkMode,
            AudioHapticsManager audioMgr,
            Action onDone)
        {
            _isDarkMode = isDarkMode;
            _audio = audioMgr;
            _onDone = onDone;

            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            var rt = gameObject.AddComponent<RectTransform>();
            rt.SetParent(uiParent, false);
            UiFactory.StretchFill(rt);

            _backdrop = gameObject.AddComponent<Image>();

            var centerGlow = UiFactory.CreateRect("AmbientCenterGlow", rt);
            centerGlow.anchorMin = new Vector2(0.5f, 0.5f);
            centerGlow.anchorMax = new Vector2(0.5f, 0.5f);
            centerGlow.anchoredPosition = new Vector2(0f, 18f);
            centerGlow.sizeDelta = new Vector2(560f, 560f);
            _centerGlow = centerGlow.gameObject.AddComponent<Image>();
            _centerGlow.sprite = UiSpriteLibrary.UiSprite("soft_radial_glow") ?? ProceduralUiSprites.Circle;
            _centerGlow.raycastTarget = false;

            var blueBloom = UiFactory.CreateRect("AmbientBlueBloom", rt);
            blueBloom.anchorMin = new Vector2(0.5f, 0.5f);
            blueBloom.anchorMax = new Vector2(0.5f, 0.5f);
            blueBloom.sizeDelta = new Vector2(400f, 400f);
            _blueBloom = blueBloom.gameObject.AddComponent<Image>();
            _blueBloom.sprite = UiSpriteLibrary.UiSprite("soft_radial_glow") ?? ProceduralUiSprites.Circle;
            _blueBloom.raycastTarget = false;

            // Floating rounded board card shadow + card
            var cardContainer = UiFactory.CreateRect("SplashCardContainer", rt);
            cardContainer.anchorMin = new Vector2(0.5f, 0.5f);
            cardContainer.anchorMax = new Vector2(0.5f, 0.5f);
            cardContainer.anchoredPosition = new Vector2(0f, 36f);
            cardContainer.sizeDelta = new Vector2(180f, 146f);
            _cardRt = cardContainer;

            var shRt = UiFactory.CreateRect("CardShadow", cardContainer);
            shRt.anchorMin = Vector2.zero; shRt.anchorMax = Vector2.one;
            shRt.offsetMin = new Vector2(-24f, -30f); shRt.offsetMax = new Vector2(24f, 18f);
            _cardShadow = shRt.gameObject.AddComponent<Image>();
            _cardShadow.sprite = UiSpriteLibrary.UiSprite("soft_shadow_card") ?? ProceduralUiSprites.Rounded24;
            _cardShadow.type = Image.Type.Sliced;
            _cardShadow.raycastTarget = false;

            var cardBgRt = UiFactory.CreateRect("CardSurface", cardContainer);
            UiFactory.StretchFill(cardBgRt);
            _cardImg = cardBgRt.gameObject.AddComponent<Image>();
            _cardImg.sprite = ProceduralUiSprites.Rounded24;
            _cardImg.type = Image.Type.Sliced;
            _cardImg.raycastTarget = false;

            var innerGlowRt = UiFactory.CreateRect("CardInnerGlow", cardContainer);
            innerGlowRt.anchorMin = new Vector2(0.5f, 0.5f);
            innerGlowRt.anchorMax = new Vector2(0.5f, 0.5f);
            innerGlowRt.sizeDelta = new Vector2(140f, 110f);
            _cardPulseGlow = innerGlowRt.gameObject.AddComponent<Image>();
            _cardPulseGlow.sprite = UiSpriteLibrary.UiSprite("soft_radial_glow") ?? ProceduralUiSprites.Circle;
            _cardPulseGlow.raycastTarget = false;

            // 3 Crisp Image-based Escaping Arrows directly ABOVE CardSurface (100% bulletproof across all GPUs!)
            // 1: Facing UP from (0,0) -> (0,44)
            _arrows[0] = CreateSplashArrow(cardContainer, "ArrowUp", new Vector2(0f, 20f), 90f, 42f, Vector2.up, 0.16f, 0.54f, 155f, false);
            // 2: Facing RIGHT from (0,0) -> (48,0)
            _arrows[1] = CreateSplashArrow(cardContainer, "ArrowRight", new Vector2(22f, 0f), 0f, 44f, Vector2.right, 0.34f, 0.54f, 165f, false);
            // 3: Indigo follower RIGHT from (-46,0) -> (-2,0)
            _arrows[2] = CreateSplashArrow(cardContainer, "ArrowAccent", new Vector2(-24f, 0f), 0f, 42f, Vector2.right, 0.50f, 0.58f, 205f, true);

            // Letter-by-letter "A R R O W" spring reveal
            string[] chars = { "A", "R", "R", "O", "W" };
            var lettersRow = UiFactory.CreateRect("ArrowLettersRow", rt);
            lettersRow.anchorMin = new Vector2(0.5f, 0.5f);
            lettersRow.anchorMax = new Vector2(0.5f, 0.5f);
            lettersRow.anchoredPosition = new Vector2(0f, 12f);
            lettersRow.sizeDelta = new Vector2(340f, 64f);

            var cinzel = UiSpriteLibrary.GetFont(FontWeightKind.CinzelSemiBold);
            float[] xOffsets = { -96f, -48f, 0f, 48f, 96f };
            for (int i = 0; i < 5; i++)
            {
                var lRt = UiFactory.CreateRect($"Letter_{i}", lettersRow);
                lRt.anchorMin = new Vector2(0.5f, 0.5f);
                lRt.anchorMax = new Vector2(0.5f, 0.5f);
                lRt.anchoredPosition = new Vector2(xOffsets[i], -18f);
                lRt.sizeDelta = new Vector2(56f, 60f);
                var txt = lRt.gameObject.AddComponent<TextMeshProUGUI>();
                if (cinzel != null) txt.font = cinzel;
                txt.text = chars[i];
                txt.fontSize = 44f;
                txt.alignment = TextAlignmentOptions.Center;
                txt.alpha = 0f;
                txt.raycastTarget = false;
                _letters[i] = txt;
            }

            // "— PATH PUZZLE —"
            _pathPuzzleRow = UiFactory.CreateRect("PathPuzzleRow", rt);
            _pathPuzzleRow.anchorMin = new Vector2(0.5f, 0.5f);
            _pathPuzzleRow.anchorMax = new Vector2(0.5f, 0.5f);
            _pathPuzzleRow.anchoredPosition = new Vector2(0f, -28f);
            _pathPuzzleRow.sizeDelta = new Vector2(260f, 22f);
            _pathPuzzleGroup = _pathPuzzleRow.gameObject.AddComponent<CanvasGroup>();
            _pathPuzzleGroup.alpha = 0f;

            _ppLineL = AddHairline(_pathPuzzleRow, -84f);
            _ppLineR = AddHairline(_pathPuzzleRow, 84f);
            _ppTxt = UiFactory.AddTextWeighted(_pathPuzzleRow, "PathPuzzleTxt", "PATH PUZZLE", 11f,
                GameConstants.Hex("#475569"), TextAlignmentOptions.Center, FontWeightKind.OutfitMedium);
            _ppTxt.characterSpacing = 12f;
            UiFactory.StretchFill(_ppTxt.rectTransform);

            _taglineText = UiFactory.AddTextWeighted(rt, "Tagline", "150 PUZZLES ACROSS 3,000 LEVELS", 10f,
                GameConstants.Hex("#818EA8"), TextAlignmentOptions.Center, FontWeightKind.OutfitSemiBold);
            _taglineText.characterSpacing = 4f;
            _taglineText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _taglineText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _taglineText.rectTransform.anchoredPosition = new Vector2(0f, -66f);
            _taglineText.rectTransform.sizeDelta = new Vector2(320f, 22f);
            _taglineText.alpha = 0f;

            _laserTrackRt = UiFactory.CreateRect("LaserBarTrack", rt);
            _laserTrackRt.anchorMin = new Vector2(0.5f, 0.5f);
            _laserTrackRt.anchorMax = new Vector2(0.5f, 0.5f);
            _laserTrackRt.anchoredPosition = new Vector2(0f, -96f);
            _laserTrackRt.sizeDelta = new Vector2(0f, 4f);
            _laserGroup = _laserTrackRt.gameObject.AddComponent<CanvasGroup>();
            _laserGroup.alpha = 0f;
            _laserTrackImg = _laserTrackRt.gameObject.AddComponent<Image>();
            _laserTrackImg.sprite = ProceduralUiSprites.Pill;
            _laserTrackImg.type = Image.Type.Sliced;
            _laserTrackRt.gameObject.AddComponent<RectMask2D>();

            _laserSweepRt = UiFactory.CreateRect("LaserSweep", _laserTrackRt);
            _laserSweepRt.anchorMin = new Vector2(0.5f, 0.5f);
            _laserSweepRt.anchorMax = new Vector2(0.5f, 0.5f);
            _laserSweepRt.sizeDelta = new Vector2(64f, 4f);
            _laserSweepImg = _laserSweepRt.gameObject.AddComponent<Image>();
            _laserSweepImg.sprite = UiSpriteLibrary.UiSprite("splash_laser_shimmer") ?? ProceduralUiSprites.Pill;

            ApplyTheme(isDarkMode);
            ApplyFrameState();
        }

        private static SplashArrowRef CreateSplashArrow(
            Transform parent, string name, Vector2 centerPos, float rotDeg, float length,
            Vector2 dir, float delay, float dur, float travel, bool isAccent)
        {
            var rt = UiFactory.CreateRect(name, parent);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centerPos;
            rt.sizeDelta = new Vector2(length, 20f);
            rt.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
            var cg = rt.gameObject.AddComponent<CanvasGroup>();

            var shaftRt = UiFactory.CreateRect("Shaft", rt);
            shaftRt.anchorMin = new Vector2(0f, 0.5f);
            shaftRt.anchorMax = new Vector2(1f, 0.5f);
            shaftRt.offsetMin = new Vector2(2f, -2.25f);
            shaftRt.offsetMax = new Vector2(-10f, 2.25f);
            var shaftImg = shaftRt.gameObject.AddComponent<Image>();
            shaftImg.sprite = null;
            shaftImg.raycastTarget = false;

            var capRt = UiFactory.CreateRect("Cap", shaftRt);
            capRt.anchorMin = new Vector2(0f, 0.5f);
            capRt.anchorMax = new Vector2(0f, 0.5f);
            capRt.anchoredPosition = Vector2.zero;
            capRt.sizeDelta = new Vector2(4.5f, 4.5f);
            var capImg = capRt.gameObject.AddComponent<Image>();
            capImg.sprite = ProceduralUiSprites.Circle;
            capImg.raycastTarget = false;

            var headRt = UiFactory.CreateRect("Head", rt);
            headRt.anchorMin = new Vector2(1f, 0.5f);
            headRt.anchorMax = new Vector2(1f, 0.5f);
            headRt.anchoredPosition = new Vector2(-4f, 0f);
            headRt.sizeDelta = new Vector2(18f, 18f);
            var headImg = headRt.gameObject.AddComponent<Image>();
            headImg.sprite = ProceduralUiSprites.ArrowHeadRight;
            headImg.preserveAspect = true;
            headImg.raycastTarget = false;

            return new SplashArrowRef
            {
                rt = rt, cg = cg, shaft = shaftImg, head = headImg,
                basePos = centerPos, dir = dir, delay = delay, dur = dur, travel = travel, isAccent = isAccent
            };
        }

        private static Image AddHairline(Transform parent, float x)
        {
            var rt = UiFactory.CreateRect("Line", parent);
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f); rt.sizeDelta = new Vector2(18f, 1.2f);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        public void ApplyTheme(bool dark)
        {
            _isDarkMode = dark;
            _backdrop.color = dark ? GameConstants.Hex("#080B12") : GameConstants.Hex("#EEF4FC");
            _centerGlow.color = dark ? GameConstants.Hex("#1E293B", 0.65f) : Color.white;
            _blueBloom.color = dark ? GameConstants.Hex("#1E3A8A", 0.25f) : GameConstants.Hex("#DBEAFE", 0.55f);
            _cardShadow.color = dark ? new Color(0f, 0f, 0f, 0.55f) : GameConstants.Hex("#3B82F6", 0.24f);
            _cardImg.color = dark ? GameConstants.Hex("#1E293B", 0.92f) : GameConstants.Hex("#FFFFFF", 0.98f);
            _cardPulseGlow.color = dark ? GameConstants.Hex("#1E3A8A", 0.35f) : GameConstants.Hex("#EFF6FF", 0.80f);

            Color mainCol = dark ? GameConstants.Hex("#F8FAFC") : GameConstants.Hex("#0F172A");
            Color accCol = dark ? GameConstants.Hex("#818CF8") : GameConstants.Hex("#4F46E5");
            for (int i = 0; i < _arrows.Length; i++)
            {
                Color c = _arrows[i].isAccent ? accCol : mainCol;
                _arrows[i].shaft.color = c;
                _arrows[i].head.color = c;
                var cap = _arrows[i].shaft.transform.Find("Cap")?.GetComponent<Image>();
                if (cap != null) cap.color = c;
            }
            for (int i = 0; i < _letters.Length; i++)
                _letters[i].color = dark ? Color.white : GameConstants.Hex("#0F172A");

            Color lineCol = dark ? GameConstants.Hex("#475569") : GameConstants.Hex("#94A3B8");
            _ppLineL.color = lineCol;
            _ppLineR.color = lineCol;
            _ppTxt.color = dark ? GameConstants.Hex("#94A3B8") : GameConstants.Hex("#475569");
            _laserTrackImg.color = dark ? GameConstants.Hex("#1E293B") : GameConstants.Hex("#E2E8F5");
            _laserSweepImg.color = accCol;
        }

        public void ForceElapsedForCapture(float sec)
        {
            _elapsed = sec;
            ApplyFrameState();
        }

        private void Update()
        {
            if (_completed) return;
            _elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            ApplyFrameState();

            if (_elapsed >= 0.78f && !_arrangedPlayed)
            {
                _arrangedPlayed = true;
                _audio?.PlaySfx(SfxType.Arrange, 0.80f);
            }

            if (_elapsed >= 2.08f)
            {
                _completed = true;
                gameObject.SetActive(false);
                _onDone?.Invoke();
            }
        }

        private void ApplyFrameState()
        {
            // 1. Animate 3 escaping arrows inside card (anticipation pull-back + snappy exit)
            for (int i = 0; i < _arrows.Length; i++)
            {
                var a = _arrows[i];
                if (a.rt == null) continue;
                float tRaw = Mathf.Clamp01((_elapsed - a.delay) / a.dur);
                float disp, alpha;
                if (_elapsed <= a.delay)
                {
                    disp = 0f;
                    alpha = 1f;
                }
                else if (tRaw < 0.16f)
                {
                    disp = -5f * Mathf.Sin((tRaw / 0.16f) * Mathf.PI);
                    alpha = 1f;
                }
                else
                {
                    float u = (tRaw - 0.16f) / 0.84f;
                    disp = (u * u * (1.25f - 0.25f * u)) * a.travel;
                    alpha = tRaw > 0.72f ? Mathf.Clamp01(1f - (tRaw - 0.72f) / 0.28f) : 1f;
                }
                a.rt.anchoredPosition = a.basePos + a.dir * disp;
                a.cg.alpha = alpha;
            }

            if (_cardPulseGlow != null)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(_elapsed * 3.5f);
                _cardPulseGlow.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.18f, wave);
            }

            // 2. Arrange letters at 0.78s
            if (_elapsed >= 0.78f)
            {
                float cardP = Mathf.Clamp01((_elapsed - 0.78f) / 0.34f);
                float cardAlpha = 1f - cardP;
                float cBaseA = _isDarkMode ? 0.92f : 0.98f;
                var cc = _cardImg.color; cc.a = cardAlpha * cBaseA; _cardImg.color = cc;
                var cs = _cardShadow.color; cs.a = cardAlpha * (_isDarkMode ? 0.55f : 0.24f); _cardShadow.color = cs;
                var cg = _cardPulseGlow.color; cg.a = cardAlpha * (_isDarkMode ? 0.35f : 0.80f); _cardPulseGlow.color = cg;
                _cardRt.localScale = Vector3.one * Mathf.Lerp(1f, 0.88f, cardP);
                _cardRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(36f, 44f, cardP));

                float[] xOffsets = { -96f, -48f, 0f, 48f, 96f };
                for (int i = 0; i < 5; i++)
                {
                    float lt = (_elapsed - 0.78f) - (0.04f + i * 0.05f);
                    float p = Mathf.Clamp01(lt / 0.30f);
                    float spring = p <= 0f ? 0f : (p >= 1f ? 1f : 1f - Mathf.Exp(-6.5f * p) * Mathf.Cos(p * Mathf.PI * 2.2f));
                    _letters[i].alpha = Mathf.Clamp01(p * 1.4f);
                    _letters[i].rectTransform.anchoredPosition = new Vector2(xOffsets[i], Mathf.Lerp(-18f, 0f, spring));
                    _letters[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, spring);
                }

                float ppP = Mathf.Clamp01((_elapsed - 1.13f) / 0.32f);
                _pathPuzzleGroup.alpha = ppP * 0.85f;
                _pathPuzzleRow.anchoredPosition = new Vector2(0f, Mathf.Lerp(-36f, -26f, ppP));

                float barP = Mathf.Clamp01((_elapsed - 1.00f) / 0.36f);
                _laserGroup.alpha = barP;
                _laserTrackRt.sizeDelta = new Vector2(Mathf.Lerp(0f, 124f, barP), 4f);
                float sweepPhase = Mathf.Repeat((_elapsed - 0.78f) / 0.85f, 1f);
                _laserSweepRt.anchoredPosition = new Vector2(Mathf.Lerp(-92f, 92f, sweepPhase), 0f);
            }
            else
            {
                _cardRt.localScale = Vector3.one;
                _cardRt.anchoredPosition = new Vector2(0f, 36f);
                for (int i = 0; i < 5; i++) _letters[i].alpha = 0f;
                _pathPuzzleGroup.alpha = 0f;
                _laserGroup.alpha = 0f;
                _taglineText.alpha = 0f;
            }

            if (_elapsed >= 1.15f)
                _taglineText.alpha = Mathf.Clamp01((_elapsed - 1.15f) / 0.28f) * 0.78f;

            if (_elapsed >= 1.70f)
            {
                float outro = Mathf.Clamp01((_elapsed - 1.70f) / 0.38f);
                _canvasGroup.alpha = 1f - outro;
                transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.015f, outro);
            }
            else
            {
                _canvasGroup.alpha = 1f;
                transform.localScale = Vector3.one;
            }
        }
    }
}

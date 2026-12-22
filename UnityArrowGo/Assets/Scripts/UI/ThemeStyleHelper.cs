using ArrowGo.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArrowGo.UI
{
    public struct UiThemeColors
    {
        public Color screenBg;
        public Color cardBg;
        public Color cardAltBg;
        public Color borderColor;
        public Color dividerColor;
        public Color textPrimary;
        public Color textSecondary;
        public Color textMuted;
        public Color accentBlue;
        public Color accentBlueDark;
        public Color pillSelectedBg;
        public Color navBarBg;
        public Color heartRed;
        public Color amberGold;
        public Color emeraldGreen;
        public Color dangerRed;
    }

    /// <summary>
    /// Smooth tactile spring press/release feedback (0.94 down, spring back) for any UI button.
    /// Forward-bubbles drag events to parent ScrollRect and immediately releases pressed state when dragging.
    /// </summary>
    public sealed class ButtonPressSpring : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public float pressedScale = 0.94f;
        public float baseScale = 1f;
        private float _target = 1f;
        private float _current = 1f;
        private ScrollRect _parentScroll;

        private void Awake()
        {
            _parentScroll = GetComponentInParent<ScrollRect>();
        }

        public void OnPointerDown(PointerEventData eventData) => _target = pressedScale;
        public void OnPointerUp(PointerEventData eventData) => _target = 1f;
        public void OnPointerExit(PointerEventData eventData) => _target = 1f;

        public void OnBeginDrag(PointerEventData eventData)
        {
            _target = 1f;
            if (_parentScroll == null) _parentScroll = GetComponentInParent<ScrollRect>();
            _parentScroll?.OnBeginDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            _target = 1f;
            _parentScroll?.OnDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _target = 1f;
            _parentScroll?.OnEndDrag(eventData);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float goal = _target * baseScale;
            if (Mathf.Abs(_current - goal) > 0.0005f)
            {
                _current = Mathf.Lerp(_current, goal, 1f - Mathf.Exp(-22f * dt));
                transform.localScale = Vector3.one * _current;
            }
        }
    }

    public static class ThemeStyleHelper
    {
        public static UiThemeColors GetPalette(bool dark)
        {
            if (dark)
            {
                return new UiThemeColors
                {
                    screenBg = GameConstants.Hex("#090D16"),
                    cardBg = GameConstants.Hex("#151D2F"),
                    cardAltBg = GameConstants.Hex("#1E293B"),
                    borderColor = GameConstants.Hex("#26324B"),
                    dividerColor = GameConstants.Hex("#1F2A40"),
                    textPrimary = GameConstants.Hex("#F8FAFC"),
                    textSecondary = GameConstants.Hex("#94A3B8"),
                    textMuted = GameConstants.Hex("#64748B"),
                    accentBlue = GameConstants.Hex("#5266FC"),
                    accentBlueDark = GameConstants.Hex("#4354E8"),
                    pillSelectedBg = GameConstants.Hex("#1E293B"),
                    navBarBg = GameConstants.Hex("#0F1523"),
                    heartRed = GameConstants.Hex("#F43F5E"),
                    amberGold = GameConstants.Hex("#F59E0B"),
                    emeraldGreen = GameConstants.Hex("#10B981"),
                    dangerRed = GameConstants.Hex("#EF4444")
                };
            }

            return new UiThemeColors
            {
                screenBg = GameConstants.Hex("#EDF1FA"),
                cardBg = Color.white,
                cardAltBg = GameConstants.Hex("#F8FAFF"),
                borderColor = GameConstants.Hex("#E2E8F5"),
                dividerColor = GameConstants.Hex("#EDF1FA"),
                textPrimary = GameConstants.Hex("#1E2746"),
                textSecondary = GameConstants.Hex("#64748B"),
                textMuted = GameConstants.Hex("#8694B2"),
                accentBlue = GameConstants.Hex("#5266FC"),
                accentBlueDark = GameConstants.Hex("#475BF7"),
                pillSelectedBg = GameConstants.Hex("#DBE4FB"),
                navBarBg = GameConstants.Hex("#EDF1FA"),
                heartRed = GameConstants.Hex("#F43F5E"),
                amberGold = GameConstants.Hex("#F59E0B"),
                emeraldGreen = GameConstants.Hex("#10B981"),
                dangerRed = GameConstants.Hex("#DC2626")
            };
        }

        public static TMP_FontAsset TitleFont => UiSpriteLibrary.GetFont(FontWeightKind.CinzelSemiBold);
        public static TMP_FontAsset BodyFont => UiSpriteLibrary.GetFont(FontWeightKind.OutfitBold);
    }

    public static class UiFactory
    {
        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image AddRoundedImage(GameObject go, Sprite sprite, Color color, float pillHeightDp = 0f)
        {
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            if (pillHeightDp > 1f && sprite == ProceduralUiSprites.Pill)
            {
                // Exact semicircle stadium cap regardless of button width/height (fixes football-ellipse stretching!)
                img.pixelsPerUnitMultiplier = 94f / pillHeightDp;
            }
            img.color = color;
            return img;
        }

        public static void ApplyPillCap(Image img, float heightDp)
        {
            if (img != null && heightDp > 1f)
                img.pixelsPerUnitMultiplier = 94f / heightDp;
        }

        public static Image AddBorderOverlay(RectTransform parent, Sprite borderSprite, Color borderColor, string name = "Border", float pillHeightDp = 0f)
        {
            var rt = CreateRect(name, parent);
            StretchFill(rt);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = borderSprite;
            img.type = Image.Type.Sliced;
            if (pillHeightDp > 1f && (borderSprite == ProceduralUiSprites.ThinPillBorder || borderSprite == ProceduralUiSprites.Pill))
            {
                img.pixelsPerUnitMultiplier = 94f / pillHeightDp;
            }
            img.color = borderColor;
            img.raycastTarget = false;
            return img;
        }

        public static Image AddSpriteIcon(Transform parent, string name, Sprite sprite, float size, Color tint)
        {
            var rt = CreateRect(name, parent);
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        public static Image AddEmojiImage(Transform parent, string name, string emojiFile, float size)
        {
            return AddSpriteIcon(parent, name, UiSpriteLibrary.Emoji(emojiFile), size, Color.white);
        }

        public static TMP_Text AddText(
            Transform parent,
            string name,
            string initialText,
            float size,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left,
            bool isTitleFont = false,
            FontStyles style = FontStyles.Normal)
        {
            FontWeightKind w = isTitleFont
                ? FontWeightKind.CinzelBold
                : (style == FontStyles.Bold ? FontWeightKind.OutfitBold : FontWeightKind.OutfitMedium);
            return AddTextWeighted(parent, name, initialText, size, color, align, w);
        }

        public static TMP_Text AddTextWeighted(
            Transform parent,
            string name,
            string initialText,
            float size,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left,
            FontWeightKind weight = FontWeightKind.OutfitSemiBold)
        {
            var rt = CreateRect(name, parent);
            var txt = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var f = UiSpriteLibrary.GetFont(weight);
            if (f != null) txt.font = f;
            txt.text = initialText;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }

        public static Button AddPillButton(
            Transform parent,
            string name,
            string label,
            Color bg,
            Color textColor,
            float fontSize,
            out TMP_Text labelComponent,
            Sprite sprite = null,
            FontWeightKind weight = FontWeightKind.OutfitBold)
        {
            var rt = CreateRect(name, parent);
            Sprite sp = sprite ?? ProceduralUiSprites.Pill;
            var img = AddRoundedImage(rt.gameObject, sp, bg, sp == ProceduralUiSprites.Pill ? 44f : 0f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            rt.gameObject.AddComponent<ButtonPressSpring>();

            labelComponent = AddTextWeighted(rt, "Label", label, fontSize, textColor, TextAlignmentOptions.Center, weight);
            StretchFill(labelComponent.rectTransform);
            return btn;
        }
    }
}

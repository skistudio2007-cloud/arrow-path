using System;
using ArrowGo.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowGo.UI
{
    /// <summary>
    /// Proper 48x28 animated sliding pill toggle switch matching SettingsScreen.tsx.
    /// Zero "ON"/"OFF" text buttons — smooth spring-interpolated white circular knob!
    /// </summary>
    public sealed class AnimatedToggleSwitch : MonoBehaviour
    {
        private Image _track;
        private RectTransform _knob;
        private Button _btn;
        private bool _isOn;
        private bool _isDark;
        private float _knobT;
        private float _pressScale = 1f;
        private Action _onToggle;

        public bool IsOn => _isOn;

        public static AnimatedToggleSwitch Create(Transform parent, string name, Action onToggle)
        {
            var rt = UiFactory.CreateRect(name, parent);
            rt.sizeDelta = new Vector2(48f, 28f);

            var track = UiFactory.AddRoundedImage(rt.gameObject, ProceduralUiSprites.Pill, GameConstants.Hex("#5266FC"), pillHeightDp: 28f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = track;
            btn.transition = Selectable.Transition.None;

            // Soft circular knob shadow + crisp white knob
            var knobShadowRt = UiFactory.CreateRect("KnobShadow", rt);
            knobShadowRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobShadowRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobShadowRt.sizeDelta = new Vector2(22f, 22f);
            var shImg = knobShadowRt.gameObject.AddComponent<Image>();
            shImg.sprite = ProceduralUiSprites.Circle;
            shImg.color = new Color(0f, 0f, 0f, 0.16f);
            shImg.raycastTarget = false;

            var knobRt = UiFactory.CreateRect("Knob", rt);
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(21f, 21f);
            var knobImg = knobRt.gameObject.AddComponent<Image>();
            knobImg.sprite = ProceduralUiSprites.Circle;
            knobImg.color = Color.white;
            knobImg.raycastTarget = false;

            var sw = rt.gameObject.AddComponent<AnimatedToggleSwitch>();
            sw._track = track;
            sw._knob = knobRt;
            sw._btn = btn;
            sw._onToggle = onToggle;
            btn.onClick.AddListener(() =>
            {
                sw._pressScale = 0.90f;
                sw._onToggle?.Invoke();
            });
            return sw;
        }

        public void SetState(bool on, bool darkMode, bool instant = false)
        {
            _isOn = on;
            _isDark = darkMode;
            if (instant)
            {
                _knobT = on ? 1f : 0f;
                ApplyVisuals();
            }
        }

        private void ApplyVisuals()
        {
            if (_track == null || _knob == null) return;
            Color offCol = _isDark ? GameConstants.Hex("#334155") : GameConstants.Hex("#CBD5E1");
            Color onCol = GameConstants.Hex("#5266FC");
            _track.color = Color.Lerp(offCol, onCol, _knobT);

            float x = Mathf.Lerp(-10f, 10f, _knobT);
            _knob.anchoredPosition = new Vector2(x, 0f);
            var sh = transform.Find("KnobShadow") as RectTransform;
            if (sh != null) sh.anchoredPosition = new Vector2(x, -1.2f);
            transform.localScale = Vector3.one * _pressScale;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float target = _isOn ? 1f : 0f;
            float nextT = Mathf.MoveTowards(_knobT, target, dt * 7.5f);
            float nextScale = Mathf.Lerp(_pressScale, 1f, 1f - Mathf.Exp(-18f * dt));
            if (Mathf.Abs(nextT - _knobT) > 0.0005f || Mathf.Abs(nextScale - _pressScale) > 0.0005f)
            {
                _knobT = nextT;
                _pressScale = nextScale;
                ApplyVisuals();
            }
        }
    }
}

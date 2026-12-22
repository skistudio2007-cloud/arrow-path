using ArrowGo.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowGo.UI
{
    /// <summary>
    /// Pooled GPU-friendly touch tap ripple matching src/components/TapRippleOverlay.tsx verbatim:
    /// 6-slot ring buffer, 30x30dp thin 2px border + subtle 0.08/0.12 fill expanding 0.32 -> 1.40
    /// over 300ms cubic-bezier(0.22, 1, 0.36, 1). Zero allocations and zero raycast blocking.
    /// </summary>
    public sealed class TapRippleOverlay : MonoBehaviour
    {
        private const int PoolSize = 6;
        private const float Duration = 0.30f;

        private struct RippleSlot
        {
            public RectTransform rt;
            public Image img;
            public float elapsed;
            public bool active;
        }

        private readonly RippleSlot[] _slots = new RippleSlot[PoolSize];
        private int _nextIdx;
        private RectTransform _root;
        private Canvas _canvas;
        private bool _isDarkMode;

        public void Initialize(Transform canvasTransform, Canvas parentCanvas)
        {
            _canvas = parentCanvas;
            _root = UiFactory.CreateRect("TapRippleLayer", canvasTransform);
            UiFactory.StretchFill(_root);
            _root.SetAsLastSibling();

            Sprite thinRing = ProceduralUiSprites.TapRippleThin;
            for (int i = 0; i < PoolSize; i++)
            {
                var rt = UiFactory.CreateRect($"Ripple_{i}", _root);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(30f, 30f);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = thinRing;
                img.preserveAspect = true;
                img.raycastTarget = false;
                rt.gameObject.SetActive(false);
                _slots[i] = new RippleSlot { rt = rt, img = img, active = false };
            }
        }

        public void SetDarkMode(bool dark) => _isDarkMode = dark;

        public void SpawnAt(Vector2 screenPos)
        {
            if (_root == null) return;
            Camera uiCam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screenPos, uiCam, out Vector2 localPos))
                return;

            int idx = _nextIdx;
            _nextIdx = (_nextIdx + 1) % PoolSize;
            var slot = _slots[idx];
            slot.elapsed = 0f;
            slot.active = true;
            slot.rt.anchoredPosition = localPos;
            slot.rt.localScale = Vector3.one * 0.32f;
            Color baseCol = _isDarkMode ? GameConstants.Hex("#818CF8", 0.43f) : GameConstants.Hex("#5266FC", 0.38f);
            slot.img.color = baseCol;
            slot.rt.gameObject.SetActive(true);
            _slots[idx] = slot;
        }

        private void Update()
        {
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began) SpawnAt(t.position);
                }
            }
            else if (Input.GetMouseButtonDown(0))
            {
                SpawnAt(Input.mousePosition);
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float baseAlpha = _isDarkMode ? 0.43f : 0.38f;
            for (int i = 0; i < PoolSize; i++)
            {
                if (!_slots[i].active) continue;
                var s = _slots[i];
                s.elapsed += dt;
                float p = Mathf.Clamp01(s.elapsed / Duration);
                float eased = 1f - Mathf.Pow(1f - p, 3f);
                s.rt.localScale = Vector3.one * Mathf.Lerp(0.32f, 1.40f, eased);
                Color c = s.img.color;
                c.a = baseAlpha * (1f - p);
                s.img.color = c;
                if (p >= 1f)
                {
                    s.active = false;
                    s.rt.gameObject.SetActive(false);
                }
                _slots[i] = s;
            }
        }
    }
}

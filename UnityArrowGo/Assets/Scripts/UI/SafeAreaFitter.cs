using UnityEngine;

namespace ArrowGo.UI
{
    /// <summary>
    /// Adjusts a RectTransform to respect Android display cutouts, notches, rounded corners,
    /// and system gesture navigation bars dynamically across resolutions and orientations.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rt;
        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;

        private void Awake()
        {
            _rt = GetComponent<RectTransform>();
            Apply();
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea || Screen.width != _lastScreenSize.x || Screen.height != _lastScreenSize.y)
            {
                Apply();
            }
        }

        public void Apply()
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            if (_rt == null || Screen.width <= 0 || Screen.height <= 0) return;

            Rect sa = Screen.safeArea;
            _lastSafeArea = sa;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);

            Vector2 anchorMin = sa.position;
            Vector2 anchorMax = sa.position + sa.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

            _rt.anchorMin = anchorMin;
            _rt.anchorMax = anchorMax;
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }
}

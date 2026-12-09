using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// Keeps the UI inside the device safe area (notch / home indicator):
    /// shrinks this RectTransform's anchors to Screen.safeArea so the HUD is
    /// never drawn under a notch. Applied on Awake and whenever the rect
    /// dimensions change (rotation / resolution change). Attach to the Canvas
    /// root — every panel is a full-rect child, so they all inherit it.
    /// </summary>
    public class SafeAreaFitter : MonoBehaviour
    {
        RectTransform _rt;
        Rect _lastSafeArea;

        void Awake()
        {
            _rt = GetComponent<RectTransform>();
            Apply();
        }

        void OnRectTransformDimensionsChange() => Apply();

        void Apply()
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            if (_rt == null) return;
            Rect safeArea = Screen.safeArea;
            if (safeArea == _lastSafeArea) return;
            _lastSafeArea = safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;
            _rt.anchorMin = anchorMin;
            _rt.anchorMax = anchorMax;
        }
    }
}

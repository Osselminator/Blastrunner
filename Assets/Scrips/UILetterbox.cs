using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Draws black letterbox/pillarbox bars over the screen edges to force a fixed
/// aspect ratio (default 16:9), regardless of camera or render pipeline.
///
/// Creates its own full-screen Canvas (sorting order very high) and four black
/// Image panels (top, bottom, left, right). Each frame it sizes them to match
/// the bars needed for the target aspect ratio.
///
/// SETUP: Attach this to a single GameObject in each scene (e.g. an empty
/// "Letterbox" object). No manual Canvas or Image setup needed — it builds them.
/// </summary>
public class UILetterbox : MonoBehaviour
{
    [Tooltip("Target aspect ratio: 16/9 = 1.7778 (default).")]
    public float targetAspect = 16f / 9f;

    [Tooltip("Sorting order for the letterbox canvas. Keep very high so bars sit on top of all other UI.")]
    public int sortingOrder = 32000;

    private RectTransform _top, _bottom, _left, _right;
    private int _lastW, _lastH;

    void Awake()
    {
        BuildCanvas();
        UpdateBars();
    }

    void Update()
    {
        if (Screen.width != _lastW || Screen.height != _lastH)
            UpdateBars();
    }

    void BuildCanvas()
    {
        // Root canvas
        GameObject canvasGO = new GameObject("LetterboxCanvas");
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        // No raycaster — bars must not block input
        // (intentionally not adding GraphicRaycaster)

        _top    = MakeBar("Bar_Top", canvasGO.transform);
        _bottom = MakeBar("Bar_Bottom", canvasGO.transform);
        _left   = MakeBar("Bar_Left", canvasGO.transform);
        _right  = MakeBar("Bar_Right", canvasGO.transform);
    }

    RectTransform MakeBar(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        Image img = go.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false; // never block clicks

        RectTransform rt = go.GetComponent<RectTransform>();
        return rt;
    }

    void UpdateBars()
    {
        _lastW = Screen.width;
        _lastH = Screen.height;

        if (_top == null) return;

        float windowAspect = (float)Screen.width / Mathf.Max(1, Screen.height);

        // Fraction of screen (0..0.5) taken by bars on each side
        float barFracX = 0f; // left/right
        float barFracY = 0f; // top/bottom

        if (windowAspect > targetAspect)
        {
            // Too wide -> pillars left/right
            float visibleWidthFrac = targetAspect / windowAspect;
            barFracX = (1f - visibleWidthFrac) / 2f;
        }
        else if (windowAspect < targetAspect)
        {
            // Too tall -> letterbox top/bottom
            float visibleHeightFrac = windowAspect / targetAspect;
            barFracY = (1f - visibleHeightFrac) / 2f;
        }

        // Configure each bar via anchors (0..1 of screen)
        // Top bar
        SetAnchors(_top,    0f, 1f - barFracY, 1f, 1f);
        // Bottom bar
        SetAnchors(_bottom, 0f, 0f, 1f, barFracY);
        // Left bar
        SetAnchors(_left,   0f, 0f, barFracX, 1f);
        // Right bar
        SetAnchors(_right,  1f - barFracX, 0f, 1f, 1f);
    }

    void SetAnchors(RectTransform rt, float minX, float minY, float maxX, float maxY)
    {
        rt.anchorMin = new Vector2(minX, minY);
        rt.anchorMax = new Vector2(maxX, maxY);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        // Hide degenerate bars (zero size) — harmless either way
        bool hasSize = (maxX - minX) > 0.0001f && (maxY - minY) > 0.0001f;
        rt.gameObject.SetActive(hasSize);
    }
}

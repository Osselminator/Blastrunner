using UnityEngine;

/// <summary>
/// Forces the camera viewport to a fixed aspect ratio (default 16:9).
/// On wider monitors the extra space becomes black pillars (sides).
/// On taller monitors the extra space becomes black letterboxes (top/bottom).
/// Attach to every camera that renders to the screen (Main Camera + any UI camera).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class AspectRatioEnforcer : MonoBehaviour
{
    [Tooltip("Target aspect ratio: 16/9 = 1.7778 (default), 4/3 = 1.3333, 21/9 = 2.333.")]
    public float targetAspect = 16f / 9f;

    private Camera _cam;
    private int _lastWidth;
    private int _lastHeight;

    void OnEnable()
    {
        _cam = GetComponent<Camera>();
        Apply();
    }

    void Update()
    {
        // Re-apply if the screen size changed (window resize)
        if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            Apply();
    }

    /// <summary>
    /// Call this once after adding the component (or manually in Inspector) to
    /// guarantee the area outside the viewport rect is solid black.
    /// The simplest way is to render this camera with Clear Flags = Solid Color
    /// and background black, OR set up a dedicated 'background' camera that
    /// renders solid black first (depth lower than your gameplay camera).
    /// This helper just sets sane defaults on this camera.
    /// </summary>
    [ContextMenu("Force Solid Black Background")]
    public void ForceBlackBackground()
    {
        if (_cam == null) _cam = GetComponent<Camera>();
        if (_cam == null) return;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = Color.black;
    }

    void Apply()
    {
        if (_cam == null) _cam = GetComponent<Camera>();
        if (_cam == null) return;

        _lastWidth = Screen.width;
        _lastHeight = Screen.height;

        float windowAspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float scale = windowAspect / targetAspect;

        Rect rect = _cam.rect;
        if (scale < 1f)
        {
            // Window is taller than target -> letterbox top/bottom
            rect.width = 1f;
            rect.x = 0f;
            rect.height = scale;
            rect.y = (1f - scale) / 2f;
        }
        else
        {
            // Window is wider than target -> pillarbox left/right
            float invScale = 1f / scale;
            rect.width = invScale;
            rect.x = (1f - invScale) / 2f;
            rect.height = 1f;
            rect.y = 0f;
        }
        _cam.rect = rect;
    }
}

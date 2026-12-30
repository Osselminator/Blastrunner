#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// TEST TOOL (editor and Development Builds only, never in a release build).
/// Press F9 to cycle the frame rate: Normal -> 30 fps -> 60 fps -> Unlimited.
/// Use it to check that animations look the same at low and high frame rates.
/// It adds itself automatically; no need to put it in a scene.
/// Safe to delete this file once testing is done.
/// </summary>
public class FrameRateTester : MonoBehaviour
{
    static readonly string[] ModeNames = { "Normal", "30 fps", "60 fps", "Unlimited" };

    int _mode;
    int _originalVSync;
    int _originalTarget;
    float _fps;
    GUIStyle _style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("FrameRateTester (test only)");
        DontDestroyOnLoad(go);
        go.AddComponent<FrameRateTester>();
    }

    void Awake()
    {
        _originalVSync  = QualitySettings.vSyncCount;
        _originalTarget = Application.targetFrameRate;
    }

    void Update()
    {
        // Smoothed fps for the on-screen label (unscaled, so it works while paused)
        float dt = Time.unscaledDeltaTime;
        if (dt > 0f) _fps = Mathf.Lerp(_fps, 1f / dt, 0.1f);

        if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
        {
            _mode = (_mode + 1) % ModeNames.Length;
            Apply();
        }
    }

    void Apply()
    {
        switch (_mode)
        {
            case 0: // Normal: whatever the project had before
                QualitySettings.vSyncCount  = _originalVSync;
                Application.targetFrameRate = _originalTarget;
                break;
            case 1: // VSync must be off, or targetFrameRate is ignored
                QualitySettings.vSyncCount  = 0;
                Application.targetFrameRate = 30;
                break;
            case 2:
                QualitySettings.vSyncCount  = 0;
                Application.targetFrameRate = 60;
                break;
            case 3:
                QualitySettings.vSyncCount  = 0;
                Application.targetFrameRate = -1;
                break;
        }
        Debug.Log("FrameRateTester: " + ModeNames[_mode]);
    }

    void OnGUI()
    {
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _style.normal.textColor = Color.yellow;
        }
        GUI.Label(new Rect(10, 10, 400, 30),
            "F9 frame rate: " + ModeNames[_mode] + "  (" + Mathf.RoundToInt(_fps) + " fps)", _style);
    }
}
#endif

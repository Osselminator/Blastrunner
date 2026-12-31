using UnityEngine;

/// <summary>
/// Shows the highlighted character on the preview stage in the StartScreen.
/// Activates one character mesh at a time based on the cursor index.
/// Attach to the PreviewStage GameObject and assign the 4 character objects in order.
/// </summary>
public class CharacterPreview : MonoBehaviour
{
    [Tooltip("Order must match StartScreen CHAR_NAMES: Frank, Ginny, Barley, Ino")]
    public GameObject[] previewCharacters; // 0=Frank, 1=Ginny, 2=Barley, 3=Ino

    private GameObject _panel;   // the page that shows this stage
    private Camera[] _cameras;
    private Light[] _lights;
    private bool _stageOn = true;

    void Awake()
    {
        _cameras = GetComponentsInChildren<Camera>(true);
        _lights = GetComponentsInChildren<Light>(true);
        StartScreen screen = FindAnyObjectByType<StartScreen>();
        if (screen != null) _panel = screen.characterPanel;
    }

    // The stage has its own camera and shadow lights. Without this they
    // render every frame, even while the page showing them is closed.
    void LateUpdate()
    {
        if (_panel == null || _panel.activeInHierarchy == _stageOn) return;

        _stageOn = !_stageOn;
        foreach (Camera cam in _cameras) cam.enabled = _stageOn;
        foreach (Light l in _lights) l.enabled = _stageOn;
    }

    /// <summary>
    /// Activates the character at the given index, deactivates the rest.
    /// Called by StartScreen when the character cursor moves.
    /// </summary>
    public void ShowCharacter(int index)
    {
        for (int i = 0; i < previewCharacters.Length; i++)
        {
            if (previewCharacters[i] != null)
                previewCharacters[i].SetActive(i == index);
        }
    }
}

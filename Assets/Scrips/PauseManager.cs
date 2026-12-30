using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Handles the pause menu — text-based navigation matching Start Screen style.
/// Pause is triggered via the assigned Input Action (drag a single binding in the Inspector).
/// Stick to navigate, A to confirm while paused.
/// Attach to TurnManager or any persistent GameObject.
/// </summary>
public class PauseManager : MonoBehaviour
{
    [Header("References")]
    public GameObject pausePanel;
    public TextMeshProUGUI pauseMenuText;

    [Header("Input")]
    [Tooltip("Drag the Pause action here. Bind it to ONE button in the Input Actions asset.")]
    public InputActionReference pauseAction;

    [Header("Settings")]
    public string mainMenuSceneName = "StartScreen";

    [Header("Colors")]
    public Color colorNormal = Color.white;
    public Color colorActive = new Color(1f, 0.85f, 0.1f); // neon yellow
    public Color colorTitle  = new Color(1f, 0.42f, 0.1f); // orange like logo
    public Color colorDisabled = new Color(0.4f, 0.4f, 0.4f); // grey

    // Menu items
    static readonly string[] ITEMS = { "Resume", "Regenerate Level", "Exit to Menu" };
    int _cursor = 0;

    // State
    bool  _isPaused  = false;
    bool  _isExiting = false;
    float _inputCooldown;
    const float INPUT_DELAY = 0.18f;

    // Other scripts (TurnManager, GameTimer, HintSystem) ask this before reading
    // buttons. It is also true on the frame the game un-pauses, so the button
    // that closed the pause menu (A, Enter, Esc...) doesn't ALSO do something
    // in the game in that same frame.
    static bool s_paused;
    static int  s_resumedFrame = -1;
    public static bool GameplayInputBlocked => s_paused || Time.frameCount == s_resumedFrame;

    void Start()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
        s_paused = false;
    }

    void OnDestroy()
    {
        s_paused = false;
    }

    // Pause automatically when the game window loses focus (Alt+Tab, clicking
    // another browser tab or window), but only while someone is playing.
    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus || _isPaused || _isExiting) return;
        TurnManager tm = FindAnyObjectByType<TurnManager>();
        if (tm == null) return;
        if (tm.State == TurnManager.GameState.Inspection || tm.State == TurnManager.GameState.Running)
            Pause();
    }

    void OnEnable()
    {
        if (pauseAction != null && pauseAction.action != null)
        {
            pauseAction.action.performed += OnPausePerformed;
            pauseAction.action.Enable();
        }
    }

    void OnDisable()
    {
        if (pauseAction != null && pauseAction.action != null)
        {
            pauseAction.action.performed -= OnPausePerformed;
            pauseAction.action.Disable();
        }
    }

    void OnPausePerformed(InputAction.CallbackContext ctx)
    {
        TogglePause();
    }

    void Update()
    {
        if (!_isPaused) return;

        _inputCooldown -= Time.unscaledDeltaTime;

        if (NavUp()   && _inputCooldown <= 0f) { _cursor = (_cursor - 1 + ITEMS.Length) % ITEMS.Length; _inputCooldown = INPUT_DELAY; DrawMenu(); }
        if (NavDown() && _inputCooldown <= 0f) { _cursor = (_cursor + 1) % ITEMS.Length;                _inputCooldown = INPUT_DELAY; DrawMenu(); }

        bool confirm = (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) ||
                       (Gamepad.current  != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        if (confirm) ConfirmSelection();
    }

    bool NavUp()   => (Keyboard.current?.upArrowKey.isPressed   == true || Keyboard.current?.wKey.isPressed == true) ||
                      (Gamepad.current != null && (Gamepad.current.dpad.up.isPressed   || Gamepad.current.leftStick.up.isPressed));
    bool NavDown() => (Keyboard.current?.downArrowKey.isPressed == true || Keyboard.current?.sKey.isPressed == true) ||
                      (Gamepad.current != null && (Gamepad.current.dpad.down.isPressed || Gamepad.current.leftStick.down.isPressed));

    void ConfirmSelection()
    {
        // Block confirm on disabled items
        if (!IsItemAvailable(_cursor)) return;

        switch (_cursor)
        {
            case 0: Resume();          break;
            case 1: RegenerateLevel(); break;
            case 2: ExitToMenu();      break;
        }
    }

    // Item 1 (Regenerate Level) is only available for the inspecting player on turn 1.
    bool IsItemAvailable(int index)
    {
        if (index != 1) return true; // Resume and Exit always available

        TurnManager tm = FindAnyObjectByType<TurnManager>();
        if (tm != null && !tm.CanRegenerate) return false;

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            PlayerController pc = player.GetComponentInChildren<PlayerController>();
            if (pc != null && pc.IsGliding) return false;
        }

        return true;
    }

    void DrawMenu()
    {
        if (pauseMenuText == null) return;

        var sb = new System.Text.StringBuilder();

        string titleCol    = ColorUtility.ToHtmlStringRGB(colorTitle);
        string activeCol   = ColorUtility.ToHtmlStringRGB(colorActive);
        string normalCol   = ColorUtility.ToHtmlStringRGB(colorNormal);
        string disabledCol = ColorUtility.ToHtmlStringRGB(colorDisabled);

        sb.AppendLine($"<color=#{titleCol}><b>PAUSED</b></color>\n");

        for (int i = 0; i < ITEMS.Length; i++)
        {
            bool available = IsItemAvailable(i);
            string colHex = available ? (i == _cursor ? activeCol : normalCol) : disabledCol;
            string prefix = (i == _cursor) ? "► " : "  ";
            string boldOpen  = (i == _cursor && available) ? "<b>" : "";
            string boldClose = (i == _cursor && available) ? "</b>" : "";
            sb.AppendLine($"<color=#{colHex}>{boldOpen}{prefix}{ITEMS[i].ToUpper()}{boldClose}</color>");
        }

        pauseMenuText.text = sb.ToString();
    }

    public void TogglePause()
    {
        if (_isPaused) Resume();
        else Pause();
    }

    public void Pause()
    {
        _isPaused = true;
        s_paused  = true;
        _cursor   = 0;
        Time.timeScale = 0f;

        if (pausePanel != null) pausePanel.SetActive(true);

        TurnManager tm = FindAnyObjectByType<TurnManager>();
        if (tm != null)
        {
            if (tm.IsGameOver && tm.gameOverPanel != null)
                tm.gameOverPanel.SetActive(false);
            if (tm.roundResultsPanel != null)
                tm.roundResultsPanel.SetActive(false);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;

        DrawMenu();
    }

    public void Resume()
    {
        _isPaused = false;
        s_paused  = false;
        s_resumedFrame = Time.frameCount;
        Time.timeScale = 1f;

        if (pausePanel != null) pausePanel.SetActive(false);

        TurnManager tm = FindAnyObjectByType<TurnManager>();
        if (tm != null)
        {
            if (tm.IsGameOver && tm.gameOverPanel != null)
                tm.gameOverPanel.SetActive(true);
            // Bring the results back for set results AND for the
            // "Pass controller to ..." screen between turns.
            bool showingResults = tm.State == TurnManager.GameState.BetweenSets ||
                                  tm.State == TurnManager.GameState.BetweenTurns;
            if (tm.roundResultsPanel != null && showingResults)
                tm.roundResultsPanel.SetActive(true);
        }
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
    }

    public void RegenerateLevel()
    {
        TurnManager tm = FindAnyObjectByType<TurnManager>();

        // Only the inspection player (turn 1) can regenerate, until their run ends
        if (tm != null && !tm.CanRegenerate) return;

        // Don't allow regenerating while player is gliding in
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            PlayerController pc = player.GetComponentInChildren<PlayerController>();
            if (pc != null && pc.IsGliding) return;
        }

        Resume();
        if (tm != null) tm.RestartSet();
    }

    public void ExitToMenu()
    {
        if (_isExiting) return;
        _isExiting = true;

        // The player is no longer kept alive between scenes, so loading the
        // menu cleans it up. (Destroying it here also destroyed the fade screen.)

        // Cancel a pending set reload (TurnManager.ReloadAfterFade). Otherwise,
        // when exiting during the 1.5 s before a new set, it can reload Level_01
        // before our fade finishes and the menu never loads.
        TurnManager tm = FindAnyObjectByType<TurnManager>();
        if (tm != null) tm.StopAllCoroutines();

        StartCoroutine(ExitSequence());
    }

    IEnumerator ExitSequence()
    {
        Time.timeScale = 1f;
        if (pausePanel != null) pausePanel.SetActive(false);

        // Immediately hide the game behind a black panel
        SceneFader sf = SceneFader.Instance;
        if (sf != null && sf.fadePanel != null)
        {
            sf.fadePanel.gameObject.SetActive(true);
            sf.fadePanel.color = new Color(0f, 0f, 0f, 1f);
        }

        float duration = SceneFader.Instance != null ? SceneFader.Instance.fadeDuration : 1.5f;

        // Fade gameplay music back to start screen track
        MusicManager music = MusicManager.Instance;
        if (music != null) music.SwitchToStartScreen(duration);

        // Fade SFX and screen simultaneously
        if (sf != null && sf.fadePanel != null)
        {
            sf.fadePanel.gameObject.SetActive(true);
            float startSFX = AudioListener.volume;
            float t = 0f;
            while (t < duration)
            {
                if (sf.fadePanel == null) break;
                t += Time.deltaTime;
                float progress = Mathf.Clamp01(t / duration);
                sf.fadePanel.color = new Color(0f, 0f, 0f, progress);
                AudioListener.volume = Mathf.Lerp(startSFX, 0f, progress);
                yield return null;
            }
            if (sf.fadePanel != null) sf.fadePanel.color = Color.black;
            AudioListener.volume = 0f;
        }
        else
        {
            // No SceneFader — just fade SFX
            float startSFX = AudioListener.volume;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                AudioListener.volume = Mathf.Lerp(startSFX, 0f, Mathf.Clamp01(t / duration));
                yield return null;
            }
            AudioListener.volume = 0f;
        }

        SceneManager.LoadScene(mainMenuSceneName);
    }

    public bool IsPaused => _isPaused;
}

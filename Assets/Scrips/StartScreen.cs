using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;
using System.Collections;
using System.Text;

/// <summary>
/// Blastrunner Start Screen — full menu system.
/// Panels: mainMenuPanel, worldPanel, characterPanel.
/// Wire up the three TMP text fields in the Inspector.
/// </summary>
public class StartScreen : MonoBehaviour
{
    // ── PlayerPrefs keys ──────────────────────────────────────────────────────
    public const string PREF_PLAYERS  = "PlayerCount";
    public const string PREF_ARENA   = "ArenaSize";
    public const string PREF_DENSITY = "BlockDensity";
    public const string PREF_STYLE   = "WorldStyle";
    public const string PREF_TOWERS  = "TowerChance";
    public const string PREF_SETS    = "TotalSets";
    public const int    DEFAULT_SETS = 4;   // used by the menu and the game when nothing is saved yet
    public const string PREF_INSPECT = "InspectionTime";
    public const string PREF_MUSIC   = "MusicVolume";
    public const string PREF_SFX     = "SFXVolume";
    public const string PREF_CHAR    = "PlayerChar";
    public const string PREF_HINTS   = "HintsPerTurn";
    public const string PREF_LOOK    = "LookSensitivity";   // percent, 100 = normal

    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Scene")]
    public string gameSceneName = "Level_01";
    public float fadeDuration = 1f;

    [Header("Fade")]
    public CanvasGroup fadeCanvasGroup;

    [Header("Main Menu Panel")]
    public GameObject mainMenuPanel;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI mainMenuText;

    [Header("Create Your World Panel")]
    public GameObject worldPanel;
    public TextMeshProUGUI worldMenuText;

    [Header("How to Play Panel")]
    public GameObject howToPlayPanel;
    public Image slideImage;
    public TextMeshProUGUI slideCaption;
    public TextMeshProUGUI slideCounter;
    public TextMeshProUGUI slideHint;

    [System.Serializable]
    public class HowToPlaySlide
    {
        public Sprite image;
        [TextArea(2, 5)]
        public string caption;
    }
    [Tooltip("Slides shown in the How to Play screen. Each slide is one image + one caption.")]
    public HowToPlaySlide[] howToPlaySlides;

    [Header("Select Character Panel")]
    public GameObject characterPanel;
    public TextMeshProUGUI characterMenuText;
    public CharacterPreview characterPreview;

    [Header("Audio")]
    public MenuAudio menuAudio;

    [Header("Menu Colors")]
    public Color colorDim    = new Color(0.6f, 0.6f, 0.6f);
    public Color colorTaken  = new Color(0.27f, 0.27f, 0.27f);
    public Color colorActive = new Color(1f, 0.85f, 0.1f);

    // ── State ─────────────────────────────────────────────────────────────────
    private enum MenuState { Main, MakeYourWorld, HowToPlay, PlayerCount, SelectCharacter }
    private MenuState _state = MenuState.Main;
    private bool _isTransitioning;

    // Main menu
    private int _mainIndex;
#if UNITY_WEBGL && !UNITY_EDITOR
    // No "Quit" in the browser: a web page can't close itself, the game would just freeze
    private static readonly string[] MAIN_ITEMS = { "Create Your World", "How to Play", "Select Your Character", "Press Start" };
#else
    private static readonly string[] MAIN_ITEMS = { "Create Your World", "How to Play", "Select Your Character", "Press Start", "Quit" };
#endif

    // How to Play
    private int _slideIndex;

    // World settings
    private int _arenaIndex;
    private int _densityIndex;
    private int _styleIndex;
    private int _towerChanceIndex;
    private int _inspectionTime;
    private int _musicVolume;
    private int _sfxVolume;
    private int _lookSensitivity;
    private int _setsIndex;
    private int _hintsIndex;
    private int _worldRow;
    static readonly string[] ARENA_LABELS   = { "Cozy 30²", "City 60²", "Epic 90²", "Insane 120²" };
    static readonly string[] DENSITY_LABELS = { "Few", "Normal", "Many" };
    static readonly string[] STYLE_LABELS   = { "Chaotic", "Structured" };
    // World Style is hidden until the level generator really uses it
    // (set to true to show the row again).
    const bool SHOW_WORLD_STYLE = false;
    static readonly string[] TOWER_LABELS   = { "Flat", "Mixed", "Towers" };
    static readonly int[]    SETS_VALUES    = { 2, 4, 6 };
    static readonly string[] SETS_LABELS    = { "2", "4", "6" };
    static readonly int[]    HINTS_VALUES   = { 0, 1, 2, 3 };
    static readonly string[] HINTS_LABELS   = { "0", "1", "2", "3" };

    // Player count selection
    private int _playerCountCursor;

    // Character selection
    private int _totalPlayers;
    private int _confirmedPlayers;   // player count of the last FINISHED character selection
    private int _charPickingPlayer;
    private int[] _playerCharIndex;
    private int _charCursor;
    private bool _allPicked;
    private static readonly string[] CHAR_NAMES = { "Frank", "Ginny", "Barley", "Ino" };

    // First visit (nothing picked yet): player 1 = Frank, 2 = Ginny, 3 = Barley, 4 = Ino.
    public static string DefaultCharacter(int player) => CHAR_NAMES[Mathf.Clamp(player - 1, 0, CHAR_NAMES.Length - 1)];

    // Input debounce
    private float _inputCooldown;
    private const float INPUT_DELAY = 0.18f;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    void Start()
    {
        // Clean up leftovers from an unfinished match (e.g. exit to menu
        // during the set-transition fade) so a new match starts at set 1.
        if (SetCarrier.Instance != null) Destroy(SetCarrier.Instance.gameObject);
        if (PlayerManager.Instance != null) Destroy(PlayerManager.Instance.gameObject);

        _arenaIndex        = PlayerPrefs.GetInt(PREF_ARENA,   1);   // 1 = City, same default as LevelGenerator
        _densityIndex      = PlayerPrefs.GetInt(PREF_DENSITY, 30);
        _styleIndex        = PlayerPrefs.GetInt(PREF_STYLE,   0);
        _towerChanceIndex  = PlayerPrefs.GetInt(PREF_TOWERS,  50);
        _inspectionTime    = PlayerPrefs.GetInt(PREF_INSPECT, 30);
        _musicVolume       = PlayerPrefs.GetInt(PREF_MUSIC,   80);
        _sfxVolume         = PlayerPrefs.GetInt(PREF_SFX,     80);
        _setsIndex         = System.Array.IndexOf(SETS_VALUES, PlayerPrefs.GetInt(PREF_SETS, DEFAULT_SETS));
        if (_setsIndex < 0) _setsIndex = 1;
        _hintsIndex        = System.Array.IndexOf(HINTS_VALUES, PlayerPrefs.GetInt(PREF_HINTS, 0));
        if (_hintsIndex < 0) _hintsIndex = 0;
        _totalPlayers      = Mathf.Clamp(PlayerPrefs.GetInt(PREF_PLAYERS, 2), 1, 4);
        _confirmedPlayers  = _totalPlayers;
        _lookSensitivity   = Mathf.Clamp(PlayerPrefs.GetInt(PREF_LOOK, 100), 25, 300);

        _playerCharIndex = new int[5];
        for (int i = 1; i <= 4; i++) _playerCharIndex[i] = -1;

        ShowMain();
        ApplyVolumes();
        if (characterPreview != null) characterPreview.ShowCharacter(0);
        StartCoroutine(FadeIn());
    }

    void ApplyVolumes()
    {
        AudioListener.volume = 1f;
        MusicManager music = MusicManager.Instance;
        if (music != null) music.SetVolume(_musicVolume / 100f);
        PlayerPrefs.SetInt(PREF_SFX, _sfxVolume);
    }

    string Dim(string s)    => $"<color=#FFFFFF>{s}</color>";
    string Label(string s)  => $"<color=#FFFFFF>{s}</color>";
    string Taken(string s)  => $"<color=#{ColorUtility.ToHtmlStringRGB(colorTaken)}>{s}</color>";
    string Active(string s) => $"<color=#{ColorUtility.ToHtmlStringRGB(colorActive)}><b>{s}</b></color>";

    void Update()
    {
        if (_isTransitioning) return;
        _inputCooldown -= Time.unscaledDeltaTime;

        switch (_state)
        {
            case MenuState.Main:            HandleMainInput();        break;
            case MenuState.MakeYourWorld:   HandleWorldInput();       break;
            case MenuState.HowToPlay:       HandleHowToPlayInput();   break;
            case MenuState.PlayerCount:     HandlePlayerCountInput(); break;
            case MenuState.SelectCharacter: HandleCharInput();        break;
        }
    }

    // ── Input helpers ─────────────────────────────────────────────────────────

    bool Nav(bool up)
    {
        if (_inputCooldown > 0f) return false;
        bool k = up
            ? (Keyboard.current?.upArrowKey.wasPressedThisFrame   == true || Keyboard.current?.wKey.wasPressedThisFrame == true)
            : (Keyboard.current?.downArrowKey.wasPressedThisFrame  == true || Keyboard.current?.sKey.wasPressedThisFrame == true);
        bool g = Gamepad.current != null && (up
            ? (Gamepad.current.dpad.up.wasPressedThisFrame   || Gamepad.current.leftStick.up.wasPressedThisFrame)
            : (Gamepad.current.dpad.down.wasPressedThisFrame || Gamepad.current.leftStick.down.wasPressedThisFrame));
        bool pressed = k || g;
        if (pressed) { _inputCooldown = INPUT_DELAY; menuAudio?.PlayNavigate(); }
        return pressed;
    }

    bool NavH(bool right)
    {
        if (_inputCooldown > 0f) return false;

        bool kPress = right
            ? (Keyboard.current?.rightArrowKey.wasPressedThisFrame == true || Keyboard.current?.dKey.wasPressedThisFrame == true)
            : (Keyboard.current?.leftArrowKey.wasPressedThisFrame  == true || Keyboard.current?.aKey.wasPressedThisFrame == true);
        bool gPress = Gamepad.current != null && (right
            ? (Gamepad.current.dpad.right.wasPressedThisFrame || Gamepad.current.leftStick.right.wasPressedThisFrame)
            : (Gamepad.current.dpad.left.wasPressedThisFrame  || Gamepad.current.leftStick.left.wasPressedThisFrame));

        bool kHold = right
            ? (Keyboard.current?.rightArrowKey.isPressed == true || Keyboard.current?.dKey.isPressed == true)
            : (Keyboard.current?.leftArrowKey.isPressed  == true || Keyboard.current?.aKey.isPressed == true);
        bool gHold = Gamepad.current != null && (right
            ? (Gamepad.current.dpad.right.isPressed || Gamepad.current.leftStick.right.isPressed)
            : (Gamepad.current.dpad.left.isPressed  || Gamepad.current.leftStick.left.isPressed));

        if (kPress || gPress) { _inputCooldown = 0.4f;       menuAudio?.PlayNavigate(); return true; }
        if (kHold  || gHold)  { _inputCooldown = INPUT_DELAY; menuAudio?.PlayNavigate(); return true; }
        return false;
    }

    bool Confirm()
    {
        return (Keyboard.current?.enterKey.wasPressedThisFrame  == true ||
                Keyboard.current?.spaceKey.wasPressedThisFrame  == true) ||
               (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
    }

    bool Back()
    {
        return (Keyboard.current?.escapeKey.wasPressedThisFrame == true) ||
               (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
    }

    // ── Main menu ─────────────────────────────────────────────────────────────

    void ShowMain()
    {
        _state = MenuState.Main;
        mainMenuPanel?.SetActive(true);
        worldPanel?.SetActive(false);
        characterPanel?.SetActive(false);
        DrawMain();
    }

    void DrawMain()
    {
        if (mainMenuText == null) return;
        if (titleText != null) titleText.text = "BLASTRUNNER";

        var sb = new StringBuilder();
        sb.AppendLine();
        for (int i = 0; i < MAIN_ITEMS.Length; i++)
        {
            if (i == _mainIndex)
                sb.AppendLine(Active("► " + MAIN_ITEMS[i]));
            else
                sb.AppendLine("  " + MAIN_ITEMS[i]);
        }
        mainMenuText.text = sb.ToString();
    }

    void HandleMainInput()
    {
        if (Nav(up: true))  { _mainIndex = (_mainIndex - 1 + MAIN_ITEMS.Length) % MAIN_ITEMS.Length; DrawMain(); }
        if (Nav(up: false)) { _mainIndex = (_mainIndex + 1) % MAIN_ITEMS.Length; DrawMain(); }
        if (Confirm())       { menuAudio?.PlayConfirm(); ConfirmMain(); }
    }

    void ConfirmMain()
    {
        switch (_mainIndex)
        {
            case 0: ShowWorld();                 break;
            case 1: ShowHowToPlay();             break;
            case 2: ShowPlayerCount();           break;
            case 3: StartCoroutine(StartGame()); break;
            case 4: Application.Quit();          break;
        }
    }

    // ── How to Play ───────────────────────────────────────────────────────────

    void ShowHowToPlay()
    {
        _state = MenuState.HowToPlay;
        _slideIndex = 0;
        mainMenuPanel?.SetActive(false);
        howToPlayPanel?.SetActive(true);
        if (slideHint != null) slideHint.text = "◄ ► to navigate    B / Esc to exit";
        DrawSlide();
    }

    void HandleHowToPlayInput()
    {
        if (Back())
        {
            menuAudio?.PlayBack();
            howToPlayPanel?.SetActive(false);
            ShowMain();
            return;
        }

        if (NavH(right: true))
        {
            int count = howToPlaySlides != null ? howToPlaySlides.Length : 0;
            if (count > 0)
            {
                _slideIndex = (_slideIndex + 1) % count;
                menuAudio?.PlayNavigate();
                DrawSlide();
            }
        }
        else if (NavH(right: false))
        {
            int count = howToPlaySlides != null ? howToPlaySlides.Length : 0;
            if (count > 0)
            {
                _slideIndex = (_slideIndex - 1 + count) % count;
                menuAudio?.PlayNavigate();
                DrawSlide();
            }
        }
    }

    void DrawSlide()
    {
        if (howToPlaySlides == null || howToPlaySlides.Length == 0)
        {
            if (slideCaption != null) slideCaption.text = "No slides configured.";
            if (slideCounter != null) slideCounter.text = "";
            if (slideImage != null) slideImage.enabled = false;
            return;
        }

        _slideIndex = Mathf.Clamp(_slideIndex, 0, howToPlaySlides.Length - 1);
        HowToPlaySlide slide = howToPlaySlides[_slideIndex];

        if (slideImage != null)
        {
            slideImage.sprite = slide.image;
            slideImage.enabled = (slide.image != null);
            slideImage.preserveAspect = true;
        }
        if (slideCaption != null) slideCaption.text = slide.caption ?? "";
        if (slideCounter != null) slideCounter.text = (_slideIndex + 1) + " / " + howToPlaySlides.Length;
    }

    // ── Create Your World ─────────────────────────────────────────────────────

    void ShowWorld()
    {
        _state = MenuState.MakeYourWorld;
        _worldRow = 0;
        mainMenuPanel?.SetActive(false);
        worldPanel?.SetActive(true);
        characterPanel?.SetActive(false);
        DrawWorld();
    }

    void DrawWorld()
    {
        if (worldMenuText == null) return;
        var sb = new StringBuilder();
        sb.AppendLine("CREATE YOUR WORLD\n");

        string ar = (_worldRow == 0) ? "► " : "  ";
        string arLabel = _worldRow == 0 ? Active(ar + "Arena Size:      ") : Label(ar + "Arena Size:      ");
        sb.Append(arLabel);
        for (int i = 0; i < ARENA_LABELS.Length; i++)
            sb.Append(i == _arenaIndex ? Active("[" + ARENA_LABELS[i] + "]") + "  " : Dim(ARENA_LABELS[i]) + "  ");
        sb.AppendLine();

        if (SHOW_WORLD_STYLE)
        {
            string sr = (_worldRow == 1) ? "► " : "  ";
            string srLabel = _worldRow == 1 ? Active(sr + "World Style:     ") : Label(sr + "World Style:     ");
            sb.Append(srLabel);
            for (int i = 0; i < STYLE_LABELS.Length; i++)
                sb.Append(i == _styleIndex ? Active("[" + STYLE_LABELS[i] + "]") + "  " : Dim(STYLE_LABELS[i]) + "  ");
            sb.AppendLine();
        }

        string dr = (_worldRow == 2) ? "► " : "  ";
        string drVal = _worldRow == 2 ? Active("[" + _densityIndex + "%]") : Label("[" + _densityIndex + "%]");
        sb.AppendLine((_worldRow == 2 ? Active(dr + "Block Density:   ") : Label(dr + "Block Density:   ")) + drVal);

        string tr = (_worldRow == 3) ? "► " : "  ";
        string trVal = _worldRow == 3 ? Active("[" + _towerChanceIndex + "%]") : Label("[" + _towerChanceIndex + "%]");
        sb.AppendLine((_worldRow == 3 ? Active(tr + "Tower Chance:    ") : Label(tr + "Tower Chance:    ")) + trVal);

        string ir = (_worldRow == 4) ? "► " : "  ";
        string irVal = _worldRow == 4 ? Active("[" + _inspectionTime + "s]") : Label("[" + _inspectionTime + "s]");
        sb.AppendLine((_worldRow == 4 ? Active(ir + "Inspection Time: ") : Label(ir + "Inspection Time: ")) + irVal);

        string setr = (_worldRow == 5) ? "► " : "  ";
        string setrLabel = _worldRow == 5 ? Active(setr + "Total Sets:      ") : Label(setr + "Total Sets:      ");
        sb.Append(setrLabel);
        for (int i = 0; i < SETS_LABELS.Length; i++)
            sb.Append(i == _setsIndex ? Active("[" + SETS_LABELS[i] + "]") + "  " : Dim(SETS_LABELS[i]) + "  ");
        sb.AppendLine();

        string hr = (_worldRow == 6) ? "► " : "  ";
        string hrLabel = _worldRow == 6 ? Active(hr + "Hints per Turn:  ") : Label(hr + "Hints per Turn:  ");
        sb.Append(hrLabel);
        for (int i = 0; i < HINTS_LABELS.Length; i++)
            sb.Append(i == _hintsIndex ? Active("[" + HINTS_LABELS[i] + "]") + "  " : Dim(HINTS_LABELS[i]) + "  ");
        sb.AppendLine();

        sb.AppendLine();

        string mr = (_worldRow == 7) ? "► " : "  ";
        string mrVal = _worldRow == 7 ? Active("[" + _musicVolume + "%]") : Label("[" + _musicVolume + "%]");
        sb.AppendLine((_worldRow == 7 ? Active(mr + "Music Volume:    ") : Label(mr + "Music Volume:    ")) + mrVal);

        string sfxr = (_worldRow == 8) ? "► " : "  ";
        string sfxVal = _worldRow == 8 ? Active("[" + _sfxVolume + "%]") : Label("[" + _sfxVolume + "%]");
        sb.AppendLine((_worldRow == 8 ? Active(sfxr + "SFX Volume:      ") : Label(sfxr + "SFX Volume:      ")) + sfxVal);

        string lr = (_worldRow == 9) ? "► " : "  ";
        string lrVal = _worldRow == 9 ? Active("[" + _lookSensitivity + "%]") : Label("[" + _lookSensitivity + "%]");
        sb.AppendLine((_worldRow == 9 ? Active(lr + "Look Sensitivity:") : Label(lr + "Look Sensitivity:")) + lrVal);

        worldMenuText.text = sb.ToString();
    }

    void HandleWorldInput()
    {
        if (Nav(up: true))  { _worldRow = (_worldRow - 1 + 10) % 10; if (!SHOW_WORLD_STYLE && _worldRow == 1) _worldRow = 0; DrawWorld(); }
        if (Nav(up: false)) { _worldRow = (_worldRow + 1) % 10; if (!SHOW_WORLD_STYLE && _worldRow == 1) _worldRow = 2; DrawWorld(); }

        if (NavH(right: true))
        {
            if      (_worldRow == 0) _arenaIndex       = (_arenaIndex      + 1) % ARENA_LABELS.Length;
            else if (_worldRow == 1) _styleIndex       = (_styleIndex      + 1) % STYLE_LABELS.Length;
            else if (_worldRow == 2) _densityIndex     = Mathf.Min(_densityIndex     + 5, 100);
            else if (_worldRow == 3) _towerChanceIndex = Mathf.Min(_towerChanceIndex + 5, 100);
            else if (_worldRow == 4) _inspectionTime   = Mathf.Min(_inspectionTime   + 5, 60);
            else if (_worldRow == 5) _setsIndex        = (_setsIndex       + 1) % SETS_LABELS.Length;
            else if (_worldRow == 6) _hintsIndex       = (_hintsIndex      + 1) % HINTS_LABELS.Length;
            else if (_worldRow == 7) { _musicVolume    = Mathf.Min(_musicVolume      + 5, 100); ApplyVolumes(); }
            else if (_worldRow == 8) { _sfxVolume      = Mathf.Min(_sfxVolume        + 5, 100); ApplyVolumes(); }
            else                       _lookSensitivity = Mathf.Min(_lookSensitivity + 25, 300);
            DrawWorld();
        }
        if (NavH(right: false))
        {
            if      (_worldRow == 0) _arenaIndex       = (_arenaIndex      - 1 + ARENA_LABELS.Length) % ARENA_LABELS.Length;
            else if (_worldRow == 1) _styleIndex       = (_styleIndex      - 1 + STYLE_LABELS.Length) % STYLE_LABELS.Length;
            else if (_worldRow == 2) _densityIndex     = Mathf.Max(_densityIndex     - 5, 0);
            else if (_worldRow == 3) _towerChanceIndex = Mathf.Max(_towerChanceIndex - 5, 0);
            else if (_worldRow == 4) _inspectionTime   = Mathf.Max(_inspectionTime   - 5, 0);
            else if (_worldRow == 5) _setsIndex        = (_setsIndex       - 1 + SETS_LABELS.Length)  % SETS_LABELS.Length;
            else if (_worldRow == 6) _hintsIndex       = (_hintsIndex      - 1 + HINTS_LABELS.Length) % HINTS_LABELS.Length;
            else if (_worldRow == 7) { _musicVolume    = Mathf.Max(_musicVolume      - 5, 0); ApplyVolumes(); }
            else if (_worldRow == 8) { _sfxVolume      = Mathf.Max(_sfxVolume        - 5, 0); ApplyVolumes(); }
            else                       _lookSensitivity = Mathf.Max(_lookSensitivity - 25, 25);
            DrawWorld();
        }

        if (Back() || Confirm())
        {
            menuAudio?.PlayBack();
            PlayerPrefs.SetInt(PREF_ARENA,   _arenaIndex);
            PlayerPrefs.SetInt(PREF_DENSITY, _densityIndex);
            PlayerPrefs.SetInt(PREF_STYLE,   _styleIndex);
            PlayerPrefs.SetInt(PREF_TOWERS,  _towerChanceIndex);
            PlayerPrefs.SetInt(PREF_INSPECT, _inspectionTime);
            PlayerPrefs.SetInt(PREF_SETS,    SETS_VALUES[_setsIndex]);
            PlayerPrefs.SetInt(PREF_HINTS,   HINTS_VALUES[_hintsIndex]);
            PlayerPrefs.SetInt(PREF_MUSIC,   _musicVolume);
            PlayerPrefs.SetInt(PREF_SFX,     _sfxVolume);
            PlayerPrefs.SetInt(PREF_LOOK,    _lookSensitivity);
            PlayerPrefs.Save();
            ShowMain();
        }
    }

    // ── Player count ──────────────────────────────────────────────────────────

    void ShowPlayerCount()
    {
        for (int i = 1; i <= 4; i++) _playerCharIndex[i] = -1;
        _allPicked = false;
        _charPickingPlayer = 1;
        _charCursor = 0;

        _playerCountCursor = Mathf.Clamp(_totalPlayers, 1, 4);
        _state = MenuState.PlayerCount;
        mainMenuPanel?.SetActive(false);
        worldPanel?.SetActive(false);
        characterPanel?.SetActive(true);
        DrawPlayerCount();
    }

    void DrawPlayerCount()
    {
        if (characterMenuText == null) return;
        var sb = new StringBuilder();
        sb.AppendLine("SELECT YOUR CHARACTER\n");
        sb.AppendLine("HOW MANY PLAYERS?\n");
        sb.Append("  ");
        for (int i = 1; i <= 4; i++)
        {
            if (i == _playerCountCursor)
                sb.Append(Active("[" + i + "]") + "  ");
            else
                sb.Append(i.ToString() + "  ");
        }
        sb.AppendLine();
        characterMenuText.text = sb.ToString();
    }

    void HandlePlayerCountInput()
    {
        // Scrolling only moves the cursor. The player count is used once you
        // press Confirm, and only kept once every player has picked a character.
        if (NavH(right: true))  { _playerCountCursor = Mathf.Min(_playerCountCursor + 1, 4); DrawPlayerCount(); }
        if (NavH(right: false)) { _playerCountCursor = Mathf.Max(_playerCountCursor - 1, 1); DrawPlayerCount(); }

        if (Confirm())
        {
            menuAudio?.PlayConfirm();
            _totalPlayers = _playerCountCursor;
            ShowCharSelect();
        }

        // Back out: go back to the players (and characters) you had before.
        if (Back()) { menuAudio?.PlayBack(); _totalPlayers = _confirmedPlayers; ShowMain(); }
    }

    // ── Select Character ──────────────────────────────────────────────────────

    void ShowCharSelect()
    {
        for (int i = 1; i <= 4; i++) _playerCharIndex[i] = -1;
        _charPickingPlayer = 1;
        _charCursor = 0;
        _allPicked = false;

        _state = MenuState.SelectCharacter;
        mainMenuPanel?.SetActive(false);
        worldPanel?.SetActive(false);
        characterPanel?.SetActive(true);
        DrawCharSelect();
    }

    void DrawCharSelect()
    {
        if (characterMenuText == null) return;
        var sb = new StringBuilder();
        sb.AppendLine("SELECT CHARACTER\n");

        if (_allPicked)
        {
            sb.AppendLine("All players ready!\n");
            for (int p = 1; p <= _totalPlayers; p++)
            {
                int ci = _playerCharIndex[p];
                string nm = (ci >= 0 && ci < CHAR_NAMES.Length) ? CHAR_NAMES[ci] : "?";
                sb.AppendLine("  Player " + p + ": " + Active(nm));
            }
            sb.AppendLine("\n" + Active("A / Enter") + " confirm    " + Active("B / Esc") + " change");
            characterMenuText.text = sb.ToString();

            // Keep the last selected character in the preview
            int last = _playerCharIndex[_totalPlayers];
            if (characterPreview != null && last >= 0)
                characterPreview.ShowCharacter(last);
            return;
        }

        sb.AppendLine("Player " + _charPickingPlayer + " — choose:\n");

        for (int i = 0; i < CHAR_NAMES.Length; i++)
        {
            bool taken = IsCharTaken(i);
            if (taken)
                sb.AppendLine((i == _charCursor ? "► " : "  ") + Taken(CHAR_NAMES[i]));
            else if (i == _charCursor)
                sb.AppendLine(Active("► " + CHAR_NAMES[i]));
            else
                sb.AppendLine("  " + CHAR_NAMES[i]);
        }

        characterMenuText.text = sb.ToString();

        // Update the 3D preview to show the highlighted character
        if (characterPreview != null)
            characterPreview.ShowCharacter(_charCursor);
    }

    bool IsCharTaken(int charIndex)
    {
        for (int p = 1; p < _charPickingPlayer; p++)
            if (_playerCharIndex[p] == charIndex) return true;
        return false;
    }

    void HandleCharInput()
    {
        // After the final pick: A confirms (to main), B re-picks the last player
        if (_allPicked)
        {
            if (Confirm())
            {
                menuAudio?.PlayConfirm();
                ShowMain();
                return;
            }
            if (Back())
            {
                menuAudio?.PlayBack();
                _allPicked = false;
                ShowPlayerCount();
            }
            return;
        }

        if (Nav(up: true))
        {
            _charCursor = (_charCursor - 1 + CHAR_NAMES.Length) % CHAR_NAMES.Length;
            DrawCharSelect();
        }
        if (Nav(up: false))
        {
            _charCursor = (_charCursor + 1) % CHAR_NAMES.Length;
            DrawCharSelect();
        }

        if (Confirm() && !IsCharTaken(_charCursor))
        {
            menuAudio?.PlayConfirm();
            _playerCharIndex[_charPickingPlayer] = _charCursor;

            if (_charPickingPlayer >= _totalPlayers)
            {
                SaveCharacterSelections();
                _confirmedPlayers = _totalPlayers;
                PlayerPrefs.SetInt(PREF_PLAYERS, _totalPlayers);
                PlayerPrefs.Save();
                _allPicked = true;
                DrawCharSelect();
            }
            else
            {
                _charPickingPlayer++;
                _charCursor = 0;
                while (_charCursor < CHAR_NAMES.Length - 1 && IsCharTaken(_charCursor))
                    _charCursor++;
                DrawCharSelect();
            }
        }

        if (Back())
        {
            menuAudio?.PlayBack();
            ShowPlayerCount();
        }
    }

    void SaveCharacterSelections()
    {
        for (int p = 1; p <= _totalPlayers; p++)
        {
            int ci = _playerCharIndex[p];
            string name = (ci >= 0 && ci < CHAR_NAMES.Length) ? CHAR_NAMES[ci] : CHAR_NAMES[p - 1];
            PlayerPrefs.SetString(PREF_CHAR + p, name);
        }
        PlayerPrefs.Save();
    }

    // ── Scene loading ─────────────────────────────────────────────────────────

    IEnumerator FadeIn()
    {
        if (fadeCanvasGroup == null) yield break;
        fadeCanvasGroup.alpha = 1f;
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            fadeCanvasGroup.alpha = 1f - (t / fadeDuration);
            yield return null;
        }
        fadeCanvasGroup.alpha = 0f;
    }

    public IEnumerator StartGame()
    {
        if (_isTransitioning) yield break;
        _isTransitioning = true;

        PlayerPrefs.SetInt(PREF_PLAYERS, _totalPlayers);
        PlayerPrefs.Save();

        // Fade out start screen track — Level_01 will be silent until player lands
        MusicManager music = MusicManager.Instance;
        if (music != null) music.PrepareForGameplay(fadeDuration);

        if (fadeCanvasGroup != null)
        {
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.deltaTime;
                fadeCanvasGroup.alpha = t / fadeDuration;
                yield return null;
            }
            fadeCanvasGroup.alpha = 1f;
        }

        SceneManager.LoadScene(gameSceneName);
    }

    public void OnStartButtonPressed()
    {
        if (!_isTransitioning)
            StartCoroutine(StartGame());
    }
}

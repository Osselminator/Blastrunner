using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.InputSystem;

/// <summary>
/// Manages the full game flow for Blastrunner.
/// OnLevelReady() is called by LevelGenerator when blocks have settled.
/// </summary>
public class TurnManager : MonoBehaviour
{
    public enum GameState
    {
        WaitingToStart,
        Inspection,
        Running,
        BetweenTurns,
        BetweenSets,
        GameOver,
        LoadingNextSet   // Continue was pressed on set results; waiting for the reload
    }

    [Header("Players")]
    public int totalPlayers = 2;
    public string[] playerNames = { "Frank", "Ginny", "Barley", "Ino" };

    [Header("Sets")]
    public int totalSets = 4;

    [Header("References")]
    public GameTimer gameTimer;
    public LevelGenerator levelGenerator;
    public FallRespawn fallRespawn;
    public BombAssembler bombAssembler;
    public ColourManager colourManager;
    public CharacterSelector characterSelector;

    [Header("UI")]
    public TextMeshProUGUI playerInfoText;
    public TextMeshProUGUI roundResultsText;
    public GameObject roundResultsPanel;
    public TextMeshProUGUI gameOverText;
    public GameObject gameOverPanel;

    // Internal state
    private GameState _state = GameState.WaitingToStart;
    private int _currentSet = 1;
    private int _turnInSet = 1;
    private int _currentPlayer = 1;
    private int[] _setWins;
    private float[,] _allTimes;
    private float[] _currentSetTimes;
    private bool _blockResultsInput = false;
    private bool _turnFinished = false;

    void Start()
    {
        if (characterSelector == null)
            characterSelector = FindAnyObjectByType<CharacterSelector>();
        // Not linked in the scene, so parts picked up before a Regenerate were still counted.
        if (bombAssembler == null)
            bombAssembler = FindAnyObjectByType<BombAssembler>();

        totalPlayers = Mathf.Clamp(PlayerPrefs.GetInt(StartScreen.PREF_PLAYERS, totalPlayers), 1, 4);
        totalSets    = Mathf.Max(1, PlayerPrefs.GetInt(StartScreen.PREF_SETS, StartScreen.DEFAULT_SETS));

        for (int i = 0; i < totalPlayers; i++)
        {
            string saved = PlayerPrefs.GetString(StartScreen.PREF_CHAR + (i + 1), "");
            if (!string.IsNullOrEmpty(saved))
                playerNames[i] = saved;
        }

        _setWins = new int[totalPlayers + 1];
        _allTimes = new float[totalSets + 1, totalPlayers + 1];
        _currentSetTimes = new float[totalPlayers + 1];

        // If a SetCarrier exists, we're continuing from a previous set — restore state
        SetCarrier carrier = FindAnyObjectByType<SetCarrier>();
        if (carrier != null)
        {
            _currentSet     = carrier.CurrentSet;
            _currentPlayer  = carrier.StartingPlayer;
            for (int i = 1; i <= totalPlayers; i++)
                if (i < carrier.SetWins.Length)
                    _setWins[i] = carrier.SetWins[i];

            // Restore time history (was reset by the scene reload's fresh _allTimes allocation)
            if (carrier.FlattenedTimes != null)
            {
                int stride = totalPlayers + 1;
                for (int s = 0; s <= totalSets; s++)
                    for (int p = 0; p <= totalPlayers; p++)
                    {
                        int idx = s * stride + p;
                        if (idx < carrier.FlattenedTimes.Length)
                            _allTimes[s, p] = carrier.FlattenedTimes[idx];
                    }
            }

            Destroy(carrier.gameObject);
        }

        if (roundResultsPanel != null) roundResultsPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        if (playerInfoText != null) playerInfoText.fontStyle |= TMPro.FontStyles.UpperCase;
        if (roundResultsText != null) roundResultsText.fontStyle |= TMPro.FontStyles.UpperCase;
        if (gameOverText != null) gameOverText.fontStyle |= TMPro.FontStyles.UpperCase;

        StartCoroutine(StartWithDelay());
    }

    System.Collections.IEnumerator StartWithDelay()
    {
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        StartSet();
    }

    // -------------------------------------------------------------------------
    // Helper — get player name
    // -------------------------------------------------------------------------
    string PlayerName(int playerIndex)
    {
        if (playerNames != null && playerIndex - 1 < playerNames.Length)
            return playerNames[playerIndex - 1];
        return "Player " + playerIndex;
    }

    // Cyan-highlighted player name for results screens
    string ColoredPlayerName(int playerIndex)
    {
        return "<color=#00D4FF>" + PlayerName(playerIndex) + "</color>";
    }

    int InspectionPlayerForSet(int setNumber)
    {
        return ((setNumber - 1) % totalPlayers) + 1;
    }

    // -------------------------------------------------------------------------
    // Start a new set
    // -------------------------------------------------------------------------
    void StartSet()
    {
        _turnInSet = 1;
        _currentPlayer = InspectionPlayerForSet(_currentSet);

        // Swap to the inspection player's character and re-arm the glide,
        // so set 2+ starts with the correct mesh and isn't stuck in LevelStart.
        SetupCharacterForSet();

        if (playerInfoText != null) playerInfoText.gameObject.SetActive(false);
        if (gameTimer != null) gameTimer.HideUI();

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            PlayerController pc = player.GetComponent<PlayerController>();
            if (cc != null) cc.enabled = false;
            if (pc != null) pc.FreezeMovement(true);
            player.transform.position = new Vector3(0f, 75f, 0f);
            if (pc != null) pc.ResetGroundedState();

            CharacterDissolve dissolve = player.GetComponentInChildren<CharacterDissolve>();
            if (dissolve != null) dissolve.ResetDissolve();
        }

        if (colourManager != null)
            colourManager.ApplyRandomScheme();

        if (levelGenerator != null)
            levelGenerator.GenerateLevel();
    }

    // -------------------------------------------------------------------------
    // Called by LevelGenerator when all blocks have settled
    // -------------------------------------------------------------------------
    public void OnLevelReady()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null && fallRespawn != null)
            fallRespawn.UpdateSpawnPoint(player.transform.position, player.transform.rotation);

        if (playerInfoText != null) playerInfoText.gameObject.SetActive(true);
        if (gameTimer != null) gameTimer.ShowUI();

        StartCoroutine(WaitForLandingThenStartTurn());
    }

    System.Collections.IEnumerator WaitForLandingThenStartTurn()
    {
        GameObject player = GameObject.FindWithTag("Player");
        PlayerController pc = player != null ? player.GetComponent<PlayerController>() : null;

        if (pc != null)
            while (!pc.IsGrounded)
                yield return null;

        StartTurn();
    }

    // Swaps to the current player's character at set start, then re-arms the
    // LevelStart glide. The swap is instant, so no frames need to pass between.
    void SetupCharacterForSet()
    {
        if (characterSelector != null)
            characterSelector.SelectCharacter(_currentPlayer);

        GameObject p = GameObject.FindWithTag("Player");
        if (p != null)
        {
            PlayerAnimatorController pac = p.GetComponentInChildren<PlayerAnimatorController>();
            if (pac != null) pac.ResetLevelStart();
        }
    }

    // -------------------------------------------------------------------------
    // Start a turn for the current player
    // -------------------------------------------------------------------------
    void StartTurn()
    {
        _turnFinished = false;
        if (playerInfoText != null)
            playerInfoText.text = ColoredPlayerName(_currentPlayer) + "\nSet " + _currentSet + " of " + totalSets;

        if (roundResultsPanel != null) roundResultsPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        // Swap character mesh for current player (only needed for turn 2+)
        if (characterSelector != null && _turnInSet > 1)
        {
            characterSelector.SelectCharacter(_currentPlayer);

            // Turn 2+ teleports to spawn (no glide-in), so skip the LevelStart float
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                PlayerAnimatorController pac = p.GetComponentInChildren<PlayerAnimatorController>();
                if (pac != null) pac.SkipLevelStart();
            }
        }

        if (bombAssembler != null)
            bombAssembler.ResetAssembler();

        if (_turnInSet > 1)
        {
            LevelSpawnPoint spawn = FindAnyObjectByType<LevelSpawnPoint>();
            if (spawn != null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    CharacterController cc = player.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    player.transform.position = spawn.transform.position;
                    player.transform.rotation = spawn.transform.rotation;
                    if (cc != null) cc.enabled = true;

                    // Lift any freeze carried over from the previous player's exit
                    PlayerController pc = player.GetComponent<PlayerController>();
                    if (pc != null) pc.FreezeMovement(false);

                    // Reset dissolve so the next character starts solid and the
                    // _dissolving guard clears (turns 2+ don't pass through ReleasePlayer)
                    CharacterDissolve dissolve = player.GetComponentInChildren<CharacterDissolve>();
                    if (dissolve != null) dissolve.ResetDissolve();

                    CharacterAudio audio = player.GetComponentInChildren<CharacterAudio>();
                    if (audio != null) audio.ResumeAudio();
                }

                if (fallRespawn != null)
                    fallRespawn.UpdateSpawnPoint(spawn.transform.position, spawn.transform.rotation);
            }
        }

        DeliveryZone dz = FindAnyObjectByType<DeliveryZone>();
        if (dz != null) dz.ResetZone();

        LevelExit exit = FindAnyObjectByType<LevelExit>();
        if (exit != null)
        {
            exit.ResetExit();
            if (_turnInSet >= 2)
                exit.RandomiseExitPosition();
        }

        if (_turnInSet > 1 && levelGenerator != null)
            levelGenerator.ResetCollectibles();

        if (gameTimer != null)
            gameTimer.ResetTimer();

        if (_turnInSet == 1)
        {
            _state = GameState.Inspection;
            if (gameTimer != null)
                gameTimer.StartInspection();
        }
        else
        {
            _state = GameState.Running;
            if (gameTimer != null)
                gameTimer.StartRun();
            OnInspectionEnded();
        }
    }

    // -------------------------------------------------------------------------
    // Called by GameTimer when inspection ends
    // -------------------------------------------------------------------------
    public void OnInspectionEnded()
    {
        _state = GameState.Running;
    }

    // -------------------------------------------------------------------------
    // Called by LevelExit when player finishes
    // -------------------------------------------------------------------------
    public void OnPlayerFinished()
    {
        if (_turnFinished) return;
        if (_state != GameState.Running && _state != GameState.Inspection) return;
        _turnFinished = true;

        _state = GameState.BetweenTurns;

        if (gameTimer != null)
        {
            gameTimer.StopTimer();
            _currentSetTimes[_currentPlayer] = gameTimer.RunTime;
            _allTimes[_currentSet, _currentPlayer] = gameTimer.RunTime;
        }

        if (_turnInSet < totalPlayers)
            ShowBetweenTurns();
        else
        {
            _state = GameState.BetweenSets;
            EndSet();
        }
    }

    // -------------------------------------------------------------------------
    // Show results between turns
    // -------------------------------------------------------------------------
    void ShowBetweenTurns()
    {
        _blockResultsInput = true;
        if (roundResultsPanel != null) roundResultsPanel.SetActive(true);

        int nextPlayer = (_currentPlayer % totalPlayers) + 1;

        string results = ColoredPlayerName(_currentPlayer) + " finished!\n";
        results += "Time: " + _currentSetTimes[_currentPlayer].ToString("F2") + "s\n\n";
        results += "<size=110%><color=#FF3A1A>Pass controller to</color></size> " + ColoredPlayerName(nextPlayer) + "<size=110%><color=#FF3A1A>!</color></size>\n\n";
        results += ColoredPlayerName(nextPlayer) + " starts instantly!\n\n";
        results += "Press A / Start / Enter to GO!";

        if (roundResultsText != null)
            roundResultsText.text = results;
    }

    // -------------------------------------------------------------------------
    // End of set
    // -------------------------------------------------------------------------
    void EndSet()
    {
        _blockResultsInput = true;
        int winner = 1;
        float bestTime = _currentSetTimes[1];
        for (int i = 2; i <= totalPlayers; i++)
        {
            if (_currentSetTimes[i] < bestTime)
            {
                bestTime = _currentSetTimes[i];
                winner = i;
            }
        }

        _setWins[winner]++;

        if (roundResultsPanel != null) roundResultsPanel.SetActive(true);

        int nextSet = _currentSet + 1;
        int nextInspector = InspectionPlayerForSet(nextSet);

        string results = "Set " + _currentSet + " Results!\n\n";
        for (int i = 1; i <= totalPlayers; i++)
            results += ColoredPlayerName(i) + ": " + _currentSetTimes[i].ToString("F2") + "s\n";

        results += "\nSet Winner: " + ColoredPlayerName(winner) + "!\n\n";
        results += "Score:  ";
        for (int i = 1; i <= totalPlayers; i++)
            results += ColoredPlayerName(i) + ": " + _setWins[i] + "  ";

        if (nextSet <= totalSets)
        {
            if (nextInspector == _currentPlayer)
                results += "\n\n" + ColoredPlayerName(nextInspector) + " <size=110%><color=#FF3A1A>keep the controller!</color></size>\n";
            else
                results += "\n\n<size=110%><color=#FF3A1A>Pass controller to</color></size> " + ColoredPlayerName(nextInspector) + "<size=110%><color=#FF3A1A>!</color></size>\n";
            results += ColoredPlayerName(nextInspector) + " inspects next set.\n";
        }

        results += "\nPress A / Start / Enter to GO!";

        if (roundResultsText != null)
            roundResultsText.text = results;

        _state = GameState.BetweenSets;
    }

    // -------------------------------------------------------------------------
    // Update
    // -------------------------------------------------------------------------
    void Update()
    {
        // Paused (or just un-paused this frame): ignore all buttons here.
        if (PauseManager.GameplayInputBlocked) return;

        if (_state == GameState.BetweenTurns || _state == GameState.BetweenSets)
        {
            if (_blockResultsInput) { _blockResultsInput = false; return; }

            if (ContinuePressed())
                ContinueAfterResults();

            return;
        }

        // Game Over: after a short pause (so button mashing doesn't skip the
        // results), Enter / Start / A goes back to the main menu.
        if (_state == GameState.GameOver)
        {
            if (Time.unscaledTime - _gameOverShownAt < GAME_OVER_INPUT_DELAY) return;
            PauseManager pm = GetComponent<PauseManager>();
            if (pm == null) pm = FindAnyObjectByType<PauseManager>();
            if (pm != null && !pm.IsPaused && ContinuePressed())   // A also confirms in the pause menu
                pm.ExitToMenu();
        }
    }

    const float GAME_OVER_INPUT_DELAY = 1.5f;
    float _gameOverShownAt;

    static bool ContinuePressed() =>
        (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) ||
        (Gamepad.current != null && (Gamepad.current.startButton.wasPressedThisFrame ||
                                     Gamepad.current.buttonSouth.wasPressedThisFrame));

    // -------------------------------------------------------------------------
    // Restart current set
    // -------------------------------------------------------------------------
    public void RestartSet()
    {
        if (!CanRegenerate) return;

        // New level is dropping: nothing to continue or finish until it's ready.
        _state = GameState.WaitingToStart;
        _turnFinished = false;

        for (int i = 1; i <= totalPlayers; i++)
            _currentSetTimes[i] = 0f;

        _turnInSet = 1;
        _currentPlayer = InspectionPlayerForSet(_currentSet);

        if (roundResultsPanel != null) roundResultsPanel.SetActive(false);
        if (gameTimer != null) gameTimer.ResetTimer();
        if (bombAssembler != null) bombAssembler.ResetAssembler();
        if (playerInfoText != null) playerInfoText.gameObject.SetActive(false);
        if (gameTimer != null) gameTimer.HideUI();

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            PlayerController pc = player.GetComponent<PlayerController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = new Vector3(0f, 65f, 0f);
            if (pc != null) pc.ResetGroundedState();

            CharacterDissolve dissolve = player.GetComponentInChildren<CharacterDissolve>();
            if (dissolve != null) dissolve.ResetDissolve();
        }

        if (colourManager != null)
            colourManager.ApplyRandomScheme();

        if (levelGenerator != null)
            levelGenerator.GenerateLevel();
    }

    void ContinueAfterResults()
    {
        if (_state == GameState.BetweenTurns)
        {
            _turnInSet++;
            _currentPlayer = (_currentPlayer % totalPlayers) + 1;
            StartTurn();
        }
        else if (_state == GameState.BetweenSets)
        {
            // Player chose to continue — fade out the set's music now
            if (MusicManager.Instance != null) MusicManager.Instance.FadeOutForSetEnd();

            if (roundResultsPanel != null) roundResultsPanel.SetActive(false);

            if (_currentSet >= totalSets)
            {
                int overallWinner = 1;
                for (int i = 2; i <= totalPlayers; i++)
                    if (_setWins[i] > _setWins[overallWinner])
                        overallWinner = i;
                ShowGameOver(overallWinner);
            }
            else
            {
                _currentSet++;

                // Create a carrier to pass scores and sequence to the fresh scene
                GameObject carrierObj = new GameObject("SetCarrier");
                SetCarrier carrier = carrierObj.AddComponent<SetCarrier>();
                carrier.CurrentSet      = _currentSet;
                carrier.StartingPlayer  = InspectionPlayerForSet(_currentSet);
                carrier.TotalPlayers    = totalPlayers;
                carrier.TotalSets       = totalSets;
                carrier.SetWins         = new int[totalPlayers + 1];
                for (int i = 1; i <= totalPlayers; i++)
                    carrier.SetWins[i] = _setWins[i];

                // Carry the full time history across the scene reload
                int stride = totalPlayers + 1;
                carrier.FlattenedTimes = new float[(totalSets + 1) * stride];
                for (int s = 0; s <= totalSets; s++)
                    for (int p = 0; p <= totalPlayers; p++)
                        carrier.FlattenedTimes[s * stride + p] = _allTimes[s, p];

                // Ignore further Continue presses while we wait (stops a double
                // press from running this again and flashing Game Over).
                _state = GameState.LoadingNextSet;

                // Wait for the music fade to finish before reloading the scene.
                StartCoroutine(ReloadAfterFade(1.5f));
            }
        }
    }

    System.Collections.IEnumerator ReloadAfterFade(float delay)
    {
        yield return new WaitForSeconds(delay);
        PlayerManager.ClearForReload();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // -------------------------------------------------------------------------
    // Game Over
    // -------------------------------------------------------------------------
    void ShowGameOver(int winner)
    {
        _state = GameState.GameOver;
        _gameOverShownAt = Time.unscaledTime;

        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        if (roundResultsPanel != null) roundResultsPanel.SetActive(false);

        string results = "GAME OVER!\n\n";
        results += "*** " + ColoredPlayerName(winner) + " WINS! ***\n\n";

        float[] totalTimes = new float[totalPlayers + 1];
        for (int i = 1; i <= totalPlayers; i++)
            for (int s = 1; s <= _currentSet; s++)
                totalTimes[i] += _allTimes[s, i];

        int fastestPlayer = 1;
        for (int i = 2; i <= totalPlayers; i++)
            if (totalTimes[i] < totalTimes[fastestPlayer]) fastestPlayer = i;

        results += "Sets Won:\n";
        for (int i = 1; i <= totalPlayers; i++)
            results += "  " + ColoredPlayerName(i) + ": " + _setWins[i] + " sets\n";

        results += "\nTotal Time:\n";
        for (int i = 1; i <= totalPlayers; i++)
        {
            string marker = (i == fastestPlayer) ? " <<" : "";
            results += "  " + ColoredPlayerName(i) + ": " + totalTimes[i].ToString("F2") + "s" + marker + "\n";
        }

        results += "\n── Time History ──\n\n";
        results += "           ";
        for (int i = 1; i <= totalPlayers; i++)
            results += PlayerName(i).PadRight(12);
        results += "\n─────────────────────────────────────────\n";

        for (int s = 1; s <= _currentSet; s++)
        {
            int setWinner = 1;
            float best = _allTimes[s, 1];
            for (int p = 2; p <= totalPlayers; p++)
                if (_allTimes[s, p] < best) { best = _allTimes[s, p]; setWinner = p; }

            results += "Set " + s + ": ";
            for (int p = 1; p <= totalPlayers; p++)
            {
                string timeStr = _allTimes[s, p].ToString("F2") + "s";
                if (p == setWinner) timeStr += "<<";
                results += timeStr.PadRight(12);
            }
            results += "\n";
        }

        results += "\n<size=160%><color=#FF3A1A>What a game!</color></size>";
        results += "\n\nPress A / Start / Enter for the menu";

        if (gameOverText != null)
            gameOverText.text = results;
    }

    // -------------------------------------------------------------------------
    // Called by LevelGenerator when last block starts dropping
    // -------------------------------------------------------------------------
    public void ReleasePlayer()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            PlayerController pc = player.GetComponent<PlayerController>();
            if (cc != null) cc.enabled = true;
            if (pc != null) pc.FreezeMovement(false);

            // Re-arm LevelStart immediately before glide so the animator is in the
            // correct state regardless of what ran during inspection/between-sets.
            PlayerAnimatorController pac = player.GetComponentInChildren<PlayerAnimatorController>();
            if (pac != null) pac.ResetLevelStart();

            if (pc != null) pc.StartGlide();

            CharacterDissolve dissolve = player.GetComponentInChildren<CharacterDissolve>();
            if (dissolve != null) dissolve.ResetDissolve();

            CharacterAudio audio = player.GetComponentInChildren<CharacterAudio>();
            if (audio != null) audio.ResumeAudio();
        }
    }

    public int CurrentPlayer => _currentPlayer;
    public int CurrentSet => _currentSet;
    public int TurnInSet => _turnInSet;
    public GameState State => _state;

    // Only player 1 may ask for a new level, and only until their run has ended.
    public bool CanRegenerate => _turnInSet == 1 &&
        (_state == GameState.WaitingToStart || _state == GameState.Inspection || _state == GameState.Running);
    public bool IsGameOver => _state == GameState.GameOver;
    public bool IsShowingRoundResults => _state == GameState.BetweenSets;
}

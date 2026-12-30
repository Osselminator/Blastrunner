using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;

/// <summary>
/// Handles the inspection countdown and run timer.
/// Attach to a Canvas UI object.
/// </summary>
public class GameTimer : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI inspectionText;
    public TextMeshProUGUI goText;

    [Header("Settings")]
    public float inspectionDuration = 30f;

    [Header("Hint Penalty")]
    [Tooltip("Colour of the timer while a hint beam is active.")]
    public Color penaltyColor = new Color(1f, 0.25f, 0.1f); // hot orange-red
    private Color _normalColor = Color.white;
    private bool _penaltyActive = false;

    // Internal state
    private float _runTimer = 0f;
    private float _inspectionTimer = 0f;
    private bool _isInspecting = false;
    private bool _isRunning = false;

    // Last displayed values — strings are only rebuilt when these change
    private int _lastInspectionSecond = int.MinValue;
    private int _lastTimerCentiseconds = int.MinValue;

    public float RunTime => _runTimer;
    public bool IsRunning => _isRunning;
    public bool IsInspecting => _isInspecting;

    void Start()
    {
        // Read inspection duration from player settings
        inspectionDuration = PlayerPrefs.GetInt("InspectionTime", 30);

        if (inspectionText != null) inspectionText.fontStyle |= TMPro.FontStyles.UpperCase;
        if (goText != null) goText.fontStyle |= TMPro.FontStyles.UpperCase;
        if (timerText != null)
        {
            timerText.fontStyle |= TMPro.FontStyles.UpperCase;
            _normalColor = timerText.color;
        }
    }

    // -------------------------------------------------------------------------
    // Hint penalty — HintSystem calls these while its beam is active
    // -------------------------------------------------------------------------
    public void SetHintPenaltyActive(bool active)
    {
        _penaltyActive = active;
        if (timerText != null)
            timerText.color = active ? penaltyColor : _normalColor;
    }

    public void AddPenaltyTime(float seconds)
    {
        if (!_isRunning) return;
        _runTimer += seconds;
    }

    void Update()
    {
        // While paused, buttons must not skip the drop or start the run.
        bool inputAllowed = !PauseManager.GameplayInputBlocked;

        // Pre-inspection: while blocks are still dropping, allow Y to fast-forward the drop
        if (!_isInspecting && !_isRunning)
        {
            bool dropSkipPressed = inputAllowed && (
                (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame));

            if (dropSkipPressed)
            {
                LevelGenerator lg = FindAnyObjectByType<LevelGenerator>();
                if (lg != null) lg.SkipIntro();
            }
        }

        if (_isInspecting)
        {
            _inspectionTimer -= Time.deltaTime;

            if (inspectionText != null)
            {
                int second = Mathf.CeilToInt(_inspectionTimer);
                if (second != _lastInspectionSecond)
                {
                    _lastInspectionSecond = second;
                    inspectionText.text = "INSPECT\n" + second.ToString() + "s\n\nPRESS Y / ENTER TO GO!";
                }
            }
            else
                Debug.LogWarning("InspectionText is not assigned!");

            if (_inspectionTimer <= 0f)
                StartRun();

            bool skipPressed = inputAllowed && (
                (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame));

            if (skipPressed)
                StartRun();
        }

        if (_isRunning)
        {
            _runTimer += Time.deltaTime;

            if (timerText != null)
            {
                int centi = (int)(_runTimer * 100f);
                if (centi != _lastTimerCentiseconds)
                {
                    _lastTimerCentiseconds = centi;
                    timerText.text = FormatTime(_runTimer);
                }
            }
            else
                Debug.LogWarning("TimerText is not assigned!");
        }
    }

    // -------------------------------------------------------------------------
    // Move the proposed spawn position so it's not inside any BombPart's
    // detection radius. Each violating part pushes the spawn away horizontally
    // by the needed amount + a small margin. Preserves Y.
    // -------------------------------------------------------------------------
    Vector3 NudgeSpawnAwayFromParts(Vector3 proposedSpawn)
    {
        const float MARGIN = 0.5f; // extra clearance beyond detectionRadius

        BombPart[] parts = FindObjectsByType<BombPart>();
        if (parts == null || parts.Length == 0) return proposedSpawn;

        Vector3 spawn = proposedSpawn;

        // Up to 3 passes — each iteration resolves the closest collision until
        // no part is too close (or we give up and accept the best we have).
        for (int pass = 0; pass < 3; pass++)
        {
            BombPart closest = null;
            float closestDist = float.MaxValue;
            float closestRadius = 0f;

            foreach (BombPart p in parts)
            {
                if (p == null) continue;
                if (p.IsCollected) continue;

                Vector3 toSpawn = spawn - p.transform.position;
                toSpawn.y = 0f; // only horizontal
                float dist = toSpawn.magnitude;
                float threshold = p.detectionRadius + MARGIN;

                if (dist < threshold && dist < closestDist)
                {
                    closestDist = dist;
                    closest = p;
                    closestRadius = threshold;
                }
            }

            if (closest == null) break; // no more collisions, we're safe

            // Push spawn away from this part to just outside its threshold.
            Vector3 dir = spawn - closest.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward; // edge case: exactly on top
            dir.Normalize();

            spawn = closest.transform.position + dir * closestRadius;
            spawn.y = proposedSpawn.y; // keep original Y
        }

        return spawn;
    }

    // -------------------------------------------------------------------------
    // Start inspection phase — hide spawn particles!
    // -------------------------------------------------------------------------
    public void StartInspection()
    {
        _runTimer = 0f;
        _inspectionTimer = inspectionDuration;
        _isInspecting = true;
        _isRunning = false;
        _lastInspectionSecond = int.MinValue;
        _lastTimerCentiseconds = int.MinValue;

        if (goText != null) goText.gameObject.SetActive(false);
        if (timerText != null) timerText.text = "0.00s";
        if (inspectionText != null) inspectionText.gameObject.SetActive(true);

        // Grass and step stones grow in during inspection
        LevelGenerator levelGen = FindAnyObjectByType<LevelGenerator>();
        if (levelGen != null)
        {
            levelGen.TriggerGrassGrow();
            levelGen.TriggerStepStonesReveal();
        }

        // Hide spawn particles during inspection
        LevelSpawnPoint spawnPoint = FindAnyObjectByType<LevelSpawnPoint>();
        if (spawnPoint != null)
        {
            ParticleSystem ps = spawnPoint.GetComponentInChildren<ParticleSystem>();
            if (ps != null) ps.Stop();
        }
    }

    // -------------------------------------------------------------------------
    // GO! — save spawn point, show particles, start timer
    // -------------------------------------------------------------------------
    public void StartRun()
    {
        // Prevent double firing
        if (!_isInspecting && _isRunning) return;

        _isInspecting = false;
        _isRunning = true;

        if (inspectionText != null) inspectionText.gameObject.SetActive(false);

        if (goText != null)
        {
            goText.gameObject.SetActive(true);
            goText.text = "GO!";
            Invoke("HideGoText", 1.5f);
        }

        // Save spawn point at player's current position
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            PlayerController pc = player.GetComponent<PlayerController>();

            // If mid-air, use last grounded position rather than teleporting the player
            Vector3 spawnPos = (pc != null && !pc.IsGrounded)
                ? pc.LastGroundedPosition
                : player.transform.position;
            Quaternion spawnRot = (pc != null && !pc.IsGrounded)
                ? pc.LastGroundedRotation
                : player.transform.rotation;

            // Only the inspection player (turn 1) sets the shared spawn point.
            // Later players in the set all start from that same spot, so we
            // must NOT overwrite it on their runs.
            TurnManager tmForSpawn = FindAnyObjectByType<TurnManager>();
            bool isInspectionTurn = (tmForSpawn == null) || (tmForSpawn.TurnInSet <= 1);

            LevelSpawnPoint spawnPoint = FindAnyObjectByType<LevelSpawnPoint>();

            if (isInspectionTurn)
            {
                // Nudge the spawn position away from any bomb part within the
                // pickup detection radius. Otherwise the part would be collected
                // mid-glide-settle and attach to the player in a broken pose.
                spawnPos = NudgeSpawnAwayFromParts(spawnPos);

                // Player 1 chooses the spawn — store it and set their fall-respawn there.
                FallRespawn fr = player.GetComponent<FallRespawn>();
                if (fr != null)
                    fr.UpdateSpawnPoint(spawnPos, spawnRot);

                // Also teleport the player to the corrected spawn so the run
                // actually starts from the safe position, not the original one.
                CharacterController cc = player.GetComponent<CharacterController>();
                bool ccWasEnabled = cc != null && cc.enabled;
                if (cc != null) cc.enabled = false;
                player.transform.position = spawnPos;
                if (cc != null) cc.enabled = ccWasEnabled;

                if (spawnPoint != null)
                {
                    spawnPoint.transform.position = spawnPos;
                    ParticleSystem ps = spawnPoint.GetComponentInChildren<ParticleSystem>();
                    if (ps != null) ps.Play();
                }
            }
            else
            {
                // Turns 2+: use player 1's spawn point for fall-respawn too,
                // and just replay the particles there.
                if (spawnPoint != null)
                {
                    FallRespawn fr = player.GetComponent<FallRespawn>();
                    if (fr != null)
                        fr.UpdateSpawnPoint(spawnPoint.transform.position, spawnPoint.transform.rotation);

                    ParticleSystem ps = spawnPoint.GetComponentInChildren<ParticleSystem>();
                    if (ps != null) ps.Play();
                }
            }
        }

        // Tell TurnManager inspection ended!
        TurnManager tm = FindAnyObjectByType<TurnManager>();
        if (tm != null) tm.OnInspectionEnded();
    }

    // -------------------------------------------------------------------------
    // Called by LevelExit when player exits
    // -------------------------------------------------------------------------
    public void StopTimer()
    {
        _isRunning = false;
    }

    void HideGoText()
    {
        if (goText != null) goText.gameObject.SetActive(false);
    }

    // -------------------------------------------------------------------------
    // Reset for next player
    // -------------------------------------------------------------------------
    public void ResetTimer()
    {
        _runTimer = 0f;
        _inspectionTimer = inspectionDuration;
        _isInspecting = false;
        _isRunning = false;
        _lastInspectionSecond = int.MinValue;
        _lastTimerCentiseconds = int.MinValue;
        _penaltyActive = false;

        if (timerText != null)
        {
            timerText.text = "0.00s";
            timerText.color = _normalColor;
        }
        if (inspectionText != null) inspectionText.gameObject.SetActive(false);
        if (goText != null) goText.gameObject.SetActive(false);
    }

    string FormatTime(float time)
    {
        return time.ToString("F2") + "s";
    }

    public void HideUI()
    {
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (inspectionText != null) inspectionText.gameObject.SetActive(false);
        if (goText != null) goText.gameObject.SetActive(false);
    }

    public void ShowUI()
    {
        if (timerText != null) timerText.gameObject.SetActive(true);
    }
}

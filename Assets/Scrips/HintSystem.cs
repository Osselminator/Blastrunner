using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Hint system — press X to toggle a beam above the nearest uncollected bomb part.
/// While the beam is active, the run timer accrues a penalty (timer turns red).
/// Beam auto-cancels when the targeted part is collected.
/// Number of hints per turn is set in StartScreen (PREF_HINTS, default 0).
/// HUD shows up to 3 eye icons; each swaps from open to crossed when used.
/// </summary>
public class HintSystem : MonoBehaviour
{
    [Header("Beam")]
    [Tooltip("Particle prefab spawned at the bomb part's position. Pivot at the base, beam shoots up.")]
    public GameObject beamPrefab;

    [Header("HUD — Eye Icons")]
    [Tooltip("The three eye Images in the HUD. Order: leftmost first.")]
    public Image[] eyeImages = new Image[3];
    [Tooltip("Sprite for an unused (available) hint — open eye.")]
    public Sprite eyeOpenSprite;
    [Tooltip("Sprite for a used hint — crossed-out eye.")]
    public Sprite eyeCrossedSprite;

    [Header("HUD — Optional Text (fallback)")]
    [Tooltip("Optional TMP text fallback if eye icons aren't assigned.")]
    public TextMeshProUGUI hintText;
    public Color availableColor = Color.white;
    public Color usedColor = new Color(0.4f, 0.4f, 0.4f);

    [Header("Settings")]
    [Tooltip("Fallback hints per turn if no PlayerPrefs value is set. Normally overridden by Create Your World menu.")]
    public int defaultHintsPerTurn = 0;
    [Tooltip("Maximum distance to search for an uncollected part. 0 = unlimited.")]
    public float maxSearchDistance = 0f;
    [Tooltip("Vertical offset added to the spawn position.")]
    public float verticalOffset = 0f;
    [Tooltip("Penalty multiplier: 1.0 = real-time bleed. Increase for harsher cost.")]
    public float penaltyMultiplier = 1f;

    private GameObject _activeBeam = null;
    private BombPart _targetedPart = null;
    private GameTimer _gameTimer;
    private int _hintsPerTurn = 0;
    private int _hintsUsedThisTurn = 0;
    private bool _wasRunningLastFrame = false;

    void Start()
    {
        _hintsPerTurn = PlayerPrefs.GetInt(StartScreen.PREF_HINTS, defaultHintsPerTurn);
        UpdateHintUI();
    }

    void Update()
    {
        if (_gameTimer == null) _gameTimer = FindAnyObjectByType<GameTimer>();
        bool running = _gameTimer != null && _gameTimer.IsRunning;

        // Detect run start (false -> true) and reset the per-turn counter
        if (running && !_wasRunningLastFrame)
        {
            _hintsUsedThisTurn = 0;
            UpdateHintUI();
        }
        _wasRunningLastFrame = running;

        // Toggle handling — only while the run is active (not during inspection)
        bool hintPressed =
            (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame) ||
            (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame);
        if (running && hintPressed && !PauseManager.GameplayInputBlocked)
        {
            if (_activeBeam != null)
                DeactivateBeam();
            else if (_hintsUsedThisTurn < _hintsPerTurn)
                TryActivateBeam();
        }

        // Auto-cancel if the run ended (or the level was regenerated), or if the
        // targeted part got collected or destroyed
        if (_activeBeam != null && (!running || _targetedPart == null
            || _targetedPart.IsCollected || !_targetedPart.gameObject.activeInHierarchy))
        {
            DeactivateBeam();
            return;
        }

        // While beam is active, bleed penalty time
        if (_activeBeam != null && running)
            _gameTimer.AddPenaltyTime(Time.deltaTime * penaltyMultiplier);
    }

    void TryActivateBeam()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) return;

        BombPart nearest = FindNearestUncollectedPart(player.transform.position);
        if (nearest == null)
            return;

        if (beamPrefab == null)
        {
            Debug.LogWarning("HintSystem: beamPrefab not assigned in Inspector");
            return;
        }

        Vector3 spawnPos = nearest.transform.position + Vector3.up * verticalOffset;
        _activeBeam = Instantiate(beamPrefab, spawnPos, Quaternion.identity);
        _targetedPart = nearest;
        _hintsUsedThisTurn++;

        if (_gameTimer != null) _gameTimer.SetHintPenaltyActive(true);
        UpdateHintUI();
    }

    void DeactivateBeam()
    {
        if (_activeBeam != null)
        {
            Destroy(_activeBeam);
            _activeBeam = null;
        }
        _targetedPart = null;
        if (_gameTimer != null) _gameTimer.SetHintPenaltyActive(false);
    }

    void UpdateHintUI()
    {
        // Drive the three eye icons
        if (eyeImages != null)
        {
            for (int i = 0; i < eyeImages.Length; i++)
            {
                Image img = eyeImages[i];
                if (img == null) continue;

                bool slotInUse = i < _hintsPerTurn;
                img.gameObject.SetActive(slotInUse);

                if (slotInUse)
                {
                    bool used = i < _hintsUsedThisTurn;
                    img.sprite = used ? eyeCrossedSprite : eyeOpenSprite;
                }
            }
        }

        // Fallback text (if assigned)
        if (hintText != null)
        {
            bool available = _hintsUsedThisTurn < _hintsPerTurn;
            hintText.color = available ? availableColor : usedColor;
            hintText.text = "HINT " + (_hintsPerTurn - _hintsUsedThisTurn) + "/" + _hintsPerTurn;
        }
    }

    BombPart FindNearestUncollectedPart(Vector3 from)
    {
        BombPart[] all = FindObjectsByType<BombPart>();
        BombPart best = null;
        float bestDist = float.MaxValue;

        foreach (BombPart p in all)
        {
            if (p == null) continue;
            if (p.IsCollected) continue;
            if (!p.gameObject.activeInHierarchy) continue;

            float d = Vector3.Distance(from, p.transform.position);
            if (maxSearchDistance > 0f && d > maxSearchDistance) continue;

            if (d < bestDist)
            {
                bestDist = d;
                best = p;
            }
        }

        return best;
    }
}

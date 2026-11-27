using UnityEngine;
using System.Collections;

/// <summary>
/// Handles the level exit.
/// - Hidden until bomb detonates
/// - Geometry boings in on unlock, then FX starts
/// - Detects player by distance
/// - Notifies TurnManager when player exits
/// Attach to the Exit root object.
/// </summary>
public class LevelExit : MonoBehaviour
{
    [Header("Settings")]
    public float exitRadius = 3f;
    public float exitCenterOffset = 2f;

    [Header("Auto-Center on Exit")]
    [Tooltip("Smoothly move the player to the egg center when they trigger the exit, for a clean exit angle.")]
    public bool autoCenterPlayer = true;
    [Tooltip("How long the smooth lerp to the egg center takes (seconds).")]
    public float centerLerpDuration = 0.2f;

    [Header("References")]
    public GameObject exitGeometry;
    public GameObject exitEffect;

    [Header("Reveal Animation")]
    public float revealDuration = 0.6f;
    public AnimationCurve revealCurve = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.5f, 1.3f),
        new Keyframe(0.75f, 0.9f),
        new Keyframe(1f, 1f)
    );

    [Header("Audio")]
    public AudioClip revealSound;
    [Range(0f, 1f)] public float revealVolume = 1f;
    [Tooltip("Seconds to wait after coffin explosion before playing reveal sound.")]
    public float revealSoundDelay = 1f;
    public AudioClip exitSound;
    [Range(0f, 1f)] public float exitVolume = 1f;

    // Internal state
    private bool _isUnlocked = false;
    private bool _isLoading = false;
    private Vector3 _originalGeometryScale;
    private Renderer[] _geometryRenderers;
    private AudioSource _audioSource;

    void Awake()
    {
        if (exitGeometry != null)
            _originalGeometryScale = exitGeometry.transform.localScale;
        else
            _originalGeometryScale = Vector3.one;

        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;
    }

    void Start()
    {
        if (exitGeometry != null)
        {
            _geometryRenderers = exitGeometry.GetComponentsInChildren<Renderer>();
            SetGeometryVisible(false);
        }

        if (exitEffect != null)
            exitEffect.SetActive(false);
    }

    void SetGeometryVisible(bool visible)
    {
        if (_geometryRenderers == null) return;
        foreach (Renderer r in _geometryRenderers)
            if (r != null) r.enabled = visible;
    }

    void Update()
    {
        if (!_isUnlocked || _isLoading) return;

        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) return;

        Vector3 exitCenter = transform.position + Vector3.up * exitCenterOffset;
        float distance = Vector3.Distance(exitCenter, player.transform.position);
        if (distance <= exitRadius)
            TriggerExit();
    }

    // -------------------------------------------------------------------------
    // Called by DeliveryZone when bomb detonates
    // -------------------------------------------------------------------------
    public void UnlockExit()
    {
        _isUnlocked = true;
        RandomiseExitPosition();
        transform.localScale = Vector3.one;
        StartCoroutine(RevealSequence());
    }

    IEnumerator RevealSequence()
    {
        yield return new WaitForSeconds(revealSoundDelay);

        if (revealSound != null)
        {
            float sfxVolume = PlayerPrefs.GetInt("SFXVolume", 80) / 100f;
            _audioSource.PlayOneShot(revealSound, revealVolume * sfxVolume);
        }

        if (exitGeometry != null)
        {
            SetGeometryVisible(true);
            exitGeometry.transform.localScale = Vector3.zero;

            float timer = 0f;
            while (timer < revealDuration)
            {
                timer += Time.deltaTime;
                float t = timer / revealDuration;
                float curveValue = revealCurve.Evaluate(t);
                exitGeometry.transform.localScale = _originalGeometryScale * curveValue;
                yield return null;
            }

            exitGeometry.transform.localScale = _originalGeometryScale;
        }

        if (exitEffect != null)
            exitEffect.SetActive(true);
    }

    // -------------------------------------------------------------------------
    // Reset for next player's turn
    // -------------------------------------------------------------------------
    public void ResetExit()
    {
        _isUnlocked = false;
        _isLoading = false;
        transform.localScale = Vector3.zero;

        if (exitGeometry != null)
        {
            SetGeometryVisible(false);
            exitGeometry.transform.localScale = _originalGeometryScale;
        }

        if (exitEffect != null)
            exitEffect.SetActive(false);
    }

    // -------------------------------------------------------------------------
    // Called by TurnManager before player 2's turn
    // -------------------------------------------------------------------------
    public void RandomiseExitPosition()
    {
        LevelGenerator gen = FindAnyObjectByType<LevelGenerator>();
        if (gen == null)
        {
            Debug.LogWarning("No LevelGenerator found — can't randomise exit position");
            return;
        }

        Vector3 newPos = gen.GetRandomExitPosition();
        transform.position = newPos;
    }

    // -------------------------------------------------------------------------
    // Player reached the exit
    // -------------------------------------------------------------------------
    void TriggerExit()
    {
        _isLoading = true;
        Debug.Log("LevelExit: TriggerExit called!");

        if (exitSound != null)
        {
            float sfxVolume = PlayerPrefs.GetInt("SFXVolume", 80) / 100f;
            _audioSource.PlayOneShot(exitSound, exitVolume * sfxVolume);
        }

        // Freeze movement immediately, silence audio, then lerp to egg center,
        // then start the dissolve and notify TurnManager.
        GameObject exitingPlayer = GameObject.FindWithTag("Player");
        if (exitingPlayer != null)
        {
            PlayerController pc = exitingPlayer.GetComponentInChildren<PlayerController>();
            if (pc != null) pc.FreezeMovement(true);

            CharacterAudio audio = exitingPlayer.GetComponentInChildren<CharacterAudio>();
            if (audio != null) audio.SilenceAll();

            StartCoroutine(ExitSequence(exitingPlayer));
        }
        else
        {
            // No player — just finish
            FinishExit();
        }
    }

    IEnumerator ExitSequence(GameObject exitingPlayer)
    {
        // Smoothly center the player on the egg before dissolving — avoids
        // awkward side-angle exits. Lerps in X, Y, and Z so the player ends
        // exactly at the egg's center regardless of approach height.
        if (autoCenterPlayer && exitingPlayer != null)
        {
            Vector3 startPos = exitingPlayer.transform.position;
            Vector3 targetPos = transform.position + Vector3.up * exitCenterOffset;

            // CharacterController must be disabled during a teleport-style lerp,
            // otherwise it fights the transform changes.
            CharacterController cc = exitingPlayer.GetComponent<CharacterController>();
            bool ccWasEnabled = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;

            float t = 0f;
            while (t < centerLerpDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / centerLerpDuration);
                exitingPlayer.transform.position = Vector3.Lerp(startPos, targetPos, u);
                yield return null;
            }
            exitingPlayer.transform.position = targetPos;

            if (cc != null) cc.enabled = ccWasEnabled;
        }

        // Now run the dissolve and finish
        if (exitingPlayer != null)
        {
            CharacterDissolve dissolve = exitingPlayer.GetComponentInChildren<CharacterDissolve>();
            if (dissolve != null) dissolve.StartDissolve();
        }

        FinishExit();
    }

    void FinishExit()
    {
        TurnManager tm = FindAnyObjectByType<TurnManager>();
        Debug.Log("LevelExit: TurnManager found=" + (tm != null));
        if (tm != null)
            tm.OnPlayerFinished();
        else
        {
            LevelGenerator levelGenerator = FindAnyObjectByType<LevelGenerator>();
            if (levelGenerator != null)
                levelGenerator.GenerateLevel();

            ResetExit();
        }
    }
}

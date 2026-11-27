using System.Collections;
using UnityEngine;

/// <summary>
/// Handles all character sounds for Blastrunner.
/// One clip per animation, except Jump and Idle which pick randomly from a set of variations
/// (avoiding immediate repeats). New sound interrupts current with a short fade.
/// Footsteps are code-driven — alternates Foot_L and Foot_R based on actual velocity.
/// Glide sound loops on a dedicated AudioSource and stops on landing.
/// Attach to o_Ossel. AudioSources are added automatically.
/// </summary>
public class CharacterAudio : MonoBehaviour
{
    [Header("Level Start")]
    public AudioClip levelStartSound;

    [Header("Footsteps")]
    public AudioClip footstepSoundLeft;
    public AudioClip footstepSoundRight;
    [Tooltip("Minimum actual velocity before footsteps play.")]
    [Range(0f, 12f)] public float minSpeedToStep = 1f;
    [Tooltip("Step interval at minimum speed (slow walk).")]
    public float stepIntervalSlow = 0.5f;
    [Tooltip("Step interval at maximum speed (full run).")]
    public float stepIntervalFast = 0.25f;

    [Header("Movement")]
    [Tooltip("Random variations played on jump. Fill in up to 3 — if only 1 or 2 are set, it still works.")]
    public AudioClip[] jumpSounds = new AudioClip[3];
    public AudioClip doubleJumpSound;
    public AudioClip somersaultSound;
    public AudioClip landSoftSound;
    public AudioClip landHardSound;
    public AudioClip edgeWobbleSound;

    [Header("Glide")]
    public AudioClip glideSound;

    [Header("Idle")]
    [Tooltip("Random variations played on idle. Fill in up to 3 — if only 1 or 2 are set, it still works.")]
    public AudioClip[] idleSounds = new AudioClip[3];

    [Header("Gameplay")]
    public AudioClip pickupSound;
    public AudioClip bombArmedSound;
    public AudioClip deliverSound;

    [Header("Settings")]
    [Range(0f, 1f)] public float footstepVolume   = 0.6f;
    [Range(0f, 1f)] public float movementVolume   = 0.8f;
    [Range(0f, 1f)] public float glideVolume      = 0.8f;
    [Range(0f, 1f)] public float idleVolume       = 0.5f;
    [Range(0f, 1f)] public float gameplayVolume   = 1.0f;
    [Range(0f, 0.2f)] public float fadeOutFrames  = 0.05f;

    [Header("Movement/Idle Variation")]
    [Tooltip("Chance (0-1) that a Movement or Idle sound actually plays when triggered. Footsteps and Gameplay sounds (pickup/bomb/deliver) are unaffected.")]
    [Range(0f, 1f)] public float playChance = 0.5f;
    [Tooltip("Random volume variation applied to Movement/Idle sounds, e.g. 0.2 = ±20%.")]
    [Range(0f, 0.5f)] public float volumeVariation = 0.2f;

    private AudioSource _audioSource;
    private AudioSource _glideAudioSource;
    private Coroutine _fadeCoroutine;
    private PlayerController _playerController;
    private CharacterController _characterController;

    // Footstep state
    private bool _isLeftFoot = true;
    private float _stepTimer = 0f;

    // Glide state
    private bool _wasGliding = false;

    // Random-variation state (avoid repeating the same clip twice in a row)
    private int _lastJumpIndex = -1;
    private int _lastIdleIndex = -1;

    // When true, all sound playback is suppressed (set on exit, cleared on resume)
    private bool _silenced = false;

    void Awake()
    {
        // Main AudioSource — one-shot interruptible sounds
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;

        // Glide AudioSource — looping, independent
        _glideAudioSource = gameObject.AddComponent<AudioSource>();
        _glideAudioSource.playOnAwake = false;
        _glideAudioSource.spatialBlend = 0f;
        _glideAudioSource.loop = true;

        _playerController = GetComponentInParent<PlayerController>();
        _characterController = GetComponentInParent<CharacterController>();
    }

    void Update()
    {
        HandleFootsteps();
        HandleGlideSound();
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Code-driven footsteps — uses actual CharacterController velocity
    // ─────────────────────────────────────────────────────────────────────────

    void HandleFootsteps()
    {
        if (_silenced) return;
        if (_playerController == null || _characterController == null) return;
        if (!_playerController.IsGrounded) return;

        Vector3 horizontalVelocity = _characterController.velocity;
        horizontalVelocity.y = 0f;
        float actualSpeed = horizontalVelocity.magnitude;

        if (actualSpeed < minSpeedToStep)
        {
            _stepTimer = 0f;
            return;
        }

        float t = Mathf.InverseLerp(minSpeedToStep, _playerController.SprintSpeed, actualSpeed);
        float interval = Mathf.Lerp(stepIntervalSlow, stepIntervalFast, t);

        _stepTimer += Time.deltaTime;
        if (_stepTimer >= interval)
        {
            _stepTimer = 0f;
            AudioClip clip = _isLeftFoot ? footstepSoundLeft : footstepSoundRight;
            _isLeftFoot = !_isLeftFoot;
            PlaySound(clip, footstepVolume);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Code-driven glide sound — loops while gliding, stops on landing
    // ─────────────────────────────────────────────────────────────────────────

    void HandleGlideSound()
    {
        if (_playerController == null) return;
        if (_silenced) return;

        bool isGliding = _playerController.IsGliding;

        if (isGliding && !_wasGliding)
        {
            // Glide started
            if (glideSound != null)
            {
                float sfxVolume = PlayerPrefs.GetInt("SFXVolume", 80) / 100f;
                _glideAudioSource.clip = glideSound;
                _glideAudioSource.volume = glideVolume * sfxVolume;
                _glideAudioSource.Play();
            }
        }
        else if (!isGliding && _wasGliding)
        {
            // Glide ended — stop and fade out
            StartCoroutine(FadeOutGlide());
        }

        _wasGliding = isGliding;
    }

    IEnumerator FadeOutGlide()
    {
        float startVolume = _glideAudioSource.volume;
        float t = 0f;
        while (t < fadeOutFrames)
        {
            t += Time.deltaTime;
            _glideAudioSource.volume = Mathf.Lerp(startVolume, 0f, t / fadeOutFrames);
            yield return null;
        }
        _glideAudioSource.Stop();
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Animation Events
    // ─────────────────────────────────────────────────────────────────────────

    public void PlayLevelStart()    => PlaySound(levelStartSound,    movementVolume);
    public void PlayJump()          => PlaySoundVaried(PickRandomClip(jumpSounds, ref _lastJumpIndex), movementVolume);
    public void PlayDoubleJump()    => PlaySoundVaried(doubleJumpSound,    movementVolume);
    public void PlaySomersault()    => PlaySoundVaried(somersaultSound,    movementVolume);
    public void PlayLandSoft()      => PlaySoundVaried(landSoftSound,      movementVolume);
    public void PlayLandHard()      => PlaySoundVaried(landHardSound,      movementVolume);
    public void PlayEdgeWobble()    => PlaySoundVaried(edgeWobbleSound,    movementVolume);
    public void PlayIdle()          => PlaySoundVaried(PickRandomClip(idleSounds, ref _lastIdleIndex), idleVolume);
    public void PlayIdleOnce()      => PlaySoundVaried(PickRandomClip(idleSounds, ref _lastIdleIndex), idleVolume);
    public void PlayPickup()        => PlaySound(pickupSound,        gameplayVolume);
    public void PlayBombArmed()     => PlaySound(bombArmedSound,     gameplayVolume);
    public void PlayDeliver()       => PlaySound(deliverSound,       gameplayVolume);
    public void StopIdle()          => StopSound();

    // ─────────────────────────────────────────────────────────────────────────
    // Code-based triggers
    // ─────────────────────────────────────────────────────────────────────────

    public void PlayLand(float fallDistance)
    {
        if (fallDistance > 8f)
            PlaySoundVaried(landHardSound, movementVolume);
        else
            PlaySoundVaried(landSoftSound, movementVolume);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Silence everything — called on level exit so the dissolving character
    // goes quiet (stops looping idle/glide and any one-shot in progress).
    // ─────────────────────────────────────────────────────────────────────────
    public void SilenceAll()
    {
        _silenced = true;

        if (_fadeCoroutine != null)
        {
            StopCoroutine(_fadeCoroutine);
            _fadeCoroutine = null;
        }
        StopAllCoroutines();

        if (_audioSource != null)
        {
            _audioSource.Stop();
            _audioSource.clip = null;
        }
        if (_glideAudioSource != null)
        {
            _glideAudioSource.Stop();
            _glideAudioSource.clip = null;
        }

        _wasGliding = false;
        _stepTimer = 0f;
    }

    // Re-enable audio for the next character's turn.
    public void ResumeAudio()
    {
        _silenced = false;
        _wasGliding = false;
        _stepTimer = 0f;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Internals
    // ─────────────────────────────────────────────────────────────────────────

    // Picks a random clip from an array, avoiding an immediate repeat of the
    // previously played index. Safely handles arrays with empty/null slots
    // (e.g. only 1 or 2 of the 3 variation slots filled in).
    AudioClip PickRandomClip(AudioClip[] clips, ref int lastIndex)
    {
        if (clips == null || clips.Length == 0) return null;

        // Collect indices of non-null clips
        int validCount = 0;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null) validCount++;

        if (validCount == 0) return null;

        if (validCount == 1)
        {
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) { lastIndex = i; return clips[i]; }
        }

        int chosen;
        int safety = 0;
        do
        {
            chosen = Random.Range(0, clips.Length);
            safety++;
        }
        while ((clips[chosen] == null || chosen == lastIndex) && safety < 20);

        // Fallback in the rare case the loop above couldn't find a non-null slot
        if (clips[chosen] == null)
        {
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) { chosen = i; break; }
        }

        lastIndex = chosen;
        return clips[chosen];
    }

    // Used for Movement/Idle sounds only. Randomly skips playback (playChance)
    // and varies the volume a bit (volumeVariation) so repeated triggers feel
    // less mechanical and less "in your face". Footsteps and Gameplay sounds
    // (pickup/bomb/deliver/levelStart) bypass this and always play at full volume.
    void PlaySoundVaried(AudioClip clip, float localVolume)
    {
        if (Random.value > playChance) return;

        float variedVolume = localVolume * Random.Range(1f - volumeVariation, 1f + volumeVariation);
        PlaySound(clip, variedVolume);
    }

    void PlaySound(AudioClip clip, float localVolume)
    {
        if (_silenced) return;
        if (clip == null || _audioSource == null) return;
        float sfxVolume = PlayerPrefs.GetInt("SFXVolume", 80) / 100f;
        float targetVolume = localVolume * sfxVolume;

        if (_fadeCoroutine != null)
            StopCoroutine(_fadeCoroutine);

        _fadeCoroutine = StartCoroutine(FadeAndPlay(clip, targetVolume));
    }

    void StopSound()
    {
        if (_fadeCoroutine != null)
            StopCoroutine(_fadeCoroutine);
        _fadeCoroutine = StartCoroutine(FadeOut());
    }

    IEnumerator FadeAndPlay(AudioClip clip, float targetVolume)
    {
        if (_audioSource.isPlaying)
        {
            float startVolume = _audioSource.volume;
            float t = 0f;
            while (t < fadeOutFrames)
            {
                t += Time.deltaTime;
                _audioSource.volume = Mathf.Lerp(startVolume, 0f, t / fadeOutFrames);
                yield return null;
            }
        }

        _audioSource.Stop();
        _audioSource.clip = clip;
        _audioSource.volume = targetVolume;
        _audioSource.Play();
        _fadeCoroutine = null;
    }

    IEnumerator FadeOut()
    {
        float startVolume = _audioSource.volume;
        float t = 0f;
        while (t < fadeOutFrames)
        {
            t += Time.deltaTime;
            _audioSource.volume = Mathf.Lerp(startVolume, 0f, t / fadeOutFrames);
            yield return null;
        }
        _audioSource.Stop();
        _fadeCoroutine = null;
    }
}

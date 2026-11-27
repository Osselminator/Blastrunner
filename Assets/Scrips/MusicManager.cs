using System.Collections;
using UnityEngine;

/// <summary>
/// Plays a random gameplay playlist.
/// Survives scene loads via DontDestroyOnLoad.
/// Plays a dedicated looping track on the start screen, switches to playlist on game start.
/// Preloads next track before playing to prevent streaming stutter.
/// 
/// Flow:
/// StartScreen     → start screen track loops
/// Level_01 loads  → PrepareForGameplay() — fades out and stops, silence
/// Player lands    → StartGameplayMusic() — starts gameplay playlist
/// Exit to menu    → SwitchToStartScreen() — fades back to start screen track
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MusicManager : MonoBehaviour
{
    [Header("Start Screen")]
    public AudioClip startScreenTrack;

    [Header("Playlist")]
    public AudioClip[] tracks;

    [Header("Settings")]
    public bool playOnStart = true;
    [Range(0f, 1f)]
    public float volume = 0.7f;

    [Header("Preload")]
    [Tooltip("Seconds before track ends to start preloading the next one.")]
    public float preloadAheadSeconds = 3f;

    [Header("Set Music Fades")]
    [Tooltip("Seconds to fade music IN at the GO! moment (first landing of a set).")]
    public float setFadeInDuration = 1.5f;
    [Tooltip("Seconds to fade music OUT when a set ends.")]
    public float setFadeOutDuration = 1.5f;

    private AudioSource _audioSource;
    private int _lastTrackIndex = -1;
    private bool _isOnStartScreen = true;
    private Coroutine _playlistCoroutine;
    private Coroutine _activeFadeCoroutine;
    private bool _setMusicStarted = false;

    public static MusicManager Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        _audioSource = GetComponent<AudioSource>();
        _audioSource.loop = false;
        _audioSource.playOnAwake = false;
        _audioSource.volume = volume;
    }

    void Start()
    {
        if (!playOnStart) return;

        if (startScreenTrack != null)
        {
            _audioSource.clip = startScreenTrack;
            _audioSource.loop = true;
            _audioSource.Play();
        }
        else
            StartPlaylist();
    }

    // ── Playlist ──────────────────────────────────────────────────────────────

    void StartPlaylist()
    {
        if (_playlistCoroutine != null)
            StopCoroutine(_playlistCoroutine);
        _playlistCoroutine = StartCoroutine(PlaylistLoop());
    }

    void StopPlaylist()
    {
        if (_playlistCoroutine != null)
        {
            StopCoroutine(_playlistCoroutine);
            _playlistCoroutine = null;
        }
    }

    IEnumerator PlaylistLoop()
    {
        while (true)
        {
            AudioClip next = PickNextClip();
            if (next == null) yield break;

            yield return StartCoroutine(PreloadClip(next));

            _audioSource.loop = false;
            _audioSource.clip = next;
            _audioSource.volume = volume;
            _audioSource.Play();

            float waitTime = Mathf.Max(0f, next.length - preloadAheadSeconds);
            yield return new WaitForSeconds(waitTime);

            AudioClip upcoming = PickNextClip();
            if (upcoming != null)
                yield return StartCoroutine(PreloadClip(upcoming));

            while (_audioSource.isPlaying)
                yield return null;

            if (upcoming != null)
            {
                _audioSource.clip = upcoming;
                _audioSource.volume = volume;
                _audioSource.Play();

                waitTime = Mathf.Max(0f, upcoming.length - preloadAheadSeconds);
                yield return new WaitForSeconds(waitTime);
            }
        }
    }

    IEnumerator PreloadClip(AudioClip clip)
    {
        if (clip == null) yield break;
        if (clip.loadState == AudioDataLoadState.Loaded) yield break;

        clip.LoadAudioData();
        while (clip.loadState == AudioDataLoadState.Loading)
            yield return null;
    }

    AudioClip PickNextClip()
    {
        if (tracks == null || tracks.Length == 0) return null;
        int index;
        do { index = Random.Range(0, tracks.Length); }
        while (index == _lastTrackIndex && tracks.Length > 1);
        _lastTrackIndex = index;
        return tracks[index];
    }

    // ── Called by StartScreen when loading Level_01 ───────────────────────────
    /// <summary>
    /// Fades out and stops the start screen track.
    /// Level_01 will be silent until StartGameplayMusic() is called on landing.
    /// </summary>
    public void PrepareForGameplay(float fadeDuration = 1f)
    {
        _isOnStartScreen = false;
        _setMusicStarted = false;
        StopPlaylist();
        StartCoroutine(FadeOutAndStop(fadeDuration));
    }

    IEnumerator FadeOutAndStop(float duration)
    {
        float startVol = _audioSource.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            _audioSource.volume = Mathf.Lerp(startVol, 0f, t / duration);
            yield return null;
        }
        _audioSource.Stop();
        _audioSource.loop = false;
        _audioSource.volume = volume;
    }

    // ── Called by PlayerAnimatorController on first landing ───────────────────
    /// <summary>
    /// Starts the gameplay playlist with a fade-in. Only fires once per set —
    /// subsequent turns within the same set don't restart the music.
    /// Call from first landing in Level_01.
    /// </summary>
    public void StartGameplayMusic()
    {
        if (_isOnStartScreen) return;
        if (_setMusicStarted) return;
        _setMusicStarted = true;

        if (_activeFadeCoroutine != null) StopCoroutine(_activeFadeCoroutine);
        _activeFadeCoroutine = StartCoroutine(FadeInGameplayMusic(setFadeInDuration));
    }

    IEnumerator FadeInGameplayMusic(float duration)
    {
        // Start the playlist silent and ramp up
        _audioSource.volume = 0f;
        StartPlaylist();

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            _audioSource.volume = Mathf.Lerp(0f, volume, t / duration);
            yield return null;
        }
        _audioSource.volume = volume;
        _activeFadeCoroutine = null;
    }

    /// <summary>
    /// Fade music out at the end of a set. Called by TurnManager when a set completes.
    /// Resets the per-set started-flag so the next set's first landing triggers a fresh fade-in.
    /// </summary>
    public void FadeOutForSetEnd()
    {
        if (_activeFadeCoroutine != null) StopCoroutine(_activeFadeCoroutine);
        _activeFadeCoroutine = StartCoroutine(FadeOutForSetEndCoroutine(setFadeOutDuration));
    }

    IEnumerator FadeOutForSetEndCoroutine(float duration)
    {
        float startVol = _audioSource.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            _audioSource.volume = Mathf.Lerp(startVol, 0f, t / duration);
            yield return null;
        }
        _audioSource.Stop();
        StopPlaylist();
        _audioSource.volume = volume;
        _setMusicStarted = false; // ready to fade in again on the next set's first landing
        _activeFadeCoroutine = null;
    }

    // ── Called by PauseManager.ExitToMenu() ──────────────────────────────────
    public void SwitchToStartScreen(float fadeDuration = 1f)
    {
        _isOnStartScreen = true;
        StopPlaylist();
        StartCoroutine(FadeAndSwitchToStartScreen(fadeDuration));
    }

    IEnumerator FadeAndSwitchToStartScreen(float duration)
    {
        float startVol = _audioSource.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            _audioSource.volume = Mathf.Lerp(startVol, 0f, t / duration);
            yield return null;
        }
        _audioSource.Stop();
        _audioSource.volume = volume;

        if (startScreenTrack != null)
        {
            _audioSource.clip = startScreenTrack;
            _audioSource.loop = true;
            _audioSource.Play();
        }
    }

    // ── Public API ────────────────────────────────────────────────────────────

    public void PlayRandomTrack() => StartPlaylist();

    public void StopMusic()
    {
        StopPlaylist();
        _audioSource.Stop();
    }

    public void FadeOut(float duration) => StartCoroutine(FadeOutCoroutine(duration));

    IEnumerator FadeOutCoroutine(float duration)
    {
        float startVolume = _audioSource.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            _audioSource.volume = Mathf.Lerp(startVolume, 0f, t / duration);
            yield return null;
        }
        _audioSource.Stop();
        _audioSource.volume = startVolume;
    }

    public void SetVolume(float v)
    {
        volume = v;
        if (_audioSource != null) _audioSource.volume = v;
    }
}

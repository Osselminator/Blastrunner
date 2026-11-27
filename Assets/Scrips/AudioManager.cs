using UnityEngine;

/// <summary>
/// Singleton SFX manager. DontDestroyOnLoad.
/// Plays one-shot SFX at the current SFX volume from PlayerPrefs.
/// AudioListener.volume is never touched — stays at 1.0f always.
/// Music volume is handled exclusively by MusicManager.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private AudioSource _audioSource;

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
        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f; // always 2D
    }

    /// <summary>
    /// Returns current SFX volume from PlayerPrefs. 0.0 - 1.0.
    /// Default 80% if not set.
    /// </summary>
    public static float GetSFXVolume()
    {
        return PlayerPrefs.GetInt("SFXVolume", 80) / 100f;
    }

    /// <summary>
    /// Saves SFX volume to PlayerPrefs. Pass 0.0 - 1.0.
    /// </summary>
    public static void SetSFXVolume(float v)
    {
        PlayerPrefs.SetInt("SFXVolume", Mathf.RoundToInt(Mathf.Clamp01(v) * 100));
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Plays a one-shot SFX clip at current SFX volume.
    /// </summary>
    public void PlaySFX(AudioClip clip)
    {
        if (clip == null || _audioSource == null) return;
        _audioSource.PlayOneShot(clip, GetSFXVolume());
    }

    /// <summary>
    /// Plays a one-shot SFX clip at current SFX volume scaled by a local multiplier.
    /// Use for sounds that need relative quieter/louder treatment (e.g. footsteps vs pickups).
    /// </summary>
    public void PlaySFX(AudioClip clip, float localVolume)
    {
        if (clip == null || _audioSource == null) return;
        _audioSource.PlayOneShot(clip, GetSFXVolume() * localVolume);
    }
}

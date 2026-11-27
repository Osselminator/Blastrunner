using UnityEngine;

/// <summary>
/// Plays UI feedback sounds for the StartScreen menu.
/// Attach to the StartScreen GameObject (or any persistent menu object)
/// and assign the three clips + an AudioSource in the Inspector.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MenuAudio : MonoBehaviour
{
    [Header("Clips")]
    public AudioClip navigateClip;
    public AudioClip confirmClip;
    public AudioClip backClip;

    [Header("Volume")]
    [Range(0f, 1f)]
    public float volume = 1f;

    private AudioSource _source;

    void Awake()
    {
        _source = GetComponent<AudioSource>();
        _source.playOnAwake = false;
    }

    public void PlayNavigate() => Play(navigateClip);
    public void PlayConfirm()  => Play(confirmClip);
    public void PlayBack()     => Play(backClip);

    private void Play(AudioClip clip)
    {
        if (clip != null && _source != null)
            _source.PlayOneShot(clip, volume);
    }
}

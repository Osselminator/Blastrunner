using UnityEngine;
using System.Collections;
using Unity.Cinemachine;

/// <summary>
/// Handles the coffin shattering into 13 physics shards when the bomb is delivered.
/// Attach to the intact coffin GameObject. Reference the shattered prefab in the inspector.
/// </summary>
public class CoffinExplode : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private GameObject shatteredPrefab;

    [Header("Explosion Forces")]
    [SerializeField] private GameObject explosionVFXPrefab;
    [SerializeField] private float explosionForce = 1200f;
    [SerializeField] private float explosionRadius = 3f;
    [SerializeField] private float upwardModifier = 1.8f;
    [SerializeField] private float torqueAmount = 30f;

    [Header("Shard Lifecycle")]
    [SerializeField] private float shardLifetime = 4f;

    [Header("Audio")]
    [SerializeField] private AudioClip explosionSound;
    [Range(0f, 1f)] [SerializeField] private float explosionVolume = 1f;

    // Visual state
    private Renderer[] _intactRenderers;
    private Collider[] _intactColliders;
    private GameObject _currentShattered;
    private bool _exploded = false;
    private AudioSource _audioSource;

    void Awake()
    {
        var allRenderers = GetComponentsInChildren<Renderer>();
        var filtered = new System.Collections.Generic.List<Renderer>();
        foreach (var r in allRenderers)
        {
            if (!(r is ParticleSystemRenderer))
                filtered.Add(r);
        }
        _intactRenderers = filtered.ToArray();
        _intactColliders = GetComponentsInChildren<Collider>();

        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;
    }

    /// <summary>
    /// Called by DeliveryZone when the bomb is delivered.
    /// </summary>
    public void Detonate(Vector3 blastOrigin)
    {
        if (_exploded) return;
        _exploded = true;

        SetIntactVisible(false);

        // Play explosion sound
        if (explosionSound != null)
        {
            float sfxVolume = PlayerPrefs.GetInt("SFXVolume", 80) / 100f;
            _audioSource.PlayOneShot(explosionSound, explosionVolume * sfxVolume);
        }

        // Camera shake
        if (impulseSource != null)
            impulseSource.GenerateImpulseWithForce(1f);

        // Spawn explosion VFX
        if (explosionVFXPrefab != null)
        {
            Vector3 vfxPos = transform.position + Vector3.up * 1.5f;
            Instantiate(explosionVFXPrefab, vfxPos, Quaternion.identity);
        }

        _currentShattered = Instantiate(shatteredPrefab, transform.position, transform.rotation);
        ShardFade fade = _currentShattered.AddComponent<ShardFade>();
        fade.BeginFade();
        ExplosionLight.Flash(transform.position);

        if (ScreenFlash.Instance != null)
            ScreenFlash.Instance.Flash();

        foreach (Rigidbody rb in _currentShattered.GetComponentsInChildren<Rigidbody>())
        {
            rb.isKinematic = false;
            rb.AddExplosionForce(explosionForce, blastOrigin, explosionRadius, upwardModifier, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * torqueAmount, ForceMode.Impulse);
        }

        StartCoroutine(CleanupShards(shardLifetime));
    }

    /// <summary>
    /// Called by TurnManager / DeliveryZone when starting a new turn.
    /// </summary>
    public void ResetCoffin()
    {
        _exploded = false;

        if (_currentShattered != null)
        {
            Destroy(_currentShattered);
            _currentShattered = null;
        }

        SetIntactVisible(true);
    }

    private void SetIntactVisible(bool visible)
    {
        foreach (Renderer r in _intactRenderers)
            if (r != null) r.enabled = visible;

        foreach (Collider c in _intactColliders)
            if (c != null) c.enabled = visible;
    }

    private IEnumerator CleanupShards(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (_currentShattered != null)
            Destroy(_currentShattered);
    }
}

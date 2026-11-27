using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Fades shard renderers from neon to black and transparent after explosion.
/// Attach to the Coffin_Shattered parent or call FadeAll() from CoffinExplode.
/// </summary>
public class ShardFade : MonoBehaviour
{
    [Header("Timing")]
    [SerializeField] private float delayBeforeFade = 1.5f;
    [SerializeField] private float fadeDuration = 2.5f;

    [Header("Colors")]
    [SerializeField] private Color endColor = Color.black;

    public void BeginFade()
    {
        StartCoroutine(FadeRoutine());
    }

    private IEnumerator FadeRoutine()
    {
        // Collect all renderers on shards
        Renderer[] renderers = GetComponentsInChildren<Renderer>();

        // Cache original colors per renderer
        List<Color> startColors = new List<Color>();
        foreach (Renderer r in renderers)
            startColors.Add(r.material.color);

        // Wait before fading
        yield return new WaitForSeconds(delayBeforeFade);

        // Fade out
        float t = 0f;
        MaterialPropertyBlock block = new MaterialPropertyBlock();

        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fadeDuration);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;

                Color current = Color.Lerp(startColors[i], endColor, k);
                current.a = Mathf.Lerp(1f, 0f, k);

                renderers[i].GetPropertyBlock(block);
                block.SetColor("_BaseColor", current);
                block.SetColor("_EmissionColor", Color.Lerp(startColors[i], Color.black, k));
                renderers[i].SetPropertyBlock(block);
            }

            yield return null;
        }

        // Destroy after fade
        Destroy(gameObject);
    }
}
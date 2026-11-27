using UnityEngine;
using System.Collections;

/// <summary>
/// Creates a punchy neon light flash at the coffin explosion point.
/// Call Flash() from CoffinExplode.Detonate().
/// </summary>
public class ExplosionLight : MonoBehaviour
{
    [Header("Light Settings")]
    [SerializeField] private Color lightColor = new Color(1f, 0.95f, 0.4f); // warm neon yellow
    [SerializeField] private float peakIntensity = 15f;
    [SerializeField] private float lightRange = 20f;
    [SerializeField] private float flashDuration = 5f;

    public static void Flash(Vector3 position, Color? color = null)
    {
        GameObject go = new GameObject("ExplosionFlash");
        go.transform.position = position;
        ExplosionLight el = go.AddComponent<ExplosionLight>();
        if (color.HasValue) el.lightColor = color.Value;
        el.StartCoroutine(el.DoFlash());
    }

    IEnumerator DoFlash()
    {
        // Add light component
        Light light = gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = lightColor;
        light.range = lightRange;
        light.intensity = 0f;
        light.shadows = LightShadows.None; // no shadows for perf

        // Quick spike up
        float rampUp = flashDuration * 0.15f;
        float t = 0f;
        while (t < rampUp)
        {
            t += Time.deltaTime;
            light.intensity = Mathf.Lerp(0f, peakIntensity, t / rampUp);
            yield return null;
        }

        // Fade out
        float rampDown = flashDuration * 0.85f;
        t = 0f;
        while (t < rampDown)
        {
            t += Time.deltaTime;
            light.intensity = Mathf.Lerp(peakIntensity, 0f, t / rampDown);
            yield return null;
        }

        Destroy(gameObject);
    }
}
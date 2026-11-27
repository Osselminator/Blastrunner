using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// Triggers a quick full-screen color flash.
/// Call Flash() from anywhere.
/// </summary>
public class ScreenFlash : MonoBehaviour
{
    public static ScreenFlash Instance;

    [SerializeField] private Image flashImage;
    [SerializeField] private float flashDuration = 0.4f;
    [SerializeField] private Color flashColor = new Color(1f, 0.95f, 0.2f, 0.7f);

    void Awake()
    {
        Instance = this;
    }

    public void Flash()
    {
        StartCoroutine(DoFlash());
    }

    IEnumerator DoFlash()
    {
        // Spike to full color instantly
        flashImage.color = flashColor;

        // Fade out
        float t = 0f;
        while (t < flashDuration)
        {
            t += Time.deltaTime;
            float alpha = Mathf.Lerp(flashColor.a, 0f, t / flashDuration);
            flashImage.color = new Color(flashColor.r, flashColor.g, flashColor.b, alpha);
            yield return null;
        }

        flashImage.color = new Color(flashColor.r, flashColor.g, flashColor.b, 0f);
    }
}
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneFader : MonoBehaviour
{
    [Header("References")]
    public Image fadePanel;

    [Header("Settings")]
    public float fadeDuration = 1.5f;

    public static SceneFader Instance;

    void Awake()
    {
        // Make sure only one SceneFader exists
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Start transparent
        if (fadePanel != null)
        {
            fadePanel.color = new Color(0f, 0f, 0f, 0f);
            fadePanel.gameObject.SetActive(false);
        }

        // Listen for scene loads so we can fade back in
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // -------------------------------------------------------------------------
    // Called automatically when a new scene finishes loading
    // -------------------------------------------------------------------------
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(FadeIn());
    }

    // -------------------------------------------------------------------------
    // Fade out to black then load scene
    // -------------------------------------------------------------------------
    public void FadeToScene(int sceneIndex)
    {
        StartCoroutine(FadeAndLoad(sceneIndex));
    }

    public void FadeToScene(string sceneName) => StartCoroutine(FadeAndLoad(sceneName));

    IEnumerator FadeAndLoad(string sceneName)
    {
        fadePanel.gameObject.SetActive(true);
        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.deltaTime;
            fadePanel.color = new Color(0f, 0f, 0f, Mathf.Clamp01(timer / fadeDuration));
            yield return null;
        }
        fadePanel.color = new Color(0f, 0f, 0f, 1f);
        SceneManager.LoadScene(sceneName);
    }

    IEnumerator FadeAndLoad(int sceneIndex)
    {
        fadePanel.gameObject.SetActive(true);

        // Fade to black
        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.deltaTime;
            float alpha = Mathf.Clamp01(timer / fadeDuration);
            fadePanel.color = new Color(0f, 0f, 0f, alpha);
            yield return null;
        }

        fadePanel.color = new Color(0f, 0f, 0f, 1f);
        SceneManager.LoadScene(sceneIndex);
    }

    // -------------------------------------------------------------------------
    // Fade back in after scene loads
    // -------------------------------------------------------------------------
    IEnumerator FadeIn()
    {
        fadePanel.gameObject.SetActive(true);
        fadePanel.color = new Color(0f, 0f, 0f, 1f);

        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.deltaTime;
            float alpha = 1f - Mathf.Clamp01(timer / fadeDuration);
            fadePanel.color = new Color(0f, 0f, 0f, alpha);
            yield return null;
        }

        // Fully transparent — hide the panel
        fadePanel.color = new Color(0f, 0f, 0f, 0f);
        fadePanel.gameObject.SetActive(false);
    }
}

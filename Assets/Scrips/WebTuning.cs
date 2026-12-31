#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Cheaper graphics for the browser version only. Runs by itself after each scene load.
/// The Windows version and the editor never use this.
/// The other half of the browser settings is the "Web" quality level (Web_RPAsset).
/// </summary>
public static class WebTuning
{
    const int BackdropWidth = 1280, BackdropHeight = 720;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded += (scene, mode) => Apply();
    }

    static void Apply()
    {
        foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
        {
            UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.antialiasingQuality = AntialiasingQuality.Low;

            // The blurred city behind the menu doesn't need full HD
            RenderTexture rt = cam.targetTexture;
            if (rt != null && rt.width > BackdropWidth)
            {
                rt.Release();
                rt.width = BackdropWidth;
                rt.height = BackdropHeight;
                rt.Create();
            }
        }

        foreach (Volume volume in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include))
        {
            if (volume.sharedProfile == null) continue;
            if (volume.profile.TryGet(out Bloom bloom)) bloom.highQualityFiltering.Override(false);
            if (volume.profile.TryGet(out DepthOfField dof)) dof.highQualitySampling.Override(false);
        }
    }
}
#endif

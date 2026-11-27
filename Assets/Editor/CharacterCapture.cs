#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

/// <summary>
/// Editor utility to capture the character preview camera as a
/// transparent PNG at 2048x2048.
///
/// HOW TO USE:
/// 1. Enter Play Mode in the StartScreen scene.
/// 2. Navigate to the character you want to capture (so the preview
///    camera is showing that character).
/// 3. In the menu bar: Tools → Capture Character PNG
/// 4. The PNG is saved to Assets/CharacterCaptures/ with a timestamp.
///    It will have a transparent background (bloom and rim included).
///
/// Attach this script anywhere in the project (e.g. an Editor/ folder).
/// It does NOT need to be on a GameObject.
/// </summary>
public static class CharacterCapture
{
    private const int CAPTURE_SIZE = 2048;
    private const string OUTPUT_FOLDER = "Assets/CharacterCaptures";

    [MenuItem("Tools/Capture Character PNG")]
    public static void CaptureCharacterPNG()
    {
        // Find the preview camera — looks for a camera whose output texture
        // is a RenderTexture (the character preview camera).
        Camera previewCam = FindPreviewCamera();
        if (previewCam == null)
        {
            EditorUtility.DisplayDialog("Character Capture",
                "No preview camera found. Make sure you are in Play Mode " +
                "and the StartScreen scene is active.", "OK");
            return;
        }

        // Create output folder if needed
        if (!Directory.Exists(OUTPUT_FOLDER))
            Directory.CreateDirectory(OUTPUT_FOLDER);

        // Create a temporary 2048x2048 HDR render texture with alpha
        RenderTexture captureRT = new RenderTexture(CAPTURE_SIZE, CAPTURE_SIZE, 24,
            RenderTextureFormat.ARGBFloat);
        captureRT.antiAliasing = 4;
        captureRT.Create();

        // Store original target, switch camera to capture RT
        RenderTexture originalTarget = previewCam.targetTexture;
        previewCam.targetTexture = captureRT;
        previewCam.Render();
        previewCam.targetTexture = originalTarget;

        // Read pixels into a Texture2D with alpha
        RenderTexture.active = captureRT;
        Texture2D tex = new Texture2D(CAPTURE_SIZE, CAPTURE_SIZE, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, CAPTURE_SIZE, CAPTURE_SIZE), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        // Save as PNG
        byte[] pngBytes = tex.EncodeToPNG();
        string timestamp = System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string filename = OUTPUT_FOLDER + "/Character_" + timestamp + ".png";
        File.WriteAllBytes(filename, pngBytes);

        // Clean up
        Object.DestroyImmediate(tex);
        captureRT.Release();
        Object.DestroyImmediate(captureRT);

        // Refresh Project window so the file appears
        AssetDatabase.Refresh();

        Debug.Log("CharacterCapture: saved to " + filename);
        EditorUtility.DisplayDialog("Character Capture",
            "Saved to:\n" + filename, "OK");
    }

    private static Camera FindPreviewCamera()
    {
        // Find any camera that outputs to a RenderTexture (the preview camera)
        // Priority: one named "PreviewCamera" or "CharacterPreviewCamera"
        foreach (Camera cam in Object.FindObjectsByType<Camera>())
        {
            string n = cam.name.ToLower();
            if (n.Contains("preview") && cam.targetTexture != null)
                return cam;
        }

        // Fallback: any camera with a RenderTexture target that isn't the city backdrop
        foreach (Camera cam in Object.FindObjectsByType<Camera>())
        {
            if (cam.targetTexture != null && cam.name.ToLower().Contains("character"))
                return cam;
        }

        return null;
    }
}
#endif

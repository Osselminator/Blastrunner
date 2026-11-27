using UnityEngine;

/// <summary>
/// Shows the highlighted character on the preview stage in the StartScreen.
/// Activates one character mesh at a time based on the cursor index.
/// Attach to the PreviewStage GameObject and assign the 4 character objects in order.
/// </summary>
public class CharacterPreview : MonoBehaviour
{
    [Tooltip("Order must match StartScreen CHAR_NAMES: Frank, Ginny, Barley, Ino")]
    public GameObject[] previewCharacters; // 0=Frank, 1=Ginny, 2=Barley, 3=Ino

    /// <summary>
    /// Activates the character at the given index, deactivates the rest.
    /// Called by StartScreen when the character cursor moves.
    /// </summary>
    public void ShowCharacter(int index)
    {
        for (int i = 0; i < previewCharacters.Length; i++)
        {
            if (previewCharacters[i] != null)
                previewCharacters[i].SetActive(i == index);
        }
    }
}

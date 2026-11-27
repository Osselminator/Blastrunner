using System.Collections;
using UnityEngine;

/// <summary>
/// Activates the correct character mesh based on current player's selection.
/// Attach to the Player object inside the character prefab.
/// Called by TurnManager at the start of each turn.
/// </summary>
public class CharacterSelector : MonoBehaviour
{
    [System.Serializable]
    public class CharacterEntry
    {
        public string characterName;
        public GameObject meshRoot;
        public RuntimeAnimatorController animatorController;
    }

    [Header("Characters")]
    public CharacterEntry[] characters;

    [Header("References")]
    public PlayerAnimatorController playerAnimatorController;

    void Awake()
    {
        SelectCharacter(1);
    }

    public void SelectCharacter(int playerIndex)
    {
        string selected = PlayerPrefs.GetString(StartScreen.PREF_CHAR + playerIndex.ToString(), "Frank");

        CharacterEntry selectedEntry = null;
        foreach (CharacterEntry entry in characters)
        {
            bool isSelected = entry.characterName == selected;

            if (entry.meshRoot != null)
                entry.meshRoot.SetActive(isSelected);
            else
                Debug.LogWarning("CharacterSelector: meshRoot is null for " + entry.characterName);

            if (isSelected)
                selectedEntry = entry;
        }

        if (selectedEntry != null)
            StartCoroutine(SwapAnimator(selectedEntry));
        else
            Debug.LogWarning("CharacterSelector: No matching entry found for " + selected);
    }

    IEnumerator SwapAnimator(CharacterEntry entry)
    {
        // Wait one frame for the mesh to fully activate
        yield return null;

        Animator anim = entry.meshRoot.GetComponent<Animator>();
        if (anim == null)
            anim = entry.meshRoot.GetComponentInChildren<Animator>();

        if (anim != null)
        {
            if (entry.animatorController != null)
                anim.runtimeAnimatorController = entry.animatorController;

            if (playerAnimatorController != null)
                playerAnimatorController.characterAnimator = anim;
            else
                Debug.LogWarning("CharacterSelector: playerAnimatorController is null!");
        }

        // Keep the original two-frame timing — TurnManager's
        // SetupCharacterForSet relies on this swap settling window.
        yield return null;
    }
}

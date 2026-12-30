using UnityEngine;

/// <summary>
/// Activates the correct character mesh based on current player's selection.
/// Attach to the Player object inside the character prefab.
/// Called by TurnManager at the start of each turn.
///
/// The swap happens immediately (same frame), so callers can set animator
/// parameters right after SelectCharacter() returns. No frame waits needed.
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
        string selected = PlayerPrefs.GetString(StartScreen.PREF_CHAR + playerIndex.ToString(), StartScreen.DefaultCharacter(playerIndex));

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
            SwapAnimator(selectedEntry);
        else
            Debug.LogWarning("CharacterSelector: No matching entry found for " + selected);
    }

    void SwapAnimator(CharacterEntry entry)
    {
        if (entry.meshRoot == null) return;

        Animator anim = entry.meshRoot.GetComponent<Animator>();
        if (anim == null)
            anim = entry.meshRoot.GetComponentInChildren<Animator>();
        if (anim == null) return;

        if (entry.animatorController != null && anim.runtimeAnimatorController != entry.animatorController)
            anim.runtimeAnimatorController = entry.animatorController;

        // Start the animator fresh: back to its default state (root_LevelStart)
        // with default parameters, and pose the mesh right now so there is
        // no T-pose or leftover pose for a frame.
        anim.Rebind();
        anim.Update(0f);

        if (playerAnimatorController != null)
            playerAnimatorController.SetAnimator(anim);
        else
            Debug.LogWarning("CharacterSelector: playerAnimatorController is null!");
    }
}

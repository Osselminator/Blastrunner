using UnityEngine;

public class PlayerManager : MonoBehaviour
{
    public static PlayerManager Instance;

    void Awake()
    {
        // Make sure only one PlayerManager exists
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // NOTE: deliberately NOT DontDestroyOnLoad any more.
        // Every scene load (new set, exit to menu) now gets a fresh player,
        // so old animator/physics state can never carry over.
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// Destroys the persistent PlayerManager so the next scene load spawns
    /// a completely fresh player (clean animator, physics, state).
    /// Call this right before reloading the scene for a new set.
    /// </summary>
    public static void ClearForReload()
    {
        if (Instance != null)
        {
            Destroy(Instance.gameObject);
            Instance = null;
        }
    }
}

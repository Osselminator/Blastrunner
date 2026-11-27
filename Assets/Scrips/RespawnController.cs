using UnityEngine;

/// <summary>
/// Handles player respawning.
/// Attach to the Player root object.
/// Automatically finds the LevelSpawnPoint in the current scene.
/// </summary>
public class RespawnController : MonoBehaviour
{
    // Cached references
    private CharacterController _controller;

    void Awake()
    {
        _controller = GetComponent<CharacterController>();
    }

    /// <summary>
    /// Teleports the player back to the spawn point instantly.
    /// Called by DeathZone when the player falls in.
    /// </summary>
    public void Respawn()
    {
        // Find the spawn point in the current scene automatically
        LevelSpawnPoint spawnPoint = FindAnyObjectByType<LevelSpawnPoint>();

        if (spawnPoint == null)
        {
            Debug.LogWarning("RespawnController: No LevelSpawnPoint found in scene!");
            return;
        }

        // CharacterController blocks teleporting — disable it first
        _controller.enabled = false;

        // Move player to spawn point
        transform.position = spawnPoint.transform.position;
        transform.rotation = spawnPoint.transform.rotation;

        // Re-enable CharacterController
        _controller.enabled = true;
    }
}

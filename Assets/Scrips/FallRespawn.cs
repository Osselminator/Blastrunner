using UnityEngine;

/// <summary>
/// Self-contained fall detection and respawn.
/// When player falls, collected bomb parts drop back to their spawn positions.
/// Attach to the Player object.
/// </summary>
public class FallRespawn : MonoBehaviour
{
    [Header("Settings")]
    public float deathY = -5f;

    // Internal state
    private CharacterController _controller;
    private Vector3 _spawnPosition;
    private Quaternion _spawnRotation;
    private bool _isRespawning = false;

    void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _spawnPosition = transform.position;
        _spawnRotation = transform.rotation;
    }

    void Update()
    {
        if (_isRespawning) return;

        if (transform.position.y < deathY)
            DoRespawn();
    }

    void DoRespawn()
    {
        _isRespawning = true;

        // Drop all collected bomb parts back to their original positions!
        BombAssembler assembler = GetComponent<BombAssembler>();
        if (assembler != null)
            assembler.DropParts();

        // Teleport player back to spawn
        _controller.enabled = false;
        transform.position = _spawnPosition;
        transform.rotation = _spawnRotation;
        _controller.enabled = true;

        _isRespawning = false;
    }

    public void UpdateSpawnPoint(Vector3 position, Quaternion rotation)
    {
        _spawnPosition = position;
        _spawnRotation = rotation;
    }
}

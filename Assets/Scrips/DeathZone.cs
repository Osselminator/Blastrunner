using UnityEngine;

/// <summary>
/// Detects when the player falls below a certain Y position
/// and triggers a respawn.
/// </summary>
public class DeathZone : MonoBehaviour
{
    [Header("Settings")]
    public float deathY = -5f;

    private RespawnController _respawn;
    private Transform _playerTransform;

    void Update()
    {
        // Find RespawnController directly instead of Player tag
        if (_respawn == null)
        {
            _respawn = FindAnyObjectByType<RespawnController>();
            if (_respawn != null)
                _playerTransform = _respawn.transform;
            return;
        }

        // Check Y position
        if (_playerTransform.position.y < deathY)
            _respawn.Respawn();
    }
}

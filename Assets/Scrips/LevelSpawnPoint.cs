using UnityEngine;

/// <summary>
/// Marks the spawn position for the current level.
/// TurnManager handles teleporting the player — this is just a position marker!
/// </summary>
public class LevelSpawnPoint : MonoBehaviour
{
    // No logic here — TurnManager reads this transform's position
    // and handles teleporting the player at the right time!
}

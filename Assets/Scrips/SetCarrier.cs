using UnityEngine;

/// <summary>
/// Persists between scene reloads to carry set progress (scores, time history,
/// current set, starting player) when the game scene reloads for a new set.
/// Attach to any GameObject in the game scene — it will survive the reload.
/// TurnManager reads from it on Start if present, then destroys it.
/// </summary>
public class SetCarrier : MonoBehaviour
{
    public static SetCarrier Instance { get; private set; }

    // Data carried across the reload
    public int CurrentSet;
    public int StartingPlayer;
    public int[] SetWins;            // index 1..totalPlayers
    public float[] FlattenedTimes;   // _allTimes flattened: index = set*players + player
    public int TotalPlayers;
    public int TotalSets;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
}

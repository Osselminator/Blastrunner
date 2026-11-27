using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Manages collecting bomb parts and assembling them above the player's head.
/// Attach to the Player root object.
/// </summary>
public class BombAssembler : MonoBehaviour
{
    [Header("References")]
    public Transform headPoint;

    [Header("Settings")]
    public float baseHeadHeight = 0.5f;

    // Internal state
    private List<BombPart> _collectedParts = new List<BombPart>();
    private bool _isArmed = false;
    private int _totalParts = 3;

    // -------------------------------------------------------------------------
    // Finds the active CharacterAudio — works with any active character mesh
    // -------------------------------------------------------------------------
    CharacterAudio GetCharacterAudio()
    {
        foreach (CharacterAudio ca in GetComponentsInChildren<CharacterAudio>(false))
            return ca;
        return null;
    }

    // -------------------------------------------------------------------------
    // Called by BombPart when player runs close enough
    // -------------------------------------------------------------------------
    public void CollectPart(BombPart part)
    {
        if (part == null) return;
        if (_collectedParts.Contains(part)) return;
        if (part.IsCollected) return;

        part.Collect(headPoint, Vector3.zero);
        _collectedParts.Add(part);

        GetCharacterAudio()?.PlayPickup();

        if (_collectedParts.Count >= _totalParts)
            ArmBomb();
    }

    // -------------------------------------------------------------------------
    // All parts collected — bomb is armed!
    // -------------------------------------------------------------------------
    void ArmBomb()
    {
        _isArmed = true;

        GetCharacterAudio()?.PlayBombArmed();

        foreach (BombPart part in _collectedParts)
        {
            if (part == null) continue;

            ParticleSystem ps = part.GetComponentInChildren<ParticleSystem>(true);
            if (ps != null)
            {
                ps.gameObject.SetActive(true);
                ps.Play();
                break;
            }
        }
    }

    // -------------------------------------------------------------------------
    // Called by DeliveryZone when player arrives with armed bomb
    // -------------------------------------------------------------------------
    public void DeliverBomb(Vector3 destination)
    {
        if (!_isArmed) return;

        GetCharacterAudio()?.PlayDeliver();

        foreach (BombPart part in _collectedParts)
            if (part != null)
                part.FlyToDelivery(destination);

        _collectedParts.Clear();
        _isArmed = false;
    }

    // -------------------------------------------------------------------------
    // Called when player dies — drop parts back to their spawn positions!
    // -------------------------------------------------------------------------
    public void DropParts()
    {
        foreach (BombPart part in _collectedParts)
        {
            if (part == null) continue;
            part.transform.SetParent(null);
            part.DropBack();
        }

        _collectedParts.Clear();
        _isArmed = false;
    }

    // -------------------------------------------------------------------------
    // Reset for new level or new player turn
    // -------------------------------------------------------------------------
    public void ResetAssembler()
    {
        foreach (BombPart part in _collectedParts)
            if (part != null) Destroy(part.gameObject);

        _collectedParts.Clear();
        _isArmed = false;
    }

    public bool IsArmed => _isArmed;
    public int PartsCollected => _collectedParts.Count;
    public int TotalParts => _totalParts;
}

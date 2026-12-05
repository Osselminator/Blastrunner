using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Detects when the player arrives with a fully assembled bomb
/// and triggers the explosion + exit unlock.
/// </summary>
public class DeliveryZone : MonoBehaviour
{
    [Header("Settings")]
    public float deliveryRadius = 3f;
    public float explosionDelay = 1f;

    [Header("References")]
    [SerializeField] private Transform deliveryPoint;   // NEW — offsettable trigger position
    [SerializeField] private CoffinExplode coffinExplode;

    private bool _delivered = false;
    private bool _isActive = false;

    void Start()
    {
        Invoke("Activate", 1f);
    }

    void Activate()
    {
        _isActive = true;
    }

    void Update()
    {
        if (!_isActive || _delivered) return;

        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) return;

        BombAssembler assembler = player.GetComponent<BombAssembler>();
        if (assembler == null || !assembler.IsArmed) return;

        // Use deliveryPoint if assigned, otherwise fallback to self
        Vector3 deliveryPos = deliveryPoint != null ? deliveryPoint.position : transform.position;

        float distance = Vector3.Distance(deliveryPos, player.transform.position);
        if (distance <= deliveryRadius)
            StartDelivery(assembler);
    }

    void StartDelivery(BombAssembler assembler)
    {
        _delivered = true;

        Vector3 deliveryPos = deliveryPoint != null ? deliveryPoint.position : transform.position;
        assembler.DeliverBomb(deliveryPos);

        StartCoroutine(TriggerExplosion());
    }

    System.Collections.IEnumerator TriggerExplosion()
    {
        yield return new WaitForSeconds(explosionDelay);

        // Unlock exit first — independent of whether the explosion succeeds
        LevelExit exit = FindAnyObjectByType<LevelExit>();
        if (exit != null)
            exit.UnlockExit();

        if (coffinExplode != null)
        {
            Vector3 blastOrigin = deliveryPoint != null ? deliveryPoint.position : transform.position;
            coffinExplode.Detonate(blastOrigin);
        }
        else
            Debug.LogWarning("No CoffinExplode reference on DeliveryZone!");
    }

    public void ResetZone()
    {
        _delivered = false;

        if (coffinExplode != null)
            coffinExplode.ResetCoffin();
    }

    void OnDrawGizmosSelected()
    {
        Vector3 gizmoPos = deliveryPoint != null ? deliveryPoint.position : transform.position;
        Gizmos.color = new Color(1f, 0.8f, 0f, 0.3f);
        Gizmos.DrawSphere(gizmoPos, deliveryRadius);
    }
}
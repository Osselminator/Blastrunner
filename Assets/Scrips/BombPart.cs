using UnityEngine;

/// <summary>
/// Place this on each bomb part collectible.
/// When the player runs close enough it gets collected
/// and assembles above the player's head.
/// </summary>
public class BombPart : MonoBehaviour
{
    [Header("Settings")]
    public string partName = "Part";
    public int partIndex = 0;
    public float detectionRadius = 2f;

    // Internal state
    private bool _isCollected = false;
    private Transform _headTarget;
    private Vector3 _spawnPosition;     // Remember where this part spawned!
    private Quaternion _spawnRotation;

    // Cached references — found once, reused every frame
    private GameTimer _gameTimer;
    private GameObject _player;

    void Start()
    {
        // Ensure the Fuse particle system starts hidden — only activated by ArmBomb
        if (partName == "Fuse")
        {
            ParticleSystem ps = GetComponentInChildren<ParticleSystem>(true);
            if (ps != null)
                ps.gameObject.SetActive(false);
        }

        StartCoroutine(SaveSpawnPositionAfterLanding());
    }

    System.Collections.IEnumerator SaveSpawnPositionAfterLanding()
    {
        // Wait for drop animation to complete
        yield return new WaitForSeconds(3f);

        _spawnPosition = transform.position;
        _spawnRotation = transform.rotation;
    }

    void Update()
    {
        if (_isCollected) return;

        // Only collect once the run has started — prevents accidental pickup during block drop or inspection
        if (_gameTimer == null)
        {
            _gameTimer = FindAnyObjectByType<GameTimer>();
            if (_gameTimer == null) return;
        }
        if (!_gameTimer.IsRunning) return;

        // Check distance to player
        if (_player == null)
        {
            _player = GameObject.FindWithTag("Player");
            if (_player == null) return;
        }

        float distance = Vector3.Distance(transform.position, _player.transform.position);
        if (distance <= detectionRadius)
        {
            BombAssembler assembler = _player.GetComponent<BombAssembler>();
            if (assembler != null)
                assembler.CollectPart(this);
        }
    }

    // -------------------------------------------------------------------------
    // Called by BombAssembler when collected
    // -------------------------------------------------------------------------
    public void Collect(Transform headTarget, Vector3 offset)
    {
        _isCollected = true;
        _headTarget = headTarget;

        transform.SetParent(headTarget);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
    }

    // -------------------------------------------------------------------------
    // Called when player dies — drop back to spawn position!
    // -------------------------------------------------------------------------
    public void DropBack()
    {
        _isCollected = false;

        // Detach from player head
        transform.SetParent(null);

        // Return to original spawn position
        transform.position = _spawnPosition;
        transform.rotation = _spawnRotation;
        transform.localScale = Vector3.one;

        // Only stop fuse particle — leave Body and Detonator particles alone!
        if (partName == "Fuse")
        {
            ParticleSystem ps = GetComponentInChildren<ParticleSystem>(true);
            if (ps != null)
            {
                ps.Stop();
                ps.gameObject.SetActive(false);
            }
        }

        // Re-enable collider
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = true;
    }

    // -------------------------------------------------------------------------
    // Called by DeliveryZone — fly to delivery point
    // -------------------------------------------------------------------------
    public void FlyToDelivery(Vector3 destination)
    {
        StartCoroutine(FlyCoroutine(destination));
    }

    System.Collections.IEnumerator FlyCoroutine(Vector3 destination)
    {
        float timer = 0f;
        Vector3 startPos = transform.position;

        while (timer < 0.5f)
        {
            timer += Time.deltaTime;
            transform.position = Vector3.Lerp(startPos, destination, timer / 0.5f);
            yield return null;
        }

        transform.position = destination;
        gameObject.SetActive(false);
    }

    public bool IsCollected => _isCollected;
    public int PartIndex => partIndex;
    public string PartName => partName;

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 0f, 0.3f);
        Gizmos.DrawSphere(transform.position, detectionRadius);
    }
}

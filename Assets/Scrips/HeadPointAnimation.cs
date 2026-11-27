using UnityEngine;

/// <summary>
/// Slowly rotates and bobs the HeadPoint object.
/// Since all bomb parts are children of HeadPoint,
/// they all animate together as one assembled bomb!
/// </summary>
public class HeadPointAnimation : MonoBehaviour
{
    [Header("Rotation")]
    public float rotateSpeed = 45f;     // Degrees per second

    [Header("Bob")]
    public float bobHeight = 0.1f;      // How much it bobs up and down
    public float bobSpeed = 2f;         // How fast it bobs

    private Vector3 _startLocalPosition;

    void Start()
    {
        _startLocalPosition = transform.localPosition;
    }

    void Update()
    {
        // Rotate around Y axis
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime);

        // Bob up and down
        float bob = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.localPosition = _startLocalPosition + Vector3.up * bob;
    }
}
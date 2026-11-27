using UnityEngine;

/// <summary>
/// Gentle, looping camera drift for the StartScreen city backdrop.
/// Smooth sine-based motion around the camera's starting position, with an
/// optional slight orbit and a gentle look-toward-center so the city stays framed.
/// Attach to the StartScreen city camera. Tune all amounts in the Inspector;
/// set any amplitude to 0 to disable that axis.
/// </summary>
public class CameraDrift : MonoBehaviour
{
    [Header("Sway (position)")]
    [Tooltip("How far the camera drifts sideways (world units).")]
    public float swayX = 1.5f;
    [Tooltip("How far the camera drifts vertically (world units).")]
    public float swayY = 0.5f;
    [Tooltip("How far the camera drifts forward/back (world units).")]
    public float swayZ = 1.0f;

    [Header("Sway Speeds (cycles get slower as values shrink)")]
    public float speedX = 0.08f;
    public float speedY = 0.05f;
    public float speedZ = 0.06f;

    [Header("Orbit (slight rotation around start)")]
    [Tooltip("Degrees of gentle yaw sway.")]
    public float orbitYaw = 2.0f;
    [Tooltip("Degrees of gentle pitch sway.")]
    public float orbitPitch = 1.0f;
    public float orbitSpeed = 0.04f;

    [Header("Look Target (optional)")]
    [Tooltip("If set, the camera keeps gently aiming at this point (e.g. city center). Leave empty to keep the start rotation + orbit only.")]
    public Transform lookTarget;
    [Tooltip("How smoothly it re-aims at the look target.")]
    public float lookSmoothing = 1.5f;

    private Vector3 _startPos;
    private Quaternion _startRot;
    private float _seed;

    void Start()
    {
        _startPos = transform.position;
        _startRot = transform.rotation;
        // Random phase so it doesn't always start at the same point in the cycle
        _seed = Random.Range(0f, 100f);
    }

    void LateUpdate()
    {
        float t = Time.time + _seed;

        // Smooth sine sway around the start position
        Vector3 offset = new Vector3(
            Mathf.Sin(t * speedX * Mathf.PI * 2f) * swayX,
            Mathf.Sin(t * speedY * Mathf.PI * 2f) * swayY,
            Mathf.Sin(t * speedZ * Mathf.PI * 2f) * swayZ
        );
        transform.position = _startPos + offset;

        if (lookTarget != null)
        {
            // Gently keep the city framed
            Quaternion targetRot = Quaternion.LookRotation(lookTarget.position - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * lookSmoothing);
        }
        else
        {
            // Subtle orbit sway around the starting rotation
            float yaw   = Mathf.Sin(t * orbitSpeed * Mathf.PI * 2f) * orbitYaw;
            float pitch = Mathf.Cos(t * orbitSpeed * Mathf.PI * 2f) * orbitPitch;
            transform.rotation = _startRot * Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}

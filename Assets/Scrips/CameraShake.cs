using UnityEngine;
using Unity.Cinemachine;

public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    [Header("Settings")]
    public float defaultForce = 1f;

    private CinemachineImpulseSource _impulseSource;

    void Awake()
    {
        Instance = this;
        _impulseSource = GetComponent<CinemachineImpulseSource>();
        if (_impulseSource == null)
            Debug.LogError("CameraShake: requires a CinemachineImpulseSource on the same GameObject.");
    }

    public void Shake(float force) => _impulseSource?.GenerateImpulse(force);
    public void Shake()            => Shake(defaultForce);
}

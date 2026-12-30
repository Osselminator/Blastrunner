using UnityEngine;

/// <summary>
/// Put this on the object that holds a TrailRenderer (e.g. Ginny's VFXtrail/Trail).
/// The trail sits on the spine bone, which bobs up and down with every step.
/// Those tiny jitters make the camera-facing trail fan out into "starbursts".
/// This script lets the trail follow its parent smoothly (like a soft spring),
/// so the jitter is filtered out but the trail still follows every real move.
/// </summary>
[DefaultExecutionOrder(1000)]   // after animation and movement
public class TrailSmoothFollow : MonoBehaviour
{
    [Tooltip("How soft the follow is, in seconds. 0 = stiff (old behaviour), 0.05-0.12 = smooth.")]
    [Range(0f, 0.3f)] public float smoothTime = 0.08f;

    [Tooltip("Only smooth up/down (the step bobbing). Left/right/forward follow exactly, so the trail starts right at the character.")]
    public bool verticalOnly = true;

    [Tooltip("If the character jumps further than this in one frame (respawn, new turn), snap instead of smoothing.")]
    public float snapDistance = 3f;

    Vector3 _localOffset;     // where the trail sits relative to its parent in the prefab
    Vector3 _smoothPos;
    Vector3 _velocity;
    bool _hasPos;

    void Awake()
    {
        _localOffset = transform.localPosition;
    }

    void OnEnable()
    {
        _hasPos = false;
    }

    void LateUpdate()
    {
        Transform parent = transform.parent;
        if (parent == null) return;

        Vector3 target = parent.TransformPoint(_localOffset);

        if (!_hasPos || smoothTime <= 0f || (target - _smoothPos).sqrMagnitude > snapDistance * snapDistance)
        {
            _smoothPos = target;
            _velocity = Vector3.zero;
            _hasPos = true;
        }
        else
        {
            _smoothPos = Vector3.SmoothDamp(_smoothPos, target, ref _velocity, smoothTime, Mathf.Infinity, Time.deltaTime);
            if (verticalOnly)
            {
                _smoothPos.x = target.x;
                _smoothPos.z = target.z;
                _velocity.x = _velocity.z = 0f;
            }
        }

        transform.position = _smoothPos;
    }
}

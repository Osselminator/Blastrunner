using UnityEngine;
using System.Collections;

public class CubeGrassWiggle : MonoBehaviour
{
    [HideInInspector] public float triggerRadius = 1.5f;
    [HideInInspector] public float maxTiltAngle  = 25f;

    private const float Duration = 0.45f;

    private Quaternion    _restRotation;
    private AnimationCurve _curve;

    void Start()
    {
        _restRotation = transform.rotation;

        // Tilt out → spring back past rest → small overshoot → settle
        _curve = new AnimationCurve(
            new Keyframe(0f,    0f),
            new Keyframe(0.25f, 1f),
            new Keyframe(0.6f, -0.25f),
            new Keyframe(0.85f, 0.08f),
            new Keyframe(1f,    0f)
        );

        // Trigger-only sphere — no physics response, just overlap detection.
        // Radius is in local space, so we divide by world scale to get correct world size.
        SphereCollider trigger = gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = triggerRadius / Mathf.Max(transform.localScale.x, 0.001f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        // Re-triggerable — stop any in-progress wiggle and start fresh
        StopAllCoroutines();

        Vector3 dir = transform.position - other.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;

        // Tilt axis is perpendicular to the push direction
        StartCoroutine(Wiggle(Vector3.Cross(Vector3.up, dir.normalized)));
    }

    IEnumerator Wiggle(Vector3 tiltAxis)
    {
        float timer = 0f;
        while (timer < Duration)
        {
            timer += Time.deltaTime;
            transform.rotation = _restRotation * Quaternion.AngleAxis(
                _curve.Evaluate(timer / Duration) * maxTiltAngle, tiltAxis);
            yield return null;
        }
        transform.rotation = _restRotation;
    }
}

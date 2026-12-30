using System.Collections.Generic;
using UnityEngine;

// Makes the stylized grass bend away around this object (e.g. the character's feet).
// Up to 4 benders are sent to the grass shader as global values.
public class GrassBender : MonoBehaviour
{
    private const int MaxBenders = 4;

    private static readonly int BendersId = Shader.PropertyToID("_GrassBenders");
    private static readonly int CountId = Shader.PropertyToID("_GrassBenderCount");
    private static readonly int StrengthId = Shader.PropertyToID("_GrassBendStrength");
    private static readonly List<GrassBender> Active = new();
    private static readonly Vector4[] Buffer = new Vector4[MaxBenders];

    public float radius = 1.0f;
    [Tooltip("How far the blade tips get pushed (metres at full strength)")]
    public float strength = 0.7f;
    public Vector3 offset = Vector3.zero;

    // also used by FlowerWiggle to know where the characters' feet are
    public static IReadOnlyList<GrassBender> ActiveBenders => Active;
    public Vector3 FootPosition => transform.position + offset;

    private void OnEnable()
    {
        Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);

        if (Active.Count == 0)
        {
            Shader.SetGlobalFloat(CountId, 0f);
        }
    }

    private void LateUpdate()
    {
        // the first bender uploads all of them once per frame
        if (Active.Count == 0 || Active[0] != this)
        {
            return;
        }

        int count = Mathf.Min(Active.Count, MaxBenders);

        for (int i = 0; i < count; i++)
        {
            GrassBender bender = Active[i];
            Vector3 position = bender.transform.position + bender.offset;
            Buffer[i] = new Vector4(position.x, position.y, position.z, bender.radius * bender.transform.lossyScale.y);
        }

        Shader.SetGlobalVectorArray(BendersId, Buffer);
        Shader.SetGlobalFloat(CountId, count);
        Shader.SetGlobalFloat(StrengthId, strength * transform.lossyScale.y);
    }
}

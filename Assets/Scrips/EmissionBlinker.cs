using UnityEngine;

public class EmissionBlinker : MonoBehaviour
{
    [Header("Settings")]
    public int materialIndex = 0;
    public Color emissionColor = Color.red;
    public float minIntensity = 0f;
    public float maxIntensity = 3f;
    public float speed = 2f;

    private Renderer _renderer;
    private MaterialPropertyBlock _mpb;

    private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");

    void Awake()
    {
        _renderer = GetComponent<Renderer>();
        _mpb = new MaterialPropertyBlock();
    }

    void Update()
    {
        if (_renderer == null) return;

        float t = (Mathf.Sin(Time.time * speed) + 1f) * 0.5f;
        float intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
        _mpb.SetColor(EmissionColorID, emissionColor * intensity);
        _renderer.SetPropertyBlock(_mpb, materialIndex);
    }
}

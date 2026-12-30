using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Grass clumps from Ossel's Odyssey, drawn with GPU instancing (no GameObject per clump).
/// LevelGenerator adds clumps while it builds a level, then calls Grow() when the inspection starts.
/// Clumps are grouped into spatial chunks, so Unity skips the ones outside the camera view.
/// Characters with a GrassBender component push the blades aside.
/// </summary>
public class OsselGrass : MonoBehaviour
{
    private const int MaxInstancesPerDraw = 1023;
    private static readonly int GrowId = Shader.PropertyToID("_Grow");
    private static readonly int RootColorId = Shader.PropertyToID("_RootColor");
    private static readonly int TipColorId = Shader.PropertyToID("_TipColor");
    private static readonly int TipVariationId = Shader.PropertyToID("_TipColorVariation");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Look")]
    [Tooltip("Grass clump meshes: short, medium, tall")]
    public Mesh[] clumpMeshes;
    [Tooltip("Material using the 'Ossel/Stylized Grass' shader")]
    public Material grassMaterial;
    [Tooltip("Relative chance for each clump mesh (short, medium, tall)")]
    public float[] clumpWeights = { 0.35f, 0.4f, 0.25f };

    [Header("Colour Scheme")]
    [Tooltip("On: grass takes the colours of the level's colour scheme (dark = root, light = tip). Off: the colours of the grass material")]
    public bool matchColourScheme = true;
    [Tooltip("Root colour = the scheme's dark colour times this (lower = darker roots)")]
    [Range(0f, 1.5f)] public float rootDarkness = 0.8f;

    [Header("Grow In")]
    [Tooltip("Seconds for all grass to grow in when the inspection starts")]
    public float growDuration = 1.5f;

    [Header("Bending")]
    [Tooltip("Adds a GrassBender to objects tagged Player, so the grass bends around them")]
    public bool addBenderToPlayer = true;
    [Tooltip("Where the feet are, measured from the Player object's position")]
    public Vector3 playerFootOffset = new Vector3(0f, -1f, 0f);

    private class Chunk
    {
        public int mesh;
        public Bounds bounds;
        public readonly List<Matrix4x4> matrices = new List<Matrix4x4>();
    }

    private readonly Dictionary<Vector3Int, Chunk> _chunks = new Dictionary<Vector3Int, Chunk>();
    private readonly Matrix4x4[] _drawBuffer = new Matrix4x4[MaxInstancesPerDraw];
    private const float ChunkSize = 12f;

    private Material _material;      // own copy, so colours and growth don't change the asset
    private bool _visible;
    private Coroutine _growRoutine;

    public bool IsReady => clumpMeshes != null && clumpMeshes.Length > 0 && grassMaterial != null;
    public int ClumpCount { get; private set; }

    void Awake()
    {
        if (grassMaterial != null)
            _material = new Material(grassMaterial) { enableInstancing = true };
    }

    void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }

    // -------------------------------------------------------------------------
    // Called by LevelGenerator
    // -------------------------------------------------------------------------
    public void Clear()
    {
        if (_growRoutine != null) { StopCoroutine(_growRoutine); _growRoutine = null; }
        _chunks.Clear();
        ClumpCount = 0;
        _visible = false;
    }

    // position = ground point under the clump, size = overall scale of the clump
    public void AddClump(Vector3 position, float size)
    {
        if (!IsReady) return;

        int mesh = PickMesh();
        float height = size * Random.Range(0.8f, 1.3f);
        float width = size * Random.Range(0.8f, 1.2f);
        Quaternion spin = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        Matrix4x4 matrix = Matrix4x4.TRS(position, spin, new Vector3(width, height, width));

        Vector3Int key = new Vector3Int(Mathf.FloorToInt(position.x / ChunkSize),
                                        Mathf.FloorToInt(position.z / ChunkSize), mesh);
        if (!_chunks.TryGetValue(key, out Chunk chunk))
        {
            chunk = new Chunk { mesh = mesh, bounds = new Bounds(position, Vector3.zero) };
            _chunks.Add(key, chunk);
        }

        chunk.matrices.Add(matrix);
        // room for the blades, the wind sway and the bending
        chunk.bounds.Encapsulate(new Bounds(position + Vector3.up * height, new Vector3(3f, height * 3f, 3f) * Mathf.Max(size, 1f)));
        ClumpCount++;
    }

    // Colours from the current scheme, hidden until Grow() is called
    public void FinishLevel(ColourManager colourManager)
    {
        if (_material == null) return;

        if (matchColourScheme && colourManager != null && colourManager.CurrentScheme != null)
        {
            ColourManager.ColourScheme scheme = colourManager.CurrentScheme;
            Color dark = MaterialColour(scheme.darkMaterial, grassMaterial.GetColor(RootColorId));
            Color light = MaterialColour(scheme.lightMaterial, grassMaterial.GetColor(TipColorId));
            Color middle = MaterialColour(scheme.middleMaterial, grassMaterial.GetColor(TipVariationId));
            _material.SetColor(RootColorId, dark * rootDarkness);
            _material.SetColor(TipColorId, light);
            _material.SetColor(TipVariationId, Color.Lerp(light, middle, 0.6f));
        }
        else
        {
            _material.SetColor(RootColorId, grassMaterial.GetColor(RootColorId));
            _material.SetColor(TipColorId, grassMaterial.GetColor(TipColorId));
            _material.SetColor(TipVariationId, grassMaterial.GetColor(TipVariationId));
        }

        _material.SetFloat(GrowId, 0f);
        _visible = false;

        if (addBenderToPlayer)
            AddBenders();
    }

    public void Grow()
    {
        if (_growRoutine != null) StopCoroutine(_growRoutine);
        _growRoutine = StartCoroutine(GrowRoutine());
    }

    // -------------------------------------------------------------------------
    // Drawing
    // -------------------------------------------------------------------------
    void Update()
    {
        if (!_visible || _material == null || clumpMeshes == null) return;

        RenderParams renderParams = new RenderParams(_material)
        {
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            layer = gameObject.layer
        };

        foreach (Chunk chunk in _chunks.Values)
        {
            Mesh mesh = clumpMeshes[chunk.mesh];
            if (mesh == null) continue;

            renderParams.worldBounds = chunk.bounds;
            for (int start = 0; start < chunk.matrices.Count; start += MaxInstancesPerDraw)
            {
                int count = Mathf.Min(MaxInstancesPerDraw, chunk.matrices.Count - start);
                chunk.matrices.CopyTo(start, _drawBuffer, 0, count);
                Graphics.RenderMeshInstanced(renderParams, mesh, 0, _drawBuffer, count);
            }
        }
    }

    IEnumerator GrowRoutine()
    {
        _visible = true;
        float timer = 0f;
        while (timer < growDuration)
        {
            timer += Time.deltaTime;
            _material.SetFloat(GrowId, Mathf.Clamp01(timer / Mathf.Max(growDuration, 0.01f)));
            yield return null;
        }
        _material.SetFloat(GrowId, 1f);
        _growRoutine = null;
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------
    int PickMesh()
    {
        float total = 0f;
        for (int i = 0; i < clumpMeshes.Length; i++)
            total += Weight(i);

        float pick = Random.value * total;
        for (int i = 0; i < clumpMeshes.Length; i++)
        {
            pick -= Weight(i);
            if (pick <= 0f) return i;
        }
        return clumpMeshes.Length - 1;
    }

    float Weight(int i)
    {
        return (clumpWeights != null && i < clumpWeights.Length) ? Mathf.Max(clumpWeights[i], 0f) : 1f;
    }

    static Color MaterialColour(Material material, Color fallback)
    {
        if (material == null) return fallback;
        if (material.HasProperty(BaseColorId)) return material.GetColor(BaseColorId);
        if (material.HasProperty("_Color")) return material.GetColor("_Color");
        return fallback;
    }

    void AddBenders()
    {
        foreach (GameObject player in GameObject.FindGameObjectsWithTag("Player"))
        {
            if (player.GetComponent<GrassBender>() != null) continue;
            GrassBender bender = player.AddComponent<GrassBender>();
            bender.offset = playerFootOffset;
        }
    }
}

using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Manages colour schemes for Blastrunner.
/// Each set gets a random colour scheme applied to all blocks and floor.
/// Attach to any persistent GameObject (e.g. LevelGenerator or TurnManager).
/// </summary>
public class ColourManager : MonoBehaviour
{
    [System.Serializable]
    public class ColourScheme
    {
        public string schemeName;
        public Material lightMaterial;    // e.g. green_light
        public Material middleMaterial;   // e.g. green_middle
        public Material darkMaterial;     // e.g. green_dark
        public Material floorMaterial;    // Dedicated floor material
    }

    [Header("Colour Schemes")]
    public ColourScheme[] colourSchemes;

    private int _lastSchemeIndex = -1;
    private ColourScheme _currentScheme;

    // -------------------------------------------------------------------------
    // Called by TurnManager at the start of each set
    // -------------------------------------------------------------------------
    public void ApplyRandomScheme()
    {
        if (colourSchemes == null || colourSchemes.Length == 0) return;

        int index;
        do {
            index = Random.Range(0, colourSchemes.Length);
        } while (index == _lastSchemeIndex && colourSchemes.Length > 1);

        _lastSchemeIndex = index;
        _currentScheme = colourSchemes[index];
    }

    // -------------------------------------------------------------------------
    // Called by LevelGenerator after blocks are spawned
    // -------------------------------------------------------------------------
    public void ApplyToBlocks(List<GameObject> blocks)
    {
        if (_currentScheme == null || blocks == null) return;

        foreach (GameObject block in blocks)
        {
            if (block == null) continue;

            float height = block.transform.localScale.y * GetBlockHeight(block);
            Material mat;

            if (height >= 8f)
                mat = _currentScheme.darkMaterial;
            else if (height >= 4f)
                mat = _currentScheme.middleMaterial;
            else
                mat = _currentScheme.lightMaterial;

            Renderer[] renderers = block.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in renderers)
                r.sharedMaterial = mat;
        }
    }

    // -------------------------------------------------------------------------
    // Called by LevelGenerator after stepping stones are spawned
    // -------------------------------------------------------------------------
    public void ApplyToStepStones(List<GameObject> stones)
    {
        if (_currentScheme == null || stones == null) return;

        Material[] shades = new Material[]
        {
            _currentScheme.lightMaterial,
            _currentScheme.middleMaterial,
            _currentScheme.darkMaterial
        };

        foreach (GameObject stone in stones)
        {
            if (stone == null) continue;

            Material chosen = shades[Random.Range(0, shades.Length)];
            if (chosen == null) continue;

            Renderer[] renderers = stone.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in renderers)
                r.sharedMaterial = chosen;
        }
    }

    // -------------------------------------------------------------------------
    // Called by LevelGenerator after cube grass is spawned
    // -------------------------------------------------------------------------
    public void ApplyToCubeGrass(List<GameObject> cubes)
    {
        if (_currentScheme == null || cubes == null) return;

        Material[] shades = new Material[]
        {
            _currentScheme.lightMaterial,
            _currentScheme.middleMaterial,
            _currentScheme.darkMaterial
        };

        foreach (GameObject cube in cubes)
        {
            if (cube == null) continue;

            Material chosen = shades[Random.Range(0, shades.Length)];
            if (chosen == null) continue;

            Renderer[] renderers = cube.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in renderers)
                r.sharedMaterial = chosen;
        }
    }

    // -------------------------------------------------------------------------
    // Called by LevelGenerator after floor is spawned
    // Uses the dedicated floorMaterial from the current scheme
    // -------------------------------------------------------------------------
    public void ApplyToFloor(GameObject floorObject)
    {
        if (_currentScheme == null || floorObject == null) return;

        Renderer r = floorObject.GetComponentInChildren<Renderer>();
        if (r == null)
        {
            Debug.LogWarning("ColourManager: No renderer found on floor object.");
            return;
        }

        if (_currentScheme.floorMaterial == null)
        {
            Debug.LogWarning($"ColourManager: No floor material assigned for scheme '{_currentScheme.schemeName}'.");
            return;
        }

        r.sharedMaterial = _currentScheme.floorMaterial;
        Debug.Log($"🎨 Floor coloured: {_currentScheme.floorMaterial.name}");
    }

    float GetBlockHeight(GameObject block)
    {
        MeshFilter mf = block.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) return mf.sharedMesh.bounds.size.y;
        Renderer r = block.GetComponentInChildren<Renderer>();
        if (r != null) return r.bounds.size.y;
        return 4f;
    }

    public ColourScheme CurrentScheme => _currentScheme;
}

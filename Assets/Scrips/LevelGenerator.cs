using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Blastrunner Level Generator
/// Two-pass generation: ground blocks + stacked blocks
/// New modular block set: Block_WxDxH naming convention
/// </summary>
public class LevelGenerator : MonoBehaviour
{
    public enum LevelStyle { Chaotic, Structured }

    [Header("Level Style")]
    public LevelStyle levelStyle = LevelStyle.Structured;

    [Header("Background Mode")]
    [Tooltip("When true, generates only decorative blocks/ramps/clouds/grass — no collectibles, key objects, or stepping stones. Use for the StartScreen backdrop.")]
    public bool backgroundMode = false;
    [Tooltip("Block density used in background mode (0-100). Ignored otherwise.")]
    [Range(0, 100)] public int backgroundDensity = 90;
    [Tooltip("Tower chance used in background mode (0-100). Ignored otherwise.")]
    [Range(0, 100)] public int backgroundTowerChance = 90;
    [Tooltip("Arena size used in background mode.")]
    public float backgroundAreaSize = 80f;

    [Header("Play Area")]
    public float areaWidth = 40f;
    public float areaDepth = 40f;
    public float floorY = 0f;

    [Header("Grid Settings")]
    public float gridSize = 6f;
    public float gridRandomOffset = 1.5f;
    public float blockPadding = 0.5f;

    [Header("Block Drop Animation")]
    public float dropHeight = 40f;
    public float dropDuration = 1.5f;
    public float staggerDelay = 0.08f;

    [Header("Intro Skip")]
    [Tooltip("When SkipIntro() is called, all drop times are divided by this multiplier (10 = barely visible flash).")]
    public float introSkipMultiplier = 10f;
    private bool _introSkipped = false;

    /// <summary>
    /// Called by GameTimer when the inspecting player presses Y during the intro drop.
    /// Cuts the remaining block-drop animation time by introSkipMultiplier.
    /// </summary>
    public void SkipIntro()
    {
        _introSkipped = true;
    }

    public bool IsIntroSkipped => _introSkipped;
    public float SkipScale => _introSkipped ? (1f / Mathf.Max(1f, introSkipMultiplier)) : 1f;

    [Header("Block Prefabs")]
    public GameObject[] blockPrefabs;   // All blocks — Block_4x4x2, Block_8x8x8 etc

    [Header("Block Scale")]
    public float minBlockScale = 0.5f;
    public float maxBlockScale = 1.0f;

    [Header("Ramp Prefabs")]
    public GameObject[] rampPrefabs;    // Ramp_8x4x4, Ramp_12x4x4

    [Header("Density Tuning")]
    public float blockDensityDivisor = 80f;
    public float rampDensityMultiplier = 8f;
    public float grassAreaMultiplier = 0.003f;

    [Header("Stacking")]
    [Range(0f, 1f)]
    public float stackChance = 0.4f;
    public float stackContinueChance = 0.6f;
    public float maxTowerHeight = 35f;

    [Header("Collectibles")]
    public GameObject[] collectiblePrefabs;
    public float collectibleHeight = 1.5f;
    public float collectibleClearanceRadius = 4f;

    [Header("Floor")]
    public GameObject floorPrefab;
    public float floorNativeSize = 10f; // Native world size of the floor mesh at localScale=1 (Plane=10, Cube=1)

    [Header("Key Objects")]
    public GameObject deliveryZonePrefab;
    public GameObject exitPrefab;
    public GameObject spawnPointPrefab;
    public float keyObjectClearanceRadius = 8f;
    public float exitClearanceRadius = 3f;
    public float deliveryZoneHeight = 1.5f;
    public float exitHeight = 1.5f;

    [Header("Placement")]
    [Range(0f, 1f)]
    public float elevatedPlacementChance = 0.5f;

    [Header("Stepping Stones")]
    public GameObject stepStonePrefab;
    public int minStepStones = 6;
    public int maxStepStones = 10;
    public float stepStoneMinHeight = 2f;
    public float stepStoneMaxHeight = 10f;
    public float stepStoneHelperOffset = 2f;   // How far out from the block a "helper" spawns
    public float stepStoneAvoidRadius = 4f;    // Don't place too close to reserved zones
    public float stepStoneSeparation = 3f;     // Min 3D distance between stones
    public float stepStoneRevealDelay = 0.05f; // Stagger between each boing

    [Header("Clouds")]
    public CloudSpawner cloudSpawner;

    [Header("Cube Grass")]
    public GameObject cubeGrassPrefab;
    public int minClusters = 4;
    public int maxClusters = 7;
    public int minCubesPerCluster = 4;
    public int maxCubesPerCluster = 8;
    public float clusterRadius = 1.0f;
    public float cubeGrassMaxSize = 0.3f;
    public float cubeGrassRevealDelay = 0.03f;
    public float cubeGrassTriggerRadius = 1.5f;
    public float cubeGrassMaxTilt = 25f;

    [Header("Ossel Grass (replaces the cube grass)")]
    [Tooltip("On: grass clumps from Ossel's Odyssey, drawn by the OsselGrass component below. Off: the old cube grass")]
    public bool useOsselGrass = true;
    public OsselGrass osselGrass;
    [Tooltip("Clumps per cluster = Min/Max Cubes Per Cluster times this")]
    public float osselClumpsPerCluster = 0.5f;
    public float osselClumpMinSize = 0.35f;
    public float osselClumpMaxSize = 0.7f;
    [Tooltip("Clumps on the highest towers get this much smaller (0 = same size everywhere)")]
    [Range(0f, 1f)] public float osselHighShrink = 0.5f;
    [Tooltip("Clumps placed per frame while the level builds (lower = smoother on slow devices)")]
    public int osselClumpsPerFrame = 150;


    // Internal state
    private int minBlocks, maxBlocks, minRamps, maxRamps;
    private List<GameObject> _spawnedObjects = new List<GameObject>();
    private List<GameObject> _spawnedCollectibles = new List<GameObject>();
    private List<GameObject> _spawnedBlocks = new List<GameObject>();
    private List<GameObject> _spawnedStepStones = new List<GameObject>();
    private List<GameObject> _spawnedCubeGrass = new List<GameObject>();
    private List<Vector3> _blockTargetPositions = new List<Vector3>();
    private List<Vector3> _groundBlockTops = new List<Vector3>();
    private List<Vector3> _usedBlockTops = new List<Vector3>();
    private List<Vector3> _reservedPositions = new List<Vector3>();
    private List<float> _reservedRadii = new List<float>();
    private List<Rect> _placedFootprints = new List<Rect>();
    private List<Vector3> _collectibleSpawnPositions = new List<Vector3>();
    private int _currentSeed;
    // Own dice instead of Unity's shared Random: same seed = same level (see SeededRandom)
    private SeededRandom _rng = new SeededRandom(0);
    private SeededRandom _exitRng = new SeededRandom(0, 1);
    private SeededRandom _grassRng = new SeededRandom(0, 2);
    public int CurrentSeed => _currentSeed;
    private ColourManager _colourManager;
    private float _floorBaseY = 1f;
    private GameObject _floorInstance;

    void Awake()
    {
        if (floorPrefab != null) _floorBaseY = floorPrefab.transform.localScale.y;
    }

    // -------------------------------------------------------------------------
    // Public entry points
    // -------------------------------------------------------------------------
    // Read PlayerPrefs world settings and apply to generation params.
    // Called after the seed is set so arena dimensions are part of the seed.
    // -------------------------------------------------------------------------
    void ApplyWorldSettings()
    {
        int arena  = PlayerPrefs.GetInt(StartScreen.PREF_ARENA,  1);
        int style  = PlayerPrefs.GetInt(StartScreen.PREF_STYLE,  0);

        if (backgroundMode)
        {
            // Fixed dense backdrop — ignore player world settings
            areaWidth = backgroundAreaSize;
            areaDepth = backgroundAreaSize;
            keyObjectClearanceRadius = 6f;
        }
        else
        {
            // Arena size, block density, ramps, clearance radius
            switch (arena)
            {
                case 0: // Cozy  — up to 30×30
                    areaWidth = _rng.Range(20, 31);
                    areaDepth = _rng.Range(20, 31);
                    keyObjectClearanceRadius = 4f;
                    break;
                case 2: // Epic  — up to 90×90
                    areaWidth = _rng.Range(60, 91);
                    areaDepth = _rng.Range(60, 91);
                    keyObjectClearanceRadius = 8f;
                    break;
                case 3: // Insane — up to 120×120
                    areaWidth = _rng.Range(90, 121);
                    areaDepth = _rng.Range(90, 121);
                    keyObjectClearanceRadius = 10f;
                    break;
                default: // City  — up to 60×60
                    areaWidth = _rng.Range(40, 61);
                    areaDepth = _rng.Range(40, 61);
                    keyObjectClearanceRadius = 6f;
                    break;
            }
        }

        // Destroy any previous floor and spawn a fresh one at the correct scale
        if (_floorInstance != null) Destroy(_floorInstance);
        if (floorPrefab != null)
        {
            _floorInstance = Instantiate(floorPrefab, new Vector3(0f, floorY, 0f), Quaternion.identity);
            _floorInstance.transform.localScale = new Vector3(
                areaWidth  / floorNativeSize,
                _floorBaseY,
                areaDepth / floorNativeSize);

            if (_colourManager != null)
                _colourManager.ApplyToFloor(_floorInstance);
        }

        // Block density override
        int densityPref = backgroundMode ? backgroundDensity : PlayerPrefs.GetInt("BlockDensity", 30); // 0-100
        float density = densityPref / 100f;
        float arenaArea = areaWidth * areaDepth;
        int targetBlocks = Mathf.Max(3, Mathf.RoundToInt(arenaArea * density / blockDensityDivisor));
        minBlocks = Mathf.Max(3, targetBlocks - 2);
        maxBlocks = targetBlocks + 2;
        minRamps = Mathf.Max(1, Mathf.RoundToInt(density * rampDensityMultiplier));
        maxRamps = minRamps + 2;

        // Stepping stones auto-scale to block count
        minStepStones = Mathf.RoundToInt(maxBlocks * 0.3f);
        maxStepStones = Mathf.RoundToInt(maxBlocks * 0.5f);

        // Tower chance
        int towerPref = backgroundMode ? backgroundTowerChance : PlayerPrefs.GetInt("TowerChance", 50); // 0-100
        float towerPct = towerPref / 100f;
        stackChance = towerPct * 0.9f;
        stackContinueChance = towerPct * 0.8f;

        // Level style
        levelStyle = (style == 0) ? LevelStyle.Chaotic : LevelStyle.Structured;

    }

    // -------------------------------------------------------------------------
    public void GenerateLevel()
    {
        _currentSeed = Random.Range(0, 999999);
        GenerateWithSeed(_currentSeed);
    }

    public void GenerateWithSeed(int seed)
    {
        _currentSeed = seed;
        _introSkipped = false; // reset for the new level
        StopAllCoroutines();
        ClearLevel();
        _rng      = new SeededRandom(seed, 0);
        _exitRng  = new SeededRandom(seed, 1);
        _grassRng = new SeededRandom(seed, 2);

        // Find ColourManager before ApplyWorldSettings so floor gets coloured correctly
        _colourManager = FindAnyObjectByType<ColourManager>();

        ApplyWorldSettings();

        if (cloudSpawner != null) cloudSpawner.SpawnClouds(Vector3.zero);

        if (!backgroundMode)
        {
            ReserveCollectiblePositions();
            ReserveKeyObjectPositions();
        }

        SpawnGroundBlocks();
        SpawnStackedBlocks();
        SpawnRamps();

        // Apply colour scheme to all spawned blocks!
        if (_colourManager != null)
            _colourManager.ApplyToBlocks(_spawnedBlocks);

        StartCoroutine(DropBlocksSequence());
    }

    // -------------------------------------------------------------------------
    // Block height from mesh bounds
    // -------------------------------------------------------------------------
    float GetBlockHeight(GameObject block)
    {
        MeshFilter mf = block.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) return mf.sharedMesh.bounds.size.y;
        Renderer r = block.GetComponentInChildren<Renderer>();
        if (r != null) return r.bounds.size.y;
        return 4f;
    }

    // -------------------------------------------------------------------------
    // Footprint from mesh bounds
    // -------------------------------------------------------------------------
    Vector2 GetFootprint(GameObject block, float rotationY)
    {
        Vector3 size;
        MeshFilter mf = block.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
            size = mf.sharedMesh.bounds.size;
        else
        {
            Renderer r = block.GetComponentInChildren<Renderer>();
            if (r == null) return new Vector2(4f, 4f);
            size = r.bounds.size;
        }
        bool swapped = Mathf.Abs(Mathf.Round(rotationY) % 180f) > 45f;
        return swapped ? new Vector2(size.z, size.x) : new Vector2(size.x, size.z);
    }

    // -------------------------------------------------------------------------
    // Footprint overlap check
    // -------------------------------------------------------------------------
    bool OverlapsExistingBlock(float x, float z, Vector2 footprint)
    {
        float hx = footprint.x / 2f + blockPadding;
        float hz = footprint.y / 2f + blockPadding;
        Rect nr = new Rect(x - hx, z - hz,
            footprint.x + blockPadding * 2f,
            footprint.y + blockPadding * 2f);

        foreach (Rect r in _placedFootprints)
            if (nr.Overlaps(r)) return true;

        return false;
    }

    void RegisterFootprint(float x, float z, Vector2 footprint)
    {
        _placedFootprints.Add(new Rect(
            x - footprint.x / 2f,
            z - footprint.y / 2f,
            footprint.x,
            footprint.y));
    }

    // -------------------------------------------------------------------------
    // Pass 1 — Ground blocks, big first then small, no overlap
    // -------------------------------------------------------------------------
    void SpawnGroundBlocks()
    {
        if (blockPrefabs == null || blockPrefabs.Length == 0) return;

        // Sort blocks largest to smallest — big blocks drop first!
        List<GameObject> sortedBlocks = new List<GameObject>(blockPrefabs);
        sortedBlocks.Sort((a, b) => {
            Vector2 fpA = GetFootprint(a, 0f);
            Vector2 fpB = GetFootprint(b, 0f);
            float areaA = fpA.x * fpA.y * GetBlockHeight(a);
            float areaB = fpB.x * fpB.y * GetBlockHeight(b);
            return areaB.CompareTo(areaA); // Largest first!
        });

        int totalCount = _rng.Range(minBlocks, maxBlocks + 1);

        // Split into large (first half of sorted list) and small (second half)
        int largeCount = totalCount / 2;
        int smallCount = totalCount - largeCount;
        int midPoint = sortedBlocks.Count / 2;

        List<GameObject> largeBlocks = sortedBlocks.GetRange(0, midPoint);
        List<GameObject> smallBlocks = sortedBlocks.GetRange(midPoint, sortedBlocks.Count - midPoint);

        // Spawn large blocks first
        SpawnBlockGroup(largeBlocks, largeCount);

        // Then small blocks
        SpawnBlockGroup(smallBlocks, smallCount);
    }

    void SpawnBlockGroup(List<GameObject> prefabs, int count)
    {
        if (prefabs == null || prefabs.Count == 0) return;

        int spawned = 0, attempts = 0;

        while (spawned < count && attempts < count * 8)
        {
            attempts++;

            GameObject prefab = prefabs[_rng.Range(0, prefabs.Count)];
            int[] rots = { 0, 90, 180, 270 };
            float rotY = rots[_rng.Range(0, rots.Length)];
            Quaternion rot = Quaternion.Euler(0f, rotY, 0f);

            Vector3 pos = GetGridPosition(
                -areaWidth / 2f + 6f, areaWidth / 2f - 6f,
                -areaDepth / 2f + 6f, areaDepth / 2f - 6f,
                floorY);

            if (IsTooCloseToReserved(pos)) continue;

            float scale = _rng.Range(minBlockScale, maxBlockScale);
            Vector2 fp = GetFootprint(prefab, rotY);

            // Scale footprint for accurate overlap check!
            Vector2 scaledFp = fp * scale;
            if (OverlapsExistingBlock(pos.x, pos.z, scaledFp)) continue;
            RegisterFootprint(pos.x, pos.z, scaledFp);

            float h = GetBlockHeight(prefab);
            _groundBlockTops.Add(new Vector3(pos.x, floorY + (h * scale), pos.z));

            AddBlock(prefab, pos, rot, scale);
            spawned++;
        }
    }

    // -------------------------------------------------------------------------
    // Pass 2 — Stack blocks on top
    // -------------------------------------------------------------------------
    void SpawnStackedBlocks()
    {
        if (_groundBlockTops.Count == 0 || blockPrefabs == null) return;

        // Sort blocks smallest to largest for stacking
        List<GameObject> sortedSmall = new List<GameObject>(blockPrefabs);
        sortedSmall.Sort((a, b) => {
            Vector2 fpA = GetFootprint(a, 0f);
            Vector2 fpB = GetFootprint(b, 0f);
            float areaA = fpA.x * fpA.y * GetBlockHeight(a);
            float areaB = fpB.x * fpB.y * GetBlockHeight(b);
            return areaA.CompareTo(areaB); // Smallest first!
        });

        // Only use the smaller half for stacking
        List<GameObject> smallBlocks = sortedSmall.GetRange(0, sortedSmall.Count / 2);

        // Take a snapshot of ground tops — we're going to add new tops as we build towers,
        // but we only want to start towers from the original ground blocks.
        List<Vector3> originalTops = new List<Vector3>(_groundBlockTops);

        foreach (Vector3 top in originalTops)
        {
            if (_rng.value > stackChance) continue;

            // Build a tower by stacking until randomness or height limit stops us
            Vector3 currentTop = top;
            int towerBlocks = 0;

            while (true)
            {
                // Pick from small blocks only!
                GameObject prefab = smallBlocks[_rng.Range(0, smallBlocks.Count)];
                int[] rots = { 0, 90, 180, 270 };
                float rotY = rots[_rng.Range(0, rots.Length)];
                Quaternion rot = Quaternion.Euler(0f, rotY, 0f);
                float scale = _rng.Range(minBlockScale, maxBlockScale);

                // Check height before placing — stop if next block would exceed safe zone
                float blockHeight = GetBlockHeight(prefab) * scale;
                if (currentTop.y + blockHeight > maxTowerHeight) break;

                // Mark this surface as covered so GetElevatedOrFloorPosition skips it
                _usedBlockTops.Add(currentTop);

                AddBlock(prefab, new Vector3(currentTop.x, currentTop.y, currentTop.z), rot, scale);
                towerBlocks++;

                // Update top position for next stack
                currentTop = new Vector3(currentTop.x, currentTop.y + blockHeight, currentTop.z);

                // Track this as a valid block top for interactives/steppers later
                _groundBlockTops.Add(currentTop);

                // First block always places, then roll to continue stacking
                if (_rng.value > stackContinueChance) break;
            }
        }
    }

    // -------------------------------------------------------------------------
    // Ramps — always on ground
    // -------------------------------------------------------------------------
    void SpawnRamps()
    {
        if (rampPrefabs == null || rampPrefabs.Length == 0) return;

        int count = _rng.Range(minRamps, maxRamps + 1);
        int spawned = 0, attempts = 0;

        while (spawned < count && attempts < count * 5)
        {
            attempts++;

            GameObject prefab = rampPrefabs[_rng.Range(0, rampPrefabs.Length)];
            int[] rots = { 0, 90, 180, 270 };
            float rotY = rots[_rng.Range(0, rots.Length)];
            Quaternion rot = Quaternion.Euler(0f, rotY, 0f);

            Vector3 pos = GetGridPosition(
                -areaWidth / 2f + 4f, areaWidth / 2f - 4f,
                -areaDepth / 2f + 4f, areaDepth / 2f - 4f,
                floorY);

            if (IsTooCloseToReserved(pos)) continue;

            Vector2 fp = GetFootprint(prefab, rotY);
            if (OverlapsExistingBlock(pos.x, pos.z, fp)) continue;
            RegisterFootprint(pos.x, pos.z, fp);

            AddBlock(prefab, pos, rot);
            spawned++;
        }
    }

    // -------------------------------------------------------------------------
    // Helper — add block at final position
    // -------------------------------------------------------------------------
    void AddBlock(GameObject prefab, Vector3 targetPos, Quaternion rot, float scale = 1f)
    {
        GameObject block = Instantiate(prefab, targetPos, rot, transform);
        block.transform.localScale = Vector3.one * scale;
        _spawnedObjects.Add(block);
        _spawnedBlocks.Add(block);
        _blockTargetPositions.Add(targetPos);
    }

    // -------------------------------------------------------------------------
    // Drop animation
    // -------------------------------------------------------------------------
    IEnumerator DropBlock(GameObject block, Vector3 targetPos)
    {
        if (block == null) yield break;

        Vector3 startPos = targetPos + Vector3.up * dropHeight;
        block.transform.position = startPos;

        float timer = 0f;
        while (timer < dropDuration)
        {
            if (block == null) yield break;
            // Speed up the fall by 1/SkipScale when skip is triggered (1x normally, 10x when skipped)
            float speed = 1f / Mathf.Max(0.0001f, SkipScale);
            timer += Time.deltaTime * speed;
            float t = timer / dropDuration;
            t = t * t;
            block.transform.position = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }

        if (block != null)
            block.transform.position = targetPos;
    }

    /// <summary>
    /// WaitForSeconds replacement that respects the intro skip multiplier.
    /// </summary>
    IEnumerator SkippableWait(float seconds)
    {
        float remaining = seconds;
        while (remaining > 0f)
        {
            float speed = 1f / Mathf.Max(0.0001f, SkipScale);
            remaining -= Time.deltaTime * speed;
            yield return null;
        }
    }

    IEnumerator DropBlocksSequence()
    {
        // Sort blocks by size — biggest drop first, smallest last
        // We need to sort both lists together so they stay paired
        List<int> sortedIndices = new List<int>();
        for (int i = 0; i < _spawnedBlocks.Count; i++) sortedIndices.Add(i);

        sortedIndices.Sort((a, b) =>
        {
            if (_spawnedBlocks[a] == null || _spawnedBlocks[b] == null) return 0;
            Vector3 scaleA = _spawnedBlocks[a].transform.localScale;
            Vector3 scaleB = _spawnedBlocks[b].transform.localScale;
            float volumeA = scaleA.x * scaleA.y * scaleA.z;
            float volumeB = scaleB.x * scaleB.y * scaleB.z;
            return volumeB.CompareTo(volumeA); // Biggest first
        });

        // Move blocks up to drop height first
        for (int i = 0; i < _spawnedBlocks.Count; i++)
            if (_spawnedBlocks[i] != null)
                _spawnedBlocks[i].transform.position = _blockTargetPositions[i] + Vector3.up * dropHeight;

        yield return SkippableWait(0.1f);

        // Drop staggered in sorted order (biggest to smallest)
        foreach (int idx in sortedIndices)
        {
            if (_spawnedBlocks[idx] != null)
                StartCoroutine(DropBlock(_spawnedBlocks[idx], _blockTargetPositions[idx]));
            yield return SkippableWait(staggerDelay);
        }

        TurnManager tm = FindAnyObjectByType<TurnManager>();

        // Player starts gliding immediately as blocks fall (gameplay only)
        if (!backgroundMode)
            StartCoroutine(GlidePlayerIn(tm));

        // Wait for all blocks to settle
        float totalWait = (_spawnedBlocks.Count * staggerDelay) + dropDuration + 1f;
        yield return SkippableWait(totalWait);

        // Background backdrop: blocks only — skip all gameplay objects and finish here
        if (backgroundMode)
            yield break;

        // Bomb elements drop in — track which objects are added so we can boing them
        // Exit is excluded: it stays hidden (scale 0) until the bomb is delivered
        // SpawnCollectibles and PlaceDeliveryZone MUST run before StepStones and Grass
        // so their raycasts only hit blocks and floor — not stepping stones or grass cubes
        int bombStartIdx = _spawnedObjects.Count;
        SpawnCollectibles();
        PlaceSpawnPoint();
        PlaceDeliveryZone();
        int bombEndIdx = _spawnedObjects.Count; // Captured before PlaceExit and grass
        PlaceExit();

        // Stepping stones — spawned AFTER interactives (hidden, revealed during inspection)
        SpawnStepStones();

        // Cube grass — background coroutine, runs alongside boing reveal
        StartCoroutine(SpawnCubeGrassCoroutine());

        // Wait for bomb elements to land
        yield return SkippableWait(dropDuration + 0.5f);

        // Boing bomb elements in — grass cubes excluded (they keep their individual sizes)
        AnimationCurve boingCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.5f, 1.3f),
            new Keyframe(0.75f, 0.9f),
            new Keyframe(1f, 1f)
        );
        for (int i = bombStartIdx; i < bombEndIdx; i++)
            if (_spawnedObjects[i] != null)
                _spawnedObjects[i].transform.localScale = Vector3.zero;

        for (int i = bombStartIdx; i < bombEndIdx; i++)
        {
            if (_spawnedObjects[i] == null) continue;
            StartCoroutine(BoingIn(_spawnedObjects[i], boingCurve, 0.4f));
            yield return new WaitForSeconds(0.1f);
        }

        if (tm != null) tm.OnLevelReady();
    }

    // -------------------------------------------------------------------------
    // Player glide — slow animated descent from Y=75 before handing off to physics
    // -------------------------------------------------------------------------
    IEnumerator GlidePlayerIn(TurnManager tm)
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) { if (tm != null) tm.ReleasePlayer(); yield break; }

        PlayerController  pc = player.GetComponent<PlayerController>();
        CharacterController cc = player.GetComponent<CharacterController>();

        // Enable CC so the CharacterController can move, then enter glide mode
        if (cc != null) cc.enabled = true;
        if (pc != null) pc.StartGlide();

        // Wait until HandleGlide detects ground contact and clears IsGliding
        // 30s safety timeout in case something goes wrong
        float timeout = 0f;
        while (pc != null && pc.IsGliding && timeout < 30f)
        {
            timeout += Time.deltaTime;
            yield return null;
        }

        // Hand off to normal physics — ReleasePlayer unfreezes movement
        if (tm != null) tm.ReleasePlayer();
    }

    // -------------------------------------------------------------------------
    // Style switching
    // -------------------------------------------------------------------------
    public void SetStyleChaotic() { levelStyle = LevelStyle.Chaotic; GenerateLevel(); }
    public void SetStyleStructured() { levelStyle = LevelStyle.Structured; GenerateLevel(); }

    // -------------------------------------------------------------------------
    // Elevated or floor position
    // -------------------------------------------------------------------------
    // hoverHeight = -1 means use collectibleHeight (default for bomb parts)
    Vector3 GetElevatedOrFloorPosition(Vector3 reserved, float hoverHeight = -1f)
    {
        float hover = hoverHeight < 0f ? collectibleHeight : hoverHeight;

        if (_rng.value > elevatedPlacementChance || _groundBlockTops.Count == 0)
        {
            // Floor placement — use floorY directly to avoid raycasting onto stacked blocks
            return new Vector3(reserved.x, floorY + hover, reserved.z);
        }

        // Find nearest UNUSED block top
        Vector3 nearest = Vector3.zero;
        float nearestDist = float.MaxValue;
        bool foundUnused = false;

        foreach (Vector3 top in _groundBlockTops)
        {
            // Skip block tops already used by another placed item
            if (_usedBlockTops.Contains(top)) continue;

            float dist = Vector2.Distance(
                new Vector2(reserved.x, reserved.z),
                new Vector2(top.x, top.z));
            if (dist < nearestDist) { nearest = top; nearestDist = dist; foundUnused = true; }
        }

        // Fallback: no unused block tops left — place on floor instead
        if (!foundUnused)
            return new Vector3(reserved.x, floorY + hover, reserved.z);

        // Use the stored ground block top Y directly — avoids raycasting onto stacked blocks above it
        _usedBlockTops.Add(nearest);
        return new Vector3(nearest.x, nearest.y + hover, nearest.z);
    }

    // -------------------------------------------------------------------------
    // Reservation system
    // -------------------------------------------------------------------------
    bool IsTooCloseToReserved(Vector3 pos, float newRadius = 0f)
    {
        for (int i = 0; i < _reservedPositions.Count; i++)
        {
            float dist = Vector2.Distance(
                new Vector2(pos.x, pos.z),
                new Vector2(_reservedPositions[i].x, _reservedPositions[i].z));

            // Distance must be at least both radii combined
            if (dist < _reservedRadii[i] + newRadius)
                return true;
        }
        return false;
    }

    void AddReservation(Vector3 pos, float radius)
    {
        _reservedPositions.Add(pos);
        _reservedRadii.Add(radius);
    }

    void ReserveCollectiblePositions()
    {
        if (collectiblePrefabs == null) return;

        // Collectibles can land on block tops — so ground reservation just needs
        // to keep them spread from each other, not from blocks.
        // Use a fixed small clearance regardless of density.
        float effectiveClearance = 5f;

        for (int i = 0; i < collectiblePrefabs.Length; i++)
        {
            int attempts = 0;
            bool reserved = false;
            while (attempts < 100)
            {
                float x = _rng.Range(-areaWidth / 2f + 4f, areaWidth / 2f - 4f);
                float z = _rng.Range(-areaDepth / 2f + 4f, areaDepth / 2f - 4f);
                Vector3 c = new Vector3(x, floorY, z);
                if (!IsTooCloseToReserved(c, effectiveClearance)) { AddReservation(c, effectiveClearance); reserved = true; break; }
                attempts++;
            }

            // Fallback — force reservation with reduced clearance to keep indices consistent
            if (!reserved)
            {
                float halfRadius = effectiveClearance * 0.5f;
                for (int tries = 0; tries < 100; tries++)
                {
                    float x = _rng.Range(-areaWidth / 2f + 4f, areaWidth / 2f - 4f);
                    float z = _rng.Range(-areaDepth / 2f + 4f, areaDepth / 2f - 4f);
                    Vector3 c = new Vector3(x, floorY, z);
                    if (!IsTooCloseToReserved(c, halfRadius)) { AddReservation(c, halfRadius); reserved = true; break; }
                }

                // Last resort — place at a random safe-ish spot
                if (!reserved)
                {
                    Vector3 fallback = new Vector3(_rng.Range(-areaWidth / 4f, areaWidth / 4f), floorY, _rng.Range(-areaDepth / 4f, areaDepth / 4f));
                    AddReservation(fallback, 1f);
                    Debug.LogWarning("Collectible " + i + " placed at fallback position!");
                }
            }
        }
    }

    void ReserveKeyObjectPositions()
    {
        float density = PlayerPrefs.GetInt("BlockDensity", 30) / 100f;
        float effectiveClearance = Mathf.Lerp(collectibleClearanceRadius, 2f, density);

        // Index N+0 — Spawn, south edge (PlaceSpawnPoint reads this)
        AddReservation(new Vector3(
            _rng.Range(-areaWidth / 4f, areaWidth / 4f), floorY,
            -areaDepth / 2f + 3f), effectiveClearance);

        // Index N+1 — Delivery zone, anywhere in the play area
        bool dzPlaced = false;
        int attempts = 0;
        while (attempts < 30)
        {
            float x = _rng.Range(-areaWidth / 2f + 8f, areaWidth / 2f - 8f);
            float z = _rng.Range(-areaDepth / 2f + 8f, areaDepth / 2f - 8f);
            Vector3 c = new Vector3(x, floorY, z);
            if (!IsTooCloseToReserved(c, effectiveClearance)) { AddReservation(c, effectiveClearance); dzPlaced = true; break; }
            attempts++;
        }
        if (!dzPlaced)
            AddReservation(new Vector3(0f, floorY, 0f), effectiveClearance * 0.5f);

        // Index N+2 — Exit, north edge (PlaceExit reads this)
        AddReservation(new Vector3(
            _rng.Range(-areaWidth / 4f, areaWidth / 4f), floorY,
            areaDepth / 2f - 4f), effectiveClearance);
    }

    // -------------------------------------------------------------------------
    // Collectibles and key objects
    // -------------------------------------------------------------------------
    void SpawnCollectibles()
    {
        if (collectiblePrefabs == null) return;

        for (int i = 0; i < collectiblePrefabs.Length; i++)
        {
            if (i >= _reservedPositions.Count) break;

            Vector3 targetPos = GetElevatedOrFloorPosition(_reservedPositions[i]);
            Vector3 spawnPos = targetPos + Vector3.up * dropHeight;

            GameObject c = Instantiate(collectiblePrefabs[i], spawnPos, Quaternion.identity, transform);
            c.transform.localScale = Vector3.zero;
            _spawnedCollectibles.Add(c);
            _spawnedObjects.Add(c);
            _collectibleSpawnPositions.Add(targetPos); // Save for player 2!
            SetPartHome(c, targetPos);
            StartCoroutine(DropBlock(c, targetPos));
        }
    }

    void PlaceSpawnPoint()
    {
        int idx = collectiblePrefabs != null ? collectiblePrefabs.Length : 0;
        if (idx >= _reservedPositions.Count) return;
        Vector3 r = _reservedPositions[idx];
        float y = GetSurfaceHeight(r.x, r.z) + 2f;
        if (spawnPointPrefab != null)
            _spawnedObjects.Add(Instantiate(spawnPointPrefab,
                new Vector3(r.x, y, r.z), Quaternion.identity, transform));
    }

    void PlaceDeliveryZone()
    {
        if (deliveryZonePrefab == null) return;

        // Coffin half-extents for overlap check (slightly smaller than actual to avoid false positives)
        Vector3 coffinHalfExtents = new Vector3(2.3f, 0.2f, 3.25f);

        // Only check against blocks — exclude floor by starting check above floorY
        // We step up through levels until we find a clear spot
        int blockOnlyMask = LayerMask.GetMask("Ground");

        Vector3 targetPos = new Vector3(0f, floorY + deliveryZoneHeight, 0f);
        bool found = false;

        for (int attempt = 0; attempt < 40 && !found; attempt++)
        {
            float x = _rng.Range(-areaWidth / 2f + 6f, areaWidth / 2f - 6f);
            float z = _rng.Range(-areaDepth / 2f + 6f, areaDepth / 2f - 6f);

            // Start checking from just above the floor, step up until clear
            for (float checkY = floorY + 0.5f; checkY < floorY + 40f; checkY += 1f)
            {
                Vector3 checkPos = new Vector3(x, checkY, z);
                Collider[] hits = Physics.OverlapBox(checkPos, coffinHalfExtents,
                    Quaternion.identity, blockOnlyMask);

                // Filter out the floor (it's at floorY, very thin)
                bool blockedByBlock = false;
                foreach (Collider c in hits)
                {
                    // Skip floor — it's at or below floorY
                    if (c.bounds.center.y <= floorY + 0.5f) continue;
                    blockedByBlock = true;
                    break;
                }

                if (!blockedByBlock)
                {
                    targetPos = new Vector3(x, checkY + deliveryZoneHeight, z);
                    found = true;
                    break;
                }
            }
        }

        if (!found)
            Debug.LogWarning("PlaceDeliveryZone: could not find clear spot!");

        // Snap to block center if landed on a block (visual polish)
        RaycastHit snapHit;
        if (Physics.Raycast(targetPos + Vector3.up * 2f, Vector3.down, out snapHit, 10f, blockOnlyMask))
        {
            // Only snap if it hit a block (not floor)
            if (snapHit.collider.bounds.center.y > floorY + 0.5f)
            {
                targetPos.x = snapHit.collider.bounds.center.x;
                targetPos.z = snapHit.collider.bounds.center.z;
            }
        }

        GameObject dz = Instantiate(deliveryZonePrefab,
            targetPos + Vector3.up * dropHeight, Quaternion.identity, transform);
        dz.transform.localScale = Vector3.zero;
        _spawnedObjects.Add(dz);
        StartCoroutine(DropBlock(dz, targetPos));
    }

    void PlaceExit()
    {
        if (exitPrefab == null) return;

        // Exit half-extents for overlap check (5.3 x 6.58 x 0.52)
        Vector3 exitHalfExtents = new Vector3(2.65f, 0.25f, 3.29f);

        int blockOnlyMask = LayerMask.GetMask("Ground");

        Vector3 targetPos = new Vector3(0f, floorY + exitHeight, 0f);
        bool found = false;

        for (int attempt = 0; attempt < 40 && !found; attempt++)
        {
            float x = _rng.Range(-areaWidth / 2f + 6f, areaWidth / 2f - 6f);
            float z = _rng.Range(-areaDepth / 2f + 6f, areaDepth / 2f - 6f);

            for (float checkY = floorY + 0.5f; checkY < floorY + 40f; checkY += 1f)
            {
                Vector3 checkPos = new Vector3(x, checkY, z);
                Collider[] hits = Physics.OverlapBox(checkPos, exitHalfExtents,
                    Quaternion.identity, blockOnlyMask);

                bool blockedByBlock = false;
                foreach (Collider c in hits)
                {
                    if (c.bounds.center.y <= floorY + 0.5f) continue;
                    blockedByBlock = true;
                    break;
                }

                if (!blockedByBlock)
                {
                    targetPos = new Vector3(x, checkY + exitHeight, z);
                    found = true;
                    break;
                }
            }
        }

        if (!found)
            Debug.LogWarning("PlaceExit: could not find clear spot!");

        // Exit stays at scale 0 until bomb delivered — no drop animation
        GameObject exit = Instantiate(exitPrefab, targetPos, Quaternion.identity, transform);
        exit.transform.localScale = Vector3.zero;
        _spawnedObjects.Add(exit);
    }

    // -------------------------------------------------------------------------
    // Called by LevelExit.RandomiseExitPosition — find a new valid spot
    // -------------------------------------------------------------------------
    public Vector3 GetRandomExitPosition()
    {
        Vector2 exitFootprint = new Vector2(3f, 3f);

        if (_groundBlockTops.Count > 0)
        {
            List<Vector3> shuffled = new List<Vector3>(_groundBlockTops);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = _exitRng.Range(0, i + 1);
                Vector3 tmp = shuffled[i]; shuffled[i] = shuffled[j]; shuffled[j] = tmp;
            }

            // Tier 1 — prefer block tops that respect exit clearance and aren't used
            foreach (Vector3 top in shuffled)
            {
                if (_usedBlockTops.Contains(top)) continue;
                Vector3 candidate = new Vector3(top.x, floorY, top.z);
                if (IsTooCloseToReserved(candidate, exitClearanceRadius)) continue;
                _usedBlockTops.Add(top);
                return new Vector3(top.x, GetSurfaceHeight(top.x, top.z) + exitHeight, top.z);
            }

            // Tier 2 — sparse map fallback: any unused block top regardless of clearance
            foreach (Vector3 top in shuffled)
            {
                if (_usedBlockTops.Contains(top)) continue;
                _usedBlockTops.Add(top);
                return new Vector3(top.x, GetSurfaceHeight(top.x, top.z) + exitHeight, top.z);
            }
        }

        // Tier 3 — floor placement with exit clearance
        for (int i = 0; i < 40; i++)
        {
            float x = _exitRng.Range(-areaWidth / 2f + 4f, areaWidth / 2f - 4f);
            float z = _exitRng.Range(-areaDepth / 2f + 4f, areaDepth / 2f - 4f);
            Vector3 candidate = new Vector3(x, floorY, z);
            if (IsTooCloseToReserved(candidate, exitClearanceRadius)) continue;
            if (OverlapsExistingBlock(x, z, exitFootprint)) continue;
            return new Vector3(candidate.x, GetSurfaceHeight(x, z) + exitHeight, candidate.z);
        }

        // Tier 4 — floor placement, no clearance check
        for (int i = 0; i < 40; i++)
        {
            float fx = _exitRng.Range(-areaWidth / 3f, areaWidth / 3f);
            float fz = _exitRng.Range(-areaDepth / 3f, areaDepth / 3f);
            if (OverlapsExistingBlock(fx, fz, exitFootprint)) continue;
            return new Vector3(fx, GetSurfaceHeight(fx, fz) + exitHeight, fz);
        }

        // Last resort — center
        return new Vector3(0f, GetSurfaceHeight(0f, 0f) + exitHeight, 0f);
    }

    // -------------------------------------------------------------------------
    // Stepping Stones — shelves on block sides, or helpers floating near blocks
    // -------------------------------------------------------------------------
    void SpawnStepStones()
    {
        if (stepStonePrefab == null || _spawnedBlocks.Count == 0) return;

        int totalCount = _rng.Range(minStepStones, maxStepStones + 1);
        int spawned = 0, attempts = 0;

        while (spawned < totalCount && attempts < totalCount * 5)
        {
            attempts++;

            // Pick a random existing block to attach/neighbour
            GameObject block = _spawnedBlocks[_rng.Range(0, _spawnedBlocks.Count)];
            if (block == null) continue;

            Vector3 blockPos = block.transform.position;
            Vector3 blockScale = block.transform.localScale;
            float blockHeight = GetBlockHeight(block) * blockScale.y;

            // Pick a random side (x+, x-, z+, z-)
            Vector3 sideDir = Vector3.zero;
            int side = _rng.Range(0, 4);
            if (side == 0) sideDir = Vector3.right;
            else if (side == 1) sideDir = Vector3.left;
            else if (side == 2) sideDir = Vector3.forward;
            else sideDir = Vector3.back;

            // Footprint extent of the block along the picked direction
            Vector2 fp = GetFootprint(block, block.transform.eulerAngles.y);
            Vector2 scaledFp = fp * blockScale.x; // assume uniform xz scale
            float sideDistance = (Mathf.Abs(sideDir.x) > 0.5f ? scaledFp.x : scaledFp.y) * 0.5f;

            // Random height on the block side
            float stoneY = blockPos.y + _rng.Range(stepStoneMinHeight, Mathf.Min(stepStoneMaxHeight, blockHeight));

            // 50/50 shelf vs helper
            bool isShelf = _rng.value < 0.5f;
            float outOffset = isShelf ? sideDistance + 0.5f : sideDistance + stepStoneHelperOffset;

            Vector3 stonePos = new Vector3(
                blockPos.x + sideDir.x * outOffset,
                stoneY,
                blockPos.z + sideDir.z * outOffset
            );

            // Keep away from reserved zones
            if (IsTooCloseToReserved(stonePos, stepStoneAvoidRadius)) continue;

            // Keep away from other step stones (3D distance check)
            bool tooCloseToStone = false;
            foreach (GameObject other in _spawnedStepStones)
            {
                if (other == null) continue;
                if (Vector3.Distance(stonePos, other.transform.position) < stepStoneSeparation)
                {
                    tooCloseToStone = true;
                    break;
                }
            }
            if (tooCloseToStone) continue;

            // Spawn
            GameObject stone = Instantiate(stepStonePrefab, stonePos, Quaternion.identity, transform);
            stone.transform.localScale = Vector3.zero;
            _spawnedObjects.Add(stone);
            _spawnedStepStones.Add(stone);
            spawned++;
        }

        // Apply current colour scheme to all step stones
        if (_colourManager != null)
            _colourManager.ApplyToStepStones(_spawnedStepStones, _rng);
    }

    // -------------------------------------------------------------------------
    // Cube Grass — small decorative cubes on block edges/bases and top ledges
    // -------------------------------------------------------------------------
    bool UseOsselGrass => useOsselGrass && osselGrass != null && osselGrass.IsReady;

    IEnumerator SpawnCubeGrassCoroutine()
    {
        if (UseOsselGrass)
        {
            yield return SpawnOsselGrassCoroutine();
            yield break;
        }

        int clusterCount = _grassRng.Range(minClusters, maxClusters + 1);

        for (int c = 0; c < clusterCount; c++)
        {
            // Find a cluster centre on any surface within the play area
            Vector3 centre = Vector3.zero;
            bool foundCentre = false;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                float x = _grassRng.Range(-areaWidth * 0.45f, areaWidth * 0.45f);
                float z = _grassRng.Range(-areaDepth * 0.45f, areaDepth * 0.45f);
                Ray centreRay = new Ray(new Vector3(x, 100f, z), Vector3.down);
                RaycastHit centreHit;
                if (!Physics.Raycast(centreRay, out centreHit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                Vector3 candidate = new Vector3(x, centreHit.point.y, z);
                if (IsTooCloseToReserved(candidate, 2f)) continue;
                centre = candidate;
                foundCentre = true;
                break;
            }
            if (!foundCentre) continue;

            // Scatter cubes around the centre
            int cubeCount = _grassRng.Range(minCubesPerCluster, maxCubesPerCluster + 1);
            for (int i = 0; i < cubeCount; i++)
            {
                Vector2 offset = _grassRng.insideUnitCircle * clusterRadius;
                float cx = centre.x + offset.x;
                float cz = centre.z + offset.y;

                Ray grassRay = new Ray(new Vector3(cx, 100f, cz), Vector3.down);
                RaycastHit grassHit;
                if (!Physics.Raycast(grassRay, out grassHit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                // Higher surface = smaller cube
                float heightT = Mathf.Clamp01((grassHit.point.y - floorY) / maxTowerHeight);
                float sizeMax = Mathf.Lerp(cubeGrassMaxSize, 0.08f, heightT);
                float cubeSize = _grassRng.Range(0.05f, sizeMax);
                float half = cubeSize * 0.5f;

                int[] rots = { 0, 90, 180, 270 };
                float rotY = rots[_grassRng.Range(0, rots.Length)];

                float pivotOffset = (cubeGrassPrefab != null) ? 0f : half;
                Vector3 grassPos = new Vector3(cx, grassHit.point.y + pivotOffset, cz);

                bool tooClose = false;
                foreach (GameObject other in _spawnedCubeGrass)
                {
                    if (other == null) continue;
                    float otherSize = other.transform.localScale.x;
                    if (Vector3.Distance(grassPos, other.transform.position) < (cubeSize + otherSize) * 0.5f)
                    { tooClose = true; break; }
                }
                if (tooClose) continue;

                GameObject cube;
                if (cubeGrassPrefab != null)
                {
                    cube = Instantiate(cubeGrassPrefab, grassPos, Quaternion.Euler(0f, rotY, 0f), transform);
                    cube.transform.localScale = Vector3.one * cubeSize;
                }
                else
                {
                    cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.transform.SetParent(transform);
                    cube.transform.position = grassPos;
                    cube.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                    cube.transform.localScale = Vector3.one * cubeSize;
                    Collider col = cube.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                }

                CubeGrassWiggle wiggle = cube.AddComponent<CubeGrassWiggle>();
                wiggle.triggerRadius = cubeGrassTriggerRadius;
                wiggle.maxTiltAngle  = cubeGrassMaxTilt;

                foreach (Renderer r in cube.GetComponentsInChildren<Renderer>())
                    r.enabled = false;

                _spawnedObjects.Add(cube);
                _spawnedCubeGrass.Add(cube);

                yield return null; // one cube per frame — no freeze
            }
        }

        if (_colourManager != null)
            _colourManager.ApplyToCubeGrass(_spawnedCubeGrass);
    }

    public void TriggerGrassGrow()
    {
        if (UseOsselGrass)
        {
            osselGrass.Grow();
            return;
        }
        StartCoroutine(GrowCubeGrass());
    }

    // -------------------------------------------------------------------------
    // Ossel Grass — clusters of grass clumps (from Ossel's Odyssey), drawn with
    // GPU instancing by OsselGrass. Same cluster placement as the cube grass.
    // -------------------------------------------------------------------------
    IEnumerator SpawnOsselGrassCoroutine()
    {
        osselGrass.Clear();
        int clusterCount = _grassRng.Range(minClusters, maxClusters + 1);
        int placedThisFrame = 0;

        for (int c = 0; c < clusterCount; c++)
        {
            // Find a cluster centre on any surface within the play area
            Vector3 centre = Vector3.zero;
            bool foundCentre = false;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                float x = _grassRng.Range(-areaWidth * 0.45f, areaWidth * 0.45f);
                float z = _grassRng.Range(-areaDepth * 0.45f, areaDepth * 0.45f);
                if (!Physics.Raycast(new Vector3(x, 100f, z), Vector3.down, out RaycastHit centreHit, 200f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                Vector3 candidate = new Vector3(x, centreHit.point.y, z);
                if (IsTooCloseToReserved(candidate, 2f)) continue;
                centre = candidate;
                foundCentre = true;
                break;
            }
            if (!foundCentre) continue;

            int clumpCount = Mathf.Max(1, Mathf.RoundToInt(
                _grassRng.Range(minCubesPerCluster, maxCubesPerCluster + 1) * osselClumpsPerCluster));

            for (int i = 0; i < clumpCount; i++)
            {
                Vector2 offset = _grassRng.insideUnitCircle * clusterRadius;
                Vector3 rayStart = new Vector3(centre.x + offset.x, 100f, centre.z + offset.y);
                if (!Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 200f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                // only on fairly flat tops (ramps are fine, walls are not)
                if (hit.normal.y < 0.6f) continue;

                // Higher surface = smaller clump
                float heightT = Mathf.Clamp01((hit.point.y - floorY) / maxTowerHeight);
                float size = _grassRng.Range(osselClumpMinSize, osselClumpMaxSize) * (1f - heightT * osselHighShrink);

                osselGrass.AddClump(hit.point, size);

                if (++placedThisFrame >= Mathf.Max(1, osselClumpsPerFrame))
                {
                    placedThisFrame = 0;
                    yield return null; // spread over frames — no freeze
                }
            }
        }

        osselGrass.FinishLevel(_colourManager);
    }

    public void TriggerStepStonesReveal()
    {
        StartCoroutine(RevealStepStones());
    }

    IEnumerator GrowCubeGrass()
    {
        if (_spawnedCubeGrass.Count == 0) yield break;

        GameObject[] cubes = _spawnedCubeGrass.ToArray();

        // Ease-out grow with a small overshoot — feels organic
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f,    0f),
            new Keyframe(0.6f,  1.1f),
            new Keyframe(1f,    1f)
        );
        float duration = 0.5f;

        foreach (GameObject cube in cubes)
        {
            if (cube == null) continue;
            StartCoroutine(GrowIn(cube, curve, duration));
            yield return new WaitForSeconds(cubeGrassRevealDelay);
        }
    }

    IEnumerator GrowIn(GameObject obj, AnimationCurve curve, float duration)
    {
        if (obj == null) yield break;

        float size = obj.transform.localScale.x; // uniform scale set at spawn

        // Show cube now that colour has been applied
        foreach (Renderer r in obj.GetComponentsInChildren<Renderer>())
            r.enabled = true;

        // Grow only on Y (bottom-pivot prefab grows upward from ground)
        float timer = 0f;
        while (timer < duration)
        {
            if (obj == null) yield break;
            timer += Time.deltaTime;
            obj.transform.localScale = new Vector3(size, curve.Evaluate(timer / duration) * size, size);
            yield return null;
        }

        if (obj != null) obj.transform.localScale = Vector3.one * size;
    }

    IEnumerator RevealStepStones()
    {
        if (_spawnedStepStones.Count == 0) yield break;

        // Snapshot so ClearLevel() can't invalidate the iterator mid-coroutine
        GameObject[] stones = _spawnedStepStones.ToArray();

        foreach (GameObject stone in stones)
        {
            if (stone == null) continue;
            stone.transform.localScale = Vector3.zero;
        }

        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.5f, 1.3f),
            new Keyframe(0.75f, 0.9f),
            new Keyframe(1f, 1f)
        );
        float duration = 0.4f;

        foreach (GameObject stone in stones)
        {
            if (stone == null) continue;
            StartCoroutine(BoingIn(stone, curve, duration));
            yield return new WaitForSeconds(stepStoneRevealDelay);
        }
    }

    IEnumerator BoingIn(GameObject obj, AnimationCurve curve, float duration)
    {
        if (obj == null) yield break;
        Vector3 originalScale = Vector3.one;
        float timer = 0f;
        while (timer < duration)
        {
            if (obj == null) yield break;
            timer += Time.deltaTime;
            float t = timer / duration;
            obj.transform.localScale = originalScale * curve.Evaluate(t);
            yield return null;
        }
        if (obj != null) obj.transform.localScale = originalScale;
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------
    Vector3 GetGridPosition(float minX, float maxX, float minZ, float maxZ, float y)
    {
        float x = Mathf.Round(_rng.Range(minX, maxX) / gridSize) * gridSize;
        float z = Mathf.Round(_rng.Range(minZ, maxZ) / gridSize) * gridSize;
        x += _rng.Range(-gridRandomOffset, gridRandomOffset);
        z += _rng.Range(-gridRandomOffset, gridRandomOffset);
        x = Mathf.Clamp(x, -areaWidth / 2f + 2f, areaWidth / 2f - 2f);
        z = Mathf.Clamp(z, -areaDepth / 2f + 2f, areaDepth / 2f - 2f);
        return new Vector3(x, y, z);
    }

    float GetSurfaceHeight(float x, float z)
    {
        Ray ray = new Ray(new Vector3(x, 100f, z), Vector3.down);
        // Ignore the player: someone standing here must not change the height
        float nearest = float.MaxValue;
        float y = floorY;
        foreach (RaycastHit hit in Physics.RaycastAll(ray, 200f))
        {
            if (hit.distance >= nearest || hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            nearest = hit.distance;
            y = hit.point.y;
        }
        return y;
    }

    public void ResetCollectibles()
    {
        foreach (GameObject c in _spawnedCollectibles)
            if (c != null) Destroy(c);
        _spawnedCollectibles.Clear();

        // Use exact same positions as player 1!
        for (int i = 0; i < collectiblePrefabs.Length; i++)
        {
            if (i >= _collectibleSpawnPositions.Count) break;
            Vector3 targetPos = _collectibleSpawnPositions[i];
            Vector3 spawnPos = targetPos + Vector3.up * dropHeight;
            GameObject c = Instantiate(collectiblePrefabs[i], spawnPos, Quaternion.identity, transform);
            _spawnedCollectibles.Add(c);
            _spawnedObjects.Add(c);
            SetPartHome(c, targetPos);
            StartCoroutine(DropBlock(c, targetPos));
        }
    }

    static void SetPartHome(GameObject c, Vector3 home)
    {
        BombPart part = c.GetComponentInChildren<BombPart>();
        if (part != null) part.SetHome(home);
    }

    public void ClearLevel()
    {
        if (cloudSpawner != null) cloudSpawner.ClearClouds();

        if (_floorInstance != null) { Destroy(_floorInstance); _floorInstance = null; }

        foreach (GameObject obj in _spawnedObjects)
            if (obj != null) Destroy(obj);
        _spawnedObjects.Clear();
        _spawnedCollectibles.Clear();
        _spawnedBlocks.Clear();
        _spawnedStepStones.Clear();
        _spawnedCubeGrass.Clear();
        if (osselGrass != null) osselGrass.Clear();
        _blockTargetPositions.Clear();
        _groundBlockTops.Clear();
        _usedBlockTops.Clear();
        _reservedPositions.Clear();
        _reservedRadii.Clear();
        _placedFootprints.Clear();
        _collectibleSpawnPositions.Clear();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0f, 1f, 0f, 0.2f);
        Gizmos.DrawWireCube(new Vector3(0f, floorY + 3f, 0f), new Vector3(areaWidth, 6f, areaDepth));
        Gizmos.color = Color.blue;
        Gizmos.DrawWireCube(new Vector3(0f, floorY + 1f, -areaDepth / 2f + 3f), new Vector3(10f, 2f, 1f));
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(new Vector3(0f, floorY + 1f, areaDepth / 2f - 3f), new Vector3(10f, 2f, 1f));
    }
}

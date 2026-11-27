using UnityEngine;

/// <summary>
/// Triggers the StartScreen's decorative level backdrop once on load.
/// Put this in the StartScreen scene alongside a LevelGenerator that has
/// backgroundMode = true. Picks a colour scheme, then the blocks fall in
/// once and settle behind the UI.
/// </summary>
public class MenuBackdrop : MonoBehaviour
{
    [Tooltip("The LevelGenerator configured with backgroundMode = true.")]
    public LevelGenerator levelGenerator;

    [Tooltip("Optional — the ColourManager. Found automatically if left empty.")]
    public ColourManager colourManager;

    void Start()
    {
        if (levelGenerator == null)
            levelGenerator = FindAnyObjectByType<LevelGenerator>();

        if (colourManager == null)
            colourManager = FindAnyObjectByType<ColourManager>();

        // Pick a colour scheme first so the blocks aren't rendered white.
        if (colourManager != null)
            colourManager.ApplyRandomScheme();

        if (levelGenerator != null)
        {
            levelGenerator.backgroundMode = true;
            levelGenerator.GenerateLevel();
        }
        else
        {
            Debug.LogWarning("MenuBackdrop: no LevelGenerator assigned or found.");
        }
    }
}

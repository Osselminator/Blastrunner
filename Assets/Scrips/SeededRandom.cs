using UnityEngine;

/// <summary>
/// A private dice for the level generator.
/// The same seed always gives the same row of numbers, no matter what sounds,
/// animations or effects do with Unity's shared Random in the meantime.
/// Needed for online play: every player builds the same level from one seed.
/// </summary>
public class SeededRandom
{
    private uint _state;

    // stream = separate dice for separate jobs (level, exit, grass), so that
    // one job rolling more often can't change the results of another.
    public SeededRandom(int seed, int stream = 0)
    {
        unchecked
        {
            uint h = (uint)seed * 2654435761u + (uint)stream * 2246822519u + 374761393u;
            h ^= h >> 15; h *= 2246822519u;
            h ^= h >> 13; h *= 3266489917u;
            h ^= h >> 16;
            _state = h != 0 ? h : 1u; // xorshift must never be 0
        }
    }

    uint Next()
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        _state ^= _state << 5;
        return _state;
    }

    /// <summary>0 to 1 (never exactly 1)</summary>
    public float value => (Next() >> 8) * (1f / 16777216f);

    /// <summary>Whole number from min to max - 1, like Unity's Random.Range</summary>
    public int Range(int min, int max)
    {
        return max <= min ? min : min + (int)(Next() % (uint)(max - min));
    }

    public float Range(float min, float max)
    {
        return min + (max - min) * value;
    }

    public Vector2 insideUnitCircle
    {
        get
        {
            while (true)
            {
                Vector2 p = new Vector2(Range(-1f, 1f), Range(-1f, 1f));
                if (p.sqrMagnitude <= 1f) return p;
            }
        }
    }
}

using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Animates the "_DissolveAmount" shader property (0 -> 1) on the currently
/// active character mesh, producing the portal-exit dissolve.
/// Attach to the Player root. Call StartDissolve() when the player exits.
///
/// Uses MaterialPropertyBlock so values are set per-renderer at runtime
/// without creating material instances. Characters whose material lacks
/// "_DissolveAmount" (e.g. Ginny) are safely skipped.
/// </summary>
public class CharacterDissolve : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Seconds for the full dissolve (0 -> 1).")]
    public float dissolveDuration = 1f;

    private static readonly int DissolveID = Shader.PropertyToID("_DissolveAmount");

    private bool _dissolving = false;
    private MaterialPropertyBlock _mpb;

    void Awake()
    {
        _mpb = new MaterialPropertyBlock();
    }

    /// <summary>
    /// Starts the dissolve on all active renderers under this player
    /// whose shared material has the _DissolveAmount property.
    /// </summary>
    public void StartDissolve()
    {
        if (_dissolving) return;
        _dissolving = true;

        // Snap the active character to idle so the walk/run clip (and its
        // footstep animation events) stops while dissolving.
        foreach (Animator anim in GetComponentsInChildren<Animator>(false))
        {
            if (anim == null || anim.runtimeAnimatorController == null) continue;
            if (HasParam(anim, "Speed"))       anim.SetFloat("Speed", 0f);
            if (HasParam(anim, "StrafeSpeed")) anim.SetFloat("StrafeSpeed", 0f);
        }

        StartCoroutine(DissolveRoutine());
    }

    /// <summary>
    /// Instantly resets dissolve back to 0 on all renderers (active or not),
    /// so a returning character is solid again.
    /// </summary>
    public void ResetDissolve()
    {
        _dissolving = false;
        StopAllCoroutines();

        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(DissolveID))
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(DissolveID, 0f);
                r.SetPropertyBlock(_mpb);
            }
        }
    }

    private IEnumerator DissolveRoutine()
    {
        // Collect active renderers whose shared material supports dissolve
        List<Renderer> targets = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(false)) // active only
        {
            if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(DissolveID))
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(DissolveID, 0f);
                r.SetPropertyBlock(_mpb);
                targets.Add(r);
            }
        }

        if (targets.Count == 0)
            yield break; // e.g. Ginny — no dissolve material, nothing to do

        float t = 0f;
        while (t < dissolveDuration)
        {
            t += Time.deltaTime;
            float amount = Mathf.Clamp01(t / dissolveDuration);
            for (int i = 0; i < targets.Count; i++)
            {
                Renderer r = targets[i];
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(DissolveID, amount);
                r.SetPropertyBlock(_mpb);
            }
            yield return null;
        }

        for (int i = 0; i < targets.Count; i++)
        {
            Renderer r = targets[i];
            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(DissolveID, 1f);
            r.SetPropertyBlock(_mpb);
        }
    }

    private static bool HasParam(Animator anim, string name)
    {
        foreach (var p in anim.parameters)
            if (p.name == name) return true;
        return false;
    }
}

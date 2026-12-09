using UnityEditor;
using UnityEngine;

/// <summary>
/// One-time asset fix (Phase 4 QA): the Burst particle material rendered as
/// hard-edged square quads because it had no texture and opaque blending.
/// Assigns the procedural radial-gradient sprite
/// (Assets/Textures/particle_soft.png, generated like generate_textures.py)
/// as _BaseMap and switches the URP Particles/Unlit material to transparent
/// alpha blending (SrcAlpha / OneMinusSrcAlpha, no Z-write, queue 3000).
/// Idempotent — safe to re-run. Run:
///   ./run-unity.sh -batchmode -nographics -executeMethod ApplyBurstTexture.Run -quit
/// </summary>
public static class ApplyBurstTexture
{
    public static void Run()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Burst.mat");
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/particle_soft.png");
        if (mat == null) { Debug.LogError("ApplyBurstTexture: Burst.mat not found."); EditorApplication.Exit(1); return; }
        if (tex == null) { Debug.LogError("ApplyBurstTexture: particle_soft.png not found (import it first)."); EditorApplication.Exit(1); return; }

        mat.SetTexture("_BaseMap", tex);
        // URP Lit/Particles surface properties: _Surface 1 = Transparent,
        // _Blend 0 = Alpha, _SrcBlend 5 = SrcAlpha, _DstBlend 10 = OneMinusSrcAlpha.
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", 5f);
        mat.SetFloat("_DstBlend", 10f);
        mat.SetFloat("_SrcBlendAlpha", 1f);
        mat.SetFloat("_DstBlendAlpha", 10f);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_AlphaClip", 0f);
        mat.renderQueue = 3000;
        mat.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log("ApplyBurstTexture: Burst.mat now uses particle_soft.png, transparent alpha blend, queue 3000.");
        EditorApplication.Exit(0);
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// Phase 4 QA fix: enlarge the pre-placed Fx burst pool from 8 to 14.
/// Why: the first QA run exhausted the pool of 8 twice in one VsAI match —
/// impact dust is throttled to 1 per 0.2 s but each burst holds a slot for
/// ~1.35 s (0.6 s duration + 0.55 s lifetime + 0.2 s return delay), so up to
/// 7 impact bursts can be alive at once; a round win then asks for 5
/// confetti (+1 gate burst) on top, i.e. a real worst case of 13. 14 leaves
/// one spare. Adds Burst_8…Burst_13 as prefab instances under the existing
/// FxPool transform and extends Fx.burstSystems. Run:
///   ./run-unity.sh -batchmode -nographics -executeMethod EnlargeFxPool.Run -quit
/// </summary>
public static class EnlargeFxPool
{
    const int TargetCount = 14;

    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        var fxGo = GameObject.Find("Fx");
        if (fxGo == null) { Debug.LogError("EnlargeFxPool: no Fx object in the scene."); EditorApplication.Exit(1); return; }
        var fx = fxGo.GetComponent<Fx>();
        if (fx == null) { Debug.LogError("EnlargeFxPool: Fx object has no Fx component."); EditorApplication.Exit(1); return; }
        var poolParent = fx.poolParent;
        if (poolParent == null) { Debug.LogError("EnlargeFxPool: Fx.poolParent is not wired."); EditorApplication.Exit(1); return; }
        var burstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Burst.prefab");
        if (burstPrefab == null) { Debug.LogError("EnlargeFxPool: Burst prefab not found."); EditorApplication.Exit(1); return; }

        int existing = fx.burstSystems != null ? fx.burstSystems.Length : 0;
        if (existing >= TargetCount)
        {
            Debug.Log("EnlargeFxPool: pool already has " + existing + " systems — nothing to do.");
            EditorApplication.Exit(0);
            return;
        }
        var systems = new ParticleSystem[TargetCount];
        for (int i = 0; i < existing; i++) systems[i] = fx.burstSystems[i];
        for (int i = existing; i < TargetCount; i++)
        {
            var burstGo = (GameObject)PrefabUtility.InstantiatePrefab(burstPrefab, poolParent);
            burstGo.name = "Burst_" + i;
            burstGo.SetActive(false);
            systems[i] = burstGo.GetComponent<ParticleSystem>();
            if (systems[i] == null) { Debug.LogError("EnlargeFxPool: Burst_" + i + " has no ParticleSystem."); EditorApplication.Exit(1); return; }
        }
        fx.burstSystems = systems;
        EditorUtility.SetDirty(fxGo);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Game.unity");
        Debug.Log("EnlargeFxPool: pool enlarged " + existing + " -> " + TargetCount + " (Burst_0…Burst_" + (TargetCount - 1) + "), scene saved.");
        EditorApplication.Exit(0);
    }
}

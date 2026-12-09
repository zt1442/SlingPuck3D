using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using SlingPuck;

/// <summary>
/// Phase 3 scene/prefab patch: applies the Phase 3 additions to the LIVE
/// Game.unity + Puck.prefab WITHOUT a full SceneBuilder rebuild (worker 2's
/// scene stands; this only adds what Phase 3 needs). Idempotent — safe to
/// re-run; it skips anything already patched. Run:
///   ./run-unity.sh -batchmode -nographics -executeMethod Phase3Polish.ApplyToScene -quit
/// SceneBuilder.cs carries the same changes, so a future full rebuild
/// produces the same result.
/// What it does:
///   1. Puck prefab: mesh moves onto a "Visual" child (scale 1, h/2, 1);
///      root scale back to (1,1,1) so the BoxCollider is the true puck size
///      (fixes v1's sunken-puck bug — the root scale shrank the collider to
///      h*h/2 tall, so pucks sank ~0.12 into the board at match start).
///      Puck.visual is wired to the child.
///   2. AudioManager: adds the 9th pre-placed AudioSource (dedicated music
///      source, looped, Music group) and wires musicSource + musicClip.
///   3. PausePanel: adds the MuteButton ("SOUND: ON/OFF") and wires
///      UIManager.muteButton / muteButtonText.
/// </summary>
public static class Phase3Polish
{
    public static void ApplyToScene()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        PatchPuckPrefab();
        PatchBurstPrefab();
        PatchAudioManager();
        PatchFxPool();
        PatchPauseMenu();
        PatchPowerFillSprite();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("Phase3Polish: applied (puck Visual child, burst material, music source, Fx pool 8, mute button, power-fill sprite).");
    }

    static void PatchPuckPrefab()
    {
        const string path = "Assets/Prefabs/Puck.prefab";
        var cfg = AssetDatabase.LoadAssetAtPath<BoardConfig>("Assets/ScriptableObjects/BoardConfig.asset");
        float h = cfg != null ? cfg.puckHeight : 0.28f;
        float r = cfg != null ? cfg.puckRadius : 0.375f;

        var contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null) { Debug.LogError("Phase3Polish: Puck.prefab not found at " + path); return; }

        var puck = contents.GetComponent<Puck>();
        var existingVisual = contents.transform.Find("Visual");
        if (existingVisual != null && puck != null && puck.visual == existingVisual)
        {
            Debug.Log("Phase3Polish: Puck prefab already patched — skipping.");
            PrefabUtility.UnloadPrefabContents(contents);
            return;
        }

        // Move the mesh off the root onto a Visual child.
        var oldFilter = contents.GetComponent<MeshFilter>();
        var oldRend = contents.GetComponent<MeshRenderer>();
        Mesh mesh = oldFilter != null ? oldFilter.sharedMesh : null;
        if (oldFilter != null) Object.DestroyImmediate(oldFilter);
        if (oldRend != null) Object.DestroyImmediate(oldRend);
        if (existingVisual != null) Object.DestroyImmediate(existingVisual.gameObject);

        var visual = new GameObject("Visual");
        visual.transform.SetParent(contents.transform);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localScale = new Vector3(1f, h / 2f, 1f); // cylinder mesh is 2 units tall
        var mf = visual.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = visual.AddComponent<MeshRenderer>();
        mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PuckBlack.mat");

        // Root back to (1,1,1): the BoxCollider is now the true puck size.
        contents.transform.localScale = Vector3.one;
        var col = contents.GetComponent<BoxCollider>();
        if (col != null) col.size = new Vector3(r * 2f, h, r * 2f);
        if (puck != null) puck.visual = visual.transform;
        else Debug.LogError("Phase3Polish: no Puck component on the prefab root.");

        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
        Debug.Log("Phase3Polish: Puck prefab restructured (Visual child, root scale 1, collider true size).");
    }

    static void PatchAudioManager()
    {
        var audio = Object.FindFirstObjectByType<AudioManager>();
        if (audio == null) { Debug.LogError("Phase3Polish: no AudioManager in the scene."); return; }
        var go = audio.gameObject;
        var sources = go.GetComponents<AudioSource>();
        AudioSource musicSrc = audio.musicSource;
        if (musicSrc == null)
        {
            if (sources.Length == 8)
            {
                musicSrc = go.AddComponent<AudioSource>();
                musicSrc.loop = true;
                musicSrc.playOnAwake = false;
                audio.musicSource = musicSrc;
                Debug.Log("Phase3Polish: added 9th AudioSource (dedicated music source).");
            }
            else Debug.LogError("Phase3Polish: AudioManager has " + sources.Length + " AudioSources, expected 8 before the patch — not adding a music source.");
        }
        else Debug.Log("Phase3Polish: musicSource already wired — skipping add.");
        audio.musicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/music_loop.wav");
        if (audio.musicClip == null) Debug.LogError("Phase3Polish: Assets/Audio/music_loop.wav not found — run generate_music.py first.");
        if (musicSrc != null && audio.musicGroup != null)
            musicSrc.outputAudioMixerGroup = audio.musicGroup;
        EditorUtility.SetDirty(audio);
    }

    /// <summary>Fix the magenta bursts: the Burst prefab's renderer material
    /// was null (Shader.Find failed at build time). Assign the real
    /// Burst.mat asset (URP Particles/Unlit, created here if missing).</summary>
    static void PatchBurstPrefab()
    {
        var mat = BurstMaterial();
        if (mat == null) return;
        const string path = "Assets/Prefabs/Burst.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null) { Debug.LogError("Phase3Polish: Burst.prefab not found at " + path); return; }
        var rend = contents.GetComponent<ParticleSystemRenderer>();
        if (rend == null) { Debug.LogError("Phase3Polish: no ParticleSystemRenderer on Burst prefab."); PrefabUtility.UnloadPrefabContents(contents); return; }
        if (rend.sharedMaterial == mat)
        {
            Debug.Log("Phase3Polish: Burst prefab material already set — skipping.");
            PrefabUtility.UnloadPrefabContents(contents);
            return;
        }
        rend.sharedMaterial = mat;
        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
        Debug.Log("Phase3Polish: Burst prefab material set to Burst.mat (URP Particles/Unlit).");
    }

    /// <summary>URP Particles/Unlit material for bursts, saved as an asset
    /// (Assets/Materials/Burst.mat). Loads the shader from its package path
    /// — Shader.Find is unreliable in batchmode sessions (it returned null
    /// when the prefab was first built, which made every burst magenta).</summary>
    static Material BurstMaterial()
    {
        const string path = "Assets/Materials/Burst.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null && mat.shader != null) return mat;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesUnlit.shader")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            Debug.LogError("Phase3Polish: URP Particles/Unlit shader not found — refusing to save a burst material with a null shader (that renders magenta).");
            return null;
        }
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else mat.shader = shader;
        mat.color = Color.white;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Grow the Fx pool from 6 to 8 pre-placed bursts (Phase 3):
    /// adds Burst_6/Burst_7 under FxPool and extends Fx.burstSystems.</summary>
    static void PatchFxPool()
    {
        var fx = Object.FindFirstObjectByType<Fx>();
        if (fx == null) { Debug.LogError("Phase3Polish: no Fx in the scene."); return; }
        if (fx.burstSystems != null && fx.burstSystems.Length == 8)
        {
            Debug.Log("Phase3Polish: Fx pool already has 8 bursts — skipping.");
            return;
        }
        var burstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Burst.prefab");
        if (burstPrefab == null) { Debug.LogError("Phase3Polish: Burst.prefab not found."); return; }
        if (fx.poolParent == null) { Debug.LogError("Phase3Polish: Fx.poolParent is not wired."); return; }
        var systems = new ParticleSystem[8];
        for (int i = 0; i < 6; i++) systems[i] = fx.burstSystems != null && i < fx.burstSystems.Length ? fx.burstSystems[i] : null;
        for (int i = 6; i < 8; i++)
        {
            var burstGo = (GameObject)PrefabUtility.InstantiatePrefab(burstPrefab, fx.poolParent);
            burstGo.name = "Burst_" + i;
            burstGo.SetActive(false);
            systems[i] = burstGo.GetComponent<ParticleSystem>();
        }
        fx.burstSystems = systems;
        EditorUtility.SetDirty(fx);
        Debug.Log("Phase3Polish: Fx pool grown to 8 bursts (added Burst_6, Burst_7).");
    }

    static void PatchPauseMenu()
    {
        var ui = Object.FindFirstObjectByType<UIManager>();
        if (ui == null) { Debug.LogError("Phase3Polish: no UIManager in the scene."); return; }
        if (ui.muteButton != null && ui.muteButtonText != null)
        {
            Debug.Log("Phase3Polish: mute button already wired — skipping.");
            return;
        }
        var pause = ui.pausePanel;
        if (pause == null) { Debug.LogError("Phase3Polish: UIManager.pausePanel is not wired."); return; }

        // Mirror SceneBuilder.MakeButton (ButtonDark bg, white bold label).
        var btnGo = new GameObject("MuteButton", typeof(RectTransform));
        btnGo.transform.SetParent(pause.transform, false);
        var rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -240f);
        rt.sizeDelta = new Vector2(360f, 96f);
        var img = btnGo.AddComponent<Image>();
        img.color = new Color(0.20f, 0.22f, 0.30f);
        var btn = btnGo.AddComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 0.9f);
        btn.colors = colors;
        var labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(btnGo.transform, false);
        var labelRt = labelGo.GetComponent<RectTransform>();
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = Vector2.zero;
        labelRt.offsetMax = Vector2.zero;
        var t = labelGo.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = "SOUND: ON";
        t.fontSize = 26;
        t.color = Color.white;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        ui.muteButton = btn;
        ui.muteButtonText = t;
        EditorUtility.SetDirty(ui);
        Debug.Log("Phase3Polish: MuteButton added to PausePanel and wired.");
    }

    /// <summary>1x1 white sprite (Assets/Textures/white.png) for the power
    /// bar's Filled Image — a Filled Image with no sprite renders full
    /// whatever fillAmount says (Phase 3 fix). Ensures the texture imports
    /// as a Sprite.</summary>
    static Sprite WhiteSprite()
    {
        const string path = "Assets/Textures/white.png";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) { Debug.LogError("Phase3Polish: white.png missing at " + path); return null; }
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogError("Phase3Polish: white.png did not import as a Sprite.");
        return sprite;
    }

    /// <summary>Assign the white sprite to the power bar's Filled Image so
    /// fillAmount is honoured (without it the bar always renders full).</summary>
    static void PatchPowerFillSprite()
    {
        var ui = Object.FindFirstObjectByType<UIManager>();
        if (ui == null || ui.powerFill == null) { Debug.LogError("Phase3Polish: UIManager.powerFill is not wired."); return; }
        if (ui.powerFill.sprite != null)
        {
            Debug.Log("Phase3Polish: powerFill sprite already set — skipping.");
            return;
        }
        var sprite = WhiteSprite();
        if (sprite == null) return;
        ui.powerFill.sprite = sprite;
        EditorUtility.SetDirty(ui.powerFill);
        Debug.Log("Phase3Polish: white sprite assigned to PowerFill.");
    }
}

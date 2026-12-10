using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Production polish, visual phases B (board), C (environment / lighting /
/// camera) and F (UI) — applies the changes to the LIVE Game.unity WITHOUT
/// a full SceneBuilder rebuild (a full rebuild would undo the Phase 3/4
/// live-scene fixes not mirrored in SceneBuilder, e.g. the FixPortraitAnchors
/// edge re-anchoring). SceneBuilder.cs carries the SAME changes, so a future
/// full rebuild produces the same result. Idempotent — safe to re-run.
/// What it does:
///   BoardConfig: camera (-3.6, 10.0, 0), FOV 52 (was (-3.93, 10.81, 0) /
///     FOV 50) — board fills ~75% of the height (was ~72.5%) with balanced
///     margins to the RoundPill / power bar. The far-rail width at the 0.45
///     aspect caps any further zoom (see the framing math in the plan).
///   Materials: BoardTop / FrameWood / DividerWood richer wood textures
///     (regenerated), puck top-face rim textures, brighter steel posts,
///     GroundDark lightened + tiled 8x8 so the table reads as dark wood.
///   Bands: LineRenderer width 0.07 -> 0.11, red (0.55,0.08,0.08) ->
///     (0.65,0.10,0.10) — in the ElasticBand prefab AND the live instances.
///   Camera / light: Main Camera transform + FOV from BoardConfig; light
///     warmer (1, 0.92, 0.80), intensity 1.15, shadowStrength 0.8, ambient
///     (0.45, 0.42, 0.38).
///   UI: rounded 9-sliced buttons + drop-shadow siblings everywhere;
///     menu puck motif + bottom puck row + tighter layout; pause + match-end
///     panels semi-transparent (0.55); round-end banner narrowed to 760 and
///     shifted up (y=+180) so it never covers the divider / SLING PUCK
///     plaque; "Pucks: N" labels 26 -> 30; pause button circular.
/// Run: ./run-unity.sh -batchmode -executeMethod VisualPolish.Apply -quit -logFile Logs/polish_apply.log
/// </summary>
public static class VisualPolish
{
    static readonly Color Gold = new Color(0.95f, 0.75f, 0.25f);
    static readonly Color ButtonDark = new Color(0.20f, 0.22f, 0.30f);

    public static void Apply()
    {
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) { Debug.LogError("VisualPolish: Canvas not found."); EditorApplication.Exit(1); return; }

        ApplyConfig();
        ApplyMaterials();
        ApplyBandPrefab();
        ApplyCameraAndLight();
        ApplyUI(canvas);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("VisualPolish: applied and scene saved.");
        EditorApplication.Exit(0);
    }

    // ------------------------------------------------------------------
    // Config (BoardConfig.asset — the live scene + SceneBuilder read it)
    // ------------------------------------------------------------------

    static void ApplyConfig()
    {
        var cfg = AssetDatabase.LoadAssetAtPath<SlingPuck.BoardConfig>("Assets/ScriptableObjects/BoardConfig.asset");
        if (cfg == null) { Debug.LogError("VisualPolish: BoardConfig.asset not found."); return; }
        cfg.cameraPosition = new Vector3(-3.6f, 10.0f, 0f);
        cfg.cameraLookTarget = Vector3.zero;
        cfg.cameraFieldOfView = 52f;
        EditorUtility.SetDirty(cfg);
        Debug.Log("VisualPolish: BoardConfig camera (-3.6, 10.0, 0), FOV 52.");
    }

    // ------------------------------------------------------------------
    // Materials (shared assets — editing them updates the live scene)
    // ------------------------------------------------------------------

    static void ApplyMaterials()
    {
        SetMat("Assets/Materials/BoardTop.mat", Color.white, 0.3f, 0f, "Assets/Textures/board_top.png");
        SetMat("Assets/Materials/FrameWood.mat", Color.white, 0.35f, 0f, "Assets/Textures/frame_wood.png");
        SetMat("Assets/Materials/DividerWood.mat", new Color(0.72f, 0.55f, 0.35f), 0.35f, 0f, "Assets/Textures/frame_wood.png");
        SetMat("Assets/Materials/PuckBlack.mat", Color.white, 0.3f, 0.1f, "Assets/Textures/puck_top_black.png");
        SetMat("Assets/Materials/PuckWhite.mat", Color.white, 0.3f, 0.1f, "Assets/Textures/puck_top_white.png");
        SetMat("Assets/Materials/PostMetal.mat", new Color(0.65f, 0.66f, 0.70f), 0.45f, 0.85f, null);
        var ground = SetMat("Assets/Materials/GroundDark.mat", new Color(0.30f, 0.20f, 0.12f), 0.4f, 0f, "Assets/Textures/frame_wood.png");
        if (ground != null) ground.SetTextureScale("_BaseMap", new Vector2(8f, 8f));
        Debug.Log("VisualPolish: materials retuned (wood / pucks / posts / ground).");
    }

    static Material SetMat(string matPath, Color color, float smoothness, float metallic, string texPath)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { Debug.LogError("VisualPolish: material missing at " + matPath); return null; }
        mat.color = color;
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (texPath != null)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) Debug.LogError("VisualPolish: texture missing at " + texPath);
            else mat.SetTexture("_BaseMap", tex);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------------
    // ElasticBand prefab (width + colour) + live band instances
    // ------------------------------------------------------------------

    static void ApplyBandPrefab()
    {
        const string path = "Assets/Prefabs/ElasticBand.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null) { Debug.LogError("VisualPolish: ElasticBand prefab not found."); return; }
        var line = contents.GetComponent<LineRenderer>();
        if (line != null)
        {
            line.startWidth = 0.11f;
            line.endWidth = 0.11f;
            line.startColor = new Color(0.65f, 0.10f, 0.10f);
            line.endColor = new Color(0.65f, 0.10f, 0.10f);
        }
        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
        // Live instances (they track the prefab, but set explicitly so a
        // stale override cannot survive).
        foreach (string name in new[] { "BandPlayer1", "BandPlayer2" })
        {
            var band = GameObject.Find(name);
            if (band == null) continue;
            var l = band.GetComponent<LineRenderer>();
            if (l == null) continue;
            l.startWidth = 0.11f; l.endWidth = 0.11f;
            l.startColor = new Color(0.65f, 0.10f, 0.10f);
            l.endColor = new Color(0.65f, 0.10f, 0.10f);
        }
        Debug.Log("VisualPolish: bands thickened (0.11) + brighter red.");
    }

    // ------------------------------------------------------------------
    // Camera + light (values mirror SceneBuilder.BuildScene)
    // ------------------------------------------------------------------

    static void ApplyCameraAndLight()
    {
        var cfg = AssetDatabase.LoadAssetAtPath<SlingPuck.BoardConfig>("Assets/ScriptableObjects/BoardConfig.asset");
        var cam = Camera.main;
        if (cam != null && cfg != null)
        {
            cam.transform.position = cfg.cameraPosition;
            cam.transform.rotation = Quaternion.LookRotation((cfg.cameraLookTarget - cfg.cameraPosition).normalized, Vector3.up);
            cam.fieldOfView = cfg.cameraFieldOfView;
            Debug.Log("VisualPolish: camera " + cfg.cameraPosition + ", FOV " + cfg.cameraFieldOfView + ".");
        }
        var light = Object.FindFirstObjectByType<Light>();
        if (light != null)
        {
            light.transform.rotation = Quaternion.Euler(55f, -25f, 0f);
            light.color = new Color(1f, 0.92f, 0.80f);
            light.intensity = 1.15f;
            light.shadowStrength = 0.8f;
            Debug.Log("VisualPolish: light warmer (1, 0.92, 0.80), 1.15, shadows 0.8.");
        }
        RenderSettings.ambientLight = new Color(0.45f, 0.42f, 0.38f);
    }

    // ------------------------------------------------------------------
    // UI
    // ------------------------------------------------------------------

    static void ApplyUI(GameObject canvas)
    {
        // Rounded buttons + shadows everywhere (pause button is circular).
        string[] rounded =
        {
            "VsAIButton", "TwoPlayerButton", "EasyButton", "NormalButton", "HardButton",
            "StartButton", "HowToButton", "HowToCloseButton",
            "ResumeButton", "RestartButton", "QuitButton", "MuteButton",
            "PlayAgainButton", "MenuButton",
        };
        foreach (string name in rounded)
        {
            var btn = FindChildRecursive(canvas.transform, name);
            if (btn != null) StyleButton(btn.gameObject, RoundedSprite(), Image.Type.Sliced);
            else Debug.LogWarning("VisualPolish: button not found: " + name);
        }
        var pauseBtn = FindChildRecursive(canvas.transform, "PauseButton");
        if (pauseBtn != null)
        {
            StyleButton(pauseBtn.gameObject, CircleSprite(), Image.Type.Simple);
            var rt = pauseBtn.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(88f, 88f);
            SyncShadow(pauseBtn.gameObject);
        }

        ApplyMenu(canvas);
        ApplyHud(canvas);
        ApplyPause(canvas);
        ApplyRoundEnd(canvas);
        ApplyMatchEnd(canvas);
        Debug.Log("VisualPolish: UI restyled.");
    }

    static void StyleButton(GameObject btnGo, Sprite sprite, Image.Type type)
    {
        var img = btnGo.GetComponent<Image>();
        if (img == null) { Debug.LogError("VisualPolish: " + btnGo.name + " has no Image."); return; }
        if (sprite != null) { img.sprite = sprite; img.type = type; }
        EnsureShadow(btnGo, sprite, type);
    }

    static void EnsureShadow(GameObject btnGo, Sprite sprite, Image.Type type)
    {
        var parent = btnGo.transform.parent;
        if (parent == null) return;
        var existing = parent.Find(btnGo.name + "Shadow");
        var rt = btnGo.GetComponent<RectTransform>();
        if (existing != null)
        {
            var srt = existing.GetComponent<RectTransform>();
            srt.anchorMin = rt.anchorMin; srt.anchorMax = rt.anchorMax;
            srt.anchoredPosition = rt.anchoredPosition + new Vector2(0f, -5f);
            srt.sizeDelta = rt.sizeDelta + new Vector2(10f, 10f);
            return;
        }
        var sh = new GameObject(btnGo.name + "Shadow", typeof(RectTransform));
        sh.transform.SetParent(parent, false);
        var nrt = sh.GetComponent<RectTransform>();
        nrt.anchorMin = rt.anchorMin; nrt.anchorMax = rt.anchorMax;
        nrt.anchoredPosition = rt.anchoredPosition + new Vector2(0f, -5f);
        nrt.sizeDelta = rt.sizeDelta + new Vector2(10f, 10f);
        var img = sh.AddComponent<Image>();
        img.sprite = sprite;
        img.type = type;
        img.color = new Color(0f, 0f, 0f, 0.35f);
        img.raycastTarget = false;
        sh.transform.SetSiblingIndex(btnGo.transform.GetSiblingIndex());
    }

    static void SyncShadow(GameObject btnGo)
    {
        var parent = btnGo.transform.parent;
        if (parent == null) return;
        var sh = parent.Find(btnGo.name + "Shadow");
        if (sh == null) return;
        var rt = btnGo.GetComponent<RectTransform>();
        var srt = sh.GetComponent<RectTransform>();
        srt.anchorMin = rt.anchorMin; srt.anchorMax = rt.anchorMax;
        srt.anchoredPosition = rt.anchoredPosition + new Vector2(0f, -5f);
        srt.sizeDelta = rt.sizeDelta + new Vector2(10f, 10f);
    }

    static void ApplyMenu(GameObject canvas)
    {
        var menu = FindChildRecursive(canvas.transform, "MenuPanel");
        if (menu == null) { Debug.LogError("VisualPolish: MenuPanel not found."); return; }
        // Tighter composition: motif crowns the title, content spread to
        // fill the frame, five mini pucks anchor the bottom.
        SetRect(menu, "Title", new Vector2(0f, 540f), new Vector2(980f, 100f));
        SetRect(menu, "Subtitle", new Vector2(0f, 450f), new Vector2(1000f, 40f));
        SetRect(menu, "ModeLabel", new Vector2(0f, 330f), new Vector2(300f, 32f));
        SetRect(menu, "VsAIButton", new Vector2(-215f, 240f), new Vector2(400f, 96f));
        SetRect(menu, "TwoPlayerButton", new Vector2(215f, 240f), new Vector2(400f, 96f));
        SetRect(menu, "DiffLabel", new Vector2(0f, 100f), new Vector2(400f, 32f));
        SetRect(menu, "EasyButton", new Vector2(-310f, 10f), new Vector2(280f, 88f));
        SetRect(menu, "NormalButton", new Vector2(0f, 10f), new Vector2(280f, 88f));
        SetRect(menu, "HardButton", new Vector2(310f, 10f), new Vector2(280f, 88f));
        SetRect(menu, "StartButton", new Vector2(0f, -140f), new Vector2(440f, 110f));
        SetRect(menu, "HowToButton", new Vector2(0f, -300f), new Vector2(340f, 88f));
        SetRect(menu, "BestOf", new Vector2(0f, -410f), new Vector2(980f, 30f));
        foreach (string b in new[] { "VsAIButton", "TwoPlayerButton", "EasyButton", "NormalButton", "HardButton", "StartButton", "HowToButton" })
        {
            var btn = FindChildRecursive(menu, b);
            if (btn != null) SyncShadow(btn.gameObject);
        }
        // Puck motif (two shaded discs + red band) above the title.
        EnsureImage(menu.gameObject, "MotifPuckBlack", PuckDiscSprite(true), new Vector2(-130f, 690f), new Vector2(140f, 140f));
        EnsureImage(menu.gameObject, "MotifPuckWhite", PuckDiscSprite(false), new Vector2(130f, 690f), new Vector2(140f, 140f));
        EnsureImage(menu.gameObject, "MotifBand", null, new Vector2(0f, 690f), new Vector2(130f, 12f), new Color(0.65f, 0.10f, 0.10f));
        // Bottom row of five mini pucks.
        for (int i = 0; i < 5; i++)
            EnsureImage(menu.gameObject, "PuckRow" + i, PuckDiscSprite(i % 2 == 0), new Vector2(-240f + i * 120f, -700f), new Vector2(64f, 64f));
        // How-to body text: wrap inside its 940-wide box. It used to
        // overflow both screen edges (MakeText sets horizontalOverflow to
        // Overflow and the lines are ~1170px wide at 26pt).
        var howToBody = FindChildRecursive(menu, "HowToBody");
        if (howToBody != null)
        {
            var bodyText = howToBody.GetComponent<Text>();
            if (bodyText != null) bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }

    static void ApplyHud(GameObject canvas)
    {
        var hud = FindChildRecursive(canvas.transform, "HUDPanel");
        if (hud == null) { Debug.LogError("VisualPolish: HUDPanel not found."); return; }
        // Larger "Pucks: N" labels (26 -> 30).
        foreach (string name in new[] { "P1Pucks", "P2Pucks" })
        {
            var t = FindChildRecursive(hud, name);
            if (t == null) continue;
            var text = t.GetComponent<Text>();
            if (text != null) text.fontSize = 30;
            var rt = t.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(260f, 48f);
        }
        // Rounded pills.
        foreach (string name in new[] { "RoundPill", "PowerBg" })
        {
            var p = FindChildRecursive(hud, name);
            if (p == null) continue;
            var img = p.GetComponent<Image>();
            var sprite = RoundedSprite();
            if (img != null && sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        }
    }

    static void ApplyPause(GameObject canvas)
    {
        var pause = FindChildRecursive(canvas.transform, "PausePanel");
        if (pause == null) { Debug.LogError("VisualPolish: PausePanel not found."); return; }
        var img = pause.GetComponent<Image>();
        if (img != null) img.color = new Color(0.07f, 0.08f, 0.12f, 0.55f);
        Debug.Log("VisualPolish: PausePanel alpha -> 0.55 (board shows through).");
    }

    static void ApplyRoundEnd(GameObject canvas)
    {
        var panel = FindChildRecursive(canvas.transform, "RoundEndPanel");
        if (panel == null) { Debug.LogError("VisualPolish: RoundEndPanel not found."); return; }
        // Narrower pill, shifted up so it never covers the divider or the
        // board's SLING PUCK plaque (bottom edge +80 clears both).
        var banner = FindChildRecursive(panel, "RoundEndBanner");
        if (banner != null)
        {
            var rt = banner.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(0f, 180f);
            rt.sizeDelta = new Vector2(760f, 200f);
            var img = banner.GetComponent<Image>();
            var sprite = RoundedSprite();
            if (img != null && sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        }
        SetRect(panel, "RoundEndText", new Vector2(0f, 230f), new Vector2(900f, 60f));
        SetRect(panel, "RoundEndNote", new Vector2(0f, 130f), new Vector2(400f, 34f));
        Debug.Log("VisualPolish: RoundEndBanner 760x200 at y=+180, texts at +230/+130.");
    }

    static void ApplyMatchEnd(GameObject canvas)
    {
        var panel = FindChildRecursive(canvas.transform, "MatchEndPanel");
        if (panel == null) { Debug.LogError("VisualPolish: MatchEndPanel not found."); return; }
        var img = panel.GetComponent<Image>();
        if (img != null) img.color = new Color(0.07f, 0.08f, 0.12f, 0.55f);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    static void SetRect(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var t = FindChildRecursive(parent, name);
        if (t == null) { Debug.LogWarning("VisualPolish: element not found: " + name); return; }
        var rt = t.GetComponent<RectTransform>();
        if (rt == null) return;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        EditorUtility.SetDirty(rt);
    }

    static void EnsureImage(GameObject parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color color = default)
    {
        var existing = parent.transform.Find(name);
        if (existing != null)
        {
            var rt0 = existing.GetComponent<RectTransform>();
            rt0.anchoredPosition = pos;
            rt0.sizeDelta = size;
            // Decorative background: first child, behind the texts/buttons
            // and behind the HowToPanel overlay (which must cover it).
            existing.SetSiblingIndex(0);
            return;
        }
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color == default ? Color.white : color;
        img.raycastTarget = false;
        go.transform.SetSiblingIndex(0);
    }

    static Transform FindChildRecursive(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindChildRecursive(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    static Sprite EnsureSprite(string path, int border = 0)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) { Debug.LogError("VisualPolish: sprite texture missing at " + path); return null; }
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            var wantBorder = new Vector4(border, border, border, border);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
                || (border > 0 && importer.spriteBorder != wantBorder))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                if (border > 0) importer.spriteBorder = wantBorder;
                importer.SaveAndReimport();
            }
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogError("VisualPolish: " + path + " did not import as a Sprite.");
        return sprite;
    }

    static Sprite RoundedSprite() => EnsureSprite("Assets/Textures/button_rounded.png", 26);
    static Sprite CircleSprite() => EnsureSprite("Assets/Textures/circle.png");
    static Sprite PuckDiscSprite(bool black) => EnsureSprite(black ? "Assets/Textures/puck_black.png" : "Assets/Textures/puck_white.png");
}

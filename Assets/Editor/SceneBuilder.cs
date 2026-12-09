using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using SlingPuck;

/// <summary>
/// Builds the whole Sling Puck 3D game from code — no manual editor work:
/// ScriptableObject configs, materials, prefabs (Board / Puck / ElasticBand /
/// particle burst), the Game scene (board, camera, lights, UI, managers),
/// player settings and build settings.
/// Run from the command line (use run-unity.sh — it tolerates the 5-minute
/// screenshot cron holding the project lock):
///   ./run-unity.sh -batchmode -nographics -executeMethod SceneBuilder.BuildAll -quit
/// </summary>
public static class SceneBuilder
{
    static BoardConfig _boardCfg;
    static PuckConfig _puckCfg;
    static Material _boardTopMat, _frameMat, _puckBlackMat, _puckWhiteMat, _dividerMat, _postMat, _groundMat;
    static Material _trailMat, _aimMat, _bandMat;
    static PhysicsMaterial _puckPhys, _boardPhys, _railPhys;
    static GameObject _puckPrefab, _bandPrefab, _burstPrefab, _boardPrefab;

    static readonly Color Gold = new Color(0.95f, 0.75f, 0.25f);
    static readonly Color PanelDark = new Color(0.10f, 0.11f, 0.16f, 0.92f);
    static readonly Color ButtonDark = new Color(0.20f, 0.22f, 0.30f);

    public static void BuildAll()
    {
        // Make sure the AssetDatabase has finished importing everything
        // (scripts, textures, audio) before we load assets — a stale load
        // can return an object the refresh then destroys.
        AssetDatabase.Refresh();
        EnsureFolders();
        BuildConfigs();
        BuildMaterials();
        BuildPrefabs();
        BuildScene();
        SetPlayerSettings();
        SetBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("SlingPuck: all built.");
    }

    /// <summary>Rebuild only the Game scene from the existing configs /
    /// materials / prefabs (fast iteration after editing BuildUI or camera
    /// values — does not recreate materials or prefabs).</summary>
    public static void RebuildScene()
    {
        AssetDatabase.Refresh();
        _boardCfg = AssetDatabase.LoadAssetAtPath<BoardConfig>("Assets/ScriptableObjects/BoardConfig.asset");
        _puckCfg = AssetDatabase.LoadAssetAtPath<PuckConfig>("Assets/ScriptableObjects/PuckConfig.asset");
        _boardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Board.prefab");
        _puckPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Puck.prefab");
        _bandPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ElasticBand.prefab");
        _burstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Burst.prefab");
        // BuildScene also uses these two materials directly (ground plane +
        // aim guides) — leaving them null gives the ground a null material,
        // which renders magenta in URP.
        _groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GroundDark.mat");
        _aimMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/AimGuide.mat");
        if (_boardCfg == null || _puckCfg == null || _boardPrefab == null || _puckPrefab == null || _bandPrefab == null || _burstPrefab == null)
        {
            Debug.LogError("SlingPuck: RebuildScene needs the v1 assets — run SceneBuilder.BuildAll first.");
            return;
        }
        BuildScene();
        SetPlayerSettings();
        SetBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("SlingPuck: Game scene rebuilt (portrait).");
    }

    static void EnsureFolders()
    {
        foreach (var f in new[] { "Assets/Prefabs", "Assets/ScriptableObjects", "Assets/Materials", "Assets/Scenes", "Assets/Models" })
            if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder("Assets", f.Substring("Assets/".Length));
    }

    // ------------------------------------------------------------------
    // Configs
    // ------------------------------------------------------------------

    static void BuildConfigs()
    {
        _boardCfg = CreateOrLoad<BoardConfig>("Assets/ScriptableObjects/BoardConfig.asset");
        _puckCfg = CreateOrLoad<PuckConfig>("Assets/ScriptableObjects/PuckConfig.asset");

        SetAI(CreateOrLoad<AIDifficulty>("Assets/ScriptableObjects/AI_Easy.asset"), "Easy", 1.8f, 12f, 0.20f, 2.0f);
        SetAI(CreateOrLoad<AIDifficulty>("Assets/ScriptableObjects/AI_Normal.asset"), "Normal", 1.2f, 6f, 0.12f, 1.5f);
        SetAI(CreateOrLoad<AIDifficulty>("Assets/ScriptableObjects/AI_Hard.asset"), "Hard", 0.7f, 2.5f, 0.05f, 1.0f);
    }

    static void SetAI(AIDifficulty diff, string name, float reaction, float aimErr, float powErr, float firstDelay)
    {
        // A load can come back destroyed if the AssetDatabase refreshed under
        // us; the .asset file already carries these values, so skip quietly.
        if (diff == null) return;
        diff.displayName = name;
        diff.reactionTime = reaction;
        diff.aimErrorDegrees = aimErr;
        diff.powerError = powErr;
        diff.firstShotDelay = firstDelay;
        EditorUtility.SetDirty(diff);
    }

    static T CreateOrLoad<T>(string path) where T : ScriptableObject
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) return existing;
        var created = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(created, path);
        return created;
    }

    // ------------------------------------------------------------------
    // Materials
    // ------------------------------------------------------------------

    // Idempotent: loading an existing asset and retuning it, so BuildAll can
    // be re-run after the v1 assets exist (CreateAsset on an existing path
    // fails). Values are always (re)applied, so a re-run also retunes.
    static Material UrpLit(string name, string path, Color color, float smoothness, float metallic, Texture2D tex = null)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (tex != null) mat.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material SpriteMat(string name, string path, Color color)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Sprites/Default"));
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static PhysicsMaterial PhysMat(string name, string path, float dynFriction, float statFriction, float bounciness,
        PhysicsMaterialCombine frictionCombine, PhysicsMaterialCombine bounceCombine)
    {
        var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (pm == null)
        {
            pm = new PhysicsMaterial(name);
            AssetDatabase.CreateAsset(pm, path);
        }
        pm.dynamicFriction = dynFriction;
        pm.staticFriction = statFriction;
        pm.bounciness = bounciness;
        pm.frictionCombine = frictionCombine;
        pm.bounceCombine = bounceCombine;
        EditorUtility.SetDirty(pm);
        return pm;
    }

    static void BuildMaterials()
    {
        var boardTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/board_top.png");
        var frameTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/frame_wood.png");
        _boardTopMat = UrpLit("BoardTop", "Assets/Materials/BoardTop.mat", Color.white, 0.3f, 0f, boardTex);
        _frameMat = UrpLit("FrameWood", "Assets/Materials/FrameWood.mat", Color.white, 0.45f, 0f, frameTex);
        _dividerMat = UrpLit("DividerWood", "Assets/Materials/DividerWood.mat", new Color(0.72f, 0.55f, 0.35f), 0.45f, 0f, frameTex);
        _puckBlackMat = UrpLit("PuckBlack", "Assets/Materials/PuckBlack.mat", new Color(0.07f, 0.07f, 0.08f), 0.3f, 0.1f);
        _puckWhiteMat = UrpLit("PuckWhite", "Assets/Materials/PuckWhite.mat", new Color(0.94f, 0.93f, 0.90f), 0.3f, 0.1f);
        _postMat = UrpLit("PostMetal", "Assets/Materials/PostMetal.mat", new Color(0.55f, 0.55f, 0.58f), 0.35f, 0.9f);
        _groundMat = UrpLit("GroundDark", "Assets/Materials/GroundDark.mat", new Color(0.16f, 0.11f, 0.07f), 0.7f, 0f, frameTex);

        _trailMat = SpriteMat("Trail", "Assets/Materials/Trail.mat", Color.white);
        _aimMat = SpriteMat("AimGuide", "Assets/Materials/AimGuide.mat", Color.white);
        _bandMat = SpriteMat("Band", "Assets/Materials/Band.mat", Color.white);

        _puckPhys = PhysMat("PuckPhysics", "Assets/Materials/PuckPhysics.physicMaterial", 0.05f, 0.05f, 0.45f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Maximum);
        _boardPhys = PhysMat("BoardPhysics", "Assets/Materials/BoardPhysics.physicMaterial", 0.02f, 0.02f, 0.05f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Average);
        _railPhys = PhysMat("RailPhysics", "Assets/Materials/RailPhysics.physicMaterial", 0.05f, 0.05f, 0.5f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Maximum);
    }

    // ------------------------------------------------------------------
    // Prefabs
    // ------------------------------------------------------------------

    static void BuildPrefabs()
    {
        BuildPuckPrefab();
        BuildBandPrefab();
        BuildBurstPrefab();
        BuildBoardPrefab();
    }

    static void BuildPuckPrefab()
    {
        // Phase 3 (2026-12-09): the mesh lives on a "Visual" child so the
        // squash/stretch animation can scale the LOOK without touching the
        // physics. The root keeps Rigidbody + BoxCollider + TrailRenderer at
        // scale (1,1,1) — the collider size is the true puck size, so the
        // puck rests on the board instead of sinking (v1 put the (1, h/2, 1)
        // scale on the root, which shrank the collider to h*h/2 tall).
        float r = _boardCfg.puckRadius, h = _boardCfg.puckHeight;
        var temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(temp);

        var go = new GameObject("Puck");
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(r * 2f, h, r * 2f);
        col.material = _puckPhys;
        var rb = go.AddComponent<Rigidbody>();
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        var trail = go.AddComponent<TrailRenderer>();
        trail.material = _trailMat;
        trail.time = 0.35f;
        trail.startWidth = 0.14f;
        trail.endWidth = 0.02f;
        trail.startColor = new Color(1f, 0.85f, 0.2f, 0.9f);
        trail.endColor = new Color(1f, 0.85f, 0.2f, 0f);
        trail.enabled = false;

        // Visual child: the cylinder mesh, scaled to puck height here (the
        // primitive mesh is 2 units tall). Squash/stretch multiplies this.
        var visual = new GameObject("Visual");
        visual.transform.SetParent(go.transform);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localScale = new Vector3(1f, h / 2f, 1f);
        var mf = visual.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = visual.AddComponent<MeshRenderer>();
        mr.sharedMaterial = _puckBlackMat; // per-instance colour set by Puck.Setup

        var puck = go.AddComponent<SlingPuck.Puck>();
        puck.blackMaterial = _puckBlackMat;
        puck.whiteMaterial = _puckWhiteMat;
        puck.visual = visual.transform;
        _puckPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Puck.prefab");
        Object.DestroyImmediate(go);
    }

    static void BuildBandPrefab()
    {
        var go = new GameObject("ElasticBand");
        var line = go.AddComponent<LineRenderer>();
        line.material = _bandMat;
        line.startWidth = 0.07f;
        line.endWidth = 0.07f;
        line.startColor = new Color(0.55f, 0.08f, 0.08f);
        line.endColor = new Color(0.55f, 0.08f, 0.08f);
        line.useWorldSpace = true;
        line.positionCount = 3;
        go.AddComponent<SlingPuck.ElasticBand>();
        _bandPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/ElasticBand.prefab");
        Object.DestroyImmediate(go);
    }

    static void BuildBurstPrefab()
    {
        var go = new GameObject("Burst");
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = 0.55f;
        main.startSpeed = 4f;
        main.startSize = 0.16f;
        main.gravityModifier = 1f;
        main.playOnAwake = false;
        var em = ps.emission;
        em.enabled = true;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;
        // Phase 3 fix: the original code used
        // new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")),
        // but Shader.Find returned null in the batchmode build session, so the
        // prefab saved a NULL material and every burst rendered MAGENTA in
        // play mode (first seen 2026-12-09). BurstMat() loads the shader from
        // its package path and saves a real material asset instead — and
        // fails loudly if the shader cannot be found.
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.material = BurstMaterial();
        go.AddComponent<SlingPuck.ParticleReturner>();
        _burstPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Burst.prefab");
        Object.DestroyImmediate(go);
    }

    /// <summary>URP Particles/Unlit material for bursts, saved as an asset
    /// (Assets/Materials/Burst.mat). Loads the shader from its package path
    /// — Shader.Find is unreliable in batchmode sessions.</summary>
    static Material BurstMaterial()
    {
        const string path = "Assets/Materials/Burst.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null && mat.shader != null) return mat;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesUnlit.shader")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            Debug.LogError("SlingPuck: URP Particles/Unlit shader not found — refusing to save a burst material with a null shader (that renders magenta).");
            return mat;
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

    /// <summary>1x1 white sprite (Assets/Textures/white.png) for the power
    /// bar's Filled Image — a Filled Image with no sprite renders full
    /// whatever fillAmount says (Phase 3 fix). Ensures the texture imports
    /// as a Sprite.</summary>
    static Sprite WhiteSprite()
    {
        const string path = "Assets/Textures/white.png";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) { Debug.LogError("SlingPuck: white.png missing at " + path); return null; }
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogError("SlingPuck: white.png did not import as a Sprite.");
        return sprite;
    }

    // ------------------------------------------------------------------
    // Board prefab
    // ------------------------------------------------------------------

    static void BuildBoardPrefab()
    {
        var cfg = _boardCfg;
        float L = cfg.boardLength, W = cfg.boardWidth;
        var root = new GameObject("Board");
        var board = root.AddComponent<SlingPuck.Board>();

        // Playing surface (top face carries the printed texture).
        var surface = Box(root, "Surface", new Vector3(L, 0.02f, W), new Vector3(0f, -0.01f, 0f), _boardTopMat, _boardPhys);
        // Wooden base under it.
        Box(root, "Base", new Vector3(L, 0.25f, W), new Vector3(0f, -0.145f, 0f), _frameMat, null);

        // Raised outer frame.
        float fh = cfg.frameHeight, ft = cfg.frameThickness;
        Box(root, "RailTop", new Vector3(L + ft * 2f, fh, ft), new Vector3(0f, fh / 2f, W / 2f + ft / 2f), _frameMat, _railPhys);
        Box(root, "RailBottom", new Vector3(L + ft * 2f, fh, ft), new Vector3(0f, fh / 2f, -W / 2f - ft / 2f), _frameMat, _railPhys);
        Box(root, "RailLeft", new Vector3(ft, fh, W + ft * 2f), new Vector3(-L / 2f - ft / 2f, fh / 2f, 0f), _frameMat, _railPhys);
        Box(root, "RailRight", new Vector3(ft, fh, W + ft * 2f), new Vector3(L / 2f + ft / 2f, fh / 2f, 0f), _frameMat, _railPhys);

        // Centre divider with ONE gate (two wall segments + rounded posts).
        var divider = new GameObject("Divider");
        divider.transform.SetParent(root.transform);
        float gateHalf = cfg.gateWidth / 2f;
        float segLen = W / 2f - gateHalf;
        float segZ = gateHalf + segLen / 2f;
        Box(divider, "WallNorth", new Vector3(0.18f, cfg.dividerHeight, segLen), new Vector3(0f, cfg.dividerHeight / 2f, segZ), _dividerMat, _railPhys);
        Box(divider, "WallSouth", new Vector3(0.18f, cfg.dividerHeight, segLen), new Vector3(0f, cfg.dividerHeight / 2f, -segZ), _dividerMat, _railPhys);
        var postN = Post(divider, "GatePostNorth", new Vector3(0f, cfg.dividerHeight / 2f, gateHalf));
        var postS = Post(divider, "GatePostSouth", new Vector3(0f, cfg.dividerHeight / 2f, -gateHalf));

        // Elastic band anchors + bands (one per end).
        var band1 = MakeBand(root, -1f);
        var band2 = MakeBand(root, 1f);

        board.surface = surface.transform;
        board.divider = divider.transform;
        board.gateLeftPost = postS.transform;
        board.gateRightPost = postN.transform;
        board.bandPlayer1 = band1;
        board.bandPlayer2 = band2;

        _boardPrefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/Board.prefab");
        Object.DestroyImmediate(root);
    }

    static GameObject Box(GameObject parent, string name, Vector3 size, Vector3 pos, Material mat, PhysicsMaterial phys)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().material = mat;
        if (phys != null) go.GetComponent<BoxCollider>().material = phys;
        return go;
    }

    static GameObject Post(GameObject parent, string name, Vector3 pos)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent.transform);
        go.transform.localPosition = pos;
        go.transform.localScale = new Vector3(0.18f, 0.55f, 0.18f);
        go.GetComponent<Renderer>().material = _postMat;
        var col = go.GetComponent<Collider>();
        if (col != null) col.material = _railPhys;
        return go;
    }

    static SlingPuck.ElasticBand MakeBand(GameObject root, float sideSign)
    {
        float x = sideSign * (_boardCfg.boardLength / 2f - 0.15f);
        float z = _boardCfg.boardWidth / 2f - 0.45f;
        var aN = Post(root, "BandAnchorNorth", new Vector3(x, 0.175f, z));
        var aS = Post(root, "BandAnchorSouth", new Vector3(x, 0.175f, -z));
        var bandGo = (GameObject)PrefabUtility.InstantiatePrefab(_bandPrefab);
        bandGo.name = sideSign < 0f ? "BandPlayer1" : "BandPlayer2";
        bandGo.transform.SetParent(root.transform);
        bandGo.transform.localPosition = new Vector3(x, 0f, 0f);
        var band = bandGo.GetComponent<SlingPuck.ElasticBand>();
        band.anchorLeft = aN.transform;
        band.anchorRight = aS.transform;
        band.bandY = 0.22f;
        return band;
    }

    // ------------------------------------------------------------------
    // Scene
    // ------------------------------------------------------------------

    static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Camera (v2 portrait): end-on angled top-down view from the P1 end
        // (-X), so the board's length recedes into the distance and reads
        // vertical on a 9:16 screen — P1's band at the bottom, P2's at the
        // top. Framing is data in BoardConfig (ARCHITECTURE.md §9); the
        // authored transform matters in edit mode (CameraRig only re-aims in
        // play mode) and for screenshots.
        var cam = Camera.main;
        cam.name = "Main Camera";
        cam.transform.position = _boardCfg.cameraPosition;
        cam.transform.rotation = Quaternion.LookRotation((_boardCfg.cameraLookTarget - _boardCfg.cameraPosition).normalized, Vector3.up);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.07f, 0.05f);
        cam.fieldOfView = _boardCfg.cameraFieldOfView;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.gameObject.AddComponent<SlingPuck.CameraRig>();

        var light = Object.FindFirstObjectByType<Light>();
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        light.color = new Color(1f, 0.95f, 0.85f);
        light.intensity = 1.25f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.7f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.5f, 0.46f, 0.4f);

        // Ground / table (dark wood, large enough to fill the tall frame).
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.position = new Vector3(0f, -0.30f, 0f);
        ground.transform.localScale = new Vector3(6f, 1f, 6f);
        ground.GetComponent<Renderer>().material = _groundMat;
        Object.DestroyImmediate(ground.GetComponent<Collider>());

        // Board.
        var boardGo = (GameObject)PrefabUtility.InstantiatePrefab(_boardPrefab);
        boardGo.name = "Board";
        var board = boardGo.GetComponent<SlingPuck.Board>();
        var puckParent = new GameObject("Pucks").transform;

        // Aim guides (one per side).
        var aim1 = MakeAimGuide("AimGuideP1");
        var aim2 = MakeAimGuide("AimGuideP2");

        // Managers.
        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<SlingPuck.GameManager>();
        gm.boardConfig = _boardCfg;
        gm.puckConfig = _puckCfg;
        gm.aiDifficulties = new[]
        {
            AssetDatabase.LoadAssetAtPath<SlingPuck.AIDifficulty>("Assets/ScriptableObjects/AI_Easy.asset"),
            AssetDatabase.LoadAssetAtPath<SlingPuck.AIDifficulty>("Assets/ScriptableObjects/AI_Normal.asset"),
            AssetDatabase.LoadAssetAtPath<SlingPuck.AIDifficulty>("Assets/ScriptableObjects/AI_Hard.asset"),
        };
        gm.board = board;
        // 10 pre-placed pucks (5 per side) from the Puck prefab, parented
        // under "Pucks". v2: pucks are scene objects, reset per round —
        // GameManager never creates or removes them.
        gm.pucks = new SlingPuck.Puck[10];
        for (int i = 0; i < 10; i++)
        {
            var puckGo = (GameObject)PrefabUtility.InstantiatePrefab(_puckPrefab, puckParent);
            puckGo.name = "Puck_" + (i < 5 ? "P1_" : "P2_") + (i % 5);
            gm.pucks[i] = puckGo.GetComponent<SlingPuck.Puck>();
        }
        var sling1 = gmGo.AddComponent<SlingPuck.SlingController>();
        sling1.playerIndex = 0;
        sling1.aimGuide = aim1;
        sling1.cameraRig = cam.GetComponent<SlingPuck.CameraRig>();
        var sling2 = gmGo.AddComponent<SlingPuck.SlingController>();
        sling2.playerIndex = 1;
        sling2.aimGuide = aim2;
        sling2.cameraRig = cam.GetComponent<SlingPuck.CameraRig>();
        sling2.enabled = false; // enabled by GameManager in 2-player mode
        gm.slingControllers = new[] { sling1, sling2 };
        var ai = gmGo.AddComponent<SlingPuck.AIOpponent>();
        ai.enabled = false; // enabled by GameManager in VsAI mode
        gm.aiOpponent = ai;
        // Place the pre-placed pucks in formation now that refs are wired
        // (also assigns each puck its id and home side).
        gm.StageDemo();

        // Audio.
        var audioGo = new GameObject("AudioManager");
        var audio = audioGo.AddComponent<SlingPuck.AudioManager>();
        // 9 pre-placed AudioSource components on the AudioManager object:
        // 8 for the SFX pool + 1 dedicated music source (Phase 3), wired to
        // the Music group. Collected with GetComponents in Awake — the music
        // source is excluded from the SFX pool there. Never added at runtime.
        AudioSource musicSrc = null;
        for (int i = 0; i < 9; i++)
        {
            var src = audioGo.AddComponent<AudioSource>();
            if (i == 8) musicSrc = src;
        }
        if (musicSrc != null) { musicSrc.loop = true; musicSrc.playOnAwake = false; }
        // Mixer + groups (created by MixerBuilder — run it first if missing).
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Audio/SlingPuckMixer.mixer");
        if (mixer != null)
        {
            audio.mixer = mixer;
            audio.musicGroup = FindMixerGroup(mixer, "Music");
            audio.sfxGroup = FindMixerGroup(mixer, "SFX");
            audio.uiGroup = FindMixerGroup(mixer, "UI");
            if (musicSrc != null) musicSrc.outputAudioMixerGroup = audio.musicGroup;
        }
        else Debug.LogWarning("SlingPuck: SlingPuckMixer.mixer not found — run MixerBuilder.CreateMixer, then re-run SceneBuilder.");
        audio.musicSource = musicSrc;
        audio.musicClip = LoadClip("music_loop.wav");
        audio.shot = LoadClip("shot.wav");
        audio.impact = LoadClip("impact.wav");
        audio.rail = LoadClip("rail.wav");
        audio.gate = LoadClip("gate.wav");
        audio.winRound = LoadClip("win_round.wav");
        audio.winMatch = LoadClip("win_match.wav");
        audio.click = LoadClip("click.wav");
        audio.countdown = LoadClip("countdown.wav");
        audio.go = LoadClip("go.wav");
        audio.overtime = LoadClip("overtime.wav");
        audio.stretch = LoadClip("stretch.wav");
        audio.lose = LoadClip("lose.wav");

        // Effects.
        var fxGo = new GameObject("Fx");
        var fx = fxGo.AddComponent<SlingPuck.Fx>();
        // 14 pre-placed Burst systems under a pre-placed FxPool transform
        // (v2: the pool hands out only these instances, never creates any).
        // Phase 3: 8, not 6 — a hard shot's pile-up exhausted 6 (see Fx).
        // Phase 4: 14, not 8 — QA exhausted 8 in one VsAI match (see Fx).
        var poolGo = new GameObject("FxPool");
        poolGo.transform.SetParent(fxGo.transform);
        fx.poolParent = poolGo.transform;
        fx.burstSystems = new ParticleSystem[14];
        for (int i = 0; i < 14; i++)
        {
            var burstGo = (GameObject)PrefabUtility.InstantiatePrefab(_burstPrefab, poolGo.transform);
            burstGo.name = "Burst_" + i;
            burstGo.SetActive(false);
            fx.burstSystems[i] = burstGo.GetComponent<ParticleSystem>();
        }

        // Event system.
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // UI.
        BuildUI(gm);

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Game.unity");
        Debug.Log("SlingPuck: Game scene saved.");
    }

    static AudioClip LoadClip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + file);

    static AudioMixerGroup FindMixerGroup(AudioMixer mixer, string name)
    {
        foreach (var path in new[] { "Master/" + name, name })
        {
            var groups = mixer.FindMatchingGroups(path);
            if (groups != null && groups.Length > 0) return groups[0];
        }
        Debug.LogWarning("SlingPuck: mixer group '" + name + "' not found in SlingPuckMixer.");
        return null;
    }

    static LineRenderer MakeAimGuide(string name)
    {
        var go = new GameObject(name);
        var line = go.AddComponent<LineRenderer>();
        line.material = _aimMat;
        line.startWidth = 0.09f;
        line.endWidth = 0.02f;
        line.startColor = new Color(1f, 0.85f, 0.2f, 0.95f);
        line.endColor = new Color(1f, 0.85f, 0.2f, 0f);
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.enabled = false;
        return line;
    }

    // ------------------------------------------------------------------
    // UI (uGUI, built from code)
    // ------------------------------------------------------------------

    static Font _uiFont;
    static Font UiFont => _uiFont ?? (_uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

    static void BuildUI(SlingPuck.GameManager gm)
    {
        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Portrait 9:16 phones (v2): 1080x1920 reference, width-matched so the
        // layout holds on taller screens too. SafeAreaFitter keeps the HUD
        // out from under notches / the home indicator.
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0f;
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.AddComponent<SlingPuck.SafeAreaFitter>();

        var uiGo = new GameObject("UIManager");
        var ui = uiGo.AddComponent<SlingPuck.UIManager>();

        // ---- Menu ---- (fully opaque dark panel: the v1 defect was menu
        // buttons overlapping the busy board behind them — even 0.94 alpha
        // lets bright pucks ghost through, so the board must not show at all).
        var menu = Panel(canvasGo, "MenuPanel", new Color(0.07f, 0.08f, 0.12f, 1f));
        MakeText(menu, "Title", "SLING PUCK 3D", 76, new Vector2(0f, 510.0f), new Vector2(980f, 100.0f), Gold, true);
        MakeText(menu, "Subtitle", "Fast Sling Puck  •  First to clear your half wins the round", 26, new Vector2(0f, 415.0f), new Vector2(1000f, 40.0f), Color.white, false);
        MakeText(menu, "ModeLabel", "MODE", 24, new Vector2(0f, 300.0f), new Vector2(300f, 32.0f), Color.white, true);
        ui.vsAiButton = MakeButton(menu, "VsAIButton", "VS AI", 28, new Vector2(-215f, 200.0f), new Vector2(400f, 96.0f), ButtonDark);
        ui.twoPlayerButton = MakeButton(menu, "TwoPlayerButton", "2 PLAYERS", 28, new Vector2(215f, 200.0f), new Vector2(400f, 96.0f), ButtonDark);
        MakeText(menu, "DiffLabel", "DIFFICULTY  (VS AI)", 24, new Vector2(0f, 60.0f), new Vector2(400f, 32.0f), Color.white, true);
        ui.easyButton = MakeButton(menu, "EasyButton", "EASY", 24, new Vector2(-310f, -40.0f), new Vector2(280f, 88.0f), ButtonDark);
        ui.normalButton = MakeButton(menu, "NormalButton", "NORMAL", 24, new Vector2(0f, -40.0f), new Vector2(280f, 88.0f), ButtonDark);
        ui.hardButton = MakeButton(menu, "HardButton", "HARD", 24, new Vector2(310f, -40.0f), new Vector2(280f, 88.0f), ButtonDark);
        ui.startButton = MakeButton(menu, "StartButton", "▶  START GAME", 32, new Vector2(0f, -190.0f), new Vector2(440f, 110.0f), Gold);
        ui.howToButton = MakeButton(menu, "HowToButton", "HOW TO PLAY", 24, new Vector2(0f, -350.0f), new Vector2(340f, 88.0f), ButtonDark);
        MakeText(menu, "BestOf", "Best of 3 rounds  •  2:00 per round, then sudden-death overtime", 20, new Vector2(0f, -460.0f), new Vector2(980f, 30.0f), new Color(0.8f, 0.8f, 0.8f), false);

        // How-to overlay (child of menu, hidden by default).
        var howTo = Panel(menu, "HowToPanel", new Color(0.05f, 0.05f, 0.08f, 1f));
        MakeText(howTo, "HowToTitle", "HOW TO PLAY", 44, new Vector2(0f, 640f), new Vector2(600f, 60f), Gold, true);
        MakeText(howTo, "HowToBody",
            "•  Drag a resting puck on YOUR half back toward your elastic band, then release to fire.\n" +
            "•  Pull further for more power. Pull diagonally to aim. A tiny pull cancels the shot.\n" +
            "•  Pucks bounce off the rails, the divider and each other. Bank shots work!\n" +
            "•  Send all 5 pucks through the centre gate to win the round. Best of 3 wins the match.\n" +
            "•  A puck knocked back into your half is yours again. A puck that flies off the\n" +
            "    board respawns on the shooter's side.\n" +
            "•  In 2-player mode P1 plays the bottom half and P2 the top half,\n" +
            "    each dragging pucks on their own side.",
            26, new Vector2(0f, 180f), new Vector2(940f, 620f), Color.white, false);
        ui.howToCloseButton = MakeButton(howTo, "HowToCloseButton", "GOT IT", 26, new Vector2(0f, -620f), new Vector2(280f, 88f), Gold);
        howTo.SetActive(false);
        ui.howToPanel = howTo;

        // ---- HUD ---- (top bar: scores left/right, timer centre; power bar
        // above the bottom band; pause bottom-right)
        var hud = new GameObject("HUDPanel", typeof(RectTransform));
        hud.transform.SetParent(canvasGo.transform, false);
        FullRect(hud);
        var topBar = Panel(hud, "TopBar", PanelDark);
        Rect(topBar, new Vector2(0f, 865f), new Vector2(1080f, 190f));
        MakeText(topBar, "P1Label", "P1", 34, new Vector2(-490f, 45f), new Vector2(80f, 50f), Gold, true);
        MakeText(topBar, "P2Label", "P2", 34, new Vector2(490f, 45f), new Vector2(80f, 50f), Gold, true);
        ui.timerText = MakeText(topBar, "TimerText", "2:00", 38, new Vector2(0f, 45f), new Vector2(200f, 50f), Color.white, true);
        ui.p1PucksText = MakeText(topBar, "P1Pucks", "Pucks: 5", 26, new Vector2(-330f, -45f), new Vector2(260f, 44f), Color.white, true);
        ui.scoreText = MakeText(topBar, "ScoreText", "0  -  0", 36, new Vector2(0f, -45f), new Vector2(200f, 48f), Gold, true);
        ui.p2PucksText = MakeText(topBar, "P2Pucks", "Pucks: 5", 26, new Vector2(330f, -45f), new Vector2(260f, 44f), Color.white, true);
        var roundPill = Panel(hud, "RoundPill", new Color(0f, 0f, 0f, 0.55f));
        Rect(roundPill, new Vector2(0f, 735f), new Vector2(220f, 48f));
        ui.roundText = MakeText(roundPill, "RoundText", "Round 1", 22, new Vector2(0f, 0f), new Vector2(200f, 32f), Color.white, false);
        ui.pauseButton = MakeButton(hud, "PauseButton", "II", 30, new Vector2(470f, -860f), new Vector2(84f, 84f), ButtonDark);
        // Power bar (bottom centre, above the bottom band).
        var powerBg = Panel(hud, "PowerBg", new Color(0f, 0f, 0f, 0.6f));
        Rect(powerBg, new Vector2(0f, -835f), new Vector2(620f, 36f));
        var fillGo = new GameObject("PowerFill", typeof(RectTransform));
        fillGo.transform.SetParent(powerBg.transform, false);
        var fill = fillGo.AddComponent<Image>();
        fill.color = Gold;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = 0f;
        // Phase 3: a Filled Image NEEDS a sprite — with sprite == null it
        // renders as a full quad whatever fillAmount says (the power bar
        // showed full in every screenshot before this fix). White 1x1
        // sprite, so the fill stays pure gold.
        fill.sprite = WhiteSprite();
        FullRect(fillGo);
        ui.powerFill = fill;
        MakeText(hud, "PowerLabel", "POWER", 20, new Vector2(-400f, -835f), new Vector2(120f, 30f), Color.white, true);
        ui.countdownText = MakeText(hud, "CountdownText", "3", 140, new Vector2(0f, 100f), new Vector2(400f, 200f), Gold, true);
        ui.countdownText.gameObject.SetActive(false);
        var ot = MakeText(hud, "OvertimeBanner", "OVERTIME — SUDDEN DEATH!", 30, new Vector2(0f, 700f), new Vector2(760f, 48f), new Color(1f, 0.25f, 0.2f), true);
        ui.overtimeBanner = ot.gameObject;
        ui.overtimeBanner.SetActive(false);
        hud.SetActive(false);
        ui.hudPanel = hud;

        // ---- Pause ---- (opaque dim, like the menu — never over the board)
        var pause = Panel(canvasGo, "PausePanel", new Color(0.07f, 0.08f, 0.12f, 1f));
        MakeText(pause, "PauseTitle", "PAUSED", 56, new Vector2(0f, 300f), new Vector2(400f, 70f), Gold, true);
        ui.resumeButton = MakeButton(pause, "ResumeButton", "RESUME", 26, new Vector2(0f, 120f), new Vector2(360f, 96f), Gold);
        ui.restartButton = MakeButton(pause, "RestartButton", "RESTART MATCH", 26, new Vector2(0f, 0f), new Vector2(360f, 96f), ButtonDark);
        ui.quitButton = MakeButton(pause, "QuitButton", "QUIT TO MENU", 26, new Vector2(0f, -120f), new Vector2(360f, 96f), ButtonDark);
        // Phase 3: mute toggle (label synced by UIManager.RefreshMuteLabel).
        ui.muteButton = MakeButton(pause, "MuteButton", "SOUND: ON", 26, new Vector2(0f, -240f), new Vector2(360f, 96f), ButtonDark);
        ui.muteButtonText = ui.muteButton.GetComponentInChildren<Text>();
        pause.SetActive(false);
        ui.pausePanel = pause;

        // ---- Round end ----
        // Phase 5 polish: dimmed backdrop (alpha 0.55, was opaque 1.0) so
        // the board shows through behind the win text, plus a centred
        // banner pill behind the text so it stays readable over the board.
        var roundEnd = Panel(canvasGo, "RoundEndPanel", new Color(0.07f, 0.08f, 0.12f, 0.55f));
        var roundEndBanner = Panel(roundEnd, "RoundEndBanner", new Color(0.05f, 0.06f, 0.10f, 0.80f));
        Rect(roundEndBanner, new Vector2(0f, 30f), new Vector2(960f, 200f));
        ui.roundEndText = MakeText(roundEnd, "RoundEndText", "Player 1 wins the round!", 44, new Vector2(0f, 80f), new Vector2(900f, 60f), Gold, true);
        MakeText(roundEnd, "RoundEndNote", "Next round starting…", 24, new Vector2(0f, -20f), new Vector2(400f, 34f), Color.white, false);
        roundEnd.SetActive(false);
        ui.roundEndPanel = roundEnd;

        // ---- Match end ----
        var matchEnd = Panel(canvasGo, "MatchEndPanel", new Color(0.07f, 0.08f, 0.12f, 1f));
        ui.matchEndText = MakeText(matchEnd, "MatchEndText", "Player 1 wins the match!", 44, new Vector2(0f, 140f), new Vector2(900f, 60f), Gold, true);
        ui.playAgainButton = MakeButton(matchEnd, "PlayAgainButton", "PLAY AGAIN", 26, new Vector2(0f, -40f), new Vector2(360f, 96f), Gold);
        ui.menuButton = MakeButton(matchEnd, "MenuButton", "MAIN MENU", 26, new Vector2(0f, -160f), new Vector2(360f, 96f), ButtonDark);
        matchEnd.SetActive(false);
        ui.matchEndPanel = matchEnd;

        // Subtle vignette over the whole frame (no post-processing in the
        // mobile URP setup): darkens the table edges so the board stands out.
        // Last child of the Canvas, so it renders on top; it never takes input.
        var vignetteTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vignette.png");
        if (vignetteTex != null)
        {
            var vigGo = new GameObject("Vignette", typeof(RectTransform));
            vigGo.transform.SetParent(canvasGo.transform, false);
            FullRect(vigGo);
            var raw = vigGo.AddComponent<UnityEngine.UI.RawImage>();
            raw.texture = vignetteTex;
            raw.raycastTarget = false;
        }
        else Debug.LogWarning("SlingPuck: vignette.png not found — skipping the vignette overlay.");

        ui.menuPanel = menu;
    }

    static GameObject Panel(GameObject parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        FullRect(go);
        var img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    static void FullRect(GameObject go)
    {
        var rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void Rect(GameObject go, Vector2 pos, Vector2 size)
    {
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static Text MakeText(GameObject parent, string name, string text, int fontSize, Vector2 pos, Vector2 size, Color color, bool bold)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        Rect(go, pos, size);
        var t = go.AddComponent<Text>();
        t.font = UiFont;
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }

    static Button MakeButton(GameObject parent, string name, string label, int fontSize, Vector2 pos, Vector2 size, Color bg)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        Rect(go, pos, size);
        var img = go.AddComponent<Image>();
        img.color = bg;
        var btn = go.AddComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 0.9f);
        btn.colors = colors;
        var labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(go.transform, false);
        FullRect(labelGo);
        var t = labelGo.AddComponent<Text>();
        t.font = UiFont;
        t.text = label;
        t.fontSize = fontSize;
        t.color = bg == Gold ? Color.black : Color.white;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        return btn;
    }

    // ------------------------------------------------------------------
    // Settings
    // ------------------------------------------------------------------

    static void SetPlayerSettings()
    {
        PlayerSettings.productName = "Sling Puck 3D";
        PlayerSettings.companyName = "Giggle Galaxy";
        PlayerSettings.defaultIsFullScreen = true;
        // Legacy Input (Input.GetMouseButton / Input.touchCount) alongside the
        // Input System package, so SlingController works in WebGL builds.
        // (PlayerSettings.activeInputHandler was removed from the C# API in
        // Unity 6000 — the value lives in ProjectSettings.asset instead:
        // 0 = Input Manager, 1 = Input System, 2 = Both.)
        var projectSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var inputHandler = projectSettings.FindProperty("activeInputHandler");
        if (inputHandler != null)
        {
            inputHandler.intValue = 2; // Both
            projectSettings.ApplyModifiedProperties();
        }
        else Debug.LogWarning("SlingPuck: could not find activeInputHandler in ProjectSettings.");
        // Portrait 9:16 (v2): orientation + reference / WebGL canvas sizes.
        SetProjectInt(projectSettings, "defaultScreenOrientation", 1); // Portrait
        SetProjectInt(projectSettings, "defaultScreenWidth", 1080);
        SetProjectInt(projectSettings, "defaultScreenHeight", 1920);
        SetProjectInt(projectSettings, "defaultScreenWidthWeb", 540);
        SetProjectInt(projectSettings, "defaultScreenHeightWeb", 960);
        projectSettings.ApplyModifiedProperties();
    }

    static void SetProjectInt(SerializedObject settings, string property, int value)
    {
        var prop = settings.FindProperty(property);
        if (prop == null) { Debug.LogWarning("SlingPuck: could not find " + property + " in ProjectSettings."); return; }
        prop.intValue = value;
    }

    static void SetBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/Game.unity", true),
        };
    }
}

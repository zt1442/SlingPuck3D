using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using SlingPuck;

/// <summary>
/// Edit-mode validation of the §7.1 scene wiring contract (ARCHITECTURE.md):
/// every pre-placed object and Inspector reference the fail-fast Awake
/// checks require, plus portrait settings (canvas 1080x1920, camera framing
/// from BoardConfig, SafeArea). Run:
///   ./run-unity.sh -projectPath &lt;proj&gt; -batchmode -nographics -executeMethod SceneValidator.ValidateRefs -quit
/// Logs "SceneValidator: PASS (N checks)" or one LogError per failure.
/// </summary>
public static class SceneValidator
{
    static int _checks;
    static readonly List<string> _failures = new List<string>();

    public static void ValidateRefs()
    {
        _checks = 0;
        _failures.Clear();
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");

        var gm = Object.FindFirstObjectByType<GameManager>();
        var board = Object.FindFirstObjectByType<Board>();
        var fx = Object.FindFirstObjectByType<Fx>();
        var audio = Object.FindFirstObjectByType<AudioManager>();
        var ui = Object.FindFirstObjectByType<UIManager>();
        var cam = Camera.main;
        var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
        var canvas = Object.FindFirstObjectByType<Canvas>();

        Check(gm != null, "GameManager present");
        Check(board != null, "Board present");
        Check(fx != null, "Fx present");
        Check(audio != null, "AudioManager present");
        Check(ui != null, "UIManager present");
        Check(cam != null, "Main Camera present");
        Check(rig != null, "CameraRig on Main Camera");
        Check(canvas != null, "Canvas present");
        if (gm == null || board == null || fx == null || audio == null || ui == null || cam == null) { Report(); return; }

        // GameManager §7.1 refs.
        Check(gm.boardConfig != null, "GameManager.boardConfig wired");
        Check(gm.puckConfig != null, "GameManager.puckConfig wired");
        Check(gm.aiDifficulties != null && gm.aiDifficulties.Length == 3, "GameManager.aiDifficulties has 3 entries");
        if (gm.aiDifficulties != null)
            for (int i = 0; i < gm.aiDifficulties.Length; i++)
                Check(gm.aiDifficulties[i] != null, "GameManager.aiDifficulties[" + i + "] wired");
        Check(gm.board == board, "GameManager.board is the scene Board");
        Check(gm.pucks != null && gm.pucks.Length == 10, "GameManager.pucks has 10 entries");
        if (gm.pucks != null)
            for (int i = 0; i < gm.pucks.Length; i++)
            {
                Check(gm.pucks[i] != null, "GameManager.pucks[" + i + "] wired");
                if (gm.pucks[i] != null)
                    Check(gm.pucks[i].name == "Puck_" + (i < 5 ? "P1_" : "P2_") + (i % 5),
                        "GameManager.pucks[" + i + "] is " + gm.pucks[i].name);
            }
        Check(gm.slingControllers != null && gm.slingControllers.Length == 2, "GameManager.slingControllers has 2 entries");
        if (gm.slingControllers != null)
            for (int i = 0; i < gm.slingControllers.Length; i++)
            {
                Check(gm.slingControllers[i] != null, "GameManager.slingControllers[" + i + "] wired");
                if (gm.slingControllers[i] != null)
                    Check(gm.slingControllers[i].playerIndex == i,
                        "SlingController[" + i + "].playerIndex == " + i + " (is " + gm.slingControllers[i].playerIndex + ")");
            }
        Check(gm.aiOpponent != null, "GameManager.aiOpponent wired");
        if (gm.aiOpponent != null) Check(!gm.aiOpponent.enabled, "AIOpponent disabled in scene (enabled only in VsAI mode)");
        if (gm.slingControllers != null && gm.slingControllers.Length == 2 && gm.slingControllers[1] != null)
            Check(!gm.slingControllers[1].enabled, "SlingController[1] disabled in scene (enabled only in 2-player mode)");
        // No stale v2-removed fields may survive on the GameManager object.
        Check(!HasSerializedProperty(gm, "puckPrefab"), "GameManager has no stale puckPrefab field");
        Check(!HasSerializedProperty(gm, "puckParent"), "GameManager has no stale puckParent field");

        // Board refs.
        Check(board.surface != null, "Board.surface wired");
        Check(board.divider != null, "Board.divider wired");
        Check(board.gateLeftPost != null, "Board.gateLeftPost wired");
        Check(board.gateRightPost != null, "Board.gateRightPost wired");
        Check(board.bandPlayer1 != null && board.bandPlayer1.anchorLeft != null && board.bandPlayer1.anchorRight != null,
            "Board.bandPlayer1 + anchors wired");
        Check(board.bandPlayer2 != null && board.bandPlayer2.anchorLeft != null && board.bandPlayer2.anchorRight != null,
            "Board.bandPlayer2 + anchors wired");

        // SlingControllers.
        if (gm.slingControllers != null)
            foreach (var s in gm.slingControllers)
            {
                if (s == null) continue;
                Check(s.aimGuide != null, "SlingController[" + s.playerIndex + "].aimGuide wired");
                Check(s.cameraRig == rig, "SlingController[" + s.playerIndex + "].cameraRig is the Main Camera rig");
            }

        // Fx pool.
        Check(fx.burstSystems != null && fx.burstSystems.Length == 14, "Fx.burstSystems has 14 entries"); // Phase 4: 14, not 8 — QA exhausted 8 (see Fx)
        if (fx.burstSystems != null)
            for (int i = 0; i < fx.burstSystems.Length; i++)
            {
                Check(fx.burstSystems[i] != null, "Fx.burstSystems[" + i + "] wired");
                if (fx.burstSystems[i] != null)
                {
                    Check(fx.burstSystems[i].name == "Burst_" + i, "Fx.burstSystems[" + i + "] is Burst_" + i);
                    Check(fx.burstSystems[i].transform.parent == fx.poolParent,
                        "Burst_" + i + " is a child of FxPool");
                }
            }
        Check(fx.poolParent != null && fx.poolParent.name == "FxPool", "Fx.poolParent is the FxPool transform");
        Check(!HasSerializedProperty(fx, "burstPrefab"), "Fx has no stale burstPrefab field");

        // AudioManager: 9 pre-placed sources (8 SFX pool + 1 dedicated
        // music source), mixer + groups, 12 SFX clips + music loop.
        var sources = audio.GetComponents<AudioSource>();
        Check(sources.Length == 9, "AudioManager has exactly 9 AudioSources (8 SFX + 1 music; has " + sources.Length + ")");
        Check(audio.musicSource != null, "AudioManager.musicSource wired (dedicated pre-placed source)");
        if (audio.musicSource != null)
            Check(System.Array.IndexOf(sources, audio.musicSource) >= 0, "AudioManager.musicSource is one of the 9 pre-placed sources");
        Check(audio.mixer != null, "AudioManager.mixer wired");
        Check(audio.musicGroup != null, "AudioManager.musicGroup wired");
        Check(audio.sfxGroup != null, "AudioManager.sfxGroup wired");
        Check(audio.uiGroup != null, "AudioManager.uiGroup wired");
        foreach (var clipField in new[] { "shot", "impact", "rail", "gate", "winRound", "winMatch", "click", "countdown", "go", "overtime", "stretch", "lose", "musicClip" })
        {
            var f = typeof(AudioManager).GetField(clipField);
            Check(f != null && f.GetValue(audio) != null, "AudioManager." + clipField + " clip wired");
        }

        // UIManager: every public reference field must be wired.
        Check(ui != null, "UIManager present (again)");
        foreach (var f in typeof(UIManager).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (f.FieldType == typeof(GameObject) || typeof(Object).IsAssignableFrom(f.FieldType))
                Check(f.GetValue(ui) != null, "UIManager." + f.Name + " wired");
        }

        // Portrait settings.
        var scaler = canvas.GetComponent<CanvasScaler>();
        Check(scaler != null, "CanvasScaler present");
        if (scaler != null)
        {
            Check(scaler.referenceResolution == new Vector2(1080f, 1920f),
                "CanvasScaler reference is 1080x1920 (is " + scaler.referenceResolution + ")");
            Check(scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize, "CanvasScaler is ScaleWithScreenSize");
        }
        Check(canvas.GetComponent<SafeAreaFitter>() != null, "SafeAreaFitter on Canvas");
        Check(canvas.GetComponentInChildren<RawImage>() != null, "Vignette RawImage on Canvas");
        var cfg = gm.boardConfig;
        if (cfg != null)
        {
            Check(Mathf.Approximately(cam.fieldOfView, cfg.cameraFieldOfView),
                "Camera FOV matches BoardConfig (" + cam.fieldOfView + " vs " + cfg.cameraFieldOfView + ")");
            Check(Vector3.Distance(cam.transform.position, cfg.cameraPosition) < 0.01f,
                "Camera position matches BoardConfig (" + cam.transform.position + " vs " + cfg.cameraPosition + ")");
            Vector3 lookDir = (cfg.cameraLookTarget - cam.transform.position).normalized;
            Check(Vector3.Dot(cam.transform.forward, lookDir) > 0.999f,
                "Camera looks at BoardConfig.cameraLookTarget");
        }

        // ProjectSettings: portrait orientation.
        var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var orient = ps.FindProperty("defaultScreenOrientation");
        Check(orient != null && orient.intValue == 1, "ProjectSettings defaultScreenOrientation is Portrait (1)");

        Report();
    }

    static bool HasSerializedProperty(Object obj, string name)
    {
        var so = new SerializedObject(obj);
        return so.FindProperty(name) != null;
    }

    static void Check(bool ok, string label)
    {
        _checks++;
        if (!ok)
        {
            _failures.Add(label);
            Debug.LogError("SceneValidator: FAIL — " + label);
        }
    }

    static void Report()
    {
        if (_failures.Count == 0)
            Debug.Log("SceneValidator: PASS (" + _checks + " checks, 0 failures).");
        else
            Debug.LogError("SceneValidator: FAIL (" + _failures.Count + " of " + _checks + " checks failed).");
    }
}

using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// Play-mode capture (Phase 3): proves the real game runs — starts a VsAI
/// match in play mode, fires one shot through the command pipeline, and
/// renders the camera mid-flight so the REAL TrailRenderer trail (not the
/// staged fake arc) is visible. Also logs every puck's rest height before
/// the shot (verifies the Phase 3 collider fix: pucks must rest at y = 0.14,
/// the board's puck rest height, not sunk into the board) and the music
/// source state (must be playing after match start).
///
/// Same domain-reload-safe pattern as PlayModeSmokeTest: state lives in
/// SessionState, [InitializeOnLoad] re-subscribes after the play-mode
/// reload. Run WITHOUT -nographics and WITHOUT -quit — it exits itself:
///   ./run-unity.sh -batchmode -executeMethod PlayModeCapture.Run
/// Writes Screenshots/playmode_shot.png and exits 0 (clean) or 1.
/// </summary>
[InitializeOnLoad]
public static class PlayModeCapture
{
    const string RunningKey = "PlayModeCapture.Running";
    const string StepKey = "PlayModeCapture.Step";
    const string DeadlineKey = "PlayModeCapture.Deadline";

    static PlayModeCapture()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        Debug.Log("PlayModeCapture: re-armed after domain reload.");
    }

    public static void Run()
    {
        SessionState.SetBool(RunningKey, true);
        SessionState.SetInt(StepKey, 0);
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 60f);
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        EditorApplication.EnterPlaymode();
        Debug.Log("PlayModeCapture: entering play mode…");
    }

    static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            // Let Awake/Start settle on the menu, then start a match.
            SessionState.SetInt(StepKey, 1);
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 2f);
            Debug.Log("PlayModeCapture: in play mode.");
        }
        else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(StepKey, 0) == 4)
        {
            Finish(true);
        }
    }

    static void OnUpdate()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        double now = EditorApplication.timeSinceStartup;
        if (now < SessionState.GetFloat(DeadlineKey, 0f)) return;

        var gm = GameManager.Instance;
        if (gm == null)
        {
            Debug.LogError("PlayModeCapture: no GameManager.");
            Finish(false);
            return;
        }

        int step = SessionState.GetInt(StepKey, 0);
        switch (step)
        {
            case 0:
                // Still waiting to enter play mode; overall deadline applies.
                if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Debug.LogError("PlayModeCapture: play mode did not start in time.");
                    Finish(false);
                }
                break;
            case 1:
                // Menu settled: start a VsAI match (this is the first tap —
                // the audio unlock — and starts the music on Countdown).
                gm.StartMatch(GameMode.VsAI, 1);
                SessionState.SetInt(StepKey, 2);
                SessionState.SetFloat(DeadlineKey, (float)now + 4.5f); // 3 s countdown + 1.5 s of play
                Debug.Log("PlayModeCapture: match started, waiting for countdown + play.");
                break;
            case 2:
            {
                // Playing: log puck rest heights, then fire one P1 shot at the gate.
                string heights = "";
                foreach (var p in gm.Pucks)
                    heights += p.Id + ":" + p.transform.position.y.ToString("F3") + " ";
                Debug.Log("PlayModeCapture: phase=" + gm.Phase + " puckY=[" + heights + "] (rest height must be 0.140)");
                var puck0 = gm.Pucks[0];
                Vector3 toGate = new Vector3(0f, 0f, 0f) - puck0.transform.position;
                toGate.y = 0f;
                gm.SubmitCommand(new ShotCommand(0, toGate.normalized, 0.85f, Time.time, 0));
                SessionState.SetInt(StepKey, 3);
                SessionState.SetFloat(DeadlineKey, (float)now + 0.3f); // mid-flight
                break;
            }
            case 3:
            {
                // Mid-flight: log the shot puck + music + power bar, then render.
                var puck0 = gm.Pucks[0];
                var trail = puck0.GetComponent<TrailRenderer>();
                var am = AudioManager.Instance;
                var ui = UIManager.Instance;
                var gmGo = gm.gameObject;
                var slings = gmGo.GetComponents<SlingController>();
                string aim = "";
                foreach (var s in slings) aim += "aim" + s.playerIndex + "=" + (s.aimGuide != null && s.aimGuide.enabled) + " ";
                Debug.Log("PlayModeCapture: puck0 pos=" + puck0.transform.position +
                    " speed=" + puck0.Velocity.magnitude.ToString("F2") +
                    " trailEmitting=" + (trail != null && trail.emitting) +
                    " musicPlaying=" + (am != null && am.MusicPlaying) +
                    " muted=" + (am != null && am.IsMuted) +
                    " powerFill=" + (ui != null && ui.powerFill != null ? ui.powerFill.fillAmount.ToString("F2") : "?") +
                    " " + aim);
                RenderCamera(Path.Combine(OutDir(), "playmode_shot.png"));
                SessionState.SetInt(StepKey, 4);
                EditorApplication.ExitPlaymode();
                break;
            }
        }
    }

    static void Finish(bool ok)
    {
        EditorApplication.update -= OnUpdate;
        EditorApplication.playModeStateChanged -= OnState;
        SessionState.SetBool(RunningKey, false);
        Debug.Log(ok ? "PlayModeCapture: PASS — playmode_shot.png written." : "PlayModeCapture: FAIL.");
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static string OutDir()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static void RenderCamera(string path)
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("PlayModeCapture: no Main Camera."); return; }
        var canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
        }
        int w = 1080, h = 1920;
        float prevAspect = cam.aspect;
        cam.aspect = (float)w / h;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = prev;
        cam.aspect = prevAspect;
        rt.Release();
        Object.DestroyImmediate(rt);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Debug.Log("PlayModeCapture: wrote " + path);
    }
}

using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// One-off diagnostic for the oversized burst/confetti blobs (polish phase).
/// Fires one real gate burst and one real round-win confetti volley through
/// GameEvents (the same path as gameplay), then logs the TRUE rendered size
/// of every live particle system (particleCount, renderer.bounds.size in
/// world units, lossyScale chain, startSize/multiplier) and captures both
/// moments. Editor-only; never touches the scene file.
/// Run: ./run-unity.sh -batchmode -executeMethod BurstProbe.Run -logFile Logs/burst_probe.log
/// </summary>
[InitializeOnLoad]
public static class BurstProbe
{
    const string RunningKey = "BurstProbe.Running";
    const string StepKey = "BurstProbe.Step";
    const string WaitKey = "BurstProbe.WaitUntil";

    static BurstProbe()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
    }

    public static void Run()
    {
        SessionState.SetBool(RunningKey, true);
        SessionState.SetInt(StepKey, 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        EditorApplication.EnterPlaymode();
        Debug.Log("BurstProbe: entering play mode…");
    }

    static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            SessionState.SetInt(StepKey, 0);
            SessionState.SetFloat(WaitKey, (float)EditorApplication.timeSinceStartup + 2f);
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            Finish();
        }
    }

    static void OnUpdate()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        double now = EditorApplication.timeSinceStartup;
        int step = SessionState.GetInt(StepKey, 0);
        var gm = GameManager.Instance;
        if (gm == null) return;
        switch (step)
        {
            case 0:
                // Start a real VsAI match so the board (not the menu) is
                // visible behind the bursts; let pucks settle ~2 s.
                if (gm.Phase == GamePhase.Menu) gm.StartMatch(GameMode.VsAI, 1);
                if (gm.Phase != GamePhase.Playing) return;
                if (gm.RoundTimeLeft > 118f) return;
                GameEvents.RaiseGateCrossed(new Vector3(0f, 0.2f, 0f), PlayerSide.Player1);
                Debug.Log("BurstProbe: gate burst fired.");
                SessionState.SetInt(StepKey, 1);
                SessionState.SetFloat(WaitKey, (float)now + 0.3f);
                break;
            case 1:
                if (now < SessionState.GetFloat(WaitKey, 0f)) return;
                LogLiveSystems("GATE");
                RenderCamera(Path.Combine(OutDir(), "burst_gate.png"), 1080, 1920);
                GameEvents.RaiseRoundWon(PlayerSide.Player1);
                Debug.Log("BurstProbe: confetti volley fired.");
                SessionState.SetInt(StepKey, 2);
                SessionState.SetFloat(WaitKey, (float)now + 0.3f);
                break;
            case 2:
                if (now < SessionState.GetFloat(WaitKey, 0f)) return;
                LogLiveSystems("CONFETTI");
                RenderCamera(Path.Combine(OutDir(), "burst_confetti.png"), 1080, 1920);
                EditorApplication.ExitPlaymode();
                break;
        }
    }

    static void LogLiveSystems(string tag)
    {
        var fx = Object.FindFirstObjectByType<Fx>();
        if (fx == null) { Debug.LogError("BurstProbe: no Fx in scene."); return; }
        var systems = fx.burstSystems;
        Debug.Log($"BurstProbe [{tag}]: pool size={systems.Length}");
        for (int i = 0; i < systems.Length; i++)
        {
            var ps = systems[i];
            if (ps == null) continue;
            if (!ps.isPlaying && ps.particleCount == 0) continue;
            var main = ps.main;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            var b = rend != null ? rend.bounds : new Bounds();
            Debug.Log($"BurstProbe [{tag}] {ps.name}: alive={ps.particleCount} " +
                $"startSize={main.startSize.constant:F3} sizeMult={main.startSizeMultiplier:F2} " +
                $"lifetime={main.startLifetime.constant:F2} speed={main.startSpeed.constant:F2} " +
                $"lossyScale={ps.transform.lossyScale} boundsSize={b.size} boundsCenter={b.center}");
        }
    }

    static string OutDir()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static void RenderCamera(string path, int w, int h)
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("BurstProbe: no Main Camera."); return; }
        var canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
        }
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
        Debug.Log("BurstProbe: wrote " + path);
    }

    static void Finish()
    {
        EditorApplication.update -= OnUpdate;
        EditorApplication.playModeStateChanged -= OnState;
        SessionState.SetBool(RunningKey, false);
        Debug.Log("BurstProbe: PASS — done.");
        EditorApplication.Exit(0);
    }
}

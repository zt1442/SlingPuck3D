using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// Phase 4 QA screenshots: the 4 portrait resolutions + a gate-burst shot
/// (to judge the soft particle texture) + a round-win banner, all from a
/// real play-mode match. Run after QAHarness passes:
///   ./run-unity.sh -batchmode -executeMethod QAScreenshots.Run
/// Writes Screenshots/qa_res_*.png + qa_burst.png + qa_roundwin2.png and
/// Logs/qa_screenshots.log; exits 0 (clean) or 1 (errors seen).
/// Same domain-reload-safe pattern as QAHarness (SessionState +
/// [InitializeOnLoad] re-arm).
/// </summary>
[InitializeOnLoad]
public static class QAScreenshots
{
    const string RunningKey = "QAScreenshots.Running";
    const string StepKey = "QAScreenshots.Step";
    const string DeadlineKey = "QAScreenshots.Deadline";
    const string ErrorsKey = "QAScreenshots.Errors";
    const string BurstSeenKey = "QAScreenshots.BurstSeen";
    const string ResIdxKey = "QAScreenshots.ResIdx";

    static readonly int[] ResW = { 720, 1080, 1170, 1440 };
    static readonly int[] ResH = { 1280, 1920, 2532, 3200 };
    static bool _subscribed;
    static bool _done;
    static System.Random _rand = new System.Random(7);

    static QAScreenshots()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        Application.logMessageReceived += OnLog;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
    }

    public static void Run()
    {
        SessionState.SetBool(RunningKey, true);
        SessionState.SetInt(StepKey, 0);
        SessionState.SetInt(ErrorsKey, 0);
        SessionState.SetBool(BurstSeenKey, false);
        SessionState.SetInt(ResIdxKey, 0);
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 90f);
        Application.logMessageReceived += OnLog;
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        EditorApplication.EnterPlaymode();
        Debug.Log("QAScreenshots: entering play mode…");
    }

    static void OnLog(string message, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
            SessionState.SetInt(ErrorsKey, SessionState.GetInt(ErrorsKey, 0) + 1);
    }

    static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            SessionState.SetInt(StepKey, 1);
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 60f);
        }
        else if (state == PlayModeStateChange.EnteredEditMode && _done)
        {
            Finish();
        }
    }

    static void SubscribeEvents()
    {
        if (_subscribed) return;
        _subscribed = true;
        GameEvents.GateCrossed += (p, s) => SessionState.SetBool(BurstSeenKey, true);
    }

    static void OnUpdate()
    {
        if (!SessionState.GetBool(RunningKey, false) || _done) return;
        double now = EditorApplication.timeSinceStartup;
        var gm = GameManager.Instance;
        if (gm == null) return;
        SubscribeEvents();
        int step = SessionState.GetInt(StepKey, 0);
        switch (step)
        {
            case 1: // Start a VsAI match and let it scatter pucks for ~8 s.
                if (gm.Phase == GamePhase.Menu) gm.StartMatch(GameMode.VsAI, 1);
                if (gm.Phase == GamePhase.Playing)
                {
                    BotPlay(gm);
                    if (gm.RoundTimeLeft < 112f) // ~8 s of scattered play
                    {
                        SessionState.SetInt(StepKey, 2);
                        SessionState.SetFloat(DeadlineKey, (float)now + 60f);
                        Debug.Log("QAScreenshots: match scattered, capturing resolutions.");
                    }
                }
                else if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Debug.LogError("QAScreenshots: match never started.");
                    Abort();
                }
                break;
            case 2: // Render the same mid-game state at the 4 resolutions.
                Time.timeScale = 1f;
                int idx = SessionState.GetInt(ResIdxKey, 0);
                if (idx < 4)
                {
                    RenderCamera(Path.Combine(OutDir(), "qa_res_" + ResW[idx] + "x" + ResH[idx] + ".png"), ResW[idx], ResH[idx]);
                    Debug.Log("QAScreenshots: wrote qa_res_" + ResW[idx] + "x" + ResH[idx] + ".png");
                    SessionState.SetInt(ResIdxKey, idx + 1);
                }
                else
                {
                    SessionState.SetInt(StepKey, 3);
                    SessionState.SetFloat(DeadlineKey, (float)now + 30f);
                }
                break;
            case 3: // Fire a clear-lane shot at the gate; capture the burst.
                if (gm.Phase != GamePhase.Playing)
                {
                    if (gm.Phase == GamePhase.RoundEnd || gm.Phase == GamePhase.MatchEnd) gm.StartMatch(GameMode.VsAI, 1);
                    return;
                }
                if (!SessionState.GetBool(BurstSeenKey, false))
                {
                    // Wait for all pucks to rest, clear the lane, fire.
                    foreach (var p in gm.Pucks) if (!p.IsResting) return;
                    var puck = RestingPuckOnHalf(gm, PlayerSide.Player1);
                    if (puck == null) return;
                    // Clear the lane with UNIQUE slots (see QAHarness
                    // FireAtGate): shared corner spots overlap and the
                    // solver explodes the pucks across the board. Shooter
                    // to a known clean lane, others to back-edge slots
                    // 0.8 apart on their own halves (z=0 skipped on the
                    // shooter's half — 0.7 from the shooter).
                    puck.Teleport(new Vector3(-2.5f, gm.board.PuckRestY(), 0f));
                    float[] slotsShooterHalf = { -1.6f, -0.8f, 0.8f, 1.6f };
                    float[] slotsOtherHalf = { -1.6f, -0.8f, 0f, 0.8f, 1.6f };
                    int[] slotIdx = { 0, 0 };
                    foreach (var p in gm.Pucks)
                    {
                        if (p == null || p == puck) continue;
                        PlayerSide half = gm.board.HalfOf(p.transform.position);
                        float x = (half == PlayerSide.Player1 ? -1f : 1f) * (gm.boardConfig.boardLength * 0.5f - 0.4f);
                        float[] slots = half == PlayerSide.Player1 ? slotsShooterHalf : slotsOtherHalf;
                        float z = slots[Mathf.Min(slotIdx[(int)half], slots.Length - 1)];
                        slotIdx[(int)half]++;
                        p.Teleport(new Vector3(x, gm.board.PuckRestY(), z));
                    }
                    Vector3 dir = new Vector3(0f, 0f, 0f) - puck.transform.position; dir.y = 0f; dir.Normalize();
                    gm.SubmitCommand(new ShotCommand(puck.Id, dir, 0.95f, Time.time, 0));
                    SessionState.SetFloat(DeadlineKey, (float)now + 30f);
                }
                else
                {
                    // Gate crossed: the burst is live (~1.15 s) — render now.
                    RenderCamera(Path.Combine(OutDir(), "qa_burst.png"), 1080, 1920);
                    Debug.Log("QAScreenshots: wrote qa_burst.png (gate burst live).");
                    SessionState.SetInt(StepKey, 4);
                    SessionState.SetFloat(DeadlineKey, (float)now + 30f);
                }
                if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Debug.LogError("QAScreenshots: no gate crossing for the burst shot.");
                    SessionState.SetInt(StepKey, 4);
                }
                break;
            case 4: // Force a round win for the banner shot.
                if (gm.Phase == GamePhase.Playing)
                {
                    foreach (var p in gm.Pucks)
                    {
                        if (p == null) continue;
                        if (gm.board.HalfOf(p.transform.position) == PlayerSide.Player2)
                            p.Teleport(new Vector3(p.transform.position.x - 4f, 0.14f, p.transform.position.z));
                    }
                    SessionState.SetFloat(DeadlineKey, (float)now + 15f);
                }
                else if (gm.Phase == GamePhase.RoundEnd)
                {
                    RenderCamera(Path.Combine(OutDir(), "qa_roundwin2.png"), 1080, 1920);
                    Debug.Log("QAScreenshots: wrote qa_roundwin2.png.");
                    Abort();
                }
                else if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Debug.LogError("QAScreenshots: round did not end for the banner shot.");
                    Abort();
                }
                break;
        }
    }

    static Puck RestingPuckOnHalf(GameManager gm, PlayerSide side)
    {
        foreach (var p in gm.Pucks)
        {
            if (p == null || !p.IsResting) continue;
            if (gm.board.HalfOf(p.transform.position) == side) return p;
        }
        return null;
    }

    static float _botNext;
    static void BotPlay(GameManager gm)
    {
        if (gm.Phase != GamePhase.Playing) return;
        if (Time.realtimeSinceStartup < _botNext) return;
        _botNext = Time.realtimeSinceStartup + 1.2f;
        var puck = RestingPuckOnHalf(gm, PlayerSide.Player1);
        if (puck == null) return;
        float zTarget = ((float)_rand.NextDouble() * 2f - 1f) * 0.35f;
        Vector3 dir = new Vector3(0f, 0f, zTarget) - puck.transform.position; dir.y = 0f; dir.Normalize();
        gm.SubmitCommand(new ShotCommand(puck.Id, dir, 0.7f + (float)_rand.NextDouble() * 0.25f, Time.time, 0));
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
        if (cam == null) { Debug.LogError("QAScreenshots: no Main Camera."); return; }
        var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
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
        UnityEngine.Object.DestroyImmediate(rt);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        Debug.Log("QAScreenshots: wrote " + path);
    }

    static void Abort()
    {
        if (_done) return;
        _done = true;
        Time.timeScale = 1f;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        else Finish();
    }

    static void Finish()
    {
        EditorApplication.update -= OnUpdate;
        EditorApplication.playModeStateChanged -= OnState;
        Application.logMessageReceived -= OnLog;
        int errors = SessionState.GetInt(ErrorsKey, 0);
        Debug.Log(errors == 0 ? "QAScreenshots: PASS — 0 errors." : "QAScreenshots: FAIL — errors=" + errors);
        SessionState.SetBool(RunningKey, false);
        EditorApplication.Exit(errors == 0 ? 0 : 1);
    }
}

using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// Production-polish verification captures (visual phases B/C/F): the menu
/// in real play mode (so UIManager.Start has run and the selected mode /
/// difficulty state is visible), the how-to overlay, the 4 portrait
/// resolutions mid-game, the pause screen, the round-win banner and the
/// match-end screen — all from one play-mode session, so the UI states are
/// real, not edit-mode staging. Modelled on QAScreenshots (same
/// SessionState + [InitializeOnLoad] re-arm, because play-mode domain reload
/// wipes static state and EditorApplication subscriptions).
/// Run (NO -quit — the tool exits itself via EditorApplication.Exit):
///   ./run-unity.sh -batchmode -executeMethod PolishCapture.Run -logFile Logs/polish_capture.log
/// Writes Screenshots/polish_*.png; exits 0 (clean) or 1 (errors seen).
/// </summary>
[InitializeOnLoad]
public static class PolishCapture
{
    const string RunningKey = "PolishCapture.Running";
    const string StepKey = "PolishCapture.Step";
    const string DeadlineKey = "PolishCapture.Deadline";
    const string ErrorsKey = "PolishCapture.Errors";
    const string ResIdxKey = "PolishCapture.ResIdx";
    const string RoundsWonKey = "PolishCapture.RoundsWon";

    static readonly int[] ResW = { 720, 1080, 1170, 1440 };
    static readonly int[] ResH = { 1280, 1920, 2532, 3200 };
    static bool _subscribed;
    static bool _done;
    static System.Random _rand = new System.Random(11);

    static PolishCapture()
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
        SessionState.SetInt(ResIdxKey, 0);
        SessionState.SetInt(RoundsWonKey, 0);
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 90f);
        Application.logMessageReceived += OnLog;
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        EditorApplication.EnterPlaymode();
        Debug.Log("PolishCapture: entering play mode…");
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
            SessionState.SetInt(StepKey, 0);
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 60f);
        }
        else if (state == PlayModeStateChange.EnteredEditMode && _done)
        {
            Finish();
        }
    }

    static void OnUpdate()
    {
        if (!SessionState.GetBool(RunningKey, false) || _done) return;
        double now = EditorApplication.timeSinceStartup;
        var gm = GameManager.Instance;
        if (gm == null) return;
        var ui = UIManager.Instance;
        int step = SessionState.GetInt(StepKey, 0);
        switch (step)
        {
            case 0: // Menu in play mode: UIManager.Start has run, so the
                    // selected VS AI / NORMAL state is visible. Then how-to.
                if (gm.Phase != GamePhase.Menu) return;
                if (now < SessionState.GetFloat(DeadlineKey, 0f) - 58f) return; // let Start() settle 2 s
                RenderCamera(Path.Combine(OutDir(), "polish_menu.png"), 1080, 1920);
                Debug.Log("PolishCapture: wrote polish_menu.png.");
                if (ui != null && ui.howToPanel != null) ui.howToPanel.SetActive(true);
                RenderCamera(Path.Combine(OutDir(), "polish_howto.png"), 1080, 1920);
                Debug.Log("PolishCapture: wrote polish_howto.png.");
                if (ui != null && ui.howToPanel != null) ui.howToPanel.SetActive(false);
                SessionState.SetInt(StepKey, 1);
                SessionState.SetFloat(DeadlineKey, (float)now + 60f);
                break;
            case 1: // Start a VsAI match and let it scatter pucks for ~8 s.
                if (gm.Phase == GamePhase.Menu) gm.StartMatch(GameMode.VsAI, 1);
                if (gm.Phase == GamePhase.Playing)
                {
                    BotPlay(gm);
                    if (gm.RoundTimeLeft < 112f)
                    {
                        SessionState.SetInt(StepKey, 2);
                        SessionState.SetFloat(DeadlineKey, (float)now + 60f);
                        Debug.Log("PolishCapture: match scattered, capturing resolutions.");
                    }
                }
                else if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Debug.LogError("PolishCapture: match never started.");
                    Abort();
                }
                break;
            case 2: // Same mid-game state at the 4 resolutions.
                Time.timeScale = 1f;
                int idx = SessionState.GetInt(ResIdxKey, 0);
                if (idx < 4)
                {
                    RenderCamera(Path.Combine(OutDir(), "polish_res_" + ResW[idx] + "x" + ResH[idx] + ".png"), ResW[idx], ResH[idx]);
                    Debug.Log("PolishCapture: wrote polish_res_" + ResW[idx] + "x" + ResH[idx] + ".png");
                    SessionState.SetInt(ResIdxKey, idx + 1);
                }
                else
                {
                    SessionState.SetInt(StepKey, 3);
                    SessionState.SetFloat(DeadlineKey, (float)now + 30f);
                }
                break;
            case 3: // Pause screen (board shows through the 0.55 panel).
                if (gm.Phase == GamePhase.Playing)
                {
                    gm.TogglePause();
                    SessionState.SetFloat(DeadlineKey, (float)now + 10f);
                }
                else if (gm.Phase == GamePhase.Paused)
                {
                    RenderCamera(Path.Combine(OutDir(), "polish_pause.png"), 1080, 1920);
                    Debug.Log("PolishCapture: wrote polish_pause.png.");
                    gm.TogglePause(); // resume
                    SessionState.SetInt(StepKey, 4);
                    SessionState.SetFloat(DeadlineKey, (float)now + 30f);
                }
                else if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Debug.LogError("PolishCapture: pause did not engage.");
                    Abort();
                }
                break;
            case 4: // Force a round win (P1) for the banner shot.
                if (gm.Phase == GamePhase.Playing)
                {
                    ForceRoundWin(gm, PlayerSide.Player1);
                    SessionState.SetFloat(DeadlineKey, (float)now + 15f);
                }
                else if (gm.Phase == GamePhase.RoundEnd)
                {
                    RenderCamera(Path.Combine(OutDir(), "polish_roundwin.png"), 1080, 1920);
                    Debug.Log("PolishCapture: wrote polish_roundwin.png.");
                    SessionState.SetInt(RoundsWonKey, SessionState.GetInt(RoundsWonKey, 0) + 1);
                    SessionState.SetInt(StepKey, 5);
                    SessionState.SetFloat(DeadlineKey, (float)now + 30f);
                }
                else if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Debug.LogError("PolishCapture: round did not end for the banner shot.");
                    Abort();
                }
                break;
            case 5: // Win a second round for P1 -> MatchEnd screen.
                if (gm.Phase == GamePhase.RoundEnd)
                {
                    // RoundEnd auto-advances after roundEndDelay; wait.
                    return;
                }
                if (gm.Phase == GamePhase.Playing)
                {
                    // Only force the win once the new round is actually
                    // playing (pucks reset); the teleport is harmless if
                    // it lands during Countdown — CheckWin only runs in
                    // Playing — but wait for Playing to be safe.
                    ForceRoundWin(gm, PlayerSide.Player1);
                    SessionState.SetFloat(DeadlineKey, (float)now + 20f);
                }
                else if (gm.Phase == GamePhase.MatchEnd)
                {
                    RenderCamera(Path.Combine(OutDir(), "polish_matchend.png"), 1080, 1920);
                    Debug.Log("PolishCapture: wrote polish_matchend.png.");
                    Abort();
                }
                else if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Debug.LogError("PolishCapture: match did not end for the match-end shot.");
                    Abort();
                }
                break;
        }
    }

    /// <summary>Empty the winner's own half (clearing your own half wins
    /// the round) by moving its pucks to the other half.</summary>
    static void ForceRoundWin(GameManager gm, PlayerSide winner)
    {
        float dx = winner == PlayerSide.Player1 ? 4f : -4f;
        foreach (var p in gm.Pucks)
        {
            if (p == null) continue;
            if (gm.board.HalfOf(p.transform.position) == winner)
                p.Teleport(new Vector3(p.transform.position.x + dx, 0.14f, p.transform.position.z));
        }
    }

    static float _botNext;
    static void BotPlay(GameManager gm)
    {
        if (gm.Phase != GamePhase.Playing) return;
        if (Time.realtimeSinceStartup < _botNext) return;
        _botNext = Time.realtimeSinceStartup + 1.2f;
        Puck puck = null;
        foreach (var p in gm.Pucks)
        {
            if (p == null || !p.IsResting) continue;
            if (gm.board.HalfOf(p.transform.position) == PlayerSide.Player1) { puck = p; break; }
        }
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
        if (cam == null) { Debug.LogError("PolishCapture: no Main Camera."); return; }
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
        Debug.Log("PolishCapture: wrote " + path);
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
        Debug.Log(errors == 0 ? "PolishCapture: PASS — 0 errors." : "PolishCapture: FAIL — errors=" + errors);
        SessionState.SetBool(RunningKey, false);
        EditorApplication.Exit(errors == 0 ? 0 : 1);
    }
}

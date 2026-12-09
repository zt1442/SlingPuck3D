using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// Play-mode smoke test: enters play mode in batchmode, lets Awake/Start run
/// (the fail-fast ref checks in GameManager / AudioManager / Fx log errors
/// there), captures any error, then exits play mode and quits the Editor with
/// exit code 0 (clean) or 1 (errors seen). Run WITHOUT -nographics (needs the
/// xvfb display wrapper from run-editor.sh) and WITHOUT -quit — this test
/// quits itself via EditorApplication.Exit once it has finished:
///   ./run-unity.sh -batchmode -executeMethod PlayModeSmokeTest.Run
///
/// DOMAIN RELOAD (fixed 2026-12-09, Phase 3): entering play mode reloads the
/// scripting domain, which resets ALL static state and drops every
/// EditorApplication.update / playModeStateChanged subscription registered by
/// Run(). The first version of this test therefore never saw EnteredPlayMode
/// and spun in play mode forever. State now lives in SessionState (which
/// survives the reload) and an [InitializeOnLoad] static constructor
/// re-subscribes after the reload whenever a run is in flight.
/// </summary>
[InitializeOnLoad]
public static class PlayModeSmokeTest
{
    const string RunningKey = "PlayModeSmokeTest.Running";
    const string EnteredKey = "PlayModeSmokeTest.Entered";
    const string DeadlineKey = "PlayModeSmokeTest.Deadline";
    const string ErrorCountKey = "PlayModeSmokeTest.ErrorCount";

    static readonly List<string> _errors = new List<string>();
    static bool _entered;
    static bool _done;

    static PlayModeSmokeTest()
    {
        // Runs on every domain load (editor start + play-mode reload).
        // Re-arm the test if a run was in flight when the reload happened.
        if (!SessionState.GetBool(RunningKey, false)) return;
        _entered = SessionState.GetBool(EnteredKey, false);
        Application.logMessageReceived += OnLog;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        Debug.Log("PlayModeSmokeTest: re-armed after domain reload (entered=" + _entered + ").");
    }

    public static void Run()
    {
        SessionState.SetBool(RunningKey, true);
        SessionState.SetBool(EnteredKey, false);
        SessionState.SetInt(ErrorCountKey, 0);
        // 45 s: entering play mode (domain reload + scene load) is slow on
        // this VM; EnteredPlayMode tightens the deadline to 6 s (below).
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 45f);
        Application.logMessageReceived += OnLog;
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        EditorApplication.EnterPlaymode();
        Debug.Log("PlayModeSmokeTest: entering play mode…");
    }

    static void OnLog(string message, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
        {
            _errors.Add(message);
            SessionState.SetInt(ErrorCountKey, _errors.Count);
        }
    }

    static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            _entered = true;
            SessionState.SetBool(EnteredKey, true);
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 6f);
            Debug.Log("PlayModeSmokeTest: in play mode.");
        }
        else if (state == PlayModeStateChange.EnteredEditMode && _done)
        {
            Finish();
        }
    }

    static void OnUpdate()
    {
        if (_done) return;
        if (!SessionState.GetBool(RunningKey, false)) return;
        if (EditorApplication.timeSinceStartup < SessionState.GetFloat(DeadlineKey, 0f)) return;
        _done = true;
        if (EditorApplication.isPlaying)
        {
            var gm = GameManager.Instance;
            int errors = SessionState.GetInt(ErrorCountKey, _errors.Count);
            Debug.Log("PlayModeSmokeTest: phase=" + (gm != null ? gm.Phase.ToString() : "NO GameManager") +
                " pucks=" + (gm != null ? gm.Pucks.Count.ToString() : "?") +
                " ui=" + (UIManager.Instance != null) +
                " audio=" + (AudioManager.Instance != null) +
                " errorsSoFar=" + errors);
            EditorApplication.ExitPlaymode();
        }
        else
        {
            Debug.LogError("PlayModeSmokeTest: play mode did not start within the deadline.");
            Finish();
        }
    }

    static void Finish()
    {
        EditorApplication.update -= OnUpdate;
        EditorApplication.playModeStateChanged -= OnState;
        Application.logMessageReceived -= OnLog;
        bool entered = SessionState.GetBool(EnteredKey, _entered);
        int errors = SessionState.GetInt(ErrorCountKey, _errors.Count);
        SessionState.SetBool(RunningKey, false);
        if (errors == 0 && entered)
            Debug.Log("PlayModeSmokeTest: PASS — 0 errors in play mode.");
        else
        {
            foreach (var e in _errors) Debug.LogError("PlayModeSmokeTest: error — " + e);
            Debug.LogError("PlayModeSmokeTest: FAIL — entered=" + entered + " errors=" + errors);
        }
        EditorApplication.Exit(errors == 0 && entered ? 0 : 1);
    }
}

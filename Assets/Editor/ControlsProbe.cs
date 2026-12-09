using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// Focused probe for the run-6 step-8 TargetInvocationException: replays the
/// four control checks (short-pull cancel, moving-puck reject, wrong-half
/// reject, one-puck-at-a-time) against a fresh Local2P match, logging the
/// FULL exception chain (inner exception + stack) if any reflection call
/// throws. Run: ./run-unity.sh -batchmode -executeMethod ControlsProbe.Run
/// Exits 0 when done; pass/fail is in the PROBE lines.
/// </summary>
[InitializeOnLoad]
public static class ControlsProbe
{
    const string RunningKey = "ControlsProbe.Running";
    const string StepKey = "ControlsProbe.Step";
    const string DeadlineKey = "ControlsProbe.Deadline";
    const string F1Key = "ControlsProbe.F1";

    static bool _done;
    static int _shots;

    static ControlsProbe()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
    }

    public static void Run()
    {
        SessionState.SetBool(RunningKey, true);
        SessionState.SetInt(StepKey, 0);
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 120f);
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        EditorApplication.EnterPlaymode();
        Debug.Log("PROBE: entering play mode.");
    }

    static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            SessionState.SetInt(StepKey, 1);
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 30f);
            GameEvents.ShotFired += c => _shots++;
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
        int step = SessionState.GetInt(StepKey, 0);
        try
        {
            switch (step)
            {
                case 1:
                    if (gm.Phase == GamePhase.Menu) gm.StartMatch(GameMode.Local2P, 1);
                    if (gm.Phase == GamePhase.Playing) { SessionState.SetInt(StepKey, 2); Debug.Log("PROBE: match Playing, running control checks."); }
                    else if (now > SessionState.GetFloat(DeadlineKey, 0f)) { Debug.LogError("PROBE: match never started."); Abort(); }
                    break;
                case 2: StepShortPull(gm); break;
                case 3: StepMovingPuck(gm, now); break;
                case 4: StepWrongHalfAndOnePuck(gm); break;
            }
        }
        catch (Exception e)
        {
            Debug.LogError("PROBE: exception in step " + step + ": " + FullEx(e));
            Abort();
        }
    }

    static void StepShortPull(GameManager gm)
    {
        var sc = gm.slingControllers[0];
        var cam = Camera.main;
        Debug.Log("PROBE: 8a sc=" + (sc != null) + " cam=" + (cam != null) + " phase=" + gm.Phase);
        var puck = RestingPuckOnHalf(gm, PlayerSide.Player1);
        Debug.Log("PROBE: 8a puck=" + (puck != null ? puck.Id.ToString() : "null"));
        int before = _shots;
        Vector3 rest = puck.transform.position;
        CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(rest));
        Debug.Log("PROBE: 8a after TryGrab dragging=" + GetField(sc, "_dragging") + " held=" + ((Puck)GetField(sc, "_dragged"))?.Id);
        CallMethod(sc, "DragTo", (Vector2)cam.WorldToScreenPoint(rest + new Vector3(-0.05f, 0f, 0f)));
        CallMethod(sc, "Release");
        Debug.Log("PROBE: 8a short-pull cancel: shots " + before + "->" + _shots + " (expect equal), dist back to rest=" + Vector3.Distance(puck.transform.position, rest).ToString("F3"));

        // 8b: fire a shot, then check the moving grab in step 3.
        puck = RestingPuckOnHalf(gm, PlayerSide.Player1);
        gm.SubmitCommand(new ShotCommand(puck.Id, Vector3.right, 0.9f, Time.time, 0));
        SessionState.SetFloat(F1Key, puck.Id);
        SessionState.SetInt(StepKey, 3);
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 30f);
    }

    static void StepMovingPuck(GameManager gm, double now)
    {
        var sc = gm.slingControllers[0];
        var cam = Camera.main;
        var puck = gm.Pucks[(int)SessionState.GetFloat(F1Key, 0f)];
        if (puck.Velocity.magnitude < 1f)
        {
            if (now > SessionState.GetFloat(DeadlineKey, 0f)) { Debug.LogError("PROBE: 8b shot puck never moved."); Abort(); }
            return;
        }
        CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(puck.transform.position));
        Debug.Log("PROBE: 8b moving-puck grab: puck " + puck.Id + " at " + puck.Velocity.magnitude.ToString("F1") + " u/s, dragging=" + GetField(sc, "_dragging") + " (expect False)");
        SessionState.SetInt(StepKey, 4);
    }

    static void StepWrongHalfAndOnePuck(GameManager gm)
    {
        var sc = gm.slingControllers[0];
        var cam = Camera.main;
        // 8c: wrong half.
        var puck = RestingPuckOnHalf(gm, PlayerSide.Player2);
        if (puck != null)
        {
            CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(puck.transform.position));
            Debug.Log("PROBE: 8c wrong-half grab: P1 TryGrab on P2 puck " + puck.Id + ", dragging=" + GetField(sc, "_dragging") + " (expect False)");
        }
        else Debug.Log("PROBE: 8c skipped — no resting P2 puck.");
        // 8d: one puck at a time.
        var a = RestingPuckOnHalf(gm, PlayerSide.Player1);
        Vector3 restA = a.transform.position;
        CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(restA));
        CallMethod(sc, "DragTo", (Vector2)cam.WorldToScreenPoint(restA + new Vector3(-0.5f, 0f, 0f)));
        var heldBefore = (Puck)GetField(sc, "_dragged");
        var b = RestingPuckOnHalf(gm, PlayerSide.Player1, exclude: a);
        if (b != null)
        {
            CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(b.transform.position));
            var heldAfter = (Puck)GetField(sc, "_dragged");
            Debug.Log("PROBE: 8d one-puck-at-a-time: held before=" + (heldBefore != null ? heldBefore.Id.ToString() : "null") + " held after=" + (heldAfter != null ? heldAfter.Id.ToString() : "null") + " dragging=" + GetField(sc, "_dragging") + " (expect same puck, True)");
        }
        else Debug.Log("PROBE: 8d only one P1 puck resting.");
        CallMethod(sc, "Release");
        Debug.Log("PROBE: all control checks done, no exception.");
        Abort();
    }

    static Puck RestingPuckOnHalf(GameManager gm, PlayerSide side, Puck exclude = null)
    {
        foreach (var p in gm.Pucks)
        {
            if (p == null || p == exclude || !p.IsResting) continue;
            if (gm.board.HalfOf(p.transform.position) == side) return p;
        }
        return null;
    }

    static object CallMethod(object target, string name, params object[] args)
    {
        var types = new Type[args.Length];
        for (int i = 0; i < args.Length; i++) types[i] = args[i].GetType();
        var m = target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance, null, types, null);
        if (m == null) throw new MissingMethodException(target.GetType().Name + "." + name);
        return m.Invoke(target, args);
    }

    static object GetField(object target, string name)
    {
        var f = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) throw new MissingFieldException(target.GetType().Name + "." + name);
        return f.GetValue(target);
    }

    static string FullEx(Exception e)
    {
        string s = e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace;
        if (e.InnerException != null) s += "\nINNER: " + FullEx(e.InnerException);
        return s;
    }

    static void Abort()
    {
        if (_done) return;
        _done = true;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        else Finish();
    }

    static void Finish()
    {
        EditorApplication.update -= OnUpdate;
        EditorApplication.playModeStateChanged -= OnState;
        SessionState.SetBool(RunningKey, false);
        EditorApplication.Exit(0);
    }
}

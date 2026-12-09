using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// Focused probe for the run-4 sudden-death failure: replays the exact
/// overtime scenario with heavy logging — shot puck id/position/velocity
/// every 0.25 s after firing, every GateCrossed event, phase transitions.
/// Run: ./run-unity.sh -batchmode -executeMethod SuddenDeathProbe.Run
/// Exits 0 when the probe finishes (pass/fail is in the log lines).
/// </summary>
[InitializeOnLoad]
public static class SuddenDeathProbe
{
    const string RunningKey = "SuddenDeathProbe.Running";
    const string StepKey = "SuddenDeathProbe.Step";
    const string DeadlineKey = "SuddenDeathProbe.Deadline";
    const string GatesKey = "SuddenDeathProbe.Gates";
    const string RoundsKey = "SuddenDeathProbe.Rounds";

    static bool _done;
    static float _nextLog;
    static int _shotPuck = -1;

    static SuddenDeathProbe()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
    }

    public static void Run()
    {
        SessionState.SetBool(RunningKey, true);
        SessionState.SetInt(StepKey, 0);
        SessionState.SetInt(GatesKey, 0);
        SessionState.SetInt(RoundsKey, 0);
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
            GameEvents.GateCrossed += (p, s) =>
            {
                SessionState.SetInt(GatesKey, SessionState.GetInt(GatesKey, 0) + 1);
                Debug.Log("PROBE: GateCrossed pos=" + p + " entered=" + s + " phase=" + GameManager.Instance.Phase);
            };
            GameEvents.RoundWon += w =>
            {
                SessionState.SetInt(RoundsKey, SessionState.GetInt(RoundsKey, 0) + 1);
                Debug.Log("PROBE: RoundWon winner=" + w + " phase=" + GameManager.Instance.Phase);
            };
            GameEvents.PhaseChanged += p => Debug.Log("PROBE: PhaseChanged -> " + p);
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
        if (step == 1)
        {
            gm.boardConfig.roundDuration = 6f;
            gm.boardConfig.overtimeDuration = 5f;
            gm.StartMatch(GameMode.Local2P, 1);
            SessionState.SetInt(StepKey, 2);
            SessionState.SetFloat(DeadlineKey, (float)now + 40f);
            Debug.Log("PROBE: match started (round 6 s, OT 5 s), no shots.");
        }
        else if (step == 2)
        {
            if (gm.SuddenDeath)
            {
                Debug.Log("PROBE: sudden death on. Pucks: " + PuckDump(gm));
                // Exact copy of QAHarness.FireAtGate(clearLane: true).
                var puck = RestingPuckOnHalf(gm, PlayerSide.Player1);
                if (puck == null) { Debug.LogError("PROBE: no resting P1 puck."); Abort(); return; }
                _shotPuck = puck.Id;
                // Exact copy of QAHarness.FireAtGate(clearLane: true) — shooter
                // to a clean lane, every other puck to a UNIQUE back-edge slot
                // (0.8 apart, > 0.75 puck diameter) so no two pucks share a spot.
                puck.Teleport(new Vector3(-2.5f, 0.14f, 0f));
                var slotIdx = new System.Collections.Generic.Dictionary<PlayerSide, int>
                    { { PlayerSide.Player1, 0 }, { PlayerSide.Player2, 0 } };
                foreach (var p in gm.Pucks)
                {
                    if (p == null || p == puck) continue;
                    PlayerSide half = gm.board.HalfOf(p.transform.position);
                    float[] slots = half == PlayerSide.Player1
                        ? new[] { -1.6f, -0.8f, 0.8f, 1.6f }
                        : new[] { -1.6f, -0.8f, 0f, 0.8f, 1.6f };
                    int i = slotIdx[half]; slotIdx[half]++;
                    float x = (half == PlayerSide.Player1 ? -1f : 1f) * (gm.boardConfig.boardLength * 0.5f - 0.4f);
                    p.Teleport(new Vector3(x, 0.14f, slots[i % slots.Length]));
                }
                Debug.Log("PROBE: after clear-lane teleport: " + PuckDump(gm));
                Vector3 dir = new Vector3(0f, 0f, 0f) - puck.transform.position; dir.y = 0f; dir.Normalize();
                Debug.Log("PROBE: firing puck " + puck.Id + " from " + puck.transform.position + " dir=" + dir + " power=0.95");
                gm.SubmitCommand(new ShotCommand(puck.Id, dir, 0.95f, Time.time, 0));
                _nextLog = Time.realtimeSinceStartup;
                SessionState.SetInt(StepKey, 3);
                SessionState.SetFloat(DeadlineKey, (float)now + 20f);
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Debug.LogError("PROBE: sudden death never started; phase=" + gm.Phase + " overtime=" + gm.Overtime);
                Abort();
            }
        }
        else if (step == 3)
        {
            if (Time.realtimeSinceStartup >= _nextLog)
            {
                _nextLog = Time.realtimeSinceStartup + 0.25f;
                var puck = _shotPuck >= 0 ? gm.Pucks[_shotPuck] : null;
                Debug.Log("PROBE: t=" + Time.time.ToString("F2") + " phase=" + gm.Phase +
                    " shotPuck=" + (puck != null ? puck.Id + " pos=" + puck.transform.position + " vel=" + puck.Velocity + " resting=" + puck.IsResting : "?") +
                    " gates=" + SessionState.GetInt(GatesKey, 0) + " rounds=" + SessionState.GetInt(RoundsKey, 0) +
                    " counts=" + gm.board.CountPucksOnHalf(PlayerSide.Player1) + "/" + gm.board.CountPucksOnHalf(PlayerSide.Player2));
            }
            if (SessionState.GetInt(RoundsKey, 0) > 0)
            {
                Debug.Log("PROBE: RESULT round ended after the shot — sudden-death gate win WORKS.");
                Abort();
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Debug.LogError("PROBE: RESULT no round end 20 s after the shot. Final: " + PuckDump(gm));
                Abort();
            }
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

    static string PuckDump(GameManager gm)
    {
        string s = "";
        foreach (var p in gm.Pucks) s += p.Id + ":" + p.transform.position + " ";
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

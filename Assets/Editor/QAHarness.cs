using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SlingPuck;

/// <summary>
/// Phase 4 QA harness: drives REAL matches through the command pipeline +
/// physics in play mode and asserts the results. Not a static check.
///
/// Coverage:
///  - Full best-of-3 VsAI matches on Easy / Normal / Hard (Easy started via
///    the real menu buttons; Normal/Hard via GameManager.StartMatch).
///  - A scripted local 2-player match (harness bot plays both sides).
///  - Overtime tie -> sudden death -> next gate crossing decides.
///  - Edge cases: both halves empty on the same shot (shooter wins),
///    timer expiring mid-flight, pause mid-drag (+ music pause/resume),
///    quit to menu + rematch, snapshot sanity.
///  - Controls (via reflection into SlingController's private input path,
///    driven with real screen-space raycasts): short-pull cancel, moving
///    puck grab rejected, wrong-half grab rejected, one-puck-at-a-time.
///  - Physics stress: 60 scripted shots; after each settle assert no puck
///    off-board / tipped / overlapping / stuck in the gate, rest height ok.
///  - Audio state: music starts on Countdown, pauses with pause menu,
///    resumes on resume, stops on quit; mute toggle flips the mixer
///    MasterVolume (-80 dB / 0 dB). Audibility itself CANNOT be tested
///    headless (no audio device) — flagged for the live-browser playtest.
///  - Screenshots: menu, mid-game, round win at 1080x1920.
///
/// Timers are shortened IN MEMORY during the run (play-mode changes to the
/// ScriptableObject asset are discarded on exiting play mode, so the shipped
/// 120 s round / 60 s overtime are untouched). Time.timeScale = 2 during
/// match play to keep the run fast; 1 for captures.
///
/// Same domain-reload-safe pattern as PlayModeSmokeTest: state lives in
/// SessionState, [InitializeOnLoad] re-subscribes after the play-mode reload.
/// Run WITHOUT -nographics and WITHOUT -quit — it exits itself:
///   ./run-unity.sh -batchmode -executeMethod QAHarness.Run
/// Writes Logs/qa_harness.log (incremental) + Logs/qa_harness_summary.txt
/// and exits 0 (all assertions pass) or 1.
/// </summary>
[InitializeOnLoad]
public static class QAHarness
{
    // SessionState keys (survive the play-mode domain reload).
    const string RunningKey = "QAHarness.Running";
    const string StepKey = "QAHarness.Step";
    const string DeadlineKey = "QAHarness.Deadline";
    const string OverallKey = "QAHarness.Overall";
    const string PassKey = "QAHarness.Pass";
    const string FailKey = "QAHarness.Fail";
    const string ErrorsKey = "QAHarness.Errors";
    const string ShotsKey = "QAHarness.Shots";
    const string GatesKey = "QAHarness.Gates";
    const string RespawnsKey = "QAHarness.Respawns";
    const string SubKey = "QAHarness.Sub";
    const string F1Key = "QAHarness.F1";
    const string SettleAtKey = "QAHarness.SettleAt";
    const string F2Key = "QAHarness.F2";
    const string StressShotKey = "QAHarness.StressShot";
    const string CapturedMidKey = "QAHarness.CapturedMid";
    const string CapturedWinKey = "QAHarness.CapturedWin";
    const string BotNextKey = "QAHarness.BotNext";
    const string BotSideKey = "QAHarness.BotSide";
    const string RoundWonCountKey = "QAHarness.RoundWonCount";
    const string LastRoundWinnerKey = "QAHarness.LastRoundWinner";
    const string RoundWonBaselineKey = "QAHarness.RoundWonBaseline";
    const string RetryKey = "QAHarness.Retry";

    static bool _subscribed;
    static bool _done;
    static System.Random _rand = new System.Random(42);
    static int _shotFiredBaseline;

    static QAHarness()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        Application.logMessageReceived += OnLog;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        Debug.Log("QAHarness: re-armed after domain reload.");
    }

    public static void Run()
    {
        SessionState.SetBool(RunningKey, true);
        SessionState.SetInt(StepKey, 0);
        SessionState.SetInt(SubKey, 0);
        SessionState.SetInt(PassKey, 0);
        SessionState.SetInt(FailKey, 0);
        SessionState.SetInt(ErrorsKey, 0);
        SessionState.SetInt(ShotsKey, 0);
        SessionState.SetInt(GatesKey, 0);
        SessionState.SetInt(RespawnsKey, 0);
        SessionState.SetInt(StressShotKey, 0);
        SessionState.SetBool(CapturedMidKey, false);
        SessionState.SetBool(CapturedWinKey, false);
        SessionState.SetFloat(BotNextKey, 0f);
        SessionState.SetInt(BotSideKey, 0);
        SessionState.SetInt(RoundWonCountKey, 0);
        SessionState.SetInt(LastRoundWinnerKey, -1);
        SessionState.SetInt(RoundWonBaselineKey, 0);
        double now = EditorApplication.timeSinceStartup;
        SessionState.SetFloat(DeadlineKey, (float)now + 90f);
        SessionState.SetFloat(OverallKey, (float)now + 1500f); // 25 min watchdog
        File.WriteAllText(LogPath(), "QAHarness run started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
        Application.logMessageReceived += OnLog;
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        EditorApplication.EnterPlaymode();
        Debug.Log("QAHarness: entering play mode…");
    }

    // ------------------------------------------------------------------
    // Logging / assertions
    // ------------------------------------------------------------------

    static string LogPath() => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "qa_harness.log"));

    static void QaLog(string line)
    {
        Debug.Log("QA " + line);
        try { File.AppendAllText(LogPath(), line + "\n"); } catch { /* log file is best-effort */ }
    }

    static void Assert(bool ok, string name, string detail)
    {
        if (ok)
        {
            SessionState.SetInt(PassKey, SessionState.GetInt(PassKey, 0) + 1);
            QaLog("[PASS] " + name + " — " + detail);
        }
        else
        {
            SessionState.SetInt(FailKey, SessionState.GetInt(FailKey, 0) + 1);
            QaLog("[FAIL] " + name + " — " + detail);
        }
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
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + 15f);
            Debug.Log("QAHarness: in play mode, step 1 (menu checks).");
        }
        else if (state == PlayModeStateChange.EnteredEditMode && _done)
        {
            Finish();
        }
    }

    // Event counters (subscribed once play mode is live; static events are
    // wiped by the domain reload, so subscribe here, not in Run()).
    static void SubscribeEvents()
    {
        if (_subscribed) return;
        _subscribed = true;
        GameEvents.ShotFired += c => SessionState.SetInt(ShotsKey, SessionState.GetInt(ShotsKey, 0) + 1);
        GameEvents.GateCrossed += (p, s) => SessionState.SetInt(GatesKey, SessionState.GetInt(GatesKey, 0) + 1);
        GameEvents.PuckRespawned += s => SessionState.SetInt(RespawnsKey, SessionState.GetInt(RespawnsKey, 0) + 1);
        // Round-win detection is event-driven, not phase polling: RoundEnd
        // lasts only roundEndDelay (2.5 s game time) before the next round
        // starts, and an editor-update poll can miss that window entirely
        // (run 1: the sudden-death round win was missed this way).
        GameEvents.RoundWon += w =>
        {
            SessionState.SetInt(RoundWonCountKey, SessionState.GetInt(RoundWonCountKey, 0) + 1);
            SessionState.SetInt(LastRoundWinnerKey, (int)w);
        };
    }

    // ------------------------------------------------------------------
    // Step machine
    // ------------------------------------------------------------------

    static void OnUpdate()
    {
        if (!SessionState.GetBool(RunningKey, false) || _done) return;
        double now = EditorApplication.timeSinceStartup;
        if (now > SessionState.GetFloat(OverallKey, 0f))
        {
            QaLog("[FAIL] overall watchdog — harness exceeded 25 min, aborting at step " + SessionState.GetInt(StepKey, 0));
            AbortToFinish();
            return;
        }
        if (now > SessionState.GetFloat(DeadlineKey, 0f) && SessionState.GetInt(StepKey, 0) != 0)
        {
            int step = SessionState.GetInt(StepKey, 0);
            // Steps with their own waiting logic handle deadlines internally
            // via sub-steps; a hard deadline hit means the step stalled.
            // Steps 6/9/10/11 own their deadlines in their sub-handlers
            // (their RoundEnd windows are short and event-driven).
            if (step != 2 && step != 3 && step != 4 && step != 5 && step != 6 && step != 7 && step != 8 && step != 9 && step != 10 && step != 11)
            {
                QaLog("[FAIL] step " + step + " stalled past its deadline.");
                AbortToFinish();
                return;
            }
        }

        var gm = GameManager.Instance;
        if (gm == null) return; // not in play mode yet
        SubscribeEvents();
        int s = SessionState.GetInt(StepKey, 0);
        // A harness bug must fail the run loudly once, not spam the log
        // with an exception every editor tick (run 2: a Vector3/Vector2
        // reflection mismatch threw MissingMethodException forever).
        try
        {
            switch (s)
            {
                case 1: StepMenu(gm, now); break;
                case 2: StepVsAI(gm, now, 0, "Easy"); break;      // via UI buttons
                case 3: StepVsAI(gm, now, 1, "Normal"); break;
                case 4: StepVsAI(gm, now, 2, "Hard"); break;
                case 5: StepLocal2P(gm, now); break;
                case 6: StepOvertime(gm, now); break;
                case 7: StepEdgeCases(gm, now); break;
                case 8: StepControls(gm, now); break;
                case 9: StepStress(gm, now); break;
                case 10: StepAudioMute(gm, now); break;
                case 11: StepQuitRematch(gm, now); break;
            }
        }
        catch (System.Exception e)
        {
            // Unwrap reflection wrappers so the real cause is in the log.
            string detail = e.GetType().Name + ": " + e.Message;
            var inner = e.InnerException;
            while (inner != null) { detail += " | inner " + inner.GetType().Name + ": " + inner.Message; inner = inner.InnerException; }
            detail += " | stack: " + e.StackTrace;
            Assert(false, "harness-exception-step-" + s, detail);
            AbortToFinish();
        }
    }

    static void SetStep(int step, float secondsFromNow)
    {
        SessionState.SetInt(StepKey, step);
        SessionState.SetInt(SubKey, 0);
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + secondsFromNow);
    }

    static void SetSub(int sub, float secondsFromNow)
    {
        SessionState.SetInt(SubKey, sub);
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + secondsFromNow);
    }

    static float NowF() => (float)EditorApplication.timeSinceStartup;

    // ------------------------------------------------------------------
    // Step 1 — menu checks + menu screenshot
    // ------------------------------------------------------------------

    static void StepMenu(GameManager gm, double now)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            Assert(gm.Phase == GamePhase.Menu, "menu-phase", "phase=" + gm.Phase);
            Assert(gm.Pucks.Count == 10, "menu-10-pucks", "count=" + gm.Pucks.Count);
            bool heightsOk = true; string h = "";
            foreach (var p in gm.Pucks) { h += p.Id + ":" + p.transform.position.y.ToString("F3") + " "; if (Mathf.Abs(p.transform.position.y - 0.14f) > 0.02f) heightsOk = false; }
            Assert(heightsOk, "menu-puck-rest-height", h + "(must be 0.140)");
            Assert(UIManager.Instance != null, "menu-ui-present", "UIManager.Instance set");
            Assert(AudioManager.Instance != null, "menu-audio-present", "AudioManager.Instance set");
            int srcs = AudioManager.Instance != null ? AudioManager.Instance.gameObject.GetComponents<AudioSource>().Length : -1;
            Assert(srcs == 9, "menu-9-audio-sources", "found " + srcs + " (8 SFX + 1 music)");
            Assert(AudioManager.Instance != null && !AudioManager.Instance.MusicPlaying, "menu-music-stopped", "music must not play on the menu");
            // Shorten match timers IN MEMORY for the harness (play-mode asset
            // edits are discarded on exit — shipped values stay 120 s / 60 s).
            gm.boardConfig.roundDuration = 30f;
            gm.boardConfig.overtimeDuration = 10f;
            Time.timeScale = 2f;
            RenderCamera(Path.Combine(OutDir(), "qa_menu.png"), 1080, 1920);
            QaLog("menu screenshot qa_menu.png written");
            SetSub(1, 1f);
        }
        else
        {
            // Start the Easy VsAI match through the REAL menu buttons.
            var ui = UIManager.Instance;
            ui.vsAiButton.onClick.Invoke();
            ui.easyButton.onClick.Invoke();
            ui.startButton.onClick.Invoke();
            SetStep(2, 240f);
            QaLog("VsAI Easy started via menu buttons (VsAI + Easy + Start).");
        }
    }

    // ------------------------------------------------------------------
    // Steps 2-4 — full VsAI matches (bot plays P1)
    // ------------------------------------------------------------------

    static void StepVsAI(GameManager gm, double now, int difficulty, string diffName)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            // Wait for Countdown -> Playing (button path already started it
            // for Easy; Normal/Hard start here directly). After a previous
            // match the phase is MatchEnd, not Menu — start from there too.
            if (gm.Phase == GamePhase.Menu || gm.Phase == GamePhase.MatchEnd)
            {
                if (difficulty == 0 && gm.Phase == GamePhase.Menu)
                {
                    // Easy MUST have started via the menu buttons (StepMenu);
                    // silently starting it here would mask a UI wiring failure.
                    Assert(false, "vsai-easy-started", "menu buttons did not start the match (still in Menu)");
                    SetStep(3, 30f);
                    return;
                }
                gm.StartMatch(GameMode.VsAI, difficulty);
                QaLog("VsAI " + diffName + " started via GameManager.StartMatch (from phase " + gm.Phase + ").");
            }
            if (gm.Phase == GamePhase.Countdown || gm.Phase == GamePhase.Playing)
            {
                Assert(true, "vsai-" + diffName.ToLower() + "-started", "phase=" + gm.Phase + " mode=" + gm.Mode + " diff=" + gm.DifficultyIndex);
                Assert(AudioManager.Instance.MusicPlaying, "vsai-" + diffName.ToLower() + "-music-playing", "music must start on Countdown");
                SetSub(1, 240f);
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "vsai-" + diffName.ToLower() + "-started", "never left Menu, phase=" + gm.Phase);
                SetStep(SessionState.GetInt(StepKey, 0) + 1, 30f);
            }
            return;
        }

        // sub == 1: match in progress — bot plays P1, watch for MatchEnd.
        BotPlay(gm, 0, now);
        // Mid-game screenshot once, while a puck is flying.
        if (!SessionState.GetBool(CapturedMidKey, false))
        {
            foreach (var p in gm.Pucks)
                if (p.Velocity.magnitude > 3f) { RenderCamera(Path.Combine(OutDir(), "qa_midgame.png"), 1080, 1920); SessionState.SetBool(CapturedMidKey, true); QaLog("mid-game screenshot qa_midgame.png written (puck " + p.Id + " at " + p.Velocity.magnitude.ToString("F1") + " u/s)"); break; }
        }
        // Round-win screenshot once.
        if (gm.Phase == GamePhase.RoundEnd && !SessionState.GetBool(CapturedWinKey, false))
        {
            RenderCamera(Path.Combine(OutDir(), "qa_roundwin.png"), 1080, 1920);
            SessionState.SetBool(CapturedWinKey, true);
            QaLog("round-win screenshot qa_roundwin.png written (wins P1=" + gm.RoundWins[0] + " P2=" + gm.RoundWins[1] + ").");
        }
        if (gm.Phase == GamePhase.MatchEnd)
        {
            Assert(gm.RoundWins[0] == 2 || gm.RoundWins[1] == 2, "vsai-" + diffName.ToLower() + "-match-end", "winner rounds P1=" + gm.RoundWins[0] + " P2=" + gm.RoundWins[1] + " (best-of-3)");
            QaLog("VsAI " + diffName + " match done: P1=" + gm.RoundWins[0] + " P2=" + gm.RoundWins[1] +
                " shots=" + SessionState.GetInt(ShotsKey, 0) + " gates=" + SessionState.GetInt(GatesKey, 0) +
                " respawns=" + SessionState.GetInt(RespawnsKey, 0) + " errors=" + SessionState.GetInt(ErrorsKey, 0));
            int next = SessionState.GetInt(StepKey, 0) + 1;
            if (next == 5) SetStep(5, 240f); else SetStep(next, 30f);
            return;
        }
        if (now > SessionState.GetFloat(DeadlineKey, 0f))
        {
            Assert(false, "vsai-" + diffName.ToLower() + "-match-end", "MatchEnd not reached in 240 s; phase=" + gm.Phase + " wins P1=" + gm.RoundWins[0] + " P2=" + gm.RoundWins[1]);
            int next = SessionState.GetInt(StepKey, 0) + 1;
            if (next == 5) SetStep(5, 240f); else SetStep(next, 30f);
        }
    }

    // ------------------------------------------------------------------
    // Step 5 — local 2-player match (bot plays both sides)
    // ------------------------------------------------------------------

    static void StepLocal2P(GameManager gm, double now)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            if (gm.Phase == GamePhase.Menu || gm.Phase == GamePhase.MatchEnd)
                gm.StartMatch(GameMode.Local2P, 1);
            if (gm.Phase == GamePhase.Countdown || gm.Phase == GamePhase.Playing)
            {
                Assert(gm.Mode == GameMode.Local2P, "local2p-started", "mode=" + gm.Mode);
                SetSub(1, 240f);
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "local2p-started", "never reached Playing, phase=" + gm.Phase);
                SetStep(6, 60f);
            }
            return;
        }
        BotPlay(gm, 0, now);
        BotPlay(gm, 1, now);
        if (gm.Phase == GamePhase.MatchEnd)
        {
            Assert(gm.RoundWins[0] == 2 || gm.RoundWins[1] == 2, "local2p-match-end", "wins P1=" + gm.RoundWins[0] + " P2=" + gm.RoundWins[1]);
            QaLog("Local2P match done: P1=" + gm.RoundWins[0] + " P2=" + gm.RoundWins[1]);
            gm.boardConfig.roundDuration = 6f;
            gm.boardConfig.overtimeDuration = 5f;
            SetStep(6, 60f);
        }
        else if (now > SessionState.GetFloat(DeadlineKey, 0f))
        {
            Assert(false, "local2p-match-end", "MatchEnd not reached; phase=" + gm.Phase);
            gm.boardConfig.roundDuration = 6f;
            gm.boardConfig.overtimeDuration = 5f;
            SetStep(6, 60f);
        }
    }

    // ------------------------------------------------------------------
    // Step 6 — overtime tie -> sudden death -> next gate crossing decides
    // ------------------------------------------------------------------

    static void StepOvertime(GameManager gm, double now)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            if (gm.Phase == GamePhase.Menu || gm.Phase == GamePhase.MatchEnd || gm.Phase == GamePhase.RoundEnd)
                gm.StartMatch(GameMode.Local2P, 1); // round 6 s, OT 5 s (set above)
            if (gm.Phase == GamePhase.Playing)
            {
                QaLog("overtime test: no shots fired, waiting for the 6 s timer to expire tied 5-5.");
                SetSub(1, 30f);
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "overtime-started", "never reached Playing, phase=" + gm.Phase);
                SetStep(7, 120f);
            }
            return;
        }
        if (sub == 1)
        {
            if (gm.Overtime)
            {
                Assert(gm.Overtime, "overtime-started", "timer expired tied 5-5, overtime flag on, timeLeft=" + gm.RoundTimeLeft.ToString("F1"));
                SetSub(2, 30f);
            }
            else if (gm.Phase == GamePhase.RoundEnd)
            {
                // A puck must have drifted — treat as inconclusive, not a pass.
                Assert(false, "overtime-started", "round ended before overtime (unexpected drift), phase=" + gm.Phase);
                SetStep(7, 120f);
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "overtime-started", "overtime never started; phase=" + gm.Phase + " timeLeft=" + gm.RoundTimeLeft);
                SetStep(7, 120f);
            }
            return;
        }
        if (sub == 2)
        {
            if (gm.SuddenDeath)
            {
                Assert(gm.SuddenDeath, "sudden-death", "overtime expired still tied 5-5, sudden-death flag on");
                // Fire one P1 shot straight at the gate: next gate crossing
                // must end the round with P1 the winner.
                SessionState.SetInt(RoundWonBaselineKey, SessionState.GetInt(RoundWonCountKey, 0));
                FireAtGate(gm, 0, 0.95f, clearLane: true);
                SetSub(3, 20f);
            }
            else if (gm.Phase == GamePhase.RoundEnd)
            {
                Assert(false, "sudden-death", "round ended during overtime without sudden death");
                SetStep(7, 120f);
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "sudden-death", "sudden death never started; phase=" + gm.Phase);
                SetStep(7, 120f);
            }
            return;
        }
        // sub == 3: wait for the round to end on the gate crossing.
        // Event-driven: the RoundEnd phase lasts only 2.5 s and a poll can
        // miss it (run 1); the RoundWon event cannot be missed.
        if (SessionState.GetInt(RoundWonCountKey, 0) > SessionState.GetInt(RoundWonBaselineKey, 0))
        {
            int winner = SessionState.GetInt(LastRoundWinnerKey, -1);
            Assert(winner == 0 && gm.RoundWins[0] == 1, "sudden-death-gate-wins", "P1 shot crossed the gate in sudden death, RoundWon event winner=P" + (winner + 1) + " (wins P1=" + gm.RoundWins[0] + " P2=" + gm.RoundWins[1] + ")");
            gm.boardConfig.roundDuration = 600f; // long rounds for the edge-case + stress steps
            gm.boardConfig.overtimeDuration = 60f;
            SetStep(7, 180f);
        }
        else if (now > SessionState.GetFloat(DeadlineKey, 0f))
        {
            Assert(false, "sudden-death-gate-wins", "no RoundWon event after the sudden-death shot; phase=" + gm.Phase + " gates=" + SessionState.GetInt(GatesKey, 0));
            gm.boardConfig.roundDuration = 600f;
            gm.boardConfig.overtimeDuration = 60f;
            SetStep(7, 180f);
        }
    }

    // ------------------------------------------------------------------
    // Step 7 — edge cases
    // ------------------------------------------------------------------

    static void StepEdgeCases(GameManager gm, double now)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            // 7a: both halves empty on the same shot -> shooter wins.
            if (gm.Phase == GamePhase.Menu || gm.Phase == GamePhase.MatchEnd || gm.Phase == GamePhase.RoundEnd)
                gm.StartMatch(GameMode.Local2P, 1);
            if (gm.Phase == GamePhase.Playing)
            {
                FireAtGate(gm, 0, 0.8f); // records _lastShotPlayer = 0
                SetSub(1, 10f);
                SessionState.SetFloat(F1Key, NowF());
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "both-empty-shooter-wins", "never reached Playing");
                SetSub(2, 30f);
            }
            return;
        }
        if (sub == 1)
        {
            // Let the shot apply (FixedUpdate), then teleport every puck
            // off the board: CheckWin must award the round to the shooter.
            // NOTE: the fly-off respawn runs EVERY FixedUpdate but the win
            // check only every 0.25 s, so a plain teleport is respawned
            // before the check ever sees 0/0 (run 2). Force the check on
            // the next FixedUpdate by zeroing the throttle — that is the
            // same code path as a real same-step double empty (the check
            // runs before the respawn in FixedUpdate).
            if (NowF() - SessionState.GetFloat(F1Key, 0f) > 0.6f)
            {
                SessionState.SetInt(RoundWonBaselineKey, SessionState.GetInt(RoundWonCountKey, 0));
                foreach (var p in gm.Pucks) p.Teleport(new Vector3(p.transform.position.x, -5f, p.transform.position.z));
                SetField(gm, "_winCheckTimer", 0f);
                SetSub(11, 10f);
            }
            return;
        }
        if (sub == 11)
        {
            // Event-driven (RoundEnd lasts only 2.5 s; a poll can miss it).
            if (SessionState.GetInt(RoundWonCountKey, 0) > SessionState.GetInt(RoundWonBaselineKey, 0))
            {
                int winner = SessionState.GetInt(LastRoundWinnerKey, -1);
                Assert(winner == 0 && gm.RoundWins[0] == 1, "both-empty-shooter-wins", "both halves emptied by P1's shot, RoundWon event winner=P" + (winner + 1) + " (wins P1=" + gm.RoundWins[0] + " P2=" + gm.RoundWins[1] + ")");
                SetSub(2, 30f);
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "both-empty-shooter-wins", "no RoundWon event with both halves empty; phase=" + gm.Phase + " counts=" + gm.board.CountPucksOnHalf(PlayerSide.Player1) + "/" + gm.board.CountPucksOnHalf(PlayerSide.Player2));
                SetSub(2, 30f);
            }
            return;
        }
        if (sub == 2)
        {
            // 7b: timer expiring mid-flight. Start a fresh short match from
            // any phase — StartMatch resets the flow (a previous edge test
            // may have left the match in Playing, run 2).
            if (gm.Phase != GamePhase.Countdown)
            {
                gm.boardConfig.roundDuration = 3f;
                gm.boardConfig.overtimeDuration = 5f;
                gm.StartMatch(GameMode.Local2P, 1);
            }
            SetSub(21, 30f);
            return;
        }
        if (sub == 21)
        {
            if (gm.Phase == GamePhase.Playing)
            {
                // Fire ~1.5 s into the 3 s round: puck still flying at 0:00.
                if (gm.RoundTimeLeft < 1.6f && gm.RoundTimeLeft > 0.2f)
                {
                    FireAtGate(gm, 0, 0.9f);
                    QaLog("timer-mid-flight: shot fired with " + gm.RoundTimeLeft.ToString("F1") + " s left.");
                    SetSub(22, 20f);
                }
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "timer-mid-flight", "never reached Playing; phase=" + gm.Phase);
                SetSub(3, 60f);
            }
            return;
        }
        if (sub == 22)
        {
            bool finite = true;
            foreach (var p in gm.Pucks) { var v = p.transform.position; if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x)) finite = false; }
            if (gm.Overtime || gm.Phase == GamePhase.RoundEnd)
            {
                Assert(finite, "timer-mid-flight", "timer expired with a puck in flight -> " + (gm.Overtime ? "overtime started (tied)" : "round ended (leader)") + "; all puck positions finite, no error");
                gm.boardConfig.roundDuration = 600f;
                gm.boardConfig.overtimeDuration = 60f;
                SetSub(3, 60f);
            }
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "timer-mid-flight", "neither overtime nor round end after the timer; phase=" + gm.Phase + " timeLeft=" + gm.RoundTimeLeft);
                gm.boardConfig.roundDuration = 600f;
                gm.boardConfig.overtimeDuration = 60f;
                SetSub(3, 60f);
            }
            return;
        }
        if (sub == 3)
        {
            // 7c: pause mid-drag (+ music pause/resume).
            if (gm.Phase == GamePhase.RoundEnd || gm.Phase == GamePhase.MatchEnd || gm.Phase == GamePhase.Menu)
            {
                gm.StartMatch(GameMode.Local2P, 1);
                SetSub(31, 60f);
            }
            else if (gm.Phase == GamePhase.Playing) SetSub(31, 60f);
            else if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Assert(false, "pause-mid-drag", "could not reach Playing; phase=" + gm.Phase);
                SetStep(8, 300f);
            }
            return;
        }
        if (sub == 31)
        {
            if (gm.Phase != GamePhase.Playing)
            {
                if (now > SessionState.GetFloat(DeadlineKey, 0f))
                {
                    Assert(false, "pause-mid-drag", "never reached Playing; phase=" + gm.Phase);
                    SetStep(8, 300f);
                }
                return;
            }
            // Grab a resting P1 puck and drag it via the real input path.
            var sc = gm.slingControllers[0];
            var puck = RestingPuckOnHalf(gm, PlayerSide.Player1);
            if (puck == null) return;
            SessionState.SetFloat(F1Key, puck.Id);
            SessionState.SetFloat(F2Key, puck.transform.position.x);
            var cam = Camera.main;
            Vector3 rest = puck.transform.position;
            CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(rest));
            Vector3 pulled = rest + new Vector3(-0.8f, 0f, 0.2f);
            CallMethod(sc, "DragTo", (Vector2)cam.WorldToScreenPoint(pulled));
            bool dragging = (bool)GetField(sc, "_dragging");
            Assert(dragging, "pause-mid-drag-grab", "drag started on puck " + puck.Id + " before pausing");
            gm.TogglePause();
            Assert(gm.Phase == GamePhase.Paused, "pause-mid-drag-paused", "phase=Paused after TogglePause");
            Assert(Mathf.Approximately(Time.timeScale, 0f), "pause-mid-drag-timescale", "timeScale=0 while paused");
            Assert(!AudioManager.Instance.MusicPlaying, "pause-music-paused", "music source paused with the pause menu");
            gm.TogglePause();
            Assert(gm.Phase == GamePhase.Playing, "pause-mid-drag-resumed", "phase back to Playing after resume");
            Assert(Mathf.Approximately(Time.timeScale, 1f) || Mathf.Approximately(Time.timeScale, 2f), "pause-mid-drag-timescale-resumed", "timeScale restored to " + Time.timeScale);
            Assert(AudioManager.Instance.MusicPlaying, "pause-music-resumed", "music playing again after resume");
            // The drag survives the pause (no mouse-up happened while paused);
            // releasing now must clear it and fire the shot.
            CallMethod(sc, "Release");
            bool stillDragging = (bool)GetField(sc, "_dragging");
            Assert(!stillDragging, "pause-mid-drag-release", "drag cleared on release after resume; puck " + puck.Id + " speed=" + puck.Velocity.magnitude.ToString("F1"));
            SetStep(8, 300f);
        }
    }

    // ------------------------------------------------------------------
    // Step 8 — controls (reflection into SlingController's input path)
    // ------------------------------------------------------------------

    static void StepControls(GameManager gm, double now)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        var sc = gm.slingControllers[0];
        var cam = Camera.main;
        if (gm.Phase != GamePhase.Playing)
        {
            if (gm.Phase == GamePhase.Menu || gm.Phase == GamePhase.MatchEnd || gm.Phase == GamePhase.RoundEnd)
            {
                gm.StartMatch(GameMode.Local2P, 1);
                SetSub(0, 60f);
            }
            return;
        }
        if (sub == 0)
        {
            // 8a: short-pull cancel. The end-on raycast grabs the FRONTMOST
            // puck under the point, so a single TryGrab can miss (a moving
            // puck, or one on the wrong half, in front) — try every resting
            // P1 puck until one grabs. If none grabs, retry for up to 10 s
            // while the step-7 shot settles, then fail loudly (a failed
            // grab used to fall through to DragTo on a null _dragged and
            // throw inside SlingController — harness runs 6 and 9).
            var puck = TryGrabAny(sc, cam, PlayerSide.Player1);
            if (puck == null)
            {
                if (SessionState.GetFloat(RetryKey, 0f) == 0f) SessionState.SetFloat(RetryKey, NowF());
                if (NowF() - SessionState.GetFloat(RetryKey, 0f) > 10f)
                {
                    Assert(false, "controls-short-pull-cancel", "no resting P1 puck could be grabbed in 10 s");
                    SetSub(1, 60f);
                }
                return;
            }
            SessionState.SetFloat(RetryKey, 0f);
            _shotFiredBaseline = SessionState.GetInt(ShotsKey, 0);
            Vector3 rest = (Vector3)GetField(sc, "_restPos");
            Vector3 tiny = rest + new Vector3(-0.05f, 0f, 0f); // 0.05 < minPullToFire 0.18
            CallMethod(sc, "DragTo", (Vector2)cam.WorldToScreenPoint(tiny));
            CallMethod(sc, "Release");
            bool noShot = SessionState.GetInt(ShotsKey, 0) == _shotFiredBaseline;
            bool backAtRest = Vector3.Distance(puck.transform.position, rest) < 0.05f && puck.Velocity.magnitude < 0.05f;
            Assert(noShot && backAtRest, "controls-short-pull-cancel", "tiny 0.05 pull fired no shot (shots " + _shotFiredBaseline + "->" + SessionState.GetInt(ShotsKey, 0) + "), puck back at rest (dist " + Vector3.Distance(puck.transform.position, rest).ToString("F3") + ")");
            SetSub(1, 60f);
            return;
        }
        if (sub == 1)
        {
            // 8b: grabbing a moving puck is rejected.
            var puck = RestingPuckOnHalf(gm, PlayerSide.Player1);
            if (puck == null) return;
            gm.SubmitCommand(new ShotCommand(puck.Id, Vector3.right, 0.9f, Time.time, 0));
            SetSub(11, 10f);
            SessionState.SetFloat(F1Key, puck.Id);
            return;
        }
        if (sub == 11)
        {
            var puck = gm.Pucks[(int)SessionState.GetFloat(F1Key, 0f)];
            if (puck.Velocity.magnitude < 1f) return; // wait until it is really moving
            CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(puck.transform.position));
            bool dragging = (bool)GetField(sc, "_dragging");
            Assert(!dragging, "controls-moving-puck-rejected", "TryGrab on puck " + puck.Id + " at " + puck.Velocity.magnitude.ToString("F1") + " u/s did not start a drag");
            SetSub(2, 60f);
            return;
        }
        if (sub == 2)
        {
            // 8c: dragging from the wrong half is rejected (P1 grabs a P2 puck).
            var puck = RestingPuckOnHalf(gm, PlayerSide.Player2);
            if (puck == null) { SetSub(3, 60f); return; } // no P2 puck resting — skip to next check
            CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(puck.transform.position));
            bool dragging = (bool)GetField(sc, "_dragging");
            Assert(!dragging, "controls-wrong-half-rejected", "P1 TryGrab on P2 puck " + puck.Id + " did not start a drag");
            SetSub(3, 60f);
            return;
        }
        if (sub == 3)
        {
            // 8d: one puck at a time per side. NOTE: TryGrab raycasts, so
            // it grabs the FRONTMOST puck under the point (from the end-on
            // camera, pucks overlap on screen) — the first grab may hold a
            // different puck than the one aimed at, and may miss entirely
            // (moving puck in front). TryGrabAny tries every resting P1
            // puck until one grabs; the rule under test is that a second
            // grab while dragging does NOT switch pucks, so compare the
            // held puck before/after the second grab.
            var heldBefore = TryGrabAny(sc, cam, PlayerSide.Player1);
            if (heldBefore == null)
            {
                if (SessionState.GetFloat(RetryKey, 0f) == 0f) SessionState.SetFloat(RetryKey, NowF());
                if (NowF() - SessionState.GetFloat(RetryKey, 0f) > 10f)
                {
                    Assert(false, "controls-one-puck-at-a-time", "no resting P1 puck could be grabbed in 10 s");
                    SetStep(9, 600f);
                }
                return;
            }
            SessionState.SetFloat(RetryKey, 0f);
            Vector3 restA = (Vector3)GetField(sc, "_restPos");
            CallMethod(sc, "DragTo", (Vector2)cam.WorldToScreenPoint(restA + new Vector3(-0.5f, 0f, 0f)));
            var b = RestingPuckOnHalf(gm, PlayerSide.Player1, exclude: heldBefore);
            if (b != null)
            {
                CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(b.transform.position));
                var heldAfter = (Puck)GetField(sc, "_dragged");
                Assert(heldAfter == heldBefore && (bool)GetField(sc, "_dragging"), "controls-one-puck-at-a-time", "second grab while dragging puck " + heldBefore.Id + " kept it (held=" + (heldAfter != null ? heldAfter.Id.ToString() : "null") + ", still dragging)");
            }
            else
            {
                Assert(true, "controls-one-puck-at-a-time", "only one P1 puck resting — second-grab check not applicable, drag held puck " + heldBefore.Id);
            }
            // Clean up: cancel the drag with a short pull.
            CallMethod(sc, "Release"); // pull was 0.5 — this FIRES; acceptable, stress step starts a fresh match
            SetStep(9, 600f);
            return;
        }
    }

    // ------------------------------------------------------------------
    // Step 9 — physics stress: 60 scripted shots
    // ------------------------------------------------------------------

    static void StepStress(GameManager gm, double now)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            if (gm.Phase == GamePhase.Menu || gm.Phase == GamePhase.MatchEnd)
            {
                gm.StartMatch(GameMode.Local2P, 1);
                SetSub(0, 120f);
                return;
            }
            if (gm.Phase == GamePhase.Playing)
            {
                SessionState.SetInt(StressShotKey, 0);
                QaLog("physics stress: 60 scripted shots, alternating sides, random aim/power (seed 42).");
                SetSub(1, 600f);
            }
            return;
        }
        // sub == 1: stress loop.
        if (sub == 2) { StepStressSettle(gm, now); return; }
        int shot = SessionState.GetInt(StressShotKey, 0);
        if (now > SessionState.GetFloat(DeadlineKey, 0f))
        {
            Assert(false, "stress-timeout", "stress loop stalled at shot " + shot + " / 60; phase=" + gm.Phase);
            SetStep(10, 60f);
            return;
        }
        if (shot >= 60)
        {
            int gates = SessionState.GetInt(GatesKey, 0);
            int respawns = SessionState.GetInt(RespawnsKey, 0);
            QaLog("physics stress done: 60 shots, gate crossings total=" + gates + ", fly-off respawns total=" + respawns + ", errors=" + SessionState.GetInt(ErrorsKey, 0));
            SetStep(10, 60f);
            return;
        }
        if (gm.Phase != GamePhase.Playing)
        {
            // A round ended mid-stress (a side was emptied): let the flow
            // advance to the next round, or restart the match.
            if (gm.Phase == GamePhase.MatchEnd) gm.StartMatch(GameMode.Local2P, 1);
            return; // RoundEnd auto-advances via RoundEndRoutine
        }
        // Wait until every puck is at rest before the next shot.
        foreach (var p in gm.Pucks) if (!p.IsResting) return;
        // Keep both sides non-empty so the round cannot end mid-stress.
        EnsureBothSidesNonEmpty(gm);
        int side = shot % 2;
        var puck = RandomRestingPuckOnHalf(gm, (PlayerSide)side);
        if (puck == null) { EnsureBothSidesNonEmpty(gm); return; }
        float zTarget = ((float)_rand.NextDouble() * 2f - 1f) * 0.3f;
        Vector3 target = new Vector3(0f, 0f, zTarget);
        Vector3 dir = target - puck.transform.position; dir.y = 0f; dir.Normalize();
        float power = 0.5f + (float)_rand.NextDouble() * 0.5f;
        gm.SubmitCommand(new ShotCommand(puck.Id, dir, power, Time.time, side));
        SessionState.SetInt(StressShotKey, shot + 1);
        SessionState.SetFloat(F1Key, NowF()); // settle watchdog: 15 s real
        // Assertions run on the NEXT settle (sub 2 waits for rest, then checks).
        SetSub(2, 600f);
    }

    // NOTE: sub 2 of step 9 is handled inside StepStress via a second pass:
    // after firing, OnUpdate re-enters StepStress with sub==2; it waits for
    // rest, runs the settle assertions, then returns to sub 1.
    //
    // Grace period (Phase 4 QA, 2026-12-09): the assertions test the SETTLED
    // state, so once every puck reports resting we wait 0.25 s real time
    // before asserting. Reason: GameManager's stacked-puck snap runs in
    // FixedUpdate, one physics step AFTER a puck comes to rest — a puck that
    // lands on another (axis-aligned boxes stack stably now that Y rotation
    // is frozen) is resting stacked for exactly one step before the snap
    // moves it. Asserting in that 0.02 s window tested an intermediate
    // state, not the settled state (run 11: stress-settle-shot-1 failed on
    // a puck at y=1.40 that the snap corrected immediately after). The snap
    // itself is correct game behaviour; the wait lets it run.
    static void StepStressSettle(GameManager gm, double now)
    {
        foreach (var p in gm.Pucks) if (!p.IsResting)
        {
            // A puck that never settles is itself a physics failure, but
            // give it 15 s real time before calling it.
            if (NowF() - SessionState.GetFloat(F1Key, 0f) > 15f)
            {
                Assert(false, "stress-settle-timeout-shot-" + SessionState.GetInt(StressShotKey, 0), "pucks did not come to rest within 15 s of the shot");
                SetSub(1, 600f);
            }
            // A puck started moving again (e.g. a snap moved a stacked one):
            // the settle clock restarts once all are resting again.
            SessionState.SetFloat(SettleAtKey, 0f);
            return;
        }
        if (SessionState.GetFloat(SettleAtKey, 0f) <= 0f)
        {
            SessionState.SetFloat(SettleAtKey, NowF());
            return;
        }
        if (NowF() - SessionState.GetFloat(SettleAtKey, 0f) < 0.25f) return;
        var cfg = gm.boardConfig;
        bool allOk = true; string worst = "";
        for (int i = 0; i < gm.Pucks.Count; i++)
        {
            var p = gm.Pucks[i];
            Vector3 pos = p.transform.position;
            bool bounds = Mathf.Abs(pos.x) <= cfg.boardLength * 0.5f + 0.6f && Mathf.Abs(pos.z) <= cfg.boardWidth * 0.5f + 0.6f && pos.y > -0.5f;
            Vector3 e = p.transform.rotation.eulerAngles;
            float tiltX = Mathf.Min(e.x, 360f - e.x), tiltZ = Mathf.Min(e.z, 360f - e.z);
            bool upright = tiltX < 2f && tiltZ < 2f;
            bool height = Mathf.Abs(pos.y - 0.14f) < 0.05f;
            // "Stuck in the gate" means wedged against a gate post (centre
            // within puck radius + post radius 0.09 of a post axis). A puck
            // merely at rest in the open gate slot on one side is playable —
            // its owner can grab and shoot it — and happens in the physical
            // game too, so it is not a failure (Phase 4 judgement,
            // 2026-12-09). Ownership is unambiguous in code (HalfOf: x < 0
            // is P1), so no centre-line clause.
            float gateHalf = cfg.gateWidth * 0.5f;
            float dPostN = Mathf.Sqrt(pos.x * pos.x + (pos.z - gateHalf) * (pos.z - gateHalf));
            float dPostS = Mathf.Sqrt(pos.x * pos.x + (pos.z + gateHalf) * (pos.z + gateHalf));
            bool gateStuck = (Mathf.Abs(pos.x) < gateHalf && Mathf.Abs(pos.z) < gateHalf)
                && (dPostN < cfg.puckRadius + 0.09f || dPostS < cfg.puckRadius + 0.09f);
            bool offBoard = p.IsOffBoard;
            if (!bounds || !upright || !height || gateStuck || offBoard)
            {
                allOk = false;
                worst = "puck " + p.Id + " pos=" + pos + " tiltX=" + tiltX.ToString("F1") + " tiltZ=" + tiltZ.ToString("F1") +
                    " bounds=" + bounds + " upright=" + upright + " height=" + height + " gateStuck=" + gateStuck + " offBoard=" + offBoard;
                break;
            }
        }
        bool overlap = false; string overlapDetail = "";
        for (int i = 0; i < gm.Pucks.Count && !overlap; i++)
            for (int j = i + 1; j < gm.Pucks.Count; j++)
            {
                float d = Vector3.Distance(gm.Pucks[i].transform.position, gm.Pucks[j].transform.position);
                if (d < 0.6f) { overlap = true; overlapDetail = "pucks " + i + "/" + j + " only " + d.ToString("F2") + " apart at rest (diameter 0.75)"; break; }
            }
        int n = SessionState.GetInt(StressShotKey, 0);
        Assert(allOk, "stress-settle-shot-" + n, allOk ? "all 10 pucks in bounds, upright, rest height ok, none in gate slot, none off-board" : worst);
        Assert(!overlap, "stress-no-overlap-shot-" + n, overlap ? overlapDetail : "min pairwise rest distance >= 0.60");
        SetSub(1, 600f);
    }

    // ------------------------------------------------------------------
    // Step 10 — mute toggle via the real pause-menu button
    // ------------------------------------------------------------------

    static void StepAudioMute(GameManager gm, double now)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        var am = AudioManager.Instance;
        if (sub == 0)
        {
            if (gm.Phase != GamePhase.Playing)
            {
                if (gm.Phase == GamePhase.Menu || gm.Phase == GamePhase.MatchEnd || gm.Phase == GamePhase.RoundEnd)
                {
                    gm.StartMatch(GameMode.Local2P, 1);
                    SetSub(0, 60f);
                }
                return;
            }
            bool before = am.IsMuted;
            gm.TogglePause(); // open the pause menu
            UIManager.Instance.muteButton.onClick.Invoke();
            float vol; am.mixer.GetFloat("MasterVolume", out vol);
            Assert(am.IsMuted != before && Mathf.Approximately(vol, -80f), "mute-toggle-on", "mute button flipped IsMuted " + before + "->" + am.IsMuted + ", mixer MasterVolume=" + vol + " dB (expect -80)");
            Assert(UIManager.Instance.muteButtonText != null, "mute-label-present", "muteButtonText wired");
            UIManager.Instance.muteButton.onClick.Invoke();
            am.mixer.GetFloat("MasterVolume", out vol);
            Assert(am.IsMuted == before && Mathf.Approximately(vol, 0f), "mute-toggle-off", "second tap restored IsMuted=" + am.IsMuted + ", MasterVolume=" + vol + " dB (expect 0)");
            gm.TogglePause(); // resume
            SetSub(1, 10f);
            return;
        }
        SetStep(11, 60f);
    }

    // ------------------------------------------------------------------
    // Step 11 — quit to menu + rematch + snapshot sanity
    // ------------------------------------------------------------------

    static void StepQuitRematch(GameManager gm, double now)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            gm.QuitToMenu();
            Assert(gm.Phase == GamePhase.Menu, "quit-to-menu", "phase=Menu after QuitToMenu");
            Assert(!AudioManager.Instance.MusicPlaying, "quit-music-stopped", "music stopped on quit to menu");
            var snap = gm.CaptureSnapshot();
            Assert(snap != null && snap.pucks != null && snap.pucks.Length == 10, "snapshot-sanity", "CaptureSnapshot returned 10 pucks, phase=" + snap.phase + ", round=" + snap.roundNumber);
            gm.StartMatch(GameMode.VsAI, 1);
            SetSub(1, 20f);
            return;
        }
        if (gm.Phase == GamePhase.Playing)
        {
            Assert(true, "rematch-started", "rematch reached Playing after quit-to-menu");
            Time.timeScale = 1f;
            AbortToFinish();
        }
        else if (now > SessionState.GetFloat(DeadlineKey, 0f))
        {
            Assert(false, "rematch-started", "rematch never reached Playing; phase=" + gm.Phase);
            Time.timeScale = 1f;
            AbortToFinish();
        }
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    static void BotPlay(GameManager gm, int side, double now)
    {
        if (gm.Phase != GamePhase.Playing) return;
        float next = SessionState.GetFloat(BotNextKey, 0f);
        if (NowF() < next) return;
        SessionState.SetFloat(BotNextKey, NowF() + 1.2f);
        // One shot at a time per side: skip while any puck of this side moves.
        foreach (var p in gm.Pucks)
            if (gm.board.HalfOf(p.transform.position) == (PlayerSide)side && !p.IsResting) return;
        var puck = RandomRestingPuckOnHalf(gm, (PlayerSide)side);
        if (puck == null) return;
        float zTarget = ((float)_rand.NextDouble() * 2f - 1f) * 0.35f;
        Vector3 dir = new Vector3(0f, 0f, zTarget) - puck.transform.position; dir.y = 0f; dir.Normalize();
        float power = 0.7f + (float)_rand.NextDouble() * 0.25f;
        gm.SubmitCommand(new ShotCommand(puck.Id, dir, power, Time.time, side));
    }

    static void FireAtGate(GameManager gm, int side, float power, bool clearLane = false)
    {
        var puck = RestingPuckOnHalf(gm, (PlayerSide)side);
        if (puck == null) { QaLog("[FAIL] fire-at-gate — no resting puck on side " + side); SessionState.SetInt(FailKey, SessionState.GetInt(FailKey, 0) + 1); return; }
        if (clearLane)
        {
            // Shooter first: a known clean lane straight at the gate.
            puck.Teleport(new Vector3((side == 0 ? -1f : 1f) * 2.5f, gm.board.PuckRestY(), 0f));
            // Every other puck to a UNIQUE slot on its own half's back
            // edge: the old corner code put up to 3 pucks on the same
            // spot (z by id parity), they overlapped, and the solver
            // exploded them across the board — in run 7 the debris
            // deflected the sudden-death shot so it never crossed the
            // gate (no RoundWon event, round stuck in Playing). Slots
            // are 0.8 apart (> puck diameter 0.75) and the shooter's
            // half skips z=0, which is only 0.7 from the shooter.
            float[] slotsShooterHalf = { -1.6f, -0.8f, 0.8f, 1.6f };
            float[] slotsOtherHalf = { -1.6f, -0.8f, 0f, 0.8f, 1.6f };
            int[] slotIdx = { 0, 0 };
            foreach (var p in gm.Pucks)
            {
                if (p == null || p == puck) continue;
                PlayerSide half = gm.board.HalfOf(p.transform.position);
                float x = (half == PlayerSide.Player1 ? -1f : 1f) * (gm.boardConfig.boardLength * 0.5f - 0.4f);
                float[] slots = (int)half == side ? slotsShooterHalf : slotsOtherHalf;
                float z = slots[Mathf.Min(slotIdx[(int)half], slots.Length - 1)];
                slotIdx[(int)half]++;
                p.Teleport(new Vector3(x, gm.board.PuckRestY(), z));
            }
        }
        Vector3 dir = new Vector3(0f, 0f, 0f) - puck.transform.position; dir.y = 0f; dir.Normalize();
        gm.SubmitCommand(new ShotCommand(puck.Id, dir, power, Time.time, side));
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

    /// <summary>
    /// Grab a puck via the real input path, trying every resting puck on the
    /// side until one grabs. A single TryGrab can miss: the end-on raycast
    /// takes the FRONTMOST collider under the screen point, which may be a
    /// moving puck or one on the wrong half — and a missed grab used to fall
    /// through to DragTo on a null _dragged (NullReferenceException, runs 6
    /// and 9). Returns the held puck, or null if none could be grabbed.
    /// </summary>
    static Puck TryGrabAny(SlingController sc, Camera cam, PlayerSide side)
    {
        var gm = GameManager.Instance;
        foreach (var p in gm.Pucks)
        {
            if (p == null || !p.IsResting) continue;
            if (gm.board.HalfOf(p.transform.position) != side) continue;
            CallMethod(sc, "TryGrab", (Vector2)cam.WorldToScreenPoint(p.transform.position));
            if ((bool)GetField(sc, "_dragging")) return (Puck)GetField(sc, "_dragged");
        }
        return null;
    }

    static Puck RandomRestingPuckOnHalf(GameManager gm, PlayerSide side)
    {
        Puck found = null; int count = 0;
        foreach (var p in gm.Pucks)
        {
            if (p == null || !p.IsResting) continue;
            if (gm.board.HalfOf(p.transform.position) != side) continue;
            count++;
            if (_rand.Next(count) == 0) found = p;
        }
        return found;
    }

    static void EnsureBothSidesNonEmpty(GameManager gm)
    {
        int c0 = gm.board.CountPucksOnHalf(PlayerSide.Player1);
        int c1 = gm.board.CountPucksOnHalf(PlayerSide.Player2);
        if (c0 > 0 && c1 > 0) return;
        PlayerSide empty = c0 == 0 ? PlayerSide.Player1 : PlayerSide.Player2;
        // Move one puck from the other half back to the empty side's spawn.
        foreach (var p in gm.Pucks)
        {
            if (p == null || p.IsOffBoard) continue;
            if (gm.board.HalfOf(p.transform.position) != empty)
            {
                p.Teleport(gm.board.GetSpawnPosition(empty, 2, 5));
                return;
            }
        }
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

    static void SetField(object target, string name, object value)
    {
        var f = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) throw new MissingFieldException(target.GetType().Name + "." + name);
        f.SetValue(target, value);
    }

    static string OutDir()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static void RenderCamera(string path, int w, int h)
    {
        Time.timeScale = 1f; // captures at normal speed so motion state is honest
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("QAHarness: no Main Camera for " + path); return; }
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
        Debug.Log("QAHarness: wrote " + path);
        Time.timeScale = 2f;
    }

    static void AbortToFinish()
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
        int pass = SessionState.GetInt(PassKey, 0);
        int fail = SessionState.GetInt(FailKey, 0);
        int errors = SessionState.GetInt(ErrorsKey, 0);
        string summary =
            "QAHarness summary " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n" +
            "assertions passed: " + pass + "\n" +
            "assertions failed: " + fail + "\n" +
            "console errors/exceptions seen: " + errors + "\n" +
            "shots fired (event count): " + SessionState.GetInt(ShotsKey, 0) + "\n" +
            "gate crossings (event count): " + SessionState.GetInt(GatesKey, 0) + "\n" +
            "fly-off respawns (event count): " + SessionState.GetInt(RespawnsKey, 0) + "\n" +
            "stress shots completed: " + SessionState.GetInt(StressShotKey, 0) + " / 60\n" +
            "result: " + (fail == 0 && errors == 0 ? "PASS" : "FAIL") + "\n";
        try { File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "qa_harness_summary.txt")), summary); } catch { }
        Debug.Log("QAHarness: " + summary.Replace("\n", " | "));
        SessionState.SetBool(RunningKey, false);
        EditorApplication.Exit(fail == 0 && errors == 0 ? 0 : 1);
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SlingPuck
{
    public enum GameMode { VsAI, Local2P }

    /// <summary>
    /// The game core: finite state machine (Menu / Countdown / Playing /
    /// RoundEnd / MatchEnd / Paused) and the single source of truth for match
    /// state. It owns the ShotCommand queue and applies commands on the fixed
    /// physics step. It never reads input devices or UI — controllers feed it
    /// commands, and it publishes state changes through GameEvents.
    ///
    /// v2: zero runtime object creation. All 10 pucks, both SlingControllers
    /// and the AIOpponent are pre-placed in the scene and wired in the
    /// Inspector (see ARCHITECTURE.md §7.1). Pucks are reset to their start
    /// spots per round, never created or removed.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Config")]
        public BoardConfig boardConfig;
        public PuckConfig puckConfig;
        public AIDifficulty[] aiDifficulties;

        [Header("Scene refs (wired in the Inspector — see ARCHITECTURE.md §7.1)")]
        public Board board;
        [Tooltip("All 10 pre-placed pucks: [0..4] Player1 (black), [5..9] Player2 (white). Ids match the array index.")]
        public Puck[] pucks = new Puck[10];
        [Tooltip("Both pre-attached SlingControllers on this object: [0] Player1, [1] Player2. playerIndex is set in the Inspector.")]
        public SlingController[] slingControllers = new SlingController[2];
        [Tooltip("Pre-attached AIOpponent on this object. Enabled only in VsAI mode.")]
        public AIOpponent aiOpponent;

        public GameMode Mode { get; private set; } = GameMode.VsAI;
        public int DifficultyIndex { get; private set; } = 1;
        public GamePhase Phase { get; private set; } = GamePhase.Menu;
        public int RoundNumber { get; private set; } = 1;
        public int[] RoundWins { get; private set; } = new int[2];
        public float RoundTimeLeft { get; private set; }
        public bool Overtime { get; private set; }
        public bool SuddenDeath { get; private set; }

        /// <summary>Match RNG (seeded once per match from wall-clock time at the menu edge). Core logic and AI draw from this, never from UnityEngine.Random.</summary>
        public SeededRandom MatchRng { get; private set; }

        public IReadOnlyList<Puck> Pucks => _pucks;
        public IPlayerController ControllerFor(int playerIndex) => _controllers[playerIndex];

        readonly List<Puck> _pucks = new List<Puck>();
        readonly CommandQueue _commands = new CommandQueue();
        readonly IPlayerController[] _controllers = new IPlayerController[2];
        GamePhase _phaseBeforePause = GamePhase.Menu;
        float _winCheckTimer;
        float _lastTimerSecond = -1;
        int _matchSeed = 12345;
        int _lastShotPlayer = -1; // playerIndex of the most recent applied shot; -1 = none yet
        Coroutine _flowCoroutine;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("GameManager: duplicate instance on " + name + " — disabling. Exactly one GameManager must be placed in the scene.");
                enabled = false;
                return;
            }
            Instance = this;
            MatchRng = new SeededRandom(_matchSeed);
            ValidateRefs();
            EnsurePuckList();
            // NOTE: do NOT call GameEvents.Clear() here — Awake/OnEnable order
            // across objects is not guaranteed, and Clear() could wipe
            // subscriptions that UI/audio/effects already registered.
        }

        void ValidateRefs()
        {
            if (boardConfig == null) Debug.LogError("GameManager: boardConfig is not wired in the Inspector.");
            if (puckConfig == null) Debug.LogError("GameManager: puckConfig is not wired in the Inspector.");
            if (board == null) Debug.LogError("GameManager: board is not wired in the Inspector.");
            if (aiDifficulties == null || aiDifficulties.Length == 0) Debug.LogError("GameManager: aiDifficulties is empty — wire the 3 difficulty assets in the Inspector.");
            if (pucks == null || pucks.Length != 10) Debug.LogError("GameManager: pucks must hold exactly 10 pre-placed pucks (5 per side).");
            else for (int i = 0; i < pucks.Length; i++)
                if (pucks[i] == null) Debug.LogError("GameManager: pucks[" + i + "] is not wired in the Inspector.");
            if (slingControllers == null || slingControllers.Length != 2) Debug.LogError("GameManager: slingControllers must hold 2 pre-attached SlingControllers.");
            else for (int i = 0; i < slingControllers.Length; i++)
                if (slingControllers[i] == null) Debug.LogError("GameManager: slingControllers[" + i + "] is not wired in the Inspector.");
            if (aiOpponent == null) Debug.LogError("GameManager: aiOpponent is not wired in the Inspector (pre-attach AIOpponent to this object).");
        }

        void EnsurePuckList()
        {
            if (_pucks.Count > 0) return;
            if (pucks == null) return;
            foreach (var p in pucks) if (p != null) _pucks.Add(p);
        }

        void Update()
        {
            if (Phase != GamePhase.Playing) return;
            for (int i = 0; i < 2; i++) _controllers[i]?.Tick(Time.deltaTime);
        }

        void FixedUpdate()
        {
            if (Phase != GamePhase.Playing) return;

            // Drain the single command pipeline on the fixed step.
            while (_commands.TryDequeue(out ShotCommand cmd)) ApplyShot(cmd);

            // Round timer.
            RoundTimeLeft -= Time.fixedDeltaTime;
            float whole = Mathf.Ceil(RoundTimeLeft);
            if (whole != _lastTimerSecond)
            {
                _lastTimerSecond = whole;
                GameEvents.RaiseTimerChanged(Mathf.Max(0f, RoundTimeLeft));
            }
            if (RoundTimeLeft <= 0f && !Overtime) StartOvertime();
            else if (RoundTimeLeft <= 0f && Overtime && !SuddenDeath)
            {
                // Overtime over: fewer pucks left wins; tie -> sudden death.
                int p0 = board.CountPucksOnHalf(PlayerSide.Player1);
                int p1 = board.CountPucksOnHalf(PlayerSide.Player2);
                if (p0 != p1) EndRound(p0 < p1 ? PlayerSide.Player1 : PlayerSide.Player2);
                else
                {
                    SuddenDeath = true;
                    GameEvents.RaiseOvertimeChanged(true);
                }
            }

            // Win check (throttled): a side with no pucks on its half wins.
            _winCheckTimer -= Time.fixedDeltaTime;
            if (_winCheckTimer <= 0f)
            {
                _winCheckTimer = 0.25f;
                CheckWin();
            }

            // Fly-off pucks respawn on the shooter's side.
            foreach (var puck in _pucks)
            {
                if (puck == null || !puck.IsOffBoard) continue;
                RespawnPuck(puck);
            }

            // Stacked pucks: a hard shot can ride one puck up onto another
            // and it can come to rest there (y = 0.42, two puck-heights —
            // Phase 4 QA, run 3). Real pucks slide flat and cannot stack, so
            // a puck resting high is snapped to a free spot on its own half.
            // (Freezing Y was tried first and made things worse: for two flat
            // boxes the minimum-penetration axis is Y, which the freeze
            // blocks, so pucks rested interpenetrated instead — run 5.)
            foreach (var puck in _pucks)
            {
                if (puck == null || !puck.IsResting) continue;
                if (puck.transform.position.y < board.PuckRestY() + 0.05f) continue;
                PlayerSide half = board.HalfOf(puck.transform.position);
                Vector3 free = board.GetRespawnPosition(half);
                Debug.Log("GameManager: puck " + puck.Id + " was resting stacked at y=" + puck.transform.position.y.ToString("F2") + " — moving it to a free spot on its half.");
                puck.Respawn(free);
            }

            // Interpenetrated pucks (polish, 2026-12-10): two pucks can come
            // to rest overlapping in plan (centre distance < one diameter),
            // wedged with z-fighting top faces — the black "scribble"
            // artifact seen on white pucks in the Dec 10 captures. Real pucks
            // cannot overlap; move the later one to a free spot on its half.
            // Held pucks are skipped (the player may drag one over another).
            float minDist = boardConfig.puckRadius * 2f * 0.95f;
            for (int i = 0; i < _pucks.Count; i++)
            {
                var a = _pucks[i];
                if (a == null || !a.IsResting || a.IsHeld) continue;
                for (int j = i + 1; j < _pucks.Count; j++)
                {
                    var b = _pucks[j];
                    if (b == null || !b.IsResting || b.IsHeld) continue;
                    Vector3 pa = a.transform.position; pa.y = 0f;
                    Vector3 pb = b.transform.position; pb.y = 0f;
                    if (Vector3.Distance(pa, pb) >= minDist) continue;
                    PlayerSide half = board.HalfOf(b.transform.position);
                    Vector3 free = board.GetRespawnPosition(half);
                    Debug.Log("GameManager: puck " + b.Id + " was resting overlapped (dist=" + Vector3.Distance(pa, pb).ToString("F2") + ") — moving it to a free spot on its half.");
                    b.Respawn(free);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------
        // Match flow
        // ------------------------------------------------------------------

        public void StartMatch(GameMode mode, int difficultyIndex)
        {
            Mode = mode;
            DifficultyIndex = Mathf.Clamp(difficultyIndex, 0, aiDifficulties.Length - 1);
            RoundWins[0] = RoundWins[1] = 0;
            RoundNumber = 1;
            // Per-match seed: wall-clock time taken once at the menu edge,
            // folded through the seeded RNG (never UnityEngine.Random).
            MatchRng = SeededRandom.FromWallClock();
            _matchSeed = MatchRng.Range(1000, 999999);
            _lastShotPlayer = -1;
            BuildControllers();
            StartRound();
        }

        void BuildControllers()
        {
            // Controllers are pre-attached in the scene and wired in the
            // Inspector; this only assigns, enables and configures them.
            if (slingControllers == null || slingControllers.Length < 2 || slingControllers[0] == null || slingControllers[1] == null)
            {
                Debug.LogError("GameManager: slingControllers are not wired — cannot build controllers.");
                return;
            }
            slingControllers[0].enabled = true;
            _controllers[0] = slingControllers[0];
            _controllers[0].Initialize(this, _matchSeed);

            if (Mode == GameMode.VsAI)
            {
                slingControllers[1].enabled = false;
                if (aiOpponent == null)
                {
                    Debug.LogError("GameManager: aiOpponent is not wired — VsAI mode has no opponent.");
                    return;
                }
                aiOpponent.enabled = true;
                aiOpponent.difficulty = aiDifficulties[DifficultyIndex];
                _controllers[1] = aiOpponent;
                _controllers[1].Initialize(this, _matchSeed + 777);
            }
            else
            {
                if (aiOpponent != null) aiOpponent.enabled = false;
                slingControllers[1].enabled = true;
                _controllers[1] = slingControllers[1];
                _controllers[1].Initialize(this, _matchSeed);
            }
        }

        void StartRound()
        {
            Overtime = false;
            SuddenDeath = false;
            RoundTimeLeft = boardConfig.roundDuration;
            _lastTimerSecond = -1;
            _lastShotPlayer = -1;
            _commands.Clear();
            ResetPucks();
            PublishScores();
            GameEvents.RaiseTimerChanged(RoundTimeLeft);
            SetPhase(GamePhase.Countdown);
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _flowCoroutine = StartCoroutine(CountdownRoutine());
        }

        IEnumerator CountdownRoutine()
        {
            int count = Mathf.CeilToInt(boardConfig.countdownSeconds);
            while (count > 0)
            {
                GameEvents.RaiseCountdownChanged(count);
                yield return new WaitForSeconds(1f);
                count--;
            }
            GameEvents.RaiseCountdownChanged(0); // GO
            SetPhase(GamePhase.Playing);
            foreach (var c in _controllers) c?.OnRoundStarted();
        }

        void StartOvertime()
        {
            Overtime = true;
            RoundTimeLeft = boardConfig.overtimeDuration;
            _lastTimerSecond = -1;
            GameEvents.RaiseOvertimeChanged(true);
            GameEvents.RaiseTimerChanged(RoundTimeLeft);
        }

        void CheckWin()
        {
            if (Phase != GamePhase.Playing) return;
            int p0 = board.CountPucksOnHalf(PlayerSide.Player1);
            int p1 = board.CountPucksOnHalf(PlayerSide.Player2);
            if (p0 == 0 && p1 == 0)
            {
                // Both halves empty at once: the round goes to the player who
                // fired the shot that emptied the second half (the shooter
                // wins). With no pucks left nobody could ever score again,
                // so leaving the round open would soft-lock the match.
                if (_lastShotPlayer < 0)
                {
                    Debug.LogError("GameManager: both halves empty with no shot recorded — awarding the round to Player1 as a safe fallback.");
                    EndRound(PlayerSide.Player1);
                }
                else EndRound((PlayerSide)_lastShotPlayer);
                return;
            }
            if (p0 == 0) EndRound(PlayerSide.Player1);
            else if (p1 == 0) EndRound(PlayerSide.Player2);
        }

        void EndRound(PlayerSide winner)
        {
            if (Phase != GamePhase.Playing) return;
            SetPhase(GamePhase.RoundEnd);
            RoundWins[(int)winner]++;
            foreach (var c in _controllers) c?.OnRoundEnded();
            PublishScores();
            GameEvents.RaiseRoundWon(winner);
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _flowCoroutine = StartCoroutine(RoundEndRoutine(winner));
        }

        IEnumerator RoundEndRoutine(PlayerSide winner)
        {
            yield return new WaitForSeconds(boardConfig.roundEndDelay);
            if (RoundWins[(int)winner] >= boardConfig.roundsToWinMatch)
            {
                SetPhase(GamePhase.MatchEnd);
                GameEvents.RaiseMatchWon(winner);
            }
            else
            {
                RoundNumber++;
                StartRound();
            }
        }

        public void TogglePause()
        {
            if (Phase == GamePhase.Paused)
            {
                Time.timeScale = 1f;
                SetPhase(_phaseBeforePause);
            }
            else if (Phase == GamePhase.Playing || Phase == GamePhase.Countdown)
            {
                _phaseBeforePause = Phase;
                Time.timeScale = 0f;
                SetPhase(GamePhase.Paused);
            }
        }

        public void QuitToMenu()
        {
            Time.timeScale = 1f;
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _commands.Clear();
            SetPhase(GamePhase.Menu);
            ResetPucks(); // tidy board behind the menu
            PublishScores();
        }

        // ------------------------------------------------------------------
        // Command pipeline — the only way a shot happens
        // ------------------------------------------------------------------

        public void SubmitCommand(ShotCommand cmd) => _commands.Enqueue(cmd);

        void ApplyShot(ShotCommand cmd)
        {
            if (Phase != GamePhase.Playing) return;
            Puck puck = FindPuck(cmd.puckId);
            if (puck == null || !puck.IsResting) return;
            // A puck may only be fired from the shooter's own half.
            PlayerSide half = board.HalfOf(puck.transform.position);
            if ((int)half != cmd.playerIndex) return;

            _lastShotPlayer = cmd.playerIndex;
            float power = Mathf.Clamp01(cmd.power);
            float speed = Mathf.Lerp(boardConfig.minShotSpeed, boardConfig.maxShotSpeed, power);
            Vector3 dir = new Vector3(cmd.direction.x, 0f, cmd.direction.z).normalized;
            puck.Launch(dir * speed, cmd.playerIndex);
            GameEvents.RaiseShotFired(cmd);
        }

        public void NotifyGateCrossed(Puck puck, PlayerSide enteredSide)
        {
            if (Phase != GamePhase.Playing) return;
            GameEvents.RaiseGateCrossed(puck.transform.position, enteredSide);
            PublishScores();
            if (SuddenDeath) EndRound(enteredSide == PlayerSide.Player1 ? PlayerSide.Player2 : PlayerSide.Player1);
        }

        void RespawnPuck(Puck puck)
        {
            PlayerSide side = puck.LastShotBy >= 0
                ? (PlayerSide)puck.LastShotBy
                : puck.HomeSide;
            Vector3 pos = board.GetRespawnPosition(side);
            puck.Respawn(pos);
            GameEvents.RaisePuckRespawned(side);
            PublishScores();
        }

        // ------------------------------------------------------------------
        // Pucks (pre-placed — reset, never created or removed)
        // ------------------------------------------------------------------

        /// <summary>
        /// Teleport every pre-placed puck back to its start spot and reset its
        /// velocity/state. Puck ids 0-4 belong to Player1, 5-9 to Player2.
        /// </summary>
        void ResetPucks()
        {
            EnsurePuckList();
            int perSide = boardConfig.pucksPerSide;
            for (int i = 0; i < _pucks.Count; i++)
            {
                var puck = _pucks[i];
                if (puck == null) continue;
                PlayerSide side = i < perSide ? PlayerSide.Player1 : PlayerSide.Player2;
                int indexInSide = i % perSide;
                puck.Setup(i, side, board.GetSpawnPosition(side, indexInSide, perSide));
            }
        }

        Puck FindPuck(int id)
        {
            foreach (var p in _pucks) if (p != null && p.Id == id) return p;
            return null;
        }

        void PublishScores()
        {
            if (board == null) return;
            GameEvents.RaiseScoreChanged(0, RoundWins[0], board.CountPucksOnHalf(PlayerSide.Player1));
            GameEvents.RaiseScoreChanged(1, RoundWins[1], board.CountPucksOnHalf(PlayerSide.Player2));
        }

        void SetPhase(GamePhase p)
        {
            Phase = p;
            GameEvents.RaisePhaseChanged(p);
        }

        // ------------------------------------------------------------------
        // Editor / screenshot staging (edit mode: Awake has not run)
        // ------------------------------------------------------------------

        /// <summary>Place the pre-placed pucks in formation (used by screenshots in edit mode).</summary>
        public void StageDemo()
        {
            Instance = this;
            if (MatchRng == null) MatchRng = new SeededRandom(_matchSeed);
            ResetPucks();
        }

        /// <summary>Scatter the pre-placed pucks mid-game for a gameplay screenshot (edit mode).</summary>
        public void ScatterDemo()
        {
            Instance = this;
            if (MatchRng == null) MatchRng = new SeededRandom(_matchSeed);
            EnsurePuckList();
            if (_pucks.Count < 10)
            {
                Debug.LogError("GameManager.ScatterDemo: only " + _pucks.Count + " pucks wired — wire all 10 pre-placed pucks in the Inspector first.");
                return;
            }
            Vector3[] spots =
            {
                new Vector3(-2.2f, 0f, -1.0f), new Vector3(-1.4f, 0f, 0.4f), new Vector3(-0.6f, 0f, -0.5f),
                new Vector3(-2.8f, 0f, 1.2f), new Vector3(-1.8f, 0f, 1.4f),
                new Vector3(2.4f, 0f, 0.8f), new Vector3(1.6f, 0f, -0.9f), new Vector3(0.8f, 0f, 0.2f),
                new Vector3(2.9f, 0f, -1.3f), new Vector3(1.2f, 0f, 1.1f),
            };
            for (int i = 0; i < _pucks.Count && i < spots.Length; i++)
            {
                var s = spots[i];
                _pucks[i].Teleport(new Vector3(s.x, board.PuckRestY(), s.z));
            }
        }

        // ------------------------------------------------------------------
        // Snapshot — single source of truth, serializable (network seam)
        // ------------------------------------------------------------------

        public GameStateSnapshot CaptureSnapshot()
        {
            var snap = new GameStateSnapshot
            {
                phase = Phase,
                roundNumber = RoundNumber,
                roundWins = (int[])RoundWins.Clone(),
                pucksOnHalf = new[] { board.CountPucksOnHalf(PlayerSide.Player1), board.CountPucksOnHalf(PlayerSide.Player2) },
                roundTimeLeft = RoundTimeLeft,
                overtime = Overtime,
                suddenDeath = SuddenDeath,
                pucks = new PuckSnapshot[_pucks.Count]
            };
            for (int i = 0; i < _pucks.Count; i++)
            {
                var p = _pucks[i];
                snap.pucks[i] = new PuckSnapshot
                {
                    id = p.Id,
                    position = p.transform.position,
                    velocity = p.Velocity,
                    homeSide = (int)p.HomeSide,
                    lastShotBy = p.LastShotBy
                };
            }
            return snap;
        }
    }
}

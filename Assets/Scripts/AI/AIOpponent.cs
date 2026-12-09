using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// AI opponent. Difficulty = reaction time + aim/power error (RESEARCH.md).
    /// Uses the seeded RNG (SeededRandom) — no UnityEngine.Random in core logic —
    /// so a match is reproducible from its seed. The AI only ever issues
    /// ShotCommands, exactly like a human or (later) a network player.
    /// </summary>
    public class AIOpponent : MonoBehaviour, IPlayerController
    {
        public AIDifficulty difficulty;

        public int PlayerIndex => 1;
        public PlayerSide Side => PlayerSide.Player2;
        public bool IsHuman => false;

        GameManager _gm;
        Board _board;
        SeededRandom _rng;
        float _cooldown;
        bool _initialized;

        public void Initialize(GameManager gameManager, int seed)
        {
            _gm = gameManager;
            _board = gameManager.board;
            _rng = new SeededRandom(seed);
            _initialized = true;
        }

        public void Tick(float deltaTime)
        {
            if (!_initialized || _gm.Phase != GamePhase.Playing) return;
            _cooldown -= deltaTime;
            if (_cooldown > 0f) return;

            Puck puck = PickPuck();
            if (puck == null) { _cooldown = 0.3f; return; }

            Vector3 target = GateTarget();
            Vector3 dir = (target - puck.transform.position);
            dir.y = 0f;
            float distance = dir.magnitude;
            dir.Normalize();

            // Aim error: rotate the direction by a seeded random angle.
            float errDeg = ((float)_rng.NextDouble() * 2f - 1f) * difficulty.aimErrorDegrees;
            dir = Quaternion.AngleAxis(errDeg, Vector3.up) * dir;

            // Power: enough to cross the board, plus seeded error.
            float power = Mathf.Clamp01(0.45f + distance * 0.09f + ((float)_rng.NextDouble() * 2f - 1f) * difficulty.powerError);

            _gm.SubmitCommand(new ShotCommand(puck.Id, dir, power, Time.time, 1));
            _cooldown = difficulty.reactionTime * (0.85f + (float)_rng.NextDouble() * 0.3f);
        }

        public void OnRoundStarted()
        {
            _cooldown = difficulty != null ? difficulty.firstShotDelay : 1.5f;
        }

        public void OnRoundEnded() { }

        Puck PickPuck()
        {
            // Prefer a resting puck on our half with the clearest line to the gate.
            Puck best = null;
            float bestScore = float.MinValue;
            foreach (var puck in _gm.Pucks)
            {
                if (puck == null || !puck.IsResting) continue;
                if (_board.HalfOf(puck.transform.position) != PlayerSide.Player2) continue;
                float z = Mathf.Abs(puck.transform.position.z);
                float score = -z + (float)_rng.NextDouble() * 0.3f; // nearer centre line = better
                if (score > bestScore) { bestScore = score; best = puck; }
            }
            return best;
        }

        Vector3 GateTarget()
        {
            // Aim at the gate, with a small random offset inside the slot.
            float z = ((float)_rng.NextDouble() * 2f - 1f) * (_gm.boardConfig.gateWidth * 0.5f - _gm.boardConfig.puckRadius * 0.5f);
            return new Vector3(0f, 0f, z);
        }
    }
}

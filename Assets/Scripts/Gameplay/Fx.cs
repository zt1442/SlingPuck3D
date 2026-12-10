using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// Juice, all driven by GameEvents (never by gameplay code directly):
    /// pooled ParticleSystem bursts on gate crossings / round wins / hard
    /// impacts. The bursts are pre-placed ParticleSystems under a pre-placed
    /// FxPool transform in the scene (wired in the Inspector) — nothing is
    /// created at runtime. The pool holds 14: worst case is 5 confetti bursts
    /// on a round win + 1 gate burst + impact dust throttled to one per
    /// 0.2 s — but each burst holds a slot for ~1.35 s (duration + lifetime
    /// + return delay), so up to 7 impact bursts can be alive at once, and a
    /// round win can land on top of them: 7 + 1 + 5 = 13, plus one spare.
    /// Phase 4 QA exhausted the old pool of 8 twice in one VsAI match
    /// (2026-12-09) — 8 only covers the confetti + gate, not the live dust.
    /// </summary>
    public class Fx : MonoBehaviour
    {
        [Header("Scene refs (wired in the Inspector — see ARCHITECTURE.md §7.1)")]
        [Tooltip("14 pre-placed Burst ParticleSystems, children of poolParent. Worst case: 7 live impact bursts + 1 gate burst + 5 confetti on a round win = 13, plus one spare.")]
        public ParticleSystem[] burstSystems = new ParticleSystem[14];
        [Tooltip("Pre-placed empty Transform that parents the 8 burst systems in the scene.")]
        public Transform poolParent;

        ParticlePool _pool;
        float _lastImpactBurstTime;

        void Awake()
        {
            if (burstSystems == null || burstSystems.Length == 0)
            {
                Debug.LogError("Fx: burstSystems is empty — wire the 6 pre-placed Burst ParticleSystems in the Inspector.");
                return;
            }
            for (int i = 0; i < burstSystems.Length; i++)
                if (burstSystems[i] == null)
                    Debug.LogError("Fx: burstSystems[" + i + "] is not wired in the Inspector.");
            if (poolParent == null)
                Debug.LogError("Fx: poolParent is not wired in the Inspector (pre-placed FxPool transform).");
            _pool = new ParticlePool(burstSystems);
        }

        void OnEnable()
        {
            GameEvents.GateCrossed += OnGateCrossed;
            GameEvents.RoundWon += OnRoundWon;
            GameEvents.MatchWon += OnMatchWon;
            GameEvents.PuckImpacted += OnPuckImpacted;
        }

        void OnDisable()
        {
            GameEvents.GateCrossed -= OnGateCrossed;
            GameEvents.RoundWon -= OnRoundWon;
            GameEvents.MatchWon -= OnMatchWon;
            GameEvents.PuckImpacted -= OnPuckImpacted;
        }

        void OnGateCrossed(Vector3 pos, PlayerSide entered)
        {
            // Polish retune (2026-12-10, BurstProbe): the old size 1.4 with 26
            // particles read as giant soft blobs covering the board (runtime
            // particle size tracks this argument 1:1; cloud spanned ~7 units).
            // Small, short, semi-transparent: a visible pop, not a fog bank.
            Burst(pos + Vector3.up * 0.2f, new Color(1f, 0.85f, 0.2f, 0.85f), 0.5f);
        }

        void OnRoundWon(PlayerSide winner)
        {
            // Confetti rain over the winner's half (cosmetic scatter — UnityEngine.Random is allowed here).
            // Retuned as above: smaller, lower (y 0.9, less perspective
            // magnification near the camera), tighter spread, softer alpha.
            float x = winner == PlayerSide.Player1 ? -2f : 2f;
            for (int i = 0; i < 5; i++)
                Burst(new Vector3(x + Random.Range(-0.7f, 0.7f), 0.9f, Random.Range(-1f, 1f)),
                    i % 2 == 0 ? new Color(1f, 0.85f, 0.2f, 0.85f) : new Color(0.3f, 0.7f, 1f, 0.85f), 0.6f);
        }

        void OnMatchWon(PlayerSide winner) => OnRoundWon(winner);

        void OnPuckImpacted(Vector3 pos, float strength)
        {
            if (strength <= 0.55f) return;
            // Throttle: one hard shot into a cluster raises many impacts
            // within a few frames; a burst every 0.2 s reads as dust, and
            // keeps the pool (8 slots x ~1.35 s each) from exhausting.
            if (Time.time - _lastImpactBurstTime < 0.2f) return;
            _lastImpactBurstTime = Time.time;
            Burst(pos + Vector3.up * 0.1f, new Color(0.9f, 0.85f, 0.75f, 0.7f), 0.35f);
        }

        void Burst(Vector3 pos, Color color, float size)
        {
            if (_pool == null) return;
            _pool.Burst(pos, color, size);
        }
    }
}

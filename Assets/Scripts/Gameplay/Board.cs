using System.Collections.Generic;
using UnityEngine;

namespace SlingPuck
{
    /// <summary>
    /// The board: geometry refs, half counting, spawn and respawn positions,
    /// and the gate slot test. Pure board knowledge — no win/score decisions.
    /// Board runs along X (length), players at -X (Player1) and +X (Player2).
    /// </summary>
    public class Board : MonoBehaviour
    {
        [Header("Scene refs (wired by SceneBuilder)")]
        public Transform surface;
        public Transform divider;
        public Transform gateLeftPost;
        public Transform gateRightPost;
        public ElasticBand bandPlayer1;
        public ElasticBand bandPlayer2;

        BoardConfig Cfg => GameManager.Instance.boardConfig;

        public PlayerSide HalfOf(Vector3 pos) => pos.x < 0f ? PlayerSide.Player1 : PlayerSide.Player2;

        public bool IsWithinGate(float z) => Mathf.Abs(z) < Cfg.gateWidth * 0.5f;

        public float HalfLength => Cfg.boardLength * 0.5f;
        public float HalfWidth => Cfg.boardWidth * 0.5f;

        public int CountPucksOnHalf(PlayerSide side)
        {
            int count = 0;
            foreach (var puck in GameManager.Instance.Pucks)
            {
                if (puck == null || puck.IsOffBoard) continue;
                if (HalfOf(puck.transform.position) == side) count++;
            }
            return count;
        }

        /// <summary>Initial formation: a staggered row of pucks near each player's end.</summary>
        public Vector3 GetSpawnPosition(PlayerSide side, int index, int perSide)
        {
            float x = (side == PlayerSide.Player1 ? -1f : 1f) * (HalfLength - 0.75f);
            // Stagger alternate pucks 0.5 toward the centre: a straight row
            // spaces pucks 0.65 apart in z but the puck diameter is 0.75, so
            // the v1 row overlapped and physics shoved pucks apart at match
            // start (Phase 4 QA: spawn positions scattered ±0.2). Staggered,
            // neighbours are sqrt(0.5^2 + 0.65^2) = 0.82 apart — clear.
            if (index % 2 == 1) x += (side == PlayerSide.Player1 ? 1f : -1f) * 0.5f;
            float spread = HalfWidth - Cfg.puckRadius - 0.45f;
            float z = perSide <= 1 ? 0f : Mathf.Lerp(-spread, spread, (float)index / (perSide - 1));
            return new Vector3(x, PuckRestY(), z);
        }

        public float PuckRestY() => Cfg.puckHeight * 0.5f;

        /// <summary>Respawn: a free spot near the given side's end (shooter fetches it).</summary>
        public Vector3 GetRespawnPosition(PlayerSide side)
        {
            var occupied = new List<Vector3>();
            foreach (var puck in GameManager.Instance.Pucks)
                if (puck != null && !puck.IsOffBoard) occupied.Add(puck.transform.position);

            float xBase = (side == PlayerSide.Player1 ? -1f : 1f) * (HalfLength - 0.9f);
            // Respawn spot: seeded RNG (core logic — never UnityEngine.Random).
            var rng = GameManager.Instance.MatchRng;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float x = xBase + (side == PlayerSide.Player1 ? 1f : -1f) * rng.Range(0f, 0.5f);
                float z = rng.Range(-HalfWidth + 0.6f, HalfWidth - 0.6f);
                var candidate = new Vector3(x, PuckRestY(), z);
                bool free = true;
                foreach (var o in occupied)
                    if (Vector3.Distance(new Vector3(o.x, candidate.y, o.z), candidate) < Cfg.puckRadius * 2.2f) { free = false; break; }
                if (free) return candidate;
            }
            return new Vector3(xBase, PuckRestY(), 0f);
        }

        public ElasticBand BandFor(PlayerSide side) => side == PlayerSide.Player1 ? bandPlayer1 : bandPlayer2;

        /// <summary>Screen point -> board-plane point (y = surface height).</summary>
        public bool ScreenToBoard(Vector2 screenPos, Camera cam, out Vector3 boardPos)
        {
            var plane = new Plane(Vector3.up, new Vector3(0f, PuckRestY(), 0f));
            var ray = cam.ScreenPointToRay(screenPos);
            if (plane.Raycast(ray, out float dist))
            {
                boardPos = ray.GetPoint(dist);
                return true;
            }
            boardPos = Vector3.zero;
            return false;
        }
    }
}

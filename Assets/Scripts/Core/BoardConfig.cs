using UnityEngine;

namespace SlingPuck
{
    /// <summary>Board / match tuning. One asset, edited in the Inspector, no magic numbers in code.</summary>
    [CreateAssetMenu(fileName = "BoardConfig", menuName = "SlingPuck/Board Config")]
    public class BoardConfig : ScriptableObject
    {
        [Header("Board proportions (moopok 14.4 x 8.5 in, scaled)")]
        public float boardLength = 7.2f;   // X axis
        public float boardWidth = 4.25f;   // Z axis
        public float frameHeight = 0.55f;
        public float frameThickness = 0.32f;
        public float dividerHeight = 0.55f;
        public float gateWidth = 1.15f;    // just over one puck wide

        [Header("Pucks")]
        public float puckRadius = 0.375f;
        public float puckHeight = 0.28f;
        public int pucksPerSide = 5;

        [Header("Shooting")]
        public float maxPullDistance = 1.6f;  // how far back a puck can be pulled
        public float minPullToFire = 0.18f;   // shorter pull = cancelled shot
        public float minShotSpeed = 2.5f;
        public float maxShotSpeed = 13f;

        [Header("Match")]
        public float roundDuration = 120f;    // seconds before overtime
        public float overtimeDuration = 60f;  // sudden-death overtime
        public int roundsToWinMatch = 2;      // best of 3
        public float countdownSeconds = 3f;
        public float roundEndDelay = 2.5f;    // pause on the round-win screen

        [Header("Portrait camera (v2 — framing is data, see ARCHITECTURE.md §9)")]
        [Tooltip("End-on angled top-down view from the P1 end (-X). Board length recedes into the distance and reads vertical on a 9:16 screen. Elevation ~70 deg, distance ~10.6, FOV 52: board fills ~98% of the width at 1440x3200, ~75% of the height, leaving room for the HUD top bar and the power bar. (Production polish 2026-12-09: was (-3.93, 10.81, 0) / FOV 50 — board 72.5% of height; the far-rail width at the 0.45 aspect caps any further zoom.)")]
        public Vector3 cameraPosition = new Vector3(-3.6f, 10.0f, 0f);
        public Vector3 cameraLookTarget = new Vector3(0f, 0f, 0f);
        public float cameraFieldOfView = 52f;
    }
}

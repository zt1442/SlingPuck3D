using UnityEngine;

namespace SlingPuck
{
    /// <summary>AI difficulty. Reaction time + aim/power error per RESEARCH.md.</summary>
    [CreateAssetMenu(fileName = "AIDifficulty", menuName = "SlingPuck/AI Difficulty")]
    public class AIDifficulty : ScriptableObject
    {
        public string displayName = "Normal";
        public float reactionTime = 1.2f;   // seconds between AI shots
        public float aimErrorDegrees = 6f;  // random aim error
        public float powerError = 0.12f;    // random power error (0..1 scale)
        public float firstShotDelay = 1.5f; // thinking time at round start
    }
}

using UnityEngine;

namespace SlingPuck
{
    /// <summary>Puck physics tuning.</summary>
    [CreateAssetMenu(fileName = "PuckConfig", menuName = "SlingPuck/Puck Config")]
    public class PuckConfig : ScriptableObject
    {
        public float mass = 0.6f;
        public float drag = 0.35f;
        public float angularDrag = 2f;
        public float bounciness = 0.45f;
        public float friction = 0.05f;   // low friction = smooth waxed wood
        public float restVelocity = 0.15f; // below this a puck counts as resting
        public float impactSoundThreshold = 1.2f;
    }
}

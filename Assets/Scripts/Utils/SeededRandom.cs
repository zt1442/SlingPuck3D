using System;

namespace SlingPuck
{
    /// <summary>
    /// The ONLY random source for core logic and AI (ARCHITECTURE.md §12.4).
    /// A deterministic wrapper around System.Random: same seed + same calls =
    /// same numbers, so a match is reproducible from its seed. UnityEngine.Random
    /// is banned from core logic and AI — cosmetic effects only may use it.
    /// </summary>
    public class SeededRandom
    {
        readonly Random _rng;

        /// <summary>The seed this instance was built from.</summary>
        public int Seed { get; }

        public SeededRandom(int seed)
        {
            Seed = seed;
            _rng = new Random(seed);
        }

        /// <summary>Next value in [0, 1).</summary>
        public double NextDouble() => _rng.NextDouble();

        /// <summary>Next value in [minInclusive, maxInclusive).</summary>
        public float Range(float minInclusive, float maxInclusive) =>
            minInclusive + (float)_rng.NextDouble() * (maxInclusive - minInclusive);

        /// <summary>Next value in [minInclusive, maxExclusive).</summary>
        public int Range(int minInclusive, int maxExclusive) => _rng.Next(minInclusive, maxExclusive);

        /// <summary>
        /// Build a seed from wall-clock time, taken ONCE at the menu edge
        /// (when StartMatch runs). The 64-bit tick count is folded to 32 bits
        /// so every bit of the clock contributes to the seed.
        /// </summary>
        public static SeededRandom FromWallClock()
        {
            long ticks = DateTime.UtcNow.Ticks;
            int seed = (int)(ticks ^ (ticks >> 32));
            return new SeededRandom(seed);
        }
    }
}

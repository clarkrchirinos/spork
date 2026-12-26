using UnityEngine;

namespace Spork.CreatureStage
{
    /// Outlines for islands that are not round: how far the coast is from the middle, all the way round.
    public static class Coastline
    {
        public const int Long = 0, Horseshoe = 1, Arms = 2, Hourglass = 3, Starfish = 4, Drop = 5, Many = 6;
        /// The furthest any of them reaches (before the small bays), and how big the bays are beside those of a round island.
        public const float Furthest = 226f, Waves = 0.5f;
        const int Points = 720;

        /// How far the coast is in the direction a, on an outline that isn't turned.
        static float Far(int shape, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            switch (shape)
            {
                case Long: return Furthest * 128f / Mathf.Sqrt(128f * 128f * c * c + Furthest * Furthest * s * s);
                // A deep bay on one side.
                case Horseshoe: return Furthest - 160f * Mathf.Exp(-a * a / 0.2f);
                case Arms: return Mathf.Lerp(112f, Furthest, Mathf.Pow(0.5f + 0.5f * Mathf.Cos(3f * a), 0.85f));
                // Two halves with a narrow middle.
                case Hourglass: { float c2 = Mathf.Cos(2f * a), s2 = Mathf.Sin(2f * a); return Furthest / 1.504f * Mathf.Sqrt(c2 + Mathf.Sqrt(1.6f - s2 * s2)); }
                case Starfish: return 172f + 54f * Mathf.Cos(5f * a);
                // A round end and a long tail.
                default: return 146f + (Furthest - 146f) * Mathf.Exp(-a * a / 0.085f);
            }
        }

        /// The outline, turned by this many degrees.
        public static float[] Make(int shape, float turn)
        {
            var coast = new float[Points];
            for (int i = 0; i < Points; i++) coast[i] = Far(shape, Mathf.Deg2Rad * Mathf.DeltaAngle(turn, i * 360f / Points));
            return coast;
        }

        public static float At(float[] coast, float a)
        {
            float k = Mathf.Repeat(a / (2f * Mathf.PI), 1f) * Points;
            int i = (int)k;
            return Mathf.Lerp(coast[i % Points], coast[(i + 1) % Points], k - i);
        }
    }
}

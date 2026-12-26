using UnityEngine;

namespace Spork.CreatureStage
{
    /// Outlines for islands that are not round: how far the coast is from the middle, all the way round.
    public static class Coastline
    {
        public const int Long = 0, Horseshoe = 1, Moon = 2, Hourglass = 3, Fish = 4, Drop = 5, Many = 6;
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
                // A crescent: round at the back, hollow in front, and a horn on each side.
                case Moon: { float b = Mathf.Abs(a); return Mathf.Lerp(72f, 150f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1.5f, b))) + 98f * Mathf.Exp(-(b - 1.15f) * (b - 1.15f) / 0.1f); }
                // Two halves with a narrow middle.
                case Hourglass: { float c2 = Mathf.Cos(2f * a), s2 = Mathf.Sin(2f * a); return Furthest / 1.504f * Mathf.Sqrt(c2 + Mathf.Sqrt(1.6f - s2 * s2)); }
                // A round body, and a tail that gets wider and has a notch in the end.
                case Fish:
                {
                    float b = Mathf.PI - Mathf.Abs(a), body = 184f * 128f / Mathf.Sqrt(128f * 128f * c * c + 184f * 184f * s * s);
                    float tail = Furthest - 62f * Mathf.Exp(-b * b / 0.03f);
                    return Mathf.Lerp(Mathf.Lerp(120f, body, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.5f, b))), tail, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.4f, b)));
                }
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

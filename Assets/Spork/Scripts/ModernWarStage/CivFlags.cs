using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Thirteen colours one can tell apart, for you and the twelve others, and a sign for each, for those who can't. The flags are
    /// long pennants with two tails.
    public static class CivFlags
    {
        public static readonly Color[] Colours =
        {
            new Color(0.86f, 0.12f, 0.13f), new Color(1f, 0.5f, 0.05f), new Color(1f, 0.85f, 0.12f), new Color(0.6f, 0.86f, 0.2f), new Color(0.09f, 0.5f, 0.2f),
            new Color(0.05f, 0.74f, 0.68f), new Color(0.52f, 0.8f, 1f), new Color(0.14f, 0.3f, 0.92f), new Color(0.5f, 0.22f, 0.86f), new Color(1f, 0.45f, 0.76f),
            new Color(0.95f, 0.94f, 0.9f), new Color(0.13f, 0.13f, 0.17f), new Color(0.5f, 0.29f, 0.15f),
        };

        /// Which of them is nearest to a colour.
        public static int Nearest(Color c)
        {
            int best = 0;
            float Far(Color a) => (a.r - c.r) * (a.r - c.r) + (a.g - c.g) * (a.g - c.g) + (a.b - c.b) * (a.b - c.b);
            for (int i = 1; i < Colours.Length; i++) if (Far(Colours[i]) < Far(Colours[best])) best = i;
            return best;
        }

        /// The sign's colour on a flag: dark on light ones, light on dark ones.
        public static Color SignOn(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f > 0.52f ? new Color(0.14f, 0.09f, 0.13f) : new Color(1f, 0.96f, 0.86f);

        static Vector2 V(float x, float y) => new Vector2(x, y);
        static Vector2[] Ngon(int n, float r, float turn, float x = 0f, float y = 0f)
        {
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) { float a = turn + i * 2f * Mathf.PI / n; p[i] = V(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r); }
            return p;
        }
        static Vector2[] Bar(float x0, float y0, float x1, float y1) => new[] { V(x0, y0), V(x1, y0), V(x1, y1), V(x0, y1) };

        /// The sign of civilization number i, as pieces without dents, about 1 across.
        public static List<Vector2[]> Sign(int i)
        {
            float up = Mathf.PI / 2f;
            switch (i % 13)
            {
                case 0: return new List<Vector2[]> { Ngon(3, 0.55f, up) };
                case 1: return new List<Vector2[]> { Ngon(3, 0.5f, up, 0f, 0.28f), Ngon(3, 0.5f, -up, 0f, -0.28f) };
                case 2: return new List<Vector2[]> { Ngon(4, 0.55f, 0f) };
                case 3: return new List<Vector2[]> { Ngon(10, 0.2f, 0f, 0f, 0.32f), Ngon(10, 0.2f, 0f, -0.3f, -0.2f), Ngon(10, 0.2f, 0f, 0.3f, -0.2f) };
                case 4: return new List<Vector2[]> { Bar(-0.36f, -0.5f, -0.1f, 0.5f), Bar(0.1f, -0.5f, 0.36f, 0.5f) };
                case 5: return new List<Vector2[]> { new[] { V(-0.5f, -0.4f), V(-0.22f, -0.4f), V(0.14f, 0.1f), V(0f, 0.3f) }, new[] { V(0.5f, -0.4f), V(0f, 0.3f), V(-0.14f, 0.1f), V(0.22f, -0.4f) } };
                case 6: return new List<Vector2[]> { Ngon(6, 0.5f, 0f) };
                case 7: return new List<Vector2[]> { new[] { V(0f, 0.6f), V(-0.32f, -0.05f), V(-0.24f, -0.36f), V(0f, -0.48f), V(0.24f, -0.36f), V(0.32f, -0.05f) } };
                case 8: return new List<Vector2[]> { Bar(-0.5f, 0.22f, 0.5f, 0.42f), Bar(-0.5f, -0.1f, 0.5f, 0.1f), Bar(-0.5f, -0.42f, 0.5f, -0.22f) };
                case 9: return new List<Vector2[]> { Ngon(12, 0.27f, 0f, -0.28f, 0f), Ngon(12, 0.27f, 0f, 0.28f, 0f) };
                case 10: return new List<Vector2[]> { Bar(-0.45f, -0.45f, 0.45f, -0.2f), Bar(-0.45f, -0.2f, -0.25f, 0.45f), Bar(-0.1f, -0.2f, 0.1f, 0.45f), Bar(0.25f, -0.2f, 0.45f, 0.45f) };
                case 11: return new List<Vector2[]> { new[] { V(-0.55f, -0.25f), V(0.55f, -0.25f), V(0.4f, 0.12f), V(0.15f, 0.32f), V(-0.15f, 0.32f), V(-0.4f, 0.12f) } };
                default: return new List<Vector2[]> { new[] { V(-0.5f, -0.4f), V(-0.2f, -0.4f), V(0.5f, 0.4f), V(0.2f, 0.4f) } };
            }
        }

        /// A flag on its pole, 1 high (the foot of the pole is at 0).
        public static Mesh Flag(int i, Color c)
        {
            var w = new Works();
            w.Of(Craft.Kind.Wood, new Color(0.42f, 0.27f, 0.17f)).Round(Vector3.zero, 7, (0f, 0.02f), (0.98f, 0.014f));
            w.Of(Craft.Kind.Iron, new Color(0.9f, 0.68f, 0.26f)).Ball(Vector3.up, Vector3.one * 0.032f, 9, 6);
            const float wide = 0.66f, wave = 0.05f;
            float Wave(float x) => wave * Mathf.Clamp01(x / wide);
            w.Of(Craft.Kind.Cloth, c).Cloth(8, t => (new Vector3(t * wide, 0.52f + 0.06f * t, 0f), new Vector3(t * wide, 0.95f - 0.02f * t, 0f)), wave);
            // (Two tails.)
            w.Cloth(3, t => (new Vector3(wide + t * 0.2f, Mathf.Lerp(0.58f, 0.6f, t), 0f), new Vector3(wide + t * 0.2f, Mathf.Lerp(0.755f, 0.62f, t), 0f)), 0f);
            w.Cloth(3, t => (new Vector3(wide + t * 0.2f, Mathf.Lerp(0.755f, 0.89f, t), 0f), new Vector3(wide + t * 0.2f, Mathf.Lerp(0.93f, 0.91f, t), 0f)), 0f);
            w.Of(Craft.Kind.Cloth, SignOn(c));
            foreach (var part in Sign(i)) w.Sign(part, new Vector2(0.33f, 0.745f), 0.3f, Wave);
            return w.Build("flag " + i);
        }
    }
}

using Spork.Creature;
using UnityEngine;
using Ink = Spork.Creature.Sculpt.Ink;

namespace Spork.UI
{
    /// The little meadow the creature stands in while it is being made: flat grass in the middle, soft hills, trees and
    /// flowers round it, and a sky with a few clouds.
    public static class CreatorMeadow
    {
        /// The grass is flat this far out from the middle.
        public const float Flat = 7f;
        const float Edge = 70f;

        static float Height(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Flat, 46f, r));
            return k * (4.5f + 3.2f * Mathf.Sin(x * 0.11f + 1f) + 2.6f * Mathf.Cos(z * 0.13f + x * 0.05f));
        }

        public static Transform Build(Transform parent, Material skin)
        {
            var root = new GameObject("meadow").transform;
            root.SetParent(parent, false);
            var painted = new Material(skin) { name = "meadow" };
            var plain = new Material(skin) { name = "sky" };
            plain.SetFloat("_Unlit", 1f);

            // The whole place is a little dimmer than real daylight, so it is easy on the eyes.
            const float Dim = 0.68f;
            Color Rgb(float r, float g, float b) => new Color(r * Dim, g * Dim, b * Dim, 1f);
            var low = Rgb(0.93f, 0.95f, 0.86f);
            var mid = Rgb(0.62f, 0.85f, 0.93f);
            var high = Rgb(0.36f, 0.66f, 0.87f);
            Add(root, "sky", plain, false, s =>
            {
                s.Ball(Vector3.zero, Vector3.one * 110f, d => Ink.Paint(d.y < 0.22f ? Color.Lerp(low, mid, Mathf.InverseLerp(0f, 0.22f, d.y)) : Color.Lerp(mid, high, Mathf.InverseLerp(0.22f, 0.8f, d.y)), 0f), 40, 40);
                s.Flip();
                var rnd = new System.Random(11);
                float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
                for (int c = 0; c < 9; c++)
                {
                    float a = c * 40f + R(-12f, 12f);
                    var at = Quaternion.Euler(-R(16f, 30f), a, 0f) * Vector3.forward * 96f;
                    var side = Vector3.Cross(Vector3.up, at.normalized);
                    for (int p = 0; p < 4; p++)
                    {
                        float size = R(3.5f, 6.5f) * (p == 1 || p == 2 ? 1.25f : 0.85f);
                        s.Ball(at + side * (p - 1.5f) * 6.5f + Vector3.up * R(-0.6f, 0.6f), new Vector3(size, size * 0.62f, size), d => Ink.Paint(Color.Lerp(Rgb(0.86f, 0.92f, 0.95f), Rgb(1f, 1f, 1f), d.y + 0.5f), 0f), 14, 9);
                    }
                }
            });

            // Purple, like all the grass on this planet.
            var grass = Rgb(0.64f, 0.38f, 0.74f);
            var far = Rgb(0.55f, 0.38f, 0.74f);
            Add(root, "grass", painted, false, s =>
            {
                const int rings = 34, sides = 56;
                s.Patch(rings, sides, (u, v) =>
                {
                    float r = Edge * u * u, a = v * 2f * Mathf.PI;
                    float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                    return new Vector3(x, Height(x, z), z);
                }, (u, v) =>
                {
                    float r = Edge * u * u;
                    var c = Color.Lerp(grass, far, Mathf.InverseLerp(12f, 60f, r));
                    // A lighter, worn spot where the creature stands.
                    c = Color.Lerp(Rgb(0.76f, 0.54f, 0.84f), c, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 3.4f, r)));
                    return Ink.Paint(c * (0.97f + 0.05f * Mathf.Sin(v * 40f + u * 30f)), 0f);
                });
            });

            Add(root, "plants", painted, true, s =>
            {
                var rnd = new System.Random(5);
                float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
                Vector3 Spot(float from, float to)
                {
                    float a = R(0f, 2f * Mathf.PI), r = R(from, to);
                    float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                    return new Vector3(x, Height(x, z), z);
                }
                var bark = Rgb(0.5f, 0.36f, 0.27f);
                var leaves = new[] { Rgb(0.36f, 0.62f, 0.36f), Rgb(0.46f, 0.7f, 0.38f), Rgb(0.95f, 0.68f, 0.42f), Rgb(0.93f, 0.6f, 0.65f) };
                for (int i = 0; i < 26; i++)
                {
                    var p = Spot(19f, 52f);
                    float h = R(1.6f, 3.4f);
                    var c = leaves[rnd.Next(leaves.Length)];
                    s.Tube(new[] { p, p + new Vector3(R(-0.2f, 0.2f), h * 0.5f, 0f), p + Vector3.up * h }, new[] { 0.26f, 0.17f, 0.12f }, (k, o) => Ink.Paint(bark, 0.05f), 7, 2);
                    // A round crown: one big ball and four smaller ones tucked round it.
                    float crown = R(0.95f, 1.35f), turn = R(0f, 6f);
                    for (int b = 0; b < 5; b++)
                    {
                        float size = b == 0 ? crown : crown * R(0.55f, 0.72f), a = turn + b * 1.57f;
                        s.Ball(p + Vector3.up * (h + crown * (b == 0 ? 0.55f : b % 2 == 0 ? 0.2f : 0.5f)) + (b == 0 ? Vector3.zero : new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * crown * 0.7f), new Vector3(size, size * 0.85f, size), d => Ink.Paint(Color.Lerp(c * 0.72f, c, d.y * 0.5f + 0.5f), 0.05f), 12, 8);
                    }
                }
                for (int i = 0; i < 90; i++)
                {
                    // Tufts of grass.
                    var p = Spot(3.4f, 15f);
                    for (int b = 0; b < 4; b++)
                    {
                        var lean = new Vector3(R(-0.09f, 0.09f), R(0.12f, 0.26f), R(-0.09f, 0.09f));
                        s.Tube(new[] { p, p + lean * 0.6f, p + lean + new Vector3(lean.x, 0f, lean.z) * 0.6f }, new[] { 0.016f, 0.012f, 0.002f }, (k, o) => Ink.Paint(Color.Lerp(Rgb(0.52f, 0.28f, 0.64f), Rgb(0.82f, 0.56f, 0.92f), k), 0.05f), 5, 1);
                    }
                }
                var petals = new[] { Rgb(1f, 0.98f, 0.92f), Rgb(1f, 0.78f, 0.3f), Rgb(0.96f, 0.5f, 0.45f), Rgb(0.68f, 0.56f, 0.92f) };
                for (int i = 0; i < 46; i++)
                {
                    var p = Spot(3.2f, 13f);
                    var c = petals[rnd.Next(petals.Length)];
                    var top = p + new Vector3(R(-0.03f, 0.03f), R(0.14f, 0.26f), 0f);
                    s.Tube(new[] { p, Vector3.Lerp(p, top, 0.5f), top }, new[] { 0.009f, 0.008f, 0.007f }, (k, o) => Ink.Paint(Rgb(0.4f, 0.6f, 0.3f), 0f), 5, 1);
                    for (int b = 0; b < 5; b++)
                    {
                        float a = b * 72f * Mathf.Deg2Rad;
                        s.Ball(top + new Vector3(Mathf.Sin(a) * 0.035f, 0f, Mathf.Cos(a) * 0.035f), new Vector3(0.026f, 0.012f, 0.026f), Ink.Paint(c, 0.1f), 7, 5);
                    }
                    s.Ball(top + Vector3.up * 0.007f, 0.018f, Ink.Paint(Rgb(0.95f, 0.72f, 0.2f), 0.1f), 7, 5);
                }
                for (int i = 0; i < 12; i++)
                {
                    float size = R(0.12f, 0.4f);
                    s.Ball(Spot(4.5f, 16f), new Vector3(size * 1.3f, size * 0.8f, size), d => Ink.Paint(Color.Lerp(Rgb(0.55f, 0.55f, 0.56f), Rgb(0.78f, 0.77f, 0.73f), d.y), 0.1f), 9, 6);
                }
            });
            return root;
        }

        static void Add(Transform root, string name, Material mat, bool shadows, System.Action<Sculpt> build)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = Sculpt.Cached("meadow " + name, build);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}

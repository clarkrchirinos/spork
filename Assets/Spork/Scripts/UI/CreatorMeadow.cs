using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.FishStage;
using UnityEngine;
using UnityEngine.Rendering;
using Ink = Spork.Creature.Sculpt.Ink;

namespace Spork.UI
{
    /// The little meadow the creature stands in while it is being made: flat grass in the middle, soft hills, leafy trees and
    /// flowers round it, and a sky with a few clouds.
    public static class CreatorMeadow
    {
        /// The grass is flat this far out from the middle.
        public const float Flat = 7f;
        const float Edge = 70f;
        /// Blades of grass, from where on they stand (nothing hides the feet), and how far out.
        public const int Blades = 60000;
        public const float GrassFrom = 1.5f, GrassTo = 30f;
        public const int Trees = 26;

        static float Height(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Flat, 46f, r));
            return k * (4.5f + 3.2f * Mathf.Sin(x * 0.11f + 1f) + 2.6f * Mathf.Cos(z * 0.13f + x * 0.05f));
        }

        // The whole place is a little dimmer than real daylight, so it is easy on the eyes.
        const float Dim = 0.68f;
        static Color Rgb(float r, float g, float b) => new Color(r * Dim, g * Dim, b * Dim, 1f);
        /// A colour, and how much the spot moves in the wind.
        static Ink Own(Color c, float sway = 0f) { var l = c.linear; return new Ink { paint = new Color(l.r, l.g, l.b, sway) }; }

        public static Transform Build(Transform parent, Material skin)
        {
            var root = new GameObject("meadow").transform;
            root.SetParent(parent, false);
            var grows = Sea.Look("Meadow");
            var ground = new Material(grows) { name = "meadow ground" };
            ground.SetFloat("_Ground", 1f);
            var sky = new Material(Sea.Look("MeadowSky")) { name = "meadow sky" };
            sky.SetColor("_Low", Rgb(0.95f, 0.94f, 0.88f));
            sky.SetColor("_Mid", Rgb(0.62f, 0.85f, 0.95f));
            sky.SetColor("_High", Rgb(0.34f, 0.62f, 0.88f));
            sky.SetColor("_Cloud", Rgb(1.08f, 1.06f, 1.04f));
            sky.SetColor("_Belly", Rgb(0.72f, 0.8f, 0.92f));
            Add(root, "sky", sky, false, Sculpt.Cached("meadow sky", s => { s.Ball(Vector3.zero, Vector3.one * 110f, Own(Color.white), 40, 40); s.Flip(); }));

            // Purple, like all the grass on this planet.
            Color grass = Rgb(0.92f, 0.62f, 1.02f), far = Rgb(0.8f, 0.6f, 1.02f), bare = Rgb(1.06f, 0.84f, 1.12f);
            Add(root, "grass", ground, false, Sculpt.Cached("meadow grass", s =>
            {
                const int rings = 60, sides = 110;
                s.Patch(rings, sides, (u, v) =>
                {
                    float r = Edge * u * u, a = v * 2f * Mathf.PI;
                    float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                    return new Vector3(x, Height(x, z), z);
                }, (u, v) =>
                {
                    float r = Edge * u * u, a = v * 2f * Mathf.PI;
                    // A lighter, worn spot where the creature stands, with an uneven edge.
                    float worn = r + 0.35f * Mathf.Sin(a * 5f) + 0.2f * Mathf.Sin(a * 11f + 1f);
                    return Own(Color.Lerp(bare, Color.Lerp(grass, far, Mathf.InverseLerp(12f, 60f, r)), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 3.6f, worn))));
                });
            }));
            Add(root, "blades", grows, false, MeshKit.CachedMesh("meadow blades", () => Lawn(grass, far)));
            Add(root, "trees", grows, true, MeshKit.CachedMesh("meadow trees", Wood));
            Add(root, "plants", grows, true, Sculpt.Cached("meadow plants", Plants));
            return root;
        }

        static Vector3 Spot(System.Random rnd, float from, float to)
        {
            float a = (float)rnd.NextDouble() * 2f * Mathf.PI, r = from + (float)rnd.NextDouble() * (to - from);
            float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
            return new Vector3(x, Height(x, z), z);
        }

        /// The grass itself: short by the creature's feet, longer further out, thinner far off.
        static Mesh Lawn(Color near, Color far)
        {
            var rnd = new System.Random(17);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var at = new Vector3[Blades * 5];
            var up = new Vector3[Blades * 5];
            var ink = new Color[Blades * 5];
            var tris = new int[Blades * 9];
            for (int i = 0; i < Blades; i++)
            {
                float k = (float)rnd.NextDouble(), r = Mathf.Lerp(GrassFrom, GrassTo, Mathf.Pow(k, 1.35f)), a = R(0f, 6.2832f), turn = R(0f, 6.2832f);
                // (It gets thinner towards the worn spot, with an uneven edge.)
                if (r < 2.4f + 0.45f * Mathf.Sin(a * 5f) + 0.25f * Mathf.Sin(a * 11f + 1f) + R(-0.6f, 0.4f)) r = R(3.2f, 14f);
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r, patch = 0.6f + 0.8f * Mathf.PerlinNoise(x * 0.4f + 40f, z * 0.4f + 40f);
                float tall = Mathf.Lerp(0.06f, 0.3f, Mathf.InverseLerp(GrassFrom, 8f, r)) * R(0.6f, 1.25f) * patch;
                float wide = Mathf.Lerp(0.009f, 0.045f, Mathf.InverseLerp(GrassFrom, 24f, r)) * R(0.8f, 1.3f);
                var p = new Vector3(x, Height(x, z) - 0.01f, z);
                var side = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * wide;
                var lean = new Vector3(-side.z, 0f, side.x).normalized * tall * R(0.1f, 0.55f);
                var c = Color.Lerp(near, far, Mathf.InverseLerp(12f, 60f, r)) * R(0.9f, 1.1f);
                if (rnd.Next(9) == 0) c = Color.Lerp(c, Rgb(1.1f, 0.8f, 1.05f), 0.5f);
                int v = i * 5, t = i * 9;
                at[v] = p - side; at[v + 1] = p + side;
                var mid = p + Vector3.up * tall * 0.55f + lean * 0.35f;
                at[v + 2] = mid - side * 0.75f; at[v + 3] = mid + side * 0.75f;
                at[v + 4] = p + Vector3.up * tall + lean;
                // (The foot doesn't sway, but it is as thin as the rest.)
                Color low = (c * 0.8f).linear, half = (c * 0.98f).linear, tip = (c * 1.12f).linear;
                low.a = 0.003f; half.a = tall * 0.35f; tip.a = tall;
                ink[v] = ink[v + 1] = low; ink[v + 2] = ink[v + 3] = half; ink[v + 4] = tip;
                for (int j = 0; j < 5; j++) up[v + j] = Vector3.up;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
                tris[t + 6] = v + 2; tris[t + 7] = v + 4; tris[t + 8] = v + 3;
            }
            var mesh = new Mesh { name = "meadow blades", indexFormat = IndexFormat.UInt32, vertices = at, normals = up, colors = ink, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Wood()
        {
            var rnd = new System.Random(5);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var leaves = new[] { Rgb(0.56f, 0.92f, 0.58f), Rgb(0.76f, 1.02f, 0.58f), Rgb(1.25f, 0.9f, 0.55f), Rgb(1.25f, 0.8f, 0.92f) };
            var parts = new List<CombineInstance>();
            var stand = new List<Vector3>();
            for (int tries = 0; stand.Count < Trees && tries < 400; tries++)
            {
                var p = Spot(rnd, 19f, 52f);
                if (stand.Exists(o => (o - p).sqrMagnitude < 25f)) continue;
                stand.Add(p);
                int k = stand.Count % leaves.Length;
                parts.Add(new CombineInstance
                {
                    mesh = BeachTrees.Tree("meadow tree" + k, k, leaves[k], Rgb(1f, 0.74f, 0.58f)),
                    transform = Matrix4x4.TRS(p - Vector3.up * 0.1f, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one * R(0.75f, 1.15f))
                });
            }
            var mesh = new Mesh { name = "meadow trees", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            return mesh;
        }

        /// Flowers, bushes of long leaves, and stones.
        static void Plants(Sculpt s)
        {
            var rnd = new System.Random(6);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            for (int i = 0; i < 60; i++)
            {
                var p = Spot(rnd, 5f, 20f);
                int n = rnd.Next(5, 9);
                float size = R(0.22f, 0.5f), turn = R(0f, 6f);
                for (int b = 0; b < n; b++)
                {
                    float a = turn + b * 6.2832f / n;
                    var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    var across = new Vector3(way.z, 0f, -way.x);
                    float l = size * R(0.8f, 1.15f), w = l * 0.13f;
                    s.Patch(4, 2, (u, v) => p + way * l * 0.6f * u + Vector3.up * l * (u - 0.45f * u * u) * 1.2f + across * (v - 0.5f) * 2f * w * Mathf.Sin(Mathf.Min(u + 0.12f, 1f) * 3.05f) + Vector3.up * Mathf.Abs(v - 0.5f) * w,
                        (u, v) => Own(Color.Lerp(Rgb(0.5f, 0.28f, 0.64f), Rgb(1f, 0.68f, 1.08f), u), u * u * size * 0.4f));
                }
            }
            var petals = new[] { Rgb(1.1f, 1.08f, 1.02f), Rgb(1.1f, 0.84f, 0.32f), Rgb(1.05f, 0.54f, 0.48f), Rgb(0.76f, 0.64f, 1.05f) };
            for (int i = 0; i < 70; i++)
            {
                var p = Spot(rnd, 3.2f, 14f);
                var c = petals[rnd.Next(petals.Length)];
                float high = R(0.16f, 0.32f), size = R(0.8f, 1.25f), turn = R(0f, 6f);
                var top = p + new Vector3(R(-0.03f, 0.03f), high, 0f);
                s.Tube(new[] { p, Vector3.Lerp(p, top, 0.5f), top }, new[] { 0.009f, 0.008f, 0.007f }, (k, o) => Own(Rgb(0.36f, 0.56f, 0.3f), k * high), 5, 1);
                // Petals: long rounds, a little cupped.
                for (int b = 0; b < 6; b++)
                {
                    float a = turn + b * 60f * Mathf.Deg2Rad;
                    var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    var across = new Vector3(way.z, 0f, -way.x);
                    s.Patch(3, 2, (u, v) => top + (way * (0.012f + 0.06f * u) + Vector3.up * 0.026f * u * u + across * (v - 0.5f) * 0.045f * Mathf.Sin((0.18f + 0.72f * u) * 3.14159f)) * size, (u, v) => Own(c * Mathf.Lerp(0.72f, 1f, u), high));
                }
                s.Ball(top + Vector3.up * 0.007f, 0.016f * size, Own(Rgb(0.95f, 0.72f, 0.2f), high), 8, 5);
            }
            for (int i = 0; i < 14; i++)
            {
                float size = R(0.12f, 0.42f), own = R(0f, 50f), flat = R(0.65f, 0.95f);
                var p = Spot(rnd, 4.5f, 17f) + Vector3.up * size * 0.2f;
                // Uneven, with moss on top.
                float Lump(Vector3 d) => 0.78f + 0.5f * Mathf.PerlinNoise(d.x * 1.7f + own + 9f, d.z * 1.7f + d.y * 1.3f + own) + 0.14f * Mathf.PerlinNoise(d.x * 5f + own, d.y * 5f + d.z * 4f + 20f);
                Vector3 Way(float u, float v) { float a = v * 6.2832f, b = u * 3.14159f; return new Vector3(Mathf.Sin(b) * Mathf.Sin(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Cos(a)); }
                s.Patch(14, 20, (u, v) => { var d = Way(u, v % 1f); return p + Vector3.Scale(d, new Vector3(1.3f, flat, 1f)) * size * Lump(d); },
                    (u, v) =>
                    {
                        var d = Way(u, v % 1f);
                        var stone = Color.Lerp(Rgb(0.66f, 0.63f, 0.74f), Rgb(1.15f, 1.12f, 1.1f), Mathf.Clamp01(d.y * 0.5f + 0.35f + (Lump(d) - 1f) * 0.8f));
                        return Own(Color.Lerp(stone, Rgb(0.9f, 0.72f, 1.02f), Mathf.SmoothStep(0f, 0.7f, Mathf.InverseLerp(0.72f, 1f, d.y + (Lump(d) - 1f) * 0.6f))));
                    });
            }
        }

        static void Add(Transform root, string name, Material mat, bool shadows, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}

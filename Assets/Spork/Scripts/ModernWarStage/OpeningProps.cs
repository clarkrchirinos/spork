using Spork.Cell;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The things of the opening: the chief's workbench and what is made on it, and the lookout's bell. (All built once, for the few
    /// seconds they are seen.)
    public static class OpeningProps
    {
        static readonly Color Oak = new Color(0.62f, 0.42f, 0.25f), Pale = new Color(0.78f, 0.58f, 0.37f), Dark = new Color(0.34f, 0.21f, 0.14f), Iron = new Color(0.4f, 0.4f, 0.44f),
            Brass = new Color(0.95f, 0.7f, 0.28f), Copper = new Color(0.9f, 0.5f, 0.29f), Stone = new Color(0.5f, 0.46f, 0.45f), Rope = new Color(0.8f, 0.68f, 0.48f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static Transform Show(Transform parent, string name, Vector3 at, System.Action<Works> draw)
        {
            var w = new Works();
            draw(w);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = w.Build(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            return go.transform;
        }

        /// Gives back the meshes of all of these.
        public static void Clear(Transform root)
        {
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && f.sharedMesh.name.StartsWith("opening ")) CellAssets.Kill(f.sharedMesh);
        }

        /// How high the bench is, how wide and how deep its top.
        public const float BenchHigh = 0.62f, BenchWide = 2.3f, BenchDeep = 0.92f;

        /// A heavy bench of planks with tools on it.
        public static Transform Bench(Transform parent, Color colour) => Show(parent, "opening bench", Vector3.zero, w =>
        {
            for (int i = 0; i < 5; i++)
            {
                float z = (i - 2f) * BenchDeep / 5f;
                w.Of(Craft.Kind.Wood, Color.Lerp(Oak, Pale, i * 3 % 5 * 0.16f)).Box(V(i % 2 * 0.03f - 0.015f, BenchHigh - 0.07f, z), BenchWide, 0.07f, BenchDeep / 5f - 0.008f);
            }
            w.Of(Craft.Kind.Wood, Dark);
            foreach (float x in new[] { -0.95f, 0.95f })
            {
                foreach (float z in new[] { -0.32f, 0.32f }) w.Rod(V(x * 1.03f, 0f, z * 1.12f), V(x, BenchHigh - 0.06f, z), 0.055f, 0.05f, 10);
                w.Rod(V(x, 0.2f, -0.34f), V(x, 0.2f, 0.34f), 0.035f, -1f, 8);
            }
            w.Rod(V(-0.96f, 0.2f, 0f), V(0.96f, 0.2f, 0f), 0.035f, -1f, 8);
            // A cloth in your colour hangs over the front edge.
            w.Of(Craft.Kind.Cloth, colour).Skin(24, 6, (u, v) => { float x = Mathf.Lerp(-0.34f, 0.34f, u), y = Mathf.Lerp(0.004f, -0.3f - 0.05f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)), v); return V(x, BenchHigh + y, BenchDeep * 0.5f + 0.012f + 0.012f * Mathf.Sin(u * 19f) * v); }, v => V(0f, BenchHigh + Mathf.Lerp(0f, -0.35f, v), 0f));
            // A hammer, a box of pegs, a drawing, and a jar of brushes.
            w.Of(Craft.Kind.Wood, Pale).Rod(V(-0.98f, BenchHigh + 0.03f, 0.2f), V(-0.72f, BenchHigh + 0.03f, 0.31f), 0.018f, 0.021f, 8);
            w.Of(Craft.Kind.Iron, Iron).Box(V(-0.72f, BenchHigh, 0.31f), 0.07f, 0.075f, 0.15f, 67f);
            w.Of(Craft.Kind.Wood, Oak).Box(V(-0.92f, BenchHigh, -0.24f), 0.26f, 0.09f, 0.19f, 12f);
            for (int i = 0; i < 9; i++) w.Of(Craft.Kind.Iron, Brass).Rod(V(-1f + i % 3 * 0.07f, BenchHigh + 0.07f, -0.29f + i / 3 * 0.05f), V(-0.99f + i % 3 * 0.07f, BenchHigh + 0.125f, -0.29f + i / 3 * 0.05f), 0.014f, 0.02f, 7);
            w.Of(Craft.Kind.Cloth, new Color(0.95f, 0.89f, 0.75f)).Box(V(0.78f, BenchHigh, 0.21f), 0.4f, 0.006f, 0.28f, -14f);
            w.Of(Craft.Kind.Painted, new Color(0.38f, 0.26f, 0.2f));
            var turn = Quaternion.Euler(0f, -14f, 0f);
            Vector3 On(float x, float z) => V(0.78f, BenchHigh + 0.008f, 0.21f) + turn * V(x, 0f, z);
            // (The little cart is drawn on it.)
            for (int k = 0; k < 2; k++) for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f, b = a + Mathf.PI / 6f, x = k == 0 ? -0.08f : 0.08f; w.Rod(On(x + Mathf.Cos(a) * 0.045f, 0.045f + Mathf.Sin(a) * 0.045f), On(x + Mathf.Cos(b) * 0.045f, 0.045f + Mathf.Sin(b) * 0.045f), 0.004f, -1f, 4); }
            foreach (var (a, b) in new[] { (On(-0.14f, 0f), On(0.14f, 0f)), (On(0.14f, 0f), On(0.11f, -0.08f)), (On(0.11f, -0.08f), On(-0.12f, -0.08f)), (On(-0.12f, -0.08f), On(-0.14f, 0f)) }) w.Rod(a, b, 0.004f, -1f, 4);
            w.Of(Craft.Kind.Stone, new Color(0.7f, 0.42f, 0.3f)).Round(V(0.98f, BenchHigh, -0.27f), 16, (0f, 0.055f), (0.03f, 0.075f), (0.12f, 0.06f), (0.15f, 0.068f));
            for (int i = 0; i < 4; i++) { float a = i * 1.7f; w.Of(Craft.Kind.Wood, Pale).Rod(V(0.98f, BenchHigh + 0.05f, -0.27f), V(0.98f + 0.05f * Mathf.Cos(a), BenchHigh + 0.3f, -0.27f + 0.05f * Mathf.Sin(a)), 0.009f, -1f, 6); w.Of(Craft.Kind.Cloth, i % 2 == 0 ? colour : Copper).Ball(V(0.98f + 0.052f * Mathf.Cos(a), BenchHigh + 0.32f, -0.27f + 0.052f * Mathf.Sin(a)), V(0.016f, 0.035f, 0.016f), 8, 6); }
        });

        public const float WheelBig = 0.3f;
        public const int Spokes = 8;

        /// The rim and the hub of a wheel that turns about z; each spoke for itself, from the hub outward along y.
        public static (Transform wheel, Transform[] spokes) Wheel(Transform parent, Color colour)
        {
            var root = new GameObject("opening wheel").transform;
            root.SetParent(parent, false);
            const float r = WheelBig;
            Show(root, "opening rim", Vector3.zero, w =>
            {
                // (A ring of bent boards, with an iron band round it.)
                Vector3 On(float a, float far, float z) => V(Mathf.Cos(a) * far, Mathf.Sin(a) * far, z);
                for (int i = 0; i < 8; i++)
                {
                    float a0 = i * Mathf.PI / 4f + 0.012f, a1 = (i + 1) * Mathf.PI / 4f - 0.012f;
                    w.Of(Craft.Kind.Wood, i % 2 == 0 ? Pale : Color.Lerp(Pale, Oak, 0.45f));
                    w.Skin(8, 4, (u, v) => { float a = Mathf.Lerp(a0, a1, u), k = v * 4f; var (far, z) = k < 1f ? (Mathf.Lerp(r * 0.78f, r * 0.96f, k), 0.045f) : k < 2f ? (r * 0.96f, Mathf.Lerp(0.045f, -0.045f, k - 1f)) : k < 3f ? (Mathf.Lerp(r * 0.96f, r * 0.78f, k - 2f), -0.045f) : (r * 0.78f, Mathf.Lerp(-0.045f, 0.045f, k - 3f)); return On(a, far, z); },
                        v => On((a0 + a1) * 0.5f, r * 0.87f, 0f));
                }
                w.Of(Craft.Kind.Iron, Iron).Skin(48, 1, (u, v) => On(u * Mathf.PI * 2f, r, Mathf.Lerp(-0.052f, 0.052f, v)), v => Vector3.zero);
                foreach (float s in new[] { -1f, 1f }) w.Skin(48, 1, (u, v) => On(u * Mathf.PI * 2f, Mathf.Lerp(r * 0.94f, r, v), s * 0.052f), v => V(0f, 0f, 0f));
                w.at = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f));
                w.Of(Craft.Kind.Wood, colour).Round(V(0f, -0.07f, 0f), 18, (0f, 0f), (0f, 0.055f), (0.02f, 0.066f), (0.12f, 0.066f), (0.14f, 0.055f), (0.14f, 0f));
                w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.095f, 0f), 14, (0f, 0f), (0f, 0.026f), (0.19f, 0.026f), (0.19f, 0f));
                w.at = Matrix4x4.identity;
            });
            var spokes = new Transform[Spokes];
            for (int i = 0; i < Spokes; i++)
            {
                spokes[i] = Show(root, "opening spoke", Vector3.zero, w => w.Of(Craft.Kind.Wood, Color.Lerp(Pale, Color.white, 0.12f)).Rod(V(0f, 0.05f, 0f), V(0f, r * 0.8f, 0f), 0.022f, 0.017f, 10));
                spokes[i].localRotation = Quaternion.Euler(0f, 0f, -i * 360f / Spokes);
            }
            return (root, spokes);
        }

        /// Two posts that hold the wheel while it is made.
        public static Transform Stand(Transform parent) => Show(parent, "opening stand", Vector3.zero, w =>
        {
            w.Of(Craft.Kind.Wood, Oak).Box(V(0f, 0f, 0f), 0.3f, 0.035f, 0.34f);
            foreach (float z in new[] { -0.12f, 0.12f }) w.Of(Craft.Kind.Wood, Oak).Rod(V(0f, 0.02f, z), V(0f, WheelBig + 0.1f, z), 0.024f, 0.02f, 9);
        });

        /// A round kettle on three legs, with a long spout; its lid is a thing of its own. Gives back where the steam comes out.
        public static (Transform kettle, Transform lid, Vector3 spout) Kettle(Transform parent)
        {
            var root = Show(parent, "opening kettle", Vector3.zero, w =>
            {
                for (int i = 0; i < 3; i++) { var d = Quaternion.Euler(0f, i * 120f + 30f, 0f) * Vector3.forward; w.Of(Craft.Kind.Iron, Iron).Rod(d * 0.21f, d * 0.13f + Vector3.up * 0.17f, 0.014f, 0.017f, 8); }
                w.Of(Craft.Kind.Iron, Iron).Round(V(0f, 0.145f, 0f), 26, (0f, 0.15f), (0.02f, 0.16f), (0.02f, 0.12f));
                w.Of(Craft.Kind.Iron, Copper).Round(V(0f, 0.16f, 0f), 30, (0f, 0.1f), (0.02f, 0.15f), (0.08f, 0.2f), (0.15f, 0.205f), (0.22f, 0.17f), (0.27f, 0.11f), (0.285f, 0.1f));
                w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 0.27f, 0f), 30, (0f, 0.203f), (0.004f, 0.212f), (0.022f, 0.21f), (0.026f, 0.2f));
                // The spout goes up in a bend, and is narrow at its end.
                w.Of(Craft.Kind.Iron, Copper);
                Vector3 S(float t) => V(0.17f + 0.2f * t, 0.25f + 0.2f * t * t + 0.05f * t, 0f);
                for (int i = 0; i < 9; i++) w.Rod(S(i / 9f), S((i + 1.15f) / 9f), Mathf.Lerp(0.05f, 0.022f, i / 9f), Mathf.Lerp(0.05f, 0.022f, (i + 1) / 9f), 12);
                w.Of(Craft.Kind.Iron, Brass).Rod(S(0.97f), S(1.1f), 0.03f, 0.027f, 12);
                // Its handle.
                w.Of(Craft.Kind.Wood, Dark);
                Vector3 H(float t) { float a = Mathf.Lerp(0.18f, 0.82f, t) * Mathf.PI; return V(Mathf.Cos(a) * 0.17f, 0.34f + Mathf.Sin(a) * 0.26f, 0f); }
                for (int i = 0; i < 10; i++) w.Rod(H(i / 10f), H((i + 1.1f) / 10f), 0.016f, -1f, 8);
            });
            var lid = Show(root, "opening lid", V(0f, 0.44f, 0f), w =>
            {
                w.Of(Craft.Kind.Iron, Copper).Round(Vector3.zero, 24, (0f, 0.108f), (0.012f, 0.108f), (0.035f, 0.07f), (0.045f, 0f));
                w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 0.058f, 0f), Vector3.one * 0.024f, 12, 8);
            });
            return (root, lid, V(0.4f, 0.53f, 0f));
        }

        /// A bell between two posts, at the edge of the land. (It swings about x.)
        public static (Transform frame, Transform bell) Bell(Transform parent, Color colour)
        {
            var root = Show(parent, "opening bell frame", Vector3.zero, w =>
            {
                foreach (float x in new[] { -0.75f, 0.75f })
                {
                    w.Of(Craft.Kind.Wood, Dark).Rod(V(x, -0.6f, 0f), V(x, 2.75f, 0f), 0.1f, 0.085f, 10);
                    w.Of(Craft.Kind.Cloth, Rope).Round(V(x, 2.32f, 0f), 12, (0f, 0.1f), (0.02f, 0.115f), (0.16f, 0.112f), (0.18f, 0.095f));
                    w.Of(Craft.Kind.Iron, Brass).Ball(V(x, 2.8f, 0f), Vector3.one * 0.11f, 14, 9);
                    w.Of(Craft.Kind.Stone, Stone);
                    for (int i = 0; i < 6; i++) { float a = i * 1.05f; w.Ball(V(x + Mathf.Cos(a) * 0.2f, 0.02f, Mathf.Sin(a) * 0.2f), V(0.13f, 0.11f, 0.12f), 8, 6); }
                }
                w.Of(Craft.Kind.Wood, Oak).Rod(V(-1.02f, 2.42f, 0f), V(1.02f, 2.42f, 0f), 0.085f, -1f, 10);
                // A little roof, and a cloth on each side of it.
                w.Of(Works.Tiles, colour).Gable(V(0f, 2.62f, 0f), 0.95f, 0.42f, 2.2f, 90f);
            });
            var bell = Show(root, "opening bell", V(0f, 2.36f, 0f), w =>
            {
                w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.72f, 0f), 30, (0f, 0.36f), (0.03f, 0.37f), (0.1f, 0.3f), (0.32f, 0.23f), (0.5f, 0.2f), (0.6f, 0.13f), (0.64f, 0f));
                w.Of(Craft.Kind.Iron, Copper).Round(V(0f, -0.6f, 0f), 30, (0f, 0.292f), (0.004f, 0.3f), (0.03f, 0.29f), (0.034f, 0.27f));
                w.Of(Craft.Kind.Iron, Iron).Ball(V(0f, -0.76f, 0f), Vector3.one * 0.075f, 12, 8);
                w.Of(Craft.Kind.Cloth, Rope).Rod(V(0f, -0.8f, 0f), V(0f, -1.3f, 0f), 0.018f, -1f, 7);
            });
            return (root, bell);
        }
    }
}

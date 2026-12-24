using System;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;
using static Spork.TribeStage.StrangerHuts;

namespace Spork.TribeStage
{
    /// The three huts for work, each with its own shape, and the things that lie at them once they have been thought of.
    /// (The way in is at the front, z > 0.)
    public static class WorkHuts
    {
        internal static readonly Color Straw = new Color(0.9f, 0.7f, 0.36f), DarkStraw = new Color(0.68f, 0.48f, 0.24f), Leaf = new Color(0.36f, 0.66f, 0.42f), PaleLeaf = new Color(0.52f, 0.76f, 0.42f),
            Fruit = new Color(0.9f, 0.24f, 0.2f), Baked = new Color(0.8f, 0.38f, 0.16f), Bone = new Color(0.97f, 0.93f, 0.82f), Skin = new Color(0.85f, 0.6f, 0.36f), DarkSkin = new Color(0.58f, 0.36f, 0.22f),
            Plank = new Color(0.66f, 0.47f, 0.33f), Board = new Color(0.45f, 0.5f, 0.52f), DarkBoard = new Color(0.36f, 0.41f, 0.45f), Net = new Color(0.88f, 0.84f, 0.7f), Fish = new Color(1f, 0.6f, 0.25f);

        public static bool Is(BuildingKind k) => k == BuildingKind.Gathering || k == BuildingKind.Hunting || k == BuildingKind.Fishing;

        /// The job members get at it.
        public static Job JobOf(BuildingKind k) => k == BuildingKind.Gathering ? Job.Gatherer : k == BuildingKind.Hunting ? Job.Hunter : Job.Fisher;

        public static void Model(BuildingKind kind, Transform root, Color colour)
        {
            if (kind == BuildingKind.Gathering) GatheringHut(root, colour);
            else if (kind == BuildingKind.Hunting) HuntingHut(root, colour);
            else FishingHut(root, colour);
        }

        /// One huge woven basket, with a roof of big leaves and a fruit on top.
        static void GatheringHut(Transform root, Color colour)
        {
            const string key = "gathering hut";
            void Piece(string name, Color c, Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached(key + " " + name, build), CellAssets.part, c);
            float Wide(float y) => 1.42f + 0.24f * y;
            // Woven: every band goes over one stake and under the next.
            void Bands(MeshKit.Builder b, int first)
            {
                for (int k = first; k < 9; k += 2)
                {
                    float y = 0.06f + k * 0.2f;
                    Bent(b, 48, 0.115f, t => Round(t * Whole, Wide(y) + 0.055f * Mathf.Sin(t * Whole * 12f + (k / 2 % 2) * Mathf.PI), y));
                }
            }
            Piece("wall", DarkStraw, b => Sheet(b, 24, 1, (u, v) => Round(u * Whole, Wide(v * 1.8f) - 0.05f, Mathf.Lerp(-0.4f, 1.8f, v))));
            Piece("light bands", Straw, b => Bands(b, 0));
            Piece("dark bands", DarkStraw, b => Bands(b, 1));
            Piece("rim", colour, b => { foreach (float y in new[] { 1.86f, 0.86f }) Bent(b, 28, y > 1f ? 0.14f : 0.12f, t => Round(t * Whole, Wide(y) + (y > 1f ? 0.04f : 0.07f), y)); });
            // Leaves, each with a fold down its middle, in two rings.
            void Leaves(MeshKit.Builder b, int n, float turn, float low, float high, float reach)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = (i + turn) * Whole / n;
                    Vector3 along = Round(a, 1f, 0f), side = Round(a + Mathf.PI * 0.5f, 1f, 0f);
                    Sheet(b, 2, 7, (u, v) =>
                    {
                        float w = reach * 0.42f * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Lerp(0.07f, 1f, 1f - v), 0.75f));
                        float r = Mathf.Lerp(reach, 0.1f, v), y = Mathf.Lerp(low, high, 1f - Mathf.Pow(1f - v, 1.8f));
                        return along * r + side * ((u * 2f - 1f) * w) + Vector3.up * (y - (u == 0.5f ? 0f : 0.13f));
                    });
                }
            }
            Piece("low leaves", Leaf, b => Leaves(b, 9, 0f, 1.62f, 3f, 2.5f));
            Piece("high leaves", PaleLeaf, b => Leaves(b, 7, 0.5f, 2.2f, 3.2f, 1.75f));
            if (!TribeDiet.Plants)
            {
                // (Meat eaters gather shells: a big one stands on top.)
                var shell = new GameObject("shell").transform;
                shell.SetParent(root, false);
                shell.localPosition = new Vector3(0f, 3.62f, 0f);
                shell.localRotation = Quaternion.Euler(-74f, 0f, 0f);
                shell.localScale = Vector3.one * 1.9f;
                Village.Piece(shell, "top shell", Worksites.ShellMesh, CellAssets.part, Worksites.ShellColors[1]);
            }
            else Piece("fruit", Fruit, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 3.42f, 0f), Vector3.zero, new Vector3(0.4f, 0.38f, 0.4f)), 14, 9));
            if (TribeDiet.Plants) Piece("stalk", Island.Bark, b => Stick(b, new Vector3(0f, 3.75f, 0f), new Vector3(0.1f, 4.1f, 0f), 0.06f, 0.04f));
            Door(root, key, b => Sheet(b, 6, 4, (u, v) => { float y = v * 1.42f; return Round(Front + (u * 2f - 1f) * 0.36f * Mathf.Sqrt(1f - v * v * 0.92f), Wide(y) + 0.19f, y); }), 0.72f, 2.75f);
        }

        /// A long tent of hides over crossed poles, with two big horns over the way in.
        static void HuntingHut(Transform root, Color colour)
        {
            const string key = "hunting hut";
            void Piece(string name, Color c, Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached(key + " " + name, build), CellAssets.part, c);
            const float back = -1.75f, front = 1.55f, top = 2.75f, wide = 1.75f;
            // One side of the tent (s: -1 or 1), u from back to front, v from the ground to the ridge; it hangs in a little.
            Vector3 Side(float s, float u, float v, float off) => new Vector3(s * (Mathf.Lerp(wide, 0.05f, v) - 0.2f * Mathf.Sin(v * Mathf.PI) * (0.6f + 0.4f * Mathf.Cos(u * 12.6f)) + off), Mathf.Lerp(-0.3f, top, v) - 0.16f * Mathf.Sin(u * Mathf.PI) * v + off * 0.6f, Mathf.Lerp(back, front, u));
            Piece("hides", Skin, b =>
            {
                foreach (float s in new[] { -1f, 1f }) Sheet(b, 12, 6, (u, v) => Side(s, u, v, 0f));
                // The back is closed.
                Sheet(b, 6, 5, (u, v) => new Vector3((u * 2f - 1f) * Mathf.Lerp(wide, 0.05f, v), Mathf.Lerp(-0.3f, top, v), back + 0.03f));
            });
            // Patches, sewn on.
            Piece("patches", DarkSkin, b =>
            {
                foreach (var (s, u, v, r) in new[] { (1f, 0.3f, 0.35f, 0.17f), (1f, 0.72f, 0.6f, 0.12f), (-1f, 0.55f, 0.35f, 0.18f), (-1f, 0.2f, 0.62f, 0.11f) })
                    Sheet(b, 4, 4, (x, y) => Side(s, u + (x - 0.5f) * r * 1.5f, v + (y - 0.5f) * r * 1.9f + 0.03f * Mathf.Sin(x * 9f), 0.045f));
            });
            Piece("painted band", colour, b =>
            {
                foreach (float s in new[] { -1f, 1f }) { Sheet(b, 12, 1, (u, v) => Side(s, u, 0.14f + v * 0.1f, 0.04f)); Sheet(b, 12, 1, (u, v) => Side(s, u, 0.8f + v * 0.09f, 0.04f)); }
            });
            Piece("poles", Log, b =>
            {
                foreach (float z in new[] { back - 0.08f, front + 0.06f })
                    foreach (float s in new[] { -1f, 1f }) Stick(b, new Vector3(s * (wide + 0.08f), -0.3f, z), new Vector3(-s * 0.42f, top + 0.75f, z + 0.03f * s), 0.12f, 0.075f);
                Stick(b, new Vector3(0f, top + 0.04f, back - 0.4f), new Vector3(0f, top + 0.04f, front + 0.45f), 0.1f, 0.1f);
            });
            Piece("rope", Straw, b => { foreach (float z in new[] { back - 0.08f, front + 0.06f }) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, top + 0.06f, z), Vector3.zero, new Vector3(0.2f, 0.17f, 0.17f)), 8, 5); });
            Piece("horns", Bone, b =>
            {
                foreach (float s in new[] { -1f, 1f })
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 At(float t) => new Vector3(s * (0.1f + 0.95f * Mathf.Sin(t * 1.9f)), top + 0.2f + 1.15f * t * t + 0.1f * t, front + 0.3f + 0.25f * t);
                        float p = i / 8f, q = (i + 1f) / 8f;
                        Stick(b, At(p), At(q) + (At(q) - At(p)) * 0.05f, Mathf.Lerp(0.16f, 0.02f, p), Mathf.Lerp(0.16f, 0.02f, q));
                    }
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, top + 0.18f, front + 0.32f), Vector3.zero, new Vector3(0.24f, 0.2f, 0.18f)), 10, 6);
            });
            Piece("stones", Island.RockColor, b =>
            {
                foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 6; i++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(s * (wide + 0.12f), 0.06f, Mathf.Lerp(back, front, i / 5f)), new Vector3(0f, i * 61f, 0f), new Vector3(0.24f, 0.2f + 0.04f * (i % 3), 0.28f)), 7, 5, 0.15f, i + 3);
            });
            Door(root, key, b => Sheet(b, 4, 4, (u, v) => new Vector3((u * 2f - 1f) * Mathf.Lerp(wide - 0.28f, 0.03f, v), Mathf.Lerp(0f, top - 0.3f, v), front - 0.22f)));
        }

        /// A little house of planks on legs, under a steep roof of boards, with a big carved fish over the way in.
        static void FishingHut(Transform root, Color colour)
        {
            const string key = "fishing hut";
            void Piece(string name, Color c, Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached(key + " " + name, build), CellAssets.part, c);
            const float x0 = 1.15f, z0 = 1.2f, floor = 0.45f, eaves = 1.95f;
            Piece("legs", Log, b =>
            {
                foreach (float x in new[] { -x0, x0 }) foreach (float z in new[] { -z0, z0 }) Stick(b, new Vector3(x * 1.08f, -0.5f, z * 1.08f), new Vector3(x, eaves, z), 0.14f, 0.11f);
                // Two steps up to the way in.
                for (int i = 0; i < 2; i++) Stick(b, new Vector3(-0.6f, 0.14f + i * 0.17f, z0 + 0.62f - i * 0.26f), new Vector3(0.6f, 0.14f + i * 0.17f, z0 + 0.62f - i * 0.26f), 0.13f, 0.13f);
            });
            Piece("planks", Plank, b =>
            {
                for (int i = 0; i < 7; i++)
                {
                    float y = floor + 0.1f + i * 0.215f, crooked = 0.02f * Mathf.Sin(i * 2.3f);
                    foreach (float s in new[] { -1f, 1f }) Stick(b, new Vector3(s * (x0 + crooked), y, -z0 - 0.12f), new Vector3(s * (x0 - crooked), y, z0 + 0.12f), 0.115f, 0.115f);
                    foreach (float z in new[] { -z0, z0 }) Stick(b, new Vector3(-x0 - 0.12f, y, z + crooked), new Vector3(x0 + 0.12f, y, z - crooked), 0.115f, 0.115f);
                }
                for (int i = -5; i <= 5; i++) Stick(b, new Vector3(i * 0.23f, floor, -z0 - 0.1f), new Vector3(i * 0.23f, floor, z0 + 0.3f), 0.12f, 0.12f);
            });
            // The roof: three rows of boards on each side, bleached by the sea, one row over the other.
            const float ridge = 3.25f, over = 1.72f, long_ = 1.72f;
            Vector3 Slope(float s, float t, float z, float off) => new Vector3(s * (Mathf.Lerp(over, 0f, t) + off * 0.8f), Mathf.Lerp(eaves - 0.22f, ridge, t) + off * 0.7f, z);
            void Boards(MeshKit.Builder b, int which)
            {
                foreach (float s in new[] { -1f, 1f })
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 9; i++)
                        {
                            if ((i * 2 + row + (s > 0f ? 1 : 0)) % 3 == 0 != (which == 1)) continue;
                            float w = 2f * long_ / 9f, z = -long_ + (i + 0.5f) * w, low = row / 3f - 0.05f + 0.035f * Mathf.Sin(i * 2.9f + row * 1.7f + s), high = (row + 1f) / 3f + 0.04f;
                            Sheet(b, 1, 1, (u, v) => Slope(s, Mathf.Lerp(low, Mathf.Min(1f, high), v), z + (u - 0.5f) * w * 0.94f, Mathf.Lerp(0.1f, 0.015f, v)));
                        }
            }
            Piece("under roof", Color.Lerp(Plank, Color.black, 0.45f), b => { foreach (float s in new[] { -1f, 1f }) Sheet(b, 1, 1, (u, v) => Slope(s, v, (u * 2f - 1f) * (long_ - 0.04f), -0.02f)); });
            Piece("boards", Board, b => Boards(b, 0));
            Piece("dark boards", DarkBoard, b => Boards(b, 1));
            // The gables are planked too.
            Piece("gables", Plank, b =>
            {
                foreach (float z in new[] { -z0, z0 })
                    for (int i = 0; i < 5; i++)
                    {
                        float y = eaves + 0.02f + i * 0.215f, half = over * (1f - (y - eaves + 0.3f) / (ridge - eaves + 0.22f));
                        if (half > 0.1f) Stick(b, new Vector3(-half, y, z), new Vector3(half, y, z), 0.115f, 0.115f);
                    }
            });
            Piece("painted edge", colour, b =>
            {
                foreach (float z in new[] { -long_, long_ })
                    foreach (float s in new[] { -1f, 1f }) Stick(b, Slope(s, -0.06f, z, 0.04f), Slope(-s, 1.1f, z, 0.04f) + Vector3.up * 0.28f, 0.085f, 0.075f);
                Stick(b, new Vector3(0f, ridge + 0.04f, -long_ - 0.12f), new Vector3(0f, ridge + 0.04f, long_ + 0.12f), 0.1f, 0.1f);
            });
            // The carved fish hangs on the front gable.
            var carved = new Vector3(0f, 2.36f, long_ + 0.1f);
            Piece("carved fish", Fish, b =>
            {
                MeshKit.Sphere(b, MeshKit.TRS(carved, Vector3.zero, new Vector3(0.5f, 0.26f, 0.1f)), 14, 8);
                MeshKit.Cone(b, MeshKit.TRS(carved + new Vector3(0.36f, 0f, 0f), new Vector3(0f, 90f, 0f), new Vector3(0.3f, 1f, 1f)), 6, 0.05f, 0.4f, 0.27f);
                MeshKit.Cone(b, MeshKit.TRS(carved + new Vector3(0f, 0.16f, 0f), new Vector3(-90f, 0f, 0f), new Vector3(1f, 0.3f, 1f)), 5, 0.22f, 0.22f, 0.05f);
            });
            Piece("fish eye", Bone, b => MeshKit.Sphere(b, MeshKit.TRS(carved + new Vector3(-0.28f, 0.06f, 0.08f), Vector3.zero, new Vector3(0.065f, 0.065f, 0.04f)), 8, 5));
            // A net hangs down one side, with floats.
            Piece("net", Net, b =>
            {
                Vector3 At(float u, float v) => new Vector3(x0 + 0.3f + 0.22f * v * v, Mathf.Lerp(eaves - 0.15f, 0.35f + 0.18f * Mathf.Sin(u * 9f), v), Mathf.Lerp(-1.1f, 1.05f, u));
                for (int i = 0; i <= 8; i++) { float u = i / 8f; Bent(b, 6, 0.018f, t => At(u, t)); }
                for (int k = 0; k <= 5; k++) { float v = k / 5f; Bent(b, 8, 0.018f, t => At(t, v)); }
            });
            Piece("floats", Fruit, b => { for (int i = 0; i < 5; i++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x0 + 0.54f, 0.34f + 0.18f * Mathf.Sin(i * 2.25f), Mathf.Lerp(-1.1f, 1.05f, i / 4f)), Vector3.zero, Vector3.one * 0.12f), 8, 5); });
            Door(root, key, b => Sheet(b, 5, 4, (u, v) => new Vector3((u * 2f - 1f) * 0.48f * Mathf.Sqrt(1f - v * v * v * 0.7f), floor + 0.1f + v * 1.25f, z0 + 0.15f)));
        }

        // ---------- What is kept there ----------

        /// The things of the ideas that are known, outside where they can be seen.
        public static void Tools(BuildingKind kind, Transform root, Predicate<Idea> known)
        {
            void Piece(string name, Color c, Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("work hut " + name, build), CellAssets.part, c);
            // Something to eat on a stick over a few coals, beside the hut: meat, or fruit for plant eaters.
            void Spit(float x, float z)
            {
                Piece("spit" + (TribeDiet.Meat ? "" : " for fruit"), Log, b =>
                {
                    foreach (float s in new[] { -1f, 1f }) foreach (float t in new[] { -1f, 1f }) Stick(b, new Vector3(x + t * 0.18f, 0f, z + s * 0.62f), new Vector3(x - t * 0.06f, 0.88f, z + s * 0.62f), 0.045f, 0.035f);
                    Stick(b, new Vector3(x, 0.77f, z - 0.75f), new Vector3(x, 0.77f, z + 0.75f), 0.035f, 0.035f);
                });
                if (!TribeDiet.Meat) Piece("baked fruit", Baked, b => { for (int i = -1; i <= 1; i++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x, 0.77f, z + i * 0.33f), Vector3.zero, new Vector3(0.16f, 0.17f, 0.15f)), 9, 7); });
                else Piece("roast", new Color(0.62f, 0.25f, 0.18f), b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x, 0.77f, z), Vector3.zero, new Vector3(0.19f, 0.19f, 0.36f)), 10, 7, 0.06f, 4));
                Village.Piece(root, "cooking coals", MeshKit.Cached("work hut coals" + (TribeDiet.Meat ? "" : " for fruit"), b => { for (int i = 0; i < 7; i++) { float a = i * 2.4f, r = 0.07f * i * 0.6f; MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x + Mathf.Cos(a) * r, 0.07f, z + Mathf.Sin(a) * r), Vector3.zero, new Vector3(0.12f, 0.09f, 0.12f)), 6, 4, 0.15f, i + 1); } }), CellAssets.glow, new Color(1.5f, 0.4f, 0.08f));
            }
            if (kind == BuildingKind.Gathering)
            {
                var spots = new[] { new Vector3(-1.5f, 0f, 1.6f), new Vector3(-0.98f, 0f, 2.1f) };
                if (known(Idea.Baskets))
                {
                    Piece("baskets", Straw, b => { foreach (var p in spots) { MeshKit.Cone(b, Up(p.x, 0f, p.z), 12, 0.24f, 0.36f, 0.34f); MeshKit.Cone(b, Up(p.x, 0.34f, p.z), 12, 0.37f, 0.07f, 0.37f); } });
                    if (!TribeDiet.Plants) Piece("basket shells", Worksites.ShellColors[1], b => { foreach (var p in spots) for (int i = 0; i < 7; i++) { float a = i * 1.05f, r = i == 6 ? 0f : 0.2f; MeshKit.Cone(b, MeshKit.TRS(p + new Vector3(Mathf.Cos(a) * r, i == 6 ? 0.5f : 0.4f, Mathf.Sin(a) * r), new Vector3(-90f, i * 47f, 0f), Vector3.one), 7, 0.13f, 0.15f, 0.02f); } });
                    else Piece("basket fruit", Fruit, b => { foreach (var p in spots) for (int i = 0; i < 7; i++) { float a = i * 1.05f, r = i == 6 ? 0f : 0.2f; MeshKit.Sphere(b, MeshKit.TRS(p + new Vector3(Mathf.Cos(a) * r, i == 6 ? 0.55f : 0.44f, Mathf.Sin(a) * r), Vector3.zero, Vector3.one * 0.13f), 7, 5); } });
                }
                if (!TribeDiet.Meat && known(Idea.Cooking)) Spit(2.35f, -0.2f);
                if (known(Idea.Garden))
                {
                    // A rake against the wall, and seedlings in a tray.
                    Piece("rake", Island.Bark, b =>
                    {
                        Vector3 foot = new Vector3(1.5f, 0f, 1.75f), head = new Vector3(1.12f, 1.85f, 1.32f), side = new Vector3(0.75f, 0f, -0.65f).normalized;
                        Stick(b, foot, head, 0.045f, 0.045f);
                        Stick(b, head - side * 0.34f, head + side * 0.34f, 0.045f, 0.045f);
                        for (int i = -2; i <= 2; i++) Stick(b, head + side * i * 0.16f, head + side * i * 0.16f + new Vector3(0.1f, 0.2f, 0.12f), 0.03f, 0.015f);
                    });
                    Piece("tray", DarkSkin, b => { for (int i = 0; i < 4; i++) Stick(b, new Vector3(0.8f, 0.1f, 1.95f + i * 0.13f), new Vector3(1.6f, 0.1f, 1.95f + i * 0.13f), 0.1f, 0.1f); });
                    Piece("seedlings", Leaf, b =>
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            var p = new Vector3(0.93f + i % 3 * 0.27f, 0.2f, 2.03f + i / 3 * 0.24f);
                            Stick(b, p, p + Vector3.up * 0.2f, 0.02f, 0.015f);
                            foreach (float s in new[] { -1f, 1f }) MeshKit.Sphere(b, MeshKit.TRS(p + new Vector3(s * 0.08f, 0.22f, 0f), new Vector3(0f, 0f, s * 25f), new Vector3(0.09f, 0.02f, 0.05f)), 6, 4);
                        }
                    });
                }
            }
            else if (kind == BuildingKind.Hunting)
            {
                if (known(Idea.Spears))
                {
                    // Three against the tent.
                    (Vector3 a, Vector3 b)[] lean = { (new Vector3(-1.95f, 0f, 1.95f), new Vector3(-0.95f, 2.5f, 1.72f)), (new Vector3(-1.72f, 0f, 2.05f), new Vector3(-0.85f, 2.55f, 1.74f)), (new Vector3(-1.48f, 0f, 2.12f), new Vector3(-0.72f, 2.6f, 1.76f)) };
                    Piece("spears", Island.Bark, b => { foreach (var (p, q) in lean) Stick(b, p, q, 0.045f, 0.04f); });
                    Piece("spear points", Color.Lerp(Island.RockColor, Color.white, 0.35f), b => { foreach (var (p, q) in lean) Stick(b, q, q + (q - p).normalized * 0.36f, 0.1f, 0.005f); });
                    Piece("spear bands", Fruit, b => { foreach (var (p, q) in lean) Stick(b, q - (q - p).normalized * 0.2f, q - (q - p).normalized * 0.06f, 0.065f, 0.065f); });
                }
                if (known(Idea.Slings))
                {
                    // Slings hang on a post, with a pile of round stones under them.
                    Piece("sling post", Log, b => { Stick(b, new Vector3(1.75f, -0.2f, 1.95f), new Vector3(1.75f, 1.45f, 1.95f), 0.075f, 0.06f); Stick(b, new Vector3(1.4f, 1.36f, 1.95f), new Vector3(2.1f, 1.36f, 1.95f), 0.045f, 0.045f); });
                    Piece("slings", DarkSkin, b =>
                    {
                        foreach (float x in new[] { 1.5f, 2f })
                        {
                            Bent(b, 10, 0.03f, t => new Vector3(x + 0.13f * Mathf.Cos(t * Mathf.PI), 1.36f - 0.72f * Mathf.Sin(t * Mathf.PI), 2f));
                            MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x, 0.64f, 2f), Vector3.zero, new Vector3(0.13f, 0.06f, 0.08f)), 8, 5);
                        }
                    });
                    Piece("sling stones", Island.RockColor, b => { for (int i = 0; i < 6; i++) { float a = i * 1.257f; MeshKit.Sphere(b, MeshKit.TRS(new Vector3(1.72f + (i == 5 ? 0f : Mathf.Cos(a) * 0.17f), i == 5 ? 0.27f : 0.1f, 2.18f + (i == 5 ? 0f : Mathf.Sin(a) * 0.14f)), Vector3.zero, Vector3.one * 0.12f), 7, 5); } });
                }
                if (TribeDiet.Meat && known(Idea.Cooking)) Spit(2.12f, 0.35f);
            }
            else if (known(Idea.Fishing))
            {
                // Two rods against the wall, and the catch drying on a line.
                (Vector3 a, Vector3 b)[] rods = { (new Vector3(-1.85f, 0f, 1.9f), new Vector3(-1.38f, 2.6f, 1.75f)), (new Vector3(-1.6f, 0f, 2.1f), new Vector3(-1.1f, 2.45f, 2.05f)) };
                Piece("rods", Island.Bark, b => { foreach (var (p, q) in rods) Stick(b, p, q, 0.05f, 0.02f); });
                Piece("rod lines", Net, b => { foreach (var (p, q) in rods) Stick(b, q, Vector3.Lerp(p, q, 0.35f) + new Vector3(-0.22f, 0f, 0.16f), 0.012f, 0.012f); });
                Piece("drying line", Log, b =>
                {
                    foreach (float z in new[] { -1.15f, 1.15f }) Stick(b, new Vector3(-2.05f, -0.2f, z), new Vector3(-2.05f, 1.5f, z), 0.065f, 0.05f);
                    Bent(b, 8, 0.022f, t => new Vector3(-2.05f, 1.42f - 0.12f * Mathf.Sin(t * Mathf.PI), Mathf.Lerp(-1.15f, 1.15f, t)));
                });
                Piece("drying fish", Fish, b =>
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float z = -0.84f + i * 0.42f, y = 1.36f - 0.12f * Mathf.Sin((z + 1.15f) / 2.3f * Mathf.PI);
                        MeshKit.Sphere(b, MeshKit.TRS(new Vector3(-2.05f, y - 0.42f, z), Vector3.zero, new Vector3(0.06f, 0.24f, 0.12f)), 8, 6);
                        MeshKit.Cone(b, MeshKit.TRS(new Vector3(-2.05f, y - 0.24f, z), new Vector3(-90f, 0f, 0f), new Vector3(0.4f, 1f, 1f)), 5, 0.03f, 0.22f, 0.13f);
                    }
                });
            }
        }
    }
}

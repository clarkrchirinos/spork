using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using UnityEngine;
using Ink = Spork.Creature.Sculpt.Ink;

namespace Spork.FishStage
{
    /// The life on the bay's floor: reefs of coral, sponges and anemones, meadows of sea grass, starfish and urchins. Only
    /// for looks (fish swim through it). Everything in one patch of the bay is joined into a couple of meshes, so
    /// hundreds of plants cost no more to draw than a few.
    public class SeaGarden : MonoBehaviour
    {
        enum Kind { Branch, Dome, Tubes, Table, Star, Urchin, Fan, Anemone, Grass }
        const int Looks = 4;
        /// How wide a joined patch is (m).
        public const float Patch = 34f;
        /// Kept clear: round the cave (so its mouth can be found) and right where the fish starts.
        public const float CaveClear = 11f, StartClear = 4.5f;

        /// Where each thing grows (for the checks).
        public readonly List<Vector3> spots = new List<Vector3>();
        public int patches;
        readonly List<MeshRenderer> drawn = new List<MeshRenderer>();

        /// How far off things are still drawn (m): beyond this the murk hides them anyway.
        public const float Sight = 80f;

        /// Leaves out the patches too far away to see from here.
        public void SeenFrom(Vector3 at)
        {
            foreach (var r in drawn) if (r != null) r.enabled = r.bounds.SqrDistance(at) < Sight * Sight;
        }

        static bool Sways(Kind k) => k == Kind.Fan || k == Kind.Anemone || k == Kind.Grass;

        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        static readonly Color[] Bright = { C("#ff6f61"), C("#f49ac1"), C("#ffb03a"), C("#b06be0") };
        static readonly Color[] Soft = { C("#d9a55b"), C("#7fc48f"), C("#c77f9e"), C("#8fa7d8") };
        static readonly Color[] Sponge = { C("#ffd23f"), C("#c04fbf"), C("#ff8a4c"), C("#4fb8c9") };
        static readonly Color[] Weed = { C("#5f8f3e"), C("#8a9a3c"), C("#3f8f78"), C("#8f5f7e") };

        static Ink Paint(Color c, float shine = 0.25f) => Ink.Paint(c.linear, shine);
        /// Paint for the swaying things: how much this spot sways takes the place of the see-through part.
        static Ink Leaf(Color c, float sway) { var l = c.linear; return new Ink { paint = new Color(l.r, l.g, l.b, sway) }; }
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Quaternion Up = Quaternion.Euler(-90f, 0f, 0f);

        /// The model of one kind of thing in one of its looks, standing on y = 0, about 1 m across.
        static Mesh Model(Kind kind, int look) => Sculpt.Cached("garden " + kind + look, s =>
        {
            var rnd = new System.Random((int)kind * 100 + look * 7 + 3);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            switch (kind)
            {
                case Kind.Branch:
                {
                    var c = Bright[look];
                    void Grow(Vector3 at, Vector3 dir, float len, float r, int left)
                    {
                        var side = Vector3.Cross(dir, new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f))).normalized;
                        var end = at + dir * len;
                        float h0 = at.y, h1 = end.y;
                        s.Tube(new[] { at, at + dir * len * 0.5f + side * len * 0.09f, end }, new[] { r, r * 0.86f, r * (left == 0 ? 0.62f : 0.76f) },
                            (k, o) => Paint(Color.Lerp(Color.Lerp(c * 0.55f, c, Mathf.Clamp01(Mathf.Lerp(h0, h1, k) * 1.6f)), Color.Lerp(c, Color.white, 0.75f), left == 0 ? k * k : 0f)), left > 1 ? 7 : 5, left > 1 ? 2 : 1);
                        if (left == 0) return;
                        int n = left == 3 ? 4 : 2 + rnd.Next(2);
                        for (int i = 0; i < n; i++)
                        {
                            var d = (dir * 0.75f + new Vector3(R(-0.9f, 0.9f), R(0f, 0.55f), R(-0.9f, 0.9f))).normalized;
                            Grow(at + dir * len * R(0.72f, 1f), d, len * R(0.68f, 0.9f), r * 0.72f, left - 1);
                        }
                    }
                    Grow(P(0f, -0.08f, 0f), Vector3.up, 0.27f, 0.085f, 3);
                    break;
                }
                case Kind.Dome:
                {
                    var c = Soft[look];
                    // Folds like a brain: worked out from noise, both in its shape and its colour.
                    float Fold(Vector3 d) => Mathf.Abs(Mathf.Sin((Mathf.PerlinNoise(d.x * 2.6f + 7f + look, d.z * 2.6f + 3f) + Mathf.PerlinNoise(d.y * 2.6f + 1f, d.x * 2f + 9f)) * 13f));
                    s.Ball(P(0f, 0.1f, 0f), P(0.55f, 0.42f, 0.5f), d => Paint(Color.Lerp(c * 0.5f, Color.Lerp(c, Color.white, 0.25f), Fold(d))), 28, 18);
                    s.Ball(P(0.42f, 0.02f, 0.25f), P(0.28f, 0.22f, 0.26f), d => Paint(Color.Lerp(c * 0.5f, Color.Lerp(c, Color.white, 0.2f), Fold(d + Vector3.one))), 16, 11);
                    break;
                }
                case Kind.Tubes:
                {
                    var c = Sponge[look];
                    int n = 5 + rnd.Next(3);
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 2.4f, d = 0.09f * Mathf.Sqrt(i) * 1.25f, h = R(0.35f, 0.95f) * (1f - d * 0.6f), r = R(0.07f, 0.115f);
                        s.at = Matrix4x4.TRS(P(Mathf.Cos(a) * d, -0.05f, Mathf.Sin(a) * d), Quaternion.Euler(Mathf.Sin(a) * d * 70f, 0f, -Mathf.Cos(a) * d * 70f) * Up, Vector3.one);
                        s.Lathe(new[] { new Vector2(0f, r * 0.75f), new Vector2(h * 0.35f, r * 0.9f), new Vector2(h * 0.7f, r * 1.12f), new Vector2(h * 0.96f, r * 1.22f), new Vector2(h, r * 1.02f), new Vector2(h * 0.9f, r * 0.78f), new Vector2(h * 0.55f, r * 0.4f), new Vector2(h * 0.5f, 0f) },
                            k => k < 0.5f ? Paint(Color.Lerp(c * 0.5f, c, k * 2f)) : k < 0.66f ? Paint(Color.Lerp(c, Color.white, 0.45f)) : Paint(c * 0.22f), 12);
                    }
                    s.at = Matrix4x4.identity;
                    break;
                }
                case Kind.Table:
                {
                    var c = Soft[(look + 2) % 4];
                    for (int i = 0; i < 3; i++)
                    {
                        float h = 0.18f + i * 0.2f, r = 0.62f - i * 0.15f;
                        s.at = Matrix4x4.TRS(P(R(-0.12f, 0.12f) * i, 0f, R(-0.12f, 0.12f) * i), Quaternion.Euler(R(-7f, 7f), R(0f, 360f), R(-7f, 7f)) * Up, P(1f, R(0.75f, 1f), 1f));
                        s.Lathe(new[] { new Vector2(-0.05f, 0.1f), new Vector2(h * 0.6f, 0.08f), new Vector2(h - 0.03f, r * 0.6f), new Vector2(h, r), new Vector2(h + 0.03f, r * 0.97f), new Vector2(h + 0.025f, r * 0.6f), new Vector2(h, 0f) },
                            k => Paint(k < 0.42f ? c * Mathf.Lerp(0.4f, 0.6f, k * 2f) : k < 0.72f ? Color.Lerp(c, Color.white, 0.55f) : Color.Lerp(c, c * 0.75f, (k - 0.72f) * 3f)), 24);
                    }
                    s.at = Matrix4x4.identity;
                    break;
                }
                case Kind.Star:
                {
                    var c = Bright[look];
                    for (int i = 0; i < 5; i++)
                    {
                        var d = Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward;
                        var side = Vector3.Cross(Vector3.up, d);
                        s.Tube(new[] { P(0f, 0.03f, 0f), d * 0.14f + P(0f, 0.05f, 0f), d * 0.27f + P(0f, 0.035f, 0f) + side * 0.02f, d * 0.4f + P(0f, 0.015f, 0f) + side * 0.05f }, new[] { 0.09f, 0.085f, 0.055f, 0.014f },
                            (k, o) => Paint(Color.Lerp(c * 0.6f, Color.Lerp(c, Color.white, 0.2f), o.y * 0.5f + 0.5f)), 10, 4, 0.62f);
                        for (int j = 1; j < 5; j++) s.Ball(d * 0.075f * j + P(0f, 0.095f - j * j * 0.0036f, 0f) + side * 0.003f * j, 0.012f, Paint(Color.Lerp(c, Color.white, 0.75f)), 6, 4);
                    }
                    break;
                }
                case Kind.Urchin:
                {
                    var c = look % 2 == 0 ? C("#3b2352") : C("#7a2540");
                    s.Ball(P(0f, 0.14f, 0f), P(0.17f, 0.14f, 0.17f), Paint(c * 0.7f), 14, 9);
                    for (int i = 0; i < 44; i++)
                    {
                        float y = 1f - (i + 0.5f) / 44f * 1.25f, r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), a = i * 2.39996f;
                        var d = P(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                        var foot = P(0f, 0.14f, 0f) + Vector3.Scale(d, P(0.15f, 0.12f, 0.15f));
                        s.Tube(new[] { foot, foot + d * R(0.18f, 0.27f) }, new[] { 0.013f, 0.002f }, (k, o) => Paint(Color.Lerp(c, Color.Lerp(c, Color.white, 0.5f), k), 0.7f), 3, 1, 1f, false);
                    }
                    break;
                }
                case Kind.Fan:
                {
                    var c = new[] { C("#c75fd6"), C("#ff7f6a"), C("#f2b84b"), C("#6f8ff0") }[look];
                    // A flat, branching fan.
                    void Grow(Vector2 at, float angle, float len, float r, int left)
                    {
                        var d = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                        var end = at + d * len;
                        s.Tube(new[] { P(at.x, at.y, 0f), P(end.x, end.y, 0.02f * Mathf.Sin(angle * 5f)) }, new[] { r, r * 0.75f }, (k, o) =>
                        {
                            float y = Mathf.Lerp(at.y, end.y, k);
                            return Leaf(Color.Lerp(c * 0.6f, Color.Lerp(c, Color.white, 0.35f), y * 0.9f), Mathf.Clamp01(y) * 0.45f);
                        }, left > 3 ? 5 : 3, 1, 0.7f, false);
                        if (left == 0) return;
                        Grow(end, angle * 0.9f - R(0.2f, 0.42f), len * R(0.76f, 0.94f), r * 0.76f, left - 1);
                        Grow(end, angle * 0.9f + R(0.2f, 0.42f), len * R(0.76f, 0.94f), r * 0.76f, left - 1);
                    }
                    Grow(new Vector2(0f, -0.05f), 0f, 0.24f, 0.034f, 6);
                    break;
                }
                case Kind.Anemone:
                {
                    var c = new[] { C("#f7a8c4"), C("#8fe0b0"), C("#f6c667"), C("#a99bf0") }[look];
                    s.at = Matrix4x4.Rotate(Up);
                    s.Lathe(new[] { new Vector2(-0.05f, 0.2f), new Vector2(0.06f, 0.15f), new Vector2(0.15f, 0.18f), new Vector2(0.17f, 0.1f), new Vector2(0.15f, 0f) }, k => Leaf(c * Mathf.Lerp(0.45f, 0.75f, k), 0f), 14);
                    s.at = Matrix4x4.identity;
                    for (int i = 0; i < 34; i++)
                    {
                        float a = i * 2.39996f, o = Mathf.Sqrt((i + 0.5f) / 34f), h = R(0.3f, 0.42f) * (1.15f - o * 0.4f);
                        var foot = P(Mathf.Cos(a) * 0.15f * o, 0.14f, Mathf.Sin(a) * 0.15f * o);
                        var lean = P(Mathf.Cos(a), 0f, Mathf.Sin(a)) * o;
                        s.Tube(new[] { foot, foot + lean * 0.09f + P(0f, h * 0.5f, 0f), foot + lean * 0.24f + P(0f, h, 0f) }, new[] { 0.022f, 0.019f, 0.021f },
                            (k, q) => Leaf(k > 0.86f ? Color.Lerp(c, new Color(1f, 0.35f, 0.65f), 0.7f) : Color.Lerp(c * 0.7f, Color.Lerp(c, Color.white, 0.35f), k), k * 0.5f), 5, 2);
                    }
                    break;
                }
                case Kind.Grass:
                {
                    var c = Weed[look];
                    for (int i = 0; i < 16; i++)
                    {
                        float a = R(0f, Mathf.PI * 2f), d = Mathf.Sqrt(R(0f, 1f)) * 0.5f, h = R(0.35f, 1f), w = R(0.018f, 0.032f), turn = R(0f, Mathf.PI);
                        var foot = P(Mathf.Cos(a) * d, -0.04f, Mathf.Sin(a) * d);
                        var lean = P(R(-0.3f, 0.3f), 0f, R(-0.3f, 0.3f)) * h;
                        var across = P(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                        var tint = Color.Lerp(c, Color.Lerp(c, new Color(0.95f, 0.95f, 0.5f), 0.4f), R(0f, 1f));
                        s.Patch(4, 1, (u, v) => foot + P(0f, h * u, 0f) + lean * u * u + across * (v - 0.5f) * 2f * w * Mathf.Sqrt(Mathf.Max(0.02f, 1f - u * u)),
                            (u, v) => Leaf(Color.Lerp(tint * 0.45f, tint, u), u));
                    }
                    break;
                }
            }
        });

        readonly Dictionary<(int, int, bool), List<CombineInstance>> made = new Dictionary<(int, int, bool), List<CombineInstance>>();

        void Put(Kind kind, int look, Vector3 at, Vector3 up, float turn, float size)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, up, 0.7f)) * Quaternion.Euler(0f, turn, 0f);
            var key = (Mathf.FloorToInt(at.x / Patch), Mathf.FloorToInt(at.z / Patch), Sways(kind));
            if (!made.TryGetValue(key, out var list)) made[key] = list = new List<CombineInstance>();
            list.Add(new CombineInstance { mesh = Model(kind, look), transform = Matrix4x4.TRS(at, rot, Vector3.one * size) });
            spots.Add(at);
        }

        /// Joins what has been put down so far into one mesh for each patch.
        void Join()
        {
            foreach (var pair in made)
            {
                var (x, z, sways) = pair.Key;
                var mesh = new Mesh { name = "garden", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray(), true, true);
                var go = new GameObject((sways ? "plants " : "corals ") + x + " " + z);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = sways ? Sea.Look("SeaPlant") : Sea.Skin;
                // Leaves are too thin to be worth a shadow.
                if (sways) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                patches++;
                drawn.Add(r);
            }
            made.Clear();
        }

        /// Plants the whole bay.
        public void Plant(Bay bay, int seed = 77)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var start = new Vector2(Bay.StartSpot.x, Bay.StartSpot.z);
            void On(Kind kind, float x, float z, float size, int look = -1)
            {
                var q = new Vector2(x, z);
                float y = Bay.SeabedY(x, z);
                // Never on the beach, nor up against the surface, in the cave or where the fish starts.
                if (y + size > Bay.WaterY - 1.2f || (q - Bay.CaveSpot).magnitude < CaveClear || (q - start).magnitude < StartClear) return;
                if (Mathf.Abs(x) > Bay.HalfWidth + 4f || z < Bay.DeepZ - 4f) return;
                Put(kind, look < 0 ? rnd.Next(Looks) : look, new Vector3(x, y, z), Bay.SeabedNormal(x, z), R(0f, 360f), size);
            }
            // A reef: a few big corals in the middle, smaller things crowding round them.
            void Reef(float cx, float cz, float wide, int things)
            {
                int theme = rnd.Next(Looks);
                for (int i = 0; i < things; i++)
                {
                    float a = i * 2.39996f + R(-0.4f, 0.4f), o = Mathf.Sqrt((i + 0.4f) / things), d = o * wide;
                    float x = cx + Mathf.Cos(a) * d, z = cz + Mathf.Sin(a) * d, big = Mathf.Lerp(1.75f, 0.65f, o);
                    float pick = R(0f, 1f);
                    int look = R(0f, 1f) < 0.5f ? theme : -1;
                    if (pick < 0.27f) On(Kind.Branch, x, z, big * R(1f, 1.6f), look);
                    else if (pick < 0.42f) On(Kind.Dome, x, z, big * R(0.8f, 1.5f), look);
                    else if (pick < 0.56f) On(Kind.Tubes, x, z, big * R(0.9f, 1.5f), look);
                    else if (pick < 0.68f) On(Kind.Table, x, z, big * R(0.9f, 1.6f), look);
                    else if (pick < 0.82f) On(Kind.Fan, x, z, big * R(0.9f, 1.4f), look);
                    else On(Kind.Anemone, x, z, big * R(0.9f, 1.4f), look);
                }
                for (int i = 0; i < things / 3; i++)
                {
                    float a = R(0f, 6.28f), d = wide * R(0.7f, 1.5f);
                    On(R(0f, 1f) < 0.6f ? Kind.Star : Kind.Urchin, cx + Mathf.Cos(a) * d, cz + Mathf.Sin(a) * d, R(0.6f, 1f));
                }
            }
            void Meadow(float cx, float cz, float wide, int tufts)
            {
                int look = rnd.Next(Looks);
                for (int i = 0; i < tufts; i++)
                {
                    float a = R(0f, 6.28f), d = Mathf.Sqrt(R(0f, 1f)) * wide;
                    On(Kind.Grass, cx + Mathf.Cos(a) * d, cz + Mathf.Sin(a) * d * 0.7f, R(0.55f, 1.15f), R(0f, 1f) < 0.8f ? look : -1);
                }
            }
            // Some to see at once, to each side of the way ahead.
            Reef(start.x - 7f, start.y + 8f, 2.8f, 26);
            Reef(start.x + 8f, start.y + 11f, 3.4f, 32);
            Reef(start.x - 1f, start.y + 27f, 4.5f, 40);
            Meadow(start.x + 2f, start.y + 17f, 5f, 34);
            Meadow(start.x - 9f, start.y - 3f, 4f, 22);
            for (int i = 0; i < 64; i++) Reef(R(-Bay.HalfWidth + 6f, Bay.HalfWidth - 6f), R(Bay.DeepZ + 6f, Bay.ShoreZ - 26f), R(1.8f, 4.2f), 14 + rnd.Next(22));
            for (int i = 0; i < 62; i++) Meadow(R(-Bay.HalfWidth + 4f, Bay.HalfWidth - 4f), R(Bay.DeepZ + 4f, Bay.ShoreZ - 18f), R(2.5f, 7f), 16 + rnd.Next(26));
            // Things growing round the feet of the rocks.
            foreach (var rock in bay.rocks)
            {
                int n = 5 + rnd.Next(5);
                for (int i = 0; i < n; i++)
                {
                    float a = R(0f, 6.28f), o = R(1.2f, 1.5f);
                    var p = rock.centre + rock.turn * new Vector3(Mathf.Cos(a) * rock.radii.x * o, 0f, Mathf.Sin(a) * rock.radii.z * o);
                    float pick = R(0f, 1f);
                    On(pick < 0.3f ? Kind.Fan : pick < 0.5f ? Kind.Tubes : pick < 0.7f ? Kind.Anemone : pick < 0.85f ? Kind.Branch : Kind.Grass, p.x, p.z, R(0.7f, 1.4f));
                }
            }
            Join();
        }

        /// A little garden round the edge of a round stand (the fish editor's).
        public static void Around(Transform parent, float radius, System.Func<float, float> height, int seed = 5)
        {
            var g = new GameObject("garden").AddComponent<SeaGarden>();
            g.transform.SetParent(parent, false);
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var kinds = new[] { Kind.Branch, Kind.Grass, Kind.Tubes, Kind.Anemone, Kind.Grass, Kind.Dome, Kind.Fan, Kind.Grass, Kind.Star, Kind.Table, Kind.Grass, Kind.Anemone, Kind.Branch, Kind.Grass };
            for (int i = 0; i < kinds.Length; i++)
            {
                float a = i / (float)kinds.Length * Mathf.PI * 2f, d = radius * R(0.78f, 0.93f);
                g.Put(kinds[i], rnd.Next(Looks), new Vector3(Mathf.Cos(a) * d, height(d), Mathf.Sin(a) * d), Vector3.up, R(0f, 360f), R(0.34f, 0.55f));
            }
            g.Join();
        }
    }
}

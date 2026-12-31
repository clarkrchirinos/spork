using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using UnityEngine;
using Ink = Spork.Creature.Sculpt.Ink;

namespace Spork.FishStage
{
    /// The life on the bay's floor: reefs of coral, sponges, clams and anemones, on the sand and all over the rocks, meadows of
    /// sea grass, forests of kelp, starfish and urchins. Only for looks (fish swim through it). Everything in one patch of the bay is joined into a couple of meshes, so
    /// hundreds of plants cost no more to draw than a few.
    public class SeaGarden : MonoBehaviour
    {
        internal enum Kind { Branch, Dome, Tubes, Table, Star, Urchin, Fan, Anemone, Grass, Clam, Lettuce, Feather, Whip, Pebbles, Barrel, Kelp }
        const int Looks = 4;
        /// How wide a joined patch is (m).
        public const float Patch = 34f, KelpPatch = 51f;
        /// Kept clear: round the cave (so its mouth can be found) and right where the fish starts.
        public const float CaveClear = 11f, StartClear = 4.5f;
        /// Things growing on the cave's own rock stay this far from the middle of its mouth (degrees).
        public const float MouthClear = 62f;
        /// How tall the kelp gets (m), by its look: the tallest that fits under the water is planted.
        public static readonly float[] KelpHigh = { 4f, 6.5f, 9.5f, 13f };

        /// Where each thing grows (for the checks).
        public readonly List<Vector3> spots = new List<Vector3>(), onCave = new List<Vector3>(), kelp = new List<Vector3>();
        public int patches;
        readonly List<MeshRenderer> drawn = new List<MeshRenderer>();

        /// How far off things are still drawn (m): beyond this the murk hides them anyway.
        public const float Sight = 80f;

        /// What still has to be put in the water, and how near it has to be to be put there at once.
        readonly List<(int look, string name, Joined mesh)> waiting = new List<(int, string, Joined)>();
        const float Near = 36f;
        const int EachFrame = 2;
        int arrived = -1;

        /// Leaves out the patches too far away to see from here.
        public void SeenFrom(Vector3 at)
        {
            if (waiting.Count > 0 && arrived != Time.frameCount)
            {
                // The nearest ones first (from the back of the list).
                arrived = Time.frameCount;
                waiting.Sort((a, b) => b.mesh.Room.SqrDistance(at).CompareTo(a.mesh.Room.SqrDistance(at)));
                for (int more = EachFrame; waiting.Count > 0 && (waiting[waiting.Count - 1].mesh.Room.SqrDistance(at) < Near * Near || more-- > 0);) PutUp(waiting.Count - 1);
            }
            foreach (var r in drawn) if (r != null) r.enabled = r.bounds.SqrDistance(at) < Sight * Sight;
        }

        static bool Sways(Kind k) => k == Kind.Fan || k == Kind.Anemone || k == Kind.Grass || k == Kind.Feather || k == Kind.Whip;
        static readonly string[] Drawn = { "SeaCoral", "SeaPlant", "SeaKelp" };
        static int DrawnAs(Kind k) => k == Kind.Kelp ? 2 : Sways(k) ? 1 : 0;

        static Color C(string hex) => new Color32(System.Convert.ToByte(hex.Substring(1, 2), 16), System.Convert.ToByte(hex.Substring(3, 2), 16), System.Convert.ToByte(hex.Substring(5, 2), 16), 255);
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
        static Shape Model(Kind kind, int look)
        {
            // (Two cores may both make the same one; that does no harm.)
            var place = models[(int)kind, look];
            return place ?? (models[(int)kind, look] = Sculpted(kind, look).Shape("garden " + kind + look).Smooth().Shrink());
        }

        static readonly Shape[,] models = new Shape[16, Looks];

        /// The jobs of making every model there is (see BayShapes).
        internal static IEnumerable<System.Action> Models()
        {
            for (int kind = 15; kind >= 0; kind--)
                for (int look = 0; look < Looks; look++)
                {
                    var (k, l) = ((Kind)kind, look);
                    yield return () => Model(k, l);
                }
        }

        static Sculpt Sculpted(Kind kind, int look)
        {
            var s = new Sculpt();
            var rnd = new System.Random((int)kind * 100 + look * 7 + 3);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // A low limestone holdfast nests colonies into sloping sand. Purely decorative,
            // with a separate pattern so the garden layout and the shape seed are unchanged.
            if (kind == Kind.Branch || kind == Kind.Tubes || kind == Kind.Fan || kind == Kind.Anemone)
            {
                for (int j = 0; j < 4 + look; j++)
                {
                    float angle = j * 2.4f + look, spread = Mathf.Sqrt(j) * 0.092f;
                    float size = (0.185f - j * 0.017f) * (1f + Mathf.Sin(angle) * 0.16f);
                    var center = P(Mathf.Cos(angle) * spread, -0.055f, Mathf.Sin(angle) * spread);
                    var tint = Color.Lerp(C("#9b8769"), Soft[look], j * 0.067f);
                    s.Patch(4, 10, (radial, u) =>
                    {
                        float v = 1f - radial;
                        float a = -u * Mathf.PI * 2f;
                        float lip = 1f + 0.14f * Mathf.Sin(3f * a + angle) + 0.12f * Mathf.Sin(5f * a - angle);
                        float r = size * lip * Mathf.Sqrt(1f - v * v);
                        return center + P(Mathf.Cos(a) * r, v * size * 0.72f * (1 + 0.14f * Mathf.Cos(a) * (1 - v)), Mathf.Sin(a) * r * 0.74f);
                    }, (radial, u) => Paint(tint * (1.04f - 0.51f * radial + 0.12f * Mathf.Cos(u * 18.85f)), 0f));
                }
            }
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
                            (k, o) => Paint(Color.Lerp(Color.Lerp(c * 0.55f, c, Mathf.Clamp01(Mathf.Lerp(h0, h1, k) * 1.6f)), Color.Lerp(c, Color.white, 0.75f), left == 0 ? k * k : 0f)), left > 1 ? 9 : 6, left > 1 ? 3 : 2);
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
                case Kind.Clam:
                {
                    // Two ribbed shells standing on their hinge, open at the top, with a bright frill along the edge.
                    var shell = Color.Lerp(C("#d8c9a8"), C("#b7a6b0"), look / 3f);
                    var flesh = new[] { C("#2f8fd8"), C("#8a4fd0"), C("#1fae9a"), C("#d8569a") }[look];
                    foreach (float way in new[] { -1f, 1f })
                    {
                        s.at = Matrix4x4.TRS(P(0f, -0.06f, 0f), Quaternion.Euler(way * 27f, 0f, 0f), Vector3.one);
                        Vector3 On(float u, float v)
                        {
                            float a = Mathf.Lerp(-1.28f, 1.28f, u), r = v * 0.56f * (1f + 0.07f * v * v * Mathf.Cos(u * Mathf.PI * 10f));
                            return P(Mathf.Sin(a) * r * 1.12f, Mathf.Cos(a) * r + 0.03f, way * (0.2f * Mathf.Sin(Mathf.Min(1f, v * 0.86f) * Mathf.PI) + 0.045f * v * v * Mathf.Cos(u * Mathf.PI * 10f)));
                        }
                        s.Sheet(40, 9, On, (u, v) => Paint(Color.Lerp(shell * 0.6f, shell, 0.5f + 0.5f * Mathf.Cos(u * Mathf.PI * 10f)) * Mathf.Lerp(0.6f, 1f, Mathf.Repeat(v * 5f, 1f)), 0.3f));
                        var lip = new Vector3[21];
                        var wide = new float[21];
                        for (int i = 0; i < 21; i++) { lip[i] = On(Mathf.Lerp(0.05f, 0.95f, i / 20f), 0.88f) - P(0f, 0f, way * 0.035f); wide[i] = 0.05f; }
                        s.Tube(lip, wide, (k, o) => Paint(Color.Lerp(flesh * 0.55f, Color.Lerp(flesh, Color.white, 0.5f), Mathf.Repeat(k * 26f, 1f) > 0.5f ? 0.9f : 0.25f), 0.35f), 7, 3);
                    }
                    s.at = Matrix4x4.identity;
                    break;
                }
                case Kind.Lettuce:
                {
                    // Leafy plates in a rosette, pale at the rim.
                    var c = new[] { C("#9fd05f"), C("#f0bd55"), C("#e585b5"), C("#6cc8c0") }[look];
                    for (int i = 0; i < 13; i++)
                    {
                        float a = i * 2.39996f, o = Mathf.Sqrt((i + 0.4f) / 13f), h = Mathf.Lerp(0.52f, 0.3f, o), wide = R(0.24f, 0.36f), ph = R(0f, 6f);
                        s.at = Matrix4x4.TRS(P(Mathf.Cos(a) * o * 0.26f, -0.05f, Mathf.Sin(a) * o * 0.26f), Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f) * Quaternion.Euler(12f + o * 42f, 0f, 0f), Vector3.one);
                        s.Sheet(12, 5, (u, v) => P((u - 0.5f) * 2f * wide * Mathf.Sin(Mathf.Lerp(0.5f, 1.9f, v)), h * v * (1f - 0.35f * Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 2.4f)), 0.055f * v * Mathf.Sin(u * 13f + ph) + 0.08f * v * v),
                            (u, v) => Paint(Color.Lerp(c * 0.62f, v > 0.93f ? Color.Lerp(c, Color.white, 0.6f) : c, v), 0.2f));
                    }
                    s.at = Matrix4x4.identity;
                    break;
                }
                case Kind.Feather:
                {
                    // Soft feathers: a stem with thin barbs down both sides.
                    var c = new[] { C("#f08a5d"), C("#e9d16a"), C("#b57edc"), C("#ef7fa0") }[look];
                    int n = 5 + rnd.Next(3);
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 2.39996f + R(-0.3f, 0.3f), h = R(0.6f, 1.05f), out_ = R(0.12f, 0.42f);
                        var way = P(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var side = P(-way.z, 0f, way.x);
                        Vector3 Stem(float k) => way * (0.05f + out_ * k * k) + P(0f, -0.05f + h * k, 0f);
                        s.Tube(new[] { Stem(0f), Stem(0.35f), Stem(0.7f), Stem(1f) }, new[] { 0.022f, 0.017f, 0.012f, 0.004f }, (k, o) => Leaf(c * 0.55f, k * 0.7f), 5, 2, 1f, false);
                        for (int j = 0; j < 26; j++)
                        {
                            float k = 0.2f + 0.8f * j / 26f, len = 0.2f * Mathf.Sin(Mathf.Lerp(0.5f, 3f, (k - 0.2f) / 0.8f));
                            var at = Stem(k);
                            var d = (side * (j % 2 == 0 ? 1f : -1f) + P(0f, 0.55f, 0f) + way * 0.15f).normalized;
                            s.Patch(2, 1, (u, v) => at + d * len * u + P(0f, (v - 0.5f) * 0.03f * (1f - u * 0.8f), 0f), (u, v) => Leaf(Color.Lerp(c * 0.8f, Color.Lerp(c, Color.white, 0.5f), u), Mathf.Min(1f, k * 0.7f + u * 0.12f)));
                        }
                    }
                    break;
                }
                case Kind.Whip:
                {
                    // Long, thin whips curling up.
                    var c = new[] { C("#ff9a3c"), C("#d8405f"), C("#f2e27a"), C("#9f6fe0") }[look];
                    int n = 7 + rnd.Next(4);
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 2.39996f, h = R(0.6f, 1.25f), out_ = R(0.1f, 0.42f), ph = R(0f, 6f);
                        Vector3 At(float k) => P(Mathf.Cos(a) * (0.05f + out_ * k) + Mathf.Sin(k * 5f + ph) * 0.05f * k, -0.05f + h * k, Mathf.Sin(a) * (0.05f + out_ * k) + Mathf.Cos(k * 4f + ph) * 0.05f * k);
                        s.Tube(new[] { At(0f), At(0.25f), At(0.5f), At(0.75f), At(1f) }, new[] { 0.026f, 0.022f, 0.019f, 0.016f, 0.012f }, (k, o) => Leaf(Color.Lerp(c * 0.5f, Color.Lerp(c, Color.white, 0.3f), k), k * 0.8f), 5, 3);
                    }
                    break;
                }
                case Kind.Pebbles:
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * 2.39996f + R(-0.5f, 0.5f), d = 0.42f * Mathf.Sqrt((i + 0.3f) / 9f), r = R(0.05f, 0.15f) * (1.15f - d);
                        var c = Color.Lerp(Color.Lerp(C("#8a8f94"), C("#b09a80"), R(0f, 1f)), Color.Lerp(C("#5c6470"), C("#c9c2b4"), R(0f, 1f)), R(0f, 0.7f));
                        s.Ball(P(Mathf.Cos(a) * d, r * 0.4f + 0.18f, Mathf.Sin(a) * d) - P(0f, 0.18f, 0f), P(r * R(1f, 1.5f), r * R(0.6f, 0.85f), r * R(0.9f, 1.3f)), d => Paint(c * (0.83f + 0.17f * d.y + 0.13f * Mathf.Cos(d.y * 12f + d.x * 3f)), 0.36f), 13, 8);
                    }
                    break;
                }
                case Kind.Barrel:
                {
                    // A big ribbed barrel, open at the top.
                    var c = Sponge[look] * 0.9f;
                    float Wide(float v) => 0.3f + 0.14f * Mathf.Sin(Mathf.Min(1f, v * 1.05f) * 2.4f) - 0.05f * v;
                    s.Sheet(56, 9, (u, v) =>
                    {
                        float a = -u * Mathf.PI * 2f, r = Wide(v) * (1f + 0.075f * Mathf.Cos(a * 14f) * (0.4f + 0.6f * v));
                        return P(Mathf.Cos(a) * r, -0.05f + v * 0.95f, Mathf.Sin(a) * r);
                    }, (u, v) => Paint(Color.Lerp(c * 0.45f, Color.Lerp(c, Color.white, 0.2f), v * 0.6f + 0.4f * (0.5f + 0.5f * Mathf.Cos(u * Mathf.PI * 28f))), 0.15f));
                    s.Ball(P(0f, 0.42f, 0f), P(0.3f, 0.1f, 0.3f), Paint(c * 0.2f, 0f), 16, 6);
                    break;
                }
                case Kind.Kelp:
                {
                    // Long stems up to the light, with wavy blades all the way up. (Measured in metres: see KelpHigh.)
                    float high = KelpHigh[look], tallest = KelpHigh[KelpHigh.Length - 1];
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 2.1f + R(-0.4f, 0.4f), h = high * (i == 0 ? 1f : R(0.62f, 0.92f)), ph = R(0f, 6f), lean = R(0.15f, 0.5f);
                        Vector3 Stem(float k) => P(Mathf.Cos(a) * (0.12f + lean * k * 1.6f) + Mathf.Sin(k * h * 0.62f + ph) * 0.34f * Mathf.Min(1f, k * 3f), -0.1f + h * k, Mathf.Sin(a) * (0.12f + lean * k * 1.6f) + Mathf.Cos(k * h * 0.5f + ph) * 0.34f * Mathf.Min(1f, k * 3f));
                        float Give(float y) => Mathf.Clamp01(Mathf.Pow(Mathf.Max(0f, y) / tallest, 0.9f));
                        int joints = Mathf.CeilToInt(h / 0.9f);
                        var path = new Vector3[joints + 1];
                        var thick = new float[joints + 1];
                        for (int j = 0; j <= joints; j++) { path[j] = Stem(j / (float)joints); thick[j] = Mathf.Lerp(0.045f, 0.018f, j / (float)joints); }
                        s.Tube(path, thick, (k, o) => Leaf(Color.Lerp(C("#4a3d16"), C("#8a7a2a"), k), Give(h * k)), 5, 1, 1f, false);
                        int blades = Mathf.CeilToInt(h / 0.2f);
                        for (int j = 1; j <= blades; j++)
                        {
                            float k = Mathf.Lerp(0.05f, 1f, j / (float)blades), turn = j * 2.39996f + ph, len = R(0.65f, 1.15f) * (k > 0.93f ? 1.25f : 1f), w = R(0.065f, 0.105f), droop = R(0.1f, 0.5f) - (k > 0.93f ? 0.7f : 0f);
                            var at = Stem(k);
                            var d = P(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                            var across = P(-d.z, 0.35f, d.x);
                            var tint = Color.Lerp(Color.Lerp(C("#5f7a2a"), C("#b09a34"), R(0f, 1f)), C("#c9b24a"), k * k * 0.4f);
                            s.Patch(5, 1, (u, v) => at + d * len * u * 0.86f + P(0f, len * (0.34f * u - droop * u * u) + 0.03f * Mathf.Sin(u * 11f + ph + v * 2f), 0f) + across * (v - 0.5f) * 2f * w * Mathf.Sin(Mathf.Lerp(0.35f, 3.05f, u)),
                                (u, v) => Leaf(Color.Lerp(tint * 0.5f, tint, 0.35f + 0.65f * u), Mathf.Min(1f, Give(h * k) + 0.09f * u)));
                        }
                    }
                    break;
                }
            }
            return s;
        }

        /// What grows where, and the meshes that it is joined into: all of this can be worked out on any core.
        public class Bed
        {
            public readonly List<Vector3> spots = new List<Vector3>(), onCave = new List<Vector3>(), kelp = new List<Vector3>();
            readonly Dictionary<(int, int, int), Joined> made = new Dictionary<(int, int, int), Joined>();
            internal readonly List<(int drawn, string name, Joined mesh)> meshes = new List<(int, string, Joined)>();

            internal void Put(Kind kind, int look, Vector3 at, Vector3 up, float turn, float size, List<Vector3> list = null)
            {
                var rot = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, up, 0.7f)) * Quaternion.Euler(0f, turn, 0f);
                float wide = kind == Kind.Kelp ? KelpPatch : Patch;
                var key = (Mathf.FloorToInt(at.x / wide), Mathf.FloorToInt(at.z / wide), DrawnAs(kind));
                if (!made.TryGetValue(key, out var joined))
                {
                    made[key] = joined = new Joined("garden", key.Item3 > 0);
                    meshes.Add((key.Item3, (key.Item3 == 0 ? "corals " : key.Item3 == 1 ? "plants " : "kelp ") + key.Item1 + " " + key.Item2, joined));
                }
                joined.Add(Model(kind, look), Matrix4x4.TRS(at, rot, Vector3.one * size));
                (list ?? spots).Add(at);
            }

            internal int Corners { get { int n = 0; foreach (var m in meshes) n += m.mesh.Corners; return n; } }

            /// Joins what has been put down into one mesh for each patch.
            internal Bed Join()
            {
                System.Threading.Tasks.Parallel.ForEach(meshes, BayShapes.Cores, m => m.mesh.Work());
                return this;
            }
        }

        /// Puts it all in the water. While playing, what is far off comes a little later: handing all of it to the graphics card
        /// at once would make the player wait.
        public void Plant(Bed bed, bool all = false)
        {
            spots.AddRange(bed.spots);
            onCave.AddRange(bed.onCave);
            kelp.AddRange(bed.kelp);
            waiting.AddRange(bed.meshes);
            if (all || !Application.isPlaying) while (waiting.Count > 0) PutUp(waiting.Count - 1);
        }

        void PutUp(int i)
        {
            var (look, name, joined) = waiting[i];
            waiting.RemoveAt(i);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = joined.Make();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Sea.Look(Drawn[look]);
            // Leaves are too thin to be worth a shadow.
            if (look > 0) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            patches++;
            drawn.Add(r);
        }

        /// Works out what grows in the whole bay.
        internal static Bed PlantBay(BayShapes bay, int seed = 77)
        {
            var bed = new Bed();
            var (cave, opening) = (Bay.CaveMiddle, Bay.CaveWay);
            var rocks = bay.rocks.ConvertAll(r => new Bay.Rock { centre = r.centre, radii = r.radii * Bay.RockHitShare, turn = r.turn });
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var start = new Vector2(Bay.StartSpot.x, Bay.StartSpot.z);
            bool Clear(Vector2 q, float more = 0f) => (q - Bay.CaveSpot).magnitude >= CaveClear + more && (q - start).magnitude >= StartClear + more;
            void On(Kind kind, float x, float z, float size, int look = -1)
            {
                var q = new Vector2(x, z);
                float y = Bay.SeabedY(x, z);
                // Never on the beach, nor up against the surface, in the cave or where the fish starts.
                if (y + size > Bay.WaterY - 1.2f || !Clear(q)) return;
                if (Mathf.Abs(x) > Bay.HalfWidth + 4f || z < Bay.DeepZ - 4f) return;
                bed.Put(kind, look < 0 ? rnd.Next(Looks) : look, new Vector3(x, y, z), Bay.SeabedNormal(x, z), R(0f, 360f), size);
            }
            // On the rocks: somewhere on top or on the shoulders.
            void Grow(Shape rock, Vector3 middle, Quaternion turn, Vector3 wide, int many, System.Func<Vector3, bool> ok, float size, List<Vector3> list)
            {
                var (v, n) = (rock.verts, rock.normals);
                for (int tries = 0; many > 0 && tries < 400; tries++)
                {
                    int k = rnd.Next(v.Length);
                    var up = Vector3.Scale(n[k], new Vector3(1f / wide.x, 1f / wide.y, 1f / wide.z));
                    up = (turn * up).normalized;
                    var at = middle + turn * Vector3.Scale(v[k], wide);
                    float s = size * R(0.55f, 1.15f), pick = R(0f, 1f);
                    if (up.y < 0.15f || at.y < Bay.SeabedY(at.x, at.z) + 0.25f || at.y + s > Bay.WaterY - 1.2f || !ok(at)) continue;
                    var kind = pick < 0.16f ? Kind.Branch : pick < 0.28f ? Kind.Fan : pick < 0.4f ? Kind.Anemone : pick < 0.5f ? Kind.Lettuce : pick < 0.6f ? Kind.Feather : pick < 0.68f ? Kind.Whip
                        : pick < 0.76f ? Kind.Tubes : pick < 0.82f ? Kind.Table : pick < 0.86f ? Kind.Star : Kind.Grass;
                    bed.Put(kind, rnd.Next(Looks), at - up * 0.03f, up, R(0f, 360f), s, list);
                    many--;
                }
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
                    if (pick < 0.2f) On(Kind.Branch, x, z, big * R(1f, 1.7f), look);
                    else if (pick < 0.29f) On(Kind.Dome, x, z, big * R(0.8f, 1.5f), look);
                    else if (pick < 0.39f) On(Kind.Tubes, x, z, big * R(0.9f, 1.5f), look);
                    else if (pick < 0.47f) On(Kind.Table, x, z, big * R(0.9f, 1.6f), look);
                    else if (pick < 0.57f) On(Kind.Fan, x, z, big * R(1f, 1.7f), look);
                    else if (pick < 0.68f) On(Kind.Anemone, x, z, big * R(0.9f, 1.4f), look);
                    else if (pick < 0.79f) On(Kind.Lettuce, x, z, big * R(1.1f, 1.8f), look);
                    else if (pick < 0.88f) On(Kind.Feather, x, z, big * R(0.8f, 1.3f), look);
                    else if (pick < 0.95f) On(Kind.Whip, x, z, big * R(0.8f, 1.3f), look);
                    else On(o < 0.6f ? Kind.Barrel : Kind.Clam, x, z, o < 0.6f ? big * R(0.9f, 1.4f) : R(0.8f, 1.2f), look);
                }
                for (int i = 0; i < things / 3; i++)
                {
                    float a = R(0f, 6.28f), d = wide * R(0.7f, 1.5f);
                    float pick = R(0f, 1f);
                    On(pick < 0.36f ? Kind.Star : pick < 0.6f ? Kind.Urchin : Kind.Pebbles, cx + Mathf.Cos(a) * d, cz + Mathf.Sin(a) * d, R(0.6f, 1f));
                }
            }
            void Meadow(float cx, float cz, float wide, int tufts)
            {
                int look = rnd.Next(Looks);
                for (int i = 0; i < tufts; i++)
                {
                    float a = R(0f, 6.28f), d = Mathf.Sqrt(R(0f, 1f)) * wide;
                    On(Kind.Grass, cx + Mathf.Cos(a) * d, cz + Mathf.Sin(a) * d * 0.7f, R(0.7f, 1.6f), R(0f, 1f) < 0.8f ? look : -1);
                }
            }
            // Some to see at once, to each side of the way ahead.
            Reef(start.x - 7f, start.y + 8f, 2.8f, 26);
            Reef(start.x + 8f, start.y + 11f, 3.4f, 32);
            Reef(start.x - 1f, start.y + 27f, 4.5f, 40);
            Meadow(start.x + 2f, start.y + 17f, 5f, 34);
            Meadow(start.x - 9f, start.y - 3f, 4f, 22);
            for (int i = 0; i < 64; i++) Reef(R(-Bay.HalfWidth + 6f, Bay.HalfWidth - 6f), R(Bay.DeepZ + 6f, Bay.ShoreZ - 26f), R(1.8f, 4.2f), 14 + rnd.Next(22));
            for (int i = 0; i < 62; i++) Meadow(R(-Bay.HalfWidth + 4f, Bay.HalfWidth - 4f), R(Bay.DeepZ + 4f, Bay.ShoreZ - 18f), R(2.5f, 7f), 30 + rnd.Next(40));
            // Pebbles lying about in handfuls.
            for (int i = 0; i < 150; i++) On(Kind.Pebbles, R(-Bay.HalfWidth + 4f, Bay.HalfWidth - 4f), R(Bay.DeepZ + 4f, Bay.ShoreZ - 14f), R(0.7f, 1.7f));
            // Things growing round the feet of the rocks.
            for (int k = 0; k < rocks.Count; k++)
            {
                var rock = rocks[k];
                int n = 5 + rnd.Next(5);
                for (int i = 0; i < n; i++)
                {
                    float a = R(0f, 6.28f), o = R(1.2f, 1.5f);
                    var p = rock.centre + rock.turn * new Vector3(Mathf.Cos(a) * rock.radii.x * o, 0f, Mathf.Sin(a) * rock.radii.z * o);
                    float pick = R(0f, 1f);
                    On(pick < 0.2f ? Kind.Fan : pick < 0.35f ? Kind.Tubes : pick < 0.5f ? Kind.Anemone : pick < 0.62f ? Kind.Branch : pick < 0.74f ? Kind.Lettuce : pick < 0.86f ? Kind.Feather : Kind.Grass, p.x, p.z, R(0.7f, 1.4f));
                }
                Grow(bay.rockShapes[bay.rocks[k].seed], rock.centre, rock.turn, bay.rocks[k].radii, 7 + Mathf.RoundToInt(rock.radii.x * rock.radii.z * 0.9f), at => Clear(new Vector2(at.x, at.z)), 0.9f, null);
            }
            // The cave's own rock is overgrown too, all but round its mouth.
            Grow(bay.cave, cave, Quaternion.identity, Vector3.one, 34, at => (at - cave).magnitude > Bay.CaveOuter - 0.3f && Vector3.Angle(at - cave, opening) > MouthClear, 0.95f, bed.onCave);
            // Forests of kelp, as tall as the water lets them grow.
            foreach (var c in bay.kelpBeds)
            {
                int n = 4 + rnd.Next(5);
                for (int i = 0; i < n; i++)
                {
                    float x = c.x + R(-4f, 4f), z = c.y + R(-4f, 4f), room = Bay.WaterY - 0.9f - Bay.SeabedY(x, z);
                    int look = -1;
                    while (look + 1 < KelpHigh.Length && KelpHigh[look + 1] < room) look++;
                    // (Never in front of the cave's mouth: it has to be seen from far off.)
                    var fromCave = new Vector2(x, z) - Bay.CaveSpot;
                    if (fromCave.magnitude < 34f && Vector2.Angle(fromCave, new Vector2(opening.x, opening.z)) < 58f) continue;
                    if (look < 0 || !Clear(new Vector2(x, z), 3f) || Bay.Blocked(rocks, cave, opening, new Vector3(x, Bay.SeabedY(x, z) + 1.2f, z), 0.4f)) continue;
                    bed.Put(Kind.Kelp, Mathf.Max(0, look - rnd.Next(2)), new Vector3(x, Bay.SeabedY(x, z), z), Vector3.up, R(0f, 360f), R(0.85f, 1f), bed.kelp);
                }
            }
            return bed.Join();
        }

        /// A little garden round the edge of a round stand (the fish editor's).
        public static void Around(Transform parent, float radius, System.Func<float, float> height, int seed = 5)
        {
            var g = new GameObject("garden").AddComponent<SeaGarden>();
            g.transform.SetParent(parent, false);
            var bed = new Bed();
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var kinds = new[] { Kind.Branch, Kind.Grass, Kind.Tubes, Kind.Anemone, Kind.Grass, Kind.Dome, Kind.Fan, Kind.Grass, Kind.Star, Kind.Table, Kind.Grass, Kind.Anemone, Kind.Branch, Kind.Grass };
            for (int i = 0; i < kinds.Length; i++)
            {
                float a = i / (float)kinds.Length * Mathf.PI * 2f, d = radius * R(0.78f, 0.93f);
                bed.Put(kinds[i], rnd.Next(Looks), new Vector3(Mathf.Cos(a) * d, height(d), Mathf.Sin(a) * d), Vector3.up, R(0f, 360f), R(0.34f, 0.55f));
            }
            g.Plant(bed.Join(), true);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// Everything that stands on a planet's ground: rocks, arches, needles, crystals, and three growths of each planet's own (plants where there
    /// is life, stone and crystal where there is none). Only numbers, so other cores can work them out; Site makes meshes of them.
    public class Growths
    {
        /// What something is made of (see SiteGround.shader).
        public const float Stone = 0f, Glass = 1f, Plant = 2f, Shine = 3f;
        /// The things are joined into squares this wide.
        public const float Square = 90f;

        /// One square's worth of corners.
        public class Heap
        {
            public readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Color> colours = new List<Color>();
            /// How much the wind moves it, what it is made of, a number of its own, how high over its foot.
            public readonly List<Vector4> kinds = new List<Vector4>();
            public readonly List<int> tris = new List<int>();
        }
        public readonly Dictionary<(int, int), Heap> heaps = new Dictionary<(int, int), Heap>();

        readonly Landforms land;
        readonly PlanetPlan plan;
        readonly System.Random dice;
        Heap heap;
        // What is being drawn now.
        float stuff, sway, own, foot;
        /// So much finer than usual (the giants need it).
        int finer = 1;
        /// Where steam shoots out of the ground, where the great thing to see stands and how big it is, and where a few of the three growths stand.
        public readonly List<Vector3> vents = new List<Vector3>();
        public Vector3 wonderAt;
        public float wonderSize;
        public readonly List<(int sort, Vector3 at, float high)> plants = new List<(int, Vector3, float)>();
        public float SizeOf(int sort) => sorts[sort].size;

        public Growths(Landforms l)
        {
            (land, plan) = (l, l.plan);
            dice = new System.Random((int)(plan.seed.z * 997f) + plan.index * 31 + 3);
        }
        Growths(PlanetPlan p)
        {
            plan = p;
            dice = new System.Random((int)(plan.seed.z * 997f) + plan.index * 31 + 3);
        }
        /// (For pictures.) One of its three growths on its own, or its wonder (-1), standing on nothing.
        public static Growths Alone(PlanetPlan p, int sort)
        {
            var g = new Growths(p);
            g.Begin();
            if (sort >= 0) g.Grow(g.sorts[sort], Vector3.zero, 1f); else g.Marvel((a, b, c, d, e) => Vector3.zero, new List<Landforms.Rock>());
            return g;
        }
        public static int[] ShapesOf(PlanetPlan p) { var g = new Growths(p); g.Begin(); return new[] { g.sorts[0].shape, g.sorts[1].shape, g.sorts[2].shape }; }
        float GroundAt(float x, float z) => land != null ? land.Height(x, z) : 0f;

        float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        void At(Vector3 p)
        {
            var key = (Mathf.FloorToInt(p.x / Square), Mathf.FloorToInt(p.z / Square));
            if (!heaps.TryGetValue(key, out heap)) heaps[key] = heap = new Heap();
            foot = p.y;
            own = R(0f, 1f);
        }

        // ---------- Pieces ----------

        /// (Of small things the cross is so tiny that .normalized would give nothing at all, and they would be black.)
        static Vector3 Unit(Vector3 v) => (v * 1e6f).normalized;

        int Corner(Vector3 p, Vector3 n, Color c)
        {
            heap.verts.Add(p);
            heap.normals.Add(n);
            heap.colours.Add(c);
            float up = Mathf.Max(0f, p.y - foot);
            heap.kinds.Add(new Vector4(sway * up, stuff, own, up));
            return heap.verts.Count - 1;
        }
        void Tri(int a, int b, int c) { heap.tris.Add(a); heap.tris.Add(b); heap.tris.Add(c); }
        void Flat(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            var n = Unit(Vector3.Cross(b - a, c - a));
            Tri(Corner(a, n, ca), Corner(b, n, cb), Corner(c, n, cc));
        }

        /// A net of corners, smooth: rows along v, closed round u.
        void Net(int round, int rows, System.Func<float, float, Vector3> on, System.Func<float, Color> dye, bool closed = true)
        {
            int k = heap.verts.Count;
            const float e = 0.004f;
            (round, rows) = (round * finer, rows * finer);
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= round; i++)
                {
                    float u = i / (float)round, v = j / (float)rows, w = Mathf.Clamp(v, 0.02f, 0.98f);
                    var n = Unit(Vector3.Cross(on(u, w + e) - on(u, w - e), on(u + e, w) - on(u - e, w)));
                    Corner(on(u, v), n, dye(v));
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < round; i++) { int a = k + j * (round + 1) + i, b = a + round + 1; Tri(a, b, a + 1); Tri(a + 1, b, b + 1); }
        }

        static float Bumps(Vector3 p) => Mathf.PerlinNoise(p.x + 91.3f, p.y + p.z * 0.71f + 37.7f) + Mathf.PerlinNoise(p.z + 13.9f, p.x * 0.63f + p.y + 71.1f) - 1f;

        /// A lump: round, or as rough as you like.
        void Blob(Vector3 at, Quaternion turn, Vector3 size, float rough, Color low, Color high, int fine = 9)
        {
            float s = own * 40f;
            Net(fine + 2, fine, (u, v) =>
            {
                float a = v * Mathf.PI, b = -u * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                float k = 1f + rough * (Bumps(d * 1.35f + Vector3.one * s) * 1.1f + Bumps(d * 3.1f + Vector3.one * (s + 7f)) * 0.42f);
                return at + turn * Vector3.Scale(d * k, size);
            }, v => Color.Lerp(high, low, v));
        }

        /// A bent tube: where it goes and how thick it is, both by how far along (0..1).
        void Tube(int round, int rows, System.Func<float, Vector3> way, System.Func<float, float> thick, System.Func<float, Color> dye, float rough = 0f)
        {
            float s = own * 40f;
            var x = Vector3.right;
            var from = (way(0.02f) - way(0f)).normalized;
            if (Mathf.Abs(Vector3.Dot(x, from)) > 0.8f) x = Mathf.Abs(from.z) > 0.8f ? Vector3.up : Vector3.forward;
            // (Each ring's own directions, worked out once.)
            const int fine = 48;
            var ax = new Vector3[fine + 1];
            var ay = new Vector3[fine + 1];
            for (int i = 0; i <= fine; i++)
            {
                float t = i / (float)fine;
                var d = (way(Mathf.Min(1f, t + 0.02f)) - way(Mathf.Max(0f, t - 0.02f))).normalized;
                x = Vector3.ProjectOnPlane(x, d).normalized;
                (ax[i], ay[i]) = (x, Vector3.Cross(d, x));
            }
            Net(round, rows, (u, v) =>
            {
                float t = Mathf.Clamp01(v), g = t * fine;
                int i = Mathf.Min(fine - 1, (int)g);
                Vector3 p = way(t), rx = Vector3.Lerp(ax[i], ax[i + 1], g - i), ry = Vector3.Lerp(ay[i], ay[i + 1], g - i);
                float a = -u * Mathf.PI * 2f, r = thick(t);
                var d = rx * Mathf.Cos(a) + ry * Mathf.Sin(a);
                if (rough > 0f) r *= 1f + rough * (Bumps(p * 0.31f + d * 0.8f + Vector3.one * s) + 0.5f * Bumps(p * 0.9f + d * 1.7f + Vector3.one * s));
                return p + d * r;
            }, dye);
        }

        /// A pointed crystal with six flat sides.
        void Prism(Vector3 at, Vector3 way, float len, float wide, Color low, Color high, int sides = 6)
        {
            way.Normalize();
            var x = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var z = Vector3.Cross(way, x);
            float lean = R(0.72f, 0.88f);
            var tip = at + way * len + x * wide * R(-0.4f, 0.4f);
            Vector3 On(int i, float up, float w) { float a = i * Mathf.PI * 2f / sides + own; return at + way * (len * up) + (x * Mathf.Cos(a) + z * Mathf.Sin(a)) * wide * w; }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = On(i, 0f, 0.82f), b = On(i + 1, 0f, 0.82f), c = On(i, lean, 1f), d = On(i + 1, lean, 1f);
                var mid = Color.Lerp(low, high, 0.7f) * R(0.86f, 1.12f);
                Flat(a, c, b, low, mid, low);
                Flat(b, c, d, low, mid, mid);
                Flat(c, tip, d, mid, high, mid);
            }
        }

        /// A leaf, seen from both sides: along its way, so wide in its middle.
        void Leaf(System.Func<float, Vector3> way, Vector3 side, float wide, Color low, Color high, int rows = 5)
        {
            int k = heap.verts.Count;
            for (int i = 0; i <= rows; i++)
            {
                float t = i / (float)rows;
                Vector3 p = way(t), d = (way(Mathf.Min(1f, t + 0.05f)) - way(Mathf.Max(0f, t - 0.05f))).normalized, n = Vector3.Cross(d, side).normalized;
                if (n.y < 0f) n = -n;
                var w = side * (wide * Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.08f + t * 0.92f)));
                var c = Color.Lerp(low, high, t);
                Corner(p - w, (n - side * 0.35f).normalized, c);
                Corner(p + w, (n + side * 0.35f).normalized, c);
            }
            for (int i = 0; i < rows; i++) { int a = k + i * 2; Tri(a, a + 2, a + 1); Tri(a + 1, a + 2, a + 3); }
        }

        // ---------- Colors ----------

        static Color Turn(Color c, float hue, float sat, float val) { Color.RGBToHSV(c, out float h, out float s, out float v); return Color.HSVToRGB(Mathf.Repeat(h + hue, 1f), Mathf.Clamp01(s * sat), Mathf.Clamp01(v * val)); }
        Color stoneLow, stoneHigh;

        // ---------- A kind of growth ----------

        class Sort
        {
            public int shape;
            public float size, stuff, sway;
            public Color stem, body, tip, lamp;
            public bool shines;
        }
        Sort[] sorts;

        /// The planet's own three: a tall one, a middle one, a small one, each of another shape and color.
        void Choose()
        {
            bool living = plan.life > 0.3f;
            // (What has no life has growths of stone and crystal: other shapes.)
            var shapes = new List<int>(living ? plan.kind switch
            {
                PlanetKind.Bloom => new[] { 14, 14, 13, 12, 7, 2, 1 },
                PlanetKind.Marsh => new[] { 13, 15, 0, 12, 4, 15, 2 },
                PlanetKind.Glow => new[] { 0, 1, 13, 3, 8, 14, 4 },
                PlanetKind.Spring => new[] { 12, 3, 5, 7, 9, 6 },
                _ => new[] { 0, 1, 2, 3, 4, 6, 7, 8, 9, 12, 13, 14, 15 },
            } : plan.kind == PlanetKind.Crystal || plan.kind == PlanetKind.Ice ? new[] { 5, 9, 10, 11 } : new[] { 3, 5, 6, 8, 9, 11 });
            sorts = new Sort[3];
            float far = R(0.3f, 0.62f);
            for (int i = 0; i < 3; i++)
            {
                int n = dice.Next(shapes.Count);
                // (A tall one that isn't just a tuft; a small one that isn't a tree.)
                if (living && i == 0) while (shapes[n] == 2 || shapes[n] == 9 || shapes[n] == 15) n = dice.Next(shapes.Count);
                var s = sorts[i] = new Sort { shape = shapes[n], size = i == 0 ? R(5f, 9.5f) : i == 1 ? R(1.7f, 3f) : R(0.5f, 0.95f) };
                shapes.RemoveAll(x => x == s.shape);
                if (living)
                {
                    // Each its own color, away from the ground's.
                    var c = Turn(plan.mid, i == 0 ? far : i == 1 ? -far * 0.6f : far * 0.45f + 0.5f, R(0.9f, 1.4f), R(1f, 1.35f));
                    (s.stem, s.body, s.tip) = (AtLeast(Color.Lerp(plan.low, c, 0.35f) * 0.8f, 0.34f), AtLeast(c, 0.5f), AtLeast(Turn(c, R(-0.09f, 0.09f), 0.65f, 1.35f), 0.62f));
                    (s.stuff, s.sway) = (Plant, i == 0 ? 0.012f : 0.06f);
                }
                else
                {
                    var c = Color.Lerp(plan.high, plan.mid, R(0f, 0.7f));
                    if (i > 0) c = Turn(c, R(-0.12f, 0.12f), 1.25f, 1.05f);
                    (s.stem, s.body, s.tip) = (Color.Lerp(plan.low, c, 0.4f), c, Color.Lerp(c, Color.white, 0.35f));
                    s.stuff = plan.kind == PlanetKind.Crystal || plan.kind == PlanetKind.Ice || plan.kind == PlanetKind.Amber ? Glass : Stone;
                }
                s.shines = i != 1 ? R(0f, 1f) < (living ? 0.45f : 0.2f) : R(0f, 1f) < 0.3f;
                if (plan.kind == PlanetKind.Glow) s.shines = true;
                s.lamp = plan.glow.a > 0.1f && !living ? new Color(plan.glow.r, plan.glow.g, plan.glow.b) : Turn(s.body, 0.42f, 0.8f, 1.6f) * 1.6f;
            }
        }

        /// The same color, but never so dark that one sees only its outline (nor so pure that a sun of another color can't light it).
        static Color AtLeast(Color c, float bright) { Color.RGBToHSV(c, out float h, out float s, out float v); return Color.HSVToRGB(h, Mathf.Min(s, 0.74f), Mathf.Max(v, bright)); }

        /// One of them, this big, standing there.
        void Grow(Sort s, Vector3 at, float size)
        {
            At(at);
            (stuff, sway) = (s.stuff, s.sway);
            float h = s.size * size, turn = R(0f, 6.283f);
            Vector3 Out(float a, float r = 1f) => new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            Color dark = s.stem, c = s.body, tip = s.tip;
            void Lamp(Vector3 p, float r) { float was = stuff; stuff = s.shines ? Shine : was; Blob(p, Quaternion.identity, Vector3.one * r, 0f, s.shines ? s.lamp : c, s.shines ? s.lamp : tip, 6); stuff = was; }
            var lean = Out(turn, h * R(0.03f, 0.16f));
            at.y -= 0.12f * Mathf.Min(1f, h * 0.3f);
            System.Func<float, Vector3> up = t => at + Vector3.up * h * t + lean * t * t;
            switch (s.shape)
            {
                case 0:
                {
                    // A parasol on a stalk, or two of them one over the other.
                    Tube(8, 8, up, t => h * Mathf.Lerp(0.05f, 0.026f, t), t => Color.Lerp(dark, c, t));
                    int many = 1 + dice.Next(3);
                    for (int i = 0; i < many; i++)
                    {
                        float t = 1f - i * 0.27f, wide = h * (0.34f + i * 0.05f) * R(0.85f, 1.15f), thick = h * 0.13f;
                        var p = up(t);
                        Net(16, 7, (u, v) => { float a = -u * 6.2832f, r = Mathf.Sin(Mathf.Min(1f, v * 1.25f) * 1.5708f) * (v > 0.8f ? 1f - (v - 0.8f) * 4.6f : 1f); return p + new Vector3(Mathf.Cos(a) * r * wide, v > 0.8f ? -thick * (0.95f - (v - 0.8f) * 2.4f) : -thick * v * v * 1.5f, Mathf.Sin(a) * r * wide); }, v => v > 0.8f ? dark : Color.Lerp(tip, c, v));
                        if (s.shines) for (int k = 0; k < 6; k++) Lamp(p + Out(k * 1.047f + turn, wide * 0.72f) + Vector3.down * thick * 1.25f, h * 0.02f);
                    }
                    break;
                }
                case 1:
                    // Bulbs on bent stalks.
                    for (int k = 0, n = 4 + dice.Next(4); k < n; k++)
                    {
                        float a = turn + k * 6.283f / n, tall = h * R(0.55f, 1f), far = h * R(0.12f, 0.36f);
                        var o = Out(a);
                        System.Func<float, Vector3> way = t => at + Vector3.up * tall * Mathf.Sin(t * 1.75f) / Mathf.Sin(1.5708f) + o * far * t * t;
                        Tube(6, 7, way, t => h * Mathf.Lerp(0.03f, 0.016f, t), t => Color.Lerp(dark, c, t));
                        Lamp(way(1f), h * R(0.06f, 0.1f));
                    }
                    break;
                case 2:
                    // A fountain of long leaves.
                    for (int k = 0, n = 10 + dice.Next(5); k < n; k++)
                    {
                        float a = turn + k * 2.4f, far = h * R(0.5f, 0.95f), tall = h * R(0.7f, 1f);
                        var o = Out(a);
                        Leaf(t => at + o * far * t + Vector3.up * tall * (1.9f * t - 1.35f * t * t), Vector3.Cross(o, Vector3.up), h * 0.075f, dark, k % 3 == 0 ? tip : c, 6);
                    }
                    break;
                case 3:
                {
                    // A snail's coil that grows upward and thinner.
                    float wind = R(2.2f, 3.4f);
                    Tube(9, 44, t => up(t) + Out(turn + t * wind * 6.283f, h * 0.2f * (1f - t * 0.92f)), t => h * Mathf.Lerp(0.085f, 0.012f, t), t => Color.Lerp(dark, Mathf.Repeat(t * 9f, 1f) < 0.5f ? c : tip, Mathf.Clamp01(t * 5f)));
                    if (s.shines) Lamp(up(1f), h * 0.035f);
                    break;
                }
                case 4:
                    // It branches like coral.
                    void Branch(Vector3 from, Vector3 way, float len, float thick, int left)
                    {
                        var side = Out(R(0f, 6.283f), len * 0.2f);
                        var to = from + way * len;
                        Tube(7, 4, t => Vector3.Lerp(from, to, t) + side * Mathf.Sin(t * 3.1416f) * 0.5f, t => thick * Mathf.Lerp(1f, 0.72f, t), t => Color.Lerp(Color.Lerp(tip, c, left / 3f), Color.Lerp(tip, c, (left + 1) / 3f), 1f - t));
                        if (left == 0) { Lamp(to, thick * (s.shines ? 1.3f : 0.85f)); return; }
                        for (int k = 0, n = left == 3 ? 3 : 2; k < n; k++) Branch(to, (way + Out(R(0f, 6.283f), 0.75f) + Vector3.up * 0.25f).normalized, len * R(0.62f, 0.85f), thick * 0.72f, left - 1);
                    }
                    Branch(at, (Vector3.up + lean / h).normalized, h * 0.33f, h * 0.05f, 3);
                    break;
                case 5:
                    // Pipes, open at the top.
                    for (int k = 0, n = 5 + dice.Next(5); k < n; k++)
                    {
                        float r = h * R(0.06f, 0.11f), tall = h * R(0.3f, 1f);
                        var p = at + Out(turn + k * 2.4f, h * 0.075f * Mathf.Sqrt(k) * 1.5f);
                        Net(10, 7, (u, v) => { float a = -u * 6.2832f, w = v < 0.6f ? 1f + 0.2f * v : v < 0.75f ? 1.12f : 0.62f; return p + new Vector3(Mathf.Cos(a) * r * w, v < 0.65f ? tall * v / 0.65f : tall * (1f - (v - 0.65f) * 0.9f), Mathf.Sin(a) * r * w); }, v => v > 0.7f ? dark * 0.5f : Color.Lerp(dark, v > 0.55f ? tip : c, v * 1.8f));
                    }
                    break;
                case 6:
                {
                    // Balls on balls.
                    float r = h * 0.2f, y = 0f;
                    for (int k = 0; k < 5 && r > h * 0.05f; k++)
                    {
                        Blob(at + Vector3.up * (y + r * 0.8f) + lean * (y / h), Quaternion.Euler(0f, k * 50f, 0f), new Vector3(r, r * 0.92f, r), s.stuff == Stone ? 0.16f : 0.05f, Color.Lerp(dark, c, k * 0.3f), k % 2 == 0 ? c : tip, 8);
                        y += r * 1.55f;
                        r *= R(0.68f, 0.86f);
                    }
                    if (s.shines) Lamp(at + Vector3.up * y + lean * (y / h), h * 0.05f);
                    break;
                }
                case 7:
                {
                    // A great fan, like a feather.
                    var side = Out(turn);
                    var ahead = Vector3.Cross(side, Vector3.up);
                    for (int k = -6; k <= 6; k++)
                    {
                        float a = k * 0.19f, l = h * (1f - Mathf.Abs(k) * 0.045f);
                        var d = side * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a);
                        Leaf(t => at + d * l * t + ahead * h * 0.16f * t * t, (side * Mathf.Cos(a) - Vector3.up * Mathf.Sin(a)).normalized, h * 0.07f, dark, (k & 1) == 0 ? c : tip, 5);
                        if (s.shines && (k & 1) == 0) Lamp(at + d * l + ahead * h * 0.16f, h * 0.018f);
                    }
                    break;
                }
                case 8:
                {
                    // Hoops, one through the other.
                    float r = h * 0.36f;
                    var mid = at + Vector3.up * (h * 0.52f) + lean * 0.3f;
                    for (int k = 0; k < 2 + dice.Next(2); k++)
                    {
                        float a = turn + k * R(1f, 1.6f), big = r * (1f + k * 0.3f);
                        Tube(8, 22, t => mid + Vector3.up * (big - r) + Out(a, Mathf.Sin(t * 6.2832f) * big) - Vector3.up * Mathf.Cos(t * 6.2832f) * big, t => h * 0.035f, t => Color.Lerp(dark, k % 2 == 0 ? c : tip, Mathf.Sin(t * 3.1416f) * 1.4f));
                    }
                    Tube(7, 3, t => Vector3.Lerp(at, mid - Vector3.up * r, t), t => h * Mathf.Lerp(0.06f, 0.035f, t), t => dark);
                    if (s.shines) Lamp(mid, h * 0.07f);
                    break;
                }
                case 9:
                    // Spikes all round.
                    for (int k = 0, n = 13; k < n; k++)
                    {
                        float a = turn + k * 2.4f, k1 = k / (float)n, l = h * Mathf.Lerp(1f, 0.55f, k1);
                        var d = (Vector3.up * Mathf.Lerp(1.3f, 0.18f, k1) + Out(a)).normalized;
                        Tube(5, 3, t => at + d * l * t, t => h * 0.055f * (1f - t * 0.96f), t => Color.Lerp(dark, k % 2 == 0 ? c : tip, t * 1.2f));
                    }
                    break;
                case 10:
                    // A bunch of crystals.
                    for (int k = 0, n = 5 + dice.Next(4); k < n; k++) Prism(at + Out(k * 2.4f, h * 0.05f * k * 0.4f), Vector3.up + Out(turn + k * 2.4f, 0.09f * k), h * R(0.8f, 1f) * (1f - k * 0.08f), h * 0.075f, dark, k % 2 == 0 ? c : tip);
                    break;
                case 12:
                {
                    // Floors of leaves on one stem, smaller and smaller, their edges turned up.
                    Tube(8, 6, up, t => h * Mathf.Lerp(0.045f, 0.018f, t), t => Color.Lerp(dark, c * 0.7f, t));
                    int floors = 4 + dice.Next(3);
                    for (int i = 0; i < floors; i++)
                    {
                        float t = Mathf.Lerp(0.3f, 1f, i / (floors - 1f)), wide = h * Mathf.Lerp(0.36f, 0.12f, i / (floors - 1f)) * R(0.9f, 1.1f), twist = i * 0.7f;
                        var p = up(t);
                        Net(18, 5, (u, v) => { float a = -u * 6.2832f, w = wide * v * (1f + 0.16f * Mathf.Cos(a * 5f + twist) * v); return p + new Vector3(Mathf.Cos(a) * w, h * 0.055f * (v * v * 1.7f - 0.4f * v), Mathf.Sin(a) * w); }, v => Color.Lerp(dark, v > 0.75f ? tip : c, 0.35f + v));
                        if (s.shines) for (int k = 0; k < 5; k++) Lamp(p + Out(k * 1.2566f + twist, wide * 0.9f) + Vector3.up * h * 0.04f, h * 0.014f);
                    }
                    break;
                }
                case 13:
                {
                    // Bent over, with threads that hang down from it.
                    var o = Out(turn);
                    System.Func<float, Vector3> way = t => at + Vector3.up * h * 0.92f * Mathf.Sin(t * 1.9f) + o * h * 0.6f * t * t;
                    Tube(9, 14, way, t => h * Mathf.Lerp(0.06f, 0.012f, t), t => Color.Lerp(dark, c, t));
                    for (int b = 0; b < 3; b++)
                    {
                        var side = Quaternion.Euler(0f, b * 120f - 120f, 0f) * o;
                        float from = 0.55f + b * 0.1f;
                        System.Func<float, Vector3> limb = t => way(from) + side * h * 0.42f * t + Vector3.up * h * (0.24f * t - 0.32f * t * t);
                        if (b > 0) Tube(6, 7, limb, t => h * Mathf.Lerp(0.024f, 0.008f, t), t => Color.Lerp(dark, c, 0.5f + t * 0.5f));
                        for (int k = 0; k < 7; k++)
                        {
                            float t = 0.3f + k * 0.11f, len = h * R(0.22f, 0.5f);
                            var p = b > 0 ? limb(t) : way(0.45f + 0.09f * k);
                            len = Mathf.Min(len, (p.y - at.y) * 0.8f);
                            var bend = Out(R(0f, 6.283f), len * 0.06f);
                            Leaf(q => p + Vector3.down * len * q + bend * Mathf.Sin(q * 3f), Vector3.Cross(side, Vector3.up), h * 0.016f, c, tip, 4);
                            if (s.shines || k % 2 == 0) Lamp(p + Vector3.down * len + bend * 0.14f, h * (s.shines ? 0.015f : 0.02f));
                        }
                    }
                    break;
                }
                case 14:
                {
                    // One great flower: petals round petals, and a heart.
                    var head = up(1f);
                    float open = R(0.7f, 1.15f), big = h * R(0.3f, 0.42f);
                    Tube(7, 6, up, t => h * Mathf.Lerp(0.032f, 0.022f, t), t => Color.Lerp(dark, plan.low, 0.3f));
                    for (int ring = 0; ring < 3; ring++)
                        for (int k = 0, n = 8 - ring * 2; k < n; k++)
                        {
                            float a = turn + (k + ring * 0.5f) * 6.283f / n, r = big * (1f - ring * 0.24f), lift = 0.25f + ring * 0.55f;
                            var o = Out(a);
                            Leaf(t => head + o * r * t * open + Vector3.up * r * lift * (t * 1.5f - t * t * (0.95f - ring * 0.2f)), Vector3.Cross(o, Vector3.up), r * 0.34f, Color.Lerp(c, tip, ring * 0.3f), ring == 0 ? c : tip, 6);
                        }
                    Lamp(head + Vector3.up * big * 0.14f, big * 0.17f);
                    for (int k = 0; k < 3; k++) { var o = Out(turn + k * 2.1f); float t0 = 0.12f + k * 0.12f; var p = up(t0); Leaf(t => p + o * h * 0.26f * t + Vector3.up * h * (0.2f * t - 0.16f * t * t), Vector3.Cross(o, Vector3.up), h * 0.05f, dark, plan.low * 1.4f, 4); }
                    break;
                }
                case 15:
                    // Reeds with heavy heads.
                    for (int k = 0, n = 9 + dice.Next(6); k < n; k++)
                    {
                        float a = turn + k * 2.4f, far = h * 0.05f * Mathf.Sqrt(k), tall = h * R(0.6f, 1f);
                        var p = at + Out(a, far);
                        var o = Out(a, tall * R(0.05f, 0.18f));
                        if (k % 3 == 2) { Leaf(t => p + Vector3.up * tall * t * 0.9f + o * 2f * t * t, Vector3.Cross(o, Vector3.up).normalized, h * 0.02f, dark, c, 5); continue; }
                        Tube(5, 4, t => p + Vector3.up * tall * t + o * t * t, t => h * 0.009f, t => Color.Lerp(dark, c, t));
                        var top = p + Vector3.up * tall * 0.93f + o * 0.86f;
                        float was = stuff;
                        if (s.shines) stuff = Shine;
                        Blob(top, Quaternion.identity, new Vector3(h * 0.024f, h * 0.085f, h * 0.024f), 0f, s.shines ? s.lamp : dark, s.shines ? s.lamp : tip, 6);
                        stuff = was;
                    }
                    break;
                default:
                    // Thin plates, leaning.
                    for (int k = 0, n = 4 + dice.Next(3); k < n; k++)
                    {
                        var turnTo = Quaternion.Euler(R(-24f, 24f), turn * 57f + R(-25f, 25f), R(-26f, 26f));
                        Blob(at + Out(turn, (k - n * 0.5f) * h * 0.12f) + Vector3.up * h * 0.32f, turnTo, new Vector3(h * R(0.26f, 0.42f), h * R(0.42f, 0.7f), h * 0.035f), 0.12f, dark, k % 2 == 0 ? c : tip, 8);
                    }
                    break;
            }
        }

        // ---------- Big things of the land ----------

        void Boulder(Vector3 at, float r, List<Landforms.Rock> all)
        {
            At(at);
            sway = 0f;
            var turn = Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f));
            float tint = R(0.8f, 1.15f);
            Color low = stoneLow * tint, high = stoneHigh * tint;
            switch (plan.kind)
            {
                case PlanetKind.Crystal:
                case PlanetKind.Ice:
                    // They stick out of the ground in bunches.
                    stuff = Glass;
                    for (int k = 0, n = 3 + dice.Next(4); k < n; k++) Prism(at + Vector3.down * r * 0.3f, new Vector3(R(-0.7f, 0.7f), 1f, R(-0.7f, 0.7f)), r * R(1.2f, 2.9f), r * R(0.24f, 0.46f), low, high);
                    break;
                case PlanetKind.Ash:
                    // Black columns, cut off at different heights.
                    stuff = Stone;
                    for (int k = 0; k < 9; k++)
                    {
                        float a = k * 2.4f, h = r * R(0.6f, 2f), w = r * 0.3f;
                        var p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * 0.31f * Mathf.Sqrt(k);
                        for (int i = 0; i < 6; i++)
                        {
                            float b = i * 1.0472f, b1 = b + 1.0472f;
                            Vector3 x = p + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * w, y = p + new Vector3(Mathf.Cos(b1), 0f, Mathf.Sin(b1)) * w, u = Vector3.up * h, d = Vector3.down * r * 0.5f;
                            Flat(x + d, x + u, y + d, low, high, low);
                            Flat(y + d, x + u, y + u, low, high, high);
                            Flat(x + u, p + u, y + u, high, high, high);
                        }
                    }
                    break;
                case PlanetKind.Amber:
                    stuff = Glass;
                    Blob(at + Vector3.up * r * 0.35f, turn, new Vector3(r, r * R(0.7f, 1.3f), r * 0.9f), 0.12f, low, high, 11);
                    Blob(at + new Vector3(r * 0.9f, r * 0.05f, 0f), turn, Vector3.one * r * 0.5f, 0.1f, low, high, 8);
                    break;
                case PlanetKind.Salt:
                    stuff = Stone;
                    // Plates of salt pushed up on end.
                    for (int k = 0; k < 4; k++) Blob(at + new Vector3(R(-0.5f, 0.5f) * r, r * 0.3f, R(-0.5f, 0.5f) * r), Quaternion.Euler(R(-40f, 40f), R(0f, 360f), R(-40f, 40f)), new Vector3(r, r * 0.8f, r * 0.14f), 0.1f, low, high, 7);
                    break;
                case PlanetKind.Marble:
                    // Drums and blocks, as if somebody had been at work.
                    stuff = Stone;
                    if (R(0f, 1f) < 0.5f) Drum(at + Vector3.up * r * 0.4f - turn * Vector3.forward * r * 1.1f, at + Vector3.up * r * 0.4f + turn * Vector3.forward * r * 1.1f, r * 0.62f, low, high);
                    else Blob(at + Vector3.up * r * 0.25f, turn, new Vector3(r, r * 0.8f, r * 0.9f), 0.2f, low, high, 10);
                    break;
                case PlanetKind.Rust:
                {
                    // Scraps: a bent sheet, a pipe, a wheel.
                    stuff = Stone;
                    int what = dice.Next(3);
                    if (what == 0) Net(10, 5, (u, v) => { float a = u * 2.6f + own * 6f; return at + new Vector3(Mathf.Cos(a) * r, v * r * 1.7f - r * 0.3f, Mathf.Sin(a) * r) + turn * Vector3.forward * v * r * 0.5f; }, v => Color.Lerp(low, high, v));
                    else if (what == 1) Tube(10, 8, t => at + turn * Vector3.forward * r * 3f * (t - 0.4f) + Vector3.up * r * (0.3f + t), t => r * 0.34f * (t % 0.34f < 0.08f ? 1.3f : 1f), t => Color.Lerp(low, high, t));
                    else { var x = turn * Vector3.right; var y = Vector3.Cross(x, turn * Vector3.forward); Tube(8, 26, t => at + Vector3.up * r * 0.5f + (x * Mathf.Cos(t * 6.2832f) + y * Mathf.Sin(t * 6.2832f)) * r, t => r * (Mathf.Repeat(t * 13f, 1f) < 0.5f ? 0.2f : 0.13f), t => Color.Lerp(low, high, t)); }
                    break;
                }
                case PlanetKind.Glow:
                    stuff = Stone;
                    Blob(at + Vector3.up * r * 0.22f, turn, new Vector3(r, r * R(0.7f, 1.2f), r), 0.3f, low, high, 10);
                    // (Small lamps of moss on it.)
                    stuff = Shine;
                    for (int k = 0; k < 5; k++) { var d = Quaternion.Euler(R(-80f, 10f), R(0f, 360f), 0f) * Vector3.forward; Blob(at + Vector3.up * r * 0.22f + d * r * 0.95f, Quaternion.identity, Vector3.one * r * R(0.04f, 0.1f), 0f, new Color(plan.glow.r, plan.glow.g, plan.glow.b), new Color(plan.glow.r, plan.glow.g, plan.glow.b), 5); }
                    break;
                case PlanetKind.Spring:
                    // Heaps of thin plates that the water left.
                    stuff = Stone;
                    for (int k = 0; k < 4; k++) Blob(at + Vector3.up * r * (k * 0.34f) + turn * Vector3.right * r * 0.1f * k, Quaternion.Euler(0f, k * 70f, 0f), new Vector3(r * (1.15f - k * 0.2f), r * 0.24f, r * (1.05f - k * 0.2f)), 0.12f, low, Color.Lerp(high, Color.white, 0.2f), 9);
                    break;
                case PlanetKind.Bloom:
                case PlanetKind.Marsh:
                case PlanetKind.Moss:
                    stuff = Plant;
                    Blob(at + Vector3.up * r * 0.2f, turn, new Vector3(r, r * 0.8f, r), 0.18f, plan.low, Color.Lerp(plan.mid, plan.high, R(0f, 1f)), 10);
                    break;
                default:
                    stuff = Stone;
                    Blob(at + Vector3.up * r * 0.22f, turn, new Vector3(r * R(0.85f, 1.2f), r * R(0.6f, 1.05f), r * R(0.8f, 1.15f)), 0.36f, low, high, 10);
                    break;
            }
            if (r > 0.55f) all?.Add(new Landforms.Rock { at = new Vector2(at.x, at.z), radius = r * 0.92f, top = at.y + r * (plan.kind == PlanetKind.Crystal || plan.kind == PlanetKind.Ice ? 2f : 1.1f), foot = at.y - r });
        }

        void Needle(Vector3 at, float h, float r, List<Landforms.Rock> all, bool fine = true)
        {
            At(at);
            (stuff, sway) = (plan.kind == PlanetKind.Crystal || plan.kind == PlanetKind.Ice || plan.kind == PlanetKind.Amber ? Glass : Stone, 0f);
            float bent = h * R(0f, 0.1f), a = R(0f, 6.283f), waist = R(0.25f, 0.6f);
            if (stuff == Glass && plan.kind != PlanetKind.Amber)
            {
                Prism(at + Vector3.down * 2f, new Vector3(R(-0.16f, 0.16f), 1f, R(-0.16f, 0.16f)), h + 2f, r, stoneLow, stoneHigh);
                for (int k = 0; k < 4; k++) Prism(at + Vector3.down, new Vector3(R(-0.6f, 0.6f), 1f, R(-0.6f, 0.6f)), h * R(0.2f, 0.5f), r * R(0.4f, 0.7f), stoneLow, stoneHigh);
            }
            else Tube(fine ? 13 : 8, fine ? 18 : 8, t => at + Vector3.up * ((h + 2f) * t - 2f) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * bent * t * t, t => r * Mathf.Lerp(1.45f, 0.1f, Mathf.Pow(t, waist)) * (1f + 0.13f * Mathf.Sin(t * h * 0.9f + a)) + 0.12f, t => Color.Lerp(stoneLow, stoneHigh, t + 0.16f * Mathf.Sin(t * h * 1.3f)), fine ? 0.24f : 0f);
            all?.Add(new Landforms.Rock { at = new Vector2(at.x, at.z), radius = r * 1.2f, top = at.y + h, foot = at.y - 2f });
        }

        void Arch(Vector3 at, float wide, float high, float thick, float turn, List<Landforms.Rock> all, bool fine = true)
        {
            At(at);
            (stuff, sway) = (plan.kind == PlanetKind.Crystal || plan.kind == PlanetKind.Ice || plan.kind == PlanetKind.Amber ? Glass : Stone, 0f);
            var side = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            float a = GroundAt(at.x - side.x * wide, at.z - side.z * wide), b = GroundAt(at.x + side.x * wide, at.z + side.z * wide);
            var bow = new Vector3(-side.z, 0f, side.x) * wide * R(-0.25f, 0.25f);
            Vector3 Way(float t)
            {
                float g = Mathf.PI * (1f - t);
                return new Vector3(at.x, Mathf.Lerp(a, b, t) - 2.5f + (high + 2.5f) * Mathf.Pow(Mathf.Sin(g), 0.72f), at.z) + side * (Mathf.Cos(g) * wide) + bow * Mathf.Sin(g);
            }
            Tube(fine ? 14 : 8, fine ? 30 : 12, Way, t => thick * (1f + 0.75f * Mathf.Pow(Mathf.Abs(t * 2f - 1f), 3f)), t => Color.Lerp(stoneLow, stoneHigh, 0.35f + 0.55f * Mathf.Sin(t * Mathf.PI) + 0.15f * Mathf.Sin(t * 31f)), fine ? 0.26f : 0f);
            if (all == null) return;
            // (One can walk through under it.)
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                var p = Way(t);
                float g = GroundAt(p.x, p.z);
                if (p.y - thick * 1.25f > g + 3.2f) all.Add(new Landforms.Rock { at = new Vector2(p.x, p.z), radius = thick, top = p.y + thick, foot = p.y - thick * 1.1f });
                else all.Add(new Landforms.Rock { at = new Vector2(p.x, p.z), radius = thick * 1.3f, top = p.y + thick, foot = g - 2f });
            }
        }

        // ---------- The one great thing to see ----------

        /// Four corners, both sides of nothing: a flat stone.
        void Block(Vector3 foot, Quaternion turn, Vector3 size, Color low, Color high)
        {
            Vector3 P(int x, int y, int z) => foot + turn * new Vector3(x * size.x * 0.5f, y * size.y, z * size.z * 0.5f);
            foreach (var (a, b, c, d) in new[] { (P(-1, 0, -1), P(-1, 1, -1), P(1, 1, -1), P(1, 0, -1)), (P(1, 0, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, 0, 1)), (P(-1, 0, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, 0, -1)), (P(1, 0, -1), P(1, 1, -1), P(1, 1, 1), P(1, 0, 1)), (P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1)) })
            {
                Color ca = Color.Lerp(low, high, a.y > foot.y + size.y * 0.5f ? 1f : 0.2f), cb = Color.Lerp(low, high, 1f);
                Flat(a, b, c, ca, cb, cb);
                Flat(a, c, d, ca, cb, ca);
            }
        }

        /// A round stone, cut flat at both ends.
        void Drum(Vector3 from, Vector3 to, float r, Color low, Color high, int round = 14)
        {
            Tube(round, 4, t => Vector3.Lerp(from, to, t), t => r * (1f - 0.1f * t), t => Color.Lerp(low, high, 0.4f + t * 0.6f), 0.04f);
            var d = (to - from).normalized;
            var x = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var z = Vector3.Cross(d, x);
            foreach (int end in new[] { 0, 1 })
            {
                var p = end == 0 ? from : to;
                float w = r * (end == 0 ? 1.03f : 0.93f);
                int k = Corner(p, end == 0 ? -d : d, high);
                for (int i = 0; i <= round; i++) { float a = i * 6.2832f / round; Corner(p + (x * Mathf.Cos(a) + z * Mathf.Sin(a)) * w, end == 0 ? -d : d, Color.Lerp(low, high, 0.7f)); }
                for (int i = 1; i <= round; i++) Tri(k, k + i, k + i + 1);
            }
        }

        void Marvel(System.Func<float, float, float, float, float, Vector3?> spot, List<Landforms.Rock> all)
        {
            float Ground(Vector3 p) => GroundAt(p.x, p.z);
            void Solid(Vector3 p, float r, float high) => all.Add(new Landforms.Rock { at = new Vector2(p.x, p.z), radius = r, top = p.y + high, foot = p.y - 3f });
            // (Before the first view out of the ship, or a little to its side.)
            var here = spot(58f, 105f, 12f, 1f, 0.75f) ?? spot(50f, 160f, 6f, 0.3f, 0.6f);
            if (here == null) return;
            var at = here.Value;
            At(at);
            sway = 0f;
            (wonderAt, wonderSize) = (at, 14f);
            var lamp = plan.glow.a > 0.1f ? new Color(plan.glow.r, plan.glow.g, plan.glow.b) : Color.HSVToRGB(Mathf.Repeat(plan.seed.y * 0.31f, 1f), 0.6f, 1f) * 2f;
            switch (plan.wonder)
            {
                case Wonder.Floating:
                {
                    // Pieces of the land that hang in the air, with what grew on them.
                    wonderSize = 30f;
                    for (int i = 0; i < 34; i++)
                    {
                        bool close = i < 12;
                        var p = at + new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)) * (close ? 55f : 420f);
                        float r = close ? R(3f, 9f) : R(6f, 26f);
                        if (new Vector2(p.x, p.z).magnitude < 34f + r) continue;
                        p.y = Mathf.Max(0f, Ground(p)) + (close ? R(11f, 34f) : R(26f, 120f)) + r;
                        At(p);
                        (stuff, sway) = (plan.kind == PlanetKind.Crystal || plan.kind == PlanetKind.Ice || plan.kind == PlanetKind.Amber ? Glass : Stone, 0f);
                        foot = p.y - 40f;
                        float s = own * 40f, sharp = R(1.3f, 2.4f);
                        Net(18, 12, (u, v) =>
                        {
                            float a = -u * 6.2832f, w = v < 0.3f ? Mathf.Sqrt(v / 0.3f) : 1f - Mathf.Pow((v - 0.3f) / 0.7f, 1.5f), y = v < 0.3f ? 0.16f * (1f - v / 0.3f) : -sharp * (v - 0.3f) / 0.7f;
                            float k = 1f + 0.36f * Bumps(new Vector3(Mathf.Cos(a) * 1.4f + s, y * 1.6f, Mathf.Sin(a) * 1.4f + s));
                            return p + new Vector3(Mathf.Cos(a) * w * k, y, Mathf.Sin(a) * w * k) * r;
                        }, v => v < 0.27f ? Color.Lerp(plan.mid, plan.high, 0.4f) : Color.Lerp(stoneHigh, stoneLow, v));
                        for (int k = 0; k < (close ? 4 : 2); k++) { float a = R(0f, 6.283f); var top = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * R(0f, 0.6f) + Vector3.up * r * 0.07f; Grow(sorts[k == 0 ? 0 : 1], top, close ? R(0.6f, 1f) : R(1f, 2f)); }
                    }
                    break;
                }
                case Wonder.Bones:
                {
                    // Somebody enormous lay down here long ago.
                    stuff = Stone;
                    wonderSize = 22f;
                    float turn = R(0f, 6.283f), len = R(34f, 48f), high = R(9f, 13f);
                    Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), side = Vector3.Cross(Vector3.up, way);
                    Color old = new Color(0.86f, 0.8f, 0.68f), dark = new Color(0.52f, 0.45f, 0.36f);
                    Vector3 Back(float t) { var p = at + way * (t - 0.5f) * len + side * Mathf.Sin(t * 3f) * 3f; p.y = Ground(p) + high * (0.25f + 0.75f * Mathf.Sin(Mathf.Clamp01(t * 1.15f) * 3.0f)) * (t > 0.9f ? 0.8f : 1f); return p; }
                    finer = 2;
                    Tube(9, 40, Back, t => Mathf.Lerp(0.95f, 0.35f, t) * (Mathf.Repeat(t * 26f, 1f) < 0.55f ? 1.25f : 0.8f), t => Color.Lerp(old, dark, 0.3f * Mathf.Repeat(t * 26f, 1f)));
                    finer = 1;
                    for (int i = 0; i < 9; i++)
                    {
                        float t = 0.2f + i * 0.066f, wide = high * 0.72f * Mathf.Sin(0.7f + i * 0.24f);
                        if (R(0f, 1f) < 0.12f) continue;
                        foreach (int s in new[] { -1, 1 })
                        {
                            var top = Back(t);
                            float down = R(0f, 1f) < 0.2f ? 0.55f : 1f;
                            Vector3 Rib(float q) { float a = q * 2.5f * down; var p = top + side * s * wide * Mathf.Sin(a) + way * q * 2.2f; p.y = Mathf.Lerp(top.y, Ground(top) - 1.4f, (1f - Mathf.Cos(a)) * 0.56f); return p; }
                            Tube(8, 14, Rib, q => Mathf.Lerp(0.5f, 0.2f, q), q => Color.Lerp(old, dark, q * 0.6f));
                            var footAt = Rib(0.82f);
                            Solid(new Vector3(footAt.x, Ground(footAt), footAt.z), 0.7f, 4f);
                        }
                    }
                    // Its head, with two dark eyes and horns.
                    var h = Back(0f) - way * 4.5f;
                    h.y = Ground(h) + 2.4f;
                    var look = Quaternion.LookRotation(-way + Vector3.down * 0.12f);
                    Blob(h, look, new Vector3(3.3f, 2.9f, 4.6f), 0.07f, dark, old, 16);
                    Blob(h + look * new Vector3(0f, -0.8f, 4f), look, new Vector3(1.9f, 1.5f, 3.2f), 0.07f, dark, old, 14);
                    var hole = new Color(0.05f, 0.04f, 0.05f);
                    foreach (int s in new[] { -1, 1 })
                    {
                        Blob(h + look * new Vector3(s * 1.95f, 0.8f, 2.5f), look, new Vector3(1.05f, 1.05f, 0.95f), 0f, hole, hole, 12);
                        var from = h + look * new Vector3(s * 2.1f, 1.8f, -0.8f);
                        int sign = s;
                        Tube(9, 16, q => from + look * new Vector3(sign * (4.6f * Mathf.Sin(q * 1.9f)), 4.4f * q * q + 1.2f * q, -2f * q + 3.4f * q * q), q => Mathf.Lerp(0.8f, 0.07f, q), q => Color.Lerp(dark, old, q));
                        for (int k = 0; k < 4; k++) Prism(h + look * new Vector3(s * (1.45f - k * 0.1f), -1.4f, 3.4f + k * 0.9f), Vector3.down, R(0.8f, 1.5f), 0.25f, old, old);
                    }
                    Solid(new Vector3(h.x, Ground(h), h.z), 3.6f, 5.5f);
                    var nose = h - way * 4f;
                    Solid(new Vector3(nose.x, Ground(nose), nose.z), 2.4f, 4f);
                    break;
                }
                case Wonder.Ruins:
                {
                    // A way between pillars to a great ring; nobody knows who built it.
                    stuff = Stone;
                    wonderSize = 20f;
                    float turn = Mathf.Atan2(-at.z, -at.x);
                    Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), side = Vector3.Cross(Vector3.up, way);
                    var face = Quaternion.LookRotation(way);
                    Color low = Color.Lerp(plan.low, new Color(0.4f, 0.37f, 0.35f), 0.5f), high = Color.Lerp(plan.high, new Color(0.88f, 0.83f, 0.74f), 0.6f);
                    float floor = Ground(at);
                    for (int i = 0; i < 3; i++) Tube(24, 1, t => at + Vector3.up * (floor - at.y - 2.5f + t * (2.7f + i * 0.35f)), t => 9.5f - i * 1.4f, t => Color.Lerp(low, high, 0.4f + t * 0.4f));
                    for (int i = 0; i < 3; i++) { float r0 = 9.5f - i * 1.4f, y = 0.2f + i * 0.35f; Net(24, 1, (u, v) => { float a = u * 6.2832f; return at + new Vector3(Mathf.Cos(a) * r0 * (1f - v), y, Mathf.Sin(a) * r0 * (1f - v)); }, v => high); }
                    // The ring stands on its edge, with a stone missing here and there.
                    float big = R(7f, 9.5f);
                    int stones = 22;
                    for (int i = 0; i < stones; i++)
                    {
                        if (i != 5 && R(0f, 1f) < 0.1f) continue;
                        float a = i * 6.2832f / stones;
                        var o = side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                        var p = at + Vector3.up * (big * 0.93f + 0.8f) + o * big;
                        Block(p - o * 0.85f, Quaternion.LookRotation(way, o), new Vector3(big * 6.2832f / stones * 0.96f, 1.7f, 1.9f), low, high * R(0.85f, 1.05f));
                        if (i % 2 == 0) { stuff = Shine; Blob(p + way * 1f, face, new Vector3(0.24f, 0.24f, 0.1f), 0f, lamp, lamp, 7); stuff = Stone; }
                    }
                    Solid(at + side * 3.2f, 1.7f, big * 2f);
                    Solid(at - side * 3.2f, 1.7f, big * 2f);
                    for (int i = 0; i < 7; i++)
                        foreach (int s in new[] { -1, 1 })
                        {
                            var p = at + way * (13f + i * 5.2f) + side * s * 5.2f;
                            p.y = Ground(p);
                            if (land != null && (new Vector2(p.x, p.z).magnitude < 24f || (land.water || land.clouds) && p.y < 0f)) continue;
                            At(p);
                            (stuff, sway) = (Stone, 0f);
                            float tall = R(0f, 1f) < 0.45f ? R(1.2f, 4f) : R(6f, 7.5f);
                            Block(p + Vector3.down, face, new Vector3(1.9f, 1.5f, 1.9f), low, high);
                            Drum(p, p + Vector3.up * tall, 0.62f, low, high);
                            if (tall > 5f) { Block(p + Vector3.up * tall, face, new Vector3(1.8f, 0.5f, 1.8f), low, high); stuff = Shine; Blob(p + Vector3.up * (tall + 0.95f), Quaternion.identity, Vector3.one * 0.34f, 0f, lamp, lamp, 8); stuff = Stone; }
                            else { var q = p + way * R(-1.5f, 1.5f) + side * s * 2.4f; q.y = Ground(q) + 0.45f; var lies = Quaternion.Euler(0f, own * 360f, 0f) * Vector3.forward * 1.6f; Drum(q - lies, q + lies, 0.55f, low, high); Solid(new Vector3(q.x, q.y - 0.45f, q.z), 1.1f, 1.1f); }
                            Solid(p, 0.95f, tall + 1f);
                        }
                    break;
                }
                case Wonder.Geysers:
                    // Chimneys that the ground breathes through (Visit makes the steam).
                    wonderSize = 9f;
                    for (int i = 0; i < 11; i++)
                    {
                        var p = i == 0 ? at : at + new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)) * 42f;
                        p.y = Ground(p);
                        if (land != null && (new Vector2(p.x, p.z).magnitude < 26f || (land.water || land.clouds) && p.y < 0.2f)) continue;
                        At(p);
                        (stuff, sway) = (Stone, 0f);
                        float r = i == 0 ? 4.2f : R(1.3f, 2.8f), high = r * R(0.7f, 1.3f);
                        Net(18, 12, (u, v) =>
                        {
                            float a = -u * 6.2832f, w = v < 0.7f ? Mathf.Lerp(1.3f, 0.45f, Mathf.Pow(v / 0.7f, 0.7f)) : Mathf.Lerp(0.45f, 0.2f, (v - 0.7f) / 0.3f), y = v < 0.7f ? v / 0.7f : 1f - (v - 0.7f) * 2.4f;
                            w *= 1f + 0.09f * Mathf.Sin(y * 17f) + 0.05f * Mathf.Sin(a * 3f + own * 9f);
                            return p + new Vector3(Mathf.Cos(a) * w * r, y * high - 0.25f, Mathf.Sin(a) * w * r);
                        }, v => v > 0.8f ? stoneLow * 0.35f : Color.Lerp(stoneLow, Color.Lerp(stoneHigh, v > 0.5f ? new Color(1f, 0.8f, 0.3f) : new Color(1f, 0.55f, 0.25f), 0.35f), v * 1.4f));
                        vents.Add(p + Vector3.up * high * 0.9f);
                        Solid(p, r * 0.95f, high);
                    }
                    break;
                case Wonder.Great:
                {
                    // One of what grows here, as high as a tower.
                    var s = sorts[0];
                    var best = new[] { 0, 3, 4, 12, 13, 14, 8, 10 };
                    int shape = System.Array.IndexOf(best, s.shape) >= 0 ? s.shape : plan.life > 0.3f ? best[dice.Next(7)] : plan.kind == PlanetKind.Crystal || plan.kind == PlanetKind.Ice ? 10 : 3;
                    float high = R(44f, 70f);
                    wonderSize = 24f;
                    finer = 2;
                    Grow(new Sort { shape = shape, size = high, stuff = s.stuff, sway = 0.0015f, stem = s.stem, body = s.body, tip = s.tip, lamp = s.lamp, shines = s.shines || plan.dusk > 0.3f }, at, 1f);
                    // Roots.
                    (stuff, sway) = (s.stuff, 0f);
                    for (int k = 0; k < 7; k++)
                    {
                        float a = k * 0.9f + own * 6f, l = high * R(0.16f, 0.3f);
                        var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Tube(8, 12, t => { var p = at + o * l * t + Vector3.Cross(o, Vector3.up) * Mathf.Sin(t * 4f + a) * l * 0.12f; p.y = Mathf.Lerp(at.y + high * 0.05f, Ground(p) - 0.3f, Mathf.Clamp01(t * 1.8f)); return p; }, t => high * Mathf.Lerp(0.036f, 0.008f, t), t => Color.Lerp(s.stem, s.body, t * 0.5f), 0.1f);
                    }
                    finer = 1;
                    Solid(at, high * 0.06f, high);
                    break;
                }
                case Wonder.Lights:
                    // Threads of light grow out of the ground and wind upward.
                    wonderSize = 16f;
                    for (int i = 0; i < 16; i++)
                    {
                        var p = at + new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)) * 26f;
                        p.y = Ground(p);
                        if (new Vector2(p.x, p.z).magnitude < 24f) continue;
                        At(p);
                        (stuff, sway) = (Shine, 0.004f);
                        float high = R(12f, 38f), wide = R(0.7f, 2.4f), turns = R(1.5f, 3.5f), a0 = R(0f, 6.283f), thick = R(0.06f, 0.13f);
                        var glow = Color.Lerp(lamp, new Color(lamp.b, lamp.r, lamp.g), R(0f, 0.5f));
                        Tube(6, 48, t => p + Vector3.up * high * t + new Vector3(Mathf.Cos(a0 + t * turns * 6.283f), 0f, Mathf.Sin(a0 + t * turns * 6.283f)) * wide * Mathf.Sin(t * 3f), t => thick * (1f - t * 0.75f), t => glow * (1f - t * 0.5f));
                        for (int k = 1; k < 5; k++) { float t = k * 0.22f; Blob(p + Vector3.up * high * t + new Vector3(Mathf.Cos(a0 + t * turns * 6.283f), 0f, Mathf.Sin(a0 + t * turns * 6.283f)) * wide * Mathf.Sin(t * 3f), Quaternion.identity, Vector3.one * thick * R(2f, 4.5f), 0f, glow, glow, 7); }
                    }
                    break;
            }
        }

        // ---------- Where the giants of the Smother live ----------

        /// A dead tree, dried out and bleached: a bent trunk and a few bare branches.
        void Snag(Vector3 at, float high)
        {
            At(at);
            (stuff, sway) = (Stone, 0f);
            Color low = new Color(0.3f, 0.22f, 0.17f), tip = new Color(0.72f, 0.62f, 0.5f);
            float turn = R(0f, 6.283f), lean = R(0.12f, 0.4f);
            Vector3 Out(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 Up(float t) => at + Vector3.up * (high * t - 0.4f) + Out(turn) * (lean * high * t * t) + Out(turn + 1.6f) * (0.07f * high * Mathf.Sin(t * 7f));
            Tube(7, 9, Up, t => high * Mathf.Lerp(0.062f, 0.012f, t) * (1f + 0.9f * Mathf.Exp(-t * 16f)), t => Color.Lerp(low, tip, t), 0.2f);
            for (int i = 0, n = 4 + dice.Next(4); i < n; i++)
            {
                float t0 = R(0.35f, 0.92f), a = turn + i * 2.4f + R(-0.4f, 0.4f), len = high * R(0.2f, 0.42f) * (1.3f - t0);
                var from = Up(t0);
                Vector3 Way(float t) => from + (Out(a) + Vector3.up * R_(i, t)) * (len * t);
                float R_(int k, float t) => 0.25f + 0.9f * t * Mathf.Sin(k * 3.1f + 0.7f);
                Tube(5, 5, Way, t => high * 0.02f * (1f - 0.85f * t), t => Color.Lerp(low, tip, 0.5f + 0.5f * t));
            }
        }

        /// The black woods: trees as high as towers, and more of them out where nobody walks.
        void Woods(System.Func<float, float, float, float, float, Vector3?> spot, List<Landforms.Rock> all)
        {
            for (int i = 0; i < 125; i++)
            {
                if (!(spot(27f, Landforms.Walk + 15f, 7.5f, -9f, 0.7f) is Vector3 p)) continue;
                float high = R(30f, 56f), r = high * R(0.032f, 0.044f);
                Black(p, high, r, true);
                all.Add(new Landforms.Rock { at = new Vector2(p.x, p.z), radius = r * 1.15f, top = p.y + high, foot = p.y - 2f });
            }
            for (int i = 0; i < 230; i++) if (spot(Landforms.Walk + 15f, 620f, 0f, -9f, 0f) is Vector3 p) { float high = R(36f, 66f); Black(p, high, high * 0.038f, false); }
        }

        /// One of them: roots like claws, a bare trunk, and far up crooked boughs that hang down under ragged black needles.
        void Black(Vector3 at, float high, float r, bool close)
        {
            At(at);
            (stuff, sway) = (Stone, 0f);
            Color bark = new Color(0.028f, 0.026f, 0.034f), edge = new Color(0.075f, 0.07f, 0.09f);
            float turn = R(0f, 6.283f), bend = R(0.02f, 0.09f) * high, own_ = R(0f, 9f);
            Vector3 Out(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 Up(float t) => at + Vector3.up * (high * t - 1f) + Out(turn) * (bend * Mathf.Sin(t * 3.4f)) + Out(turn + 1.6f) * (bend * 0.6f * Mathf.Sin(t * 5.1f + own_) - bend * 0.6f * Mathf.Sin(own_));
            Tube(close ? 11 : 6, close ? 14 : 5, Up, t => r * Mathf.Lerp(1f, 0.16f, t) * (1f + 0.75f * Mathf.Exp(-t * 26f)), t => Color.Lerp(edge, bark, Mathf.Clamp01(t * 3f)), close ? 0.22f : 0f);
            if (close)
                for (int i = 0; i < 6; i++)
                {
                    float a = turn + i * 1.0472f + R(-0.3f, 0.3f), len = r * R(2.4f, 4.2f);
                    Vector3 Root(float t) { var p = at + Out(a + 0.35f * Mathf.Sin(t * 4f)) * (r * 0.7f + len * t); p.y = land.Height(p.x, p.z) + r * (0.95f * (1f - t) * (1f - t) - 0.22f * t); return p; }
                    Tube(6, 7, Root, t => r * Mathf.Lerp(0.42f, 0.07f, t), t => Color.Lerp(edge, bark, 1f - t));
                }
            for (int i = 0, n = close ? 9 : 5; i < n; i++)
            {
                float t0 = Mathf.Lerp(0.44f, 0.97f, (i + R(0f, 0.7f)) / n), a = turn + i * 2.4f + R(-0.5f, 0.5f), len = high * R(0.17f, 0.3f) * (1.35f - 0.75f * t0), rises = R(0.12f, 0.42f), thick = r * 0.32f * (1.25f - t0 * 0.8f);
                var from = Up(t0);
                Vector3 Bough(float t) => from + Out(a + 0.4f * Mathf.Sin(t * 3f + i)) * (len * t) + Vector3.up * (len * (rises * Mathf.Sin(t * 2.4f) - 0.36f * t * t));
                Tube(close ? 6 : 4, close ? 7 : 3, Bough, t => thick * (1f - 0.86f * t) + 0.02f, t => bark);
                for (int k = 0, many = close ? 3 : 1; k < many; k++)
                {
                    float q = close ? 0.5f + 0.25f * k : 0.75f, size = len * R(0.2f, 0.32f);
                    Blob(Bough(q) + Vector3.up * size * 0.1f, Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)), new Vector3(size, size * R(0.2f, 0.34f), size * R(0.6f, 0.95f)), 0.55f, bark * 0.8f, edge, close ? 8 : 5);
                    if (!close) continue;
                    // (Long threads of moss hang down from them.)
                    for (int m = 0; m < 2; m++)
                    {
                        var top = Bough(q + R(-0.12f, 0.12f));
                        float down = R(1.5f, 5.5f), swing = R(-0.5f, 0.5f);
                        Tube(3, 3, t => top + new Vector3(swing * t * t, -down * t, 0.4f * swing * Mathf.Sin(t * 3f)), t => 0.075f * (1f - 0.8f * t), t => bark);
                    }
                }
            }
        }

        // ---------- All of it ----------

        void Begin()
        {
            // (The stone goes with the ground it comes out of.)
            (stoneLow, stoneHigh) = (Color.Lerp(plan.low, plan.mid, 0.25f) * 0.9f, Color.Lerp(plan.mid, plan.high, 0.55f));
            if (plan.kind == PlanetKind.Sea) (stoneLow, stoneHigh) = (plan.high * 0.55f, plan.high * 1.05f);
            Choose();
        }

        /// Puts everything in its place. Fills the heaps, and returns what one can't walk through.
        public List<Landforms.Rock> Stand()
        {
            heaps.Clear();
            var all = new List<Landforms.Rock>();
            Begin();
            // (The houses of a town come later, but nobody walks through them.)
            if (plan.treeAt is Vector2 tree) { float foot = land.Height(tree.x, tree.y); all.Add(new Landforms.Rock { at = tree, radius = 0.55f, top = foot + 9f, foot = foot - 1f }); }
            if (land.hasTown && plan.Yours)
            {
                var own = Village.LayOwn(plan);
                float level = land.Height(land.town.x, land.town.y);
                for (int i = 0; i < plan.houses && i < own.Count; i++) all.Add(Village.RockOf(own[i].spot, land.town, level));
                for (int i = 0; i < plan.guns && i < Raids.MostGuns; i++) all.Add(Village.GunRock(i, land.town, level));
            }
            if (land.hasTown && !plan.Yours) foreach (var s in Village.Lay(plan, land.town)) { var at = land.town + s.at; float foot = land.Height(at.x, at.y); all.Add(new Landforms.Rock { at = at, radius = s.room, top = foot + (s.sort == Village.Sort.Hall ? 14f : s.sort == Village.Sort.House ? s.big * 2.4f : 2.4f), foot = foot - 3f }); }
            Vector3? Spot(float least, float most, float clear, float dry = 0.5f, float steep = 0.7f)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = R(0f, 6.283f), r = Mathf.Sqrt(Mathf.Lerp(least * least, most * most, R(0f, 1f)));
                    var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    p.y = land.Height(p.x, p.z);
                    if ((land.water || land.clouds) && p.y < dry || land.Normal(p.x, p.z, 1.2f).y < steep || land.InTown(p.x, p.z, clear > 5f ? clear + 10f : clear)) continue;
                    if (clear > 0f && all.Exists(o => (o.at - new Vector2(p.x, p.z)).sqrMagnitude < (o.radius + clear) * (o.radius + clear))) continue;
                    return p;
                }
                return null;
            }
            const float walk = Landforms.Walk + 15f;
            // What the landform is known by, first; and more of it far off, where nobody walks.
            if (plan.form == Landform.Needles || plan.kind == PlanetKind.Storm)
            {
                for (int i = 0; i < 70; i++) if (Spot(30f, walk, 5f, 0.2f, 0.5f) is Vector3 p) Needle(p, R(0f, 1f) < 0.3f ? R(20f, 46f) : R(6f, 20f), R(1.1f, 3.4f), all);
                for (int i = 0; i < 90; i++) if (Spot(walk, 780f, 0f, -2f, 0f) is Vector3 p) Needle(p, R(18f, 62f), R(2.5f, 6.5f), null, false);
            }
            if (plan.form == Landform.Arches)
            {
                for (int i = 0; i < 17; i++) if (Spot(i == 0 ? 36f : 45f, i < 3 ? 80f : walk, 9f, -0.5f, 0.6f) is Vector3 p) Arch(p, R(8f, 21f), R(9f, 25f), R(1.5f, 3.4f), R(0f, 3.14f), all);
                for (int i = 0; i < 40; i++) if (Spot(walk, 760f, 0f, -4f, 0f) is Vector3 p) Arch(p, R(18f, 46f), R(20f, 52f), R(3.5f, 7f), R(0f, 3.14f), null, false);
            }
            if (plan.wonder != Wonder.None) Marvel(Spot, all);
            if (plan.form == Landform.Canyons || plan.form == Landform.Plateaus) for (int i = 0; i < 14; i++) if (Spot(34f, walk, 5f) is Vector3 p) Needle(p, R(5f, 15f), R(1.2f, 2.6f), all);
            if (plan.lair == Lair.Woods) Woods(Spot, all);
            if (plan.lair == Lair.Wastes) for (int i = 0; i < 46; i++) if (Spot(22f, walk, 3f) is Vector3 p) { float high = R(2.6f, 7.5f); Snag(p, high); all.Add(new Landforms.Rock { at = new Vector2(p.x, p.z), radius = 0.35f, top = p.y + high * 0.6f, foot = p.y - 1f }); }
            int rocks = plan.lair == Lair.Plains ? 22 : plan.lair == Lair.Woods ? 40 : plan.lair == Lair.Wastes ? 70 : plan.kind switch { PlanetKind.Rock => 150, PlanetKind.Desert => 90, PlanetKind.Salt => 80, PlanetKind.Sea => 70, PlanetKind.Bloom => 45, PlanetKind.Marsh => 60, PlanetKind.Glow => 80, PlanetKind.Spring => 70, _ => 120 };
            for (int i = 0; i < rocks; i++) if (Spot(21f, walk, 1.6f, -0.6f, 0.55f) is Vector3 p) { float r = R(0f, 1f); Boulder(p, 0.35f + 2.9f * r * r * r, all); }

            // What grows there, in groups: each group is of one or two of the three.
            float many = plan.lair == Lair.Plains ? 0.4f : plan.lair != Lair.None ? 0f : plan.life > 0.3f ? 1f : plan.air < 0.05f ? 0.22f : 0.55f, dry = plan.kind == PlanetKind.Reef ? -1.1f : 0.45f;
            for (int i = 0; i < 44 * many; i++)
            {
                if (!(Spot(20f, walk, 0f, dry, 0.75f) is Vector3 mid)) continue;
                int main = plan.lair == Lair.Plains ? 1 + i % 2 : i % 5 < 2 ? 0 : i % 5 < 4 ? 1 : 2;
                float wide = main == 0 ? R(9f, 20f) : R(4f, 11f);
                for (int k = 0, n = main == 0 ? 4 + dice.Next(6) : 7 + dice.Next(9); k < n; k++)
                {
                    int which = R(0f, 1f) < 0.68f ? main : Mathf.Min(2, main + 1);
                    float a = R(0f, 6.283f), r = Mathf.Sqrt(R(0f, 1f)) * wide, size = R(0.6f, 1.2f);
                    var p = mid + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    p.y = land.Height(p.x, p.z);
                    float thick = which == 0 ? sorts[0].size * size * 0.1f : 0f, flat = new Vector2(p.x, p.z).magnitude;
                    if (flat < 21f || flat > Landforms.Extent - 4f || (land.water || land.clouds) && p.y < dry || land.Normal(p.x, p.z, 1.2f).y < 0.72f || land.InTown(p.x, p.z, 1f)) continue;
                    if (all.Exists(o => (o.at - new Vector2(p.x, p.z)).sqrMagnitude < (o.radius + thick + 0.8f) * (o.radius + thick + 0.8f))) continue;
                    Grow(sorts[which], p, size);
                    plants.Add((which, p, sorts[which].size * size));
                    if (which == 0) all.Add(new Landforms.Rock { at = new Vector2(p.x, p.z), radius = Mathf.Clamp(thick, 0.3f, 1f), top = p.y + sorts[0].size * size, foot = p.y - 1f });
                }
            }
            return all;
        }
    }
}

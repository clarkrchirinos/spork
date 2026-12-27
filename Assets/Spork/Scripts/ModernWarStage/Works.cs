using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.ModernWarStage
{
    /// Builds one mesh out of many pieces of different colours and stuff, to be drawn at once (see Shaders/Works.shader): a whole
    /// street of houses, or a vehicle. Round pieces are smooth, square ones have their edges.
    public class Works
    {
        readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        /// Roof tiles, laid stones, and leaves: what only works are made of (as Craft.Kind goes on).
        public const Craft.Kind Tiles = (Craft.Kind)8, Cobbles = (Craft.Kind)9, Leaves = (Craft.Kind)10;
        /// How wide a tile and a laid stone is.
        public const float TileWide = 0.44f, StoneWide = 0.62f;
        /// What it is made of (see Craft.Kind), how much it waves in the wind (flags), and where on the surface it is, in metres
        /// (across, and up the roof or along the street).
        readonly List<Vector4> kinds = new List<Vector4>();
        /// Where on the surface the corners of the next flat pieces are, if it isn't to be worked out.
        public Vector2[] laid;
        readonly List<int> tris = new List<int>();

        /// Where the next pieces go.
        public Matrix4x4 at { get => place; set { place = value; turned = value.inverse.transpose; } }
        Matrix4x4 place = Matrix4x4.identity, turned = Matrix4x4.identity;
        /// What the next pieces are made of, their colour, and whether they shine at night (windows, lamps).
        public Craft.Kind kind;
        public Color colour = Color.white;
        public bool lamp;
        /// A window that goes on later than others as it gets dark (0: at once, up to 0.5), some of them never (see Works.shader).
        public float late;

        /// (Each time a new part begins, for what grows part by part.)
        public Works Of(Craft.Kind k, Color c, bool shines = false)
        {
            (kind, colour, lamp) = (k, c, shines);
            if (parts.Count == 0 || parts[parts.Count - 1].tri < tris.Count) parts.Add((verts.Count, tris.Count));
            return this;
        }
        readonly List<(int vert, int tri)> parts = new List<(int, int)>();

        static bool? linear;
        /// Call this before works are drawn on other cores.
        public static void Ready() => linear ??= QualitySettings.activeColorSpace == ColorSpace.Linear;

        int Point(Vector3 p, Vector3 n, float wave = 0f, Vector2 on = default)
        {
            verts.Add(place.MultiplyPoint3x4(p));
            normals.Add(turned.MultiplyVector(n).normalized);
            linear ??= QualitySettings.activeColorSpace == ColorSpace.Linear;
            var c = linear.Value ? colour.linear : colour;
            c.a = lamp ? late : 1f;
            colours.Add(c);
            kinds.Add(new Vector4((float)kind, wave, on.x, on.y));
            return verts.Count - 1;
        }

        /// A flat piece with these corners, going round; it faces away from inside.
        public void Flat(Vector3 inside, params Vector3[] c)
        {
            var n = Vector3.Cross(c[1] - c[0], c[2] - c[0]).normalized;
            bool turn = Vector3.Dot(n, c[0] - inside) < 0f;
            int k = verts.Count;
            if (turn) n = -n;
            Vector3 across = Mathf.Abs(n.y) > 0.98f ? Vector3.right : Vector3.Cross(n, Vector3.up).normalized, up = Vector3.Cross(across, n);
            if (up.y < 0f) up = -up;
            for (int i = 0; i < c.Length; i++) Point(c[i], n, 0f, laid != null ? laid[i] : new Vector2(Vector3.Dot(c[i], across), Vector3.Dot(c[i], up)));
            for (int i = 1; i < c.Length - 1; i++) { tris.Add(k); tris.Add(turn ? k + i + 1 : k + i); tris.Add(turn ? k + i : k + i + 1); }
        }

        /// A box standing on its foot.
        public void Box(Vector3 foot, float wide, float high, float deep, float turn = 0f)
        {
            var was = at;
            at = was * Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            float x = wide * 0.5f, z = deep * 0.5f;
            var m = Vector3.up * high * 0.5f;
            Vector3 P(int a, int b, int c) => new Vector3(a * x, b * high, c * z);
            Flat(m, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
            Flat(m, P(-1, 0, -1), P(-1, 1, -1), P(1, 1, -1), P(1, 0, -1));
            Flat(m, P(-1, 0, 1), P(1, 0, 1), P(1, 1, 1), P(-1, 1, 1));
            Flat(m, P(-1, 0, -1), P(-1, 0, 1), P(-1, 1, 1), P(-1, 1, -1));
            Flat(m, P(1, 0, -1), P(1, 1, -1), P(1, 1, 1), P(1, 0, 1));
            at = was;
        }

        /// A roof with two slopes; the ridge runs along z.
        public void Gable(Vector3 foot, float wide, float high, float deep, float turn = 0f)
        {
            var was = at;
            at = was * Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            float x = wide * 0.5f, z = deep * 0.5f;
            var m = Vector3.up * high * 0.3f;
            Vector3 a = new Vector3(-x, 0f, -z), b = new Vector3(x, 0f, -z), c = new Vector3(x, 0f, z), d = new Vector3(-x, 0f, z), r = new Vector3(0f, high, -z), s = new Vector3(0f, high, z);
            Flat(m, a, d, s, r); Flat(m, b, c, s, r); Flat(m, a, b, r); Flat(m, c, d, s); Flat(m, a, b, c, d);
            at = was;
        }

        /// Something round that stands up, wide as given at each height, smooth along it.
        public void Round(Vector3 foot, int sides, params (float high, float wide)[] rings)
        {
            // (A whole number of tiles goes round.)
            float broad = 0f, up = 0f, each = kind == Cobbles ? StoneWide : TileWide;
            foreach (var ring in rings) broad = Mathf.Max(broad, ring.wide);
            float girth = Mathf.Max(3f, Mathf.Round(2f * Mathf.PI * broad / each)) * each;
            for (int j = 0; j < rings.Length - 1; j++)
            {
                var (h0, r0) = rings[j];
                var (h1, r1) = rings[j + 1];
                int k = verts.Count;
                float slope = new Vector2(h1 - h0, r1 - r0).magnitude;
                for (int i = 0; i <= sides; i++)
                {
                    float on = girth * i / sides;
                    float a = i * 2f * Mathf.PI / sides;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var n = way * (h1 - h0) + Vector3.up * (r0 - r1);
                    Point(foot + way * r0 + Vector3.up * h0, n, 0f, new Vector2(on, up));
                    Point(foot + way * r1 + Vector3.up * h1, n, 0f, new Vector2(on, up + slope));
                }
                up += slope;
                for (int i = 0; i < sides; i++) { int a = k + i * 2; tris.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            }
            var (top, wide) = rings[rings.Length - 1];
            if (wide < 0.01f) return;
            int mid = Point(foot + Vector3.up * top, Vector3.up);
            for (int i = 0; i <= sides; i++) { float a = i * 2f * Mathf.PI / sides; Point(foot + new Vector3(Mathf.Cos(a) * wide, top, Mathf.Sin(a) * wide), Vector3.up, 0f, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * wide); }
            for (int i = 1; i <= sides; i++) tris.AddRange(new[] { mid, mid + i + 1, mid + i });
        }

        /// The same, but smooth from one ring to the next, as if made on a potter's wheel; it is open above and below.
        public void Lathe(Vector3 foot, int sides, params (float high, float wide)[] rings)
        {
            int k = verts.Count, n = rings.Length;
            float girth = 0f, up = 0f;
            foreach (var ring in rings) girth = Mathf.Max(girth, 2f * Mathf.PI * ring.wide);
            for (int j = 0; j < n; j++)
            {
                var (a, b) = (rings[Mathf.Max(0, j - 1)], rings[Mathf.Min(n - 1, j + 1)]);
                if (j > 0) up += new Vector2(rings[j].high - a.high, rings[j].wide - a.wide).magnitude;
                for (int i = 0; i <= sides; i++)
                {
                    float t = i * 2f * Mathf.PI / sides;
                    var way = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t));
                    var m = way * (b.high - a.high) + Vector3.up * (a.wide - b.wide);
                    Point(foot + way * rings[j].wide + Vector3.up * rings[j].high, j == n - 1 && rings[j].wide < 0.01f ? Vector3.up : m, 0f, new Vector2(girth * i / sides, up));
                }
            }
            for (int j = 0; j + 1 < n; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = k + j * (sides + 1) + i, b = a + sides + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
        }

        /// A ball, as wide each way as given.
        public void Ball(Vector3 middle, Vector3 size, int round = 14, int rings = 8)
        {
            int k = verts.Count;
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= round; i++)
                {
                    float a = j * Mathf.PI / rings, b = i * 2f * Mathf.PI / round;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    Point(middle + Vector3.Scale(d, size), new Vector3(d.x / size.x, d.y / size.y, d.z / size.z));
                }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < round; i++)
                {
                    int a = k + j * (round + 1) + i, b = a + round + 1;
                    tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
        }

        /// A rod from here to there, as thick as given at both ends.
        public void Rod(Vector3 a, Vector3 b, float thick, float end = -1f, int sides = 7)
        {
            var was = at;
            at = was * Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
            Round(Vector3.zero, sides, (0f, 0f), (0f, thick), ((b - a).magnitude, end < 0f ? thick : end));
            at = was;
        }

        /// A bent piece: where it is for u and v from 0 to 1, smooth, seen from the side that is away from inside.
        public void Skin(int across, int along, System.Func<float, float, Vector3> on, System.Func<float, Vector3> inside)
        {
            int k = verts.Count;
            const float e = 0.004f;
            for (int j = 0; j <= along; j++)
                for (int i = 0; i <= across; i++)
                {
                    float u = i / (float)across, v = j / (float)along;
                    var p = on(u, v);
                    var n = Vector3.Cross(on(Mathf.Min(1f, u + e), v) - on(Mathf.Max(0f, u - e), v), on(u, Mathf.Min(1f, v + e)) - on(u, Mathf.Max(0f, v - e)));
                    var away = p - inside(v);
                    // (Of small things the cross is so tiny that normalizing it would give nothing at all, and they would be black.)
                    n = n.sqrMagnitude < 1e-14f ? away : n * 1e5f;
                    Point(p, Vector3.Dot(n, away) < 0f ? -n : n, 0f, new Vector2(p.z, p.y));
                }
            for (int j = 0; j < along; j++)
                for (int i = 0; i < across; i++)
                {
                    int a = k + j * (across + 1) + i, b = a + across + 1;
                    Vector3 p = verts[a], q = verts[a + 1], r = verts[b], s = verts[b + 1];
                    bool turn = Vector3.Dot(Vector3.Cross(s - p, r - q), normals[a] + normals[b + 1]) < 0f;
                    if (turn) tris.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); else tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
        }

        /// Cloth between two edges, that can be seen from both sides: more of it waves the further along it is.
        public void Cloth(int parts, System.Func<float, (Vector3 low, Vector3 high)> edge, float wave)
        {
            foreach (float side in new[] { 1f, -1f })
            {
                int k = verts.Count;
                for (int i = 0; i <= parts; i++)
                {
                    float t = i / (float)parts;
                    var (low, high) = edge(t);
                    Point(low, Vector3.back * side, wave * t);
                    Point(high, Vector3.back * side, wave * t);
                }
                for (int i = 0; i < parts; i++)
                {
                    int a = k + i * 2;
                    if (side > 0f) tris.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); else tris.AddRange(new[] { a, a + 2, a + 1, a + 2, a + 3, a + 1 });
                }
            }
        }

        /// A flat sign on such a cloth, on both sides of it. wave: how much the cloth waves at a place along it.
        public void Sign(Vector2[] shape, Vector2 middle, float size, System.Func<float, float> wave)
        {
            foreach (float side in new[] { 1f, -1f })
            {
                int k = verts.Count;
                foreach (var q in shape) { var p = middle + q * size; Point(new Vector3(p.x, p.y, -0.03f * side), Vector3.back * side, wave(p.x)); }
                for (int i = 1; i < shape.Length - 1; i++)
                {
                    bool turn = (shape[i].x - shape[0].x) * (shape[i + 1].y - shape[0].y) - (shape[i].y - shape[0].y) * (shape[i + 1].x - shape[0].x) > 0f == side > 0f;
                    tris.Add(k); tris.Add(turn ? k + i + 1 : k + i); tris.Add(turn ? k + i : k + i + 1);
                }
            }
        }

        /// Something that exists already, all of one stuff: its corners and triangles as they are.
        public void Whole(Mesh m)
        {
            int k = verts.Count;
            Vector3[] p = m.vertices, n = m.normals;
            for (int i = 0; i < p.Length; i++) Point(p[i], n[i]);
            for (int s = 0; s < m.subMeshCount; s++) foreach (int t in m.GetTriangles(s)) tris.Add(k + t);
        }

        /// How many corners it has so far.
        public int Corners => verts.Count;

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, hideFlags = HideFlags.DontSave };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetColors(colours);
            m.SetUVs(0, kinds);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        /// The same, but it can be shown while it is still being built.
        public Growth Grow(string name)
        {
            var g = new Growth { mesh = Build(name), full = verts.ToArray(), now = verts.ToArray() };
            for (int i = 0; i < parts.Count; i++)
            {
                var (v, t) = parts[i];
                int v1 = i + 1 < parts.Count ? parts[i + 1].vert : verts.Count, t1 = i + 1 < parts.Count ? parts[i + 1].tri : tris.Count;
                float low = float.MaxValue;
                for (int k = v; k < v1; k++) low = Mathf.Min(low, verts[k].y);
                g.parts.Add((v, v1, t, t1, low));
            }
            // (What stands lowest comes first.)
            g.parts.Sort((a, b) => a.low != b.low ? a.low.CompareTo(b.low) : a.v0.CompareTo(b.v0));
            var order = new List<int>();
            foreach (var p in g.parts) { order.AddRange(tris.GetRange(p.t0, p.t1 - p.t0)); g.upTo.Add(order.Count); }
            g.mesh.SetTriangles(order, 0);
            return g;
        }
    }

    /// Something that is being built: its parts come one after the other, from the ground up, and each rises to its height.
    public class Growth
    {
        public Mesh mesh;
        public Vector3[] full, now;
        public readonly List<(int v0, int v1, int t0, int t1, float low)> parts = new List<(int, int, int, int, float)>();
        public readonly List<int> upTo = new List<int>();
        /// How many parts there are already.
        public int Shown { get; private set; }
        int rising = -1;

        /// grown: 0 nothing yet, 1 finished. Gives back whether a new part has just begun.
        public bool Show(float grown)
        {
            int n = parts.Count, was = Shown;
            float at = Mathf.Clamp01(grown) * n;
            int k = Mathf.Min((int)at, n - 1);
            if (rising >= 0 && rising != k) System.Array.Copy(full, parts[rising].v0, now, parts[rising].v0, parts[rising].v1 - parts[rising].v0);
            var p = parts[k];
            // (Below the ground nobody sees it rise.)
            float low = Mathf.Max(p.low, -0.3f), up = grown >= 1f ? 1f : Mathf.SmoothStep(0f, 1f, at - k);
            for (int i = p.v0; i < p.v1; i++) { now[i] = full[i]; if (now[i].y > low) now[i].y = low + (now[i].y - low) * up; }
            rising = k;
            Shown = k + 1;
            mesh.SetVertices(now);
            const MeshUpdateFlags quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, upTo[k]) { bounds = mesh.bounds, vertexCount = full.Length }, quick);
            return Shown != was;
        }
    }
}

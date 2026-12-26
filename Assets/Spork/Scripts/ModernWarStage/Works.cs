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
        /// What it is made of (see Craft.Kind), and how much it waves in the wind (flags).
        readonly List<Vector2> kinds = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        /// Where the next pieces go.
        public Matrix4x4 at = Matrix4x4.identity;
        /// What the next pieces are made of, their colour, and whether they shine at night (windows, lamps).
        public Craft.Kind kind;
        public Color colour = Color.white;
        public bool lamp;

        public Works Of(Craft.Kind k, Color c, bool shines = false) { (kind, colour, lamp) = (k, c, shines); return this; }

        int Point(Vector3 p, Vector3 n, float wave = 0f)
        {
            verts.Add(at.MultiplyPoint3x4(p));
            normals.Add(at.inverse.transpose.MultiplyVector(n).normalized);
            var c = QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour;
            c.a = lamp ? 0f : 1f;
            colours.Add(c);
            kinds.Add(new Vector2((float)kind, wave));
            return verts.Count - 1;
        }

        /// A flat piece with these corners, going round; it faces away from inside.
        public void Flat(Vector3 inside, params Vector3[] c)
        {
            var n = Vector3.Cross(c[1] - c[0], c[2] - c[0]).normalized;
            bool turn = Vector3.Dot(n, c[0] - inside) < 0f;
            int k = verts.Count;
            foreach (var p in c) Point(p, turn ? -n : n);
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
            for (int j = 0; j < rings.Length - 1; j++)
            {
                var (h0, r0) = rings[j];
                var (h1, r1) = rings[j + 1];
                int k = verts.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * 2f * Mathf.PI / sides;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var n = way * (h1 - h0) + Vector3.up * (r0 - r1);
                    Point(foot + way * r0 + Vector3.up * h0, n);
                    Point(foot + way * r1 + Vector3.up * h1, n);
                }
                for (int i = 0; i < sides; i++) { int a = k + i * 2; tris.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            }
            var (top, wide) = rings[rings.Length - 1];
            if (wide < 0.01f) return;
            int mid = Point(foot + Vector3.up * top, Vector3.up);
            for (int i = 0; i <= sides; i++) { float a = i * 2f * Mathf.PI / sides; Point(foot + new Vector3(Mathf.Cos(a) * wide, top, Mathf.Sin(a) * wide), Vector3.up); }
            for (int i = 1; i <= sides; i++) tris.AddRange(new[] { mid, mid + i + 1, mid + i });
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
    }
}

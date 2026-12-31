using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// The shapes of the trees and rocks: trunks with roots and bark, branches, crowns that real leaves grow on (see Leaves), and
    /// worn boulders.
    public partial class Island
    {
        /// A bunch of leaves of a tree: where it is, which of the shapes, and its colour.
        public struct Crown { public Vector3 at, size; public Quaternion turn; public int which; public Color color; }
        public readonly List<Crown> crowns = new List<Crown>();

        const int LeafShapes = 6;

        /// A ball with every point as far out as you like, smooth all over.
        internal static Mesh Lump(int lon, int lat, System.Func<Vector3, float> far)
        {
            var s = LumpShape(lon, lat, far);
            return Whole(new List<Vector3>(s.verts), new List<int>(s.tris));
        }

        internal static Shape LumpShape(int lon, int lat, System.Func<Vector3, float> far)
        {
            var verts = new List<Vector3>();
            void Point(Vector3 d) => verts.Add(d * far(d));
            Point(Vector3.up);
            for (int j = 1; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    float th = Mathf.PI * j / lat, ph = 2f * Mathf.PI * (i + (j % 2) * 0.5f) / lon;
                    Point(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)));
                }
            Point(Vector3.down);
            var tris = new List<int>();
            int At(int j, int i) => 1 + (j - 1) * lon + (i + lon) % lon;
            void Face(int a, int b, int c)
            {
                if (Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), verts[a] + verts[b] + verts[c]) < 0f) (b, c) = (c, b);
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            for (int i = 0; i < lon; i++)
            {
                Face(0, At(1, i), At(1, i + 1));
                Face(verts.Count - 1, At(lat - 1, i), At(lat - 1, i + 1));
                for (int j = 1; j < lat - 1; j++)
                {
                    // (Every other row is shifted half a step.)
                    int s = j % 2;
                    Face(At(j, i), At(j, i + 1), At(j + 1, i + s));
                    Face(At(j + 1, i + s), At(j + 1, i + s - 1), At(j, i));
                }
            }
            return new Shape("lump", verts.ToArray(), tris.ToArray());
        }

        static Mesh Whole(List<Vector3> verts, List<int> tris)
        {
            var m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// How far out a bunch of leaves reaches, in each direction: many small bunches on a ball.
        internal static System.Func<Vector3, float> Bunches(int which)
        {
            var rnd = new System.Random(which * 31 + 5);
            var bumps = new (Vector3 way, float big)[24];
            for (int i = 0; i < bumps.Length; i++)
            {
                float y = 1f - (i + 0.5f) * 2f / bumps.Length, a = i * 2.39996f + (float)rnd.NextDouble() * 0.8f, r = Mathf.Sqrt(1f - y * y);
                bumps[i] = (new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), 0.12f + 0.33f * (float)rnd.NextDouble());
            }
            return d =>
            {
                float most = 0f;
                foreach (var (way, big) in bumps) most = Mathf.Max(most, big * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 0.995f, Vector3.Dot(d, way))));
                // Offset lobes leave notches between sprays, even after the individual leaves fade out.
                float lobe = Mathf.Sin(d.x * 6f + which) * Mathf.Sin(d.z * 5f - which + d.y * 3f);
                return 0.735f + most + 0.085f * lobe;
            };
        }

        static Mesh LeafBlob(int which) => MeshKit.CachedMesh("leafBunch" + which, () => Lump(28, 18, Bunches(which)));

        /// The leaves that grow on such a bunch: each stands on a point of it. (LandLeaves.shader spreads them out.)
        /// TEXCOORD0: x across the leaf, y along it, and two random numbers.
        public static Mesh LeafShell(int which) => MeshKit.CachedMesh("leafShell" + which, () =>
        {
            const int many = 1000;
            var far = Bunches(which);
            var rnd = new System.Random(which + 90);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var at = new List<Vector4>();
            var t = new List<int>();
            // (In no order, so that leaving out the last ones thins them out everywhere.)
            for (int i = 0; i < many; i++)
            {
                float y = (float)rnd.NextDouble() * 1.9f - 0.9f, a = (float)rnd.NextDouble() * 6.2832f, r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                var d = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                float rank = i / (float)many, own = (float)rnd.NextDouble();
                int k = v.Count;
                foreach (var c in new[] { new Vector2(0f, 0f), new Vector2(-1f, 0.42f), new Vector2(1f, 0.42f), new Vector2(0f, 1f) }) { v.Add(d * far(d)); n.Add(d); at.Add(new Vector4(c.x, c.y, rank, own)); }
                t.Add(k); t.Add(k + 1); t.Add(k + 3); t.Add(k); t.Add(k + 3); t.Add(k + 2);
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, at);
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.9f);
            return m;
        });

        /// A trunk (1 high along z, 1 thick at the foot): roots that spread, grooves in the bark, a slight bend.
        static Mesh Trunk(int which) => MeshKit.CachedMesh("trunk" + which, () =>
        {
            const int sides = 24;
            var rows = new[] { 0f, 0.02f, 0.045f, 0.08f, 0.13f, 0.2f, 0.32f, 0.46f, 0.6f, 0.74f, 0.88f, 1f };
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int j = 0; j < rows.Length; j++)
                for (int i = 0; i < sides; i++)
                {
                    float k = rows[j], a = i * 2f * Mathf.PI / sides;
                    float roots = Mathf.Exp(-k * 13f) * (0.5f + 0.55f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(a * (4 + which % 2) + which), 1.5f));
                    float r = Mathf.Lerp(0.98f, 0.56f, k) + roots * (1.12f + 0.18f * Mathf.Cos(a * 3f + which)) + 0.05f * Mathf.Cos(a * 7f + 2.5f * Mathf.Sin(k * 5f + which));
                    v.Add(new Vector3(Mathf.Cos(a) * r + 0.3f * Mathf.Sin(k * 3.1f) * Mathf.Cos(which * 1.9f), Mathf.Sin(a) * r + 0.3f * Mathf.Sin(k * 3.1f) * Mathf.Sin(which * 1.9f), k));
                }
            for (int j = 0; j < rows.Length - 1; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = j * sides + i, b = j * sides + (i + 1) % sides;
                    t.Add(a); t.Add(b); t.Add(a + sides); t.Add(b); t.Add(b + sides); t.Add(a + sides);
                }
            return Whole(v, t);
        });

        /// A branch (1 long along z, 1 thick where it begins) that bends up a little.
        static Mesh BranchShape() => MeshKit.CachedMesh("branch", () =>
        {
            const int sides = 9, rows = 7;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i < sides; i++)
                {
                    float k = j / (float)rows, a = i * 2f * Mathf.PI / sides, r = Mathf.Lerp(1f, 0.42f, k);
                    v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r - 0.9f * Mathf.Sin(k * Mathf.PI), k));
                    if (j == rows) continue;
                    int p = j * sides + i, q = j * sides + (i + 1) % sides;
                    t.Add(p); t.Add(q); t.Add(p + sides); t.Add(q); t.Add(q + sides); t.Add(p + sides);
                }
            return Whole(v, t);
        });

        /// From the trunk to a bunch of leaves.
        void Branch(Transform root, float from, Vector3 to, float thick)
        {
            var a = Vector3.up * from;
            if ((to - a).magnitude < 0.3f) return;
            var b = Piece(root, "trunk", BranchShape(), Land.bark);
            b.localPosition = a;
            b.localRotation = Quaternion.LookRotation(to - a, Mathf.Abs((to - a).normalized.y) > 0.98f ? Vector3.right : Vector3.up);
            b.localScale = new Vector3(thick, thick, (to - a).magnitude);
        }

        /// Split along flat faces, with the edges worn round. faces: which way each looks and how far out it is.
        static float Split(Vector3 d, (Vector3 way, float far)[] faces, float sharp)
        {
            float sum = 0f;
            foreach (var (way, far) in faces) { float k = Vector3.Dot(d, way) / far; if (k > 0f) sum += Mathf.Pow(k, sharp); }
            return Mathf.Pow(sum, -1f / sharp);
        }

        static float Rough(Vector3 p) => Mathf.PerlinNoise(p.x * 1.7f + p.y * 1.1f + 20f, p.z * 1.7f - p.y * 0.9f + 20f) - 0.5f;

        /// A boulder about 1 across from the middle.
        static Mesh Boulder(int which) => MeshKit.CachedMesh("boulder" + which, () =>
        {
            var rnd = new System.Random(which * 7 + 3);
            var faces = new (Vector3, float)[17];
            for (int i = 0; i < faces.Length; i++)
            {
                float y = 1f - (i + 0.5f) * 2f / faces.Length, a = i * 2.39996f + (float)rnd.NextDouble() * 1.1f, r = Mathf.Sqrt(1f - y * y);
                faces[i] = (new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), 0.66f + 0.34f * (float)rnd.NextDouble());
            }
            return Lump(44, 30, d =>
            {
                float bed = d.y + 0.17f * d.x + 0.06f * Rough(d * 1.6f);
                float seam = Mathf.Abs(Mathf.Sin(bed * (7f + which % 3) + which));
                float cut = Mathf.SmoothStep(0.057f, 0f, seam * 3f);
                float wear = 0.11f * Rough(d * 2f + Vector3.one * which) + 0.06f * Rough(d * 5f);
                return Split(d, faces, 18f) * (1f - cut + wear);
            });
        });

        /// A slab that stands on its foot, 1 high, with its corners knocked off.
        static Mesh Slab(int which) => MeshKit.CachedMesh("slab" + which, () =>
        {
            var rnd = new System.Random(which * 13 + 1);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var faces = new List<(Vector3, float)> { (Vector3.up, 0.5f), (Vector3.down, 0.55f) };
            foreach (var w in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }) faces.Add(((w + new Vector3(R(-0.1f, 0.1f), R(0.02f, 0.16f), R(-0.1f, 0.1f))).normalized, R(0.86f, 0.98f)));
            for (int i = 0; i < 9; i++) { float a = i * 0.698f + R(-0.2f, 0.2f); faces.Add((new Vector3(Mathf.Cos(a), R(-0.2f, 1f), Mathf.Sin(a)).normalized, R(0.8f, 1f))); }
            var all = faces.ToArray();
            var m = Lump(34, 24, d => Split(d, all, 26f) * (1f + 0.05f * Rough(d * 3f + Vector3.one * which)));
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i].y += 0.48f;
            m.vertices = v;
            m.RecalculateBounds();
            return m;
        });
    }
}

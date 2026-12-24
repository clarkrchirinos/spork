using System.Collections.Generic;
using UnityEngine;

namespace Spork.Cell
{
    /// Builds flat-shaded low-poly meshes. Every triangle gets its own vertices, so each face is lit as one flat facet.
    public static class MeshKit
    {
        public class Builder
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<int> tris = new List<int>();
            /// Which way each corner's wood grows (only when something with a length was made), and the way for what comes next.
            List<Vector3> grains;
            Vector3 grain;
            public Vector3 Grain
            {
                set
                {
                    grain = value;
                    if (grains != null || value == Vector3.zero) return;
                    grains = new List<Vector3>(verts.Count + 256);
                    for (int i = 0; i < verts.Count; i++) grains.Add(Vector3.zero);
                }
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                if (grains != null) { grains.Add(grain); grains.Add(grain); grains.Add(grain); }
            }

            /// Adds a triangle facing away from <paramref name="inside"/>.
            public void TriOut(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) Tri(a, c, b);
                else Tri(a, b, c);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                if (grains != null) m.SetUVs(3, grains);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        public static Matrix4x4 TRS(Vector3 pos, Vector3 euler, Vector3 scale) => Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale);

        /// Unit sphere (radius 1) transformed by <paramref name="xf"/>. Jitter roughens it into a pebble or blob.
        public static void Sphere(Builder b, Matrix4x4 xf, int lon = 10, int lat = 6, float jitter = 0f, int seed = 1)
        {
            var rnd = new System.Random(seed);
            var pts = new Vector3[lat + 1, lon];
            for (int y = 0; y <= lat; y++)
            {
                float th = Mathf.PI * y / lat;
                for (int x = 0; x < lon; x++)
                {
                    float ph = 2f * Mathf.PI * x / lon + (y % 2) * Mathf.PI / lon;
                    var p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    if (jitter > 0f && y > 0 && y < lat) p *= 1f + ((float)rnd.NextDouble() * 2f - 1f) * jitter;
                    pts[y, x] = xf.MultiplyPoint3x4(p);
                }
            }
            var c = xf.MultiplyPoint3x4(Vector3.zero);
            for (int y = 0; y < lat; y++)
            {
                for (int x = 0; x < lon; x++)
                {
                    int x1 = (x + 1) % lon;
                    if (y > 0) b.TriOut(pts[y, x], pts[y, x1], pts[y + 1, x], c);
                    if (y < lat - 1) b.TriOut(pts[y, x1], pts[y + 1, x1], pts[y + 1, x], c);
                }
            }
        }

        /// Cone or frustum along +Z, from radius r0 at z=0 to radius r1 at z=h.
        public static void Cone(Builder b, Matrix4x4 xf, int sides, float r0, float h, float r1 = 0f)
        {
            var inside = xf.MultiplyPoint3x4(new Vector3(0f, 0f, h * 0.4f));
            var bc = xf.MultiplyPoint3x4(Vector3.zero);
            var tc = xf.MultiplyPoint3x4(new Vector3(0f, 0f, h));
            // (Something long and thin, like a log or a stick.)
            if (h > r0 * 2.5f) b.Grain = (tc - bc).normalized;
            for (int i = 0; i < sides; i++)
            {
                float a0 = 2f * Mathf.PI * i / sides, a1 = 2f * Mathf.PI * (i + 1) / sides;
                var p0 = xf.MultiplyPoint3x4(new Vector3(Mathf.Cos(a0) * r0, Mathf.Sin(a0) * r0, 0f));
                var p1 = xf.MultiplyPoint3x4(new Vector3(Mathf.Cos(a1) * r0, Mathf.Sin(a1) * r0, 0f));
                b.TriOut(p0, p1, bc, inside);
                if (r1 <= 1e-4f)
                {
                    b.TriOut(p0, p1, tc, inside);
                }
                else
                {
                    var q0 = xf.MultiplyPoint3x4(new Vector3(Mathf.Cos(a0) * r1, Mathf.Sin(a0) * r1, h));
                    var q1 = xf.MultiplyPoint3x4(new Vector3(Mathf.Cos(a1) * r1, Mathf.Sin(a1) * r1, h));
                    b.TriOut(p0, p1, q1, inside);
                    b.TriOut(p0, q1, q0, inside);
                    b.TriOut(q0, q1, tc, inside);
                }
            }
            b.Grain = Vector3.zero;
        }

        /// Eight-faced crystal with radius 1 along each axis.
        public static void Crystal(Builder b, Matrix4x4 xf)
        {
            var c = xf.MultiplyPoint3x4(Vector3.zero);
            Vector3[] ring = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
            var top = xf.MultiplyPoint3x4(Vector3.up);
            var bot = xf.MultiplyPoint3x4(Vector3.down);
            for (int i = 0; i < 4; i++)
            {
                var a = xf.MultiplyPoint3x4(ring[i]);
                var d = xf.MultiplyPoint3x4(ring[(i + 1) % 4]);
                b.TriOut(a, d, top, c);
                b.TriOut(a, d, bot, c);
            }
        }

        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        static readonly HashSet<Mesh> smoothed = new HashSet<Mesh>();

        /// Rounds the light off over every corner flatter than this (degrees); sharper ones stay sharp. Once for every mesh.
        public static void Smooth(Mesh mesh, float corner)
        {
            if (!smoothed.Add(mesh)) return;
            if (smoothed.Count > 600) smoothed.RemoveWhere(m => m == null);
            var at = mesh.vertices;
            var tris = mesh.triangles;
            var face = new Vector3[at.Length];
            for (int i = 0; i < tris.Length; i += 3)
            {
                // (As long as the triangle is big: big ones count for more. A thousand times bigger, because Unity takes the way of
                // something tiny for none at all, and then the smallest pieces would be lit from the wrong side.)
                var n = Vector3.Cross((at[tris[i + 1]] - at[tris[i]]) * 1000f, (at[tris[i + 2]] - at[tris[i]]) * 1000f);
                face[tris[i]] = face[tris[i + 1]] = face[tris[i + 2]] = n;
            }
            var next = new int[at.Length];
            var first = new Dictionary<Vector3Int, int>(at.Length / 3);
            for (int i = 0; i < at.Length; i++)
            {
                var key = Vector3Int.RoundToInt(at[i] * 2000f);
                next[i] = first.TryGetValue(key, out int before) ? before : -1;
                first[key] = i;
            }
            float flat = Mathf.Cos(corner * Mathf.Deg2Rad);
            var normals = new Vector3[at.Length];
            foreach (int start in first.Values)
                for (int i = start; i >= 0; i = next[i])
                {
                    var own = face[i].normalized;
                    var sum = Vector3.zero;
                    for (int j = start; j >= 0; j = next[j]) if (Vector3.Dot(own, face[j].normalized) > flat) sum += face[j];
                    normals[i] = sum.sqrMagnitude > 0f ? sum.normalized : Vector3.up;
                }
            mesh.normals = normals;
        }

        /// Returns a cached mesh made some other way, building it the first time it's asked for.
        public static Mesh CachedMesh(string key, System.Func<Mesh> build)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = build();
            m.name = key;
            cache[key] = m;
            return m;
        }

        /// Returns a cached mesh, building it the first time it's asked for.
        public static Mesh Cached(string key, System.Action<Builder> build)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            var b = new Builder();
            build(b);
            m = b.Build(key);
            cache[key] = m;
            return m;
        }
    }
}

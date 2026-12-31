using System.Collections.Generic;
using UnityEngine;

namespace Spork.Cell
{
    /// The cell body's shapes (normal oval, U, sideways oval, noodle) and skins (smooth, normal, polygon-y, more
    /// polygon-y): the membrane mesh, its outline (where parts sit), its size, and where the insides go.
    /// All sizes are before the spine length and body width sliders stretch it.
    public static class CellShape
    {
        /// Half-width, half-height and half-length of each body type.
        public static Vector3 Half(BodyType t)
        {
            switch (t)
            {
                case BodyType.Sideways: return new Vector3(CellBody.Length, CellBody.Height, CellBody.Width);
                case BodyType.Noodle: return new Vector3(NoodleR, NoodleH, NoodleLength);
                case BodyType.UShaped: return new Vector3(UBend + UArmR, UArmH, UArm + UShift);
                default: return new Vector3(CellBody.Width, CellBody.Height, CellBody.Length);
            }
        }

        /// The noodle: a long, thin tube with round ends.
        public const float NoodleLength = 2f, NoodleR = 0.42f, NoodleH = 0.36f;
        /// The U: a tube bent round a half circle (radius UBend) with two straight arms reaching forward, opening at the
        /// front. It's moved forward by UShift so the middle of the cell sits in the solid bottom of the U.
        public const float UBend = 0.62f, UArm = 0.7f, UArmR = 0.34f, UArmH = 0.4f, UShift = 0.36f;

        public static bool IsTube(BodyType t) => t == BodyType.Noodle || t == BodyType.UShaped;

        /// Along a tube's spine (s from -1 to 1): the middle line's point and the sideways direction there.
        static void Spine(BodyType t, float s, out Vector2 p, out Vector2 n)
        {
            if (t == BodyType.Noodle)
            {
                p = new Vector2(0f, s * NoodleLength);
                n = new Vector2(1f, 0f);
                return;
            }
            float half = Mathf.PI * UBend * 0.5f, u = s * (half + UArm);
            if (Mathf.Abs(u) <= half)
            {
                float b = u / UBend;
                p = new Vector2(UBend * Mathf.Sin(b), -UBend * Mathf.Cos(b) + UShift);
                n = new Vector2(Mathf.Sin(b), -Mathf.Cos(b));
            }
            else
            {
                float side = Mathf.Sign(u);
                p = new Vector2(side * UBend, Mathf.Abs(u) - half + UShift);
                n = new Vector2(side, 0f);
            }
        }

        static float SpineHalf(BodyType t) => t == BodyType.Noodle ? NoodleLength : Mathf.PI * UBend * 0.5f + UArm;
        public static float TubeHalfWidth(BodyType t) => TubeRadius(t).x;
        static Vector2 TubeRadius(BodyType t) => t == BodyType.Noodle ? new Vector2(NoodleR, NoodleH) : new Vector2(UArmR, UArmH);

        /// How thick the tube is at s (0 to 1): full along the middle, rounding off to a point in a cap at each end.
        static float Profile(BodyType t, float s)
        {
            float cap = Mathf.Min(0.9f, TubeRadius(t).x / SpineHalf(t));
            float a = Mathf.Abs(s);
            if (a <= 1f - cap) return 1f;
            float k = (a - (1f - cap)) / cap;
            return Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
        }

        /// How many facets each skin has, and how bumpy it is.
        static (int around, int along, float jitter, bool smooth) Skin(BodyTexture k)
        {
            switch (k)
            {
                case BodyTexture.Smooth: return (64, 32, 0f, true);
                case BodyTexture.Polygon: return (12, 6, 0.035f, false);
                case BodyTexture.MorePolygon: return (7, 4, 0.06f, false);
                default: return (26, 13, 0.012f, false);
            }
        }

        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        /// The membrane mesh for a body type and skin (made once, then reused).
        public static Mesh Membrane(BodyType t, BodyTexture k)
        {
            string key = "cellBody_" + t + "_" + k;
            if (meshes.TryGetValue(key, out var m) && m != null) return m;
            var (around, along, jitter, smooth) = Skin(k);
            var b = new MeshKit.Builder();
            if (IsTube(t)) Tube(b, t, Mathf.Max(6, around * 2 / 3), Mathf.Max(6, along * (t == BodyType.Noodle ? 3 : 4)), jitter);
            else MeshKit.Sphere(b, Matrix4x4.Scale(Half(t)), around, along, jitter, 7);
            m = b.Build(key);
            if (smooth) m = Weld(m, key);
            m.SetUVs(1, RoundNormals(m));
            meshes[key] = m;
            return m;
        }

        /// A tube along the spine: rings of points round the middle line, closed to a point at each end.
        static void Tube(MeshKit.Builder b, BodyType t, int around, int along, float jitter)
        {
            var rnd = new System.Random(11);
            var r = TubeRadius(t);
            var pts = new Vector3[along + 1, around];
            var mid = new Vector3[along + 1];
            for (int i = 0; i <= along; i++)
            {
                // More rings near the ends, so the round caps stay round.
                float s = Mathf.Sin((i / (float)along * 2f - 1f) * Mathf.PI * 0.5f);
                Spine(t, s, out var p, out var n);
                float f = Profile(t, s);
                mid[i] = new Vector3(p.x, 0f, p.y);
                for (int j = 0; j < around; j++)
                {
                    float a = 2f * Mathf.PI * j / around + (i % 2) * Mathf.PI / around;
                    float bump = jitter > 0f && i > 0 && i < along ? 1f + ((float)rnd.NextDouble() * 2f - 1f) * jitter : 1f;
                    var side = new Vector3(n.x, 0f, n.y) * (Mathf.Cos(a) * r.x * f * bump);
                    pts[i, j] = mid[i] + side + Vector3.up * (Mathf.Sin(a) * r.y * f * bump);
                }
            }
            for (int i = 0; i < along; i++)
            {
                var inside = (mid[i] + mid[i + 1]) * 0.5f;
                for (int j = 0; j < around; j++)
                {
                    int j1 = (j + 1) % around;
                    if (i > 0) b.TriOut(pts[i, j], pts[i, j1], pts[i + 1, j], inside);
                    if (i < along - 1) b.TriOut(pts[i, j1], pts[i + 1, j1], pts[i + 1, j], inside);
                }
            }
        }

        /// Joins the corners that are in the same place, so the lighting blends smoothly over the whole skin.
        static Mesh Weld(Mesh flat, string name)
        {
            var v = flat.vertices;
            var t = flat.triangles;
            var index = new Dictionary<Vector3Int, int>();
            var verts = new List<Vector3>();
            var tris = new int[t.Length];
            for (int i = 0; i < t.Length; i++)
            {
                var p = v[t[i]];
                var key = new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
                if (!index.TryGetValue(key, out int k)) { k = verts.Count; verts.Add(p); index[key] = k; }
                tris[i] = k;
            }
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            if (Application.isPlaying) Object.Destroy(flat); else Object.DestroyImmediate(flat);
            return m;
        }

        /// The directions of the rounded shape under a faceted skin: at each corner, the average of the faces that meet there.
        /// The jelly shader blends these with the facets' own, so the facets show a little or a lot.
        static List<Vector3> RoundNormals(Mesh m)
        {
            var v = m.vertices;
            var t = m.triangles;
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
            var sum = new Dictionary<Vector3Int, Vector3>();
            for (int i = 0; i < t.Length; i += 3)
            {
                var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                for (int j = 0; j < 3; j++)
                {
                    var k = Key(v[t[i + j]]);
                    sum.TryGetValue(k, out var s);
                    sum[k] = s + n;
                }
            }
            var o = new List<Vector3>(v.Length);
            foreach (var p in v) o.Add(sum.TryGetValue(Key(p), out var s) ? s.normalized : Vector3.up);
            return o;
        }

        static readonly Dictionary<BodyType, List<Vector2>> outlines = new Dictionary<BodyType, List<Vector2>>();

        /// A tube's outline seen from above: up one side of the spine and back down the other.
        static List<Vector2> Outline(BodyType t)
        {
            if (outlines.TryGetValue(t, out var o)) return o;
            o = new List<Vector2>();
            float r = TubeRadius(t).x;
            const int N = 96;
            for (int i = 0; i <= N; i++)
            {
                float s = Mathf.Sin((i / (float)N * 2f - 1f) * Mathf.PI * 0.5f);
                Spine(t, s, out var p, out var n);
                o.Add(p + n * (r * Profile(t, s)));
            }
            for (int i = N - 1; i >= 1; i--)
            {
                float s = Mathf.Sin((i / (float)N * 2f - 1f) * Mathf.PI * 0.5f);
                Spine(t, s, out var p, out var n);
                o.Add(p - n * (r * Profile(t, s)));
            }
            outlines[t] = o;
            return o;
        }

        /// The edge of the body at an angle (0 = front, 90 = right) and the outward direction there, in cell space,
        /// with the body stretched by sx (width) and sz (spine length). On a U, the farthest edge along that line.
        public static Vector3 Rim(BodyType t, float angleDeg, float sx, float sz, out Vector3 normal)
        {
            if (t == BodyType.UShaped) return URim(angleDeg, sx, sz, out normal);
            float a = angleDeg * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            if (!IsTube(t))
            {
                var h = Half(t);
                float w = h.x * sx, l = h.z * sz;
                var p = new Vector3(d.x * w, 0f, d.y * l);
                normal = new Vector3(p.x / (w * w), 0f, p.z / (l * l)).normalized;
                return p;
            }
            var o = Outline(t);
            float best = 0f;
            var bestN = d;
            for (int i = 0; i < o.Count; i++)
            {
                var p0 = Vector2.Scale(o[i], new Vector2(sx, sz));
                var p1 = Vector2.Scale(o[(i + 1) % o.Count], new Vector2(sx, sz));
                var e = p1 - p0;
                float den = d.x * e.y - d.y * e.x;
                if (Mathf.Abs(den) < 1e-6f) continue;
                // Where the line from the middle crosses this edge: dist along the line, k along the edge.
                float dist = (p0.x * e.y - p0.y * e.x) / den;
                float k = (p0.x * d.y - p0.y * d.x) / den;
                if (k < 0f || k > 1f || dist <= best) continue;
                best = dist;
                var n = new Vector2(e.y, -e.x).normalized;
                bestN = Vector2.Dot(n, d) < 0f ? -n : n;
            }
            if (best <= 0f) best = Half(t).z * sz;
            normal = new Vector3(bestN.x, 0f, bestN.y);
            return new Vector3(d.x * best, 0f, d.y * best);
        }

        // ---- The U's edge. A line out from the middle of a U can cross its edge more than once (into the gap
        // between the arms), so on a U a part's "angle" is instead how far round the edge it is: 0 at the
        // bottom of the gap, going left (negative) or right (positive) along the inside of the arm, round its tip,
        // down the outside, to 180 at the back. Like an angle, -a is the mirror image of a.

        /// Where the walk round the edge starts: the bottom of the gap (the middle of the inner side).
        static int UStart => UOutlineN + UOutlineN / 2;
        const int UOutlineN = 96;

        static Vector2 UPoint(int i, float sx, float sz)
        {
            var o = Outline(BodyType.UShaped);
            return Vector2.Scale(o[((i % o.Count) + o.Count) % o.Count], new Vector2(sx, sz));
        }

        /// The whole way round the U's edge (stretched).
        static float UPerimeter(float sx, float sz)
        {
            int n = Outline(BodyType.UShaped).Count;
            float p = 0f;
            for (int i = 0; i < n; i++) p += (UPoint(i + 1, sx, sz) - UPoint(i, sx, sz)).magnitude;
            return p;
        }

        /// The outward direction of the edge from point i to point i+1 (the walk goes clockwise seen from above).
        static Vector2 UOut(int i, float sx, float sz)
        {
            var e = UPoint(i + 1, sx, sz) - UPoint(i, sx, sz);
            var n = new Vector2(-e.y, e.x).normalized;
            // Make sure it points out of the U: a step outward from the middle of this edge lands outside.
            var mid = (UPoint(i, sx, sz) + UPoint(i + 1, sx, sz)) * 0.5f;
            return UInside(mid + n * 0.01f, sx, sz) ? -n : n;
        }

        static bool UInside(Vector2 q, float sx, float sz)
        {
            int n = Outline(BodyType.UShaped).Count;
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = UPoint(i, sx, sz);
                var b = UPoint(j, sx, sz);
                if ((a.y > q.y) != (b.y > q.y) && q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        static Vector3 URim(float where, float sx, float sz, out Vector3 normal)
        {
            where = Mathf.DeltaAngle(0f, where);
            float per = UPerimeter(sx, sz);
            // Going forward round the outline from the gap goes left; so left (negative) is the first half.
            float go = where <= 0f ? -where / 360f * per : per - where / 360f * per;
            int n = Outline(BodyType.UShaped).Count;
            for (int k = 0; k < n; k++)
            {
                int i = UStart + k;
                var a = UPoint(i, sx, sz);
                var b = UPoint(i + 1, sx, sz);
                float len = (b - a).magnitude;
                if (go <= len || k == n - 1)
                {
                    var p = Vector2.Lerp(a, b, len > 0f ? Mathf.Clamp01(go / len) : 0f);
                    var o = UOut(i, sx, sz);
                    normal = new Vector3(o.x, 0f, o.y);
                    return new Vector3(p.x, 0f, p.y);
                }
                go -= len;
            }
            normal = Vector3.back;
            return Vector3.zero;
        }

        /// On a U: the place round the edge nearest a point seen from above (as URim takes it), and how far
        /// inside the body that point is (negative when it is outside).
        public static float UNearest(Vector3 local, float sx, float sz, out float inside)
        {
            var q = new Vector2(local.x, local.z);
            int n = Outline(BodyType.UShaped).Count;
            float best = float.MaxValue, bestAt = 0f, walked = 0f;
            for (int k = 0; k < n; k++)
            {
                int i = UStart + k;
                var a = UPoint(i, sx, sz);
                var b = UPoint(i + 1, sx, sz);
                var e = b - a;
                float len = e.magnitude;
                float t = len > 0f ? Mathf.Clamp01(Vector2.Dot(q - a, e) / (len * len)) : 0f;
                float d = (a + e * t - q).magnitude;
                if (d < best) { best = d; bestAt = walked + t * len; }
                walked += len;
            }
            inside = UInside(q, sx, sz) ? best : -best;
            float half = walked * 0.5f;
            return bestAt <= half ? -bestAt / walked * 360f : (walked - bestAt) / walked * 360f;
        }

        /// Where one of the insides (nucleus, specks) goes in this body type, from its place in the normal oval.
        public static (Vector3 pos, Vector3 scale) Inside(BodyType t, Vector3 pos, Vector3 scale)
        {
            switch (t)
            {
                case BodyType.Sideways:
                    return (new Vector3(pos.z, pos.y, pos.x), new Vector3(scale.z, scale.y, scale.x));
                case BodyType.Noodle:
                    return (new Vector3(pos.x / CellBody.Width * NoodleR * 0.55f, pos.y * 0.8f, pos.z / CellBody.Length * NoodleLength * 0.85f), scale * 0.62f);
                case BodyType.UShaped:
                {
                    Spine(t, Mathf.Clamp(pos.z / CellBody.Length * 0.9f, -0.85f, 0.85f), out var p, out var n);
                    var at = p + n * (pos.x / CellBody.Width * UArmR * 0.45f);
                    return (new Vector3(at.x, pos.y * 0.8f, at.y), scale * 0.55f);
                }
                default: return (pos, scale);
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Spork.Creature
{
    /// Builds smooth, rounded meshes for the land creatures out of balls, tubes and thin fins. Every corner carries its
    /// colouring for the creature skin shader: either skin (the creature's own colours) or paint (a colour of its own).
    public class Sculpt
    {
        /// How a spot is coloured.
        public struct Ink
        {
            public Color paint;      // a = 1: skin, 0: painted
            public Vector4 skin;     // belly (-1 back .. 1 belly), pattern, second colour, shine

            public static Ink Skin(float belly = -0.2f, float pattern = 0f, float accent = 0f, float shade = 1f) =>
                new Ink { paint = new Color(shade, shade, shade, 1f), skin = new Vector4(belly, pattern, accent, 0.3f) };
            public static Ink Paint(Color c, float shine = 0.4f) => new Ink { paint = new Color(c.r, c.g, c.b, 0f), skin = new Vector4(0f, 0f, 0f, shine) };
            public static Ink Mix(Ink a, Ink b, float k) => new Ink { paint = Color.Lerp(a.paint, b.paint, k), skin = Vector4.Lerp(a.skin, b.skin, k) };
        }

        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector4> skins = new List<Vector4>(), rests = new List<Vector4>();
        readonly List<int> tris = new List<int>();
        /// Everything added is moved by this.
        public Matrix4x4 at = Matrix4x4.identity;
        /// How the pattern is laid on the skin of this piece: its size, and how far along the creature it counts as (0 head, 1 tail).
        public Vector3 patternScale = Vector3.one;
        public float along = 0.7f;

        int V(Vector3 p, Ink ink)
        {
            p = at.MultiplyPoint3x4(p);
            verts.Add(p);
            colors.Add(ink.paint);
            skins.Add(ink.skin);
            var r = Vector3.Scale(p, patternScale);
            rests.Add(new Vector4(r.x, r.y, r.z, along));
            return verts.Count - 1;
        }

        void Out(int a, int b, int c, Vector3 inside)
        {
            inside = at.MultiplyPoint3x4(inside);
            var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (Vector3.Dot(n, (verts[a] + verts[b] + verts[c]) / 3f - inside) < 0f) { int t = b; b = c; c = t; }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        /// An egg shape: centre and radii. ink gets the direction from the middle (a unit vector).
        public void Ball(Vector3 centre, Vector3 r, System.Func<Vector3, Ink> ink, int lon = 14, int lat = 9)
        {
            // The poles are along Z, so eyes and noses get their rings facing out.
            var ring = new int[lat + 1, lon];
            for (int y = 0; y <= lat; y++)
            {
                float th = Mathf.PI * y / lat;
                for (int x = 0; x < lon; x++)
                {
                    if (x > 0 && (y == 0 || y == lat)) { ring[y, x] = ring[y, 0]; continue; }
                    float ph = 2f * Mathf.PI * x / lon;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th));
                    ring[y, x] = V(centre + Vector3.Scale(d, r), ink(d));
                }
            }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int x1 = (x + 1) % lon;
                    if (y > 0) Out(ring[y, x], ring[y, x1], ring[y + 1, x], centre);
                    if (y < lat - 1) Out(ring[y, x1], ring[y + 1, x1], ring[y + 1, x], centre);
                }
        }

        public void Ball(Vector3 centre, Vector3 r, Ink ink, int lon = 14, int lat = 9) => Ball(centre, r, _ => ink, lon, lat);
        public void Ball(Vector3 centre, float r, Ink ink, int lon = 12, int lat = 8) => Ball(centre, Vector3.one * r, _ => ink, lon, lat);

        /// A ball seen from +Z made of rings at given angles (degrees from +Z), each with its own colour: for eyes.
        public void Rings(float r, (float angle, Ink ink)[] rings, int lon = 22)
        {
            int[] prev = null;
            foreach (var (angle, ink) in rings)
            {
                var cur = new int[lon];
                float th = angle * Mathf.Deg2Rad;
                for (int x = 0; x < lon; x++)
                {
                    float ph = 2f * Mathf.PI * x / lon;
                    cur[x] = V(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th)) * r, ink);
                }
                if (prev != null)
                    for (int x = 0; x < lon; x++)
                    {
                        int x1 = (x + 1) % lon;
                        Out(prev[x], prev[x1], cur[x], Vector3.zero);
                        Out(prev[x1], cur[x1], cur[x], Vector3.zero);
                    }
                prev = cur;
            }
        }

        /// A shape turned on a lathe round Z, through points (z, distance from the axis), smoothed. It can go up the outside
        /// and back down the inside, like a cup: the faces point left of the way it is drawn going up. ink gets 0..1 along it.
        public void Lathe(Vector2[] profile, System.Func<float, Ink> ink, int lon = 18, int steps = 3)
        {
            int n = profile.Length;
            var pts = new List<Vector2>();
            Vector2 P(int i) => i < 0 ? profile[0] * 2f - profile[1] : i >= n ? profile[n - 1] * 2f - profile[n - 2] : profile[i];
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    pts.Add(new Vector2(Curve(P(i - 1).x, P(i).x, P(i + 1).x, P(i + 2).x, t), Mathf.Max(0f, Curve(P(i - 1).y, P(i).y, P(i + 1).y, P(i + 2).y, t))));
                }
            pts.Add(profile[n - 1]);
            int[] prev = null;
            for (int i = 0; i < pts.Count; i++)
            {
                var cur = new int[lon];
                var c = ink(i / (float)(pts.Count - 1));
                for (int x = 0; x < lon; x++)
                {
                    float a = 2f * Mathf.PI * x / lon;
                    cur[x] = V(new Vector3(Mathf.Cos(a) * pts[i].y, Mathf.Sin(a) * pts[i].y, pts[i].x), c);
                }
                if (prev != null)
                {
                    var go = pts[i] - pts[i - 1];
                    for (int x = 0; x < lon; x++)
                    {
                        int x1 = (x + 1) % lon;
                        float a = 2f * Mathf.PI * (x + 0.5f) / lon;
                        var face = at.MultiplyVector(new Vector3(Mathf.Cos(a) * go.x, Mathf.Sin(a) * go.x, -go.y));
                        Toward(prev[x], prev[x1], cur[x], face);
                        Toward(prev[x1], cur[x1], cur[x], face);
                    }
                }
                prev = cur;
            }
        }

        void Toward(int a, int b, int c, Vector3 face)
        {
            var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (n.sqrMagnitude < 1e-16f) return;
            if (Vector3.Dot(n, face) < 0f) { int t = b; b = c; c = t; }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        /// Part of a round shell with its top at +Z: rings at (degrees from +Z, radius), open at the edge.
        public void Shell(List<(float angle, float r)> rings, System.Func<float, Ink> ink, int lon)
        {
            int[] prev = null;
            foreach (var (angle, r) in rings)
            {
                var cur = new int[lon];
                float th = angle * Mathf.Deg2Rad;
                for (int x = 0; x < lon; x++)
                {
                    float ph = 2f * Mathf.PI * x / lon;
                    cur[x] = V(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th)) * r, ink(angle));
                }
                if (prev != null)
                    for (int x = 0; x < lon; x++)
                    {
                        int x1 = (x + 1) % lon;
                        // The tucked-in edge faces down, away from the shell's middle height.
                        var inside = angle > 92f ? new Vector3(0f, 0f, r) : Vector3.zero;
                        Out(prev[x], prev[x1], cur[x], inside);
                        Out(prev[x1], cur[x1], cur[x], inside);
                    }
                prev = cur;
            }
        }

        /// A smooth tube through points, with a radius at each (rounded over the ends). ink gets 0..1 along it and the
        /// direction round it. squash makes it flatter (below 1) or taller up and down.
        public void Tube(Vector3[] path, float[] radius, System.Func<float, Vector3, Ink> ink, int sides = 10, int steps = 4, float squash = 1f, bool capped = true)
        {
            int n = path.Length;
            var pts = new List<Vector3>();
            var rs = new List<float>();
            Vector3 P(int i) => i < 0 ? path[0] * 2f - path[1] : i >= n ? path[n - 1] * 2f - path[n - 2] : path[i];
            float R(int i) => radius[Mathf.Clamp(i, 0, n - 1)];
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    pts.Add(Curve(P(i - 1), P(i), P(i + 1), P(i + 2), t));
                    rs.Add(Mathf.Max(0.001f, Curve(R(i - 1), R(i), R(i + 1), R(i + 2), t)));
                }
            pts.Add(path[n - 1]);
            rs.Add(radius[n - 1]);
            var up = Vector3.up;
            int[] prev = null;
            int first = -1;
            for (int i = 0; i < pts.Count; i++)
            {
                var d = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                if (Mathf.Abs(Vector3.Dot(d, up)) > 0.97f) up = Mathf.Abs(d.z) < 0.9f ? Vector3.forward : Vector3.up;
                var side = Vector3.Cross(up, d).normalized;
                var u = Vector3.Cross(d, side);
                up = u;
                float k = i / (float)(pts.Count - 1);
                if (i == 0 && capped) first = V(pts[0] - d * rs[0] * 0.5f, ink(0f, -d));
                var cur = new int[sides];
                for (int j = 0; j < sides; j++)
                {
                    float a = 2f * Mathf.PI * j / sides;
                    var o = side * Mathf.Cos(a) + u * Mathf.Sin(a) * squash;
                    cur[j] = V(pts[i] + o * rs[i], ink(k, o));
                }
                if (prev != null)
                {
                    var inside = (pts[i] + pts[i - 1]) * 0.5f;
                    for (int j = 0; j < sides; j++)
                    {
                        int j1 = (j + 1) % sides;
                        Out(prev[j], prev[j1], cur[j], inside);
                        Out(prev[j1], cur[j1], cur[j], inside);
                    }
                }
                else if (capped) for (int j = 0; j < sides; j++) Out(first, cur[j], cur[(j + 1) % sides], pts[0] + d * 0.01f);
                if (i == pts.Count - 1 && capped)
                {
                    int end = V(pts[i] + d * rs[i] * 0.5f, ink(1f, d));
                    for (int j = 0; j < sides; j++) Out(end, cur[j], cur[(j + 1) % sides], pts[i] - d * 0.01f);
                }
                prev = cur;
            }
        }

        static float Curve(float a, float b, float c, float d, float t) => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            new Vector3(Curve(a.x, b.x, c.x, d.x, t), Curve(a.y, b.y, c.y, d.y, t), Curve(a.z, b.z, c.z, d.z, t));

        /// A thin two-sided sheet: at(u, v) for u and v in 0..1.
        public void Sheet(int nu, int nv, System.Func<float, float, Vector3> point, System.Func<float, float, Ink> ink)
        {
            for (int face = 0; face < 2; face++)
            {
                var id = new int[nu + 1, nv + 1];
                for (int i = 0; i <= nu; i++)
                    for (int j = 0; j <= nv; j++)
                    {
                        float u = i / (float)nu, v = j / (float)nv;
                        id[i, j] = V(point(u, v) + new Vector3(face == 0 ? 0.003f : -0.003f, 0f, 0f), ink(u, v));
                    }
                for (int i = 0; i < nu; i++)
                    for (int j = 0; j < nv; j++)
                    {
                        int a = id[i, j], b = id[i + 1, j], c = id[i + 1, j + 1], d = id[i, j + 1];
                        if (face == 0) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
                        else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c); }
                    }
            }
        }

        /// Skin stretched between ribs (a wing, crest or frill) in the Y-Z plane: each rib runs from a root to a tip (y, z),
        /// and the edge dips in between them.
        public void Fin((Vector2 root, Vector2 tip)[] ribs, float dip, Color low, Color high, Ink rib, float ribSize = 0.013f, float painted = 0.15f)
        {
            Vector2 On(int i, float k)
            {
                // Ribs bow a little toward the front.
                var (a, b) = ribs[i];
                var d = b - a;
                return Vector2.Lerp(a, b, k) + new Vector2(-d.y, d.x) * -0.09f * Mathf.Sin(k * Mathf.PI);
            }
            int n = ribs.Length - 1;
            Sheet(n * 5, 6, (u, v) =>
            {
                float f = u * n;
                int i = Mathf.Min(n - 1, (int)f);
                float s = f - i, k = v * (1f - dip * 4f * s * (1f - s));
                var p = Vector2.Lerp(On(i, k), On(i + 1, k), s);
                return new Vector3(0.012f * Mathf.Sin(s * Mathf.PI) * v, p.x, p.y);
            }, (u, v) => Ink.Mix(Ink.Skin(0f, 0f, 1f - v * 0.6f), Ink.Paint(Color.Lerp(low, high, v * v), 0.2f), painted + 0.35f * v));
            for (int i = 0; i <= n; i++)
            {
                int r = i;
                float size = i == 0 ? ribSize * 1.7f : ribSize;
                Vector3 T(float k) { var p = On(r, k); return new Vector3(0f, p.x, p.y); }
                Tube(new[] { T(0f), T(0.35f), T(0.7f), T(1f) }, new[] { size * 1.3f, size, size * 0.75f, size * 0.3f }, (k, o) => rib, 6, 2);
            }
        }

        /// A one-sided sheet seen from above: at(u, v) for u and v in 0..1.
        public void Patch(int nu, int nv, System.Func<float, float, Vector3> point, System.Func<float, float, Ink> ink)
        {
            var id = new int[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
                for (int j = 0; j <= nv; j++) id[i, j] = V(point(i / (float)nu, j / (float)nv), ink(i / (float)nu, j / (float)nv));
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    var below = (verts[id[i, j]] + verts[id[i + 1, j + 1]]) * 0.5f - Vector3.up * 5f;
                    Out(id[i, j], id[i + 1, j], id[i + 1, j + 1], below);
                    if (i > 0) Out(id[i, j], id[i + 1, j + 1], id[i, j + 1], below);
                }
        }

        /// Turns everything made so far inside out (for a sky seen from within).
        public void Flip()
        {
            for (int i = 0; i < tris.Count; i += 3) (tris[i], tris[i + 1]) = (tris[i + 1], tris[i]);
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetColors(colors);
            m.SetUVs(0, skins);
            m.SetUVs(1, rests);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// What has been made so far, as something that can be worked with on any core.
        public Spork.Cell.Shape Shape(string name) => new Spork.Cell.Shape(name, verts.ToArray(), tris.ToArray()) { colors = colors.ToArray(), skins = skins.ToArray(), rests = rests.ToArray() };

        /// A mesh built once and shared by every creature.
        public static Mesh Cached(string key, System.Action<Sculpt> build) => Spork.Cell.MeshKit.CachedMesh("sculpt " + key, () =>
        {
            var s = new Sculpt();
            build(s);
            return s.Build(key);
        });
    }

    /// The materials of the creatures' skins: one per look, shared by every creature that wears it.
    public static class CreatureSkins
    {
        /// The plain skin material the others are copied from. Set once by the game at start.
        public static Material template;
        static readonly Dictionary<(Color, Color, CreaturePattern, float, bool), Material> made = new Dictionary<(Color, Color, CreaturePattern, float, bool), Material>();

        public static Material Of(CreatureDesign d)
        {
            float shine = d.bodyTexture == Spork.Cell.BodyTexture.Smooth ? 0.62f : d.bodyTexture == Spork.Cell.BodyTexture.Normal ? 0.3f : 0.15f;
            var key = (d.bodyColor, d.Accent, d.Pattern, shine, d.felted);
            if (made.TryGetValue(key, out var m) && m != null) return m;
            m = template != null ? new Material(template) : new Material(Shader.Find("Spork/CreatureSkin"));
            m.name = "creature skin";
            m.SetColor("_BaseColor", d.bodyColor);
            m.SetColor("_AccentColor", d.Accent);
            m.SetColor("_BellyColor", d.Belly);
            m.SetFloat("_Pattern", (float)d.Pattern);
            m.SetFloat("_Shine", shine);
            m.SetFloat("_Felt", d.felted ? 1f : 0f);
            made[key] = m;
            return m;
        }

        static readonly int Glow = Shader.PropertyToID("_Glow");
        static MaterialPropertyBlock block;

        /// Lights a part up (the one being pointed at in the editor), or puts it back.
        public static void Light(Transform part, float amount)
        {
            if (part == null) return;
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetFloat(Glow, amount);
            foreach (var r in part.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(amount > 0f ? block : null);
        }
    }
}

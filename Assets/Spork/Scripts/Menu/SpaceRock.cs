using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Spork.Menu
{
    /// The asteroid as a solid rock: lumpy, chipped and cratered, about 0.42 from its middle to its edge (so a size of 6 is a rock
    /// about 5 across). It is hollow, and most of its crystals grow inside, where they only show once it breaks. It splits into
    /// three pieces exactly along the seams that glow when it cracks (how near a spot is to a seam is in uv.x).
    /// Colours: red = sheltered (darker), green = inside (0 the burnt crust, 1 fresh rock), blue = crystal.
    public static class SpaceRock
    {
        public const float Radius = 0.42f;
        const int Fine = 60, Coarse = 9, Steps = 5;
        /// Which way each piece lies in the whole rock.
        static readonly Vector3[] Ways = { new Vector3(-0.8f, 0.58f, -0.1f).normalized, new Vector3(-0.05f, -1f, 0.1f).normalized, new Vector3(0.88f, 0.42f, 0.05f).normalized };

        static Mesh whole, chip;
        static readonly Mesh[] pieces = new Mesh[3];
        static readonly Vector3[] centres = new Vector3[3];

        static Task making;
        static Build[] made;

        /// Starts working the rock out on another core, so that it is there when it is needed.
        public static void Prepare() { if (whole == null && making == null) making = Task.Run(Work); }
        /// True when asking for a rock would not hold up the game.
        public static bool IsReady => whole != null || making != null && making.IsCompleted;

        public static Mesh Whole { get { Ready(); return whole; } }
        /// One of the three pieces, about its own middle.
        public static Mesh Piece(int i) { Ready(); return pieces[i]; }
        /// Where a piece's middle is in the whole rock.
        public static Vector3 Centre(int i) { Ready(); return centres[i]; }
        /// A small plain stone, for crumbs.
        public static Mesh Chip { get { if (chip == null) chip = MakeChip(); return chip; } }

        /// A rock in the scene. Its material is one of its own copies of Look/Asteroid.
        public static Transform Make(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        // ---------- The shape ----------

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        static float Noise(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float u = p.x - x, v = p.y - y, w = p.z - z;
            u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v); w = w * w * (3f - 2f * w);
            float L(float a, float b, float k) => a + (b - a) * k;
            return L(L(L(Hash(x, y, z), Hash(x + 1, y, z), u), L(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), u), v),
                L(L(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), u), L(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), u), v), w);
        }

        /// Noise at several sizes, about -0.5 to 0.5.
        static float Cloud(Vector3 p, int sizes)
        {
            float s = 0f, a = 0.5f;
            for (int i = 0; i < sizes; i++) { s += a * (Noise(p) - 0.5f); p = new Vector3(p.y, p.z, p.x) * 2.03f + new Vector3(11.7f, 5.3f, 8.1f); a *= 0.5f; }
            return s;
        }

        struct Crater { public Vector3 at; public float wide, deep; }
        struct Chop { public Vector3 way; public float far; }

        static Vector3 Any(System.Random rng)
        {
            float z = (float)rng.NextDouble() * 2f - 1f, a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt(1f - z * z);
            return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
        }

        static void Plan(int seed, out Crater[] craters, out Chop[] chops)
        {
            var rng = new System.Random(seed);
            craters = new Crater[34];
            for (int i = 0; i < craters.Length; i++)
            {
                // A few big ones, many small ones, none quite on another.
                float wide = i < 3 ? 0.42f - 0.05f * i : i < 11 ? 0.17f + 0.1f * (float)rng.NextDouble() : 0.06f + 0.08f * (float)rng.NextDouble();
                var at = Any(rng);
                for (int k = 0; k < 40; k++)
                {
                    bool free = true;
                    for (int j = 0; j < i; j++) free &= Mathf.Acos(Mathf.Clamp(Vector3.Dot(at, craters[j].at), -1f, 1f)) > (wide + craters[j].wide) * 0.8f;
                    if (free) break;
                    at = Any(rng);
                }
                craters[i] = new Crater { at = at, wide = wide, deep = wide * (0.33f + 0.14f * (float)rng.NextDouble()) };
            }
            chops = new Chop[11];
            for (int i = 0; i < chops.Length; i++) chops[i] = new Chop { way = Any(rng), far = 0.8f + 0.16f * (float)rng.NextDouble() };
        }

        /// How far the rock reaches in a direction (about 1), and how sheltered it is there.
        static float Reach(Vector3 d, Crater[] craters, Chop[] chops, out float shelter)
        {
            float r = 1.02f + Cloud(d * 1.35f + new Vector3(3.1f, 7.7f, 1.9f), 2) * 0.62f;
            // Broken-off flats, with worn edges.
            foreach (var c in chops)
            {
                float dot = Vector3.Dot(d, c.way);
                if (dot < 0.3f) continue;
                float lim = c.far / dot, k = Mathf.Clamp01(0.5f + 0.5f * (r - lim) / 0.05f);
                r = Mathf.Lerp(r, lim, k) - 0.05f * k * (1f - k);
            }
            float bumps = Cloud(d * 4.2f, 4), ridge = 1f - Mathf.Abs(Cloud(d * 2.7f + Vector3.one * 4f, 2)) * 5f;
            r += bumps * 0.13f + Mathf.Max(0f, ridge) * 0.025f + Cloud(d * 14f, 2) * 0.03f;
            shelter = Mathf.Clamp01(-bumps * 1.6f);
            float rough = Cloud(d * 6f + Vector3.one * 9f, 2);
            foreach (var c in craters)
            {
                float dot = Vector3.Dot(d, c.at);
                if (dot < 0.75f) continue;
                float x = Mathf.Acos(Mathf.Min(1f, dot)) / c.wide * (1f + rough * 0.5f);
                if (x > 1.7f) continue;
                float bowl = x < 1f ? 1f - x * x : 0f, lip = Mathf.Exp(-(x - 1.05f) * (x - 1.05f) / 0.035f);
                r += c.deep * (lip * 0.3f - Mathf.Min(bowl * 1.35f, 1f));
                shelter = Mathf.Max(shelter, Mathf.Min(1f, bowl * 1.3f) * 0.85f);
            }
            return r;
        }

        static Vector3 Oval(Vector3 v) => new Vector3(v.x * 0.93f, v.y * 1.08f, v.z * 0.95f) * Radius;

        /// Which piece a direction belongs to, and how far it is from the seam.
        static int Side(Vector3 d, out float seam)
        {
            float best = -9f, next = -9f;
            int which = 0;
            for (int i = 0; i < 3; i++)
            {
                float v = Vector3.Dot(d, Ways[i]) + Cloud(d * 2.6f + Vector3.one * (i * 13f), 4) * 0.75f;
                if (v > best) { next = best; best = v; which = i; }
                else if (v > next) next = v;
            }
            seam = best - next;
            return which;
        }

        /// The inside wall of the hollow.
        static float Hollow(Vector3 d) => 0.52f + Cloud(d * 3.4f + Vector3.one * 21f, 3) * 0.24f;

        /// Directions all round, and the triangles between them (a cube blown up into a ball, its edges joined).
        static void Ball(int n, out List<Vector3> dirs, out List<int> tris)
        {
            dirs = new List<Vector3>();
            tris = new List<int>();
            var known = new Dictionary<Vector3Int, int>();
            var list = dirs;
            int At(Vector3Int p)
            {
                if (known.TryGetValue(p, out int i)) return i;
                var q = new Vector3(Mathf.Tan((p.x / (float)n - 0.5f) * Mathf.PI / 2f), Mathf.Tan((p.y / (float)n - 0.5f) * Mathf.PI / 2f), Mathf.Tan((p.z / (float)n - 0.5f) * Mathf.PI / 2f));
                list.Add(q.normalized);
                return known[p] = list.Count - 1;
            }
            for (int axis = 0; axis < 3; axis++)
                for (int end = 0; end < 2; end++)
                    for (int u = 0; u < n; u++)
                        for (int v = 0; v < n; v++)
                        {
                            Vector3Int P(int a, int b) { var p = Vector3Int.zero; p[axis] = end * n; p[(axis + 1) % 3] = a; p[(axis + 2) % 3] = b; return p; }
                            int i0 = At(P(u, v)), i1 = At(P(u + 1, v)), i2 = At(P(u + 1, v + 1)), i3 = At(P(u, v + 1));
                            tris.AddRange(end == 1 ? new[] { i0, i1, i2, i0, i2, i3 } : new[] { i0, i2, i1, i0, i3, i2 });
                        }
        }

        class Build
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            public int Put(Vector3 p, Vector3 normal, Color col, float seam)
            {
                v.Add(p); n.Add(normal); c.Add(col); uv.Add(new Vector2(seam, 0f));
                return v.Count - 1;
            }

            /// A flat triangle that faces about the way it is told to.
            public void Flat(Vector3 a, Vector3 b, Vector3 d, Vector3 toward, Color col, float seam)
            {
                var m = Vector3.Cross(b - a, d - a).normalized;
                if (Vector3.Dot(m, toward) < 0f) m = -m;
                int i = Put(a, m, col, seam);
                Put(b, m, col, seam); Put(d, m, col, seam);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            /// A six-sided crystal with a blunt point.
            public void Shard(Vector3 at, Vector3 way, float tall, float wide, float turn, bool inside)
            {
                var side = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var other = Vector3.Cross(way, side);
                var col = new Color(0f, inside ? 1f : 0f, 1f, 1f);
                Vector3 On(int k, float r) { float a = turn + k * Mathf.PI / 3f; return (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * r * (k % 2 == 0 ? 1f : 0.78f); }
                var foot = at - way * tall * 0.25f;
                var tip = at + way * tall + On(1, wide * 0.25f);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 a = foot + On(k, wide * 0.8f), b = foot + On(k + 1, wide * 0.8f), a2 = at + way * tall * 0.72f + On(k, wide), b2 = at + way * tall * 0.72f + On(k + 1, wide);
                    var o = On(k, 1f) + On(k + 1, 1f);
                    Flat(a, b, b2, o, col, 9f);
                    Flat(a, b2, a2, o, col, 9f);
                    Flat(a2, b2, tip, o, col, 9f);
                }
            }

            public Mesh Done(string name, Vector3 middle)
            {
                if (middle != Vector3.zero) for (int i = 0; i < v.Count; i++) v[i] -= middle;
                var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        /// One number for an edge, whichever way round. (Not one half shifted up: those nearly all fall in the same few slots of a Dictionary.)
        static long Edge(int p, int q) => p < q ? p * 1000003L + q : q * 1000003L + p;

        static int Most(int[] side, int a, int b, int c) => side[a] == side[b] || side[a] == side[c] ? side[a] : side[b];

        /// Evens out the saw teeth along the seams (the triangles' own edges), and puts the seams exactly there.
        static void Straighten(List<Vector3> dirs, List<int> tris, int[] side, float[] seam)
        {
            var owner = new Dictionary<long, int>();
            var next = new Dictionary<int, List<int>>();
            for (int k = 0; k < tris.Count; k += 3)
            {
                int w = Most(side, tris[k], tris[k + 1], tris[k + 2]);
                for (int e = 0; e < 3; e++)
                {
                    int p = tris[k + e], q = tris[k + (e + 1) % 3];
                    long key = Edge(p, q);
                    if (!owner.TryGetValue(key, out int o)) { owner[key] = w; continue; }
                    if (o == w) continue;
                    foreach (var (x, y) in new[] { (p, q), (q, p) })
                    {
                        if (!next.TryGetValue(x, out var l)) next[x] = l = new List<int>();
                        l.Add(y);
                    }
                }
            }
            for (int pass = 0; pass < 4; pass++)
            {
                var to = new Dictionary<int, Vector3>();
                foreach (var (i, l) in next)
                {
                    var s = Vector3.zero;
                    foreach (int j in l) s += dirs[j];
                    to[i] = Vector3.Slerp(dirs[i], (s / l.Count).normalized, 0.55f);
                }
                foreach (var (i, d) in to) dirs[i] = d;
            }
            foreach (int i in next.Keys) seam[i] = 0f;
        }

        static void Form(List<Vector3> d, List<int> tris, Crater[] cr, Chop[] ch, out Vector3[] at, out Vector3[] normals, out float[] shelter)
        {
            var p = new Vector3[d.Count];
            var s = new float[d.Count];
            // (On all the computer's cores.)
            Parallel.For(0, p.Length, i => p[i] = Oval(d[i] * Reach(d[i], cr, ch, out s[i])));
            var nor = new Vector3[p.Length];
            for (int k = 0; k < tris.Count; k += 3)
            {
                int a = tris[k], b = tris[k + 1], c = tris[k + 2];
                var m = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
                if (Vector3.Dot(m, p[a]) < 0f) m = -m;
                nor[a] += m; nor[b] += m; nor[c] += m;
            }
            for (int i = 0; i < nor.Length; i++) nor[i] = nor[i].normalized;
            (at, normals, shelter) = (p, nor, s);
        }

        static Mesh MakeChip()
        {
            Plan(5, out var craters, out var chops);
            Ball(Coarse, out var dirs, out var tris);
            Form(dirs, tris, craters, chops, out var at, out var normals, out var shelter);
            var b = new Build();
            for (int i = 0; i < at.Length; i++) b.Put(at[i], normals[i], new Color(shelter[i], 0.35f, 0f, 1f), 9f);
            b.t.AddRange(tris);
            return b.Done("Asteroid chip", Vector3.zero);
        }

        static void Ready()
        {
            if (whole != null && pieces[0] != null && pieces[1] != null && pieces[2] != null) return;
            if (made == null) { if (making != null) making.Wait(); if (made == null) Work(); }
            making = null;
            whole = made[3].Done("Asteroid", Vector3.zero);
            for (int w = 0; w < 3; w++) pieces[w] = made[w].Done("Asteroid piece " + (w + 1), centres[w]);
            made = null;
        }

        static void Work()
        {
            Plan(11, out var craters, out var chops);
            Ball(Fine, out var dirs, out var tris);
            var side = new int[dirs.Count];
            var seam = new float[dirs.Count];
            {
                var d = dirs;
                Parallel.For(0, side.Length, i => side[i] = Side(d[i], out seam[i]));
                Straighten(dirs, tris, side, seam);
            }
            Form(dirs, tris, craters, chops, out var at, out var normals, out var shelter);
            var hollow = new Vector3[dirs.Count];
            Parallel.For(0, side.Length, i => hollow[i] = Oval(dirs[i] * Hollow(dirs[i])));

            var all = new Build();
            var parts = new[] { new Build(), new Build(), new Build() };
            for (int i = 0; i < at.Length; i++) all.Put(at[i], normals[i], new Color(shelter[i], 0f, 0f, 1f), seam[i]);
            all.t.AddRange(tris);

            // Each triangle goes to one piece: its outside, and the wall of the hollow behind it.
            var outer = new[] { new Dictionary<int, int>(), new Dictionary<int, int>(), new Dictionary<int, int>() };
            var inner = new[] { new Dictionary<int, int>(), new Dictionary<int, int>(), new Dictionary<int, int>() };
            var wall = new[] { new Dictionary<(int, int), int>(), new Dictionary<(int, int), int>(), new Dictionary<(int, int), int>() };
            var edges = new Dictionary<long, (int a, int b, int piece)>();
            for (int k = 0; k < tris.Count; k += 3)
            {
                int a = tris[k], b = tris[k + 1], c = tris[k + 2];
                int w = Most(side, a, b, c);
                var part = parts[w];
                foreach (int i in new[] { a, b, c })
                {
                    if (!outer[w].TryGetValue(i, out int o)) outer[w][i] = o = part.Put(at[i], normals[i], new Color(shelter[i], 0f, 0f, 1f), seam[i]);
                    part.t.Add(o);
                }
                foreach (int i in new[] { a, c, b })
                {
                    if (!inner[w].TryGetValue(i, out int o)) inner[w][i] = o = part.Put(hollow[i], -dirs[i], new Color(0.35f, 1f, 0f, 1f), 9f);
                    part.t.Add(o);
                }
                // The edges between two pieces: broken rock from the outside in to the hollow.
                foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
                {
                    long key = Edge(p, q);
                    if (!edges.TryGetValue(key, out var other)) { edges[key] = (p, q, w); continue; }
                    if (other.piece == w) continue;
                    foreach (int piece in new[] { w, other.piece })
                        for (int s = 0; s < Steps; s++)
                        {
                            float k0 = s / (float)Steps, k1 = (s + 1f) / Steps;
                            Vector3 p0 = Wall(at[p], hollow[p], k0), p1 = Wall(at[p], hollow[p], k1), q0 = Wall(at[q], hollow[q], k0), q1 = Wall(at[q], hollow[q], k1);
                            // Burnt near the outside, fresh further in; worn smooth from one bit to the next.
                            Color Tone(float k) => new Color(0.12f + 0.3f * k, Mathf.Clamp01(k * 5f + 0.1f), 0f, 1f);
                            int Spot(int i, int step, Vector3 v)
                            {
                                if (!wall[piece].TryGetValue((i, step), out int o)) wall[piece][(i, step)] = o = parts[piece].Put(v, Vector3.zero, Tone(step / (float)Steps), step / (float)Steps * 0.6f);
                                return o;
                            }
                            int a0 = Spot(p, s, p0), a1 = Spot(p, s + 1, p1), b0 = Spot(q, s, q0), b1 = Spot(q, s + 1, q1);
                            foreach (var (x, y, z) in new[] { (a0, b0, b1), (a0, b1, a1) })
                            {
                                var part2 = parts[piece];
                                var m = Vector3.Cross(part2.v[y] - part2.v[x], part2.v[z] - part2.v[x]);
                                if (Vector3.Dot(m, Ways[piece]) > 0f) m = -m;
                                foreach (int i in new[] { x, y, z }) { part2.n[i] += m; part2.t.Add(i); }
                            }
                        }
                }
            }

            for (int w = 0; w < 3; w++) foreach (int i in wall[w].Values) parts[w].n[i] = parts[w].n[i].normalized;

            // A few small dark crystals outside, sunk in the bottoms of craters; most of them line the hollow.
            var rng = new System.Random(4);
            float R() => (float)rng.NextDouble();
            for (int i = 1; i < 8; i += 2)
            {
                var d0 = craters[i].at;
                for (int k = 0; k < 4; k++)
                {
                    var d = (d0 + Any(rng) * craters[i].wide * 0.32f).normalized;
                    var foot = Oval(d * Reach(d, craters, chops, out _));
                    var way = (d + Any(rng) * 0.5f).normalized;
                    float tall = Radius * (0.05f + 0.05f * R()), wide = Radius * (0.014f + 0.01f * R()), turn = R() * 6f;
                    all.Shard(foot, way, tall, wide, turn, false);
                    parts[Side(d, out _)].Shard(foot, way, tall, wide, turn, false);
                }
            }
            for (int i = 0; i < 26; i++)
            {
                var d0 = Any(rng);
                int w = Side(d0, out float clear);
                if (clear < 0.12f) continue;
                for (int k = 0; k < 6; k++)
                {
                    var d = (d0 + Any(rng) * 0.2f).normalized;
                    parts[w].Shard(Oval(d * Hollow(d)), (-d + Any(rng) * 0.55f).normalized, Radius * (0.08f + 0.13f * R() * R()), Radius * (0.018f + 0.018f * R()), R() * 6f, true);
                }
            }

            for (int w = 0; w < 3; w++)
            {
                var sum = Vector3.zero;
                foreach (int i in outer[w].Keys) sum += at[i] + hollow[i];
                centres[w] = sum / (2f * outer[w].Count);
            }
            made = new[] { parts[0], parts[1], parts[2], all };
        }

        /// A spot on the broken face, k of the way from the outside to the hollow: uneven, but the same for both pieces.
        static Vector3 Wall(Vector3 from, Vector3 to, float k)
        {
            var p = Vector3.Lerp(from, to, k);
            var q = p / Radius * 3.4f;
            return p + new Vector3(Cloud(q, 3), Cloud(q + Vector3.one * 17f, 3), Cloud(q + Vector3.one * 31f, 3)) * (Radius * 0.42f * Mathf.Sin(k * Mathf.PI));
        }
    }
}

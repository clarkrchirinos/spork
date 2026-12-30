using System.Collections.Generic;
using System.Threading.Tasks;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// The place where you come down on a planet, 490 meters across, with land to look at far beyond. Its numbers are worked out on other cores
    /// (Prepare), then it is put up a little each frame (Raise), so the picture never stands still.
    public class Site : MonoBehaviour, IGround
    {
        const int Patch = 40, FarCells = 200;
        const float FarStep = 15f, Curve = 5000f;

        public PlanetPlan plan;
        public Landforms land;
        public Growths growths;
        /// How far the numbers are, and how many pieces still wait to be put up.
        public Task numbers;
        readonly Queue<System.Action> waiting = new Queue<System.Action>();
        readonly List<Object> own = new List<Object>();
        readonly List<Mesh> drawn = new List<Mesh>();
        public Material ground, things;
        Material water;
        Texture2D heights, colours;
        bool begun;
        /// The ramp of the ship: one can walk up it. (Its foot, its top, how wide; none when wide is 0.)
        public Vector3 rampFoot, rampTop;
        public float rampWide;

        class Corners { public string name; public Vector3[] verts, normals; public Color[] colours; public Vector4[] kinds; public int[] tris; }
        readonly List<Corners> patches = new List<Corners>();
        Corners far;

        public static Site Begin(PlanetPlan p, bool atOnce = false)
        {
            var s = new GameObject("Site on " + p.name).AddComponent<Site>();
            s.plan = p;
            if (atOnce) { s.Prepare(); while (!s.Raise(1000f)) { } }
            else s.numbers = Task.Run(s.Prepare);
            return s;
        }

        // ---------- Numbers ----------

        void Prepare()
        {
            land = new Landforms(plan);
            land.Work(l => (growths = new Growths(l)).Stand());
            int n = Landforms.Side, across = (n - 1) / Patch;
            // Along its edge the land goes with the coarser land beyond, so that there is no gap.
            int each = Mathf.RoundToInt(FarStep / Landforms.Step);
            float[] h = land.height;
            for (int i = 0; i < n; i++)
            {
                int a = i / each * each, b = Mathf.Min(n - 1, a + each);
                float k = (i - a) / (float)each;
                foreach (var (start, step) in new[] { (0, 1), ((n - 1) * n, 1), (0, n), (n - 1, n) }) h[start + i * step] = Mathf.Lerp(h[start + a * step], h[start + b * step], k);
            }
            var all = new Corners[across * across];
            Parallel.For(0, all.Length, c =>
            {
                int x0 = c % across * Patch, z0 = c / across * Patch, side = Patch + 1;
                var m = new Corners { name = "ground " + c, verts = new Vector3[side * side], normals = new Vector3[side * side], colours = new Color[side * side], kinds = new Vector4[side * side], tris = new int[Patch * Patch * 6] };
                for (int j = 0, v = 0; j < side; j++)
                    for (int i = 0; i < side; i++, v++)
                    {
                        int x = x0 + i, z = z0 + j, k = z * n + x;
                        m.verts[v] = new Vector3(x * Landforms.Step - Landforms.Extent, h[k], z * Landforms.Step - Landforms.Extent);
                        float dx = h[z * n + Mathf.Min(n - 1, x + 1)] - h[z * n + Mathf.Max(0, x - 1)], dz = h[Mathf.Min(n - 1, z + 1) * n + x] - h[Mathf.Max(0, z - 1) * n + x];
                        m.normals[v] = new Vector3(-dx, Landforms.Step * 2f, -dz).normalized;
                        m.colours[v] = land.colour[k].linear;
                        m.kinds[v] = new Vector4(land.kind[k].x, land.kind[k].y, land.Trod(m.verts[v].x, m.verts[v].z), 0f);
                    }
                Weave(m.tris, Patch, null);
                all[c] = m;
            });
            patches.AddRange(all);
            // The land beyond, coarser, falling away with the curve of the planet.
            int w = FarCells + 1;
            far = new Corners { name = "land beyond", verts = new Vector3[w * w], normals = new Vector3[w * w], colours = new Color[w * w], kinds = new Vector4[w * w] };
            Parallel.For(0, w, j =>
            {
                for (int i = 0; i < w; i++)
                {
                    float x = (i - FarCells / 2) * FarStep, z = (j - FarCells / 2) * FarStep;
                    int v = j * w + i;
                    bool inside = Mathf.Abs(x) < Landforms.Extent - 1f && Mathf.Abs(z) < Landforms.Extent - 1f;
                    if (inside) { far.normals[v] = Vector3.up; continue; }
                    float y = land.Height(x, z);
                    far.verts[v] = new Vector3(x, y - Drop(x, z), z);
                    far.normals[v] = new Vector3(land.Shape(x - 4f, z) - land.Shape(x + 4f, z), 8f, land.Shape(x, z - 4f) - land.Shape(x, z + 4f)).normalized;
                    far.colours[v] = land.Ground(x, z, out var kind).linear;
                    far.kinds[v] = new Vector4(kind.x, kind.y, 0f, 0f);
                }
            });
            var tris = new int[FarCells * FarCells * 6];
            int hole = Mathf.RoundToInt(Landforms.Extent / FarStep), half = FarCells / 2;
            int used = Weave(tris, FarCells, (i, j) => i >= half - hole && i < half + hole && j >= half - hole && j < half + hole);
            System.Array.Resize(ref tris, used);
            far.tris = tris;
            foreach (var heap in growths.heaps.Values) for (int i = 0; i < heap.colours.Count; i++) heap.colours[i] = heap.colours[i].linear;
        }

        /// The two triangles of each square; returns how many numbers it wrote.
        static int Weave(int[] tris, int cells, System.Func<int, int, bool> leave)
        {
            int t = 0;
            for (int j = 0; j < cells; j++)
                for (int i = 0; i < cells; i++)
                {
                    if (leave != null && leave(i, j)) continue;
                    int a = j * (cells + 1) + i, b = a + 1, c = a + cells + 1, d = c + 1;
                    (tris[t], tris[t + 1], tris[t + 2], tris[t + 3], tris[t + 4], tris[t + 5]) = (a, c, b, b, c, d);
                    t += 6;
                }
            return t;
        }

        /// How much lower something far off lies, for the planet is round.
        static float Drop(float x, float z) { float r = Mathf.Max(0f, Mathf.Sqrt(x * x + z * z) - Landforms.Extent * 1.42f); return r * r / (2f * Curve); }

        // ---------- Putting it up ----------

        public bool Ready { get; private set; }

        /// Puts up as much as can be done in so many milliseconds. True when all of it stands.
        public bool Raise(float ms)
        {
            if (Ready) return true;
            if (numbers != null)
            {
                if (!numbers.IsCompleted) return false;
                if (numbers.Exception != null) { var e = numbers.Exception; numbers = null; throw e; }
                numbers = null;
            }
            if (!begun) { begun = true; Line(); }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (waiting.Count > 0 && watch.Elapsed.TotalMilliseconds < ms) waiting.Dequeue()();
            return Ready = waiting.Count == 0;
        }

        void Line()
        {
            waiting.Enqueue(Stuff);
            waiting.Enqueue(Pictures);
            foreach (var p in patches) waiting.Enqueue(() => Put(p, ground, true));
            waiting.Enqueue(() => Put(far, ground, false));
            foreach (var kv in growths.heaps)
            {
                var (key, h) = (kv.Key, kv.Value);
                if (h.verts.Count == 0) continue;
                bool near = Mathf.Abs(key.Item1 + 0.5f) * Growths.Square < Landforms.Extent + 60f && Mathf.Abs(key.Item2 + 0.5f) * Growths.Square < Landforms.Extent + 60f;
                waiting.Enqueue(() =>
                {
                    var m = New($"things {key.Item1},{key.Item2}", h.verts.Count);
                    m.SetVertices(h.verts);
                    m.SetNormals(h.normals);
                    m.SetColors(h.colours);
                    m.SetUVs(0, h.kinds);
                    m.SetTriangles(h.tris, 0);
                    Show(m, things, near);
                });
            }
            if (land.water || land.clouds) waiting.Enqueue(Sheet);
        }

        T Own<T>(T o) where T : Object { o.hideFlags = HideFlags.DontSave; own.Add(o); return o; }

        void Stuff()
        {
            Material M(float isThings)
            {
                var m = Own(new Material(Sea.Look("SiteGround")) { name = plan.name + (isThings > 0f ? " things" : " ground") });
                m.SetFloat("_Things", isThings);
                m.SetFloat("_Kind", (int)plan.kind);
                m.SetColor("_A", plan.low);
                m.SetColor("_B", plan.mid);
                m.SetColor("_C", plan.high);
                m.SetVector("_Glow", new Vector4(plan.glow.r, plan.glow.g, plan.glow.b, plan.glow.a));
                m.SetFloat("_Water", land.water ? 1f : 0f);
                m.SetVector("_Seed", plan.seed);
                return m;
            }
            ground = M(0f);
            things = M(1f);
        }

        void Pictures()
        {
            Texture2D New(TextureFormat f, bool linear) => Own(new Texture2D(Landforms.Side, Landforms.Side, f, false, linear) { name = "site", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear });
            heights = New(TextureFormat.RFloat, true);
            colours = New(TextureFormat.RGBA32, false);
            heights.SetPixelData(land.height, 0);
            heights.Apply(false);
            colours.SetPixels(land.colour);
            colours.Apply(false);
        }

        /// The shaders look at this ground from now on (grass, water, small stones).
        public void Tell()
        {
            Shader.SetGlobalTexture("_SporkLandHeight", heights);
            Shader.SetGlobalTexture("_SporkLandColor", colours);
            Shader.SetGlobalVector("_SporkLand", new Vector4(Landforms.Extent, Landforms.Step, Landforms.Side, 1f));
            Shader.SetGlobalVector("_SporkIsleSheet", Vector4.zero);
            Shader.SetGlobalVector("_SporkWind", new Vector4(LandLook.Wind.x, LandLook.Wind.z, plan.air, 0f));
        }

        Mesh New(string name, int corners)
        {
            var m = Own(new Mesh { name = name, indexFormat = corners > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
            drawn.Add(m);
            return m;
        }

        void Put(Corners c, Material mat, bool shadows)
        {
            var m = New(c.name, c.verts.Length);
            m.SetVertices(c.verts);
            m.SetNormals(c.normals);
            m.SetColors(c.colours);
            m.SetUVs(0, c.kinds);
            m.SetTriangles(c.tris, 0);
            Show(m, mat, shadows);
        }

        GameObject Show(Mesh m, Material mat, bool shadows)
        {
            m.RecalculateBounds();
            // (The other side of the bus: nobody reads these again.)
            m.UploadMeshData(true);
            var go = new GameObject(m.name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        /// The water, or the sea of clouds: a round sheet, finer in the middle, that falls away with the ground.
        void Sheet()
        {
            const int round = 96;
            int rings = land.clouds ? 110 : 40;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= round; i++)
                {
                    float r = 1500f * Mathf.Pow(j / (float)rings, 1.7f), a = i * 2f * Mathf.PI / round;
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    v.Add(new Vector3(x, -Drop(x, z), z));
                    if (j == rings || i == round) continue;
                    int k = j * (round + 1) + i;
                    t.AddRange(new[] { k, k + 1, k + round + 1, k + 1, k + round + 2, k + round + 1 });
                }
            var m = New(land.clouds ? "sea of clouds" : "water", v.Count);
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            if (land.clouds)
            {
                water = Own(new Material(Sea.Look("SiteClouds")));
                water.SetColor("_Pale", Color.Lerp(plan.high, Color.white, 0.3f));
                water.SetColor("_Dark", Color.Lerp(plan.low, plan.mid, 0.4f));
                // (Under the dust and spray.)
                water.renderQueue = 2990;
            }
            else
            {
                water = Own(new Material(Sea.Look("SiteWater")));
                water.SetColor("_BaseColor", plan.sea * 1.1f);
                var pale = Color.Lerp(plan.sea, Color.Lerp(plan.sky, Color.white, 0.25f), 0.6f);
                water.SetColor("_Shallow", pale);
            }
            Show(m, water, false);
        }

        void OnDestroy()
        {
            // (Its numbers may still be on their way: they are let go when done.)
            foreach (var o in own) if (o != null) CellAssets.Kill(o);
        }

        // ---------- Walking ----------

        /// How high the ramp is there, if one stands on it.
        float? Ramp(float x, float z)
        {
            if (rampWide <= 0f) return null;
            Vector2 a = new Vector2(rampFoot.x, rampFoot.z), d = new Vector2(rampTop.x, rampTop.z) - a, p = new Vector2(x, z) - a;
            float len = d.magnitude, along = Vector2.Dot(p, d) / (len * len), side = Mathf.Abs(p.x * d.y - p.y * d.x) / len;
            return along < 0f || along > 1f || side > rampWide * 0.5f ? (float?)null : Mathf.Lerp(rampFoot.y, rampTop.y, along);
        }

        public float HeightAt(float x, float z) { float h = land.Height(x, z); return Ramp(x, z) is float r && r > h ? r : h; }

        public Vector3 Move(Vector3 from, Vector3 to, float radius, bool airborne)
        {
            var p = to;
            var q = new Vector2(p.x, p.z);
            bool onRamp = Ramp(from.x, from.z) is float r0 && from.y > r0 - 0.4f && r0 > land.Height(from.x, from.z) + 0.3f;
            if (!onRamp)
                for (int pass = 0; pass < 2; pass++)
                    foreach (int i in land.Near(q.x, q.y))
                    {
                        var o = land.rocks[i];
                        var d = q - o.at;
                        float min = o.radius + radius;
                        if (d.sqrMagnitude < min * min && p.y < o.top && p.y + 1.4f > o.foot) { if (d.sqrMagnitude < 1e-6f) d = Vector2.right; q = o.at + d.normalized * min; }
                    }
            // One can't go farther from the ship than this.
            AtTheEdge = q.magnitude > Landforms.Walk;
            if (AtTheEdge) q = q.normalized * Landforms.Walk;
            (p.x, p.z) = (q.x, q.y);
            if (Free(from, p.x, p.z, airborne)) return p;
            // Along it, if not through it.
            if (Mathf.Abs(p.x - from.x) > 1e-4f && Free(from, p.x, from.z, airborne)) p.z = from.z;
            else if (Mathf.Abs(p.z - from.z) > 1e-4f && Free(from, from.x, p.z, airborne)) p.x = from.x;
            else (p.x, p.z) = (from.x, from.z);
            return p;
        }

        /// Can one take this step: not up a wall, not into deep water, not into a rock?
        bool Free(Vector3 from, float x, float z, bool airborne)
        {
            float run = new Vector2(x - from.x, z - from.z).magnitude;
            if (run < 1e-4f) return true;
            float was = HeightAt(from.x, from.z), now = HeightAt(x, z), deep = land.Depth(x, z), before = land.Depth(from.x, from.z), most = land.clouds ? -0.4f : Landforms.Wade;
            if (deep > most && deep > before) return false;
            // (Where there would be no way back up, and out of the water or the clouds, one can climb anything.)
            bool help = now - was < 3f && (land.easy[Landforms.CellOf(from.x, from.z)] || before > most - 0.7f);
            return (now - was) / run <= Landforms.Climb || airborne && from.y >= now || help;
        }
        /// You just walked against the end of the land.
        public bool AtTheEdge { get; private set; }

        public bool Blocked(Vector3 p, float radius)
        {
            if (p.y < land.Height(p.x, p.z) + radius) return true;
            foreach (int i in land.Near(p.x, p.z))
            {
                var o = land.rocks[i];
                if ((o.at - new Vector2(p.x, p.z)).sqrMagnitude < (o.radius + radius) * (o.radius + radius) && p.y < o.top + radius && p.y > o.foot - radius) return true;
            }
            return false;
        }
    }
}

using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;

namespace Spork.WarStage
{
    /// The other islands, seen from far off: their real shape, roughly. On the horizon, where the sea map has them, and as toys in
    /// the sailing story.
    public static class FarLands
    {
        public class Land
        {
            public Mesh mesh, shore;
            public float[] high;
            /// How high it is there (in the mesh's own size).
            public float At(float x, float z)
            {
                float u = Mathf.Clamp((x / Island.Extent + 1f) * 0.5f * (Side - 1), 0f, Side - 1.001f), v = Mathf.Clamp((z / Island.Extent + 1f) * 0.5f * (Side - 1), 0f, Side - 1.001f);
                int i = (int)u, k = (int)v;
                float a = Mathf.Lerp(high[k * Side + i], high[k * Side + i + 1], u - i), b = Mathf.Lerp(high[(k + 1) * Side + i], high[(k + 1) * Side + i + 1], u - i);
                return Mathf.Lerp(a, b, v - k);
            }
        }

        const int Side = 60;
        /// Hills look low from so far away; and how far off they are, and how big there.
        public const float Taller = 1.5f, Off = 640f, Size = 0.6f, Apart = 32f, HazeThere = 0.56f;
        static readonly Color[] Leaves = { new Color(0.5f, 0.27f, 0.74f), new Color(0.27f, 0.42f, 0.82f), new Color(0.9f, 0.5f, 0.76f), new Color(0.4f, 0.3f, 0.78f) };
        static readonly Dictionary<int, Land> made = new Dictionary<int, Land>();
        static readonly int TintId = Shader.PropertyToID("_Tint"), HazeId = Shader.PropertyToID("_Haze");
        static Mesh huts;

        /// (It changes the island in use, so whoever calls it sets that afterwards.)
        public static Land Of(int map)
        {
            if (made.TryGetValue(map, out var land) && land.mesh != null) return land;
            Island.Use(map);
            land = new Land { high = new float[Side * Side] };
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            float step = 2f * Island.Extent / (Side - 1);
            for (int z = 0; z < Side; z++)
                for (int x = 0; x < Side; x++)
                {
                    float wx = -Island.Extent + x * step, wz = -Island.Extent + z * step, h = Island.Height(wx, wz);
                    if (Island.Depth(wx, wz) > 0f && Island.WaterY(wx, wz) > Island.SeaY) h = Island.WaterY(wx, wz);
                    land.high[z * Side + x] = h = h > 0f ? h * Taller : Mathf.Max(h, -4f);
                    v.Add(new Vector3(wx, h, wz));
                    var ground = h > Island.WaterY(wx, wz) * Taller - 0.01f && Island.Depth(wx, wz) > 0f && h > 0f ? new Color(0.3f, 0.68f, 0.8f) : Island.GroundColor(wx, wz);
                    ground.a = 1f;
                    // (The fire of a volcano, lit like the lamps.)
                    if (Island.Land.volcano > 0f && (new Vector2(wx, wz) - Island.VolcanoSpot).magnitude < Island.CraterWide) ground = new Color(1f, 0.42f, 0.1f, 0f);
                    c.Add(ground);
                }
            for (int z = 0; z < Side - 1; z++)
                for (int x = 0; x < Side - 1; x++)
                {
                    int a = z * Side + x;
                    if (Mathf.Max(land.high[a], land.high[a + 1], Mathf.Max(land.high[a + Side], land.high[a + Side + 1])) < 0f) continue;
                    t.AddRange(new[] { a, a + Side, a + 1, a + 1, a + Side, a + Side + 1 });
                }
            // Round trees, a few of them big enough to be seen from here.
            var dice = new System.Random(map);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            for (int i = 0, trees = 0; i < 900 && trees < 120; i++)
            {
                float x = R(-210f, 210f), z = R(-210f, 210f), h = land.At(x, z);
                if (h < 2.5f || Island.Depth(x, z) > -1f || R(0f, 1f) > 0.16f + Island.Weights(x, z).y) continue;
                trees++;
                float r = R(4.5f, 7.5f), turn = R(0f, 6.3f);
                var leaf = (Island.Land.kind == LandKind.Usual ? Leaves[dice.Next(Leaves.Length)] : Island.Land.leaves[dice.Next(3)]) * R(0.85f, 1.1f);
                // A trunk, and a crown of three lumps.
                Blob(v, c, t, new Vector3(x, h + r * 0.5f, z), new Vector3(r * 0.2f, r * 1.1f, r * 0.2f), new Color(0.3f, 0.2f, 0.22f));
                Blob(v, c, t, new Vector3(x, h + r * 1.9f, z), new Vector3(r, r * 0.85f, r), leaf);
                for (int k = 0; k < 2; k++) Blob(v, c, t, new Vector3(x + Mathf.Cos(turn + k * 2.6f) * r * 0.75f, h + r * (1.45f + 0.2f * k), z + Mathf.Sin(turn + k * 2.6f) * r * 0.75f), Vector3.one * r * 0.62f, leaf * 0.92f);
            }
            land.mesh = Mesh(v, c, t);
            Shore(land);
            made[map] = land;
            return land;
        }

        static Mesh Mesh(List<Vector3> v, List<Color> c, List<int> t)
        {
            var m = new Mesh { name = "far land", hideFlags = HideFlags.DontSave };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void Blob(List<Vector3> v, List<Color> c, List<int> t, Vector3 at, Vector3 size, Color color)
        {
            const int round = 7, rings = 4;
            color.a = 1f;
            int from = v.Count;
            for (int y = 0; y <= rings; y++)
                for (int x = 0; x < round; x++)
                {
                    float a = y * Mathf.PI / rings, b = (x + 0.5f * (y % 2)) * 2f * Mathf.PI / round;
                    v.Add(at + Vector3.Scale(size, new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b))));
                    c.Add(color * Mathf.Lerp(1.1f, 0.7f, y / (float)rings) + new Color(0f, 0f, 0f, 1f));
                }
            for (int y = 0; y < rings; y++)
                for (int x = 0; x < round; x++)
                {
                    int a = from + y * round + x, b = from + y * round + (x + 1) % round;
                    t.AddRange(new[] { a, b, a + round, b, b + round, a + round });
                }
        }

        /// Light water and a line of foam round it, for when it is seen from above.
        static void Shore(Land land)
        {
            const int n = 120;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            var rings = new[] { (0.9f, new Color(0.95f, 0.99f, 1f)), (1.012f, new Color(0.95f, 0.99f, 1f)), (1.02f, new Color(0.45f, 0.86f, 0.86f)), (1.09f, new Color(0.25f, 0.66f, 0.76f)), (1.2f, new Color(0.08f, 0.38f, 0.56f)) };
            for (int k = 0; k < rings.Length; k++)
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2f * Mathf.PI / n;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float coast = 100f / Island.Out(d.x * 100f, d.z * 100f);
                    v.Add(d * coast * (rings[k].Item1 + (k is 1 or 2 ? 0.008f * Mathf.Sin(i * 1.7f) : 0f)) + Vector3.up * (0.7f - k * 0.1f));
                    c.Add(rings[k].Item2);
                    if (k == 0) continue;
                    int p = (k - 1) * n + i, q = (k - 1) * n + (i + 1) % n;
                    t.AddRange(new[] { p, q, p + n, q, q + n, p + n });
                }
            land.shore = Mesh(v, c, t);
        }

        public static MeshRenderer Put(Transform parent, string name, Mesh mesh, Color tint, float haze)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Sea.Look("FarLand");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor(TintId, tint);
            block.SetFloat(HazeId, haze);
            r.SetPropertyBlock(block);
            return r;
        }

        /// A few round huts and a flag, with lamps that are lit at night.
        static Mesh Huts()
        {
            if (huts != null) return huts;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.257f, r = i == 0 ? 11f : 7f + i % 2 * 2f;
                var at = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a) * 24f, 0f, Mathf.Sin(a) * 24f);
                Blob(v, c, t, at, new Vector3(r, r * 1.05f, r), Color.white);
                int lamp = c.Count;
                Blob(v, c, t, at + new Vector3(0f, r * 1.25f, 0f), Vector3.one * 2.6f, new Color(1f, 0.85f, 0.6f));
                for (int k = lamp; k < c.Count; k++) { var q = c[k]; q.a = 0f; c[k] = q; }
            }
            return huts = Mesh(v, c, t);
        }

        /// Puts the three others on the horizon. Gives which way each of them is (degrees from north).
        public static List<float> Around(Transform parent, WarStageGame g)
        {
            var war = g.data.war;
            var root = new GameObject("far lands").transform;
            root.SetParent(parent, false);
            var others = new List<(int i, float way)>();
            for (int i = 0; i < Isles.Many; i++)
                if (i != war.at) { var d = WarMap.Where(i) - WarMap.Where(war.at); others.Add((i, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg)); }
            others.Sort((a, b) => a.way.CompareTo(b.way));
            // (None before another.)
            for (int pass = 0; pass < 20; pass++)
                for (int k = 0; k < others.Count - 1; k++)
                {
                    float close = Apart - (others[k + 1].way - others[k].way);
                    if (close <= 0f) continue;
                    others[k] = (others[k].i, others[k].way - close * 0.5f);
                    others[k + 1] = (others[k + 1].i, others[k + 1].way + close * 0.5f);
                }
            var ways = new List<float>();
            foreach (var (i, way) in others)
            {
                var land = Of(war.MapOf(i, g.data.map));
                var t = new GameObject("far land " + i).transform;
                t.SetParent(root, false);
                t.position = Quaternion.Euler(0f, way, 0f) * Vector3.forward * Off;
                t.localScale = Vector3.one * Size;
                Put(t, "land", land.mesh, Color.white, HazeThere);
                var town = Put(t, "town", Huts(), i == 0 ? g.Colour : TribeColours.All[Mathf.Clamp(war.isles[i - 1].colour, 0, TribeColours.All.Length - 1)], HazeThere * 0.8f).transform;
                town.localPosition = new Vector3(0f, land.At(0f, 0f), 0f);
                ways.Add(way);
            }
            return ways;
        }
    }
}

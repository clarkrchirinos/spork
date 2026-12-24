using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.CreatureStage
{
    public enum Area { Beach, Forest, Hills }

    /// The island of the creature stage, built in code: a height map with three areas (purple beach in the south, blue
    /// forest in the middle and east, orange hills in the north and west), cliffs in the hills, a lake in the forest, and
    /// the sea all round. Trees and rocks stand on it. It also keeps creatures on the ground, out of deep water, off
    /// cliffs they can't climb and out of tree trunks and rocks.
    public partial class Island : MonoBehaviour
    {
        /// The island's size: the coast is about this far from the middle (it wobbles in and out).
        public const float CoastRadius = 225f, SeaY = 0f, Extent = 270f;
        /// How deep water can be before a creature can't wade any further (metres).
        public const float WadeDepth = 0.9f;
        /// The steepest slope a creature can walk up (rise over run). Cliffs are steeper.
        public const float MaxClimb = 1.15f;
        /// The lake in the forest: its middle, size and water level.
        public static Vector2 LakeSpot { get; private set; } = new Vector2(70f, 20f);
        public const float LakeRadius = 30f, LakeY = 3.2f;
        /// Where the player's nest is: on the purple beach, a little up from the water.
        public static Vector2 NestSpot { get; private set; } = new Vector2(0f, -178f);

        // ---------- A different island each time ----------

        /// Which island this is. Each number is its own island; 0 is the first one ever made. All of them have the same key
        /// features: the purple beach with your nest in the south, the blue forest with its lake, and the orange hills with
        /// cliffs and a hilltop. What changes: the coast, where the forest, hills and lake lie, every hill and hollow, and
        /// where all the trees, rocks, nests and bones are.
        public static int Map { get; private set; }

        /// The coast's three waves (how big, and where they start), where in the noise the land is taken from, and which way
        /// the hills lie from the middle.
        static Vector3 coastSize = new Vector3(16f, 9f, 6f), coastTurn = new Vector3(1f, 2.3f, 0.4f);
        static Vector2 patch;
        static Vector2 hillsWay = new Vector2(-0.65f, 0.75f);

        /// Changes every place on the land to those of island number map (before building it).
        public static void Use(int map)
        {
            Map = map;
            Land = lands.TryGetValue(map, out var own) ? own : usual;
            coastSize = new Vector3(16f, 9f, 6f);
            coastTurn = new Vector3(1f, 2.3f, 0.4f);
            patch = Vector2.zero;
            hillsWay = new Vector2(-0.65f, 0.75f);
            LakeSpot = new Vector2(70f, 20f);
            NestSpot = new Vector2(0f, -178f);
            if (map == 0) return;
            var rnd = new System.Random(map);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            coastSize = new Vector3(R(10f, 20f), R(5f, 12f), R(3f, 8f)) * Land.bays;
            coastTurn = new Vector3(R(0f, 6.28f), R(0f, 6.28f), R(0f, 6.28f));
            patch = new Vector2(R(20f, 220f), R(20f, 220f));
            // The hills are in the north-west or the north-east, and the lake across from them.
            float side = rnd.NextDouble() < 0.5 ? 1f : -1f, turn = R(0.35f, 1.05f);
            hillsWay = new Vector2(-side * Mathf.Sin(turn), Mathf.Cos(turn)) * 0.9925f;
            LakeSpot = new Vector2(side * R(35f, 115f), R(-30f, 50f));
            // The nest: somewhere along the south beach, as far up from the water as ever.
            float a = (-90f + R(-16f, 16f)) * Mathf.Deg2Rad;
            var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            NestSpot = way * CoastAt(way.x, way.y) * 0.735f;
        }

        /// Picks an island nobody has seen yet (one with everything in its place) and changes to it.
        public static int UseNew()
        {
            var rnd = new System.Random(System.Guid.NewGuid().GetHashCode());
            for (int tries = 0; tries < 200; tries++)
            {
                Use(rnd.Next(1, int.MaxValue));
                if (Whole(out _)) return Map;
            }
            Use(0);
            return Map;
        }

        /// Does the island in use have all its key features, and can you walk from the nest to every one of them?
        public static bool Whole(out string missing)
        {
            missing = "";
            // The nest: dry beach all round it.
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI / 4f, r = i == 8 ? 0f : 9f;
                float x = NestSpot.x + Mathf.Cos(a) * r, z = NestSpot.y + Mathf.Sin(a) * r;
                if (AreaAt(x, z) != Area.Beach || Height(x, z) < 0.8f || Normal(x, z).y < 0.9f) { missing = "a dry nest spot"; return false; }
            }
            // The lake: in the forest, all the way round.
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f, r = LakeRadius * 1.35f;
                float x = LakeSpot.x + Mathf.Cos(a) * r, z = LakeSpot.y + Mathf.Sin(a) * r;
                if (Weights(x, z).y < 0.95f || Out(x, z) > 0.84f) { missing = "room for the lake"; return false; }
            }
            // And in the middle, too: a bit of hill or beach in there would make it shallow.
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI / 3f, r = i == 6 ? 0f : LakeRadius * 0.5f;
                if (Weights(LakeSpot.x + Mathf.Cos(a) * r, LakeSpot.y + Mathf.Sin(a) * r).y < 0.95f) { missing = "a deep lake"; return false; }
            }
            // The areas: each a good share, with a high hilltop and cliffs.
            const float grid = 3f;
            int n = Mathf.CeilToInt(Extent * 2f / grid);
            var heights = new float[n * n];
            var share = new int[3];
            var top = -1;
            int land = 0;
            System.Threading.Tasks.Parallel.For(0, n * n, k => heights[k] = Height(-Extent + k / n * grid, -Extent + k % n * grid));
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    int k = i * n + j;
                    float x = -Extent + i * grid, z = -Extent + j * grid, y = heights[k];
                    if (y < 0.5f) continue;
                    if (i % 3 == 0 && j % 3 == 0) { land++; share[(int)AreaAt(x, z)]++; }
                    if (top < 0 || y > heights[top]) top = k;
                }
            for (int k = 0; k < 3; k++) if (share[k] < land * 0.17f) { missing = "enough of " + (Area)k; return false; }
            if (heights[top] < 26f) { missing = "a high hilltop"; return false; }
            // On foot from the nest: every step no steeper than a creature can climb, and never through deep water.
            var seen = new bool[n * n];
            var queue = new Queue<int>();
            int Cell(Vector2 p) => Mathf.RoundToInt((p.x + Extent) / grid) * n + Mathf.RoundToInt((p.y + Extent) / grid);
            int home = Cell(NestSpot);
            seen[home] = true;
            queue.Enqueue(home);
            var walked = new int[3];
            while (queue.Count > 0)
            {
                int k = queue.Dequeue(), i = k / n, j = k % n;
                float x = -Extent + i * grid, z = -Extent + j * grid;
                if (i % 3 == 0 && j % 3 == 0 && heights[k] >= 0.5f) walked[(int)AreaAt(x, z)]++;
                for (int d = 0; d < 4; d++)
                {
                    int a = i + (d == 0 ? 1 : d == 1 ? -1 : 0), b = j + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (a < 0 || b < 0 || a >= n || b >= n) continue;
                    int m = a * n + b;
                    if (seen[m]) continue;
                    float mx = -Extent + a * grid, mz = -Extent + b * grid;
                    if (WaterY(mx, mz) - heights[m] > WadeDepth) continue;
                    // Halfway too: a cliff is thinner than a step of this grid.
                    float mid = Height((x + mx) * 0.5f, (z + mz) * 0.5f), rise = Mathf.Max(mid - heights[k], heights[m] - mid);
                    if (rise > MaxClimb * 0.9f * grid * 0.5f) continue;
                    seen[m] = true;
                    queue.Enqueue(m);
                }
            }
            for (int k = 0; k < 3; k++) if (walked[k] < share[k] * 0.6f) { missing = "a way round " + (Area)k; return false; }
            if (!seen[top]) { missing = "a way up to the hilltop"; return false; }
            return true;
        }
        /// The grid the ground mesh is built on.
        public const float Step = 2.5f;
        public const int ChunkCells = 24;

        public static readonly Color Sky = new Color(0.66f, 0.82f, 0.95f);
        public static readonly Color Haze = new Color(0.78f, 0.86f, 0.93f);

        /// The ground's colours: a few shades of each, blended smoothly over the ground (see GroundColor). The grass is
        /// purple in the plains, a slight blue in the forest and a slight orange in the hills.
        public static Color[] BeachGrass => Land.beach;
        public static Color[] ForestFloor => Land.forest;
        public static Color[] HillGrass => Land.hills;
        public static Color[] Sand => Land.sand;
        public static Color[] Cliff => Land.cliff;
        public static Color WetSand => Land.wet;

        public struct Obstacle
        {
            public Vector2 at;
            public float radius, top;
            public Transform model;
            public bool tree;
            /// For trees: 0 beach plum, 1 blue forest, 2 orange hills.
            public int kind;
            /// For trees: does it grow fruit? Fruit trees have their own leaf colour so they stand out.
            public bool fruit;
            /// For trees: the height (world y) where the leaves start, and how far they spread.
            public float crown, spread;
            /// The height of the ground under its middle.
            public float foot;
        }

        public readonly List<Obstacle> obstacles = new List<Obstacle>();
        public Transform ground, sea, lake;
        /// The places to find (named), for exploring.
        public readonly List<(string name, Vector3 at, float radius)> places = new List<(string, Vector3, float)>();

        // ---------- The shape of the land ----------

        static float Fbm(float x, float z, int octaves, float seed)
        {
            float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += (Mathf.PerlinNoise(x * freq + seed + i * 17.3f + patch.x, z * freq - seed + i * 9.1f + patch.y) - 0.5f) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return sum / norm * 2f;
        }

        /// How far the coast is from the middle in the direction of (x, z).
        public static float CoastAt(float x, float z)
        {
            float a = Mathf.Atan2(z, x);
            return CoastRadius + coastSize.x * Mathf.Sin(3f * a + coastTurn.x) + coastSize.y * Mathf.Sin(5f * a + coastTurn.y) + coastSize.z * Mathf.Sin(8f * a + coastTurn.z);
        }

        /// 0 at the middle, 1 at the coast.
        public static float Out(float x, float z) => new Vector2(x, z).magnitude / CoastAt(x, z);

        /// How much each area there is at a point (they add up to 1). The beach is the south, the hills the north and one
        /// side (see hillsWay), the forest the middle and the other side; the borders wander.
        public static Vector3 Weights(float x, float z)
        {
            float wob = Fbm(x * 0.012f, z * 0.012f, 3, 3.3f) * 80f;
            float beach = Smooth(-70f, -110f, z + wob);
            float hills = Smooth(10f, 70f, hillsWay.y * z + hillsWay.x * x + wob) * (1f - beach);
            float forest = Mathf.Max(0f, 1f - beach - hills);
            return new Vector3(beach, forest, hills);
        }

        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

        public static Area AreaAt(float x, float z)
        {
            var w = Weights(x, z);
            return w.x >= w.y && w.x >= w.z ? Area.Beach : w.z >= w.y ? Area.Hills : Area.Forest;
        }

        /// The height of the ground at (x, z). Sea level is 0.
        public static float Height(float x, float z)
        {
            float t = Out(x, z);
            if (t >= 1f)
            {
                // Under the sea: a shallow shelf you can wade into, then a drop to deep water.
                float k = (t - 1f) * CoastRadius;
                return k < 6f ? -k * 0.12f : -0.72f - (k - 6f) * 0.5f;
            }
            var w = Weights(x, z);
            float beach = 1.2f + 2.5f * (1f - t) + Fbm(x * 0.03f, z * 0.03f, 2, 1.1f) * 0.6f;
            // Forest ground always stays above the lake, so only the lake bowl holds water.
            float forest = Mathf.Max(LakeY + 0.9f, 5f + Fbm(x * 0.018f, z * 0.018f, 3, 5.7f) * Land.roll);
            if (Land.mesas > 0f) forest += Land.mesas * Smooth(0.16f, 0.24f, Fbm(x * 0.021f, z * 0.021f, 2, 31.4f));
            // The lake: a bowl in the forest.
            float ld = (new Vector2(x, z) - LakeSpot).magnitude / LakeRadius;
            if (ld < 1.6f) forest = Mathf.Lerp(LakeY - 2.5f, forest, Smooth(0.55f, 1.6f, ld));
            float hillRaw = 7f + Mathf.Max(0f, Fbm(x * 0.011f, z * 0.011f, 4, 9.2f) + 0.35f) * Land.high;
            // Terraces: flat steps with steep risers make cliffs.
            float riser = Land.riser;
            float f = hillRaw / riser;
            float terr = (Mathf.Floor(f) + Smooth(0.72f, 0.98f, f - Mathf.Floor(f))) * riser;
            float hills = Mathf.Lerp(hillRaw, terr, Land.steps);
            if (Land.volcano > 0f) hills += Volcano(x, z);
            float h = w.x * beach + w.y * forest + w.z * hills;
            // Down to the sea at the coast: the land slopes over the last stretch into a sand beach at the water.
            float coast = Smooth(1f, 0.86f, t);
            float shore = Mathf.Min(h, 1.2f) * (1f - t) / 0.14f;
            return Mathf.Lerp(shore, h, coast);
        }

        public static Vector3 Normal(float x, float z)
        {
            const float e = 0.6f;
            float hx = Height(x + e, z) - Height(x - e, z), hz = Height(x, z + e) - Height(x, z - e);
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        /// How high the water is at (x, z): the sea, or the lake. Below the ground means dry.
        public static float WaterY(float x, float z) => (new Vector2(x, z) - LakeSpot).magnitude < LakeRadius * 1.5f ? LakeY : SeaY;
        public static float Depth(float x, float z) => WaterY(x, z) - Height(x, z);

        // ---------- Building ----------

        /// The ground uses a material whose shader colours it from the mesh corners (Spork/LandGround).
        Material groundMaterial;
        /// How many points there are along each side of the ground's grid, and the height and colour at each (for the shaders).
        const int BakeSide = (int)(Extent * 2f / Step) + 1;
        float[] bakedHeight;
        Color[] bakedColour;

        public void Build(Material part, Material water, Material groundMat = null, int seed = 7)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) CellAssets.Kill(transform.GetChild(i).gameObject);
            obstacles.Clear();
            places.Clear();
            groundMaterial = groundMat != null ? groundMat : part;
            bakedHeight = new float[BakeSide * BakeSide];
            bakedColour = new Color[BakeSide * BakeSide];
            ground = new GameObject("Ground").transform;
            ground.SetParent(transform, false);
            int n = Mathf.CeilToInt(Extent * 2f / Step / ChunkCells);
            // The slow part, working out the shape and the colours, is done for all pieces side by side on the computer's cores.
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var chunks = new Chunk[n * n];
            System.Threading.Tasks.Parallel.For(0, n * n, k => chunks[k] = Shape(k / n, k % n, linear));
            for (int k = 0; k < chunks.Length; k++) BuildChunk(chunks[k], k / n, k % n);
            LandLook.Bake(bakedHeight, bakedColour, BakeSide);
            sea = Sheet("Sea", water, Vector3.zero, Extent * 3f, SeaY);
            lake = Sheet("Lake", water, new Vector3(LakeSpot.x, 0f, LakeSpot.y), LakeRadius * 3.2f, LakeY, true);
            var rnd = new System.Random(unchecked(seed + Map));
            // Trees, rocks and grass are joined into a few big meshes: thousands of separate pieces are slow to draw.
            pieces.Clear();
            joining = groundMat != null;
            PlantTrees(part, rnd);
            PlaceRocks(part, rnd);
            PlaceOwn(rnd);
            Join("Scenery", true);
            BuildGrass(rnd);
            Join("Grass", false);
            joining = false;
            FindPlaces();
        }

        /// The colour of the ground at (x, z). It changes smoothly: soft patches of each area's shades, areas fading
        /// into each other at their borders, sand by the water and rock on the steep bits. The ground mesh takes it at
        /// every corner and blends between corners, so there are no blocky edges.
        public static Color GroundColor(float x, float z) => GroundColor(x, z, out _);

        /// kind: how much of it is grass (x) and bare rock (y); the rest is sand.
        public static Color GroundColor(float x, float z, out Vector2 kind)
        {
            float y = Height(x, z);
            var nrm = Normal(x, z);
            float patch = Mathf.InverseLerp(0.2f, 0.8f, Mathf.PerlinNoise(x * 0.022f + 11.3f, z * 0.022f + 3.7f));
            Color Shade(Color[] p)
            {
                float t = patch * (p.Length - 1);
                int k = Mathf.Min(Mathf.FloorToInt(t), p.Length - 2);
                return Color.Lerp(p[k], p[k + 1], t - k);
            }
            // The areas, with a little smooth wobble so their borders aren't straight, blended where they meet.
            var w = Weights(x, z);
            float jit = (Mathf.PerlinNoise(x * 0.04f + 5f, z * 0.04f + 9f) - 0.5f) * 0.45f;
            w.x += jit; w.z -= jit;
            w = new Vector3(Mathf.Pow(Mathf.Max(0f, w.x), 4f), Mathf.Pow(Mathf.Max(0f, w.y), 4f), Mathf.Pow(Mathf.Max(0f, w.z), 4f));
            float sum = Mathf.Max(1e-4f, w.x + w.y + w.z);
            var c = (Shade(BeachGrass) * w.x + Shade(ForestFloor) * w.y + Shade(HillGrass) * w.z) / sum;
            // Sand along the water, wet sand right at it.
            float water = WaterY(x, z);
            float sandLine = water + 1.1f + Fbm(x * 0.05f, z * 0.05f, 1, 2f) * 0.6f;
            float sandy = Mathf.InverseLerp(sandLine + 0.35f, sandLine - 0.35f, y), rocky = Mathf.InverseLerp(0.72f, 0.58f, nrm.y);
            // (Some land has grass only in patches.)
            float grown = Land.grass >= 1f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - Land.grass - 0.09f, 1f - Land.grass + 0.09f, Mathf.PerlinNoise(x * 0.05f + 61f, z * 0.05f + 17f)));
            if (Land.grass < 1f) c = Color.Lerp(c, Land.patches, grown * 0.75f);
            kind = new Vector2((1f - sandy) * (1f - rocky) * grown, rocky);
            c = Color.Lerp(c, Shade(Sand), sandy);
            c = Color.Lerp(c, WetSand, Mathf.InverseLerp(water + 0.4f, water - 0.1f, y));
            // Rock on cliffs.
            c = Color.Lerp(c, Shade(Cliff), rocky);
            c.a = 1f;
            return c;
        }

        struct Chunk { public Vector3[] verts, normals; public Color[] colors; public Vector2[] kinds; public List<int> tris; }

        Chunk Shape(int cx, int cz, bool linear)
        {
            float x0 = -Extent + cx * ChunkCells * Step, z0 = -Extent + cz * ChunkCells * Step;
            // Each corner of the grid once: its height, the ground's slope there (for smooth light) and its colour.
            int n = ChunkCells + 1;
            var verts = new Vector3[n * n];
            var normals = new Vector3[n * n];
            var colors = new Color[n * n];
            var kinds = new Vector2[n * n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float x = x0 + i * Step, z = z0 + j * Step;
                    int k = i * n + j;
                    verts[k] = new Vector3(x, Height(x, z), z);
                    normals[k] = Normal(x, z);
                    var c = GroundColor(x, z, out kinds[k]);
                    colors[k] = linear ? c.linear : c;
                    int bake = (cz * ChunkCells + j) * BakeSide + cx * ChunkCells + i;
                    bakedHeight[bake] = verts[k].y;
                    bakedColour[bake] = new Color(c.r, c.g, c.b, kinds[k].x);
                }
            var tris = new List<int>();
            for (int i = 0; i < ChunkCells; i++)
                for (int j = 0; j < ChunkCells; j++)
                {
                    int a = i * n + j, b = (i + 1) * n + j, c = i * n + j + 1, d = (i + 1) * n + j + 1;
                    // Skip squares deep under the sea: nobody sees them.
                    if (Mathf.Max(Mathf.Max(verts[a].y, verts[b].y), Mathf.Max(verts[c].y, verts[d].y)) < -6f) continue;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            return new Chunk { verts = verts, normals = normals, colors = colors, kinds = kinds, tris = tris };
        }

        void BuildChunk(Chunk c, int cx, int cz)
        {
            if (c.tris.Count == 0) return;
            var mesh = new Mesh { name = $"island {cx},{cz}" };
            mesh.vertices = c.verts;
            mesh.normals = c.normals;
            mesh.colors = c.colors;
            mesh.uv = c.kinds;
            mesh.SetTriangles(c.tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(mesh.name);
            go.transform.SetParent(ground, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = groundMaterial;
        }

        /// A flat sheet of water: a square, or a round disc (for the lake).
        Transform Sheet(string name, Material mat, Vector3 centre, float size, float y, bool round = false)
        {
            var mesh = new Mesh { name = name };
            float h = size * 0.5f;
            mesh.vertices = new[] { new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            if (round)
            {
                const int n = 40;
                var v = new Vector3[n + 1];
                var tr = new int[n * 3];
                for (int i = 0; i < n; i++)
                {
                    float a = -2f * Mathf.PI * i / n;
                    v[i + 1] = new Vector3(Mathf.Cos(a) * h, 0f, Mathf.Sin(a) * h);
                    tr[i * 3] = 0; tr[i * 3 + 1] = i + 1; tr[i * 3 + 2] = (i + 1) % n + 1;
                }
                mesh.Clear();
                mesh.vertices = v;
                mesh.triangles = tr;
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(centre.x, y, centre.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        // ---------- Grass ----------

        /// The grass blades of each area, in three shades: purple (like the fish stage's beach), blue and orange.
        public static Color[][] Blades => Land.blades;
        public const int GrassTufts = 6000;
        /// The grass is built in squares this many metres across (so far-off squares can be skipped by the camera).
        public const float GrassCell = 60f;
        public int grassTufts;

        /// Little tufts of three thin blades, scattered over the dry ground (not sand, cliffs or water).
        void BuildGrass(System.Random rnd)
        {
            int cells = Mathf.CeilToInt(Extent * 2f / GrassCell);
            var builders = new Dictionary<int, MeshKit.Builder>();
            grassTufts = 0;
            for (int tries = 0; grassTufts < GrassTufts && tries < GrassTufts * 4; tries++)
            {
                float x = ((float)rnd.NextDouble() * 2f - 1f) * CoastRadius, z = ((float)rnd.NextDouble() * 2f - 1f) * CoastRadius;
                float y = Height(x, z);
                if (y < WaterY(x, z) + 1.4f || Normal(x, z).y < 0.75f) continue;
                int area = (int)AreaAt(x, z);
                int shade = rnd.Next(3);
                int cx = Mathf.FloorToInt((x + Extent) / GrassCell), cz = Mathf.FloorToInt((z + Extent) / GrassCell);
                int key = ((cx * cells + cz) * 3 + area) * 3 + shade;
                if (!builders.TryGetValue(key, out var b)) builders[key] = b = new MeshKit.Builder();
                var at = new Vector3(x, y - 0.03f, z);
                for (int k = 0; k < 3; k++)
                {
                    float h = 0.3f + (float)rnd.NextDouble() * 0.4f;
                    var off = new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.4f, 0f, ((float)rnd.NextDouble() - 0.5f) * 0.4f);
                    var lean = new Vector3(-90f + ((float)rnd.NextDouble() - 0.5f) * 30f, (float)rnd.NextDouble() * 360f, 0f);
                    MeshKit.Cone(b, MeshKit.TRS(at + off, lean, Vector3.one), 3, 0.03f, h * 0.9f);
                }
                grassTufts++;
            }
            foreach (var kv in builders)
            {
                int area = kv.Key / 3 % 3, shade = kv.Key % 3;
                var tufts = Piece(transform, "tuft", kv.Value.Build("grass " + kv.Key), Blades[area][shade]);
                if (tufts.TryGetComponent<MeshRenderer>(out var r)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ---------- Trees and rocks ----------

        /// The trees of each area: leaf colours (plain trees vary a little round these), and the bark.
        public static Color PlumLeaves => Land.leaves[0];
        public static Color BlueLeaves => Land.leaves[1];
        public static Color OrangeLeaves => Land.leaves[2];
        /// Fruit trees wear their own colour so they're easy to spot: pink blossom on the beach, light blue in the
        /// blue forest, yellow in the orange hills (so the red fruit shows).
        public static Color[] FruitLeaves => Land.fruit;
        public static readonly Color Bark = new Color(0.36f, 0.25f, 0.22f);
        public static int ForestTrees => Land.trees[1];
        public static int BeachTrees => Land.trees[0];
        public static int HillTrees => Land.trees[2];
        public static int Rocks => Land.rocks;
        /// About this share of trees grow fruit; the rest are plain.
        public const float FruitShare = 0.3f;
        /// Tree sizes: short ones are about half the usual height, tall ones nearly twice.
        public const float ShortSize = 0.55f, TallSize = 1.8f;

        /// The pieces waiting to be joined (only while the island is being built).
        readonly List<(Transform at, Mesh mesh, Color color)> pieces = new List<(Transform, Mesh, Color)>();
        bool joining;
        public const float JoinCell = 45f;
        /// How shiny the trees, rocks and grass are (the same as the material of the separate parts).
        const float SceneryShine = 0.45f;

        /// Joins the waiting pieces into one mesh for each square of the island, with every piece's colour in its corners.
        void Join(string name, bool shadows)
        {
            if (!joining || pieces.Count == 0) return;
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            var mat = new Material(groundMaterial) { name = name };
            mat.SetFloat("_Smoothness", SceneryShine);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var squares = new Dictionary<(int, int), List<(Transform at, Mesh mesh, Color color)>>();
            foreach (var p in pieces)
            {
                var c = p.at.TransformPoint(p.mesh.bounds.center);
                var key = (Mathf.FloorToInt(c.x / JoinCell), Mathf.FloorToInt(c.z / JoinCell));
                if (!squares.TryGetValue(key, out var list)) squares[key] = list = new List<(Transform, Mesh, Color)>();
                list.Add(p);
            }
            foreach (var kv in squares)
            {
                var combine = new CombineInstance[kv.Value.Count];
                var colors = new List<Color>();
                // What each piece is, for the ground's shader: how it moves in the wind, and whether it is leaves.
                var kinds = new List<Vector2>();
                for (int i = 0; i < combine.Length; i++)
                {
                    var p = kv.Value[i];
                    combine[i] = new CombineInstance { mesh = p.mesh, transform = p.at.localToWorldMatrix };
                    var c = linear ? p.color.linear : p.color;
                    var kind = p.at.name switch { "leaves" => new Vector2(0.5f, 1f), "trunk" => new Vector2(0.5f, 0f), "tuft" => new Vector2(1f, 0f), _ => Vector2.zero };
                    for (int v = p.mesh.vertexCount; v > 0; v--) { colors.Add(c); kinds.Add(kind); }
                }
                var mesh = new Mesh { name = $"{name} {kv.Key.Item1},{kv.Key.Item2}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(combine, true, true);
                mesh.SetColors(colors);
                mesh.SetUVs(0, kinds);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // The separate pieces have done their job (a tree keeps its empty root, which holds its name and place).
            foreach (var p in pieces)
                if (p.at.name == "trunk" || p.at.name == "leaves" || p.at.name == "tuft") CellAssets.Kill(p.at.gameObject);
            pieces.Clear();
        }

        Transform Piece(Transform parent, string name, Mesh mesh, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (joining) { pieces.Add((go.transform, mesh, c)); return go.transform; }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = CellAssets.part;
            CellAssets.Tint(r, c);
            return go.transform;
        }

        /// A round bunch of leaves, about 1 across from the middle: a ball with softer balls growing out of it, smooth all over.
        static Mesh LeafBlob(int which) => MeshKit.CachedMesh("softLeaves" + which, () =>
        {
            const int lon = 16, lat = 10;
            var rnd = new System.Random(which * 31 + 5);
            var bumps = new Vector3[13];
            for (int i = 0; i < bumps.Length; i++)
            {
                // Spread evenly over the ball, with a little chance.
                float y = 1f - (i + 0.5f) * 2f / bumps.Length, a = i * 2.39996f + (float)rnd.NextDouble() * 0.7f, r = Mathf.Sqrt(1f - y * y);
                bumps[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            var verts = new List<Vector3>();
            void Point(Vector3 d)
            {
                float near = 0f;
                foreach (var b in bumps) near = Mathf.Max(near, Vector3.Dot(d, b));
                verts.Add(d * (0.76f + 0.32f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 0.99f, near))));
            }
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
            var m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        });

        /// How tall a tree's trunk is, and how wide its leaves spread, for its kind and size.
        public static float TrunkHeight(int kind, float size) => (kind == 1 ? 6.5f : kind == 0 ? 3.6f : 3f) * size * Land.tall;
        static float TrunkWide(int kind, float size) => (kind == 1 ? 0.38f : 0.26f) * Mathf.Lerp(1f, size, 0.7f) * Land.thick;
        public static float LeafSpread(int kind, float size) => (kind == 1 ? 2.2f : kind == 0 ? 1.7f : 1.3f) * Mathf.Lerp(1f, size, 0.75f) * Land.wide;

        /// A tree standing at foot: a tapering trunk and a few lumpy leaf blobs. Kind: 0 beach plum, 1 forest, 2 hills.
        /// A fruit tree has its own leaf colour; plain trees vary their area's colour a little.
        public Transform Tree(Vector3 foot, int kind, float size, int seed, bool fruit = false)
        {
            var root = new GameObject((fruit ? "fruit " : "") + (kind == 0 ? "plum tree" : kind == 1 ? "blue tree" : "orange tree")).transform;
            root.SetParent(transform, false);
            root.position = foot;
            root.rotation = Quaternion.Euler(0f, seed * 47f % 360f, 0f);
            float trunkH = TrunkHeight(kind, size);
            // Tall trees get thicker trunks, but not as much as they get taller.
            float trunkR = TrunkWide(kind, size);
            var trunk = Piece(root, "trunk", MeshKit.Cached("treeTrunk", b => MeshKit.Cone(b, Matrix4x4.identity, 7, 1f, 1f, 0.55f)), Land.bark);
            trunk.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            trunk.localScale = new Vector3(trunkR, trunkR, trunkH);
            var leaves = fruit ? FruitLeaves[kind] : kind == 0 ? PlumLeaves : kind == 1 ? BlueLeaves : OrangeLeaves;
            if (!fruit)
            {
                // Plain trees: a slightly different shade each, so a forest isn't all one colour.
                float v = (seed % 7) / 6f;
                leaves = Color.Lerp(leaves, v < 0.5f ? Color.black : Color.white, Mathf.Abs(v - 0.5f) * 0.35f);
            }
            int blobs = kind == 1 ? 4 : 3;
            float wide = LeafSpread(kind, size);
            if (Land.kind != LandKind.Usual) { OwnCrown(root, kind, size, seed, trunkH, wide, leaves); return root; }
            for (int i = 0; i < blobs; i++)
            {
                var mesh = LeafBlob((seed + i) % 6);
                var blob = Piece(root, "leaves", mesh, Color.Lerp(leaves, i % 2 == 0 ? Color.white : Color.black, 0.08f * (i % 3)));
                float a = i * 2.4f + seed;
                float spread = (kind == 1 ? 1.3f : 1f) * Mathf.Lerp(1f, size, 0.75f);
                blob.localPosition = new Vector3(Mathf.Cos(a) * spread * (i == 0 ? 0f : 1f), trunkH * (kind == 1 ? 0.92f : 0.95f) + (i == 0 ? 0.6f : 0f) * size, Mathf.Sin(a) * spread * (i == 0 ? 0f : 1f));
                float r = wide * (i == 0 ? 1.15f : 0.85f);
                blob.localScale = new Vector3(r, r * (kind == 2 ? 0.7f : 0.85f), r);
            }
            return root;
        }

        bool Free(Vector2 p, float gap)
        {
            foreach (var o in obstacles) if ((o.at - p).magnitude < o.radius + gap) return false;
            if ((p - NestSpot).magnitude < 14f) return false;
            return true;
        }

        void PlantTrees(Material part, System.Random rnd)
        {
            int[] want = { BeachTrees, ForestTrees, HillTrees };
            for (int kind = 0; kind < 3; kind++)
            {
                int made = 0;
                for (int tries = 0; made < want[kind] && tries < want[kind] * 40; tries++)
                {
                    float x = ((float)rnd.NextDouble() * 2f - 1f) * CoastRadius, z = ((float)rnd.NextDouble() * 2f - 1f) * CoastRadius;
                    if (Out(x, z) > 0.9f || (int)AreaAt(x, z) != kind || Land.volcano > 0f && (new Vector2(x, z) - VolcanoSpot).magnitude < VolcanoWide * 0.55f) continue;
                    float y = Height(x, z);
                    if (y < WaterY(x, z) + 1.2f || Normal(x, z).y < 0.8f) continue;
                    // Forest trees grow in clumps with clearings between.
                    if (kind == 1 && Mathf.PerlinNoise(x * 0.03f + 40f + patch.x, z * 0.03f + patch.y) < 0.38f) continue;
                    var p = new Vector2(x, z);
                    // A mix of short, middling and tall trees.
                    double roll = rnd.NextDouble();
                    float size = roll < 0.3 ? Mathf.Lerp(ShortSize, 0.8f, (float)rnd.NextDouble())
                        : roll < 0.75 ? Mathf.Lerp(0.85f, 1.25f, (float)rnd.NextDouble())
                        : Mathf.Lerp(1.35f, TallSize, (float)rnd.NextDouble());
                    if (!Free(p, (kind == 1 ? 1.8f : 2.5f) * Mathf.Lerp(1f, size, 0.6f))) continue;
                    bool fruit = rnd.NextDouble() < FruitShare;
                    var t = Tree(new Vector3(x, y - 0.1f, z), kind, size, rnd.Next(1000), fruit);
                    float trunkR = TrunkWide(kind, size);
                    obstacles.Add(new Obstacle { at = p, foot = y, radius = trunkR + 0.1f, top = y + 50f, model = t, tree = true, kind = kind, fruit = fruit, crown = y - 0.1f + TrunkHeight(kind, size) * 0.9f, spread = LeafSpread(kind, size) });
                    made++;
                }
            }
        }

        public static readonly Color RockColor = new Color(0.56f, 0.5f, 0.48f);

        void PlaceRocks(Material part, System.Random rnd)
        {
            int made = 0;
            for (int tries = 0; made < Rocks && tries < Rocks * 40; tries++)
            {
                float x = ((float)rnd.NextDouble() * 2f - 1f) * CoastRadius, z = ((float)rnd.NextDouble() * 2f - 1f) * CoastRadius;
                if (Out(x, z) > 0.95f || Land.volcano > 0f && (new Vector2(x, z) - VolcanoSpot).magnitude < CraterWide + 4f) continue;
                var area = AreaAt(x, z);
                // Mostly in the hills.
                if (area != Area.Hills && rnd.NextDouble() < 0.7) continue;
                float y = Height(x, z);
                if (y < WaterY(x, z) + 0.5f) continue;
                var p = new Vector2(x, z);
                float r = 1f + (float)rnd.NextDouble() * (area == Area.Hills ? 2.6f : 1.4f);
                if (!Free(p, r + 2f)) continue;
                var mesh = MeshKit.Cached("islandRock" + made % 8, b => MeshKit.Sphere(b, Matrix4x4.identity, 11, 8, 0.12f, made % 8 + 3));
                MeshKit.Smooth(mesh, 50f);
                var go = Piece(transform, "rock", mesh, Color.Lerp(Land.rock, area == Area.Hills ? HillGrass[2] : ForestFloor[0], 0.18f));
                float h = r * (0.6f + (float)rnd.NextDouble() * 0.5f);
                go.position = new Vector3(x, y + h * 0.25f, z);
                go.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                go.localScale = new Vector3(r, h, r * (0.8f + (float)rnd.NextDouble() * 0.4f));
                obstacles.Add(new Obstacle { at = p, foot = y, radius = r * 0.85f, top = y + h * 1.2f, model = go });
                made++;
            }
        }

        void FindPlaces()
        {
            places.Add(("the purple beach", new Vector3(NestSpot.x, 0f, NestSpot.y), 40f));
            var forest = Map == 0 ? new Vector2(40f, -10f) : Heart(Area.Forest);
            var hills = Map == 0 ? new Vector2(-90f, 90f) : Heart(Area.Hills);
            places.Add(("the blue forest", new Vector3(forest.x, Height(forest.x, forest.y), forest.y), 40f));
            places.Add(("the orange hills", new Vector3(hills.x, Height(hills.x, hills.y), hills.y), 45f));
            places.Add(("the lake", new Vector3(LakeSpot.x, LakeY, LakeSpot.y), LakeRadius + 6f));
            // The highest point is the hilltop.
            var best = Vector3.zero;
            for (float x = -CoastRadius; x <= CoastRadius; x += 5f)
                for (float z = -CoastRadius; z <= CoastRadius; z += 5f)
                {
                    float y = Height(x, z);
                    if (y > best.y) best = new Vector3(x, y, z);
                }
            places.Add(("the hilltop", best, 14f));
            HighestPoint = best;
        }

        /// The middle of an area: the spot in it nearest to the average of all its ground (not in the lake).
        static Vector2 Heart(Area area)
        {
            var spots = new List<Vector2>();
            var sum = Vector2.zero;
            for (float x = -CoastRadius; x <= CoastRadius; x += 10f)
                for (float z = -CoastRadius; z <= CoastRadius; z += 10f)
                {
                    var p = new Vector2(x, z);
                    if (Out(x, z) > 0.8f || AreaAt(x, z) != area || (p - LakeSpot).magnitude < LakeRadius * 1.6f) continue;
                    spots.Add(p);
                    sum += p;
                }
            var best = LakeSpot;
            float gap = float.MaxValue;
            foreach (var p in spots)
            {
                float d = (p - sum / spots.Count).magnitude;
                if (d < gap) { gap = d; best = p; }
            }
            return best;
        }

        public static Vector3 HighestPoint { get; private set; }

        // ---------- Keeping creatures where they can be ----------

        /// The island in squares, each listing the trees and rocks within GridMargin of it, so finding what is near a
        /// point doesn't mean looking at all of them.
        const float GridCell = 8f, GridMargin = 6f;
        List<int>[] grid;
        List<int> everything;
        int gridCount = -1, gridSide;
        static readonly List<int> nothing = new List<int>();

        void BuildGrid()
        {
            gridCount = obstacles.Count;
            gridSide = Mathf.CeilToInt(Extent * 2f / GridCell);
            grid = new List<int>[gridSide * gridSide];
            everything = new List<int>();
            int Cell(float v) => Mathf.Clamp(Mathf.FloorToInt((v + Extent) / GridCell), 0, gridSide - 1);
            for (int i = 0; i < obstacles.Count; i++)
            {
                everything.Add(i);
                var o = obstacles[i];
                float r = o.radius + GridMargin;
                for (int x = Cell(o.at.x - r); x <= Cell(o.at.x + r); x++)
                    for (int z = Cell(o.at.y - r); z <= Cell(o.at.y + r); z++)
                        (grid[x * gridSide + z] ??= new List<int>()).Add(i);
            }
        }

        /// The trees and rocks (their numbers in obstacles) that something of this radius at q could be touching.
        List<int> Near(Vector2 q, float radius)
        {
            if (gridCount != obstacles.Count) BuildGrid();
            if (radius > GridMargin) return everything;
            int x = Mathf.FloorToInt((q.x + Extent) / GridCell), z = Mathf.FloorToInt((q.y + Extent) / GridCell);
            if (x < 0 || z < 0 || x >= gridSide || z >= gridSide) return everything;
            return grid[x * gridSide + z] ?? nothing;
        }

        /// Can a creature stand here? Not in deep water and not inside a tree trunk or rock.
        public bool Walkable(Vector3 p, float radius)
        {
            if (Depth(p.x, p.z) > WadeDepth) return false;
            return !InObstacle(p, radius, out _);
        }

        public bool InObstacle(Vector3 p, float radius, out Obstacle hit)
        {
            var q = new Vector2(p.x, p.z);
            foreach (int i in Near(q, radius))
            {
                var o = obstacles[i];
                if ((o.at - q).magnitude < o.radius + radius && p.y < o.top) { hit = o; return true; }
            }
            hit = default;
            return false;
        }

        /// Moves a creature from `from` toward `to` on the ground: it can't walk into deep water, up a slope steeper than
        /// MaxClimb (unless it's in the air above it), or into trunks and rocks (it slides round them). Returns where it ends.
        public Vector3 Move(Vector3 from, Vector3 to, float radius, bool airborne)
        {
            var p = to;
            // Push out of trunks and rocks.
            var q = new Vector2(p.x, p.z);
            for (int pass = 0; pass < 2; pass++)
                foreach (int i in Near(q, radius))
                {
                    var o = obstacles[i];
                    var d = q - o.at;
                    float min = o.radius + radius;
                    if (d.sqrMagnitude < min * min && p.y < o.top)
                    {
                        if (d.sqrMagnitude < 1e-6f) d = Vector2.right;
                        q = o.at + d.normalized * min;
                    }
                }
            p.x = q.x;
            p.z = q.y;
            float run = new Vector2(p.x - from.x, p.z - from.z).magnitude;
            if (run > 1e-4f)
            {
                float rise = Height(p.x, p.z) - Height(from.x, from.z);
                bool tooSteep = rise / run > MaxClimb && (!airborne || from.y < Height(p.x, p.z));
                bool tooDeep = Depth(p.x, p.z) > WadeDepth && Depth(p.x, p.z) > Depth(from.x, from.z);
                bool offIsland = Out(p.x, p.z) > 1.25f;
                if (tooSteep || tooDeep || offIsland) { p.x = from.x; p.z = from.z; }
            }
            return p;
        }

        /// Is something (a tree, a rock) between a and b? For the camera.
        public bool Blocked(Vector3 p, float radius)
        {
            if (p.y < Height(p.x, p.z) + radius) return true;
            var q = new Vector2(p.x, p.z);
            foreach (int i in Near(q, radius))
            {
                var o = obstacles[i];
                float top = o.tree ? o.foot + 4f : o.top;
                if ((o.at - q).magnitude < o.radius + radius && p.y < top) return true;
            }
            return false;
        }
    }
}

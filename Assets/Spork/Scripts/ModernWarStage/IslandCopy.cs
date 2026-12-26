using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.ModernWarStage
{
    /// One island of the sea, finished and in its own place: how high it is anywhere, its lake, what stands on it, and how it is
    /// drawn from near and from far. It asks nothing of Island any more, which only knows one island at a time.
    public class IslandCopy
    {
        /// The land is cut into blocks this wide. A near one is drawn with every leaf bunch and tuft of grass, a far one simply.
        public const float BlockWide = Island.JoinCell * 3f;
        /// How near the camera has to be to a block for that; and a little further until it is simple again.
        public const float NearReach = 235f, Again = 1.08f;
        const int Side = Island.BakeSide;
        const float Cell = 8f;

        public int map, kind;
        public Vector3 at;
        public Transform root;
        /// The heights at the corners of the ground's grid, row by row, and the colours there (alpha: grass).
        public float[] high;
        public Color[] colour;
        /// The lake, and the first place anybody lived (on yours: your village).
        public Vector3 lake, nest;
        /// What stands there, in the world: trees, rocks and the like.
        public readonly List<Island.Obstacle> obstacles = new List<Island.Obstacle>();
        public readonly List<Island.Crown> crowns = new List<Island.Crown>();
        public readonly List<Vector3> vents = new List<Vector3>();
        /// Good places for cities: level, dry and not far from the sea. The last one is free at the start.
        public readonly List<Vector3> sites = new List<Vector3>();
        public const float SiteRoom = 32f;
        /// Its coast, all the way round.
        public readonly Vector3[] coast = new Vector3[360];

        public class Block { public Bounds bounds; public readonly List<Renderer> near = new List<Renderer>(); public Renderer far; public bool close = true; }
        public readonly List<Block> blocks = new List<Block>();
        readonly List<Mesh> made = new List<Mesh>();
        readonly List<Material> looks = new List<Material>();
        List<int>[] grid;
        int gridSide;

        // ---------- What there is at a place in the world ----------

        /// The ground, exactly as it is drawn.
        public float Height(float x, float z)
        {
            float u = Mathf.Clamp((x - at.x + Island.Extent) / Island.Step, 0f, Side - 1.0001f), v = Mathf.Clamp((z - at.z + Island.Extent) / Island.Step, 0f, Side - 1.0001f);
            int i = (int)u, j = (int)v, k = j * Side + i;
            u -= i; v -= j;
            // (Each square is two triangles; their common edge runs from the one corner further along x to the one further along z.)
            float b = high[k + 1], c = high[k + Side];
            return u + v <= 1f ? high[k] + (b - high[k]) * u + (c - high[k]) * v : high[k + Side + 1] + (c - high[k + Side + 1]) * (1f - u) + (b - high[k + Side + 1]) * (1f - v);
        }

        /// How high the water stands there: the sea, or the lake.
        public float Water(float x, float z)
        {
            float dx = x - lake.x, dz = z - lake.z, r = Island.LakeRadius * 1.5f;
            return dx * dx + dz * dz < r * r ? Island.LakeY : Island.SeaY;
        }

        public float Depth(float x, float z) => Water(x, z) - Height(x, z);

        /// Something stands within this far of the place.
        public bool Blocked(Vector3 p, float room)
        {
            int Of(float d) => Mathf.Clamp((int)((d + Island.Extent) / Cell), 0, gridSide - 1);
            for (int i = Of(p.x - at.x - room); i <= Of(p.x - at.x + room); i++)
                for (int j = Of(p.z - at.z - room); j <= Of(p.z - at.z + room); j++)
                {
                    var here = grid[i * gridSide + j];
                    if (here == null) continue;
                    foreach (int k in here)
                    {
                        var o = obstacles[k];
                        float dx = p.x - o.at.x, dz = p.z - o.at.y, r = room + o.radius;
                        if (dx * dx + dz * dz < r * r && p.y < o.top) return true;
                    }
                }
            return false;
        }

        // ---------- Making it ----------

        /// Builds the island that is in use, at this place. room: for how many cities there are to be places without trees (yours stays as it is).
        public static IslandCopy Make(Transform parent, SeaPlan plan, int number, Material part, Material water, Material ground)
        {
            var c = new IslandCopy { map = plan.maps[number], kind = plan.kinds[number], at = plan.at[number] };
            plan.Use(number);
            c.nest = new Vector3(Island.NestSpot.x, Island.Height(Island.NestSpot.x, Island.NestSpot.y), Island.NestSpot.y) + c.at;
            c.lake = new Vector3(Island.LakeSpot.x, Island.LakeY, Island.LakeSpot.y) + c.at;
            for (int i = 0; i < c.coast.Length; i++) { float a = i * 2f * Mathf.PI / c.coast.Length, x = Mathf.Cos(a), z = Mathf.Sin(a); c.coast[i] = c.at + new Vector3(x, 0f, z) * Island.CoastAt(x, z); }
            c.FindSites(number == 0);
            var island = new GameObject(number == 0 ? "Your island" : "Island " + number).AddComponent<Island>();
            island.kept = new List<Island.Kept>();
            Island.Room.Clear();
            if (number > 0) foreach (var s in c.sites) Island.Room.Add(new Vector3(s.x - c.at.x, s.z - c.at.z, SiteRoom));
            island.Build(part, water, ground);
            Island.Room.Clear();
            c.Take(island, ground);
            c.root.SetParent(parent, false);
            c.root.position = c.at;
            if (number > 0) Island.Give(c.map, LandKind.Usual, Color.white);
            return c;
        }

        /// Level, dry places, not far from the sea, and well apart.
        void FindSites(bool yours)
        {
            const float gap = 12f;
            int n = (int)(Island.CoastRadius * 2f / gap) + 1;
            var bad = new float[n * n];
            System.Threading.Tasks.Parallel.For(0, n * n, k =>
            {
                float x = -Island.CoastRadius + k / n * gap, z = -Island.CoastRadius + k % n * gap, out_ = Island.Out(x, z);
                bad[k] = float.MaxValue;
                if (out_ < 0.3f || out_ > 0.82f || (new Vector2(x, z) - Island.LakeSpot).magnitude < Island.LakeRadius + SiteRoom + 14f) return;
                if (Island.Land.volcano > 0f && (new Vector2(x, z) - Island.VolcanoSpot).magnitude < Island.VolcanoWide + 6f) return;
                float least = 999f, most = -999f;
                for (int i = 0; i < 25; i++)
                {
                    float a = i * Mathf.PI / 6f, r = i == 24 ? 0f : i < 12 ? 13f : 27f, h = Island.Height(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r);
                    least = Mathf.Min(least, h);
                    most = Mathf.Max(most, h);
                }
                if (least < 1.1f) return;
                bad[k] = most - least + Mathf.Abs(out_ - 0.72f) * 8f;
            });
            var order = new List<int>();
            for (int k = 0; k < bad.Length; k++) if (bad[k] < float.MaxValue) order.Add(k);
            order.Sort((a, b) => bad[a] != bad[b] ? bad[a].CompareTo(bad[b]) : a.CompareTo(b));
            var home = nest - at;
            home.y = 0f;
            for (float apart = 135f; apart > 70f && sites.Count < (yours ? 1 : 3); apart -= 15f)
            {
                sites.Clear();
                foreach (int k in order)
                {
                    var p = new Vector3(-Island.CoastRadius + k / n * gap, 0f, -Island.CoastRadius + k % n * gap);
                    if (yours && (p - home).magnitude < apart || sites.Exists(s => (s - p).magnitude < apart)) continue;
                    sites.Add(p);
                    if (sites.Count == (yours ? 1 : 3)) break;
                }
            }
            for (int i = 0; i < sites.Count; i++) sites[i] = new Vector3(sites[i].x, Island.Height(sites[i].x, sites[i].z), sites[i].z) + at;
        }

        /// Everything of the island that was just built, moved to its place.
        void Take(Island island, Material ground)
        {
            root = island.transform;
            high = island.BakedHeight;
            colour = island.BakedColour;
            foreach (var o in island.obstacles)
            {
                var q = o;
                q.at += new Vector2(at.x, at.z);
                obstacles.Add(q);
            }
            foreach (var o in island.crowns) { var q = o; q.at += at; crowns.Add(q); }
            foreach (var v in island.vents) vents.Add(v + at);
            BuildGrid();
            CellAssets.Kill(island.sea.GetComponent<MeshFilter>().sharedMesh);
            CellAssets.Kill(island.sea.gameObject);
            foreach (var f in root.GetComponentsInChildren<MeshFilter>()) if (f.name == "lava stream") made.Add(f.sharedMesh);
            Mesh lakeMesh = island.lake.GetComponent<MeshFilter>().sharedMesh;
            made.Add(lakeMesh);

            // The ground is one piece: nobody can tell it from many, and it is drawn at once.
            var tiles = island.ground.GetComponentsInChildren<MeshFilter>();
            var join = new CombineInstance[tiles.Length];
            for (int i = 0; i < tiles.Length; i++) join[i] = new CombineInstance { mesh = tiles[i].sharedMesh, transform = Matrix4x4.identity };
            var whole = NewMesh("ground");
            whole.CombineMeshes(join, true, false);
            foreach (var t in tiles) { CellAssets.Kill(t.sharedMesh); CellAssets.Kill(t.gameObject); }
            Put(island.ground, "all", whole, ground);

            // The trees, rocks and tufts, block by block.
            var by = new Dictionary<(int, int), Block>();
            Block At(Vector3 p)
            {
                var key = (Mathf.FloorToInt(p.x / BlockWide), Mathf.FloorToInt(p.z / BlockWide));
                if (by.TryGetValue(key, out var b)) return b;
                blocks.Add(b = new Block { bounds = new Bounds(at + new Vector3((key.Item1 + 0.5f) * BlockWide, 12f, (key.Item2 + 0.5f) * BlockWide), new Vector3(BlockWide, 30f, BlockWide)) });
                return by[key] = b;
            }
            Material scenery = null;
            foreach (string name in new[] { "Scenery", "Grass" })
            {
                var all = root.Find(name);
                if (all == null) continue;
                foreach (var r in all.GetComponentsInChildren<MeshRenderer>())
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    // (Its name says which square it is.)
                    var words = mesh.name.Substring(name.Length + 1).Split(',');
                    At(new Vector3(int.Parse(words[0]) + 0.5f, 0f, int.Parse(words[1]) + 0.5f) * Island.JoinCell).near.Add(r);
                    made.Add(mesh);
                    if (!looks.Contains(r.sharedMaterial)) looks.Add(r.sharedMaterial);
                    if (name == "Scenery") scenery = r.sharedMaterial;
                }
            }
            FarShapes(island.kept, At, scenery);
            // (The shapes of the tufts were only for joining.)
            foreach (var k in island.kept) if (k.name == "tuft" && k.mesh != null && k.mesh.name.StartsWith("grass ")) CellAssets.Kill(k.mesh);
            island.kept = null;
            // (The computer needn't remember them once the graphics card has them.)
            foreach (var m in made) if (m != whole && m != lakeMesh) m.UploadMeshData(true);
        }

        Mesh NewMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            made.Add(m);
            return m;
        }

        static MeshRenderer Put(Transform parent, string name, Mesh mesh, Material look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            return r;
        }

        /// Things smaller than this aren't there from far off.
        const float Small = 1.7f;

        /// The same trees and rocks in the same places and colours, with far fewer corners.
        void FarShapes(List<Island.Kept> kept, System.Func<Vector3, Block> of, Material look)
        {
            var parts = new Dictionary<Block, (List<CombineInstance> what, List<Color> colours, List<Vector2> kinds)>();
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            foreach (var k in kept)
            {
                if (k.name == "tuft") continue;
                Mesh mesh = k.mesh;
                var kind = Vector2.zero;
                if (k.name == "leaves") { mesh = FarBunch(mesh.name[mesh.name.Length - 1] - '0'); kind = new Vector2(0.5f, 1f); }
                else if (k.name == "trunk")
                {
                    if (!mesh.name.StartsWith("trunk")) continue;
                    mesh = FarTrunk;
                    kind = new Vector2(0.5f, 0f);
                }
                else if (mesh.name.StartsWith("quill") || Vector3.Scale(mesh.bounds.size, k.at.lossyScale).magnitude < Small) continue;
                var block = of(k.at.MultiplyPoint3x4(mesh.bounds.center));
                if (!parts.TryGetValue(block, out var p)) parts[block] = p = (new List<CombineInstance>(), new List<Color>(), new List<Vector2>());
                p.what.Add(new CombineInstance { mesh = mesh, transform = k.at });
                var c = linear ? k.color.linear : k.color;
                for (int i = mesh.vertexCount; i > 0; i--) { p.colours.Add(c); p.kinds.Add(kind); }
            }
            var far = new GameObject("From far").transform;
            far.SetParent(root, false);
            foreach (var kv in parts)
            {
                var m = NewMesh("far");
                m.CombineMeshes(kv.Value.what.ToArray(), true, true);
                m.SetColors(kv.Value.colours);
                m.SetUVs(0, kv.Value.kinds);
                kv.Key.far = Put(far, "far", m, look);
                kv.Key.far.enabled = false;
            }
        }

        static Mesh FarBunch(int which) => MeshKit.CachedMesh("farBunch" + which, () => Island.Lump(9, 6, Island.Bunches(which)));

        static Mesh FarTrunk => MeshKit.CachedMesh("farTrunk", () =>
        {
            const int sides = 5;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= sides; i++) { float a = -i * 2f * Mathf.PI / sides; v.Add(new Vector3(Mathf.Cos(a) * 1.15f, Mathf.Sin(a) * 1.15f, 0f)); v.Add(new Vector3(Mathf.Cos(a) * 0.6f, Mathf.Sin(a) * 0.6f, 1f)); }
            for (int i = 0; i < sides; i++) { int a = i * 2; t.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        });

        void BuildGrid()
        {
            gridSide = Mathf.CeilToInt(Island.Extent * 2f / Cell);
            grid = new List<int>[gridSide * gridSide];
            int Of(float d) => Mathf.Clamp((int)((d + Island.Extent) / Cell), 0, gridSide - 1);
            for (int k = 0; k < obstacles.Count; k++)
            {
                var o = obstacles[k];
                for (int i = Of(o.at.x - at.x - o.radius); i <= Of(o.at.x - at.x + o.radius); i++)
                    for (int j = Of(o.at.y - at.z - o.radius); j <= Of(o.at.y - at.z + o.radius); j++)
                        (grid[i * gridSide + j] ??= new List<int>()).Add(k);
            }
        }

        // ---------- Near and far ----------

        /// Every block as it should be for a camera there.
        public void Show(Vector3 eye)
        {
            foreach (var b in blocks)
            {
                float reach_ = b.close ? NearReach * Again : NearReach;
                bool close = b.far == null && b.bounds.SqrDistance(eye) < NearReach * NearReach || b.bounds.SqrDistance(eye) < reach_ * reach_;
                if (close == b.close) continue;
                b.close = close;
                foreach (var r in b.near) r.enabled = close;
                if (b.far != null) b.far.enabled = !close;
            }
        }

        public void Clear()
        {
            foreach (var m in made) if (m != null) CellAssets.Kill(m);
            foreach (var m in looks) if (m != null) CellAssets.Kill(m);
            if (root != null) CellAssets.Kill(root.gameObject);
        }
    }
}

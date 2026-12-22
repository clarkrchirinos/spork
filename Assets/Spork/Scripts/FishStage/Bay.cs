using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.FishStage
{
    /// The bay the fish lives in: a sandy seabed that slopes up from deep water to the beach, with stones and shells
    /// set into the sand, big rocks, seaweed, the cave and the water's surface overhead. Also keeps swimmers out of
    /// the seabed, the rocks and the cave walls, and inside the bay.
    public class Bay : MonoBehaviour
    {
        /// Across the bay (x) and from the deep end (z = DeepZ) to where the water meets the beach (z = ShoreZ).
        public const float HalfWidth = 85f, DeepZ = -110f, ShoreZ = 105f, MaxDepth = 24f, WaterY = 0f;
        /// Where the fish starts, and where the cave is.
        public static readonly Vector3 StartSpot = new Vector3(0f, -9f, -20f);
        public static readonly Vector2 CaveSpot = new Vector2(-34f, 12f);
        /// The cave: inside and outside radius, and how wide its opening is (half-angle, degrees).
        public const float CaveInner = 5.4f, CaveOuter = 7f, CaveOpening = 30f;

        public static readonly Color Water = new Color(0.11f, 0.43f, 0.52f);
        public static readonly Color Sky = new Color(0.72f, 0.9f, 0.95f);

        public struct Rock
        {
            public Vector3 centre, radii;
            public Quaternion turn;
            public Transform model;
        }

        public readonly List<Rock> rocks = new List<Rock>();
        public Vector3 caveCentre, caveOpening;
        public Transform cave, surface, seabed;
        public SeaGarden garden;
        public readonly List<Transform> embedded = new List<Transform>();
        public readonly List<Transform> kelp = new List<Transform>();

        /// The seabed's height at a point. Deep at the far end, rising to the beach; low dunes; rocky walls at the sides.
        public static float SeabedY(float x, float z)
        {
            float t = Mathf.InverseLerp(DeepZ, ShoreZ, z);
            float y = -MaxDepth * Mathf.Pow(1f - t, 0.85f);
            if (z > ShoreZ) y = (z - ShoreZ) * BeachSlope;
            // Gentle dunes.
            y += Mathf.Sin(x * 0.11f + 1.3f) * Mathf.Sin(z * 0.09f) * 0.9f + (Mathf.PerlinNoise(x * 0.05f + 30f, z * 0.05f + 30f) - 0.5f) * 1.6f;
            // Rising walls at the sides and a ridge at the deep end, so the bay feels closed in.
            float side = Mathf.InverseLerp(HalfWidth - 14f, HalfWidth + 6f, Mathf.Abs(x));
            y += side * side * (MaxDepth + 4f) * (0.7f + 0.3f * Mathf.PerlinNoise(z * 0.07f, x * 0.01f));
            float back = Mathf.InverseLerp(DeepZ + 12f, DeepZ - 8f, z);
            y += back * back * (MaxDepth * 0.8f);
            return y;
        }

        public static Vector3 SeabedNormal(float x, float z)
        {
            const float e = 0.5f;
            float hx = SeabedY(x + e, z) - SeabedY(x - e, z);
            float hz = SeabedY(x, z + e) - SeabedY(x, z - e);
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        public void Build(Material sand, Material rock, Material caveMat, Material water, Material stone, Material shell, Material seaweed, int seed = 11)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            seabed = BuildSeabed(sand).transform;
            beachGrass = BuildBeachGrass().transform;
            surface = BuildSurface(water).transform;
            BuildCave(caveMat);

            // Big rocks, kept clear of the cave, the start spot and the beach.
            int tries = 0;
            while (rocks.Count < 34 && tries++ < 500)
            {
                var x = R(-HalfWidth + 6f, HalfWidth - 6f);
                var z = R(DeepZ + 8f, ShoreZ - 10f);
                var p = new Vector2(x, z);
                if ((p - CaveSpot).magnitude < 18f || (p - new Vector2(StartSpot.x, StartSpot.z)).magnitude < 14f) continue;
                bool crowded = false;
                foreach (var r in rocks) if ((new Vector2(r.centre.x, r.centre.z) - p).magnitude < 12f) crowded = true;
                if (crowded) continue;
                float s = R(2.2f, 6.5f);
                var radii = new Vector3(s * R(0.9f, 1.5f), s * R(0.55f, 1.1f), s * R(0.9f, 1.5f));
                var centre = new Vector3(x, SeabedY(x, z) + radii.y * 0.25f, z);
                AddRock(rock, centre, radii, Quaternion.Euler(0f, R(0f, 360f), 0f), rocks.Count + 5);
            }

            // Stones and shells set into the sand.
            for (int i = 0; i < 90; i++)
            {
                var x = R(-HalfWidth + 4f, HalfWidth - 4f);
                var z = R(DeepZ + 4f, ShoreZ + 2f);
                var mat = i % 3 == 0 ? shell : stone;
                if (mat == null) continue;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = i % 3 == 0 ? "shell" : "stone";
                CellAssets.Kill(q.GetComponent<Collider>());
                q.transform.SetParent(transform, false);
                var n = SeabedNormal(x, z);
                q.transform.position = new Vector3(x, SeabedY(x, z) + 0.04f, z);
                // Lying flat in the sand, facing up, at a random turn.
                q.transform.rotation = Quaternion.LookRotation(-n, Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward);
                q.transform.localScale = Vector3.one * R(0.7f, 1.6f);
                q.GetComponent<Renderer>().sharedMaterial = mat;
                q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                embedded.Add(q.transform);
            }

            // Tall seaweed scattered in clumps (just for looks: the food seaweed is smaller and grows on its own).
            if (seaweed != null)
                for (int c = 0; c < 26; c++)
                {
                    var cx = R(-HalfWidth + 10f, HalfWidth - 10f);
                    var cz = R(DeepZ + 10f, ShoreZ - 14f);
                    if ((new Vector2(cx, cz) - CaveSpot).magnitude < 10f) continue;
                    int n = 3 + rnd.Next(5);
                    for (int k = 0; k < n; k++)
                    {
                        var x = cx + R(-3f, 3f);
                        var z = cz + R(-3f, 3f);
                        float h = R(2.5f, 5.5f);
                        kelp.Add(Upright(seaweed, new Vector3(x, SeabedY(x, z) - 0.1f, z), h, R(0f, 180f), "kelp"));
                    }
                }

            garden = new GameObject("Garden").AddComponent<SeaGarden>();
            garden.transform.SetParent(transform, false);
            garden.Plant(this);
        }

        /// A crossed pair of quads standing up from the seabed, so it looks right from every side.
        public Transform Upright(Material mat, Vector3 foot, float height, float turn, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            root.position = foot;
            root.rotation = Quaternion.Euler(0f, turn, 0f);
            for (int i = 0; i < 2; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                CellAssets.Kill(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                q.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
                q.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
                q.transform.localScale = new Vector3(height * 0.55f, height, 1f);
                var r = q.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Phase", Random.value * 6f);
                r.SetPropertyBlock(mpb);
            }
            return root;
        }

        GameObject BuildSeabed(Material sand)
        {
            const float step = 2f;
            float x0 = -HalfWidth - 24f, x1 = HalfWidth + 24f, z0 = DeepZ - 24f, z1 = ShoreZ + BeachEnd;
            int nx = Mathf.CeilToInt((x1 - x0) / step) + 1, nz = Mathf.CeilToInt((z1 - z0) / step) + 1;
            var verts = new Vector3[nx * nz];
            var uvs = new Vector2[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step;
                    verts[j * nx + i] = new Vector3(x, SeabedY(x, z), z);
                    uvs[j * nx + i] = new Vector2(x, z) / 9f;
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int t = 0;
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            var mesh = new Mesh { name = "seabed", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Seabed");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = sand;
            return go;
        }

        public Transform beachGrass;
        /// The beach above the water is purple grass: the ground's colour and the blades' three shades.
        public static readonly Color GrassGround = new Color(0.5f, 0.25f, 0.6f);
        public static readonly Color[] GrassBlades = { new Color(0.68f, 0.35f, 0.82f), new Color(0.8f, 0.46f, 0.92f), new Color(0.55f, 0.26f, 0.7f) };
        /// How far above the water the grass starts, and how many tufts of blades grow on the beach.
        public const float GrassAbove = 1.3f;
        /// The dry beach: how steeply it rises from the water, and how far back it goes. Gentle, so there is a wide band of
        /// bare sand before the grass starts.
        public const float BeachSlope = 0.085f, BeachEnd = 64f;
        public const int GrassTufts = 1500;

        /// True where the ground is dry (purple grass): the beach, and the hills down both sides of the bay.
        public static bool IsGrass(float x, float z) => SeabedY(x, z) > GrassLevel(x, z);

        /// How high the ground has to be for grass to grow there. It goes up and down along the beach, so the edge where
        /// the sand meets the grass winds in and out instead of running in a straight line.
        public static float GrassLevel(float x, float z) =>
            WaterY + GrassAbove + GrassWave * (0.6f * Mathf.Sin(x * 0.13f + 0.5f) + 0.4f * Mathf.Sin(x * 0.29f + 2.1f)
                + 0.8f * (Mathf.PerlinNoise(x * 0.05f + 7f, z * 0.05f + 3f) - 0.5f));
        /// How much the grass edge winds (in height: on this beach 1 m of height is about 12 m up the sand).
        public const float GrassWave = 0.5f;

        /// Purple grass over the dry beach: a ground sheet sitting just on top of the sand, and tufts of thin blades.
        GameObject BuildBeachGrass()
        {
            var root = new GameObject("Beach grass");
            root.transform.SetParent(transform, false);
            // The ground: on the sand's own grid (so it lies exactly on it), a hair higher, cut cleanly at the water line.
            float x0 = -HalfWidth - 24f, x1 = HalfWidth + 24f, z0 = ShoreZ - 12f, z1 = ShoreZ + BeachEnd;
            Part(root.transform, "ground", GrassGroundMesh(false), GrassGround, Sea.Look("SeaTurf"));
            Part(root.transform, "hills", GrassGroundMesh(true), GrassGround, Sea.Look("SeaTurf"));
            // Blades: little tufts of thin, curved leaves that stir in the breeze, in three shades of purple.
            var rnd = new System.Random(23);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var blades = new Spork.Creature.Sculpt[GrassBlades.Length];
            for (int i = 0; i < blades.Length; i++) blades[i] = new Spork.Creature.Sculpt();
            int made = 0;
            for (int tries = 0; made < GrassTufts && tries < GrassTufts * 6; tries++)
            {
                float x = x0 + (float)rnd.NextDouble() * (x1 - x0), z = z0 + (float)rnd.NextDouble() * (z1 - z0);
                if (!IsGrass(x, z)) continue;
                var b = blades[made % blades.Length];
                var at = new Vector3(x, SeabedY(x, z), z);
                for (int k = 0; k < 6; k++)
                {
                    float h = R(0.3f, 0.85f), w = R(0.025f, 0.045f), turn = R(0f, Mathf.PI);
                    var foot = at + new Vector3(R(-0.28f, 0.28f), -0.03f, R(-0.28f, 0.28f));
                    var lean = new Vector3(R(-0.5f, 0.5f), 0f, R(-0.5f, 0.5f)) * h;
                    var across = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                    // (A leaf's colour is its shade, darker at the root; the purple comes from the tint.)
                    b.Patch(3, 1, (u, v) => foot + Vector3.up * h * u + lean * u * u + across * (v - 0.5f) * 2f * w * Mathf.Sqrt(Mathf.Max(0.02f, 1f - u * u)),
                        (u, v) => new Spork.Creature.Sculpt.Ink { paint = new Color(0.55f + 0.6f * u, 0.55f + 0.6f * u, 0.55f + 0.6f * u, u * 0.35f) });
                }
                made++;
            }
            for (int i = 0; i < blades.Length; i++) Part(root.transform, "blades " + i, blades[i].Build("beachGrassBlades" + i), GrassBlades[i], Sea.Look("SeaPlant"));
            return root;
        }

        /// The grass ground sheet: the seabed's own triangles (same grid and split as BuildSeabed) where they're above the
        /// water line, with the ones crossing it cut along the line, so the grass edge is smooth and sits flush on the sand.
        /// One sheet is the beach's, the other the hills' down the sides of the bay.
        static Mesh GrassGroundMesh(bool hills)
        {
            const float step = 2f, lift = 0.05f;
            float gx0 = -HalfWidth - 24f, gx1 = HalfWidth + 24f, gz0 = DeepZ - 24f;
            int nx = Mathf.CeilToInt((gx1 - gx0) / step) + 1;
            int beach = Mathf.FloorToInt((ShoreZ - 12f - gz0) / step);
            int j0 = hills ? 0 : beach, j1 = hills ? beach : Mathf.CeilToInt((ShoreZ + BeachEnd - gz0) / step);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 V(int i, int j) { float x = gx0 + i * step, z = gz0 + j * step; return new Vector3(x, SeabedY(x, z), z); }
            var poly = new List<Vector3>(4);
            void Clip(Vector3 a, Vector3 b, Vector3 c)
            {
                poly.Clear();
                var tri = new[] { a, b, c };
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = tri[k], q = tri[(k + 1) % 3];
                    float fp = p.y - GrassLevel(p.x, p.z), fq = q.y - GrassLevel(q.x, q.z);
                    bool pin = fp >= 0f, qin = fq >= 0f;
                    if (pin) poly.Add(p);
                    if (pin != qin) poly.Add(Vector3.Lerp(p, q, fp / (fp - fq)));
                }
                if (poly.Count < 3) return;
                int start = verts.Count;
                foreach (var v in poly) verts.Add(v + Vector3.up * lift);
                for (int k = 1; k < poly.Count - 1; k++) { tris.Add(start); tris.Add(start + k); tris.Add(start + k + 1); }
            }
            for (int j = j0; j < j1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    Vector3 a = V(i, j), b = V(i + 1, j), c = V(i, j + 1), d = V(i + 1, j + 1);
                    Clip(a, c, b);
                    Clip(b, c, d);
                }
            var mesh = new Mesh { name = hills ? "hillGrassGround" : "beachGrassGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Part(Transform parent, string name, Mesh mesh, Color col, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            CellAssets.Tint(r, col);
        }

        GameObject BuildSurface(Material water)
        {
            // A sheet on the seabed's own grid, so each corner knows how deep the water is there (for the clear shallows and
            // the foam along the beach), with a wide border reaching out of sight.
            var mesh = new Mesh { name = "water surface", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            const float step = 2f, far = 500f;
            var xs = new List<float> { -HalfWidth - 24f - far };
            for (float x = -HalfWidth - 24f; x <= HalfWidth + 24f; x += step) xs.Add(x);
            xs.Add(HalfWidth + 24f + far);
            var zs = new List<float> { DeepZ - 24f - far };
            for (float z = DeepZ - 24f; z <= ShoreZ + 14f; z += step) zs.Add(z);
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            foreach (float z in zs)
                foreach (float x in xs)
                {
                    bool border = Mathf.Abs(x) > HalfWidth + 25f || z < DeepZ - 25f;
                    verts.Add(new Vector3(x, WaterY, z));
                    uvs.Add(new Vector2(border ? MaxDepth : WaterY - SeabedY(x, z), 0f));
                }
            var tris = new List<int>();
            for (int j = 0; j < zs.Count - 1; j++)
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    int a = j * xs.Count + i, b = a + 1, c = a + xs.Count, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            var go = new GameObject("Water surface");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = water;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// How much of a rock's size its collision shape uses (the chiselled faces cut into the round shape a little,
        /// so this is smaller, letting swimmers touch the rock).
        public const float RockHitShare = 0.8f;
        /// The broken-off chunks scattered round each big rock's foot.
        public const int RubblePerRock = 3;
        public int rubbleCount;

        void AddRock(Material mat, Vector3 centre, Vector3 radii, Quaternion turn, int seed)
        {
            var go = new GameObject("Rock");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(centre, turn);
            go.transform.localScale = radii;
            go.AddComponent<MeshFilter>().sharedMesh = WithUv(RockMesh(seed), radii);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            // Each rock a slightly different shade: some greyer, some warmer.
            var rnd = new System.Random(seed * 13 + 1);
            float warm = (float)rnd.NextDouble(), light = 0.85f + (float)rnd.NextDouble() * 0.25f;
            CellAssets.Tint(r, Color.Lerp(new Color(0.92f, 0.95f, 1f), new Color(1f, 0.94f, 0.86f), warm) * light);
            rocks.Add(new Rock { centre = centre, radii = radii * RockHitShare, turn = turn, model = go.transform });

            // A few broken-off chunks half sunk in the sand round its foot (just for looks: too small to block a fish).
            for (int i = 0; i < RubblePerRock; i++)
            {
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2f, out_ = 1.05f + (float)rnd.NextDouble() * 0.35f;
                var dir = turn * new Vector3(Mathf.Cos(ang) * radii.x, 0f, Mathf.Sin(ang) * radii.z);
                var at = centre + dir * out_;
                float s = Mathf.Lerp(0.35f, 0.9f, (float)rnd.NextDouble()) * Mathf.Min(1.4f, radii.y * 0.4f);
                var size = new Vector3(s * (1f + (float)rnd.NextDouble() * 0.6f), s * (0.6f + (float)rnd.NextDouble() * 0.4f), s);
                at.y = SeabedY(at.x, at.z) + size.y * 0.25f;
                var chunk = new GameObject("Rubble");
                chunk.transform.SetParent(go.transform.parent, false);
                chunk.transform.SetPositionAndRotation(at, Quaternion.Euler((float)rnd.NextDouble() * 30f - 15f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 30f - 15f));
                chunk.transform.localScale = size;
                chunk.AddComponent<MeshFilter>().sharedMesh = WithUv(RockMesh(1000 + seed * 7 + i), size);
                var cr = chunk.AddComponent<MeshRenderer>();
                cr.sharedMaterial = mat;
                CellAssets.Tint(cr, Color.Lerp(new Color(0.92f, 0.95f, 1f), new Color(1f, 0.94f, 0.86f), warm) * light * 0.95f);
                rubbleCount++;
            }
        }

        static readonly Dictionary<int, Mesh> rockMeshes = new Dictionary<int, Mesh>();

        /// A rock shape (about 1 across, to be scaled): a round lump knocked into flat chiselled faces with sharp
        /// edges, given a craggy, uneven surface and a flattened foot where it sits in the sand.
        public static Mesh RockMesh(int seed)
        {
            if (rockMeshes.TryGetValue(seed, out var cached) && cached != null) return cached;
            var b = new MeshKit.Builder();
            MeshKit.Sphere(b, Matrix4x4.identity, 18, 11, 0f, seed);
            var mesh = b.Build("bayRock" + seed);
            var rnd = new System.Random(seed * 31 + 7);
            float F() => (float)rnd.NextDouble();
            // The cuts: flat faces knocked off the sides and top.
            int cuts = 9 + rnd.Next(5);
            var normals = new Vector3[cuts + 1];
            var depth = new float[cuts + 1];
            for (int i = 0; i < cuts; i++)
            {
                var n = new Vector3(F() * 2f - 1f, F() * 1.6f - 0.4f, F() * 2f - 1f);
                normals[i] = n.sqrMagnitude < 0.01f ? Vector3.up : n.normalized;
                depth[i] = 0.64f + F() * 0.22f;
            }
            normals[cuts] = Vector3.down;
            depth[cuts] = 0.55f;
            float ox = F() * 50f, oy = F() * 50f;
            var v = mesh.vertices;
            for (int k = 0; k < v.Length; k++)
            {
                var p = v[k];
                // Crags: a bumpy, uneven surface (two sizes of bump).
                float crag = (Mathf.PerlinNoise(p.x * 2.4f + ox, p.y * 2.4f + p.z * 1.7f + oy) - 0.5f) * 0.24f
                           + (Mathf.PerlinNoise(p.z * 6f + oy, p.x * 6f - p.y * 4f + ox) - 0.5f) * 0.06f;
                p *= 1f + crag;
                for (int i = 0; i < normals.Length; i++)
                {
                    float t = Vector3.Dot(p, normals[i]) - depth[i];
                    if (t > 0f) p -= normals[i] * t;
                }
                v[k] = p;
            }
            mesh.vertices = v;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            rockMeshes[seed] = mesh;
            return mesh;
        }

        /// Gives a rock mesh texture coordinates, scaled to its size so the texture isn't stretched: each face takes the
        /// picture from the side it faces most (like a box wrapped round it), so flat faces show it cleanly with no seam.
        /// A rock's shape ready for the rock material, for a rock of this size.
        public static Mesh RockWithUv(int seed, Vector3 radii) => WithUv(RockMesh(seed), radii);

        static Mesh WithUv(Mesh src, Vector3 radii)
        {
            var m = Object.Instantiate(src);
            var v = m.vertices;
            var t = m.triangles;
            var uv = new Vector2[v.Length];
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 a = Vector3.Scale(v[t[i]], radii), b = Vector3.Scale(v[t[i + 1]], radii), c = Vector3.Scale(v[t[i + 2]], radii);
                var n = Vector3.Cross(b - a, c - a);
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                Vector2 P(Vector3 p) => (ax >= ay && ax >= az ? new Vector2(p.z, p.y) : ay >= az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y)) / 3f;
                uv[t[i]] = P(a); uv[t[i + 1]] = P(b); uv[t[i + 2]] = P(c);
            }
            m.uv = uv;
            return m;
        }

        void BuildCave(Material mat)
        {
            float y = SeabedY(CaveSpot.x, CaveSpot.y);
            caveCentre = new Vector3(CaveSpot.x, y + 1.2f, CaveSpot.y);
            // The opening faces the middle of the bay, tipped up a little.
            var flat = new Vector3(-CaveSpot.x, 0f, -CaveSpot.y).normalized;
            caveOpening = (flat + Vector3.up * 0.25f).normalized;

            var go = new GameObject("Cave");
            go.transform.SetParent(transform, false);
            go.transform.position = caveCentre;
            go.AddComponent<MeshFilter>().sharedMesh = CaveMesh(caveOpening);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            cave = go.transform;
        }

        /// How far the cave mouth's edge rounds off (degrees each side of the opening), and how much the mouth wobbles
        /// from a perfect circle (degrees), so it looks natural but has no corners.
        public const float LipRound = 7f, MouthWobble = 2.5f;

        /// The mouth wobbles a little (smoothly, all the way round) so it isn't a perfect circle. b: how far round it (radians).
        static float Wobble(float b) => (Mathf.Sin(b * 3f + 0.7f) * 0.6f + Mathf.Sin(b * 5f + 2.1f) * 0.4f) * MouthWobble;

        /// The way out of the mouth, and the two directions across it.
        static (Vector3 w, Vector3 u, Vector3 v) MouthAxes(Vector3 opening)
        {
            var w = opening.normalized;
            var u = Vector3.Cross(w, Vector3.up).normalized;
            if (u.sqrMagnitude < 0.01f) u = Vector3.right;
            return (w, u, Vector3.Cross(w, u));
        }

        /// How far a point is from the cave's rock (less than 0: inside it), and the way straight out of the rock there. This
        /// is the same wall CaveMesh draws: one thickness all round, ending in a rounded lip at the wobbly mouth.
        /// shut: as if the mouth were filled in (for fish too big for it).
        public float CaveGap(Vector3 p, out Vector3 away, bool shut = false)
        {
            float mid = (CaveInner + CaveOuter) * 0.5f, half = (CaveOuter - CaveInner) * 0.5f;
            var rel = p - caveCentre;
            float d = rel.magnitude;
            var dir = d > 1e-4f ? rel / d : -caveOpening;
            var (w, u, v) = MouthAxes(caveOpening);
            float along = Vector3.Dot(dir, w), x = Vector3.Dot(dir, u), y = Vector3.Dot(dir, v);
            float b = Mathf.Atan2(y, x), rim = CaveOpening + Mathf.Rad2Deg * half / mid + Wobble(b);
            if (shut || Mathf.Acos(Mathf.Clamp(along, -1f, 1f)) * Mathf.Rad2Deg >= rim)
            {
                away = d >= mid ? dir : -dir;
                return Mathf.Abs(d - mid) - half;
            }
            // In front of the mouth, or in it: the nearest rock is the middle of the lip on this side.
            float a = rim * Mathf.Deg2Rad;
            var lip = (w * Mathf.Cos(a) + (u * Mathf.Cos(b) + v * Mathf.Sin(b)) * Mathf.Sin(a)) * mid;
            var off = rel - lip;
            float gap = off.magnitude;
            away = gap > 1e-4f ? off / gap : w;
            return gap - half;
        }

        /// The cave: a thick rocky shell with a round mouth. It is built around the mouth (rings going out from it), so the
        /// mouth is one smooth curve, and the wall's edge rounds over from the outside to the inside like a lip.
        public static Mesh CaveMesh(Vector3 opening)
        {
            const int cols = 40;           // around the mouth
            const int ringsPerSide = 18;   // from the mouth to the back, on the outside and again on the inside
            const int lip = 6;             // round the edge of the mouth
            var (w, u, v) = MouthAxes(opening);
            float mid = (CaveInner + CaveOuter) * 0.5f, half = (CaveOuter - CaveInner) * 0.5f;
            // The profile from the inside back, along the inside wall to the mouth, round the lip, then along the outside to
            // the back: each step is (distance from the centre, angle from the mouth's middle).
            var profile = new List<(float r, float a, bool outside)>();
            for (int i = ringsPerSide; i >= 1; i--)
                profile.Add((CaveInner, CaveOpening + LipRound + (180f - CaveOpening - LipRound) * i / ringsPerSide, false));
            for (int i = 0; i <= lip; i++)
            {
                float t = Mathf.PI * i / lip; // 0 inside .. pi outside, round the lip
                profile.Add((mid - Mathf.Cos(t) * half, CaveOpening + LipRound * (1f - Mathf.Sin(t)), i > lip / 2));
            }
            for (int i = 1; i <= ringsPerSide; i++)
                profile.Add((CaveOuter, CaveOpening + LipRound + (180f - CaveOpening - LipRound) * i / ringsPerSide, true));

            int rows = profile.Count, stride = cols + 1;
            var verts = new Vector3[rows * stride];
            var uvs = new Vector2[rows * stride];
            float arc = 0f;
            for (int j = 0; j < rows; j++)
            {
                if (j > 0) arc += Mathf.Abs(profile[j].r - profile[j - 1].r) + Mathf.Deg2Rad * Mathf.Abs(profile[j].a - profile[j - 1].a) * mid;
                for (int i = 0; i <= cols; i++)
                {
                    float b = 2f * Mathf.PI * (i % cols) / cols;
                    float wob = Wobble(b);
                    var (r, a, outside) = profile[j];
                    float near = Mathf.InverseLerp(CaveOpening + LipRound + 40f, CaveOpening, a);
                    a += wob * near;
                    var dir = w * Mathf.Cos(a * Mathf.Deg2Rad) + (u * Mathf.Cos(b) + v * Mathf.Sin(b)) * Mathf.Sin(a * Mathf.Deg2Rad);
                    // Bumpy rock on the outside, smoother inside; both fade near the mouth so the lip stays round.
                    float bump = (Mathf.PerlinNoise(dir.x * 2.2f + 5f, dir.y * 2.2f + dir.z * 1.6f + 5f) - 0.5f);
                    r += bump * (outside ? 1.1f : 0.5f) * (1f - near * 0.7f);
                    verts[j * stride + i] = dir * r;
                    uvs[j * stride + i] = new Vector2((float)i / cols * 2f * Mathf.PI * mid / 3f, arc / 3f);
                }
            }
            var tris = new List<int>();
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < cols; i++)
                {
                    int a = j * stride + i, b = a + 1, c = a + stride, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            var mesh = new Mesh { name = "cave" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.SetTriangles(tris, 0);
            // Faces must point away from the wall's middle (out on the outside, in on the inside): flip if they don't.
            mesh.RecalculateNormals();
            var nrm = mesh.normals;
            int outerProbe = (rows - 3) * stride, innerProbe = 2 * stride;
            bool flip = Vector3.Dot(nrm[outerProbe], verts[outerProbe]) < 0f || Vector3.Dot(nrm[innerProbe], verts[innerProbe]) > 0f;
            if (flip)
            {
                for (int k = 0; k < tris.Count; k += 3) { int s = tris[k + 1]; tris[k + 1] = tris[k + 2]; tris[k + 2] = s; }
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                nrm = mesh.normals;
            }
            // Smooth across the join where the rings meet themselves.
            for (int j = 0; j < rows; j++)
            {
                var n = (nrm[j * stride] + nrm[j * stride + cols]).normalized;
                nrm[j * stride] = nrm[j * stride + cols] = n;
            }
            mesh.normals = nrm;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// True if the point is inside the cave.
        public bool InCave(Vector3 p) => (p - caveCentre).magnitude < CaveInner && p.y > caveCentre.y - 3f;

        /// How wide the cave's mouth is (radius), so big fish can tell they won't fit.
        public static float OpeningRadius => (CaveInner + CaveOuter) * 0.5f * Mathf.Sin(CaveOpening * Mathf.Deg2Rad);

        /// Can a swimmer of this radius get through the cave's mouth?
        public static bool FitsInCave(float radius) => radius < OpeningRadius * 0.85f;

        /// The player's own fish can always squeeze into its cave, however big it was made (the game can't be finished without it).
        public Vector3 ConstrainOwn(Vector3 p, float radius) => Constrain(p, radius, true, Mathf.Min(radius, OpeningRadius * 0.8f));

        /// Moves a swimmer of the given radius out of the seabed, rocks and cave walls, below the surface and inside the bay.
        public Vector3 Constrain(Vector3 p, float radius, bool canEnterCave = true, float caveRadius = -1f)
        {
            if (caveRadius < 0f) caveRadius = radius;
            // Inside the bay.
            p.x = Mathf.Clamp(p.x, -HalfWidth + 4f, HalfWidth - 4f);
            p.z = Mathf.Clamp(p.z, DeepZ + 4f, ShoreZ + 6f);
            // Rocks.
            foreach (var r in rocks)
            {
                var local = Quaternion.Inverse(r.turn) * (p - r.centre);
                var s = new Vector3(local.x / (r.radii.x + radius), local.y / (r.radii.y + radius), local.z / (r.radii.z + radius));
                float m = s.magnitude;
                if (m < 1f && m > 1e-4f)
                {
                    s /= m;
                    local = new Vector3(s.x * (r.radii.x + radius), s.y * (r.radii.y + radius), s.z * (r.radii.z + radius));
                    p = r.centre + r.turn * local;
                }
            }
            // The cave: pushed straight out of the rock wherever it touches (twice, for a fish touching both sides of the mouth).
            bool shut = !canEnterCave || !FitsInCave(caveRadius);
            for (int i = 0; i < 2; i++)
            {
                float gap = CaveGap(p, out var away, shut);
                if (gap < caveRadius) p += away * (caveRadius - gap);
            }
            // The seabed and the surface.
            float floor = SeabedY(p.x, p.z) + radius * 0.7f;
            if (p.y < floor) p.y = floor;
            float ceiling = WaterY - radius * 0.6f;
            if (p.y > ceiling) p.y = Mathf.Max(ceiling, floor);
            return p;
        }

        /// True if a ball of this radius at p would be inside a rock or the cave's wall (not the seabed or the water).
        public bool Blocked(Vector3 p, float radius)
        {
            foreach (var r in rocks)
            {
                var local = Quaternion.Inverse(r.turn) * (p - r.centre);
                var s = new Vector3(local.x / (r.radii.x + radius), local.y / (r.radii.y + radius), local.z / (r.radii.z + radius));
                if (s.sqrMagnitude < 1f) return true;
            }
            // (The outside is bumpy: a little more room there, except round the mouth.)
            float bumps = (p - caveCentre).magnitude > CaveOuter && Vector3.Angle(p - caveCentre, caveOpening) > CaveOpening + 30f ? 0.8f : 0f;
            if (CaveGap(p, out _) < radius + bumps) return true;
            return SeabedY(p.x, p.z) > p.y - radius * 0.5f;
        }

        /// How deep the water is at a point (0 or less on the beach).
        public static float DepthAt(float x, float z) => WaterY - SeabedY(x, z);
    }
}

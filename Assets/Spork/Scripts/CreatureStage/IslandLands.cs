using System.Collections.Generic;
using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// What sort of land an island is: its shape, colours, trees and what else stands there. The usual one, and three for the war
    /// stage, each like the tribe that lives on it.
    public class LandKind
    {
        /// (The numbers are those of the tribes in Kin.)
        public const int Usual = 0, Walls = 1, Guns = 2, Best = 3;
        public int kind;

        // The shape.
        /// How high the hills are, how high one step of them, how much they are steps, how much the low land rolls; flat-topped
        /// rocks in the middle land, how high; a volcano, how high; how much the coast goes in and out.
        public float high = 34f, riser = 6f, steps = 0.8f, roll = 5f, mesas, volcano, bays = 1f;
        /// How far the coast is from the middle all the way round, for an island with an outline of its own (see Coastline); null: round, as usual.
        public float[] coast;

        // The colours.
        public Color[] beach = { new Color(0.5f, 0.25f, 0.6f), new Color(0.56f, 0.29f, 0.66f), new Color(0.45f, 0.22f, 0.55f) };
        public Color[] forest = { new Color(0.34f, 0.38f, 0.6f), new Color(0.4f, 0.44f, 0.67f), new Color(0.29f, 0.33f, 0.54f) };
        public Color[] hills = { new Color(0.73f, 0.48f, 0.36f), new Color(0.79f, 0.55f, 0.41f), new Color(0.66f, 0.42f, 0.31f) };
        public Color[] sand = { new Color(0.9f, 0.82f, 0.62f), new Color(0.85f, 0.76f, 0.56f) };
        public Color[] cliff = { new Color(0.48f, 0.42f, 0.4f), new Color(0.55f, 0.48f, 0.44f) };
        public Color wet = new Color(0.62f, 0.58f, 0.46f), bark = new Color(0.36f, 0.25f, 0.22f), rock = new Color(0.56f, 0.5f, 0.48f);
        public Color[][] blades =
        {
            new[] { new Color(0.68f, 0.35f, 0.82f), new Color(0.8f, 0.46f, 0.92f), new Color(0.55f, 0.26f, 0.7f) },
            new[] { new Color(0.45f, 0.51f, 0.78f), new Color(0.55f, 0.61f, 0.87f), new Color(0.35f, 0.39f, 0.67f) },
            new[] { new Color(0.88f, 0.6f, 0.44f), new Color(0.95f, 0.69f, 0.52f), new Color(0.77f, 0.5f, 0.37f) },
        };
        /// Plain trees of the beach, the middle and the hills; then those with fruit.
        public Color[] leaves = { new Color(0.62f, 0.3f, 0.75f), new Color(0.25f, 0.5f, 0.9f), new Color(0.95f, 0.62f, 0.2f) };
        public Color[] fruit = { new Color(1f, 0.55f, 0.78f), new Color(0.55f, 0.85f, 1f), new Color(1f, 0.9f, 0.3f) };
        /// What the air does to the light far off.
        public Color air = Color.white;
        /// How much of the land has grass (1: all of it), and the ground's colour where it grows in patches.
        public float grass = 1f;
        public Color patches;

        // The trees and rocks: how many (beach, middle, hills), how tall, how thick, how wide.
        public int[] trees = { 55, 430, 50 };
        public int rocks = 70;
        public float tall = 1f, thick = 1f, wide = 1f;

        /// Land for this tribe; their colour shows a little in the leaves.
        public static LandKind For(int kind, Color colour)
        {
            Color C(float r, float g, float b) => new Color(r, g, b);
            Color[] Shades(Color c) => new[] { c, Color.Lerp(c, Color.white, 0.12f), Color.Lerp(c, Color.black, 0.13f) };
            Color[] Theirs(params Color[] c) { for (int i = 0; i < c.Length; i++) { c[i] = Color.Lerp(c[i], colour, 0.22f); c[i].a = 1f; } return c; }
            switch (kind)
            {
                case Walls: // Broad, heavy and prickly, and it likes thick walls.
                    return new LandKind
                    {
                        kind = kind, high = 38f, riser = 7.5f, steps = 0.86f, roll = 4f, mesas = 5.5f, bays = 0.55f,
                        beach = Shades(C(0.76f, 0.6f, 0.34f)), forest = Shades(C(0.6f, 0.47f, 0.27f)), hills = Shades(C(0.7f, 0.44f, 0.28f)),
                        sand = new[] { C(0.88f, 0.64f, 0.45f), C(0.8f, 0.55f, 0.38f) }, wet = C(0.6f, 0.4f, 0.3f), cliff = new[] { C(0.6f, 0.29f, 0.21f), C(0.76f, 0.42f, 0.28f) },
                        bark = C(0.4f, 0.24f, 0.19f), rock = C(0.68f, 0.38f, 0.27f),
                        blades = new[] { Shades(C(0.9f, 0.74f, 0.42f)), Shades(C(0.72f, 0.6f, 0.34f)), Shades(C(0.84f, 0.56f, 0.34f)) },
                        leaves = Theirs(C(0.35f, 0.52f, 0.3f), C(0.2f, 0.46f, 0.4f), C(0.62f, 0.56f, 0.22f)), fruit = Theirs(C(0.72f, 0.66f, 0.28f), C(0.42f, 0.66f, 0.46f), C(0.85f, 0.66f, 0.3f)),
                        air = C(1.02f, 0.95f, 0.87f), trees = new[] { 45, 230, 45 }, rocks = 95, tall = 0.62f, thick = 2.3f, wide = 1.12f
                    };
                case Guns: // Horns, and powder: a mountain of fire.
                    return new LandKind
                    {
                        kind = kind, high = 14f, riser = 5f, steps = 0.6f, roll = 5f, volcano = 60f, patches = C(0.5f, 0.21f, 0.13f), bays = 1.2f,
                        beach = Shades(C(0.21f, 0.175f, 0.18f)), forest = Shades(C(0.18f, 0.155f, 0.17f)), hills = Shades(C(0.23f, 0.16f, 0.145f)),
                        sand = new[] { C(0.2f, 0.185f, 0.2f), C(0.15f, 0.14f, 0.155f) }, wet = C(0.1f, 0.095f, 0.11f), cliff = new[] { C(0.2f, 0.17f, 0.19f), C(0.33f, 0.21f, 0.18f) },
                        bark = C(0.17f, 0.13f, 0.14f), rock = C(0.25f, 0.22f, 0.25f),
                        blades = new[] { Shades(C(0.66f, 0.34f, 0.22f)), Shades(C(0.55f, 0.27f, 0.23f)), Shades(C(0.72f, 0.42f, 0.2f)) },
                        leaves = Theirs(C(0.95f, 0.5f, 0.12f), C(0.88f, 0.28f, 0.12f), C(1f, 0.66f, 0.16f)), fruit = Theirs(C(1f, 0.72f, 0.2f), C(1f, 0.5f, 0.14f), C(1f, 0.85f, 0.3f)),
                        air = C(1f, 0.87f, 0.77f), grass = 0.45f, trees = new[] { 35, 210, 25 }, rocks = 60, tall = 0.95f, thick = 1.2f, wide = 0.62f
                    };
                case Best: // Slim, on long legs, with a crest and plumes.
                    return new LandKind
                    {
                        kind = kind, high = 40f, riser = 6f, steps = 0.22f, roll = 7f, bays = 1.35f,
                        beach = Shades(C(0.3f, 0.62f, 0.5f)), forest = Shades(C(0.2f, 0.5f, 0.47f)), hills = Shades(C(0.55f, 0.7f, 0.4f)),
                        sand = new[] { C(0.96f, 0.93f, 0.84f), C(0.9f, 0.86f, 0.77f) }, wet = C(0.72f, 0.7f, 0.62f), cliff = new[] { C(0.74f, 0.72f, 0.7f), C(0.86f, 0.83f, 0.78f) },
                        bark = C(0.72f, 0.64f, 0.56f), rock = C(0.82f, 0.79f, 0.75f),
                        blades = new[] { Shades(C(0.42f, 0.78f, 0.6f)), Shades(C(0.28f, 0.64f, 0.58f)), Shades(C(0.7f, 0.84f, 0.48f)) },
                        leaves = Theirs(C(0.98f, 0.76f, 0.8f), C(0.4f, 0.78f, 0.62f), C(1f, 0.56f, 0.5f)), fruit = new[] { C(1f, 0.9f, 0.92f), C(0.72f, 0.95f, 0.76f), C(1f, 0.78f, 0.42f) },
                        air = C(0.96f, 1.01f, 1.03f), trees = new[] { 50, 300, 55 }, rocks = 40, tall = 1.55f, thick = 0.72f, wide = 1.15f
                    };
            }
            return new LandKind();
        }
    }

    public partial class Island
    {
        static readonly LandKind usual = new LandKind();
        static readonly Dictionary<int, LandKind> lands = new Dictionary<int, LandKind>();
        /// The sort of land in use.
        public static LandKind Land { get; private set; } = usual;

        /// From now on island number map is land of this kind, for a tribe of this colour.
        public static void Give(int map, int kind, Color colour, float[] coast = null)
        {
            if (kind == LandKind.Usual && coast == null) { lands.Remove(map); return; }
            var land = LandKind.For(kind, colour);
            land.coast = coast;
            lands[map] = land;
        }

        /// The middle of the volcano, and how far it and its crater reach.
        public static Vector2 VolcanoSpot => hillsWay * 118f;
        public const float VolcanoWide = 86f, CraterWide = 17f, CraterDeep = 5f, LavaWide = 9.5f;
        /// How high its fire is.
        public static float LavaY => Height(VolcanoSpot.x, VolcanoSpot.y) + 1.6f;
        /// Places that smoke.
        public readonly List<Vector3> vents = new List<Vector3>();
        /// From which of the obstacles on they are of its own kind.
        public int ownFrom;

        static float Volcano(float x, float z)
        {
            float d = (new Vector2(x, z) - VolcanoSpot).magnitude;
            float Side(float r) => Mathf.Pow(Mathf.Max(0f, 1f - r / VolcanoWide), 1.5f) * Land.volcano;
            return Side(Mathf.Max(d, CraterWide)) - Smooth(CraterWide, 5f, d) * CraterDeep;
        }

        // ---------- What stands there besides trees ----------

        /// Things that only this kind of land has.
        void PlaceOwn(System.Random rnd)
        {
            vents.Clear();
            ownFrom = obstacles.Count;
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // Finds free places on dry, not too steep ground, and puts one there.
            void Scatter(int count, float room, float level, System.Func<Vector2, Area, bool> where, System.Action<Vector3, int> put)
            {
                for (int made = 0, tries = 0; made < count && tries < count * 40; tries++)
                {
                    var p = new Vector2(R(-1f, 1f), R(-1f, 1f)) * CoastRadius;
                    if (Out(p.x, p.y) > 0.93f || Normal(p.x, p.y).y < level) continue;
                    float y = Height(p.x, p.y);
                    if (y < WaterY(p.x, p.y) + 0.6f || !where(p, AreaAt(p.x, p.y)) || !Free(p, room)) continue;
                    put(new Vector3(p.x, y, p.y), made++);
                }
            }
            void Block(Vector3 at, float radius, float high) => obstacles.Add(new Obstacle { at = new Vector2(at.x, at.z), foot = at.y, radius = radius, top = at.y + high });
            Transform Put(Vector3 at, string name, Mesh mesh, Color c, float size, float turn)
            {
                var t = Piece(transform, name, mesh, c);
                t.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
                t.localScale = Vector3.one * size;
                // (The light goes round them, but not over their edges.)
                if (name == "rock" && !mesh.name.StartsWith("slab")) MeshKit.Smooth(mesh, 42f);
                return t;
            }
            Vector3 Way(float a, float up) => new Vector3(Mathf.Cos(a) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Sin(a) * Mathf.Cos(up));
            switch (Land.kind)
            {
                case LandKind.Walls:
                    // Slabs of rock in a row, like a wall nobody built.
                    Scatter(24, 5.5f, 0.88f, (p, a) => a != Area.Beach || rnd.NextDouble() < 0.4, (at, i) =>
                    {
                        float turn = R(0f, 360f);
                        var along = Quaternion.Euler(0f, turn, 0f) * Vector3.right;
                        int many = 3 + rnd.Next(3);
                        for (int k = 0; k < many; k++)
                        {
                            var p = at + along * (k - (many - 1) * 0.5f) * 1.9f;
                            p.y = Height(p.x, p.z) - 0.4f;
                            int w = (i + k) % 5;
                            float high = R(1.6f, 3.4f);
                            var t = Put(p, "rock", Slab(w), Color.Lerp(Land.rock, Land.cliff[k % 2], R(0f, 0.8f)), 1f, turn + R(-9f, 9f));
                            t.localScale = new Vector3(1.05f, high, R(0.7f, 0.95f));
                            Block(p, 1f, high);
                        }
                    });
                    // Bushes that are all quills.
                    Scatter(110, 1.4f, 0.8f, (p, a) => true, (at, i) =>
                    {
                        int w = i % 4;
                        float size = R(0.6f, 1.25f), turn = R(0f, 360f);
                        void Quills(string name, float from, float to, float r0, float r1, Color c) => Put(at, "rock", MeshKit.Cached(name + w, b =>
                        {
                            for (int k = 0; k < 26; k++)
                            {
                                var way = Way(k * 2.39996f + w, Mathf.Lerp(0.12f, 1.5f, k / 25f));
                                float far = 0.85f + 0.25f * Mathf.Sin(k * 5.3f + w);
                                StrangerHuts.Stick(b, way * (from * far), way * (to * far), r0, r1);
                            }
                        }), c, size, turn);
                        Quills("quills", 0f, 0.72f, 0.075f, 0.05f, Color.Lerp(Land.leaves[1], Color.black, 0.25f));
                        Quills("quill tips", 0.7f, 1.15f, 0.05f, 0.004f, new Color(0.96f, 0.86f, 0.68f));
                        Block(at, 0.55f * size, 0.9f * size);
                    });
                    break;
                case LandKind.Guns:
                    // The fire in the crater. Nobody walks in there.
                    var middle = VolcanoSpot;
                    var lava = new GameObject("lava").transform;
                    lava.SetParent(transform, false);
                    lava.position = new Vector3(middle.x, LavaY, middle.y);
                    lava.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshKit.Cached("lava", b => MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(-90f, 0f, 0f), Vector3.one), 28, LavaWide, 0.3f, LavaWide * 0.6f));
                    var hot = lava.gameObject.AddComponent<MeshRenderer>();
                    hot.sharedMaterial = CellAssets.glow;
                    hot.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    CellAssets.Tint(hot, new Color(2.4f, 0.75f, 0.12f));
                    for (int k = 0; k < 9; k++)
                    {
                        float a = k * 2.4f, r = Mathf.Sqrt(k / 9f) * 7f;
                        Put(new Vector3(middle.x + Mathf.Cos(a) * r, LavaY + 0.1f, middle.y + Mathf.Sin(a) * r), "rock", MeshKit.Cached("crust" + k % 3, b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(1.4f, 0.32f, 1.1f)), 9, 5, 0.2f, k % 3 + 2)), Land.rock * 0.7f, R(0.6f, 1.3f), R(0f, 360f));
                    }
                    Block(lava.position + Vector3.down * 3f, LavaWide + 0.6f, 6f);
                    vents.Add(lava.position);
                    // It runs down the sides, too.
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * 1.047f + R(-0.3f, 0.3f), swing = R(0f, 6f), reach = R(34f, 62f), wide = R(0.8f, 1.7f);
                        var stream = new MeshKit.Builder();
                        StrangerHuts.Tube(stream, 40, 6, t =>
                        {
                            float r = Mathf.Lerp(LavaWide + 4f, LavaWide + 4f + reach, t), b = a + 0.16f * Mathf.Sin(t * 7f + swing) * t;
                            float x = middle.x + Mathf.Cos(b) * r, z = middle.y + Mathf.Sin(b) * r;
                            return new Vector3(x, Height(x, z) - wide * (0.55f + 0.45f * t * t), z);
                        }, t => wide * (1f - 0.55f * t));
                        var run = new GameObject("lava stream");
                        run.transform.SetParent(transform, false);
                        run.AddComponent<MeshFilter>().sharedMesh = stream.Build("lava stream");
                        var r0 = run.AddComponent<MeshRenderer>();
                        r0.sharedMaterial = CellAssets.glow;
                        r0.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        CellAssets.Tint(r0, new Color(2f, 0.5f, 0.07f));
                    }
                    // Rocks like horns, often two together.
                    Scatter(46, 3f, 0.8f, (p, a) => (p - middle).magnitude > CraterWide + 4f, (at, i) =>
                    {
                        float turn = R(0f, 360f), size = R(0.6f, 1.5f);
                        for (int k = 0; k < 1 + i % 2; k++)
                        {
                            var p = at + Quaternion.Euler(0f, turn, 0f) * Vector3.right * (k == 0 ? 0.9f : -0.9f) * size * (i % 2);
                            p.y = Height(p.x, p.z) - 0.5f;
                            Put(p, "rock", MeshKit.Cached("horn rock", b => StrangerHuts.Tube(b, 26, 18, t => new Vector3(1.5f * t * t - 0.9f * t * t * t, 4.6f * t, 0f), t => 0.62f * Mathf.Pow(1f - t, 0.75f) + 0.02f)), Color.Lerp(Land.rock, Land.cliff[1], R(0f, 0.7f)), size, turn + k * 180f);
                            Block(p, 0.6f * size, 4f * size);
                        }
                    });
                    // Six-sided pillars, side by side.
                    Scatter(34, 3.4f, 0.8f, (p, a) => (p - middle).magnitude > CraterWide + 4f, (at, i) =>
                    {
                        int w = i % 4;
                        float size = R(0.8f, 1.35f);
                        Put(at + Vector3.down * 0.5f, "rock", MeshKit.Cached("pillars" + w, b =>
                        {
                            for (int k = 0; k < 9; k++)
                            {
                                float a = (k - 1) * Mathf.PI / 4f, r = k == 0 ? 0f : k % 2 == 0 ? 0.98f : 0.86f, high = (k == 0 ? 3.2f : 1f + 2f * Mathf.Abs(Mathf.Sin(k * 2.1f + w * 1.7f)));
                                MeshKit.Cone(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), new Vector3(-90f, 0f, 0f), Vector3.one), 6, 0.47f, high, 0.44f);
                                // (The edge at the top is worn.)
                                MeshKit.Cone(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * r, high, Mathf.Sin(a) * r), new Vector3(-90f, 0f, 0f), Vector3.one), 6, 0.44f, 0.07f, 0.35f);
                            }
                        }), Color.Lerp(Land.rock, Color.black, R(0f, 0.25f)), size, R(0f, 360f));
                        Block(at, 1.4f * size, 2.4f * size);
                    });
                    // Small holes with smoke and a glow.
                    Scatter(9, 4f, 0.9f, (p, a) => (p - middle).magnitude > CraterWide + 12f, (at, i) =>
                    {
                        Put(at + Vector3.down * 0.2f, "rock", MeshKit.Cached("vent", b => MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(-90f, 0f, 0f), Vector3.one), 24, 1.5f, 1.1f, 0.5f)), Land.rock, 1f, R(0f, 360f));
                        var glow = Instantiate(lava.gameObject, transform).transform;
                        glow.name = "vent glow";
                        glow.position = at + Vector3.up * 0.72f;
                        glow.localScale = new Vector3(0.045f, 0.7f, 0.045f);
                        CellAssets.Tint(glow.GetComponent<Renderer>(), new Color(2.4f, 0.75f, 0.12f));
                        Block(at, 1.2f, 1f);
                        vents.Add(at + Vector3.up);
                    });
                    break;
                case LandKind.Best:
                    // Slender arches of pale stone.
                    Scatter(20, 5f, 0.88f, (p, a) => true, (at, i) =>
                    {
                        float turn = R(0f, 360f), size = R(0.8f, 1.5f);
                        int w = i % 3;
                        float reach = 2.5f - 0.35f * w, top = 4.2f + 0.9f * w;
                        Put(at + Vector3.down * 0.7f, "rock", MeshKit.Cached("arch" + w, b => StrangerHuts.Tube(b, 44, 18, t => new Vector3(-Mathf.Cos(t * Mathf.PI) * reach, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 0.72f) * top, 0.25f * Mathf.Sin(t * 9f)), t => (0.2f + 0.34f * Mathf.Pow(Mathf.Abs(t * 2f - 1f), 1.6f)) * (1f + 0.09f * Mathf.Sin(t * 31f + w) + 0.06f * Mathf.Sin(t * 57f)))), Color.Lerp(Land.rock, Color.white, R(0f, 0.35f)), size, turn);
                        foreach (float s in new[] { -1f, 1f }) Block(at + Quaternion.Euler(0f, turn, 0f) * Vector3.right * (s * reach * size), 0.62f * size, 4f);
                    });
                    // Plants like the plumes on their heads.
                    Scatter(130, 1.2f, 0.8f, (p, a) => true, (at, i) =>
                    {
                        float turn = R(0f, 360f), size = R(0.7f, 1.5f);
                        Put(at, "tuft", MeshKit.Cached("plume stems", b => { for (int k = 0; k < 7; k++) { int n = k; StrangerHuts.Tube(b, 8, 5, t => Plume(n, t), t => 0.03f * (1f - 0.7f * t)); } }), Color.Lerp(Land.bark, Color.white, 0.2f), size, turn);
                        Put(at, "tuft", MeshKit.Cached("plume ends", b => { for (int k = 0; k < 7; k++) MeshKit.Sphere(b, Matrix4x4.TRS(Plume(k, 0.93f), Quaternion.LookRotation(Plume(k, 1f) - Plume(k, 0.85f)), new Vector3(0.13f, 0.05f, 0.34f)), 9, 6); }), i % 3 == 0 ? Land.leaves[0] : i % 3 == 1 ? Land.leaves[2] : Land.fruit[1], size, turn);
                        Block(at, 0.2f * size, 1f);
                    });
                    break;
            }
        }

        static Vector3 Plume(int k, float t)
        {
            float a = k * 0.9f, r = (0.12f + 0.75f * t * t) * (0.75f + 0.25f * Mathf.Sin(k * 2.3f));
            return new Vector3(Mathf.Cos(a) * r, (1.6f + 0.35f * Mathf.Sin(k * 1.7f)) * (t - 0.28f * t * t), Mathf.Sin(a) * r);
        }

        // ---------- Their trees ----------

        /// A crown for these trees, where the usual ones have round bunches.
        void OwnCrown(Transform root, int kind, float size, int seed, float trunkH, float wide, Color leaves)
        {
            Color Shade(int i) => Color.Lerp(leaves, i % 2 == 0 ? Color.white : Color.black, 0.09f * (i % 3));
            void Bunch(int i, Vector3 at, Vector3 big) { if (i > 0 && Land.kind != LandKind.Guns) Branch(root, Mathf.Min(trunkH * (0.62f + 0.05f * i), at.y - big.y), at, TrunkWide(kind, size) * 0.4f); var b = Piece(root, "leaves", LeafBlob((seed + i) % 6), Shade(i)); b.localPosition = at; b.localScale = big; b.localRotation = Quaternion.Euler(0f, i * 77f, 0f); }
            Vector3 Out(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            switch (Land.kind)
            {
                case LandKind.Walls:
                    // Low, broad and close together.
                    Bunch(0, Vector3.up * (trunkH + wide * 0.18f), new Vector3(wide * 1.1f, wide * 0.55f, wide * 1.1f));
                    for (int i = 1; i < 5; i++) Bunch(i, Out(i * 1.571f + seed, wide * 0.72f, trunkH - wide * 0.04f), new Vector3(wide * 0.68f, wide * 0.42f, wide * 0.68f));
                    break;
                case LandKind.Guns:
                    // Three branches like horns, with a little fire at the end of each.
                    for (int i = 0; i < 3; i++)
                    {
                        var arm = Piece(root, "trunk", MeshKit.Cached("horn branch", b => StrangerHuts.Tube(b, 14, 12, t => new Vector3(1.05f * Mathf.Sin(t * 1.7f), t * 1.25f, 0f), t => 0.13f * (1f - 0.8f * t))), Land.bark);
                        arm.localPosition = Vector3.up * trunkH * 0.86f;
                        arm.localRotation = Quaternion.Euler(0f, i * 120f + seed * 13f, 0f);
                        arm.localScale = Vector3.one * wide * 1.25f;
                        Bunch(i, arm.localPosition + arm.localRotation * new Vector3(1.03f, 1.2f, 0f) * wide * 1.25f, new Vector3(0.55f, 1.05f, 0.55f) * wide);
                    }
                    break;
                default:
                    // Flat, wide leaves in layers, high up.
                    Bunch(0, Vector3.up * (trunkH + 0.15f * wide), new Vector3(wide * 1.45f, wide * 0.3f, wide * 1.45f));
                    Bunch(1, Vector3.up * (trunkH + 0.55f * wide), new Vector3(wide * 0.85f, wide * 0.24f, wide * 0.85f));
                    Bunch(2, Out(seed, wide * 0.35f, trunkH * 0.74f), new Vector3(wide * 0.72f, wide * 0.18f, wide * 0.72f));
                    break;
            }
        }
    }
}

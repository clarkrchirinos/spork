using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What makes a village a home: a landmark behind its first hut, something small beside the strangers' huts, and strings of
    /// flags and lanterns from hut to hut. It all stands on ground the huts take up already, or hangs above everybody's head.
    public class VillageTrim : MonoBehaviour
    {
        /// The longest string, how near the fire one may pass, and how far apart its flags are.
        public const float Longest = 21f, FromFire = 3.2f, FlagGap = 0.62f;
        static readonly Color Gold = new Color(1f, 0.74f, 0.24f), Cream = new Color(1f, 0.95f, 0.84f), Green = new Color(0.36f, 0.6f, 0.3f), Clay = new Color(0.8f, 0.45f, 0.3f), Rope = new Color(0.5f, 0.36f, 0.24f);
        static readonly Color LampDay = new Color(0.95f, 0.72f, 0.4f), LampNight = new Color(2.1f, 1.05f, 0.35f);

        class Line { public Village of; public Transform root; public Renderer lamps; public Vector3 along; public Quaternion rest; }
        class Mark { public Transform hut, model; }
        readonly List<Line> lines = new List<Line>();
        readonly List<Mark> marks = new List<Mark>();
        readonly Dictionary<Village, int> done = new Dictionary<Village, int>();
        static MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        TribeStageGame game;
        float clock, nextLook;

        public void Init(TribeStageGame g) => game = g;

        public int LinesOf(Village v) => lines.Count(l => l.of == v && l.root != null);
        public int MarksOf(Village v) => marks.Count(m => m.model != null && m.hut != null && m.hut.IsChildOf(v.transform) || m.model != null && v == game.home && game.home.buildings.Exists(b => b.model == m.hut));

        public void Step(float dt)
        {
            clock += dt;
            if (clock >= nextLook)
            {
                nextLook = clock + 1f;
                if (game.home != null) Look(game.home, TribeDress.Home, game.home.buildings.Where(b => b.kind == BuildingKind.Hut && b.Done).Select(b => b.model).ToList());
                foreach (var t in game.strangers.tribes) if (t.village != null) Look(t.village, t.entry.hut, t.Here ? t.models : new List<Transform>());
                foreach (var l in lines.FindAll(l => l.of == null)) Drop(l);
            }
            float night = game.day.Night;
            foreach (var l in lines)
            {
                if (l.root == null) continue;
                float own = l.root.position.x;
                l.root.rotation = Quaternion.AngleAxis(5f * Mathf.Sin(clock * 1.4f + own) + 3f * Mathf.Sin(clock * 3.3f + own), l.along) * l.rest;
                block ??= new MaterialPropertyBlock();
                block.SetColor(BaseColor, Color.Lerp(LampDay, LampNight * (1f + 0.08f * Mathf.Sin(clock * 6f + own)), night));
                l.lamps.SetPropertyBlock(block);
            }
        }

        void Drop(Line l)
        {
            if (l.root != null) CellAssets.Kill(l.root.gameObject);
            lines.Remove(l);
        }

        /// Has anything been built, broken or taken down? Then its strings are hung anew.
        void Look(Village v, int style, List<Transform> huts)
        {
            huts.RemoveAll(h => h == null);
            int now = 17;
            foreach (var h in huts) now = now * 31 + h.GetEntityId().GetHashCode();
            if (done.TryGetValue(v, out int was) && was == now) return;
            done[v] = now;
            foreach (var l in lines.FindAll(l => l.of == v)) Drop(l);
            marks.RemoveAll(m => m.hut == null || m.model == null);
            if (huts.Count == 0) return;
            if (!marks.Exists(m => huts.Contains(m.hut))) marks.Add(new Mark { hut = huts[0], model = Landmark(huts[0], style, v.Colour) });
            if (huts.Count < 2) return;
            // Round the fire, each to the next one.
            var ring = huts.OrderBy(h => Mathf.Atan2(h.position.z - v.at.z, h.position.x - v.at.x)).ToList();
            for (int i = 0; i < ring.Count; i++)
            {
                if (ring.Count == 2 && i == 1) break;
                Vector3 a = Top(ring[i], style), b = Top(ring[(i + 1) % ring.Count], style), d = b - a;
                d.y = 0f;
                if (d.magnitude > Longest) continue;
                float k = Mathf.Clamp01(Vector3.Dot(v.at - a, d) / d.sqrMagnitude);
                var near = Vector3.Lerp(a, b, k) - v.at;
                near.y = 0f;
                if (near.magnitude < FromFire) continue;
                Hang(v, a, b, v.Colour);
            }
        }

        /// Where the strings are tied to a hut.
        static Vector3 Top(Transform hut, int style) => hut.TransformPoint(style switch
        {
            0 => new Vector3(-0.6f, 2.5f, 0f),
            1 => new Vector3(-0.6f, 3.25f, 0.6f),
            2 => new Vector3(-0.6f, 2.5f, 1.2f),
            3 => new Vector3(-0.6f, 4.5f, 0f),
            _ => new Vector3(-0.7f, 4.1f, 0f),
        });

        void Hang(Village v, Vector3 a, Vector3 b, Color colour)
        {
            var root = new GameObject("flags").transform;
            root.SetParent(transform, false);
            root.position = a;
            var to = b - a;
            float far = to.magnitude, sag = far * 0.07f;
            Vector3 At(float t) => to * t + Vector3.down * sag * 4f * t * (1f - t);
            var side = Vector3.Cross(Vector3.up, to).normalized;
            int flags = Mathf.Max(3, Mathf.RoundToInt(far / FlagGap));
            // (Not cached: every string is as long as it has to be.)
            Transform Part(string name, Color c, System.Action<MeshKit.Builder> build, Material mat = null)
            {
                var kit = new MeshKit.Builder();
                build(kit);
                var mesh = kit.Build(name);
                Village.Piece(root, name, mesh, mat != null ? mat : CellAssets.part, c);
                var t = root.GetChild(root.childCount - 1);
                t.gameObject.AddComponent<OwnMesh>().mesh = mesh;
                return t;
            }
            Part("cord", Rope, m => StrangerHuts.Bent(m, 20, 0.022f, At));
            void Flags(MeshKit.Builder m, int which)
            {
                for (int i = 0; i < flags; i++)
                {
                    // (Every fifth place is a lantern's.)
                    if (i % 5 == 2 || (i % 5 == 0 || i % 5 == 3 ? 0 : 1) != which) continue;
                    Vector3 p = At((i + 0.18f) / flags), q = At((i + 0.82f) / flags), mid = (p + q) * 0.5f;
                    // Rounded below, and a little hollow in the wind.
                    StrangerHuts.Sheet(m, 6, 3, (x, y) => Vector3.Lerp(p, q, x) + Vector3.down * 0.44f * y * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x * 2f - 1f), 2.4f))) + side * 0.09f * Mathf.Sin(y * 2f + i));
                }
            }
            Part("cloth", colour, m => Flags(m, 0));
            Part("bands", Cream, m => Flags(m, 1));
            var lamps = Part("lanterns", LampDay, m =>
            {
                for (int i = 2; i < flags; i += 5) MeshKit.Sphere(m, MeshKit.TRS(At((i + 0.5f) / flags) + Vector3.down * 0.27f, Vector3.zero, new Vector3(0.15f, 0.19f, 0.15f)), 10, 8);
            }, CellAssets.glow);
            Part("frame", Rope, m =>
            {
                for (int i = 2; i < flags; i += 5)
                    foreach (float y in new[] { -0.09f, -0.45f }) MeshKit.Cone(m, Matrix4x4.Translate(At((i + 0.5f) / flags)) * StrangerHuts.Up(0f, y - 0.02f, 0f), 10, 0.09f, 0.05f, 0.09f);
            });
            lines.Add(new Line { of = v, root = root, lamps = lamps.GetComponent<Renderer>(), along = to.normalized, rest = Quaternion.identity });
        }

        /// Takes a mesh along that is nobody else's.
        class OwnMesh : MonoBehaviour
        {
            public Mesh mesh;
            void OnDestroy() { if (mesh != null) CellAssets.Kill(mesh); }
        }

        /// What everybody knows the village by: tall enough to be seen over the roof.
        public static Transform Landmark(Transform hut, int style, Color colour)
        {
            var root = new GameObject("landmark").transform;
            root.SetParent(hut, false);
            root.localPosition = style == TribeDress.Home ? new Vector3(1.55f, 0f, -2.25f) : new Vector3(1.5f, 0f, -2.2f);
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("landmark " + style + " " + name, build), CellAssets.part, c);
            void Spiral(MeshKit.Builder m, Vector3 at, float big, float thick) =>
                StrangerHuts.Bent(m, 34, thick, t => { float w = -Mathf.PI * 0.5f + (1f - t) * 13f; return at + new Vector3(Mathf.Cos(w), Mathf.Sin(w), 0f) * Mathf.Lerp(0.04f, big, t); });
            switch (style)
            {
                case 0:
                {
                    // A giant flower in a clay pot.
                    Vector3 Stalk(float t) => new Vector3(0.32f * Mathf.Sin(t * 4f), 0.5f + 3.5f * t, 0.25f * t * t);
                    Piece("jars", Clay, m => { MeshKit.Cone(m, StrangerHuts.Up(0f, -0.25f, 0f), 16, 0.36f, 0.75f, 0.52f); MeshKit.Cone(m, StrangerHuts.Up(0f, 0.45f, 0f), 16, 0.58f, 0.14f, 0.58f); });
                    Piece("stem", Green, m =>
                    {
                        StrangerHuts.Bent(m, 16, 0.075f, Stalk);
                        for (int i = 0; i < 4; i++)
                        {
                            var p = Stalk(0.12f + i * 0.17f);
                            var turn = Quaternion.Euler(0f, i * 137f, 0f);
                            StrangerHuts.Sheet(m, 4, 8, (u, v) => p + turn * new Vector3((u * 2f - 1f) * 0.24f * Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.7f)), 0.5f * v - 0.62f * v * v + 0.05f * Mathf.Abs(u * 2f - 1f), v * 0.95f));
                        }
                    });
                    var head = Matrix4x4.TRS(Stalk(1f), Quaternion.Euler(52f, 0f, 0f), Vector3.one);
                    void Petals(MeshKit.Builder m, int n, float turn, float length, float up)
                    {
                        for (int i = 0; i < n; i++)
                        {
                            var to = head * Matrix4x4.Rotate(Quaternion.Euler(0f, i * 360f / n + turn, 0f));
                            StrangerHuts.Sheet(m, 4, 8, (u, v) => to.MultiplyPoint3x4(new Vector3((u * 2f - 1f) * length * 0.34f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.08f, 1f, v))), 0.65f), up + 0.32f * v * v * length - 0.05f * Mathf.Abs(u * 2f - 1f), v * length)));
                        }
                    }
                    Piece("petals", colour, m => Petals(m, 9, 0f, 1.05f, 0f));
                    Piece("young petals", Color.Lerp(colour, Cream, 0.5f), m => Petals(m, 7, 20f, 0.62f, 0.07f));
                    Piece("gold", Gold, m =>
                    {
                        for (int i = 0; i < 26; i++) { float a = i * 2.39996f, r = 0.055f * Mathf.Sqrt(i + 0.3f); MeshKit.Sphere(m, head * MeshKit.TRS(new Vector3(Mathf.Cos(a) * r, 0.17f - r * r * 0.5f, Mathf.Sin(a) * r), Vector3.zero, Vector3.one * 0.06f), 8, 6); }
                    });
                    break;
                }
                case 1:
                {
                    // Two great horns that lean together, and a pointed cloth between them.
                    Vector3 Horn(float side, float t) => new Vector3(side * (0.28f + 0.75f * Mathf.Sin(t * Mathf.PI * 0.86f)), -0.3f + 4.7f * t, 0.2f * Mathf.Sin(t * 3f));
                    Piece("horns", StrangerHuts.Horn, m => { foreach (float side in new[] { -1f, 1f }) StrangerHuts.Tube(m, 18, 11, t => Horn(side, t), t => Mathf.Lerp(0.2f, 0.02f, Mathf.Pow(t, 1.4f))); });
                    Piece("bands", colour, m => { foreach (float side in new[] { -1f, 1f }) foreach (float from in new[] { 0.3f, 0.7f }) StrangerHuts.Tube(m, 3, 11, t => Horn(side, from + t * 0.06f), t => Mathf.Lerp(0.2f, 0.02f, Mathf.Pow(from, 1.4f)) + 0.03f); });
                    Piece("cord", Rope, m => { foreach (float at in new[] { 0.42f, 0.76f }) StrangerHuts.Bent(m, 8, 0.035f, t => Vector3.Lerp(Horn(-1f, at), Horn(1f, at), t) + Vector3.down * 0.1f * Mathf.Sin(t * Mathf.PI)); });
                    Vector3 Cloth(float u, float v) => Vector3.Lerp(Horn(-1f, 0.755f), Horn(1f, 0.755f), Mathf.Lerp(0.14f, 0.86f, u)) + Vector3.down * (0.1f + v * (1.35f + 0.6f * (1f - Mathf.Abs(u * 2f - 1f)))) + Vector3.forward * 0.1f * Mathf.Sin(v * 4f + u * 2f);
                    Piece("cloth", colour, m => StrangerHuts.Sheet(m, 8, 8, Cloth));
                    Piece("painted band", Cream, m => { foreach (float off in new[] { 0.014f, -0.014f }) StrangerHuts.Sheet(m, 8, 1, (u, v) => Cloth(u, 0.68f + v * 0.12f) + Vector3.forward * off); });
                    break;
                }
                case 2:
                {
                    // Great stones balanced on each other, one of them painted, with a crystal on top that shines.
                    Piece("stones", new Color(0.62f, 0.62f, 0.68f), m =>
                    {
                        MeshKit.Sphere(m, MeshKit.TRS(new Vector3(0f, 0.42f, 0f), new Vector3(0f, 20f, 4f), new Vector3(0.78f, 0.66f, 0.7f)), 14, 9, 0.06f, 3);
                        MeshKit.Sphere(m, MeshKit.TRS(new Vector3(-0.03f, 2.42f, 0f), new Vector3(0f, 10f, 9f), new Vector3(0.66f, 0.26f, 0.58f)), 14, 8, 0.05f, 8);
                        MeshKit.Sphere(m, MeshKit.TRS(new Vector3(0.04f, 2.86f, 0f), new Vector3(0f, 60f, -5f), new Vector3(0.36f, 0.28f, 0.34f)), 12, 8, 0.05f, 6);
                        for (int i = 0; i < 6; i++) MeshKit.Sphere(m, MeshKit.TRS(StrangerHuts.Round(i * 1.05f, 0.85f, 0.03f), new Vector3(0f, i * 50f, 0f), new Vector3(0.2f, 0.14f, 0.17f)), 9, 6, 0.12f, i + 1);
                    });
                    Piece("stone", new Color(0.5f, 0.5f, 0.58f), m => MeshKit.Sphere(m, MeshKit.TRS(new Vector3(0.05f, 1.6f, 0f), new Vector3(0f, 45f, -6f), new Vector3(0.5f, 0.66f, 0.46f)), 14, 10, 0.04f, 5));
                    Piece("painted band", colour, m => { foreach (float y in new[] { 1.34f, 1.7f }) StrangerHuts.Bent(m, 22, 0.075f, t => new Vector3(0.05f, y, 0f) + StrangerHuts.Round(t * StrangerHuts.Whole, 0.5f * Mathf.Sqrt(1f - Mathf.Pow((y - 1.6f) / 0.68f, 2f)), 0.06f * Mathf.Sin(t * StrangerHuts.Whole))); });
                    Piece("crystals", TribeDress.Ice, m =>
                    {
                        MeshKit.Crystal(m, MeshKit.TRS(new Vector3(0.05f, 3.58f, 0f), new Vector3(5f, 20f, 8f), new Vector3(0.24f, 0.62f, 0.24f)));
                        MeshKit.Crystal(m, MeshKit.TRS(new Vector3(0.24f, 3.3f, 0.05f), new Vector3(0f, 50f, -32f), new Vector3(0.13f, 0.34f, 0.13f)));
                        MeshKit.Crystal(m, MeshKit.TRS(new Vector3(-0.16f, 3.28f, 0.06f), new Vector3(10f, 10f, 34f), new Vector3(0.12f, 0.3f, 0.12f)));
                    });
                    break;
                }
                case 3:
                {
                    // A crooked mast from the sea with a big shell on top, and rings of shells and floats that hang from it.
                    Vector3 Mast(float t) => new Vector3(0.2f * Mathf.Sin(t * 5f), -0.4f + 5.3f * t, 0.14f * Mathf.Sin(t * 3.4f));
                    Piece("mast", new Color(0.7f, 0.6f, 0.5f), m =>
                    {
                        StrangerHuts.Tube(m, 18, 10, Mast, t => Mathf.Lerp(0.15f, 0.08f, t));
                        foreach (float side in new[] { -1f, 1f }) StrangerHuts.Tube(m, 8, 8, t => Mast(0.5f + side * 0.12f) + new Vector3(side * 0.62f * t, 0.45f * t * t, 0f), t => Mathf.Lerp(0.08f, 0.03f, t));
                    });
                    const float ringY = 3.55f;
                    Piece("trim", colour, m =>
                    {
                        StrangerHuts.Bent(m, 26, 0.07f, t => StrangerHuts.Round(t * StrangerHuts.Whole, 0.72f, ringY));
                        for (int i = 0; i < 4; i++) StrangerHuts.Stick(m, StrangerHuts.Round(i * Mathf.PI * 0.5f, 0.72f, ringY), Mast(0.83f), 0.022f, 0.022f);
                        for (int i = 0; i < 9; i++) StrangerHuts.Stick(m, StrangerHuts.Round(i * 0.698f, 0.72f, ringY), StrangerHuts.Round(i * 0.698f, 0.72f, ringY - 0.75f - 0.25f * (i % 3)), 0.016f, 0.016f);
                    });
                    Piece("floats", colour, m => { for (int i = 0; i < 9; i++) MeshKit.Sphere(m, Matrix4x4.TRS(StrangerHuts.Round(i * 0.698f, 0.72f, ringY - 0.85f - 0.25f * (i % 3)), Quaternion.identity, new Vector3(0.11f, 0.14f, 0.11f)), 10, 7); });
                    Piece("beads", Cream, m => { for (int i = 0; i < 9; i++) for (int k = 0; k < 2; k++) MeshKit.Sphere(m, Matrix4x4.TRS(StrangerHuts.Round(i * 0.698f, 0.72f, ringY - 0.25f - 0.25f * k), Quaternion.identity, Vector3.one * 0.06f), 8, 6); });
                    // A snail of the sea: a coil that gets thicker towards its mouth.
                    Piece("shells", new Color(1f, 0.82f, 0.74f), m => StrangerHuts.Tube(m, 40, 12, t => { float w = t * 15f; return Mast(1f) + new Vector3(0f, 0.42f, 0f) + new Vector3(Mathf.Cos(w), Mathf.Sin(w), 0f) * Mathf.Lerp(0.02f, 0.44f, t * t) + Vector3.forward * 0.3f * (1f - t); }, t => Mathf.Lerp(0.03f, 0.2f, t * t)));
                    break;
                }
                default:
                {
                    // Yours: a tall pole with a golden spiral, and a long cloth that waves from it.
                    Piece("pole", StrangerHuts.Pole, m => { StrangerHuts.Stick(m, new Vector3(0f, -0.4f, 0f), new Vector3(0f, 5.1f, 0f), 0.12f, 0.08f); StrangerHuts.Stick(m, new Vector3(-0.1f, 4.85f, 0f), new Vector3(1.15f, 4.85f, 0f), 0.06f, 0.045f); });
                    Piece("gold", Gold, m => { Spiral(m, new Vector3(0f, 5.65f, 0f), 0.5f, 0.06f); MeshKit.Sphere(m, MeshKit.TRS(new Vector3(1.18f, 4.85f, 0f), Vector3.zero, Vector3.one * 0.1f), 10, 7); });
                    Vector3 Cloth(float u, float v) => new Vector3(Mathf.Lerp(0.14f, 1.06f, u), 4.82f - v * (2.35f - 0.4f * Mathf.Abs(u * 2f - 1f)), 0.13f * Mathf.Sin(v * 5f + u * 1.5f) * v);
                    Piece("cloth", colour, m => StrangerHuts.Sheet(m, 8, 14, Cloth));
                    Piece("painted band", Cream, m => { foreach (float off in new[] { 0.014f, -0.014f }) foreach (float at in new[] { 0.12f, 0.8f }) StrangerHuts.Sheet(m, 8, 2, (u, v) => Cloth(u, at + v * 0.05f) + Vector3.forward * off); });
                    break;
                }
            }
            return root;
        }

        /// Something small in front of a strangers' hut, on the side of its shed.
        public static void Yard(Transform root, int shape, Color colour)
        {
            Matrix4x4 at = Matrix4x4.Translate(new Vector3(2.35f, 0f, 2.05f));
            Vector3 P(float x, float y, float z) => at.MultiplyPoint3x4(new Vector3(x, y, z));
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("yard " + shape + " " + name, build), CellAssets.part, c);
            switch (shape)
            {
                case 0:
                    // Pots with young plants.
                    Piece("jars", Clay, m => { foreach (var (x, z, s) in new[] { (0f, 0f, 1f), (0.5f, -0.2f, 0.72f) }) { MeshKit.Cone(m, at * Matrix4x4.Translate(new Vector3(x, 0f, z)) * StrangerHuts.Up(0f, -0.1f, 0f), 14, 0.2f * s, 0.5f * s, 0.3f * s); MeshKit.Cone(m, at * Matrix4x4.Translate(new Vector3(x, 0f, z)) * StrangerHuts.Up(0f, 0.36f * s, 0f), 14, 0.33f * s, 0.08f, 0.33f * s); } });
                    Piece("low leaves", Green, m =>
                    {
                        foreach (var (x, z, s) in new[] { (0f, 0f, 1f), (0.5f, -0.2f, 0.72f) })
                            for (int i = 0; i < 7; i++)
                            {
                                var turn = Quaternion.Euler(0f, i * 51f + x * 90f, 0f);
                                StrangerHuts.Sheet(m, 2, 5, (u, v) => P(x, 0.4f * s, z) + turn * new Vector3((u * 2f - 1f) * 0.09f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.15f, 1f, v)), 0.75f * v - 0.45f * v * v, 0.42f * v * v + 0.05f) * s);
                            }
                    });
                    break;
                case 1:
                    // Spears that lean together, tied with a cloth.
                    Piece("spears", StrangerHuts.Pole, m => { for (int i = 0; i < 4; i++) StrangerHuts.Stick(m, P(Mathf.Cos(i * 1.57f) * 0.42f, -0.2f, Mathf.Sin(i * 1.57f) * 0.42f), P(-Mathf.Cos(i * 1.57f) * 0.2f, 2f, -Mathf.Sin(i * 1.57f) * 0.2f), 0.045f, 0.035f); });
                    Piece("spear points", new Color(0.75f, 0.76f, 0.82f), m => { for (int i = 0; i < 4; i++) { Vector3 foot = P(Mathf.Cos(i * 1.57f) * 0.42f, -0.2f, Mathf.Sin(i * 1.57f) * 0.42f), top = P(-Mathf.Cos(i * 1.57f) * 0.2f, 2f, -Mathf.Sin(i * 1.57f) * 0.2f); MeshKit.Cone(m, Matrix4x4.TRS(top, Quaternion.LookRotation(top - foot), Vector3.one), 7, 0.085f, 0.34f); } });
                    Piece("cloth", colour, m => MeshKit.Cone(m, at * StrangerHuts.Up(0f, 1.2f, 0f), 12, 0.13f, 0.26f, 0.13f));
                    break;
                case 2:
                    // A crystal grows between stones.
                    Piece("stones", new Color(0.6f, 0.6f, 0.66f), m => { for (int i = 0; i < 5; i++) MeshKit.Sphere(m, at * MeshKit.TRS(StrangerHuts.Round(i * 1.257f, 0.3f, 0.08f), new Vector3(0f, i * 40f, 0f), new Vector3(0.24f, 0.2f, 0.2f)), 9, 6, 0.1f, i + 2); });
                    Piece("crystals", TribeDress.Ice, m => { MeshKit.Crystal(m, at * MeshKit.TRS(new Vector3(0f, 0.5f, 0f), new Vector3(4f, 15f, 6f), new Vector3(0.17f, 0.5f, 0.17f))); MeshKit.Crystal(m, at * MeshKit.TRS(new Vector3(0.17f, 0.32f, 0.1f), new Vector3(20f, 0f, -28f), new Vector3(0.1f, 0.3f, 0.1f))); });
                    break;
                default:
                    // Two sticks in the sand with fish drying between them (or slices of fruit, if yours eat only plants).
                    Piece("sticks", StrangerHuts.Pole, m => { foreach (float x in new[] { -0.6f, 0.6f }) StrangerHuts.Stick(m, P(x, -0.3f, 0f), P(x * 0.95f, 1.3f, 0f), 0.05f, 0.04f); StrangerHuts.Stick(m, P(-0.75f, 1.22f, 0f), P(0.75f, 1.22f, 0f), 0.03f, 0.03f); });
                    if (!TribeDiet.Meat) Piece("drying fruit", JobWear.GoodColor(Good.Fruit), m => { for (int i = -2; i <= 2; i++) MeshKit.Sphere(m, at * MeshKit.TRS(new Vector3(i * 0.24f, 1.06f, 0f), new Vector3(0f, i * 25f, 0f), new Vector3(0.1f, 0.12f, 0.045f)), 10, 8); });
                    else Piece("fruit", new Color(1f, 0.6f, 0.25f), m => { for (int i = -1; i <= 1; i++) { MeshKit.Sphere(m, at * MeshKit.TRS(new Vector3(i * 0.34f, 0.92f, 0f), new Vector3(0f, i * 20f, 0f), new Vector3(0.1f, 0.2f, 0.05f)), 10, 8); MeshKit.Cone(m, at * MeshKit.TRS(new Vector3(i * 0.34f, 1.06f, 0f), new Vector3(-90f, 0f, 0f), new Vector3(1f, 0.4f, 1f)), 7, 0.03f, 0.14f, 0.1f); } });
                    break;
            }
        }
    }
}

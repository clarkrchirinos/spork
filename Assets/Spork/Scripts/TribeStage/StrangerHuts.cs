using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// The moving bits of a hut: its door glows at night, and what hangs from its roof blows in the wind.
    public class HutLife : MonoBehaviour
    {
        public Renderer door;
        /// What the door (or lamp) looks like by day, and a light that goes on at night, if it has one.
        public Color dark = DoorDay;
        public Light lamp;
        public readonly List<Transform> dangles = new List<Transform>();
        /// The flames of the torches by the door, which burn at night.
        public readonly List<Transform> torches = new List<Transform>();
        public static readonly Color DoorDay = new Color(0.07f, 0.05f, 0.05f), DoorNight = new Color(1.4f, 0.56f, 0.12f);
        static MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public Color DoorNow { get; private set; }

        public void Set(float night, float clock)
        {
            // (Every hut flickers in its own time.)
            float own = transform.position.x * 1.7f + transform.position.z * 2.3f;
            var c = Color.Lerp(dark, DoorNight * (1f + 0.12f * Mathf.Sin(clock * 5.3f + own) + 0.07f * Mathf.Sin(clock * 11.9f + own)), night);
            if (door != null && c != DoorNow)
            {
                DoorNow = c;
                block ??= new MaterialPropertyBlock();
                block.SetColor(BaseColor, c);
                door.SetPropertyBlock(block);
            }
            if (lamp != null)
            {
                lamp.enabled = night > 0.02f;
                lamp.intensity = 9f * night * (1f + 0.08f * Mathf.Sin(clock * 7.1f + own));
            }
            foreach (var t in torches) Firelight.Flicker(t, clock + own, night * 0.36f);
            for (int i = 0; i < dangles.Count; i++)
            {
                // Gusts that come and go, all from the same side.
                float gust = 0.55f + 0.45f * Mathf.Sin(clock * 0.7f + own);
                dangles[i].rotation = Quaternion.Euler(gust * (14f + 16f * Mathf.Sin(clock * 3.1f + i * 0.9f)), 0f, gust * (9f + 12f * Mathf.Sin(clock * 2.3f + i * 1.3f))) * Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            }
        }
    }

    /// The huts and the raft, after the designer's drawings (Art/Tribe/*Rough.png): your own, the four shapes of the strangers'
    /// (see TribeLibrary.Huts), and the raft, which is the same for everybody. All have parts in their tribe's colour. Doors look
    /// along z.
    public static class StrangerHuts
    {
        public const float Radius = 2.9f;
        /// Every hut has a shed at its side (x > 0). The middle of the two together is this far from the middle of the hut.
        internal const float Aside = 0.6f, HomeAside = 0.7f;
        static void Middle(Transform root, float aside) { foreach (Transform t in root) t.localPosition += Vector3.left * aside; }

        /// Where the goods lie under the shed of your hut: four next to each other, two deep. (Seen from the hut.)
        public static Vector3 HomeShed(int i) => new Vector3((i < 4 ? 3.08f : 2.4f) - HomeAside, 0f, (i % 4 - 1.5f) * 0.72f);
        public static readonly Vector3 HomeShedMiddle = new Vector3(2.75f - HomeAside, 0f, 0f);
        internal static readonly Color Log = new Color(0.41f, 0.27f, 0.18f), Pole = new Color(0.55f, 0.36f, 0.21f), Tan = new Color(0.78f, 0.6f, 0.36f), Hide = new Color(0.93f, 0.85f, 0.66f),
            Horn = new Color(0.5f, 0.52f, 0.58f), Plank = new Color(0.66f, 0.47f, 0.33f), Reed = new Color(0.72f, 0.56f, 0.34f);

        internal static Matrix4x4 Up(float x, float y, float z, float lean = 0f, float turn = 0f) => MeshKit.TRS(new Vector3(x, y, z), new Vector3(-90f + lean, turn, 0f), Vector3.one);
        /// A stick from one place to another, and a bent one through many places.
        internal static void Stick(MeshKit.Builder b, Vector3 from, Vector3 to, float r0, float r1) => MeshKit.Cone(b, Matrix4x4.TRS(from, Quaternion.LookRotation(to - from), Vector3.one), 6, r0, (to - from).magnitude, r1);
        internal static void Bent(MeshKit.Builder b, int n, float r, System.Func<float, Vector3> at) => Tube(b, n, 9, at, t => r);

        /// The same, round and smooth, and as thick as you like at each place.
        internal static void Tube(MeshKit.Builder b, int n, int sides, System.Func<float, Vector3> at, System.Func<float, float> thick)
        {
            var mid = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) mid[i] = at(i / (float)n);
            bool closed = (mid[0] - mid[n]).sqrMagnitude < 1e-6f;
            Vector3 Way(int i) => (closed && (i == 0 || i == n) ? mid[1] - mid[n - 1] : mid[Mathf.Min(n, i + 1)] - mid[Mathf.Max(0, i - 1)]).normalized;
            var way = Way(0);
            var side = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var ring = new Vector3[n + 1, sides];
            for (int i = 0; i <= n; i++)
            {
                // (The ring goes along with every bend, without twisting.)
                var next = Way(i);
                side = Vector3.ProjectOnPlane(Quaternion.FromToRotation(way, next) * side, next).normalized;
                way = next;
                var up = Vector3.Cross(way, side);
                float r = thick(i / (float)n);
                for (int k = 0; k < sides; k++) { float a = k * Whole / sides; ring[i, k] = mid[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r; }
            }
            if (closed) for (int k = 0; k < sides; k++) ring[n, k] = ring[0, k];
            for (int i = 0; i < n; i++)
            {
                b.Grain = (mid[i + 1] - mid[i]).normalized;
                var inside = (mid[i] + mid[i + 1]) * 0.5f;
                for (int k = 0; k < sides; k++)
                {
                    int l = (k + 1) % sides;
                    b.TriOut(ring[i, k], ring[i, l], ring[i + 1, k], inside);
                    b.TriOut(ring[i, l], ring[i + 1, l], ring[i + 1, k], inside);
                    if (closed) continue;
                    if (i == 0) b.TriOut(ring[0, k], ring[0, l], mid[0], inside);
                    if (i == n - 1) b.TriOut(ring[n, k], ring[n, l], mid[n], inside);
                }
            }
            b.Grain = Vector3.zero;
        }

        /// A wall that bends: a sheet through rows of points, seen from both sides.
        internal static void Sheet(MeshKit.Builder b, int n, int k, System.Func<float, float, Vector3> at)
        {
            for (int i = 0; i < n; i++)
                for (int j = 0; j < k; j++)
                {
                    Vector3 p = at(i / (float)n, j / (float)k), q = at((i + 1f) / n, j / (float)k), r = at(i / (float)n, (j + 1f) / k), s = at((i + 1f) / n, (j + 1f) / k);
                    b.Tri(p, q, r); b.Tri(r, q, s); b.Tri(p, r, q); b.Tri(r, s, q);
                }
        }

        internal static Vector3 Round(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        internal const float Front = Mathf.PI * 0.5f, Whole = Mathf.PI * 2f;

        /// The way in: black by day, and it glows at night.
        /// torchX, torchZ: where its torches stand, to the side and in front.
        internal static void Door(Transform root, string key, System.Action<MeshKit.Builder> build, float torchX = 1.18f, float torchZ = 2.42f)
        {
            var way = MeshKit.Cached(key + " door", build);
            Village.Piece(root, "door", way, Inside(way), HutLife.DoorDay);
            var life = root.gameObject.AddComponent<HutLife>();
            life.door = root.GetChild(root.childCount - 1).GetComponent<Renderer>();
            Torches(root, life, torchX, torchZ);
            life.Set(0f, 0f);
        }

        static readonly Dictionary<Mesh, Material> rooms = new Dictionary<Mesh, Material>();
        static readonly int Room = Shader.PropertyToID("_Room");
        /// A room to look into behind this door (see Doorway.shader).
        static Material Inside(Mesh door)
        {
            if (rooms.TryGetValue(door, out var m) && m != null) return m;
            m = new Material(Sea.Look("Doorway")) { name = "inside " + door.name, hideFlags = HideFlags.DontSave };
            m.SetVector(Room, new Vector4(Mathf.Max(0f, door.bounds.min.y), door.bounds.max.z, 2.6f, 1.5f));
            return rooms[door] = m;
        }

        /// How high a torch is.
        public const float TorchTop = 1.62f;

        /// A torch on each side of the way in: a pole with a bundle of reeds tied to it.
        static void Torches(Transform root, HutLife life, float x, float z)
        {
            string key = "torches " + x + " " + z;
            void Both(System.Action<Vector3> one) { one(new Vector3(-x, 0f, z)); one(new Vector3(x, 0f, z)); }
            Village.Piece(root, "torch poles", MeshKit.Cached(key + " poles", b => Both(p => Stick(b, p + Vector3.down * 0.4f, p + Vector3.up * (TorchTop - 0.1f), 0.065f, 0.05f))), CellAssets.part, Log);
            Village.Piece(root, "torch reeds", MeshKit.Cached(key + " reeds", b => Both(p =>
            {
                MeshKit.Cone(b, Up(p.x, TorchTop - 0.34f, p.z), 9, 0.07f, 0.34f, 0.15f);
                MeshKit.Cone(b, Up(p.x, TorchTop - 0.25f, p.z), 9, 0.125f, 0.07f, 0.135f);
            })), CellAssets.part, DarkThatch);
            Both(p =>
            {
                var f = Firelight.Flames(root);
                f.localPosition = p + Vector3.up * (TorchTop - 0.06f);
                life.torches.Add(f);
            });
        }

        /// A skirt of reeds, as thatched roofs are made of: ragged below, tucked in above. Several of them, one over the other, make
        /// a roof. (at: a place on the roof from how far round, how far up, and how far off it.)
        internal static void Reeds(MeshKit.Builder b, int n, float from, float to, System.Func<float, float, float, Vector3> at)
        {
            Sheet(b, n, 2, (u, v) =>
            {
                int i = Mathf.RoundToInt(u * n) % n;
                float ragged = (i % 2 == 0 ? 0.03f : 0f) + 0.02f * Mathf.Sin(i * 2.4f);
                return at(u, Mathf.Lerp(from + ragged, to, v), Mathf.Lerp(0.15f, 0.02f, v));
            });
        }

        internal static readonly Color Thatch = new Color(0.74f, 0.58f, 0.36f), DarkThatch = new Color(0.62f, 0.46f, 0.28f);

        /// Your own: a wall of logs with hides behind, under a wide, round roof of reeds. One layer of them is dyed in your colour.
        public static void HomeHut(Transform root, Color colour)
        {
            const string key = "home hut";
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached(key + " " + name, build), CellAssets.part, c);
            float Wide(float t) => Mathf.Lerp(2.5f, 0.2f, t) + 0.3f * Mathf.Sin(Mathf.PI * t);
            Vector3 Roof(float a, float t, float off) => Round(a, Wide(t) + off, 1.62f + 2.05f * t + off * 0.6f);
            Piece("wall", Hide, b => Sheet(b, 16, 1, (u, v) => Round(u * Whole, 1.78f, Mathf.Lerp(-0.4f, 2f, v))));
            Piece("logs", Log, b =>
            {
                for (int i = 0; i < 14; i++)
                {
                    float a = Front + (i + 0.5f) * Whole / 14f;
                    if (i == 0 || i == 13) a = Front + (i == 0 ? 0.4f : -0.4f);
                    Stick(b, Round(a, 1.92f, -0.4f), Round(a, 1.86f, 1.95f), 0.13f, 0.11f);
                }
                Bent(b, 16, 0.12f, t => Round(t * Whole, 1.92f, 1.85f));
                // The ends of the poles inside stick out at the top, a bit crooked.
                for (int i = 0; i < 4; i++) { float a = i * Whole / 4f + 0.5f; Stick(b, Round(a + Mathf.PI, 0.16f, 3.3f), Round(a, 0.34f, 4.35f + 0.12f * (i % 3)), 0.075f, 0.055f); }
            });
            void Layer(MeshKit.Builder b, float from, float to) => Reeds(b, 40, from, to, (u, t, off) => Roof(u * Whole, t, off));
            Piece("roof", Thatch, b => { Layer(b, 0f, 0.3f); Layer(b, 0.44f, 0.72f); });
            Piece("dark reeds", DarkThatch, b => Layer(b, 0.66f, 1f));
            Piece("dyed", colour, b => Layer(b, 0.22f, 0.5f));
            Piece("hem", Tan, b => { Bent(b, 12, 0.07f, t => Roof(t * Whole, 0.93f, 0.06f)); Bent(b, 12, 0.06f, t => Roof(t * Whole, 0.98f, 0.05f)); });
            Door(root, key, b => Sheet(b, 4, 4, (u, v) => Round(Front + (u * 2f - 1f) * Mathf.Lerp(0.31f, 0.14f, v * v), 1.84f, v * 1.68f)));
            // The shed leans on it: planks that slope down from under the roof, on logs.
            Vector3 Shed(float out_, float z) => new Vector3(Mathf.Lerp(1.95f, 3.75f, out_), Mathf.Lerp(1.82f, 1.22f, out_), z);
            Piece("shed planks", new Color(0.55f, 0.36f, 0.21f), b =>
            {
                for (int i = 0; i < 8; i++)
                {
                    float z = -1.4f + i * 0.4f, uneven = 0.04f * Mathf.Sin(i * 2.7f);
                    MeshKit.Cone(b, Matrix4x4.TRS(Shed(0f, z), Quaternion.LookRotation(Shed(1f + uneven, z) - Shed(0f, z)), new Vector3(1f, 0.32f, 1f)), 6, 0.225f, 1.9f + uneven, 0.225f);
                }
            });
            Piece("shed logs", Log, b =>
            {
                foreach (float z in new[] { -1.35f, 1.35f })
                {
                    Stick(b, new Vector3(3.58f, -0.45f, z), new Vector3(3.52f, 1.24f, z), 0.13f, 0.11f);
                    Stick(b, new Vector3(1.75f, -0.45f, z), new Vector3(1.8f, 1.78f, z), 0.12f, 0.1f);
                    Stick(b, Shed(-0.05f, z) + Vector3.down * 0.1f, Shed(0.97f, z) + Vector3.down * 0.1f, 0.075f, 0.075f);
                }
                Stick(b, new Vector3(3.54f, 1.17f, -1.55f), new Vector3(3.54f, 1.17f, 1.55f), 0.09f, 0.09f);
            });
            Middle(root, HomeAside);
        }

        /// Clay jars, in the shed of a hut where no goods lie.
        public static Transform Jars(Transform root)
        {
            var jars = new GameObject("jars").transform;
            jars.SetParent(root, false);
            Village.Piece(jars, "jars", MeshKit.Cached("shed jars", b =>
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = HomeShed(i < 3 ? i : i + 2) + Vector3.forward * (i % 2 * 0.12f);
                    float s = 0.85f + 0.12f * (i * 2 % 3);
                    MeshKit.Sphere(b, MeshKit.TRS(p + Vector3.up * 0.24f * s, Vector3.zero, new Vector3(0.24f, 0.27f, 0.24f) * s), 10, 7);
                    MeshKit.Cone(b, Up(p.x, 0.44f * s, p.z), 10, 0.13f * s, 0.12f * s, 0.17f * s);
                }
            }), CellAssets.part, new Color(0.76f, 0.42f, 0.28f));
            return jars;
        }

        /// The small hut of the thinking stone: a low round wall that is open in front, under a roof of reeds that rises to a high
        /// peak over the way in, so that the stone can be seen from above. A lamp hangs in it, and a golden swirl stands on top.
        public static void StoneHut(Transform root, Color colour)
        {
            const string key = "stone hut";
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached(key + " " + name, build), CellAssets.part, c);
            var gold = new Color(1f, 0.76f, 0.24f);
            // Round the back from one side of the way in (0) to the other (1).
            const float gap = 1.16f;
            float Turn(float u) => Front + gap + u * (Whole - 2f * gap);
            var peak = new Vector3(0f, 4.3f, 0.75f);
            Vector3 Roof(float u, float t, float off)
            {
                float a = Turn(u), front = Mathf.Pow(Mathf.Abs(u * 2f - 1f), 3f);
                var p = Vector3.Lerp(Round(a, 2.5f, 1.52f + 0.55f * front), peak, t);
                // (Round like the other huts' roofs, but straight at the way in.)
                p += Round(a, 0.3f, 0.12f) * (Mathf.Sin(t * Mathf.PI) * (1f - front));
                return p + Round(a, off, off * 0.6f);
            }
            void Swirl(MeshKit.Builder b, float size, float thick, System.Func<float, float, Vector3> at)
            {
                Vector3 On(float t) { float a = t * 13f - 1.57f, r = size * (1f - t * 0.88f); return at(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }
                Bent(b, 34, thick, On);
            }

            Piece("floor", Color.Lerp(Island.RockColor, Color.white, 0.18f), b =>
            {
                MeshKit.Cone(b, Up(0f, -0.35f, 0f), 16, 2.05f, 0.47f, 1.98f);
                for (int i = 0; i < 9; i++) { float a = (i * 40f + 20f) * Mathf.Deg2Rad; MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 1.5f, 0.12f, Mathf.Sin(a) * 1.5f), new Vector3(0f, i * 40f, 0f), new Vector3(0.48f, 0.06f, 0.4f)), 8, 4, 0.1f, i + 1); }
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0f, 2.15f), Vector3.zero, new Vector3(0.8f, 0.11f, 0.42f)), 9, 4, 0.08f, 3);
                // A row of round stones along the foot of the wall.
                for (int i = 0; i < 17; i++) MeshKit.Sphere(b, MeshKit.TRS(Round(Turn((i + 0.5f) / 17f), 2.08f, 0.12f), new Vector3(0f, i * 53f, 0f), new Vector3(0.3f, 0.24f + 0.05f * (i % 3), 0.27f)), 7, 5, 0.12f, i + 20);
            });
            Piece("rock", new Color(0.52f, 0.5f, 0.66f), b =>
            {
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.95f, 0.6f, 0.75f)), 11, 7, 0.1f, 5);
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.76f, 0f), new Vector3(-90f, 0f, 0f), new Vector3(1f, 0.82f, 1f)), 11, 0.9f, 0.34f, 1.08f);
            });
            Piece("hollows", new Color(0.3f, 0.28f, 0.42f), b =>
            {
                foreach (float x in new[] { -0.48f, 0.48f }) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x, ThinkingStone.Top - 0.01f, 0f), Vector3.zero, new Vector3(0.38f, 0.035f, 0.38f)), 14, 4);
            });
            Piece("wall", Hide, b => Sheet(b, 16, 2, (u, v) => Round(Turn(u), 1.93f, Mathf.Lerp(-0.2f, 2.12f, v))));
            Piece("logs", Log, b =>
            {
                for (int i = 0; i <= 8; i++) { float a = Turn(i / 8f); bool side = i == 0 || i == 8; Stick(b, Round(a, 2.02f, -0.4f), Round(a, 2.02f, side ? 2.36f : 2f), side ? 0.16f : 0.11f, side ? 0.13f : 0.1f); }
                // The bent poles that hold up the peak, and three more under the cloth.
                foreach (float u in new[] { 0f, 1f }) Bent(b, 9, 0.1f, t => Roof(u, t, 0.01f));
                foreach (float u in new[] { 0.25f, 0.5f, 0.75f }) Bent(b, 14, 0.05f, t => Roof(u, 0.03f + t * 0.95f, 0f) + Vector3.down * 0.17f);
                Stick(b, peak + new Vector3(0f, -0.2f, 0f), peak + new Vector3(0f, 0.42f, 0f), 0.11f, 0.08f);
            });
            void Layer(MeshKit.Builder b, float from, float to) => Reeds(b, 30, from, to, Roof);
            Piece("roof", Thatch, b => { Layer(b, 0f, 0.3f); Layer(b, 0.44f, 0.72f); });
            Piece("dark reeds", DarkThatch, b => Layer(b, 0.66f, 0.98f));
            Piece("dyed", colour, b => Layer(b, 0.22f, 0.5f));
            Piece("gold", gold, b =>
            {
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 1.05f, 0.95f, Mathf.Sin(a) * 0.86f), Vector3.zero, Vector3.one * 0.06f), 6, 4); }
                // Swirls: one big one on the wall behind the stone, and one that stands on the peak.
                Swirl(b, 0.62f, 0.04f, (x, y) => Round(-Front + x / 1.86f, 1.86f, 0.95f + y));
                Swirl(b, 0.36f, 0.055f, (x, y) => peak + new Vector3(x, 0.74f + y, 0f));
            });

            var life = root.gameObject.AddComponent<HutLife>();
            Transform Hang(string name, Vector3 at)
            {
                var hang = new GameObject(name).transform;
                hang.SetParent(root, false);
                hang.localPosition = at;
                life.dangles.Add(hang);
                return hang;
            }
            // A string of wooden beads and one painted one on each side of the way in.
            foreach (float u in new[] { 0f, 1f })
            {
                var hang = Hang("dangle", Roof(u, 0.03f, 0f));
                Village.Piece(hang, "beads", MeshKit.Cached(key + " beads", b =>
                {
                    Stick(b, Vector3.zero, Vector3.down * 0.7f, 0.018f, 0.018f);
                    foreach (float y in new[] { 0.3f, 0.45f }) MeshKit.Sphere(b, MeshKit.TRS(Vector3.down * y, Vector3.zero, Vector3.one * 0.07f), 6, 4);
                }), CellAssets.part, Tan);
                Village.Piece(hang, "bead", MeshKit.Cached(key + " bead", b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.down * 0.68f, Vector3.zero, new Vector3(0.1f, 0.14f, 0.1f)), 7, 5)), CellAssets.part, colour);
            }
            var lantern = Hang("lantern", peak + new Vector3(0f, -0.15f, -0.1f));
            Village.Piece(lantern, "cord", MeshKit.Cached(key + " cord", b => { Stick(b, Vector3.zero, Vector3.down * 0.34f, 0.025f, 0.025f); MeshKit.Cone(b, Up(0f, -0.42f, 0f), 8, 0.19f, 0.12f, 0.04f); MeshKit.Cone(b, Up(0f, -0.76f, 0f), 8, 0.1f, 0.07f, 0.14f); }), CellAssets.part, Log);
            Village.Piece(lantern, "door", MeshKit.Cached(key + " lamp", b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.down * 0.56f, Vector3.zero, new Vector3(0.17f, 0.18f, 0.17f)), 10, 7)), CellAssets.glow, gold);
            life.door = lantern.GetChild(lantern.childCount - 1).GetComponent<Renderer>();
            life.dark = new Color(0.85f, 0.55f, 0.18f);
            life.lamp = new GameObject("lamp").AddComponent<Light>();
            life.lamp.transform.SetParent(root, false);
            life.lamp.transform.localPosition = new Vector3(0f, 2.5f, 0.9f);
            life.lamp.type = LightType.Point;
            life.lamp.color = Firelight.Colour;
            life.lamp.range = 7f;
            life.lamp.shadows = LightShadows.None;
            life.Set(0f, 0f);
        }

        public static Transform Hut(int shape, Transform parent, Color colour)
        {
            var root = new GameObject(TribeLibrary.Huts[shape].ToLowerInvariant()).transform;
            root.SetParent(parent, false);
            string key = "stranger hut " + shape;
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached(key + " " + name, build), CellAssets.part, c);
            if (shape == 0)
            {
                // Bent logs with hides between them below, and panels in the tribe's colour above.
                const float split = 0.62f, top = 1.32f;
                Vector3 On(float a, float up, float off) => Round(a, (2.15f + off) * Mathf.Cos(up), (2.35f + off) * Mathf.Sin(up));
                Piece("walls", Hide, b => Sheet(b, 16, 4, (u, v) => On(u * Whole, Mathf.Lerp(-0.18f, split, v), 0f)));
                Piece("panels", colour, b => Sheet(b, 16, 5, (u, v) => On(u * Whole, Mathf.Lerp(split, top, v), 0f)));
                Piece("logs", Log, b =>
                {
                    for (int i = 0; i < 8; i++)
                    {
                        float a = Front + (i + 0.5f) * Whole / 8f;
                        // (Their feet stand out a little.)
                        Stick(b, Round(a, 2.42f, -0.3f), On(a, 0.3f, 0.04f), 0.12f, 0.11f);
                        Bent(b, 7, 0.105f, t => On(a, Mathf.Lerp(0.3f, top, t), 0.04f));
                    }
                    Bent(b, 16, 0.1f, t => On(t * Whole, split, 0.03f));
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 2.3f, 0f), Vector3.zero, new Vector3(0.62f, 0.16f, 0.62f)), 10, 5);
                });
                Door(root, key, b => Sheet(b, 4, 6, (u, v) => On(Front + (u * 2f - 1f) * Mathf.Lerp(0.36f, 0.03f, Mathf.Pow(v, 0.65f)), v * 0.57f, 0.05f)));
            }
            else if (shape == 1)
            {
                // Hides over bent ribs, like a great horn that curls over to the front, with grey spines down its back.
                Vector3 Mid(float t) => new Vector3(0f, Mathf.Sin(t * 1.9f) * 3.5f, -0.25f - Mathf.Sin(t * Mathf.PI) * 0.75f + t * t * 2.3f);
                float Wide(float t) => 2.05f * Mathf.Pow(1f - t, 0.8f) + 0.03f;
                void Ring(MeshKit.Builder b, float t0, float t1, float more)
                {
                    Vector3 p = Mid(t0), q = Mid(t1);
                    var turn = Quaternion.LookRotation(Mid(t0 + 0.02f) - Mid(t0 - 0.02f));
                    MeshKit.Cone(b, Matrix4x4.TRS(p, turn, Vector3.one), 24, Wide(t0) + more, (q - p).magnitude * 1.08f, Wide(t1) + more);
                }
                Piece("hides", Hide, b => { for (int i = -3; i < 11; i++) Ring(b, i / 11f, (i + 1) / 11f, 0f); });
                Piece("bands", colour, b => { foreach (float t in new[] { 0.22f, 0.42f, 0.62f, 0.8f }) Ring(b, t, t + 0.065f, 0.06f); });
                Piece("spines", Horn, b =>
                {
                    for (int i = 1; i < 9; i++)
                    {
                        float t = i / 10f;
                        var along = (Mid(t + 0.02f) - Mid(t - 0.02f)).normalized;
                        var back = Vector3.Cross(along, Vector3.right).normalized;
                        if (back.z > 0f) back = -back;
                        Vector3 p = Mid(t) + back * Wide(t) * 0.92f;
                        Stick(b, p, p + (back + Vector3.up * 0.3f).normalized * (0.95f - t * 0.5f), 0.11f, 0.02f);
                    }
                });
                Door(root, key, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.3f, 1.6f), new Vector3(-24f, 0f, 0f), new Vector3(0.72f, 1.2f, 0.44f)), 14, 9));
            }
            else if (shape == 2)
            {
                // Long and low: cloth over five big ribs, a ridge in the tribe's colour, and grey horns over the door.
                Vector3 Arch(float t, float z, float r) => new Vector3(-Mathf.Cos(t * Mathf.PI) * 1.6f * r, Mathf.Sin(t * Mathf.PI) * 2.2f * r - 0.1f, z);
                Piece("cloth", Hide, b =>
                {
                    Sheet(b, 12, 1, (t, k) => Arch(t, Mathf.Lerp(-2.05f, 2.05f, k), 1f));
                    foreach (float z in new[] { -2f, 2f }) Sheet(b, 12, 1, (t, k) => Vector3.Lerp(new Vector3(Arch(t, z, 1f).x, -0.1f, z), Arch(t, z, 1f), k));
                });
                Piece("ribs", Log, b => { for (int i = 0; i < 5; i++) { float z = -2.05f + i * 1.025f; Bent(b, 12, 0.13f, t => Arch(t, z, 1.03f) + Vector3.down * 0.05f); } });
                Piece("horns", Horn, b =>
                {
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 2.24f, 2.1f), Vector3.zero, new Vector3(0.34f, 0.2f, 0.2f)), 8, 5);
                    // (One round bend, out and then up.)
                    foreach (float x in new[] { -1f, 1f }) Tube(b, 14, 11, t => new Vector3(x * (0.05f + 0.92f * Mathf.Sin(Mathf.Min(1f, t * 1.35f) * Mathf.PI * 0.5f) - 0.06f * t * t), 2.2f + 1.22f * Mathf.Pow(t, 1.5f), 2.12f), t => Mathf.Lerp(0.185f, 0.12f, t));
                });
                Piece("ridge", colour, b =>
                {
                    MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 2.27f, -2.3f), Vector3.zero, Vector3.one), 7, 0.2f, 4.3f, 0.2f);
                    foreach (float x in new[] { -1f, 1f }) { Stick(b, new Vector3(x * 0.88f, 3.36f, 2.15f), new Vector3(x * 0.87f, 3.68f, 2.15f), 0.15f, 0.13f); MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x * 0.87f, 3.68f, 2.15f), Vector3.zero, Vector3.one * 0.14f), 7, 5); }
                });
                Door(root, key, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0f, 2.02f), Vector3.zero, new Vector3(0.72f, 1.45f, 0.1f)), 14, 8));
            }
            else
            {
                // A little round house high up on legs, with a ladder and a tall reed roof; things hang from its painted rim.
                Piece("legs", Log, b =>
                {
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Stick(b, Round(a, 1.85f, -0.4f), Round(a, 1.35f, 1.6f), 0.12f, 0.1f); }
                    foreach (float x in new[] { -0.32f, 0.32f }) Stick(b, new Vector3(x, -0.1f, 2.3f), new Vector3(x, 1.75f, 1.55f), 0.06f, 0.06f);
                    for (int i = 0; i < 5; i++) { float t = (i + 0.5f) / 5f; Stick(b, new Vector3(-0.32f, Mathf.Lerp(-0.1f, 1.75f, t), Mathf.Lerp(2.3f, 1.55f, t)), new Vector3(0.32f, Mathf.Lerp(-0.1f, 1.75f, t), Mathf.Lerp(2.3f, 1.55f, t)), 0.05f, 0.05f); }
                });
                Piece("floor", Plank, b => MeshKit.Cone(b, Up(0f, 1.55f, 0f), 28, 1.8f, 0.18f, 1.8f));
                Piece("wall", Hide, b => MeshKit.Cone(b, Up(0f, 1.7f, 0f), 28, 1.3f, 1.2f, 1.4f));
                Piece("roof", Reed, b => { MeshKit.Cone(b, Up(0f, 2.75f, 0f), 28, 2f, 1.1f, 0.85f); MeshKit.Cone(b, Up(0f, 3.5f, 0f), 28, 1.1f, 1.7f, 0.04f); });
                Piece("trim", colour, b => MeshKit.Cone(b, Up(0f, 2.62f, 0f), 28, 2.07f, 0.24f, 2.03f));
                Door(root, key, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 2.15f, 1.32f), Vector3.zero, new Vector3(0.45f, 0.55f, 0.14f)), 12, 8));
                var life = root.GetComponent<HutLife>();
                for (int i = 0; i < 10; i++)
                {
                    var hang = new GameObject("dangle").transform;
                    hang.SetParent(root, false);
                    hang.localPosition = Round((i + 0.5f) * Whole / 10f, 1.97f, 2.64f);
                    Village.Piece(hang, "dangling", MeshKit.Cached(key + " dangling", b =>
                    {
                        Stick(b, Vector3.zero, Vector3.down * 0.3f, 0.025f, 0.025f);
                        MeshKit.Sphere(b, MeshKit.TRS(Vector3.down * 0.46f, Vector3.zero, new Vector3(0.12f, 0.22f, 0.12f)), 7, 5);
                    }), CellAssets.part, colour);
                    life.dangles.Add(hang);
                }
            }
            Shed(shape, root, Piece, colour);
            VillageTrim.Yard(root, shape, colour);
            Middle(root, Aside);
            return root;
        }

        /// The shed at the side of a strangers' hut, made the way the hut is, and some of their things under it.
        static void Shed(int shape, Transform root, System.Action<string, Color, System.Action<MeshKit.Builder>> piece, Color colour)
        {
            if (shape == 0)
            {
                // A little tunnel of bent logs and hides, with a painted panel on top.
                Vector3 On(float t, float out_, float off) { float a = t * Mathf.PI; return new Vector3(Mathf.Lerp(1.7f, 3.3f, out_), Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.75f) * (Mathf.Lerp(1.55f, 1.35f, out_) + off) - 0.05f, -Mathf.Cos(a) * (1.25f + off)); }
                piece("shed hides", Hide, b => Sheet(b, 14, 2, (u, v) => On(u, v, 0f)));
                piece("shed panel", colour, b => Sheet(b, 6, 2, (u, v) => On(Mathf.Lerp(0.3f, 0.7f, u), v, 0.02f)));
                piece("shed logs", Log, b =>
                {
                    foreach (float o in new[] { 0.45f, 1f }) Bent(b, 14, 0.09f, t => On(t, o, 0.03f));
                    foreach (float t in new[] { 0.3f, 0.7f }) Stick(b, On(t, 0f, 0.03f), On(t, 1.03f, 0.03f), 0.06f, 0.06f);
                });
            }
            else if (shape == 1)
            {
                // A hide pulled tight from the tent to the points of two grey tusks that stand in the ground.
                Vector3 On(float u, float v, float off)
                {
                    float side = u * 2f - 1f, sag = Mathf.Sin(v * Mathf.PI) * 0.16f + (1f - side * side) * v * 0.2f;
                    return new Vector3(Mathf.Lerp(1.05f, 3.25f, v) - (1f - side * side) * v * 0.3f, Mathf.Lerp(1.95f, 1.45f, v) - sag + off, side * Mathf.Lerp(0.85f, 1.3f, v) - 0.3f * (1f - v));
                }
                piece("shed hide", Hide, b => Sheet(b, 8, 8, (u, v) => On(u, v, 0f)));
                piece("shed bands", colour, b => { foreach (float from in new[] { 0.42f, 0.74f }) foreach (float off in new[] { 0.03f, -0.03f }) Sheet(b, 8, 1, (u, v) => On(u, from + v * 0.11f, off)); });
                piece("shed tusks", Horn, b =>
                {
                    foreach (float s in new[] { -1f, 1f })
                        Tube(b, 12, 11, t => new Vector3(3.1f + 0.35f * Mathf.Sin(t * 2.6f), -0.3f + 2.1f * t, s * 1.3f), t => Mathf.Lerp(0.15f, 0.02f, t));
                });
            }
            else if (shape == 2)
            {
                // The ribs of the house go on over its side, with cloth on them and a painted pole along the edge.
                Vector3 On(float t, float z, float off) => new Vector3(Mathf.Lerp(1f, 3.1f, t), 1.78f - 0.62f * t * t + off, z);
                piece("shed cloth", Hide, b => Sheet(b, 2, 8, (u, v) => On(v, Mathf.Lerp(-1.4f, 1.4f, u), 0f)));
                piece("shed ribs", Log, b =>
                {
                    foreach (float z in new[] { -1.4f, 0f, 1.4f }) Bent(b, 8, 0.09f, t => On(t, z, 0.03f));
                    foreach (float z in new[] { -1.4f, 1.4f }) Stick(b, new Vector3(3.12f, -0.4f, z), On(1f, z, 0f), 0.13f, 0.11f);
                });
                piece("shed edge", colour, b => Stick(b, On(1f, -1.62f, 0.04f), On(1f, 1.62f, 0.04f), 0.13f, 0.13f));
                piece("shed horns", Horn, b => { foreach (float s in new[] { -1f, 1f }) Stick(b, On(1f, s * 1.6f, 0.04f), On(1f, s * 1.75f, 0.45f), 0.12f, 0.03f); });
            }
            else
            {
                // A reed roof of its own on four thin legs, low enough to reach in under the house.
                const float x = 2.45f;
                piece("shed legs", Log, b => { for (int i = 0; i < 4; i++) { float a = (i + 0.5f) * Mathf.PI * 0.5f; Stick(b, new Vector3(x, 0f, 0f) + Round(a, 1.2f, -0.4f), new Vector3(x, 0f, 0f) + Round(a, 0.95f, 1.3f), 0.09f, 0.075f); } });
                piece("shed roof", Reed, b => { MeshKit.Cone(b, Up(x, 1.24f, 0f), 28, 1.28f, 0.42f, 0.55f); MeshKit.Cone(b, Up(x, 1.56f, 0f), 28, 0.7f, 0.75f, 0.03f); });
                piece("shed trim", colour, b => MeshKit.Cone(b, Up(x, 1.12f, 0f), 28, 1.33f, 0.17f, 1.3f));
            }
            // What lies there, a bit different at each.
            Good[] things = shape == 0 ? new[] { Good.Fruit, Good.Wood, Good.Shell } : shape == 1 ? new[] { Good.Meat, Good.Hide, Good.Stone } : shape == 2 ? new[] { Good.Wood, Good.Stone, Good.Meat } : new[] { Good.Fish, Good.Shell, Good.Fruit };
            for (int i = 0; i < things.Length; i++)
            {
                things[i] = TribeDiet.Kind(things[i]);
                var heap = new GameObject("shed goods").transform;
                heap.SetParent(root, false);
                heap.localPosition = new Vector3(2.55f, 0f, (i - 1) * 0.72f);
                heap.localRotation = Quaternion.Euler(0f, 90f, 0f);
                heap.localScale = Vector3.one * 0.55f;
                Village.Piece(heap, "heap", JobWear.GoodMesh(things[i], 2 + (i + shape) % 3), CellAssets.part, JobWear.GoodColor(things[i]));
            }
        }

        /// How high its deck is above the water, and the places on it: the chief in front, everyone round the mast.
        public const float Deck = 0.36f;
        public static readonly Vector3[] Places =
        {
            new Vector3(0f, Deck, 2.5f), new Vector3(-1.6f, Deck, 1.3f), new Vector3(1.6f, Deck, 1.3f), new Vector3(-1.6f, Deck, -0.5f), new Vector3(1.6f, Deck, -0.5f), new Vector3(0f, Deck, 0.6f),
            new Vector3(-1.3f, Deck, -2.3f), new Vector3(1.3f, Deck, -2.3f),
        };

        /// Dark logs lashed together, and a square sail in the tribe's colour. It sails along z.
        public static Transform Raft(Transform parent, Color colour)
        {
            var root = new GameObject("raft").transform;
            root.SetParent(parent, false);
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("raft " + name, build), CellAssets.part, c);
            // (Foam laps round it, flat on the water.)
            var foam = new GameObject("foam");
            foam.transform.SetParent(root, false);
            foam.transform.localPosition = new Vector3(0f, -0.01f, -0.05f);
            foam.AddComponent<MeshFilter>().sharedMesh = MeshKit.CachedMesh("raft foam sheet", () => new Mesh
            {
                vertices = new[] { new Vector3(-4.8f, 0f, -5.4f), new Vector3(-4.8f, 0f, 5.4f), new Vector3(4.8f, 0f, 5.4f), new Vector3(4.8f, 0f, -5.4f) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, triangles = new[] { 0, 1, 2, 0, 2, 3 }
            });
            var laps = foam.AddComponent<MeshRenderer>();
            laps.sharedMaterial = Sea.Look("LandFoam");
            laps.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laps.receiveShadows = false;
            float Long(int i) => 7.2f - Mathf.Abs(i) * 0.3f + (i * i * 7 % 5 - 2) * 0.22f;
            Vector3 Foot(int i) => new Vector3(i * 0.62f, 0.02f, -Long(i) * 0.5f + (i * 5 % 3) * 0.15f);
            Piece("logs", Log, b => { for (int i = -4; i <= 4; i++) MeshKit.Cone(b, MeshKit.TRS(Foot(i), Vector3.zero, Vector3.one), 12, 0.34f, Long(i), 0.31f); });
            // Where they were cut they are pale.
            Piece("cut ends", new Color(0.72f, 0.55f, 0.37f), b =>
            {
                for (int i = -4; i <= 4; i++)
                {
                    MeshKit.Cone(b, MeshKit.TRS(Foot(i) - Vector3.forward * 0.015f, Vector3.zero, Vector3.one), 12, 0.27f, 0.03f, 0.29f);
                    MeshKit.Cone(b, MeshKit.TRS(Foot(i) + Vector3.forward * (Long(i) - 0.015f), Vector3.zero, Vector3.one), 12, 0.27f, 0.03f, 0.24f);
                }
            });
            // Two poles across, tied to every log.
            float[] across = { 1.92f, -1.72f };
            Piece("poles", Pole, b => { foreach (float z in across) Stick(b, new Vector3(-2.85f, 0.42f, z), new Vector3(2.85f, 0.41f, z + 0.05f), 0.085f, 0.07f); });
            Vector3 mast0 = new Vector3(0f, 0f, -1.2f), top = new Vector3(0f, 5.75f, -1.2f);
            Piece("rope", new Color(0.78f, 0.66f, 0.44f), b =>
            {
                foreach (float z in across)
                    for (int i = -4; i <= 4; i++)
                        for (int k = 0; k < 2; k++)
                        {
                            // Over the pole and round the log, once this way and once that way.
                            float x = i * 0.62f, s = k == 0 ? 0.11f : -0.11f;
                            Stick(b, new Vector3(x - 0.16f, 0.3f, z - s), new Vector3(x, 0.52f, z), 0.026f, 0.026f);
                            Stick(b, new Vector3(x, 0.52f, z), new Vector3(x + 0.16f, 0.3f, z + s), 0.026f, 0.026f);
                        }
                // It holds the mast on four sides, and is wound round its foot.
                foreach (var to in new[] { new Vector3(-2.4f, 0.36f, 1.95f), new Vector3(2.4f, 0.36f, 1.95f), new Vector3(-2.4f, 0.36f, -2.5f), new Vector3(2.4f, 0.36f, -2.5f) }) Stick(b, top, to, 0.02f, 0.02f);
                for (int i = 0; i < 4; i++) MeshKit.Cone(b, MeshKit.TRS(mast0 + Vector3.up * (0.34f + i * 0.07f), new Vector3(-90f, 0f, 0f), Vector3.one), 10, 0.2f, 0.06f, 0.19f);
                for (int i = 0; i < 3; i++) MeshKit.Cone(b, MeshKit.TRS(top + Vector3.up * (-0.1f + i * 0.06f), new Vector3(-90f, 0f, 0f), Vector3.one), 10, 0.15f, 0.05f, 0.15f);
            });
            Piece("mast", Pole, b => Stick(b, new Vector3(0f, 0f, -1.2f), new Vector3(0f, 6f, -1.2f), 0.16f, 0.12f));
            // A square of cloth, full of wind, its corners pulled out a little.
            Vector3 Sail(float x, float y) => new Vector3(x * (2.05f + 0.16f * y * y), 3.75f + y * (1.35f + 0.18f * x * x) + 0.12f * x, -1f + (1f - x * x) * (1f - 0.6f * y * y) * 0.75f);
            // It hangs between two spars.
            Piece("sticks", Pole, b =>
            {
                foreach (float y in new[] { -1f, 1f }) Tube(b, 10, 7, k => Sail(k * 2.16f - 1.08f, y) + Vector3.up * y * 0.04f, k => Mathf.Lerp(0.045f, 0.075f, Mathf.Sin(k * Mathf.PI)));
            });
            Piece("sail", colour, b => Sheet(b, 8, 6, (u, v) => Sail(u * 2f - 1f, v * 2f - 1f)));
            return root;
        }
    }
}

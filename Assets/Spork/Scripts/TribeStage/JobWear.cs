using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What a member carries for its job, hung on its skin so it fits any body: a basket (gatherer), a pointed stick (hunter),
    /// a hammer (builder), a shield (guard) or a rod (fisher); and whatever it is bringing home.
    public class JobWear : MonoBehaviour
    {
        Member member;
        Transform thing, load;
        public Job Shown { get; private set; }
        /// What it is seen carrying home (null: nothing).
        public Good? Carried { get; private set; }

        static readonly Color Straw = new Color(0.9f, 0.7f, 0.36f), Red = new Color(0.86f, 0.24f, 0.2f);

        public void Init(Member m) => member = m;

        /// A holder on the skin: its forward runs along the back, its up points away from the body.
        Transform Hang(string name, float along, float around, float off)
        {
            var b = member.body;
            var p = b.Surface(along, around, out var up);
            var ahead = b.Surface(Mathf.Min(1f, along + 0.06f), around, out _) - b.Surface(Mathf.Max(0f, along - 0.06f), around, out _);
            ahead = Vector3.ProjectOnPlane(ahead, up);
            if (ahead.sqrMagnitude < 1e-8f) ahead = Vector3.ProjectOnPlane(Vector3.forward, up);
            var t = new GameObject(name).transform;
            t.SetParent(b.Torso, false);
            t.localPosition = p + up * off * b.PartSize;
            t.localRotation = Quaternion.LookRotation(ahead, up);
            t.localScale = Vector3.one * b.PartSize;
            return t;
        }

        static void Part(Transform t, string key, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(t, key, MeshKit.Cached("wear " + key, build), CellAssets.part, c);
        static Matrix4x4 Up(float x, float y, float z) => MeshKit.TRS(new Vector3(x, y, z), new Vector3(-90f, 0f, 0f), Vector3.one);

        /// The same job, but its thing looks different now.
        public void Refresh()
        {
            var job = Shown;
            Show(Job.None);
            Show(job);
        }

        public void Show(Job job)
        {
            if (job == Shown && (thing != null || job == Job.None)) return;
            Shown = job;
            if (thing != null) CellAssets.Kill(thing.gameObject);
            thing = null;
            switch (job)
            {
                case Job.Gatherer:
                    thing = Hang("basket", 0.5f, 0f, -0.03f);
                    Part(thing, "basket", Straw, b => { MeshKit.Cone(b, Up(0f, 0f, 0f), 10, 0.15f, 0.2f, 0.23f); MeshKit.Cone(b, Up(0f, 0.19f, 0f), 10, 0.25f, 0.05f, 0.25f); });
                    Part(thing, "basket inside", new Color(0.35f, 0.22f, 0.14f), b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.2f, 0.035f, 0.2f)), 10, 4));
                    break;
                case Job.Hunter:
                    thing = Hang("stick", 0.5f, 32f, 0.05f);
                    Part(thing, "stick", Island.Bark, b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.6f), Vector3.zero, Vector3.one), 6, 0.035f, 1.2f, 0.035f));
                    Part(thing, "stick point", Color.Lerp(Island.RockColor, Color.white, 0.35f), b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, 0.58f), Vector3.zero, Vector3.one), 5, 0.085f, 0.26f));
                    Part(thing, "stick band", Red, b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, 0.44f), Vector3.zero, Vector3.one), 7, 0.055f, 0.12f, 0.055f));
                    break;
                case Job.Builder:
                    thing = Hang("hammer", 0.5f, 35f, 0.05f);
                    Part(thing, "hammer handle", Island.Bark, b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.32f), Vector3.zero, Vector3.one), 6, 0.035f, 0.62f, 0.035f));
                    Part(thing, "hammer head", Color.Lerp(Island.RockColor, Color.black, 0.15f), b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, -0.17f, 0.3f), new Vector3(-90f, 0f, 0f), Vector3.one), 7, 0.12f, 0.34f, 0.12f));
                    break;
                case Job.Fisher when !member.village.Knows(Idea.Fishing):
                    // Nobody has thought of rods yet: a net on a stick, to scoop with.
                    thing = Hang("hand net", 0.5f, 32f, 0.05f);
                    Part(thing, "stick", Island.Bark, b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.55f), Vector3.zero, Vector3.one), 6, 0.035f, 1.05f, 0.03f));
                    Part(thing, "net", new Color(0.88f, 0.84f, 0.7f), b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.12f, 0.72f), new Vector3(90f, 0f, 0f), Vector3.one), 10, 0.24f, 0.34f, 0.08f));
                    Part(thing, "trim", Island.Bark, b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.09f, 0.72f), new Vector3(-90f, 0f, 0f), Vector3.one), 10, 0.27f, 0.06f, 0.27f));
                    break;
                case Job.Fisher:
                    // Long and thin, over the head, with its line and hook hanging down in front.
                    thing = Hang("rod", 0.55f, 30f, 0.05f);
                    var tip = new Vector3(0f, 0.42f, 1.15f);
                    Part(thing, "rod", Island.Bark, b =>
                    {
                        MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.5f), Vector3.zero, Vector3.one), 6, 0.04f, 0.75f, 0.032f);
                        var from = new Vector3(0f, 0f, 0.24f);
                        MeshKit.Cone(b, Matrix4x4.TRS(from, Quaternion.LookRotation(tip - from), Vector3.one), 6, 0.032f, (tip - from).magnitude, 0.012f);
                    });
                    Part(thing, "rod line", new Color(0.95f, 0.95f, 0.9f), b => MeshKit.Cone(b, Matrix4x4.TRS(tip, Quaternion.LookRotation(new Vector3(0f, -1f, 0.12f)), Vector3.one), 4, 0.01f, 0.62f, 0.01f));
                    Part(thing, "rod float", Red, b => MeshKit.Sphere(b, MeshKit.TRS(tip + new Vector3(0f, -0.62f, 0.075f), Vector3.zero, Vector3.one * 0.055f), 7, 5));
                    break;
                case Job.Guard:
                    thing = Hang("shield", 0.52f, 58f, 0.03f);
                    Part(thing, "shield", new Color(0.3f, 0.55f, 0.62f), b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.3f, 0.06f, 0.3f)), 14, 6));
                    Part(thing, "shield knob", Straw, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.1f, 0.05f, 0.1f)), 8, 5));
                    break;
            }
        }

        Transform paint;
        public bool Painted => paint != null;

        /// The tribe's paint: the colour that stands out most from the body's own.
        public static Color PaintColor(Color body)
        {
            Color.RGBToHSV(body, out float h, out float s, out _);
            return s < 0.12f ? new Color(1f, 0.35f, 0.25f) : Color.HSVToRGB(Mathf.Repeat(h + 0.5f, 1f), 0.72f, 1f);
        }

        /// Two rows of painted dots over the hips, from one side to the other, behind the clothes.
        public void Paint()
        {
            if (paint != null) return;
            var b = member.body;
            paint = new GameObject("paint").transform;
            paint.SetParent(b.Torso, false);
            Village.Piece(paint, "dots", MeshKit.Cached("paint " + JsonUtility.ToJson(b.design), k =>
            {
                foreach (float along in new[] { 0.28f, 0.37f })
                    for (int i = -4; i <= 4; i++)
                    {
                        var p = b.Surface(along, i * 19f, out var up);
                        float s = b.PartSize * (i % 2 == 0 ? 0.062f : 0.042f);
                        MeshKit.Sphere(k, Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, up), new Vector3(s, 0.02f * b.PartSize, s)), 8, 4);
                    }
            }), CellAssets.part, PaintColor(b.design.bodyColor));
        }

        Transform collar;
        Color collarOwn, collarOther;
        public bool Bonded => collar != null;

        /// A string of beads round the neck in the colours of two tribes who are friends.
        public void Bond(Color own, Color other)
        {
            if (collar != null && own == collarOwn && other == collarOther) return;
            if (collar != null) CellAssets.Kill(collar.gameObject);
            (collarOwn, collarOther) = (own, other);
            var b = member.body;
            collar = new GameObject("collar").transform;
            collar.SetParent(b.Torso, false);
            const int beads = 16;
            for (int side = 0; side < 2; side++)
            {
                int first = side;
                Village.Piece(collar, "bead", MeshKit.Cached("collar " + side + JsonUtility.ToJson(b.design), k =>
                {
                    for (int i = first; i < beads; i += 2)
                        MeshKit.Sphere(k, Matrix4x4.TRS(b.Surface(0.8f, i * 360f / beads, out var up) + up * 0.02f * b.PartSize, Quaternion.identity, Vector3.one * 0.075f * b.PartSize), 7, 5);
                }), CellAssets.part, side == 0 ? own : other);
            }
        }

        public void Carry(Good? good)
        {
            if (good == Carried) return;
            Carried = good;
            if (load != null) CellAssets.Kill(load.gameObject);
            load = null;
            if (!good.HasValue) return;
            load = Hang("load", 0.5f, 0f, member.job == Job.Gatherer ? 0.2f : 0.04f);
            Village.Piece(load, "load", GoodMesh(good.Value, 1), CellAssets.part, GoodColor(good.Value));
        }

        public static Color GoodColor(Good g) => (g == Good.Food ? TribeDiet.Kind(g) : g) switch
        {
            Good.Fruit => new Color(0.9f, 0.24f, 0.2f), Good.Food => new Color(0.9f, 0.24f, 0.2f), Good.Meat => new Color(0.74f, 0.27f, 0.25f), Good.Hide => new Color(0.85f, 0.6f, 0.36f), Good.Fish => new Color(1f, 0.6f, 0.25f), Good.Wood => new Color(0.6f, 0.4f, 0.26f), Good.Stone => new Color(0.68f, 0.66f, 0.68f), _ => new Color(1f, 0.82f, 0.74f),
        };

        /// A little heap of something: level 1 is an armful, 5 a full store.
        public static Mesh GoodMesh(Good g, int level) => g == Good.Food ? GoodMesh(TribeDiet.Kind(g), level) : MeshKit.Cached("heap " + g + level, b =>
        {
            int left = level * (level + 1) / 2 + 2, row = level + 1;
            for (int y = 0; left > 0 && row > 0; y++, row--)
                for (int x = 0; x < row; x++)
                {
                    float px = (x - (row - 1) * 0.5f) * 0.24f, py = 0.1f + y * 0.19f;
                    // Hides lie rolled up; each piece of meat has its bone sticking out.
                    if (g == Good.Hide)
                    {
                        MeshKit.Cone(b, MeshKit.TRS(new Vector3(px, py, -0.36f), Vector3.zero, Vector3.one), 9, 0.125f, 0.72f, 0.125f);
                        foreach (float z in new[] { -0.2f, 0.2f }) MeshKit.Cone(b, MeshKit.TRS(new Vector3(px, py, z - 0.03f), Vector3.zero, Vector3.one), 9, 0.14f, 0.06f, 0.14f);
                    }
                    else if (g == Good.Fish)
                        for (int z = -1; z <= 1; z++)
                        {
                            var to = MeshKit.TRS(new Vector3(px, py, z * 0.25f), new Vector3(0f, 90f + x * 14f + z * 11f + y * 180f, 0f), Vector3.one);
                            MeshKit.Sphere(b, to * MeshKit.TRS(new Vector3(0f, 0f, 0.05f), Vector3.zero, new Vector3(0.09f, 0.1f, 0.2f)), 8, 5);
                            MeshKit.Cone(b, to * MeshKit.TRS(new Vector3(0f, 0f, -0.1f), new Vector3(0f, 180f, 0f), new Vector3(0.4f, 1f, 1f)), 5, 0.03f, 0.17f, 0.11f);
                        }
                    else if (g == Good.Meat)
                        foreach (float z in new[] { -0.2f, 0.2f })
                        {
                            MeshKit.Sphere(b, MeshKit.TRS(new Vector3(px, py, z), new Vector3(0f, x * 35f + y * 60f, 0f), new Vector3(0.12f, 0.11f, 0.18f)), 8, 5, 0.1f, x + y + 2);
                            MeshKit.Cone(b, MeshKit.TRS(new Vector3(px, py, z + Mathf.Sign(z) * 0.1f), z > 0f ? Vector3.zero : new Vector3(0f, 180f, 0f), Vector3.one), 6, 0.035f, 0.24f, 0.05f);
                        }
                    else if (g == Good.Wood) MeshKit.Cone(b, MeshKit.TRS(new Vector3(px, py, -0.42f), Vector3.zero, Vector3.one), 7, 0.115f, 0.84f, 0.1f);
                    else
                        for (int z = -1; z <= 1; z++)
                        {
                            var at = new Vector3(px, py, z * 0.23f);
                            if (g == Good.Fruit || g == Good.Food) MeshKit.Sphere(b, MeshKit.TRS(at, Vector3.zero, new Vector3(0.12f, 0.13f, 0.12f)), 7, 5);
                            else if (g == Good.Stone) MeshKit.Sphere(b, MeshKit.TRS(at, new Vector3(0f, x * 50f + z * 31f, 0f), new Vector3(0.15f, 0.11f, 0.13f)), 6, 4, 0.25f, x + z + 4);
                            else MeshKit.Cone(b, MeshKit.TRS(at + Vector3.down * 0.08f, new Vector3(-90f, x * 40f, 0f), Vector3.one), 7, 0.11f, 0.15f, 0.02f);
                        }
                    left--;
                }
        });
    }
}

using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    public enum Job { None, Gatherer, Hunter, Builder, Guard }

    /// A village: its fire and the members who live there. Yours, or (later) one of the strangers'.
    /// Yours has goods, buildings, eggs and real work; the others only stroll about for now.
    public partial class Village : MonoBehaviour
    {
        public string title;
        public Vector3 at;
        public readonly List<Member> members = new List<Member>();
        public WayFinder finder;
        public Island island;

        /// How far from the fire they sit, potter about and walk guard, and how far gatherers go for a tree.
        public const float FireRing = 4.5f, PotterRing = 10f, GuardRing = 17f, TreeReach = 60f;
        const int NearTrees = 6;
        readonly List<Vector3> trees = new List<Vector3>();

        public Member Chief => members.Find(m => m.chief);

        public void Init(string name, Vector3 where, Island i, WayFinder f, bool fire)
        {
            title = name;
            at = where;
            island = i;
            finder = f;
            transform.position = where;
            if (fire) Campfire();
            var found = new List<(float d, Vector3 p)>();
            foreach (var o in island.obstacles)
            {
                float d = new Vector2(o.at.x - at.x, o.at.y - at.z).magnitude;
                if (!o.tree || d > TreeReach) continue;
                // Beside the trunk, on the side of the village.
                var side = (new Vector2(at.x, at.z) - o.at).normalized * (o.radius + 1.2f);
                if (finder.Snap(new Vector3(o.at.x + side.x, 0f, o.at.y + side.y), 2f, out var p)) found.Add((d, p));
            }
            found.Sort((a, b) => a.d.CompareTo(b.d));
            for (int k = 0; k < found.Count && k < NearTrees; k++) trees.Add(found[k].p);
        }

        public Member Add(CreatureDesign design, Job job, bool chief = false, float size = 1f)
        {
            int number = members.Count;
            var go = new GameObject(chief ? "chief" : job == Job.None ? "member" : job.ToString().ToLowerInvariant());
            go.transform.SetParent(transform, false);
            float a = number * 2.4f;
            var spot = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (FireRing + number * 0.25f);
            if (!finder.Snap(spot, 12f, out spot)) spot = at;
            go.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(new Vector3(at.x - spot.x, 0f, at.z - spot.z + 0.01f)));
            var m = go.AddComponent<Member>();
            m.chief = chief;
            m.job = job;
            m.Init(this, design, chief ? size * Member.ChiefSize : size, number);
            if (chief) Headdress(m);
            else m.wear.Show(job);
            if (Knows(Idea.FacePaint)) m.wear.Paint();
            members.Add(m);
            return m;
        }

        /// Where a member with nothing else to do goes next.
        public bool Errand(Member m, int trip, out Vector3 to)
        {
            float turn = m.seed * 0.71f + trip * 2.1f, r = FireRing;
            to = at;
            switch (m.job)
            {
                case Job.Gatherer:
                    if (trip % 2 == 0 && trees.Count > 0) { to = trees[(m.seed + trip / 2) % trees.Count]; return true; }
                    break;
                case Job.Hunter:
                    r = trip % 2 == 0 ? GuardRing * 2f : FireRing;
                    break;
                case Job.Builder:
                    r = PotterRing * (0.6f + 0.4f * Mathf.Repeat(trip * 0.37f, 1f));
                    break;
                case Job.Guard:
                    // Round and round.
                    turn = m.seed * 0.71f + trip * 0.9f;
                    r = GuardRing;
                    break;
            }
            return finder.Snap(at + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * r, 8f, out to);
        }

        // ---------- Simple models, until there are drawings ----------

        public static void Piece(Transform parent, string name, Mesh mesh, Material mat, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            CellAssets.Tint(r, c);
        }

        void Campfire()
        {
            var root = new GameObject("campfire").transform;
            root.SetParent(transform, false);
            fire = root;
            Piece(root, "stones", MeshKit.Cached("fireStones", b =>
            {
                for (int i = 0; i < 9; i++)
                {
                    float a = i * Mathf.PI * 2f / 9f;
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 1.15f, 0.1f, Mathf.Sin(a) * 1.15f), new Vector3(0f, i * 50f, 0f), new Vector3(0.34f, 0.26f, 0.28f)), 7, 5, 0.2f, i + 1);
                }
            }), CellAssets.part, Island.RockColor);
            Piece(root, "logs", MeshKit.Cached("fireLogs", b =>
            {
                for (int i = 0; i < 5; i++)
                    MeshKit.Cone(b, Matrix4x4.Rotate(Quaternion.Euler(0f, i * 72f, 0f)) * MeshKit.TRS(new Vector3(0f, 0.08f, -0.85f), new Vector3(-38f, 0f, 0f), Vector3.one), 6, 0.13f, 1.15f, 0.09f);
            }), CellAssets.part, Island.Bark);
            void Flame(string name, float wide, float tall, Color c) => Piece(root, name, MeshKit.Cached(name, b =>
            {
                for (int i = 0; i < 4; i++)
                    MeshKit.Cone(b, MeshKit.TRS(new Vector3(Mathf.Cos(i * 1.7f), 0f, Mathf.Sin(i * 1.7f)) * wide * 0.45f + Vector3.up * 0.25f, new Vector3(-90f + i * 5f, i * 40f, 0f), Vector3.one), 6, wide * 0.55f, tall * (1f - i * 0.14f));
            }), CellAssets.glow, c);
            Flame("fireOuter", 0.7f, 1.5f, new Color(1.5f, 0.55f, 0.12f));
            Flame("fireInner", 0.42f, 1.75f, new Color(1.9f, 1.3f, 0.4f));
        }

        /// Three feathers on the chief's head.
        static void Headdress(Member m)
        {
            var b = m.body;
            var p = b.Surface(0.86f, 0f, out _);
            var root = new GameObject("headdress").transform;
            root.SetParent(b.Torso, false);
            root.localPosition = p - Vector3.up * 0.03f;
            root.localScale = Vector3.one * b.PartSize;
            Piece(root, "feathers", MeshKit.Cached("chiefFeathers", k =>
            {
                for (int i = -2; i <= 2; i++)
                {
                    float tall = 0.62f - Mathf.Abs(i) * 0.09f;
                    var lean = Matrix4x4.Rotate(Quaternion.Euler(-14f, 0f, -i * 24f));
                    MeshKit.Sphere(k, lean * MeshKit.TRS(new Vector3(0f, tall * 0.55f, 0f), Vector3.zero, new Vector3(0.075f, tall * 0.5f, 0.025f)), 6, 6);
                }
            }), CellAssets.part, new Color(1f, 0.72f, 0.2f));
        }
    }
}

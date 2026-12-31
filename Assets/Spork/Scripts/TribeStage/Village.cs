using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// (Saved by number: only ever add new ones at the end.)
    public enum Job { None, Gatherer, Hunter, Builder, Guard, Fisher }

    /// A village: its fire and the members who live there. Yours, or one of the strangers'.
    /// Yours has goods, buildings, eggs and real work; the others only stroll about.
    public partial class Village : MonoBehaviour
    {
        public string title;
        /// The strangers whose village it is (null: yours, the pack's or a herd's).
        public StrangerTribe tribe;
        /// The wild creatures whose nest it is (null: it is no nest).
        public SpeciesEntry wild;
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
            if (chief && colour < 0) colour = TribeColours.For(design);
            if (chief) m.headdress = Headdress.Put(m.body, Colour, Style);
            if (Dressed) m.Dress();
            else m.wear.Show(job);
            if (Knows(Idea.FacePaint)) m.wear.Paint();
            members.Add(m);
            return m;
        }

        /// Which clothes they wear: every kind of tribe has its own. (The pack and the wild ones wear none.)
        public int Style => tribe != null ? tribe.entry.hut : TribeDress.Home;
        public bool Dressed => tribe != null || game != null;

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
            if (mat == CellAssets.part) { Craft.Piece(parent, name, mesh, c); return; }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            CellAssets.Tint(r, c);
        }

        public bool HasFire => flames != null;
        /// The strangers light theirs when they have come ashore.
        public void LightFire() { if (!HasFire) Campfire(); }

        void Campfire()
        {
            var root = new GameObject("campfire").transform;
            root.SetParent(transform, false);
            flames = Firelight.Flames(root);
            Piece(root, "stones", MeshKit.Cached("fireStones", b =>
            {
                for (int i = 0; i < 11; i++)
                {
                    float a = i * Mathf.PI * 2f / 11f, s = 1f + 0.22f * Mathf.Sin(i * 2.3f);
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 1.22f, 0.1f, Mathf.Sin(a) * 1.22f), new Vector3(i * 13f, i * 50f, 0f), new Vector3(0.34f, 0.25f, 0.27f) * s), 9, 6, 0.16f, i + 1);
                }
            }), CellAssets.part, Island.RockColor);
            // Ashes, and coals that glow between them.
            Piece(root, "ashes", MeshKit.Cached("fireAshes", b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(1.08f, 0.13f, 1.08f)), 16, 6, 0.08f, 5)), CellAssets.part, new Color(0.17f, 0.14f, 0.16f));
            Piece(root, "coals", MeshKit.Cached("fireCoals", b =>
            {
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 2.39996f, r = 0.2f * Mathf.Sqrt(i + 0.5f);
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * r, 0.14f - r * 0.05f, Mathf.Sin(a) * r), new Vector3(0f, i * 40f, 0f), new Vector3(0.12f, 0.07f, 0.1f) * (1f + 0.3f * Mathf.Sin(i * 1.9f))), 7, 4, 0.22f, i + 2);
                }
            }), CellAssets.glow, new Color(1.5f, 0.3f, 0.06f));
            // Logs leaning together: bark, pale where they were cut, and black where they burn.
            void Logs(string name, float from, float to, float fat, Color c) => Piece(root, name, MeshKit.Cached(name, b =>
            {
                for (int i = 0; i < 6; i++)
                {
                    float lean = -36f - 6f * (i % 3), wide = 0.14f + 0.02f * (i % 2);
                    var log = Matrix4x4.Rotate(Quaternion.Euler(0f, i * 60f + 9f * (i % 2), 0f)) * MeshKit.TRS(new Vector3(0f, 0.12f, -0.92f), new Vector3(lean, 0f, 0f), Vector3.one);
                    float Thick(float z) => Mathf.Lerp(wide, wide * 0.6f, z) * fat;
                    MeshKit.Cone(b, log * Matrix4x4.Translate(Vector3.forward * from * 1.3f), 8, Thick(from), (to - from) * 1.3f, Thick(to));
                }
            }), CellAssets.part, c);
            Logs("logs", 0f, 0.62f, 1f, Island.Bark);
            Logs("cut ends", -0.012f, 0.012f, 0.84f, new Color(0.88f, 0.7f, 0.48f));
            Logs("burnt ends", 0.56f, 1f, 1.05f, new Color(0.11f, 0.08f, 0.09f));
        }

    }
}

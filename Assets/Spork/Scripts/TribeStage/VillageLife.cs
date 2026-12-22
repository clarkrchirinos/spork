using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What your village has and does: goods and where they are kept, who does what, beds, eggs, eating, and the night round
    /// the fire. (A village without a game has none of this: its members only stroll about.)
    public partial class Village
    {
        public class Egg
        {
            public Transform model;
            public float left;
        }

        /// Null for everyone but you.
        public TribeStageGame game;
        public readonly List<Building> buildings = new List<Building>();
        public readonly List<Egg> eggs = new List<Egg>();
        readonly int[] goods = new int[4];

        public const int MaxMembers = 20, FireBeds = 5, HutBeds = 4, SmallStore = 50, BigStore = 100, EggFood = 10;
        public const float EggTime = 40f, EatTime = 120f;
        /// A shell or a stone is wanted less often than a fruit or a log: this many times less.
        const int ShellShare = 3, StoneShare = 2;

        float eaten, clock;
        bool warned;

        /// The colour of its buildings: the tribe's own.
        public Color Colour => members.Count > 0 ? members[0].body.design.bodyColor : Color.white;
        public int Count(Good g) => goods[(int)g];
        public int Limit => buildings.Exists(b => b.kind == BuildingKind.Store && b.Done) ? BigStore : SmallStore;
        public int Beds => FireBeds + HutBeds * buildings.Count(b => b.kind == BuildingKind.Hut && b.Done);
        public bool Hungry => game != null && Count(Good.Food) == 0;
        public bool Night => game != null && game.day.Night > 0.5f;

        public void StartLife(TribeStageGame g, int food, int wood, int rocks, int shells)
        {
            game = g;
            (goods[0], goods[1], goods[2], goods[3]) = (food, wood, rocks, shells);
            stone = new GameObject("thinking stone").AddComponent<ThinkingStone>();
            stone.Init(g, this);
            FireLight(0f);
            Heaps();
        }

        // ---------- Ideas ----------

        /// Where they think of new things (null for everyone but you).
        public ThinkingStone stone;
        public bool Knows(Idea idea) => stone != null && stone.found.Contains(idea);

        /// How much one brings from some work: twice as much meat once they can cook, twice as much of all with baskets.
        public int Carries(Worksite s) => s.Brings * (s.work == Work.Hunt && Knows(Idea.Cooking) ? 2 : 1) * (Knows(Idea.Baskets) ? 2 : 1);

        /// How much faster they walk here: on the paths in and round the village.
        public const float PathSpeed = 4f / 3f;
        public float PathPace(Vector3 p) => Knows(Idea.Paths) && new Vector2(p.x - at.x, p.z - at.z).sqrMagnitude < Buildings.Farthest * Buildings.Farthest ? PathSpeed : 1f;

        /// Something was just thought of.
        public void Learned(Idea idea)
        {
            if (idea == Idea.Fishing) game.sites.fishing = true;
            else if (idea == Idea.FacePaint) foreach (var m in members) m.wear.Paint();
            else if (idea == Idea.Paths) LayPaths();
        }

        Transform paths;

        /// Flat stones from the fire to the thinking stone and to every building, once they have thought of paths.
        void LayPaths()
        {
            if (!Knows(Idea.Paths)) return;
            if (paths != null) { CellAssets.Kill(paths.GetComponentInChildren<MeshFilter>().sharedMesh); CellAssets.Kill(paths.gameObject); }
            paths = new GameObject("paths").transform;
            paths.SetParent(transform, false);
            var b = new MeshKit.Builder();
            int n = 0;
            void Way(Vector3 to, float stop)
            {
                var d = new Vector3(to.x - at.x, 0f, to.z - at.z);
                var side = new Vector3(d.z, 0f, -d.x).normalized;
                for (float r = 2.4f; r < d.magnitude - stop; r += 0.95f)
                {
                    var p = at + d.normalized * r + side * (n % 2 == 0 ? 0.28f : -0.28f);
                    p.y = Island.Height(p.x, p.z);
                    MeshKit.Sphere(b, Matrix4x4.TRS(p - at, Quaternion.FromToRotation(Vector3.up, Island.Normal(p.x, p.z)) * Quaternion.Euler(0f, n * 47f, 0f), new Vector3(0.5f, 0.07f, 0.4f)), 8, 4, 0.12f, n + 1);
                    n++;
                }
            }
            Way(stone.at, ThinkingStone.Radius);
            foreach (var o in buildings) if (o.kind != BuildingKind.Bridge) Way(o.at, Buildings.Of(o.kind).radius);
            Piece(paths, "stones", b.Build("paths"), CellAssets.part, Color.Lerp(Island.RockColor, Color.white, 0.25f));
        }

        class Flying { public Transform t; public Vector3 from, to; public float age; }
        readonly List<Flying> flying = new List<Flying>();

        /// A stone out of a sling.
        public void Throw(Vector3 from, Vector3 to)
        {
            var t = new GameObject("slung stone").transform;
            t.SetParent(transform, false);
            t.position = from;
            Piece(t, "stone", MeshKit.Cached("slungStone", b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, Vector3.one * 0.13f), 7, 5, 0.15f, 2)), CellAssets.part, Island.RockColor);
            flying.Add(new Flying { t = t, from = from, to = to });
        }

        void StepFlying(float dt)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var f = flying[i];
                f.age += dt / 0.3f;
                if (f.age >= 1f) { CellAssets.Kill(f.t.gameObject); flying.RemoveAt(i); continue; }
                f.t.position = Vector3.Lerp(f.from, f.to, f.age) + Vector3.up * Mathf.Sin(f.age * Mathf.PI) * 0.7f;
            }
        }

        // ---------- Goods ----------

        public void Put(Good g, int much)
        {
            goods[(int)g] = Mathf.Min(Limit, goods[(int)g] + much);
            Heaps();
        }

        public bool Has(params (Good good, int much)[] price) => price.All(p => Count(p.good) >= p.much);

        /// Takes what something costs, or nothing at all if there isn't enough.
        public bool Pay(params (Good good, int much)[] price)
        {
            if (!Has(price)) return false;
            foreach (var p in price) goods[(int)p.good] -= p.much;
            Heaps();
            return true;
        }

        Building Store => buildings.Find(b => b.kind == BuildingKind.Store && b.Done);
        /// Where the goods lie: in the store, or in the open near the fire.
        public Vector3 StoreAt => Store != null ? Store.at : at + new Vector3(-3.2f, 0f, 1.6f);
        public float StoreReach => Store != null ? Buildings.Of(BuildingKind.Store).radius + 1.8f : 3.2f;

        public Vector3 StoreSpot(Member m)
        {
            var c = StoreAt;
            var d = new Vector3(m.Position.x - c.x, 0f, m.Position.z - c.z);
            d = d.sqrMagnitude < 0.1f ? Vector3.forward : d.normalized;
            float r = (Store != null ? Buildings.Of(BuildingKind.Store).radius : 1.2f) + 0.6f + m.Radius * 0.5f;
            return finder.Snap(c + d * r, 3f, out var spot) ? spot : c;
        }

        Transform heapRoot;
        readonly Transform[] heaps = new Transform[4];
        readonly int[] heapLevel = new int[4];

        /// The goods can be seen: a heap of each, bigger the more there is.
        void Heaps()
        {
            if (game == null) return;
            if (heapRoot == null)
            {
                heapRoot = new GameObject("goods").transform;
                heapRoot.SetParent(transform, false);
            }
            bool stored = Store != null;
            heapRoot.SetPositionAndRotation(stored ? Store.at + Vector3.up * 0.52f : StoreAt, stored ? Store.model.rotation : Quaternion.identity);
            for (int i = 0; i < 4; i++)
            {
                int level = goods[i] == 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(goods[i] * 5f / SmallStore), 1, 5);
                var spot = heapRoot.TransformPoint(new Vector3(i % 2 == 0 ? -0.75f : 0.75f, 0f, i < 2 ? -0.6f : 0.6f));
                if (!stored) spot.y = Island.Height(spot.x, spot.z);
                if (heaps[i] != null) heaps[i].position = spot;
                if (level == heapLevel[i]) continue;
                heapLevel[i] = level;
                if (heaps[i] != null) CellAssets.Kill(heaps[i].gameObject);
                heaps[i] = null;
                if (level == 0) continue;
                heaps[i] = new GameObject(((Good)i).ToString().ToLowerInvariant()).transform;
                heaps[i].SetParent(heapRoot, false);
                heaps[i].position = spot;
                heaps[i].localScale = Vector3.one * 0.9f;
                Piece(heaps[i], "heap", JobWear.GoodMesh((Good)i, level), CellAssets.part, JobWear.GoodColor((Good)i));
            }
        }

        // ---------- Jobs ----------

        public int CountOf(Job j) => members.Count(m => !m.chief && m.grown >= 1f && m.job == j);

        /// One more or one fewer with this job. More: somebody without a job gets it. False if nobody can.
        public bool Change(Job job, int by)
        {
            var from = by > 0 ? Job.None : job;
            var to = by > 0 ? job : Job.None;
            // Rather one with nothing in its hands; the last one to join first.
            Member who = null;
            foreach (var m in members)
                if (!m.chief && m.grown >= 1f && m.job == from && (who == null || m.load == 0 || who.load > 0)) who = m;
            if (who == null) return false;
            GiveJob(who, to);
            return true;
        }

        public void GiveJob(Member m, Job job)
        {
            if (m.chief || m.grown < 1f || m.job == job) return;
            m.job = job;
            m.gameObject.name = job == Job.None ? "member" : job.ToString().ToLowerInvariant();
            m.wear.Show(job);
            m.NewJob();
        }

        /// What a member's job has it do next, and where it stands for that. False: nothing (or it's night).
        public bool NextWork(Member m, out Worksite site, out Vector3 spot)
        {
            site = null;
            spot = default;
            if (game == null || m.chief || m.grown < 1f || Night && m.job != Job.Guard) return false;
            Worksite Get(Work w, Good g, out Vector3 p)
            {
                p = default;
                if (Count(g) >= Limit) return null;
                // What grew in a garden first; then fruit or fish, whichever is nearer.
                if (w == Work.Fruit) return game.sites.Nearest(Work.Garden, m, out p) ?? game.sites.Nearest(w, m, out p, Work.Fish);
                return game.sites.Nearest(w, m, out p);
            }
            switch (m.job)
            {
                case Job.Gatherer:
                    bool shells = Count(Good.Shell) * ShellShare < Count(Good.Food);
                    site = shells ? Get(Work.Shell, Good.Shell, out spot) : Get(Work.Fruit, Good.Food, out spot);
                    if (site == null) site = shells ? Get(Work.Fruit, Good.Food, out spot) : Get(Work.Shell, Good.Shell, out spot);
                    break;
                case Job.Hunter:
                    site = Get(Work.Hunt, Good.Food, out spot);
                    break;
                case Job.Builder:
                    site = game.sites.Nearest(Work.Build, m, out spot);
                    if (site != null) break;
                    bool stone = Count(Good.Stone) * StoneShare < Count(Good.Wood);
                    site = stone ? Get(Work.Stone, Good.Stone, out spot) : Get(Work.Wood, Good.Wood, out spot);
                    if (site == null) site = stone ? Get(Work.Wood, Good.Wood, out spot) : Get(Work.Stone, Good.Stone, out spot);
                    break;
            }
            return site != null;
        }

        /// A member's own place by the fire.
        public bool Seat(Member m, out Vector3 spot)
        {
            int i = members.IndexOf(m);
            float a = i * 2.39996f, r = FireRing * 0.75f + (i % 3) * 1.5f;
            return finder.Snap(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, 3f, out spot);
        }

        // ---------- Eggs ----------

        /// Why no egg can be laid now, or null if one can.
        public string NoEgg => members.Count + eggs.Count >= MaxMembers ? "Your tribe is as big as it can be."
            : members.Count + eggs.Count >= Beds ? "No free bed. Build a hut first."
            : Count(Good.Food) < EggFood ? "An egg costs " + EggFood + " food." : null;

        public bool LayEgg()
        {
            if (NoEgg != null || !Pay((Good.Food, EggFood))) return false;
            float a = (members.Count + eggs.Count) * 1.3f + 0.6f;
            var spot = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f;
            spot.y = Island.Height(spot.x, spot.z);
            var egg = new GameObject("egg").transform;
            egg.SetParent(transform, false);
            egg.position = spot;
            Piece(egg, "shell", MeshKit.Cached("tribeEgg", b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.up * 0.4f, Vector3.zero, new Vector3(0.33f, 0.45f, 0.33f)), 12, 8)), CellAssets.part, new Color(1f, 0.95f, 0.8f));
            Piece(egg, "specks", MeshKit.Cached("tribeEggSpecks", b =>
            {
                for (int i = 0; i < 12; i++)
                {
                    var d = Quaternion.Euler(-60f + i * 37f % 120f, i * 137.5f, 0f) * Vector3.forward;
                    MeshKit.Sphere(b, MeshKit.TRS(Vector3.up * 0.4f + new Vector3(d.x * 0.32f, d.y * 0.44f, d.z * 0.32f), Vector3.zero, Vector3.one * 0.045f), 5, 3);
                }
            }), CellAssets.part, new Color(0.85f, 0.7f, 0.5f));
            eggs.Add(new Egg { model = egg, left = EggTime });
            return true;
        }

        void Hatch(Egg egg)
        {
            var spot = egg.model.position;
            eggs.Remove(egg);
            CellAssets.Kill(egg.model.gameObject);
            var m = game.Join(this, members[0].body.design, Job.None);
            if (finder.Snap(spot, 3f, out spot)) m.transform.position = m.goal = spot;
            m.Grow(0f);
            game.hud.Toast("An egg hatched! The young one can work when it has grown up.", 5f);
        }

        // ---------- Time passes ----------

        public void Finished(Building b)
        {
            game.sites.all.Remove(b.site);
            Heaps();
            LayPaths();
            if (b.kind == BuildingKind.Garden)
            {
                float r = Buildings.Of(b.kind).radius;
                b.site = new Worksite { work = Work.Garden, building = b, at = b.at, radius = r, middle = b.at + Vector3.up * 0.6f, size = r };
                game.sites.all.Insert(0, b.site);
            }
            else if (b.kind == BuildingKind.Bridge)
            {
                finder.bridges.Add(new WayFinder.Strip { a = b.at, b = b.far, width = Buildings.BridgeWidth });
                finder.Changed((b.at + b.far) * 0.5f, (b.far - b.at).magnitude * 0.5f + 3f);
            }
            game.hud.Toast(b.kind switch
            {
                BuildingKind.Hut => "The hut is ready: " + HutBeds + " more beds.",
                BuildingKind.Store => "The store is ready: room for " + BigStore + " of everything.",
                BuildingKind.Garden => "The garden is ready. Gatherers will pick what grows in it.",
                _ => "The bridge is ready: straight over the lake!",
            }, 5f);
        }

        public void Step(float dt)
        {
            if (game == null) return;
            clock += dt;
            FireLight(dt);
            stone.Step(dt);
            StepFlying(dt);
            foreach (var b in buildings) if (b.kind == BuildingKind.Garden && b.Done) game.buildings.Grow(b, dt);
            eaten += members.Count * dt / EatTime;
            while (eaten >= 1f)
            {
                eaten -= 1f;
                if (Pay((Good.Food, 1))) continue;
                eaten = 0f;
                break;
            }
            if (Hungry && !warned) game.hud.Toast("The food is gone! Everyone is slow and weak until there is more.", 6f);
            warned = Hungry;
            for (int i = eggs.Count - 1; i >= 0; i--)
            {
                var e = eggs[i];
                e.left -= dt;
                // It wobbles when it is nearly time.
                float k = Mathf.InverseLerp(8f, 0f, e.left);
                e.model.localRotation = Quaternion.Euler(Mathf.Sin(clock * 17f) * 9f * k, 0f, Mathf.Cos(clock * 13f) * 9f * k);
                if (e.left <= 0f) Hatch(e);
            }
            foreach (var m in members)
            {
                if (m.grown >= 1f) continue;
                m.Grow(m.grown + dt / Member.GrowTime);
                if (m.grown >= 1f) game.hud.Toast("A young one has grown up. Give it a job on the left.", 6f);
            }
        }

        Transform fire;
        Light lamp;
        static readonly Color FireColor = new Color(1f, 0.55f, 0.22f);

        /// The fire flickers, and lights up the village, most of all at night.
        void FireLight(float dt)
        {
            if (fire == null) return;
            if (lamp == null)
            {
                lamp = new GameObject("firelight").AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.transform.SetParent(fire, false);
                lamp.transform.localPosition = Vector3.up * 2.2f;
                lamp.range = 30f;
                lamp.color = FireColor;
                lamp.shadows = LightShadows.None;
            }
            float flicker = 1f + 0.09f * Mathf.Sin(clock * 9.1f) + 0.07f * Mathf.Sin(clock * 14.7f + 1f), night = game.day.Night;
            lamp.intensity = Mathf.Lerp(2f, 26f, night) * flicker;
            var p = lamp.transform.position;
            Shader.SetGlobalVector("_SporkFireAt", new Vector4(p.x, p.y, p.z, 30f));
            Shader.SetGlobalColor("_SporkFireColor", FireColor.linear * (Mathf.Lerp(0.15f, 2.2f, night) * flicker));
            foreach (Transform t in fire)
                if (t.name.StartsWith("fireO") || t.name.StartsWith("fireI"))
                    t.localScale = new Vector3(1f, 1f + 0.16f * Mathf.Sin(clock * (t.name == "fireOuter" ? 8f : 11f)), 1f);
        }
    }
}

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
        /// How many kinds of goods there are, each with its own heap.
        public const int Kinds = (int)Good.Food;
        readonly int[] goods = new int[Kinds];

        public const int MaxMembers = 20, FireBeds = 5, HutBeds = 4, SmallStore = 50, BigStore = 100, EggFood = 10;
        public const float EggTime = 40f, EatTime = 120f;
        /// A shell or a stone is wanted less often than a fruit or a log: this many times less.
        const int ShellShare = 3, StoneShare = 2;

        float eaten, clock;
        bool warned;

        /// Which of TribeColours is this tribe's own (its chief's looks decide, unless it was set before; -1: not known yet).
        public int colour = -1;
        public Color Colour => TribeColours.All[Mathf.Max(0, colour)];
        public int Count(Good g) => g == Good.Food ? goods[(int)Good.Fruit] + goods[(int)Good.Meat] : goods[(int)g];
        public int Limit => buildings.Exists(b => b.kind == BuildingKind.Store && b.Done) ? BigStore : SmallStore;
        public int Beds => FireBeds + HutBeds * buildings.Count(b => b.kind == BuildingKind.Hut && b.Done);
        public bool Hungry => game != null && Count(Good.Food) == 0;
        public bool Night => (game != null ? game : guests) is TribeStageGame g && g != null && g.day.Night > 0.5f;
        /// The pack that lives with you, or strangers: guests of this game, who sit by the fire at night too.
        public TribeStageGame guests;

        /// has: how much of each, in the order of Good (an older save knows fewer kinds).
        public void StartLife(TribeStageGame g, params int[] has)
        {
            game = g;
            for (int i = 0; i < Kinds && i < has.Length; i++) goods[i] = has[i];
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
        public int Carries(Worksite s) => s.work == Work.Dropped ? s.much : s.Brings * (s.work == Work.Hunt && Knows(Idea.Cooking) ? 2 : 1) * (Knows(Idea.Baskets) ? 2 : 1);

        /// The hides that come along with a hunter's meat.
        public int Hides(Worksite s) => s.work == Work.Hunt ? Knows(Idea.Baskets) ? 4 : 2 : 0;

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

        /// Flat stones from the fire to every building, once they have thought of paths.
        void LayPaths()
        {
            if (!Knows(Idea.Paths)) return;
            if (paths != null)
            {
                var old = paths.GetComponentInChildren<MeshFilter>();
                if (old != null) CellAssets.Kill(old.sharedMesh);
                CellAssets.Kill(paths.gameObject);
            }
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
            foreach (var o in buildings) if (o.kind != BuildingKind.Bridge) Way(o.at, Buildings.Of(o.kind).radius);
            if (n > 0) Piece(paths, "stones", b.Build("paths"), CellAssets.part, Color.Lerp(Island.RockColor, Color.white, 0.25f));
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
            if (g == Good.Food) g = Good.Fruit;
            goods[(int)g] = Mathf.Min(Limit, goods[(int)g] + much);
            Heaps();
        }

        public bool Has(params (Good good, int much)[] price) => price.All(p => Count(p.good) >= p.much);

        /// Takes what something costs, or nothing at all if there isn't enough.
        public bool Pay(params (Good good, int much)[] price)
        {
            if (!Has(price)) return false;
            foreach (var p in price)
            {
                if (p.good != Good.Food) { goods[(int)p.good] -= p.much; continue; }
                for (int i = 0; i < p.much; i++) goods[(int)(Count(Good.Meat) > Count(Good.Fruit) ? Good.Meat : Good.Fruit)]--;
            }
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

        /// Nobody sees the heaps during the night of the first fire.
        public bool HeapsShown => heapRoot != null && heapRoot.gameObject.activeSelf;
        public void ShowHeaps(bool on) { if (heapRoot != null) heapRoot.gameObject.SetActive(on); }

        Transform heapRoot;
        readonly Transform[] heaps = new Transform[Kinds];
        readonly int[] heapLevel = new int[Kinds];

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
            for (int i = 0; i < Kinds; i++)
            {
                int level = goods[i] == 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(goods[i] * 5f / SmallStore), 1, 5);
                var spot = heapRoot.TransformPoint(new Vector3((i % 3 - 1) * 1.15f, 0f, i < 3 ? -0.62f : 0.62f));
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
                heaps[i].localScale = Vector3.one * 0.78f;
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
                bool room = Count(g) < Limit;
                if (w == Work.Fruit)
                {
                    // What grew in a garden first; then fruit or fish, whichever is nearer (and there is room for).
                    bool fish = Count(Good.Meat) < Limit;
                    if (!room) return fish ? game.sites.Nearest(Work.Fish, m, out p) : null;
                    return game.sites.Nearest(Work.Garden, m, out p) ?? game.sites.Nearest(w, m, out p, fish ? Work.Fish : Work.Think);
                }
                if (!room && (w != Work.Hunt || Count(Good.Hide) >= Limit)) return null;
                return game.sites.Nearest(w, m, out p);
            }
            // Whatever was dropped in a fight goes back to the store first (when there is no fight any more).
            if (m.job != Job.Guard && !game.fights.Danger && (site = game.sites.Nearest(Work.Dropped, m, out spot)) != null) return true;
            switch (m.job)
            {
                case Job.Gatherer:
                    bool shells = Count(Good.Shell) * ShellShare < Count(Good.Food);
                    site = shells ? Get(Work.Shell, Good.Shell, out spot) : Get(Work.Fruit, Good.Fruit, out spot);
                    if (site == null) site = shells ? Get(Work.Fruit, Good.Fruit, out spot) : Get(Work.Shell, Good.Shell, out spot);
                    break;
                case Job.Hunter:
                    site = Get(Work.Hunt, Good.Meat, out spot);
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
            int i = members.IndexOf(m) + (guests != null ? MaxMembers : 0);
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
            PutEgg(spot, EggTime);
            return true;
        }

        void PutEgg(Vector3 spot, float left)
        {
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
            eggs.Add(new Egg { model = egg, left = left });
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

        public void Finished(Building b, bool tell = true)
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
            else if (b.kind == BuildingKind.Thinking) stone.Raised(b);
            else if (b.kind == BuildingKind.Bridge)
            {
                finder.bridges.Add(new WayFinder.Strip { a = b.at, b = b.far, width = Buildings.BridgeWidth });
                finder.Changed((b.at + b.far) * 0.5f, (b.far - b.at).magnitude * 0.5f + 3f);
            }
            else if (b.kind == BuildingKind.Wall)
            {
                var wall = Buildings.WallOf(b);
                finder.walls.AddRange(wall.Strips());
                finder.Changed(at, wall.radius + 3f);
                // Whoever stands right where it is steps inside.
                foreach (var m in game.everyone)
                {
                    var d = new Vector3(m.Position.x - at.x, 0f, m.Position.z - at.z);
                    if (!m.aboard && Mathf.Abs(d.magnitude - wall.radius) < VillageWall.Thick + m.Radius && finder.Snap(at + d.normalized * (wall.radius - 2.5f), 5f, out var p)) m.transform.position = p;
                }
            }
            if (tell) game.hud.Toast(b.kind switch
            {
                BuildingKind.Hut => "The hut is ready: " + HutBeds + " more beds.",
                BuildingKind.Store => "The store is ready: room for " + BigStore + " of everything.",
                BuildingKind.Thinking => "The thinking stone is ready. Click it, and try two things together!",
                BuildingKind.Garden => "The garden is ready. Gatherers will pick what grows in it.",
                BuildingKind.Wall => "The wall is ready! Raiders have to come through a gate now.",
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

        Transform flames;
        Firelight lamp;
        /// How big the fire is (1 as always), and a burning branch that gives the light instead, before there is a fire.
        public float burning = 1f;
        public Vector3? torch;

        /// Only the fire moves (while the first fire is being lit).
        public void Flicker(float dt)
        {
            clock += dt;
            FireLight(dt);
        }

        /// The fire flickers, and lights up the village, most of all at night.
        void FireLight(float dt)
        {
            if (flames == null) return;
            // (The strangers' fires only flicker: the light goes to the fire nearest to what you look at.)
            if (game == null) { Firelight.Flicker(flames, clock, burning); return; }
            if (lamp == null) lamp = new Firelight(flames.parent);
            lamp.Set(torch ?? game.strangers.NearestFire(game.view.focus, at) + Vector3.up * 2.2f, game.day.Night, torch.HasValue ? 0.4f : burning, clock);
            Firelight.Flicker(flames, clock, burning);
        }
    }
}

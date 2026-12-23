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
        public static readonly Good[] Foods = { Good.Fruit, Good.Meat, Good.Fish };
        public int Count(Good g) => g == Good.Food ? goods[(int)Good.Fruit] + goods[(int)Good.Meat] + goods[(int)Good.Fish] : goods[(int)g];
        /// What there is most of to eat.
        public Good MostFood
        {
            get
            {
                var most = Good.Fruit;
                foreach (var g in Foods) if (goods[(int)g] > goods[(int)most]) most = g;
                return most;
            }
        }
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

        /// Is there a finished building of this kind?
        public bool Stands(BuildingKind kind) => buildings.Exists(b => b.kind == kind && b.Done);

        /// Does an idea do its work? One that belongs in a hut only does once that hut stands.
        public bool Uses(Idea idea) => Knows(idea) && (!(Ideas.HutOf(idea) is BuildingKind hut) || Stands(hut));

        /// Something new for the huts: their things are laid out again, and the fish can be seen if there is a hut to fish from.
        void FillHuts()
        {
            game.sites.fishing = Stands(BuildingKind.Fishing);
            foreach (var b in buildings) if (WorkHuts.Is(b.kind) && b.Done) game.buildings.LayTools(b);
        }

        /// How much one brings from some work: twice as much meat once they can cook, twice as much of all with baskets.
        public int Carries(Worksite s) => s.work == Work.Dropped ? s.much : s.Brings * (s.work == Work.Hunt && Uses(Idea.Cooking) ? 2 : 1) * (Uses(Idea.Baskets) ? 2 : 1);

        /// How much longer some work takes: without rods they scoop up fish with a net.
        public const float NetSlow = 4f;
        public float Slow(Worksite s) => s.work == Work.Fish && !Uses(Idea.Fishing) ? NetSlow : 1f;

        /// The hides that come along with a hunter's meat.
        public int Hides(Worksite s) => s.work == Work.Hunt ? Uses(Idea.Baskets) ? 4 : 2 : 0;

        /// How much faster they walk here: on the paths in and round the village.
        public const float PathSpeed = 4f / 3f;
        public float PathPace(Vector3 p) => Knows(Idea.Paths) && new Vector2(p.x - at.x, p.z - at.z).sqrMagnitude < Buildings.Farthest * Buildings.Farthest ? PathSpeed : 1f;

        /// Something was just thought of.
        public void Learned(Idea idea)
        {
            if (idea == Idea.Fishing) foreach (var m in members) if (m.wear.Shown == Job.Fisher) m.wear.Refresh();
            if (Ideas.HutOf(idea).HasValue) FillHuts();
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

        Transform mats;
        int matsFor;

        /// A round woven mat by the fire for each member, where it sits in the evening. Every other ring is in the tribe's colour.
        public void LayMats()
        {
            if (!HasFire || members.Count == matsFor) return;
            matsFor = members.Count;
            if (mats != null)
            {
                foreach (var f in mats.GetComponentsInChildren<MeshFilter>()) CellAssets.Kill(f.sharedMesh);
                CellAssets.Kill(mats.gameObject);
            }
            mats = new GameObject("mats").transform;
            mats.SetParent(transform, false);
            MeshKit.Builder straw = new MeshKit.Builder(), dyed = new MeshKit.Builder();
            for (int i = 0; i < members.Count; i++)
            {
                if (!Seat(members[i], out var p)) continue;
                p.y = Island.Height(p.x, p.z);
                var on = Matrix4x4.TRS(p - at, Quaternion.FromToRotation(Vector3.up, Island.Normal(p.x, p.z)) * Quaternion.Euler(-90f, i * 40f, 0f), Vector3.one);
                float wide = 0.62f + 0.05f * (i % 3);
                for (int ring = 0; ring < 4; ring++) MeshKit.Cone(ring % 2 == 0 ? dyed : straw, on, 18, wide * (1f - ring * 0.23f), 0.03f + ring * 0.008f, wide * (0.97f - ring * 0.23f));
            }
            Piece(mats, "mats", straw.Build("straw mats"), CellAssets.part, StrangerHuts.Thatch);
            Piece(mats, "mats", dyed.Build("dyed mats"), CellAssets.part, Color.Lerp(Colour, StrangerHuts.Thatch, 0.25f));
            // (They lie flat: no shadow.)
            foreach (var r in mats.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
                for (int i = 0; i < p.much; i++) goods[(int)MostFood]--;
            }
            Heaps();
            return true;
        }

        Building Store => buildings.Find(b => b.kind == BuildingKind.Store && b.Done);
        /// The first hut: the goods lie under its shed.
        Building Home => buildings.Find(b => b.kind == BuildingKind.Hut && b.Done);
        /// Where the goods are brought: to the shed of the first hut. As long as there is none, to the store, or to a spot in the
        /// open near the fire.
        public Vector3 StoreAt => Home is Building h ? h.at + h.model.rotation * StrangerHuts.HomeShedMiddle : Store != null ? Store.at : at + new Vector3(-3.2f, 0f, 1.6f);
        public float StoreReach => Home != null ? 4f : Store != null ? Buildings.Of(BuildingKind.Store).radius + 1.8f : 3.2f;

        public Vector3 StoreSpot(Member m)
        {
            var c = StoreAt;
            if (Home is Building h)
            {
                // Along the open side of the shed, as near as they can to where they come from.
                Vector3 open = h.model.rotation * Vector3.right, from = m.Position - h.at;
                open.y = from.y = 0f;
                // (Not all of them on the same spot.)
                float turn = Mathf.Clamp(Vector3.SignedAngle(open, from, Vector3.up) + (members.IndexOf(m) % 4 - 1.5f) * 12f, -40f, 40f);
                var by = h.at + Quaternion.Euler(0f, turn, 0f) * open.normalized * (Buildings.Of(BuildingKind.Hut).radius + 0.5f + m.Radius * 0.5f);
                return finder.Snap(by, 3f, out var stand) ? stand : c;
            }
            var d = new Vector3(m.Position.x - c.x, 0f, m.Position.z - c.z);
            d = d.sqrMagnitude < 0.1f ? Vector3.forward : d.normalized;
            float r = (Store != null ? Buildings.Of(BuildingKind.Store).radius : 1.2f) + 0.6f + m.Radius * 0.5f;
            return finder.Snap(c + d * r, 3f, out var spot) ? spot : c;
        }

        /// Nobody sees the heaps during the night of the first fire.
        public bool HeapsShown => heapRoot != null && heapRoot.gameObject.activeSelf;
        public void ShowHeaps(bool on) { if (heapRoot != null) heapRoot.gameObject.SetActive(on); }

        Transform heapRoot, storeRoot;
        readonly Transform[] heaps = new Transform[Kinds], stored = new Transform[Kinds];
        readonly int[] heapLevel = new int[Kinds], storedLevel = new int[Kinds];
        /// The first hut's shed when the goods were last laid out, and the jars that stand in the others'.
        readonly Dictionary<Building, Transform> jars = new Dictionary<Building, Transform>();

        /// The goods can be seen: a heap of each, bigger the more there is.
        void Heaps()
        {
            if (game == null) return;
            if (heapRoot == null)
            {
                heapRoot = new GameObject("goods").transform;
                heapRoot.SetParent(transform, false);
            }
            if (storeRoot == null)
            {
                storeRoot = new GameObject("stored goods").transform;
                storeRoot.SetParent(heapRoot, false);
            }
            Building home = Home, store = Store;
            // Under the shed lies all there is, up to what it has room for; the store has what is too much for it. Without a hut
            // everything is in the store, or else by the fire.
            var place = home ?? store;
            if (place != null) heapRoot.SetPositionAndRotation(place.at + (home == null ? Vector3.up * 0.52f : Vector3.zero), place.model.rotation);
            else heapRoot.SetPositionAndRotation(StoreAt, Quaternion.identity);
            if (store != null) storeRoot.SetPositionAndRotation(store.at + Vector3.up * 0.52f, store.model.rotation);
            for (int i = 0; i < Kinds; i++)
            {
                Vector3 table = new Vector3((i % 4 - 1.5f) * 0.95f, 0f, i < 4 ? -0.62f : 0.62f);
                Vector3 spot = heapRoot.TransformPoint(home != null ? StrangerHuts.HomeShed(i) : table);
                if (home != null || store == null) spot.y = Island.Height(spot.x, spot.z);
                Lay(heaps, heapLevel, i, goods[i], heapRoot, spot, home != null ? 90f : 0f, home != null ? 0.56f : 0.68f);
                Lay(stored, storedLevel, i, home != null && store != null ? goods[i] - SmallStore : 0, storeRoot, storeRoot.TransformPoint(table), 0f, 0.68f);
            }
            foreach (var gone in jars.Keys.Where(b => b == home || !buildings.Contains(b)).ToList())
            {
                if (jars[gone] != null) CellAssets.Kill(jars[gone].gameObject);
                jars.Remove(gone);
            }
            foreach (var b in buildings) if (b.kind == BuildingKind.Hut && b.Done && b != home && !jars.ContainsKey(b)) jars[b] = StrangerHuts.Jars(b.model);
        }

        /// One heap: as big as there is much, and only made anew when that changes.
        void Lay(Transform[] all, int[] levels, int i, int much, Transform root, Vector3 spot, float turn, float size)
        {
            int level = much <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(much * 5f / SmallStore), 1, 5);
            if (level != levels[i])
            {
                levels[i] = level;
                if (all[i] != null) CellAssets.Kill(all[i].gameObject);
                all[i] = null;
                if (level > 0)
                {
                    all[i] = new GameObject(((Good)i).ToString().ToLowerInvariant()).transform;
                    all[i].SetParent(root, false);
                    Piece(all[i], "heap", JobWear.GoodMesh((Good)i, level), CellAssets.part, JobWear.GoodColor((Good)i));
                }
            }
            if (all[i] == null) return;
            all[i].position = spot;
            all[i].localRotation = Quaternion.Euler(0f, turn, 0f);
            all[i].localScale = Vector3.one * size;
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
                    // What grew in a garden first.
                    return !room ? null : game.sites.Nearest(Work.Garden, m, out p) ?? game.sites.Nearest(w, m, out p);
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
                case Job.Fisher:
                    site = Get(Work.Fish, Good.Fish, out spot);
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

        /// With a free bed to keep it warm in, an egg hatches in half the time.
        public bool FreeBed => members.Count + eggs.Count < Beds;

        /// Why no egg can be laid now, or null if one can.
        public string NoEgg => members.Count + eggs.Count >= MaxMembers ? "Your tribe is as big as it can be."

            : Count(Good.Food) < EggFood ? "An egg costs " + EggFood + " food." : null;

        public bool LayEgg()
        {
            if (NoEgg != null || !Pay((Good.Food, EggFood))) return false;
            float a = (members.Count + eggs.Count) * 1.3f + 0.6f;
            var spot = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f;
            spot.y = Island.Height(spot.x, spot.z);
            PutEgg(spot, FreeBed ? EggTime * 0.5f : EggTime);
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
            else if (WorkHuts.Is(b.kind)) FillHuts();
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
                BuildingKind.Hut => "The hut is ready: " + HutBeds + " more beds, and eggs hatch faster with a free one." + (b == Home ? " Your goods lie under its shed." : ""),
                BuildingKind.Gathering => "The gathering hut is ready! " + Kept(b.kind),
                BuildingKind.Hunting => "The hunting hut is ready! " + Kept(b.kind),
                BuildingKind.Fishing => "The fishing hut is ready! " + Kept(b.kind),
                BuildingKind.Feast => "The feast ground is ready! A tribe that gave you all its hearts can be invited now.",
                BuildingKind.Store => "The store is ready: room for " + BigStore + " of everything.",
                BuildingKind.Thinking => "The thinking stone is ready. Click it, and try two things together!",
                BuildingKind.Garden => "The garden is ready. Gatherers will pick what grows in it.",
                BuildingKind.Wall => "The wall is ready! Raiders have to come through a gate now.",
                _ => "The bridge is ready: straight over the lake!",
            }, 5f);
        }

        /// What a hut is good for, and what is kept in it and helps from now on.
        string Kept(BuildingKind hut)
        {
            string has = string.Join(", ", Ideas.In(hut).Where(Knows).Select(i => Ideas.Name(i).ToLowerInvariant()));
            return "Pick members and click it: they become " + WorkHuts.JobOf(hut).ToString().ToLowerInvariant() + "s." + (has != "" ? " In it now: " + has + "." : "");
        }

        public void Step(float dt)
        {
            if (game == null) return;
            clock += dt;
            FireLight(dt);
            stone.Step(dt);
            StepFlying(dt);
            LayMats();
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

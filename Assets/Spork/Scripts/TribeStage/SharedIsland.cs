using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What friendship does to the island: trodden paths grow between the villages of friends, somebody walks over for a visit
    /// now and then, and both villages show the colours of both.
    public class SharedIsland : MonoBehaviour
    {
        /// How long a path takes to grow, how wide it counts as walking on it, and how often somebody sets off on each.
        public const float GrowTime = 120f, OnPath = 2.6f, VisitEvery = 45f;
        const int Parts = 24;
        const float Cell = 1.5f;

        public class Road
        {
            public Village a, b;
            /// The way, a point every meter or so.
            public readonly List<Vector3> points = new List<Vector3>();
            public float grown, nextVisit;
            /// How much of it lies there now, in Parts.
            public int laid = -1;
            public int visits;
        }

        public readonly List<Road> roads = new List<Road>();
        /// Goes up when more of a path lies there (the worn earth is painted anew then).
        public int Laid { get; private set; }
        readonly HashSet<Vector2Int> trodden = new HashSet<Vector2Int>();
        TribeStageGame game;
        float clock, nextLook;

        public void Init(TribeStageGame g) => game = g;

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        static Vector2Int CellOf(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));

        /// Is there a trodden path here?
        public bool On(Vector3 p) => trodden.Count > 0 && trodden.Contains(CellOf(p));

        static bool IsFriend(StrangerTribe t) => t.Standing == Standing.Friend && t.village != null;

        public void Step(float dt)
        {
            clock += dt;
            foreach (var t in game.strangers.tribes) if (IsFriend(t)) t.friends += dt;
            if (clock >= nextLook)
            {
                nextLook = clock + 0.5f;
                Join();
                Colours();
            }
            foreach (var r in roads)
            {
                r.grown = Mathf.Clamp01(Mathf.Min(Since(r.a), Since(r.b)) / GrowTime);
                int now = Mathf.FloorToInt(r.grown * Parts);
                if (now != r.laid)
                {
                    if (now == Parts && r.laid >= 0 && (r.a == game.home || r.b == game.home))
                        game.hud.Event("There is a path to the " + (r.a == game.home ? r.b : r.a).title + " now. Everybody walks faster on it.", 6f);
                    r.laid = now;
                    Tread();
                }
                if (r.grown >= 1f && clock >= r.nextVisit) Visit(r);
            }
        }

        float Since(Village v) => v.tribe == null ? GrowTime : v.tribe.friends;

        // ---------- The paths ----------

        /// A path between every two villages of friends that have none yet. (One way is looked for at a time.)
        void Join()
        {
            var all = new List<Village> { game.home };
            foreach (var t in game.strangers.tribes) if (IsFriend(t)) all.Add(t.village);
            for (int i = 0; i < all.Count; i++)
                for (int k = i + 1; k < all.Count; k++)
                {
                    var (a, b) = (all[i], all[k]);
                    if (roads.Exists(r => r.a == a && r.b == b)) continue;
                    var road = new Road { a = a, b = b, nextVisit = clock + 10f };
                    Survey(road);
                    roads.Add(road);
                    return;
                }
        }

        /// The way people walk, with its corners rounded off.
        void Survey(Road r)
        {
            r.points.Clear();
            var d = (r.b.at - r.a.at).normalized;
            if (!game.finder.Snap(r.a.at + d * 6f, 8f, out var from) || !game.finder.Snap(r.b.at - d * 6f, 8f, out var to)) return;
            var way = new List<Vector3>();
            if (!game.finder.Find(from, to, way)) return;
            var line = new List<Vector3> { r.a.at, from };
            line.AddRange(way);
            line.Add(r.b.at);
            for (int k = 0; k < 2; k++)
            {
                var round = new List<Vector3> { line[0] };
                for (int i = 0; i + 1 < line.Count; i++)
                {
                    // (Long straight bits keep their middle.)
                    float cut = Mathf.Min(0.25f, 3f / Mathf.Max(0.01f, Flat(line[i], line[i + 1])));
                    round.Add(Vector3.Lerp(line[i], line[i + 1], cut));
                    round.Add(Vector3.Lerp(line[i], line[i + 1], 1f - cut));
                }
                round.Add(line[line.Count - 1]);
                line = round;
            }
            float left = 0f;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                float far = Flat(line[i], line[i + 1]);
                for (; left < far; left += 1f) r.points.Add(Vector3.Lerp(line[i], line[i + 1], left / far));
                left -= far;
            }
            r.points.Add(line[line.Count - 1]);
        }

        /// Does this much of the way lie there? (It grows from both ends to the middle.)
        static bool Lies(Road r, int i) => Mathf.Min(i, r.points.Count - 1 - i) <= r.laid * 0.5f / Parts * r.points.Count && r.laid > 0;

        void Tread()
        {
            Laid++;
            trodden.Clear();
            int wide = Mathf.CeilToInt(OnPath / Cell);
            foreach (var r in roads)
                for (int i = 0; i < r.points.Count; i++)
                {
                    if (!Lies(r, i)) continue;
                    var c = CellOf(r.points[i]);
                    for (int x = -wide; x <= wide; x++)
                        for (int z = -wide; z <= wide; z++)
                            if ((x * x + z * z) * Cell * Cell <= OnPath * OnPath) trodden.Add(new Vector2Int(c.x + x, c.y + z));
                }
        }

        /// Paints the paths into the worn earth.
        public void Wear(LandLook look)
        {
            const int bit = 3;
            foreach (var r in roads)
                for (int i = 0; i + bit < r.points.Count; i += bit)
                    if (Lies(r, i)) look.WearPath(r.points[i], r.points[i + bit], 1.3f + 0.25f * Mathf.Sin(i * 0.37f), 0.92f);
        }

        // ---------- Visits ----------

        /// One of a village walks over to the other: by day, and only somebody with nothing more important to do.
        void Visit(Road r)
        {
            r.nextVisit = clock + VisitEvery;
            if (game.day.Night > 0.3f || game.strangers.Feasting != null || game.fights.Danger || r.points.Count == 0) return;
            var (from, to) = r.visits % 2 == 0 ? (r.b, r.a) : (r.a, r.b);
            r.visits++;
            var who = from.members.FindLast(m => m.CanFight && !m.chief && m.state == Member.State.Working && m.task == Member.Task.None && m.load == 0 && (from != game.home || m.job == Job.None && !game.party.Has(m)));
            if (who != null) who.Visit(to);
        }

        // ---------- Colours ----------

        class Banner { public Transform hut, model; public Village of; public Color with; }
        readonly List<Banner> banners = new List<Banner>();
        public int BannersIn(Village v) => banners.FindAll(b => b.of == v && b.model != null).Count;

        void Colours()
        {
            var friends = game.strangers.tribes.FindAll(IsFriend);
            if (friends.Count == 0) return;
            // (A hut that was taken down took its banner with it.)
            banners.RemoveAll(b => b.hut == null || b.model == null);
            int n = 0;
            foreach (var b in game.home.buildings)
            {
                if (b.kind != BuildingKind.Hut) continue;
                var t = friends[n++ % friends.Count];
                if (b.Done) Hang(b.model, game.home, t.Colour, t.friends, Buildings.Of(b.kind).radius);
            }
            foreach (var t in friends)
            {
                foreach (var hut in t.models) Hang(hut, t.village, game.home.Colour, t.friends, StrangerHuts.Radius);
                foreach (var m in t.village.members) m.wear.Bond(t.Colour, game.home.Colour);
            }
            for (int i = 0; i < game.home.members.Count; i++) game.home.members[i].wear.Bond(game.home.Colour, friends[i % friends.Count].Colour);
        }

        /// A banner in stripes of both colours beside a hut. It goes up while the path grows.
        void Hang(Transform hut, Village of, Color with, float since, float radius)
        {
            float up = Mathf.SmoothStep(0f, 1f, (since - 10f) / 6f);
            if (up <= 0f || hut == null) return;
            var b = banners.Find(o => o.hut == hut);
            if (b == null) banners.Add(b = new Banner { hut = hut, of = of });
            if (b.model == null || b.with != with)
            {
                if (b.model != null) CellAssets.Kill(b.model.gameObject);
                b.with = with;
                b.model = BannerModel(hut, of.Colour, with);
                b.model.localPosition = new Vector3(-radius * 0.72f, 0f, radius * 0.85f);
                var p = b.model.position;
                b.model.position = new Vector3(p.x, Island.Height(p.x, p.z), p.z);
            }
            b.model.localScale = new Vector3(1f, up, 1f);
        }

        const int Stripes = 6;

        static Transform BannerModel(Transform hut, Color own, Color other)
        {
            var root = new GameObject("friends' banner").transform;
            root.SetParent(hut, false);
            Village.Piece(root, "pole", MeshKit.Cached("banner pole", b =>
            {
                MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(-90f, 0f, 0f), Vector3.one), 7, 0.1f, 4.1f, 0.07f);
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(-0.62f, 3.8f, 0.06f), new Vector3(0f, 90f, 0f), Vector3.one), 6, 0.05f, 1.24f, 0.05f);
            }), CellAssets.part, Island.Bark);
            for (int side = 0; side < 2; side++)
            {
                int first = side;
                Village.Piece(root, "cloth", MeshKit.Cached("banner stripes " + side, b =>
                {
                    for (int i = first; i < Stripes; i += 2)
                        Stripe(b, i);
                }), CellAssets.part, side == 0 ? own : other);
            }
            return root;
        }

        /// One stripe of the cloth. It hangs in soft folds, and ends in a point.
        static void Stripe(MeshKit.Builder b, int i)
        {
            Vector3 On(float u, float v)
            {
                float x = (u - 0.5f) * 1.06f, y = 3.76f - v * 2.3f - (i == Stripes - 1 ? (1f - Mathf.Abs(u * 2f - 1f)) * 0.36f * (v * Stripes - i) : 0f);
                return new Vector3(x, y, 0.14f + 0.07f * Mathf.Sin(u * 6f + v * 4f) * v);
            }
            StrangerHuts.Sheet(b, 6, 2, (u, v) => On(u, (i + v) / Stripes));
        }
    }
}

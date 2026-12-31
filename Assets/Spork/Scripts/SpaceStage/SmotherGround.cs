using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// A world the Smother holds, seen on foot: the felt over the land, its roots, the knot (or its heart), the wardens that stand up out of the ground,
    /// smombies, and your allies beside you. When the knot is out, the felt draws back.
    public class SmotherGround : MonoBehaviour
    {
        /// By its size: how far it reaches (meters), roots, wardens, how much the knot takes and how big it is, and how many tufts stand about.
        static readonly float[] Reaches = { 0f, 2.6f, 14f, 80f, 180f, 720f }, Tough = { 0f, 4f, 11f, 16f, 20f, 26f }, Big = { 0f, 0.55f, 1.1f, 1.5f, 1.9f, 2.4f };
        static readonly int[] Roots = { 0, 0, 1, 2, 3, 3 }, Guards = { 0, 0, 2, 4, 6, 8 }, Tufts = { 0, 2, 8, 30, 50, 75 }, Vines = { 0, 1, 6, 26, 44, 66 };
        const float RootTough = 8f, HeartTough = 60f, HeartBig = 5.2f, GuardTough = 56f, GuardBig = 3.2f, StandsUp = 24f, Withdraws = 5f, FallsFor = 3.4f;
        public const int MostAllies = 2;

        /// A root, or the knot.
        public class Part : ITarget
        {
            public SmotherGround all;
            public Transform t;
            public Vector3 at;
            public float r, high, size, health, most, hit;
            public bool root;
            public int guards;
            /// The heart, once it is up in the head of the giant.
            public Vector3? head;
            public Vector3 Middle => head ?? at + Vector3.up * high * 0.5f;
            public float Round => head != null ? 1.9f : r;
            public bool There => health > 0f && !all.done;
            /// Nothing can hurt it yet.
            /// (Once it is awake, no new strand and no new root can shut it.)
            public bool Shut => !root && (all.boss != null && all.boss.On ? !all.boss.Bare : all.Left > 0 || all.Closed);
            public void Hit(float power, Vector3 from, Weapon with) => all.Struck(this, power);
            public bool Catch(float secs) => false;
            public void Push(Vector3 by) { }
        }
        class Ally { public People who; public Beast b; public float rest, shot; public Vector3 to, goal; }

        public Explore x;
        SpaceStageGame game;
        PlanetPlan plan;
        int size;
        public bool heart, worship, done;
        /// Which of its guards is here (0: none).
        public int guard;
        public Part knot;
        /// The heart's world: the giant it turns into, once its roots are burnt. Or the guard that waits here.
        public Giant boss;
        public readonly List<Part> roots = new List<Part>();
        public readonly List<Beast> wardens = new List<Beast>(), smombies = new List<Beast>();
        readonly List<Ally> allies = new List<Ally>();
        readonly List<Object> made = new List<Object>();
        readonly Queue<System.Action> waiting = new Queue<System.Action>();
        Material moves, stands;
        Transform sky;
        System.Random dice;
        float clock, reach, ends, told = -99f;
        bool came, renewed;
        static readonly int FeltId = Shader.PropertyToID("_SporkFelt");

        float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        public int Left { get { int n = 0; foreach (var r in roots) if (r.health > 0f) n++; return n; } }
        public int Allies => allies.Count;
        /// The heart's world, as long as strands feed it.
        public bool Closed => heart && game.smother.Closed;
        /// It covers so much of the land that nobody lives there as before.
        public static bool Empty(PlanetPlan p) => p.felt >= (int)(p.Yours ? Smother.Grown.Blanket : Smother.Grown.Thicket) || p.felt > 0 && p.worship;

        /// How far the black felt reaches: on the worlds of its giants one still sees what they are like.
        float Covers => plan.lair == Lair.Plains ? 105f : plan.lair == Lair.Wastes ? 46f : Reaches[size];

        // ---------- Getting ready ----------

        /// (While the ship still dives.) Null: this world is free.
        public static SmotherGround Begin(Explore x)
        {
            var p = x.plan;
            if (p.felt <= 0) { Shader.SetGlobalVector(FeltId, Vector4.zero); return null; }
            var g = new GameObject("The Smother").AddComponent<SmotherGround>();
            g.transform.SetParent(x.transform, false);
            (g.x, g.game, g.plan, g.size, g.heart, g.worship) = (x, x.game, p, Mathf.Clamp(p.felt, 1, Smother.Sizes), p.core, p.worship);
            g.guard = p.guard;
            g.dice = new System.Random(p.Key * 61 + 19);
            g.reach = g.Covers;
            g.moves = g.Own(SmotherShapes.Look(2));
            g.stands = g.Own(SmotherShapes.Look(3));
            g.Lay();
            return g;
        }
        T Own<T>(T o) where T : Object { made.Add(o); return o; }

        void Lay()
        {
            var s = x.site;
            Vector3? round = s.land.hasTown && size > 1 ? new Vector3(s.land.town.x, 0f, s.land.town.y) : (Vector3?)null;
            float wide = heart || guard > 0 ? 7f : 2.5f;
            var at = (guard > 0 ? Arena() : round != null ? Explore.Spot(s, dice, 34f, 56f, wide, round) : Explore.Spot(s, dice, size == 1 ? 27f : heart ? 85f : guard > 0 ? 65f : 52f, size == 1 ? 44f : heart ? 130f : guard > 0 ? 120f : 92f, wide)) ?? Explore.Spot(s, dice, 30f, 150f, 1.5f) ?? Explore.Spot(s, dice, 22f, 230f, 0.4f)
                ?? new Vector3(0f, s.land.Height(0f, -34f), -34f);
            float big = heart ? HeartBig : guard > 0 ? GuardBig : Big[size];
            knot = Stand(at, false, big, heart ? HeartTough : guard == Smother.ManyHeads ? ManyHeads.Tough : guard > 0 ? GuardTough : Tough[size]);
            if (guard == Smother.Spider)
            {
                var foot = at + Flat(at).normalized * 17f;
                foot.y = s.land.Height(foot.x, foot.z);
                trees.Add(foot);
                s.land.Add(new Landforms.Rock { at = new Vector2(foot.x, foot.z), radius = 3.3f, top = foot.y + 50f, foot = foot.y - 2f });
            }
            // (A guard needs no roots, and wants no wardens.)
            int many = guard > 0 ? 0 : Roots[size], burnt = Mathf.FloorToInt(game.smother.Of(plan)?.burnt ?? 0f);
            for (int i = 0; i < many; i++)
            {
                Vector3? spot = null;
                for (int t = 0; t < 12; t++)
                {
                    var o = Explore.Spot(s, dice, 20f + (heart ? 12f : 0f), 46f + t * 6f, 1.8f, at);
                    if (o != null && Flat(o.Value - at).magnitude > 15f + big && !roots.Exists(r => Flat(r.at - o.Value).magnitude < 16f)) { spot = o; break; }
                }
                if (spot != null) roots.Add(Stand(spot.Value, true, heart ? 1.35f : 1f, RootTough * (heart ? 1.4f : 1f)));
            }
            int guards = guard > 0 ? 0 : Guards[size];
            foreach (var r in roots) { r.guards = Mathf.Max(1, guards / (many + 1)); guards -= r.guards; }
            knot.guards = Mathf.Max(0, guards);
            for (int i = 0; i < burnt && i < roots.Count; i++) { roots[i].health = 0f; roots[i].guards = 0; }

            waiting.Enqueue(() => Show(knot, 1));
            if (heart) boss = SmotherBoss.Make(this, waiting.Enqueue);
            else if (guard > 0) boss = MiniBoss.Make(this, waiting.Enqueue);
            foreach (var r in roots) if (r.health > 0f) { var one = r; waiting.Enqueue(() => Show(one, 2 + roots.IndexOf(one))); }
            for (int i = 0; i < Tufts[size]; i += 8) { int n = Mathf.Min(8, Tufts[size] - i); waiting.Enqueue(() => Put(n)); }
            // (One vine at a time, or one would feel it while landing; every three are one piece.)
            for (int i = 0; i < Vines[size]; i += 3)
            {
                var w = new Works();
                int sort = i / 3;
                for (int k = i; k < Mathf.Min(i + 3, Vines[size]); k++) waiting.Enqueue(() => Grow(w, sort));
                waiting.Enqueue(() => { if (w.Corners > 0) Piece("vines", w, moves); });
            }
            if (size >= (int)Smother.Grown.Thicket) waiting.Enqueue(Up);
            if (heart) for (int i = 0; i < 11; i++) { int n = i; if (TreeAt(n) is Vector3 tree) waiting.Enqueue(() => { var w = new Works(); SmotherShapes.VineTree(w, tree, 9f + 6f * Mathf.Repeat(n * 0.618f, 1f), new System.Random(plan.Key * 31 + n)); Piece("vine tree", w, stands); }); }
            if (guard == Smother.Spider) waiting.Enqueue(Mother);
            if (worship && game.peoples.Of(plan) is People p)
            {
                var kind = BeastKinds.Smombie(p);
                for (int i = 0; i < (size > 2 ? 11 : 7); i++) { int n = i; groans.Add(R(0f, 5f)); waiting.Enqueue(() => smombies.Add(x.beasts.Add(kind, n % 4 == 3 ? 0.72f : R(0.94f, 1.06f), Round(round ?? at, 9f, 30f)))); }
            }
        }

        /// A place for one of the few vine trees on the plains: far from one another, and never where you fight.
        Vector3? TreeAt(int number)
        {
            for (int t = 0; t < 14; t++)
            {
                if (!(Explore.Spot(x.site, dice, 32f, Landforms.Walk - 5f, 2f) is Vector3 p)) continue;
                float off = Flat(p - knot.at).magnitude;
                if (off < 34f || number < 5 && off > 95f || trees.Exists(o => Flat(o - p).magnitude < 30f) || roots.Exists(r => Flat(r.at - p).magnitude < 9f)) continue;
                trees.Add(p);
                x.site.land.Add(new Landforms.Rock { at = new Vector2(p.x, p.z), radius = 0.95f, top = p.y + 9f, foot = p.y - 1f });
                return p;
            }
            return null;
        }
        public readonly List<Vector3> trees = new List<Vector3>();

        /// The oldest of the black trees, right behind the nest: one of its boughs reaches out over it, and there Dreadsilk sits.
        public const float BoughHigh = 30f;
        void Mother()
        {
            var foot = trees[0];
            var w = new Works();
            var d = Flat(knot.at - foot);
            float off = d.magnitude;
            d /= off;
            var side = Vector3.Cross(Vector3.up, d);
            float nest = knot.at.y;
            SmotherShapes.Rope(w, t => foot + Vector3.up * (56f * t - 1.5f) + side * (2.2f * Mathf.Sin(t * 4f)) - d * (2.5f * Mathf.Sin(t * 3f)), t => 3.1f * Mathf.Lerp(1f, 0.2f, t) * (1f + 0.8f * Mathf.Exp(-t * 24f)) * (1f + 0.07f * Mathf.Sin(t * 60f)), 40, 14);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.698f + 0.2f;
                var o = d * Mathf.Cos(a) + side * Mathf.Sin(a);
                SmotherShapes.Rope(w, t => { var p = foot + (o + 0.35f * Mathf.Sin(t * 4f + i) * Vector3.Cross(Vector3.up, o)) * (1.8f + 7.5f * t); p.y = x.site.land.Height(p.x, p.z) + 2.6f * (1f - t) * (1f - t) - 0.4f * t; return p; }, t => Mathf.Lerp(1.25f, 0.16f, t), 12, 8);
            }
            void Bough(Vector3 way, float from, float len, float up, float thick, bool great)
            {
                var root = foot + Vector3.up * from;
                Vector3 On(float t) => root + way * (len * t) + Vector3.up * (up * Mathf.Sin(Mathf.Min(1f, t * 1.25f) * 1.571f) - 0.1f * len * t * t) + Vector3.Cross(Vector3.up, way) * (0.06f * len * Mathf.Sin(t * 5f));
                SmotherShapes.Rope(w, On, t => thick * (1f - 0.84f * t) * (1f + 0.08f * Mathf.Sin(t * 47f)), 26, 9);
                for (int i = 0; i < (great ? 9 : 5); i++)
                {
                    float at = 0.3f + 0.68f * i / (great ? 9f : 5f), s = i % 2 == 0 ? 1f : -1f, long_ = len * (great ? 0.3f : 0.4f) * (1.25f - at);
                    var b = On(at);
                    var o = (way * 0.6f + Vector3.Cross(Vector3.up, way) * s).normalized;
                    Vector3 Twig(float t) => b + o * (long_ * t) + Vector3.up * (long_ * (0.3f * Mathf.Sin(t * 2.6f) - 0.3f * t * t));
                    SmotherShapes.Rope(w, Twig, t => thick * 0.3f * (1f - 0.88f * t), 9, 5);
                    for (int k = 0; k < 2; k++) { var m = Twig(0.55f + 0.4f * k); float big = long_ * R(0.2f, 0.32f); SmotherShapes.Lump(w, m, new Vector3(big, big * 0.22f, big * 0.8f)); }
                }
            }
            Bough(d, 24f, off * 1.75f, BoughHigh - 24f + nest - foot.y + 0.4f, 1.5f, true);
            for (int i = 0; i < 9; i++) { float a = 0.75f + i * 0.62f; Bough((d * Mathf.Cos(a) + side * Mathf.Sin(a)).normalized, 27f + i * 3f, R(13f, 20f) * (1.1f - i * 0.05f), R(2f, 6f), 1.05f - i * 0.05f, false); }
            Piece("mother tree", w, stands);
        }

        /// Where a guard has its nest: the flattest and emptiest place of many.
        const float ArenaWide = 24f, GuardArena = 34f;
        Vector3? Arena()
        {
            var l = x.site.land;
            Vector3? best = null;
            float least = float.MaxValue;
            for (int i = 0; i < 70; i++)
            {
                if (!(Explore.Spot(x.site, dice, 55f, Landforms.Walk - 30f, 3.5f) is Vector3 p)) continue;
                float bad = 0f;
                for (int k = 0; k < 24; k++)
                {
                    float a = k * 0.7854f, r = 7f + 7f * (k / 8);
                    var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    bad += Mathf.Abs(l.Height(q.x, q.z) - p.y) * (8f / r) + (l.Depth(q.x, q.z) > 0f ? 9f : 0f);
                }
                foreach (var o in l.rocks) { float off = (o.at - new Vector2(p.x, p.z)).magnitude - o.radius; if (off < 20f && o.top - o.foot > 1.2f) bad += (1.5f + o.radius) * (1.3f - off / 20f); }
                if (bad < least) (least, best) = (bad, p);
            }
            return best;
        }
        /// Nothing high grows there, so that one sees it and what it does.
        bool Clear(Vector3 p) => guard == 0 && !heart || Flat(p - knot.at).magnitude > (guard > 0 ? GuardArena : ArenaWide);

        Part Stand(Vector3 at, bool root, float big, float tough)
        {
            var p = new Part { all = this, at = at, root = root, size = big, r = root ? 1.1f * big : 1.05f * big, high = root ? 3.4f * big : 1.8f * big, health = tough, most = tough };
            x.site.land.Add(new Landforms.Rock { at = new Vector2(at.x, at.z), radius = p.r * 0.8f, top = at.y + p.high, foot = at.y - 1f });
            return p;
        }

        void Show(Part p, int number)
        {
            p.t = new GameObject(p.root ? "root" : heart ? "heart" : "knot").transform;
            p.t.SetParent(transform, false);
            p.t.SetPositionAndRotation(p.at, Quaternion.Euler(0f, R(0f, 360f), 0f));
            p.t.localScale = Vector3.one * p.size;
            p.t.gameObject.AddComponent<MeshFilter>().sharedMesh = Own(p.root ? SmotherShapes.Root(number + plan.Key % 7) : SmotherShapes.Knot(plan.Key, heart));
            p.t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = stands;
        }

        /// So many tufts, most of them near the knot.
        void Put(int many)
        {
            var w = new Works();
            var l = x.site.land;
            float far = Mathf.Min(Covers * 0.85f, 150f);
            for (int i = 0, tries = 0; i < many && tries < many * 14; tries++)
            {
                float a = R(0f, 6.283f), r = knot.r * 1.4f + 0.6f + (far - knot.r) * Mathf.Pow(R(0f, 1f), 0.75f);
                var p = new Vector3(knot.at.x + Mathf.Cos(a) * r, 0f, knot.at.z + Mathf.Sin(a) * r);
                if (Flat(p).magnitude < 23f || Flat(p).magnitude > Landforms.Walk + 15f || l.Depth(p.x, p.z) > -0.05f || l.InTown(p.x, p.z, -14f) || !Clear(p)) continue;
                p.y = l.Height(p.x, p.z);
                SmotherShapes.Tuft(w, p, size == 1 ? R(0.2f, 0.35f) : R(0.35f, size > 3 ? 1.9f : 1.2f), dice, 1 + dice.Next(3));
                i++;
            }
            if (w.Corners > 0) Piece("tufts", w, moves);
        }

        /// A vine: along the ground, in arches, up what stands there, or shoots by themselves.
        void Grow(Works w, int sort)
        {
            var l = x.site.land;
            float far = Mathf.Min(Covers * 0.8f, 120f), big = size == 1 ? 0.45f : R(0.85f, 1.25f);
            bool Free(Vector3 p) => Flat(p).magnitude > 24f && Flat(p).magnitude < Landforms.Walk + 15f && l.Depth(p.x, p.z) < -0.02f && !l.InTown(p.x, p.z, -8f);
            Vector3 On(float px, float pz, float up) => new Vector3(px, l.Height(px, pz) + up, pz);
            for (int tries = 0; tries < 16; tries++)
            {
                float a = R(0f, 6.283f), r = knot.r * 1.3f + 0.5f + (far - knot.r) * Mathf.Pow(R(0f, 1f), 0.8f);
                var p = On(knot.at.x + Mathf.Cos(a) * r, knot.at.z + Mathf.Sin(a) * r, 0f);
                if (!Free(p)) continue;
                float turn = R(0f, 6.283f);
                var on = new List<Vector3>();
                if (!Clear(p) && (sort % 4 != 0 || guard > 0)) continue;
                switch (size == 1 ? 0 : sort % 4)
                {
                    case 1:
                    {
                        // An arch: out of the ground, over your head, and back into it.
                        float wide = R(3.5f, 7f) * big, high = R(2.2f, 3.6f) * big;
                        var d = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                        var q = On(p.x + d.x * wide, p.z + d.z * wide, 0f);
                        if (!Free(q) || Mathf.Abs(q.y - p.y) > 1.6f) continue;
                        var side = Vector3.Cross(d, Vector3.up) * R(-0.8f, 0.8f);
                        for (int k = 0; k <= 8; k++) { float t = k / 8f; on.Add(Vector3.Lerp(p, q, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * high - 0.25f) + side * Mathf.Sin(t * 5f)); }
                        SmotherShapes.Vine(w, on, 0.17f * big, dice, true, 1.1f);
                        break;
                    }
                    case 2:
                    {
                        // Up a rock or a plant, round and round.
                        var near = l.rocks.Where(o => o.radius > 0.25f && o.radius < 3.2f && o.top - o.foot > 1.6f && Free(On(o.at.x, o.at.y, 0f)) && Clear(On(o.at.x, o.at.y, 0f)) && (o.at - new Vector2(knot.at.x, knot.at.z)).magnitude is var m && m > knot.r + 2f && m < far && !roots.Exists(q => (o.at - new Vector2(q.at.x, q.at.z)).magnitude < 2f)).ToList();
                        if (near.Count == 0) goto default;
                        var rock = near[dice.Next(near.Count)];
                        float ground = l.Height(rock.at.x, rock.at.y), top = Mathf.Min(rock.top, ground + 7f), rounds = Mathf.Clamp((top - ground) / (1.1f + rock.radius), 0.8f, 3f);
                        int steps = Mathf.CeilToInt(rounds * 8f);
                        for (int k = 0; k <= steps; k++)
                        {
                            float t = k / (float)steps, b = turn + t * rounds * 6.283f, off = rock.radius * Mathf.Lerp(1.1f, 0.58f, t) + (k == 0 ? 0.9f : 0f);
                            var o = On(rock.at.x + Mathf.Cos(b) * off, rock.at.y + Mathf.Sin(b) * off, 0f);
                            o.y = k == 0 ? o.y - 0.2f : Mathf.Lerp(Mathf.Min(o.y, ground + 0.3f), top, t);
                            on.Add(o);
                        }
                        SmotherShapes.Vine(w, on, 0.12f * big, dice, false, 0.8f);
                        break;
                    }
                    case 3:
                        SmotherShapes.Shoot(w, p, R(1.6f, 3.4f) * big, dice);
                        for (int k = 0; k < 2; k++) { var o = On(p.x + R(-1.6f, 1.6f), p.z + R(-1.6f, 1.6f), 0f); SmotherShapes.Shoot(w, o, R(0.7f, 1.6f) * big, dice); }
                        break;
                    default:
                    {
                        // Along the ground, in loops, now and then under it.
                        int steps = size == 1 ? 6 : 9 + dice.Next(8);
                        var o = p;
                        for (int k = 0; k <= steps && Free(o); k++)
                        {
                            on.Add(On(o.x, o.z, k == 0 ? -0.25f : k % 3 == 0 ? -0.04f : R(0.12f, k % 3 == 1 ? 0.75f : 0.4f) * big));
                            turn += R(-0.75f, 0.75f);
                            o += new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * R(0.7f, 1.15f) * big;
                        }
                        if (on.Count < 5) continue;
                        SmotherShapes.Vine(w, on, 0.13f * big, dice, false, 0.95f);
                        break;
                    }
                }
                return;
            }
        }

        Transform Piece(string name, Works w, Material m)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = Own(w.Build(name));
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = m;
            return t;
        }

        /// The great strand, out of the knot and up through the sky to the world it came from.
        void Up()
        {
            var w = new Works();
            int many = heart ? game.smother.TiesOf(plan.Key) : 1;
            if (many == 0) return;
            float thick = heart ? 4.2f : new[] { 0f, 0f, 0f, 1.1f, 1.6f, 2.3f }[size], from = Mathf.Atan2(knot.at.x, knot.at.z);
            for (int i = 0; i < many; i++)
            {
                float a = from + (many == 1 ? 0.35f : i * 6.283f / many + 0.5f);
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var foot = knot.at + Vector3.up * knot.high * 0.45f;
                // (Behind the nest of a guard, or it would stand in the middle of the fight.)
                if (guard > 0) { foot += Flat(knot.at).normalized * 34f; foot.y = x.site.land.Height(foot.x, foot.z) - 1f; }
                SmotherShapes.Strand(w, t => foot + Vector3.up * (620f * t * t + 90f * t) + d * (260f * t + 30f * Mathf.Sin(t * 5f)), t => thick * Mathf.Lerp(1f, 1.7f, t) * (1f + 0.8f * Mathf.Exp(-t * 60f)), 5, 3.5f, 60, 8, plan.Key % 11 + i);
            }
            sky = Piece("great strand", w, Own(SmotherShapes.Look(3, 1.6f)));
        }

        /// A free place round there.
        Vector3 Round(Vector3 mid, float least, float most)
        {
            var s = x.site;
            Vector3 best = mid;
            for (int i = 0; i < 24; i++)
            {
                float a = R(0f, 6.283f), r = R(least, most);
                var p = new Vector3(mid.x + Mathf.Cos(a) * r, 0f, mid.z + Mathf.Sin(a) * r);
                if (Flat(p).magnitude > Landforms.Walk - 5f || Flat(p).magnitude < 19f || !s.land.reached[Landforms.CellOf(p.x, p.z)] || s.land.Depth(p.x, p.z) > 0.2f) continue;
                p.y = s.HeightAt(p.x, p.z);
                best = p;
                if (!s.Blocked(p + Vector3.up * 0.8f, 0.8f)) return p;
            }
            best.y = s.HeightAt(best.x, best.z);
            return best;
        }

        public bool Raise(float ms)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (waiting.Count > 0 && watch.Elapsed.TotalMilliseconds < ms) waiting.Dequeue()();
            return waiting.Count == 0;
        }

        // ---------- What there is to do ----------

        /// Where to go now: the nearest root that still burns, or the knot.
        public Part Next
        {
            get
            {
                if (done || Closed) return null;
                Part best = null;
                float least = float.MaxValue;
                foreach (var r in roots) { float d = Flat(r.at - x.Feet).sqrMagnitude; if (r.health > 0f && d < least) (least, best) = (d, r); }
                return best ?? knot;
            }
        }
        public string Goal => guard > 0 ? $"Beat {Smother.GuardName(guard)}" : heart ? "Put out the heart of the Smother" : $"Free {game.space.NameOf(game.visit.plan)}";
        public string Way
        {
            get
            {
                const string burn = " Hold the <b>left mouse button</b>.";
                if (done) return "The felt draws back.";
                if (boss != null && boss.On) return boss.Way();
                int ties = game.smother.TiesOf(plan.Key);
                if (Closed && game.smother.Guarding.Any()) return $"{string.Join(" and ", game.smother.Guarding.Select(o => Smother.GuardName(o.kind))).Replace("the ", "The ")} still {(game.smother.Guarding.Count() == 1 && game.smother.Guarding.First().kind == Smother.Spider ? "guards" : "guard")} it. {(ties == 1 ? "One strand feeds" : ties + " strands feed")} it.";
                if (guard > 0) return "No root feeds it. Go to its nest.";
                if (Closed) return $"{(ties == 1 ? "One strand still feeds" : ties + " strands still feed")} it. First free the worlds at their other ends.";
                if (Left > 0) return roots.Count == 1 ? "Burn its root." + burn : $"Burn its roots: {roots.Count - Left} of {roots.Count}." + burn;
                return heart ? "Its roots are burnt. Go to the heart itself!" : size == 1 ? "It is only a sprout. Burn it." + burn : "Its roots are burnt. Now burn the knot.";
            }
        }

        void Struck(Part p, float power)
        {
            if (!p.There) return;
            // Whoever shoots at the sleeping heart wakes it.
            if (boss != null && !p.root && Left == 0 && !Closed && boss.state == Giant.State.Sleeps) { boss.Wake(); return; }
            if (boss != null && !p.root && boss.Gapes) { boss.Choke(power); return; }
            if (p.Shut)
            {
                p.hit = Mathf.Max(p.hit, 0.25f);
                if (clock - told < 7f) return;
                told = clock;
                game.hud.events.Add(boss != null && boss.On ? boss.ShutSays : Closed ? "Nothing burns here as long as strands feed it." : $"The {(heart ? "heart" : "knot")} doesn't burn yet. Burn its roots first.", 6f);
                return;
            }
            p.health -= power * (boss != null && !p.root ? boss.Burns : 1f);
            p.hit = 1f;
            if (boss != null && !p.root) { p.health = Mathf.Max(p.health, boss.Floor); if (p.health > 0f) { boss.Burnt(); return; } }
            if (p.health <= 0f) { if (p.root) Burnt(p); else Won(); return; }
        }

        void Burnt(Part p)
        {
            var h = game.smother.Of(plan);
            if (h != null) h.burnt += 1f;
            game.sounds.Once("Felt");
            // (Something under the heart feels it.)
            if (heart && boss != null) boss.Thump(1f - 0.2f * Left, x.Feet);
            x.look.puffs.Burst(p.at + Vector3.up, 1.6f, 34, 4f, 1.3f, 1.2f, new Color(0.12f, 0.12f, 0.14f, 0.7f));
            game.hud.events.Add(Left > 0 ? $"A root is burnt. {(Left == 1 ? "One is" : Left + " are")} left." : heart ? "All its roots are burnt, and <b>something moves under the heart.</b>" : "All its roots are burnt. Now the knot.", 7f);
        }

        void Won()
        {
            done = true;
            (ends, reach) = (boss != null ? -FallsFor : 0f, Mathf.Min(reach, 260f));
            if (boss != null) boss.Die();
            game.sounds.Once("Felt");
            x.look.puffs.Burst(knot.Middle, Mathf.Min(knot.r * 1.5f, 4f), 70, 7f, 1.8f, 1.6f, new Color(0.12f, 0.12f, 0.14f, 0.75f));
            for (int i = 0; i < 60; i++) x.look.puffs.Add(knot.Middle + new Vector3(R(-1f, 1f), R(-0.6f, 0.8f), R(-1f, 1f)) * knot.r, new Vector3(R(-4f, 4f), R(2f, 9f), R(-4f, 4f)), 2f, 0.22f, 0.04f, new Color(0.8f, 0.82f, 0.95f, 0.95f), 3f, 1f);
            x.visit.cam.Shake(heart ? 1.4f : 0.7f);
            // Whoever it held falls asleep, and wakes up as themselves.
            foreach (var b in x.beasts.all) if (b.kind.felt) b.Fall();
            game.smother.Free(game.visit.plan);
        }

        /// Wardens stand up round there.
        internal void Rise(Part p, int many)
        {
            if (many <= 0) return;
            game.sounds.Once("Warden", SpaceSounds.Near(Flat(p.at - x.Feet).magnitude, 60f));
            for (int i = 0; i < many; i++)
            {
                var at = Round(p.at, p.r + 2.5f, p.r + 8f);
                var b = x.beasts.Add(BeastKinds.Warden, R(0.9f, 1.15f) * (heart ? 1.25f : 1f), at);
                b.angry = true;
                b.body.bounce = 1f;
                wardens.Add(b);
                x.look.puffs.Burst(at, 1.1f, 20, 3.4f, 1.1f, 1f, new Color(0.12f, 0.12f, 0.14f, 0.65f));
            }
        }

        // ---------- Every moment ----------

        public void Step(float dt, Vector3 eye)
        {
            clock += dt;
            bool out_ = x.visit.part == Visit.Part.Walk;
            var you = x.Feet;
            if (done)
            {
                ends += dt;
                if (boss != null) boss.Step(dt, out_);
                Groan(dt, you, out_);
                float k = Mathf.Clamp01(ends / Withdraws);
                float now = reach * (1f - k) * (1f - k);
                Shader.SetGlobalVector(FeltId, new Vector4(knot.at.x, knot.at.z, now, 1f - k));
                if (sky != null && ends > 0f) { sky.position += Vector3.up * (dt * 160f * ends); if (ends > 3.6f) sky.gameObject.SetActive(false); }
                if (boss == null) Shrink(knot, dt);
                foreach (var r in roots) { r.health = 0f; Shrink(r, dt); }
                (game.sounds.smotherFar, game.sounds.heartFar) = (float.PositiveInfinity, float.PositiveInfinity);
                // Then mist comes, and when it goes everything is itself again.
                if (k >= 1f && !renewed) { renewed = true; x.visit.Renew(); }
                Help(dt, eye, out_);
                return;
            }
            float want = size < Smother.Sizes && roots.Count > 0 ? Covers * (1f - 0.3f * (roots.Count - Left) / roots.Count) : Covers;
            reach = Mathf.MoveTowards(reach, want, dt * Mathf.Max(2f, Covers * 0.08f));
            Shader.SetGlobalVector(FeltId, new Vector4(knot.at.x, knot.at.z, reach, 1f));
            float far = Flat(knot.at - you).magnitude;
            game.sounds.smotherFar = Mathf.Max(6f, far - reach);
            game.sounds.heartFar = heart ? far : float.PositiveInfinity;

            Beat(knot, dt, eye);
            if (boss != null) boss.Step(dt, out_);
            Groan(dt, you, out_);
            foreach (var r in roots) if (r.health > 0f) Beat(r, dt, eye); else Shrink(r, dt);
            if (out_ && x.faint <= 0f && !Beasts.tame)
            {
                if (knot.guards > 0 && far < StandsUp + knot.r && !Closed) { Rise(knot, knot.guards); knot.guards = 0; }
                foreach (var r in roots) if (r.guards > 0 && r.health > 0f && Flat(r.at - you).magnitude < StandsUp) { Rise(r, r.guards); r.guards = 0; }
            }
            Help(dt, eye, out_);
        }

        /// It beats, and shudders where it burns.
        void Beat(Part p, float dt, Vector3 eye)
        {
            p.hit = Mathf.Max(0f, p.hit - dt * 3f);
            if (p.t == null || boss != null && !p.root && boss.state != Giant.State.Sleeps) return;
            float whole = p.health / p.most, pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(clock * (heart && !p.root ? 3.1f : 1.8f) + p.at.x), 5f), s = p.size * (0.72f + 0.28f * whole);
            p.t.localScale = new Vector3(s * (1f + 0.045f * pulse), s * (1f - 0.03f * pulse), s * (1f + 0.045f * pulse));
            p.t.position = p.at + (p.hit > 0f ? new Vector3(Mathf.Sin(clock * 61f), 0f, Mathf.Cos(clock * 53f)) * 0.05f * p.hit * p.size : Vector3.zero);
            if ((p.at - eye).sqrMagnitude > 220f * 220f) return;
            var c = p.Shut ? new Color(0.6f, 0.36f, 0.4f) : new Color(0.8f, 0.82f, 0.95f);
            x.glow.Orb(p.root ? p.at + Vector3.up * 3.2f * s : p.at + Vector3.up * 0.9f * s, (p.root ? 1.5f : 2.1f) * s, c * (0.24f + 0.2f * pulse));
            if (p.hit > 0f) x.glow.Orb(p.Middle, p.r * 1.6f, new Color(1f, 0.5f, 0.2f) * 0.6f * p.hit);
        }
        /// Every smombie groans by itself: the more of them there are near you, the more groans lie over each other.
        void Groan(float dt, Vector3 you, bool out_)
        {
            for (int i = 0; i < smombies.Count; i++)
            {
                var b = smombies[i];
                if (b.state == Beast.State.Down) { if (!fallen.Add(b)) continue; game.sounds.Once("SmombieDown", SpaceSounds.Near(Flat(b.At - you).magnitude, Hears), 0.2f); continue; }
                fallen.Remove(b);
                if (!out_ || done || !b.There || (groans[i] -= dt) > 0f) continue;
                groans[i] = Random.Range(2.6f, 5.4f);
                var to = Flat(b.At - you);
                var side = Quaternion.Euler(0f, x.visit.cam.yaw, 0f) * Vector3.right;
                game.sounds.Groan(SpaceSounds.Near(to.magnitude, Hears), Vector3.Dot(to.normalized, side) * 0.7f, b.size < 0.85f ? 1.22f : 1f);
            }
        }
        const float Hears = 55f;
        readonly List<float> groans = new List<float>();
        readonly HashSet<Beast> fallen = new HashSet<Beast>();

        void Shrink(Part p, float dt)
        {
            if (p.t == null || !p.t.gameObject.activeSelf) return;
            float s = Mathf.MoveTowards(p.t.localScale.x, 0f, dt * p.size * 0.9f);
            p.t.localScale = Vector3.one * s;
            if (s <= 0.01f) p.t.gameObject.SetActive(false);
        }

        // ---------- Your allies ----------

        void Help(float dt, Vector3 eye, bool out_)
        {
            if (!came && out_ && size > 1)
            {
                came = true;
                var star = game.system.star;
                foreach (var p in game.peoples.all.Where(p => game.space.Sworn(p) && !game.space.Foe(p) && p.number != plan.people).OrderBy(p => (game.peoples.Nearest(p, star)?.at - star.at)?.sqrMagnitude ?? 1e9f).Take(MostAllies))
                {
                    var at = x.site.rampFoot + new Vector3(allies.Count == 0 ? -2.6f : 2.6f, 0f, -3.5f);
                    at.y = x.site.HeightAt(at.x, at.z);
                    var a = new Ally { who = p, goal = at, rest = R(0.4f, 1f) };
                    a.b = new Beast(x.beasts, BeastKinds.Fighter(p), 1f, at, transform);
                    a.b.follows = () => a.goal;
                    allies.Add(a);
                }
                if (allies.Count > 0) game.hud.events.Add($"{string.Join(" and ", allies.Select(a => a.who.Big))} {(allies.Count == 1 ? "have sent a fighter" : "have each sent a fighter")} to help you.", 9f);
            }
            for (int i = 0; i < allies.Count; i++)
            {
                var a = allies[i];
                ITarget prey = null;
                float least = 30f;
                if (!done && x.faint <= 0f)
                    foreach (var o in x.Targets())
                    {
                        if (!o.There || o is Beast b && !b.kind.fierce || o is Part q && q.Shut || !(o is Beast) && !(o is Part) && !(o is Giant.ILimb)) continue;
                        // (They don't run ahead of you.)
                        float d = Flat(o.Middle - x.Feet).magnitude - o.Round;
                        if (d < least) (least, prey) = (d, o);
                    }
                var side = Quaternion.Euler(0f, x.visit.cam.yaw, 0f) * new Vector3(i == 0 ? -2.8f : 2.8f, 0f, -1f);
                a.goal = x.Feet + side;
                if (prey != null) { var back = Flat(a.b.At - prey.Middle); a.goal = Flat(prey.Middle) + back.normalized * Mathf.Max(5f, prey.Round + 4f); }
                a.b.Step(dt, eye, null);
                a.shot = Mathf.Max(0f, a.shot - dt);
                a.rest -= dt;
                var from = a.b.Middle + a.b.way * a.b.radius * 0.5f;
                if (prey != null && a.rest <= 0f && !game.talk.On && (prey.Middle - from).magnitude - prey.Round < 15f)
                {
                    (a.rest, a.shot, a.to) = (R(0.8f, 1.2f), 0.16f, prey.Middle);
                    prey.Hit(0.9f, from, Weapon.Stars);
                    x.sparks.Glint(a.to, 1.4f, new Color(0.4f, 1f, 0.6f));
                }
                if (a.shot > 0f) { var c = new Color(0.35f, 1f, 0.55f) * (a.shot / 0.16f); x.glow.Beam(from, a.to, 0.09f, c, c); x.glow.Orb(from, 0.4f, c); }
            }
        }

        void OnDestroy()
        {
            Shader.SetGlobalVector(FeltId, Vector4.zero);
            if (game != null && game.sounds != null) (game.sounds.smotherFar, game.sounds.heartFar) = (float.PositiveInfinity, float.PositiveInfinity);
            foreach (var o in made) if (o != null) CellAssets.Kill(o);
        }
    }
}

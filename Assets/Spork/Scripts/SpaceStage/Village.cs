using System.Collections.Generic;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// How somebody says hello with their body.
    public static class Greets
    {
        public const float Takes = 2.6f;
        /// Puts a body into its greeting: t seconds after it began. Says how far off the ground it is (of its height), and how far it has turned.
        public static (float up, float turn) Pose(CreatureBody b, Greet g, float t)
        {
            float k = Mathf.Clamp01(t / Takes), s = Mathf.Sin(k * Mathf.PI), wave = Mathf.Sin(t * 7.5f);
            b.lean = Vector3.zero;
            (b.nod, b.armReach, b.airborne) = (0f, 0f, false);
            if (k <= 0f || k >= 1f) return (0f, 0f);
            float in_ = Mathf.Clamp01(s * 2.2f), up = 0f, turn = 0f;
            switch (g)
            {
                case Greet.Bow: b.nod = 42f * in_; b.lean = new Vector3(15f * in_, 0f, 0f); break;
                case Greet.Hop: up = Mathf.Abs(wave) * 0.3f * in_; b.airborne = up > 0.08f; b.armReach = in_; break;
                case Greet.Spin: turn = 360f * Mathf.SmoothStep(0f, 1f, k); b.armReach = in_ * 0.6f; break;
                case Greet.Sway: b.lean = new Vector3(0f, 0f, 15f * Mathf.Sin(t * 4.5f) * in_); b.armReach = 0.5f * in_; break;
                case Greet.Nod: b.nod = 24f * Mathf.Abs(Mathf.Sin(t * 4.2f)) * in_; break;
                case Greet.Stretch: b.lean = new Vector3(-20f * in_, 0f, 0f); b.armReach = in_; break;
                case Greet.Shiver: b.lean = new Vector3(0f, 0f, 3.5f * Mathf.Sin(t * 34f) * in_); b.armReach = 0.35f * in_; break;
                default: b.lean = new Vector3(0f, 20f * Mathf.Sin(t * 5f) * in_, 10f * Mathf.Sin(t * 5f) * in_); up = Mathf.Abs(Mathf.Sin(t * 5f)) * 0.1f * in_; b.armReach = 0.5f + 0.5f * Mathf.Sin(t * 5f) * in_; break;
            }
            return (up, turn);
        }
    }

    /// The town of a people on their world: a hall in the middle, houses round it, a square with a well and stalls, lamps, and those who live there.
    public class Village : MonoBehaviour
    {
        /// How far the houses reach from the hall, how far off the ship it lies, and how near one has to be to talk.
        public const float Wide = 26f, Far = 72f, TalkFrom = 3.6f, HallRoom = 7.4f;
        public const int Folk = 10;
        /// Your own towns: how far they reach, and how far off the ship they lie at least.
        public const float OwnWide = 43f, OwnFar = 86f;
        public bool Yours => who.number < 0;

        public enum Sort { Hall, House, Thing, Lamp }
        public struct Spot { public Sort sort; public Vector2 at; public float turn, big, room; public int look; }

        /// Where each house stands, seen from the middle of the town. (Only numbers: other cores ask, too.) No house stands on the way in.
        public static List<Spot> Lay(PlanetPlan p, Vector2 town)
        {
            var dice = new System.Random(p.Key * 17 + 3);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            var all = new List<Spot>();
            float open = Mathf.Atan2(-town.x, -town.y) * Mathf.Rad2Deg;
            Vector2 On(float a, float r) => new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)) * r;
            all.Add(new Spot { sort = Sort.Hall, turn = open, big = 1.35f, room = HallRoom });
            for (int i = 0; i < 9; i++) { float a = open + 36f + i * 36f + R(-3f, 3f), s = R(2.3f, 2.8f); all.Add(new Spot { sort = Sort.House, at = On(a, 17.6f + R(-0.7f, 0.7f)), turn = a + 180f, big = s, room = s * 1.12f, look = i % 3 }); }
            for (int i = 0; i < 6; i++) { float a = open + 54f + i * 50.4f + R(-4f, 4f), s = R(2f, 2.4f); all.Add(new Spot { sort = Sort.House, at = On(a, 25.2f + R(-0.5f, 0.8f)), turn = a + 180f + R(-20f, 20f), big = s, room = s * 1.12f, look = (i + 1) % 3 }); }
            // Round the square: stalls, a tree, a well, flowers.
            var things = new[] { 1, 2, 3, 4, 1 };
            for (int i = 0; i < things.Length; i++) { float a = open + 40f + i * 70f; all.Add(new Spot { sort = Sort.Thing, at = On(a, 11.2f), turn = a, big = 1.1f, room = 1.35f, look = things[i] }); }
            for (int i = 0; i < 6; i++) { float a = open + 22f + i * 60f; all.Add(new Spot { sort = Sort.Lamp, at = On(a, 13.6f), turn = a, room = 0.3f }); }
            return all;
        }

        /// Your own town: the hall, and then house after house, from the middle outward. No house stands on the way in.
        public static List<(Spot spot, CityKind kind)> LayOwn(PlanetPlan p)
        {
            var dice = new System.Random(p.Key * 29 + 5);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            var town = p.townAt;
            float open = Mathf.Atan2(-town.x, -town.y) * Mathf.Rad2Deg;
            var all = new List<(Spot, CityKind)> { (new Spot { sort = Sort.Hall, turn = open, big = OwnBig, room = CityBuildings.Of(CityKind.Hall).radius * OwnBig }, CityKind.Hall) };
            var kinds = new[] { CityKind.Home, CityKind.Workshop, CityKind.Home, CityKind.Joy, CityKind.Home, CityKind.Tower, CityKind.Home, CityKind.Home };
            foreach (var (r, n, gap) in new[] { (18.5f, 7, 38f), (28.5f, 9, 26f), (38.2f, 13, 19f) })
                for (int i = 0; i < n; i++)
                {
                    // (Not one beside the other, but here and there.)
                    int k = i * (n == 9 ? 4 : 5) % n;
                    float a = open + gap + k * (360f - 2f * gap) / (n - 1) + R(-1.5f, 1.5f);
                    var kind = kinds[all.Count % kinds.Length];
                    var at = new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)) * (r + R(-0.6f, 0.6f));
                    // (Nor on your air tree.)
                    if (p.treeAt is Vector2 t && (town + at - t).magnitude < 5.5f) at *= 1f - 5f / r;
                    all.Add((new Spot { sort = Sort.House, at = at, turn = a + 180f + R(-7f, 7f), big = OwnBig, room = CityBuildings.Of(kind).radius * OwnBig, look = all.Count % 4 }, kind));
                }
            return all;
        }
        /// A little bigger than in your cities, for here one walks between them.
        const float OwnBig = 1.12f;

        /// Somebody who lives here.
        public class Local
        {
            public CreatureBody body;
            public Vector3 at, goal;
            public float turn, clock, wait, greeting = -1f, size, pace, stuck, seen = -99f;
            public Vector3 Top => at + Vector3.up * (body.Height * size + 0.35f);
        }

        public People who;
        public Site site;
        public Explore x;
        public readonly List<Local> folk = new List<Local>();
        public Vector3 middle;
        readonly Queue<System.Action> waiting = new Queue<System.Action>();
        readonly List<Mesh> made = new List<Mesh>();
        readonly List<Vector3> lamps = new List<Vector3>();
        System.Random dice;
        float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// (While the ship still dives.)
        public static Village Begin(Explore x, People p)
        {
            var v = new GameObject("Town of " + p.Those).AddComponent<Village>();
            v.transform.SetParent(x.transform, false);
            (v.x, v.site, v.who) = (x, x.site, p);
            v.dice = new System.Random(x.plan.Key * 7 + 1);
            var t = x.site.land.town;
            v.middle = new Vector3(t.x, x.site.land.Height(t.x, t.y), t.y);
            v.transform.position = v.middle;
            var c = CityBuildings.Colours.Of(p.colour);
            if (v.Yours)
            {
                v.own = LayOwn(x.plan);
                for (int i = 0; i < x.plan.houses; i++) { int n = i; v.waiting.Enqueue(() => v.House(n)); }
                v.waiting.Enqueue(() => v.Square(c));
                for (int i = 0; i < 6 + x.plan.houses / 5; i++) { int n = i; v.waiting.Enqueue(() => v.Settle(n)); }
                return v;
            }
            var spots = Lay(x.plan, t);
            // (A few of them in one go, so that the picture never stands still, and all in few meshes.)
            for (int i = 0; i < spots.Count; i += 4)
            {
                int from = i;
                v.waiting.Enqueue(() => v.Put(spots.GetRange(from, Mathf.Min(4, spots.Count - from)), c));
            }
            for (int i = 0; i < Folk; i++) { int n = i; v.waiting.Enqueue(() => v.Settle(n)); }
            return v;
        }

        // ---------- Your own town ----------

        List<(Spot spot, CityKind kind)> own;
        class Built { public Transform t; public float grown = 1f; }
        readonly List<Built> houses = new List<Built>();
        readonly Dictionary<(CityKind, int), Mesh> models = new Dictionary<(CityKind, int), Mesh>();
        /// How many houses stand, and how many should.
        public int Houses => houses.Count;
        int wanted;
        public void Grow(int to) => wanted = to;

        /// The next house, made as you have designed them.
        void House(int n)
        {
            var (s, kind) = own[n];
            int look = kind == CityKind.Home ? s.look : 0;
            if (!models.TryGetValue((kind, look), out var m))
            {
                var modern = x.game.data.modern;
                var book = modern != null && modern.version > 0 ? modern.House(kind) : null;
                var d = book?.Chosen ?? HouseDesign.Starter(kind, who.colour);
                models[(kind, look)] = m = CityBuildings.Model(d, look).Build("own " + kind);
                made.Add(m);
            }
            var t = x.Thing("house " + n, m, transform);
            t.localPosition = new Vector3(s.at.x, 0.03f, s.at.y);
            t.localRotation = Quaternion.Euler(0f, s.turn, 0f);
            t.localScale = Vector3.one * s.big;
            houses.Add(new Built { t = t });
            wanted = Mathf.Max(wanted, houses.Count);
            // (Those that stood already when the ground was made are in it.)
            var rock = RockOf(s, site.land.town, middle.y);
            if (!site.land.rocks.Exists(r => (r.at - rock.at).sqrMagnitude < 0.01f)) site.land.Add(rock);
        }
        public static Landforms.Rock RockOf(Spot s, Vector2 town, float level) => new Landforms.Rock { at = town + s.at, radius = s.room * 0.86f, top = level + 6f, foot = level - 1f };

        /// Between the houses: lamps, a well, a tree, stalls, and your flag.
        void Square(CityBuildings.Colours c)
        {
            var w = new Works();
            float open = own[0].spot.turn;
            Vector3 On(float a, float r) => new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * r, 0.03f, Mathf.Cos(a * Mathf.Deg2Rad) * r);
            for (int i = 0; i < 12; i++)
            {
                float a = open + (i < 5 ? 36f + i * 72f : 24f + (i - 5) * 52f);
                var at = On(a, i < 5 ? 11.6f : 23.4f);
                w.at = Matrix4x4.identity;
                lamps.Add(middle + at + Vector3.up * CivStyles.Lamp(w, who.plan.style, at, c, a));
            }
            for (int i = 0; i < 4; i++)
            {
                float a = open + 62f + i * 78f;
                var at = On(a, 11.8f);
                w.at = Matrix4x4.TRS(at, Quaternion.Euler(0f, a, 0f), Vector3.one * 1.1f);
                CivStyles.Thing(w, 1 + i, who.plan.style, 0.4f, c);
                site.land.Add(new Landforms.Rock { at = site.land.town + new Vector2(at.x, at.z), radius = 1.3f, top = middle.y + 2.5f, foot = middle.y - 1f });
            }
            // The flag on its pole, where you come in.
            var pole = On(open + 13f, 13.5f);
            w.at = Matrix4x4.Translate(pole);
            w.Of(Craft.Kind.Wood, new Color(0.62f, 0.42f, 0.26f)).Rod(Vector3.down * 0.3f, Vector3.up * 7.2f, 0.11f, 0.07f, 12);
            for (int k = 0; k < 3; k++)
            {
                float y = 7f - k * 0.5f;
                w.Of(Craft.Kind.Cloth, k == 1 ? new Color(0.97f, 0.93f, 0.82f) : k == 0 ? c.main : c.accent).Cloth(8, t => (new Vector3(0.08f + t * 2.4f, y - 0.5f - 0.1f * t, 0.16f * Mathf.Sin(t * 6f)), new Vector3(0.08f + t * 2.4f, y - 0.1f * t, 0.16f * Mathf.Sin(t * 6f))), 0.12f);
            }
            w.at = Matrix4x4.identity;
            var m = w.Build("square");
            made.Add(m);
            x.Thing("square", m, transform);
        }

        /// The guns of the town, on both sides of the way in.
        public readonly List<TownGun> guns = new List<TownGun>();
        float gunClock;
        /// What one bumps into where the gun with this number stands.
        public static Landforms.Rock GunRock(int n, Vector2 town, float level)
        {
            float a = Mathf.Atan2(-town.x, -town.y) + GunSpots[n].turn * Mathf.Deg2Rad;
            return new Landforms.Rock { at = town + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * GunSpots[n].far, radius = 1.5f, top = level + 2.6f, foot = level - 1f };
        }
        static readonly (float turn, float far)[] GunSpots = { (12f, 31f), (-12f, 31f), (9f, 43f) };
        void Guns(float dt)
        {
            gunClock += dt;
            if (x.raid == null) foreach (var g in guns) g.Aim(null, gunClock, dt);
            var c = x.game.worlds.Of(x.plan);
            if (c == null || guns.Count >= Mathf.Min(c.guns, GunSpots.Length)) return;
            var rock = GunRock(guns.Count, site.land.town, middle.y);
            var at = new Vector3(rock.at.x, 0f, rock.at.y);
            float a = own[0].spot.turn + GunSpots[guns.Count].turn;
            // (Not on top of anybody.)
            if (Flat(x.Feet - at).magnitude < 3.2f) return;
            foreach (var l in folk) if (Flat(l.at - at).magnitude < 2.2f) l.at = site.Move(l.at, l.at + Flat(l.at - at).normalized * 2.2f, 0.6f, false);
            at.y = site.land.Height(at.x, at.z);
            guns.Add(TownGun.Make(x, transform, at, a, CityBuildings.Colours.Of(who.colour).main));
            if (!site.land.rocks.Exists(r => (r.at - rock.at).sqrMagnitude < 0.01f)) site.land.Add(rock);
            if (gunClock > 1f && x.look != null) x.look.puffs.Burst(at, 1.6f, 22, 3.5f, 1.1f, 1.2f, x.Dust(at, 0.5f));
        }

        /// House after house comes up out of the ground.
        void Rise(float dt)
        {
            foreach (var h in houses)
            {
                if (h.grown >= 1f) continue;
                h.grown = Mathf.Min(1f, h.grown + dt / 2.6f);
                float k = 1f - Mathf.Pow(1f - h.grown, 3f), wide = Mathf.Lerp(0.72f, 1f, k);
                h.t.localScale = Vector3.Scale(Vector3.one * own[0].spot.big, new Vector3(wide, k * (1f + 0.12f * Mathf.Sin(h.grown * Mathf.PI)), wide));
            }
            if (houses.Count >= wanted || houses.Count >= own.Count) return;
            // (Not on top of anybody.)
            var s = own[houses.Count].spot;
            var at = middle + new Vector3(s.at.x, 0f, s.at.y);
            bool free = Flat(x.Feet - at).magnitude > s.room + 1.5f;
            foreach (var l in folk) free &= Flat(l.at - at).magnitude > s.room + 0.6f;
            if (!free) return;
            House(houses.Count);
            houses[houses.Count - 1].grown = 0.001f;
            houses[houses.Count - 1].t.localScale = new Vector3(0.7f, 0.001f, 0.7f);
            if (x.look != null) x.look.puffs.Burst(at, s.room * 0.7f, 26, 3.5f, 1.2f, 1.3f, x.Dust(at, 0.5f));
        }

        public bool Raise(float ms)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (waiting.Count > 0 && watch.Elapsed.TotalMilliseconds < ms) waiting.Dequeue()();
            return waiting.Count == 0;
        }

        void Put(List<Spot> some, CityBuildings.Colours c)
        {
            var w = new Works();
            foreach (var s in some)
            {
                float low = 99f, high = -99f;
                for (int i = 0; i < 9; i++) { float a = i * 0.785f, r = i == 8 ? 0f : s.room, h = site.land.Height(site.land.town.x + s.at.x + Mathf.Cos(a) * r, site.land.town.y + s.at.y + Mathf.Sin(a) * r) - middle.y; (low, high) = (Mathf.Min(low, h), Mathf.Max(high, h)); }
                var at = new Vector3(s.at.x, high + 0.03f, s.at.y);
                float deep = high - low + 0.5f;
                w.at = Matrix4x4.TRS(at, Quaternion.Euler(0f, s.turn, 0f), Vector3.one * (s.sort == Sort.Hall || s.sort == Sort.Thing ? s.big : 1f));
                var own = c;
                switch (s.sort)
                {
                    case Sort.Hall:
                        CivStyles.Hall(w, who.plan.style, deep, c);
                        // Their flag: three stripes in the wind.
                        for (int k = 0; k < 3; k++)
                        {
                            float y = CivStyles.Top + 0.2f - k * 0.48f;
                            w.Of(Craft.Kind.Cloth, k == 1 ? new Color(0.97f, 0.93f, 0.82f) : k == 0 ? c.main : c.accent).Cloth(8, t => (new Vector3(0.1f + t * 2.3f, y - 0.48f - 0.1f * t, 0.16f * Mathf.Sin(t * 6f)), new Vector3(0.1f + t * 2.3f, y - 0.1f * t, 0.16f * Mathf.Sin(t * 6f))), 0.03f);
                        }
                        break;
                    case Sort.House:
                    {
                        int n = made.Count + s.look;
                        own.main = Color.Lerp(c.main, n % 3 == 1 ? new Color(0.97f, 0.92f, 0.8f) : n % 3 == 2 ? new Color(0.16f, 0.16f, 0.36f) : c.main, 0.17f);
                        CivStyles.House(w, who.plan.style, s.look, s.big, deep, own);
                        w.at = w.at * Matrix4x4.TRS(new Vector3(s.look == 1 ? 1.4f : -1.4f, 0f, s.big * 1.35f), Quaternion.identity, Vector3.one * 0.9f);
                        CivStyles.Garden(w, n * 7 + s.look, own);
                        break;
                    }
                    case Sort.Thing: CivStyles.Thing(w, s.look, who.plan.style, deep, c); break;
                    default: w.at = Matrix4x4.identity; lamps.Add(middle + at + Vector3.up * CivStyles.Lamp(w, who.plan.style, at, c, s.turn)); break;
                }
            }
            w.at = Matrix4x4.identity;
            var m = w.Build("town");
            made.Add(m);
            x.Thing("houses", m, transform);
        }

        void Settle(int n)
        {
            // (They have fled, or something worse.)
            if (SmotherGround.Empty(x.plan)) return;
            var b = new GameObject("one of " + who.Those).AddComponent<CreatureBody>();
            b.transform.SetParent(transform, false);
            b.Build(who.body);
            var l = new Local { body = b, clock = R(0f, 40f), size = (who.plan.tall > 0f ? who.plan.tall / Mathf.Max(0.3f, b.Height) : 1f) * (n % 4 == 3 ? R(0.55f, 0.7f) : R(0.92f, 1.08f)) };
            b.transform.localScale = Vector3.one * l.size;
            // (Two of them stand where you come in.)
            l.at = n < 2 ? In(n == 0 ? -2.2f : 2.4f, (Yours ? 26f : 21f) - n) : Somewhere() ?? middle;
            l.goal = l.at;
            l.wait = n < 2 ? 25f : R(0f, 7f);
            l.turn = n < 2 ? Quaternion.LookRotation(Flat(-l.at)).eulerAngles.y : R(0f, 360f);
            b.groundAt = p => Mathf.Clamp(site.HeightAt(p.x, p.z), l.at.y - 0.5f, l.at.y + 0.5f);
            folk.Add(l);
        }

        /// A place on the way in: so far to the side, so far from the hall.
        public Vector3 In(float side, float far)
        {
            var to = Flat(-middle).normalized;
            var p = middle + to * far + Vector3.Cross(Vector3.up, to) * side;
            p.y = site.HeightAt(p.x, p.z);
            return p;
        }

        Vector3? Somewhere()
        {
            for (int i = 0; i < 14; i++)
            {
                float a = R(0f, 6.283f), r = R(9f, Yours ? 34f : 23f);
                var p = middle + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                p.y = site.HeightAt(p.x, p.z);
                if (!site.Blocked(p + Vector3.up * 0.8f, 0.7f) && site.land.reached[Landforms.CellOf(p.x, p.z)]) return p;
            }
            return null;
        }

        /// Whom you could talk to now (null: nobody is near enough).
        public Local Near(Vector3 you)
        {
            Local best = null;
            float least = TalkFrom;
            foreach (var l in folk) { float d = Flat(l.at - you).magnitude - l.body.Radius * l.size * 0.5f; if (d < least && Mathf.Abs(l.at.y - you.y) < 3f) (least, best) = (d, l); }
            return best;
        }
        /// Whom you are talking to.
        public Local with;

        public void Step(float dt, LandPlayer player, bool talks)
        {
            if (!talks) with = null;
            if (own != null) { Rise(dt); Guns(dt); }
            var you = player != null ? player.transform.position : Vector3.one * 9999f;
            var eye = x.game.cam.transform.position;
            foreach (var l in folk)
            {
                l.clock += dt;
                var to = Flat(you - l.at);
                float far = to.magnitude;
                float want = 0f;
                // They greet you once when you come, and look at you.
                if (far < 9f && l.clock - l.seen > 40f && l.greeting < 0f) l.greeting = 0f;
                if (far < 12f) l.seen = Mathf.Max(l.seen, l.greeting >= 0f || l.clock - l.seen < 40f ? l.clock : l.seen);
                bool stands = l == with || l.greeting >= 0f || far < TalkFrom + 0.8f;
                if (stands) { if (far > 0.1f) l.turn = Mathf.MoveTowardsAngle(l.turn, Quaternion.LookRotation(to).eulerAngles.y, 200f * dt); }
                else if ((l.wait -= dt) <= 0f)
                {
                    var way = Flat(l.goal - l.at);
                    if (way.magnitude < 0.8f || l.stuck > 1f) { l.wait = R(2f, 9f); l.stuck = 0f; l.goal = Somewhere() ?? l.at; }
                    else { l.turn = Mathf.MoveTowardsAngle(l.turn, Quaternion.LookRotation(way).eulerAngles.y, 220f * dt); want = 1.35f; }
                }
                l.pace = Mathf.Lerp(l.pace, want, 1f - Mathf.Exp(-5f * dt));
                if (l.pace > 0.05f)
                {
                    var p = site.Move(l.at, l.at + Quaternion.Euler(0f, l.turn, 0f) * Vector3.forward * l.pace * dt, 0.6f, false);
                    l.stuck = Flat(p - l.at).magnitude < l.pace * dt * 0.4f ? l.stuck + dt : Mathf.Max(0f, l.stuck - dt);
                    l.at = p;
                }
                foreach (var o in folk) { if (o == l) continue; var d = Flat(l.at - o.at); if (d.sqrMagnitude < 1.7f && d.sqrMagnitude > 1e-4f) l.at = site.Move(l.at, l.at + d.normalized * dt * 0.8f, 0.6f, false); }
                l.at.y = site.HeightAt(l.at.x, l.at.z);
                var (up, spin) = (0f, 0f);
                if (l.greeting >= 0f) { l.greeting += dt; (up, spin) = Greets.Pose(l.body, who.plan.greet, l.greeting); if (l.greeting > Greets.Takes) l.greeting = -1f; }
                // (Those far off or behind you move only now and then.)
                l.body.transform.SetPositionAndRotation(l.at + Vector3.up * up * l.body.Height * l.size, Quaternion.Euler(0f, l.turn + spin, 0f));
                float off = (l.at - eye).magnitude;
                if (off > 45f && (Time.frameCount + folk.IndexOf(l)) % 3 != 0) continue;
                l.body.walk = Mathf.Clamp01(l.pace / 1.35f);
                l.body.lookAt = far < 14f && player != null ? you + Vector3.up * player.body.Height * 0.8f : (Vector3?)null;
                l.body.Tick(off > 45f ? dt * 3f : dt, l.pace / l.size);
                l.body.Animate(l.clock);
                if (l == with && x.game.talk.said < 1.6f) l.body.MouthVisual?.Act(l.clock);
            }
            // Nobody walks through them; but they step aside when one comes that way.
            if (player != null && !talks)
                foreach (var l in folk)
                {
                    var d = Flat(you - l.at);
                    float room = 0.55f + player.Radius * 0.6f;
                    if (d.magnitude >= room || d.sqrMagnitude <= 1e-4f) continue;
                    player.transform.position = site.Move(you, you + d.normalized * (room - d.magnitude), player.Radius, false);
                    var aside = Vector3.Cross(Vector3.up, d.normalized) * (folk.IndexOf(l) % 2 == 0 ? 1f : -1f);
                    l.at = site.Move(l.at, l.at + (aside - d.normalized * 0.5f) * 2.4f * dt, 0.6f, false);
                }
            var c = new Color(1f, 0.72f, 0.36f);
            foreach (var l in lamps) if ((l - eye).sqrMagnitude < 150f * 150f) x.glow.Orb(l, 0.75f, c * 0.55f);
        }

        void OnDestroy() { foreach (var m in made) if (m != null) Spork.Cell.CellAssets.Kill(m); }
    }
}

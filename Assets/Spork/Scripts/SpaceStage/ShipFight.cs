using System.Collections.Generic;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// One ship of another people: it flies round their world, comes to meet you, or fights.
    public class OtherShip
    {
        public enum Do { Round, Come, Stay, Fight, Away, Fall, Gone }
        public const float Pace = 90f, FightPace = 165f, BoltSpeed = 640f, Sees = 620f;

        public People who;
        public VehicleBody body;
        /// Who sits in it (seen only when it has to get out).
        public CreatureBody crew;
        public Do doing;
        /// Seen from the sun, like everything out there.
        public Vector3 at;
        public Quaternion turn = Quaternion.identity;
        public float speed = Pace, hull = Hull, size, clock;
        public const float Hull = 14f;
        /// It fights you; it fights for you; it is only a duel.
        public bool foe, helper, duel;
        /// It has just been hit (goes out quickly).
        public float hit;
        /// Caught in your net for so long.
        public float caught;
        /// You or your friends have hit it: now it is after you, not after the town.
        public bool roused;
        float left, rest, side, bank;
        Vector3 past, spin;
        readonly Vector3 middle;
        readonly Skies all;

        public Vector3 Way => turn * Vector3.forward;
        public Vector3 Velocity => Way * speed;
        public bool There => doing != Do.Fall && doing != Do.Gone;

        public OtherShip(Skies skies, People p, Vector3 at, Vector3 way, bool withCrew)
        {
            (all, who, this.at, turn) = (skies, p, at, Quaternion.LookRotation(way));
            body = new GameObject("Ship of " + p.Those).AddComponent<VehicleBody>();
            body.transform.SetParent(skies.transform, false);
            body.Build(p.ship);
            body.Burn(0f, 0f, 0f, skies.game.cam, 1f);
            middle = Vector3.up * body.shape.ride * body.Scale;
            size = Mathf.Max(body.Size.x, body.Size.z, body.Size.y * 0.5f);
            clock = skies.R(0f, 60f);
            side = skies.R(0f, 1f) < 0.5f ? -1f : 1f;
            if (withCrew)
            {
                crew = new GameObject("crew").AddComponent<CreatureBody>();
                crew.transform.SetParent(skies.transform, false);
                crew.Build(p.body);
                crew.transform.localScale = Vector3.one * (size * 0.3f / Mathf.Max(0.2f, crew.Height));
                crew.gameObject.SetActive(false);
            }
        }

        public void Go(Do what, float secs = 30f) => (doing, left) = (what, secs);

        // ---------- How it flies ----------

        /// Toward that place, round whatever lies in the way.
        void Fly(Vector3 to, float pace, float rate, float dt)
        {
            var way = (to - at).normalized;
            foreach (var b in all.game.system.bodies)
            {
                var away = at - b.at;
                float gap = away.magnitude - b.radius - b.gap - size, band = 90f + speed * 1.2f + b.radius * 0.15f;
                if (gap > band) continue;
                away.Normalize();
                float into = -Vector3.Dot(way, away);
                if (into < -0.1f) continue;
                var along = Vector3.ProjectOnPlane(way, away);
                if (along.sqrMagnitude < 0.01f) along = Vector3.ProjectOnPlane(turn * Vector3.right, away);
                way = (along.normalized + away * Mathf.Lerp(0.8f, 0.02f, gap / band)).normalized;
            }
            // (Not through you or one another.)
            var you = at - all.game.flight.at;
            float room = size + all.game.view.len * 0.6f + 16f;
            if (you.sqrMagnitude < room * room * 2.2f) way = (way + you.normalized * 1.1f).normalized;
            foreach (var o in all.ships)
            {
                if (o == this || o.doing == Do.Gone) continue;
                var d = at - o.at;
                float r = size + o.size + 8f;
                if (d.sqrMagnitude < r * r) { way = (way + d.normalized * 0.9f).normalized; at += d.normalized * (12f * dt); }
            }
            var up = Vector3.ProjectOnPlane(Vector3.up, way);
            var want = Quaternion.LookRotation(way, up.sqrMagnitude < 0.02f ? turn * Vector3.up : up);
            float round = Vector3.SignedAngle(Way, way, turn * Vector3.up);
            turn = Quaternion.RotateTowards(turn, want, rate * dt);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-round, -40f, 40f), 1f - Mathf.Exp(-3f * dt));
            speed = Mathf.Lerp(speed, pace, 1f - Mathf.Exp(-1.6f * dt));
            at += Way * speed * dt;
            foreach (var b in all.game.system.bodies)
            {
                var away = at - b.at;
                float least = b.radius + b.gap * 0.8f + size;
                if (away.sqrMagnitude < least * least) at = b.at + away.normalized * least;
            }
        }

        /// Keeps its place beside you, whatever you do, and points where you point.
        void Beside(Vector3 to, float dt)
        {
            var f = all.game.flight;
            var by = Vector3.ClampMagnitude((to - at) * 1.3f, 130f);
            var way = f.Forward * f.speed + by;
            float k = 1f - Mathf.Exp(-2.2f * dt);
            speed = Mathf.Lerp(speed, way.magnitude, k);
            at += way * dt;
            var want = Quaternion.Slerp(f.turn, Quaternion.LookRotation(way.sqrMagnitude > 1f ? way : f.Forward, f.Up), Mathf.Clamp01(by.magnitude / 130f) * 0.7f);
            turn = Quaternion.Slerp(turn, want, k);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-Vector3.Dot(by, turn * Vector3.right) * 0.3f, -25f, 25f), k);
            foreach (var b in all.game.system.bodies)
            {
                var away = at - b.at;
                float least = b.radius + b.gap + size;
                if (away.sqrMagnitude < least * least) at = b.at + away.normalized * least;
            }
        }

        public void Step(float dt)
        {
            clock += dt;
            left -= dt;
            hit = Mathf.Max(0f, hit - dt * 4f);
            var g = all.game;
            var you = g.flight.at;
            float far = (at - you).magnitude;
            if (caught > 0f && There)
            {
                // It drifts, and pulls at the net.
                caught -= dt;
                left += dt;
                speed *= Mathf.Exp(-3f * dt);
                at += Way * speed * dt;
                bank = 14f * Mathf.Sin(clock * 9f);
                Show(far);
                return;
            }
            switch (doing)
            {
                case Do.Round:
                {
                    // A wide ring round their world, each at its own height.
                    var c = all.Middle;
                    var out_ = at - c.at;
                    float r = c.radius * 1.28f + 130f + size * 2f;
                    var axis = Quaternion.Euler(14f * side, 0f, 9f) * Vector3.up * side;
                    var on = Vector3.ProjectOnPlane(out_, axis);
                    if (on.sqrMagnitude < 1f) on = Vector3.right;
                    Fly(c.at + Quaternion.AngleAxis(24f, axis) * on.normalized * r, Pace, 34f, dt);
                    break;
                }
                case Do.Come:
                {
                    var to = you + g.flight.turn * new Vector3(side * (g.view.len * 0.8f + size + 14f), 4f, 70f + size);
                    float off = (to - at).magnitude;
                    if (off < 190f) Beside(to, dt); else Fly(to, Mathf.Clamp(off * 0.8f, g.flight.speed + 10f, 900f), 80f, dt);
                    if (off < 45f + size) { Go(Do.Stay, 45f); all.Hail(this); }
                    if (left < 0f) Go(Do.Round);
                    break;
                }
                case Do.Stay:
                {
                    // Beside you, as fast as you are.
                    var to = you + g.flight.turn * new Vector3(side * (g.view.len * 0.75f + size + 10f), 5f + 2f * Mathf.Sin(clock * 0.7f), 62f + size);
                    if ((to - at).magnitude < 260f) Beside(to, dt); else Fly(to, Mathf.Clamp((to - at).magnitude, g.flight.speed + 10f, 700f), 80f, dt);
                    if (far > 700f || left < 0f && !g.talk.On) Go(Do.Round);
                    break;
                }
                case Do.Fight: Fight(dt); break;
                case Do.Away:
                    Fly(at + (at - you).normalized * 900f + Vector3.up * 200f, 420f, 60f, dt);
                    if (left < 0f || far > 3500f) Go(Do.Gone);
                    break;
                case Do.Fall:
                    at += past * dt;
                    past *= Mathf.Exp(-0.5f * dt);
                    turn = Quaternion.Euler(spin * dt) * turn;
                    if ((rest -= dt) < 0f) { rest = 0.09f; all.Puff(at + all.Any() * size * 0.6f, all.Any() * 5f, size * 0.55f, new Color(1f, 0.5f, 0.2f) * all.R(0.4f, 1f), 0.6f); }
                    if (left < 0f) { all.Burst(this); Go(Do.Gone); }
                    break;
            }
            Show(far);
        }

        void Fight(float dt)
        {
            var (to, way, there) = all.Prey(this);
            if (!there) { Fly(at + Way * 400f, Pace, 20f, dt); return; }
            var d = to - at;
            float far = d.magnitude;
            rest -= dt;
            // (A friend who has got far away from you comes back first.)
            if (helper && (at - all.game.flight.at).magnitude > Skies.Guard) { past = Vector3.zero; Fly(all.game.flight.at, 380f, 90f, dt); return; }
            // Ship against ship they hurry more, and turn their guns, too: both are quick, and neither would ever hit otherwise.
            bool ship = helper || foe && (to - all.game.flight.at).sqrMagnitude > 1f;
            float round = ship ? 95f : 64f, guns = ship ? 24f : 8f;
            if (past != Vector3.zero)
            {
                // Past them and round again.
                Fly(past, FightPace * 1.12f, 62f, dt);
                // (And then there is time for the next run.)
                if (left < 0f || (past - at).sqrMagnitude < 2500f) (past, left) = (Vector3.zero, 9f);
                return;
            }
            Fly(to + way * Mathf.Min(1.2f, far / 600f), far > 700f ? 380f : ship && far > 260f ? FightPace * 1.7f : FightPace, round, dt);
            if (far < 95f + size + (foe && !duel ? all.game.view.len * 0.5f : 0f) || left < 0f && far < Sees)
            {
                var o = Vector3.Cross(d, Vector3.up).normalized * side + Vector3.up * all.R(-0.6f, 0.8f);
                past = at + d.normalized * 260f + o.normalized * 330f;
                side = -side;
                Go(Do.Fight, all.R(2.2f, 3.6f));
                return;
            }
            // (Those who are after a town shoot at its houses.)
            var lead = all.Goes(this) ? all.Spot - at : to + way * (far / BoltSpeed) - at;
            if (all.Holds || rest > 0f || far > Sees || Vector3.Angle(Way, lead) > guns || foe && !all.May(this)) return;
            rest = all.R(1f, 1.7f);
            if (left > 4f) left = 4f;
            var aim = Quaternion.Euler(all.Any() * 1.3f) * lead.normalized;
            foreach (int s in new[] { -1, 1 }) all.Shoot(this, at + turn * new Vector3(s * body.Size.x * 0.4f, 0f, body.Size.z * 0.7f), aim);
        }

        /// It was hit so hard. True when that was the end of it.
        public bool Hurt(float much)
        {
            if (!There) return false;
            hull -= much;
            hit = 1f;
            if (hull > 0f) return false;
            Go(Do.Fall, 1.7f);
            past = Velocity * 0.7f;
            spin = all.Any() * 130f;
            foe = false;
            return true;
        }

        void Show(float far)
        {
            bool shows = doing != Do.Gone && far < 5200f;
            if (body.gameObject.activeSelf != shows) body.gameObject.SetActive(shows);
            if (!shows) return;
            var deck = turn * Quaternion.Euler(0f, 0f, bank);
            body.transform.SetPositionAndRotation(at - all.game.flight.at - deck * middle, deck);
        }
    }

    /// All ships of others round this star, all shots, and what becomes of them. Everything is measured from the sun, and drawn round your ship.
    public class Skies : MonoBehaviour
    {
        /// How long nobody lies in wait after a band, how much one repair costs, and what a beaten ship brings.
        public const float Quiet = 600f, TalkFrom = 210f;
        /// How far from you friends fight.
        public const float Guard = 1100f;
        public const int Repair = 150, ShipShells = 60, BandShells = 200, MostFoes = 6;

        public SpaceStageGame game;
        public readonly List<OtherShip> ships = new List<OtherShip>();
        public Glow glow;
        /// The people of this star and their world (null: nobody lives here).
        public People here;
        public PlanetPlan world;
        /// A fight goes on: with whom, and how many more waves come.
        public bool fighting;
        public People against;
        public int waves;
        /// Asked by the mouse: shoot. And whom your shots go to now.
        public bool held;
        public OtherShip target;
        /// How long ago you were hit, and how bright your shield still shines.
        public float quiet = 99f, shine;
        /// Nobody shoots (while you talk).
        public bool Holds => game.talk.On;
        /// 0: no; else how far you are into being towed (seconds).
        public float tow;
        public float Dark => tow <= 0f ? 0f : Mathf.Clamp01(tow < 1.4f ? (tow - 0.5f) / 0.8f : (2.8f - tow) / 1.2f);
        public int beaten;

        /// (What it is of yours, how long it flies, and whom it follows.)
        class Bolt { public Vector3 at, way; public float age, power, life = 1.6f; public OtherShip from, to; public bool yours, town; public Color c; public Fitting kind; }
        /// Which of your ship's weapons is in use (see Harbor.Guns).
        public int gun;
        readonly float[] rests = new float[4];
        /// Another weapon of the ship. False when you don't have it.
        public bool Take(int n) { if (!Harbor.Has(game.space, n)) return false; gun = n; game.hud.TellGuns(); return true; }
        readonly List<Bolt> bolts = new List<Bolt>();
        class Bit { public Vector3 at, way; public float age, life, r; public Color c; public int kind; public OtherShip who; }
        readonly List<Bit> bits = new List<Bit>();
        System.Random dice = new System.Random(5);
        float rest, nextIn = -1f, helpIn = -1f, hailIn = -1f, lost, asked, clock, wait;
        int hand, wave;
        People lurks;
        bool own;

        public float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        public Vector3 Any() { var v = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)); return v.sqrMagnitude > 0.01f ? v.normalized : Vector3.up; }
        public int Foes { get { int n = 0; foreach (var s in ships) if (s.foe && s.There) n++; return n; } }
        public int Bolts => bolts.Count;
        public (Vector3 at, float radius) Middle => world != null ? (world.at, world.radius) : (game.flight.at, 200f);

        public static Skies Make(SpaceStageGame g)
        {
            var s = new GameObject("Other ships").AddComponent<Skies>();
            s.game = g;
            s.glow = Glow.Make(g.cam);
            s.glow.transform.SetParent(s.transform, false);
            return s;
        }

        // ---------- Who is there ----------

        void Clear()
        {
            foreach (var s in ships) Forget(s);
            ships.Clear();
            bolts.Clear();
            bits.Clear();
            (fighting, against, waves, wave, target, nextIn, helpIn, hailIn, lurks, own, lost, wait, raid) = (false, null, 0, 0, null, -1f, -1f, -1f, null, false, 0f, 0f, null);
        }
        static void Forget(OtherShip s) { Spork.Cell.CellAssets.Kill(s.body.gameObject); if (s.crew != null) Spork.Cell.CellAssets.Kill(s.crew.gameObject); }

        /// You have come to this star.
        public void Arrive()
        {
            // (Whoever leaps away from a band has got away from it.)
            if (fighting && against.temper == Temper.Pirates) game.space.raidIn = Quiet;
            Clear();
            var star = game.system.star;
            dice = new System.Random(star.seed + game.space.stars.Count * 77 + game.space.bands);
            here = game.peoples.Of(star);
            world = here != null ? game.stars.WorldOf(star) : null;
            // Those who let the Smother in are smombies now, and their ships come at whoever flies by.
            if (world != null && world.felt > 0 && world.worship)
            {
                game.space.Hear(star.id);
                (here, own) = (game.smother.Smombies(here), true);
                Lurk(here, 5f, 1);
                return;
            }
            if (here != null)
            {
                game.space.Hear(star.id);
                if (game.space.Foe(here)) { own = true; if (here.temper == Temper.Pirates) Lurk(here, 5f, 2); else Patrol(here, 2); }
                else { Patrol(here, 3); hailIn = game.space.With(here).met ? -1f : 3.5f; }
                return;
            }
            bool wished = game.space.wishes.Exists(w => w.kind == Wish.Kind.Band && !w.done && w.star == star.id);
            var band = game.peoples.all.FindAll(p => p.temper == Temper.Pirates && (wished || game.space.Foe(p)));
            // (They lie in wait only once you know what pirates are, not too often, and not where others are at work already.)
            if (star.id != 0 && !(game.raids.On && game.raids.Star == star) && band.Count > 0 && (wished || game.space.bands > 0 && game.space.raidIn <= 0f && dice.Next(100) < 30)) Lurk(band[dice.Next(band.Count)], wished ? 4f : 9f, 1);
        }

        /// (After a walk.) Whoever lives here may be themselves again, or not any more.
        public void Again()
        {
            var w = game.peoples.Of(game.system.star) != null ? game.stars.WorldOf(game.system.star) : null;
            if ((w != null && w.felt > 0 && w.worship) != (here != null && here.number == Smother.SmombieNumber)) Arrive();
        }

        void Patrol(People p, int many)
        {
            for (int i = 0; i < many; i++)
            {
                float a = i * 2.2f + R(0f, 1f), r = world.radius * 1.28f + 160f;
                // (The first of them where you see it.)
                var o = i == 0 ? Vector3.ProjectOnPlane(game.flight.at - world.at, Vector3.up).normalized : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (o == Vector3.zero) o = Vector3.forward;
                ships.Add(new OtherShip(this, p, world.at + (o + Vector3.up * 0.15f * i).normalized * r, Vector3.Cross(Vector3.up, o), false));
            }
        }

        void Lurk(People p, float secs, int many) => (lurks, nextIn, waves, wave) = (p, secs, many, 0);

        /// So many ships of a band, from far off, straight at you.
        public void Attack(People p, int many)
        {
            var f = game.flight;
            (fighting, against, lost) = (true, p, 0f);
            many = Mathf.Clamp(many, 1, MostFoes);
            var from = own && world != null ? (world.at - f.at).normalized : f.Forward;
            from = (from + f.Up * 0.5f + Any() * 0.35f).normalized;
            for (int i = 0; i < many; i++)
            {
                var at = f.at + from * R(1000f, 1200f) + Any() * (60f + many * 22f);
                foreach (var b in game.system.bodies) { var away = at - b.at; float least = b.radius + b.gap + 90f; if (away.magnitude < least) at = b.at + away.normalized * least; }
                var s = new OtherShip(this, p, at, f.at - at, true) { foe = true };
                s.Go(OtherShip.Do.Fight, R(6f, 10f));
                ships.Add(s);
            }
            helpIn = Friend(game.system.star, against) != null ? 7f : -1f;
            game.sounds.Say(p);
            if (p.number == Smother.SmombieNumber) game.hud.events.Add($"<b>Smombies!</b> {(many == 1 ? "One ship" : many + " ships")} full of them. The Smother steers them. Hold the <b>left mouse button</b> to shoot.", 10f, true);
            else game.hud.events.Add($"<b>Pirates!</b> {(many == 1 ? "One ship" : many + " ships")} of {p.Those}. Hold the <b>left mouse button</b> to shoot.", 10f, true);
        }

        // ---------- A raid on your town (see Raids) ----------

        /// The world with the town they are after (null: no raid here).
        public PlanetPlan raid;
        readonly float[] gunRests = new float[Raids.MostGuns];
        /// Where the town lies on its globe, seen from the sun: on the bright side.
        Vector3 SpotWay { get { var sun = -raid.at.normalized; return (sun * 0.8f + Vector3.Cross(sun, Vector3.up).normalized * 0.4f + Vector3.up * 0.34f).normalized; } }
        public Vector3 Spot => raid.at + SpotWay * raid.radius;
        /// This one is after the town, not after you. (You draw them off it: half of them when you come near, and each one you hit.)
        public bool Goes(OtherShip s)
        {
            if (raid == null || !s.foe || s.duel || s.who != against) return false;
            float far = (s.at - game.flight.at).magnitude;
            return far > 2400f || !s.roused && !(far < 1300f && ships.IndexOf(s) % 2 == 0);
        }
        public int AtTown { get { int n = 0; foreach (var s in ships) if (s.There && Goes(s)) n++; return n; } }

        /// They are here: so many ships over the town.
        public void Raid(People p, int many, PlanetPlan town)
        {
            (raid, fighting, against, lost, waves, nextIn) = (town, true, p, 0f, 0, -1f);
            for (int i = 0; i < many; i++)
            {
                var at = town.at + (SpotWay + Any() * 0.35f).normalized * (town.radius + R(500f, 700f));
                var s = new OtherShip(this, p, at, Vector3.Cross(SpotWay, Any()).normalized, true) { foe = true };
                s.Go(OtherShip.Do.Fight, R(6f, 10f));
                ships.Add(s);
            }
            helpIn = Friend(game.system.star, p) != null ? 7f : -1f;
        }

        /// They have what they wanted, and go.
        public void Leave()
        {
            foreach (var s in ships) if (s.foe && s.who == against || s.helper) { s.foe = false; s.Go(OtherShip.Do.Away, 16f); }
            if (raid != null) (fighting, against, helpIn) = (false, null, -1f);
            raid = null;
        }

        /// The guns down there shoot at whoever is nearest.
        void TownGuns(float dt)
        {
            var c = raid != null && fighting && !Holds ? game.worlds.Of(raid) : null;
            if (c == null) return;
            var way = SpotWay;
            var side = Vector3.Cross(way, Vector3.up).normalized;
            for (int i = 0; i < Mathf.Min(c.guns, gunRests.Length); i++)
            {
                if ((gunRests[i] -= dt) > 0f) continue;
                var from = Spot + way * 7f + side * (i - 1) * 16f;
                OtherShip best = null;
                float least = 1000f;
                // (Only what is over the edge of the world.)
                foreach (var s in ships) { var d = s.at - from; if (s.foe && s.There && d.magnitude < least && Vector3.Angle(d, way) < 80f) (least, best) = (d.magnitude, s); }
                if (best == null) continue;
                gunRests[i] = R(1.3f, 1.9f);
                var to = best.at + best.Velocity * (least / OtherShip.BoltSpeed) - from;
                bolts.Add(new Bolt { at = from, way = to.normalized * OtherShip.BoltSpeed, town = true, power = 1.3f, c = new Color(0.35f, 1f, 0.55f) });
                Puff(from, way * 6f, 7f, new Color(0.35f, 1f, 0.55f), 0.3f);
            }
        }

        /// A friend near enough to that star to send help (null: nobody).
        public People Friend(Star star, People not)
        {
            foreach (var p in game.peoples.all)
            {
                if (game.space.Mood(p) < SpaceSave.Friend && !game.space.Sworn(p) || game.space.Foe(p) || p == not) continue;
                var s = game.peoples.Nearest(p, star);
                if (s != null && (s.at - star.at).magnitude < 20f) return p;
            }
            return null;
        }

        /// A duel for honor with one of theirs.
        public bool Duel(People p)
        {
            var s = ships.Find(x => x.who == p && x.There);
            if (s == null || fighting) return false;
            (fighting, against, game.shield, lost, waves, wave) = (true, p, 1f, 0f, 0, 1);
            (s.duel, s.foe, s.hull) = (true, true, OtherShip.Hull * 1.3f);
            s.Go(OtherShip.Do.Fight, 8f);
            game.hud.events.Add("<b>A duel.</b> Hold the <b>left mouse button</b> to shoot. Nobody gets hurt.", 9f);
            return true;
        }

        /// The pirates take your shells, and leave you alone.
        public void Truce()
        {
            foreach (var s in ships) if (s.foe) { s.foe = false; s.Go(OtherShip.Do.Away, 14f); }
            (fighting, against, waves, nextIn, helpIn) = (false, null, 0, -1f, -1f);
            foreach (var s in ships) if (s.helper) s.Go(OtherShip.Do.Away, 14f);
            game.space.raidIn = Quiet;
        }

        /// The nearest of them you can talk to (null: none).
        public OtherShip Near
        {
            get
            {
                if (tow > 0f) return null;
                OtherShip best = null;
                float least = TalkFrom;
                foreach (var s in ships) { float d = (s.at - game.flight.at).magnitude - s.size - (s.doing == OtherShip.Do.Stay || s.doing == OtherShip.Do.Come ? 60f : 0f); if (s.There && !s.duel && s.doing != OtherShip.Do.Away && d < least) (least, best) = (d, s); }
                return best;
            }
        }
        /// The nearest one of all that isn't yours (for the arrow and the name).
        public OtherShip Next(System.Func<OtherShip, bool> fits)
        {
            OtherShip best = null;
            float least = float.MaxValue;
            foreach (var s in ships) { float d = (s.at - game.flight.at).sqrMagnitude; if (s.There && d < least && fits(s)) (least, best) = (d, s); }
            return best;
        }

        /// Somebody of theirs stays beside you while you talk; and flies on afterward.
        public void Stand(People p)
        {
            var s = Next(o => o.who == p && !o.foe);
            if (s != null && s.doing == OtherShip.Do.Round) s.Go(OtherShip.Do.Come, 60f);
            else if (s != null && s.doing == OtherShip.Do.Stay) s.Go(OtherShip.Do.Stay, 60f);
        }
        public void Bye(People p) { foreach (var s in ships) if (s.who == p && (s.doing == OtherShip.Do.Stay || s.doing == OtherShip.Do.Come)) s.Go(OtherShip.Do.Stay, 5f); }

        public void Hail(OtherShip s)
        {
            if (game.space.With(s.who).met || asked > clock) return;
            asked = clock + 60f;
            game.hud.events.Add($"A ship of <b>{s.who.Those}</b> flies beside you. Press <b>E</b> to talk.", 10f);
        }

        // ---------- Fighting ----------

        /// Whom this one is after: where, how it moves, and whether there is anybody.
        public (Vector3 at, Vector3 way, bool there) Prey(OtherShip s)
        {
            // (Over the houses, not into them.)
            if (Goes(s)) return (Spot + SpotWay * (130f + s.size), Vector3.zero, true);
            if (s.foe && !s.duel)
            {
                // (Some of them turn on whoever helps you.)
                OtherShip other = null;
                int n = ships.IndexOf(s);
                // (But not far away from you.)
                if (n % 2 == 1) foreach (var o in ships) if (o.helper && o.There && (o.at - game.flight.at).magnitude < Guard) { other = o; break; }
                if (other != null) return (other.at, other.Velocity, true);
            }
            if (s.foe) return (game.flight.at, game.flight.Forward * game.flight.speed, tow <= 0f);
            OtherShip best = null;
            float least = float.MaxValue;
            // (Friends go for whoever is near you, not only near them.)
            foreach (var o in ships) { float d = (o.at - s.at).magnitude + 1.5f * (o.at - game.flight.at).magnitude; if (o.foe && o.There && d < least) (least, best) = (d, o); }
            return best != null ? (best.at, best.Velocity, true) : (default, default, false);
        }

        float turnOf;
        /// Only a few shoot at the same time.
        public bool May(OtherShip s) { if (clock < turnOf) return false; turnOf = clock + 0.32f; return true; }

        public void Shoot(OtherShip from, Vector3 at, Vector3 way)
            => bolts.Add(new Bolt { at = at, way = way * OtherShip.BoltSpeed, from = from, power = 1f, c = from.foe && !from.duel ? new Color(1f, 0.24f, 0.12f) : from.helper ? new Color(0.35f, 1f, 0.55f) : new Color(1f, 0.6f, 0.2f) });

        const float YourSpeed = 950f, YourFar = 950f;
        /// The one nearest to where your ship points.
        void Aim()
        {
            target = null;
            float best = 15f;
            var f = game.flight;
            foreach (var s in ships)
            {
                if (!s.foe || !s.There) continue;
                var d = s.at - f.at;
                if (d.magnitude > YourFar) continue;
                float off = Vector3.Angle(f.Forward, d) - Mathf.Atan2(s.size, d.magnitude) * Mathf.Rad2Deg;
                if (off < best) (best, target) = (off, s);
            }
        }

        void Fire(float dt)
        {
            rest -= dt;
            for (int i = 0; i < rests.Length; i++) rests[i] -= dt;
            Aim();
            if (!Harbor.Has(game.space, gun)) gun = 0;
            if (!held || rest > 0f || rests[gun] > 0f || Holds || tow > 0f) return;
            var kind = Harbor.Guns[gun];
            rest = 0.13f;
            rests[gun] = kind switch { Fitting.Burst => 0.75f, Fitting.Seeker => 2.2f, Fitting.Net => 5f, _ => 0f };
            var f = game.flight;
            hand = -hand == 0 ? 1 : -hand;
            var deck = game.Deck;
            var from = f.at + deck * new Vector3(hand * Mathf.Min(game.ship.Size.x * 0.5f, 9f), -1.2f, game.ship.Size.z * 0.8f);
            var way = f.Forward;
            if (target != null)
            {
                float t = (target.at - from).magnitude / YourSpeed;
                way = (target.at + target.Velocity * t - from).normalized;
            }
            float power = Harbor.Cannon(game.space);
            game.sounds.Once(kind.ToString());
            switch (kind)
            {
                case Fitting.Burst:
                    var turn = Quaternion.LookRotation(way, f.Up);
                    for (int i = 0, n = Harbor.Burst(game.space); i < n; i++)
                    {
                        float a = i * 6.283f / n;
                        var off = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.034f;
                        bolts.Add(new Bolt { at = from, way = turn * (Vector3.forward + off).normalized * YourSpeed, yours = true, power = 1.1f, life = 0.55f, c = new Color(1f, 0.72f, 0.3f), kind = kind });
                    }
                    break;
                case Fitting.Seeker: bolts.Add(new Bolt { at = from, way = f.Forward * 380f, yours = true, power = Harbor.Seeker(game.space), life = 6f, to = target, c = new Color(1f, 0.45f, 0.8f), kind = kind }); break;
                case Fitting.Net: bolts.Add(new Bolt { at = from, way = way * 620f, yours = true, power = 0f, life = 1.7f, c = new Color(0.45f, 1f, 0.75f), kind = kind }); break;
                default: bolts.Add(new Bolt { at = from, way = way * YourSpeed, yours = true, power = power, c = new Color(0.35f, 0.8f, 1f) }); break;
            }
        }

        /// It goes after whoever it was sent after (or whoever is nearest by then), in a curve.
        void Seek(Bolt b, float dt)
        {
            if (b.to == null || !b.to.There || !b.to.foe) b.to = Next(s => s.foe);
            if (b.to == null) return;
            float pace = Mathf.Min(b.way.magnitude + 260f * dt, 620f);
            var to = b.to.at + b.to.Velocity * ((b.to.at - b.at).magnitude / pace) - b.at;
            b.way = Vector3.RotateTowards(b.way, to, 3.4f * dt, 0f).normalized * pace;
            Puff(b.at, Any() * 3f, 1.4f, b.c * 0.5f, 0.45f);
        }

        void StepBolts(float dt)
        {
            var f = game.flight;
            float you = game.view.len * 0.5f + 3f;
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                if (b.kind == Fitting.Seeker) Seek(b, dt);
                var from = b.at;
                b.at += b.way * dt;
                b.age += dt;
                bool gone = b.age > b.life;
                foreach (var y in game.system.bodies)
                {
                    if ((b.at - y.at).sqrMagnitude >= y.radius * y.radius) continue;
                    gone = true;
                    // Where it hits the town it flares up.
                    if (raid != null && y.plan == raid && b.from != null && b.from.foe) { Puff(b.at, Vector3.zero, 13f, new Color(1f, 0.55f, 0.2f), 0.7f); Puff(b.at, Vector3.zero, 20f, new Color(1f, 0.4f, 0.15f) * 0.8f, 0.6f, 1); }
                }
                foreach (var s in ships)
                {
                    if (gone) break;
                    if (!s.There || s == b.from || b.town && !s.foe || b.from != null && !(s.helper && b.from.foe || s.foe && b.from.helper)) continue;
                    if (Off(from, b.at, s.at) > s.size + (b.yours && s.foe ? 5f : 0f)) continue;
                    gone = true;
                    Spark(b.at, b.c);
                    if (b.yours && !s.foe) { Struck(s); continue; }
                    s.roused |= !b.town;
                    if (b.kind == Fitting.Net && b.yours) { s.caught = Harbor.Net(game.space); s.hit = 1f; Puff(s.at, Vector3.zero, s.size * 3f, b.c * 0.8f, 0.6f, 1); continue; }
                    if (b.kind == Fitting.Seeker && b.yours) { Puff(b.at, Vector3.zero, 16f, b.c, 0.4f); Puff(b.at, Vector3.zero, 26f, b.c * 0.8f, 0.5f, 1); }
                    // (In a duel one stops in time.)
                    if (s.duel && s.hull - b.power <= OtherShip.Hull * 0.3f) { Won(s); continue; }
                    if (s.Hurt(b.power)) Beat(s);
                }
                if (!gone && b.from != null && b.from.foe && tow <= 0f && Off(from, b.at, f.at) < you) { gone = true; Spark(b.at, b.c); Hurt(0.055f); }
                if (gone) bolts.RemoveAt(i);
            }
        }
        static float Off(Vector3 a, Vector3 b, Vector3 p) { var d = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(1e-4f, d.sqrMagnitude)); return (a + d * t - p).magnitude; }

        /// You are hit: first the shield, then the hull.
        public void Hurt(float much)
        {
            much *= Spork.Menu.GameSettings.Hurts;
            (quiet, shine) = (0f, 1f);
            game.sounds.Once("Hurt", 1f, 0.15f);
            game.view.jolt = 1f;
            if (game.shield > 0f) { game.shield = Mathf.Max(0f, game.shield - much / Harbor.Shield(game.space)); if (game.shield > 0f) return; if (ships.Exists(s => s.duel)) Lose(); else game.hud.events.Add("Your shield is gone. Get away, or finish it.", 6f, true); return; }
            game.hull = Mathf.Max(0f, game.hull - much / Harbor.Hull(game.space));
            if (game.hull <= 0f) Down();
        }

        /// You shot at somebody who did nothing to you.
        void Struck(OtherShip s)
        {
            s.hit = 1f;
            if (s.helper || game.space.Foe(s.who)) return;
            var b = game.space.With(s.who);
            b.struck++;
            if (b.struck % 6 == 1) { game.space.Please(s.who, -8f); game.hud.events.Add($"{s.who.Big} ask you to stop shooting at them.", 8f, true); }
            if (b.struck % 6 != 0) return;
            b.mood = Mathf.Min(b.mood, -45f);
            foreach (var o in ships) if (o.who == s.who) { o.foe = true; o.Go(OtherShip.Do.Fight, 8f); }
            (fighting, against, waves, wave, lost) = (true, s.who, 0, 1, 0f);
            game.hud.events.Add($"You have wronged {s.who.Those}. Now they defend themselves.", 10f, true);
        }

        /// One of theirs is beaten.
        void Beat(OtherShip s)
        {
            Pay(s.who);
        }
        /// One ship less of theirs, wherever it was shot down.
        public void Pay(People p) { beaten++; if (p.temper == Temper.Pirates) game.space.shells += ShipShells; }

        void Won(OtherShip s)
        {
            (s.duel, s.foe, s.hull) = (false, false, OtherShip.Hull);
            s.Go(OtherShip.Do.Come, 30f);
            (fighting, against) = (false, null);
            game.space.Please(s.who, 45f);
            game.hud.events.Add($"You won the duel. {s.who.Big} respect you now.", 10f);
            game.Keep();
        }
        void Lose()
        {
            foreach (var s in ships) if (s.duel) { (s.duel, s.foe, s.hull) = (false, false, OtherShip.Hull); s.Go(OtherShip.Do.Come, 30f); }
            (fighting, against, game.shield) = (false, null, 0.4f);
            game.hud.events.Add("They won this time. Ask them again whenever you like.", 9f);
        }

        /// The last one is beaten.
        void Over()
        {
            var p = against;
            bool raided = raid != null;
            (fighting, against, raid) = (false, null, null);
            foreach (var s in ships) if (s.helper && s.There) s.Go(OtherShip.Do.Away, 16f);
            bool pirates = Reward(p);
            if (raided) game.raids.Won();
            if (!pirates) return;
            foreach (var w in game.space.wishes) if (w.kind == Wish.Kind.Band && w.star == game.system.star.id && !w.done) { w.done = true; game.hud.events.Add($"{game.peoples.all[w.people].Big} will be glad. Tell them.", 9f); }
            if (own && p == here)
            {
                var b = game.space.With(p);
                (b.tamed, b.mood) = (true, SpaceSave.Fine);
                game.hud.events.Add($"{p.Big} give up. From now on you can talk to them, and land there.", 12f);
                hailIn = 12f;
                own = false;
            }
            game.hud.Banded();
            game.Keep();
        }

        /// What a beaten band brings (and those you had wronged are quits with you). True: they were pirates.
        public bool Reward(People p)
        {
            if (p.number == Smother.SmombieNumber)
            {
                (own, game.space.raidIn) = (false, Quiet);
                game.space.shells += BandShells;
                game.hud.events.Add($"No smombie flies here any more.  +{BandShells} shells. Now you can land, and burn the Smother itself.", 11f);
                return false;
            }
            if (p.temper != Temper.Pirates)
            {
                game.space.With(p).mood = SpaceSave.Wronged + 5f;
                game.hud.events.Add($"{p.Big} let you be. Say sorry to them one day.", 9f);
                return false;
            }
            int shells = BandShells + game.space.bands * 25;
            game.space.bands++;
            game.space.shells += shells;
            game.space.raidIn = Quiet;
            game.hud.events.Add($"The band is beaten.  +{shells} shells", 9f);
            game.hud.Banded();
            return true;
        }

        /// Your ship can't go on.
        void Down()
        {
            if (tow > 0f) return;
            tow = 0.001f;
            held = false;
            for (int i = 0; i < 26; i++) Puff(game.flight.at + Any() * game.view.len * 0.3f, Any() * R(4f, 22f), R(2f, 6f), new Color(1f, 0.55f, 0.2f) * R(0.3f, 0.9f), R(0.6f, 1.4f));
        }

        void Tow(float dt)
        {
            float was = tow;
            tow += dt;
            if (was < 1.4f && tow >= 1.4f)
            {
                // (Then nobody holds them back any more.)
                if (raid != null) game.raids.Lost();
                // To the nearest place where you are welcome.
                var from = game.system.star;
                Star to = game.stars.all[0];
                float least = (to.at - from.at).sqrMagnitude;
                foreach (var s in game.stars.all)
                {
                    var p = game.peoples.Of(s);
                    if (p == null || !game.space.With(p).met || !game.space.Welcome(p) || p.temper == Temper.Pirates) continue;
                    float d = (s.at - from.at).sqrMagnitude;
                    if (d < least) (least, to) = (d, s);
                }
                // (Your own towns are places like that, too.)
                PlanetPlan town = null;
                foreach (var c in game.worlds.Towns)
                {
                    var s = game.stars.all[c.key / 8];
                    float d = (s.at - from.at).sqrMagnitude;
                    if (d < least || d <= least && town == null) (least, to, town) = (d, s, game.worlds.Plan(c.key));
                }
                var who = town == null ? game.peoples.Of(to) : null;
                int pays = Mathf.Min(Repair, Mathf.FloorToInt(game.space.shells));
                game.space.shells -= pays;
                (game.shield, game.hull, quiet) = (1f, 1f, 99f);
                game.space.raidIn = Quiet;
                if (to != from) game.ArriveAt(to.id); else Arrive();
                game.Over(town ?? (who != null ? game.stars.WorldOf(to) : game.Home));
                game.hud.events.Add($"{(who != null ? who.Big + " towed you to their world" : town != null ? $"Your people towed you to <b>{town.name}</b>" : "You were towed home")}, and mended your ship.  -{pays} shells", 12f);
                game.Keep();
            }
            if (tow > 2.8f) tow = 0f;
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            quiet += dt;
            shine = Mathf.Max(0f, shine - dt * 2.2f);
            if (tow > 0f) Tow(dt);
            if (!Holds) Plans(dt);
            if (quiet > 4.5f) game.shield = Mathf.Min(1f, game.shield + 0.14f * dt);
            Fire(dt);
            TownGuns(dt);
            foreach (var s in ships) s.Step(dt);
            StepBolts(dt);
            foreach (var b in bits) { b.age += dt; b.at += b.way * dt; if (b.kind != 2) b.way *= Mathf.Exp(-1.3f * dt); }
            bits.RemoveAll(b => { if (b.age < b.life) return false; if (b.who != null) { b.who.crew.gameObject.SetActive(false); b.who = null; } return true; });
            for (int i = ships.Count - 1; i >= 0; i--) if (ships[i].doing == OtherShip.Do.Gone && !bits.Exists(b => b.who == ships[i])) { Forget(ships[i]); ships.RemoveAt(i); }
            Draw();
        }

        void Plans(float dt)
        {
            game.space.raidIn = Mathf.Max(0f, game.space.raidIn - dt);
            if (game.hud.lessons.On || tow > 0f) return;
            if (hailIn > 0f && (hailIn -= dt) <= 0f && here != null)
            {
                if (!ships.Exists(s => s.who == here && s.There)) Patrol(here, 2);
                var s_ = Next(s => s.who == here && s.doing == OtherShip.Do.Round);
                s_?.Go(OtherShip.Do.Come, 60f);
            }
            if (helpIn > 0f && fighting && (helpIn -= dt) <= 0f && Friend(game.system.star, against) is People p)
            {
                var f = game.flight;
                for (int i = 0; i < 2; i++)
                {
                    var s = new OtherShip(this, p, f.at - f.Forward * 420f + f.turn * new Vector3(i * 160f - 80f, 60f, 0f), f.Forward, true) { helper = true, speed = 400f };
                    s.Go(OtherShip.Do.Fight, 12f);
                    ships.Add(s);
                }
                game.hud.events.Add($"<b>{p.Big}</b> have sent two ships to help you.", 9f);
            }
            if (nextIn > 0f)
            {
                // (Pirates at home wait until you come nearer.)
                if (own && wave == 0 && world != null && (game.flight.at - world.at).magnitude > Mathf.Max(world.radius * 7f, 4500f)) return;
                if ((nextIn -= dt) > 0f) return;
                wave++;
                waves--;
                Attack(lurks, wave == 1 ? Mathf.Min(1 + game.space.bands, 4) : Mathf.Min(2 + game.space.bands, MostFoes));
                return;
            }
            // Those you wronged come when they see you.
            if (own && !fighting && here != null && here.temper != Temper.Pirates && game.space.Foe(here))
            {
                var s_ = Next(s => s.who == here);
                if (s_ != null && (s_.at - game.flight.at).magnitude < 1300f)
                {
                    foreach (var s in ships) if (s.who == here && s.There) { s.foe = true; s.Go(OtherShip.Do.Fight, 8f); }
                    (fighting, against, wave, lost) = (true, here, 1, 0f);
                    game.hud.events.Add($"{here.Big} haven't forgotten what you did. Press <b>E</b> near them to say sorry.", 10f, true);
                }
            }
            if (!fighting) return;
            if (Foes == 0) { if (waves > 0) { nextIn = 5f; fighting = false; game.hud.events.Add("More of them are coming.", 5f, true); } else Over(); return; }
            // (A town they don't give up.)
            if (raid != null) return;
            // Far enough away they give it up.
            var next = Next(s => s.foe);
            lost = (next.at - game.flight.at).magnitude > 3000f ? lost + dt : 0f;
            if (lost < 2.5f) return;
            foreach (var s in ships) { if (s.duel) (s.duel, s.foe) = (false, false); if (s.foe && s.who.temper == Temper.Pirates || s.helper) { s.foe = false; s.Go(OtherShip.Do.Away, 6f); } else if (s.foe) { s.foe = false; s.Go(OtherShip.Do.Round); } }
            bool again = own && against == here && here.temper == Temper.Pirates;
            (fighting, against, waves, helpIn) = (false, null, 0, -1f);
            if (again) Lurk(here, 14f, 2); else game.space.raidIn = Quiet;
            game.hud.events.Add("You got away.", 6f);
        }

        // ---------- What one sees ----------

        public void Puff(Vector3 at, Vector3 way, float r, Color c, float life, int kind = 0) { if (bits.Count < 420) bits.Add(new Bit { at = at, way = way, r = r, c = c, life = life, kind = kind }); }
        void Spark(Vector3 at, Color c)
        {
            Puff(at, Vector3.zero, 5f, c, 0.22f, 3);
            for (int i = 0; i < 6; i++) Puff(at, Any() * R(10f, 40f), R(0.5f, 1.2f), c, R(0.25f, 0.5f));
        }

        /// A beaten ship goes out in a cloud of sparks, and whoever flew it floats off in a bubble.
        public void Burst(OtherShip s)
        {
            float k = s.size;
            game.sounds.Once("Beaten", Mathf.Max(0.25f, SpaceSounds.Near((s.at - game.flight.at).magnitude, 1500f)));
            var hot = new Color(1f, 0.62f, 0.25f);
            Puff(s.at, Vector3.zero, k * 2.6f, new Color(1f, 0.8f, 0.5f) * 0.8f, 0.45f);
            Puff(s.at, Vector3.zero, k * 4f, hot * 0.8f, 0.9f, 1);
            Puff(s.at, Vector3.zero, k * 2.6f, hot * 0.8f, 0.4f, 3);
            for (int i = 0; i < 46; i++) Puff(s.at + Any() * k * 0.5f, Any() * R(6f, 46f), R(0.5f, 1.6f) * k * 0.18f, i % 4 == 0 ? s.who.colour : Color.Lerp(hot, new Color(1f, 0.3f, 0.1f), R(0f, 1f)), R(0.6f, 2f));
            if (s.crew == null) return;
            s.crew.gameObject.SetActive(true);
            s.crew.transform.rotation = Quaternion.LookRotation(game.flight.at - s.at);
            bits.Add(new Bit { at = s.at, way = Vector3.up * 7f + Any() * 5f, r = k * 0.42f, c = new Color(0.6f, 0.9f, 1f), life = 9f, kind = 2, who = s });
        }

        void Draw()
        {
            glow.Begin();
            var here_ = game.flight.at;
            var eye = game.cam.transform.position;
            foreach (var s in ships)
            {
                if (s.doing == OtherShip.Do.Gone) continue;
                var p = s.at - here_;
                float far = (p - eye).magnitude;
                var c = s.foe ? People.Light(Temper.Pirates) : s.helper || game.space.Mood(s.who) >= SpaceSave.Friend ? People.Light(Temper.Friendly) : People.Light(s.who.temper == Temper.Pirates ? Temper.Careful : s.who.temper);
                if (s.doing != OtherShip.Do.Fall)
                {
                    // The ring round it says what they are like; from far off it is a small light.
                    float thin = Mathf.Max(0.2f, far * 0.0013f);
                    if (far < 2600f) glow.Ring(p, s.turn * Vector3.up, s.size * 1.35f, thin, c * (0.75f + s.hit * 0.8f), 44);
                    if (far > 500f) glow.Orb(p, far * 0.011f, c * Mathf.InverseLerp(500f, 1500f, far) * 0.8f);
                    if (far < 1800f)
                    {
                        float len = 2f + s.speed * 0.045f;
                        foreach (var m in s.body.Mouths()) { glow.Orb(m, s.size * 0.13f, new Color(1f, 0.6f, 0.3f)); glow.Beam(m, m - s.Way * len, s.size * 0.07f, new Color(1f, 0.5f, 0.22f), new Color(0.3f, 0.06f, 0f)); }
                    }
                }
                if (s.hit > 0f && s.foe) glow.Bubble(p, s.size * 1.25f, c * s.hit * 0.6f);
                if (s.caught > 0f)
                {
                    var net = new Color(0.4f, 1f, 0.72f) * Mathf.Clamp01(s.caught * 2f);
                    glow.Bubble(p, s.size * 1.35f, net * 0.4f);
                    for (int i = 0; i < 5; i++) glow.Ring(p, Quaternion.Euler(i * 36f, i * 71f + clock * 20f, 0f) * Vector3.up, s.size * 1.35f, Mathf.Max(0.18f, far * 0.0011f), net * 0.7f, 36);
                }
            }
            foreach (var b in bolts)
            {
                var p = b.at - here_;
                var way = b.way.normalized;
                float far = (p - eye).magnitude, wide = Mathf.Max(0.6f, far * 0.0032f);
                if (b.kind == Fitting.Net) { float open = 3f + b.age * 9f; for (int i = 0; i < 3; i++) glow.Ring(p, Quaternion.AngleAxis(60f * i + clock * 200f, way) * (way + Vector3.Cross(way, Vector3.up) * 0.5f).normalized, open, 0.35f, b.c, 28); glow.Orb(p, 3f, b.c); continue; }
                if (b.kind == Fitting.Seeker) { glow.Orb(p, 3.4f, b.c); glow.Star(p, 6f + Mathf.Sin(clock * 30f), b.c * 0.8f); glow.Beam(p - way * 16f, p, 1.6f, Color.black, b.c); continue; }
                glow.Beam(p - way * 24f, p, wide, b.c * 0.15f, b.c * 1.6f);
                glow.Orb(p, wide * 2.4f, b.c);
            }
            foreach (var b in bits)
            {
                float k = b.age / b.life, out_ = 1f - k;
                var p = b.at - here_;
                if (b.kind == 1) glow.Ring(p, (p - eye).normalized, b.r * Mathf.Sqrt(k), b.r * 0.05f * out_, b.c * out_, 40);
                else if (b.kind == 3) glow.Star(p, b.r * (0.6f + k), b.c * out_);
                else if (b.kind == 2)
                {
                    float r = b.r * Mathf.Min(1f, b.age * 3f), a = Mathf.Clamp01((b.life - b.age) * 1.5f);
                    glow.Bubble(p, r, b.c * a);
                    var t = b.who.crew.transform;
                    t.position = p - Vector3.up * r * 0.5f;
                    t.Rotate(0f, 0.4f, 0f);
                    b.who.crew.airborne = true;
                    b.who.crew.Animate(b.age);
                }
                else glow.Orb(p, b.r * (0.6f + 0.6f * k), b.c * out_ * out_);
            }
            // Your shield, for a moment, where it was hit. (Not over your own eyes.)
            if (shine > 0f && !game.view.Inside && game.shield > 0f) glow.Bubble(Vector3.zero, game.view.len * 0.62f, new Color(0.3f, 0.65f, 1f) * (shine * 0.32f));
            game.worlds.Draw(glow);
            game.strands.Draw(glow);
            if (raid != null)
            {
                // The town they are after: its lights, and a red ring that goes out from it.
                var way = SpotWay;
                var p = Spot + way * 3f - here_;
                var side = Vector3.Cross(way, Vector3.up).normalized;
                float k = Mathf.Repeat(clock * 0.6f, 1f), thin = Mathf.Max(1.2f, (p - eye).magnitude * 0.0016f);
                glow.Ring(p, way, 44f + 110f * k, thin * 1.5f, new Color(1f, 0.3f, 0.2f) * 1.6f * (1f - k), 60);
                glow.Ring(p, way, 44f, thin * 1.2f, new Color(1f, 0.42f, 0.3f), 60);
                for (int i = 0; i < 24; i++) { float a = i * 2.4f, r = 7.6f * Mathf.Sqrt(i); glow.Orb(p + (side * Mathf.Cos(a) + Vector3.Cross(way, side) * Mathf.Sin(a)) * r, 5.5f, new Color(1f, 0.78f, 0.42f) * 1.3f); }
            }
            // A mark round the one your shots go to.
            if (target != null && fighting) { var p = target.at - here_; glow.Ring(p, (p - eye).normalized, target.size * 1.7f, Mathf.Max(0.25f, (p - eye).magnitude * 0.0016f), new Color(0.5f, 0.85f, 1f), 36); }
            glow.Done();
        }

        void OnDestroy() => Clear();
    }
}

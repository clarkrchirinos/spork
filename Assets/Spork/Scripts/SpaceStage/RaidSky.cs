using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// A gun of your town: a stout tower at the way in, and a barrel on it that follows whoever is in the sky.
    public class TownGun
    {
        public Transform foot, top;
        public float rest, kick;
        float idle;
        public Vector3 Muzzle => top.TransformPoint(new Vector3(0f, 0.15f, 2.5f - kick * 0.4f));

        static Mesh Foot(Color main) => MeshKit.CachedMesh("town gun foot " + ColorUtility.ToHtmlStringRGB(main), () =>
        {
            var w = new Works();
            Color stone = new Color(0.78f, 0.73f, 0.66f), iron = new Color(0.4f, 0.41f, 0.48f);
            w.Of(Craft.Kind.Painted, stone);
            w.Round(Vector3.zero, 24, (-0.6f, 1.5f), (0.25f, 1.45f), (0.3f, 1.2f), (2.1f, 0.92f), (2.2f, 1.18f), (2.45f, 1.18f), (2.45f, 0f));
            w.Of(Craft.Kind.Painted, main);
            w.Round(Vector3.zero, 24, (0.95f, 1.1f), (0.98f, 1.15f), (1.3f, 1.08f), (1.33f, 1.02f));
            w.Of(Craft.Kind.Iron, iron);
            w.Round(Vector3.zero, 24, (2.44f, 0.8f), (2.62f, 0.78f), (2.66f, 0.6f), (2.66f, 0f));
            return w.Build("town gun foot");
        });
        static Mesh Top(Color main) => MeshKit.CachedMesh("town gun top " + ColorUtility.ToHtmlStringRGB(main), () =>
        {
            var w = new Works();
            Color brass = new Color(0.86f, 0.62f, 0.26f), iron = new Color(0.4f, 0.41f, 0.48f), light = new Color(0.4f, 1f, 0.6f);
            w.Of(Craft.Kind.Painted, main);
            w.Ball(Vector3.zero, new Vector3(0.62f, 0.55f, 0.72f), 24, 16);
            w.Of(Craft.Kind.Iron, iron);
            w.Rod(new Vector3(0f, 0.15f, 0.4f), new Vector3(0f, 0.15f, 2.3f), 0.24f, 0.17f, 18);
            w.Of(Craft.Kind.Iron, brass);
            foreach (var (z, r) in new[] { (0.7f, 0.3f), (1.4f, 0.27f), (2.25f, 0.27f) }) w.Rod(new Vector3(0f, 0.15f, z - 0.07f), new Vector3(0f, 0.15f, z + 0.07f), r, r, 18);
            foreach (float s in new[] { -1f, 1f }) w.Ball(new Vector3(s * 0.62f, 0f, 0f), new Vector3(0.13f, 0.24f, 0.24f), 14, 9);
            w.Of(Craft.Kind.Crystal, light, true);
            w.Ball(new Vector3(0f, 0.15f, 2.34f), new Vector3(0.14f, 0.14f, 0.06f), 14, 9);
            w.Ball(new Vector3(0f, 0.55f, -0.2f), new Vector3(0.12f, 0.1f, 0.2f), 14, 9);
            return w.Build("town gun top");
        });

        public static TownGun Make(Explore x, Transform under, Vector3 at, float turn, Color colour)
        {
            var g = new TownGun { foot = x.Thing("gun of the town", Foot(colour), under), idle = turn };
            g.foot.position = at;
            g.top = x.Thing("barrel", Top(colour), g.foot);
            g.top.localPosition = Vector3.up * 2.95f;
            g.top.rotation = Quaternion.Euler(-18f, turn, 0f);
            return g;
        }

        /// Turns to that place (null: it looks about slowly). True when it points there.
        public bool Aim(Vector3? at, float clock, float dt)
        {
            rest -= dt;
            kick = Mathf.Max(0f, kick - dt * 4f);
            var want = at is Vector3 a ? Quaternion.LookRotation(a - top.position) : Quaternion.Euler(-16f - 6f * Mathf.Sin(clock * 0.4f), idle + 50f * Mathf.Sin(clock * 0.23f), 0f);
            top.rotation = Quaternion.RotateTowards(top.rotation, want, (at != null ? 150f : 25f) * dt);
            return at != null && Quaternion.Angle(top.rotation, want) < 4f;
        }
    }

    /// A raid as one sees it from the streets of the town: their ships circle over the houses and shoot down, the guns of the town and your weapons shoot up.
    public class RaidSky : MonoBehaviour
    {
        /// How much one of them takes (a star of the slinger is 1), how fast it flies, and how long it is.
        public const float Hull = 13f, Pace = 15f, Long = 14f;

        public class Flyer : ITarget
        {
            public VehicleBody body;
            public CreatureBody crew;
            public Vector3 at, way;
            public float round, high, hull = Hull, hit, caught, rest, clock, side = 1f, wide = 34f, size, fall = -1f;
            public Quaternion turn = Quaternion.identity;
            public Vector3 middle, spin;
            public bool away, gone;
            public RaidSky all;
            public Vector3 Middle => at;
            public float Round => size * 0.62f;
            public bool There => fall < 0f && !away && !gone;
            public void Hit(float power, Vector3 from, Weapon with)
            {
                if (!There) return;
                hull -= power;
                hit = 1f;
                if (hull <= 0f) all.Down(this);
            }
            public bool Catch(float secs) { if (!There) return false; caught = secs; return true; }
            public void Push(Vector3 by) { if (There) way += by * 0.6f; }
        }
        class Bolt { public Vector3 at, way; public float age; public bool town; public Flyer to; }
        class Pilot { public CreatureBody who; public Vector3 at; public float age, r; }

        public readonly List<Flyer> flyers = new List<Flyer>();
        readonly List<Bolt> bolts = new List<Bolt>();
        readonly List<Pilot> pilots = new List<Pilot>();
        Explore x;
        People who;
        float clock, next;
        int made;

        /// Those that still fly and fight.
        public int Alive { get { int n = 0; foreach (var f in flyers) if (f.There) n++; return n; } }
        /// All is over, and nothing is left to be seen.
        public bool Done => made > 0 && flyers.Count == 0 && pilots.Count == 0 && bolts.Count == 0;
        /// The one nearest to you (for the arrow).
        public Vector3? Near { get { Flyer best = null; foreach (var f in flyers) if (f.There && (best == null || (f.at - x.You).sqrMagnitude < (best.at - x.You).sqrMagnitude)) best = f; return best?.at; } }

        public static RaidSky Make(Explore x)
        {
            var r = new GameObject("Raid").AddComponent<RaidSky>();
            r.transform.SetParent(x.transform, false);
            (r.x, r.who) = (x, x.game.raids.Who);
            return r;
        }

        Vector3 Town => x.town.middle;
        static Color Red => new Color(1f, 0.26f, 0.14f);
        static Color Green => new Color(0.35f, 1f, 0.55f);

        void Come()
        {
            int i = made++;
            float a = i * 2.1f + 0.6f;
            var f = new Flyer { all = this, round = a, high = 21f + i % 3 * 5f, wide = 30f + i % 2 * 9f, side = i % 2 == 0 ? 1f : -1f, rest = 2.5f + i * 0.5f, clock = i * 1.7f };
            f.body = new GameObject("Ship of " + who.Those).AddComponent<VehicleBody>();
            f.body.transform.SetParent(transform, false);
            f.body.Build(who.ship);
            f.body.Burn(0f, 0f, 0f, x.game.cam, 1f);
            // (They come lower and smaller than they are out there, or one would hardly see the sky.)
            float half = Mathf.Max(f.body.Size.x, f.body.Size.z), k = Long * 0.5f / Mathf.Max(0.1f, half);
            f.body.transform.localScale = Vector3.one * k;
            f.middle = Vector3.up * f.body.shape.ride * f.body.Scale * k;
            f.size = Long * 0.5f;
            f.crew = new GameObject("crew").AddComponent<CreatureBody>();
            f.crew.transform.SetParent(transform, false);
            f.crew.Build(who.body);
            f.crew.transform.localScale = Vector3.one * (1.7f / Mathf.Max(0.2f, f.crew.Height));
            f.crew.gameObject.SetActive(false);
            f.at = Town + new Vector3(Mathf.Sin(a) * 190f, 95f, Mathf.Cos(a) * 190f);
            f.way = (Town - f.at).normalized * 40f;
            flyers.Add(f);
        }

        public void Step(float dt)
        {
            clock += dt;
            var raids = x.game.raids;
            bool on = raids.There && raids.Now.key == x.plan.Key;
            if (on && Alive < raids.Now.ships && (next -= dt) <= 0f) { next = 0.7f; Come(); }
            // (Somebody else has beaten one of them, or they have what they came for.)
            int most = on ? raids.Now.ships : 0;
            for (int i = flyers.Count - 1; i >= 0 && Alive > most; i--) if (flyers[i].There) flyers[i].away = true;
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                Move(f, dt);
                if (!f.gone) continue;
                CellAssets.Kill(f.body.gameObject);
                if (f.crew != null) CellAssets.Kill(f.crew.gameObject);
                flyers.RemoveAt(i);
            }
            Guns(dt);
            Fly(dt);
            Float(dt);
        }

        void Move(Flyer f, float dt)
        {
            f.clock += dt;
            f.hit = Mathf.Max(0f, f.hit - dt * 4f);
            if (f.fall >= 0f)
            {
                // It goes down in a spin, and whoever flew it gets out in a bubble.
                f.fall += dt;
                f.way += Vector3.down * 13f * dt;
                f.at += f.way * dt;
                f.turn = Quaternion.Euler(f.spin * dt) * f.turn;
                x.look.puffs.Add(f.at, new Vector3(0f, 1.5f, 0f), 1.3f, 0.9f, 2.6f, new Color(0.35f, 0.3f, 0.34f, 0.5f));
                if (f.fall > 0.5f && f.crew != null) { f.crew.gameObject.SetActive(true); pilots.Add(new Pilot { who = f.crew, at = f.at + Vector3.up * 2f, r = 1.5f }); f.crew = null; }
                if (f.at.y > x.site.HeightAt(f.at.x, f.at.z) + 1f && f.fall < 4f) { Show(f); return; }
                x.look.puffs.Burst(f.at, 2.5f, 40, 9f, 1.3f, 1.7f, x.Dust(f.at, 0.6f));
                x.sparks.Glint(f.at, 7f, new Color(1f, 0.7f, 0.35f));
                x.game.sounds.Once("Beaten", Mathf.Max(0.25f, SpaceSounds.Near((f.at - x.You).magnitude, 160f)));
                x.sparks.Chips(f.at, Vector3.up, 24, new Color(1f, 0.6f, 0.25f), 9f, true);
                if ((f.at - x.You).magnitude < 60f) x.visit.cam.Shake(0.4f);
                f.gone = true;
                return;
            }
            Vector3 want;
            if (f.away) { want = f.at + (new Vector3(f.at.x, 0f, f.at.z) - new Vector3(Town.x, 0f, Town.z)).normalized * 60f + Vector3.up * 34f; if ((f.at - Town).magnitude > 260f) f.gone = true; }
            else
            {
                if (f.caught <= 0f) f.round += f.side * Pace / f.wide * dt;
                float wave = Mathf.Sin(f.clock * 0.55f);
                want = Town + new Vector3(Mathf.Sin(f.round) * f.wide, f.high + 5f * wave, Mathf.Cos(f.round) * f.wide);
                want.y = Mathf.Max(want.y, x.site.HeightAt(f.at.x, f.at.z) + 13f);
            }
            if (f.caught > 0f)
            {
                // (In a bubble it hangs there and wobbles.)
                f.caught -= dt;
                f.way *= Mathf.Exp(-3f * dt);
                f.at += f.way * dt + Vector3.down * 0.7f * dt;
                f.turn = Quaternion.Euler(9f * Mathf.Sin(clock * 5f), f.turn.eulerAngles.y + 40f * dt, 12f * Mathf.Sin(clock * 4f));
                Show(f);
                return;
            }
            var go = Vector3.ClampMagnitude((want - f.at) * 1.4f, f.away ? 40f : 32f);
            f.way = Vector3.Lerp(f.way, go, 1f - Mathf.Exp(-2.6f * dt));
            f.at += f.way * dt;
            if (f.way.sqrMagnitude > 1f)
            {
                var to = Quaternion.LookRotation(f.way.normalized);
                float lean = Mathf.Clamp(-Vector3.SignedAngle(f.turn * Vector3.forward, f.way, Vector3.up) * 2.5f, -38f, 38f);
                f.turn = Quaternion.Slerp(f.turn, to * Quaternion.Euler(0f, 0f, f.away ? lean : -f.side * 16f + lean), 1f - Mathf.Exp(-4f * dt));
            }
            Show(f);
            if (f.away || (f.rest -= dt) > 0f || (f.at - Town).magnitude > 75f) return;
            f.rest = x.R(1.1f, 2f);
            // At a house, or now and then at you, a little beside.
            Vector3 aim;
            if (x.CanAct && x.R(0f, 1f) < 0.3f && (x.You - Town).magnitude < 55f) aim = x.Feet + new Vector3(x.R(-3f, 3f), 0f, x.R(-3f, 3f));
            else { float a = x.R(0f, 6.283f), r = x.R(8f, 38f); aim = Town + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r); }
            aim.y = x.site.HeightAt(aim.x, aim.z);
            var from = f.at + f.turn * new Vector3(0f, -0.6f, f.size * 0.5f);
            bolts.Add(new Bolt { at = from, way = (aim - from).normalized * 44f });
        }

        void Show(Flyer f)
        {
            f.body.transform.SetPositionAndRotation(f.at - f.turn * f.middle, f.turn);
            var c = f.hit > 0f ? Color.Lerp(Red, Color.white, f.hit) : Red;
            x.glow.Ring(f.at, f.turn * Vector3.up, f.size * 1.15f, 0.12f, c * (0.75f + f.hit), 40);
            var back = f.at - f.turn * Vector3.forward * f.size * 0.95f;
            x.glow.Orb(back, 0.9f, new Color(1f, 0.6f, 0.3f));
            x.glow.Beam(back, back - f.turn * Vector3.forward * 4f, 0.5f, new Color(1f, 0.5f, 0.22f), Color.black);
        }

        /// One of them is beaten.
        public void Down(Flyer f)
        {
            f.fall = 0f;
            f.caught = 0f;
            f.spin = new Vector3(x.R(-90f, 90f), x.R(120f, 240f) * f.side, x.R(-90f, 90f));
            x.sparks.Glint(f.at, 5f, new Color(1f, 0.75f, 0.4f));
            x.sparks.Chips(f.at, Vector3.up, 16, new Color(1f, 0.6f, 0.25f), 8f, true);
            x.look.puffs.Burst(f.at, 2f, 26, 6f, 1.1f, 1.4f, new Color(1f, 0.82f, 0.6f, 0.6f));
            x.game.raids.Fell();
        }

        void Guns(float dt)
        {
            foreach (var g in x.town.guns)
            {
                Flyer best = null;
                foreach (var f in flyers) if (f.There && (f.at - g.top.position).magnitude < 85f && (best == null || (f.at - g.top.position).sqrMagnitude < (best.at - g.top.position).sqrMagnitude)) best = f;
                var at = best != null ? best.at + best.way * ((best.at - g.top.position).magnitude / 60f) : (Vector3?)null;
                if (!g.Aim(at, clock, dt) || g.rest > 0f) continue;
                (g.rest, g.kick) = (1.7f, 1f);
                bolts.Add(new Bolt { at = g.Muzzle, way = (at.Value - g.Muzzle).normalized * 60f, town = true, to = best });
                x.glow.Orb(g.Muzzle, 0.9f, Green * 1.6f);
            }
        }

        void Fly(float dt)
        {
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                b.age += dt;
                var was = b.at;
                b.at += b.way * dt;
                var c = b.town ? Green : Red;
                bool gone = b.age > 4f;
                if (b.town)
                {
                    foreach (var f in flyers)
                    {
                        if (!f.There) continue;
                        float t = Mathf.Clamp01(Vector3.Dot(f.at - was, b.at - was) / Mathf.Max(1e-5f, (b.at - was).sqrMagnitude));
                        if ((Vector3.Lerp(was, b.at, t) - f.at).magnitude > f.Round + 0.4f) continue;
                        x.sparks.Glint(b.at, 2f, c);
                        f.Hit(1f, was, Weapon.Stars);
                        gone = true;
                        break;
                    }
                }
                else if (x.site.Blocked(b.at, 0.05f) || b.at.y <= x.site.HeightAt(b.at.x, b.at.z))
                {
                    gone = true;
                    x.look.puffs.Burst(b.at, 0.8f, 12, 4.5f, 0.9f, 0.9f, x.Dust(b.at, 0.5f));
                    x.sparks.Glint(b.at, 2.6f, c);
                    x.sparks.Chips(b.at, Vector3.up, 6, new Color(1f, 0.6f, 0.25f), 5f, true);
                    if (x.CanAct && (b.at - x.Feet).magnitude < 2.4f) x.Struck(0.1f, b.at);
                }
                if (gone) { bolts.RemoveAt(i); continue; }
                // (One that flies right past your eyes would be nothing but light.)
                c *= Mathf.Clamp01(((b.at - x.game.cam.transform.position).magnitude - 2.5f) / 9f);
                x.glow.Beam(b.at - b.way * 0.05f, b.at, 0.22f, c * 0.3f, c * 1.7f);
                x.glow.Orb(b.at, 0.5f, c);
            }
        }

        void Float(float dt)
        {
            for (int i = pilots.Count - 1; i >= 0; i--)
            {
                var p = pilots[i];
                p.age += dt;
                p.at += new Vector3(Mathf.Sin(clock + i) * 0.8f, 3.2f, Mathf.Cos(clock * 0.8f + i) * 0.8f) * dt;
                float r = p.r * Mathf.Min(1f, p.age * 3f), a = Mathf.Clamp01((8f - p.age) * 1.5f);
                x.glow.Bubble(p.at, r, new Color(0.6f, 0.9f, 1f) * a);
                p.who.transform.position = p.at - Vector3.up * r * 0.5f;
                p.who.transform.Rotate(0f, 24f * dt, 0f);
                p.who.airborne = true;
                p.who.Animate(p.age);
                if (p.age < 8f) continue;
                CellAssets.Kill(p.who.gameObject);
                pilots.RemoveAt(i);
            }
        }
    }
}

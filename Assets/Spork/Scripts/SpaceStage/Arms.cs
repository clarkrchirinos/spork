using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    public enum Weapon { Lance, Bubbles, Drum, Stars }

    /// Your weapons on foot. The sun lance you have from the beginning; the others are won with the first, the third and the fifth challenge.
    public class Arms : MonoBehaviour
    {
        public const int Many = 4;
        public static readonly int[] After = { 0, 1, 3, 5 };
        public static string Name(Weapon w) => w switch { Weapon.Lance => "Sun lance", Weapon.Bubbles => "Bubble thrower", Weapon.Drum => "Thunder drum", _ => "Star slinger" };
        public static string About(Weapon w) => w switch { Weapon.Lance => "hold the mouse button: a beam of sunlight", Weapon.Bubbles => "whoever it hits floats off in a bubble", Weapon.Drum => "throws back all that stands before you", _ => "small stars that find their way" };
        public static Color Light(Weapon w) => w switch { Weapon.Lance => new Color(1f, 0.6f, 0.16f), Weapon.Bubbles => new Color(0.5f, 0.85f, 1f), Weapon.Drum => new Color(0.68f, 0.5f, 1f), _ => new Color(1f, 0.5f, 0.75f) };
        /// How far they reach, how long until the next shot, and what the lance does in a second.
        public const float Far = 90f, Burns = 2.4f, PutAway = 16f;
        static readonly float[] Rest = { 0f, 0.65f, 1.15f, 0.27f };

        public Explore x;
        public Weapon now;
        /// In your hands. Put away it hangs nowhere, and the picture stays empty.
        public bool drawn;
        /// What the mouse asks for.
        public bool held, pressed;
        /// How hot the lance is (1: it has to cool down first), and how long it has been quiet.
        public float heat, quiet;
        public bool tooHot;
        public Vector3 aim;
        public ITarget at;
        float rest, clock, back, arm;
        /// The sun lance burns right now.
        public bool beam;

        class Shot { public Weapon kind; public Vector3 at, way; public float age, own; public ITarget to; }
        readonly List<Shot> shots = new List<Shot>();
        class Caught { public ITarget who; public float left, own; }
        readonly List<Caught> caught = new List<Caught>();
        class Wave { public Vector3 at, way; public float age; }
        readonly List<Wave> waves = new List<Wave>();
        readonly Transform[] models = new Transform[Many];
        CreaturePart hand;

        public bool Has(Weapon w) => x.game.space.dared.Count >= After[(int)w];
        public int Flying => shots.Count;

        public static Arms Make(Explore e)
        {
            var a = new GameObject("Weapons").AddComponent<Arms>();
            a.transform.SetParent(e.transform, false);
            a.x = e;
            for (int i = 0; i < Many; i++)
            {
                var t = a.models[i] = new GameObject(Name((Weapon)i)).transform;
                t.SetParent(a.transform, false);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = Model((Weapon)i);
                var r = t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = Sea.Look("Works");
                t.gameObject.SetActive(false);
            }
            return a;
        }

        /// (One meter long, looking along z, held at its middle.)
        static Mesh Model(Weapon k) => MeshKit.CachedMesh("space weapon " + k, () =>
        {
            var w = new Works();
            var light = Light(k);
            Color brass = new Color(0.86f, 0.62f, 0.26f), dark = new Color(0.22f, 0.2f, 0.27f), pale = new Color(0.9f, 0.88f, 0.84f);
            void Tube(float a, float b, float r, float e, Craft.Kind kind, Color c) { w.Of(kind, c); w.Rod(new Vector3(0f, 0f, a), new Vector3(0f, 0f, b), r, e, 18); }
            void Hoop(float z, float r, float fat, Craft.Kind kind, Color c, bool shines = false) { w.Of(kind, c, shines); w.Skin(8, 28, (v, u) => { float a = u * 2f * Mathf.PI, e = v * 2f * Mathf.PI, d = r + Mathf.Cos(e) * fat; return new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, z + Mathf.Sin(e) * fat); }, u => new Vector3(Mathf.Cos(u * 2f * Mathf.PI) * r, Mathf.Sin(u * 2f * Mathf.PI) * r, z)); }
            w.Of(Craft.Kind.Wood, new Color(0.45f, 0.26f, 0.15f));
            w.Rod(new Vector3(0f, -0.02f, -0.06f), new Vector3(0f, -0.2f, -0.13f), 0.035f, 0.045f, 12);
            switch (k)
            {
                case Weapon.Lance:
                    Tube(-0.32f, 0.3f, 0.055f, 0.045f, Craft.Kind.Painted, pale);
                    Tube(0.3f, 0.52f, 0.028f, 0.02f, Craft.Kind.Iron, brass);
                    foreach (float z in new[] { -0.3f, -0.05f, 0.3f }) Hoop(z, 0.056f, 0.014f, Craft.Kind.Iron, brass);
                    for (int i = 0; i < 3; i++) { float a = i * 2.094f + 1.571f; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); w.Of(Craft.Kind.Iron, brass); w.Rod(o * 0.06f + Vector3.forward * 0.3f, o * 0.1f + Vector3.forward * 0.46f, 0.014f, 0.008f, 8); w.Rod(o * 0.1f + Vector3.forward * 0.46f, o * 0.04f + Vector3.forward * 0.6f, 0.01f, 0.004f, 8); }
                    w.Of(Craft.Kind.Crystal, light, true);
                    w.Ball(new Vector3(0f, 0f, 0.55f), Vector3.one * 0.034f, 14, 9);
                    w.Ball(new Vector3(0f, 0.055f, 0.12f), new Vector3(0.022f, 0.02f, 0.09f), 12, 8);
                    w.Ball(new Vector3(0f, 0f, -0.34f), Vector3.one * 0.05f, 14, 9);
                    break;
                case Weapon.Bubbles:
                    w.Of(Craft.Kind.Crystal, new Color(0.55f, 0.85f, 1f), true);
                    w.Ball(new Vector3(0f, 0.05f, -0.16f), Vector3.one * 0.13f, 22, 14);
                    Tube(-0.08f, 0.34f, 0.05f, 0.036f, Craft.Kind.Painted, new Color(0.3f, 0.62f, 0.8f));
                    Tube(0.34f, 0.5f, 0.036f, 0.12f, Craft.Kind.Iron, brass);
                    Hoop(0.5f, 0.12f, 0.014f, Craft.Kind.Iron, brass);
                    Hoop(-0.02f, 0.06f, 0.014f, Craft.Kind.Iron, brass);
                    Hoop(0.46f, 0.07f, 0.01f, Craft.Kind.Crystal, light, true);
                    break;
                case Weapon.Drum:
                    Tube(-0.2f, 0.3f, 0.15f, 0.17f, Craft.Kind.Painted, new Color(0.42f, 0.3f, 0.66f));
                    foreach (float z in new[] { -0.2f, 0.05f, 0.3f }) Hoop(z, 0.16f, 0.018f, Craft.Kind.Iron, brass);
                    w.Of(Craft.Kind.Cloth, pale);
                    w.Rod(new Vector3(0f, 0f, 0.29f), new Vector3(0f, 0f, 0.315f), 0.155f, 0.15f, 24);
                    Hoop(0.32f, 0.08f, 0.012f, Craft.Kind.Crystal, light, true);
                    for (int i = 0; i < 6; i++) { float a = i * 1.047f; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.172f; w.Of(Craft.Kind.Crystal, light, true); w.Ball(o + Vector3.forward * 0.17f, Vector3.one * 0.02f, 10, 7); }
                    break;
                default:
                    Tube(-0.3f, 0.26f, 0.05f, 0.038f, Craft.Kind.Painted, dark);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        // Two horns, and a bow of light between them.
                        var a = new Vector3(0f, 0f, 0.2f); var b = new Vector3(s * 0.15f, 0.02f, 0.3f); var c = new Vector3(s * 0.2f, 0.03f, 0.5f);
                        w.Of(Craft.Kind.Painted, new Color(0.86f, 0.4f, 0.56f)); w.Rod(a, b, 0.036f, 0.03f, 12); w.Rod(b, c, 0.03f, 0.012f, 12); w.Ball(b, Vector3.one * 0.032f, 12, 8);
                        w.Of(Craft.Kind.Crystal, light, true); w.Ball(c, Vector3.one * 0.026f, 12, 8);
                    }
                    Hoop(-0.12f, 0.052f, 0.012f, Craft.Kind.Iron, brass);
                    Hoop(0.12f, 0.046f, 0.012f, Craft.Kind.Iron, brass);
                    w.Of(Craft.Kind.Crystal, light, true);
                    w.Ball(new Vector3(0f, 0.05f, -0.02f), Vector3.one * 0.034f, 14, 9);
                    break;
            }
            return w.Build("space weapon " + k);
        });
        static float Tip(Weapon w) => w switch { Weapon.Lance => 0.6f, Weapon.Bubbles => 0.52f, Weapon.Drum => 0.34f, _ => 0.42f };

        /// 1 to 4: takes it in hand; the same once more puts it away.
        public bool Take(Weapon w)
        {
            if (!Has(w)) { x.game.hud.events.Add($"The {Name(w).ToLower()} is won with {(After[(int)w] == 1 ? "your first challenge" : After[(int)w] + " challenges")}.", 6f); return false; }
            if (drawn && now == w) { drawn = false; return true; }
            (now, drawn, quiet, rest) = (w, true, 0f, 0.15f);
            x.game.hud.walk.Tell(this);
            return true;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// Where the middle of the picture points: at somebody (a little beside them counts too), or at the ground.
        void Aim()
        {
            var c = x.game.cam.transform;
            Vector3 eye = c.position, way = c.forward;
            float skip = Mathf.Max(0f, Vector3.Dot(x.You - eye, way)), ground = Far + skip;
            for (float t = skip; t < Far + skip; t += 0.6f + (t - skip) * 0.02f) if (x.site.Blocked(eye + way * t, 0.02f)) { ground = t; break; }
            at = null;
            float best = float.MaxValue;
            foreach (var o in x.Targets())
            {
                if (!o.There) continue;
                var d = o.Middle - eye;
                float along = Vector3.Dot(d, way);
                if (along < skip * 0.6f || along > ground + o.Round + 1f) continue;
                float off = (d - way * along).magnitude, may = o.Round + along * 0.028f;
                if (off > may || along + off * 6f > best) continue;
                (best, at) = (along + off * 6f, o);
            }
            aim = at != null ? at.Middle : eye + way * ground;
        }

        public Transform Model_ => models[(int)now];
        public Vector3 Muzzle => Model_.TransformPoint(new Vector3(0f, now == Weapon.Lance ? 0f : 0.01f, Tip(now)));

        /// Where it is held.
        void Hold(float dt)
        {
            var v = x.visit;
            var p = v.player;
            arm = Mathf.MoveTowards(arm, drawn && x.CanAct ? 1f : 0f, dt * 5f);
            back = Mathf.Lerp(back, 0f, 1f - Mathf.Exp(-9f * dt));
            hand ??= p.design.parts.Find(q => CreaturePartCatalog.Get(q.id)?.grab == true);
            p.body.armReach = hand != null ? arm * 0.62f : 0f;
            for (int i = 0; i < Many; i++) { bool on = arm > 0.3f && (int)now == i && (!v.eyes || drawn); if (models[i].gameObject.activeSelf != on) models[i].gameObject.SetActive(on); }
            if (arm <= 0.3f) return;
            var m = Model_;
            if (v.eyes)
            {
                var c = x.game.cam.transform;
                float bob = Mathf.Sin(clock * 9f) * 0.012f * Mathf.Clamp01(p.velocity.magnitude / 3f);
                m.localScale = Vector3.one * 0.62f;
                m.position = c.position + c.right * 0.27f - c.up * (0.23f - bob + (1f - arm) * 0.3f) + c.forward * (0.52f - back * 0.12f);
                m.rotation = Quaternion.LookRotation(aim - m.position, c.up) * Quaternion.Euler(-back * 7f, 0f, 0f);
                return;
            }
            float size = Mathf.Clamp(p.body.Height * 0.62f, 0.6f, 1.5f);
            m.localScale = Vector3.one * size * Mathf.InverseLerp(0.3f, 0.7f, arm);
            // (Without a hand it rides on the back.)
            var from = hand != null ? p.body.HandPoint : p.body.Torso.TransformPoint(p.body.Surface(0.6f, 0f, out _)) + Vector3.up * size * 0.2f;
            var way = aim - from;
            if (way.sqrMagnitude < 1f) way = p.transform.forward;
            m.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(-back * 9f, 0f, 0f);
            m.position = from + m.up * (hand != null ? 0.12f * size : 0f) - m.forward * back * 0.1f * size;
        }

        public void Step(float dt)
        {
            clock += dt;
            rest -= dt;
            quiet += dt;
            bool can = x.CanAct;
            if (can && pressed && !drawn) { Take(Has(now) ? now : Weapon.Lance); pressed = false; rest = 0.3f; }
            if (drawn) Aim();
            // (Nobody puts it away while a giant comes out of the ground.)
            if (x.Watching) quiet = 0f;
            if (drawn && quiet > PutAway) drawn = false;
            beam = false;
            bool fires = can && drawn && (held || pressed) && rest <= 0f;
            pressed = false;
            // (It turns to where it shoots.)
            if (can && drawn && quiet < 1.2f && !x.visit.eyes) { var to = Flat(aim - x.You); if (to.sqrMagnitude > 0.5f) x.visit.player.transform.rotation = Quaternion.RotateTowards(x.visit.player.transform.rotation, Quaternion.LookRotation(to), 620f * dt); }
            Hold(dt);
            if (tooHot && heat < 0.35f) tooHot = false;
            if (fires)
            {
                quiet = 0f;
                if (now == Weapon.Lance) { if (!tooHot) Burn(dt); }
                else Shoot();
            }
            if (!beam) heat = Mathf.Max(0f, heat - dt * 0.5f);
            Fly(dt);
            Hung(dt);
            Roll(dt);
        }

        void Burn(float dt)
        {
            beam = true;
            heat += dt / 3.6f;
            if (heat >= 1f) (heat, tooHot) = (1f, true);
            back = Mathf.Max(back, 0.25f);
            var c = Light(Weapon.Lance);
            Vector3 from = Muzzle, to = aim, way = (to - from).normalized;
            if (at != null) { to -= way * at.Round * 0.6f; at.Hit(Burns * dt, x.You, Weapon.Lance); }
            float beat = 1f + 0.15f * Mathf.Sin(clock * 43f);
            x.glow.Beam(from, to, 0.13f * beat, c * 1.6f);
            x.glow.Beam(from, to, 0.36f, c * 0.45f);
            x.glow.Orb(from, 0.24f * beat, c * 1.6f);
            x.glow.Orb(to, 0.75f * beat, c * 1.7f);
            x.glow.Star(to, 1.3f * beat, c);
            if ((burnt -= dt) > 0f) return;
            burnt = 0.05f;
            x.sparks.Chips(to, -way, 1, x.site.land.Ground(to.x, to.z, out _), 3.4f, true);
            x.look.puffs.Add(to, Vector3.up * 1.1f, 0.8f, 0.15f, 0.6f, new Color(0.9f, 0.86f, 0.82f, 0.25f));
        }
        float burnt;

        void Shoot()
        {
            rest = Rest[(int)now];
            back = 1f;
            x.game.sounds.Once(now.ToString());
            var from = Muzzle;
            var way = (aim - from).normalized;
            if (now == Weapon.Drum)
            {
                waves.Add(new Wave { at = from, way = way });
                foreach (var o in x.Targets())
                {
                    var d = o.Middle - x.You;
                    if (!o.There || d.magnitude - o.Round > 13f || Vector3.Angle(Flat(d), Flat(way)) > 58f && d.magnitude > o.Round + 1.5f) continue;
                    o.Push((Flat(d).normalized + Vector3.up * 0.1f) * 15f);
                    o.Hit(0.9f, x.You, now);
                }
                x.visit.cam.Shake(0.35f);
                var at_ = x.You + Flat(way).normalized * 1.5f;
                x.look.puffs.Burst(at_, 1.2f, 14, 7f, 0.8f, 0.8f, x.Dust(at_, 0.4f));
                return;
            }
            shots.Add(new Shot { kind = now, at = from, way = way * (now == Weapon.Bubbles ? 21f : 30f) + (now == Weapon.Stars ? new Vector3(x.R(-1f, 1f), x.R(0.2f, 1.2f), x.R(-1f, 1f)) * 3.5f : Vector3.zero), to = at, own = x.R(0f, 1f) });
            x.glow.Orb(from, 0.5f, Light(now) * 2f);
        }

        void Fly(float dt)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                s.age += dt;
                var c = Light(s.kind);
                bool star = s.kind == Weapon.Stars;
                if (s.to != null && !s.to.There) s.to = null;
                if (s.to != null) s.way = Vector3.RotateTowards(s.way, (s.to.Middle - s.at).normalized * s.way.magnitude, (star ? 7f : 2.2f) * dt, 0f);
                var was = s.at;
                s.at += s.way * dt;
                float r = star ? 0.2f : Mathf.Lerp(0.18f, 0.62f, s.age * 2.4f);
                ITarget hit = null;
                foreach (var o in x.Targets())
                {
                    if (!o.There) continue;
                    // (Between two pictures it goes a good way.)
                    float along = Mathf.Clamp01(Vector3.Dot(o.Middle - was, s.at - was) / Mathf.Max(1e-5f, (s.at - was).sqrMagnitude));
                    if ((Vector3.Lerp(was, s.at, along) - o.Middle).magnitude < o.Round + r) { hit = o; break; }
                }
                bool wall = x.site.Blocked(s.at, 0.05f);
                if (hit != null || wall || s.age > 3.2f)
                {
                    shots.RemoveAt(i);
                    if (hit != null)
                    {
                        if (star) hit.Hit(1f, was, s.kind);
                        else if (hit.Catch(5f)) { caught.Add(new Caught { who = hit, left = 5f, own = s.own }); continue; }
                        else hit.Hit(0.2f, was, s.kind);
                    }
                    if (star) { x.sparks.Glint(s.at, 1.4f, c); x.sparks.Chips(s.at, -s.way.normalized, 3, c, 3f, true); }
                    else Pop(s.at, r);
                    continue;
                }
                if (star) { x.glow.Star(s.at, 0.85f, c * 1.5f); x.glow.Beam(s.at - s.way * 0.055f, s.at, 0.12f, Color.clear, c); }
                else x.glow.Bubble(s.at, r, c, s.own);
            }
        }

        void Pop(Vector3 at, float r)
        {
            for (int k = 0; k < 14; k++) { var o = new Vector3(x.R(-1f, 1f), x.R(-1f, 1f), x.R(-1f, 1f)).normalized; x.look.puffs.Add(at + o * r, o * 2f, 0.45f, 0.1f, 0.02f, new Color(0.8f, 0.95f, 1f, 0.8f), 3f, 0.6f); }
        }

        void Hung(float dt)
        {
            for (int i = caught.Count - 1; i >= 0; i--)
            {
                var c = caught[i];
                c.left -= dt;
                float r = c.who.Round * 1.35f;
                if (c.left <= 0f || !c.who.There) { caught.RemoveAt(i); Pop(c.who.Middle, r); continue; }
                x.glow.Bubble(c.who.Middle, r * (1f + 0.03f * Mathf.Sin(clock * 5f)), Light(Weapon.Bubbles), c.own);
            }
        }

        void Roll(float dt)
        {
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i];
                w.age += dt;
                if (w.age > 0.5f) { waves.RemoveAt(i); continue; }
                for (int k = 0; k < 3; k++)
                {
                    float t = Mathf.Clamp01(w.age / 0.5f - k * 0.1f);
                    if (t > 0f) x.glow.Ring(w.at + w.way * t * 11f, w.way, 0.3f + t * 4.6f, 0.34f * (1f - t * 0.5f), Light(Weapon.Drum) * (1.3f * (1f - t)), 32);
                }
            }
        }

        public void Drop() { shots.Clear(); caught.Clear(); waves.Clear(); drawn = held = pressed = false; heat = 0f; tooHot = false; }
    }
}

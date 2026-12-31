using System.Collections.Generic;
using System.Linq;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// What only a flower can do: sow, throw its petals, and breathe in. And the lights that burnt bulbs leave behind.
    public partial class SmotherBoss
    {
        // ---------- Seeds that take root ----------

        class Seed { public Vector3 from, to; public float age, takes; public bool follows; }

        /// A little flower with teeth. It bites whoever comes near, and one short burst of fire is enough for it.
        public class Sprout : ITarget
        {
            public SmotherBoss all;
            public Transform t;
            public Vector3 at;
            public float age, bites, health, turn;
            public bool on;
            public Vector3 Middle => at + Vector3.up * 1.1f;
            public float Round => 0.75f;
            public bool There => on && health > 0f && age > 0.3f;
            public void Hit(float power, Vector3 from, Weapon with) { if (There && (health -= power) <= 0f) all.Burnt(this); }
            public bool Catch(float secs) => false;
            public void Push(Vector3 by) { }
        }
        readonly List<Seed> seeds = new List<Seed>();
        public readonly List<Sprout> sprouts = new List<Sprout>();
        public const float SproutLives = 15f, Bites = 2.1f;
        int burnt;

        void Sow(Vector3 you)
        {
            int many = 4 + round * 2;
            for (int i = 0; i < many; i++)
            {
                // (One where you stand, the others round you.)
                var to = i == 0 ? you : you + Way(i * 6.2832f / (many - 1f) + R(-0.3f, 0.3f)) * R(3.4f, 7f);
                var o = Flat(to - C);
                if (o.magnitude < 6.5f) to = C + o.normalized * 6.5f;
                seeds.Add(new Seed { from = end + looks, to = OnGround(to), takes = 1.5f + i * 0.13f });
            }
            roar = 0.7f;
            x.game.sounds.Once("Seeker");
            Once('B', "It sows: where a seed lands, <b>a flower with teeth</b> grows. One short shot is enough for it.");
        }

        void StepSeeds(float dt, Vector3 you)
        {
            for (int i = seeds.Count - 1; i >= 0; i--)
            {
                var s = seeds[i];
                s.age += dt;
                float k = Mathf.Clamp01(s.age / s.takes);
                var p = Vector3.Lerp(s.from, s.to, k) + Vector3.up * 7f * 4f * k * (1f - k);
                x.glow.Patch(x.site, s.to, 1.5f, Rose * (0.3f + 0.7f * k));
                x.glow.Orb(p, 0.8f, Rose * 1.2f);
                x.glow.Haze(p, 2f, Rose * 0.6f);
                if (k < 1f) continue;
                seeds.RemoveAt(i);
                x.look.puffs.Burst(s.to, 0.8f, 10, 5f, 0.8f, 0.9f, Earth(0.5f));
                if (Flat(you - s.to).magnitude < 1.4f && Air(you) < 1.4f) Hurt(0.14f, s.to);
                foreach (var f in sprouts)
                {
                    if (f.on) continue;
                    (f.on, f.at, f.age, f.bites, f.health, f.turn) = (true, s.to, 0f, 0f, 0.9f, Angle(you));
                    break;
                }
            }
        }

        void StepSprouts(float dt, Vector3 you)
        {
            foreach (var f in sprouts)
            {
                if (!f.on) continue;
                f.age += dt;
                float up = Mathf.SmoothStep(0f, 1f, f.age / 0.7f) * (1f - Mathf.Clamp01((f.age - SproutLives) / 0.8f));
                if (f.age > SproutLives + 0.8f) { f.on = false; f.t.gameObject.SetActive(false); continue; }
                var o = Flat(you - f.at);
                f.turn += Turned(f.turn, Mathf.Atan2(o.x, o.z)) * Mathf.Min(1f, dt * 5f);
                bool near = f.age > 0.9f && f.age < SproutLives && x.CanAct && holder == null && o.magnitude < Bites && Air(you) < 1.5f;
                // It draws back, and then it snaps.
                if (f.bites > 0f || near) f.bites += dt;
                float lean = 14f + 8f * Mathf.Sin(all_ * 2.3f + f.at.x);
                if (f.bites > 0f) lean = f.bites < 0.5f ? Mathf.Lerp(lean, -28f, f.bites * 4f) : Mathf.Lerp(82f, 14f, (f.bites - 0.62f) * 2f);
                if (f.bites > 0.5f && f.bites - dt <= 0.5f && o.magnitude < Bites + 0.2f && Air(you) < 1.5f) Hurt(0.09f, f.at);
                if (f.bites > 1.5f) f.bites = 0f;
                f.t.gameObject.SetActive(true);
                f.t.SetPositionAndRotation(f.at, Quaternion.Euler(0f, f.turn * Mathf.Rad2Deg, 0f) * Quaternion.Euler(lean, 0f, 0f));
                f.t.localScale = Vector3.one * Mathf.Max(0.01f, up);
                x.glow.Haze(f.Middle, 1.3f, Rose * (f.bites > 0f && f.bites < 0.5f ? 1.1f : 0.35f) * up);
            }
        }
        void Burnt(Sprout f)
        {
            f.on = false;
            f.t.gameObject.SetActive(false);
            x.look.puffs.Burst(f.Middle, 0.6f, 14, 3f, 0.9f, 0.8f, Smoke);
            if (++burnt % 3 == 0) Leave(f.at, 0.08f);
        }

        // ---------- Its petals as blades ----------

        /// One of its petals that flies out along a loop, as a petal is shaped, and back.
        class Blade { public int petal; public float turn, far, age; }
        readonly List<Blade> blades = new List<Blade>();
        public const float BladeShown = 1.1f, BladeFlies = 2f, BladeWide = 1.45f;

        Vector3 Loop(Blade b, float q)
        {
            var d = Way(b.turn);
            return C + d * (b.far * Mathf.Sin(Mathf.PI * q)) + new Vector3(d.z, 0f, -d.x) * (3f * Mathf.Sin(2f * Mathf.PI * q));
        }
        void Throw(Vector3 you)
        {
            if (blades.Count > 0) return;
            int many = round == 1 ? 3 : 5;
            float far = Mathf.Clamp(Flat(you - C).magnitude + 1f, 9f, 21f);
            for (int i = 0; i < many; i++) blades.Add(new Blade { petal = (i * 5 + 1) % 12, turn = Angle(you) + (i - (many - 1) * 0.5f) * 0.62f, far = far });
            x.game.sounds.Once("Net");
            Once('Q', "Its petals come loose: <b>keep off their way</b>, there and back.");
        }
        void StepBlades(float dt, Vector3 you)
        {
            for (int i = blades.Count - 1; i >= 0; i--)
            {
                var b = blades[i];
                b.age += dt;
                float shown = Mathf.Clamp01(b.age / BladeShown), q = (b.age - BladeShown) / BladeFlies;
                if (q >= 1f) { blades.RemoveAt(i); continue; }
                float from = Mathf.Max(0f, q);
                x.glow.Lying(x.site, k => Loop(b, Mathf.Lerp(from, 1f, k)), 36, BladeWide, Rose * (0.25f + 0.6f * shown));
                if (q < 0f) continue;
                var at = BladeAt(b, q);
                petals[b.petal].SetPositionAndRotation(at - Spin(b) * Vector3.up * 1.9f * 0.72f, Spin(b));
                petals[b.petal].localScale = Vector3.one * 0.72f / Mathf.Max(0.05f, head.localScale.x);
                x.glow.Haze(at, 2.6f, Rose * 0.8f);
                if (Mathf.Repeat(b.age, 0.08f) < dt) x.look.puffs.Burst(OnGround(at), 0.6f, 3, 3f, 0.6f, 0.6f, Earth(0.4f));
                if (Flat(you - at).magnitude < BladeWide + 0.1f && Air(you) < 1.7f) Hurt(0.16f, at);
            }
        }
        Vector3 BladeAt(Blade b, float q)
        {
            var p = OnGround(Loop(b, q)) + Vector3.up * 0.9f;
            // (It leaves the flower, and goes back to it.)
            return Vector3.Lerp(end, p, Mathf.SmoothStep(0f, 1f, Mathf.Min(q, 1f - q) / 0.16f));
        }
        Quaternion Spin(Blade b) => Quaternion.AngleAxis(b.age * 1150f, Vector3.up) * Quaternion.AngleAxis(90f, Vector3.right);
        bool Flies(int petal) { foreach (var b in blades) if (b.petal == petal && b.age > BladeShown) return true; return false; }

        // ---------- It breathes in ----------

        public const float BreathShown = 1.1f, BreathTakes = 5.2f, Chokes = 3.4f;
        float breath, choked;
        /// Its mouth is wide open, and everything is drawn into it.
        public bool Inhales => breath > 0f;
        /// Its heart can be shot at now, and that makes it choke.
        public bool Gapes => breath > 0.5f && open > 0.4f;

        void Inhale()
        {
            if (breath > 0f) return;
            (breath, choked) = (0.001f, 0f);
            x.game.sounds.Once("Felt");
            Once('I', "It takes a deep breath: <b>run away from it</b>, or shoot into its mouth until it chokes!");
        }
        void StepBreath(float dt, Vector3 you)
        {
            if (breath <= 0f) return;
            breath += dt;
            if (state != State.Fights || breath > BreathTakes) { breath = 0f; return; }
            var mouth = end + looks * 0.8f;
            float k = Mathf.Clamp01((breath - BreathShown * 0.5f) / BreathShown);
            // Dust and light run into its mouth from everywhere.
            for (int i = 0; i < 16; i++)
            {
                float m = Mathf.Repeat(all_ * 0.9f + i * 0.0625f, 1f), a = Angle(you) + 1.1f * Mathf.Sin(i * 12.9f);
                var p = C + Way(a) * (17f - 3f * Mathf.Sin(i * 7f));
                p.y = x.site.HeightAt(p.x, p.z) + 0.5f + 1.5f * Mathf.Abs(Mathf.Sin(i * 3f));
                Vector3 On(float q) => Vector3.Lerp(p, mouth, q * q) + Vector3.up * 1.4f * Mathf.Sin(q * Mathf.PI);
                x.glow.Beam(On(m), On(Mathf.Min(1f, m + 0.09f)), 0.09f + 0.1f * m, Rose * (0.9f * k * Mathf.Sin(m * Mathf.PI)));
            }
            x.glow.Haze(mouth, 5f, Rose * 0.8f * k);
            Round_(C, Mouth, 0.5f, 0.6f + 0.4f * Mathf.Sin(all_ * 9f));
            if (breath < BreathShown || !x.CanAct || holder != null) return;
            var pl = x.visit.player;
            var o = Flat(C - you);
            // (Whoever walks away gets away; whoever stands still is eaten.)
            var to = you + o.normalized * (pl.MaxSpeed * Pull * k * dt);
            if (o.magnitude < 26f) { to = x.site.Move(you, to, 0.4f, !pl.grounded); to.y = pl.grounded ? x.site.HeightAt(to.x, to.z) : you.y; pl.transform.position = to; }
            x.visit.cam.Shake(0.1f);
            if (o.magnitude > Mouth) return;
            // Bitten, and spat out again.
            breath = 0f;
            roar = 1.2f;
            hurtAt = -9f;
            Hurt(0.3f, C);
            (pl.velocity, pl.vy, pl.grounded) = (-o.normalized * 15f, 7f, false);
            x.visit.cam.Shake(1f);
            x.game.sounds.Once("Warden");
        }
        const float Mouth = 6.4f, Pull = 0.6f;

        /// Its heart is shot at while it breathes in.
        public void Choke(float power)
        {
            knot.hit = 1f;
            if ((choked += power) < Chokes) return;
            breath = 0f;
            next = 4.6f;
            roar = 0.5f;
            // It coughs, and all its arms fall down.
            x.look.puffs.Burst(end + looks, 1.6f, 40, 7f, 1.5f, 1.5f, Smoke);
            x.sparks.Glint(end + looks, 5f, Rose);
            x.visit.cam.Shake(0.8f);
            x.game.sounds.Once("Drum");
            foreach (var a in arms) if (a.Lives && a.does != Does.Grows && a != holder) { a.turn = a.home; a.far = 0f; a.Go(Does.Lies); a.clock = -2.6f; }
            x.game.hud.events.Add("It chokes! <b>Its arms lie on the ground: burn their bulbs.</b>", 6f);
        }

        // ---------- Lights ----------

        /// What a burnt bulb leaves: a green light that does you good.
        public class Gift { public Vector3 at; public float age, much; }
        public readonly List<Gift> gifts = new List<Gift>();
        static readonly Color Life = new Color(0.4f, 1f, 0.6f);

        void Leave(Vector3 at, float much)
        {
            var o = Flat(at - C);
            gifts.Add(new Gift { at = OnGround(C + o.normalized * Mathf.Clamp(o.magnitude, 9f, 15f)), much = much });
            if (much > 0.1f) Once('+', "A burnt bulb leaves <b>a green light</b>. It does you good: go and get it.");
        }
        void StepGifts(float dt, Vector3 you)
        {
            for (int i = gifts.Count - 1; i >= 0; i--)
            {
                var f = gifts[i];
                f.age += dt;
                float k = Mathf.Clamp01(f.age * 2f) * Mathf.Clamp01((20f - f.age) / 3f), big = f.much > 0.1f ? 1f : 0.6f;
                var p = f.at + Vector3.up * (1f + 0.2f * Mathf.Sin(all_ * 2.6f + i));
                x.glow.Orb(p, 1.1f * big, Life * k);
                x.glow.Pillar(f.at, 7f * big, 0.6f * big, Life * (0.35f * k));
                x.glow.Patch(x.site, f.at, 1.5f * big, Life * (0.5f * k));
                bool took = x.CanAct && holder == null && f.age > 0.4f && Flat(you - f.at).magnitude < 2f && Air(you) < 3f && x.visit.player.health < 0.995f;
                if (!took && f.age < 20f) continue;
                gifts.RemoveAt(i);
                if (!took) continue;
                x.visit.player.Heal(f.much);
                x.sparks.Glint(p, 2.5f, Life);
                x.game.sounds.Once("Find", 0.7f);
            }
        }

        // ---------- A sweep ----------

        public const float Winds = 1.05f, SweepTakes = 1.25f, SweepHalf = 1.35f;
        void Sweep(Vector3 you, float way = 0f)
        {
            if (way == 0f) way = dice.Next(2) == 0 ? 1f : -1f;
            var a = Nearest(Angle(you) - way * SweepHalf);
            if (a == null) return;
            a.side = way;
            a.middle = Angle(you);
            a.turn = a.home + Turned(a.home, a.middle - way * SweepHalf);
            a.Go(Does.Winds);
            Once('S', "An arm is about to sweep over the ground: <b>jump over it</b>.");
        }
        float SweepAt(Arm a) => a.middle + a.side * SweepHalf * Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, a.clock / SweepTakes));
        void ShowSweep(Arm a, float k)
        {
            float from = a.does == Does.Sweeps ? SweepAt(a) : a.middle - a.side * SweepHalf, to = a.middle + a.side * SweepHalf;
            for (float r = 8f; r < Reach + 1f; r += 4.5f) { float at = r; x.glow.Lying(x.site, q => C + Way(Mathf.Lerp(from, to, q)) * at, 30, 0.8f, Rose * (0.2f + 0.7f * k)); }
        }
        /// How long until such an arm is where you are (nothing: it never comes, or it is past).
        float Comes(Arm a, Vector3 p)
        {
            float r = Flat(p - C).magnitude, left = Turned(SweepNow(a), Angle(p)) * a.side;
            if (r > Reach + 1.4f || left < 0f) return 99f;
            // (In its middle it is quickest.)
            return left / (2f * SweepHalf / SweepTakes * 1.35f) + (a.does == Does.Winds ? Winds - a.clock : 0f);
        }
        float SweepNow(Arm a) => a.does == Does.Sweeps ? a.now[Points * 2 / 3].x : a.middle - a.side * SweepHalf;

        // ---------- All of it ----------

        void StepMore(float dt, Vector3 you)
        {
            StepSeeds(dt, you);
            StepSprouts(dt, you);
            StepBlades(dt, you);
            StepBreath(dt, you);
            StepGifts(dt, you);
        }
        /// Everything that flies or grows round it is gone.
        public void Tidy()
        {
            seeds.Clear();
            blades.Clear();
            gifts.Clear();
            breath = 0f;
            foreach (var f in sprouts) if (f.on) { f.on = false; f.t.gameObject.SetActive(false); x.look.puffs.Burst(f.Middle, 0.5f, 8, 2f, 0.8f, 0.7f, Smoke); }
        }
        /// The same as Danger, for these. off: away from a place.
        void MoreDanger(Vector3 p, System.Action<Vector3, Vector3, float> off, ref bool jump)
        {
            foreach (var s in seeds) off(s.to, s.to - C, 2.4f);
            foreach (var f in sprouts) if (f.on) off(f.at, f.at - C, Bites + 0.7f);
            foreach (var b in blades)
            {
                // The nearest place of the way it still has to go.
                float now = Mathf.Max(0f, (b.age - BladeShown) / BladeFlies), best = 99f;
                Vector3 at = p, along = Vector3.forward;
                for (float q = now; q <= 1f; q += 0.02f) { var l = Loop(b, q); float d = Flat(l - p).magnitude; if (d < best) (best, at, along) = (d, l, Loop(b, q + 0.01f) - l); }
                off(at, along, BladeWide + 1.1f);
            }
            if (breath > 0f && Flat(p - C).magnitude < 15f) off(C, Vector3.forward, 40f);
            foreach (var a in arms) if (a.does == Does.Winds || a.does == Does.Sweeps) { float s = Comes(a, p); if (s > 0.02f && s < 0.24f) jump = true; }
        }
    }

    public static partial class SmotherShapes
    {
        /// What grows out of a seed: a stalk and a mouth of petals with teeth, as high as a dog.
        public static Mesh Sprout()
        {
            var w = new Works();
            var dice = new System.Random(5);
            Rope(w, t => new Vector3(0.12f * Mathf.Sin(t * 5f), 0.95f * t - 0.15f, 0.12f * Mathf.Sin(t * 3f)), t => 0.15f - 0.05f * t, 10, 6);
            Rope(w, t => new Vector3(0.14f * Mathf.Cos(t * 9f), 0.9f * t - 0.1f, 0.14f * Mathf.Sin(t * 9f)), t => 0.07f, 16, 5);
            var up = Vector3.up * 1.05f;
            w.Felt().Ball(up, new Vector3(0.36f, 0.3f, 0.36f), 12, 8);
            Shines(w, Throat).Ball(up + Vector3.up * 0.14f, new Vector3(0.31f, 0.2f, 0.31f), 12, 6);
            Shines(w, Red).Ball(up + Vector3.up * 0.3f, new Vector3(0.13f, 0.13f, 0.13f), 10, 8);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 0.7854f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-d.z, 0f, d.x);
                // Each petal is three ropes that end in one point.
                for (int j = -1; j <= 1; j++) { float s = j; Rope(w, t => up + d * (0.26f + 0.5f * Mathf.Sin(t * 1.7f)) + Vector3.up * (0.75f * t) + side * s * 0.13f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.2f, 1f, t)), t => Mathf.Lerp(0.085f, 0.012f, t), 9, 5); }
                Tooth(w, up + d * 0.33f + Vector3.up * 0.2f, Vector3.up * 0.7f - d * 0.6f, 0.26f);
            }
            for (int i = 0; i < 5; i++) { float a = i * 1.257f; Leaf(w, Vector3.up * 0.1f, new Vector3(Mathf.Cos(a), 0.5f, Mathf.Sin(a)), 0.6f + 0.3f * (float)dice.NextDouble()); }
            return w.Build("flower with teeth");
        }
    }
}

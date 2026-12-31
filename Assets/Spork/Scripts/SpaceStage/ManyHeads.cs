using System.Collections.Generic;
using System.Linq;
using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// The first guard: six necks of vines with flower heads that bite, spit, breathe and dig, and one in their middle with the heart. A burnt head leaves a glowing stump, and
    /// after a while the head grows back, and another one with it. So one has to burn the main head, while all the others hunt.
    public class ManyHeads : MiniBoss
    {
        public const int Slots = 6, Leaves = 5;
        public const float HeadTough = 8f, GrowsBack = 8f, Reach = 17f, Tough = 285f;
        static readonly int[] Many = { 4, 6 };
        /// Where they stand (degrees, from where it looks), how far out, and how high.
        static readonly float[] Stand = { 36f, -36f, 70f, -70f, 100f, -100f }, Out = { 5.6f, 5.9f, 7.6f, 7.4f, 8.8f, 8.6f }, Up = { 8.6f, 9.1f, 6f, 6.5f, 3.2f, 3.5f };
        /// G the great bite of the main head, B a bite, T bites in a row, S spit, F hot breath, D digging, R they scream.
        static readonly string[] Does_ = { "B S G F B D T G R", "T SB G D F R BS G T D FB" };
        static readonly float[] Rests = { 1.7f, 1.3f };
        static readonly string[] Names = { "The heads hunt", "All of them awake" };

        public override string Title => Smother.HeadsName;
        public override IReadOnlyList<string> StageNames => Names;
        public override float NameAt => Screams + 4.3f;
        protected override string[] Turns => Does_;
        protected override float[] Rest => Rests;
        protected override float SceneTakes => Screams + 6.4f;
        public override string ShutSays => "The main head draws back for a moment.";
        /// Its heart can always be burnt, as long as it fights: twice as well when it lies there after its great bite.
        public override bool Bare => state == State.Fights;
        public override float Burns => main == Main.Lies ? 2f : 1f;
        protected override float Opens => state == State.Dies || main == Main.Lies ? 1f : main == Main.Rears ? 0.85f : state == State.Fights ? 0.5f : 0f;
        protected override float OpensFast => 3f;
        /// What the main head does.
        public enum Main { Stands, Rears, Bites, Lies }
        public Main main;
        float mainFor;
        Vector3 mainTo;
        void Be(Main o) { (main, mainFor) = (o, 0f); }

        public enum Does { Hidden, Grows, Waits, Rears, Bites, Sticks, Lifts, Spits, Breathes, Screams, Dives, Digs, Bursts, Stump, Sealed }

        public class Head : ILimb
        {
            public ManyHeads all;
            public int slot;
            public float turn, health, hit, clock, w, bare, open, side;
            public Does does;
            /// Where it bites, or where it digs; and where its neck comes out of the ground (null: out of the nest).
            public Vector3 to, end, neck, looks = Vector3.up, foot;
            public bool away;
            public readonly Vector3[] at = new Vector3[Points];
            public Bent look;
            public Transform t, bulb;
            public readonly List<Transform> leaves = new List<Transform>();
            public float home => all.face + Stand[slot] * Mathf.Deg2Rad;
            public bool Lives => does != Does.Hidden && does != Does.Sealed;
            public bool Free => does == Does.Waits;
            public Vector3 Middle => does == Does.Stump ? end : end + looks * 0.5f;
            public float Round => does == Does.Stump ? 1.1f : does == Does.Sticks ? 1.5f : 1.3f;
            public bool There => Lives && all.state == State.Fights && does != Does.Grows && does != Does.Digs && does != Does.Stump && health > 0f;
            public void Hit(float power, Vector3 from, Weapon with) { if (There) all.Struck(this, power); }
            public bool Catch(float secs) => false;
            public void Push(Vector3 by) { }
            public void Go(Does d) { (does, clock) = (d, 0f); }
        }
        public readonly List<Head> heads = new List<Head>();
        /// Sap that burns on the ground.
        class Puddle { public Vector3 at; public float age; }
        readonly List<Puddle> puddles = new List<Puddle>();
        const float PuddleLives = 6.5f, PuddleWide = 1.9f;

        Bent trunk;
        Transform middle, core;
        readonly List<Transform> teeth = new List<Transform>();
        readonly Vector3[] spine = new Vector3[Points];
        Vector3 end, neck, looks = Vector3.up, lowTo;
        float tiny;
        Vector3 low, wide;

        public override int Left { get { int n = 0; foreach (var h in heads) if (h.Lives && h.does != Does.Stump) n++; return n; } }
        int Stumps { get { int n = 0; foreach (var h in heads) if (h.does == Does.Stump) n++; return n; } }
        public override bool Seen => trunk.r.enabled && middle.gameObject.activeInHierarchy && middle.localScale.x > 0.9f && heads.Count(h => h.Lives && h.does != Does.Stump && h.look.r.enabled && h.t.gameObject.activeInHierarchy) == Many[round];
        public override float Tall => end.y + 2.4f - C.y;
        public override string Way() => state == State.Rises || state == State.Shuts ? "" : main == Main.Lies ? "The main head lies there. <b>Burn it now!</b>" : main == Main.Rears || main == Main.Bites ? "The main head bites: <b>leave the great ring</b>."
            : "Burn the <b>main head in the middle</b>. The others only grow back.";
        public override void Reach_(List<ITarget> to) => to.AddRange(heads);

        // ---------- Getting ready ----------

        protected override void Build(System.Action<System.Action> later, Material bends, Material stiff)
        {
            later(() => trunk = Bend("neck of the heart", SmotherShapes.Neck(3, 1.05f, 0.62f), bends));
            later(() => { var m = SmotherShapes.Neck(7, 0.74f, 0.4f); for (int i = 0; i < Slots; i++) heads.Add(new Head { all = this, slot = i, look = Bend("neck", m, bends) }); });
            later(() =>
            {
                Mesh cup = SmotherShapes.HeadCup(), bulb = SmotherShapes.HeadBulb();
                foreach (var h in heads) { h.t = Stiff("head", cup, stiff, transform); h.bulb = Stiff("bulb", bulb, stiff, h.t); h.t.gameObject.SetActive(false); }
            });
            later(() => { var leaf = SmotherShapes.Petal(2.1f, 0.62f, true); foreach (var h in heads) for (int i = 0; i < Leaves; i++) h.leaves.Add(Stiff("leaf with teeth", leaf, stiff, h.t)); });
            later(() => { middle = Stiff("mouth", SmotherShapes.Mouth(), stiff, transform); core = Stiff("its heart", SmotherShapes.Core(), stiff, middle); middle.gameObject.SetActive(false); });
            later(() => { var leaf = SmotherShapes.Petal(2.75f, 0.72f, true); for (int i = 0; i < 12; i++) teeth.Add(Stiff("tooth petal", leaf, stiff, middle)); });
            later(() => (sprout, sprouts_) = (Own(SmotherShapes.Sprout()), stiff));
        }

        // ---------- The opening scene ----------

        // The little one sees you, shows its teeth, and ducks. Silence. Three mounds race in, right past you; a great head for each. The little one comes back, and swells up. All scream.
        const float Sees = 2.7f, Ducks = 4.7f, Races = 6.4f, Beats = 9f, Apart = 1.05f, Back = 12.3f, Swells = 13.9f, Screams = 15.6f;
        static readonly int[] Order = { 2, 1, 3 };
        Vector3 yours, over, above;
        readonly Vector3[] sides = new Vector3[3];
        float jolt, aside, other;
        protected override void Rises()
        {
            (end, neck, looks) = (C + Vector3.up * 0.5f, C, Vector3.up);
            low = From(8f, 4.3f, 8f);
            wide = From(24f, 2.2f, -30f);
            // (The view goes round it on the side where you don't stand.)
            aside = Turned(Angle(x.Feet), Angle(wide)) > 0f ? 1f : -1f;
            other = Vector3.Dot(Beside(-5f, 1.6f, 1.3f) - x.Feet, Vector3.Cross(Vector3.up, Flat(C - x.Feet))) > 0f ? 1f : -1f;
            above = From(30f, 17f, 20f);
            (yours, over) = (Beside(3.4f, 0.8f, 0.8f), Beside(-5f, 1.6f, 1.3f));
            for (int i = 0; i < 3; i++) sides[i] = From(12.5f, 1.1f, new[] { -40f, 38f, 4f }[i]);
            tiny = 0f;
        }
        protected override void Play(float t, float dt)
        {
            var little = heads[0];
            var you = x.Feet;
            Faces(C, 2f, dt);
            dark = t < Beats ? 0.8f : 0.45f;
            Ash(dt, Vector3.Lerp(view, viewTo, 0.3f), 1f);
            if (At(0.6f, dt)) { Rise(little); little.w = 0f; }
            // It comes out, looks round, and then it sees you. (And comes back, when the great ones are there.)
            tiny = t < Back ? 0.36f * Soft(t, 0.6f, 1.8f) * (1f - Soft(t, Ducks, Ducks + 0.18f)) : t < Swells ? 0.36f * Soft(t, Back, Back + 0.7f) * (1f - 0.35f * Soft(t, Swells - 0.4f, Swells - 0.1f)) : Mathf.Lerp(0.24f, 1f, Soft(t, Swells, Swells + 0.5f));
            float shake = 0f;
            if (At(Sees, dt)) x.game.sounds.Once("Felt", 0.6f, 0f);
            if (At(Sees + 0.55f, dt)) { x.game.sounds.Once("Seeker", 0.6f); x.sparks.Glint(little.Middle, 1.6f, Rose); }
            if (At(Ducks, dt)) { x.game.sounds.Once("Felt", 0.5f, 0f); x.look.puffs.Burst(C + Vector3.up * 3f, 0.6f, 12, 3f, 0.8f, 0.7f, Earth(0.6f)); }
            // Three mounds race in from far away. One of them runs right past you.
            for (int i = 0; i < 3; i++)
            {
                float there = Beats + i * Apart, takes = 2.5f, k = (t - there + takes) / takes;
                var h = heads[Order[i]];
                if (k > 0f && k < 1f)
                {
                    float a = i == 0 ? Angle(you) + other * 2.8f / Mathf.Max(8f, Flat(you - C).magnitude) : h.home, r = Mathf.Lerp(62f, 2.5f, k);
                    var p = OnGround(C + Way(a) * r);
                    Runs(a, k, 62f, 1.1f);
                    if (Mathf.Repeat(t, 0.04f) < dt) x.look.puffs.Burst(p, 1.1f, 5, 4.5f, 0.9f, 1.2f, Earth(0.7f));
                    x.glow.Patch(x.site, p, 2.4f, Rose * (1.1f * Mathf.Clamp01(((p - view).magnitude - 3f) / 6f)));
                    shake = Mathf.Max(shake, 0.6f * Mathf.Exp(-0.12f * (p - view).magnitude));
                }
                if (!At(there, dt)) continue;
                // It shoots up over the view.
                Rise(h);
                Cut(sides[i], C + Way(h.home) * 2f + Vector3.up * 1.5f, 72f);
                x.game.sounds.Once("Burst", 0.8f, 0f);
                x.game.sounds.Once("Drum", 0.8f + 0.1f * i, 0f);
                x.game.sounds.Once("Felt", 0.9f, 0f);
                Strike(i == 0 ? -16f : i == 1 ? 18f : -4f);
                roar = Mathf.Max(roar, 0.45f);
                jolt = 1.3f;
                x.look.puffs.Burst(C + Way(h.home) * 2.4f + Vector3.up, 1.8f, 44, 11f, 1.7f, 1.7f, Earth(0.65f));
                x.sparks.Glint(C + Way(h.home) * 2.4f + Vector3.up * 2f, 5f, Rose);
            }
            if (At(Swells, dt)) { x.game.sounds.Once("Burst"); x.game.sounds.Once("Cannon"); x.look.puffs.Burst(C + Vector3.up * 1.5f, 3f, 60, 12f, 2f, 2f, Earth(0.6f)); x.sparks.Glint(C + Vector3.up * 3f, 7f, Rose); jolt = 1.5f; Cut(wide, C + Vector3.up * 4.5f, 62f); }
            grown = Mathf.Clamp01((t - Swells - 0.1f) / 1.1f);
            if (At(Screams, dt))
            {
                roar = 1.8f;
                x.game.sounds.Once("Warden");
                x.game.sounds.Once("Drum");
                foreach (var h in heads) if (h.Lives) h.Go(Does.Screams);
                x.look.puffs.Burst(C + Vector3.up, 6f, 50, 13f, 2f, 1.9f, Earth(0.5f));
            }
            foreach (float when in new[] { 0f, 0.4f, 0.9f, 1.9f }) if (At(Screams + when, dt)) Strike((when * 67f) % 50f - 25f);
            if (t > Screams)
            {
                float s = t - Screams;
                for (int i = 0; i < 3; i++) Shock(s * 24f - i * 6f, 50f);
                if (s < 1.8f) shake = Mathf.Max(shake, 0.5f * (1.8f - s));
                if (s < 1.5f) for (int i = 0; i < 3; i++) { float r = s * 16f - i * 3f; if (r > 0f) x.glow.Ring(C + Vector3.up * 6f, Flat(wide - C).normalized, r, 0.5f, Rose * (0.8f * (1f - s / 1.5f))); }
            }
            if (At(CardAt, dt)) { x.game.sounds.Once("Drum"); jolt = 0.6f; }
            // A red light behind them, or one would see nothing of them in the dark.
            var far_ = Flat(C - view).normalized;
            float lit = t < Races ? 0.35f * tiny / 0.36f : Soft(t, Beats, Beats + 0.15f) * (1f - 0.6f * grown);
            x.glow.Haze(C + Vector3.up * (t < Races ? 3.5f : 6f) + far_ * 10f, t < Races ? 9f : 24f, new Color(0.85f, 0.2f, 0.28f) * ((t > Back && t < Swells ? 0.45f : 0.85f) * lit));

            if (t < Ducks + 0.4f)
                // Very near, and slowly nearer.
                Look(Vector3.Lerp(low, C + (low - C) * 0.7f, t / Ducks), C + Vector3.up * 3.2f, t < 0.1f ? 60f : 2.4f, dt);
            else if (t < Races)
            {
                // You. Nothing else.
                if (At(Ducks + 0.4f, dt)) Cut(yours, you + Vector3.up * 1.2f, 40f);
                float k = (t - Ducks - 0.4f) / (Races - Ducks - 0.4f);
                lens = Mathf.Lerp(40f, 56f, k);
                Look(Vector3.Lerp(yours, you + (yours - you) * 0.68f, k), you + Vector3.up * 1.15f, 6f, dt);
            }
            else if (t < Beats)
            {
                if (At(Races, dt)) Cut(over, C + Vector3.up * 1.5f, 52f);
                Look(over, C + Vector3.up * 1.5f, 4f, dt);
            }
            else if (t < Back)
            {
                var h = heads[Order[Mathf.Clamp((int)((t - Beats) / Apart), 0, 2)]];
                Look(view, Vector3.Lerp(h.end, C + Vector3.up * 3f, 0.25f), 7f, dt);
            }
            else if (t < Swells)
            {
                // The little one between them. It looks up at the others.
                if (At(Back, dt)) low = C + Flat(low - C) * 1.5f + Vector3.up * (low.y - C.y + 2.2f);
                if (At(Back, dt)) Cut(low, C + Vector3.up * 3.8f, 50f);
                Look(Vector3.Lerp(low, C + (low - C) * 0.8f, (t - Back) / 1.6f), C + Vector3.up * 3.6f, 3f, dt);
            }
            else if (t < NameAt)
                Look(C + Quaternion.Euler(0f, aside * 5f * Mathf.Max(0f, t - Screams), 0f) * (wide - C) * (1f - 0.1f * Soft(t, Swells, Screams)), C + Vector3.up * Mathf.Lerp(4.5f, 5.2f, Soft(t, Swells, Screams)), 4f, dt);
            else Behind(Mathf.Clamp01((t - NameAt) / 1.5f), dt);
            jolt = Mathf.Max(0f, jolt - dt * 2.4f);
            Eye(Mathf.Max(shake, jolt));
            StepSmall(dt, you, t < Ducks);
        }
        protected override float CardAt => Screams + 0.9f;
        protected override float LoudAt => Beats;
        protected override (float from, float till) Still => (Ducks + 0.15f, Races);
        public override string Under => "Guard of the heart. Burn one head, and two grow back.";
        protected override string[] Omens => new[] { "Little flowers turn after you.", "Something under the ground follows you.", "<b>It is quiet here. Too quiet.</b>" };

        /// Little flowers with teeth round the nest: they turn after you, and duck when you come near.
        class Small { public Transform t; public Vector3 at; public float up; public bool ducks; }
        readonly List<Small> small = new List<Small>();
        void StepSmall(float dt, Vector3 you, bool stand)
        {
            foreach (var s in small)
            {
                var o = Flat(you - s.at);
                bool ducks = !stand || o.magnitude < (s.ducks ? 14f : 10f);
                if (ducks && !s.ducks && s.up > 0.5f) { x.look.puffs.Burst(s.at + Vector3.up * 0.3f, 0.4f, 8, 2f, 0.7f, 0.6f, Earth(0.5f)); if (!Scene) x.game.sounds.Once("Felt", 0.35f, 0.1f); }
                s.ducks = ducks;
                s.up = Mathf.MoveTowards(s.up, ducks ? 0f : 1f, dt * (ducks ? 6f : 0.8f));
                if (s.t.gameObject.activeSelf != s.up > 0.02f) s.t.gameObject.SetActive(s.up > 0.02f);
                if (s.up <= 0.02f) continue;
                var turn = Quaternion.LookRotation(o.sqrMagnitude > 0.1f ? o : Vector3.forward) * Quaternion.Euler(24f + 5f * Mathf.Sin(all_ * 2f + s.at.x), 0f, 6f * Mathf.Sin(all_ * 1.3f + s.at.z));
                s.t.rotation = Quaternion.Slerp(s.t.rotation, turn, 1f - Mathf.Exp(-3f * dt));
                (s.t.position, s.t.localScale) = (s.at, new Vector3(1.3f, 1.3f * s.up, 1.3f));
                x.glow.Haze(s.at + Vector3.up * 1.5f * s.up, 1.1f, Rose * (0.5f * s.up));
            }
        }
        /// A mound of earth that circles round you.
        float circles, mound;
        protected override void Stalks(float dt, Vector3 you)
        {
            if (small.Count < 14 && sprout != null)
            {
                float a = small.Count * 2.4f + 0.5f;
                var s = new Small { t = Stiff("little flower", sprout, sprouts_, transform), at = OnGround(C + Way(a) * (13f + small.Count * 2.6f)) };
                s.t.gameObject.SetActive(false);
                if (x.site.Blocked(s.at + Vector3.up * 1.2f, 0.4f)) s.at = OnGround(s.at + Way(a + 1.6f) * 3f);
                small.Add(s);
            }
            StepSmall(dt, you, true);
            if (near < 0.3f) return;
            circles += dt;
            mound += dt * 0.95f;
            // (Now and then it is gone for a while.)
            if (Mathf.Repeat(circles, 7f) > 4.2f) return;
            var p = OnGround(you + Way(mound) * (9.5f - 3f * near));
            if (Mathf.Repeat(all_, 0.05f) < dt) x.look.puffs.Burst(p, 0.8f, 4, 3f, 0.7f, 0.9f, Earth(0.6f));
            x.glow.Patch(x.site, p, 1.7f, Rose * 0.5f);
        }
        Mesh sprout;
        Material sprouts_;
        protected override void Ready()
        {
            tiny = 1f;
            foreach (var s in small) s.t.gameObject.SetActive(false);
            Mend(true);
            foreach (var h in heads) if (h.does != Does.Hidden) h.Go(Does.Waits);
            foreach (var h in heads) if (h.Lives) h.w = 1f;
        }
        protected override void Tell(int stage) => x.game.hud.events.Add(stage == 0 ? "<b>Stage 1: the heads hunt.</b> Burn one, and two grow back. <b>Go for the main head in the middle!</b>" : "<b>Stage 2: all of them are awake.</b> Six heads now, and they bite one after the other.", 9f, true);

        void Rise(Head h)
        {
            (h.health, h.hit, h.w, h.bare, h.open, h.away) = (HeadTough, 0f, 0f, 0f, 0f, false);
            (h.turn, h.foot) = (h.home, Vector3.zero);
            (h.end, h.neck, h.looks) = (C + Way(h.home) * 2f + Vector3.up * 0.4f, C + Way(h.home) * 1.4f, Vector3.up);
            h.Go(Does.Grows);
        }

        // ---------- What happens to it ----------

        void Struck(Head h, float power)
        {
            h.hit = 1f;
            // (With its teeth in the ground it can't draw back from the heat.)
            h.health -= power * (h.does == Does.Sticks ? 2f : 1f);
            if (h.health > 0f) return;
            // Its head falls off.
            h.Go(Does.Stump);
            h.away = false;
            x.game.sounds.Once("Felt");
            x.look.puffs.Burst(h.Middle, 1.2f, 36, 5f, 1.3f, 1.2f, Smoke);
            x.sparks.Glint(h.end, 3f, Rose);
            // (A little rest, and light that heals: that is what one gets for it.)
            Leave(h.end, 0.16f);
            Once('u', "A head falls, but <b>its stump glows</b>: soon two grow back. It gives you a little time for the main head.");
        }
        protected override void Mend(bool whole)
        {
            int want = whole ? Many[round] : 2;
            if (whole) { Be(Main.Stands); for (int i = Slots - 1; i >= want; i--) if (heads[i].Lives) heads[i].Go(Does.Sealed); }
            foreach (var h in heads)
            {
                // (Whatever is half burnt is whole again after you sank down.)
                if (h.Lives && whole && (h.does == Does.Stump || h.away)) Rise(h);
                if (Left >= want) continue;
                if (!h.Lives) Rise(h);
            }
        }
        protected override void Falls()
        {
            foreach (var h in heads) if (h.Lives) h.Go(Does.Sealed);
            lowTo = C + Way(face + 0.4f) * 7.5f;
            lowTo.y = x.site.land.Height(lowTo.x, lowTo.z) + 1.3f;
        }
        public override void Tidy()
        {
            base.Tidy();
            Be(Main.Stands);
            puddles.Clear();
            foreach (var h in heads) if (h.does == Does.Digs || h.away) Rise(h); else if (h.Lives && h.does != Does.Grows && h.does != Does.Waits && h.does != Does.Stump) h.Go(Does.Lifts);
        }

        // ---------- What it does to you ----------

        Head Nearest(Vector3 p) => heads.Where(h => h.Free).OrderBy(h => Mathf.Abs(Turned(h.home, Angle(p)))).FirstOrDefault();

        public override void Do(char what, Vector3 you)
        {
            switch (what)
            {
                case 'G':
                    if (main != Main.Stands) break;
                    mainTo = Within(you);
                    Be(Main.Rears);
                    x.game.sounds.Once("Warden", 0.7f);
                    Once('G', "The main head rears up: <b>leave the great ring</b>. Then it lies there, and burns twice as well.");
                    break;
                case 'T': { int many = round == 0 ? 3 : 5; for (int i = 0; i < many; i++) After(i * 0.62f, () => Bite(x.Feet)); Once('T', "They bite one after the other: <b>keep moving</b>."); break; }
                case 'S': Spit(you); break;
                case 'F':
                {
                    var h = Nearest(you);
                    if (h == null) break;
                    (h.turn, h.side) = (Angle(you), dice.Next(2) == 0 ? 1f : -1f);
                    h.Go(Does.Breathes);
                    Once('F', "A head draws breath: <b>run sideways</b> out of the glowing cone.");
                    break;
                }
                case 'D':
                {
                    var h = heads.Where(o => o.Free).OrderBy(o => Up[o.slot]).FirstOrDefault();
                    if (h == null) break;
                    h.to = OnGround(C + Way(h.home) * 5.5f);
                    h.Go(Does.Dives);
                    Once('D', "A head digs into the ground, and <b>the mound runs after you</b>. Run!");
                    break;
                }
                case 'R':
                    foreach (var h in heads) if (h.Free) h.Go(Does.Screams);
                    for (int i = 0; i < 3; i++) waves.Add(new Wave { at = C, age = -1.1f - i * 1.05f, most = 24f, much = 0.13f });
                    After(1.1f, () => { x.game.sounds.Once("Warden"); roar = 1.6f; x.visit.cam.Shake(0.8f); });
                    Once('R', "They all scream: <b>jump over the three rings</b>.");
                    break;
                default: Bite(you); break;
            }
        }
        void Bite(Vector3 you)
        {
            var h = Nearest(you);
            if (h == null) return;
            h.to = Within(you);
            h.Go(Does.Rears);
            Once('B', "A ring glows where a head will bite: <b>leave it</b>. Then its head sticks there, and burns twice as well.");
        }
        Vector3 Within(Vector3 p) => OnGround(C + Vector3.ClampMagnitude(Flat(p - C), Reach));
        void Spit(Vector3 you)
        {
            int many = 3 + round;
            var who = heads.Where(h => h.Free).OrderByDescending(h => Up[h.slot]).Take(1 + round).ToList();
            if (who.Count == 0) return;
            foreach (var h in who) { h.turn = Angle(you); h.Go(Does.Spits); }
            for (int i = 0; i < many; i++)
            {
                var h = who[i % who.Count];
                int n = i;
                After(0.7f + i * 0.28f, () =>
                {
                    if (h.does != Does.Spits) return;
                    var to = n == 0 ? x.Feet : x.Feet + Way(R(0f, 6.283f)) * R(2.6f, 5.5f);
                    var o = Flat(to - C);
                    if (o.magnitude < 5f) to = C + o.normalized * 5f;
                    h.open = 1.3f;
                    Fling(h.Middle, to, 1.15f, Rose, at =>
                    {
                        x.look.puffs.Burst(at, 0.9f, 12, 5f, 0.8f, 0.9f, Smoke);
                        if (Flat(x.Feet - at).magnitude < PuddleWide && Air(x.Feet) < 1.2f) Hurt(0.12f, at, "Spit");
                        puddles.Add(new Puddle { at = at });
                    });
                });
            }
            x.game.sounds.Once("Seeker");
            Once('S', "They spit burning sap: <b>keep out of the puddles</b>.");
        }

        public const float RearsFor = 1.05f, SticksFor = 2.4f, Draws = 1.45f, Blows = 2f, Cone = 0.27f, DigsFor = 3f, Pops = 0.75f;
        protected override void StepSelf(float dt, Vector3 you, bool fights)
        {
            if (state != State.Rises && state != State.Open && state != State.Sinks && state != State.Dies) face += Mathf.Clamp(Turned(face, Angle(you)), -1f, 1f) * Mathf.Min(1f, dt * 1.3f);
            foreach (var h in heads) StepHead(h, dt, you);
            for (int i = puddles.Count - 1; i >= 0; i--)
            {
                var p = puddles[i];
                p.age += dt;
                if (p.age > PuddleLives) { puddles.RemoveAt(i); continue; }
                float k = Mathf.Clamp01(p.age * 4f) * Mathf.Clamp01((PuddleLives - p.age) / 1f);
                x.glow.Patch(x.site, p.at, PuddleWide * 1.15f, Rose * (k * (0.95f + 0.2f * Mathf.Sin(all_ * 9f + i))));
                Round_(p.at, PuddleWide * 0.95f, 0.14f, 0.9f * k, false);
                if (Mathf.Repeat(all_ + i * 0.13f, 0.4f) < dt) x.look.puffs.Burst(p.at + Vector3.up * 0.1f, 0.5f, 2, 1.4f, 0.8f, 0.6f, Smoke);
                if (Flat(you - p.at).magnitude < PuddleWide && Air(you) < 0.35f) Hurt(0.08f, p.at, "Puddle");
            }
            StepMiddle(dt);
            Shine(C + Vector3.up * 5f, 17f);
        }

        void StepHead(Head h, float dt, Vector3 you)
        {
            if (h.does == Does.Hidden) { h.look.Show(false); if (h.t.gameObject.activeSelf) h.t.gameObject.SetActive(false); return; }
            h.clock += dt;
            h.hit = Mathf.Max(0f, h.hit - dt * 3f);
            float c = all_ + h.slot * 1.7f, quick = 3f, jaw = 0.22f + 0.1f * Mathf.Sin(c * 1.3f), size = h.slot == 0 ? tiny : 1f;
            var d = Way(h.home);
            // As it stands: swaying, and looking at you.
            var to = C + Way(h.home + 0.13f * Mathf.Sin(c * 0.7f)) * (Out[h.slot] + 0.5f * Mathf.Sin(c * 0.6f)) + Vector3.up * (Up[h.slot] + 0.45f * Mathf.Sin(c * 1.1f));
            var way = (you + Vector3.up * 1f - h.end).normalized;
            bool up = true;
            switch (h.does)
            {
                case Does.Grows: quick = 6f; h.w = Mathf.Clamp01(h.clock / 0.9f); if (h.w >= 1f && !Scene) h.Go(Does.Waits); break;
                case Does.Rears:
                {
                    quick = 5f;
                    if (h.clock < 0.65f) h.to = Within(Vector3.Lerp(h.to, you, 1f - Mathf.Exp(-9f * dt)));
                    float k = Mathf.Clamp01(h.clock / RearsFor);
                    x.glow.Patch(x.site, h.to, 1.9f, Rose * (0.3f + 0.7f * k));
                    Round_(h.to, Mathf.Lerp(3.2f, 1.9f, k), 0.28f, 0.7f + 0.7f * k);
                    // (It draws back, high up.)
                    var o = Flat(h.to - C);
                    to = C + o * 0.42f + Vector3.up * (8.6f + 0.6f * k);
                    way = (h.to - h.end).normalized;
                    jaw = 1.15f * k;
                    if (h.clock > RearsFor) { h.Go(Does.Bites); x.game.sounds.Once("Felt", 0.7f, 0f); }
                    break;
                }
                case Does.Bites:
                    (quick, jaw) = (24f, 1.1f);
                    (to, way) = (h.to + Vector3.up * 0.9f, (h.to - C - Vector3.up * 3f).normalized);
                    if (h.clock < 0.2f) break;
                    h.Go(Does.Sticks);
                    x.game.sounds.Once("Drum", 0.55f, 0.03f);
                    x.visit.cam.Shake(0.45f);
                    x.look.puffs.Burst(h.to, 1.2f, 18, 5f, 1f, 1.1f, Earth(0.5f));
                    if (Flat(you - h.to).magnitude < 1.9f && Air(you) < 1.9f) Hurt(0.18f, C, "Bite");
                    break;
                case Does.Sticks:
                    (quick, jaw) = (18f, 0.05f);
                    (to, way) = (h.away ? h.to + Vector3.up * (3.6f + 0.3f * Mathf.Sin(all_ * 9f)) : h.to + Vector3.up * 0.75f + new Vector3(Mathf.Sin(all_ * 31f), 0f, Mathf.Cos(all_ * 27f)) * 0.07f, h.away ? (you + Vector3.up - h.end).normalized : (h.to - C - Vector3.up * 3f).normalized);
                    if (h.clock < SticksFor) break;
                    if (h.away) { x.look.puffs.Burst(h.to, 1.2f, 16, 4f, 1f, 1f, Earth(0.5f)); Rise(h); h.health = Mathf.Max(1f, h.health); return; }
                    h.Go(Does.Lifts);
                    break;
                case Does.Lifts: quick = 2.6f; if (h.clock > 0.9f) h.Go(Does.Waits); break;
                case Does.Spits:
                    quick = 4.5f;
                    to += Way(h.turn) * 1.6f + Vector3.up * 0.6f;
                    jaw = 0.75f;
                    x.glow.Orb(h.Middle + h.looks * 0.6f, 1.6f, Rose * 0.7f);
                    if (h.clock > 2.2f) h.Go(Does.Lifts);
                    break;
                case Does.Breathes: Breathe(h, dt, you, ref to, ref way, ref jaw); quick = 5f; break;
                case Does.Screams:
                    quick = 4f;
                    to = C + d * (Out[h.slot] * 0.8f) + Vector3.up * (Up[h.slot] + 1f) + new Vector3(Mathf.Sin(all_ * 43f), Mathf.Sin(all_ * 51f), Mathf.Cos(all_ * 39f)) * (h.clock > 1f || Scene ? 0.16f : 0f);
                    way = Vector3.Slerp(way, (d + Vector3.up * 1.2f).normalized, 0.5f);
                    jaw = 1.3f * Mathf.Clamp01(h.clock);
                    if (!Scene && h.clock > 2.6f) h.Go(Does.Lifts);
                    break;
                case Does.Dives:
                    (quick, jaw) = (h.clock < 0.7f ? 4f : 13f, 0.1f);
                    (to, way) = h.clock < 0.7f ? (h.to + Vector3.up * 6f, Vector3.down) : (h.to - Vector3.up * 2.6f, Vector3.down);
                    up = false;
                    if (h.clock < 1.05f) break;
                    h.Go(Does.Digs);
                    x.visit.cam.Shake(0.5f);
                    x.game.sounds.Once("Drum", 0.7f, 0.02f);
                    x.look.puffs.Burst(h.to, 1.8f, 34, 6f, 1.3f, 1.3f, Earth(0.6f));
                    break;
                case Does.Digs:
                {
                    // A mound of earth runs after you; when it stops, a ring shows where it comes up.
                    bool runs = h.clock < DigsFor;
                    var o = Flat(you - h.to);
                    if (runs && o.magnitude < 0.7f) { h.clock = DigsFor; runs = false; }
                    if (runs) h.to = Within(h.to + o.normalized * Mathf.Min(o.magnitude, dt * (5.4f + 0.8f * round)));
                    float k = Mathf.Clamp01((h.clock - DigsFor) / Pops);
                    if (Mathf.Repeat(h.clock, 0.05f) < dt) x.look.puffs.Burst(h.to + Way(R(0f, 6.28f)) * 0.6f, 0.9f, 5, 3.4f, 0.7f, 1f, Earth(0.65f));
                    x.glow.Patch(x.site, h.to, 1.6f + 0.8f * k, Rose * (0.45f + 0.6f * k));
                    if (!runs) Round_(h.to, Mathf.Lerp(3.4f, 2.2f, k), 0.3f, 0.8f + 0.7f * k);
                    x.visit.cam.Shake(0.08f);
                    h.look.Show(false);
                    h.t.gameObject.SetActive(false);
                    if (k < 1f) return;
                    (h.away, h.foot, h.end, h.neck, h.looks) = (true, h.to - Vector3.up * 1.2f, h.to - Vector3.up * 2f, h.to - Vector3.up * 1.6f, Vector3.up);
                    h.Go(Does.Bursts);
                    x.game.sounds.Once("Burst", 0.6f);
                    x.visit.cam.Shake(0.8f);
                    x.look.puffs.Burst(h.to, 2f, 44, 9f, 1.5f, 1.5f, Earth(0.6f));
                    if (Flat(you - h.to).magnitude < 2.2f && Air(you) < 3f)
                    {
                        Hurt(0.22f, h.to, "Dig");
                        var p = x.visit.player;
                        if (x.CanAct) (p.vy, p.grounded) = (7f, false);
                    }
                    return;
                }
                case Does.Bursts: (quick, jaw) = (15f, 1.2f); (to, way) = (h.to + Vector3.up * 5f, Vector3.up); if (h.clock > 0.45f) h.Go(Does.Sticks); break;
                case Does.Stump:
                {
                    quick = 4f;
                    to = C + d * (3.4f + 0.3f * Mathf.Sin(c * 5f)) + Vector3.up * (3.1f + 0.3f * Mathf.Sin(c * 7f));
                    way = (d + Vector3.up).normalized;
                    float k = h.clock / GrowsBack;
                    x.glow.Orb(h.end, (1.5f + 0.5f * Mathf.Sin(all_ * (6f + 12f * k))) * (1f + 0.5f * k), new Color(1f, 0.3f, 0.3f) * 1.1f);
                    x.glow.Haze(h.end, 3.4f, Rose * 0.8f);
                    x.glow.Ring(h.end, (x.game.cam.transform.position - h.end).normalized, 2.6f - 1.6f * k, 0.12f, Rose * 1.2f);
                    if (fightsNow && k >= 1f)
                    {
                        // Burn one, and two grow back.
                        Rise(h);
                        var more = heads.FirstOrDefault(o => !o.Lives);
                        if (more != null) Rise(more);
                        x.game.sounds.Once("Warden", 0.6f);
                        if (more != null) Once('2', "<b>Two heads grew back for one.</b> The main head is the one that counts!");
                        return;
                    }
                    break;
                }
                case Does.Sealed:
                    quick = 2.5f;
                    to = C + d * 6f + Vector3.up * 0.4f;
                    h.w = Mathf.MoveTowards(h.w, 0f, dt * 0.55f);
                    if (h.w <= 0.01f) { h.Go(Does.Hidden); return; }
                    break;
            }
            // Its middle one is awake and shut: the others only hang about it.
            float go = 1f - Mathf.Exp(-quick * dt);
            bool rooted = !h.away && up && (h.does != Does.Bites && h.does != Does.Sticks);
            if (size < 1f) { to = C + Vector3.up * (1.8f + 4.7f * size) + Way(h.home + 1.2f * Mathf.Sin(all_ * 1.7f)) * (clock < Sees ? 0.25f : 0.05f); way = clock < Sees ? (Way(face + 1.3f * Mathf.Sin(all_ * 2.1f)) + Vector3.up * 0.3f).normalized : clock < Back ? (view - h.end).normalized : clock < Swells - 0.5f ? (Way(face + 3f + 0.9f * Mathf.Sin(all_ * 3f)) + Vector3.up * 0.9f).normalized : (view - h.end).normalized; jaw = clock < Sees + 0.5f ? 0.02f : clock < Ducks ? 1f + 0.2f * Mathf.Sin(all_ * 30f) : 0.3f; quick = 5f; }
            h.end = Vector3.Lerp(h.end, to, go);
            if (rooted) h.end.y = Mathf.Max(h.end.y, x.site.land.Height(h.end.x, h.end.z) + 1f * size);
            h.looks = Vector3.Slerp(h.looks, way, 1f - Mathf.Exp(-quick * 1.6f * dt)).normalized;
            h.open = Mathf.Lerp(h.open, roar > 0f && h.does != Does.Sticks ? 1.2f : jaw, 1f - Mathf.Exp(-16f * dt));
            float w = h.w * (h.slot == 0 ? Mathf.Max(0.02f, size) : 1f);
            Vector3 foot = h.away ? h.foot : C + d * (2.1f * Mathf.Min(1f, size * 2f)) + Vector3.up * 0.2f, bend = h.end - h.looks * (2.6f * w) + Vector3.up * (0.7f * w);
            h.neck = Vector3.Lerp(h.neck, bend, go);
            float high = Mathf.Max(2f, (h.end - foot).magnitude * 0.55f) * (h.does == Does.Bites || h.does == Does.Sticks && !h.away ? 1.35f : 1f) * Mathf.Min(1f, size * 1.5f + 0.1f);
            Vector3 p1 = foot + Vector3.up * high - (h.away ? Vector3.zero : d * 0.6f * size);
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f), u = 1f - t;
                var p = u * u * u * foot + 3f * u * u * t * p1 + 3f * u * t * t * h.neck + t * t * t * (h.end - h.looks * 0.35f * w);
                if (t > 0.25f && rooted) p.y = Mathf.Max(p.y, x.site.land.Height(p.x, p.z) + 0.35f * w);
                h.at[i] = p;
            }
            h.look.Show(true);
            float thick = w * (1f + 0.1f * h.hit) * (1f + 0.05f * Mathf.Sin(all_ * 2.3f + h.slot));
            h.look.Put(h.at, t => thick, Vector3.Cross(Vector3.up, d), C);
            bool whole = h.does != Does.Stump && h.does != Does.Sealed;
            if (h.t.gameObject.activeSelf != whole) h.t.gameObject.SetActive(whole);
            if (!whole) return;
            h.t.SetPositionAndRotation(h.end, Quaternion.FromToRotation(Vector3.up, h.looks));
            h.t.localScale = Vector3.one * Mathf.Max(0.02f, w * 1.12f);
            for (int i = 0; i < h.leaves.Count; i++) Seat(h.leaves[i], i * 72f, 0.78f, 0.1f, Mathf.LerpUnclamped(-21f, 62f, h.open) + 2f * Mathf.Sin(all_ * 3f + i));
            h.bulb.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, h.health / HeadTough);
            if (!h.There) return;
            float beat = 0.75f + 0.25f * Mathf.Sin(all_ * 6f);
            bool sticks = h.does == Does.Sticks;
            x.glow.Orb(h.Middle, sticks ? 2.4f * beat : 1.7f, Rose * (sticks ? 0.85f * beat : 0.35f));
            if (h.hit > 0f) x.glow.Orb(h.Middle, 2.2f, new Color(1f, 0.5f, 0.3f) * 0.6f * h.hit);
        }
        bool fightsNow => state == State.Fights && x.CanAct;

        /// It breathes out over a wide cone that follows you slowly.
        void Breathe(Head h, float dt, Vector3 you, ref Vector3 to, ref Vector3 way, ref float jaw)
        {
            bool blows = h.clock > Draws;
            float k = Mathf.Clamp01(h.clock / Draws);
            if (h.clock < 0.55f) h.turn += Mathf.Clamp(Turned(h.turn, Angle(you)), -1f, 1f) * Mathf.Min(1f, dt * 6f);
            var d = Way(h.turn);
            to = C + d * 4.2f + Vector3.up * (blows ? 3.1f : 4.6f) - d * (blows ? 0f : 1.2f * k);
            way = (d * 5f - Vector3.up * 1.5f).normalized;
            jaw = blows ? 1.2f : 0.5f * k;
            // The cone on the ground: its two edges, and stripes across.
            for (int s = -1; s <= 1; s += 2) { var e = Way(h.turn + s * Cone); Path(C + e * 5f, C + e * 18f, 0.3f, 0.5f + 0.6f * k); }
            for (float r = 6f; r < 18f; r += 2.4f) { float at = r + (blows ? Mathf.Repeat(h.clock * 9f, 2.4f) : 0f); x.glow.Lying(x.site, q => C + Way(h.turn + (q * 2f - 1f) * Cone) * at, 14, 0.9f, Rose * (blows ? 0.8f : 0.1f + 0.35f * k)); }
            if (h.clock < 1f) for (int i = 0; i < 4; i++) { float m = 1f - Mathf.Repeat(all_ * 1.6f + i * 0.25f, 1f), b = i * 2.4f + all_; x.glow.Orb(h.Middle + new Vector3(Mathf.Cos(b), Mathf.Sin(b * 1.7f), Mathf.Sin(b)) * 2.6f * m, 0.3f, Rose * (1f - m)); }
            if (!blows) return;
            if (h.clock - dt <= Draws) x.game.sounds.Once("Felt", 1f, 0f);
            var mouth = h.Middle + h.looks;
            for (int i = 0; i < 3; i++)
            {
                var v = Way(h.turn + R(-Cone, Cone)) * R(11f, 16f);
                x.look.puffs.Add(mouth, v - Vector3.up * R(1f, 3f), R(0.8f, 1.1f), 0.5f, R(1.6f, 2.6f), i == 0 ? Smoke : new Color(0.85f, 0.25f, 0.32f, 0.4f));
            }
            x.glow.Haze(mouth + d * 4f, 6f, Rose * 0.55f);
            x.visit.cam.Shake(0.1f);
            float far = Flat(you - C).magnitude;
            if (far > 3f && far < 18f && Mathf.Abs(Turned(h.turn, Angle(you))) < Cone) Hurt(0.17f, C, "Breath");
            if (h.clock > Draws + Blows) h.Go(Does.Lifts);
        }

        // ---------- The one in the middle ----------

        public const float MainRears = 1.45f, MainLies = 3.6f, MainWide = 3.1f;
        /// Its great bite: it rears up high, comes down where the great ring is, and lies there for a while with its mouth open.
        void Bite_(float dt, ref Vector3 to, ref Vector3 way, ref float quick)
        {
            mainFor += dt;
            var you = x.Feet;
            var o = Flat(mainTo - C);
            switch (main)
            {
                case Main.Rears:
                {
                    if (mainFor < 0.8f) { mainTo = Within(Vector3.Lerp(mainTo, you, 1f - Mathf.Exp(-7f * dt))); o = Flat(mainTo - C); }
                    float k = Mathf.Clamp01(mainFor / MainRears);
                    x.glow.Patch(x.site, mainTo, MainWide, Rose * (0.35f + 0.8f * k));
                    Round_(mainTo, Mathf.Lerp(5.6f, MainWide, k), 0.42f, 0.8f + 0.8f * k);
                    (to, way, quick) = (C + o * 0.3f + Vector3.up * (10.5f + 1.2f * k), (mainTo - end).normalized, 4.5f);
                    if (mainFor > MainRears) { Be(Main.Bites); x.game.sounds.Once("Felt", 1f, 0f); }
                    break;
                }
                case Main.Bites:
                    (to, way, quick) = (mainTo + Vector3.up * 1.7f, (o.normalized - Vector3.up * 0.9f).normalized, 21f);
                    if (mainFor < 0.24f) break;
                    Be(Main.Lies);
                    x.game.sounds.Once("Drum", 0.9f, 0f);
                    x.game.sounds.Once("Burst", 0.6f);
                    x.visit.cam.Shake(1f);
                    x.look.puffs.Burst(mainTo, 2.2f, 46, 9f, 1.5f, 1.6f, Earth(0.6f));
                    if (Flat(you - mainTo).magnitude < MainWide && Air(you) < 2.6f) Hurt(0.24f, C, "Great");
                    break;
                case Main.Lies:
                    // (Worn out, it looks for you.)
                    (to, way, quick) = (mainTo + Vector3.up * (2.5f + 0.15f * Mathf.Sin(all_ * 5f)), (Flat(you - end).normalized + Vector3.up * 0.15f).normalized, 5f);
                    x.glow.Orb(core.position + looks * 0.4f, 3f + 0.5f * Mathf.Sin(all_ * 9f), Rose * 0.8f);
                    if (mainFor > MainLies) Be(Main.Stands);
                    break;
            }
        }

        void StepMiddle(float dt)
        {
            bool shows = state != State.Rises || grown > 0f;
            trunk.Show(shows && thin > 0.03f);
            if (middle.gameObject.activeSelf != (shows && thin > 0.03f)) middle.gameObject.SetActive(shows && thin > 0.03f);
            var f = Way(face);
            float nod = Mathf.Sin(all_ * 0.9f), quick = 2.6f;
            var to = C + Vector3.up * (7.6f + 0.3f * nod) + f * 1.6f + Vector3.Cross(Vector3.up, f) * Mathf.Sin(all_ * 0.6f) * 0.7f;
            var way = (f + Vector3.up * 0.15f).normalized;
            switch (state)
            {
                case State.Rises: to = Vector3.Lerp(C + Vector3.up * 0.5f, to, Mathf.SmoothStep(0f, 1f, grown)); quick = 9f; break;
                case State.Fights: Bite_(dt, ref to, ref way, ref quick); break;
                case State.Dies: (to, way, quick) = clock < 1.4f ? (C + Vector3.up * 8.6f + new Vector3(Mathf.Sin(all_ * 23f), 0f, Mathf.Cos(all_ * 19f)) * 0.4f, (Vector3.up + f * 0.3f).normalized, 4f) : (lowTo, (Way(Angle(lowTo)) - Vector3.up * 0.7f).normalized, 4f); break;
            }
            if (roar > 0f) to += new Vector3(Mathf.Sin(all_ * 37f), Mathf.Sin(all_ * 43f), Mathf.Cos(all_ * 31f)) * 0.12f;
            float go = 1f - Mathf.Exp(-quick * dt);
            end = Vector3.Lerp(end, to, go);
            looks = Vector3.Slerp(looks, way, go).normalized;
            neck = Vector3.Lerp(neck, end - looks * 2.8f + Vector3.up * 0.6f, go);
            Vector3 p0 = C + Vector3.up * 0.4f, p1 = C + Vector3.up * 5f - f * 1.8f;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f), u = 1f - t;
                spine[i] = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * neck + t * t * t * (end - looks * 0.6f);
                if (t > 0.3f) spine[i].y = Mathf.Max(spine[i].y, x.site.land.Height(spine[i].x, spine[i].z) + 0.5f);
            }
            float full = Mathf.Max(0.02f, state == State.Rises ? Mathf.SmoothStep(0f, 1f, grown * 1.3f) : thin), pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(all_ * 3.1f), 5f);
            trunk.Put(spine, t => full, Vector3.Cross(Vector3.up, f), C);
            middle.SetPositionAndRotation(end, Quaternion.FromToRotation(Vector3.up, looks));
            middle.localScale = Vector3.one * full * 0.92f;
            float gape = Mathf.Max(open, roar > 0f ? 0.7f : 0f), shake = knot.hit > 0f ? 4f * knot.hit * Mathf.Sin(all_ * 47f) : 0f;
            for (int i = 0; i < teeth.Count; i++) Seat(teeth[i], i * 30f, 1.95f, 0.25f, Mathf.Lerp(-49f, i % 2 == 0 ? 58f : 74f, Mathf.SmoothStep(0f, 1f, gape)) + 3f * Mathf.Sin(all_ * 1.4f + i * 1.3f) + shake);
            float lives = state == State.Dies ? Mathf.Clamp01(1f - (clock - 0.8f) / 1.4f) : 1f;
            core.localPosition = Vector3.up * Mathf.Lerp(-0.1f, 0.75f, open);
            core.localScale = Vector3.one * Mathf.Max(0.02f, lives * (1f + 0.09f * pulse) * Mathf.Lerp(0.8f, 1f, Health));
            knot.head = core.position;
            x.glow.Haze(core.position + looks * 0.6f, (2.4f + 0.8f * pulse) * (1f + open), new Color(1f, 0.16f, 0.2f) * (lives * full * (0.4f + 0.1f * open + 0.25f * pulse)));
            if (knot.hit > 0f && state != State.Dies) x.glow.Orb(core.position, 2.8f, new Color(1f, 0.5f, 0.3f) * 0.6f * knot.hit);
            // The nest they grow out of.
            if (knot.t == null) return;
            // (Flat enough for the little one to look out over it; and out of the way in the fight.)
            float s = knot.size * (state == State.Dies ? thin : 1f), flat = state == State.Rises ? Mathf.Lerp(1f, 0.5f, Mathf.SmoothStep(0f, 1f, clock / 0.6f)) : 0.5f;
            knot.t.position = C;
            knot.t.localScale = new Vector3(s, s * flat, s);
        }
        protected override void More(Vector3 p, System.Action<Vector3, Vector3, float> off, ref bool jump)
        {
            foreach (var h in heads)
            {
                if (h.does == Does.Rears || h.does == Does.Bites) off(h.to, h.to - C, 3f);
                if (h.does == Does.Digs || h.does == Does.Dives && h.clock > 0.7f) off(h.to, h.to - C, h.clock > DigsFor ? 3.4f : 6f);
                if (h.does != Does.Breathes) continue;
                float gap = Turned(h.turn, Angle(p));
                // (Sideways, to the nearer edge.)
                if (Mathf.Abs(gap) < Cone + 0.12f) off(p - Vector3.Cross(Vector3.up, Way(h.turn)) * (gap >= 0f ? 0.5f : -0.5f), Way(h.turn), 3f);
            }
            if (main == Main.Rears || main == Main.Bites) off(mainTo, mainTo - C, MainWide + 1.3f);
            foreach (var u in puddles) off(u.at, u.at - C, PuddleWide + 0.9f);
        }
    }

    public static partial class SmotherShapes
    {
        /// A neck of wound vines that ends in a collar.
        public static Mesh Neck(int number, float from, float to)
        {
            var w = new Works();
            var dice = new System.Random(number * 13);
            float Thick(float t) => Mathf.Lerp(from, to, Mathf.Sqrt(t));
            Strand(w, t => Vector3.up * Tall * t, Thick, 6, 2.1f, 44, 7, number * 1.7f);
            for (int i = 0; i < 3; i++) { float a = i * 2.094f + number; Rope(w, t => new Vector3(Mathf.Cos(a - t * 13f), 0f, Mathf.Sin(a - t * 13f)) * Thick(t) * 1.22f + Vector3.up * Tall * t, t => 0.12f - 0.04f * t, 54, 5); }
            Dress(w, dice, t => Thick(t) * 1.12f, 34, 9, 10, 1.05f, 0.93f);
            return w.Build("neck of vines");
        }
        /// A head: a black cup with a red throat, and thorns behind it like a mane.
        public static Mesh HeadCup()
        {
            var w = new Works();
            var dice = new System.Random(21);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            w.Felt().Ball(Vector3.down * 0.35f, new Vector3(0.92f, 0.75f, 0.92f), 18, 10);
            Shines(w, Throat).Ball(Vector3.up * 0.08f, new Vector3(0.8f, 0.24f, 0.8f), 16, 6);
            Vector3 On(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            for (int i = 0; i < 3; i++) { float own = i * 2.094f; Rope(w, t => { float a = t * 2f * Mathf.PI, b = a * 5f + own; return On(a, 0.88f + 0.12f * Mathf.Cos(b), 0.1f + 0.12f * Mathf.Sin(b)); }, t => 0.11f, 48, 6); }
            for (int i = 0; i < 11; i++) { float a = i * 0.571f + R(-0.1f, 0.1f), len = R(1.1f, 1.9f); var at = On(a, 0.72f, -0.55f); var d = On(a, 1f, -0.75f).normalized; Rope(w, t => at + d * len * t + Vector3.up * (0.35f * t * t), t => 0.15f * (1f - t) + 0.008f, 7, 5); }
            for (int i = 0; i < 4; i++) { float a = i * 1.571f + 0.4f; Curl(w, On(a, 0.8f, -0.8f), On(a, 1f, 0f), R(0.25f, 0.4f), 0.06f); }
            return w.Build("head of the many");
        }
        /// The pale light in its mouth, on a short stalk.
        public static Mesh HeadBulb()
        {
            var w = new Works();
            Rope(w, t => Vector3.up * 0.4f * t, t => 0.2f, 4, 6);
            w.Lamps().Ball(Vector3.up * 0.55f, new Vector3(0.52f, 0.56f, 0.52f), 16, 12);
            return w.Build("bulb in its mouth");
        }
    }
}

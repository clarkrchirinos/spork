using System.Collections.Generic;
using System.Linq;
using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// The second guard: a spider of vines, with a pale bulb at every knee and the heart in a cage of ribs. It is never in one place: it walks round you, stabs, spits webs, leaps, charges,
    /// and lets little ones out. Burn enough of its knees, and it falls on its belly and its cage opens.
    public class Spider : MiniBoss
    {
        public const int Legs = 8, Ribs = 10;
        public const float KneeTough = 10.5f, EyesTough = 2.6f, Stands = 4.7f, Ring = 7.4f, Roams = 17f;
        static readonly int[] Many = { 4, 6 };
        /// S a stab, D three in a row, W webs, J a leap, C a charge, E eggs.
        static readonly string[] Does_ = { "S W C S E J S", "D WS J E C DW J SE C" };
        static readonly float[] Rests = { 2.1f, 1.7f };
        static readonly string[] Names = { "The hunter in its web", "The hunger" };

        public override string Title => "The Spider";
        public override IReadOnlyList<string> StageNames => Names;
        public override float NameAt => 8.5f;
        protected override string[] Turns => Does_;
        protected override float[] Rest => Rests;
        protected override float SceneTakes => 11.2f;
        protected override string ShutsAgain => "It gets up again, and two legs have grown back.";
        public override string ShutSays => "Its cage is shut. Burn the glowing <b>bulbs at its knees</b>.";

        public enum Mode { Hangs, Drops, Walks, Crouches, Flies, Lands, Rears, Dashes, Rests, Stumbles, Lies }
        public enum Does { Gone, Grows, Stands, Steps, Raises, Stabs, Sticks, Breaks }

        public class Leg : ILimb
        {
            public Spider all;
            public int slot;
            public float health, hit, clock, w;
            public Does does;
            public Vector3 foot, from, to;
            public readonly Vector3[] at = new Vector3[Points];
            public Bent look;
            public bool Lives => does != Does.Gone && does != Does.Breaks;
            public bool Free => does == Does.Stands || does == Does.Steps;
            /// Its bulb is at its knee.
            public Vector3 Middle => at[Knee];
            public float Round => all.mode == Mode.Stumbles || does == Does.Sticks ? 1.4f : 1.25f;
            public bool There => Lives && health > 0f && does != Does.Grows && all.state == State.Fights && all.mode != Mode.Flies;
            public void Hit(float power, Vector3 from, Weapon with) { if (There) all.Struck(this, power); }
            public bool Catch(float secs) => false;
            public void Push(Vector3 by) { }
            public void Go(Does d) { (does, clock) = (d, 0f); }
        }
        /// Its eyes, open while it rears up before a charge.
        public class Eyes : ILimb
        {
            public Spider all;
            public float health;
            public Vector3 Middle => all.face_.position + all.face_.forward * 0.8f;
            public float Round => 1.5f;
            public bool There => all.state == State.Fights && all.mode == Mode.Rears && health > 0f;
            public void Hit(float power, Vector3 from, Weapon with) { if (There && (health -= power) <= 0f) all.Stumble(); else all.blink = 1f; }
            public bool Catch(float secs) => false;
            public void Push(Vector3 by) { }
        }
        /// One of its little ones.
        public class Young : ITarget
        {
            public Spider all;
            public Transform t;
            public Vector3 at, way;
            public float age, health, rest;
            public bool on;
            public Vector3 Middle => at + Vector3.up * 0.55f;
            public float Round => 0.75f;
            public bool There => on && health > 0f && age > 0.25f;
            public void Hit(float power, Vector3 from, Weapon with) { if (There && (health -= power) <= 0f) all.Burnt(this); }
            public bool Catch(float secs) => false;
            public void Push(Vector3 by) { at += Flat(by) * 0.3f; }
        }
        class Web { public Vector3 at; public float age, turn; }

        public const int Knee = 7;
        public const float WebLives = 10f, WebWide = 2.7f, Slows = 0.6f, YoungLives = 15f;
        public readonly List<Leg> legs = new List<Leg>();
        public readonly List<Young> young = new List<Young>();
        public Eyes eyes;
        readonly List<Web> webs = new List<Web>();
        readonly List<Transform> ribs = new List<Transform>(), jaws = new List<Transform>();
        Transform body, face_, core;
        public Mode mode;
        /// Where it is over the ground, how high, where it looks, how it leans (forward, and to its side); how long it has been doing what it does.
        public Vector3 pos;
        float high, yaw, lean, tilt, doing, blink, jaw, drop, circle = 1f, lastWeb;
        Vector3 going, shadow, laneFrom, laneTo, was;
        int kills;

        int Whole { get { int n = 0; foreach (var l in legs) if (l.Lives) n++; return n; } }
        /// It falls when so many knees are burnt.
        public override int Left => Mathf.Max(0, Many[round] - (Legs - Whole));
        public override bool Seen => body.gameObject.activeInHierarchy && legs.Count(l => l.Lives && l.look.r.enabled) == Legs && ribs.All(r => r.gameObject.activeInHierarchy);
        public override float Tall { get { float y = body.position.y + 2.6f; foreach (var l in legs) foreach (var p in l.at) y = Mathf.Max(y, p.y); return y - x.site.land.Height(pos.x, pos.z); } }
        public override string Way() => state == State.Rises ? "" : state == State.Open || state == State.Sinks ? "Its cage is open. <b>Burn the heart!</b>" : state == State.Shuts && Left == 0 ? ""
            : mode == Mode.Rears ? "It is about to charge! <b>Shoot its eyes, or step aside.</b>" : mode == Mode.Flies ? "It is above you! <b>Get out of its shadow.</b>" : $"Burn the bulbs at its knees: {Left} left.";
        public override void Reach_(List<ITarget> to) { to.AddRange(legs); to.AddRange(young); if (eyes != null) to.Add(eyes); }
        protected override bool Busy => mode != Mode.Walks;
        public override Vector3 Spot => state == State.Sleeps ? C : pos;

        // ---------- Getting ready ----------

        protected override void Build(System.Action<System.Action> later, Material bends, Material stiff)
        {
            later(() => { var m = SmotherShapes.SpiderLeg(1); for (int i = 0; i < Legs; i += 2) legs.Add(new Leg { all = this, slot = i, look = Bend("leg", m, bends) }); });
            later(() => { var m = SmotherShapes.SpiderLeg(2); for (int i = 1; i < Legs; i += 2) legs.Add(new Leg { all = this, slot = i, look = Bend("leg", m, bends) }); legs.Sort((a, b) => a.slot.CompareTo(b.slot)); });
            later(() =>
            {
                body = Stiff("body", SmotherShapes.SpiderBody(), stiff, transform);
                face_ = Stiff("face", SmotherShapes.SpiderFace(), stiff, body);
                face_.localPosition = new Vector3(0f, -0.75f, 2.1f);
                core = Stiff("its heart", SmotherShapes.Core(), stiff, body);
                body.gameObject.SetActive(false);
                eyes = new Eyes { all = this };
            });
            later(() => { var m = SmotherShapes.SpiderRib(); for (int i = 0; i < Ribs; i++) ribs.Add(Stiff("rib", m, stiff, body)); var j = SmotherShapes.SpiderJaw(); for (int i = 0; i < 2; i++) jaws.Add(Stiff("jaw", j, stiff, face_)); });
            later(() => { var m = SmotherShapes.LittleSpider(); for (int i = 0; i < 12; i++) { var t = Stiff("little spider", m, stiff, transform); t.gameObject.SetActive(false); young.Add(new Young { all = this, t = t }); } });
        }

        // ---------- Where it is ----------

        Quaternion Turn => Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
        /// Left and right in turn, from the front to the back.
        static float Side(int slot) => slot % 2 == 0 ? 1f : -1f;
        static float Angle_(int slot) => new[] { 34f, 70f, 108f, 146f }[slot / 2] * Mathf.Deg2Rad;
        Vector3 Hip(int slot) { float a = Angle_(slot); return body.position + body.rotation * new Vector3(Side(slot) * Mathf.Sin(a) * 1.75f, -0.35f, Mathf.Cos(a) * 1.75f); }
        /// Where a foot stands when it stands well.
        Vector3 Home(int slot, float wide = 1f) { float a = Angle_(slot); return OnGround(pos + Turn * new Vector3(Side(slot) * Mathf.Sin(a), 0f, Mathf.Cos(a)) * Ring * wide); }
        /// Folded up under it, as a spider hangs.
        Vector3 Folded(int slot, float spread) { float a = Angle_(slot); return body.position + body.rotation * new Vector3(Side(slot) * Mathf.Sin(a) * Mathf.Lerp(0.9f, 5.6f, spread), Mathf.Lerp(-3.4f, -3.9f, spread), Mathf.Cos(a) * Mathf.Lerp(0.9f, 5.6f, spread)); }
        void Be(Mode m) { (mode, doing) = (m, 0f); }

        // ---------- The opening scene ----------

        const float Seen_ = 1.0f, Comes = 2.7f, Hangs = 5.1f, Snaps = 6.25f, Crashes = 6.62f, Up_ = 21f;
        Vector3 low, near;
        float round_;
        protected override void Rises()
        {
            low = From(13f, 1.3f, 10f);
            near = From(17f, 2.4f, -25f);
            pos = C;
            yaw = Angle(x.Feet);
            high = Up_;
            Be(Mode.Hangs);
            foreach (var l in legs) { (l.health, l.w, l.hit) = (KneeTough, 1f, 0f); l.Go(Does.Stands); }
        }
        protected override void Play(float t, float dt)
        {
            float shake = 0f, foot = x.site.land.Height(C.x, C.z);
            var over = new Vector3(C.x, foot, C.z);
            grown = t > Comes ? 1f : 0f;
            // The thread it hangs on, up into the dark.
            if (t < Snaps + 0.25f)
            {
                float gone = Mathf.Clamp01((t - Snaps) / 0.25f);
                x.glow.Beam(over + Vector3.up * Mathf.Lerp(high + 2f, 60f, gone), over + Vector3.up * 70f, 0.12f, new Color(0.85f, 0.88f, 1f) * 0.9f);
                float run = Mathf.Repeat(t * 0.7f, 1f);
                x.glow.Orb(over + Vector3.up * Mathf.Lerp(70f, high + 2f, run), 0.5f, new Color(0.85f, 0.88f, 1f) * (0.8f * (1f - gone)));
            }
            // Eyes open up there, pair by pair.
            if (t < Comes + 1f)
                for (int i = 0; i < 4; i++)
                {
                    float when = Seen_ + i * 0.34f;
                    if (At(when, dt)) x.game.sounds.Once("Felt", 0.35f + 0.12f * i, 0f);
                    float k = Mathf.Clamp01((t - when) * 5f) * (Mathf.Repeat(t * 0.9f + i * 0.13f, 1.7f) < 0.08f ? 0.1f : 1f) * Mathf.Clamp01(Comes + 1f - t);
                    var right = Vector3.Cross(Vector3.up, Way(yaw));
                    for (int s = -1; s <= 1; s += 2) x.glow.Orb(over + Vector3.up * (high - 0.6f + 0.5f * (i % 2)) + Way(yaw) * 2.4f + right * s * (0.45f + 0.5f * i), 1.3f - 0.18f * i, new Color(1f, 0.5f, 0.5f) * k);
                }
            if (t < Snaps)
            {
                // Down on its thread, turning slowly.
                float k = Mathf.SmoothStep(0f, 1f, (t - Comes) / (Hangs - Comes));
                high = Mathf.Lerp(Up_, 8.2f, k) + 0.12f * Mathf.Sin(t * 5f) * k;
                yaw = Angle(x.Feet) + 6.2832f * (1f - Mathf.SmoothStep(0f, 1f, (t - Comes) / 3f));
                drop = Mathf.Clamp01((t - Hangs) / 0.9f);
                if (At(Hangs + 0.05f, dt) || At(Hangs + 0.35f, dt) || At(Hangs + 0.65f, dt)) x.game.sounds.Once("Felt", 0.6f, 0f);
            }
            else if (mode == Mode.Hangs) { Be(Mode.Drops); x.game.sounds.Once("Net"); }
            if (mode == Mode.Drops)
            {
                float k = Mathf.Clamp01((t - Snaps) / (Crashes - Snaps));
                high = Mathf.Lerp(8.2f, 2.2f, k * k);
                if (k >= 1f)
                {
                    Be(Mode.Lands);
                    foreach (var l in legs) l.foot = Home(l.slot);
                    x.game.sounds.Once("Burst");
                    x.game.sounds.Once("Drum");
                    for (int i = 0; i < 2; i++) x.look.puffs.Burst(over + Vector3.up * (0.8f + i), 5f + i, 60, 14f, 2.2f, 2.2f, i == 0 ? Earth(0.6f) : Smoke);
                    x.sparks.Glint(over + Vector3.up * 2f, 8f, Rose);
                }
            }
            if (t > Crashes)
            {
                float s = t - Crashes;
                shake = 1.4f * Mathf.Exp(-3f * s);
                high = Mathf.Lerp(high, Stands, 1f - Mathf.Exp(-3.5f * dt));
                float ring = s * 15f;
                if (ring < 24f) Round_(over, ring, 1f, 1f - ring / 24f);
                // It rears up, and shows its jaws.
                lean = Mathf.Lerp(lean, t > 7.2f && t < 8.9f ? -24f : 0f, 1f - Mathf.Exp(-5f * dt));
                if (At(7.3f, dt)) { roar = 1.6f; x.game.sounds.Once("Warden"); }
                if (t > 7.3f && t < 8.8f) shake = Mathf.Max(shake, 0.5f);
            }
            if (t < Comes) Look(low, Vector3.Lerp(over + Vector3.up * 2f, over + Vector3.up * high, Mathf.SmoothStep(0f, 1f, t / 1.7f)), t < 0.1f ? 60f : 5f, dt);
            else if (t < Crashes) Look(low, over + Vector3.up * (high - 0.5f), 6f, dt);
            else if (t < 9.7f)
            {
                // Round it, near the ground.
                round_ += dt * 0.62f;
                var from = C + Quaternion.Euler(0f, round_ * Mathf.Rad2Deg, 0f) * Flat(near - C) * 0.86f;
                from.y = x.site.land.Height(from.x, from.z) + 2f;
                Look(from, over + Vector3.up * 4.6f, 3.4f, dt);
            }
            else Behind(Mathf.Clamp01((t - 9.7f) / 1.4f), dt);
            Eye(shake);
        }
        protected override void Ready()
        {
            (pos, high, lean, tilt, drop) = (C, Stands, 0f, 0f, 1f);
            foreach (var l in legs) { (l.health, l.w) = (KneeTough, 1f); l.foot = Home(l.slot); l.Go(Does.Stands); }
            Be(Mode.Walks);
        }
        protected override void Tell(int stage) => x.game.hud.events.Add(stage == 0 ? "<b>Stage 1: the hunter in its web.</b> Burn the bulbs at its knees: four of them, and it falls." : "<b>Stage 2: the hunger.</b> It is quicker now. Six knees this time.", 9f, true);

        // ---------- What happens to it ----------

        void Struck(Leg l, float power)
        {
            // (While it lies there, or its leg sticks in the ground, it can't draw back from the heat.)
            l.health -= power * (mode == Mode.Stumbles || l.does == Does.Sticks ? 2f : 1f);
            l.hit = 1f;
            if (l.health > 0f) return;
            l.Go(Does.Breaks);
            Leave(l.Middle, 0.16f);
            x.game.sounds.Once("Felt");
            x.look.puffs.Burst(l.Middle, 1.2f, 32, 4f, 1.3f, 1.2f, Smoke);
            int left = Left;
            if (left == 0) { Sink("Too many of its legs are burnt. <b>It falls down, and its cage opens!</b>"); return; }
            Once('u', $"A leg withers. {left} more, and it falls.");
        }
        void Stumble()
        {
            Be(Mode.Stumbles);
            next = 1f;
            x.game.sounds.Once("Drum");
            x.visit.cam.Shake(0.8f);
            x.look.puffs.Burst(pos + Vector3.up, 3f, 40, 7f, 1.4f, 1.5f, Earth(0.5f));
            x.game.hud.events.Add("It stumbles! <b>Now burn its knees.</b>", 5f);
        }
        protected override void Mend(bool whole)
        {
            int want = whole ? Legs : Legs - Many[round] + 2;
            foreach (var l in legs)
            {
                if (Whole >= want) break;
                if (l.Lives) continue;
                (l.health, l.w, l.hit) = (KneeTough, 0f, 0f);
                l.foot = Home(l.slot);
                l.Go(Does.Grows);
            }
            if (state != State.Rises) Be(Mode.Walks);
        }
        protected override void Sinks()
        {
            webs.Clear();
            foreach (var l in legs) if (l.Lives) l.Go(Does.Stands);
            Be(Mode.Lies);
            yaw = Mathf.Atan2(x.Feet.x - pos.x, x.Feet.z - pos.z);
        }
        protected override void Falls() { foreach (var l in legs) if (l.Lives) l.Go(Does.Stands); Be(Mode.Lies); }
        public override void Tidy()
        {
            base.Tidy();
            webs.Clear();
            foreach (var y in young) if (y.on) { y.on = false; y.t.gameObject.SetActive(false); x.look.puffs.Burst(y.Middle, 0.5f, 8, 2f, 0.8f, 0.7f, Smoke); }
            foreach (var l in legs) if (l.Lives && l.does != Does.Grows) l.Go(Does.Stands);
            if (state == State.Fights && mode != Mode.Walks) { if (high > Stands + 1f) foreach (var l in legs) l.foot = Home(l.slot); high = Mathf.Min(high, Stands); Be(Mode.Walks); }
        }
        void Burnt(Young y)
        {
            y.on = false;
            y.t.gameObject.SetActive(false);
            x.look.puffs.Burst(y.Middle, 0.6f, 14, 3f, 0.9f, 0.8f, Smoke);
            if (++kills % 4 == 0) Leave(y.at, 0.08f);
        }

        // ---------- What it does to you ----------

        public const float RaisesFor = 0.95f, SticksFor = 1.9f, CrouchesFor = 0.85f, FliesFor = 2f, RearsFor = 1.7f, DashSpeed = 19f, DashWide = 2.5f, StumblesFor = 4.8f;

        public override void Do(char what, Vector3 you)
        {
            switch (what)
            {
                case 'D': for (int i = 0; i < 3; i++) After(i * 0.6f, () => { if (mode == Mode.Walks) Stab(x.Feet); }); Once('D', "It stabs three times: <b>keep moving</b>."); break;
                case 'W': Spin(you); break;
                case 'E': Lay(); break;
                case 'J':
                    if (mode != Mode.Walks) break;
                    Be(Mode.Crouches);
                    foreach (var l in legs) if (l.Lives) l.Go(Does.Stands);
                    Once('J', "It leaps! <b>Get out of its shadow</b>, and jump over the wave.");
                    break;
                case 'C':
                {
                    if (mode != Mode.Walks) break;
                    Be(Mode.Rears);
                    foreach (var l in legs) if (l.Lives) l.Go(Does.Stands);
                    eyes.health = EyesTough;
                    Lane(you);
                    x.game.sounds.Once("Seeker");
                    Once('C', "It is about to charge: <b>step off the lane</b>, or shoot its glowing <b>eyes</b> until it stumbles.");
                    break;
                }
                default: Stab(you); break;
            }
        }
        void Lane(Vector3 you)
        {
            var d = Flat(you - pos).normalized;
            // (Past you, but never out of its hunting ground.)
            float far = Flat(you - pos).magnitude + 6f;
            var to = pos + d * far;
            if (Flat(to - C).magnitude > Roams + 10f) to = C + Vector3.ClampMagnitude(Flat(to - C), Roams + 10f);
            (laneFrom, laneTo) = (OnGround(pos), OnGround(to));
        }
        void Stab(Vector3 you)
        {
            // One of its front legs, or whichever is nearest.
            var l = legs.Where(o => o.Free).OrderBy(o => Flat(Home(o.slot) - you).sqrMagnitude).FirstOrDefault();
            if (l == null) return;
            l.to = Within(l, you);
            l.from = l.foot;
            l.Go(Does.Raises);
            Once('S', "A ring glows where a leg will stab: <b>leave it</b>. Then it sticks there, and its knee burns twice as well.");
        }
        Vector3 Within(Leg l, Vector3 p) { var h = Flat(Hip(l.slot)); return OnGround(h + Vector3.ClampMagnitude(Flat(p) - h, 10.5f)); }
        void Spin(Vector3 you)
        {
            int many = 3 + round;
            for (int i = 0; i < many; i++)
            {
                var to = i == 0 ? you : you + Way(i * 6.2832f / (many - 1f) + R(-0.4f, 0.4f)) * R(4.2f, 7f);
                Fling(face_.position + face_.forward, to, 1.1f + 0.14f * i, new Color(0.8f, 0.84f, 1f), at =>
                {
                    x.look.puffs.Burst(at, 0.8f, 10, 4f, 0.8f, 0.8f, new Color(0.8f, 0.8f, 0.9f, 0.5f));
                    if (Flat(x.Feet - at).magnitude < 1.6f && Air(x.Feet) < 1.4f) Hurt(0.08f, at, "Web");
                    webs.Add(new Web { at = at, turn = R(0f, 6.28f) });
                    if (webs.Count > 7) webs.RemoveAt(0);
                });
            }
            jaw = 1.3f;
            x.game.sounds.Once("Net");
            Once('W', "It spits webs. <b>In a web you are slow</b>: walk round them, or jump.");
        }
        void Lay()
        {
            int many = 4 + round * 2, n = 0;
            foreach (var y in young)
            {
                if (y.on || n >= many) continue;
                float a = n++ * 6.2832f / many;
                (y.on, y.at, y.way, y.age, y.health, y.rest) = (true, OnGround(pos + Way(a) * 1.6f), Way(a), 0f, 0.8f, 0.6f);
            }
            x.game.sounds.Once("Felt");
            x.look.puffs.Burst(pos + Vector3.up * 1.5f, 1.5f, 22, 4f, 1f, 1f, Smoke);
            Once('E', "Little ones run at you: <b>one short shot</b> is enough for each.");
        }

        // ---------- Every moment ----------

        protected override void StepSelf(float dt, Vector3 you, bool fights)
        {
            doing += dt;
            blink = Mathf.Max(0f, blink - dt * 4f);
            jaw = Mathf.Max(0f, jaw - dt * 1.5f);
            if (!Scene) Walk(dt, you, fights);
            Place(dt);
            foreach (var l in legs) StepLeg(l, dt, you);
            StepYoung(dt, you);
            StepWebs(dt, you);
            Shine(body.position + Vector3.up * 1f, 14f);
        }

        void Walk(float dt, Vector3 you, bool fights)
        {
            var o = Flat(you - pos);
            float far = o.magnitude, wantHigh = Stands + 0.2f * Mathf.Sin(all_ * 1.6f), wantLean = 0f, wantTilt = 0f, turns = 1.5f;
            // Where legs are missing it hangs down.
            foreach (var l in legs) if (!l.Lives) { float a = Angle_(l.slot); wantTilt -= Side(l.slot) * Mathf.Sin(a) * 4.5f; wantLean += Mathf.Cos(a) * 4f; }
            var go = Vector3.zero;
            switch (mode)
            {
                case Mode.Walks:
                {
                    if (!fights) { go = Flat(C - pos) * 0.4f; break; }
                    // Round you, and now and then the other way.
                    if (Mathf.Repeat(all_, 6.3f) < dt && dice.Next(2) == 0) circle = -circle;
                    var d = o.normalized;
                    go = d * Mathf.Clamp((far - 10f) * 0.8f, -1f, 1f) + new Vector3(d.z, 0f, -d.x) * (circle * 0.75f);
                    if (Flat(pos - C).magnitude > Roams - 2f) { go += Flat(C - pos).normalized * 1.2f; if (Vector3.Dot(new Vector3(d.z, 0f, -d.x) * circle, C - pos) < 0f && Mathf.Repeat(all_, 1f) < dt) circle = -circle; }
                    go = Vector3.ClampMagnitude(go, 1f) * (3.4f + 0.9f * round);
                    // (While a leg is up or sticks, it stands still.)
                    if (legs.Exists(l => l.does == Does.Raises || l.does == Does.Stabs || l.does == Does.Sticks)) (go, turns) = (Vector3.zero, 0.5f);
                    break;
                }
                case Mode.Crouches:
                    wantHigh = 2.4f;
                    if (doing > CrouchesFor)
                    {
                        Be(Mode.Flies);
                        shadow = OnGround(you);
                        x.game.sounds.Once("Drum", 0.8f, 0f);
                        x.visit.cam.Shake(0.6f);
                        x.look.puffs.Burst(pos + Vector3.up * 0.5f, 3.4f, 40, 8f, 1.4f, 1.5f, Earth(0.55f));
                        was = pos;
                    }
                    break;
                case Mode.Flies:
                {
                    // (Its shadow follows you until shortly before it comes down.)
                    float k = Mathf.Clamp01(doing / FliesFor);
                    if (doing < FliesFor - 0.85f) shadow = OnGround(C + Vector3.ClampMagnitude(Flat(Vector3.Lerp(shadow, you, 1f - Mathf.Exp(-6f * dt)) - C), Roams + 9f));
                    pos = Vector3.Lerp(was, shadow, Mathf.SmoothStep(0f, 1f, k * 1.35f));
                    high = 2.4f + 25f * Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.85f));
                    x.glow.Patch(x.site, shadow, 3.6f, Rose * (0.3f + 0.7f * k));
                    Round_(shadow, Mathf.Lerp(7.5f, 3.6f, k), 0.4f, 0.7f + 0.8f * k);
                    if (k < 1f) break;
                    Be(Mode.Lands);
                    foreach (var l in legs) l.foot = Home(l.slot);
                    x.game.sounds.Once("Burst", 0.8f);
                    x.visit.cam.Shake(1f);
                    for (int i = 0; i < 2; i++) x.look.puffs.Burst(OnGround(pos) + Vector3.up * 0.6f, 4f, 44, 11f, 1.8f, 1.8f, i == 0 ? Earth(0.6f) : Smoke);
                    if (Flat(you - pos).magnitude < 3.4f) Hurt(0.26f, pos, "Leap");
                    waves.Add(new Wave { at = OnGround(pos), most = 15f, much = 0.12f });
                    break;
                }
                case Mode.Lands: wantHigh = 2.6f; if (doing > 0.8f) Be(Mode.Rests); break;
                case Mode.Rears:
                {
                    if (doing < 0.8f) Lane(you);
                    float k = Mathf.Clamp01(doing / RearsFor);
                    (wantLean, wantHigh, turns) = (-26f, Stands + 0.8f, 6f);
                    x.glow.Lying(x.site, q => Vector3.Lerp(laneFrom, laneTo, q), 30, DashWide, Rose * (0.2f + 0.7f * k));
                    x.glow.Orb(eyes.Middle, 3f + 0.8f * Mathf.Sin(all_ * 14f), Rose * (0.9f + blink));
                    if (doing > RearsFor) { Be(Mode.Dashes); x.game.sounds.Once("Warden", 0.9f); }
                    break;
                }
                case Mode.Dashes:
                {
                    var d = Flat(laneTo - pos);
                    (wantLean, wantHigh, turns) = (12f, 3.5f, 0f);
                    pos += d.normalized * Mathf.Min(d.magnitude, DashSpeed * dt);
                    x.glow.Lying(x.site, q => Vector3.Lerp(pos, laneTo, q), 20, DashWide, Rose * 0.8f);
                    if (Mathf.Repeat(doing, 0.05f) < dt) x.look.puffs.Burst(OnGround(pos), 2f, 8, 5f, 1f, 1.2f, Earth(0.5f));
                    x.visit.cam.Shake(0.3f);
                    if (far < DashWide && Air(you) < 3f) { Hurt(0.22f, pos, "Charge"); }
                    if (d.magnitude < 0.5f || doing > 2.5f) Be(Mode.Rests);
                    break;
                }
                case Mode.Rests: wantHigh = 3.6f; if (doing > 1.3f) Be(Mode.Walks); break;
                case Mode.Stumbles: (wantHigh, wantTilt, turns) = (1.9f + 0.1f * Mathf.Sin(all_ * 9f), 12f, 0f); if (doing > StumblesFor) Be(Mode.Walks); break;
                case Mode.Lies: (wantHigh, wantTilt, turns) = (state == State.Dies ? 1.5f : 2f, state == State.Dies ? 26f : 0f, state == State.Dies ? 0f : 1.2f); wantLean = 0f; break;
            }
            going = Vector3.Lerp(going, go, 1f - Mathf.Exp(-4f * dt));
            var next_ = pos + going * dt;
            // (After a leap or a charge it may be farther out: then only back.)
            float out_ = Flat(next_ - C).magnitude;
            if ((out_ < Roams + 5f || out_ < Flat(pos - C).magnitude) && x.site.land.Depth(next_.x, next_.z) < 0.6f) pos = next_;
            if (far > 1.5f) yaw += Mathf.Clamp(Turned(yaw, Mathf.Atan2(o.x, o.z)), -1f, 1f) * Mathf.Min(1f, dt * turns);
            float quick = 1f - Mathf.Exp(-(mode == Mode.Rears || mode == Mode.Lies || mode == Mode.Stumbles ? 7f : 4f) * dt);
            if (mode != Mode.Flies) high = Mathf.Lerp(high, wantHigh, quick);
            (lean, tilt) = (Mathf.Lerp(lean, mode == Mode.Flies ? 0f : wantLean, quick), Mathf.Lerp(tilt, mode == Mode.Flies ? 0f : wantTilt, quick));
        }

        /// Its body, its ribs, its face and the heart in it.
        void Place(float dt)
        {
            bool shows = (state != State.Rises || clock > Seen_) && thin > 0.03f;
            if (body.gameObject.activeSelf != shows) body.gameObject.SetActive(shows);
            float ground = x.site.land.Height(pos.x, pos.z);
            pos.y = ground;
            // (Never into a slope.)
            for (int i = 0; i < 4; i++) { var q = pos + Way(i * 1.5708f) * 2.2f; ground = Mathf.Max(ground, x.site.land.Height(q.x, q.z) - 0.6f); }
            var shiver = roar > 0f ? new Vector3(Mathf.Sin(all_ * 43f), Mathf.Sin(all_ * 51f), Mathf.Cos(all_ * 39f)) * 0.1f : Vector3.zero;
            body.SetPositionAndRotation(new Vector3(pos.x, ground + high, pos.z) + shiver, Turn * Quaternion.Euler(lean, 0f, tilt));
            body.localScale = Vector3.one * Mathf.Max(0.02f, thin);
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(all_ * 3.1f), 5f), gape = Mathf.SmoothStep(0f, 1f, open), trembles = knot.hit > 0f ? 3f * knot.hit * Mathf.Sin(all_ * 47f) : 0f;
            for (int i = 0; i < ribs.Count; i++)
            {
                var t = Quaternion.AngleAxis((i + 0.5f) * 360f / Ribs, Vector3.up);
                ribs[i].localPosition = t * new Vector3(0f, -1.55f, 0.55f);
                ribs[i].localRotation = t * Quaternion.AngleAxis(gape * (i % 2 == 0 ? 62f : 74f) + 1.5f * Mathf.Sin(all_ * 1.7f + i) + trembles, Vector3.right);
            }
            float bites = Mathf.Max(jaw, roar > 0f || mode == Mode.Rears ? 1f + 0.25f * Mathf.Sin(all_ * 23f) : 0.25f + 0.2f * Mathf.Sin(all_ * 2.1f));
            for (int i = 0; i < 2; i++) { float s = i == 0 ? 1f : -1f; jaws[i].localPosition = new Vector3(0.5f * s, -0.45f, 0.75f); jaws[i].localRotation = Quaternion.Euler(-12f, 0f, 0f) * Quaternion.AngleAxis(s * 24f * bites, Vector3.forward); jaws[i].localScale = new Vector3(s, 1f, 1f); }
            float lives = state == State.Dies ? Mathf.Clamp01(1f - (clock - 0.8f) / 1.4f) : 1f;
            core.localPosition = Vector3.up * Mathf.Lerp(0.05f, 0.9f, gape);
            core.localScale = Vector3.one * Mathf.Max(0.02f, lives * (1f + 0.09f * pulse) * Mathf.Lerp(0.85f, 1.05f, Health));
            knot.head = core.position;
            if (shows)
            {
                x.glow.Haze(core.position, (3f + 0.8f * pulse) * (1f + 0.6f * open), new Color(1f, 0.16f, 0.2f) * (lives * thin * (0.6f + 0.1f * open + 0.3f * pulse)));
                if (knot.hit > 0f && state != State.Dies) x.glow.Orb(core.position, 2.8f, new Color(1f, 0.5f, 0.3f) * 0.6f * knot.hit);
                x.glow.Haze(face_.position + face_.forward * 1.1f, 1.7f, new Color(1f, 0.75f, 0.72f) * (0.4f * thin * lives));
            }
            // It crushed the nest it hung over: nothing of it is left.
            if (knot.t == null) return;
            bool nest = state == State.Sleeps || state == State.Rises && clock < Crashes + 0.1f;
            if (knot.t.gameObject.activeSelf != nest) knot.t.gameObject.SetActive(nest);
            if (!nest) return;
            float g = 1f - Mathf.Clamp01((clock - Crashes) * 10f);
            knot.t.position = C;
            knot.t.localScale = new Vector3(knot.size * Mathf.Lerp(1.15f, 1f, g), knot.size * Mathf.Lerp(0.12f, 0.8f, g), knot.size * Mathf.Lerp(1.15f, 1f, g));
        }

        void StepLeg(Leg l, float dt, Vector3 you)
        {
            if (l.does == Does.Gone || !body.gameObject.activeSelf) { l.look.Show(false); return; }
            l.clock += dt;
            l.hit = Mathf.Max(0f, l.hit - dt * 3f);
            bool air = mode == Mode.Hangs || mode == Mode.Drops || mode == Mode.Flies;
            var home = Home(l.slot, mode == Mode.Lies || mode == Mode.Stumbles ? 1.12f : mode == Mode.Crouches ? 0.9f : 1f);
            float stretch = 0f;
            switch (l.does)
            {
                case Does.Grows: l.w = Mathf.Clamp01(l.clock / 0.9f); l.foot = Vector3.Lerp(l.foot, home, 1f - Mathf.Exp(-6f * dt)); if (l.w >= 1f) l.Go(Does.Stands); break;
                case Does.Stands:
                {
                    if (air) break;
                    // A step when it stands badly, but never two neighbors at once.
                    float off = Flat(l.foot - home).magnitude, most = mode == Mode.Dashes ? 1.4f : 1.9f;
                    bool other = false;
                    foreach (var o in legs) if (o != l && o.does == Does.Steps && (o.slot / 2 + o.slot % 2) % 2 != (l.slot / 2 + l.slot % 2) % 2) other = true;
                    if (off > most && (!other || off > 4.5f)) { (l.from, l.to) = (l.foot, home + going * 0.25f); l.Go(Does.Steps); }
                    break;
                }
                case Does.Steps:
                {
                    if (air) { l.Go(Does.Stands); break; }
                    float takes = mode == Mode.Dashes ? 0.1f : 0.26f, k = Mathf.Clamp01(l.clock / takes);
                    l.to = OnGround(Vector3.Lerp(l.to, home + going * 0.2f, 0.3f));
                    l.foot = Vector3.Lerp(l.from, l.to, k) + Vector3.up * 1.3f * Mathf.Sin(k * Mathf.PI);
                    if (k < 1f) break;
                    l.Go(Does.Stands);
                    if (Scene || dice.Next(3) == 0) x.look.puffs.Burst(l.to, 0.5f, 3, 2f, 0.6f, 0.6f, Earth(0.4f));
                    break;
                }
                case Does.Raises:
                {
                    if (l.clock < 0.55f) l.to = Within(l, Vector3.Lerp(l.to, you, 1f - Mathf.Exp(-9f * dt)));
                    float k = Mathf.Clamp01(l.clock / RaisesFor);
                    x.glow.Patch(x.site, l.to, 1.6f, Rose * (0.3f + 0.7f * k));
                    Round_(l.to, Mathf.Lerp(2.9f, 1.6f, k), 0.25f, 0.7f + 0.7f * k);
                    var up = Vector3.Lerp(Hip(l.slot), l.to, 0.7f) + Vector3.up * 5.5f;
                    l.foot = Vector3.Lerp(l.foot, up, 1f - Mathf.Exp(-7f * dt));
                    stretch = 2f * k;
                    if (l.clock > RaisesFor) { l.from = l.foot; l.Go(Does.Stabs); }
                    break;
                }
                case Does.Stabs:
                {
                    float k = Mathf.Clamp01(l.clock / 0.13f);
                    l.foot = Vector3.Lerp(l.from, l.to - Vector3.up * 0.4f, k * k);
                    stretch = 2f * (1f - k);
                    if (k < 1f) break;
                    l.Go(Does.Sticks);
                    x.game.sounds.Once("Drum", 0.5f, 0.03f);
                    x.visit.cam.Shake(0.4f);
                    x.look.puffs.Burst(l.to, 1f, 16, 5f, 0.9f, 1f, Earth(0.5f));
                    if (Flat(you - l.to).magnitude < 1.6f && Air(you) < 2.2f) Hurt(0.17f, pos, "Stab");
                    break;
                }
                case Does.Sticks: l.foot = l.to - Vector3.up * 0.4f; if (l.clock > SticksFor) l.Go(Does.Stands); break;
                case Does.Breaks:
                    l.w = Mathf.MoveTowards(l.w, 0f, dt * 0.8f);
                    l.foot = Vector3.Lerp(l.foot, OnGround(pos + Turn * new Vector3(Side(l.slot) * 4f, 0f, Mathf.Cos(Angle_(l.slot)) * 4f)), 1f - Mathf.Exp(-3f * dt));
                    if (l.w <= 0.01f) { l.Go(Does.Gone); l.look.Show(false); return; }
                    break;
            }
            if (air)
            {
                // Folded up under it; in the opening scene they unfold one after the other.
                float spread = mode == Mode.Flies ? 0.75f : mode == Mode.Drops ? 1f : Mathf.SmoothStep(0f, 1f, drop * 2.2f - l.slot * 0.16f);
                l.foot = Vector3.Lerp(l.foot, Folded(l.slot, spread), Scene && clock < Comes + 0.2f ? 1f : 1f - Mathf.Exp(-14f * dt));
                // (Always hanging from it, however fast it goes.)
                l.foot = body.position + Vector3.ClampMagnitude(l.foot - body.position, 8f);
            }
            // From its hip up to its knee, and down to its foot.
            Vector3 hip = Hip(l.slot), foot = l.foot, d = Flat(foot - hip);
            float len = d.magnitude, bow = Mathf.Clamp(10.5f - (foot - hip).magnitude * 0.55f, 3f, 7f) * (mode == Mode.Lies && state == State.Dies ? 0.5f : 1f) + stretch;
            var outside = d.sqrMagnitude > 0.05f ? d.normalized : Turn * new Vector3(Side(l.slot), 0f, 0f);
            Vector3 p1 = hip + outside * (len * 0.28f + 0.8f) + Vector3.up * bow * 0.95f, p2 = foot - outside * (len * 0.02f - 0.4f) + Vector3.up * (bow * 0.9f + Mathf.Max(0f, hip.y - foot.y) * 0.5f);
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f), u = 1f - t;
                var p = u * u * u * hip + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * foot;
                if (!air && t < 0.95f) p.y = Mathf.Max(p.y, x.site.land.Height(p.x, p.z) + 0.25f * l.w);
                l.at[i] = p;
            }
            l.look.Show(thin > 0.03f);
            float thick = l.w * thin * (1f + 0.12f * l.hit), whole = Mathf.Lerp(0.7f, 1f, l.health / KneeTough);
            l.look.Put(l.at, t => thick * (Mathf.Abs(t - Knee / 16f) < 0.1f ? whole : 1f), Vector3.Cross(Vector3.up, outside), pos);
            if (!l.There) return;
            bool easy = mode == Mode.Stumbles || l.does == Does.Sticks;
            float beat = 0.75f + 0.25f * Mathf.Sin(all_ * 6f + l.slot);
            x.glow.Orb(l.Middle, easy ? 2.2f * beat : 1.5f, Rose * (easy ? 0.85f * beat : 0.32f));
            if (l.hit > 0f) x.glow.Orb(l.Middle, 2.1f, new Color(1f, 0.5f, 0.3f) * 0.6f * l.hit);
        }

        void StepYoung(float dt, Vector3 you)
        {
            foreach (var y in young)
            {
                if (!y.on) continue;
                y.age += dt;
                y.rest -= dt;
                if (y.age > YoungLives) { Burnt(y); kills--; continue; }
                var o = Flat(you - y.at);
                var way = o.normalized;
                // (They don't run in one heap.)
                foreach (var z in young) if (z != y && z.on) { var g = Flat(y.at - z.at); if (g.sqrMagnitude < 2.2f && g.sqrMagnitude > 1e-4f) way += g.normalized * 0.7f; }
                y.way = Vector3.Slerp(y.way, way.normalized, 1f - Mathf.Exp(-5f * dt));
                bool sits = y.rest > 0f;
                if (!sits) y.at += y.way * ((3.5f + 0.4f * round) * dt);
                y.at = OnGround(y.at);
                if (!sits && o.magnitude < 1.05f && Air(you) < 1.1f) { Hurt(0.07f, y.at, "Young"); y.rest = 1.3f; }
                float hop = sits ? 0f : Mathf.Abs(Mathf.Sin(all_ * 15f + y.t.GetSiblingIndex())), up = Mathf.Clamp01(y.age * 3f);
                y.t.gameObject.SetActive(true);
                y.t.SetPositionAndRotation(y.at + Vector3.up * 0.14f * hop, Quaternion.LookRotation(y.way.sqrMagnitude > 0.01f ? y.way : Vector3.forward) * Quaternion.Euler(0f, 0f, 7f * Mathf.Sin(all_ * 15f + y.t.GetSiblingIndex())));
                y.t.localScale = Vector3.one * Mathf.Max(0.01f, up);
                x.glow.Haze(y.Middle, 1.2f, Rose * 0.45f);
            }
        }

        void StepWebs(float dt, Vector3 you)
        {
            bool caught = false;
            var pale = new Color(0.8f, 0.84f, 1f);
            for (int i = webs.Count - 1; i >= 0; i--)
            {
                var w = webs[i];
                w.age += dt;
                if (w.age > WebLives) { webs.RemoveAt(i); continue; }
                float k = Mathf.Clamp01(w.age * 5f) * Mathf.Clamp01(WebLives - w.age), r = WebWide * Mathf.Clamp01(w.age * 6f);
                for (int s = 0; s < 4; s++) { var d = Way(w.turn + s * 0.7854f) * r * 1.08f; x.glow.Lying(x.site, q => w.at + d * (q * 2f - 1f), 8, 0.06f, pale * (0.85f * k)); }
                for (int c = 1; c <= 4; c++) { float at = r * c / 4f; x.glow.Lying(x.site, q => { float a = q * 8f, f = Mathf.Repeat(a, 1f); return w.at + Vector3.Lerp(Way(w.turn + Mathf.Floor(a) * 0.7854f), Way(w.turn + (Mathf.Floor(a) + 1f) * 0.7854f), f) * at * (1f - 0.28f * f * (1f - f)); }, 32, 0.05f, pale * (0.8f * k)); }
                caught |= Flat(you - w.at).magnitude < WebWide && Air(you) < 0.3f;
            }
            // Sticky: of each step only a part is left.
            var p = x.visit.player.transform;
            if (caught && x.CanAct && last != null) { var back = Flat(last.Value - p.position) * Slows; if (back.magnitude < 1f) p.position = OnGround(p.position + back); }
            last = x.CanAct ? p.position : (Vector3?)null;
            lastWeb = caught ? 1f : Mathf.Max(0f, lastWeb - dt);
        }
        Vector3? last;
        /// You are in a web. (For the checks.)
        public bool Caught => lastWeb >= 1f;

        protected override void More(Vector3 p, System.Action<Vector3, Vector3, float> off, ref bool jump)
        {
            foreach (var l in legs) if (l.does == Does.Raises || l.does == Does.Stabs) off(l.to, l.to - pos, 2.7f);
            foreach (var w in webs) off(w.at, w.at - C, WebWide + 0.8f);
            foreach (var y in young) if (y.on && y.rest <= 0f) off(y.at, y.way, 4f);
            if (mode == Mode.Flies || mode == Mode.Crouches && doing > 0.6f) off(mode == Mode.Flies ? shadow : p, p - C, 6f);
            if (mode == Mode.Rears || mode == Mode.Dashes) off(On_(Flat(laneFrom), Flat(laneTo), Flat(p)), laneTo - laneFrom, DashWide + 1.4f);
        }
    }

    public static partial class SmotherShapes
    {
        /// A leg: thick at the hip, a great bulb and a thorn at the knee, and a point for a foot.
        public static Mesh SpiderLeg(int number)
        {
            var w = new Works();
            var dice = new System.Random(number * 17);
            float Thick(float t) => Mathf.Lerp(0.62f, 0.12f, Mathf.Pow(t, 0.85f));
            Strand(w, t => Vector3.up * Tall * t, Thick, 5, 2.4f, 48, 7, number * 1.9f);
            for (int i = 0; i < 2; i++) { float a = i * 3.14f + number; Rope(w, t => new Vector3(Mathf.Cos(a - t * 17f), 0f, Mathf.Sin(a - t * 17f)) * Thick(t) * 1.25f + Vector3.up * Tall * t, t => 0.09f * (1f - 0.8f * t), 60, 5); }
            Dress(w, dice, t => Thick(t) * 1.1f, 30, 8, 8, 0.85f, 0.9f);
            // The knee: a bulb in a cage of vines, and a thorn that points away.
            float y = Spider.Knee;
            w.Lamps().Ball(Vector3.up * y, new Vector3(0.74f, 0.82f, 0.74f), 18, 13);
            for (int i = 0; i < 6; i++) { float a = i * 1.0472f; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var s = new Vector3(-d.z, 0f, d.x); Rope(w, t => d * (0.36f + 0.52f * Mathf.Sin(t * Mathf.PI)) + s * 0.4f * (t - 0.5f) + Vector3.up * (y - 1.25f + 2.5f * t), t => 0.12f + 0.03f * Mathf.Cos(t * 6.28f), 14, 5); }
            Rope(w, t => new Vector3(0f, y + 0.4f + 0.5f * t, -(0.5f + 2f * t)), t => 0.24f * (1f - t) + 0.01f, 8, 6);
            return w.Build("leg of vines");
        }
        /// What is under the cage: a bowl of wound vines, with tatters that hang from it.
        public static Mesh SpiderBody()
        {
            var w = new Works();
            var dice = new System.Random(33);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            Vector3 On(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            w.Felt().Ball(Vector3.down * 1.35f, new Vector3(1.75f, 0.62f, 1.75f), 22, 10);
            Shines(w, Throat).Ball(Vector3.down * 1.05f, new Vector3(1.45f, 0.4f, 1.45f), 20, 6);
            for (int i = 0; i < 5; i++) { float own = i * 1.2566f; Rope(w, t => { float a = t * 2f * Mathf.PI, b = a * 6f + own; return On(a, 1.75f + 0.26f * Mathf.Cos(b), -1f + 0.3f * Mathf.Sin(b)); }, t => 0.2f, 84, 7); }
            for (int i = 0; i < 16; i++)
            {
                float a = R(0f, 6.28f), r = R(0.3f, 1.6f), len = R(0.8f, 2f);
                var at = On(a, r, -1.7f);
                Rope(w, t => at + Vector3.down * len * t + new Vector3(Mathf.Sin(t * 6f + i), 0f, Mathf.Cos(t * 5f + i)) * 0.1f * t, t => 0.1f * (1f - t) + 0.012f, 9, 5);
                if (i % 3 == 0) Bulb(w, at + Vector3.down * len, Vector3.down, 0.14f, false);
            }
            for (int i = 0; i < 9; i++) { float a = i * 0.698f + R(-0.1f, 0.1f); Leaf(w, On(a, 1.8f, -1.2f), On(a, 1f, -0.5f), R(0.9f, 1.5f)); Curl(w, On(a + 0.3f, 1.8f, -1.1f), On(a + 0.3f, 1f, 0f), R(0.25f, 0.45f), 0.06f); }
            return w.Build("body of the spider");
        }
        /// One rib of its cage: two vines side by side, from its belly up over the heart, with a thorn on its back. (Away from the middle is z.)
        public static Mesh SpiderRib()
        {
            var w = new Works();
            for (int i = -1; i <= 1; i++)
            {
                float s = i;
                Rope(w, t => { float a = Mathf.Lerp(-1.05f, 1.48f, t); return new Vector3(s * 0.21f * Mathf.Cos(a * 0.9f), 1.55f + 1.95f * Mathf.Sin(a), Mathf.Cos(a) * 2.05f - 0.55f); }, t => (i == 0 ? 0.21f : 0.14f) * (1f - 0.55f * t), 24, 6);
            }
            for (int i = 0; i < 2; i++)
            {
                float a = 0.45f + i * 0.5f;
                Vector3 at = new Vector3(0f, 1.55f + 1.95f * Mathf.Sin(a), Mathf.Cos(a) * 2.05f - 0.55f), d = new Vector3(0f, Mathf.Sin(a) + 0.35f, Mathf.Cos(a)).normalized;
                float len = 1.5f - 0.35f * i;
                Rope(w, t => at + d * len * t, t => 0.17f * (1f - t) + 0.008f, 6, 6);
            }
            Bulb(w, new Vector3(0.2f, 1.5f, 1.55f), new Vector3(0.5f, 0.1f, 0.9f).normalized, 0.15f, false);
            return w.Build("rib of the spider");
        }
        /// Its face: a black ball with seven pale eyes of different sizes.
        public static Mesh SpiderFace()
        {
            var w = new Works();
            var dice = new System.Random(8);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            w.Felt().Ball(Vector3.zero, new Vector3(1.15f, 0.85f, 1f), 20, 12);
            for (int i = 0; i < 6; i++) { float s = i - 2.5f; Rope(w, t => new Vector3(s * 0.36f * Mathf.Sin(0.4f + t * 2.3f), 0.95f * Mathf.Cos(t * 2.4f), 0.1f + 1.02f * Mathf.Sin(t * 2.4f + 0.2f)), t => 0.12f - 0.04f * t, 16, 6); }
            foreach (var (ex, ey, r) in new[] { (0.33f, -0.02f, 0.34f), (-0.33f, -0.02f, 0.34f), (0.82f, 0.2f, 0.24f), (-0.82f, 0.2f, 0.24f), (0.62f, 0.55f, 0.17f), (-0.62f, 0.55f, 0.17f), (0f, 0.42f, 0.2f) })
            {
                var d = new Vector3(ex, ey, Mathf.Sqrt(Mathf.Max(0.1f, 1.15f - ex * ex - ey * ey)));
                w.Lamps().Ball(d, Vector3.one * r, 14, 10);
                w.Felt().Ball(d * 0.93f, Vector3.one * r * 1.14f, 12, 8);
            }
            for (int i = 0; i < 8; i++) { float a = R(0.3f, 2.8f); var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), R(-0.4f, 0.1f)).normalized; Rope(w, t => d * (0.8f + R(0.8f, 0.8f) * t), t => 0.09f * (1f - t) + 0.006f, 5, 5); }
            return w.Build("face of the spider");
        }
        /// One jaw: a hook that curves inward (to -x).
        public static Mesh SpiderJaw()
        {
            var w = new Works();
            for (int i = 0; i < 3; i++) { float a = i * 2.094f; Rope(w, t => new Vector3(0.5f * Mathf.Sin(t * 2.9f) + 0.12f * Mathf.Cos(a + t * 6f) * (1f - t), -1.75f * t, 0.3f * Mathf.Sin(t * 2f) + 0.12f * Mathf.Sin(a + t * 6f) * (1f - t)), t => Mathf.Lerp(0.19f, 0.02f, t), 16, 6); }
            for (int i = 0; i < 4; i++) { float t = 0.3f + 0.15f * i; Tooth(w, new Vector3(0.5f * Mathf.Sin(t * 2.9f) - 0.1f, -1.75f * t, 0.3f * Mathf.Sin(t * 2f)), new Vector3(-1f, -0.3f, 0f), 0.3f); }
            return w.Build("jaw of the spider");
        }
        /// One of its little ones, as high as a knee.
        public static Mesh LittleSpider()
        {
            var w = new Works();
            w.Felt().Ball(new Vector3(0f, 0.5f, -0.22f), new Vector3(0.36f, 0.3f, 0.42f), 12, 8);
            w.Felt().Ball(new Vector3(0f, 0.46f, 0.26f), new Vector3(0.24f, 0.2f, 0.22f), 10, 7);
            Shines(w, Red).Ball(new Vector3(0f, 0.66f, -0.26f), new Vector3(0.18f, 0.18f, 0.2f), 10, 7);
            for (int s = -1; s <= 1; s += 2)
            {
                float e = s;
                w.Lamps().Ball(new Vector3(0.1f * s, 0.52f, 0.44f), Vector3.one * 0.085f, 9, 7);
                w.Lamps().Ball(new Vector3(0.2f * s, 0.6f, 0.36f), Vector3.one * 0.055f, 8, 6);
                Rope(w, t => new Vector3(0.09f * e * (1f - 0.5f * t), 0.36f - 0.2f * t, 0.42f + 0.12f * Mathf.Sin(t * 2.6f)), t => 0.04f * (1f - 0.8f * t), 6, 5);
                for (int i = 0; i < 4; i++) { float a = 0.55f + i * 0.62f; var d = new Vector3(Mathf.Sin(a) * s, 0f, Mathf.Cos(a)); Rope(w, t => new Vector3(0f, 0.46f, 0.08f) + d * (0.15f + 0.78f * t) + Vector3.up * (0.5f * Mathf.Sin(t * 2.6f) - 0.46f * t * t), t => 0.055f * (1f - 0.7f * t), 10, 5); }
            }
            return w.Build("little spider");
        }
    }
}

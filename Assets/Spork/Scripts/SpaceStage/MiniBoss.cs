using System.Collections.Generic;
using System.Linq;
using Spork.UI;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// One of the two guards of the heart: the one with many heads or the spider (plans/mini-bosses.md). Here are its stages, and what both of them use:
    /// two stages, each half of its heart. (The spider: first burn what it stands on, then its heart lies open. The one with many heads: its heart is in the main head.)
    public abstract class MiniBoss : Giant
    {
        public const int Rounds = 2;
        public const float Wakes = 27f, Fights = 40f, StaysOpen = 13f;

        protected float next, grown, open, thin = 1f;
        protected int turns;
        protected bool wasOut;
        /// What comes a little later: after so many seconds.
        class Later { public float left; public System.Action does; }
        readonly List<Later> later = new List<Later>();

        /// What it does one after the other in each stage. Letters without a space between them come together.
        protected abstract string[] Turns { get; }
        protected abstract float[] Rest { get; }
        protected abstract float SceneTakes { get; }
        /// How many more of its heads or knees have to be burnt in this stage.
        public abstract int Left { get; }
        public override float Floor => round >= Rounds - 1 ? 0f : knot.most * 0.5f;
        public override bool Bare => state == State.Open && open > 0.5f;
        public override bool Near => Scene ? Hush == 0 : On && x.CanAct && Mathf.Min(Flat(x.Feet - C).magnitude, Flat(x.Feet - Spot).magnitude) < Fights + 12f;
        static readonly float[] Harsh = { 0.8f, 1f };
        protected override float Hard => Harsh[round];
        /// How far its mouth is open (0..1), and how fast that goes.
        protected virtual float Opens => state == State.Open || state == State.Dies ? 1f : 0f;
        protected virtual float OpensFast => 1.5f;
        /// All of it can be seen. (For the checks.)
        public abstract bool Seen { get; }
        /// The highest point of it above the ground.
        public abstract float Tall { get; }
        /// It is busy with something that nothing else fits into.
        protected virtual bool Busy => false;

        public static MiniBoss Make(SmotherGround g, System.Action<System.Action> later)
        {
            var o = new GameObject(Smother.GuardName(g.guard));
            o.transform.SetParent(g.transform, false);
            var b = g.guard == Smother.ManyHeads ? (MiniBoss)o.AddComponent<ManyHeads>() : o.AddComponent<Spider>();
            (b.all, b.x, b.knot, b.dice) = (g, g.x, g.knot, new System.Random(41 + g.guard));
            var bends = b.Own(SmotherShapes.Look(4));
            var stiff = b.Own(SmotherShapes.Look(3));
            foreach (var m in new[] { bends, stiff }) m.SetFloat("_Rim", 1f);
            b.Build(later, bends, stiff);
            later(() => b.built = true);
            return b;
        }
        bool built;
        protected abstract void Build(System.Action<System.Action> later, Material bends, Material stiff);

        // ---------- What happens to it ----------

        public override void Wake()
        {
            if (state != State.Sleeps || !built) return;
            Go(State.Rises);
            Scene = true;
            face = Angle(x.Feet);
            (grown, open) = (0f, 0f);
            Rises();
            x.visit.Eyes(false);
            x.visit.LetGo();
            x.visit.cam.follow = false;
            var c = x.game.cam.transform;
            (view, viewTo) = (c.position, c.position + c.forward * Mathf.Max(5f, (C - c.position).magnitude));
            skip ??= new HoldToSkip(x.game.hud.canvas.transform);
            skip.Reset();
        }
        /// Its opening scene begins; what is to be seen in it at that moment; and how it stands when it is over.
        protected abstract void Rises();
        protected abstract void Play(float t, float dt);
        protected abstract void Ready();

        /// And back behind you (k: 0 to 1).
        protected void Behind(float k, float dt)
        {
            var cam = x.visit.cam;
            (cam.yaw, cam.pitch) = (Quaternion.LookRotation(Flat(C - x.Feet)).eulerAngles.y, -5f);
            Look(cam.Wanted(), cam.Focus, 1f + 9f * k, dt);
            lens = Mathf.Lerp(lens, 60f, k);
            dark = 0.2f;
        }
        void EndScene()
        {
            Scene = false;
            (grown, roar) = (1f, 0f);
            Ready();
            var cam = x.visit.cam;
            (cam.yaw, cam.pitch, cam.follow, cam.wide) = (Quaternion.LookRotation(Flat(C - x.Feet)).eulerAngles.y, -5f, true, 1f);
            skip.Reset();
            Go(State.Fights);
            next = 1.6f;
            Tell(0);
        }
        /// What is said when a stage begins.
        protected abstract void Tell(int stage);

        /// All its heads or enough of its knees are burnt.
        protected void Sink(string say)
        {
            Go(State.Sinks);
            later.Clear();
            Sinks();
            x.game.hud.events.Add(say, 7f);
        }
        protected virtual void Sinks() { }

        public override void Burnt() { if (Bare && round < Rounds - 1 && knot.health <= Floor + 0.001f) NextRound(); }
        void NextRound()
        {
            round++;
            turns = 0;
            Go(State.Shuts);
            Mend(true);
            roar = 1.8f;
            next = 1.2f;
            x.visit.cam.Shake(1f);
            x.game.sounds.Once("Warden");
            Leave(x.Feet + Way(R(0f, 6.283f)) * 4f, 0.25f);
            Tell(round);
        }
        /// all_: as many as this stage begins with; or two of them.
        protected abstract void Mend(bool whole);

        /// You sank down: it calms down, but its heart stays as hurt as it is.
        void Calm()
        {
            Tidy();
            if (state == State.Open || state == State.Sinks) Go(State.Shuts);
            Mend(true);
            x.game.hud.events.Add("Its heart is as hurt as you left it. Go back when you are ready.", 9f);
        }
        public override void Die()
        {
            Go(State.Dies);
            Tidy();
            Falls();
        }
        protected abstract void Falls();
        /// Everything that flies or runs round it is gone.
        public virtual void Tidy() { later.Clear(); globs.Clear(); waves.Clear(); gifts.Clear(); }

        // ---------- Every moment ----------

        public override void Step(float dt, bool out_)
        {
            all_ += dt;
            clock += dt;
            var you = x.Feet;
            float far = Mathf.Min(Flat(you - C).magnitude, Flat(you - Spot).magnitude);
            Dim(dt);
            if (state == State.Sleeps)
            {
                if (!built) return;
                bool walks = out_ && x.faint <= 0f && !Beasts.tame;
                if (walks && far < Wakes) Wake();
                else { Stalk(dt, you, far, Wakes, walks); return; }
            }
            StepBolts(dt);
            roar = Mathf.Max(0f, roar - dt);
            if (Scene)
            {
                x.visit.LetGo();
                Play(clock, dt);
                if (Scene && (clock >= SceneTakes || Application.isPlaying && skip.Step(dt, HoldToSkip.Holding))) EndScene();
            }
            bool gone = x.faint > 0f || !out_;
            if (gone && !wasOut && On) Calm();
            wasOut = gone;
            bool fights = !gone && far < Fights && !x.game.talk.On && !Beasts.tame;
            x.visit.cam.wide = Mathf.MoveTowards(x.visit.cam.wide, On && !Scene && out_ && far < Fights ? 1f : 0f, dt * 0.8f);
            switch (state)
            {
                case State.Fights: if (fights) Attack(dt, you, far); break;
                case State.Sinks: if (clock > 1.6f) Go(State.Open); break;
                case State.Open:
                    if (clock < StaysOpen) break;
                    Go(State.Shuts);
                    Mend(false);
                    x.game.hud.events.Add(ShutsAgain, 7f);
                    break;
                case State.Shuts: if (clock > 2f) { Go(State.Fights); next = 1f; } break;
                case State.Dies: thin = 1f - 0.98f * Mathf.Clamp01((clock - 2.6f) / 4.6f); break;
            }
            open = Mathf.MoveTowards(open, Opens, dt * OpensFast);
            for (int i = later.Count - 1; i >= 0; i--) if ((later[i].left -= dt) <= 0f) { var l = later[i]; later.RemoveAt(i); if (state == State.Fights) l.does(); }
            StepSelf(dt, you, fights);
            StepGlobs(dt, you);
            StepWaves(dt, you);
            StepGifts(dt, you);
            if (state == State.Dies && clock < 5.5f && Mathf.Repeat(clock, 0.09f) < dt)
            {
                var p = knot.Middle + new Vector3(R(-3f, 3f), R(-1f, 2f), R(-3f, 3f));
                x.look.puffs.Add(p, Vector3.up * R(1.5f, 4f), 2.4f, 0.16f, 0.03f, new Color(Pale.r, Pale.g, Pale.b, 0.9f), -0.4f, 1f);
                x.look.puffs.Add(p, Vector3.up * 0.8f, 1.5f, 0.6f, 1.8f, Smoke);
            }
        }
        protected virtual string ShutsAgain => "";
        protected abstract void StepSelf(float dt, Vector3 you, bool fights);

        void Attack(float dt, Vector3 you, float far)
        {
            if (still || Busy || (next -= dt) > 0f) return;
            next = Rest[round] * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(Left / 4f));
            var s = Turns[round].Split(' ');
            string what = s[turns++ % s.Length];
            Do(what[0], you);
            if (what.Length > 1) { char c = what[1]; After(0.9f, () => { if (!Busy) Do(c, x.Feet); }); }
        }
        protected void After(float secs, System.Action does) => later.Add(new Later { left = secs, does = does });
        /// One of its attacks, by its letter (see Turns).
        public abstract void Do(char what, Vector3 you);

        // ---------- What flies, and waves ----------

        /// Something that flies in an arc and lands.
        protected class Glob { public Vector3 from, to; public float age, takes, high; public Color c; public System.Action<Vector3> lands; }
        protected readonly List<Glob> globs = new List<Glob>();
        protected void Fling(Vector3 from, Vector3 to, float takes, Color c, System.Action<Vector3> lands) => globs.Add(new Glob { from = from, to = OnGround(to), takes = takes, high = 5f, c = c, lands = lands });
        void StepGlobs(float dt, Vector3 you)
        {
            for (int i = globs.Count - 1; i >= 0; i--)
            {
                var g = globs[i];
                g.age += dt;
                float k = Mathf.Clamp01(g.age / g.takes);
                var p = Vector3.Lerp(g.from, g.to, k) + Vector3.up * g.high * 4f * k * (1f - k);
                x.glow.Patch(x.site, g.to, 1.9f, Rose * (0.3f + 0.7f * k));
                x.glow.Orb(p, 0.95f, g.c * 1.2f);
                x.glow.Haze(p, 2.2f, g.c * 0.6f);
                if (k < 1f) continue;
                globs.RemoveAt(i);
                g.lands(g.to);
            }
        }

        /// A wave in the ground, running out from somewhere: jump over it.
        protected class Wave { public Vector3 at; public float age, most, much; public bool hit; }
        protected readonly List<Wave> waves = new List<Wave>();
        protected static float WaveAt(Wave w) => 0.8f + 8.5f * w.age;
        void StepWaves(float dt, Vector3 you)
        {
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i];
                w.age += dt;
                float r = WaveAt(w), k = 1f - r / w.most;
                if (w.age < 0f) continue;
                if (k <= 0f) { waves.RemoveAt(i); continue; }
                Round_(w.at, r, 0.85f, 0.4f + 0.9f * k);
                if (Mathf.Repeat(w.age, 0.1f) < dt) for (int j = 0; j < 5; j++) { var p = OnGround(w.at + Way(R(0f, 6.283f)) * r); x.look.puffs.Burst(p, 0.3f, 2, 2f, 0.6f, 0.6f, Earth(0.4f)); }
                if (!w.hit && Mathf.Abs(Flat(you - w.at).magnitude - r) < 0.45f && Air(you) < 0.35f) { w.hit = true; Hurt(w.much, w.at); }
            }
        }

        // ---------- For the checks ----------

        public override Vector3? Danger(Vector3 p, out bool jump)
        {
            jump = false;
            var way = Vector3.zero;
            void Off(Vector3 from, Vector3 along, float r)
            {
                var o = Flat(p - from);
                if (o.magnitude > r) return;
                way += o.magnitude > 0.15f ? o.normalized * (1.2f - o.magnitude / r) : new Vector3(along.z, 0f, -along.x).normalized;
            }
            foreach (var g in globs) Off(g.to, g.to - C, 2.9f);
            foreach (var w in waves) { float gap = Flat(p - w.at).magnitude - WaveAt(w); if (gap > 0f && gap < 1.7f) jump = true; }
            More(p, Off, ref jump);
            return way.sqrMagnitude > 0.0004f ? way.normalized : (Vector3?)null;
        }
        protected abstract void More(Vector3 p, System.Action<Vector3, Vector3, float> off, ref bool jump);

        /// A red light behind it that beats with its heart, so that one sees it against the dark.
        protected void Shine(Vector3 mid, float wide)
        {
            var away = Flat(mid - x.game.cam.transform.position).normalized;
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(all_ * 3.1f), 3f), k = Mathf.Clamp01(grown) * thin * (0.8f + 0.2f * pulse) * (1f + 0.25f * round);
            x.glow.Haze(mid + away * wide * 0.5f, wide * 1.15f, new Color(0.8f, 0.17f, 0.24f) * (0.7f * k));
            x.glow.Haze(mid + away * wide * 0.45f, wide * 0.6f, new Color(1f, 0.42f, 0.4f) * (0.45f * k));
        }
    }
}

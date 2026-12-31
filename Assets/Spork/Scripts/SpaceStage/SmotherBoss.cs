using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// The last fight: the heart of the Smother bursts out of the ground as a great flower of vines, fifty feet high, with teeth in its mouth and six arms round it.
    /// Three stages, and in each it does something new: burn the bulbs at the ends of its arms, then the flower sinks down, its mouth opens, and the heart can be burnt.
    /// (Everything it does is shown on the ground first. See plans/space-boss.md.)
    public partial class SmotherBoss : MonoBehaviour
    {
        /// Arms and trunk are drawn along so many points (see WorksBend in Works.shader).
        public const int Points = 17, Slots = 6, Rounds = 3;
        /// How high it stands (meters), how much an arm takes, how long the mouth stays open, from how near it wakes, and how far it fights.
        public const float High = 15.2f, ArmTough = 9.5f, StaysOpen = 14f, Wakes = 40f, Fights = 46f, Reach = 18f;
        static readonly int[] Many = { 4, 5, 6 };
        static readonly float[] Rest = { 2.7f, 2.1f, 1.75f };
        /// How hard it hits in each stage: the first one teaches, the last one is the last.
        static readonly float[] Harsh = { 0.75f, 0.95f, 1.1f };
        /// What it does one after the other in each stage: V vines out of the ground, P a pound, D two, S a sweep, W a sweep there and one back, B seeds, L the laser, X two of them crossed,
        /// Q petals as blades, G a snatch, I it breathes in. Letters without a space between them come together.
        static readonly string[] Turns = { "V P S B P VP S B", "L Q W VP B LS Q D", "G X I QV W BP I G LV D" };
        public static readonly string[] Stages = { "The ground wakes", "The bulbs burn", "The flower hunts" };
        /// Where its arms stand (degrees, from where it looks), how far out their bulbs hang, and how high.
        static readonly float[] Stand = { 66f, -66f, 96f, -96f, 128f, -128f }, Out = { 11.5f, 11.5f, 10f, 10f, 7.5f, 7.5f }, Up = { 4.6f, 5.2f, 8.6f, 9.2f, 12.6f, 13.2f };
        /// Where to burn, and where it will hit: rose, not yellow.
        static readonly Color Rose = new Color(1f, 0.36f, 0.46f), Pale = new Color(0.78f, 0.8f, 0.92f), Smoke = new Color(0.12f, 0.12f, 0.14f, 0.7f);

        public enum State { Sleeps, Rises, Fights, Sinks, Open, Shuts, Dies }
        public enum Does { Hidden, Grows, Waits, Rears, Strikes, Lies, Lifts, Aims, Shoots, Hovers, Grabs, Holds, Throws, Withers, Winds, Sweeps }

        /// One of its arms: the big bulb at its end is what your weapons can reach.
        public class Arm : ITarget
        {
            public SmotherBoss all;
            public int slot;
            public float turn, side, health, hit, clock, w, grip, middle, last;
            /// Where it reaches: how far out and how high its end is. And on the ground: where its light goes from and to, or what it is about to snatch.
            public float far, up;
            public Vector3 from, to;
            /// Where it stands when it has nothing to do.
            public float home => all.face + Stand[slot] * Mathf.Deg2Rad;
            public Does does;
            /// Each point as (angle, how far out, how high, how much it follows the ground), and where that is.
            public readonly Vector4[] now = new Vector4[Points];
            public readonly Vector3[] at = new Vector3[Points];
            public Bent look;
            public bool Lives => does != Does.Hidden && does != Does.Withers;
            public bool Free => does == Does.Waits;
            public Vector3 Middle => at[Points - 1] + (at[Points - 1] - at[Points - 2]).normalized * 0.3f;
            public float Round => does == Does.Lies ? 1.6f : 1.35f;
            public bool There => Lives && health > 0f && does != Does.Grows && all.state == State.Fights;
            public void Hit(float power, Vector3 from, Weapon with) { if (There) all.Struck(this, power); }
            public bool Catch(float secs) => false;
            public void Push(Vector3 by) { }
            public void Go(Does d) { (does, clock) = (d, 0f); }
        }

        /// A mesh that is bent along points.
        public class Bent
        {
            public MeshRenderer r;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly Vector4[] bones = new Vector4[Points], sides = new Vector4[Points];
            static readonly int BonesId = Shader.PropertyToID("_Bones"), SidesId = Shader.PropertyToID("_Sides");
            public void Show(bool on) { if (r.enabled != on) r.enabled = on; }
            public void Put(Vector3[] at, System.Func<float, float> thick, Vector3 side, Vector3 mid)
            {
                for (int i = 0; i < Points; i++)
                {
                    var up = (at[Mathf.Min(i + 1, Points - 1)] - at[Mathf.Max(i - 1, 0)]).normalized;
                    var s = Vector3.ProjectOnPlane(side, up);
                    if (s.sqrMagnitude > 1e-5f) side = s.normalized;
                    sides[i] = side;
                    bones[i] = new Vector4(at[i].x, at[i].y, at[i].z, thick(i / (Points - 1f)));
                }
                block.SetVectorArray(BonesId, bones);
                block.SetVectorArray(SidesId, sides);
                r.SetPropertyBlock(block);
                r.localBounds = new Bounds(mid, Vector3.one * 60f);
            }
        }

        /// follows: it comes up where you are at that moment.
        class Thorn { public Transform t; public Vector3 at, off; public float age = 99f; public bool hit, follows; }
        /// A wave in the ground, running out from where an arm came down.
        class Wave { public Vector3 at; public float age; public bool hit; }

        SmotherGround all;
        Explore x;
        SmotherGround.Part knot;
        public State state;
        public int round;
        public float clock;
        public readonly List<Arm> arms = new List<Arm>();
        readonly List<Wave> waves = new List<Wave>();
        readonly List<Thorn> thorns = new List<Thorn>();
        readonly List<Object> made = new List<Object>();
        readonly List<Transform> petals = new List<Transform>(), teeth = new List<Transform>();
        readonly Vector3[] spine = new Vector3[Points];
        Bent trunk;
        Transform head, core;
        /// The arm that has you.
        public Arm holder;
        HoldToSkip skip;
        System.Random dice;
        float all_, next, face, open, grown, bloom, roar, thin = 1f, hurtAt = -9f;
        int turns;
        /// (For the checks and the pictures: it does nothing by itself.)
        public bool still;
        Vector3 end, neck, lowTo, looks = Vector3.up, view, viewTo;
        bool wasOut, toldArms;
        readonly HashSet<char> told = new HashSet<char>();

        float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static Vector3 Way(float a) => new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        Vector3 C => knot.at;
        /// It is awake, and the fight goes on.
        public bool On => state != State.Sleeps && state != State.Dies;
        /// It is awake, and you are where it can get at you.
        public bool Near => Scene ? clock > Bursts : On && x.CanAct && Flat(x.Feet - C).magnitude < Fights + 12f;
        /// It bursts out of the ground, and you can only watch.
        public bool Scene { get; private set; }
        public const float SceneTakes = 10.2f, Bursts = 3.4f, Blooms = 6.4f, Named = 7.6f;
        /// Its name and how much of it is left are to be seen.
        public bool Shown => On && (state != State.Rises || clock > Named);
        /// Its heart can be burnt.
        public bool Bare => state == State.Open && open > 0.5f;
        /// The fewer arms it has left, the wilder it gets (0..1).
        public float Wild => state != State.Fights ? 0f : 1f - Mathf.Clamp01((Left - 1f) / (Many[round] - 1f));
        public int Left { get { int n = 0; foreach (var a in arms) if (a.Lives) n++; return n; } }
        /// How much of it is left.
        public float Health => knot.health / knot.most;
        /// It can't be brought lower than this in this round.
        public float Floor => round >= Rounds - 1 ? 0f : knot.most * (1f - (round + 1f) / Rounds);
        /// Its trunk and its flower are to be seen. (For the checks.)
        public bool Seen => trunk != null && trunk.r.enabled && head.gameObject.activeInHierarchy && head.localScale.x > 0.9f && petals.All(p => p.gameObject.activeInHierarchy);
        /// The highest point of it above the ground: the tip of its uppermost petal.
        public float Tall => end.y + 6f * Flat(looks).magnitude * Mathf.Clamp01(bloom) - C.y;

        /// What to do now, for the top of the screen.
        public string Way() => state == State.Rises ? "" : state == State.Open || state == State.Sinks ? "Its mouth is open. <b>Burn the heart!</b>" : state == State.Shuts && Left == 0 ? "" : Inhales ? "It breathes in! <b>Run away, or shoot into its mouth.</b>" : holder != null ? "It has you! <b>Burn the bulb that holds you.</b>" : $"Burn the glowing bulbs at the ends of its arms: {Left} left.";

        // ---------- Getting ready ----------

        /// later: takes one piece of the work after the other, or one would feel it while landing.
        public static SmotherBoss Make(SmotherGround g, System.Action<System.Action> later)
        {
            var b = new GameObject("The great flower").AddComponent<SmotherBoss>();
            b.transform.SetParent(g.transform, false);
            (b.all, b.x, b.knot, b.dice) = (g, g.x, g.knot, new System.Random(77));
            var bends = b.Own(SmotherShapes.Look(4));
            var stiff = b.Own(SmotherShapes.Look(3));
            foreach (var m in new[] { bends, stiff }) m.SetFloat("_Rim", 1f);
            later(() => b.trunk = b.Bend("trunk", SmotherShapes.Trunk(), bends));
            for (int k = 0; k < 2; k++)
            {
                int kind = k;
                later(() => { var m = SmotherShapes.Arm(kind + 1); for (int i = kind; i < Slots; i += 2) b.arms.Add(new Arm { all = b, slot = i, look = b.Bend("arm", m, bends) }); });
            }
            later(() =>
            {
                b.arms.Sort((p, q) => p.slot.CompareTo(q.slot));
                b.head = b.Stiff("mouth", SmotherShapes.Mouth(), stiff, b.transform);
                b.core = b.Stiff("its heart", SmotherShapes.Core(), stiff, b.head);
                b.Show(false);
            });
            later(() =>
            {
                Mesh big = SmotherShapes.Petal(4.1f, 1.22f, false), small = SmotherShapes.Petal(2.75f, 0.72f, true);
                for (int i = 0; i < 12; i++) { b.petals.Add(b.Stiff("petal", big, stiff, b.head)); b.teeth.Add(b.Stiff("tooth petal", small, stiff, b.head)); }
                b.Show(false);
            });
            later(() =>
            {
                var thorn = SmotherShapes.Thorn();
                for (int i = 0; i < 18; i++) { var t = b.Stiff("vine out of the ground", thorn, stiff, b.transform); t.gameObject.SetActive(false); b.thorns.Add(new Thorn { t = t }); }
            });
            later(() =>
            {
                var sprout = SmotherShapes.Sprout();
                for (int i = 0; i < 16; i++) { var t = b.Stiff("flower with teeth", sprout, stiff, b.transform); t.gameObject.SetActive(false); b.sprouts.Add(new Sprout { all = b, t = t }); }
            });
            return b;
        }
        T Own<T>(T o) where T : Object { if (!made.Contains(o)) made.Add(o); return o; }
        Bent Bend(string name, Mesh m, Material look)
        {
            var o = new GameObject(name);
            o.transform.SetParent(transform, false);
            o.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            o.AddComponent<MeshFilter>().sharedMesh = Own(m);
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.enabled = false;
            // (Its points move, not the thing itself.)
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return new Bent { r = r };
        }
        Transform Stiff(string name, Mesh m, Material look, Transform under)
        {
            var t = new GameObject(name).transform;
            t.SetParent(under, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = Own(m);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = look;
            return t;
        }
        void Show(bool on) { trunk.Show(on); head.gameObject.SetActive(on); }
        void Go(State s) { (state, clock) = (s, 0f); }

        // ---------- What happens to it ----------

        /// Its roots are burnt and you are near, or you shoot at it.
        public void Wake()
        {
            if (state != State.Sleeps || trunk == null || sprouts.Count == 0) return;
            Go(State.Rises);
            Scene = true;
            face = Angle(x.Feet);
            end = C + Vector3.up;
            neck = C;
            looks = Vector3.up;
            (grown, bloom) = (0f, 0f);
            Show(true);
            x.visit.Eyes(false);
            x.visit.LetGo();
            x.visit.cam.follow = false;
            var c = x.game.cam.transform;
            (view, viewTo) = (c.position, c.position + c.forward * Mathf.Max(5f, (C - c.position).magnitude));
            skip ??= new HoldToSkip(x.game.hud.canvas.transform);
            skip.Reset();
        }

        /// A place to look at it from, with nothing in between: so far away on your side of it, and so high.
        Vector3 From(float far, float high, float turn)
        {
            Vector3 best = Vector3.zero;
            foreach (float more in new[] { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 120f, -120f, 180f })
            {
                var d = Way(face + (turn + more) * Mathf.Deg2Rad);
                var p = C + d * far;
                p.y = Mathf.Max(x.site.land.Height(p.x, p.z), C.y - 2f) + high;
                bool free = true;
                var to = C + Vector3.up * 5f;
                for (float t = 0f; t < 0.72f && free; t += 0.06f) { var q = Vector3.Lerp(p, to, t); free = q.y > x.site.land.Height(q.x, q.z) + 0.7f && !x.site.Blocked(q, 0.5f); }
                if (best == Vector3.zero || free) best = p;
                if (free) break;
            }
            return best;
        }
        Vector3 low, wide;

        /// It rumbles, it bursts out of the ground, its arms shoot up, it blooms and shows its teeth, and then it has a name.
        void Play(float dt)
        {
            float t = clock, was = t - dt;
            bool At(float when) => was < when && t >= when;
            if (was <= 0f) (low, wide) = (From(25f, 5.5f, 14f), From(30f, 2.4f, -10f));
            float shake = 0f;
            if (t < Bursts)
            {
                // It rumbles, more and more.
                float k = t / Bursts;
                shake = 0.1f + 0.75f * k * k;
                if (At(0.05f) || At(1.3f) || At(2.2f) || At(2.8f)) x.game.sounds.Once("Drum", 0.35f + 0.6f * k);
                if (Mathf.Repeat(t, 0.13f) < dt) { var p = C + Way(R(0f, 6.283f)) * R(2f, 4f + 6f * k); p.y = x.site.HeightAt(p.x, p.z); x.look.puffs.Burst(p, 0.7f, 5, 2f + 4f * k, 0.9f, 1.1f, Earth(0.5f)); }
                // Red cracks run out from it.
                for (int i = 0; i < 9; i++)
                {
                    float len = 2f + 13f * k * (0.7f + 0.3f * Mathf.Sin(i * 5f));
                    x.glow.Lying(x.site, q => { float r = 3f + len * q, a = i * 0.698f + (0.16f * Mathf.Sin(r * 1.9f + i * 2f) + 0.1f * Mathf.Sin(r * 4.3f + i)); return C + Way(a) * r; }, 26, 0.55f, Rose * (0.4f + 0.9f * k), true);
                }
                x.glow.Haze(C + Vector3.up * 3f, 9f + 7f * k, Rose * (0.5f * k * (0.6f + 0.4f * Mathf.Sin(t * (6f + 9f * k)))));
                if (t > 1.4f && Mathf.Repeat(t, 0.24f) < dt) Rises(C + Way(R(0f, 6.283f)) * R(5.5f, 10f), 0.7f, true);
                Look(Vector3.Lerp(low, C + (low - C) * 0.85f, k), C + Vector3.up * 2.2f, 2.6f, dt);
            }
            else
            {
                if (At(Bursts))
                {
                    x.game.sounds.Once("Burst");
                    x.game.sounds.Once("Drum");
                    for (int i = 0; i < 3; i++) x.look.puffs.Burst(C + Vector3.up * (1f + 3f * i), 4f + i, 50, 13f - 2f * i, 2.4f, 2.2f, i == 1 ? Smoke : Earth(0.6f));
                    x.sparks.Glint(C + Vector3.up * 4f, 9f, Rose);
                    for (int i = 0; i < 12; i++) Rises(C + Way(i * 0.5236f) * 6.5f, 0.85f, true);
                    (view, viewTo) = (wide, C + Vector3.up * 3f);
                }
                float s = t - Bursts;
                grown = Mathf.Clamp01(s / 1.5f);
                shake = 1.3f * Mathf.Exp(-1.4f * s);
                x.glow.Haze(C + Vector3.up * 5f, 24f, new Color(1f, 0.4f, 0.38f) * (2.6f * Mathf.Exp(-2.2f * s)));
                // Its arms shoot up one after the other.
                for (int i = 0; i < Many[0]; i++) if (At(Bursts + 1.2f + i * 0.4f)) { Grow(i + 1); x.game.sounds.Once("Felt", 0.8f, 0f); }
                bloom = Mathf.Clamp01((t - Blooms) / 0.8f);
                if (At(Blooms + 0.45f)) { roar = 1.7f; x.game.sounds.Once("Warden"); }
                if (roar > 0f) shake = Mathf.Max(shake, 0.55f * roar);
                float back = Mathf.Clamp01((t - 8.9f) / 1.3f);
                if (back <= 0f) Look(Vector3.Lerp(wide, C + (wide - C) * 0.86f, Mathf.SmoothStep(0f, 1f, (t - Blooms) / 2.5f)), Vector3.Lerp(C + Vector3.up * 3f, end - Vector3.up * 1.5f, grown), 4f, dt);
                else
                {
                    // And back behind you.
                    var cam = x.visit.cam;
                    (cam.yaw, cam.pitch) = (Quaternion.LookRotation(Flat(C - x.Feet)).eulerAngles.y, -8f);
                    Look(cam.Wanted(), cam.Focus, 1f + 9f * back, dt);
                }
            }
            var eye = x.game.cam.transform;
            eye.SetPositionAndRotation(view, Quaternion.LookRotation(viewTo - view) * Quaternion.Euler(Mathf.Sin(all_ * 53f) * shake, Mathf.Sin(all_ * 41f + 1f) * shake * 0.8f, Mathf.Sin(all_ * 37f) * shake * 0.5f));
            if (t >= SceneTakes) EndScene();
        }
        void Look(Vector3 from, Vector3 to, float quick, float dt)
        {
            float k = 1f - Mathf.Exp(-quick * dt);
            (view, viewTo) = (Vector3.Lerp(view, from, k), Vector3.Lerp(viewTo, to, k));
        }
        /// (Also when you skip the rest of it.)
        void EndScene()
        {
            Scene = false;
            (grown, bloom, roar) = (1f, 1f, 0f);
            Grow(Many[0]);
            foreach (var a in arms) if (a.does == Does.Grows) a.clock = 9f;
            foreach (var t in thorns) t.age = 99f;
            var cam = x.visit.cam;
            (cam.yaw, cam.pitch, cam.follow, cam.wide) = (Quaternion.LookRotation(Flat(C - x.Feet)).eulerAngles.y, -8f, true, 1f);
            skip.Reset();
            Go(State.Fights);
            next = 1.4f;
            Say_(0);
        }
        void Say_(int stage) => x.game.hud.events.Add(stage == 0 ? "<b>Stage 1: the ground wakes.</b> Leave the spots that glow, and jump over what sweeps." : stage == 1 ? "<b>Stage 2: the bulbs burn.</b> Now it burns, and throws its petals." : "<b>Stage 3: the flower hunts.</b> When a ring closes round you, run! When it breathes in, shoot into its mouth!", 9f, true);

        void Struck(Arm a, float power)
        {
            // (On the ground it can't draw back from the heat.)
            a.health -= power * (a.does == Does.Lies ? 2f : 1f);
            a.hit = 1f;
            if (a == holder && (a.grip -= power) <= 0f)
            {
                LetGo();
                x.game.hud.events.Add("It lets you go!", 4f);
                if (a.health > 0f) { a.Go(Does.Lifts); return; }
            }
            if (a.health > 0f) return;
            if (a == holder) LetGo();
            a.Go(Does.Withers);
            Leave(a.Middle, 0.2f);
            x.game.sounds.Once("Felt");
            x.look.puffs.Burst(a.Middle, 1.3f, 34, 4f, 1.3f, 1.2f, Smoke);
            int left = Left;
            if (left == 0) { Sink(); return; }
            if (!toldArms) x.game.hud.events.Add($"One arm withers. {(left == 1 ? "One is" : left + " are")} left.", 6f);
            toldArms = true;
        }

        /// It has you no more, and you fall. (Nobody gets hurt by a fall.)
        void LetGo() { if (holder == null) return; holder = null; hurtAt = all_; x.visit.player.velocity = Vector3.zero; }

        void Sink()
        {
            Go(State.Sinks);
            LetGo();
            blades.Clear();
            breath = 0f;
            float far = Mathf.Clamp(Flat(x.Feet - C).magnitude - 9f, 5f, 8f);
            face = Angle(x.Feet);
            lowTo = C + Way(face) * far;
            lowTo.y = x.site.land.Height(lowTo.x, lowTo.z) + 4.3f;
            x.game.hud.events.Add("It has no arms left. <b>It sinks down, and its mouth opens!</b>", 7f);
        }

        /// (Its heart has just been burnt a little.)
        public void Burnt() { if (state == State.Open && round < Rounds - 1 && knot.health <= Floor + 0.001f) NextRound(); }

        void NextRound()
        {
            round++;
            turns = 0;
            Go(State.Shuts);
            Grow(Many[round]);
            roar = 1.8f;
            next = 1f;
            x.visit.cam.Shake(1f);
            x.game.sounds.Once("Warden");
            for (int i = 0; i < 12; i++) Rises(C + Way(i * 0.5236f) * 5.5f, 0.85f, true);
            Say_(round);
            all.Rise(knot, 2);
        }

        /// So many arms are there again.
        void Grow(int many)
        {
            foreach (var a in arms)
            {
                if (Left >= many) return;
                if (a.Lives) continue;
                (a.health, a.w, a.hit) = (ArmTough, 0f, 0f);
                a.turn = a.home;
                a.Go(Does.Grows);
                for (int k = 0; k < Points; k++) (a.now[k], a.at[k]) = (new Vector4(a.home, 3f, 0.5f, 0f), OnGround(C + Way(a.home) * 3f) + Vector3.up * 0.5f);
            }
        }

        /// You sank down: it calms down and mends its arms, but its heart stays as hurt as it is.
        void Calm()
        {
            Tidy();
            LetGo();
            waves.Clear();
            foreach (var t in thorns) t.age = 99f;
            foreach (var a in arms) if (a.Lives && a.does != Does.Grows && a.does != Does.Waits) a.Go(Does.Lifts);
            if (state == State.Open || state == State.Sinks) Go(State.Shuts);
            Grow(Many[round]);
            x.game.hud.events.Add("Its heart is as hurt as you left it. Go back when you are ready.", 9f);
        }

        /// Its heart is out.
        public void Die()
        {
            Go(State.Dies);
            LetGo();
            Tidy();
            waves.Clear();
            foreach (var t in thorns) t.age = Mathf.Max(t.age, 1.9f);
            foreach (var a in arms) if (a.Lives) a.Go(Does.Withers);
            lowTo = C + Way(face + 0.5f) * 10f;
            lowTo.y = x.site.land.Height(lowTo.x, lowTo.z) + 1.6f;
        }

        /// The dust it throws up: dark, as the ground is here.
        static Color Earth(float thick) => new Color(0.24f, 0.2f, 0.24f, thick);
        /// How much each of its attacks has hurt you. (For the checks.)
        public readonly Dictionary<string, float> hurts = new Dictionary<string, float>();
        void Hurt(float much, Vector3 from, [System.Runtime.CompilerServices.CallerMemberName] string by = "")
        {
            if (all_ - hurtAt < 0.9f || !x.CanAct) return;
            much *= Harsh[round];
            hurts[by] = (hurts.TryGetValue(by, out float was) ? was : 0f) + much;
            hurtAt = all_;
            x.Struck(much, from);
        }

        // ---------- Every moment ----------

        float Angle(Vector3 p) { var d = p - C; return Mathf.Atan2(d.x, d.z); }
        static float Turned(float from, float to) => Mathf.DeltaAngle(from * Mathf.Rad2Deg, to * Mathf.Rad2Deg) * Mathf.Deg2Rad;

        public void Step(float dt, bool out_)
        {
            all_ += dt;
            clock += dt;
            var you = x.Feet;
            float far = Flat(you - C).magnitude;
            if (state == State.Sleeps) { if (out_ && x.faint <= 0f && !Beasts.tame && all.Left == 0 && !all.Closed && far < Wakes) Wake(); else return; }
            if (Scene)
            {
                x.visit.LetGo();
                Play(dt);
                if (Scene && Application.isPlaying && skip.Step(dt, HoldToSkip.Holding)) EndScene();
            }
            bool gone = x.faint > 0f || !out_;
            if (gone && !wasOut && On) Calm();
            wasOut = gone;
            bool fights = !gone && far < Fights && !x.game.talk.On && !Beasts.tame;
            x.visit.cam.wide = Mathf.MoveTowards(x.visit.cam.wide, On && !Scene && out_ && far < Fights ? 1f : 0f, dt * 0.8f);
            roar = Mathf.Max(0f, roar - dt);
            if (state != State.Rises && state != State.Open && state != State.Sinks && state != State.Dies && far < Fights) face += Mathf.Clamp(Turned(face, Angle(you)), -1f, 1f) * Mathf.Min(1f, dt * 1.6f);
            switch (state)
            {
                case State.Fights: if (fights) Attack(dt, you, far); break;
                case State.Sinks: if (clock > 1.5f) { Go(State.Open); x.visit.cam.Shake(0.6f); x.look.puffs.Burst(lowTo - Vector3.up * 2f, 2.5f, 26, 5f, 1.3f, 1.4f, Earth(0.5f)); } break;
                case State.Open:
                    if (clock < StaysOpen) break;
                    Go(State.Shuts);
                    Grow(2);
                    x.game.hud.events.Add("Its mouth shuts again, and two arms grow back.", 7f);
                    break;
                case State.Shuts: if (clock > 2f) { Go(State.Fights); next = 1f; } break;
                case State.Dies:
                    thin = 1f - 0.98f * Mathf.Clamp01((clock - 3f) / 5.4f);
                    if (thin < 0.03f) Show(false);
                    if (clock < 6f && Mathf.Repeat(clock, 0.09f) < dt)
                    {
                        var p = spine[dice.Next(Points)] + new Vector3(R(-1f, 1f), R(-0.5f, 0.5f), R(-1f, 1f));
                        x.look.puffs.Add(p, Vector3.up * R(1.5f, 4f), 2.4f, 0.16f, 0.03f, new Color(Pale.r, Pale.g, Pale.b, 0.9f), -0.4f, 1f);
                        x.look.puffs.Add(p, Vector3.up * 0.8f, 1.5f, 0.6f, 1.8f, Smoke);
                    }
                    break;
            }
            foreach (var a in arms) StepArm(a, dt, you);
            StepThorns(dt, you);
            StepWaves(dt, you);
            StepBody(dt);
            StepMore(dt, you);
            Carry();
            Shine();
        }

        // ---------- What it does to you ----------

        void Attack(float dt, Vector3 you, float far)
        {
            // (The second of two comes a moment after the first.)
            if (then != ' ' && (after -= dt) <= 0f) { char c = then; then = ' '; if (holder == null && !Inhales) Do(c, you); }
            if (still) return;
            if (holder != null || Inhales || (next -= dt) > 0f) return;
            next = Rest[round] * Mathf.Lerp(1f, 0.62f, Wild);
            var s = Turns[round].Split(' ');
            string what = far > Reach + 0.5f ? (turns++ % 2 == 0 ? "B" : round == 0 ? "V" : "L") : s[turns++ % s.Length];
            foreach (char c in what) next += c == 'G' || c == 'X' || c == 'W' || c == 'Q' ? 1.5f : c == 'I' ? 0.6f : 0f;
            Do(what[0], you);
            if (what.Length > 1) (then, after) = (what[1], 0.9f);
        }
        char then = ' ';
        float after;
        /// One of its attacks, by its letter (see Turns).
        public void Do(char what, Vector3 you)
        {
            if (what == 'P' || what == 'D') { Strike(you); if (what == 'D') Strike(you, 0.45f); }
            else if (what == 'L' || what == 'X') { Light(you, false); if (what == 'X') Light(you, true); }
            else if (what == 'G') Snatch(you);
            else if (what == 'S' || what == 'W') { Sweep(you, what == 'W' ? 1f : 0f); if (what == 'W') { then = 'M'; after = 1.35f; } }
            else if (what == 'M') Sweep(you, -1f);
            else if (what == 'B') Sow(you);
            else if (what == 'Q') Throw(you);
            else if (what == 'I') Inhale();
            else Burst(you);
        }

        Arm Nearest(float angle) => arms.Where(a => a.Free).OrderBy(a => Mathf.Abs(Turned(a.home, angle))).FirstOrDefault();

        void Strike(Vector3 you, float beside = 0f)
        {
            var a = Nearest(Angle(you));
            if (a == null) return;
            a.side = beside;
            a.turn = a.home + Turned(a.home, Angle(you) + beside);
            a.Go(Does.Rears);
        }
        /// A bulb burns along a line: across, or straight out over you.
        void Light(Vector3 you, bool along)
        {
            // (The high ones, if there are any: their light comes from above.)
            var a = arms.Where(o => o.Free).OrderByDescending(o => Up[o.slot]).FirstOrDefault();
            if (a == null) return;
            a.turn = a.home + Turned(a.home, Angle(you)) * 0.45f;
            a.side = along ? 0f : dice.Next(2) == 0 ? 1f : -1f;
            Line(a, you);
            a.Go(Does.Aims);
            Once('L', "A bulb gathers light: <b>get off the glowing line</b>.");
        }
        void Line(Arm a, Vector3 you)
        {
            var d = Way(Angle(you));
            var way = a.side == 0f ? d : new Vector3(d.z, 0f, -d.x) * a.side;
            (a.from, a.to) = (OnGround(you - way * (a.side == 0f ? 7f : 9f)), OnGround(you + way * 9f));
        }
        Vector3 OnGround(Vector3 p) { p.y = x.site.HeightAt(p.x, p.z); return p; }
        void Snatch(Vector3 you)
        {
            var a = Nearest(Angle(you));
            if (a == null || holder != null) return;
            a.to = OnGround(you);
            a.Go(Does.Hovers);
            Once('G', "It wants to snatch you: <b>run when the ring closes</b>.");
        }
        void Once(char what, string say) { if (told.Add(what) && !still) x.game.hud.events.Add(say, 7f, true); }

        /// Vines burst straight out of the ground.
        void Burst(Vector3 you)
        {
            var d = Way(Angle(you));
            var side = new Vector3(d.z, 0f, -d.x);
            if (round == 0)
                for (int i = 0; i < 3; i++) { Rises(you, 0.9f + i * 0.85f, false, true); Rises(you, 0.95f + i * 0.85f, false, true, side * R(2f, 2.6f) * (i % 2 == 0 ? 1f : -1f)); }
            else if (round == 1)
            {
                for (int i = 0; i < 9; i++) Rises(C + d * (6f + i * 1.9f), 0.9f + i * 0.07f, false);
                Rises(you, 2.2f, false, true);
            }
            else
            {
                for (int i = 0; i < 9; i++) Rises(you + Way(i * 0.698f) * 5f, 0.85f, false);
                for (int i = 0; i < 4; i++) Rises(you, 2.1f + (i == 0 ? 0f : 0.1f), false, i == 0, Vector3.zero, i == 0 ? Vector3.zero : Way(i * 2.094f) * 2.1f);
            }
        }
        /// One of them, after so many seconds. harmless: only to look at.
        void Rises(Vector3 at, float after, bool harmless, bool follows = false, Vector3 off = default, Vector3 beside = default)
        {
            Thorn t = null;
            foreach (var o in thorns) if (t == null || o.age > t.age) t = o;
            (t.at, t.off, t.age, t.hit, t.follows) = (OnGround(at + off + beside), off, Shown_ - after, harmless, follows && !harmless);
            t.t.gameObject.SetActive(false);
            t.t.rotation = Quaternion.Euler(R(-9f, 9f), R(0f, 360f), R(-9f, 9f));
        }
        /// So long its spot glows before it comes.
        const float Shown_ = 0.85f;

        /// How far above the ground you are.
        float Air(Vector3 you) => you.y - x.site.HeightAt(you.x, you.z);
        /// How far beside such an arm lying there one stands (nothing: beyond its end).
        float Beside(float turn, Vector3 p)
        {
            var d = Way(turn);
            var o = Flat(p - C);
            float along = Vector3.Dot(o, d);
            return along < 2f || along > Reach + 1.6f ? 99f : Mathf.Abs(o.x * d.z - o.z * d.x);
        }
        /// The point of a line nearest to p.
        static Vector3 On_(Vector3 a, Vector3 b, Vector3 p) { var d = b - a; return a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(1e-5f, d.sqrMagnitude)); }

        /// Something is about to hit that place: which way is out of it. (For the checks.)
        public Vector3? Danger(Vector3 p, out bool jump)
        {
            jump = false;
            var way = Vector3.zero;
            // Away from there, or, right on it, to its side.
            void Off(Vector3 from, Vector3 along, float r)
            {
                var o = Flat(p - from);
                if (o.magnitude > r) return;
                way += o.magnitude > 0.15f ? o.normalized * (1.2f - o.magnitude / r) : new Vector3(along.z, 0f, -along.x).normalized;
            }
            foreach (var a in arms)
            {
                if ((a.does == Does.Rears || a.does == Does.Strikes) && Beside(a.turn, p) < 2.7f) Off(On_(C, C + Way(a.turn) * 22f, new Vector3(p.x, C.y, p.z)), Way(a.turn), 2.7f);
                if (a.does == Does.Aims || a.does == Does.Shoots) Off(On_(Flat(a.from), Flat(a.to), Flat(p)), a.to - a.from, 2.6f);
                if (a.does == Does.Hovers || a.does == Does.Grabs) Off(a.to, Way(face), 3.2f);
            }
            foreach (var t in thorns) if (!t.hit && t.age > -0.2f && t.age < 1.1f) Off(t.at, t.at - C, 2.3f);
            foreach (var w in waves) { float gap = Flat(p - w.at).magnitude - WaveAt(w); if (gap > 0f && gap < 1.7f) jump = true; }
            MoreDanger(p, Off, ref jump);
            return way.sqrMagnitude > 0.0004f ? way.normalized : (Vector3?)null;
        }

        // ---------- Its arms ----------

        public const float AimsFor = 1.5f, ShootsFor = 2.1f, Follows = 1.15f, Closes = 0.8f, HoldsFor = 2.3f;
        /// Where a bulb's light is on the ground now.
        Vector3 Lit(Arm a) => OnGround(Vector3.Lerp(a.from, a.to, a.clock / ShootsFor));

        Vector4 Pose(Arm a, float t)
        {
            float c = all_ + a.slot * 1.7f, over = 3.4f * Mathf.Pow(Mathf.Max(0f, 1f - t * 4f), 2f), sin = Mathf.Sin(t * Mathf.PI);
            // Its end is where it reaches, and it bends up on the way there.
            Vector4 To(float arch) => new Vector4(a.home + Turned(a.home, a.turn) * Mathf.SmoothStep(0f, 1f, t * 1.6f), 2.6f + (a.far - 2.6f) * t, 0.6f + (a.up - 0.6f) * t + arch * sin, 0f);
            switch (a.does)
            {
                case Does.Rears: return new Vector4(a.turn, 3f + 1.5f * t - 3.5f * t * t, 14.5f * t + 0.5f, 0f);
                case Does.Strikes: return new Vector4(a.turn, 3f + (Reach - 3f) * t, 0.5f + over, 1f);
                case Does.Lies: return a.far > 0f ? new Vector4(a.turn, 3f + (a.far - 3f) * t, 0.5f + over, 1f) : new Vector4(a.turn, 3f + (Reach - 3f) * t, 0.5f + over, 1f);
                case Does.Winds: return new Vector4(a.turn, 3f + (Reach - 5f) * t, 0.6f + over + 3.2f * t * t, 1f);
                case Does.Sweeps: return new Vector4(SweepAt(a) - a.side * 0.25f * t, 3f + (Reach - 3f) * t, 0.5f + over, 1f);
                case Does.Aims:
                case Does.Shoots: return To(2.5f) + new Vector4(0f, a.does == Does.Shoots ? 0.12f * t * Mathf.Sin(all_ * 60f) : 0f, 0f, 0f);
                case Does.Hovers: return To(5.5f) + new Vector4(0f, 0f, 0.5f * t * Mathf.Sin(all_ * 7f), 0f);
                case Does.Grabs:
                case Does.Throws: return To(4f);
                case Does.Holds: return To(3f) + new Vector4(0f, 0.5f * t * Mathf.Sin(all_ * 13f), 0.6f * t * Mathf.Sin(all_ * 9f), 0f);
                case Does.Withers: return new Vector4(a.home + 0.3f * Mathf.Sin(t * 7f + a.slot), 3f + 9f * t, 0.25f + over * 0.6f, 1f);
                default:
                    // It goes out along the ground and rises, and its bulb nods at its end.
                    return new Vector4(a.home + 0.2f * t * Mathf.Sin(c * 0.8f - t * 2.2f), 2.6f + (Out[a.slot] - 2.6f) * Mathf.Sin(t * 1.95f) / 0.95f + 0.6f * t * Mathf.Sin(c * 0.6f), 0.6f + Up[a.slot] * Mathf.Pow(t, 1.6f) + 1.2f * sin + 0.5f * t * Mathf.Sin(c * 1.1f + t * 3f), 0f);
            }
        }
        /// A strip on the ground that is about to be hit.
        void Path(Vector3 from, Vector3 to, float half, float bright) => x.glow.Lying(x.site, q => Vector3.Lerp(from, to, q), 24, half, Rose * bright);
        /// A ring on the ground.
        void Round_(Vector3 mid, float r, float half, float bright, bool burns = true) => x.glow.Lying(x.site, q => mid + Way(q * 6.2832f) * r, 40, half, Rose * bright, burns);

        void Aim(Arm a, Vector3 at, float up)
        {
            a.turn = a.home + Turned(a.home, Angle(at));
            (a.far, a.up) = (Mathf.Max(4f, Flat(at - C).magnitude), at.y - C.y + up);
        }

        void StepArm(Arm a, float dt, Vector3 you)
        {
            if (a.does == Does.Hidden) { a.look.Show(false); return; }
            a.clock += dt;
            a.hit = Mathf.Max(0f, a.hit - dt * 3f);
            float quick = 3f;
            switch (a.does)
            {
                case Does.Grows: quick = 7f; a.w = Mathf.Clamp01(a.clock / 1.1f); if (a.w >= 1f) a.Go(Does.Waits); break;
                case Does.Rears:
                    quick = 4.5f;
                    a.far = 0f;
                    // (It aims until shortly before it comes down.)
                    if (a.clock < 0.65f) a.turn += Mathf.Clamp(Turned(a.turn, Angle(you) + a.side), -1f, 1f) * Mathf.Min(1f, dt * 6f);
                    Path(C + Way(a.turn) * 4.5f, C + Way(a.turn) * (Reach + 1.5f), 1.7f, 0.25f + 0.75f * Mathf.Clamp01(a.clock / 1.3f));
                    if (a.clock > 1.35f) a.Go(Does.Strikes);
                    break;
                case Does.Strikes:
                    quick = 20f;
                    if (a.clock < 0.2f) break;
                    a.Go(Does.Lies);
                    x.game.sounds.Once("Drum", 0.7f, 0.02f);
                    x.visit.cam.Shake(Mathf.Lerp(1f, 0.25f, Flat(you - C).magnitude / 40f));
                    for (float r = 6f; r <= Reach; r += 3f) { var p = OnGround(C + Way(a.turn) * r); x.look.puffs.Burst(p, 1.2f, 9, 5f, 1f, 1.1f, Earth(0.5f)); }
                    if (Beside(a.turn, you) < 1.5f && Air(you) < 1.7f) Hurt(0.2f, C + Way(a.turn) * Vector3.Dot(Flat(you - C), Way(a.turn)));
                    if (round > 0 && waves.Count < 2) waves.Add(new Wave { at = OnGround(C + Way(a.turn) * (Reach - 4f)) });
                    break;
                case Does.Winds:
                    quick = 5f;
                    ShowSweep(a, Mathf.Clamp01(a.clock / Winds));
                    if (a.clock > Winds) { a.last = 9f; a.Go(Does.Sweeps); x.game.sounds.Once("Felt", 0.8f, 0f); }
                    break;
                case Does.Sweeps:
                {
                    quick = 32f;
                    ShowSweep(a, 1f);
                    // Where it is as far out as you are.
                    float r = Flat(you - C).magnitude;
                    int near = 0;
                    for (int i = 1; i < Points; i++) if (Mathf.Abs(a.now[i].y - r) < Mathf.Abs(a.now[near].y - r)) near = i;
                    float gap = Turned(a.now[near].x, Angle(you)) * a.side * r;
                    if (r < Reach + 1.4f && (Mathf.Abs(gap) < 0.7f || a.last < 4f && a.last > 0f && gap <= 0f && gap > -4f) && Air(you) < 0.8f) Hurt(0.18f, a.at[near]);
                    a.last = gap;
                    var tip = a.at[Points - 3];
                    if (Mathf.Repeat(a.clock, 0.05f) < dt) x.look.puffs.Burst(tip, 1f, 5, 4f, 0.9f, 1f, Earth(0.45f));
                    x.visit.cam.Shake(0.12f);
                    if (a.clock > SweepTakes) { (a.turn, a.far) = (SweepAt(a), 0f); a.Go(Does.Lies); a.clock = 0.8f; }
                    break;
                }
                case Does.Lies: quick = 26f; if (a.clock > 2.7f) a.Go(Does.Lifts); break;
                case Does.Lifts: quick = 2.6f; if (a.clock > 1.1f) a.Go(Does.Waits); break;
                case Does.Aims:
                {
                    quick = 3.6f;
                    if (a.clock < 0.6f) Line(a, you);
                    float k = Mathf.Clamp01(a.clock / AimsFor);
                    (a.far, a.up) = (8f, 10.5f);
                    Path(a.from, a.to, 1.05f, 0.2f + 0.8f * k);
                    // Light runs together in its bulb.
                    for (int i = 0; i < 5; i++) { float m = 1f - Mathf.Repeat(all_ * 1.3f + i * 0.2f, 1f), b = i * 2.4f + all_; x.glow.Orb(a.Middle + new Vector3(Mathf.Cos(b), Mathf.Sin(b * 1.7f), Mathf.Sin(b)) * 3.2f * m, 0.35f, Rose * (1.2f * k * (1f - m))); }
                    x.glow.Orb(a.Middle, 1.5f + 2.6f * k, Rose * (0.3f + 0.9f * k * k));
                    if (a.clock > AimsFor) { a.Go(Does.Shoots); x.game.sounds.Once("Stars"); }
                    break;
                }
                case Does.Shoots:
                {
                    quick = 6f;
                    var on = Lit(a);
                    var m = a.Middle;
                    float jitter = 0.85f + 0.15f * Mathf.Sin(all_ * 45f);
                    Path(on, a.to, 1.05f, 0.8f);
                    x.glow.Lying(x.site, q => Vector3.Lerp(a.from, on, q), 20, 0.7f, new Color(1f, 0.34f, 0.14f), true, 1.6f);
                    x.glow.Beam(m, on, 1.1f * jitter, Rose * 0.8f);
                    x.glow.Beam(m, on, 0.34f, Color.white * 1.5f);
                    x.glow.Orb(m, 3f * jitter, Rose);
                    x.glow.Orb(on + Vector3.up * 0.3f, 2.4f * jitter, Rose * 1.3f);
                    x.glow.Orb(on + Vector3.up * 0.3f, 0.9f, Color.white * 1.3f);
                    if (Mathf.Repeat(a.clock, 0.07f) < dt) x.look.puffs.Burst(on + Vector3.up * 0.2f, 0.4f, 3, 5f, 0.7f, 0.8f, Smoke);
                    x.visit.cam.Shake(0.16f);
                    var body = you + Vector3.up * 0.6f;
                    if ((On_(m, on, body) - body).magnitude < 1.05f) Hurt(0.2f, on);
                    if (a.clock > ShootsFor) a.Go(Does.Lifts);
                    break;
                }
                case Does.Hovers:
                {
                    quick = 5f;
                    if (a.clock < Follows) a.to = OnGround(C + Vector3.ClampMagnitude(Flat(Vector3.Lerp(a.to, you, 1f - Mathf.Exp(-7f * dt)) - C), 23f));
                    float shut = Mathf.Clamp01((a.clock - Follows) / Closes);
                    Aim(a, a.to, 6.5f - 1.2f * shut);
                    x.glow.Patch(x.site, a.to, 2.2f, Rose * (0.35f + 0.65f * shut));
                    Round_(a.to, Mathf.Lerp(3.8f, 2f, shut), 0.35f, 0.8f + 0.7f * shut);
                    x.glow.Beam(a.Middle, a.to, 0.5f, Rose * 0.12f);
                    if (a.clock > Follows + Closes) a.Go(Does.Grabs);
                    break;
                }
                case Does.Grabs:
                    quick = 21f;
                    Aim(a, a.to, 0.9f);
                    if (a.clock < 0.2f) break;
                    x.visit.cam.Shake(0.6f);
                    x.look.puffs.Burst(a.to, 1.4f, 20, 5f, 1f, 1.1f, Earth(0.5f));
                    if (holder == null && x.CanAct && Flat(you - a.to).magnitude < 1.8f && Air(you) < 2.4f)
                    {
                        holder = a;
                        (a.grip, a.from) = (2.6f, OnGround(you));
                        a.Go(Does.Holds);
                        x.game.sounds.Once("Felt");
                        x.game.hud.events.Add("It has you! <b>Burn the bulb that holds you</b>, and it lets go.", 5f, true);
                    }
                    else a.Go(Does.Lies);
                    break;
                case Does.Holds:
                    quick = 4f;
                    Aim(a, C + Way(face) * 10f, 9.5f);
                    if (holder != a) { a.Go(Does.Lifts); break; }
                    if (a.clock > HoldsFor) a.Go(Does.Throws);
                    break;
                case Does.Throws:
                    quick = 17f;
                    Aim(a, a.from, 1.3f);
                    if (a.clock < 0.3f) break;
                    a.Go(Does.Lies);
                    if (holder != a) break;
                    holder = null;
                    x.visit.player.transform.position = a.from;
                    (x.visit.player.velocity, x.visit.player.vy, x.visit.player.grounded) = (Vector3.zero, 0f, true);
                    hurtAt = -9f;
                    Hurt(0.28f, C);
                    x.game.sounds.Once("Drum");
                    x.visit.cam.Shake(1f);
                    x.look.puffs.Burst(a.from, 2f, 40, 8f, 1.4f, 1.5f, Earth(0.55f));
                    break;
                case Does.Withers:
                    quick = 3.4f;
                    a.w = Mathf.MoveTowards(a.w, 0f, dt * (a.clock < 1f ? 0.25f : 0.5f));
                    if (a.w <= 0.01f) { a.Go(Does.Hidden); a.look.Show(false); return; }
                    break;
            }
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                // (Its end comes a little after the rest, like a whip.)
                a.now[i] = Vector4.Lerp(a.now[i], Pose(a, t), 1f - Mathf.Exp(-quick * (1.25f - 0.5f * t) * dt));
                var q = a.now[i];
                float long_ = a.does == Does.Withers ? 1f : a.w, r = 3f + (q.y - 3f) * long_;
                var p = C + Way(q.x) * r;
                float ground = x.site.land.Height(p.x, p.z);
                p.y = Mathf.Max(Mathf.Lerp(C.y, ground, q.w * Mathf.Clamp01((r - 3f) / 3f)) + q.z * long_, ground + 0.3f * a.w);
                a.at[i] = p;
            }
            a.look.Show(true);
            float thick = a.w * (1f + 0.04f * Mathf.Sin(all_ * 2.1f + a.slot)) * (1f + 0.12f * a.hit), whole = Mathf.Lerp(0.72f, 1f, a.health / ArmTough);
            a.look.Put(a.at, t => thick * (t > 0.8f ? whole : 1f), Vector3.Cross(Vector3.up, Way(a.home)), C);
            if (!a.There) return;
            float beat = 0.75f + 0.25f * Mathf.Sin(all_ * 6f);
            x.glow.Orb(a.Middle, a.does == Does.Lies ? 2.3f * beat : 1.7f, Rose * (a.does == Does.Lies ? 0.75f * beat : 0.3f));
            if (a.hit > 0f) x.glow.Orb(a.Middle, 2.2f, new Color(1f, 0.5f, 0.3f) * 0.6f * a.hit);
        }

        /// You hang in its hand.
        void Carry()
        {
            if (holder == null) return;
            if (holder.does != Does.Holds && holder.does != Does.Throws || !x.CanAct) { LetGo(); return; }
            var p = x.visit.player;
            var at = holder.Middle + Vector3.down * 1.9f;
            at.y = Mathf.Max(at.y, x.site.HeightAt(at.x, at.z));
            p.transform.position = Vector3.Lerp(p.transform.position, at, holder.does == Does.Throws ? 1f : Mathf.Clamp01(holder.clock * 6f));
            (p.velocity, p.vy, p.grounded) = (Vector3.zero, 0f, false);
        }

        /// A red light behind it that beats with its heart, so that one sees it against the dark.
        void Shine()
        {
            if (state == State.Rises && clock < Bursts) return;
            var eye = x.game.cam.transform.position;
            var away = Flat(C - eye).normalized;
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(all_ * 3.1f), 3f), k = Mathf.Clamp01(grown) * thin * (0.8f + 0.2f * pulse) * (1f + 0.2f * round + 0.35f * Wild);
            var mid = C + Vector3.up * 8f;
            x.glow.Haze(mid + away * 13f, 30f, new Color(0.8f, 0.17f, 0.24f) * (0.75f * k));
            x.glow.Haze(mid + away * 12f, 15f, new Color(1f, 0.42f, 0.4f) * (0.5f * k));
        }

        // ---------- Waves and vines out of the ground ----------

        static float WaveAt(Wave w) => 0.8f + 8.5f * w.age;
        void StepWaves(float dt, Vector3 you)
        {
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i];
                w.age += dt;
                float r = WaveAt(w), k = 1f - r / 14f;
                if (k <= 0f) { waves.RemoveAt(i); continue; }
                Round_(w.at, r, 0.85f, 0.35f + 0.9f * k);
                if (Mathf.Repeat(w.age, 0.1f) < dt) for (int j = 0; j < 5; j++) { var p = OnGround(w.at + Way(R(0f, 6.283f)) * r); x.look.puffs.Burst(p, 0.3f, 2, 2f, 0.6f, 0.6f, Earth(0.4f)); }
                if (!w.hit && Mathf.Abs(Flat(you - w.at).magnitude - r) < 0.45f && Air(you) < 0.35f) { w.hit = true; Hurt(0.1f, w.at); }
            }
        }

        void StepThorns(float dt, Vector3 you)
        {
            foreach (var t in thorns)
            {
                if (t.age > 90f) { if (t.t.gameObject.activeSelf) t.t.gameObject.SetActive(false); continue; }
                float was = t.age;
                t.age += dt;
                if (t.age < 0f) { if (t.follows) t.at = OnGround(you + t.off); continue; }
                if (t.age < Shown_) { x.glow.Patch(x.site, t.at, 1.8f, Rose * (0.35f + 0.65f * t.age / Shown_));  continue; }
                t.t.position = t.at;
                float up = Mathf.Clamp01((t.age - 0.85f) / 0.1f) * (1f - Mathf.Clamp01((t.age - 1.9f) / 0.6f));
                t.t.gameObject.SetActive(up > 0.01f);
                t.t.localScale = new Vector3(0.6f + 0.4f * up, Mathf.Max(0.01f, up), 0.6f + 0.4f * up);
                if (was < Shown_) { x.look.puffs.Burst(t.at, 0.9f, 12, 7f, 0.9f, 1f, Earth(0.5f)); if (!t.hit) { x.game.sounds.Once("Felt", 0.6f, 0.25f); x.visit.cam.Shake(0.3f); } }
                if (!t.hit && t.age < 1.1f && Flat(you - t.at).magnitude < 1.25f && Air(you) < 1.6f) { t.hit = true; Hurt(0.15f, t.at); }
                if (t.age > 2.6f) t.age = 99f;
            }
        }

        // ---------- Its trunk and its head ----------

        void StepBody(float dt)
        {
            var f = Way(face);
            float sway = Mathf.Sin(all_ * 0.7f), nod = Mathf.Sin(all_ * 1.1f);
            // (Where its head is, where its neck bends down to it, and how high its back goes.)
            var right = Vector3.Cross(Vector3.up, f);
            Vector3 to = C + Vector3.up * (High - 6f + 0.35f * nod) + f * 3.2f + right * sway * 1.3f, way = (f - Vector3.up * 0.16f + right * sway * 0.12f).normalized;
            float back = 7.5f, lean = 2.6f, quick = 2.4f, wants = Inhales ? 1f : 0f;
            // (It bends down to you while it breathes in.)
            if (Inhales) { to += f * 1.6f - Vector3.up * 1.4f; way = (way - Vector3.up * 0.18f).normalized; }
            switch (state)
            {
                case State.Rises:
                {
                    // (Up like a spear, a little too far, and then it bows down to you.)
                    float k = 1f - Mathf.Pow(1f - grown, 3f), bow = Mathf.SmoothStep(0f, 1f, (clock - Bursts - 1.3f) / 1.6f);
                    to = Vector3.Lerp(C + Vector3.up * Mathf.Lerp(0.5f, High - 3.2f, k), to, bow);
                    way = Vector3.Slerp(Vector3.up, way, bow);
                    (back, lean, quick) = (Mathf.Lerp(0.5f, 6f, k), 2.6f * bow, 9f);
                    break;
                }
                case State.Sinks:
                case State.Open: (to, way, back, lean, quick) = (lowTo + Vector3.up * 0.15f * nod, (Way(Angle(lowTo)) + Vector3.up * 0.12f).normalized, 9.5f, 1f, 3.2f); wants = state == State.Open ? 1f : 0f; break;
                case State.Dies:
                    wants = 1f;
                    if (clock < 1.5f) { to = C + Vector3.up * (High - 3f) + new Vector3(Mathf.Sin(all_ * 23f), 0f, Mathf.Cos(all_ * 19f)) * 0.4f; way = (Vector3.up + f * 0.3f).normalized; }
                    else (to, way, back, lean) = (lowTo, (Way(Angle(lowTo)) * 0.6f - Vector3.up).normalized, Mathf.Lerp(9f, 1.5f, (clock - 1.5f) / 1.4f), 0f);
                    quick = 3.8f;
                    break;
            }
            if (roar > 0f) { wants = Mathf.Max(wants, 0.85f); to += new Vector3(Mathf.Sin(all_ * 37f), Mathf.Sin(all_ * 43f), Mathf.Cos(all_ * 31f)) * 0.14f; }
            var bend = to - way * 3.6f + Vector3.up * 0.8f;
            float go = 1f - Mathf.Exp(-quick * dt);
            end = Vector3.Lerp(end, to, go);
            neck = Vector3.Lerp(neck, bend, go);
            looks = Vector3.Slerp(looks, way, go).normalized;
            open = Mathf.MoveTowards(open, wants, dt * (wants > open ? 1.4f : 1.8f));
            Vector3 p0 = C + Vector3.up * 0.6f, p1 = C + Vector3.up * back - f * lean;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f), u = 1f - t;
                spine[i] = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * neck + t * t * t * (end - looks * 0.5f);
                float ground = x.site.land.Height(spine[i].x, spine[i].z) + 0.6f;
                if (t > 0.3f) spine[i].y = Mathf.Max(spine[i].y, ground);
            }
            float full = state == State.Rises ? Mathf.Lerp(0f, 1f, grown * 1.6f) : thin, pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(all_ * 3.1f), 5f);
            // (Each beat runs up its trunk.)
            trunk.Put(spine, t => full * (1f + 0.07f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(all_ * 3.1f - t * 4f), 5f)), Vector3.Cross(Vector3.up, f), C);
            head.SetPositionAndRotation(end, Quaternion.FromToRotation(Vector3.up, looks));
            head.localScale = Vector3.one * Mathf.Max(0.02f, full);
            float shake = knot.hit > 0f ? 4f * knot.hit * Mathf.Sin(all_ * 47f) : 0f, wilts = state == State.Dies ? Mathf.Clamp01((clock - 1.5f) / 2f) : 0f;
            for (int i = 0; i < petals.Count; i++)
            {
                float a = i * 30f, breath = 3f * Mathf.Sin(all_ * 1.4f + i * 1.3f);
                // The big ones stand open round its mouth, every other one a little further back; those with teeth shut it.
                float big = Mathf.LerpUnclamped(6f, i % 2 == 0 ? 76f : 88f, bloom + 0.16f * Mathf.Sin(bloom * Mathf.PI)) + breath * bloom + (roar > 0f ? 9f : 0f) + 45f * wilts;
                float small = Mathf.Lerp(-49f, 58f, Mathf.SmoothStep(0f, 1f, open)) + breath * (0.3f + open) + shake + 30f * wilts;
                petals[i].localScale = Vector3.one;
                if (!Flies(i)) Seat(petals[i], a, 1.9f, -0.15f, big + (Inhales ? 5f * Mathf.Sin(all_ * 31f + i) : 0f));
                Seat(teeth[i], a + 15f, 1.95f, 0.25f, small);
            }
            float lives = state == State.Dies ? Mathf.Clamp01(1f - (clock - 1f) / 1.6f) : 1f;
            core.localPosition = Vector3.up * Mathf.Lerp(-0.15f, 0.75f, open);
            core.localScale = Vector3.one * Mathf.Max(0.02f, lives * (1f + 0.09f * pulse) * Mathf.Lerp(0.8f, 1f, Health) * Mathf.Lerp(0.8f, 1f, open));
            var heart = core.position;
            knot.head = heart;
            if (full > 0.1f) x.glow.Haze(heart + looks * 0.6f, (2.6f + 0.8f * pulse) * (1f + open), new Color(1f, 0.16f, 0.2f) * (lives * full * (0.35f + 0.1f * open + 0.25f * pulse)));
            if (knot.hit > 0f && state != State.Dies) x.glow.Orb(heart, 3f, new Color(1f, 0.5f, 0.3f) * 0.6f * knot.hit);
            // What is left of the ball it was, is the heap it grows out of.
            if (knot.t == null) return;
            float g = state == State.Rises ? Mathf.Clamp01(grown * 3f) : 1f, swell = state == State.Rises && clock < Bursts ? 1f + 0.05f * clock * (1f + 0.5f * Mathf.Sin(all_ * (8f + 6f * clock))) : 1f, s = knot.size * (state == State.Dies ? thin : 1f) * swell;
            knot.t.position = C;
            knot.t.localScale = new Vector3(s * Mathf.Lerp(1f, 0.8f, g), s * Mathf.Lerp(1f, 0.36f, g), s * Mathf.Lerp(1f, 0.8f, g));
        }

        static void Seat(Transform t, float round, float out_, float up, float open)
        {
            var turn = Quaternion.AngleAxis(round, Vector3.up);
            t.localPosition = turn * new Vector3(0f, up, out_);
            t.localRotation = turn * Quaternion.AngleAxis(open, Vector3.right);
        }

        void OnDestroy() { foreach (var o in made) if (o != null) CellAssets.Kill(o); }
    }

    /// What the giant is made of. (Arm and trunk stand straight up, 16 high, and are bent when they are drawn.)
    public static partial class SmotherShapes
    {
        const float Tall = SmotherBoss.Points - 1f;

        /// Leaves, curls and small bulbs all over something that stands up straight.
        static void Dress(Works w, System.Random dice, System.Func<float, float> thick, int leaves, int curls, int bulbs, float big, float to)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            (Vector3 at, Vector3 way) On() { float y = R(0.06f, to), a = R(0f, 6.283f); var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); return (d * thick(y) * 0.95f + Vector3.up * y * Tall, d); }
            for (int i = 0; i < leaves; i++) { var (at, d) = On(); Leaf(w, at, d + Vector3.up * R(0.2f, 0.9f), big * R(0.7f, 1.4f)); }
            for (int i = 0; i < curls; i++) { var (at, d) = On(); Curl(w, at, d, big * R(0.3f, 0.6f), big * 0.07f); }
            for (int i = 0; i < bulbs; i++)
            {
                var (at, d) = On();
                var top = at + (d + Vector3.up * R(-0.3f, 0.5f)).normalized * big * R(0.5f, 0.9f);
                Rope(w, t => Vector3.Lerp(at, top, t), t => big * 0.07f, 3, 5);
                Bulb(w, top, (top - at).normalized, big * R(0.16f, 0.28f), R(0f, 1f) < 0.3f);
            }
        }

        public static Mesh Trunk()
        {
            var w = new Works();
            var dice = new System.Random(5);
            float Thick(float t) => Mathf.Lerp(1.75f, 0.95f, Mathf.Sqrt(t));
            Strand(w, t => Vector3.up * Tall * t, Thick, 8, 1.6f, 46, 9, 3.3f);
            // (Thinner ones wind round it the other way.)
            for (int i = 0; i < 5; i++) { float a = i * 1.257f; Rope(w, t => new Vector3(Mathf.Cos(a - t * 11f), 0f, Mathf.Sin(a - t * 11f)) * Thick(t) * 1.22f + Vector3.up * Tall * t, t => 0.17f - 0.07f * t, 60, 6); }
            Dress(w, dice, t => Thick(t) * 1.15f, 46, 14, 16, 1.5f, 0.97f);
            return w.Build("trunk of vines");
        }

        public static Mesh Arm(int number)
        {
            var w = new Works();
            var dice = new System.Random(number * 31);
            float Thick(float t) => Mathf.Lerp(0.72f, 0.27f, t);
            Strand(w, t => Vector3.up * Tall * t, Thick, 5, 2.6f, 48, 7, number * 1.3f);
            for (int i = 0; i < 2; i++) { float a = i * 3.14f + number; Rope(w, t => new Vector3(Mathf.Cos(a - t * 15f), 0f, Mathf.Sin(a - t * 15f)) * Thick(t) * 1.25f + Vector3.up * Tall * t, t => 0.1f - 0.04f * t, 56, 5); }
            Dress(w, dice, t => Thick(t) * 1.1f, 26, 9, 7, 0.95f, 0.84f);
            // Its end: vines like fingers, round a big bulb.
            w.Lamps().Ball(Vector3.up * (Tall + 0.35f), new Vector3(0.82f, 0.95f, 0.82f), 18, 13);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.0472f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var s = new Vector3(-d.z, 0f, d.x);
                Rope(w, t => d * (0.2f + 0.82f * Mathf.Sin(t * 2.75f)) + s * 0.45f * t + Vector3.up * (Tall - 1f + 2.7f * t), t => Mathf.Lerp(0.21f, 0.04f, t), 14, 6);
            }
            return w.Build("arm of vines");
        }

        static readonly Color Red = new Color(1f, 0.13f, 0.24f), Throat = new Color(0.3f, 0.02f, 0.06f), Bone = new Color(0.7f, 0.64f, 0.6f);
        static Works Shines(Works w, Color c) => w.Of(Craft.Kind.Crystal, c, true);
        static void Tooth(Works w, Vector3 at, Vector3 way, float len)
        {
            Shines(w, Bone);
            w.at = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, way.normalized), Vector3.one);
            w.Skin(6, 5, (u, v) => { float a = u * 2f * Mathf.PI, r = len * 0.15f * (1f - v) + 0.004f; return new Vector3(Mathf.Cos(a) * r, len * v, Mathf.Sin(a) * r); }, v => Vector3.up * len * v);
            w.at = Matrix4x4.identity;
        }

        /// Its mouth: a ring of wound vines with teeth, a red throat, and a black cup behind it.
        public static Mesh Mouth()
        {
            var w = new Works();
            var dice = new System.Random(9);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            w.Felt().Ball(Vector3.down * 0.75f, new Vector3(2.05f, 1.15f, 2.05f), 24, 12);
            Shines(w, Throat).Ball(Vector3.up * 0.05f, new Vector3(1.9f, 0.42f, 1.9f), 24, 8);
            Vector3 On(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            for (int i = 0; i < 4; i++) { float own = i * 1.571f; Rope(w, t => { float a = t * 2f * Mathf.PI, b = a * 7f + own; return On(a, 2.05f + 0.24f * Mathf.Cos(b), 0.22f + 0.24f * Mathf.Sin(b)); }, t => 0.2f, 90, 7); }
            for (int i = 0; i < 26; i++) { float a = i * 0.24166f; Tooth(w, On(a, 1.92f, 0.3f), On(a, -1f, i % 2 == 0 ? 0.35f : 0.05f), R(0.55f, 0.85f)); }
            for (int i = 0; i < 12; i++) { float a = i * 0.5236f + R(-0.1f, 0.1f); Curl(w, On(a, 1.9f, -0.7f), On(a, 1f, -0.6f), R(0.35f, 0.6f), 0.1f); Leaf(w, On(a + 0.2f, 1.7f, -1f), On(a + 0.2f, 1f, -0.4f), R(1.2f, 2f)); }
            return w.Build("mouth of the flower");
        }
        /// The heart in it.
        public static Mesh Core()
        {
            var w = new Works();
            Shines(w, Red).Ball(Vector3.zero, new Vector3(1.12f, 1.12f, 1.12f), 28, 20);
            for (int i = 0; i < 6; i++) { float a = i * 1.0472f; Rope(w, t => { float b = t * 2.2f - 1.57f; return Vector3.up * 1.14f * Mathf.Sin(b) + new Vector3(Mathf.Cos(a + t * 0.9f), 0f, Mathf.Sin(a + t * 0.9f)) * 1.14f * Mathf.Cos(b); }, t => 0.09f * (1f - 0.7f * t), 16, 5); }
            return w.Build("heart in the flower");
        }
        /// A petal: vines side by side, wide in its middle and pointed at its end (away from the middle of the flower is z).
        public static Mesh Petal(float len, float wide, bool teeth)
        {
            var w = new Works();
            const int many = 9;
            Vector3 On(float t, float s) => new Vector3(s * wide * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Lerp(0.09f, 1f, t), 0.75f)), len * t, 0.16f * len * Mathf.Sin(Mathf.PI * t) - 0.2f * len * t * t - 0.12f * wide * s * s);
            for (int i = 0; i < many; i++) { float s = i * 2f / (many - 1f) - 1f; Rope(w, t => On(t, s) + Vector3.forward * (i % 2 == 0 ? 0.03f : 0f), t => Mathf.Lerp(wide * (Mathf.Abs(s) > 0.9f ? 0.2f : 0.165f), 0.03f, t * t), 18, 6); }
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 7; i++)
                {
                    float t = 0.24f + i * 0.1f;
                    if (teeth) Tooth(w, On(t, s), new Vector3(s, 0.45f, -0.75f), len * 0.13f * (1.25f - t));
                    else if (i % 2 == 0) { var a = On(t, s); Rope(w, k => a + new Vector3(s * 0.5f * k, 0.35f * k, 0.1f * k), k => 0.1f * (1f - k) + 0.008f, 4, 5); }
                }
            if (!teeth) Curl(w, On(0.97f, 0f), Vector3.forward, 0.28f, 0.06f);
            return w.Build("petal of vines");
        }
        /// What bursts out of the ground.
        public static Mesh Thorn()
        {
            var w = new Works();
            for (int i = 0; i < 4; i++) { float a = i * 1.571f; Rope(w, t => new Vector3(Mathf.Cos(a + t * 5f), 0f, Mathf.Sin(a + t * 5f)) * 0.42f * (1f - t) + Vector3.up * (5.4f * t - 0.4f), t => Mathf.Lerp(0.4f, 0.02f, t), 20, 7); }
            for (int i = 0; i < 5; i++) { float a = i * 1.257f; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); Rope(w, t => d * (0.4f + 1.1f * t) + Vector3.up * (0.7f * Mathf.Sin(t * 2.6f) - 0.1f), t => 0.16f * (1f - t) + 0.01f, 7, 5); }
            return w.Build("thorn of vines");
        }
    }
}

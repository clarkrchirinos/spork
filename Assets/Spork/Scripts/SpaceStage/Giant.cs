using System.Collections.Generic;
using Spork.Cell;
using Spork.UI;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// One of the three giants of the Smother: the great flower (SmotherBoss), the one with many heads (ManyHeads) and the spider (Spider). What all of them share: vines that bend, their opening scene,
    /// marks on the ground before something hits, and green lights that heal.
    public abstract partial class Giant : MonoBehaviour
    {
        /// Something of it that your weapons and your allies can reach.
        public interface ILimb : ITarget { }

        /// Vines are drawn along so many points (see WorksBend in Works.shader).
        public const int Points = 17;

        // ---------- What each of them has of its own ----------

        /// Its name on the bar at the top, and the names of its stages.
        public abstract string Title { get; }
        public abstract IReadOnlyList<string> StageNames { get; }
        /// When its name appears in its opening scene.
        public abstract float NameAt { get; }
        public abstract void Wake();
        public abstract void Step(float dt, bool out_);
        /// Its heart has just been burnt a little; and its heart is out.
        public abstract void Burnt();
        public abstract void Die();
        /// What to do now, for the top of the screen; and what you are told when you shoot at a heart that is shut.
        public abstract string Way();
        public abstract string ShutSays { get; }
        /// Its heart can be burnt.
        public abstract bool Bare { get; }
        /// It can't be brought lower than this in this stage.
        public abstract float Floor { get; }
        /// It is awake, and you are where it can get at you.
        public abstract bool Near { get; }
        /// How hard it hits now.
        protected abstract float Hard { get; }
        /// It has you in its hand.
        protected virtual bool Held => false;
        /// Its heart can be shot at though it is shut, and something happens then.
        public virtual bool Gapes => false;
        /// How well its heart burns right now.
        public virtual float Burns => 1f;
        public virtual void Choke(float power) { }
        /// Everything of it that can be hit, except its heart.
        public abstract void Reach_(List<ITarget> to);
        /// Something is about to hit that place: which way is out of it. (For the checks.)
        public abstract Vector3? Danger(Vector3 p, out bool jump);
        /// It is awake, and the fight goes on.
        public bool On => state != State.Sleeps && state != State.Dies;
        /// Its name and how much of it is left are to be seen.
        public bool Shown => On && (state != State.Rises || clock > NameAt);

        // ---------- What they share ----------

        /// Where to burn, and where it will hit: rose, not yellow.
        protected static readonly Color Rose = new Color(1f, 0.36f, 0.46f), Pale = new Color(0.78f, 0.8f, 0.92f), Smoke = new Color(0.12f, 0.12f, 0.14f, 0.7f);

        public enum State { Sleeps, Rises, Fights, Sinks, Open, Shuts, Dies }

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

        protected float all_, face, roar, hurtAt = -9f;
        protected Vector3 view, viewTo;
        protected SmotherGround all;
        protected Explore x;
        protected SmotherGround.Part knot;
        public State state;
        public int round;
        public float clock;
        protected readonly List<Object> made = new List<Object>();
        protected HoldToSkip skip;
        protected System.Random dice;
        /// (For the checks and the pictures: it does nothing by itself.)
        public bool still;
        protected readonly HashSet<char> told = new HashSet<char>();

        protected float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        protected static Vector3 Way(float a) => new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        protected Vector3 C => knot.at;
        /// Where it stands now.
        public virtual Vector3 Spot => C;
        /// It bursts out of the ground, and you can only watch.
        public bool Scene { get; protected set; }
        /// How much of it is left.
        public float Health => knot.health / knot.most;

        // ---------- What it is made of ----------

        protected T Own<T>(T o) where T : Object { if (!made.Contains(o)) made.Add(o); return o; }
        protected Bent Bend(string name, Mesh m, Material look)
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
        protected Transform Stiff(string name, Mesh m, Material look, Transform under)
        {
            var t = new GameObject(name).transform;
            t.SetParent(under, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = Own(m);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = look;
            return t;
        }
        protected void Go(State s) { (state, clock) = (s, 0f); }
        /// A petal in its place round the middle of a flower (up: y), opened so far.
        protected static void Seat(Transform t, float round, float out_, float up, float open)
        {
            var turn = Quaternion.AngleAxis(round, Vector3.up);
            t.localPosition = turn * new Vector3(0f, up, out_);
            t.localRotation = turn * Quaternion.AngleAxis(open, Vector3.right);
        }

        // ---------- The view in its opening scene ----------

        /// A place to look at it from, with nothing in between: so far away on your side of it, and so high.
        protected Vector3 From(float far, float high, float turn)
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
        protected void Look(Vector3 from, Vector3 to, float quick, float dt)
        {
            float k = 1f - Mathf.Exp(-quick * dt);
            (view, viewTo) = (Vector3.Lerp(view, from, k), Vector3.Lerp(viewTo, to, k));
        }

        // ---------- What it does to you ----------

        /// The dust it throws up: dark, as the ground is here.
        protected static Color Earth(float thick) => new Color(0.24f, 0.2f, 0.24f, thick);
        /// How much each of its attacks has hurt you. (For the checks.)
        public readonly Dictionary<string, float> hurts = new Dictionary<string, float>();
        protected void Hurt(float much, Vector3 from, [System.Runtime.CompilerServices.CallerMemberName] string by = "")
        {
            if (all_ - hurtAt < 0.9f || !x.CanAct) return;
            much *= Hard;
            hurts[by] = (hurts.TryGetValue(by, out float was) ? was : 0f) + much;
            hurtAt = all_;
            x.Struck(much, from);
        }
        protected float Angle(Vector3 p) { var d = p - C; return Mathf.Atan2(d.x, d.z); }
        protected static float Turned(float from, float to) => Mathf.DeltaAngle(from * Mathf.Rad2Deg, to * Mathf.Rad2Deg) * Mathf.Deg2Rad;

        protected Vector3 OnGround(Vector3 p) { p.y = x.site.HeightAt(p.x, p.z); return p; }
        /// How far above the ground you are.
        protected float Air(Vector3 you) => you.y - x.site.HeightAt(you.x, you.z);
        /// The point of a line nearest to p.
        protected static Vector3 On_(Vector3 a, Vector3 b, Vector3 p) { var d = b - a; return a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(1e-5f, d.sqrMagnitude)); }
        protected void Once(char what, string say) { if (told.Add(what) && !still) x.game.hud.events.Add(say, 7f, true); }
        /// A strip on the ground that is about to be hit.
        protected void Path(Vector3 from, Vector3 to, float half, float bright) => x.glow.Lying(x.site, q => Vector3.Lerp(from, to, q), 24, half, Rose * bright);
        /// A ring on the ground.
        protected void Round_(Vector3 mid, float r, float half, float bright, bool burns = true) => x.glow.Lying(x.site, q => mid + Way(q * 6.2832f) * r, 40, half, Rose * bright, burns);

        // ---------- Lights ----------

        /// What a burnt bulb leaves: a green light that does you good.
        public class Gift { public Vector3 at; public float age, much; }
        public readonly List<Gift> gifts = new List<Gift>();
        static readonly Color Life = new Color(0.4f, 1f, 0.6f);

        protected void Leave(Vector3 at, float much)
        {
            var o = Flat(at - C);
            gifts.Add(new Gift { at = OnGround(C + o.normalized * Mathf.Clamp(o.magnitude, 9f, 15f)), much = much });
            if (much > 0.1f) Once('+', "A burnt bulb leaves <b>a green light</b>. It does you good: go and get it.");
        }
        protected void StepGifts(float dt, Vector3 you)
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
                bool took = x.CanAct && !Held && f.age > 0.4f && Flat(you - f.at).magnitude < 2f && Air(you) < 3f && x.visit.player.health < 0.995f;
                if (!took && f.age < 20f) continue;
                gifts.RemoveAt(i);
                if (!took) continue;
                x.visit.player.Heal(f.much);
                x.sparks.Glint(p, 2.5f, Life);
                x.game.sounds.Once("Find", 0.7f);
            }
        }

        void OnDestroy() { foreach (var o in made) if (o != null) CellAssets.Kill(o); }
    }
}

using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// Something your weapons can reach: an animal, or a stone of a challenge.
    public interface ITarget
    {
        Vector3 Middle { get; }
        float Round { get; }
        bool There { get; }
        /// power: 1 is a star of the slinger. from: where it came from.
        void Hit(float power, Vector3 from, Weapon with);
        /// Caught in a bubble. False: it is too big for that, and the bubble bursts.
        bool Catch(float secs);
        /// Thrown back.
        void Push(Vector3 by);
    }

    /// One animal of a planet.
    public class Beast : ITarget
    {
        public enum State { Stand, Graze, Go, Look, Flee, Chase, Rear, Held, Fall, Down, Follow, Gone }
        public BeastKind kind;
        public CreatureBody body;
        public Beasts all;
        public State state;
        public float size, health, most, clock, left, speed, radius, high, over, dizzy;
        public Vector3 home, goal, push, way = Vector3.forward;
        public bool angry, hidden;
        /// (The little one of a challenge: whom it runs after, and how far off it still sees them.)
        public System.Func<Vector3?> follows;
        float pace, stuck, owed, fell, vy;
        readonly List<Renderer> small = new List<Renderer>();
        bool drawnSmall = true;

        public Transform T => body.transform;
        public Vector3 At { get => T.position; set => T.position = value; }
        public Vector3 Middle => At + Vector3.up * high * 0.55f;
        public float Round => Mathf.Max(radius, high * 0.4f);
        public bool There => state != State.Down && state != State.Gone && body != null && !hidden;
        public bool Flies => kind.way == BeastKind.Way.Floats;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public Beast(Beasts a, BeastKind k, float size, Vector3 at, Transform under)
        {
            (all, kind, this.size) = (a, k, size);
            body = new GameObject(k.name).AddComponent<CreatureBody>();
            body.transform.SetParent(under, false);
            body.Build(k.design);
            if (k.tall > 0f) this.size = size = size * k.tall / Mathf.Max(0.3f, body.Height);
            if (k.arms) body.armReach = 1f;
            T.localScale = Vector3.one * size;
            // (No leg reaches down a cliff.)
            body.groundAt = p => Mathf.Clamp(a.site.HeightAt(p.x, p.z), T.position.y - 0.55f * size, T.position.y + 0.55f * size);
            home = goal = at;
            At = at;
            way = Quaternion.Euler(0f, a.R(0f, 360f), 0f) * Vector3.forward;
            T.rotation = Quaternion.LookRotation(way);
            high = body.Height * size;
            radius = Mathf.Max(0.3f, Mathf.Max(body.Skin.MaxWidth, body.Skin.Length * 0.28f) * size);
            speed = CreatureStats.From(k.design).speed * Mathf.Lerp(1f, size, 0.3f) * (k.fierce ? 1.05f : 1f) * k.pace;
            if (Flies) speed = (4f + size) * k.pace;
            most = health = Mathf.Min(12f, 1.4f + size * 1.8f);
            // (Those of the Smother hang low, heavy as they are.)
            over = !Flies ? 0f : k.felt ? 0.7f : a.R(2.5f, 7f) + size * 1.5f;
            clock = a.R(0f, 50f);
            left = a.R(0.5f, 5f);
            foreach (var r in body.GetComponentsInChildren<Renderer>()) if (r.bounds.size.magnitude < 0.22f * size) small.Add(r);
            if (Flies) At += Vector3.up * over;
            body.Tick(0f, 0f);
            body.Animate(clock);
        }

        // ---------- What happens to it ----------

        public void Hit(float power, Vector3 from, Weapon with)
        {
            if (!There) return;
            body.bounce = 1f;
            // (The peaceful ones only get a fright, and so does whoever is with them.)
            if (!kind.fierce) { all.Scare(At, 16f + size * 2f, from); return; }
            health -= power;
            angry = true;
            if (health <= 0f) Beaten(); else if (state != State.Held && state != State.Fall) Go(State.Chase, 20f);
        }

        /// It lies down, by itself.
        public void Fall() { if (!There) return; Go(State.Down, 1.6f); fell = 0f; }
        void Beaten() { Go(State.Down, 1.6f); fell = 0f; all.beaten++; }

        public bool Catch(float secs)
        {
            if (!There || kind.Giant || state == State.Held) return false;
            Go(State.Held, secs);
            return true;
        }

        public void Push(Vector3 by)
        {
            if (!There || state == State.Held) return;
            push += by / Mathf.Max(0.6f, size);
            dizzy = 1f;
        }

        public void Run(Vector3 from)
        {
            if (!There || state == State.Held || state == State.Fall || follows != null) return;
            var away = Flat(At - from);
            if (away.sqrMagnitude < 0.01f) away = way;
            goal = At + Quaternion.Euler(0f, all.R(-35f, 35f), 0f) * away.normalized * 40f;
            Go(State.Flee, all.R(3.5f, 6f));
        }

        /// It stays where it is, whatever happens. (Until follows is null again.)
        public void Wait() { follows = () => null; body.lean = Vector3.zero; push = Vector3.zero; Go(State.Follow, 1f); }
        public void Forget() { angry = false; if (state == State.Chase || state == State.Rear || state == State.Follow) { body.lean = Vector3.zero; goal = home; Go(State.Go, 12f); } }
        void Go(State s, float secs) { (state, left, stuck) = (s, secs, 0f); }

        // ---------- What it does ----------

        /// eye: where the picture is taken from (what is far off moves less often). player: may be null (nobody is outside).
        public void Step(float dt, Vector3 eye, LandPlayer player)
        {
            if (state == State.Gone || hidden) return;
            float away = (At - eye).magnitude;
            owed += dt;
            // (Far ones think and move a few times a second.)
            if (owed < (away > 170f ? 0.12f : away > 90f ? 0.045f : 0f)) return;
            dt = Mathf.Min(owed, 0.2f);
            owed = 0f;
            clock += dt;
            left -= dt;
            dizzy = Mathf.Max(0f, dizzy - dt);
            body.bounce = Mathf.Max(0f, body.bounce - dt * 2f);
            bool close = away < 42f + size * 14f;
            if (close != drawnSmall) { drawnSmall = close; foreach (var r in small) if (r != null) r.enabled = close; }

            float want = 0f;
            Vector3 to = way;
            var you = player != null ? player.transform.position : Vector3.one * 9999f;
            float dist = Flat(you - At).magnitude;
            switch (state)
            {
                case State.Held: Hold(dt); return;
                case State.Fall: Drop(dt); return;
                case State.Down: Lie(dt); return;
                case State.Follow:
                case State.Stand:
                case State.Graze:
                case State.Look:
                case State.Go:
                    if (follows != null) { Follow(ref want, ref to); break; }
                    if (Notice(player, dist)) break;
                    if (state == State.Go)
                    {
                        to = Flat(goal - At);
                        want = 0.38f;
                        if (to.magnitude < 1.5f + radius || left <= 0f || stuck > 0.7f) Rest();
                    }
                    else if (state == State.Look) { to = Flat(you - At); if (left <= 0f || dist > 26f) Rest(); }
                    else if (left <= 0f) Wander();
                    break;
                case State.Flee:
                    to = Flat(goal - At);
                    want = 1f;
                    if (left <= 0f || to.magnitude < 3f) { home = At; Rest(); }
                    else if (stuck > 0.4f) { goal = At + Quaternion.Euler(0f, all.R(60f, 300f), 0f) * way * 25f; stuck = 0f; }
                    break;
                case State.Chase:
                {
                    to = Flat(you - At);
                    want = 1f;
                    float reach = radius + (player != null ? player.Radius : 0f) + 0.7f * Mathf.Sqrt(size);
                    if (player == null || Flat(At - home).magnitude > 55f || dist > 42f || stuck > 3f) { angry = false; goal = home; Go(State.Go, 12f); break; }
                    if (dist < reach && dizzy <= 0f && you.y - At.y < high + 1f) Go(State.Rear, 0.5f);
                    break;
                }
                case State.Rear:
                    // It rears up first, so that one can see it coming.
                    to = Flat(you - At);
                    body.lean = new Vector3(-24f * Mathf.Sin(Mathf.Clamp01((0.5f - left) / 0.5f) * Mathf.PI), 0f, 0f);
                    if (left > 0f) break;
                    body.lean = Vector3.zero;
                    if (player != null && dist < radius + player.Radius + 1.1f * Mathf.Sqrt(size) && you.y - At.y < high + 1f) all.Bite(this, player);
                    Go(State.Chase, 9f);
                    dizzy = 0.8f;
                    break;
            }
            Move(dt, to, dizzy > 0f && state != State.Flee ? 0f : want, player);
            // It looks at you when you are near.
            body.lookAt = close && dist < 20f + size * 3f && player != null ? you + Vector3.up * 0.9f : (Vector3?)null;
            body.nod = Mathf.MoveTowards(body.nod, state == State.Graze && close && away < 45f + size * 6f ? 46f : 0f, dt * 50f);
            body.Tick(dt, pace / size);
            body.Animate(clock);
        }

        bool Notice(LandPlayer p, float dist)
        {
            if (p == null) return false;
            if (kind.fierce && (angry || dist < 13f + size * 2f) && p.health > 0f && Flat(p.transform.position).magnitude > 17f) { Go(State.Chase, 20f); return true; }
            if (kind.fierce) return false;
            // The small ones run when somebody races at them; others come to have a look.
            bool rush = p.Sprinting && Vector3.Dot(p.velocity, Flat(At - p.transform.position)) > 0f;
            if (size < 1.2f && dist < (rush ? 11f : 3.2f)) { all.Scare(At, 7f, p.transform.position); return true; }
            if (state != State.Look && dist < 11f + size * 2f && clock - lookedAt > 24f) { lookedAt = clock; Go(State.Look, all.R(3f, 6f)); return true; }
            return false;
        }
        float lookedAt = -99f;

        void Rest() { bool eats = kind.way == BeastKind.Way.Grazes || kind.way == BeastKind.Way.Trundles || all.R(0f, 1f) < 0.4f; Go(eats && !Flies ? State.Graze : State.Stand, Flies ? 0.1f : all.R(3f, 9f)); }

        void Wander()
        {
            for (int i = 0; i < 8; i++)
            {
                float a = all.R(0f, 6.283f), r = all.R(5f, Flies ? 60f : 16f + size * 5f);
                var p = home + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (Flat(p).magnitude < 25f + radius || Flat(p).magnitude > Landforms.Walk - 6f) continue;
                if (!Flies && (all.site.land.Depth(p.x, p.z) > 0.2f || !all.site.land.reached[Landforms.CellOf(p.x, p.z)])) continue;
                goal = p;
                Go(State.Go, 6f + r / Mathf.Max(0.5f, speed * 0.38f));
                return;
            }
            Go(State.Stand, 2f);
        }

        void Follow(ref float want, ref Vector3 to)
        {
            state = State.Follow;
            if (!(follows() is Vector3 p)) return;
            to = Flat(p - At);
            float far = to.magnitude;
            want = far > 2.2f ? Mathf.Clamp01((far - 1.6f) / 4f) * 1.5f : 0f;
            // (It hops over whatever is in its way.)
            if (stuck > 1.2f) { stuck = 0f; At = all.site.HeightAt(At.x + to.normalized.x * 2f, At.z + to.normalized.z * 2f) is float h ? new Vector3(At.x + to.normalized.x * 2f, h, At.z + to.normalized.z * 2f) : At; }
        }

        void Move(float dt, Vector3 to, float want, LandPlayer player)
        {
            pace = Mathf.Lerp(pace, want * speed, 1f - Mathf.Exp(-(size > 3f ? 2f : 5f) * dt));
            if (to.sqrMagnitude > 0.01f && (want > 0f || state == State.Look || state == State.Rear || state == State.Chase))
                way = Vector3.RotateTowards(way, to.normalized, (size > 3f ? 55f : 200f) * Mathf.Deg2Rad * dt, 1f);
            way = Flat(way).normalized;
            push = Vector3.Lerp(push, Vector3.zero, 1f - Mathf.Exp(-3f * dt));
            var by = way * (pace * dt) + push * dt + all.Apart(this) * dt;
            if (by.sqrMagnitude > 1e-8f)
            {
                var from = At;
                Vector3 p;
                if (Flies)
                {
                    p = from + by;
                    if (Flat(p).magnitude > Landforms.Walk) p = Flat(p).normalized * Landforms.Walk + Vector3.up * p.y;
                }
                else p = all.site.Move(from, from + by, Mathf.Min(radius * 0.7f, 1.6f), false);
                if (want > 0f) stuck = Flat(p - from).magnitude < by.magnitude * 0.35f ? stuck + dt : Mathf.Max(0f, stuck - dt * 2f);
                At = p;
            }
            float ground = all.site.HeightAt(At.x, At.z);
            if (all.site.land.water || all.site.land.clouds) ground = Mathf.Max(ground, Flies ? 0f : -Landforms.Wade);
            if (Flies)
            {
                float y = ground + over + Mathf.Sin(clock * 0.7f) * 0.6f * size;
                At = new Vector3(At.x, Mathf.Lerp(At.y, y, 1f - Mathf.Exp(-1.4f * dt)), At.z);
                T.rotation = Quaternion.Slerp(T.rotation, Quaternion.LookRotation(way + Vector3.up * Mathf.Cos(clock * 0.7f) * 0.12f), 1f - Mathf.Exp(-5f * dt));
                body.walk = Mathf.Lerp(0.55f, 1f, pace / speed);
                return;
            }
            // Hopping: up and down in bows.
            float jump = 0f;
            if (kind.way == BeastKind.Way.Hops && pace > 0.3f) { jump = Mathf.Abs(Mathf.Sin(clock * (5.2f / Mathf.Sqrt(size)) * 0.8f)) * 0.42f * size * Mathf.Clamp01(pace / (speed * 0.4f)); }
            body.airborne = jump > 0.12f * size;
            At = new Vector3(At.x, ground + jump, At.z);
            var up = kind.way == BeastKind.Way.Winds || kind.way == BeastKind.Way.Crawls || size > 3f ? Vector3.Slerp(Vector3.up, all.site.land.Normal(At.x, At.z, 1f + radius * 0.4f), size > 3f ? 0.25f : 0.8f) : Vector3.up;
            var face = Vector3.ProjectOnPlane(way, up);
            T.rotation = Quaternion.Slerp(T.rotation, Quaternion.LookRotation(face, up), 1f - Mathf.Exp(-9f * dt));
            body.walk = Mathf.Clamp01(pace / speed);
        }

        void Hold(float dt)
        {
            // In its bubble it rises and turns slowly.
            float ground = all.site.HeightAt(At.x, At.z);
            At = Vector3.Lerp(At, new Vector3(At.x, ground + 2.6f + Mathf.Sin(clock * 1.6f) * 0.25f, At.z), 1f - Mathf.Exp(-1.8f * dt));
            T.rotation = Quaternion.Euler(Mathf.Sin(clock * 0.9f) * 24f, 50f * dt, Mathf.Sin(clock * 0.7f) * 26f) * Quaternion.Euler(0f, T.eulerAngles.y, 0f);
            body.airborne = true;
            body.walk = 0.6f;
            body.Tick(dt, 1f);
            body.Animate(clock);
            if (left <= 0f) { vy = 0f; Go(State.Fall, 3f); }
        }

        void Drop(float dt)
        {
            vy -= 14f * dt;
            At += Vector3.up * vy * dt;
            float ground = all.site.HeightAt(At.x, At.z);
            body.Animate(clock);
            if (At.y > ground && left > 0f) return;
            At = new Vector3(At.x, ground, At.z);
            body.airborne = false;
            body.bounce = 1f;
            dizzy = 1.6f;
            all.Thump(this);
            if (kind.fierce) { health -= 1.5f; if (health <= 0f) { Beaten(); return; } Go(State.Chase, 9f); }
            else { Go(State.Stand, 1f); all.Scare(At, 8f, At + way); }
        }

        void Lie(float dt)
        {
            // It falls over, and is gone in a shimmer.
            fell = Mathf.Min(1f, fell + dt * 2.2f);
            float ground = all.site.HeightAt(At.x, At.z);
            float k = fell * fell;
            T.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, 86f * k);
            float low = ground + radius * 0.6f * k;
            At = new Vector3(At.x, Flies ? Mathf.Max(low, At.y - 9f * dt) : low, At.z);
            body.walk = 0f;
            body.Animate(clock);
            if (left < 0.5f) T.localScale = Vector3.one * size * Mathf.Clamp01(left / 0.5f);
            if (left > 0f) return;
            all.Shimmer(this);
            Go(State.Gone, 0f);
            T.gameObject.SetActive(false);
        }
    }

    /// All animals of the place where you walk. They are made a few at a time while the ship comes down.
    public class Beasts : MonoBehaviour
    {
        public PlanetPlan plan;
        public Site site;
        public List<BeastKind> kinds;
        public readonly List<Beast> all = new List<Beast>();
        public LandLook look;
        public int beaten;
        /// You were bitten: how much, and by whom.
        public System.Action<float, Vector3> bitten;
        /// Nobody of them bites (while a check looks at something else).
        public static bool tame;
        readonly Queue<System.Action> waiting = new Queue<System.Action>();
        System.Random dice;

        public float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);

        public static Beasts Begin(Site s, Transform under)
        {
            var b = new GameObject("Animals").AddComponent<Beasts>();
            b.transform.SetParent(under, false);
            (b.site, b.plan, b.kinds) = (s, s.plan, BeastKinds.Of(s.plan));
            // Where the Smother has grown into a thicket, it has taken the animals, too.
            if (s.plan.felt >= (int)Smother.Grown.Thicket) b.kinds = b.kinds.ConvertAll(BeastKinds.Taken);
            b.dice = new System.Random(s.plan.Key * 31 + 7);
            foreach (var k in b.kinds) b.Settle(k);
            return b;
        }

        void Settle(BeastKind k)
        {
            // The first herd near the ship, the giants a little farther off, where one sees them well.
            var mid = Explore.Spot(site, dice, k.Giant ? 62f : k.fierce ? 85f : 34f, k.Giant ? 125f : k.fierce ? 165f : 72f + k.number * 26f, k.Giant ? 2f : 1f) ?? Explore.Spot(site, dice, 30f, 200f, 0.5f);
            if (mid == null) return;
            var taken = new List<Vector3>();
            for (int i = 0; i < k.many; i++)
            {
                Vector3 at = mid.Value;
                for (int t = 0; t < 12; t++)
                {
                    float a = R(0f, 6.283f), r = (i == 0 ? 0f : R(2f, 6f) + t * 0.3f) * Mathf.Max(1f, k.size);
                    at = mid.Value + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    if (new Vector2(at.x, at.z).magnitude < Landforms.Walk - 5f && site.land.reached[Landforms.CellOf(at.x, at.z)] && site.land.Depth(at.x, at.z) < 0f && !taken.Exists(o => (o - at).magnitude < 2.1f * Mathf.Max(0.8f, k.size))) break;
                    at = mid.Value;
                }
                taken.Add(at);
                at.y = site.HeightAt(at.x, at.z);
                float own = k.size * (i == 0 ? 1f : R(0.78f, 1.08f));
                waiting.Enqueue(() => all.Add(new Beast(this, k, own, at, transform)));
            }
        }

        public bool Ready => waiting.Count == 0;
        public bool Raise(float ms)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (waiting.Count > 0 && watch.Elapsed.TotalMilliseconds < ms) waiting.Dequeue()();
            return Ready;
        }

        /// One more, for a challenge.
        public Beast Add(BeastKind k, float size, Vector3 at) { var b = new Beast(this, k, size, at, transform); all.Add(b); return b; }

        public void Step(float dt, Vector3 eye, LandPlayer player)
        {
            foreach (var b in all) b.Step(dt, eye, player);
            if (player == null) return;
            // Nobody stands in anybody.
            foreach (var b in all)
            {
                if (!b.There || b.Flies || b.state == Beast.State.Held) continue;
                var d = player.transform.position - b.At;
                if (d.y > b.high || d.y < -2f) continue;
                d.y = 0f;
                float room = b.radius * (b.size > 3f ? 0.45f : 0.7f) + player.Radius * 0.6f, far = d.magnitude;
                if (far > room || far < 1e-3f) continue;
                if (b.size < 1f) b.push += -d / far * 3f;
                else player.transform.position = site.Move(player.transform.position, player.transform.position + d / far * Mathf.Min(room - far, 5f * dt), player.Radius * 0.5f, !player.grounded);
            }
        }

        /// How it keeps away from the others.
        public Vector3 Apart(Beast b)
        {
            var to = Vector3.zero;
            foreach (var o in all)
            {
                if (o == b || !o.There || o.Flies != b.Flies) continue;
                var d = b.At - o.At;
                d.y = 0f;
                float room = (b.radius + o.radius) * 0.85f, far = d.magnitude;
                if (far >= room) continue;
                // (Exactly in the same place: each to its own side.)
                if (far < 0.02f) (d, far) = (Quaternion.Euler(0f, all.IndexOf(b) * 77f, 0f) * Vector3.forward, 1f);
                to += d / far * (room - Mathf.Min(far, room)) * 2.5f + d / far * 0.2f;
            }
            return to;
        }

        /// Everybody peaceful near there runs away from it.
        public void Scare(Vector3 at, float round, Vector3 from) { foreach (var b in all) if (!b.kind.fierce && b.follows == null && (b.At - at).magnitude < round) b.Run(from); }

        /// Nobody is after you any more.
        public void Calm() { foreach (var b in all) b.Forget(); }

        public void Bite(Beast b, LandPlayer p) { if (!tame) bitten?.Invoke(Mathf.Min(0.24f, 0.09f + 0.05f * b.size) * (b.kind.felt ? 0.6f : 1f), b.At); }

        public void Thump(Beast b) { if (look != null) look.puffs.Burst(b.At, b.radius, 12, 2.4f, 0.9f, 0.7f, Pale(b.At, 0.45f)); }
        public void Shimmer(Beast b)
        {
            if (look == null) return;
            for (int i = 0; i < 16; i++) look.puffs.Add(b.At + new Vector3(R(-1f, 1f), R(0f, 1f), R(-1f, 1f)) * b.radius, Vector3.up * R(0.8f, 2.4f), 1.1f, 0.22f, 0.05f, new Color(1f, 0.92f, 0.6f, 0.9f), 0f, 1f);
        }
        Color Pale(Vector3 at, float a) { var c = Color.Lerp(site.land.Ground(at.x, at.z, out _), Color.white, 0.3f); c.a = a; return c; }
    }
}

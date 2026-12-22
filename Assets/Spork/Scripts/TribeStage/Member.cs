using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// One member of a tribe: it goes about its job, and walks where it is sent. A member that was sent somewhere stays
    /// there a little while and then goes back to its job; the chief has no job and stays.
    public class Member : MonoBehaviour
    {
        public enum State { Working, Ordered }

        public Village village;
        public bool chief;
        public Job job;
        public State state;
        public CreatureBody body;
        public CreatureStats stats;
        public FarBody far;
        public float size = 1f;
        /// A number of its own, so they don't all do the same thing at the same moment.
        public int seed;
        public Vector3 velocity;

        /// Where it is going, the corners on the way there, and which one is next.
        public Vector3 goal;
        public readonly List<Vector3> way = new List<Vector3>();
        int corner;
        /// It has somewhere to go but no way yet (the game finds a few each step).
        public bool WantsWay { get; private set; }
        public bool Walking => WantsWay || corner < way.Count;

        float clock, restUntil, stuck;
        int trips, stuckTimes;
        WayFinder finder;
        Island island;

        /// A chief is this much bigger than the others.
        public const float ChiefSize = 1.18f;
        /// How long a member stays where it was sent, how fast it strolls about its job, and how close counts as there.
        public const float StayTime = 6f, StrollPace = 0.5f, ArriveGap = 0.35f, CornerGap = 1.1f;
        /// Not getting on for this long: it looks for a new way. After a few times it makes do with where it is.
        const float StuckTime = 1.2f;
        const int StuckLimit = 4;
        /// How steep the ground may be in one little step. (The way itself is never steeper than a creature can climb, but
        /// the ground between two of its points can be, just a little.)
        const float StepClimb = 2f;

        public Vector3 Position => transform.position;
        public float Radius => Mathf.Max(0.3f, Mathf.Max(body.Skin.MaxWidth, body.Skin.Length * 0.3f) * size);
        public float Height => body.Height * size;
        public float Speed => stats.speed * Mathf.Lerp(1f, size, 0.3f);
        public Vector3 Middle => Position + Vector3.up * Height * 0.55f;

        public void Init(Village v, CreatureDesign design, float s, int number)
        {
            village = v;
            size = s;
            seed = number * 7919 + 13;
            finder = v.finder;
            island = v.island;
            body = gameObject.AddComponent<CreatureBody>();
            CellAssets.shareTints = true;
            try { body.Build(design); }
            finally { CellAssets.shareTints = false; }
            stats = CreatureStats.From(design);
            far = gameObject.AddComponent<FarBody>();
            far.Init(body);
            body.groundAt = p => finder.GroundY(p.x, p.z);
            transform.localScale = Vector3.one * size;
            goal = transform.position;
            clock = number * 0.61f;
            restUntil = clock + number * 0.37f % 3f;
        }

        /// The player sends it somewhere.
        public void Order(Vector3 to)
        {
            state = State.Ordered;
            restUntil = float.MaxValue;
            GoTo(to);
        }

        public void GoTo(Vector3 to)
        {
            stuckTimes = 0;
            goal = to;
            way.Clear();
            corner = 0;
            WantsWay = true;
        }

        /// Finds the way it wants. If there is none it stays where it is.
        public void FindWay()
        {
            WantsWay = false;
            corner = 0;
            stuck = 0f;
            finder.Find(Position, goal, way);
        }

        /// One moment: what to do next, a step on the way, and the body moving with it. Seen: is it in view? (Nobody sees the
        /// legs of one that isn't.)
        public void Step(float dt, bool seen)
        {
            clock += dt;
            if (!Walking) StepIdle();
            StepWalk(dt);
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            body.walk = Mathf.Clamp01(speed / Mathf.Max(0.1f, Speed));
            if (body.walk < 0.03f) body.walk = 0f;
            if (!seen) return;
            body.Tick(dt, speed / size);
            if (far.Near) body.Animate(clock);
            else far.Pose();
        }

        void StepIdle()
        {
            if (state == State.Ordered)
            {
                if (chief) return;
                if (restUntil == float.MaxValue) { restUntil = clock + StayTime; return; }
                if (clock < restUntil) return;
                state = State.Working;
            }
            else if (clock < restUntil) return;
            restUntil = clock + 1.5f + Mathf.Repeat(seed * 0.37f + trips * 1.7f, 4f);
            if (village.Errand(this, trips++, out var to)) GoTo(to);
        }

        static readonly float[] SideTurns = { 0f, 45f, -45f, 85f, -85f };

        void StepWalk(float dt)
        {
            var from = Position;
            var wish = Vector3.zero;
            if (!WantsWay && corner < way.Count)
            {
                var d = way[corner] - from;
                d.y = 0f;
                bool last = corner == way.Count - 1;
                if (d.magnitude < (last ? ArriveGap : CornerGap)) { corner++; stuck = 0f; }
                // (Slowing down for the last bit, so it doesn't run past.)
                else wish = d.normalized * Mathf.Min(state == State.Ordered ? Speed : Speed * StrollPace, last ? d.magnitude * 3f + 0.4f : 99f);
            }
            velocity = Vector3.Lerp(velocity, wish, 1f - Mathf.Exp(-7f * dt));
            if (wish == Vector3.zero && velocity.sqrMagnitude < 0.01f) velocity = Vector3.zero;
            if (velocity == Vector3.zero) return;
            var step = velocity * dt;
            var pos = from;
            foreach (float turn in SideTurns)
            {
                var side = Quaternion.Euler(0f, turn, 0f) * step;
                pos = StepTo(from, from + side);
                if (new Vector2(pos.x - from.x, pos.z - from.z).sqrMagnitude > step.sqrMagnitude * 0.2f || wish == Vector3.zero) break;
            }
            transform.position = pos;
            if (wish == Vector3.zero) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(wish), 420f * dt);
            // Is it getting nearer? If not for a while, something is in the way.
            float gain = Vector3.Dot(new Vector3(pos.x - from.x, 0f, pos.z - from.z), wish.normalized);
            stuck = gain > wish.magnitude * dt * 0.25f ? Mathf.Max(0f, stuck - dt) : stuck + dt;
            if (stuck < StuckTime) return;
            stuck = 0f;
            if (++stuckTimes < StuckLimit) { way.Clear(); WantsWay = true; }
            else { way.Clear(); corner = 0; }
        }

        /// One little step: out of trunks and rocks, never into deep water, through a wall or up a cliff.
        Vector3 StepTo(Vector3 from, Vector3 to)
        {
            if (finder.CrossesWall(from, to)) return from;
            if (!finder.OnBridge(to.x, to.z, out _))
            {
                // (As if in the air above the ground: only the trunks and rocks and the water count here.)
                to = island.Move(new Vector3(from.x, 1000f, from.z), new Vector3(to.x, from.y, to.z), Radius * 0.6f, true);
            }
            to.y = finder.GroundY(to.x, to.z);
            float run = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            return to.y - from.y > run * StepClimb + 0.02f ? from : to;
        }

        /// Pushed aside a little (by somebody walking into it).
        public void Nudge(Vector3 by)
        {
            var to = StepTo(Position, Position + by);
            transform.position = to;
        }
    }
}

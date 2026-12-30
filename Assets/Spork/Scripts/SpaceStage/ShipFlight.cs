using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// How the great ship flies: easy and forgiving. It keeps the speed you give it, levels out when you let go, slows down near planets,
    /// and slides round them and the sun instead of crashing.
    public class ShipFlight
    {
        public const float Cruise = 170f, Fastest = 1700f, TurnRate = 58f, RollRate = 80f, LevelsAfter = 0.7f;

        // ---------- What you ask for, each moment ----------
        /// Right and up, -1 to 1; round itself; faster and slower.
        public Vector2 steer;
        public float roll, gas;
        public bool boost;

        // ---------- How it flies ----------
        /// Where it is, seen from the sun.
        public Vector3 at;
        public Quaternion turn = Quaternion.identity;
        public float speed;
        /// How fast it wants to go (0..1 of its cruising speed), and how much it is boosting.
        public float throttle = 0.4f, boosting;
        /// How far it leans into its turns (only to be seen), and how it turns now (degrees a second: right, up, round).
        public float bank;
        public Vector3 turning;
        /// Is something making way for it now, or are you at the end of this star's room?
        public bool sliding, atTheEnd;

        /// This ship against the plain first one: its speed and how well it steers.
        public float quick = 1f, nimble = 1f;
        float idle;

        public Vector3 Forward => turn * Vector3.forward;
        public Vector3 Up => turn * Vector3.up;

        public void Use(Design d)
        {
            var (n, plain) = (d.Numbers(), Design.ShipStarter(Color.white).Numbers());
            quick = Mathf.Clamp(Mathf.Sqrt(n.speed / Mathf.Max(0.1f, plain.speed)), 0.85f, 1.25f);
            nimble = Mathf.Clamp(Mathf.Sqrt(n.climb / Mathf.Max(0.05f, plain.climb)), 0.85f, 1.25f);
        }

        public void LetGo() { steer = Vector2.zero; roll = gas = 0f; boost = false; }

        public void Step(float dt, StarSystem system)
        {
            if (dt <= 0f) return;
            // (Small steps, so that a hitch never takes it through anything.)
            int parts = Mathf.CeilToInt(dt / 0.034f);
            for (int i = 0; i < parts; i++) Move(dt / parts, system);
        }

        void Move(float dt, StarSystem system)
        {
            throttle = Mathf.Clamp01(throttle + gas * 0.55f * dt);
            var (near, far) = system.Nearest(at);
            float open = Mathf.Max(0f, far - near.gap);

            // ---------- Turning ----------
            var want = new Vector3(Mathf.Clamp(steer.x, -1f, 1f) * TurnRate, Mathf.Clamp(steer.y, -1f, 1f) * TurnRate * 0.85f, Mathf.Clamp(roll, -1f, 1f) * RollRate) * nimble;
            // (Very fast it turns a little less.)
            want *= Mathf.Lerp(1f, 0.6f, boosting);
            turning = Vector3.Lerp(turning, want, 1f - Mathf.Exp(-4.5f * dt));
            turn = turn * Quaternion.Euler(-turning.y * dt, turning.x * dt, -turning.z * dt);
            idle = want.sqrMagnitude > 4f ? 0f : idle + dt;
            if (idle > LevelsAfter) Level(dt, near, far);
            bank = Mathf.Lerp(bank, -turning.x * 0.42f, 1f - Mathf.Exp(-5f * dt));

            // ---------- Making way ----------
            sliding = false;
            foreach (var b in system.bodies)
            {
                var away = at - b.at;
                float gap = away.magnitude - b.radius - b.gap, band = Mathf.Max(b.radius * 0.28f + 30f, speed * 0.9f);
                if (gap > band) continue;
                away.Normalize();
                float into = -Vector3.Dot(Forward, away);
                if (into <= -0.05f) continue;
                sliding |= into > 0f;
                float k = Mathf.Clamp01(1f - gap / band);
                Toward(Along(away) + away * 0.12f, dt * (10f + 210f * k) * k * Mathf.Clamp01(into * 3f + 0.2f));
            }
            // Out where nothing is, it turns back by itself.
            float end = at.magnitude / system.star.reach;
            atTheEnd = end > 1f;
            if (atTheEnd && Vector3.Dot(Forward, at) > -0.2f * at.magnitude) Toward(-at.normalized + turn * new Vector3(0.05f, 0.1f, 0f), dt * Mathf.Lerp(40f, 160f, (end - 1f) * 5f));

            // ---------- Going on ----------
            boosting = Mathf.MoveTowards(boosting, boost ? 1f : 0f, dt * (boost ? 0.9f : 1.6f));
            float slow = Cruise * quick * throttle, fast = Mathf.Clamp(open * 0.75f, Cruise * quick * 1.25f, Fastest * quick);
            float top = Mathf.Lerp(slow, fast, boosting * boosting);
            // (Slower in good time before something it flies at.)
            speed = Mathf.Lerp(speed, top, 1f - Mathf.Exp(-(top < speed ? 2.6f : 1.5f) * dt));
            at += Forward * speed * dt;

            // It never gets nearer than this, whatever happens.
            foreach (var b in system.bodies)
            {
                var away = at - b.at;
                float least = b.radius + b.gap;
                if (away.sqrMagnitude < least * least) at = b.at + (away.sqrMagnitude < 1f ? Up : away.normalized) * least;
            }
            turn = Quaternion.Normalize(turn);
        }

        /// The way it is going, but along the ground there (straight at it: upward).
        Vector3 Along(Vector3 away)
        {
            var flat = Vector3.ProjectOnPlane(Forward, away);
            if (flat.sqrMagnitude < 0.003f) flat = Vector3.ProjectOnPlane(Up, away);
            return flat.normalized;
        }

        /// Its nose turns that way, at most by so many degrees.
        void Toward(Vector3 way, float most)
        {
            var by = Quaternion.FromToRotation(Forward, way.normalized);
            by.ToAngleAxis(out float angle, out var axis);
            if (angle > 180f) angle -= 360f;
            if (float.IsInfinity(axis.x) || Mathf.Abs(angle) < 0.01f) return;
            turn = Quaternion.AngleAxis(Mathf.Clamp(angle, -most, most), axis) * turn;
        }

        /// Its deck turns up again: away from a planet close by, or else where up is for this whole star.
        void Level(float dt, StarSystem.Body near, float far)
        {
            var up = Vector3.up;
            if (near.plan != null) up = Vector3.Slerp(up, (at - near.at).normalized, Mathf.Clamp01(1.3f - far / (near.radius * 0.8f)));
            var flat = Vector3.ProjectOnPlane(up, Forward);
            float much = flat.magnitude;
            if (much < 0.08f) return;
            float angle = Vector3.SignedAngle(Up, flat, Forward);
            float ease = Mathf.Clamp01((idle - LevelsAfter) * 1.5f);
            turn = Quaternion.AngleAxis(Mathf.Clamp(angle * 1.6f, -55f, 55f) * much * ease * dt, Forward) * turn;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// How an aircraft flies: straight over land and sea. One with wings never stops in the air, it goes round in circles; one under a
    /// balloon hangs still. Only on the airfield does it come down.
    public partial class Vehicle
    {
        public bool Air => design.Air;
        public bool Land => design.kind == 0;
        /// How high over the ground or the sea they fly.
        public const float Cruise = 12.5f;
        /// What it goes round when it has nothing to do, its place on the airfield (null: none), and whether it stands there now.
        public Vector3 hub;
        public Vector3? berth;
        public bool down;
        float bank, rise, turned, least;
        bool going;

        /// Degrees a second, how fast it goes round in circles, and how wide those are.
        float Bend => Mathf.Lerp(44f, 150f, n.climb);
        float Idle => Mathf.Clamp(n.speed * 0.5f, 5.5f, 10f);
        public float Wide => design.Hangs ? 2f : Mathf.Clamp(Idle / (Bend * Mathf.Deg2Rad) * 1.35f, 5.5f, 13f);
        float High_ => Cruise + think0 * 2.6f;
        static float Ground(SeaWorld w, float x, float z) => Mathf.Max(0f, w.Height(x, z));

        /// It is in the air at once (or stands where it is).
        public void Begin(SeaWorld world, bool stands)
        {
            (down, hub) = (stands, at);
            if (stands) berth = at; else at.y = Ground(world, at.x, at.z) + High_;
            Pose(0f);
        }

        void Pose(float dt)
        {
            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-3.5f * dt);
            bank = Mathf.Lerp(bank, down ? 0f : Mathf.Clamp(turned * (design.Hangs ? 0.12f : 0.46f), -40f, 40f), k);
            body.whirls = Mathf.MoveTowards(body.whirls, down ? 0f : Mathf.Lerp(0.8f, 1.15f, pace / Mathf.Max(1f, n.speed)), dt <= 0f ? 9f : dt * 0.8f);
            float tilt = down ? 0f : Mathf.Clamp(-rise * (design.Hangs ? 1.2f : 3.2f), -20f, 20f);
            body.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, -bank));
        }

        /// Somebody else moves it along: it only keeps its height.
        public void Pass(float dt, SeaWorld world)
        {
            float ground = Mathf.Max(Ground(world, at.x, at.z), Ground(world, at.x + Ahead.x * 14f, at.z + Ahead.z * 14f));
            rise = Mathf.Lerp(rise, Mathf.Clamp((ground + High_ + 1.5f - at.y) * 1.1f, -4.5f, 9f), 1f - Mathf.Exp(-4f * dt));
            at.y += rise * dt;
            Pose(dt);
        }

        /// Flies on for a moment.
        public void Fly(float dt, SeaWorld world)
        {
            way = null;
            if (down)
            {
                if (!wants) { (pace, rise, turned, least, going) = (0f, 0f, 0f, 0f, false); Pose(dt); return; }
                down = false;
            }
            bool landing = order == Order.Home && berth.HasValue;
            var fight = order == Order.Attack && target != null && target.Stands ? target : null;
            var p = new Vector3(at.x, 0f, at.z);
            float want, before = yaw, slide = 0f, floor = High_;
            Vector3 dir;
            if (wants)
            {
                going = true;
                if (landing) goal = berth.Value;
                var to = new Vector3(goal.x, 0f, goal.z) - p;
                float far = to.magnitude;
                if (far < (landing ? 0.5f : design.Hangs ? 2.5f : Wide))
                {
                    (wants, going, hub) = (false, false, goal);
                    if (order == Order.Go || order == Order.Home) order = Order.None;
                    if (landing && at.y - goal.y < 1.2f) { down = true; at = goal; Pose(dt); return; }
                    // (Too high still: once round, and down again.)
                    if (landing) { (wants, order) = (true, Order.Home); }
                }
                dir = far > 0.05f ? to / far : Ahead;
                float off = Mathf.Abs(Mathf.DeltaAngle(yaw, Turn(dir)));
                want = n.speed * Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(25f, 110f, off));
                if (design.Hangs) want = Mathf.Min(want, 1.5f + far * 0.6f);
                if (landing)
                {
                    // It glides down along a slope, slower and slower.
                    want = Mathf.Min(want, 1.6f + far * 0.42f);
                    floor = Mathf.Lerp(0f, High_, Mathf.InverseLerp(1.5f, 26f, far));
                    slide = Mathf.InverseLerp(16f, 5f, far);
                }
                else if (design.Hangs) slide = Mathf.InverseLerp(20f, 5f, far);
            }
            else
            {
                if (going)
                {
                    // It was stopped on its way.
                    going = false;
                    var side = Vector3.Cross(Vector3.up, Ahead) * Wide;
                    hub = (new Vector3(goal.x, 0f, goal.z) - p).magnitude < Wide * 2f ? goal : design.Hangs ? at : at + side;
                }
                if (fight != null) hub = fight.At;
                var out_ = p - new Vector3(hub.x, 0f, hub.z);
                float far = out_.magnitude;
                if (design.Hangs)
                {
                    // (In a fight it stays where it can reach the other from.)
                    float room = fight != null ? Mathf.Max(4f, n.reach * 0.75f + fight.Room) : 3f;
                    var face = foe != null && foe.Stands ? foe.At - at : fight != null ? fight.At - at : Ahead;
                    face.y = 0f;
                    dir = far > room ? -out_ / far : face.sqrMagnitude > 0.1f ? face.normalized : Ahead;
                    want = far > room ? Mathf.Min(n.speed, (far - room) * 0.7f) : 0f;
                }
                else
                {
                    var from = far > 0.1f ? out_ / far : Vector3.right;
                    var round = Vector3.Cross(Vector3.up, from) * (think0 < 0.5f ? 1f : -1f);
                    dir = (round - from * Mathf.Clamp((far - Wide) / Wide, -1f, 1.6f) * 1.3f).normalized;
                    want = Mathf.Max(Idle, Mathf.Min(n.speed, (far - Wide) * 0.8f));
                }
            }
            if (caught > 0f) want *= 0.4f;
            yaw = Mathf.MoveTowardsAngle(yaw, Turn(dir), Bend * (landing ? 1.6f : 1f) * dt);
            turned = Mathf.Lerp(turned, Mathf.DeltaAngle(before, yaw) / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-6f * dt));
            pace = Mathf.MoveTowards(pace, want, (want > pace ? 7f : 9f) * dt);
            var step = Vector3.Slerp(Ahead, dir, slide) * pace * dt;
            at += new Vector3(step.x, 0f, step.z);
            // It looks ahead, so that it is over a mountain in time.
            float ground = Ground(world, at.x, at.z), look = pace * 0.8f + 4f;
            for (int i = 1; i <= 3; i++) ground = Mathf.Max(ground, Ground(world, at.x + Ahead.x * look * i, at.z + Ahead.z * look * i) - (i - 1) * 1.5f);
            float high = landing && wants && floor < High_ ? Mathf.Max(berth.Value.y + floor, floor > 2f ? Ground(world, at.x, at.z) + floor * 0.5f : 0f) : ground + High_;
            rise = Mathf.Lerp(rise, Mathf.Clamp((high - at.y) * 1.1f, landing ? -7f : -4.5f, 9f), 1f - Mathf.Exp(-4f * dt));
            // (After it has started it comes up bit by bit.)
            least = landing ? 0.05f : Mathf.MoveTowards(least, 3f, 2.5f * dt);
            at.y = Mathf.Max(at.y + rise * dt, Ground(world, at.x, at.z) + least);
            Pose(dt);
        }
        static float Turn(Vector3 d) => d.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d).eulerAngles.y : 0f;
    }

    /// The airfield, and what is different for those who fly.
    public partial class Fleet
    {
        public const int MostAir = 6;
        static readonly Vector3[] onField = { new Vector3(3.2f, 0f, 4.1f), new Vector3(4.3f, 0f, -1.8f), new Vector3(-0.9f, 0f, 1.1f) };

        public City.Building Airfield => Works(CityKind.Airfield);
        /// The places where aircraft stand on the airfield.
        static Vector3 Stand(City.Building b, int i) => b.at + Quaternion.Euler(0f, b.yaw, 0f) * onField[i] + Vector3.up * 0.2f;

        static float Off(Vector3 d) => new Vector2(d.x, d.z).magnitude;
        /// Is this a place on an airfield of yours, near the ground?
        bool OnField(Vector3 p) => Cities.Any(c => c.buildings.Exists(b => b.kind == CityKind.Airfield && Off(b.at - p) < 7f && Mathf.Abs(b.at.y - p.y) < 2.5f));

        /// Home, down onto a free place; when all three are taken it goes round over the airfield.
        void Land(Vehicle v)
        {
            var b = Airfield;
            v.berth = null;
            Vector3 over = b != null ? b.at : City.owner == 0 ? City.at : game.towns.Held.First().At;
            if (b != null)
                for (int i = 0; i < onField.Length; i++)
                {
                    var p = Stand(b, i);
                    if (yours.Exists(o => o != v && o.Air && o.berth.HasValue && Off(o.berth.Value - p) < 2f)) continue;
                    v.berth = p;
                    break;
                }
            if (v.down && v.berth.HasValue && Off(v.at - v.berth.Value) < 1f) { v.Stop(); return; }
            v.Send(Vehicle.Order.Home, v.berth ?? over + Turn() * Vector3.forward * 5f);
        }

        /// An aircraft goes there, over everything. k: how many of them were told before it.
        void SendAir(Vehicle v, Vector3 to, int k, Vehicle.Order order)
        {
            if (order == Vehicle.Order.Home) { Land(v); return; }
            v.berth = null;
            float a = k * 2.39996f, r = 11f * Mathf.Sqrt(k);
            v.Send(order, to + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
        }

        /// How much more or less a weapon does, by who shoots at whom: from above one hits vehicles well, small shot and towers are what
        /// aircraft fear, and heavy stones mostly miss them.
        public static float Strong(Arm arm, Target by, Target hit)
        {
            if (hit is Vehicle { Air: true }) return by is Fort ? 1.5f : arm == Arm.Rattler ? 1.7f : arm == Arm.Thrower ? 0.7f : 1f;
            return by is Vehicle { Air: true } && hit is Vehicle { Land: true } ? 1.45f : 1f;
        }

        /// A thin white trail from the tips of its wings when it is quick, and a shadow of wind on the water.
        void Trail(Vehicle v, float dt, float night)
        {
            var puffs = game.look.puffs;
            if (v.down || v.pace < 11f || puffs.R(0f, 1f) > dt * v.pace * 0.9f) return;
            float side = puffs.R(0f, 1f) < 0.5f ? 1f : -1f;
            var tip = v.body.transform.TransformPoint(new Vector3(side * v.body.Size.x / v.body.Scale * 0.94f, v.body.shape.ride + 0.2f, -0.1f));
            if (!v.design.Hangs) puffs.Add(tip, -v.Ahead * 0.6f, puffs.R(0.7f, 1.2f), 0.07f, 0.2f, new Color(1f, 0.98f, 0.95f, 0.22f * (1f - night * 0.6f)));
        }
    }
}

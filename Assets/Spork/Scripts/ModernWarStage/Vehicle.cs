using System;
using System.Collections.Generic;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Something that can be attacked: a vehicle, a tower or a city hall. side: whose it is (0 is you, 1 to 12 the others).
    public abstract class Target
    {
        public int side;
        /// How much it can take, and how much of that is left.
        public float most, strength;
        public abstract Vector3 At { get; }
        public abstract Vector3 Middle { get; }
        /// How wide it is, and how high its strength is shown over it.
        public abstract float Room { get; }
        public abstract float High { get; }
        public virtual bool Stands => strength > 0f;
        /// How long ago it was last hit.
        public float sinceHit = 99f;
        /// Nobody shoots at it, and it shoots at nobody: there is peace.
        public bool calm;
        /// Somebody else's that fights on your side for now: a friend who has come to help you, or a tower of a city you help.
        public bool helps;
        /// On whose side it fights (0: yours).
        public int Team => helps ? 0 : side;
        public float Far(Vector3 p) => Mathf.Max(0f, new Vector2(At.x - p.x, At.z - p.z).magnitude - Room);
    }

    /// A tower or a hall. The towers shoot.
    public class Fort : Target
    {
        public const float TowerStrength = 170f, HallStrength = 760f, Reach = 25f, Hit = 13f, Every = 2.3f;
        public bool tower;
        public Vector3 at;
        public float cool, room, high;
        /// How much quicker than usual it shoots: a roomy tower has more hands.
        public float quick = 1f;
        /// The building of your city it is; null: it stands somewhere else.
        public City.Building building;
        public City city;
        /// The city of somebody else's it belongs to (see Towns.cs).
        public Town town;
        public override Vector3 At => at;
        public override Vector3 Middle => at + Vector3.up * high * 0.45f;
        public override float Room => room;
        public override float High => high;
    }

    /// One land vehicle, boat or aircraft: where it is, what it was told, and how it drives or sails (or flies, see Flying.cs).
    public partial class Vehicle : Target
    {
        [Serializable]
        public class Save
        {
            public Design design = new Design();
            public Vector3 at;
            public float yaw, left = 1f;
            public int group;
            /// (The number of the city it trades with, and one; 0: none.)
            public int trade;
        }

        public enum Order { None, Go, Attack, Home, Leave }

        public Design design;
        public DesignNumbers n;
        public VehicleBody body;
        public Vector3 at, post;
        public float yaw, pace;
        public Order order;
        public Target target, foe;
        /// Where it was sent, the way there, and the next corner. wants: it has to look for a way.
        public Vector3 goal;
        public List<Vector3> way;
        public int next;
        public bool wants;
        /// Seconds until it can shoot again, is out of the net, and thinks again.
        public float cool, caught, think, stuck, dusty;
        /// How fast it can go by its design. (It may be told to go slower.)
        public float cruise;
        /// How much of the horns and presents of others it has had.
        public float heart;
        /// Stays near its post and goes back there (guards).
        public bool guard;
        public int group;
        /// The city it trades with (its number in the sea, and one; 0: none).
        public int route;
        public bool Boat => design.Boat;
        /// On its way over the sea: the beach where it waits, the one it goes to, and what it does there (see Ferry.cs).
        public Crossing cross;
        /// The boat it stands on now, and its place there; and of a boat: who is on board.
        public Vehicle aboard;
        public int seat;
        public readonly List<Vehicle> cargo = new List<Vehicle>();
        /// It jumps on board, or off it: from where, and how far it has got.
        Vector3 hopFrom;
        public float hop = 1f;
        /// How it lies in the waves.
        float lean, rocking;
        Vector3 lastAt, up = Vector3.up;
        float lastSeen;

        public override Vector3 At => at;
        public override Vector3 Middle => at + Vector3.up * (Boat ? 1.6f : 1.1f);
        public override float Room => Boat ? 3f : Air ? 2.2f : 1.3f;
        public override float High => body != null ? body.Size.y + 0.5f : 3f;
        /// (Whoever is on board is hit with the boat, not by itself.)
        public override bool Stands => strength > 0f && order != Order.Leave && aboard == null;
        public bool Alive => strength > 0f && order != Order.Leave;
        public bool Moving => way != null || wants;
        public Vector3 Ahead => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        public Save ToSave(Vector3 from) => new Save { design = design, at = at - from, yaw = yaw, left = strength / most, group = group, trade = route };

        public void Send(Order o, Vector3 to, Target t = null)
        {
            (order, goal, target) = (o, to, t);
            (wants, way, stuck, cross) = (true, null, 0f, null);
            if (!guard) post = to;
        }

        public void Stop()
        {
            (order, target, way, wants, cross) = (Order.None, null, null, false, null);
            if (!guard) post = at;
        }

        /// Drives on for a moment.
        public void Drive(float dt, LandWays ways)
        {
            var isle = ways.isle;
            var was = at;
            float want = 0f;
            if (way != null && next < way.Count)
            {
                var to = way[next] - at;
                to.y = 0f;
                float far = to.magnitude;
                bool last = next == way.Count - 1;
                // (Round the corner in a bend, where there is room for one.)
                if (far < (last ? 0.35f : 2.4f) && (last || far < 0.5f || ways.Straight(at, way[next + 1], n.Grade)))
                {
                    if (++next >= way.Count) { way = null; if (order == Order.Go || order == Order.Home) order = Order.None; }
                }
                else
                {
                    var dir = to / far;
                    float turn = Quaternion.LookRotation(dir).eulerAngles.y, off = Mathf.Abs(Mathf.DeltaAngle(yaw, turn));
                    yaw = Mathf.MoveTowardsAngle(yaw, turn, 165f * dt);
                    // Slower uphill, the less it can climb; slow in a net; slow while it still has to turn.
                    float rise = (isle.Height(at.x + dir.x * 1.6f, at.z + dir.z * 1.6f) - isle.Height(at.x, at.z)) / 1.6f;
                    want = n.speed * Mathf.Clamp(1f - Mathf.Max(0f, rise) * Mathf.Lerp(1.5f, 0.35f, n.climb), 0.3f, 1f) * (caught > 0f ? 0.3f : 1f) * Mathf.Lerp(1f, 0.12f, Mathf.InverseLerp(12f, 80f, off));
                    if (last) want = Mathf.Min(want, 1.2f + far * 1.6f);
                    pace = Mathf.MoveTowards(pace, want, (want > pace ? 4.5f : 12f) * dt);
                    float step = Mathf.Min(pace * dt, far);
                    var ahead = Vector3.Slerp(dir, Ahead, far > 4f ? 0.5f : 0f);
                    ahead.y = 0f;
                    var spot = at + ahead.normalized * step;
                    at = ways.Open(spot, n.Grade) ? spot : at + dir * step;
                    // It gets nowhere? Then it looks for another way, and in the end stays where it is.
                    lastSeen += dt;
                    if (lastSeen > 1.5f)
                    {
                        if ((at - lastAt).magnitude < 0.5f) { stuck += 1f; if (stuck >= 3f) { way = null; stuck = 0f; if (order == Order.Go || order == Order.Home) order = Order.None; } else wants = true; }
                        else stuck = 0f;
                        (lastAt, lastSeen) = (at, 0f);
                    }
                }
            }
            if (way == null) pace = Mathf.MoveTowards(pace, 0f, 14f * dt);
            Lie(dt, isle);
            var gone = at - was;
            gone.y = 0f;
            body.Roll(gone.magnitude);
        }

        /// Sails on for a moment. (A boat goes round in a wide bend, and never quite stands still.)
        public void Sail(float dt, LandWays sea, float clock)
        {
            var was = at;
            float turned = 0f, want = 0f;
            if (way != null && next < way.Count)
            {
                var to = way[next] - at;
                to.y = 0f;
                float far = to.magnitude;
                bool last = next == way.Count - 1;
                if (far < (last ? 1.6f : 9f) && (last || far < 2.5f || sea.Straight(at, way[next + 1], 0)))
                {
                    if (++next >= way.Count) { way = null; if (order == Order.Go || order == Order.Home) order = Order.None; }
                }
                else
                {
                    var dir = to / Mathf.Max(0.01f, far);
                    float turn = Quaternion.LookRotation(dir).eulerAngles.y, off = Mathf.Abs(Mathf.DeltaAngle(yaw, turn)), before = yaw;
                    yaw = Mathf.MoveTowardsAngle(yaw, turn, 62f * dt);
                    turned = Mathf.DeltaAngle(before, yaw) / Mathf.Max(dt, 1e-4f);
                    want = n.speed * (caught > 0f ? 0.35f : 1f) * Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(20f, 100f, off));
                    if (last) want = Mathf.Min(want, 1.4f + far * 0.7f);
                    pace = Mathf.MoveTowards(pace, want, (want > pace ? 2.6f : 5f) * dt);
                    float step = Mathf.Min(pace * dt, far);
                    var spot = at + Vector3.Slerp(dir, Ahead, far > 14f ? 0.72f : 0.15f).normalized * step;
                    spot.y = 0f;
                    at = sea.Open(spot, 0) ? spot : at + dir * step;
                    lastSeen += dt;
                    if (lastSeen > 2.5f)
                    {
                        if ((at - lastAt).magnitude < 0.8f) { stuck += 1f; if (stuck >= 3f) { way = null; stuck = 0f; if (order == Order.Go || order == Order.Home) order = Order.None; } else wants = true; }
                        else stuck = 0f;
                        (lastAt, lastSeen) = (at, 0f);
                    }
                }
            }
            if (way == null) pace = Mathf.MoveTowards(pace, 0f, 4.5f * dt);
            lean = Mathf.Lerp(lean, Mathf.Clamp(turned, -45f, 45f) * 0.13f, 1f - Mathf.Exp(-3f * dt));
            Float(clock);
            body.Roll(Mathf.Max((at - was).magnitude, pace * dt * 0.3f));
        }

        /// Lies in the water: it goes up and down with the waves, and leans in a bend.
        public void Float(float clock)
        {
            float mine = think0 * 6f;
            at.y = 0.09f * Mathf.Sin(clock * 1.05f + mine);
            float pitch = 1.3f * Mathf.Sin(clock * 0.83f + mine) - Mathf.Clamp(pace, 0f, 14f) * 0.16f, roll = 1.9f * Mathf.Sin(clock * 0.69f + mine * 2f) - lean;
            body.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, roll));
        }
        /// (So that not all of them rock together.)
        readonly float think0 = UnityEngine.Random.value;

        /// Jumps from where it is now to where it goes next.
        public void Hop() { hopFrom = body.transform.position; hop = 0f; }

        /// Stands on a boat's deck, or is just jumping onto it.
        public void Ride(float dt)
        {
            hop = Mathf.Min(1f, hop + dt / 0.9f);
            var spot = aboard.body.SeatAt(seat);
            at = new Vector3(spot.x, 0f, spot.z);
            yaw = aboard.yaw;
            pace = 0f;
            body.transform.SetPositionAndRotation(Arc(spot), aboard.body.transform.rotation);
            body.transform.localScale = Vector3.one * Mathf.Lerp(1f, VehicleBody.Packed, Mathf.SmoothStep(0f, 1f, hop));
        }
        Vector3 Arc(Vector3 to) => Vector3.Lerp(hopFrom, to, hop) + Vector3.up * 3.2f * 4f * hop * (1f - hop);

        /// On land again, and still in the air.
        public bool Landing(float dt, IslandCopy isle)
        {
            if (hop >= 1f) return false;
            hop = Mathf.Min(1f, hop + dt / 0.9f);
            Lie(0f, isle);
            body.transform.position = Arc(body.transform.position);
            body.transform.localScale = Vector3.one * Mathf.Lerp(VehicleBody.Packed, 1f, Mathf.SmoothStep(0f, 1f, hop));
            return true;
        }

        /// Lies on the ground as it is there.
        public void Lie(float dt, IslandCopy isle)
        {
            var a = Ahead;
            const float half = 1.45f, side = 0.95f;
            float front = isle.Height(at.x + a.x * half, at.z + a.z * half), back = isle.Height(at.x - a.x * half, at.z - a.z * half);
            float right = isle.Height(at.x + a.z * side, at.z - a.x * side), left = isle.Height(at.x - a.z * side, at.z + a.x * side);
            at.y = Mathf.Max((front + back) * 0.5f, isle.Height(at.x, at.z)) + 0.07f;
            var ahead = new Vector3(a.x, (front - back) / (2f * half), a.z).normalized;
            var over = Vector3.Cross(ahead, new Vector3(a.z, (right - left) / (2f * side), -a.x)).normalized;
            up = dt <= 0f ? over : Vector3.Slerp(up, over, 1f - Mathf.Exp(-9f * dt));
            body.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(a, up), up));
        }
    }
}

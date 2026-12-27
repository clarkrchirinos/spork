using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Somebody's way over the sea: from this beach to that one, and what it is to do there. One click is enough for all of it.
    public class Crossing
    {
        public SeaWays.Beach from, to;
        public Vector3 goal, beside;
        public Target target;
    }

    /// Boats with a deck fetch the land vehicles that wait at a beach, by themselves, and bring them where they were sent.
    public partial class Fleet
    {
        public enum Stage { Coming, Loading, Sailing, Landing }
        public class Trip
        {
            public Vehicle boat;
            public SeaWays.Beach from, to;
            public Stage stage;
            public float clock, next;
            /// Who comes along, and where the boat was before (it goes back there).
            public readonly List<Vehicle> who = new List<Vehicle>();
            public Vector3 rest;
        }
        public readonly List<Trip> trips = new List<Trip>();

        /// How near to the beach one has to be to jump on board, how long after each other they jump, and how long the boat waits for somebody.
        const float Near = 15f, Between = 0.45f, Patience = 45f;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// Sends one over the sea. False: there is no beach for it.
        bool Cross(Vehicle v, IslandCopy isle, Vector3 goal, Vector3 beside, Target target)
        {
            var mine = game.world.Nearest(v.at);
            // (Those who go together go from the same beach.)
            var with = All.Find(o => o != v && o.side == v.side && o.cross != null && o.aboard == null && (o.cross.goal - goal).sqrMagnitude < 1f && o.cross.from.isle == mine && ways.On(mine).Joined(ways.On(mine).Snap(v.at, v.n.Grade), o.cross.from.land, v.n.Grade));
            var from = with != null ? with.cross.from : ways.BeachFor(mine, v.at, v.n.Grade, goal);
            var to = with != null ? with.cross.to : ways.BeachFor(isle, goal, v.n.Grade, from?.water);
            if (from == null || to == null) return false;
            v.Send(Vehicle.Order.Go, ways.On(mine).Snap(from.land + beside, v.n.Grade, v.at));
            v.cross = new Crossing { from = from, to = to, goal = goal, beside = beside, target = target };
            return true;
        }

        /// Those on board are told something else: then the whole boat goes there.
        void Redirect(Vehicle v, Vector3 to, Target target)
        {
            var boat = v.aboard;
            if (game.world.Depth(to.x, to.z) >= LandWays.Draught) return;
            var beach = ways.BeachFor(game.world.Nearest(to), to, v.n.Grade, boat.at);
            if (beach == null) return;
            for (int i = 0; i < boat.cargo.Count; i++)
                boat.cargo[i].cross = new Crossing { from = beach, to = beach, goal = to, beside = Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * 3.7f * Mathf.Sqrt(i), target = target };
            var trip = trips.Find(t => t.boat == boat);
            if (trip == null) trips.Add(trip = new Trip { boat = boat, rest = boat.at });
            foreach (var w in trip.who.ToList()) if (w.aboard != boat) trip.who.Remove(w);
            foreach (var c in boat.cargo) if (!trip.who.Contains(c)) trip.who.Add(c);
            (trip.to, trip.stage) = (beach, Stage.Sailing);
            boat.Send(Vehicle.Order.Go, beach.water);
        }

        /// A boat is wanted for something else. (Who is on board stays there until it is sent to land.)
        void Halt(Trip t) { trips.Remove(t); foreach (var w in t.who) if (w.aboard != null) w.cross = null; }

        public void Stop(List<Vehicle> who)
        {
            foreach (var v in who)
            {
                if (trips.Find(t => t.boat == v) is Trip trip) Halt(trip);
                if (v.aboard == null) v.Stop();
            }
        }

        /// It is no longer there: nobody waits for it.
        void Lost(Vehicle v)
        {
            trips.RemoveAll(t => t.boat == v);
            foreach (var t in trips) t.who.Remove(v);
            if (v.aboard != null) v.aboard.cargo.Remove(v);
            v.aboard = null;
        }

        /// Is anybody of yours waiting for a boat, and is there none that could come?
        public bool Stranded => yours.Exists(v => v.cross != null && v.aboard == null) && !yours.Exists(v => v.Boat && v.n.carries > 0 && !game.civs.Busy(v));

        void Ferries(float dt)
        {
            Fetch();
            foreach (var t in trips.ToList())
            {
                var boat = t.boat;
                t.clock += dt;
                t.who.RemoveAll(w => !w.Alive || w.cross == null || w.aboard != null && w.aboard != boat);
                switch (t.stage)
                {
                    case Stage.Coming:
                        if (t.who.Count == 0) { trips.Remove(t); boat.Send(Vehicle.Order.Go, t.rest); break; }
                        if (boat.Moving) break;
                        if (Flat(boat.at - t.from.water).magnitude > 9f) { boat.Send(Vehicle.Order.Go, t.from.water); if (t.clock > 240f) trips.Remove(t); break; }
                        (t.stage, t.clock, t.next) = (Stage.Loading, 0f, 0.4f);
                        break;
                    case Stage.Loading:
                        Turn(boat, t.from, dt);
                        if ((t.next -= dt) > 0f) break;
                        var ready = t.who.Find(w => w.aboard == null && Flat(w.at - t.from.land).magnitude < Near && (w.way == null || Flat(w.at - t.from.land).magnitude < 7f));
                        if (ready != null) { Board(ready, boat); t.next = Between; break; }
                        // (Somebody who went after an enemy meanwhile comes back.)
                        foreach (var w in t.who) if (w.aboard == null && !w.Moving) { var c = w.cross; w.Send(Vehicle.Order.Go, ways.At(w.at).Snap(t.from.land, w.n.Grade, w.at)); w.cross = c; }
                        if (t.clock > Patience) t.who.RemoveAll(w => w.aboard == null);
                        if (t.who.Count == 0) { trips.Remove(t); break; }
                        if (t.who.Exists(w => w.aboard == null || w.hop < 1f)) break;
                        t.stage = Stage.Sailing;
                        boat.Send(Vehicle.Order.Go, t.to.water);
                        break;
                    case Stage.Sailing:
                        if (boat.cargo.Count == 0) { trips.Remove(t); break; }
                        if (boat.Moving) break;
                        if (Flat(boat.at - t.to.water).magnitude > 9f) { boat.Send(Vehicle.Order.Go, t.to.water); break; }
                        (t.stage, t.next) = (Stage.Landing, 0.4f);
                        break;
                    case Stage.Landing:
                        Turn(boat, t.to, dt);
                        if ((t.next -= dt) > 0f) break;
                        t.next = Between;
                        if (boat.cargo.Count > 0) { Unload(boat.cargo[0], t.to, t.who.Count - boat.cargo.Count); break; }
                        trips.Remove(t);
                        if (boat.side == 0) boat.Send(Vehicle.Order.Go, t.rest);
                        break;
                }
            }
        }

        /// The boats that have nothing to do look for somebody who waits.
        void Fetch()
        {
            foreach (var v in yours)
            {
                if (v.cross == null || v.aboard != null || !v.Alive || trips.Exists(t => t.who.Contains(v))) continue;
                bool Same(Crossing c) => c != null && c.from == v.cross.from && c.to == v.cross.to;
                var trip = trips.Find(t => t.stage <= Stage.Loading && t.boat.side == 0 && t.who.Count < t.boat.n.carries && t.who.Count > 0 && Same(t.who[0].cross));
                if (trip != null) { trip.who.Add(v); continue; }
                Vehicle best = null;
                float least = float.MaxValue;
                foreach (var b in yours)
                {
                    if (!b.Boat || b.n.carries == 0 || b.cargo.Count > 0 || b.order != Vehicle.Order.None || b.Moving || trips.Exists(t => t.boat == b) || game.civs.Busy(b)) continue;
                    float far = Flat(b.at - v.cross.from.water).magnitude;
                    if (far < least) (least, best) = (far, b);
                }
                if (best == null) continue;
                trip = new Trip { boat = best, from = v.cross.from, to = v.cross.to, rest = best.post };
                trip.who.Add(v);
                trips.Add(trip);
                best.Send(Vehicle.Order.Go, trip.from.water);
            }
        }

        /// The boat turns its bow to the beach.
        static void Turn(Vehicle boat, SeaWays.Beach to, float dt)
        {
            var way = Flat(to.land - boat.at);
            if (way.sqrMagnitude > 1f && !boat.Moving) boat.yaw = Mathf.MoveTowardsAngle(boat.yaw, Quaternion.LookRotation(way).eulerAngles.y, 40f * dt);
        }

        /// Puts one on board.
        public void Board(Vehicle v, Vehicle boat)
        {
            v.seat = 0;
            while (boat.cargo.Exists(c => c.seat == v.seat)) v.seat++;
            v.Hop();
            (v.way, v.wants, v.order, v.aboard) = (null, false, Vehicle.Order.None, boat);
            v.foe = null;
            boat.cargo.Add(v);
            game.look.puffs.Burst(v.at, 0.6f, 6, 1.4f, 0.7f, 0.5f, LandLook.Dust(v.at, 0.4f));
            game.sounds.War("Throw", v.at, 0.3f, 0.1f);
        }

        /// It jumps ashore, and goes on to where it was sent.
        void Unload(Vehicle v, SeaWays.Beach beach, int which)
        {
            var land = ways.On(beach.isle);
            var ahead = Flat(beach.land - beach.water).normalized;
            v.aboard.cargo.Remove(v);
            v.aboard = null;
            v.Hop();
            v.at = land.Snap(beach.land + Vector3.Cross(Vector3.up, ahead) * (which % 3 - 1) * 3.6f + ahead * (which / 3) * 4f, 0, beach.land);
            v.yaw = Quaternion.LookRotation(ahead).eulerAngles.y;
            v.post = v.at;
            var c = v.cross;
            v.cross = null;
            if (c == null) { v.order = Vehicle.Order.None; return; }
            if (c.target != null && c.target.Stands) v.Send(Vehicle.Order.Attack, c.target.At, c.target);
            else v.Send(Vehicle.Order.Go, land.Snap(land.Snap(c.goal, v.n.Grade, v.at) + c.beside, v.n.Grade, v.at));
        }

        // ---------- The water ----------

        static readonly Color White = new Color(0.94f, 0.98f, 1f, 0.55f);

        /// Water is thrown up. size: about how high, in metres.
        public void Splash(Vector3 at, float size)
        {
            var puffs = game.look.puffs;
            at.y = 0.1f;
            if (size > 1f) game.sounds.War(null, at, 0.4f, 0.12f, "Splash");
            for (int i = 0; i < 6; i++) puffs.Add(at + Turn() * Vector3.forward * R(0f, 0.35f) * size, Turn() * Vector3.forward * R(0.2f, 0.9f) * size + Vector3.up * R(1.6f, 3f) * Mathf.Sqrt(size), R(0.6f, 1.1f), 0.16f * size, R(0.35f, 0.6f) * size, White, 5f);
            puffs.Add(at, Vector3.zero, 1.6f, 0.4f * size, 1.7f * size, new Color(0.94f, 0.98f, 1f, 0.28f));
        }

        Wakes wakes;

        /// Spray, thrown aside by the bow. (What it leaves behind is in Wakes.cs.)
        void Foam(Vehicle v, float dt, float night)
        {
            if (v.pace < 1.2f || (v.dusty -= dt * v.pace) > 0f) return;
            var puffs = game.look.puffs;
            v.dusty = puffs.R(1.6f, 2.4f);
            float k = Mathf.InverseLerp(1f, 12f, v.pace), dim = 1f - night * 0.45f;
            var side = Vector3.Cross(Vector3.up, v.Ahead);
            float half = v.body.shape.len * 0.5f * VehicleBody.BoatSize, wide = v.body.shape.Wide(0.5f) * VehicleBody.BoatSize;
            Vector3 On(float along, float across) { var p = v.at + v.Ahead * along + side * across; p.y = 0.12f; return p; }
            foreach (float s in new[] { 1f, -1f })
                puffs.Add(On(half * 0.78f, s * wide * 0.6f), side * s * (0.7f + k * 1.3f) + Vector3.up * k * 0.8f, puffs.R(0.5f, 0.8f), 0.16f, puffs.R(0.35f, 0.6f), new Color(0.95f, 0.99f, 1f, (0.2f + 0.35f * k) * dim), 1.6f);
        }

        class Sunk { public Transform t; public float age, yaw, side; public Vector3 at; }
        readonly List<Sunk> sunk = new List<Sunk>();
        public int Sinks => sunk.Count;

        /// A boat goes down slowly, with everything on it. (Its crew swims home.)
        void Sink(Vehicle v)
        {
            game.sounds.War(null, v.at, 0.5f, 0.5f, "Sinking");
            foreach (var c in v.cargo.ToList())
            {
                c.strength = 0f;
                (c.side == 0 ? yours : others).Remove(c);
                game.orders.Forget(c);
                c.body.transform.SetParent(v.body.hull, true);
                if (c.side != 0) beaten++;
            }
            Splash(v.at, 3.5f);
            sunk.Add(new Sunk { t = v.body.transform, at = v.at, yaw = v.yaw, side = R(0f, 1f) < 0.5f ? 1f : -1f });
        }

        void Sinking(float dt)
        {
            for (int i = sunk.Count - 1; i >= 0; i--)
            {
                var s = sunk[i];
                s.age += dt;
                const float life = 9f;
                if (s.age >= life) { CellAssets.Kill(s.t.gameObject); sunk.RemoveAt(i); continue; }
                float k = s.age / life, down = k * k * 9f;
                s.t.SetPositionAndRotation(s.at + Vector3.down * down, Quaternion.Euler(-34f * Mathf.SmoothStep(0f, 1f, k * 1.6f), s.yaw, 26f * s.side * Mathf.SmoothStep(0f, 1f, k * 1.3f)));
                if (R(0f, 1f) < dt * 7f) game.look.puffs.Add(Flat(s.at) + Turn() * Vector3.forward * R(0f, 3f) + Vector3.up * 0.15f, Vector3.up * 0.3f, R(0.8f, 1.5f), 0.2f, R(0.5f, 1f), White);
            }
        }
    }
}

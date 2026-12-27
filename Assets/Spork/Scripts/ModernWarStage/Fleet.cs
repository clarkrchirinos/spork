using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// All real land vehicles, boats and aircraft, yours and the others', and what can be attacked: building them, driving, sailing, crossing
    /// the sea (see Ferry.cs), flying (see Flying.cs), fighting (see VehicleMind.cs), mending, falling apart, and their crews running home.
    public partial class Fleet : MonoBehaviour
    {
        public const int Most = 10, MostBoats = 6, MostWaiting = 5;
        /// How near to the yard one is mended, how much of all it can take in a second, and the same without a yard at the city's fire.
        public const float MendNear = 17f, MendYard = 0.06f, MendFire = 0.015f;

        public class Job { public Design design; public float left, whole; }

        public ModernWarGame game;
        public SeaWays ways;
        public VehicleShots shots;
        public readonly List<Vehicle> yours = new List<Vehicle>(), others = new List<Vehicle>();
        public readonly List<Fort> forts = new List<Fort>();
        public readonly List<Job> jobs = new List<Job>();
        readonly System.Random dice = new System.Random(23);
        Sparks sparks;
        float clock;
        /// How many of the others were beaten, and how many went home in peace.
        public int beaten, swayed;

        City City => game.city;
        /// The cities you can build in now: yours, those you have founded and those you have won.
        IEnumerable<City> Cities => game.cities.Where(c => c.owner == 0);
        public float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        public Quaternion Turn() => Quaternion.Euler(0f, R(0f, 360f), 0f);
        /// (A list of its own, so that somebody can fall apart while it is gone through.)
        List<Vehicle> All => yours.Concat(others).ToList();

        public static Fleet Make(ModernWarGame g)
        {
            var f = new GameObject("Fleet").AddComponent<Fleet>();
            f.game = g;
            f.ways = new SeaWays(g.world);
            f.shots = new VehicleShots(f);
            f.sparks = Sparks.Make(g.cam);
            f.sparks.transform.SetParent(f.transform, false);
            f.Settle();
            foreach (var s in g.data.modern.vehicles)
            {
                var at = g.world.Yours.at + s.at;
                // (Whoever was on board when the game was saved stands on the nearest beach.)
                if (s.design.kind == 0 && g.world.Depth(at.x, at.z) > LandWays.Wade) at = f.ways.At(at).Snap(at, s.design.Numbers().Grade);
                var v = f.Add(s.design, at, s.yaw, 0);
                v.strength = v.most * Mathf.Clamp(s.left, 0.05f, 1f);
                (v.group, v.route) = (s.group, s.trade);
            }
            foreach (var j in g.data.modern.jobs) f.jobs.Add(new Job { design = j.design, whole = Whole(j.design), left = Mathf.Clamp01(1f - j.left) * Whole(j.design) });
            return f;
        }

        public void ToSave(ModernSave m)
        {
            var from = game.world.Yours.at;
            m.vehicles = yours.ConvertAll(v => v.ToSave(from));
            // (left: how much of it is done.)
            m.jobs = jobs.ConvertAll(j => new Vehicle.Save { design = j.design, left = 1f - j.left / j.whole });
        }

        // ---------- What there is ----------

        public City.Building Yard => Works(CityKind.Yard);
        public City.Building Harbour => Works(CityKind.Harbour);
        /// Where vehicles are built: in the city you are looking at if it can, else in your first one, else in any.
        City.Building Works(CityKind kind)
        {
            City.Building In(City c) => c.owner == 0 ? c.buildings.Find(b => b.kind == kind && b.Done) : null;
            var b = In(game.Here) ?? In(City);
            if (b == null) foreach (var c in Cities) if ((b = In(c)) != null) break;
            return b;
        }
        int Count(CityKind kind) => Cities.Sum(c => c.Count(kind));
        static CityKind KindOf(int kind) => kind == 1 ? CityKind.Harbour : kind == 2 ? CityKind.Airfield : CityKind.Yard;
        /// Where a kind of them (see Design.kind) is built and mended: where it stands while it is built, where it comes out, and which way that is.
        public class Works_ { public Vector3 at, door; public float yaw; }
        /// (While your own city is lost, one that you have won does it.)
        public Works_ Maker(int kind)
        {
            var b = Works(KindOf(kind));
            if (b != null)
            {
                if (kind == 2)
                {
                    int free = 0;
                    while (free < onField.Length - 1 && yours.Exists(o => o.Air && o.berth.HasValue && Off(o.berth.Value - Stand(b, free)) < 2f)) free++;
                    return new Works_ { at = Stand(b, free), door = b.at, yaw = b.yaw + 180f };
                }
                if (kind == 0) return new Works_ { at = b.at, door = b.Door, yaw = b.yaw };
                var out_ = Quaternion.Euler(0f, b.yaw + 180f, 0f) * Vector3.forward;
                var door = ways.Afloat(b.at + out_ * 24f);
                return new Works_ { at = ways.Afloat(b.at + out_ * 18f), door = door, yaw = b.yaw + 180f };
            }
            if (City.owner == 0) return null;
            var town = game.towns.Held.FirstOrDefault();
            if (town == null) return null;
            if (kind != 1) { var p = ways.On(town.isle).Snap(town.At + Vector3.back * 12f, 0); return new Works_ { at = p, door = p, yaw = 180f }; }
            var q = town.Water;
            return new Works_ { at = q, door = q, yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(q - town.At, Vector3.up)).eulerAngles.y };
        }

        /// Every hut and home has a crew for one, and every city you have won for two more. (Boats and aircraft go with whoever built them.)
        public int Crews => Mathf.Min(Most, Cities.Sum(c => c.Count(CityKind.Hut) + c.Count(CityKind.Home, true)) + 2 * game.towns.Yours.Count());
        /// How many of a kind there are, with those that are still being built.
        public int Have(int kind) => yours.Count(v => v.design.kind == kind) + Waiting(kind);
        int Waiting(int kind) => jobs.Count(j => j.design.kind == kind);
        static float Whole(Design d) => 9f + d.Numbers().price * (d.Boat ? 0.2f : 0.22f);

        /// Why this one can't be built now; null: it can.
        public string Wrong(Design d)
        {
            if (Maker(d.kind) == null)
            {
                if (d.Air) return Count(CityKind.Airfield) == 0 ? "First build an airfield. It is under Buildings, and needs a lot of level ground." : "The airfield isn't finished yet.";
                if (Count(KindOf(d.kind)) == 0) return d.Boat ? "First build a harbour on the shore. It is under Buildings." : "First build a vehicle yard. It is under Buildings.";
                return d.Boat ? "The harbour isn't finished yet." : "The vehicle yard isn't finished yet.";
            }
            if (d.Missing() != null) return $"It still needs {d.Missing()}. Press Change.";
            if (d.Air && Have(2) >= MostAir) return $"You have {MostAir} aircraft, that is all the airfield can look after.";
            if (Have(d.kind) >= (d.Boat ? MostBoats : Most)) return d.Boat ? $"You have {MostBoats} boats, that is all the harbour can look after." : $"You have {Most} vehicles, that is all the yard can look after.";
            if (d.kind == 0 && Have(0) >= Crews) return "Every vehicle needs a crew. Build another home.";
            if (Waiting(d.kind) >= MostWaiting) return d.Air ? "The airfield has enough to do for now." : d.Boat ? "The harbour has enough to do for now." : "The yard has enough to do for now.";
            int price = d.Numbers().price;
            return game.Shells < price ? $"You need {price - Mathf.FloorToInt(game.Shells)} more shells." : null;
        }

        /// The yard gets to work. (A design changed later changes only the ones after that.)
        public bool Build(Design d)
        {
            if (Wrong(d) != null) return false;
            game.Shells -= d.Numbers().price;
            jobs.Add(new Job { design = d.Clone(), left = Whole(d), whole = Whole(d) });
            game.sounds.Begin(Maker(d.kind).at);
            game.autoSave.Soon();
            return true;
        }

        public Vehicle Add(Design d, Vector3 at, float yaw, int side)
        {
            var v = new Vehicle { design = d, n = d.Numbers(), side = side, at = at, post = at, yaw = yaw, think = R(0f, 0.4f), cruise = d.Numbers().speed };
            v.most = v.strength = v.n.strength;
            v.body = new GameObject((side == 0 ? "" : "Their ") + (d.Boat ? "boat" : d.Air ? "aircraft" : "vehicle")).AddComponent<VehicleBody>();
            v.body.transform.SetParent(transform, false);
            v.body.Build(d);
            if (d.Boat) v.Float(clock); else if (d.Air) v.Begin(game.world, side == 0 && OnField(at)); else v.Lie(0f, game.world.Nearest(at));
            (side == 0 ? yours : others).Add(v);
            return v;
        }

        /// The city was changed: where one can drive, and which towers there are.
        public void Settle()
        {
            forts.RemoveAll(f => f.building != null && !game.cities.Exists(c => c.buildings.Contains(f.building)));
            foreach (var c in game.cities)
            {
                foreach (var f in forts) if (f.building != null && f.city == c) f.side = c.owner;
                foreach (var b in c.buildings)
                    if ((b.kind == CityKind.Tower && b.Done || b.kind == CityKind.Hall) && !forts.Exists(f => f.building == b))
                    {
                        bool tower = b.kind == CityKind.Tower;
                        float most = (tower ? Fort.TowerStrength : Fort.HallStrength) * HouseNumbers.Counts(b.numbers.strength);
                        forts.Add(new Fort { side = c.owner, building = b, city = c, tower = tower, at = b.at, room = b.Info.radius, high = tower ? b.High + 0.9f : 8f, quick = HouseNumbers.Counts(b.numbers.room), most = most, strength = most * Mathf.Clamp(tower ? 1f - b.hurt : c.hall, 0.05f, 1f) });
                    }
            }
            foreach (var isle in game.cities.Select(c => c.isle).Distinct()) Pave(isle);
        }

        /// Where one can drive on an island, with everything that stands there now.
        public void Pave(IslandCopy isle)
        {
            var round = new List<Vector3>();
            var roads = new List<Vector3>();
            game.towns?.Pave(isle, round, roads);
            foreach (var c in game.cities)
            {
                if (c.isle != isle) continue;
                if (c.old == null) { round.Add(new Vector3(c.at.x, 1.9f, c.at.z)); roads.Add(new Vector3(c.at.x, Streets.Square, c.at.z)); }
                // (One drives in and out of the yard, and over the airfield.)
                foreach (var b in c.buildings) if (b.kind != CityKind.Airfield) round.Add(new Vector3(b.at.x, b.Info.radius * 0.96f, b.at.z));
                foreach (var s in c.streets.all) foreach (var p in s.way) roads.Add(new Vector3(p.x, Streets.Half + 0.5f, p.z));
            }
            if (isle == City.isle) foreach (var f in forts) if (f.building == null && f.Stands && f.town == null) round.Add(new Vector3(f.at.x, f.room, f.at.z));
            ways.On(isle).Settle(round, roads);
        }

        // ---------- Orders ----------

        /// Everybody goes there and spreads out round it. Gives back how far off the nearest place is they can get to.
        public float Send(List<Vehicle> who, Vector3 to, Vehicle.Order order = Vehicle.Order.Go)
        {
            float off = 0f;
            int i = 0, k = 0, high = 0;
            var isle = game.world.Nearest(to);
            foreach (var v in who)
            {
                v.guard = false;
                if (v.Air) { SendAir(v, to, high++, order); continue; }
                if (v.Boat) { SendBoat(v, to, k++, order); continue; }
                if (v.aboard != null) { Redirect(v, to, null); continue; }
                float a = i * 2.39996f, r = 3.7f * Mathf.Sqrt(i);
                var beside = i++ == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (isle != game.world.Nearest(v.at) && Cross(v, isle, to, beside, null)) continue;
                var land = ways.At(v.at);
                // (Where no boat can land: to the shore that is nearest to it.)
                var mid = land.Snap(to, v.n.Grade, v.at);
                off = Mathf.Max(off, Vector3.ProjectOnPlane(mid - to, Vector3.up).magnitude);
                v.Send(order, beside == Vector3.zero ? mid : land.Snap(mid + beside, v.n.Grade, v.at));
            }
            return off;
        }

        /// A boat goes to the water that is nearest to there. With somebody on board, and to land: it brings them ashore.
        void SendBoat(Vehicle v, Vector3 to, int k, Vehicle.Order order)
        {
            float a = k * 2.39996f, r = 12f * Mathf.Sqrt(k);
            if (v.cargo.Count > 0 && order == Vehicle.Order.Go && game.world.Depth(to.x, to.z) < LandWays.Draught) { foreach (var c in v.cargo.ToList()) Redirect(c, to, null); return; }
            var trip = trips.Find(t => t.boat == v);
            if (trip != null) Halt(trip);
            v.Send(order, ways.Afloat(ways.Afloat(to) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r));
        }

        public void Attack(List<Vehicle> who, Target t)
        {
            // (Whoever attacks a city begins a war with its people.)
            if (t is Fort f && f.side > 0 && (f.town != null || f.building != null)) game.civs.Declare(f.side, true);
            var isle = game.world.Nearest(t.At);
            bool afloat = t is Vehicle b && b.Boat;
            int i = 0;
            foreach (var v in who)
            {
                v.guard = false;
                if (v.aboard != null) { Redirect(v, t.At, t); continue; }
                if (v.Air) { v.berth = null; if (Reaches(v, t)) v.Send(Vehicle.Order.Attack, t.At, t); continue; }
                float a = i * 2.39996f, r = 3.7f * Mathf.Sqrt(i);
                i++;
                if (!v.Boat && !afloat && isle != game.world.Nearest(v.at) && Cross(v, isle, t.At, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, t)) continue;
                if (v.Boat && trips.Find(x => x.boat == v) is Trip trip) Halt(trip);
                // (A ram on a boat does nothing to the land.)
                if (!Reaches(v, t)) { if (v.Boat) SendBoat(v, t.At, i, Vehicle.Order.Go); continue; }
                v.Send(Vehicle.Order.Attack, t.At, t);
            }
        }

        public void Home(List<Vehicle> who)
        {
            var yard = Maker(0);
            Vector3 home = yard != null ? yard.door + (yard.door - yard.at).normalized * 2f : (City.owner == 0 ? City.at : game.towns.Held.First().At) + Vector3.back * 9f;
            Send(who.FindAll(v => v.Land), home, Vehicle.Order.Home);
            foreach (var v in who) if (v.Air) { v.guard = false; Land(v); }
            Send(who.FindAll(v => v.Boat), Haven, Vehicle.Order.Home);
        }

        /// Where boats go to be mended: the harbour, or without one the water nearest to the city.
        public Vector3 Haven => Maker(1)?.door ?? ways.Afloat(City.at);

        // ---------- Every moment ----------

        public void Step(float dt, float night)
        {
            if (dt <= 0f) return;
            clock += dt;
            Work(dt, 0);
            Work(dt, 1);
            Work(dt, 2);
            Think(dt);
            Ferries(dt);
            int looks = 2;
            foreach (var v in All)
            {
                if (!v.wants || looks == 0 || v.Air) continue;
                looks -= v.Boat ? 2 : 1;
                v.wants = false;
                v.way ??= new List<Vector3>();
                if (!ways.Of(v).Find(v.at, v.goal, v.Boat ? 0 : v.n.Grade, v.way)) v.way = null;
                v.next = 0;
                if (looks <= 0) break;
            }
            Apart(dt);
            var eye = game.cam.transform.position;
            foreach (var v in All)
            {
                v.sinceHit += dt;
                v.cool -= dt;
                v.caught = Mathf.Max(0f, v.caught - dt);
                if (v.Boat) v.Sail(dt, ways.Sea, clock);
                else if (v.Air) v.Fly(dt, game.world);
                else if (v.aboard != null) continue;
                else if (!v.Landing(dt, game.world.Nearest(v.at))) v.Drive(dt, ways.At(v.at));
                float aim = v.foe != null && v.foe.Stands ? Mathf.DeltaAngle(v.yaw, Quaternion.LookRotation(Vector3.ProjectOnPlane(v.foe.At - v.at, Vector3.up) + Vector3.forward * 1e-4f).eulerAngles.y) : 0f;
                v.body.Step(dt, aim, clock + v.think, 1f);
                if ((v.at - eye).sqrMagnitude < 150f * 150f) Breath(v, dt, night);
            }
            foreach (var v in All) if (v.aboard != null) { v.Ride(dt); v.body.Step(dt, 0f, clock + v.think, 0.3f); }
            foreach (var f in forts) f.sinceHit += dt;
            Mend(dt);
            shots.Step(dt);
            Sinking(dt);
            wakes ??= Wakes.Make(transform);
            wakes.Step(dt, All);
            Nets();
            Clouds(dt);
            Wrecks(dt);
            Crew(dt, eye);
            sparks.Step(dt);
        }

        /// The yard builds one after the other, and so does the harbour.
        void Work(float dt, int kind)
        {
            var j = jobs.Find(x => x.design.kind == kind);
            var yard = j == null ? null : Maker(kind);
            if (yard == null || (j.left -= dt) > 0f) return;
            jobs.Remove(j);
            var v = Add(j.design, yard.at, yard.yaw, 0);
            if (v.Air)
            {
                // (It stands there until it is sent, if there is room.)
                if (yours.Exists(o => o != v && o.Air && o.down && Off(o.at - v.at) < 2f)) { v.Begin(game.world, false); v.berth = null; }
                game.sounds.Done(yard.at);
                game.Built(v);
                return;
            }
            if (v.Boat)
            {
                for (int i = 0; i < 24; i++)
                {
                    var berth = ways.Afloat(yard.door + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * 11.5f * Mathf.Sqrt(i));
                    if (yours.Exists(o => o != v && o.Boat && (o.post - berth).magnitude < 10.5f) && i < 23) continue;
                    v.Send(Vehicle.Order.Go, berth);
                    break;
                }
                game.sounds.Done(yard.at);
                Splash(v.at, 2.2f);
                game.Built(v);
                return;
            }
            // It rolls out, and makes room for the next one.
            var land = ways.At(v.at);
            for (int i = 0; i < 24; i++)
            {
                var spot = land.Snap(yard.door + Quaternion.Euler(0f, yard.yaw + (i % 2 == 0 ? 90f : -90f), 0f) * Vector3.forward * (1.5f + i / 2 * 2.2f) + (yard.door - yard.at).normalized * 1.8f, v.n.Grade, yard.door);
                if (yours.Exists(o => o != v && (o.post - spot).magnitude < 3.3f) && i < 23) continue;
                v.Send(Vehicle.Order.Go, spot);
                break;
            }
            game.sounds.Done(yard.at);
            game.Built(v);
        }

        /// Nobody drives into anybody.
        void Apart(float dt)
        {
            var all = All;
            all.RemoveAll(v => v.aboard != null || v.hop < 1f);
            for (int i = 0; i < all.Count; i++)
                for (int k = i + 1; k < all.Count; k++)
                {
                    Vehicle a = all[i], b = all[k];
                    // (Whoever is in the air flies over everybody else. One that stands on the airfield is driven round.)
                    bool parked = a.Air && a.down && b.Land || b.Air && b.down && a.Land;
                    if (a.design.kind != b.design.kind && !parked || a.Air && b.Air && (a.down || b.down || Mathf.Abs(a.at.y - b.at.y) > 4f)) continue;
                    float gap = a.Boat ? 10.5f : parked ? 3.9f : a.Air ? 7f : 3.1f;
                    var d = a.at - b.at;
                    d.y = 0f;
                    float far = d.magnitude;
                    // (Rams have to get closer to each other.)
                    float room = a.side != b.side && (a.n.arm == Arm.Ram || b.n.arm == Arm.Ram) ? a.Boat ? 6.2f : 2.7f : gap;
                    if (far >= room) continue;
                    var way = far > 0.05f ? d / far : Turn() * Vector3.forward;
                    float push = Mathf.Min(room - far, 3.2f * dt);
                    // Who stands makes way for who drives.
                    float share = a.Moving == b.Moving ? 0.5f : a.Moving ? 0.25f : 0.75f;
                    if (parked) share = a.Air ? 0f : 1f;
                    void Shove(Vehicle v, Vector3 by) { var p = v.at + by; if (v.Air) { if (!v.down) v.at = p; return; } var land = ways.Of(v); if (land.Open(p, v.n.Grade) && (land.Clear(p) || !land.Clear(v.at))) v.at = p; }
                    // (Two that meet head on go round each other to the right.)
                    var side = Vector3.Cross(Vector3.up, way) * 0.6f;
                    Shove(a, (way + (a.Moving && b.Moving ? side : Vector3.zero)) * push * share);
                    Shove(b, (-way - (a.Moving && b.Moving ? side : Vector3.zero)) * push * (1f - share));
                    // Somebody is parked where it wants to go: near enough.
                    foreach (var (v, o) in new[] { (a, b), (b, a) })
                        if (v.way != null && v.next == v.way.Count - 1 && !o.Moving && (v.way[v.next] - o.at).magnitude < gap * 0.7f && (v.order == Vehicle.Order.Go || v.order == Vehicle.Order.Home)) { v.way = null; v.order = Vehicle.Order.None; }
                }
        }

        void Mend(float dt)
        {
            Works_ yard = null, harbour = null, field = null;
            if (yours.Exists(v => v.strength < v.most)) (yard, harbour, field) = (Maker(0), Maker(1), Maker(2));
            foreach (var v in yours)
            {
                if (v.strength >= v.most || v.sinceHit < 5f || v.pace > 1f && !(v.Air && !v.Moving) || v.aboard != null) continue;
                var where = v.Boat ? harbour : v.Air ? field : yard;
                bool there = where != null && (v.at - where.door).magnitude < (v.Boat ? 2f * MendNear : MendNear);
                // (The people of the cities you have won help as well as they can.)
                if (!there && !(v.Boat ? (v.at - Haven).magnitude < 2f * MendNear : Cities.Any(c => (v.at - c.at).magnitude < MendNear)) && !game.towns.Yours.Any(t => (v.at - (v.Boat ? t.Water : t.At)).magnitude < 2f * MendNear)) continue;
                v.strength = Mathf.Min(v.most, v.strength + v.most * (there ? MendYard : MendFire) * dt);
                if (there && R(0f, 1f) < dt * 1.2f) { game.sounds.Part(v.at); sparks.Chips(v.at + Vector3.up * R(0.6f, 1.4f) + Turn() * Vector3.forward * 1.1f, Vector3.up, 3, new Color(0.8f, 0.6f, 0.35f), 2f); }
            }
            foreach (var f in forts)
            {
                if (f.building != null && f.sinceHit > 8f) f.strength = Mathf.Min(f.most, f.strength + f.most * 0.008f * dt);
                if (f.building == null) continue;
                // (A broken gate is only mended when it is quiet.)
                if (!f.tower && f.strength <= 0f) { f.city.hall = 0f; continue; }
                if (f.tower) f.building.hurt = 1f - f.strength / f.most; else f.city.hall = f.strength / f.most;
            }
            foreach (var c in game.cities) c.calm = c.owner == 0 && !others.Exists(v => v.Stands && v.Team != 0 && !v.calm && (v.at - c.at).magnitude < c.reach + 20f);
        }

        /// Smoke from the chimney, and dust from the wheels.
        void Breath(Vehicle v, float dt, float night)
        {
            var look = game.look;
            if (v.body.Chimney is Vector3 top && look.puffs.R(0f, 1f) < dt * (1.6f + v.pace * 0.7f))
                look.puffs.Add(top, Vector3.up * look.puffs.R(0.9f, 1.5f) + LandLook.Wind * 0.8f, look.puffs.R(1.1f, 1.9f), 0.12f, look.puffs.R(0.35f, 0.6f), Color.Lerp(new Color(0.93f, 0.9f, 0.92f, 0.38f), new Color(0.5f, 0.45f, 0.62f, 0.2f), night));
            if (v.strength < v.most * 0.45f && look.puffs.R(0f, 1f) < dt * 5f)
                look.puffs.Add(v.at + Vector3.up * 1.4f + Turn() * Vector3.forward * 0.4f, Vector3.up * 1.6f + LandLook.Wind * 0.8f, look.puffs.R(1.2f, 2f), 0.2f, look.puffs.R(0.6f, 0.9f), new Color(0.2f, 0.17f, 0.2f, 0.42f));
            if (v.Boat) { Foam(v, dt, night); return; }
            if (v.Air) { Trail(v, dt, night); return; }
            if (v.pace < 1.5f) return;
            look.Tread(v.at, 1.5f);
            if ((v.dusty -= dt * v.pace) > 0f) return;
            v.dusty = look.puffs.R(1.2f, 2.2f);
            look.puffs.Add(v.at - v.Ahead * 1.6f + Vector3.up * 0.2f, -v.Ahead * 0.5f + Vector3.up * 0.5f, look.puffs.R(0.7f, 1.2f), 0.2f, look.puffs.R(0.5f, 0.85f), LandLook.Dust(v.at, 0.26f * (1f - night * 0.5f)));
        }

        // ---------- Falling apart ----------

        class Bit { public Transform t; public Vector3 way, spin; public float age, life, floor, start; }
        readonly List<Bit> bits = new List<Bit>();
        public int Bits => bits.Count;

        /// It falls apart in smoke, and its crew runs home.
        void Break(Vehicle v)
        {
            v.strength = 0f;
            (v.side == 0 ? yours : others).Remove(v);
            game.orders.Forget(v);
            Lost(v);
            var look = game.look;
            for (int i = 0; i < 9; i++) look.puffs.Add(v.at + Vector3.up * R(0.4f, 1.6f) + Turn() * Vector3.forward * R(0.2f, 1.3f), Vector3.up * R(1f, 2.6f) + Turn() * Vector3.forward * R(0.4f, 1.8f), R(1.4f, 2.8f), 0.5f, R(1.3f, 2.2f), i % 3 == 0 ? new Color(0.24f, 0.2f, 0.23f, 0.6f) : new Color(0.86f, 0.8f, 0.82f, 0.5f));
            sparks.Chips(v.at + Vector3.up, Vector3.up, 26, v.design.second, 5f, true);
            sparks.Chips(v.at + Vector3.up, Vector3.up, 10, v.design.main, 5f);
            game.sounds.War("Boom", v.at, 0.8f, 0.15f);
            foreach (var t in v.body.Loose().ToList())
            {
                t.SetParent(transform, true);
                var out_ = Vector3.ProjectOnPlane(t.position - v.at, Vector3.up);
                Throw(t, (out_.sqrMagnitude > 0.01f ? out_.normalized : Turn() * Vector3.forward) * R(1.8f, 3.6f) + Vector3.up * R(3.5f, 6f), new Vector3(R(-260f, 260f), R(-120f, 120f), R(-260f, 260f)), R(3.4f, 4.6f), 0.35f);
            }
            var hull = v.body.transform;
            if (v.Boat) { Sink(v); return; }
            Throw(hull, Vector3.up * 2.2f, new Vector3(R(-14f, 14f), 0f, R(20f, 34f) * (R(0f, 1f) < 0.5f ? 1f : -1f)), 5f, 0f);
            Run(v);
        }

        void Throw(Transform t, Vector3 way, Vector3 spin, float life, float over) => bits.Add(new Bit { t = t, way = way, spin = spin, life = life, floor = over, start = t.localScale.x });

        void Wrecks(float dt)
        {
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.age += dt;
                if (b.age >= b.life || b.t == null) { if (b.t != null) { b.t.gameObject.SetActive(false); CellAssets.Kill(b.t.gameObject); } bits.RemoveAt(i); continue; }
                var p = b.t.position;
                b.way.y -= 14f * dt;
                p += b.way * dt;
                float ground = game.world.Height(p.x, p.z) + b.floor;
                // (What falls into the sea is gone with a splash.)
                if (p.y < 0f && p.y - b.way.y * dt >= 0f && ground < -0.6f) { Splash(p, 0.7f); b.age = Mathf.Max(b.age, b.life - 0.5f); }
                bool down = p.y <= ground;
                if (down) { p.y = ground; b.way = new Vector3(b.way.x * 0.72f, Mathf.Abs(b.way.y) > 1.5f ? -b.way.y * 0.34f : 0f, b.way.z * 0.72f); b.spin *= Mathf.Exp(-7f * dt); }
                b.t.position = p;
                b.t.rotation = Quaternion.Euler(b.spin * dt) * b.t.rotation;
                // It crumbles at the end.
                b.t.localScale = Vector3.one * b.start * Mathf.SmoothStep(0f, 1f, (b.life - b.age) / 0.9f);
            }
        }

        // ---------- The crews ----------

        class Runner { public CreatureBody body; public Vector3 at; public float yaw, age; public List<Vector3> way = new List<Vector3>(); public int next; }
        readonly List<Runner> runners = new List<Runner>();
        public int Running => runners.Count;

        /// Its crew climbs out and runs: yours home to the city, the others' to the shore.
        void Run(Vehicle v)
        {
            if (runners.Count >= 6 || v.Air && game.world.Depth(v.at.x, v.at.z) > 0.1f) return;
            var who = v.side == 0 ? game.data.creature : game.pretend.CreatureOf(v.side);
            if (who == null) return;
            var r = new Runner { at = v.at + v.Ahead * -1.2f, yaw = v.yaw + 180f, body = new GameObject("crew").AddComponent<CreatureBody>() };
            r.body.transform.SetParent(transform, false);
            CellAssets.shareTints = true;
            try { r.body.Build(who); } finally { CellAssets.shareTints = false; }
            r.body.transform.localScale = Vector3.one * Mathf.Min(1f, Townsfolk.Tall / Mathf.Max(0.2f, r.body.Height));
            r.body.groundAt = p => game.world.Height(p.x, p.z);
            var isle = game.world.Nearest(v.at);
            var to = Cities.Select(c => c.at).OrderBy(p => (p - v.at).sqrMagnitude).DefaultIfEmpty(City.at).First();
            if (v.side != 0 || game.world.Nearest(to) != isle) to = isle.coast.OrderBy(c => (c - v.at).sqrMagnitude).First();
            if (!ways.On(isle).Find(r.at, to, LandWays.Grades - 1, r.way)) r.way.Add(to);
            runners.Add(r);
        }

        void Crew(float dt, Vector3 eye)
        {
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                var r = runners[i];
                r.age += dt;
                const float pace = 4.2f;
                var to = r.next < r.way.Count ? Vector3.ProjectOnPlane(r.way[r.next] - r.at, Vector3.up) : Vector3.zero;
                if (r.next < r.way.Count && to.magnitude < 0.6f) { r.next++; continue; }
                if (r.next >= r.way.Count || r.age > 26f) { game.look.puffs.Burst(r.at, 0.2f, 5, 0.8f, 0.6f, 0.25f, LandLook.Dust(r.at, 0.3f)); CellAssets.Kill(r.body.gameObject); runners.RemoveAt(i); continue; }
                r.at += to.normalized * pace * dt;
                r.at.y = game.world.Height(r.at.x, r.at.z);
                r.yaw = Mathf.MoveTowardsAngle(r.yaw, Quaternion.LookRotation(to).eulerAngles.y, 420f * dt);
                r.body.transform.SetPositionAndRotation(r.at, Quaternion.Euler(0f, r.yaw, 0f));
                r.body.Tick(dt, pace / r.body.transform.localScale.x);
                if ((r.at - eye).sqrMagnitude < 90f * 90f) r.body.Animate(clock);
            }
        }

        /// Out of the game, without breaking (it went home).
        public void Remove(Vehicle v)
        {
            if (v.body == null) return;
            (v.side == 0 ? yours : others).Remove(v);
            v.strength = 0f;
            game.orders.Forget(v);
            Lost(v);
            foreach (var c in v.cargo.ToList()) Remove(c);
            CellAssets.Kill(v.body.gameObject);
        }

        void OnDestroy() { shots?.Clear(); if (netMesh != null) CellAssets.Kill(netMesh); VehicleBody.Forget(); }
    }
}

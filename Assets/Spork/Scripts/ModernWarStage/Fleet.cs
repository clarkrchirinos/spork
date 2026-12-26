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
    /// All real land vehicles, yours and the others', and what can be attacked: building them in the yard, driving, fighting (see
    /// VehicleMind.cs), mending, falling apart, and their crews running home.
    public partial class Fleet : MonoBehaviour
    {
        public const int Most = 10, MostWaiting = 5;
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
                var v = f.Add(s.design, g.world.Yours.at + s.at, s.yaw, 0);
                v.strength = v.most * Mathf.Clamp(s.left, 0.05f, 1f);
                v.group = s.group;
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

        public City.Building Yard => City.buildings.Find(b => b.kind == CityKind.Yard && b.Done);
        /// Every hut and home has a crew for one.
        public int Crews => Mathf.Min(Most, City.Count(CityKind.Hut) + City.Count(CityKind.Home, true));
        static float Whole(Design d) => 9f + d.Numbers().price * 0.22f;

        /// Why this one can't be built now; null: it can.
        public string Wrong(Design d)
        {
            if (City.Count(CityKind.Yard) == 0) return "First build a vehicle yard. It is under Buildings.";
            if (Yard == null) return "The vehicle yard isn't finished yet.";
            if (d.Missing() != null) return $"It still needs {d.Missing()}. Press Change.";
            if (yours.Count + jobs.Count >= Most) return $"You have {Most} vehicles, that is all the yard can look after.";
            if (yours.Count + jobs.Count >= Crews) return "Every vehicle needs a crew. Build another home.";
            if (jobs.Count >= MostWaiting) return "The yard has enough to do for now.";
            int price = d.Numbers().price;
            return game.Shells < price ? $"You need {price - Mathf.FloorToInt(game.Shells)} more shells." : null;
        }

        /// The yard gets to work. (A design changed later changes only the ones after that.)
        public bool Build(Design d)
        {
            if (Wrong(d) != null) return false;
            game.Shells -= d.Numbers().price;
            jobs.Add(new Job { design = d.Clone(), left = Whole(d), whole = Whole(d) });
            game.sounds.Begin(Yard.at);
            game.autoSave.Soon();
            return true;
        }

        public Vehicle Add(Design d, Vector3 at, float yaw, int side)
        {
            var v = new Vehicle { design = d, n = d.Numbers(), side = side, at = at, post = at, yaw = yaw, think = R(0f, 0.4f) };
            v.most = v.strength = v.n.strength;
            v.body = new GameObject(side == 0 ? "Vehicle" : "Their vehicle").AddComponent<VehicleBody>();
            v.body.transform.SetParent(transform, false);
            v.body.Build(d);
            v.Lie(0f, game.world.Nearest(at));
            (side == 0 ? yours : others).Add(v);
            return v;
        }

        /// The city was changed: where one can drive, and which towers there are.
        public void Settle()
        {
            forts.RemoveAll(f => f.building != null && !City.buildings.Contains(f.building));
            foreach (var b in City.buildings)
                if ((b.kind == CityKind.Tower && b.Done || b.kind == CityKind.Hall) && !forts.Exists(f => f.building == b))
                {
                    bool tower = b.kind == CityKind.Tower;
                    float most = tower ? Fort.TowerStrength : Fort.HallStrength;
                    forts.Add(new Fort { building = b, tower = tower, at = b.at, room = b.Info.radius, high = tower ? 9.2f : 8f, most = most, strength = most * Mathf.Clamp(tower ? 1f - b.hurt : City.hall, 0.05f, 1f) });
                }
            var land = ways.On(City.isle);
            var round = new List<Vector3> { new Vector3(City.at.x, 1.9f, City.at.z) };
            // (One drives in and out of the yard, and over the airfield.)
            foreach (var b in City.buildings) if (b.kind != CityKind.Airfield) round.Add(new Vector3(b.at.x, b.Info.radius * 0.96f, b.at.z));
            foreach (var f in forts) if (f.building == null && f.Stands) round.Add(new Vector3(f.at.x, f.room, f.at.z));
            var roads = new List<Vector3> { new Vector3(City.at.x, Streets.Square, City.at.z) };
            foreach (var s in City.streets.all) foreach (var p in s.way) roads.Add(new Vector3(p.x, Streets.Half + 0.5f, p.z));
            land.Settle(round, roads);
        }

        // ---------- Orders ----------

        /// Everybody goes there and spreads out round it. Gives back how far off the nearest place is they can get to.
        public float Send(List<Vehicle> who, Vector3 to, Vehicle.Order order = Vehicle.Order.Go)
        {
            float off = 0f;
            for (int i = 0; i < who.Count; i++)
            {
                var v = who[i];
                var land = ways.At(v.at);
                var spot = to;
                // (To another island: to the beach that is nearest to it.)
                var mid = land.Snap(to, v.n.Grade, v.at);
                float a = i * 2.39996f, r = 3.7f * Mathf.Sqrt(i);
                spot = i == 0 ? mid : land.Snap(mid + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, v.n.Grade, v.at);
                off = Mathf.Max(off, Vector3.ProjectOnPlane(mid - to, Vector3.up).magnitude);
                v.guard = false;
                v.Send(order, spot);
            }
            return off;
        }

        public void Attack(List<Vehicle> who, Target t) { foreach (var v in who) { v.guard = false; v.Send(Vehicle.Order.Attack, t.At, t); } }

        public void Home(List<Vehicle> who)
        {
            var yard = Yard;
            Send(who, yard != null ? yard.Door + (yard.Door - yard.at).normalized * 2f : City.at + Vector3.back * 7f, Vehicle.Order.Home);
        }

        // ---------- Every moment ----------

        public void Step(float dt, float night)
        {
            if (dt <= 0f) return;
            clock += dt;
            Work(dt);
            Think(dt);
            int looks = 2;
            foreach (var v in All)
            {
                if (!v.wants || looks == 0) continue;
                looks--;
                v.wants = false;
                v.way ??= new List<Vector3>();
                if (!ways.At(v.at).Find(v.at, v.goal, v.n.Grade, v.way)) v.way = null;
                v.next = 0;
            }
            Apart(dt);
            var eye = game.cam.transform.position;
            foreach (var v in All)
            {
                v.sinceHit += dt;
                v.cool -= dt;
                v.caught = Mathf.Max(0f, v.caught - dt);
                v.Drive(dt, ways.At(v.at));
                float aim = v.foe != null && v.foe.Stands ? Mathf.DeltaAngle(v.yaw, Quaternion.LookRotation(Vector3.ProjectOnPlane(v.foe.At - v.at, Vector3.up) + Vector3.forward * 1e-4f).eulerAngles.y) : 0f;
                v.body.Step(dt, aim, clock + v.think, 1f);
                if ((v.at - eye).sqrMagnitude < 150f * 150f) Breath(v, dt, night);
            }
            foreach (var f in forts) f.sinceHit += dt;
            Mend(dt);
            shots.Step(dt);
            Nets();
            Clouds(dt);
            Wrecks(dt);
            Crew(dt, eye);
            sparks.Step(dt);
        }

        /// The yard builds one after the other.
        void Work(float dt)
        {
            if (jobs.Count == 0 || Yard == null) return;
            var j = jobs[0];
            j.left -= dt;
            if (j.left > 0f) return;
            jobs.RemoveAt(0);
            var yard = Yard;
            var v = Add(j.design, yard.at, yard.yaw, 0);
            // It rolls out, and makes room for the next one.
            var land = ways.At(v.at);
            for (int i = 0; i < 24; i++)
            {
                var spot = land.Snap(yard.Door + Quaternion.Euler(0f, yard.yaw + (i % 2 == 0 ? 90f : -90f), 0f) * Vector3.forward * (1.5f + i / 2 * 2.2f) + (yard.Door - yard.at).normalized * 1.8f, v.n.Grade, yard.Door);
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
            const float gap = 3.1f;
            var all = All;
            for (int i = 0; i < all.Count; i++)
                for (int k = i + 1; k < all.Count; k++)
                {
                    Vehicle a = all[i], b = all[k];
                    var d = a.at - b.at;
                    d.y = 0f;
                    float far = d.magnitude;
                    // (Rams have to get closer to each other.)
                    float room = a.side != b.side && (a.n.arm == Arm.Ram || b.n.arm == Arm.Ram) ? 2.7f : gap;
                    if (far >= room) continue;
                    var way = far > 0.05f ? d / far : Turn() * Vector3.forward;
                    float push = Mathf.Min(room - far, 3.2f * dt);
                    // Who stands makes way for who drives.
                    float share = a.Moving == b.Moving ? 0.5f : a.Moving ? 0.25f : 0.75f;
                    void Shove(Vehicle v, Vector3 by) { var p = v.at + by; var land = ways.At(v.at); if (land.Open(p, v.n.Grade) && (land.Clear(p) || !land.Clear(v.at))) v.at = p; }
                    // (Two that meet head on go round each other to the right.)
                    var side = Vector3.Cross(Vector3.up, way) * 0.6f;
                    Shove(a, (way + (a.Moving && b.Moving ? side : Vector3.zero)) * push * share);
                    Shove(b, (-way - (a.Moving && b.Moving ? side : Vector3.zero)) * push * (1f - share));
                    // Somebody is parked where it wants to go: near enough.
                    foreach (var (v, o) in new[] { (a, b), (b, a) })
                        if (v.way != null && v.next == v.way.Count - 1 && !o.Moving && (v.way[v.next] - o.at).magnitude < 2.2f && (v.order == Vehicle.Order.Go || v.order == Vehicle.Order.Home)) { v.way = null; v.order = Vehicle.Order.None; }
                }
        }

        void Mend(float dt)
        {
            var yard = Yard;
            foreach (var v in yours)
            {
                if (v.strength >= v.most || v.sinceHit < 5f || v.pace > 1f) continue;
                bool there = yard != null && (v.at - yard.Door).magnitude < MendNear;
                if (!there && (v.at - City.at).magnitude > MendNear) continue;
                v.strength = Mathf.Min(v.most, v.strength + v.most * (there ? MendYard : MendFire) * dt);
                if (there && R(0f, 1f) < dt * 1.2f) { game.sounds.Part(v.at); sparks.Chips(v.at + Vector3.up * R(0.6f, 1.4f) + Turn() * Vector3.forward * 1.1f, Vector3.up, 3, new Color(0.8f, 0.6f, 0.35f), 2f); }
            }
            foreach (var f in forts)
            {
                if (f.building != null && f.sinceHit > 8f) f.strength = Mathf.Min(f.most, f.strength + f.most * 0.008f * dt);
                if (f.building == null) continue;
                if (f.tower) f.building.hurt = 1f - f.strength / f.most; else City.hall = f.strength / f.most;
            }
            City.calm = !others.Exists(v => v.Stands && (v.at - City.at).magnitude < City.reach + 20f);
        }

        /// Smoke from the chimney, and dust from the wheels.
        void Breath(Vehicle v, float dt, float night)
        {
            var look = game.look;
            if (v.body.Chimney is Vector3 top && look.puffs.R(0f, 1f) < dt * (1.6f + v.pace * 0.7f))
                look.puffs.Add(top, Vector3.up * look.puffs.R(0.9f, 1.5f) + LandLook.Wind * 0.8f, look.puffs.R(1.1f, 1.9f), 0.12f, look.puffs.R(0.35f, 0.6f), Color.Lerp(new Color(0.93f, 0.9f, 0.92f, 0.38f), new Color(0.5f, 0.45f, 0.62f, 0.2f), night));
            if (v.strength < v.most * 0.45f && look.puffs.R(0f, 1f) < dt * 5f)
                look.puffs.Add(v.at + Vector3.up * 1.4f + Turn() * Vector3.forward * 0.4f, Vector3.up * 1.6f + LandLook.Wind * 0.8f, look.puffs.R(1.2f, 2f), 0.2f, look.puffs.R(0.6f, 0.9f), new Color(0.2f, 0.17f, 0.2f, 0.42f));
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
            if (runners.Count >= 6) return;
            var who = v.side == 0 ? game.data.creature : game.pretend.CreatureOf(v.side);
            if (who == null) return;
            var r = new Runner { at = v.at + v.Ahead * -1.2f, yaw = v.yaw + 180f, body = new GameObject("crew").AddComponent<CreatureBody>() };
            r.body.transform.SetParent(transform, false);
            CellAssets.shareTints = true;
            try { r.body.Build(who); } finally { CellAssets.shareTints = false; }
            r.body.transform.localScale = Vector3.one * Mathf.Min(1f, Townsfolk.Tall / Mathf.Max(0.2f, r.body.Height));
            r.body.groundAt = p => game.world.Height(p.x, p.z);
            var isle = game.world.Nearest(v.at);
            var to = City.at;
            if (v.side != 0) foreach (var c in isle.coast) if ((c - v.at).sqrMagnitude < (to - v.at).sqrMagnitude || to == City.at) to = c;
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
            (v.side == 0 ? yours : others).Remove(v);
            v.strength = 0f;
            game.orders.Forget(v);
            CellAssets.Kill(v.body.gameObject);
        }

        void OnDestroy() { shots?.Clear(); if (netMesh != null) CellAssets.Kill(netMesh); VehicleBody.Forget(); }
    }
}

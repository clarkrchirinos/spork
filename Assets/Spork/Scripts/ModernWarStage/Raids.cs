using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Somebody to fight, until the other peoples really live (piece 6): a lookout of one of them on the free place of your island,
    /// and now and then a boat that brings vehicles ashore. At first nobody comes, then one at a time, and slowly more.
    public class Raids
    {
        /// Seconds from your first yard or tower to the first one, and from the end of one to the next (and as much again at random).
        public const float First = 480f, Between = 330f, Spread = 150f;
        public const int MostAtOnce = 6, LookoutShells = 150;
        /// How far from the city they land, at least and at most.
        const float NearLanding = 65f, FarLanding = 230f;

        readonly ModernWarGame game;
        readonly System.Random dice;
        ModernSave M => game.data.modern;
        Fleet Fleet => game.fleet;
        City City => game.city;
        float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        public Raids(ModernWarGame g) { game = g; dice = new System.Random(g.data.map * 31 + g.data.modern.raids * 977 + 5); }

        // ---------- The lookout ----------

        /// Where it is, whose it is, and what still stands of it. (None: there is no room for it, or it was taken.)
        public Vector3 lookout { get; private set; }
        public int owner { get; private set; }
        public readonly List<Fort> towers = new List<Fort>();
        public readonly List<Vehicle> guards = new List<Vehicle>();
        readonly Dictionary<Fort, Transform> shown = new Dictionary<Fort, Transform>();
        readonly List<Mesh> made = new List<Mesh>();
        Transform camp;
        PretendWorld.City place;
        public bool LookoutStands => place != null && M.lookout == 0;

        Transform Show(string what, Mesh m, Vector3 at, float yaw)
        {
            made.Add(m);
            var go = new GameObject(what);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.transform.SetParent(Fleet.transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            return go.transform;
        }

        public void Settle()
        {
            place = game.pretend.cities.Find(c => c.isle == 0 && c.empty);
            if (place == null) return;
            owner = 1 + game.data.map % (game.pretend.peoples.Count - 1);
            lookout = place.at;
            if (M.lookout != 0) return;
            var isle = game.world.Yours;
            var colour = game.pretend.ColourOf(owner);
            var look = CityBuildings.Colours.Of(colour);
            var home = Vector3.ProjectOnPlane(City.at - lookout, Vector3.up).normalized;
            float yaw = Quaternion.LookRotation(home).eulerAngles.y;
            // Free, level ground near a wanted spot.
            var taken = new List<(Vector3 at, float room)>();
            Vector3? Free(Vector3 want, float room)
            {
                for (int i = 0; i < 70; i++)
                {
                    float a = i * 2.39996f, r = 1.15f * Mathf.Sqrt(i);
                    var p = want + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    p.y = isle.Height(p.x, p.z);
                    if (isle.Depth(p.x, p.z) > -0.5f || isle.Blocked(p, room) || taken.Exists(t => (t.at - p).magnitude < t.room + room + 0.4f)) continue;
                    float low = p.y, high = p.y;
                    for (int k = 0; k < 8; k++) { float b = k * Mathf.PI / 4f, h = isle.Height(p.x + Mathf.Cos(b) * room, p.z + Mathf.Sin(b) * room); low = Mathf.Min(low, h); high = Mathf.Max(high, h); }
                    if (high - low > 3f) continue;
                    taken.Add((p, room));
                    p.y = high + 0.12f;
                    return p;
                }
                return null;
            }
            var side = Vector3.Cross(Vector3.up, home);
            foreach (float s in new[] { 1f, -1f })
                if (Free(lookout + home * 7f + side * s * 7.5f, 2.4f) is Vector3 p)
                {
                    var f = new Fort { side = owner, tower = true, at = p, room = 2.3f, high = 9.2f, most = Fort.TowerStrength * 0.8f, strength = Fort.TowerStrength * 0.8f };
                    towers.Add(f);
                    shown[f] = Show("Their tower", CityBuildings.Model(CityKind.Tower, 0, look).Build("tower"), p, yaw);
                    Fleet.forts.Add(f);
                }
            if (Free(lookout - home * 4f, 3f) is Vector3 hut)
            {
                camp = Show("Their hut", CityBuildings.Model(CityKind.Home, 2, look).Build("hut"), hut, yaw);
                // Barrels, logs and a cooking place before the door.
                var w = new Works();
                Vector3 On(float ahead, float right) { var q = hut + home * ahead + side * right; q.y = isle.Height(q.x, q.z); return q - hut; }
                w.Of(Craft.Kind.Stone, new Color(0.5f, 0.46f, 0.44f));
                for (int i = 0; i < 9; i++) { float a = i * Mathf.PI * 2f / 9f; w.Ball(On(6f + Mathf.Cos(a) * 0.9f, Mathf.Sin(a) * 0.9f) + Vector3.up * 0.12f, new Vector3(0.27f, 0.2f, 0.25f), 7, 5); }
                w.Of(Craft.Kind.Wood, new Color(0.45f, 0.29f, 0.19f));
                foreach (float r in new[] { 2.3f, -2.3f }) w.Rod(On(5f, r) + Vector3.up * 0.25f, On(7.2f, r) + Vector3.up * 0.25f, 0.24f);
                foreach (var (a, b) in new[] { (2f, 4f), (2.9f, 4.4f), (2.2f, 5.1f) }) w.Of(Craft.Kind.Wood, new Color(0.6f, 0.4f, 0.24f)).Round(On(a, b), 12, (0f, 0.34f), (0.45f, 0.44f), (0.9f, 0.34f));
                Show("Their things", w.Build("camp"), hut, 0f).SetParent(camp, true);
            }
            game.pretend.Claim(place, owner, lookout + Vector3.up * 9f);
            for (int i = 0; i < 3; i++)
            {
                var d = Design.Surprise(dice, p => p.start, colour, true);
                var v = Fleet.Add(d, lookout, yaw, owner);
                var spot = Fleet.ways.On(isle).Snap(lookout + home * (13f + i % 2 * 2f) + side * (i - 1) * 6f, v.n.Grade);
                (v.at, v.post, v.guard) = (spot, spot, true);
                v.Lie(0f, isle);
                guards.Add(v);
            }
        }

        /// Nothing grows where they have built.
        public void Wear(LandLook look)
        {
            foreach (var f in towers) if (f.Stands) look.Wear(f.at, 2.6f, 0.9f);
            if (camp != null && LookoutStands) look.Wear(camp.position, 3f, 0.9f);
        }

        /// A tower or a hall has been broken.
        public void Fallen(Fort f)
        {
            var puffs = game.look.puffs;
            for (int i = 0; i < 16; i++) puffs.Add(f.at + Vector3.up * R(0.3f, f.high * 0.8f) + Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(0.3f, 2f), Vector3.up * R(0.3f, 1.4f) + Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(0.5f, 2.4f), R(1.6f, 3f), 0.7f, R(1.6f, 2.8f), new Color(0.84f, 0.77f, 0.7f, 0.55f));
            game.sounds.War("Gate", f.at, 0.7f, 0.2f);
            if (f.building == null)
            {
                Fleet.forts.Remove(f);
                if (shown.TryGetValue(f, out var t)) CellAssets.Kill(t.gameObject);
                shown.Remove(f);
                game.city.changed = true;
                Taken();
                return;
            }
            if (f.tower)
            {
                // It has to grow again, once it is quiet.
                Fleet.forts.Remove(f);
                (f.building.grown, f.building.hurt) = (0.02f, 0f);
                f.building.growth?.Show(0.02f);
                game.city.changed = true;
                game.hud.events.Add("One of your towers has fallen. It is built again when they are gone.", 10f, true);
                return;
            }
            // (A city can't be lost yet: that comes with the boats.)
            f.strength = f.most * (City.hall = 0.25f);
            int loot = Mathf.FloorToInt(Mathf.Min(120f, game.Shells * 0.25f));
            game.Shells -= loot;
            game.hud.events.Add($"They broke the gate of the city hall and took {loot} shells. Now they drive home. Towers would help.", 16f, true);
            foreach (var v in raiders.ToList()) SendHome(v);
        }

        void Taken()
        {
            if (M.lookout != 0 || place == null || towers.Exists(t => t.Stands) || guards.Exists(g => g.Stands)) return;
            M.lookout = 1;
            game.pretend.Leave(place);
            if (camp != null)
            {
                for (int i = 0; i < 10; i++) game.look.puffs.Add(camp.position + Vector3.up * R(0.5f, 3f), Vector3.up * R(0.4f, 1.2f), R(1.4f, 2.4f), 0.6f, 1.9f, new Color(0.84f, 0.77f, 0.7f, 0.5f));
                CellAssets.Kill(camp.gameObject);
                camp = null;
            }
            game.Shells += LookoutShells;
            var parts = Find(3);
            game.city.changed = true;
            game.sounds.War("Cheer", lookout, 0.5f, 1f);
            game.hud.events.Add($"The lookout of the {game.pretend.peoples[owner]} is gone, and the place is free. You find {LookoutShells} shells" + (parts.Count > 0 ? $" and new parts: <b>{string.Join(", ", parts)}</b>." : "."), 24f);
            game.autoSave.Soon();
        }

        /// The next new parts for the maker. Gives back what they are called.
        List<string> Find(int many)
        {
            var names = new List<string>();
            foreach (var id in DesignParts.Won) if (names.Count < many && !M.parts.Contains(id)) { M.parts.Add(id); names.Add(DesignParts.Of(id).name); }
            return names;
        }

        // ---------- The raids ----------

        public readonly List<Vehicle> raiders = new List<Vehicle>();
        class Boat { public Transform body; public Vector3 sea, shore, land; public float k; public int stage; public List<(Design design, VehicleBody body)> cargo = new List<(Design, VehicleBody)>(); public int side; }
        Boat boat;
        Mesh boatMesh;
        int fought;
        public bool Going => boat != null || raiders.Count > 0;
        public Vector3? BoatAt => boat?.body.position;
        /// Seconds until the next one.
        public float Wait => M.raidIn;

        public void Step(float dt)
        {
            guards.RemoveAll(g => !g.Stands && g.order != Vehicle.Order.Leave || g.body == null);
            if (LookoutStands && guards.TrueForAll(g => !g.Stands)) Taken();
            foreach (var v in raiders.Concat(guards).ToList())
                if (v.order == Vehicle.Order.Leave && !v.Moving)
                {
                    if (raiders.Contains(v) && boat != null && boat.stage != 1) continue;
                    game.look.puffs.Burst(v.at, 0.6f, 8, 1.2f, 0.9f, 0.6f, LandLook.Dust(v.at, 0.4f));
                    raiders.Remove(v);
                    guards.Remove(v);
                    Fleet.Remove(v);
                }
            raiders.RemoveAll(v => v.strength <= 0f);
            if (boat != null) { Sail(dt); return; }
            if (City.Count(CityKind.Yard, true) + City.Count(CityKind.Tower, true) == 0) return;
            if (M.raidIn <= 0f && M.raids == 0) M.raidIn = First;
            if ((M.raidIn -= dt) <= 0f) { Start(); if (boat == null) M.raidIn = 60f; }
        }

        /// How many come next.
        public int Next => Mathf.Min(MostAtOnce, 1 + M.raids / 2);

        /// Which shore they can land at.
        bool Landing(out Vector3 shore, out Vector3 land, out Vector3 sea)
        {
            var isle = game.world.Yours;
            var ways = Fleet.ways.On(isle);
            var goal = ways.Snap(City.at + Vector3.back * 6f, 0);
            (shore, land, sea) = (default, default, default);
            int first = dice.Next(isle.coast.Length);
            for (int i = 0; i < isle.coast.Length; i += 3)
            {
                var c = isle.coast[(first + i) % isle.coast.Length];
                var out_ = Vector3.ProjectOnPlane(c - isle.at, Vector3.up).normalized;
                float far = Vector3.ProjectOnPlane(c - City.at, Vector3.up).magnitude;
                if (far < NearLanding || far > FarLanding || (c - lookout).magnitude < 40f && LookoutStands) continue;
                var p = c - out_ * 8f;
                if (!ways.Open(p, 0) || !ways.Joined(p, goal, 0)) continue;
                var q = c + out_ * 70f;
                bool deep = true;
                for (float d = 10f; d <= 70f; d += 6f) deep &= game.world.Depth(c.x + out_.x * d, c.z + out_.z * d) > 1.2f;
                if (!deep) continue;
                (shore, land, sea) = (c + out_ * 3.5f, new Vector3(p.x, isle.Height(p.x, p.z), p.z), q);
                shore.y = sea.y = Island.SeaY;
                return true;
            }
            return false;
        }

        static readonly string[] Winds = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };
        public static string Wind(Vector3 way) => Winds[Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 360f) / 45f) % 8];

        /// They set out. (Also for the checks.)
        public void Start()
        {
            if (boat != null || !Landing(out var shore, out var land, out var sea)) return;
            int side = 1 + dice.Next(game.pretend.peoples.Count - 1), many = Next;
            var colour = game.pretend.ColourOf(side);
            boat = new Boat { shore = shore, land = land, sea = sea, side = side };
            if (boatMesh == null) made.Add(boatMesh = Ferry(colour)); else { CellAssets.Kill(boatMesh); made.Remove(boatMesh); made.Add(boatMesh = Ferry(colour)); }
            boat.body = new GameObject("Their boat").transform;
            boat.body.SetParent(Fleet.transform, false);
            boat.body.gameObject.AddComponent<MeshFilter>().sharedMesh = boatMesh;
            boat.body.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            for (int i = 0; i < many; i++)
            {
                var d = Design.Surprise(dice, p => p.start || M.raids > 3, colour, true);
                var b = new GameObject("on deck").AddComponent<VehicleBody>();
                b.transform.SetParent(boat.body, false);
                b.Build(d);
                b.transform.localPosition = new Vector3((i % 2 - 0.5f) * (many > 1 ? 3.4f : 0f), 0.75f, 2.6f - i / 2 * 4.8f);
                boat.cargo.Add((d, b));
            }
            fought = Fleet.beaten;
            Pose(0f);
            string who = game.pretend.peoples[side];
            game.hud.events.Add($"A boat of the {who} is coming, in the <b>{Wind(shore - City.at)}</b>, with " + (many == 1 ? "a vehicle" : many + " vehicles") + " on board. They want your shells.", 18f, true);
            game.sounds.War("Alarm", game.cam.transform.position, 0.45f, 1f);
        }

        void Pose(float dt)
        {
            var way = Vector3.ProjectOnPlane(boat.shore - boat.sea, Vector3.up).normalized;
            float k = boat.stage == 1 ? 1f : boat.k;
            var p = Vector3.Lerp(boat.sea, boat.shore, 1f - (1f - k) * (1f - k));
            p.y = Island.SeaY + 0.12f + 0.1f * Mathf.Sin(Time.time * 1.3f);
            boat.body.SetPositionAndRotation(p, Quaternion.LookRotation(way) * Quaternion.Euler(1.5f * Mathf.Sin(Time.time * 0.9f), 0f, 2f * Mathf.Sin(Time.time * 0.7f)));
        }

        void Sail(float dt)
        {
            const float time = 13f;
            Pose(dt);
            if (boat.stage == 0)
            {
                if ((boat.k += dt / time) < 1f) return;
                boat.stage = 1;
                var isle = game.world.Yours;
                var ways = Fleet.ways.On(isle);
                var ahead = Vector3.ProjectOnPlane(boat.land - boat.shore, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up, ahead);
                for (int i = 0; i < boat.cargo.Count; i++)
                {
                    var (d, b) = boat.cargo[i];
                    CellAssets.Kill(b.gameObject);
                    var v = Fleet.Add(d, boat.land, Quaternion.LookRotation(ahead).eulerAngles.y, boat.side);
                    v.at = ways.Snap(boat.land + side * (i % 2 == 0 ? 1.9f : -1.9f) * (boat.cargo.Count > 1 ? 1f : 0f) + ahead * (i / 2) * 4.4f, 0);
                    v.post = v.at;
                    // (The first ones are only trying.)
                    v.strength = v.most *= Mathf.Lerp(0.7f, 1f, M.raids / 6f);
                    v.Lie(0f, isle);
                    game.look.puffs.Burst(v.at, 0.8f, 8, 1.4f, 0.9f, 0.6f, LandLook.Dust(v.at, 0.4f));
                    raiders.Add(v);
                }
                boat.cargo.Clear();
                return;
            }
            if (boat.stage == 1)
            {
                foreach (var v in raiders)
                    if (v.order == Vehicle.Order.None || v.order == Vehicle.Order.Attack && v.target == null) { var t = Prey(v); if (t != null) v.Send(Vehicle.Order.Attack, t.At, t); }
                    // (Whoever stands in their way is dealt with first.)
                    else if (v.order == Vehicle.Order.Attack && v.target is Fort && Fleet.yours.Find(o => o.Stands && o.Far(v.at) < 11f) is Vehicle near) v.Send(Vehicle.Order.Attack, near.at, near);
                if (raiders.Count > 0) return;
                boat.stage = 2;
                Over();
                return;
            }
            if ((boat.k -= dt / time) > 0f) return;
            CellAssets.Kill(boat.body.gameObject);
            boat = null;
        }

        /// What a raider goes for: what is near, towers before the hall. Never a home.
        Target Prey(Vehicle v)
        {
            Target best = null;
            float least = float.MaxValue;
            foreach (var t in Fleet.Targets())
            {
                if (t.side != 0 || !t.Stands) continue;
                float far = t.Far(v.at) + (t is Vehicle ? 12f : ((Fort)t).tower ? 0f : 25f);
                if (far < least) (least, best) = (far, t);
            }
            return best;
        }

        void Over()
        {
            bool won = Fleet.beaten > fought;
            M.raids++;
            M.raidIn = Between + R(0f, Spread);
            var part = won ? Find(1) : new List<string>();
            game.hud.events.Add(part.Count > 0 ? $"The raid is over. In the wrecks your people find a new part: <b>{part[0]}</b>." : "The raid is over. The boat sails away.", 14f);
            game.autoSave.Soon();
        }

        /// Turns round and drives back to the shore.
        public void SendHome(Vehicle v)
        {
            v.foe = null;
            v.guard = false;
            var to = boat != null && raiders.Contains(v) ? boat.land : v.at;
            if (to == v.at) foreach (var c in game.world.Nearest(v.at).coast) if (to == v.at || (c - v.at).sqrMagnitude < (to - v.at).sqrMagnitude) to = c;
            v.Send(Vehicle.Order.Leave, to);
        }

        /// A flat boat with a ramp in front.
        static Mesh Ferry(Color c)
        {
            var w = new Works();
            Color wood = new Color(0.5f, 0.33f, 0.21f), pale = new Color(0.7f, 0.52f, 0.34f), brass = new Color(0.92f, 0.68f, 0.28f);
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            w.Of(Craft.Kind.Wood, wood);
            // A broad hull, narrower below.
            w.Skin(12, 14, (u, v) => { float t = v * 2f - 1f, k = 1f - 0.22f * Mathf.Pow(Mathf.Abs(t), 4f), a = Mathf.Lerp(-90f, 90f, u) * Mathf.Deg2Rad; return V(Mathf.Sin(a) * 3.7f * k, 0.7f - Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.45f) * (1.25f - 0.35f * t * t), t * 6.6f); }, v => V(0f, 3f, (v * 2f - 1f) * 6.6f));
            w.Skin(12, 14, (u, v) => { float t = v * 2f - 1f, k = 1f - 0.22f * Mathf.Pow(Mathf.Abs(t), 4f), a = Mathf.Lerp(-90f, 90f, u) * Mathf.Deg2Rad; return V(Mathf.Sin(a) * 3.7f * k, 0.7f - Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.45f) * (1.25f - 0.35f * t * t), t * 6.6f); }, v => V(0f, -9f, (v * 2f - 1f) * 6.6f));
            foreach (float z in new[] { -6.6f, 6.6f }) w.Flat(V(0f, 0.2f, 0f), V(-2.9f, 0.72f, z), V(2.9f, 0.72f, z), V(2.3f, -0.1f, z), V(-2.3f, -0.1f, z));
            for (int i = 0; i < 15; i++) w.Of(Craft.Kind.Wood, i % 2 == 0 ? pale : pale * 0.92f).Box(V(0f, 0.6f, -6.1f + i * 0.87f), 6.1f, 0.1f, 0.84f);
            foreach (float s in new[] { -1f, 1f })
            {
                w.Of(Craft.Kind.Painted, c).Box(V(s * 3.35f, 0.7f, 0f), 0.22f, 0.75f, 10.6f);
                w.Of(Craft.Kind.Iron, brass).Rod(V(s * 3.35f, 1.5f, -5.3f), V(s * 3.35f, 1.5f, 5.3f), 0.07f);
                // Shields of shell along the sides, and paddles.
                for (int i = 0; i < 5; i++) w.Of(Craft.Kind.Painted, i % 2 == 0 ? new Color(0.97f, 0.9f, 0.77f) : c).Ball(V(s * 3.52f, 1.05f, -4.2f + i * 2.1f), V(0.1f, 0.42f, 0.5f), 10, 7);
                for (int i = 0; i < 4; i++) { var a = V(s * 3.4f, 1.1f, -3.2f + i * 2.1f); var b = V(s * 5.3f, -0.1f, -3.9f + i * 2.1f); w.Of(Craft.Kind.Wood, pale).Rod(a, b, 0.06f); w.Ball(b, V(0.34f, 0.12f, 0.2f), 8, 5); }
            }
            w.at = Matrix4x4.TRS(V(0f, 0.72f, 6.5f), Quaternion.Euler(-24f, 0f, 0f), Vector3.one);
            w.Of(Craft.Kind.Wood, wood).Box(V(0f, 0f, 1.1f), 5.2f, 0.14f, 2.2f);
            w.at = Matrix4x4.identity;
            w.Of(Craft.Kind.Wood, wood).Round(V(0f, 0.6f, -5.4f), 8, (0f, 0.16f), (6.4f, 0.09f));
            w.Of(Craft.Kind.Cloth, c).Cloth(8, t => (V(-2.5f + 5f * t, 2.9f, -5.2f + 0.8f * Mathf.Sin(t * Mathf.PI)), V(-1.9f + 3.8f * t, 6.4f, -5.25f + 0.55f * Mathf.Sin(t * Mathf.PI))), 0f);
            w.Of(Craft.Kind.Painted, new Color(1f, 0.8f, 0.42f), true).Round(V(2.6f, 1.5f, 5.2f), 8, (0f, 0.13f), (0.12f, 0.2f), (0.36f, 0.2f), (0.44f, 0.12f));
            return w.Build("ferry");
        }

        public void Clear() { foreach (var m in made) if (m != null) CellAssets.Kill(m); made.Clear(); }
    }
}

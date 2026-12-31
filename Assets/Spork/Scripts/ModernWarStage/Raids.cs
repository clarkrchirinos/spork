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
    /// and now and then boats that sail over from another city and bring vehicles ashore. At first nobody comes, then one at a time,
    /// and slowly more.
    public class Raids
    {
        /// Seconds from your first yard or tower to the first one, and from the end of one to the next (and as much again at random).
        public const float First = 480f, Between = 330f, Spread = 150f;
        public const int MostAtOnce = 8, LookoutShells = 5000;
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
            owner = game.civs.Lookout;
            lookout = place.at;
            if (M.lookout != 0) return;
            var isle = game.world.Yours;
            var colour = game.pretend.ColourOf(owner);
            var look = CityBuildings.Colours.Of(colour);
            var home = Vector3.ProjectOnPlane(City.at - lookout, Vector3.up).normalized;
            float yaw = Quaternion.LookRotation(home).eulerAngles.y;
            var taken = new List<(Vector3 at, float room)>();
            Vector3? Free(Vector3 want, float room) => Towns.Level(isle, want, room, taken);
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
            if (f.town != null) { game.towns.Fallen(f); return; }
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
                f.city.changed = true;
                game.hud.events.Add(f.side == 0 ? "One of your towers has fallen. It is built again when they are gone." : $"A tower of {f.city.name} is down.", 10f, f.side == 0, f.at);
                return;
            }
            f.city.hall = 0f;
            if (f.side != 0) { game.hud.events.Add("The gate of your city is broken. Stay there: when nobody defends it any more, your flag goes up.", 14f); return; }
            if (M.raids >= OnlyShells) { game.hud.events.Add($"They have broken the gate of <b>{(f.city == City ? "your city hall" : f.city.name)}</b>! Drive them away before their flag is up.", 16f, true, f.at); return; }
            f.strength = f.most * (f.city.hall = 0.25f);
            int loot = Mathf.FloorToInt(Mathf.Min(4000f, game.Shells * 0.25f) / CityMoney.Safe(f.city));
            game.Shells -= loot;
            game.hud.events.Add($"They broke the gate of the city hall and took {loot} shells. Now they drive home. Towers would help.", 16f, true);
            retreat = true;
        }

        void Taken()
        {
            if (M.lookout != 0 || place == null || towers.Exists(t => t.Stands) || guards.Exists(g => g.Stands)) return;
            M.lookout = 1;
            game.pretend.Leave(place);
            game.civs.pennants.Lay();
            game.civs.Did(Deed.Towers, owner);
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

        /// There is peace with them: they leave the lookout, and whoever was on the way turns round.
        public void Peace(int side)
        {
            if (raiders.Exists(v => v.side == side)) retreat = true;
            if (!LookoutStands || owner != side) return;
            foreach (var f in towers.ToList())
            {
                if (!f.Stands) continue;
                f.strength = 0f;
                Fleet.forts.Remove(f);
                if (shown.TryGetValue(f, out var t)) CellAssets.Kill(t.gameObject);
                shown.Remove(f);
            }
            foreach (var g in guards) if (g.Alive) SendHome(g);
            M.lookout = 1;
            game.pretend.Leave(place);
            if (camp != null) CellAssets.Kill(camp.gameObject);
            camp = null;
            game.city.changed = true;
            game.civs.pennants.Lay();
            game.hud.events.Add($"The {game.pretend.peoples[side]} leave their lookout on your island. The place is free.", 12f, false, lookout);
        }

        /// The next new parts for the maker. Gives back what they are called.
        public List<string> Find(int many)
        {
            var names = new List<string>();
            foreach (var id in DesignParts.Won) if (names.Count < many && !M.parts.Contains(id)) { M.parts.Add(id); names.Add(DesignParts.Of(id).name); }
            return names;
        }

        /// New parts for buildings: each people shows you its own.
        public List<string> FindHouse(int many, int people)
        {
            var names = new List<string>();
            var all = HouseParts.Won;
            for (int i = 0; i < all.Length && names.Count < many; i++)
            {
                var d = all[(i + people * 3) % all.Length];
                if (M.parts.Contains(d.id)) continue;
                M.parts.Add(d.id);
                names.Add(d.name);
            }
            return names;
        }

        // ---------- The raids ----------

        /// Those of them who come ashore (also while they are still on board), and their boats.
        public readonly List<Vehicle> raiders = new List<Vehicle>(), boats = new List<Vehicle>();
        /// The first of them only want shells. After those they want a whole city.
        public const int OnlyShells = 2;
        /// Seconds of warning there are at least, how long they fight before they give up, and how many each boat carries.
        public const float Warning = 42f, Patience = 330f;
        const int EachBoat = 3;
        Vector3 origin;
        Town prey;
        int fought;
        bool retreat, homeward;
        float clock;
        public bool Going => boats.Count > 0 || raiders.Count > 0;
        public bool Leaving => Going && homeward;
        public Vector3? BoatAt => boats.Count > 0 ? boats[0].at : (Vector3?)null;
        /// Seconds until the next one.
        public float Wait => M.raidIn;

        public void Step(float dt)
        {
            guards.RemoveAll(g => !g.Stands && g.order != Vehicle.Order.Leave || g.body == null);
            if (LookoutStands && guards.TrueForAll(g => !g.Stands)) Taken();
            foreach (var v in guards.ToList()) if (v.order == Vehicle.Order.Leave && !v.Moving) { guards.Remove(v); Vanish(v); }
            raiders.RemoveAll(v => v.strength <= 0f);
            boats.RemoveAll(v => v.strength <= 0f);
            if (Going) { Raid(dt); return; }
            if (City.owner == 0 ? City.Count(CityKind.Yard, true) + City.Count(CityKind.Tower, true) == 0 && !game.towns.Yours.Any() : !game.towns.Yours.Any()) return;
            if (M.raidIn <= 0f && M.raids == 0) M.raidIn = First;
            if ((M.raidIn -= dt) <= 0f) { Start(); if (!Going) M.raidIn = 60f; }
        }

        void Vanish(Vehicle v)
        {
            if (v.Land) game.look.puffs.Burst(v.at, 0.6f, 8, 1.2f, 0.9f, 0.6f, LandLook.Dust(v.at, 0.4f));
            Fleet.Remove(v);
        }

        /// How many come next.
        public int Next => Mathf.Min(MostAtOnce, 1 + M.raids / 2);

        static readonly string[] Winds = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };
        public static string Wind(Vector3 way) => Winds[Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 360f) / 45f) % 8];
        static float Far(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// Which shore of the city they land at: not right at its walls, and where one can drive to it.
        SeaWays.Beach Landing(Town to, Vector3 whence)
        {
            var ways = Fleet.ways.On(to.isle);
            var goal = ways.Snap(to.At + Vector3.back * 6f, 0);
            SeaWays.Beach best = null;
            float least = float.MaxValue;
            foreach (var b in Fleet.ways.Beaches(to.isle))
            {
                float far = Far(b.land, to.At);
                if (far < NearLanding || far > FarLanding || LookoutStands && Far(b.land, lookout) < 40f || !ways.Joined(b.land, goal, 0)) continue;
                float bad = Far(b.water, whence) + far * 0.5f + R(0f, 160f);
                if (bad < least) (least, best) = (bad, b);
            }
            return best;
        }

        /// They set out from one of the other cities, over the real sea. (Also for the checks.)
        public void Start()
        {
            if (Going) return;
            // (The nearer they live the more often it is them; and mostly it is your first city they want.)
            // (Only those come who are at war with you, or angry; and those who are far away seldom.)
            var from = game.towns.all.Where(t => t.Owner != 0 && !t.First && game.civs.Hostile(t.Owner)).OrderBy(t => Far(t.At, City.at) * R(0.6f, 1.6f) * (game.civs.War(t.Owner) ? 1f : 1.7f)).FirstOrDefault();
            var held = game.towns.Held.ToList();
            if (from == null || held.Count == 0) return;
            prey = City.owner == 0 && (M.raids < OnlyShells || held.Count == 1 || dice.Next(3) > 0) ? game.towns.Home : held[dice.Next(held.Count)];
            var harbour = Fleet.ways.BeachFor(from.isle, from.At, 0, prey.At);
            var beach = harbour == null ? null : Landing(prey, harbour.water);
            if (beach == null) return;
            // (The flying peoples send some of theirs through the air.)
            int side = from.Owner, many = Next, wings = game.civs.Of(side)?.character == Character.Flying && many > 1 ? 1 + many / 4 : 0;
            many -= wings;
            int ships = (many + EachBoat - 1) / EachBoat;
            var colour = game.pretend.ColourOf(side);
            System.Func<DesignPartDef, bool> have = p => p.start || M.raids > 3;
            (origin, retreat, homeward, clock, fought) = (harbour.water, false, false, 0f, Fleet.beaten);
            var way = new List<Vector3>();
            for (int k = 0; k < ships; k++)
            {
                var boat = Fleet.Add(Design.SurpriseBoat(dice, have, colour, true, true), Fleet.ways.Afloat(origin + Quaternion.Euler(0f, k * 120f, 0f) * Vector3.forward * (k == 0 ? 0f : 15f)), 0f, side);
                boat.strength = boat.most *= Mathf.Lerp(0.55f, 1f, M.raids / 8f);
                var water = k == 0 ? beach.water : Fleet.ways.Afloat(beach.water + Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(beach.land - beach.water, Vector3.up).normalized) * (k % 2 == 0 ? 14f : -14f));
                // (There is always time to get ready: from near by they sail more slowly.)
                float len = 0f;
                var last = boat.at;
                if (Fleet.ways.Sea.Find(boat.at, water, 0, way)) foreach (var p in way) { len += Far(p, last); last = p; }
                boat.n.speed = Mathf.Min(boat.n.speed, len / Warning);
                boat.yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(water - boat.at, Vector3.up)).eulerAngles.y;
                var to = k == 0 ? beach : new SeaWays.Beach { isle = beach.isle, land = beach.land, water = water };
                var trip = new Fleet.Trip { boat = boat, from = harbour, to = to, stage = Fleet.Stage.Sailing };
                for (int i = 0; i < EachBoat && raiders.Count < many; i++)
                {
                    var v = Fleet.Add(Design.Surprise(dice, have, colour, true), harbour.land, 0f, side);
                    // (The first ones are only trying.)
                    v.strength = v.most *= Mathf.Lerp(0.7f, 1f, M.raids / 6f);
                    Fleet.Board(v, boat);
                    v.hop = 1f;
                    v.cross = new Crossing { from = harbour, to = to, goal = beach.land };
                    trip.who.Add(v);
                    raiders.Add(v);
                }
                boat.Send(Vehicle.Order.Go, water);
                Fleet.trips.Add(trip);
                boats.Add(boat);
            }
            for (int i = 0; i < wings; i++)
            {
                var v = Fleet.Add(Design.SurpriseAir(dice, have, colour, true), from.At + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 12f, 0f, side);
                v.strength = v.most *= Mathf.Lerp(0.7f, 1f, M.raids / 6f);
                v.n.speed = Mathf.Min(v.n.speed, Far(v.at, prey.At) / Warning);
                v.yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(prey.At - v.at, Vector3.up)).eulerAngles.y;
                v.Send(Vehicle.Order.Go, Vector3.Lerp(beach.land, prey.At, 0.35f));
                raiders.Add(v);
            }
            game.civs.Declare(side, false);
            game.civs.Raided(side, beach);
            string who = game.pretend.peoples[side], load = many == 1 ? "a vehicle" : many + " vehicles";
            game.hud.events.Add($"{(ships == 1 ? "A boat" : ships + " boats")} of the {who} {(ships == 1 ? "is" : "are")} coming to {prey.Name}, from the <b>{Wind(beach.water - prey.At)}</b>, with {load} on board{(wings == 0 ? "" : wings == 1 ? ", and an aircraft over them" : $", and {wings} aircraft over them")}. " + (M.raids < OnlyShells ? "They want your shells." : "They want the city!"), 20f, true, beach.land);
            game.sounds.War("Alarm", game.cam.transform.position, 0.45f, 1f);
        }

        void Raid(float dt)
        {
            clock += dt;
            if (!homeward && clock > Warning + Patience) retreat = true;
            bool Under(Vehicle boat) => Fleet.trips.Exists(t => t.boat == boat);
            if (homeward)
            {
                foreach (var b in boats.ToList())
                {
                    if (b.Moving && clock < 400f) continue;
                    if (Far(b.at, origin) > 40f && clock < 400f) { b.Send(Vehicle.Order.Go, origin); continue; }
                    raiders.RemoveAll(v => v.aboard == b);
                    boats.Remove(b);
                    Fleet.Remove(b);
                }
                foreach (var v in raiders.ToList()) if (v.aboard == null && !v.Moving) { raiders.Remove(v); Vanish(v); }
                return;
            }
            foreach (var v in raiders.ToList())
            {
                if (v.aboard != null) continue;
                if (v.Air && v.order != Vehicle.Order.Go) v.n.speed = v.cruise;
                if (v.order == Vehicle.Order.Leave)
                {
                    if (v.Moving) continue;
                    var boat = v.Air ? null : boats.Find(b => Far(b.at, v.at) < 32f && !Under(b) && b.cargo.Count < b.n.carries);
                    if (boat != null) Fleet.Board(v, boat); else { raiders.Remove(v); Vanish(v); }
                    continue;
                }
                if (retreat) { SendHome(v); continue; }
                if (v.order == Vehicle.Order.None || v.order == Vehicle.Order.Attack && v.target == null)
                {
                    var t = Prey(v);
                    if (t != null) v.Send(Vehicle.Order.Attack, t.At, t);
                    // (Nothing is left to break: to the hall, and wait for the flag.)
                    else if (!v.Moving && Far(v.at, prey.At) > 24f) v.Send(Vehicle.Order.Go, Fleet.ways.On(prey.isle).Snap(prey.At + Vector3.ProjectOnPlane(v.at - prey.At, Vector3.up).normalized * 14f, v.n.Grade, v.at));
                }
                // (Whoever stands in their way is dealt with first.)
                else if (v.order == Vehicle.Order.Attack && v.target is Fort && Fleet.yours.Find(o => o.Stands && o.Land && o.Far(v.at) < 11f) is Vehicle near) v.Send(Vehicle.Order.Attack, near.at, near);
            }
            if (retreat) foreach (var b in boats) if (b.cargo.Count > 0 && Fleet.trips.Find(t => t.boat == b) is Fleet.Trip trip && trip.stage == Fleet.Stage.Sailing) Fleet.trips.Remove(trip);
            if (boats.Exists(Under) || raiders.Exists(v => v.aboard == null || v.hop < 1f)) return;
            Over();
            homeward = true;
            clock = 0f;
            foreach (var b in boats) b.Send(Vehicle.Order.Go, origin);
        }

        /// What a raider goes for: what is near, towers before the hall. Never a home.
        Target Prey(Vehicle v)
        {
            Target best = null;
            float least = float.MaxValue;
            var isle = game.world.Nearest(v.at);
            foreach (var t in Fleet.Targets())
            {
                if (t.side != 0 || !t.Stands || t is Vehicle { Land: false } || game.world.Nearest(t.At) != isle) continue;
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
            string boat = boats.Count == 0 ? "" : boats.Count == 1 ? " Their boat sails away." : " Their boats sail away.";
            game.hud.events.Add("The raid is over." + (part.Count > 0 ? $" In the wrecks your people find a new part: <b>{part[0]}</b>." : "") + boat, 14f);
            game.autoSave.Soon();
        }

        /// They have taken a city: those who are there stay, and defend it.
        public void Stay(Town t)
        {
            foreach (var v in raiders.ToList())
            {
                if (v.aboard != null || v.side != t.Owner || v.order == Vehicle.Order.Leave) continue;
                raiders.Remove(v);
                v.n.speed = v.cruise;
                v.Stop();
                v.guard = true;
                v.post = v.at;
                t.guards.Add(v);
            }
        }

        /// Turns round and drives back to the shore.
        public void SendHome(Vehicle v)
        {
            v.foe = null;
            v.guard = false;
            if (v.Boat) { v.Send(Vehicle.Order.Leave, Fleet.ways.Afloat(v.at + Vector3.ProjectOnPlane(v.at - game.world.Nearest(v.at).at, Vector3.up).normalized * 60f)); return; }
            if (v.aboard != null) return;
            // (Those who fly go home through the air, and yours to the airfield.)
            if (v.Air && v.side == 0) { v.heart = 0f; Fleet.Home(new List<Vehicle> { v }); return; }
            if (v.Air) { var out_ = Vector3.ProjectOnPlane(v.at - game.world.Nearest(v.at).at, Vector3.up); v.n.speed = v.cruise; v.Send(Vehicle.Order.Leave, v.at + (out_.sqrMagnitude > 1f ? out_.normalized : Vector3.forward) * 260f); return; }
            var boat = raiders.Contains(v) ? boats.OrderBy(b => Far(b.at, v.at)).FirstOrDefault() : null;
            var ways = Fleet.ways.At(v.at);
            if (boat != null) { v.Send(Vehicle.Order.Leave, ways.Snap(boat.at, v.n.Grade, v.at)); return; }
            var beach = Fleet.ways.BeachFor(game.world.Nearest(v.at), v.at, v.n.Grade, null);
            v.Send(Vehicle.Order.Leave, beach != null ? ways.Snap(beach.land, v.n.Grade, v.at) : v.at);
        }

        public void Clear() { foreach (var m in made) if (m != null) CellAssets.Kill(m); made.Clear(); }
    }
}

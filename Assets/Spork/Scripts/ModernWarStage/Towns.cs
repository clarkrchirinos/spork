using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// A city that can be won and lost: its hall, its towers, and those who defend it. (The first of all is your own, whose buildings
    /// are in City.cs; the others are what PretendWorld draws, until they build for themselves.)
    public class Town
    {
        [Serializable] public class Save { public int owner; public float hall = 1f, content; public int broken; public float ready = -1f; }

        public PretendWorld.City place;
        public IslandCopy isle;
        /// Your own first city; null: another one.
        public City city;
        /// How far down the list from the weakest to the strongest it is (0 to 11).
        public int rank;
        public Fort hall;
        /// Its towers; the ones that are broken stand here, too (without strength).
        public readonly List<Fort> towers = new List<Fort>();
        public readonly List<Vehicle> guards = new List<Vehicle>();
        /// How many could still come out, and how many there are at most.
        public float ready;
        public int most;
        /// How content they are with whoever has it, and how far another flag has gone up (1: it is taken).
        public float content = 0.6f, progress;
        public float alarm, repair;
        /// Where boats meet its vehicles. (Looked for when it is first needed; null: it has none.)
        public SeaWays.Beach Beach => beach ??= ways?.BeachFor(isle, At, 0, null);
        SeaWays.Beach beach;
        public SeaWays ways;
        /// The water nearest to it.
        public Vector3 Water => Beach?.water ?? ways.Afloat(At);

        public int Owner => place.owner;
        public Vector3 At => place.at;
        public string Name => place.owner == 0 && city != null ? "your city" : place.lookout ? place.name : "the city of the " + place.name;
        public Fort Hall => city != null ? null : hall;
        public int ShellsADay => city != null ? 0 : Mathf.RoundToInt((CityMoney.Feeling(content) == 0 ? 0.5f : 1f) * (45f + 5f * rank));
    }

    /// All cities, who has them, and how they change hands: first the towers, then the gate of the hall; and when nobody defends it any
    /// more, the other flag goes up.
    public class Towns
    {
        /// How near an enemy has to be for the guards to come out; how near those stand who take it, and those who still defend it; and how long the flag takes.
        public const float Alarm = 85f, Taking = 34f, Defending = 42f, FlagTime = 12f;
        public const int Loot = 90;

        readonly ModernWarGame game;
        readonly System.Random dice;
        Fleet Fleet => game.fleet;
        public readonly List<Town> all = new List<Town>();
        public Town Home => all[0];
        /// Those that are yours; and those of them that you have won.
        public IEnumerable<Town> Held => all.Where(t => t.Owner == 0);
        public IEnumerable<Town> Yours => all.Where(t => t.Owner == 0 && t.city == null);
        readonly Dictionary<Fort, Transform> shown = new Dictionary<Fort, Transform>();
        readonly Dictionary<int, Mesh> towerOf = new Dictionary<int, Mesh>();
        float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        public Towns(ModernWarGame g)
        {
            game = g;
            dice = new System.Random(g.data.map * 17 + 3);
            foreach (var c in g.pretend.cities) if (!c.empty) all.Add(new Town { place = c, isle = g.world.islands[c.isle], city = c == g.pretend.cities[0] ? g.city : null });
            // The nearer to you the weaker, so that there is somebody to begin with.
            int rank = 0;
            foreach (var t in all.Skip(1).OrderBy(t => (t.At - Home.At).sqrMagnitude)) t.rank = Mathf.Min(rank++, 11);
        }

        // ---------- Beginning ----------

        /// Towers, halls and guards as they were when it was saved. (After the fleet is there.)
        public void Settle()
        {
            var saved = game.data.modern.towns;
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i];
                t.ways = Fleet.ways;
                var s = i < saved.Count ? saved[i] : null;
                if (s != null) t.place.owner = s.owner;
                if (t.city != null) { t.city.owner = t.Owner; Defend(t, s); if (t.Owner != 0) game.pretend.Own(t.place, t.Owner); continue; }
                Defend(t, s);
                float most = Fort.HallStrength * Mathf.Lerp(0.55f, 1f, t.rank / 11f);
                t.hall = new Fort { side = t.Owner, town = t, at = t.At, room = 4.4f, high = 10f, most = most, strength = most * (s != null ? Mathf.Max(0.05f, s.hall) : 1f) };
                Fleet.forts.Add(t.hall);
                if (s != null) t.content = s.content;
                Towers(t, s?.broken ?? 0);
                if (t.Owner != t.place.first) game.pretend.Own(t.place, t.Owner);
            }
            Fleet.ways.fresh = isle => { Fleet.Pave(isle); foreach (var c in game.pretend.cities) if (game.world.islands[c.isle] == isle) Fleet.ways.Road(isle, c.at); };
            foreach (var isle in game.world.islands) if (Fleet.ways.Known(isle) != null) Fleet.ways.fresh(isle);
            Fleet.Settle();
        }

        /// How many guards it has.
        void Defend(Town t, Town.Save s)
        {
            t.most = t.city != null ? 3 : 1 + Mathf.Min(4, t.rank / 2);
            t.ready = s != null && s.ready >= 0f ? Mathf.Min(s.ready, t.most) : t.most;
        }

        public List<Town.Save> ToSave() => all.ConvertAll(t =>
        {
            int broken = 0;
            for (int i = 0; i < t.towers.Count; i++) if (!t.towers[i].Stands) broken |= 1 << i;
            return new Town.Save { owner = t.Owner, hall = t.hall != null ? t.hall.strength / t.hall.most : 1f, content = t.content, broken = broken, ready = t.ready + t.guards.Count(g => g.Alive) };
        });

        /// Level, dry ground with nothing on it, near a wanted spot; null: there is none. (Its height is that of the highest of it.)
        public static Vector3? Level(IslandCopy isle, Vector3 want, float room, List<(Vector3 at, float room)> taken)
        {
            for (int i = 0; i < 70; i++)
            {
                float a = i * 2.39996f, r = 1.15f * Mathf.Sqrt(i);
                var p = want + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                p.y = isle.Height(p.x, p.z);
                if (isle.Depth(p.x, p.z) > -0.5f || isle.Blocked(p, room) || taken.Exists(t => new Vector2(t.at.x - p.x, t.at.z - p.z).magnitude < t.room + room + 0.4f)) continue;
                float low = p.y, high = p.y;
                for (int k = 0; k < 8; k++) { float b = k * Mathf.PI / 4f, h = isle.Height(p.x + Mathf.Cos(b) * room, p.z + Mathf.Sin(b) * room); low = Mathf.Min(low, h); high = Mathf.Max(high, h); }
                if (high - low > 3f) continue;
                taken.Add((p, room));
                p.y = high + 0.12f;
                return p;
            }
            return null;
        }

        /// The towers stand round it, the first one towards the sea.
        void Towers(Town t, int broken)
        {
            int many = Mathf.Min(4, 1 + (t.rank + 1) / 3);
            var taken = t.place.houses.ConvertAll(h => (new Vector3(h.x, 0f, h.z), h.y));
            var shore = t.isle.coast[0];
            foreach (var c in t.isle.coast) if ((c - t.At).sqrMagnitude < (shore - t.At).sqrMagnitude) shore = c;
            float first = Mathf.Atan2(shore.x - t.At.x, shore.z - t.At.z) * Mathf.Rad2Deg;
            for (int i = 0; i < many; i++)
            {
                Vector3? at = null;
                for (int k = 0; k < 8 && at == null; k++)
                {
                    float turn = first + i * 360f / many + (k + 1) / 2 * (k % 2 == 0 ? 11f : -11f);
                    at = Level(t.isle, t.At + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (38f - k), 2.5f, taken);
                }
                // (Its number stays the same even if there is no room for it.)
                var f = new Fort { side = t.Owner, town = t, tower = true, at = at ?? Vector3.zero, room = 2.3f, high = 9.2f, most = Fort.TowerStrength * Mathf.Lerp(0.7f, 1.1f, t.rank / 11f) };
                t.towers.Add(f);
                if (at == null) continue;
                Fleet.forts.Add(f);
                if ((broken >> i & 1) == 0) { f.strength = f.most; Show(f); }
            }
        }

        void Show(Fort f)
        {
            int look = f.town.place.first;
            if (!towerOf.TryGetValue(look, out var m)) towerOf[look] = m = CityBuildings.Model(CityKind.Tower, 0, CityBuildings.Colours.Of(game.pretend.ColourOf(look))).Build("tower");
            if (!shown.TryGetValue(f, out var t))
            {
                var go = new GameObject("Tower of the " + f.town.place.name);
                go.transform.SetPositionAndRotation(f.at, Quaternion.LookRotation(Vector3.ProjectOnPlane(f.at - f.town.At, Vector3.up)));
                go.transform.SetParent(Fleet.transform, true);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
                shown[f] = t = go.transform;
            }
            t.gameObject.SetActive(true);
        }

        /// What stands in the way on an island, and where it is quick to drive.
        public void Pave(IslandCopy isle, List<Vector3> round, List<Vector3> roads)
        {
            foreach (var t in all)
            {
                if (t.isle != isle || t.city != null) continue;
                round.AddRange(t.place.houses);
                foreach (var f in t.towers) if (f.Stands) round.Add(new Vector3(f.at.x, f.room, f.at.z));
                roads.Add(new Vector3(t.At.x, 8f, t.At.z));
                roads.AddRange(t.place.roads);
            }
        }

        /// Nothing grows under the towers.
        public void Wear(LandLook look) { foreach (var t in all) foreach (var f in t.towers) if (f.Stands && t.isle == game.world.Yours) look.Wear(f.at, 2.6f, 0.9f); }

        // ---------- Every moment ----------

        public Fort HallOf(Town t) => t.city != null ? Fleet.forts.Find(f => f.building != null && !f.tower) : t.hall;
        public Town Of(Fort f) => f.town ?? (f.building != null ? Home : null);
        /// The city whose people somebody belongs to: the nearest of that side to a place. null: they have none any more.
        public Town NearestOf(int side, Vector3 to) => all.Where(t => t.Owner == side).OrderBy(t => (t.At - to).sqrMagnitude).FirstOrDefault();

        static float Far(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            foreach (var t in all)
            {
                t.guards.RemoveAll(g => !g.Alive && g.order != Vehicle.Order.Leave);
                foreach (var g in t.guards.ToList()) if (g.order == Vehicle.Order.Leave && !g.Moving) { t.guards.Remove(g); Gone(g); }
                // Who of the other side is near, on land and on the water.
                int near = 0, taking = 0, defending = 0;
                foreach (var v in Fleet.yours.Concat(Fleet.others))
                {
                    if (!v.Alive) continue;
                    bool theirs = v.side == t.Owner;
                    if (!theirs && v.side != 0 && t.Owner != 0) continue;
                    float far = Far(v.at, t.At);
                    if (!theirs && far < Alarm + (v.Boat ? 25f : 0f)) near++;
                    if (v.aboard != null || v.Boat) continue;
                    if (theirs && far < Defending && !(v.Boat)) defending++;
                    if (!theirs && far < Taking) taking++;
                }
                t.alarm = near > 0 ? 20f : Mathf.Max(0f, t.alarm - dt);
                t.place.quiet = t.alarm > 0f || t.Owner == 0 && t.city == null;
                Guard(t, near > 0, dt);
                Flag(t, taking, defending, dt);
                if (t.city == null) Grow(t, near > 0, dt);
            }
        }

        /// Its people get used to whoever has it, and in peace they mend what is broken.
        void Grow(Town t, bool attacked, float dt)
        {
            if (t.Owner == 0) { t.content = Mathf.MoveTowards(t.content, 0.62f, 0.0012f * dt); game.Shells += t.ShellsADay * dt / DayCycle.DayLength; }
            t.ready = Mathf.Min(t.most - t.guards.Count, t.ready + (attacked ? 0f : dt / 70f));
            if (attacked || t.hall.sinceHit < 12f) { t.repair = 0f; return; }
            if (t.progress <= 0f) t.hall.strength = Mathf.Min(t.hall.most, Mathf.Max(t.hall.strength, t.hall.most * 0.08f) + t.hall.most * 0.006f * dt);
            foreach (var f in t.towers) if (f.Stands) f.strength = Mathf.Min(f.most, f.strength + f.most * 0.008f * dt);
            var down = t.towers.Find(f => !f.Stands && f.at != Vector3.zero);
            if (down == null || (t.repair += dt) < 120f) return;
            t.repair = 0f;
            down.strength = down.most;
            Show(down);
            Fleet.Pave(t.isle);
            game.look.puffs.Burst(down.at, 1f, 10, 1.6f, 1.2f, 0.7f, LandLook.Dust(down.at, 0.4f));
        }

        /// The guards come out when somebody comes near, and go in again when it is quiet.
        void Guard(Town t, bool attacked, float dt)
        {
            if (t.Owner == 0) { return; }
            if (attacked && t.ready >= 1f && t.guards.Count < t.most)
            {
                t.ready -= 1f;
                int k = t.guards.Count;
                var ways = Fleet.ways.On(t.isle);
                // (Every third one is a boat, where the water is near.)

                bool afloat = k % 3 == 2 && t.Beach != null && Far(t.Beach.water, t.At) < 110f;
                Func<DesignPartDef, bool> have = p => p.start || t.rank > 4;
                var d = afloat ? Design.SurpriseBoat(dice, have, game.pretend.ColourOf(t.Owner), true) : Design.Surprise(dice, have, game.pretend.ColourOf(t.Owner), true);
                float turn = k * 137.5f + t.rank * 40f;
                var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                var from = afloat ? t.Beach.water : ways.Snap(t.At + way * 11f, 0);
                var v = Fleet.Add(d, from, turn, t.Owner);
                v.guard = true;
                v.post = afloat ? Fleet.ways.Afloat(from + Vector3.ProjectOnPlane(from - t.At, Vector3.up).normalized * 12f) : ways.Snap(t.At + way * 24f, v.n.Grade, from);
                v.Send(Vehicle.Order.Go, v.post);
                t.guards.Add(v);
                return;
            }
            if (t.alarm > 0f || t.guards.Count == 0) return;
            foreach (var g in t.guards.ToList())
            {
                if (g.Moving || g.sinceHit < 15f || g.order == Vehicle.Order.Leave) continue;
                t.guards.Remove(g);
                t.ready = Mathf.Min(t.most, t.ready + 1f);
                Gone(g);
            }
        }

        void Gone(Vehicle v)
        {
            if (!v.Boat) game.look.puffs.Burst(v.at, 0.6f, 8, 1.2f, 0.9f, 0.6f, LandLook.Dust(v.at, 0.4f));
            Fleet.Remove(v);
        }

        /// Its gate is broken: while nobody defends it, its flag comes down and the other one goes up.
        void Flag(Town t, int taking, int defending, float dt)
        {
            var hall = HallOf(t);
            if (hall == null) return;
            bool open = !hall.Stands;
            float was = t.progress;
            if (open && taking > 0 && defending == 0) t.progress += dt / FlagTime;
            else t.progress = Mathf.Max(0f, t.progress - dt / (FlagTime * 1.5f));
            int side = t.Owner;
            if (open && taking > 0 && side != 0) side = 0;
            else if (open && side == 0) side = Fleet.others.Where(v => v.Alive && !v.Boat).OrderBy(v => Far(v.at, t.At)).Select(v => v.side).FirstOrDefault();
            if (t.progress > 0f || was > 0f)
            {
                float down = 1f - Mathf.Abs(1f - 2f * Mathf.Clamp01(t.progress));
                game.pretend.Fly(t.place, t.progress > 0.5f ? side : t.Owner, down);
            }
            if (t.progress >= 1f) { Take(t, side); return; }
            // (Nobody there any more: the gate is mended, a little.)
            if (open && taking == 0 && t.progress <= 0f && hall.sinceHit > 14f) hall.strength = hall.most * 0.1f;
        }

        // ---------- Falling, and changing hands ----------

        /// A tower or the gate of one of the others was broken.
        public void Fallen(Fort f)
        {
            var t = f.town;
            if (f.tower)
            {
                if (shown.TryGetValue(f, out var body)) body.gameObject.SetActive(false);
                t.content = Mathf.Max(0.05f, t.content - 0.07f);
                Fleet.Pave(t.isle);
                int left = t.towers.Count(x => x.Stands);
                if (t.Owner != 0) game.hud.events.Add(left == 0 ? $"The last tower of {t.Name} is down. Now the gate of the <b>city hall</b>, in the middle." : $"A tower of {t.Name} is down. {(left == 1 ? "One is" : left + " are")} left.", 10f);
                else game.hud.events.Add($"A tower of {t.Name} has fallen.", 10f, true);
                return;
            }
            game.hud.events.Add(t.Owner != 0 ? $"The gate of {t.Name} is broken. Stay there: when nobody defends it any more, your flag goes up." : $"The gate of {t.Name} is broken! Drive them away before their flag is up.", 14f, t.Owner == 0);
        }

        /// Somebody else has it from now on. side: who.
        public void Take(Town t, int side)
        {
            int was = t.Owner;
            t.progress = 0f;
            t.place.owner = side;
            t.alarm = 0f;
            var hall = HallOf(t);
            int broken = t.towers.Count(f => !f.Stands && f.at != Vector3.zero);
            (hall.side, hall.strength) = (side, hall.most * 0.35f);
            foreach (var f in t.towers) f.side = side;
            game.pretend.Own(t.place, side);
            foreach (var g in t.guards.ToList()) game.raids.SendHome(g);
            Defend(t, null);
            t.ready = 0f;
            if (t.city != null)
            {
                (t.city.owner, t.city.hall) = (side, 0.35f);
                t.city.changed = true;
                Fleet.Settle();
                if (side != 0) game.Lost_();
            }
            game.sounds.War(side == 0 ? "Won" : "Alarm", side == 0 ? t.At : game.cam.transform.position, 0.6f, 1f);
            if (side == 0)
            {
                game.sounds.War("Cheer", t.At, 0.5f, 1f);
                if (t.city != null) { t.city.content = 0.35f; game.hud.events.Add("<b>Your city is yours again!</b> Its people come out of their homes and wave.", 20f); }
                else
                {
                    // (Better to leave standing what need not be broken.)
                    t.content = Mathf.Clamp(0.3f - broken * 0.05f, 0.1f, 0.3f);
                    int shells = Loot + 12 * t.rank;
                    game.Shells += shells;
                    var parts = t.place.first == was ? game.raids.Find(2) : new List<string>();
                    game.hud.events.Add($"<b>{Big(t.Name)} is yours!</b> It gives you shells every day and two more crews. Its people are still gloomy. You find {shells} shells" + (parts.Count > 0 ? $" and new parts: <b>{string.Join(", ", parts)}</b>." : "."), 26f);
                }
            }
            else
            {
                game.hud.events.Add($"The {game.pretend.peoples[side]} have taken {(t.city != null ? "your city" : t.Name)}. " + (Held.Any() ? "You can win it back." + (t.city != null ? " Until then your vehicles and boats are built in " + Held.First().Name + "." : "") : ""), 26f, true);
                game.raids.Stay(t);
            }
            if (!Held.Any()) game.AllLost();
            else game.autoSave.Soon();
        }

        static string Big(string s) => char.ToUpper(s[0]) + s.Substring(1);

        public void Clear() { foreach (var m in towerOf.Values) if (m != null) CellAssets.Kill(m); towerOf.Clear(); }
    }
}

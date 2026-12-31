using System;
using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// One city: its square with the old fire, its streets, its buildings, and how content its people are.
    public class City : MonoBehaviour
    {
        public class Building
        {
            public CityKind kind;
            public Vector3 at;
            /// Which way its front looks, which of its looks it has, and how far it has grown (1: finished), and how much of it is broken.
            public float yaw, grown = 1f, hurt;
            public int look;
            public bool Done => grown >= 1f;
            public Transform body;
            public Growth growth;
            public HutLife life;
            /// What somebody has made up for it (null: it looks as such a building usually does), and how good that is.
            public HouseDesign design;
            public HouseNumbers numbers = HouseNumbers.Usual;
            /// How high its top is over its floor.
            public float High => design != null ? design.High * HouseDesign.Unit(kind) : kind == CityKind.Hall ? 11.2f : kind == CityKind.Tower ? 8.3f : Info.high;
            public int Price => design != null ? numbers.price : Info.price;
            public CityBuildings.Info Info => CityBuildings.Of(kind);
            /// Seconds it takes to build: a plain one goes up quickly.
            public float Time => Info.time * Mathf.Clamp(numbers.work, 0.5f, 1.6f);
            /// The place before its door.
            public Vector3 Door => at + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (Info.radius + 0.6f);
        }

        [Serializable] public class SavedStreet { public int from = -1, at; public Vector3[] way; }
        /// (design: which of the designs of the city it has, counted from 1; 0: none.)
        [Serializable] public class SavedBuilding { public int kind, look, design; public Vector3 at; public float yaw, grown, hurt; }
        [Serializable]
        public class Save
        {
            public string name = "";
            public int owner, isle;
            /// (Its number in the sea.)
            public int place;
            public Vector3 at;
            /// How strong its hall is, and how content the people are.
            public float hall = 1f, content = CityMoney.Uneasy + 0.02f;
            public List<SavedStreet> streets = new List<SavedStreet>();
            public List<SavedBuilding> buildings = new List<SavedBuilding>();
            /// Every building keeps the design it was built with, even if the book has changed since. (Each only once.)
            public List<HouseDesign> designs = new List<HouseDesign>();
        }

        public int owner, isleNumber;
        public Vector3 at;
        public float hall = 1f, content;
        public IslandCopy isle;
        public Streets streets;
        public readonly List<Building> buildings = new List<Building>();
        public CityBuildings.Colours colours;
        Color colour;
        /// How far it can spread: to the sea and a little along it.
        public float reach;
        /// Something of it was changed, and the land has to know.
        public bool changed;
        /// Nobody attacks. (A tower that was broken is only built again then.)
        public bool calm = true;
        /// Something was built up or a part of a building was finished (for dust and sounds).
        public Action<Building, bool> onPart;
        /// A city that others have built and you have won: its houses and streets are there already, and what you build comes round them.
        public PretendWorld.City old;
        /// Its place in the sea.
        public PretendWorld.City place;
        /// What stands there besides (y: how wide it is): its houses, and its towers.
        public readonly List<Vector3> stands = new List<Vector3>();

        Transform paving, planted, flames, hearth;
        Firelight fire;
        Mesh pavingMesh, plantedMesh;
        readonly List<Mesh> made = new List<Mesh>();
        readonly List<Vector3> lamps = new List<Vector3>();
        float clock, nextLamps;

        // ---------- Beginning ----------

        /// old: what others have built there (null: it is all your own). huts: the last ones of your village stand there, too.
        public static City Make(SeaWorld world, Save s, Color colour, PretendWorld.City old = null, bool huts = true)
        {
            var c = new GameObject("City of " + s.name).AddComponent<City>();
            c.name = s.name;
            (c.owner, c.isleNumber, c.hall, c.content, c.colour) = (s.owner, s.isle, s.hall, s.content, colour);
            c.colours = CityBuildings.Colours.Of(colour);
            c.isle = world.islands[s.isle];
            c.at = c.isle.at + s.at;
            c.at.y = c.isle.Height(c.at.x, c.at.z);
            c.transform.position = c.at;
            float sea = float.MaxValue;
            foreach (var p in c.isle.coast) sea = Mathf.Min(sea, Flat(p - c.at).magnitude);
            c.reach = Mathf.Clamp(sea + 24f, 62f, 105f);
            c.streets = new Streets(c.at, c.isle);
            c.old = old;
            if (old != null) c.Around();
            else c.Hearth();
            if (s.buildings.Count == 0 && old == null) c.Found(huts);
            else
            {
                foreach (var k in s.streets) c.streets.all.Add(new Streets.Street { from = k.from, at = k.at, way = Array.ConvertAll(k.way, p => c.streets.On(p + c.isle.at)) });
                foreach (var b in s.buildings) c.Put((CityKind)b.kind, b.at + c.isle.at, b.yaw, b.look, b.grown, b.design > 0 && b.design <= s.designs.Count ? s.designs[b.design - 1] : null).hurt = b.hurt;
            }
            c.Pave();
            c.Step(0f, 0f, null, c.at);
            return c;
        }

        /// (Places are kept as seen from the middle of the island, so that they stay right if the sea is ever laid out anew.)
        public Save ToSave()
        {
            var s = new Save { name = name, owner = owner, isle = isleNumber, place = place != null ? place.index : 0, at = at - isle.at, hall = hall, content = content };
            // (Those that were there before are there again by themselves.)
            for (int i = streets.given; i < streets.all.Count; i++) { var k = streets.all[i]; s.streets.Add(new SavedStreet { from = k.from, at = k.at, way = Array.ConvertAll(k.way, p => p - isle.at) }); }
            var known = new List<string>();
            int Numbered(HouseDesign d)
            {
                if (d == null) return 0;
                string all = JsonUtility.ToJson(d);
                int i = known.IndexOf(all);
                if (i >= 0) return i + 1;
                known.Add(all);
                s.designs.Add(d);
                return known.Count;
            }
            foreach (var b in buildings) s.buildings.Add(new SavedBuilding { kind = (int)b.kind, look = b.look, design = Numbered(b.design), at = b.at - isle.at, yaw = b.yaw, grown = b.grown, hurt = b.hurt });
            return s;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// The streets that others have laid. (They come first, and their number never changes: the city is grown when it is won.)
        void Around()
        {
            foreach (var w in old.ways) streets.all.Add(new Streets.Street { way = w });
            streets.given = old.ways.Count;
            Stand(null);
        }

        /// What stands there besides what you have built: the houses, and these towers.
        public void Stand(IEnumerable<Vector3> towers)
        {
            stands.Clear();
            if (old == null) return;
            stands.Add(new Vector3(at.x, 4.6f, at.z));
            stands.AddRange(old.houses);
            stands.AddRange(old.things);
            if (towers != null) stands.AddRange(towers);
        }

        /// A new city: the hall behind the fire, and the last of the old huts at both sides.
        void Found(bool huts)
        {
            float Beside(CityKind k) => Streets.Square + CityBuildings.Of(k).radius + 0.5f;
            bool Try(CityKind kind, float turn)
            {
                var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                var p = streets.On(at + way * Beside(kind));
                if (Wrong(kind, p, turn + 180f) != null) return false;
                Put(kind, p, turn + 180f, 0, 1f);
                return true;
            }
            void Near(CityKind kind, float turn) { for (int i = 0; i < 48; i++) if (Try(kind, turn + (i + 1) / 2 * (i % 2 == 0 ? 7.5f : -7.5f))) return; }
            Near(CityKind.Hall, 0f);
            // (There is always a hall, even if a tree has to look in at the window.)
            if (Hall == null) Put(CityKind.Hall, streets.On(at + Vector3.forward * Beside(CityKind.Hall)), 180f, 0, 1f);
            if (!huts) return;
            Near(CityKind.Hut, 72f);
            Near(CityKind.Hut, 104f);
            Near(CityKind.Hut, -78f);
        }

        /// The fire that was there first.
        void Hearth()
        {
            var w = new Works();
            w.Of(Craft.Kind.Stone, new Color(0.5f, 0.46f, 0.44f));
            for (int i = 0; i < 11; i++) { float a = i * 2f * Mathf.PI / 11f; w.Ball(new Vector3(Mathf.Cos(a) * 1.35f, 0.24f, Mathf.Sin(a) * 1.35f), new Vector3(0.38f, 0.3f + i % 3 * 0.05f, 0.34f), 8, 6); }
            w.Of(Craft.Kind.Stone, new Color(0.16f, 0.13f, 0.13f)).Round(Vector3.up * 0.1f, 14, (0f, 1.2f), (0.14f, 1.1f));
            w.Of(Craft.Kind.Wood, new Color(0.34f, 0.21f, 0.14f));
            for (int i = 0; i < 5; i++)
            {
                w.at = Matrix4x4.TRS(Vector3.up * 0.2f, Quaternion.Euler(58f, i * 72f, 0f), Vector3.one);
                w.Round(Vector3.down * 0.95f, 6, (0f, 0.13f), (1.3f, 0.1f));
            }
            w.at = Matrix4x4.identity;
            hearth = Show("old fire", Keep(w.Build("hearth")));
            fire = new Firelight(hearth);
            flames = Firelight.Flames(hearth);
            flames.localPosition = Vector3.up * 0.25f;
        }

        Mesh Keep(Mesh m) { made.Add(m); return m; }

        Transform Show(string what, Mesh mesh)
        {
            var go = new GameObject(what);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            return go.transform;
        }

        // ---------- What there is ----------

        public Building Hall => buildings.Find(b => b.kind == CityKind.Hall);
        public int Count(CityKind k, bool done = false) { int n = 0; foreach (var b in buildings) if (b.kind == k && (b.Done || !done)) n++; return n; }
        public int ShellsASecond() => CityMoney.ShellsASecond(this);
        /// The top of the hall, where the flag is.
        public Vector3 FlagAt => Hall != null ? Hall.at + Vector3.up * (Base(CityKind.Hall, Hall.at) - Hall.at.y + Hall.High * Mathf.Max(0.3f, Hall.grown)) : at + Vector3.up * 11f;
        /// The lanterns, and how many there are (for the checks).
        public IReadOnlyList<Vector3> Lamps => lamps;

        // ---------- Building ----------

        /// Which look the next one of a kind gets: they take turns.
        public int NextLook(CityKind k) { int n = Count(k); return k == CityKind.Home ? n : n % CityBuildings.Looks(k); }

        /// Where a building goes if the pointer is there: beside the nearest street, with its front to it. The harbour goes to the shore.
        public (Vector3 at, float yaw, string wrong) Snap(CityKind kind, Vector3 pointer)
        {
            var info = CityBuildings.Of(kind);
            if (kind == CityKind.Harbour)
            {
                int best = 0, n = isle.coast.Length;
                for (int i = 1; i < n; i++) if (Flat(isle.coast[i] - pointer).sqrMagnitude < Flat(isle.coast[best] - pointer).sqrMagnitude) best = i;
                var shore = isle.coast[best];
                var along = Flat(isle.coast[(best + 4) % n] - isle.coast[(best + n - 4) % n]).normalized;
                var land = Vector3.Cross(Vector3.up, along);
                if (Vector3.Dot(land, Flat(isle.at - shore)) < 0f) land = -land;
                if (Flat(shore - pointer).magnitude > 26f) return (streets.On(pointer), Quaternion.LookRotation(land).eulerAngles.y, "The harbor belongs on the shore.");
                var p = streets.On(shore + land * 4f);
                float turn = Quaternion.LookRotation(land).eulerAngles.y;
                return (p, turn, Wrong(kind, p, turn));
            }
            var near = streets.Nearest(pointer);
            var side = Vector3.Cross(Vector3.up, near.ahead);
            if (Vector3.Dot(side, Flat(pointer - near.on)) < 0f) side = -side;
            // (Round the end of a street it can stand anywhere; at the square always outside.)
            if (near.street < 0) side = Flat(near.on - at).normalized;
            else if (Mathf.Abs(Vector3.Dot(near.ahead, Flat(pointer - near.on).normalized)) > 0.35f && near.far > 0.5f) side = Flat(pointer - near.on).normalized;
            if (near.far > Streets.Half + info.radius * 2f + 6f) return (streets.On(pointer), Quaternion.LookRotation(-side).eulerAngles.y, "It needs a street beside it.");
            var spot = streets.On(near.on + side * (Streets.Half + 0.7f + info.radius));
            float yaw = Quaternion.LookRotation(-side).eulerAngles.y;
            return (spot, yaw, Wrong(kind, spot, yaw));
        }

        /// Why it can't stand there; null: it can.
        public string Wrong(CityKind kind, Vector3 p, float yaw)
        {
            var info = CityBuildings.Of(kind);
            if (Count(kind) >= info.most) return info.most == 1 ? "The city has one already." : $"The city has {info.most} already, that is enough.";
            if (Flat(p - at).magnitude > reach) return "That is too far from the city.";
            foreach (var b in buildings) if (Flat(b.at - p).magnitude < b.Info.radius + info.radius + 0.2f) return "Another building is too close.";
            foreach (var h in stands) if (Flat(h - p).magnitude < h.y + info.radius + 0.2f) return "Another building is too close.";
            float road = streets.Nearest(p).far;
            if (road < Streets.Half + info.radius * 0.9f) return "The street needs that room.";
            if (kind == CityKind.Harbour)
            {
                if (road > Streets.Half + info.radius + 9f) return "It needs a street that leads to it.";
                var sea = p - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 13f;
                if (isle.Depth(sea.x, sea.z) < 1f) return "The water is too shallow for boats here.";
                if (isle.Blocked(p, info.radius * 0.7f)) return "Something stands in the way.";
                return Spread(p, info.radius * 0.7f).high > 3.5f ? "The shore is too steep here." : null;
            }
            var (low, high) = Spread(p, info.radius);
            if (low < 0.45f || isle.Depth(p.x, p.z) > -0.4f) return "It needs dry land.";
            if (high - low > 3.4f) return "It is too steep here.";
            return isle.Blocked(p, info.radius + 0.3f) ? "Something stands in the way." : null;
        }

        (float low, float high) Spread(Vector3 p, float r)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < 17; i++)
            {
                float a = i * Mathf.PI / 8f, d = i == 16 ? 0f : r, h = isle.Height(p.x + Mathf.Cos(a) * d, p.z + Mathf.Sin(a) * d);
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
            }
            return (low, high);
        }

        /// How high its floor is: over the highest ground under it, and at the shore over the waves.
        public float Base(CityKind kind, Vector3 p)
        {
            float r = CityBuildings.Of(kind).radius * (kind == CityKind.Airfield ? 0.98f : 0.85f);
            return kind == CityKind.Hut ? isle.Height(p.x, p.z) : Mathf.Max(Spread(p, r).high + 0.12f, kind == CityKind.Harbour ? Island.SeaY + 1.1f : -99f);
        }

        /// Puts one there. (Whether it can stand there, and what it costs, was looked at before.)
        /// design: what it shall look like (null: as usual). It gets a copy of its own.
        public Building Put(CityKind kind, Vector3 p, float yaw, int look, float grown, HouseDesign design = null)
        {
            var b = new Building { kind = kind, at = streets.On(p), yaw = yaw, look = look, grown = Mathf.Clamp01(grown) };
            if (design != null) (b.design, b.numbers) = (design.Clone(), design.Numbers());
            if (kind == CityKind.Hut)
            {
                b.body = new GameObject("old hut").transform;
                b.body.SetParent(transform, false);
                StrangerHuts.HomeHut(b.body, colour);
                b.life = b.body.GetComponentInChildren<HutLife>();
            }
            else
            {
                b.growth = (b.design != null ? CityBuildings.Model(b.design, look) : CityBuildings.Model(kind, look, colours)).Grow(kind.ToString());
                b.body = Show(kind.ToString(), b.growth.mesh);
                b.growth.Show(b.grown);
            }
            b.body.SetPositionAndRotation(new Vector3(b.at.x, Base(kind, b.at), b.at.z), Quaternion.Euler(0f, yaw, 0f));
            buildings.Add(b);
            changed = true;
            return b;
        }

        /// The same place gets another look: it is built anew there.
        public Building Again(Building b, HouseDesign design, float grown = 0f)
        {
            buildings.Remove(b);
            Drop(b);
            return Put(b.kind, b.at, b.yaw, b.look, grown, design);
        }

        public void Remove(Building b)
        {
            buildings.Remove(b);
            Drop(b);
            changed = true;
        }

        static void Drop(Building b)
        {
            if (b.growth != null) CellAssets.Kill(b.growth.mesh);
            if (b.body != null) CellAssets.Kill(b.body.gameObject);
        }

        public void Lay(Streets.Street s) { streets.all.Add(s); Pave(); }

        /// These are all the streets there are (for the opening, in which they grow).
        public void Lay(IEnumerable<Streets.Street> only) { streets.all.Clear(); streets.all.AddRange(only); Pave(); }

        /// Why a street can't be laid there; null: it can.
        public string Wrong(Streets.Street s)
        {
            string why = streets.Wrong(s, reach);
            if (why != null) return why;
            foreach (var b in buildings) foreach (var p in s.way) if (Flat(p - b.at).magnitude < Streets.Half + b.Info.radius * 0.9f) return "A building is in the way.";
            foreach (var h in stands) foreach (var p in s.way) if (Flat(p - h).magnitude < Streets.Half + h.y * 0.85f) return "A building is in the way.";
            return null;
        }

        /// Why a street has to stay; null: it can go.
        public string Needed(int street)
        {
            if (street < streets.given) return "This street was here before you.";
            if (streets.Carries(street)) return "Another street begins here.";
            foreach (var b in buildings)
                if (b.kind != CityKind.Hall && b.kind != CityKind.Hut && streets.Nearest(b.at).street == street && streets.Nearest(b.at, street).far > Streets.Half + b.Info.radius + (b.kind == CityKind.Harbour ? 9f : 2f))
                    return "A building needs this street.";
            return null;
        }

        public void Tear(int street) { streets.Remove(street); Pave(); }

        void Pave()
        {
            if (paving != null) { made.Remove(pavingMesh); CellAssets.Kill(pavingMesh); CellAssets.Kill(paving.gameObject); }
            pavingMesh = Keep(streets.DrawAll(colours, lamps).Build("streets"));
            if (old != null) lamps.AddRange(old.lamps);
            paving = Show("streets", pavingMesh);
            nextLamps = 0f;
            changed = true;
        }

        /// Gardens, stalls and little trees, round what stands there now.
        public void Plant()
        {
            if (planted != null) { made.Remove(plantedMesh); CellAssets.Kill(plantedMesh); CellAssets.Kill(planted.gameObject); }
            plantedMesh = Keep(CityGardens.Plant(this).Build("gardens"));
            planted = Show("gardens", plantedMesh);
        }

        /// The same on another island than yours, where the worn earth is not kept: as much of it as there is room for, the nearest first.
        public void Keep(LandLook look, Vector3 focus)
        {
            if ((at - focus).sqrMagnitude > 140f * 140f) return;
            if (old == null) look.Keep(at, Streets.Square + 0.5f);
            near.Clear();
            foreach (var b in buildings) near.Add(new Vector4(b.at.x, b.at.y, b.at.z, b.Info.radius));
            for (int s = streets.given; s < streets.all.Count; s++) for (int i = 2; i < streets.all[s].way.Length; i += 5) { var p = streets.all[s].way[i]; near.Add(new Vector4(p.x, p.y, p.z, Streets.Half + 1f)); }
            near.Sort((p, q) => Flat((Vector3)p - focus).sqrMagnitude.CompareTo(Flat((Vector3)q - focus).sqrMagnitude));
            for (int i = 0; i < near.Count && i < 34; i++) look.Keep(near[i], near[i].w);
        }
        readonly List<Vector4> near = new List<Vector4>();

        /// No grass and no flowers in the streets and under the houses.
        public void Wear(LandLook look)
        {
            look.Wear(at, Streets.Square + 0.3f);
            foreach (var s in streets.all) for (int i = 0; i + 1 < s.way.Length; i += 2) look.WearPath(s.way[i], s.way[Mathf.Min(i + 2, s.way.Length - 1)], Streets.Half + 0.25f);
            foreach (var b in buildings) look.Wear(b.at, b.Info.radius * 0.92f, 0.9f);
        }

        /// Builds a whole city at once, all that there is room for (for trying things out, and for measuring).
        public void Fill(System.Random dice)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            for (int i = 0; i < 260 && streets.all.Count < 15; i++)
            {
                float turn = R(0f, 360f);
                var from = streets.all.Count < 5 || i % 3 == 0 ? at + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (Streets.Square - 1f) : Pick();
                Vector3 Pick() { var s = streets.all[dice.Next(streets.all.Count)]; return s.way[dice.Next(s.way.Length / 2, s.way.Length)]; }
                var street = streets.Pull(from, from + Flat(from - at).normalized * R(12f, 26f) + Quaternion.Euler(0f, turn, 0f) * Vector3.right * R(0f, 14f));
                if (street != null && Streets.Long(street) > 11f && Wrong(street) == null) streets.all.Add(street);
            }
            var kinds = new List<CityKind> { CityKind.Airfield, CityKind.Yard };
            for (int i = 0; i < 12; i++) { if (i % 2 == 0) kinds.Add(CityKind.Workshop); if (i % 3 == 0) kinds.Add(CityKind.Joy); kinds.Add(CityKind.Home); if (i % 2 == 0) kinds.Add(CityKind.Tower); }
            foreach (var kind in kinds)
                for (int i = 0; i < 60; i++)
                {
                    var s = streets.all[dice.Next(streets.all.Count)];
                    var (p, yaw, wrong) = Snap(kind, s.way[dice.Next(s.way.Length)] + new Vector3(R(-5f, 5f), 0f, R(-5f, 5f)));
                    if (wrong != null || kind == CityKind.Workshop && buildings.Exists(b => b.kind == CityKind.Home && Flat(b.at - p).magnitude < CityMoney.NextDoor)) continue;
                    Put(kind, p, yaw, NextLook(kind), 1f);
                    break;
                }
            content = CityMoney.Wanted(this);
            Pave();
        }

        // ---------- Every frame ----------

        /// Things grow, and moods change. Gives back how many shells came in.
        public float Live(float dt)
        {
            foreach (var b in buildings)
            {
                if (b.Done || b.growth == null || !calm && b.kind == CityKind.Tower) continue;
                b.grown = Mathf.Min(1f, b.grown + dt / b.Time);
                bool next = b.growth.Show(b.grown);
                if (next || b.Done) onPart?.Invoke(b, b.Done);
                // (Now it gets its garden.)
                changed |= b.Done;
            }
            // (Those of a city you have won have their own mind, see Towns.cs.)
            if (old == null) content = Mathf.MoveTowards(content, CityMoney.Wanted(this), CityMoney.Changes * dt);
            return ShellsASecond() * dt;
        }

        /// You are looking at a city that others have built: its lamps are lit.
        public bool elsewhere;

        /// Fire, lanterns and windows. focus: what the view is about. near: this is the city the lanterns are lit for.
        public void Step(float dt, float night, LandLook look, Vector3 focus, bool near = true)
        {
            clock += dt;
            if (hearth != null)
            {
                Firelight.Flicker(flames, clock, 0.95f);
                if (near) { fire.Set(hearth.position + Vector3.up * 1.6f, night, Mathf.Lerp(0.9f, 0.5f, night), clock); look?.Fire(hearth.position, 0.7f, night, dt); }
            }
            foreach (var b in buildings) if (b.life != null) b.life.Set(night, clock);
            Smoke(dt, night, look, focus);
            if (clock < nextLamps || !near || elsewhere) return;
            nextLamps = clock + 0.4f;
            // (The lanterns nearest to where you look light up what is round them.)
            shine.Clear();
            if (night > 0.02f)
            {
                lamps.Sort((p, q) => Flat(p - focus).sqrMagnitude.CompareTo(Flat(q - focus).sqrMagnitude));
                foreach (var p in lamps) { if (shine.Count == Firelight.Room) break; shine.Add(new Vector4(p.x, p.y, p.z, 8.5f)); }
            }
            Firelight.Lamps(shine, night, Firelight.Room, 0.95f);
        }
        /// Smoke from the chimneys: a lot where people work, a little where they live.
        void Smoke(float dt, float night, LandLook look, Vector3 focus)
        {
            if (look == null || dt <= 0f) return;
            foreach (var b in buildings)
            {
                if (!b.Done || b.kind != CityKind.Workshop && b.kind != CityKind.Home || (b.at - focus).sqrMagnitude > 70f * 70f) continue;
                bool shop = b.kind == CityKind.Workshop;
                if (look.puffs.R(0f, 1f) > dt * (shop ? 2.4f : 0.7f)) continue;
                var top = b.design != null ? CityBuildings.Chimney(b.design) : CityBuildings.Chimney(b.kind, b.look);
                if (top == null) continue;
                var from = b.body.TransformPoint(top.Value);
                look.puffs.Add(from, Vector3.up * look.puffs.R(1.1f, 1.7f) + LandLook.Wind * look.puffs.R(0.9f, 1.5f), look.puffs.R(3f, 4.6f), shop ? 0.32f : 0.18f, look.puffs.R(0.9f, 1.3f) * (shop ? 1.3f : 0.8f),
                    Color.Lerp(new Color(0.94f, 0.9f, 0.92f, shop ? 0.3f : 0.2f), new Color(0.62f, 0.56f, 0.72f, 0.1f), night));
            }
        }
        readonly List<Vector4> shine = new List<Vector4>();

        void OnDestroy()
        {
            foreach (var b in buildings) if (b.growth != null) CellAssets.Kill(b.growth.mesh);
            foreach (var m in made) if (m != null) CellAssets.Kill(m);
            made.Clear();
            Firelight.Dark();
        }
    }
}

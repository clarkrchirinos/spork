using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What the cities of the others look like: their houses, streets and flags, how they grow, and the vehicles that go round them
    /// (only to look at, and only seen near something of yours).
    public class PretendWorld : MonoBehaviour
    {
        public const int MostVehicles = 120, MostCities = 20;

        /// A city: where it is, whose (0 is you, 1 to 12 the others), and its flag. empty: only a place for one (lookout: somebody watches you from there).
        public class City
        {
            public Vector3 at;
            /// (first: who built it.)
            public int owner, first, isle;
            /// (quiet: nobody drives round it for fun just now.)
            public bool empty, lookout, quiet;
            /// What its people are called (or yours: the city itself); and what the city is called.
            public string name, called = "";
            /// Its number in this sea. It was founded during the game, and by whom (first); how large it has grown.
            public int index;
            public bool founded;
            public float size = 1f;
            /// (Built of real buildings: here is only its flag.)
            public bool real;
            /// How you won it: 0 you did not (or nobody knows any more), 1 by force, 2 bought, 3 they joined you.
            public int won;
            /// Somebody whose flag flies there beside the other one (-1: nobody).
            public int with = -1;
            public Transform flag, second, body;
            public Mesh mesh;
            public int Rings => size < 0.5f ? 1 : size < 0.8f ? 2 : 3;
            public int rings;
            /// Its streets, as they were there before anybody else built here.
            public readonly List<Vector3[]> ways = new List<Vector3[]>();
            /// Its houses (y: how wide each is), and places along its streets (y: how wide they are).
            public readonly List<Vector3> houses = new List<Vector3>(), roads = new List<Vector3>();
            /// What stands about round the square (y: how wide), the lamps, and where smoke comes out.
            public readonly List<Vector3> things = new List<Vector3>(), lamps = new List<Vector3>(), chimneys = new List<Vector3>();
            /// Where the statue of their creature stands, and it.
            public Vector3 statueAt;
            public float statueYaw;
            public Transform statue;
            /// Whose flag flies there now, and how far down it is.
            public int flies;
            public float down;
        }
        public readonly List<City> cities = new List<City>();
        public readonly List<string> peoples = new List<string>();
        readonly List<Color> colours = new List<Color>();
        readonly List<Creature.CreatureDesign> creatures = new List<Creature.CreatureDesign>();
        public Color ColourOf(int owner) => colours[owner];
        /// What the people of a civilization look like (yours are not kept here).
        public Creature.CreatureDesign CreatureOf(int owner) => creatures[owner];

        public enum Way { Land, Sea, Air }
        public class Vehicle { public City home; public Way way; public Transform body; public Vector3[] round; public float[] along; public float speed, start, there = 1f; }
        public readonly List<Vehicle> vehicles = new List<Vehicle>();
        readonly List<Mesh> made = new List<Mesh>();
        SeaWorld world;
        string own;
        float clock;
        /// Can you see what goes on there? (null: everywhere)
        public System.Func<Vector3, bool> seen;

        /// What has to be remembered of a place for a city.
        [System.Serializable] public class Save { public string called = ""; public bool founded, real; public int first, with = -1, won; public float size = 1f; }
        public List<Save> ToSave() => cities.ConvertAll(c => new Save { called = c.called, founded = c.founded, real = c.real, first = c.first, with = c.with, won = c.won, size = c.size });

        /// The twelve for a sea that has none yet.
        public static List<Civ> Deal(int map) { var dice = new System.Random(map); return CivDeal.Deal(CivLibrary.Pick(CivLibrary.PerGame, dice), dice); }

        /// full: all the free places have a city, too. own: the name of your city, if it is a real one (so there is only its flag here).
        /// civs: who lives here (null: whoever is dealt). saved: what it was like.
        public static PretendWorld Fill(SeaWorld world, Color yours, bool full = false, string own = null, List<Civ> civs = null, List<Save> saved = null)
        {
            var p = new GameObject("Pretend world").AddComponent<PretendWorld>();
            p.world = world;
            p.own = own;
            p.Settle(yours, full, civs ?? Deal(world.Yours.map), saved);
            p.Drive();
            p.Step(0f, null, 100f);
            return p;
        }

        // ---------- Cities ----------

        void Settle(Color yours, bool full, List<Civ> civs, List<Save> saved)
        {
            int own = CivFlags.Nearest(yours);
            colours.Add(yours);
            peoples.Add(this.own ?? "Your city");
            creatures.Add(null);
            foreach (var c in civs) { peoples.Add(c.Name); creatures.Add(c.creature.design); }
            for (int i = 0; i < CivFlags.Colours.Length; i++) if (i != own) colours.Add(CivFlags.Colours[i]);
            foreach (var c in civs) c.colour = colours[c.id];
            var home = world.Yours.nest;
            cities.Add(new City { at = home, name = peoples[0], called = peoples[0], real = this.own != null });
            for (int i = 0, civ = 1; i < world.islands.Count; i++)
            {
                var sites = world.islands[i].sites;
                for (int k = 0; k < sites.Count; k++)
                {
                    bool free = k == sites.Count - 1;
                    int owner = free ? (cities.Count * 5) % 13 : civ;
                    if (!free) civ++;
                    cities.Add(new City { at = sites[k], isle = i, owner = owner, first = owner, flies = owner, empty = free && !full, name = free && !full ? "Free place" : peoples[owner] });
                }
            }
            var names = new System.Random(world.Yours.map * 13 + 5);
            var taken = new HashSet<string>();
            for (int i = 0; i < cities.Count; i++)
            {
                var c = cities[i];
                c.index = i;
                if (i > 0) taken.Add(c.called = CityNames.Make(names, taken));
                if (saved == null || i >= saved.Count) continue;
                var s = saved[i];
                if (s.called.Length > 0) c.called = s.called;
                (c.size, c.with, c.won) = (s.size, s.with, s.won);
                if (s.founded) (c.founded, c.real, c.empty, c.owner, c.first, c.flies, c.name) = (true, s.real, false, s.first, s.first, s.first, peoples[s.first]);
            }
            // (Worked out on all cores at once; only the meshes have to be made here.)
            var drawn = new Works[cities.Count];
            Works.Ready();
            System.Threading.Tasks.Parallel.For(0, cities.Count, i => { if (!cities[i].empty && !cities[i].real) drawn[i] = Draw(cities[i]); });
            for (int i = 0; i < cities.Count; i++) if (!cities[i].empty) { if (drawn[i] != null) Show(cities[i], drawn[i]); Raise(cities[i]); Beside(cities[i]); }
        }

        /// A new city on a free place. real: of real buildings (yours), so that there is only its flag here.
        public void Found(City c, int owner, bool real, float size)
        {
            (c.empty, c.founded, c.real, c.owner, c.first, c.flies, c.name, c.size, c.with, c.down) = (false, true, real, owner, owner, owner, peoples[owner], size, -1, 0f);
            if (!real) Build(c);
            Raise(c);
        }

        /// It has grown: a few houses more, if it is time for them. True: there are.
        public bool Grown(City c)
        {
            if (c.empty || c.real || c.rings == c.Rings) return false;
            Build(c);
            return true;
        }

        /// The flag of its own people, a little smaller, beside that of whoever has it.
        public void Beside(City c)
        {
            if (c.second != null) CellAssets.Kill(c.second.gameObject);
            c.second = null;
            if (c.with < 0 || c.flag == null) return;
            c.second = Put(transform, "Their own flag", Keep(CivFlags.Flag(c.with, colours[c.with])));
            c.second.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Transform Put(Transform parent, string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            return go.transform;
        }

        Mesh Keep(Mesh m) { made.Add(m); return m; }

        void Build(City c) => Show(c, Draw(c));

        void Show(City c, Works w)
        {
            if (c.body != null) { made.Remove(c.mesh); CellAssets.Kill(c.mesh); CellAssets.Kill(c.body.gameObject); }
            c.body = Put(transform, "City of the " + c.name, c.mesh = Keep(w.Build("city")));
            c.body.position = c.at;
        }

        Works Draw(City c)
        {
            c.houses.Clear();
            c.roads.Clear();
            c.ways.Clear();
            c.things.Clear();
            c.lamps.Clear();
            c.chimneys.Clear();
            c.rings = c.Rings;
            // (The same ones every time, and those that were there stay where they are.)
            var dice = new System.Random(world.Yours.map * 31 + c.index * 7919);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            float end = c.rings == 1 ? 17f : c.rings == 2 ? 24f : 29f;
            var w = new Works();
            var isle = world.islands[c.isle];
            // (Its look is that of whoever built it.)
            var main = colours[c.first];
            var walls = Color.Lerp(new Color(0.93f, 0.86f, 0.72f), main, R(0.02f, 0.12f)) * R(0.88f, 1f);
            var second = Color.Lerp(main, new Color(0.45f, 0.3f, 0.2f), 0.45f);
            int style = c.first % 4;
            Vector3 From(Vector3 p) => p - c.at;
            var own = Own(main, second, walls);
            // The square, and streets out of it, lying on the land as it is.
            var laid = new Streets(c.at, isle) { rim = Rim, paved = Color.Lerp(new Color(0.76f, 0.66f, 0.55f), main, 0.05f), edge = Color.Lerp(new Color(0.7f, 0.64f, 0.58f), main, 0.22f) };
            const int streets = 5;
            float turn = R(0f, 360f);
            for (int s = 0; s < streets; s++)
            {
                var way = Quaternion.Euler(0f, turn + s * 360f / streets, 0f) * Vector3.forward;
                for (float d = 8f; d < end + 1f; d += 2f) { var p = c.at + way * d; c.roads.Add(new Vector3(p.x, 2.2f, p.z)); }
                var steps = new List<Vector3>();
                for (float d = 8f; d <= end; d += Streets.Step) { var p = c.at + way * d; steps.Add(new Vector3(p.x, isle.Height(p.x, p.z), p.z)); }
                c.ways.Add(steps.ToArray());
                laid.all.Add(new Streets.Street { way = c.ways[s] });
            }
            Paving(w, c, laid, own);
            for (int s = 0; s < streets; s++) laid.Draw(w, laid.all[s], s, false);
            Lamps(w, c, laid, own);
            Things(w, c, isle, turn + 180f / streets, 360f / streets, own);
            // The hall in the middle, and houses along the streets.
            House(w, c, isle, From(c.at), 0f, 3.4f, 4, main, second, walls, dice);
            foreach (var (far, side, big) in new[] { (12f, 5f, 1f), (12.5f, -5f, 0.95f), (20f, 5.2f, 1.1f), (19.5f, -5.2f, 1f), (27.5f, 5f, 0.9f), (27f, -5.2f, 0.95f) })
                for (int s = 0; s < streets; s++)
                {
                    float a = turn + s * 360f / streets;
                    var out_ = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    var right = Quaternion.Euler(0f, a, 0f) * Vector3.right;
                    // (Near the square there is only room for one between two streets.)
                    if (far < 15f && side < 0f) continue;
                    float mid = far < 15f ? Mathf.Tan(Mathf.PI / streets) * far : side;
                    if (far > end) continue;
                    var at = c.at + out_ * (far + R(-0.5f, 0.5f)) + right * mid;
                    if (isle.Blocked(new Vector3(at.x, isle.Height(at.x, at.z), at.z), 2.6f)) continue;
                    House(w, c, isle, From(at), Quaternion.LookRotation(far < 15f ? -(at - c.at) : right * -Mathf.Sign(side)).eulerAngles.y, big * R(1.7f, 2.1f), (style + dice.Next(3)) % 4, main, second, walls, dice);
                }
            return w;
        }

        void Raise(City c)
        {
            c.flag = Put(transform, "Flag of the " + c.name, Keep(CivFlags.Flag(c.owner, colours[c.owner])));
            c.flag.position = Top(c);
            // (It is far bigger than a real one when you are far off, and so would its shadow be.)
            c.flag.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// Somebody has it from now on, and their flag flies there. (Its houses stay as they are.)
        public void Own(City c, int owner)
        {
            var at = c.flag.position + Vector3.up * c.down * Pole;
            c.owner = owner;
            Fly(c, owner, 0f);
            c.flag.position = at;
            Beside(c);
        }

        const float Pole = 8f;
        /// Whose flag is shown there just now, and how far down it has come (1: all the way).
        public void Fly(City c, int whose, float down)
        {
            var at = c.flag.position + Vector3.up * c.down * Pole;
            if (whose != c.flies) { int own = c.owner; CellAssets.Kill(c.flag.gameObject); c.owner = whose; Raise(c); c.owner = own; c.flies = whose; }
            c.down = down;
            c.flag.position = at + Vector3.down * down * Pole;
        }

        /// Somebody has a lookout on a free place, with their flag there; and it is free again.
        public void Claim(City c, int owner, Vector3 flag)
        {
            (c.owner, c.lookout, c.name) = (owner, true, "Lookout of the " + peoples[owner]);
            Raise(c);
            c.flag.position = flag;
        }
        public void Leave(City c)
        {
            (c.lookout, c.name) = (false, "Free place");
            if (c.flag != null) CellAssets.Kill(c.flag.gameObject);
            c.flag = null;
        }

        /// Where the flag stands: on the roof of the hall.
        Vector3 Top(City c) => new Vector3(c.at.x, world.Height(c.at.x, c.at.z) + 11.2f, c.at.z);

        /// (Their doors stand out from their roofs, but not as loudly as yours.)
        static CityBuildings.Colours Own(Color main, Color second, Color walls) =>
            new CityBuildings.Colours { main = main, second = second, walls = walls, accent = Color.Lerp(CityBuildings.Colours.Against(main), new Color(0.5f, 0.33f, 0.22f), 0.42f) };

        /// How far the square of such a city reaches.
        public const float Rim = 8.5f;
        static CivStyles.Style StyleOf(City c) => CivStyles.Of(c.first);

        /// Its square: rings of laid stones with the pattern of its people, and a kerb where no street comes in. (Under the hall there is nothing.)
        void Paving(Works w, City c, Streets laid, CityBuildings.Colours own)
        {
            const int round = 40, rings = 8;
            const float inner = 4.5f;
            var under = Vector3.down * 500f;
            Vector3 On(float r, float i, float up = 0.16f) { float a = i * 2f * Mathf.PI / round; return laid.Lay(c.at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), up); }
            var on = new Vector2[3];
            void Laid(Vector3 a, Vector3 b, Vector3 d, Vector2 p, Vector2 q, Vector2 r) { (on[0], on[1], on[2]) = (p, q, r); w.laid = on; w.Flat(under, a, b, d); w.laid = null; }
            for (int j = 0; j < rings; j++)
            {
                float r0 = Mathf.Lerp(inner, Rim, j / (float)rings), r1 = Mathf.Lerp(inner, Rim, (j + 1f) / rings);
                float each = Mathf.Round(Mathf.PI * (r0 + r1) / Works.StoneWide) * Works.StoneWide / round;
                for (int i = 0; i < round; i++)
                {
                    w.Of(Works.Cobbles, CivStyles.Paved(StyleOf(c), j, rings, i, round, own));
                    Vector2 a = new Vector2(each * i, r0), b = new Vector2(each * i, r1), d = new Vector2(each * (i + 1), r1), e = new Vector2(each * (i + 1), r0);
                    Laid(On(r0, i), On(r1, i), On(r1, i + 1), a, b, d);
                    Laid(On(r0, i), On(r1, i + 1), On(r0, i + 1), a, d, e);
                }
            }
            w.Of(Craft.Kind.Stone, laid.edge);
            for (int i = 0; i < round; i++)
            {
                float a = (i + 0.5f) * 2f * Mathf.PI / round;
                if (!laid.Free(c.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Rim + 0.3f))) continue;
                w.Flat(under, On(Rim, i, 0.27f), On(Rim + 0.26f, i, 0.27f), On(Rim + 0.26f, i + 1, 0.27f), On(Rim, i + 1, 0.27f));
                w.Flat(On(Rim + 0.1f, i, 0f), On(Rim, i, 0.1f), On(Rim, i + 1, 0.1f), On(Rim, i + 1, 0.27f), On(Rim, i, 0.27f));
                w.Flat(On(Rim, i, 0f), On(Rim + 0.26f, i, -0.4f), On(Rim + 0.26f, i + 1, -0.4f), On(Rim + 0.26f, i + 1, 0.27f), On(Rim + 0.26f, i, 0.27f));
            }
        }

        /// A lamp every few steps along the streets, now on one side and now on the other.
        void Lamps(Works w, City c, Streets laid, CityBuildings.Colours own)
        {
            for (int s = 0; s < laid.all.Count; s++)
            {
                var way = laid.all[s].way;
                for (int i = 2, k = s; i < way.Length; i += 6, k++)
                {
                    var side = Streets.Side(way, i) * (k % 2 == 0 ? 1f : -1f);
                    var p = way[i] + side * (Streets.Half + 0.5f);
                    if (!laid.Free(p, s)) continue;
                    float high = CivStyles.Lamp(w, StyleOf(c), laid.Lay(p, -0.1f), own, Quaternion.LookRotation(side).eulerAngles.y);
                    c.lamps.Add(laid.On(p) + Vector3.up * high - side * 0.5f);
                }
            }
        }

        /// In the gaps round the square: the statue of their creature first, then a stall, a tree, a well and flowers.
        void Things(Works w, City c, IslandCopy isle, float turn, float each, CityBuildings.Colours own)
        {
            int which = 0;
            for (int k = 0; k < 5; k++)
            {
                float yaw = turn + k * each;
                var p = c.at + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (Rim + 1.75f);
                float low = 999f, high = -999f;
                for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f, h = isle.Height(p.x + Mathf.Cos(a) * CivStyles.ThingRoom, p.z + Mathf.Sin(a) * CivStyles.ThingRoom); (low, high) = (Mathf.Min(low, h), Mathf.Max(high, h)); }
                if (low < 0.5f || high - low > 1.3f || isle.Blocked(new Vector3(p.x, high, p.z), CivStyles.ThingRoom)) continue;
                p.y = high + 0.06f;
                w.at = Matrix4x4.TRS(p - c.at, Quaternion.Euler(0f, yaw + 180f, 0f), Vector3.one);
                CivStyles.Thing(w, which, StyleOf(c), high - low + 0.5f, own);
                w.at = Matrix4x4.identity;
                c.things.Add(new Vector3(p.x, CivStyles.ThingRoom, p.z));
                if (which++ == 0) (c.statueAt, c.statueYaw) = (p + Vector3.up * 0.9f, yaw + 180f);
            }
        }

        /// Their creature in stone, twice as tall as they are. (Made when somebody has a look at the city: then one of them is there to be its model.)
        public void Statue(City c, FarBody model)
        {
            if (c.statue != null || c.things.Count == 0 || c.body == null) return;
            var m = model.Standing;
            if (m == null) return;
            var b = m.bounds;
            float size = Mathf.Min(2.6f / Mathf.Max(0.2f, b.size.y), 2.9f / Mathf.Max(0.2f, Mathf.Max(b.size.x, b.size.z)));
            var w = new Works();
            w.at = Matrix4x4.TRS(new Vector3(-b.center.x, -b.min.y, -b.center.z) * size, Quaternion.identity, Vector3.one * size);
            w.Of(Craft.Kind.Stone, Color.Lerp(new Color(0.74f, 0.7f, 0.66f), colours[c.first], 0.1f)).Whole(m);
            c.statue = Put(c.body, "Statue of the " + peoples[c.first], Keep(w.Build("statue")));
            c.statue.SetPositionAndRotation(c.statueAt, Quaternion.Euler(0f, c.statueYaw, 0f));
        }

        /// What only counts near by: the lamps light up what is round them, and smoke comes out of the chimneys.
        public void Near(City c, float dt, float night, LandLook look, Vector3 focus, bool lights = true)
        {
            if (c.real) return;
            if (lights && ((nextLamps -= dt) <= 0f || litFor != c))
            {
                (nextLamps, litFor) = (0.4f, c);
                shine.Clear();
                if (night > 0.02f)
                {
                    float Far(Vector3 p) => (p.x - focus.x) * (p.x - focus.x) + (p.z - focus.z) * (p.z - focus.z);
                    c.lamps.Sort((p, q) => Far(p).CompareTo(Far(q)));
                    foreach (var p in c.lamps) { if (shine.Count == Firelight.Room) break; shine.Add(new Vector4(p.x, p.y, p.z, 8.5f)); }
                }
                Firelight.Lamps(shine, night, Firelight.Room, 0.95f);
            }
            if (look == null || dt <= 0f) return;
            foreach (var p in c.chimneys)
                if (look.puffs.R(0f, 1f) < dt * 0.6f)
                    look.puffs.Add(p, Vector3.up * look.puffs.R(1.1f, 1.7f) + LandLook.Wind * look.puffs.R(0.9f, 1.5f), look.puffs.R(3f, 4.4f), 0.18f, look.puffs.R(0.7f, 1.05f), Color.Lerp(new Color(0.94f, 0.9f, 0.92f, 0.2f), new Color(0.62f, 0.56f, 0.72f, 0.1f), night));
        }
        readonly List<Vector4> shine = new List<Vector4>();
        float nextLamps;
        City litFor;

        /// One building: footings on the slope, walls, a roof in the city's colour, a door, and windows that are lit at night.
        void House(Works w, City c, IslandCopy isle, Vector3 at, float turn, float big, int shape, Color main, Color second, Color walls, System.Random dice)
        {
            float low = 999f, high = -999f;
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI / 4f, r = i == 8 ? 0f : big * 1.25f, h = isle.Height(c.at.x + at.x + Mathf.Cos(a) * r, c.at.z + at.z + Mathf.Sin(a) * r);
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
            }
            if (low < 0.5f || high - low > 3.2f) return;
            c.houses.Add(new Vector3(c.at.x + at.x, big * 1.2f, c.at.z + at.z));
            w.at = Matrix4x4.TRS(new Vector3(at.x, high + 0.15f - c.at.y, at.z), Quaternion.Euler(0f, turn, 0f), Vector3.one);
            var own = Own(main, second, walls);
            float foot = high - low + 0.9f;
            bool hall = shape == 4;
            if (c.first == 0) CityBuildings.House(w, shape, big, foot, own);
            else if (hall) CivStyles.Hall(w, StyleOf(c), foot, own);
            else
            {
                // (Not every roof has quite the same colour, but one sees whose city it is.)
                int number = c.houses.Count;
                own.main = Color.Lerp(main, number % 3 == 1 ? new Color(0.97f, 0.92f, 0.8f) : number % 3 == 2 ? new Color(0.16f, 0.16f, 0.36f) : main, 0.17f);
                float up = CivStyles.House(w, StyleOf(c), shape, big * 0.94f, foot, own);
                if (number % 2 == 0 && !(StyleOf(c) is CivStyles.Style.Caps or CivStyles.Style.Shells or CivStyles.Style.Buds or CivStyles.Style.Lanterns)) c.chimneys.Add(new Vector3(c.at.x + at.x, high + 0.15f + up, c.at.z + at.z));
                w.at = Matrix4x4.TRS(new Vector3(at.x, high + 0.15f - c.at.y, at.z), Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(0f, number % 2 == 0 ? 52f : -52f, 0f), Vector3.one) * Matrix4x4.Translate(Vector3.forward * big * 1.5f);
                var g = w.at.GetColumn(3);
                float ground = isle.Height(c.at.x + g.x, c.at.z + g.z) - c.at.y;
                if (Mathf.Abs(ground - g.y) < 1f) { w.at = Matrix4x4.Translate(Vector3.up * (ground - g.y)) * w.at; CivStyles.Garden(w, number * 7 + c.index, own); }
            }
            w.at = Matrix4x4.identity;
        }

        // ---------- Vehicles ----------

        void Drive()
        {
            var settled = cities.FindAll(c => !c.empty && !c.founded && (own == null || c != cities[0]));
            var shapes = new Dictionary<(Way, int), Mesh>();
            for (int i = 0; i < MostVehicles; i++)
            {
                var c = settled[i % settled.Count];
                var way = (Way)(i / settled.Count % 3);
                int turn = i / settled.Count;
                var round = way == Way.Land ? OnLand(c, 33f + turn * 1.6f) : way == Way.Sea ? AtSea(world.islands[c.isle], 14f + (turn / 3 * 11f + i % settled.Count * 2.5f) % 50f, i) : InAir(c, settled[(i * 7 + 3) % settled.Count], 68f + i % 5 * 5f);
                if (!shapes.TryGetValue((way, c.owner), out var mesh)) shapes[(way, c.owner)] = mesh = Keep(Shape(way, colours[c.owner], c.owner));
                var v = new Vehicle { home = c, way = way, round = round, along = new float[round.Length + 1], speed = way == Way.Land ? 5f : way == Way.Sea ? 9f : 24f };
                for (int k = 0; k < round.Length; k++) v.along[k + 1] = v.along[k] + (round[(k + 1) % round.Length] - round[k]).magnitude;
                v.start = v.along[round.Length] * (i * 0.618f % 1f);
                v.body = Put(transform, way.ToString(), mesh);
                vehicles.Add(v);
            }
        }

        /// Round the city, on ground one can drive on.
        Vector3[] OnLand(City c, float wide)
        {
            var isle = world.islands[c.isle];
            const int n = 36;
            var p = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var d = Quaternion.Euler(0f, i * 360f / n, 0f) * Vector3.forward;
                float r = wide;
                for (; r > 9f; r -= 1.5f)
                {
                    var q = c.at + d * r;
                    float h = isle.Height(q.x, q.z);
                    if (isle.Depth(q.x, q.z) < -0.4f && Mathf.Abs(h - c.at.y) < 6f && !isle.Blocked(new Vector3(q.x, h, q.z), 1.4f)) break;
                }
                p[i] = c.at + d * r;
            }
            return p;
        }

        /// Round the island, where it is deep: past the bays, and through the straits.
        Vector3[] AtSea(IslandCopy isle, float off, int which)
        {
            const int n = 90;
            // (The coast has four places for each of these; the furthest one near by counts.)
            int all = isle.coast.Length, each = all / n;
            var far = new float[n];
            for (int i = 0; i < n; i++) for (int k = -each * 4; k <= each * 4; k++) far[i] = Mathf.Max(far[i], (isle.coast[(i * each + k + all) % all] - isle.at).magnitude - Mathf.Abs(k) * 1.5f);
            var p = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // As far out as wanted, or as the next island leaves room for.
                float r = far[i] + off;
                bool Deep(float at) { for (float s = -8f; s <= 8f; s += 4f) { var q = isle.at + d * (at + s); if (world.Depth(q.x, q.z) < 4f) return false; } return true; }
                while (r > far[i] + 14f && !Deep(r)) r -= 2f;
                p[which % 2 == 0 ? i : n - 1 - i] = isle.at + d * r;
            }
            for (int again = 0; again < 2; again++) { var q = (Vector3[])p.Clone(); for (int i = 0; i < n; i++) p[i] = q[i] * 0.5f + (q[(i + 1) % n] + q[(i + n - 1) % n]) * 0.25f; }
            return p;
        }

        /// From one city to another and back, in a long loop.
        static Vector3[] InAir(City a, City b, float high)
        {
            const int n = 60;
            var p = new Vector3[n];
            Vector3 mid = (a.at + b.at) * 0.5f, along = (b.at - a.at) * 0.5f, side = Vector3.Cross(Vector3.up, along).normalized * 60f;
            for (int i = 0; i < n; i++) { float t = i * 2f * Mathf.PI / n; p[i] = mid - along * Mathf.Cos(t) + side * Mathf.Sin(t); p[i].y = high; }
            return p;
        }

        static Mesh Shape(Way way, Color c, int style)
        {
            var w = new Works();
            var wood = new Color(0.5f, 0.32f, 0.19f);
            var brass = new Color(0.9f, 0.66f, 0.27f);
            var cloth = new Color(0.94f, 0.88f, 0.74f);
            void Wheel(float x, float z, float r)
            {
                w.at = Matrix4x4.TRS(new Vector3(x, r, z), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                w.Of(Craft.Kind.Wood, wood * 0.7f).Round(Vector3.down * 0.16f, 14, (0f, 0f), (0f, r), (0.32f, r), (0.32f, 0f));
                w.Of(Craft.Kind.Iron, brass).Round(Vector3.down * 0.22f, 8, (0f, 0f), (0f, r * 0.35f), (0.44f, r * 0.35f), (0.44f, 0f));
                w.at = Matrix4x4.identity;
            }
            switch (way)
            {
                case Way.Land:
                    foreach (float z in new[] { -1.25f, 0f, 1.25f }) foreach (float x in new[] { -1.05f, 1.05f }) Wheel(x, z, 0.62f);
                    w.Of(Craft.Kind.Wood, wood).Box(new Vector3(0f, 0.6f, 0f), 1.7f, 0.5f, 3.9f);
                    w.Of(Craft.Kind.Painted, c).Ball(new Vector3(0f, 1.15f, -0.1f), new Vector3(1.05f, 0.85f, 1.75f), 16, 10);
                    w.Of(Craft.Kind.Iron, brass).Round(new Vector3(0f, 1.85f, -0.3f), 12, (0f, 0.62f), (0.35f, 0.55f), (0.5f, 0.3f));
                    w.at = Matrix4x4.TRS(new Vector3(0f, 2.05f, 0f), Quaternion.Euler(80f, 0f, 0f), Vector3.one);
                    w.Round(Vector3.zero, 9, (0f, 0.16f), (1.5f, 0.12f), (1.55f, 0.2f), (1.8f, 0.2f));
                    w.at = Matrix4x4.identity;
                    w.Of(Craft.Kind.Stone, new Color(0.3f, 0.26f, 0.26f)).Round(new Vector3(0.45f, 1.6f, -1.35f), 8, (0f, 0.14f), (0.9f, 0.18f));
                    break;
                case Way.Sea:
                    // A hull that is broad in the middle and rises at both ends.
                    w.Of(Craft.Kind.Wood, wood);
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 P(int k, int j, float s)
                        {
                            float t = k / 12f * 2f - 1f, wide = 1.75f * Mathf.Pow(Mathf.Max(0.004f, 1f - t * t * (t > 0f ? 1f : 0.75f)), 0.6f), up = 0.75f + 0.9f * t * t;
                            return j == 0 ? new Vector3(0f, -0.7f + 0.9f * t * t * t * t, t * 5f) : j == 1 ? new Vector3(s * wide * 0.85f, 0.15f, t * 4.9f) : new Vector3(s * wide, up, t * 5f);
                        }
                        foreach (float s in new[] { -1f, 1f }) for (int j = 0; j < 2; j++) w.Flat(new Vector3(0f, 0.6f, (i + 0.5f) / 12f * 9f - 4.5f), P(i, j, s), P(i + 1, j, s), P(i + 1, j + 1, s), P(i, j + 1, s));
                        w.Flat(Vector3.down * 9f, P(i, 2, -1f) + Vector3.down * 0.3f, P(i + 1, 2, -1f) + Vector3.down * 0.3f, P(i + 1, 2, 1f) + Vector3.down * 0.3f, P(i, 2, 1f) + Vector3.down * 0.3f);
                    }
                    w.Of(Craft.Kind.Painted, c).Box(new Vector3(0f, 0.4f, -2.2f), 1.9f, 1.5f, 2.2f);
                    w.Of(Craft.Kind.Painted, new Color(1f, 0.8f, 0.42f), true).Box(new Vector3(0f, 1.1f, -1.05f), 1.2f, 0.45f, 0.08f);
                    w.Of(Craft.Kind.Wood, wood).Round(new Vector3(0f, 0.4f, 0.7f), 8, (0f, 0.15f), (6.2f, 0.09f));
                    w.Of(Craft.Kind.Cloth, c).Cloth(6, t => (new Vector3(-1.9f + 3.8f * t, 1.9f, 0.85f + 0.7f * Mathf.Sin(t * Mathf.PI)), new Vector3(-1.4f + 2.8f * t, 5.7f, 0.8f + 0.5f * Mathf.Sin(t * Mathf.PI))), 0f);
                    w.Of(Craft.Kind.Iron, brass).Round(new Vector3(0f, 0.9f, 3f), 10, (0f, 0.45f), (0.5f, 0.35f));
                    break;
                default:
                    // A long balloon with a basket, fins and two screws.
                    w.Of(Craft.Kind.Cloth, c).Ball(new Vector3(0f, 3.1f, 0f), new Vector3(1.75f, 1.6f, 4.3f), 20, 14);
                    w.Of(Craft.Kind.Cloth, cloth).Box(new Vector3(0f, 1.42f, 0f), 0.5f, 0.24f, 5.4f);
                    foreach (float a in new[] { 0f, 90f, 180f, 270f })
                    {
                        w.at = Matrix4x4.Translate(new Vector3(0f, 3.1f, 0f)) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, a));
                        w.Flat(new Vector3(0.5f, 1.4f, -3.8f), new Vector3(0.05f, 0.5f, -2.9f), new Vector3(0.05f, 2.1f, -4.6f), new Vector3(0.05f, 1.9f, -5.3f), new Vector3(0.05f, 0.3f, -4.2f));
                        w.Flat(new Vector3(-0.5f, 1.4f, -3.8f), new Vector3(-0.05f, 0.5f, -2.9f), new Vector3(-0.05f, 2.1f, -4.6f), new Vector3(-0.05f, 1.9f, -5.3f), new Vector3(-0.05f, 0.3f, -4.2f));
                    }
                    w.at = Matrix4x4.identity;
                    w.Of(Craft.Kind.Wood, wood).Box(new Vector3(0f, 0f, 0.2f), 1.1f, 0.85f, 2.6f);
                    foreach (float x in new[] { -0.45f, 0.45f }) foreach (float z in new[] { -0.9f, 1.2f }) w.Round(new Vector3(x, 0.8f, z), 5, (0f, 0.05f), (0.9f, 0.05f));
                    w.Of(Craft.Kind.Iron, brass);
                    foreach (float x in new[] { -1.1f, 1.1f }) { w.Box(new Vector3(x, 0.3f, -0.6f), 0.5f, 0.4f, 0.9f); w.Ball(new Vector3(x, 0.5f, -1.2f), new Vector3(0.75f, 0.75f, 0.05f), 12, 6); }
                    break;
            }
            return w.Build("vehicle " + way + style);
        }

        // ---------- Every frame ----------

        /// cam: null at first.
        public void Step(float dt, Camera cam, float distance)
        {
            clock += dt;
            foreach (var v in vehicles)
            {
                bool out_ = v.way == Way.Air || !v.home.quiet;
                if (!out_) { if (v.body.gameObject.activeSelf) v.body.gameObject.SetActive(false); continue; }
                float whole = v.along[v.round.Length], d = (v.start + clock * v.speed) % whole;
                int i = System.Array.BinarySearch(v.along, d);
                if (i < 0) i = ~i - 1;
                i = Mathf.Clamp(i, 0, v.round.Length - 1);
                float t = (d - v.along[i]) / Mathf.Max(0.01f, v.along[i + 1] - v.along[i]);
                Vector3 a = v.round[i], b = v.round[(i + 1) % v.round.Length], c = v.round[(i + 2) % v.round.Length], p = Vector3.Lerp(a, b, t);
                // (Whoever is far from everything of yours isn't seen. They come out of the haze and are gone in it again.)
                v.there = Mathf.MoveTowards(v.there, seen == null || seen(p) ? 1f : 0f, dt * 1.6f);
                if (v.body.gameObject.activeSelf != v.there > 0f) v.body.gameObject.SetActive(v.there > 0f);
                if (v.there <= 0f) continue;
                v.body.localScale = Vector3.one * Mathf.SmoothStep(0.05f, 1f, v.there);
                // (It turns while it drives, not all at once at the corner.)
                var ahead = Vector3.Slerp((b - a).normalized, (c - b).normalized, t);
                var up = Vector3.up;
                if (v.way == Way.Land)
                {
                    var isle = world.Nearest(p);
                    var flat = Vector3.ProjectOnPlane(ahead, Vector3.up).normalized;
                    float front = isle.Height(p.x + flat.x * 1.4f, p.z + flat.z * 1.4f), back = isle.Height(p.x - flat.x * 1.4f, p.z - flat.z * 1.4f);
                    float right = isle.Height(p.x + flat.z, p.z - flat.x), left = isle.Height(p.x - flat.z, p.z + flat.x);
                    p.y = (front + back) * 0.12f + isle.Height(p.x, p.z) * 0.76f;
                    ahead = new Vector3(flat.x, (front - back) / 2.8f, flat.z);
                    up = new Vector3(-flat.z * (right - left) * 0.5f, 1f, flat.x * (right - left) * 0.5f);
                }
                else if (v.way == Way.Sea)
                {
                    p.y = 0.1f + 0.14f * Mathf.Sin(clock * 1.1f + v.start);
                    up = Quaternion.Euler(3f * Mathf.Sin(clock * 0.9f + v.start), 0f, 4f * Mathf.Sin(clock * 0.7f + v.start)) * Vector3.up;
                }
                else p.y += Mathf.Sin(clock * 0.5f + v.start);
                if (ahead.sqrMagnitude > 1e-4f) v.body.SetPositionAndRotation(p, Quaternion.LookRotation(ahead, up));
            }
            if (cam == null) return;
            // The flags grow the further off you are, and lean back to be seen from above.
            foreach (var c in cities)
            {
                if (c.flag == null) continue;
                float far = (cam.transform.position - c.flag.position).magnitude;
                c.flag.localScale = Vector3.one * Mathf.Max(5f, far * 0.052f);
                float lean = Mathf.InverseLerp(120f, 420f, distance);
                var upright = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f);
                c.flag.rotation = Quaternion.Slerp(upright, cam.transform.rotation, lean);
                if (c.second == null) continue;
                c.second.localScale = c.flag.localScale * 0.72f;
                c.second.SetPositionAndRotation(c.flag.position - c.flag.right * c.flag.localScale.x * 0.62f, c.flag.rotation);
            }
        }

        /// Nothing tall grows in the streets.
        public void Tidy(LandLook look, Vector3 focus)
        {
            foreach (var c in cities) if (!c.empty && !c.real && (c.at - focus).sqrMagnitude < 130f * 130f) look.Keep(c.at, c.rings == 1 ? 19f : 30f);
        }

        public void Clear()
        {
            foreach (var m in made) if (m != null) CellAssets.Kill(m);
            made.Clear();
        }

        void OnDestroy() => Clear();
    }
}

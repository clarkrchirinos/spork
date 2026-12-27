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
            foreach (var c in cities) if (!c.empty) { if (!c.real) Build(c); Raise(c); Beside(c); }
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

        void Build(City c)
        {
            if (c.body != null) { made.Remove(c.mesh); CellAssets.Kill(c.mesh); CellAssets.Kill(c.body.gameObject); }
            c.houses.Clear();
            c.roads.Clear();
            c.ways.Clear();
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
            // The square, and streets out of it, lying on the land as it is.
            w.Of(Craft.Kind.Stone, new Color(0.62f, 0.55f, 0.47f));
            Paving(w, c.at, isle, 8.5f);
            const int streets = 5;
            float turn = R(0f, 360f);
            for (int s = 0; s < streets; s++)
            {
                Street(w, c.at, isle, turn + s * 360f / streets, 7.5f, end);
                var way = Quaternion.Euler(0f, turn + s * 360f / streets, 0f) * Vector3.forward;
                for (float d = 8f; d < end + 1f; d += 2f) { var p = c.at + way * d; c.roads.Add(new Vector3(p.x, 2.2f, p.z)); }
                var steps = new List<Vector3>();
                for (float d = 8f; d <= end; d += Streets.Step) { var p = c.at + way * d; steps.Add(new Vector3(p.x, isle.Height(p.x, p.z), p.z)); }
                c.ways.Add(steps.ToArray());
            }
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
            c.body = Put(transform, "City of the " + c.name, c.mesh = Keep(w.Build("city")));
            c.body.position = c.at;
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

        void Paving(Works w, Vector3 mid, IslandCopy isle, float wide)
        {
            const int round = 20;
            Vector3 On(float r, int i) { float a = i * 2f * Mathf.PI / round; return Lay(mid + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), mid, isle); }
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < round; i++)
                {
                    float r0 = wide * j / 4f, r1 = wide * (j + 1) / 4f;
                    var under = Vector3.down * 50f;
                    if (j == 0) w.Flat(under, On(0f, 0), On(r1, i), On(r1, i + 1)); else { w.Flat(under, On(r0, i), On(r1, i), On(r1, i + 1)); w.Flat(under, On(r0, i), On(r1, i + 1), On(r0, i + 1)); }
                }
        }

        static Vector3 Lay(Vector3 p, Vector3 mid, IslandCopy isle) => new Vector3(p.x - mid.x, isle.Height(p.x, p.z) + 0.16f - mid.y, p.z - mid.z);

        void Street(Works w, Vector3 mid, IslandCopy isle, float turn, float from, float to)
        {
            var ahead = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
            var right = Quaternion.Euler(0f, turn, 0f) * Vector3.right;
            const float half = 1.7f;
            for (float d = from; d < to; d += 1.25f)
                foreach (float s in new[] { -half, 0f })
                {
                    Vector3 P(float along, float across) => Lay(mid + ahead * along + right * across, mid, isle);
                    var under = Vector3.down * 50f;
                    w.Flat(under, P(d, s), P(d + 1.25f, s), P(d + 1.25f, s + half));
                    w.Flat(under, P(d, s), P(d + 1.25f, s + half), P(d, s + half));
                }
        }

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
            CityBuildings.House(w, shape, big, high - low + 0.9f, new CityBuildings.Colours { main = main, second = second, walls = walls, accent = CityBuildings.Colours.Against(main) });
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

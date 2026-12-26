using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Cities of plain buildings and vehicles that only go round and round: as much as there can ever be in this sea, to look at and
    /// to measure. (It goes away, bit by bit, as the real ones come.)
    public class PretendWorld : MonoBehaviour
    {
        public const int MostVehicles = 120, MostCities = 20;

        /// A city: where it is, whose (0 is you, 1 to 12 the others), and its flag. empty: only a place for one.
        public class City { public Vector3 at; public int owner, isle; public bool empty; public string name; public Transform flag; }
        public readonly List<City> cities = new List<City>();
        public readonly List<string> peoples = new List<string>();
        readonly List<Color> colours = new List<Color>();
        public Color ColourOf(int owner) => colours[owner];

        public enum Way { Land, Sea, Air }
        public class Vehicle { public Way way; public Transform body; public Vector3[] round; public float[] along; public float speed, start; }
        public readonly List<Vehicle> vehicles = new List<Vehicle>();
        readonly List<Mesh> made = new List<Mesh>();
        SeaWorld world;
        float clock;

        /// full: all the free places have a city, too.
        public static PretendWorld Fill(SeaWorld world, Color yours, bool full = false)
        {
            var p = new GameObject("Pretend world").AddComponent<PretendWorld>();
            p.world = world;
            p.Settle(yours, full);
            p.Drive();
            p.Step(0f, null, 100f);
            return p;
        }

        // ---------- Cities ----------

        void Settle(Color yours, bool full)
        {
            var dice = new System.Random(world.Yours.map);
            int own = CivFlags.Nearest(yours);
            colours.Add(yours);
            peoples.Add("Your city");
            foreach (var e in CivLibrary.Pick(CivLibrary.PerGame, dice)) peoples.Add(e.Name);
            for (int i = 0; i < CivFlags.Colours.Length; i++) if (i != own) colours.Add(CivFlags.Colours[i]);
            var home = world.Yours.nest;
            cities.Add(new City { at = home, name = peoples[0] });
            for (int i = 0, civ = 1; i < world.islands.Count; i++)
            {
                var sites = world.islands[i].sites;
                for (int k = 0; k < sites.Count; k++)
                {
                    bool free = k == sites.Count - 1;
                    int owner = free ? (cities.Count * 5) % 13 : civ;
                    if (!free) civ++;
                    cities.Add(new City { at = sites[k], isle = i, owner = owner, empty = free && !full, name = free && !full ? "Free place" : peoples[owner] });
                }
            }
            foreach (var c in cities) if (!c.empty) Build(c, dice);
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

        void Build(City c, System.Random dice)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            var w = new Works();
            var isle = world.islands[c.isle];
            var main = colours[c.owner];
            var walls = Color.Lerp(new Color(0.93f, 0.86f, 0.72f), main, R(0.02f, 0.12f)) * R(0.88f, 1f);
            var second = Color.Lerp(main, new Color(0.45f, 0.3f, 0.2f), 0.45f);
            int style = c.owner % 4;
            Vector3 From(Vector3 p) => p - c.at;
            // The square, and streets out of it, lying on the land as it is.
            w.Of(Craft.Kind.Stone, new Color(0.62f, 0.55f, 0.47f));
            Paving(w, c.at, isle, 8.5f);
            const int streets = 5;
            float turn = R(0f, 360f);
            for (int s = 0; s < streets; s++) Street(w, c.at, isle, turn + s * 360f / streets, 7.5f, 29f);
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
                    var at = c.at + out_ * (far + R(-0.5f, 0.5f)) + right * mid;
                    if (isle.Blocked(new Vector3(at.x, isle.Height(at.x, at.z), at.z), 2.6f)) continue;
                    House(w, c, isle, From(at), Quaternion.LookRotation(far < 15f ? -(at - c.at) : right * -Mathf.Sign(side)).eulerAngles.y, big * R(1.7f, 2.1f), (style + dice.Next(3)) % 4, main, second, walls, dice);
                }
            var t = Put(transform, "City of the " + c.name, Keep(w.Build("city")));
            t.position = c.at;
            c.flag = Put(transform, "Flag of the " + c.name, Keep(CivFlags.Flag(c.owner, main)));
            c.flag.position = Top(c);
            // (It is far bigger than a real one when you are far off, and so would its shadow be.)
            c.flag.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            w.at = Matrix4x4.TRS(new Vector3(at.x, high + 0.15f - c.at.y, at.z), Quaternion.Euler(0f, turn, 0f), Vector3.one);
            float foot = high - low + 0.9f, s = big;
            var window = new Color(1f, 0.8f, 0.42f);
            var stone = new Color(0.55f, 0.5f, 0.47f);
            var door = new Color(0.4f, 0.24f, 0.14f);
            void Window(Vector3 p, float yaw, float size = 0.55f) { w.Of(Craft.Kind.Wood, door).Box(p + Quaternion.Euler(0f, yaw, 0f) * Vector3.back * 0.03f + Vector3.down * 0.07f, size + 0.16f, size * 1.25f + 0.14f, 0.12f, yaw); w.Of(Craft.Kind.Painted, window, true).Box(p, size, size * 1.25f, 0.12f, yaw); }
            void Door(float z, float size = 1f) { w.Of(Craft.Kind.Wood, door).Box(new Vector3(0f, 0f, z), 0.95f * size, 1.75f * size, 0.16f); w.Of(Craft.Kind.Stone, stone).Box(new Vector3(0f, -0.15f, z + 0.35f), 1.3f * size, 0.18f, 0.6f); }
            switch (shape)
            {
                case 0: // Round, with a pointed roof.
                    w.Of(Craft.Kind.Stone, stone).Round(Vector3.down * foot, 16, (0f, s * 1.18f), (foot, s * 1.1f), (foot + 0.12f, s * 1.06f));
                    w.Of(Craft.Kind.Cloth, walls).Round(Vector3.up * 0.1f, 18, (0f, s), (s * 1.15f, s * 1.03f), (s * 1.2f, s * 0.98f));
                    w.Of(Craft.Kind.Reeds, main).Round(Vector3.up * s * 1.05f, 18, (0f, s * 1.38f), (s * 0.55f, s * 0.82f), (s * 1.35f, s * 0.1f), (s * 1.45f, 0f));
                    Door(s * 0.99f);
                    foreach (float a in new[] { 75f, -75f, 180f }) Window(Quaternion.Euler(0f, a, 0f) * Vector3.forward * s * 0.99f + Vector3.up * s * 0.45f, a);
                    break;
                case 1: // Long, with a ridge.
                    w.Of(Craft.Kind.Stone, stone).Box(Vector3.down * foot, s * 1.9f, foot + 0.1f, s * 2.5f);
                    w.Of(Craft.Kind.Painted, walls).Box(Vector3.up * 0.1f, s * 1.7f, s * 1.1f, s * 2.3f);
                    w.Of(Craft.Kind.Wood, second);
                    foreach (float x in new[] { -0.86f, 0.86f }) foreach (float z in new[] { -1.15f, 1.15f }) w.Box(new Vector3(x * s, 0.1f, z * s), 0.24f, s * 1.1f, 0.24f);
                    w.Of(Craft.Kind.Reeds, main).Gable(Vector3.up * s * 1.15f, s * 2.25f, s * 0.95f, s * 2.7f);
                    w.Of(Craft.Kind.Stone, stone).Box(new Vector3(s * 0.45f, s * 1.3f, -s * 0.7f), 0.55f, s * 0.95f, 0.55f);
                    Door(s * 1.17f);
                    foreach (float z in new[] { -0.6f, 0.45f }) foreach (float x in new[] { -1f, 1f }) Window(new Vector3(x * s * 0.86f, s * 0.5f, z * s), x * 90f);
                    break;
                case 2: // Two floors, the upper one wider, with a flat roof and a wall round it.
                    w.Of(Craft.Kind.Stone, stone).Box(Vector3.down * foot, s * 1.95f, foot + 0.1f, s * 1.95f);
                    w.Of(Craft.Kind.Painted, walls).Box(Vector3.up * 0.1f, s * 1.7f, s, s * 1.7f);
                    w.Of(Craft.Kind.Wood, second).Box(Vector3.up * (0.1f + s), s * 2.05f, 0.2f, s * 2.05f);
                    w.Of(Craft.Kind.Painted, Color.Lerp(walls, main, 0.35f)).Box(Vector3.up * (0.3f + s), s * 1.9f, s * 0.95f, s * 1.9f);
                    w.at *= Matrix4x4.Rotate(Quaternion.Euler(0f, 45f, 0f));
                    w.Of(Craft.Kind.Reeds, main).Round(Vector3.up * (0.3f + s * 1.95f), 4, (0f, s * 1.62f), (s * 0.22f, s * 1.4f), (s * 0.6f, s * 0.35f), (s * 0.95f, 0f));
                    w.at *= Matrix4x4.Rotate(Quaternion.Euler(0f, -45f, 0f));
                    Door(s * 0.87f);
                    for (int k = 0; k < 4; k++) foreach (float x in new[] { -0.45f, 0.45f }) Window(Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(x * s, 0.5f + s * 1.2f, s * 0.96f), k * 90f, 0.5f);
                    break;
                case 3: // A tower with a dome.
                    w.Of(Craft.Kind.Stone, stone).Round(Vector3.down * foot, 14, (0f, s * 1.05f), (foot + 0.2f, s * 0.95f), (foot + 0.25f, s * 0.86f));
                    w.Of(Craft.Kind.Painted, walls).Round(Vector3.up * 0.15f, 16, (0f, s * 0.86f), (s * 2f, s * 0.7f), (s * 2.12f, s * 0.95f), (s * 2.25f, s * 0.95f));
                    w.Of(Craft.Kind.Painted, main).Ball(Vector3.up * (0.15f + s * 2.2f), new Vector3(s * 0.86f, s * 0.95f, s * 0.86f), 18, 10);
                    w.Of(Craft.Kind.Iron, new Color(0.9f, 0.68f, 0.26f)).Round(Vector3.up * s * 3.1f, 6, (0f, 0.09f), (s * 0.5f, 0.02f));
                    Door(s * 0.85f, 0.95f);
                    for (int k = 0; k < 5; k++) Window(Quaternion.Euler(0f, k * 72f + 36f, 0f) * Vector3.forward * s * 0.74f + Vector3.up * s * 1.35f, k * 72f + 36f, 0.45f);
                    break;
                default: // The city hall: broad steps, pillars all round, two floors and a dome.
                    w.Of(Craft.Kind.Stone, stone).Round(Vector3.down * foot, 24, (0f, s * 1.6f), (foot + 0.3f, s * 1.55f));
                    w.Round(Vector3.up * 0.3f, 24, (0f, s * 1.4f), (0.3f, s * 1.38f));
                    w.Of(Craft.Kind.Painted, walls).Round(Vector3.up * 0.6f, 24, (0f, s * 0.95f), (3.4f, s * 0.95f));
                    w.Of(Craft.Kind.Wood, second);
                    for (int k = 0; k < 10; k++) w.Round(Quaternion.Euler(0f, k * 36f + 18f, 0f) * Vector3.forward * s * 1.25f + Vector3.up * 0.6f, 8, (0f, 0.26f), (0.3f, 0.2f), (3.2f, 0.17f), (3.4f, 0.28f));
                    w.Of(Craft.Kind.Reeds, main).Round(Vector3.up * 4f, 24, (0f, s * 1.5f), (0.25f, s * 1.48f), (1.5f, s * 0.85f));
                    w.Of(Craft.Kind.Painted, walls).Round(Vector3.up * 5.2f, 20, (0f, s * 0.72f), (2.2f, s * 0.7f));
                    w.Of(Craft.Kind.Painted, main).Ball(Vector3.up * 7.4f, new Vector3(s * 0.8f, s * 0.85f, s * 0.8f), 24, 12);
                    Door(s * 0.96f, 1.5f);
                    for (int k = 1; k < 10; k++) Window(Quaternion.Euler(0f, k * 36f, 0f) * Vector3.forward * s * 0.94f + Vector3.up * 2.1f, k * 36f, 0.7f);
                    for (int k = 0; k < 8; k++) Window(Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * s * 0.7f + Vector3.up * 6f, k * 45f, 0.6f);
                    break;
            }
            w.at = Matrix4x4.identity;
        }

        // ---------- Vehicles ----------

        void Drive()
        {
            var settled = cities.FindAll(c => !c.empty);
            var shapes = new Dictionary<(Way, int), Mesh>();
            for (int i = 0; i < MostVehicles; i++)
            {
                var c = settled[i % settled.Count];
                var way = (Way)(i / settled.Count % 3);
                int turn = i / settled.Count;
                var round = way == Way.Land ? OnLand(c, 33f + turn * 1.6f) : way == Way.Sea ? AtSea(world.islands[c.isle], 14f + (turn / 3 * 11f + i % settled.Count * 2.5f) % 50f, i) : InAir(c, settled[(i * 7 + 3) % settled.Count], 68f + i % 5 * 5f);
                if (!shapes.TryGetValue((way, c.owner), out var mesh)) shapes[(way, c.owner)] = mesh = Keep(Shape(way, colours[c.owner], c.owner));
                var v = new Vehicle { way = way, round = round, along = new float[round.Length + 1], speed = way == Way.Land ? 5f : way == Way.Sea ? 9f : 24f };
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
                float whole = v.along[v.round.Length], d = (v.start + clock * v.speed) % whole;
                int i = System.Array.BinarySearch(v.along, d);
                if (i < 0) i = ~i - 1;
                i = Mathf.Clamp(i, 0, v.round.Length - 1);
                float t = (d - v.along[i]) / Mathf.Max(0.01f, v.along[i + 1] - v.along[i]);
                Vector3 a = v.round[i], b = v.round[(i + 1) % v.round.Length], c = v.round[(i + 2) % v.round.Length], p = Vector3.Lerp(a, b, t);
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
            }
        }

        /// Nothing tall grows in the streets.
        public void Tidy(LandLook look, Vector3 focus)
        {
            foreach (var c in cities) if (!c.empty && (c.at - focus).sqrMagnitude < 130f * 130f) look.Keep(c.at, 30f);
        }

        public void Clear()
        {
            foreach (var m in made) if (m != null) CellAssets.Kill(m);
            made.Clear();
        }

        void OnDestroy() => Clear();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// One part of a building. Rooms stand on the ground (on: -1) or on another room; everything else belongs to a room.
    [Serializable]
    public class HousePart
    {
        public string id;
        public int on = -1;
        /// Rooms: where their middle is, and which way they are turned. Chimneys: where on the room.
        public float x, z, turn;
        /// Everything on a wall: which way it looks, and how far up it is (0 to 1).
        public float angle, up = 0.5f;
        public float size = 1f;
        public HousePartDef Def => HouseParts.Of(id);
        public bool Is(HouseSlot s) => Def.slot == s;
    }

    /// What a building is good at. 1 is as good as the usual one.
    public struct HouseNumbers
    {
        /// (work: how long it takes to build.)
        public float room, strength, beauty, work;
        public int price;
        public static readonly HouseNumbers Usual = new HouseNumbers { room = 1f, strength = 1f, beauty = 1f, work = 1f };
        public static readonly string[] BarNames = { "Room", "Strength", "Beauty", "Build time" };
        /// How much of a difference it makes to the city: less than the numbers say, so that no city is won or lost by its houses.
        public static float Counts(float x) => Mathf.Clamp(1f + (x - 1f) * 0.6f, 0.6f, 1.6f);
    }

    /// A building somebody has made up: its rooms and what is on them. All lengths are in rooms (about 1 is half as wide as a room);
    /// each kind of building has its own size.
    [Serializable]
    public class HouseDesign
    {
        public int kind;
        public string name = "";
        public Color main, second, walls;
        public List<HousePart> parts = new List<HousePart>();
        public CityKind Kind => (CityKind)kind;

        public const int Book = 6, MostRooms = 6, MostParts = 34;
        public const float Small = 0.75f, Big = 1.3f;
        /// What can be designed. (The yard, the harbour and the airfield are as their work needs them.)
        public static readonly CityKind[] Kinds = { CityKind.Home, CityKind.Workshop, CityKind.Joy, CityKind.Tower, CityKind.Hall };
        public static bool Can(CityKind k) => Array.IndexOf(Kinds, k) >= 0;

        /// How many metres one is, how far from the middle rooms may reach, and how high they may be stacked.
        public static float Unit(CityKind k) => k == CityKind.Hall ? 1.65f : k == CityKind.Workshop ? 1.25f : k == CityKind.Joy ? 1.3f : k == CityKind.Tower ? 1.05f : 1.12f;
        public static float Limit(CityKind k) => CityBuildings.Of(k).radius * 1.02f / Unit(k);
        public static float Highest(CityKind k) => k == CityKind.Tower ? 7.4f : k == CityKind.Hall ? 6.4f : 6f;
        /// How much room the usual one has.
        static float Needs(CityKind k) => k == CityKind.Hall ? 5f : k == CityKind.Workshop ? 3f : k == CityKind.Joy ? 2.6f : k == CityKind.Tower ? 1.7f : 2.1f;
        /// (What it costs doesn't depend on how it looks.)
        public static int Price(CityKind k) => CityBuildings.Of(k).price;

        // ---------- Its shape ----------

        /// The walls of a room: round or with corners, on legs or not.
        public struct Form
        {
            public bool round;
            public float x, z, high, lift, foot, top;
            /// How far out a round wall is at this height (0 to 1).
            public float Out(float up) => Mathf.Lerp(foot, top, up);
            public float Reach => round ? Mathf.Max(foot, top) : new Vector2(x, z).magnitude;
            public float Whole => lift + high;
        }

        public static Form FormOf(HousePart p)
        {
            float s = p.size;
            Form Round(float foot, float top, float high) => new Form { round = true, foot = foot * s, top = top * s, x = top * s, z = top * s, high = high * s };
            Form Square(float x, float z, float high, float lift = 0f) => new Form { x = x * s, z = z * s, high = high * s, lift = lift * s };
            switch (p.id)
            {
                case "h-round": return Round(1.18f, 1.22f, 1.85f);
                case "h-square": return Square(1.12f, 1.12f, 1.85f);
                case "h-long": return Square(1.75f, 1.08f, 1.85f);
                case "h-stilts": return Square(1.1f, 1.1f, 1.7f, 1.25f);
                case "h-tower": return Round(1.02f, 0.86f, 3f);
                case "h-eight": return Round(1.3f, 1.3f, 2f);
                default: return Round(1.5f, 1.02f, 2.05f);
            }
        }

        /// How high its floor is, and its top.
        public float Base(int i) { float y = 0f; for (int k = parts[i].on, n = 0; k >= 0 && n < 9; k = parts[k].on, n++) y += FormOf(parts[k]).Whole; return y; }
        public float Top(int i) => Base(i) + FormOf(parts[i]).Whole;
        public IEnumerable<int> Rooms => Enumerable.Range(0, parts.Count).Where(i => parts[i].Is(HouseSlot.Room));
        /// Does a room stand on it?
        public bool Covered(int i) => parts.Exists(p => p.on == i && p.Is(HouseSlot.Room));
        public int RoofOf(int room) => parts.FindIndex(p => p.on == room && p.Is(HouseSlot.Roof));
        /// The room that carries it all.
        public int Lowest(int i) { for (int n = 0; parts[i].on >= 0 && n < 9; n++) i = parts[i].on; return i; }
        /// Does it stand on that one, or on one that does?
        public bool Rests(int i, int room) { for (int n = 0; i >= 0 && n < 9; i = parts[i].on, n++) if (i == room) return true; return false; }
        /// The highest room with nothing on it.
        public int Peak { get { int best = -1; foreach (int i in Rooms) if (!Covered(i) && (best < 0 || Top(i) > Top(best) + 0.01f)) best = i; return best; } }

        /// How high a roof is over the room it is on. (One with a room on it is only a rim.)
        public float RoofHigh(int room)
        {
            int k = RoofOf(room);
            if (k < 0) return 0f;
            var f = FormOf(parts[room]);
            float w = Mathf.Min(f.x, f.z) * (Covered(room) ? 0.45f : 1f) * parts[k].size;
            switch (parts[k].id)
            {
                case "h-point": return w * 1.35f;
                case "h-saddle": return w * 1.05f;
                case "h-dome": return w * 0.95f;
                case "h-onion": return w * 1.75f;
                case "h-tent": return w * 1.5f;
                default: return 0.32f;
            }
        }

        /// The highest point of it all.
        public float High { get { float h = 0f; foreach (int i in Rooms) h = Mathf.Max(h, Top(i) + (Kind == CityKind.Tower && i == Peak ? 1.6f : RoofHigh(i))); return h; } }

        /// Where on a wall something is: its place (as seen from the middle of the floor), and which way it looks.
        public (Vector3 at, float yaw) Wall(HousePart p)
        {
            var room = parts[p.on];
            var f = FormOf(room);
            float up = Mathf.Clamp01(p.up), own = Mathf.DeltaAngle(room.turn, p.angle);
            Vector3 at;
            float yaw;
            if (f.round)
            {
                bool eight = room.id == "h-eight";
                yaw = eight ? Mathf.Round(own / 45f) * 45f : own;
                at = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * f.Out(up) * (eight ? Mathf.Cos(Mathf.PI / 8f) : 1f);
            }
            else
            {
                var d = Quaternion.Euler(0f, own, 0f) * Vector3.forward;
                bool side = Mathf.Abs(d.x) * f.z > Mathf.Abs(d.z) * f.x;
                float room_ = 0.42f * Mathf.Min(1f, p.size);
                if (side) { float k = f.x / Mathf.Abs(d.x), z = Mathf.Clamp(d.z * k, room_ - f.z, f.z - room_); (at, yaw) = (new Vector3(Mathf.Sign(d.x) * f.x, 0f, z), d.x > 0f ? 90f : -90f); }
                else { float k = f.z / Mathf.Abs(d.z), x = Mathf.Clamp(d.x * k, room_ - f.x, f.x - room_); (at, yaw) = (new Vector3(x, 0f, Mathf.Sign(d.z) * f.z), d.z > 0f ? 0f : 180f); }
            }
            at.y = f.lift + up * f.high;
            var turn = Quaternion.Euler(0f, room.turn, 0f);
            return (new Vector3(room.x, Base(p.on), room.z) + turn * at, yaw + room.turn);
        }

        /// Everything back to where it can be: rooms over the ground there is, and over the rooms they stand on.
        public void Fit()
        {
            float limit = Limit(Kind);
            foreach (int i in Rooms.OrderBy(Base).ToList())
            {
                var p = parts[i];
                var f = FormOf(p);
                p.size = Mathf.Clamp(p.size, Small, Big);
                if (p.on < 0)
                {
                    float most = Mathf.Max(0f, limit - (f.round ? f.Reach : Mathf.Max(f.x, f.z) * 1.12f));
                    var v = Vector2.ClampMagnitude(new Vector2(p.x, p.z), most);
                    (p.x, p.z) = (v.x, v.y);
                }
                else
                {
                    // (Its middle stays well over the one below, so that it doesn't fall off.)
                    var b = parts[p.on];
                    var under = FormOf(b);
                    var o = Quaternion.Euler(0f, -b.turn, 0f) * new Vector3(p.x - b.x, 0f, p.z - b.z);
                    if (under.round) o = Vector3.ClampMagnitude(o, under.top * 0.55f);
                    else o = new Vector3(Mathf.Clamp(o.x, -under.x * 0.62f, under.x * 0.62f), 0f, Mathf.Clamp(o.z, -under.z * 0.5f, under.z * 0.5f));
                    o = Quaternion.Euler(0f, b.turn, 0f) * o;
                    (p.x, p.z) = (b.x + o.x, b.z + o.z);
                }
            }
        }

        /// Moves a room, and all that stands on it goes along.
        public void Move(int i, float x, float z)
        {
            float dx = x - parts[i].x, dz = z - parts[i].z;
            foreach (int k in Rooms.ToList()) if (Rests(k, i)) { parts[k].x += dx; parts[k].z += dz; }
        }

        /// Why this can't be put on; null: it can.
        public string Full(HousePartDef d)
        {
            if (d.slot == HouseSlot.Room && Rooms.Count() >= MostRooms) return $"{MostRooms} rooms are enough for one building.";
            return parts.Count >= MostParts ? "There is no room for more on it." : null;
        }

        /// Puts it on. (A roof takes the place of the one that is there.) Gives back which one it is, or -1.
        public int Add(HousePart p)
        {
            if (p.Is(HouseSlot.Roof)) { int old = RoofOf(p.on); if (old >= 0) { parts[old] = p; return old; } }
            if (Full(p.Def) != null) return -1;
            parts.Add(p);
            Fit();
            return parts.Count - 1;
        }

        /// Takes one off: with a room goes what hangs on it, and the rooms above come down.
        public void Remove(int i)
        {
            var gone = parts[i];
            var keep = new List<HousePart>();
            var now = new int[parts.Count];
            for (int k = 0; k < parts.Count; k++)
            {
                now[k] = -1;
                if (k == i || gone.Is(HouseSlot.Room) && parts[k].on == i && !parts[k].Is(HouseSlot.Room)) continue;
                if (gone.Is(HouseSlot.Room) && parts[k].on == i) parts[k].on = gone.on;
                now[k] = keep.Count;
                keep.Add(parts[k]);
            }
            foreach (var p in keep) if (p.on >= 0) p.on = now[p.on];
            parts = keep;
            Fit();
        }

        // ---------- What it is good at ----------

        public HouseNumbers Numbers()
        {
            float room = 0f, strong = 0f, whole = 0f, pretty = 0f, add = 0f, joy = 0f, work = 0f;
            var seen = new Dictionary<string, int>();
            foreach (var p in parts)
            {
                var d = p.Def;
                seen.TryGetValue(p.id, out int same);
                seen[p.id] = same + 1;
                if (d.slot == HouseSlot.Room)
                {
                    float big = p.size * p.size;
                    room += d.room * big;
                    strong += d.strength * big;
                    pretty += d.beauty * big;
                    whole += big;
                    work += d.work * big * 2.1f / Needs(Kind);
                    continue;
                }
                room += d.room;
                add += d.strength;
                // (The third window like the others is not as pretty as the first.)
                joy += d.beauty / (1f + same * 0.35f);
                work += d.work;
            }
            if (whole <= 0f) return default;
            room /= Needs(Kind);
            return new HouseNumbers
            {
                room = room,
                strength = Mathf.Max(0.2f, strong / whole * (0.8f + 0.2f * Mathf.Min(room, 2f)) * (1f + add) * 0.95f),
                beauty = pretty / whole * 0.35f + joy * 1.05f,
                work = Mathf.Max(0.25f, work + 0.08f),
                price = Price(Kind),
            };
        }

        /// What it still needs before it can be built; null: nothing.
        public string Missing() => !Rooms.Any() ? "a room" : !parts.Exists(p => p.Is(HouseSlot.Door)) ? "a door" : null;

        public HouseDesign Clone() => JsonUtility.FromJson<HouseDesign>(JsonUtility.ToJson(this));

        // ---------- Finished ones ----------

        static readonly string[] Names = { "Snug", "Nook", "Perch", "Burrow", "Lookabout", "Hollow", "Teapot", "Pepperpot", "Old Hat", "Crooked", "Sunny", "Whistle", "Barnacle", "Mushroom", "Gable", "Lantern", "Acorn", "Beehive" };
        public static string Name(System.Random dice) => Names[dice.Next(Names.Length)];

        public static HouseDesign Empty(CityKind k, Color colour)
        {
            var c = CityBuildings.Colours.Of(colour);
            return new HouseDesign { kind = (int)k, main = c.main, second = c.second, walls = c.walls };
        }

        int R(string id, float x, float z, int on = -1, float size = 1f, float turn = 0f) { parts.Add(new HousePart { id = "h-" + id, x = x, z = z, on = on, size = size, turn = turn }); return parts.Count - 1; }
        void A(string id, int on, float angle = 0f, float up = 0.5f, float size = 1f, float x = 0f, float z = 0f) => parts.Add(new HousePart { id = "h-" + id, on = on, angle = angle, up = up, size = size, x = x, z = z });

        /// What a page of the book begins with: one plain room, and nothing on it.
        public static HouseDesign Plain(CityKind k, Color colour)
        {
            var d = Empty(k, colour);
            d.name = k == CityKind.Workshop ? "Clatter" : k == CityKind.Joy ? "Merry" : k == CityKind.Tower ? "Watchful" : k == CityKind.Hall ? "Proud" : "Snug";
            d.R(k == CityKind.Tower ? "tower" : k == CityKind.Joy ? "round" : k == CityKind.Home ? "square" : "long", 0f, 0f, size: k == CityKind.Hall ? 1.3f : 1.1f);
            d.Fit();
            return d;
        }

        /// A good one of each kind, finished.
        public static HouseDesign Starter(CityKind k, Color colour)
        {
            var d = Empty(k, colour);
            int a, b, c;
            switch (k)
            {
                case CityKind.Workshop:
                    d.name = "Clatter";
                    a = d.R("long", 0f, 0.35f, turn: 0f);
                    b = d.R("square", -0.75f, -1.1f, size: 0.95f);
                    c = d.R("square", -0.7f, 0.3f, a, 0.78f);
                    d.A("saddle", a); d.A("terrace", b); d.A("point", c);
                    d.A("shade", a, 22f, 0f); d.A("chimney", b, x: -0.3f, z: -0.3f, size: 1.25f);
                    d.A("window", a, -38f, 0.3f); d.A("window", a, 75f, 0.3f); d.A("flowers", c, 0f, 0.28f); d.A("window", c, 90f, 0.28f); d.A("window", b, 180f, 0.3f);
                    d.A("lamp", a, 48f, 0.62f); d.A("pennant", c);
                    break;
                case CityKind.Joy:
                    d.name = "Merry";
                    a = d.R("round", 0f, -0.6f, size: 1.25f);
                    b = d.R("stilts", 1.5f, 0.55f, size: 0.8f);
                    c = d.R("round", 0f, -0.6f, a, 0.78f);
                    d.A("point", a); d.A("point", c); d.A("saddle", b);
                    d.A("shade", a, 0f, 0f); d.A("steps", a, 0f, 0f); d.A("balcony", c, 0f, 0.05f);
                    d.A("flowers", a, -48f, 0.3f); d.A("flowers", a, -100f, 0.3f); d.A("window", b, 0f, 0.3f); d.A("flowers", b, 90f, 0.3f); d.A("window", c, 75f, 0.35f); d.A("window", c, -75f, 0.35f);
                    d.A("banner", a, 38f, 0.8f); d.A("pennant", c); d.A("lamp", a, 20f, 0.6f);
                    break;
                case CityKind.Tower:
                    d.name = "Watchful";
                    a = d.R("square", 0f, 0f, size: 1.05f);
                    b = d.R("tower", 0f, 0f, a, 0.95f);
                    d.A("saddle", a); d.A("door", a, 0f, 0f); d.A("steps", a, 0f, 0f);
                    d.A("window", a, 90f, 0.35f); d.A("window", a, -90f, 0.35f); d.A("window", b, 0f, 0.55f, 0.85f); d.A("window", b, 180f, 0.55f, 0.85f);
                    d.A("banner", b, 90f, 0.86f); d.A("banner", b, -90f, 0.86f);
                    break;
                case CityKind.Hall:
                    d.name = "Proud";
                    a = d.R("long", 0f, 0.35f, size: 1.3f);
                    b = d.R("square", 0f, 0.3f, a, 1.1f);
                    c = d.R("round", 0f, 0.3f, b, 0.8f);
                    int l = d.R("tower", -2.05f, -0.3f, size: 0.9f), r = d.R("tower", 2.05f, -0.3f, size: 0.9f);
                    d.A("saddle", a); d.A("point", b); d.A("point", c); d.A("point", l); d.A("point", r);
                    d.A("shade", a, 0f, 0f, 1.25f); d.A("steps", a, 0f, 0f, 1.3f); d.A("balcony", b, 0f, 0.05f, 1.1f);
                    foreach (float s in new[] { -1f, 1f }) { d.A("flowers", a, s * 36f, 0.3f); d.A("window", b, s * 90f, 0.35f); d.A("banner", a, s * 20f, 0.85f); }
                    d.A("window", l, 0f, 0.6f); d.A("window", r, 0f, 0.6f); d.A("window", c, 0f, 0.3f); d.A("pennant", c); d.A("lamp", a, 13f, 0.55f); d.A("lamp", a, -13f, 0.55f);
                    break;
                default:
                    d.name = "Snug";
                    a = d.R("round", -0.35f, 0f, size: 1.1f);
                    b = d.R("square", 0.95f, -0.45f, size: 0.8f);
                    c = d.R("round", -0.35f, 0f, a, 0.76f);
                    d.A("point", a); d.A("saddle", b); d.A("point", c);
                    d.A("door", a, 0f, 0f); d.A("flowers", a, -52f, 0.3f); d.A("window", a, 180f, 0.3f); d.A("flowers", b, 0f, 0.3f); d.A("window", b, 90f, 0.3f); d.A("window", c, 0f, 0.35f); d.A("window", c, 180f, 0.35f);
                    d.A("chimney", b, x: 0.2f, z: -0.4f); d.A("lamp", a, 27f, 0.6f);
                    break;
            }
            d.Fit();
            return d;
        }

        /// One out of any parts, that looks as if somebody had thought about it.
        public static HouseDesign Surprise(CityKind k, System.Random dice, Func<HousePartDef, bool> have, Color colour)
        {
            var d = Empty(k, colour);
            float F(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            string Any(HouseSlot s) { var all = HouseParts.All.Where(p => p.slot == s && have(p)).ToList(); return all[dice.Next(all.Count)].id.Substring(2); }
            bool Fits(HousePart p, int on) => (on < 0 ? 0f : d.Top(on)) + FormOf(p).Whole <= Highest(k);
            float limit = Limit(k);
            int ground = k == CityKind.Tower ? 1 : k == CityKind.Hall ? dice.Next(2, 4) : dice.Next(1, 3);
            float turn = F(0f, 360f);
            for (int i = 0; i < ground; i++)
            {
                float far = ground == 1 ? 0f : limit * 0.45f;
                d.R(Any(HouseSlot.Room), Mathf.Sin((turn + i * 360f / ground) * Mathf.Deg2Rad) * far, Mathf.Cos((turn + i * 360f / ground) * Mathf.Deg2Rad) * far, -1, F(0.85f, k == CityKind.Home ? 1.1f : 1.25f));
            }
            int more = k == CityKind.Tower ? dice.Next(1, 3) : k == CityKind.Hall ? dice.Next(1, 4) : dice.Next(0, 3);
            for (int i = 0; i < more && d.Rooms.Count() < MostRooms; i++)
            {
                var open = d.Rooms.Where(r => !d.Covered(r)).ToList();
                int on = k == CityKind.Tower ? d.Peak : open[dice.Next(open.Count)];
                var p = new HousePart { id = "h-" + Any(HouseSlot.Room), on = on, x = d.parts[on].x, z = d.parts[on].z, size = Mathf.Max(Small, d.parts[on].size * F(0.74f, 0.95f)) };
                if (Fits(p, on)) d.parts.Add(p);
            }
            d.Fit();
            string roof = Any(HouseSlot.Roof), second = Any(HouseSlot.Roof), window = Any(HouseSlot.Window);
            var rooms = d.Rooms.ToList();
            foreach (int r in rooms) d.A(d.Covered(r) ? roof : dice.Next(3) == 0 ? second : roof, r);
            // The door is in the room that is nearest to the street.
            int front = rooms.Where(r => d.parts[r].on < 0).OrderByDescending(r => d.parts[r].z + FormOf(d.parts[r]).z).First();
            d.A(Any(HouseSlot.Door), front, 0f, 0f);
            if (dice.Next(2) == 0) d.A("steps", front, 0f, 0f);
            if (dice.Next(2) == 0) d.A("lamp", front, 26f, 0.6f);
            foreach (int r in rooms)
            {
                int many = dice.Next(2, 5);
                float up = F(0.26f, 0.4f);
                for (int i = 0; i < many; i++)
                {
                    float angle = (r == front ? 180f / many + i * 360f / many + 22f : i * 360f / many) + d.parts[r].turn;
                    if (r == front && Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 34f) continue;
                    if (d.parts.Count < MostParts - 5) d.A(window, r, angle, up);
                }
            }
            int peak = d.Peak;
            if (k != CityKind.Tower && dice.Next(3) > 0) d.A(Any(HouseSlot.Flag) is var flag && flag == "banner" ? "pennant" : flag, peak);
            if (k == CityKind.Home || k == CityKind.Workshop || dice.Next(3) == 0) { int r = rooms[dice.Next(rooms.Count)]; if (!d.Covered(r) && !(k == CityKind.Tower && r == peak)) d.A("chimney", r, x: F(-0.5f, 0.5f), z: F(-0.6f, -0.2f)); }
            if (rooms.Count > 1 && d.parts[peak].on >= 0 && dice.Next(2) == 0) d.A("balcony", peak, 0f, 0.05f);
            d.A("banner", front, dice.Next(2) == 0 ? 42f : -42f, 0.85f);
            d.name = Name(dice);
            return d;
        }
    }

    /// The book of one kind of building: your own pages, and which one is built from now on (0: the usual look, 1: the first page).
    [Serializable]
    public class HouseBook
    {
        public int kind, chosen;
        public List<HouseDesign> pages = new List<HouseDesign>();
        public HouseDesign Chosen => chosen > 0 && chosen <= pages.Count && pages[chosen - 1].Missing() == null ? pages[chosen - 1] : null;
    }
}

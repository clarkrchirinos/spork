using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// (Saved by number: only ever add new ones at the end.)
    public enum CityKind { Hall, Home, Workshop, Joy, Yard, Harbour, Airfield, Tower, Hut }

    /// What can stand in a city: what each is for, what it costs, how many there can be, and what it looks like in the colours of
    /// the city. The front of each looks along z, to its street.
    public static partial class CityBuildings
    {
        public class Info
        {
            public string name, does;
            public int price, most;
            /// How much room it takes, how high it is, and how long it takes to build.
            public float radius, high, time;
        }

        static readonly Info[] all =
        {
            new Info { name = "City hall", does = "The heart of the city. Design one of your own, and it is built in the place of the old one.", price = 1000, most = 1, radius = 5.6f, high = 11f, time = 24f },
            new Info { name = "Home", does = "People live here in peace and quiet, and are happier for it. Every vehicle needs a crew from a home, too.", price = 250, most = 12, radius = 2.7f, high = 5f, time = 14f },
            new Info { name = "Workshop", does = "Makes 500 shells a second: more if your people are happy, less if they are gloomy. Nobody likes one right next door.", price = 500, most = 6, radius = 3.6f, high = 6f, time = 20f },
            new Info { name = "Joy place", does = "A garden, a bath, a long table or a playground. People are happy here.", price = 250, most = 4, radius = 4.2f, high = 4f, time = 16f },
            new Info { name = "Vehicle yard", does = "Builds and mends land vehicles. Press Vehicles at the bottom once it stands.", price = 1000, most = 1, radius = 5f, high = 6f, time = 24f },
            new Info { name = "Harbor", does = "Builds and mends boats, and boats carry your vehicles to other islands. It belongs on the shore.", price = 1000, most = 1, radius = 4.6f, high = 6f, time = 24f },
            new Info { name = "Airfield", does = "Builds and mends aircraft, that fly over sea and mountains. It needs a lot of level ground.", price = 1000, most = 1, radius = 7.4f, high = 8f, time = 26f },
            new Info { name = "Tower", does = "Shoots at whoever attacks you.", price = 500, most = 6, radius = 2.3f, high = 9f, time = 16f },
            new Info { name = "Old hut", does = "From when you were a village.", most = 3, radius = 3.3f, high = 4f },
        };
        public static Info Of(CityKind k) => all[(int)k];
        /// What you can build, in the order it is shown.
        public static readonly CityKind[] Shown = { CityKind.Home, CityKind.Workshop, CityKind.Joy, CityKind.Yard, CityKind.Harbour, CityKind.Airfield, CityKind.Tower };
        /// Buildings reach this far down, so that they stand on a slope.
        public const float Foot = 4.4f;
        /// How many looks there are of those that aren't all the same.
        public static int Looks(CityKind k) => k == CityKind.Home ? 3 : k == CityKind.Joy ? 4 : 1;

        /// The colours of a city: its own, a darker one, and its walls.
        public struct Colours
        {
            public Color main, second, walls;
            /// One that goes well with the main one and stands out from it: doors, shutters, awnings.
            public Color accent;
            public static Colours Of(Color main, float much = 0.07f, float bright = 0.95f) => new Colours
            {
                main = main, second = Color.Lerp(main, new Color(0.45f, 0.3f, 0.2f), 0.45f), walls = Color.Lerp(new Color(0.93f, 0.86f, 0.72f), main, much) * bright, accent = Against(main)
            };
            public static Color Against(Color c)
            {
                Color.RGBToHSV(c, out float h, out float s, out _);
                // (A city without a colour of its own gets a warm red.)
                return s < 0.12f ? new Color(0.85f, 0.42f, 0.3f) : Color.HSVToRGB(Mathf.Repeat(h + 0.5f, 1f), 0.62f, 0.92f);
            }
        }

        static readonly Color Lit = new Color(1f, 0.8f, 0.42f), Brick = new Color(0.62f, 0.4f, 0.32f), Bloom = new Color(1f, 0.5f, 0.55f), Cream = new Color(0.97f, 0.92f, 0.8f), Stone = new Color(0.55f, 0.5f, 0.47f), Door_ = new Color(0.4f, 0.24f, 0.14f), Wood = new Color(0.52f, 0.34f, 0.21f), Pale = new Color(0.72f, 0.53f, 0.34f),
            Brass = new Color(0.9f, 0.68f, 0.26f), Leaf = new Color(0.33f, 0.52f, 0.2f), Water = new Color(0.25f, 0.62f, 0.68f), Earth = new Color(0.3f, 0.2f, 0.16f), Sand = new Color(0.9f, 0.77f, 0.55f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// When a window at this place goes on in the evening (see Works.late).
        public static float Late(Works w, Vector3 p)
        {
            p = w.at.MultiplyPoint3x4(p);
            float h = Mathf.Repeat(Mathf.Sin(Mathf.Round(p.x * 8f) * 12.9898f + Mathf.Round(p.y * 8f) * 37.719f + Mathf.Round(p.z * 8f) * 78.233f) * 4375.85f, 1f);
            return 0.01f + h * 0.485f;
        }

        public static void Window(Works w, Vector3 p, float yaw, float size = 0.55f)
        {
            w.Of(Craft.Kind.Wood, Door_).Box(p + Quaternion.Euler(0f, yaw, 0f) * Vector3.back * 0.03f + Vector3.down * 0.07f, size + 0.16f, size * 1.25f + 0.14f, 0.12f, yaw);
            w.late = Late(w, p);
            w.Of(Craft.Kind.Painted, Lit, true).Box(p, size, size * 1.25f, 0.12f, yaw);
            w.late = 0f;
        }

        static void Door(Works w, float z, float size = 1f)
        {
            w.Of(Craft.Kind.Wood, Door_).Box(V(0f, 0f, z), 0.95f * size, 1.75f * size, 0.16f);
            w.Of(Craft.Kind.Stone, Stone).Box(V(0f, -0.15f, z + 0.35f), 1.3f * size, 0.18f, 0.6f);
        }

        /// A post that leans or lies: from here to there.
        static void Beam(Works w, Vector3 a, Vector3 b, float thick, int sides = 7)
        {
            var was = w.at;
            w.at = was * Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
            w.Round(Vector3.zero, sides, (0f, thick), ((b - a).magnitude, thick));
            w.at = was;
        }

        /// A wheel standing up, its axle along z.
        static void Wheel(Works w, Vector3 at, float r, float thick, Color rim)
        {
            var was = w.at;
            w.at = was * Matrix4x4.TRS(at, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            w.Of(Craft.Kind.Wood, rim);
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                Vector3 p = V(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, q = V(Mathf.Cos(b), 0f, Mathf.Sin(b)) * r;
                Beam(w, p, q, thick, 5);
                if (i % 2 == 0) Beam(w, Vector3.zero, p, thick * 0.6f, 5);
            }
            w.Of(Craft.Kind.Iron, Brass).Round(Vector3.down * 0.3f, 8, (0f, 0f), (0f, r * 0.2f), (0.6f, r * 0.2f), (0.6f, 0f));
            w.at = was;
        }

        /// A little round tree in a tub, or a bush.
        static void Tree(Works w, Vector3 at, float s, Color leaf)
        {
            w.Of(Craft.Kind.Wood, Wood).Round(at, 6, (0f, 0.14f * s), (1.1f * s, 0.09f * s));
            w.Of(Works.Leaves, leaf).Ball(at + Vector3.up * 1.7f * s, V(0.85f, 0.95f, 0.85f) * s, 10, 7);
        }

        /// A lantern on a post.
        public static void Lantern(Works w, Vector3 at, float high, Color post)
        {
            w.Of(Craft.Kind.Wood, post).Round(at, 6, (0f, 0.1f), (high, 0.07f));
            w.Of(Craft.Kind.Painted, Lit, true).Round(at + Vector3.up * high, 8, (0f, 0.13f), (0.12f, 0.2f), (0.36f, 0.2f), (0.44f, 0.12f));
            w.Of(Craft.Kind.Iron, Brass).Round(at + Vector3.up * (high + 0.42f), 8, (0f, 0.27f), (0.2f, 0f));
        }

        /// Where smoke comes out, seen from the middle of the building.
        public static Vector3 Chimney(CityKind kind, int look)
        {
            if (kind == CityKind.Workshop) return V(-1.6f, 6.1f, -1.7f);
            float s = Size(look);
            return look % 3 == 0 ? V(-s * 0.6f, s * 2.35f, -s * 0.34f) : look % 3 == 1 ? V(s * 0.45f, s * 2.4f, -s * 0.7f) : V(-s * 0.55f, s * 2.9f, -s * 0.5f);
        }
        static float Size(int look) => 1.75f + look / 3 % 3 * 0.12f;

        /// The whole of it. look: which of its looks.
        public static Works Model(CityKind kind, int look, Colours c)
        {
            var w = new Works();
            switch (kind)
            {
                case CityKind.Hall: House(w, 4, 3.4f, Foot, c, true); break;
                case CityKind.Home:
                    // (Not every roof has quite the same colour, but one sees whose city it is.)
                    c.main = Shade(c.main, look);
                    House(w, look % 3, Size(look), Foot, c, true);
                    break;
                case CityKind.Workshop: Workshop(w, c); break;
                case CityKind.Joy: Joy(w, look % 4, c); break;
                case CityKind.Yard: Yard(w, c); break;
                case CityKind.Harbour: Harbour(w, c); break;
                case CityKind.Airfield: Airfield(w, c); break;
                case CityKind.Tower: Tower(w, c); break;
            }
            return w;
        }

        static Color Shade(Color c, int look) => look % 4 == 1 ? Color.Lerp(c, new Color(0.16f, 0.2f, 0.42f), 0.3f) : look % 4 == 2 ? Color.Lerp(c, Cream, 0.3f) : look % 4 == 3 ? Color.Lerp(c, new Color(0.75f, 0.42f, 0.3f), 0.3f) : c;

        static void Workshop(Works w, Colours c)
        {
            w.Of(Craft.Kind.Stone, Stone).Box(Vector3.down * Foot, 5.4f, Foot + 0.12f, 5f);
            // A long hall whose roof is like the teeth of a saw, with light from the side.
            w.Of(Craft.Kind.Painted, c.walls).Box(V(0f, 0.1f, 0f), 4.8f, 2.4f, 4.4f);
            w.Of(Craft.Kind.Wood, c.second);
            foreach (float x in new[] { -2.4f, 2.4f }) foreach (float z in new[] { -2.2f, 0f, 2.2f }) w.Box(V(x, 0.1f, z), 0.28f, 2.45f, 0.28f);
            for (int i = 0; i < 3; i++)
            {
                float z0 = -2.35f + i * 1.57f, z1 = z0 + 1.57f, low = 2.5f, high = 3.8f;
                var inside = V(0f, 2.7f, (z0 + z1) * 0.5f);
                // (The slopes look to the street, the windows away from it.)
                w.Of(Works.Tiles, c.main).Flat(inside, V(-2.7f, low, z1), V(2.7f, low, z1), V(2.7f, high, z0), V(-2.7f, high, z0));
                w.Of(Craft.Kind.Painted, c.walls).Flat(inside, V(-2.7f, low, z0), V(-2.7f, low, z1), V(-2.7f, high, z0));
                w.Flat(inside, V(2.7f, low, z0), V(2.7f, low, z1), V(2.7f, high, z0));
                w.Of(Craft.Kind.Painted, Lit, true).Flat(inside, V(-2.5f, low + 0.2f, z0 - 0.02f), V(2.5f, low + 0.2f, z0 - 0.02f), V(2.5f, high - 0.15f, z0 - 0.02f), V(-2.5f, high - 0.15f, z0 - 0.02f));
                w.Of(Craft.Kind.Wood, c.second).Flat(inside, V(-2.7f, low, z0), V(2.7f, low, z0), V(2.7f, high, z0), V(-2.7f, high, z0));
            }
            // The chimney, and the wheel that drives it all.
            w.Of(Craft.Kind.Stone, new Color(0.62f, 0.4f, 0.32f)).Round(V(-1.6f, 0f, -1.7f), 10, (0f, 0.7f), (4.6f, 0.45f), (5.6f, 0.42f), (5.7f, 0.58f), (6f, 0.58f), (6.05f, 0.36f));
            var was = w.at;
            w.at = was * Matrix4x4.TRS(V(2.85f, 1.5f, 0.2f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            Wheel(w, Vector3.zero, 1.35f, 0.11f, Wood);
            w.at = was;
            w.Of(Craft.Kind.Wood, Door_).Box(V(0f, 0.1f, 2.18f), 2f, 2f, 0.16f);
            w.Of(Craft.Kind.Iron, Brass).Box(V(0f, 1.1f, 2.28f), 1.9f, 0.1f, 0.08f);
            foreach (float x in new[] { -1.75f, 1.75f }) Window(w, V(x, 1.1f, 2.2f), 0f);
            // (A brass cap on the chimney, a pipe down the wall, timbers, and a sign with a wheel over the door.)
            w.Of(Craft.Kind.Iron, Brass).Round(V(-1.6f, 5.2f, -1.7f), 10, (0f, 0.47f), (0.22f, 0.47f));
            w.Of(Craft.Kind.Iron, new Color(0.7f, 0.45f, 0.3f));
            Beam(w, V(-2.62f, 0.2f, 0.9f), V(-2.62f, 2.9f, 0.9f), 0.12f);
            Beam(w, V(-2.62f, 2.9f, 0.9f), V(-2.62f, 2.9f, -1.6f), 0.12f);
            w.Of(Craft.Kind.Wood, c.second).Box(V(0f, 2.42f, 2.26f), 5.1f, 0.2f, 0.16f);
            Wheel(w, V(0f, 2.95f, 2.42f), 0.42f, 0.06f, c.accent);
            Awning(w, V(0f, 2.4f, 2.32f), 2.6f, 0.9f, 0.35f, c.accent, Cream, 8);
            foreach (float s in new[] { -1f, 1f }) DoorLamp(w, V(s * 1.2f, 1.4f, 2.2f));
            // What it makes, in crates by the door.
            w.Of(Craft.Kind.Wood, Pale).Box(V(-2f, 0f, 3.1f), 0.75f, 0.7f, 0.75f, 12f);
            w.Box(V(-1.95f, 0.7f, 3.05f), 0.6f, 0.55f, 0.6f, 40f);
            w.Of(Craft.Kind.Wood, c.second).Round(V(2f, 0f, 3f), 10, (0f, 0.32f), (0.4f, 0.4f), (0.8f, 0.32f));
        }

        static void Joy(Works w, int look, Colours c)
        {
            w.Of(Craft.Kind.Stone, Color.Lerp(Stone, Sand, 0.35f)).Round(Vector3.down * Foot, 26, (0f, 4.15f), (Foot + 0.08f, 4.05f));
            w.Of(Works.Cobbles, Color.Lerp(Stone, Sand, 0.6f)).Round(Vector3.zero, 26, (0f, 4f), (0.16f, 3.95f));
            foreach (float x in new[] { -1.1f, 1.1f }) Lantern(w, V(x, 0.1f, 3.7f), 1.9f, c.second);
            switch (look)
            {
                case 0: // A garden: beds of flowers round a little well, trees, and a bower to sit in.
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i * 60f + 30f) * Mathf.Deg2Rad;
                        var p = V(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 2.3f;
                        w.Of(Craft.Kind.Stone, Earth).Ball(p + Vector3.up * 0.14f, V(0.85f, 0.24f, 0.85f), 12, 6);
                        var bloom = i % 3 == 0 ? c.main : i % 3 == 1 ? new Color(1f, 0.86f, 0.4f) : new Color(0.95f, 0.62f, 0.75f);
                        w.Of(Works.Leaves, Leaf);
                        for (int k = 0; k < 7; k++) { float b = k * 0.9f; w.Ball(p + V(Mathf.Cos(b), 0f, Mathf.Sin(b)) * (k == 0 ? 0f : 0.5f) + Vector3.up * 0.38f, V(0.2f, 0.24f, 0.2f), 6, 4); }
                        w.Of(Craft.Kind.Painted, bloom);
                        for (int k = 0; k < 7; k++) { float b = k * 0.9f; w.Ball(p + V(Mathf.Cos(b), 0f, Mathf.Sin(b)) * (k == 0 ? 0f : 0.5f) + Vector3.up * 0.62f, V(0.15f, 0.11f, 0.15f), 7, 4); }
                    }
                    w.Of(Craft.Kind.Stone, Stone).Round(Vector3.up * 0.1f, 16, (0f, 0.95f), (0.5f, 0.9f), (0.55f, 0.72f), (0.35f, 0.7f));
                    w.Of(Craft.Kind.Painted, Water).Round(Vector3.up * 0.4f, 16, (0f, 0.72f), (0.02f, 0.72f));
                    Tree(w, V(-3.1f, 0.1f, -1.3f), 1.15f, Leaf);
                    Tree(w, V(3.1f, 0.1f, -1.3f), 1f, Color.Lerp(Leaf, c.main, 0.25f));
                    w.Of(Craft.Kind.Wood, c.second);
                    foreach (float x in new[] { -0.9f, 0.9f }) foreach (float z in new[] { -3.5f, -2.6f }) w.Round(V(x, 0.1f, z), 6, (0f, 0.09f), (2f, 0.08f));
                    Saddle(w, V(0f, 2.1f, -3.05f), 2.4f, 0.8f, 1.5f, c.main, c.walls, c.second);
                    w.Of(Craft.Kind.Wood, Pale).Box(V(0f, 0.45f, -3.2f), 1.6f, 0.1f, 0.5f);
                    break;
                case 1: // A bath: a round pool with steps, pillars and a roof that is open in the middle.
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, Color.white, 0.3f)).Round(Vector3.up * 0.1f, 24, (0f, 2.9f), (0.25f, 2.85f), (0.27f, 2.4f), (0.02f, 2.2f));
                    w.Of(Craft.Kind.Painted, Water).Round(Vector3.up * 0.2f, 24, (0f, 2.42f), (0.03f, 2.42f));
                    w.Of(Craft.Kind.Painted, c.walls);
                    for (int i = 0; i < 8; i++) { float a = (i * 45f + 22.5f) * Mathf.Deg2Rad; w.Round(V(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 3.2f + Vector3.up * 0.1f, 9, (0f, 0.28f), (0.2f, 0.19f), (2.5f, 0.16f), (2.7f, 0.27f)); }
                    w.Of(Works.Tiles, c.main).Round(Vector3.up * 2.8f, 26, (0f, 3.75f), (0.2f, 3.7f), (0.95f, 1.5f), (0.8f, 1.4f), (0.05f, 3.4f));
                    w.Of(Craft.Kind.Iron, Brass).Round(Vector3.up * 0.2f, 12, (0f, 0.4f), (0.7f, 0.18f), (0.9f, 0.5f), (0.95f, 0.45f));
                    break;
                case 2: // A long table with benches, under strings of lanterns.
                    w.Of(Craft.Kind.Wood, Wood);
                    foreach (float x in new[] { -2f, 0f, 2f }) w.Box(V(x, 0.1f, 0f), 0.16f, 0.75f, 0.9f);
                    w.Of(Craft.Kind.Wood, Pale).Box(V(0f, 0.85f, 0f), 5f, 0.13f, 1.3f);
                    foreach (float z in new[] { -1.25f, 1.25f }) { w.Of(Craft.Kind.Wood, Wood).Box(V(0f, 0.1f, z), 4.4f, 0.4f, 0.14f); w.Of(Craft.Kind.Cloth, c.main).Box(V(0f, 0.5f, z), 4.8f, 0.1f, 0.5f); }
                    w.Of(Craft.Kind.Painted, c.walls);
                    for (int i = 0; i < 6; i++) foreach (float z in new[] { -0.38f, 0.38f }) w.Round(V(-2.1f + i * 0.84f, 0.98f, z), 9, (0f, 0.12f), (0.07f, 0.21f), (0.08f, 0.16f));
                    w.Of(Craft.Kind.Painted, new Color(0.86f, 0.36f, 0.24f));
                    for (int i = 0; i < 5; i++) w.Ball(V(-1.8f + i * 0.9f, 1.1f, 0.06f * (i % 2 * 2 - 1)), V(0.19f, 0.17f, 0.19f), 8, 6);
                    w.Of(Craft.Kind.Wood, c.second);
                    foreach (float x in new[] { -3f, 3f }) foreach (float z in new[] { -2.1f, 2.1f }) w.Round(V(x, 0.1f, z), 7, (0f, 0.12f), (3.1f, 0.08f));
                    foreach (float z in new[] { -2.1f, 2.1f })
                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 On(float t) => V(-3f + 6f * t, 3.1f - 0.9f * 4f * t * (1f - t), z);
                            w.Of(Craft.Kind.Wood, Wood);
                            Beam(w, On(i / 8f), On((i + 1) / 8f), 0.03f, 4);
                            if (i > 0) w.Of(Craft.Kind.Painted, i % 2 == 0 ? Lit : Color.Lerp(Lit, c.main, 0.5f), true).Ball(On(i / 8f) + Vector3.down * 0.2f, V(0.17f, 0.2f, 0.17f), 8, 6);
                        }
                    break;
                default: // A playground: a slide from a little tower, a swing and a seesaw.
                    w.Of(Craft.Kind.Stone, Sand).Round(Vector3.up * 0.1f, 22, (0f, 3.5f), (0.08f, 3.4f));
                    w.Of(Craft.Kind.Wood, Wood);
                    foreach (float x in new[] { -2.6f, -1.4f }) foreach (float z in new[] { -2f, -0.8f }) w.Round(V(x, 0.1f, z), 6, (0f, 0.11f), (2.9f, 0.09f));
                    w.Of(Craft.Kind.Wood, Pale).Box(V(-2f, 1.55f, -1.4f), 1.5f, 0.12f, 1.5f);
                    w.Of(Works.Tiles, c.main).Round(V(-2f, 2.95f, -1.4f), 8, (0f, 1.25f), (1.1f, 0f));
                    w.Of(Craft.Kind.Painted, new Color(1f, 0.8f, 0.3f)).Flat(V(-2f, -3f, 0f), V(-2.4f, 1.65f, -0.65f), V(-1.6f, 1.65f, -0.65f), V(-1.6f, 0.75f, 0.6f), V(-2.4f, 0.75f, 0.6f));
                    w.Flat(V(-2f, -3f, 0f), V(-2.4f, 0.75f, 0.6f), V(-1.6f, 0.75f, 0.6f), V(-1.6f, 0.3f, 1.9f), V(-2.4f, 0.3f, 1.9f));
                    w.Of(Craft.Kind.Painted, c.second);
                    foreach (float x in new[] { -2.42f, -1.58f }) { Beam(w, V(x, 1.72f, -0.65f), V(x, 0.85f, 0.6f), 0.07f, 5); Beam(w, V(x, 0.85f, 0.6f), V(x, 0.38f, 1.9f), 0.07f, 5); }
                    w.Of(Craft.Kind.Wood, c.second);
                    foreach (float x in new[] { 0.2f, 2.8f }) { Beam(w, V(x, 0.1f, -2.3f), V(x, 2.6f, -1.6f), 0.09f); Beam(w, V(x, 0.1f, -0.9f), V(x, 2.6f, -1.6f), 0.09f); }
                    Beam(w, V(0f, 2.6f, -1.6f), V(3f, 2.6f, -1.6f), 0.1f);
                    foreach (float x in new[] { 0.9f, 2.1f })
                    {
                        w.Of(Craft.Kind.Wood, Pale);
                        Beam(w, V(x - 0.25f, 0.8f, -1.6f), V(x - 0.25f, 2.6f, -1.6f), 0.03f, 4);
                        Beam(w, V(x + 0.25f, 0.8f, -1.6f), V(x + 0.25f, 2.6f, -1.6f), 0.03f, 4);
                        w.Of(Craft.Kind.Painted, c.main).Box(V(x, 0.72f, -1.6f), 0.65f, 0.09f, 0.32f);
                    }
                    w.Of(Craft.Kind.Wood, Wood).Round(V(1.5f, 0.1f, 1.1f), 8, (0f, 0.35f), (0.55f, 0.16f));
                    w.Of(Craft.Kind.Painted, c.main);
                    Beam(w, V(0.1f, 0.35f, 1.1f), V(2.9f, 0.98f, 1.1f), 0.12f, 6);
                    break;
            }
        }

        static void Yard(Works w, Colours c)
        {
            w.Of(Craft.Kind.Stone, Stone).Box(V(0f, -Foot, 0f), 8f, Foot + 0.08f, 7.4f);
            w.Of(Works.Cobbles, Color.Lerp(Stone, Sand, 0.4f)).Box(V(0f, 0f, 0f), 7.8f, 0.12f, 7.2f);
            // A high shed that is open in front, and a crane beside it.
            w.Of(Craft.Kind.Painted, c.walls).Box(V(-0.7f, 0.1f, -3f), 6f, 3.2f, 0.3f);
            foreach (float x in new[] { -3.6f, 2.2f }) w.Box(V(x, 0.1f, -0.9f), 0.3f, 3.2f, 4.4f);
            w.Of(Craft.Kind.Wood, c.second);
            foreach (float x in new[] { -3.6f, -0.7f, 2.2f }) w.Box(V(x, 0.1f, 1.35f), 0.34f, 3.4f, 0.34f);
            w.Box(V(-0.7f, 3.2f, 1.35f), 6.4f, 0.34f, 0.4f);
            Saddle(w, V(-0.7f, 3.4f, -0.8f), 7f, 1.9f, 5.2f, c.main, c.walls, c.second);
            Window(w, V(-0.7f, 3.75f, 1.62f), 0f, 0.7f);
            w.Of(Craft.Kind.Painted, Lit, true).Box(V(-0.7f, 2.4f, -2.8f), 3.4f, 0.35f, 0.1f);
            // What they work at: wheels, planks and an anvil.
            Wheel(w, V(-2.3f, 0.95f, -2.4f), 0.8f, 0.1f, Wood);
            Wheel(w, V(0.6f, 0.75f, 1.75f), 0.62f, 0.09f, Wood);
            w.Of(Craft.Kind.Wood, Pale);
            for (int i = 0; i < 4; i++) w.Box(V(-1.2f, 0.1f + i * 0.14f, -0.9f), 0.9f - i * 0.12f, 0.12f, 2.6f, i * 3f);
            w.Of(Craft.Kind.Iron, new Color(0.45f, 0.45f, 0.5f)).Box(V(1f, 0.1f, -0.4f), 0.4f, 0.5f, 0.4f);
            w.Box(V(1f, 0.6f, -0.4f), 0.95f, 0.26f, 0.42f);
            w.Of(Craft.Kind.Wood, Wood);
            Beam(w, V(3.4f, 0.1f, 1.6f), V(3.4f, 5.2f, 1.6f), 0.17f);
            Beam(w, V(3.4f, 4.9f, 1.6f), V(0.8f, 5.7f, 3f), 0.12f);
            Beam(w, V(3.4f, 3.4f, 1.6f), V(1.9f, 5.3f, 2.4f), 0.08f);
            w.Of(Craft.Kind.Wood, Pale);
            Beam(w, V(0.8f, 5.7f, 3f), V(0.8f, 2.2f, 3f), 0.035f, 4);
            w.Of(Craft.Kind.Iron, Brass).Ball(V(0.8f, 2.1f, 3f), V(0.24f, 0.3f, 0.24f), 8, 6);
        }

        static void Harbour(Works w, Colours c)
        {
            // A boathouse on land, and behind it a long landing stage out over the water.
            w.Of(Craft.Kind.Stone, Stone).Box(V(0f, -Foot, 0.8f), 6.4f, Foot + 0.12f, 5.6f);
            w.Of(Craft.Kind.Wood, Wood);
            for (int i = 0; i < 6; i++) foreach (float x in new[] { -1.3f, 1.3f }) w.Round(V(x, -5.5f, -2.6f - i * 2.3f), 7, (0f, 0.17f), (6.1f, 0.15f));
            w.Of(Craft.Kind.Wood, Pale);
            for (int i = 0; i < 26; i++) w.Box(V((i * 37 % 5 - 2) * 0.03f, 0.05f, -2.1f - i * 0.49f), 2.9f, 0.12f, 0.43f);
            for (int i = 0; i < 9; i++) w.Box(V(1.9f + i * 0.44f, 0.05f, -13.3f), 0.38f, 0.12f, 3f);
            w.Of(Craft.Kind.Wood, Wood);
            foreach (float z in new[] { -12f, -14.5f }) w.Round(V(5.4f, -5.5f, z), 7, (0f, 0.17f), (6.1f, 0.15f));
            w.Of(Craft.Kind.Painted, c.walls).Box(V(-0.6f, 0.1f, 0.7f), 4.4f, 2.5f, 4.2f);
            w.Of(Craft.Kind.Wood, c.second);
            foreach (float x in new[] { -2.8f, 1.6f }) foreach (float z in new[] { -1.4f, 2.8f }) w.Box(V(x, 0.1f, z), 0.28f, 2.6f, 0.28f);
            Saddle(w, V(-0.6f, 2.6f, 0.7f), 5.4f, 1.8f, 5f, c.main, c.walls, c.second);
            w.Of(Craft.Kind.Wood, Door_).Box(V(-0.6f, 0.1f, 2.78f), 1.1f, 1.9f, 0.14f);
            w.Box(V(-0.6f, 0.1f, -1.42f), 2.6f, 2.1f, 0.14f);
            Window(w, V(0.9f, 1f, 2.82f), 0f);
            Window(w, V(-2.1f, 1f, 2.82f), 0f);
            foreach (float z in new[] { -4.6f, -9.2f }) Lantern(w, V(-1.25f, 0.1f, z), 1.7f, c.second);
            // The light for the boats, at the corner.
            w.Of(Craft.Kind.Stone, c.walls).Round(V(2.5f, 0f, -0.9f), 12, (0f, 0.75f), (4.2f, 0.52f), (4.25f, 0.8f), (4.4f, 0.8f));
            w.Of(Craft.Kind.Painted, Lit, true).Round(V(2.5f, 4.4f, -0.9f), 10, (0f, 0.42f), (0.75f, 0.42f));
            w.Of(Works.Tiles, c.main).Round(V(2.5f, 5.15f, -0.9f), 12, (0f, 0.78f), (0.75f, 0f));
        }

        static void Airfield(Works w, Colours c)
        {
            w.Of(Craft.Kind.Stone, Color.Lerp(Stone, Sand, 0.45f)).Round(Vector3.down * Foot, 32, (0f, 7.4f), (Foot + 0.08f, 7.35f));
            w.Of(Works.Cobbles, Color.Lerp(Stone, Sand, 0.55f)).Round(Vector3.zero, 32, (0f, 7.3f), (0.14f, 7.3f));
            // The ring to land in, painted on the stones.
            void Ring(float r0, float r1, Color colour, int from, int to)
            {
                w.Of(Craft.Kind.Painted, colour);
                for (int i = from; i < to; i++)
                {
                    float a = i * Mathf.PI / 20f, b = (i + 1) * Mathf.PI / 20f;
                    Vector3 P(float r, float t) => V(Mathf.Sin(t) * r + 1.2f, 0.19f, Mathf.Cos(t) * r + 0.8f);
                    w.Flat(V(1.2f, -9f, 0.8f), P(r0, a), P(r1, a), P(r1, b), P(r0, b));
                }
            }
            Ring(4.1f, 4.6f, c.main, 0, 40);
            Ring(1f, 1.5f, new Color(1f, 0.95f, 0.85f), 0, 40);
            w.Of(Craft.Kind.Painted, Lit, true);
            for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f; w.Round(V(Mathf.Sin(a) * 5.1f + 1.2f, 0.14f, Mathf.Cos(a) * 5.1f + 0.8f), 7, (0f, 0.17f), (0.2f, 0.13f)); }
            // A round-roofed hangar, and the mast that airships tie up to.
            var was = w.at;
            w.at = was * Matrix4x4.TRS(V(-4f, 0.1f, -3.4f), Quaternion.Euler(0f, 40f, 0f), Vector3.one);
            const int n = 10;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI / n, b = (i + 1) * Mathf.PI / n;
                Vector3 P(float t, float z) => V(Mathf.Cos(t) * 2.4f, Mathf.Sin(t) * 2.9f, z);
                w.Of(Craft.Kind.Cloth, i % 2 == 0 ? c.main : c.walls).Flat(Vector3.up * 0.5f, P(a, -2.2f), P(b, -2.2f), P(b, 2.2f), P(a, 2.2f));
                w.Flat(Vector3.up * 9f, P(a, -2.2f), P(b, -2.2f), P(b, 2.2f), P(a, 2.2f));
                w.Of(Craft.Kind.Painted, c.walls).Flat(Vector3.zero, P(a, -2.2f), P(b, -2.2f), V(0f, 0f, -2.2f));
                w.Flat(Vector3.back * 9f, P(a, -2.2f), P(b, -2.2f), V(0f, 0f, -2.2f));
            }
            w.at = was;
            w.Of(Craft.Kind.Wood, c.second);
            foreach (float a in new[] { 0f, 120f, 240f }) Beam(w, V(-4.6f, 0.1f, 3.4f) + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 1.1f, V(-4.6f, 7.2f, 3.4f), 0.11f);
            foreach (float h in new[] { 2.2f, 4.4f }) for (int k = 0; k < 3; k++)
            {
                Vector3 On(int q) => V(-4.6f, 0f, 3.4f) + Quaternion.Euler(0f, q * 120f, 0f) * Vector3.forward * (1.1f * (1f - h / 7.2f)) + Vector3.up * h;
                Beam(w, On(k), On(k + 1), 0.06f, 5);
            }
            w.Of(Craft.Kind.Iron, Brass).Ball(V(-4.6f, 7.3f, 3.4f), Vector3.one * 0.25f, 9, 6);
            // The sock that shows the wind.
            w.Of(Craft.Kind.Cloth, new Color(1f, 0.55f, 0.2f)).Cloth(5, t => (V(-4.6f + 1.9f * t, 6.35f + 0.18f * t, 3.4f), V(-4.6f + 1.9f * t, 6.95f - 0.18f * t, 3.4f)), 0.12f);
        }

        static void Tower(Works w, Colours c)
        {
            w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * Foot, 14, (0f, 2.3f), (Foot + 0.3f, 2.1f), (Foot + 0.4f, 1.8f));
            w.Of(Craft.Kind.Stone, Color.Lerp(Stone, c.walls, 0.6f)).Round(Vector3.up * 0.3f, 16, (0f, 1.8f), (3f, 1.35f), (5f, 1.25f), (5.6f, 1.75f), (6f, 1.8f));
            w.Of(Craft.Kind.Painted, c.main).Round(Vector3.up * 3.2f, 16, (0f, 1.4f), (0.45f, 1.37f));
            w.Of(Craft.Kind.Iron, Brass).Round(Vector3.up * 3.15f, 16, (0f, 1.43f), (0.07f, 1.42f));
            w.Round(Vector3.up * 3.64f, 16, (0f, 1.4f), (0.07f, 1.39f));
            w.Of(Craft.Kind.Stone, Color.Lerp(Stone, c.walls, 0.6f));
            for (int i = 0; i < 8; i++) w.Box(Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 1.62f + Vector3.up * 6.3f, 0.75f, 0.6f, 0.36f, i * 45f);
            Door(w, 1.68f, 0.85f);
            for (int k = 0; k < 4; k++) Window(w, Quaternion.Euler(0f, k * 90f + 45f, 0f) * Vector3.forward * 1.3f + Vector3.up * 4.1f, k * 90f + 45f, 0.38f);
            foreach (float a in new[] { 90f, -90f, 180f })
            {
                var was = w.at;
                w.at = was * Matrix4x4.Rotate(Quaternion.Euler(0f, a, 0f));
                w.Of(Craft.Kind.Cloth, c.accent).Flat(Vector3.zero, V(-0.4f, 5.45f, 1.72f), V(0.4f, 5.45f, 1.72f), V(0.4f, 4.4f, 1.55f), V(0f, 4.05f, 1.55f), V(-0.4f, 4.4f, 1.55f));
                w.at = was;
            }
            DoorLamp(w, V(0.65f, 1.3f, 1.55f));
            var here = w.at;
            w.at = here * Matrix4x4.Translate(V(0f, 6.3f, 0f));
            Thrower(w);
            w.at = here;
        }

        /// The thrower on top of a tower: a cradle and a long spoon.
        static void Thrower(Works w)
        {
            w.Of(Craft.Kind.Wood, Wood);
            foreach (float x in new[] { -0.45f, 0.45f }) { Beam(w, V(x, 0f, -0.6f), V(x, 1.2f, 0f), 0.09f); Beam(w, V(x, 0f, 0.6f), V(x, 1.2f, 0f), 0.09f); }
            Beam(w, V(-0.6f, 1.2f, 0f), V(0.6f, 1.2f, 0f), 0.09f);
            w.Of(Craft.Kind.Wood, Pale);
            Beam(w, V(0f, 2f, 1.3f), V(0f, 0.5f, -1.1f), 0.09f);
            w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 0.45f, -1.2f), 9, (0f, 0.15f), (0.2f, 0.36f), (0.22f, 0.28f));
            w.Of(Craft.Kind.Stone, Stone).Ball(V(0f, 1.9f, 1.3f), Vector3.one * 0.36f, 8, 6);
        }

        /// A roof with two slopes of tiles over a gable, its ridge along z: boards along the edges, and round tiles on the ridge.
        public static void Saddle(Works w, Vector3 foot, float wide, float high, float deep, Color roof, Color gable, Color trim)
        {
            float x = wide * 0.5f, z = deep * 0.5f, inner = z - 0.22f;
            var m = foot + Vector3.up * high * 0.3f;
            const float thick = 0.12f;
            w.Of(Craft.Kind.Painted, gable);
            foreach (float s in new[] { -1f, 1f }) w.Flat(m, foot + V(-x * 0.9f, 0f, s * inner), foot + V(x * 0.9f, 0f, s * inner), foot + V(0f, high * 0.94f, s * inner));
            w.Of(Works.Tiles, roof);
            foreach (float s in new[] { -1f, 1f }) w.Flat(m, foot + V(s * x, 0f, -z), foot + V(s * x, 0f, z), foot + V(0f, high, z), foot + V(0f, high, -z));
            w.Of(Craft.Kind.Wood, trim);
            foreach (float s in new[] { -1f, 1f })
            {
                // (Seen from below: the boards the tiles lie on.)
                w.Flat(foot + Vector3.up * 99f, foot + V(s * x, -thick, -z), foot + V(s * x, -thick, z), foot + V(0f, high - thick, z), foot + V(0f, high - thick, -z));
                Beam(w, foot + V(s * x, -0.05f, -z), foot + V(s * x, -0.05f, z), 0.09f, 6);
                foreach (float e in new[] { -z, z }) Beam(w, foot + V(s * x, -0.04f, e), foot + V(0f, high, e), 0.1f, 6);
            }
            w.Of(Works.Tiles, Color.Lerp(roof, trim, 0.35f));
            Beam(w, foot + V(0f, high + 0.02f, -z - 0.05f), foot + V(0f, high + 0.02f, z + 0.05f), 0.15f, 8);
        }

        /// A window with shutters, and a box of flowers under it.
        static void Pretty(Works w, Vector3 p, float yaw, Colours c, float size = 0.55f, bool flowers = true)
        {
            Window(w, p, yaw, size);
            var was = w.at;
            w.at = was * Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            w.Of(Craft.Kind.Wood, c.accent);
            foreach (float s in new[] { -1f, 1f }) w.Box(V(s * (size * 0.5f + 0.19f), -0.04f, 0.03f), 0.25f, size * 1.25f + 0.08f, 0.1f, s * -9f);
            if (flowers)
            {
                w.Of(Craft.Kind.Wood, Wood).Box(V(0f, -0.3f, 0.17f), size + 0.2f, 0.2f, 0.26f);
                w.Of(Works.Leaves, Leaf).Ball(V(0f, -0.08f, 0.18f), V(size * 0.6f, 0.13f, 0.16f), 9, 5);
                for (int i = 0; i < 4; i++) w.Of(Craft.Kind.Painted, i % 2 == 0 ? Bloom : Color.white).Ball(V((i - 1.5f) * size * 0.32f, 0.03f + i % 2 * 0.04f, 0.24f), Vector3.one * 0.075f, 6, 4);
            }
            w.at = was;
        }

        /// A striped cloth over a door or a stall: from the wall at this height forward and down.
        public static void Awning(Works w, Vector3 at, float wide, float deep, float drop, Color a, Color b, int stripes = 6)
        {
            for (int i = 0; i < stripes; i++)
            {
                float x0 = -wide * 0.5f + wide * i / stripes, x1 = x0 + wide / stripes;
                w.Of(Craft.Kind.Cloth, i % 2 == 0 ? a : b);
                Vector3 p = at + V(x0, 0f, 0f), q = at + V(x1, 0f, 0f), r = at + V(x1, -drop, deep), s = at + V(x0, -drop, deep);
                w.Flat(at + Vector3.down * 9f, p, q, r, s);
                w.Flat(at + Vector3.up * 9f, p + Vector3.down * 0.03f, q + Vector3.down * 0.03f, r + Vector3.down * 0.03f, s + Vector3.down * 0.03f);
                // (Its hem hangs down, in points.)
                var tip = (r + s) * 0.5f + Vector3.down * 0.3f;
                w.Flat(at + Vector3.back * 9f, s, r, r + Vector3.down * 0.13f, tip, s + Vector3.down * 0.13f);
                w.Flat(at + Vector3.forward * 99f, s, r, r + Vector3.down * 0.13f, tip, s + Vector3.down * 0.13f);
            }
        }

        /// A small lamp on an arm beside a door.
        static void DoorLamp(Works w, Vector3 p)
        {
            w.Of(Craft.Kind.Iron, Brass).Box(p + V(0f, 0.2f, 0.1f), 0.06f, 0.06f, 0.3f);
            w.Of(Craft.Kind.Painted, Lit, true).Ball(p + V(0f, 0.05f, 0.24f), V(0.12f, 0.16f, 0.12f), 8, 6);
        }

        /// A knob and a point on top of a roof.
        static void Finial(Works w, Vector3 p, float s)
            => w.Of(Craft.Kind.Iron, Brass).Round(p, 10, (0f, 0.1f * s), (0.12f * s, 0.07f * s), (0.2f * s, 0.18f * s), (0.34f * s, 0.22f * s), (0.48f * s, 0.16f * s), (0.56f * s, 0.05f * s), (1.15f * s, 0f));

        /// A plain building: round, long, with two floors, a tower with a dome, or a hall. s: how big; foot: how far down it reaches;
        /// fine: with all the small things that are only seen from near.
        public static void House(Works w, int shape, float s, float foot, Colours c, bool fine = false)
        {
            Color main = c.main, second = c.second, walls = c.walls;
            void Glass(Vector3 p, float yaw, float size = 0.55f) { if (fine) Pretty(w, p, yaw, c, size); else Window(w, p, yaw, size); }
            switch (shape)
            {
                case 0: // Round, with a pointed roof.
                    w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * foot, 16, (0f, s * 1.18f), (foot, s * 1.1f), (foot + 0.12f, s * 1.06f));
                    w.Of(Craft.Kind.Painted, walls).Round(Vector3.up * 0.1f, 18, (0f, s), (s * 1.15f, s * 1.03f), (s * 1.2f, s * 0.98f));
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, walls, 0.35f)).Round(Vector3.up * 0.1f, 18, (0f, s * 1.05f), (0.3f, s * 1.04f), (0.34f, s * 0.99f));
                    w.Of(Works.Tiles, main).Round(Vector3.up * s * 1.05f, 20, (0f, s * 1.4f), (s * 0.3f, s * 1.02f), (s * 0.78f, s * 0.58f), (s * 1.42f, s * 0.12f), (s * 1.5f, 0f));
                    w.Of(Craft.Kind.Wood, second).Round(Vector3.up * (s * 1.05f - 0.12f), 20, (0f, s * 1.34f), (0.02f, s * 1.42f), (0.14f, s * 1.42f), (0.15f, s * 1.36f));
                    Door(w, s * 0.99f);
                    foreach (float a in new[] { 75f, -75f, 180f }) Glass(Quaternion.Euler(0f, a, 0f) * Vector3.forward * s * 1.01f + Vector3.up * s * 0.5f, a);
                    if (!fine) break;
                    Finial(w, Vector3.up * s * 2.5f, 0.85f);
                    // A little gable over the door, and a chimney that leans.
                    Saddle(w, V(0f, s * 1.18f, s * 1.02f), 1.5f, 0.62f, 1.1f, main, walls, second);
                    w.Of(Craft.Kind.Stone, Brick);
                    Beam(w, V(-s * 0.55f, s * 1.3f, -s * 0.3f), V(-s * 0.6f, s * 2.3f, -s * 0.34f), 0.2f, 8);
                    DoorLamp(w, V(0.72f, 1.35f, s * 0.92f));
                    break;
                case 1: // Long, with a ridge.
                    w.Of(Craft.Kind.Stone, Stone).Box(Vector3.down * foot, s * 1.9f, foot + 0.1f, s * 2.5f);
                    w.Of(Craft.Kind.Painted, walls).Box(Vector3.up * 0.1f, s * 1.7f, s * 1.1f, s * 2.3f);
                    w.Of(Craft.Kind.Wood, second);
                    foreach (float x in new[] { -0.86f, 0.86f }) foreach (float z in new[] { -1.15f, 1.15f }) w.Box(new Vector3(x * s, 0.1f, z * s), 0.24f, s * 1.1f, 0.24f);
                    Saddle(w, Vector3.up * s * 1.15f, s * 2.25f, s * 1.05f, s * 2.7f, main, walls, second);
                    w.Of(Craft.Kind.Stone, Brick).Box(new Vector3(s * 0.45f, s * 1.3f, -s * 0.7f), 0.5f, s * 0.98f, 0.5f);
                    w.Box(new Vector3(s * 0.45f, s * 2.28f, -s * 0.7f), 0.64f, 0.12f, 0.64f);
                    Door(w, s * 1.17f);
                    foreach (float z in new[] { -0.6f, 0.45f }) foreach (float x in new[] { -1f, 1f }) Glass(new Vector3(x * s * 0.86f, s * 0.5f, z * s), x * 90f);
                    if (!fine) break;
                    // Timbers in the gable, a round window, and a cloth over the door.
                    w.Of(Craft.Kind.Wood, second).Box(V(0f, s * 1.08f, s * 1.17f), s * 1.95f, 0.16f, 0.12f);
                    foreach (float x in new[] { -0.45f, 0.45f }) w.Box(V(x * s, 0.1f, s * 1.16f), 0.15f, s, 0.1f);
                    var at = w.at;
                    w.at = at * Matrix4x4.TRS(V(0f, s * 1.52f, s * 1.2f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                    w.Of(Craft.Kind.Wood, second).Round(Vector3.down * 0.04f, 14, (0f, 0.36f), (0.1f, 0.36f));
                    w.Of(Craft.Kind.Painted, Lit, true).Round(Vector3.down * 0.02f, 14, (0f, 0.26f), (0.12f, 0.26f));
                    w.at = at;
                    Awning(w, V(0f, 2.15f, s * 1.18f), 1.5f, 0.75f, 0.3f, c.accent, Cream);
                    DoorLamp(w, V(0.95f, 1.35f, s * 1.18f));
                    break;
                case 2: // Two floors, the upper one wider, with a pointed roof.
                    w.Of(Craft.Kind.Stone, Stone).Box(Vector3.down * foot, s * 1.95f, foot + 0.1f, s * 1.95f);
                    w.Of(Craft.Kind.Painted, walls).Box(Vector3.up * 0.1f, s * 1.7f, s, s * 1.7f);
                    w.Of(Craft.Kind.Wood, second).Box(Vector3.up * (0.1f + s), s * 2.05f, 0.2f, s * 2.05f);
                    w.Of(Craft.Kind.Painted, Color.Lerp(walls, main, 0.22f)).Box(Vector3.up * (0.3f + s), s * 1.9f, s * 0.95f, s * 1.9f);
                    w.at *= Matrix4x4.Rotate(Quaternion.Euler(0f, 45f, 0f));
                    w.Of(Works.Tiles, main).Round(Vector3.up * (0.3f + s * 1.95f), 4, (0f, s * 1.66f), (s * 0.3f, s * 1.25f), (s * 0.75f, s * 0.5f), (s * 1.1f, 0f));
                    w.Of(Craft.Kind.Wood, second).Round(Vector3.up * (0.16f + s * 1.95f), 4, (0f, s * 1.62f), (0.16f, s * 1.68f));
                    w.at *= Matrix4x4.Rotate(Quaternion.Euler(0f, -45f, 0f));
                    Door(w, s * 0.87f);
                    for (int k = 0; k < 4; k++) foreach (float x in new[] { -0.45f, 0.45f }) Glass(Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(x * s, 0.5f + s * 1.2f, s * 0.96f), k * 90f, 0.5f);
                    if (!fine) break;
                    Finial(w, Vector3.up * (0.25f + s * 3.02f), 0.8f);
                    w.Of(Craft.Kind.Wood, second);
                    foreach (float x in new[] { -0.95f, 0.95f }) foreach (float z in new[] { -0.95f, 0.95f })
                    {
                        w.Box(V(x * s, 0.3f + s, z * s), 0.17f, s * 0.95f, 0.17f);
                        // (Struts that carry the floor that stands out.)
                        Beam(w, V(x * s * 0.88f, s * 0.6f, z * s * 0.88f), V(x * s * 1.02f, s * 1.12f, z * s * 1.02f), 0.07f, 5);
                    }
                    w.Of(Craft.Kind.Stone, Brick).Box(V(-s * 0.55f, s * 2f, -s * 0.5f), 0.42f, s * 0.85f, 0.42f);
                    foreach (float x in new[] { -0.58f, 0.58f }) Window(w, V(x * s, 0.75f, s * 0.86f), 0f, 0.4f);
                    DoorLamp(w, V(0.62f, 1.3f, s * 0.86f));
                    break;
                case 3: // A tower with a dome.
                    w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * foot, 14, (0f, s * 1.05f), (foot + 0.2f, s * 0.95f), (foot + 0.25f, s * 0.86f));
                    w.Of(Craft.Kind.Painted, walls).Round(Vector3.up * 0.15f, 16, (0f, s * 0.86f), (s * 2f, s * 0.7f), (s * 2.12f, s * 0.95f), (s * 2.25f, s * 0.95f));
                    w.Of(Craft.Kind.Painted, main).Ball(Vector3.up * (0.15f + s * 2.2f), new Vector3(s * 0.86f, s * 0.95f, s * 0.86f), 18, 10);
                    w.Of(Craft.Kind.Iron, Brass).Round(Vector3.up * s * 3.1f, 6, (0f, 0.09f), (s * 0.5f, 0.02f));
                    Door(w, s * 0.85f, 0.95f);
                    for (int k = 0; k < 5; k++) Window(w, Quaternion.Euler(0f, k * 72f + 36f, 0f) * Vector3.forward * s * 0.74f + Vector3.up * s * 1.35f, k * 72f + 36f, 0.45f);
                    break;
                default: // The city hall: broad steps, pillars all round, two floors and a dome.
                    var pale = Color.Lerp(Stone, walls, 0.45f);
                    w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * foot, 28, (0f, s * 1.62f), (foot + 0.2f, s * 1.58f));
                    w.Of(Works.Cobbles, pale).Round(Vector3.up * 0.2f, 28, (0f, s * 1.48f), (0.2f, s * 1.47f));
                    w.Of(Craft.Kind.Stone, pale).Round(Vector3.up * 0.4f, 28, (0f, s * 1.4f), (0.2f, s * 1.38f));
                    w.Of(Craft.Kind.Painted, walls).Round(Vector3.up * 0.6f, 24, (0f, s * 0.95f), (3.4f, s * 0.95f));
                    w.Of(Craft.Kind.Stone, pale).Round(Vector3.up * 0.6f, 24, (0f, s * 0.99f), (0.5f, s * 0.99f), (0.55f, s * 0.95f));
                    w.Of(Craft.Kind.Wood, second);
                    for (int k = 0; k < 10; k++) w.Round(Quaternion.Euler(0f, k * 36f + 18f, 0f) * Vector3.forward * s * 1.25f + Vector3.up * 0.6f, 8, (0f, 0.26f), (0.3f, 0.2f), (3.2f, 0.17f), (3.4f, 0.28f));
                    w.Of(Works.Tiles, main).Round(Vector3.up * 4f, 28, (0f, s * 1.5f), (0.6f, s * 1.2f), (1.5f, s * 0.82f));
                    w.Of(Craft.Kind.Wood, second).Round(Vector3.up * 3.86f, 28, (0f, s * 1.42f), (0.02f, s * 1.51f), (0.16f, s * 1.51f), (0.2f, s * 1.46f));
                    w.Of(Craft.Kind.Painted, walls).Round(Vector3.up * 5.2f, 24, (0f, s * 0.72f), (2.2f, s * 0.7f));
                    w.Of(Craft.Kind.Stone, pale).Round(Vector3.up * 7.2f, 24, (0f, s * 0.72f), (0.1f, s * 0.84f), (0.3f, s * 0.84f), (0.32f, s * 0.78f));
                    w.Of(Works.Tiles, main).Round(Vector3.up * 7.5f, 24, Dome(s * 0.79f, s * 0.8f));
                    Door(w, s * 0.96f, 1.5f);
                    for (int k = 1; k < 10; k++) Window(w, Quaternion.Euler(0f, k * 36f, 0f) * Vector3.forward * s * 0.94f + Vector3.up * 2.1f, k * 36f, 0.7f);
                    for (int k = 0; k < 8; k++) Window(w, Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * s * 0.71f + Vector3.up * 6f, k * 45f, 0.6f);
                    if (!fine) break;
                    // Brass ribs over the dome, and a little lantern house at its top.
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int k = 0; k < 8; k++)
                    {
                        var out_ = Quaternion.Euler(0f, k * 45f + 22.5f, 0f) * Vector3.forward;
                        var arc = Dome(s * 0.805f, s * 0.815f);
                        for (int i = 0; i + 1 < arc.Length; i++) Beam(w, out_ * arc[i].wide + Vector3.up * (7.5f + arc[i].high), out_ * arc[i + 1].wide + Vector3.up * (7.5f + arc[i + 1].high), 0.07f, 5);
                    }
                    float top = 7.5f + s * 0.8f;
                    w.Of(Craft.Kind.Painted, Lit, true).Round(Vector3.up * (top - 0.1f), 10, (0f, 0.42f), (0.7f, 0.42f));
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int k = 0; k < 6; k++) w.Box(Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward * 0.45f + Vector3.up * (top - 0.1f), 0.09f, 0.75f, 0.09f, k * 60f);
                    w.Of(Works.Tiles, main).Round(Vector3.up * (top + 0.6f), 12, (0f, 0.72f), (0.5f, 0.1f), (0.52f, 0f));
                    // Cloths between the pillars, in the city's colours, and lamps at the steps.
                    for (int k = 0; k < 10; k++)
                    {
                        if (k == 0) continue;
                        var turn = Quaternion.Euler(0f, k * 36f, 0f);
                        var here = w.at;
                        w.at = here * Matrix4x4.TRS(turn * Vector3.forward * s * 1.24f, turn, Vector3.one);
                        w.Of(Craft.Kind.Cloth, k % 2 == 0 ? main : c.accent);
                        foreach (float side in new[] { -9f, 9f }) w.Flat(V(0f, 3f, side), V(-0.42f, 3.7f, 0f), V(0.42f, 3.7f, 0f), V(0.42f, 2.35f, 0f), V(0f, 2.05f, 0f), V(-0.42f, 2.35f, 0f));
                        w.at = here;
                    }
                    // The balcony over the door, where the chief stands on great days.
                    w.Of(Craft.Kind.Stone, pale).Box(V(0f, 5.5f, s * 0.92f), 2.6f, 0.2f, 1.5f);
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float y in new[] { 6.05f, 6.4f }) { w.Box(V(0f, y, s * 0.92f + 0.72f), 2.6f, 0.07f, 0.07f); foreach (float x in new[] { -1.26f, 1.26f }) w.Box(V(x, y, s * 0.92f), 0.07f, 0.07f, 1.45f); }
                    for (int i = 0; i < 7; i++) w.Box(V(-1.26f + i * 0.42f, 5.7f, s * 0.92f + 0.72f), 0.07f, 0.8f, 0.07f);
                    w.Of(Craft.Kind.Cloth, main).Flat(Vector3.zero, V(-0.55f, 6.3f, s * 0.92f + 0.78f), V(0.55f, 6.3f, s * 0.92f + 0.78f), V(0.55f, 5.4f, s * 0.92f + 0.78f), V(0f, 5.1f, s * 0.92f + 0.78f), V(-0.55f, 5.4f, s * 0.92f + 0.78f));
                    foreach (float x in new[] { -1.7f, 1.7f }) Lantern(w, V(x, 0.35f, s * 1.38f), 1.6f, second);
                    break;
            }
        }

        /// The rings of half a ball, as wide and as high as given.
        static (float high, float wide)[] Dome(float wide, float high)
        {
            const int n = 9;
            var r = new (float high, float wide)[n + 1];
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 0.5f / n; r[i] = (Mathf.Sin(a) * high, i == n ? 0f : Mathf.Cos(a) * wide); }
            return r;
        }
    }
}

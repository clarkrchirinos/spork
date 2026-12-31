using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// How each of the twelve other peoples builds: three houses, a hall, a lamp, and the square, in their own colour. Fronts look along z.
    public static class CivStyles
    {
        public enum Style { Mounds, Caps, Stilts, Spires, Keels, Hives, Tents, Blocks, Pots, Lanterns, Shells, Buds }
        public const int Count = 12, Looks = 3;
        /// The style of a people (by its number, 1 to 12).
        public static Style Of(int people) => (Style)((people - 1 + Count) % Count);

        static readonly Color Lit = new Color(1f, 0.8f, 0.42f), Cream = new Color(0.97f, 0.92f, 0.8f), Stone = new Color(0.55f, 0.5f, 0.47f), Brick = new Color(0.62f, 0.4f, 0.32f), Leaf = new Color(0.33f, 0.52f, 0.2f),
            Earth = new Color(0.34f, 0.25f, 0.2f), Wood = new Color(0.45f, 0.3f, 0.2f), Pale = new Color(0.72f, 0.54f, 0.36f), Brass = new Color(0.9f, 0.68f, 0.26f), Iron = new Color(0.3f, 0.28f, 0.32f), Water = new Color(0.25f, 0.62f, 0.68f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 Way(float angle) => Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

        // ---------- Pieces ----------

        static void Foot(Works w, float r, float deep, Color c, int sides = 14) => w.Of(Craft.Kind.Stone, c).Round(Vector3.down * deep, sides, (0f, r * 1.08f), (deep + 0.1f, r));

        /// A round window or door, standing at p and looking that way.
        static void Eye(Works w, Vector3 p, float yaw, float r, Color frame, Color pane, bool lit = true)
        {
            var was = w.at;
            w.at = was * Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            w.Of(Craft.Kind.Wood, frame).Round(Vector3.down * 0.2f, 12, (0f, r * 1.25f), (0.27f, r * 1.25f));
            w.Of(Craft.Kind.Painted, pane, lit);
            if (lit) w.late = CityBuildings.Late(w, p);
            w.Round(Vector3.down * 0.1f, 12, (0f, r), (0.21f, r));
            w.late = 0f;
            w.at = was;
        }
        static void Window(Works w, float angle, float r, float y, float size, Color frame) => Eye(w, Way(angle) * r + Vector3.up * y, angle, size * grand, frame, Lit);
        /// (Windows and doors of a hall are bigger.)
        [System.ThreadStatic] static float grander;
        static float grand { get => 1f + grander; set => grander = value - 1f; }

        /// A door with a frame, and a step before it.
        static void Door(Works w, float z, float size, Color c, Color frame, float y = 0f)
        {
            size *= Mathf.Lerp(1f, grand, 0.6f);
            w.Of(Craft.Kind.Wood, frame).Box(V(0f, y, z - 0.06f), 1.2f * size, 1.85f * size, 0.3f);
            w.Of(Craft.Kind.Wood, c).Box(V(0f, y, z), 0.9f * size, 1.68f * size, 0.3f);
            w.Of(Craft.Kind.Iron, Brass).Ball(V(0.3f * size, y + 0.8f * size, z + 0.17f), Vector3.one * 0.055f, 6, 4);
            if (y < 0.1f) w.Of(Craft.Kind.Stone, Stone).Box(V(0f, -0.2f, z + 0.35f), 1.35f * size, 0.25f, 0.65f);
        }

        static (float, float)[] Dome(float wide, float high, int n = 7)
        {
            var r = new (float, float)[n + 1];
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 0.5f / n; r[i] = (Mathf.Sin(a) * high, i == n ? 0f : Mathf.Cos(a) * wide); }
            return r;
        }

        /// A bent rod through these points.
        static void Line(Works w, float thick, int sides, params Vector3[] p) { for (int i = 0; i + 1 < p.Length; i++) w.Rod(p[i], p[i + 1], thick, -1f, sides); }

        static void At(Works w, Vector3 p, float yaw, System.Action what)
        {
            var was = w.at;
            w.at = was * Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            what();
            w.at = was;
        }

        // ---------- Houses ----------

        /// One house. look: 0 to 2. s: how big (about as wide to each side). deep: how far its foot goes down. Says how high its middle is.
        public static float House(Works w, Style style, int look, float s, float deep, CityBuildings.Colours c)
        {
            look = (look % Looks + Looks) % Looks;
            Color main = c.main, dark = c.second, walls = c.walls, bright = Color.Lerp(main, Cream, 0.55f);
            switch (style)
            {
                case Style.Mounds: return Mound(w, look, s, deep, c);
                case Style.Caps:
                {
                    // A stalk to live in, under a cap with spots.
                    float high = look == 2 ? 1.75f * s : 1.15f * s;
                    Foot(w, s * 0.8f, deep, Stone);
                    Cap(Vector3.zero, s, high, 1.22f);
                    Door(w, s * 0.6f, 0.95f, c.accent, dark);
                    foreach (float a in new[] { 80f, -80f, 180f }) Window(w, a, s * 0.55f, s * 0.62f, 0.3f, dark);
                    if (look == 2) foreach (float a in new[] { 0f, 130f, -130f }) Window(w, a, s * 0.52f, s * 1.4f, 0.27f, dark);
                    if (look == 1) { Foot2(V(s * 0.95f, 0f, -s * 0.3f), s * 0.4f); Cap(V(s * 0.95f, 0f, -s * 0.3f), s * 0.5f, s * 0.75f, 1.2f); At(w, V(s * 0.95f, 0f, -s * 0.3f), 40f, () => Window(w, 0f, s * 0.27f, s * 0.45f, 0.2f, dark)); }
                    return high + s * 1.02f;
                    void Foot2(Vector3 at, float r) => w.Of(Craft.Kind.Stone, Stone).Round(at + Vector3.down * deep, 10, (0f, r * 1.1f), (deep + 0.1f, r));
                    void Cap(Vector3 at, float r, float up, float wide)
                    {
                        w.Of(Craft.Kind.Painted, walls).Lathe(at, 20, (0f, r * 0.72f), (up * 0.25f, r * 0.58f), (up * 0.7f, r * 0.5f), (up + r * 0.1f, r * 0.62f));
                        w.Of(Craft.Kind.Cloth, Color.Lerp(Cream, main, 0.25f)).Round(at + Vector3.up * up, r > 2f ? 36 : 22, (r * 0.12f, r * 0.45f), (0f, r * wide));
                        var top = new[] { (0f, r * wide), (r * 0.1f, r * wide * 1.04f), (r * 0.32f, r * wide * 0.98f), (r * 0.62f, r * wide * 0.76f), (r * 0.86f, r * wide * 0.46f), (r * 0.98f, r * wide * 0.18f), (r, 0f) };
                        w.Of(Craft.Kind.Painted, main).Lathe(at + Vector3.up * up, r > 2f ? 36 : 22, top);
                        w.Of(Craft.Kind.Painted, Cream);
                        for (int i = 0; i < 9; i++)
                        {
                            var (h, wd) = top[i % 3 == 0 ? 4 : i % 3 == 1 ? 3 : 2];
                            float size = r * (i % 3 == 0 ? 0.15f : i % 3 == 1 ? 0.2f : 0.13f);
                            w.Ball(at + Way(i * 40f + i % 3 * 13f) * wd * 0.98f + Vector3.up * (up + h), V(size, size * 0.55f, size), 9, 5);
                        }
                    }
                }
                case Style.Stilts:
                {
                    // A cabin on posts, with a ladder and a rail, and things kept under it.
                    float up = look == 2 ? 2f : 1.35f, half = s * 0.98f, room = s * 0.72f, tall = s * 1.02f;
                    w.Of(Craft.Kind.Wood, Wood);
                    foreach (float x in new[] { -0.82f, 0.82f }) foreach (float z in new[] { -0.82f, 0.82f }) w.Rod(V(x * half * 1.08f, -deep, z * half * 1.08f), V(x * half, up, z * half), 0.15f, -1f, 6);
                    w.Rod(V(-half * 0.8f, 0.3f, half * 0.8f), V(half * 0.8f, up - 0.1f, half * 0.8f), 0.07f, -1f, 5);
                    w.Rod(V(-half * 0.8f, up - 0.1f, -half * 0.8f), V(half * 0.8f, 0.3f, -half * 0.8f), 0.07f, -1f, 5);
                    w.Of(Craft.Kind.Wood, Pale).Box(V(0f, up, 0f), half * 2.05f, 0.18f, half * 2.05f);
                    var body = V(0f, up + 0.18f, -s * 0.16f);
                    w.Of(Craft.Kind.Reeds, walls);
                    if (look == 1) w.Round(body, 14, (0f, room * 1.05f), (tall, room * 1.08f)); else w.Box(body, room * 2f, tall, room * 1.8f);
                    w.Of(Craft.Kind.Wood, dark);
                    if (look != 1) foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -0.9f, 0.9f }) w.Box(body + V(x * room, 0f, z * room), 0.18f, tall, 0.18f);
                    // The roof hangs far over, in two layers.
                    int sides = look == 1 ? 16 : 4;
                    At(w, body + Vector3.up * (tall - 0.08f), look == 1 ? 0f : 45f, () =>
                    {
                        float k = look == 1 ? 1.12f : 1.45f;
                        w.Of(Craft.Kind.Wood, dark).Round(Vector3.zero, sides, (0f, 0f), (0f, room * k * 1.22f), (0.09f, room * k * 1.22f));
                        w.Of(Craft.Kind.Reeds, main).Round(Vector3.up * 0.08f, sides, (0f, room * k * 1.25f), (s * 0.42f, room * k * 0.72f), (s * 0.4f, room * k * 0.82f), (s * 0.95f, room * k * 0.12f), (s, 0f));
                        w.Of(Craft.Kind.Wood, dark).Rod(Vector3.up * s * 0.9f, Vector3.up * s * 1.3f, 0.06f, 0.03f, 5);
                    });
                    float front = -s * 0.16f + room * (look == 1 ? 1.02f : 0.9f);
                    Door(w, front, 0.82f, c.accent, dark, up + 0.18f);
                    foreach (float a in new[] { 90f, -90f, 180f }) CityBuildings.Window(w, body + Way(a) * room * (look == 1 ? 1.02f : a == 180f ? 0.9f : 1f) + Vector3.up * tall * 0.42f, a, 0.5f);
                    // The ladder.
                    w.Of(Craft.Kind.Wood, Pale);
                    foreach (float x in new[] { -0.3f, 0.3f }) w.Rod(V(x, -0.3f, half + up * 0.42f), V(x, up + 0.15f, half), 0.05f, -1f, 5);
                    for (int i = 1; i < 6; i++) { float t = i / 6f; w.Rod(V(-0.32f, up * t, half + up * 0.38f * (1f - t)), V(0.32f, up * t, half + up * 0.38f * (1f - t)), 0.04f, -1f, 4); }
                    w.Of(Craft.Kind.Wood, dark);
                    foreach (float x in new[] { -1f, 1f })
                    {
                        w.Rod(V(x * half, up + 0.75f, -half), V(x * half, up + 0.75f, half), 0.05f, -1f, 5);
                        w.Rod(V(x * half, up + 0.75f, half), V(x * 0.42f, up + 0.75f, half), 0.05f, -1f, 5);
                        foreach (float z in new[] { -1f, 0f, 1f }) w.Rod(V(x * half, up, z * half), V(x * half, up + 0.8f, z * half), 0.05f, -1f, 5);
                        w.Rod(V(x * 0.42f, up, half), V(x * 0.42f, up + 0.8f, half), 0.05f, -1f, 5);
                    }
                    w.Of(Craft.Kind.Wood, Pale).Box(V(-half * 0.35f, 0f, -0.2f), 0.7f, 0.65f, 0.7f, 15f);
                    w.Of(Craft.Kind.Wood, main).Round(V(half * 0.35f, 0f, 0.1f), 9, (0f, 0.3f), (0.4f, 0.37f), (0.8f, 0.3f));
                    return up + 0.1f + tall + s;
                }
                case Style.Spires:
                {
                    // Thin towers with roofs like needles.
                    Foot(w, s * 0.85f, deep, Stone);
                    float high = look == 2 ? 2.5f : 1.9f;
                    Tower(V(look == 1 ? -s * 0.42f : 0f, 0f, 0f), s * (look == 1 ? 0.62f : 0.76f), s * high, s * 1.45f);
                    if (look == 1) { Tower(V(s * 0.72f, 0f, -s * 0.25f), s * 0.45f, s * 1.25f, s * 1.1f); w.Of(Craft.Kind.Wood, Pale).Box(V(s * 0.25f, s * 1.05f, -s * 0.1f), s * 0.7f, 0.14f, 0.5f, 16f); }
                    else At(w, V(s * 0.72f, 0f, s * 0.1f), 0f, () => { w.Of(Craft.Kind.Painted, walls).Round(Vector3.down * 0.4f, 10, (0f, s * 0.4f), (s * 0.8f + 0.4f, s * 0.36f)); w.Of(Works.Tiles, main).Round(Vector3.up * s * 0.76f, 12, (0f, s * 0.55f), (s * 0.3f, s * 0.28f), (s * 0.9f, 0f)); Window(w, 50f, s * 0.37f, s * 0.45f, 0.2f, dark); });
                    At(w, V(look == 1 ? -s * 0.42f : 0f, 0f, 0f), 0f, () => Door(w, s * (look == 1 ? 0.58f : 0.72f), 0.95f, c.accent, dark));
                    return look == 1 ? s * 3.2f : s * (high + 1.45f);
                    void Tower(Vector3 at, float r, float up, float roof)
                    {
                        w.Of(Craft.Kind.Painted, walls).Lathe(at, r > 1.5f ? 28 : 16, (0f, r), (up * 0.55f, r * 0.8f), (up * 0.92f, r * 0.72f), (up, r * 0.92f));
                        w.Of(Craft.Kind.Painted, main).Round(at + Vector3.up * up * 0.5f, 14, (0f, r * 0.84f), (0.02f, r * 0.88f), (0.2f, r * 0.865f), (0.22f, r * 0.8f));
                        w.Of(Works.Tiles, main).Round(at + Vector3.up * (up - 0.05f), r > 1.5f ? 28 : 16, (0f, r * 1.22f), (roof * 0.16f, r * 0.78f), (roof * 0.5f, r * 0.36f), (roof * 0.97f, 0.05f), (roof, 0f));
                        w.Of(Craft.Kind.Wood, dark).Round(at + Vector3.up * (up - 0.12f), 14, (0f, r * 0.8f), (0.01f, r * 1.22f), (0.09f, r * 1.24f));
                        w.Of(Craft.Kind.Iron, Brass).Ball(at + Vector3.up * (up + roof), Vector3.one * 0.11f, 8, 6);
                        At(w, at, 0f, () => { for (int i = 0; i < 4; i++) Window(w, i * 90f + 40f, r * (i % 2 == 0 ? 0.85f : 0.74f), up * (i % 2 == 0 ? 0.36f : 0.78f), 0.21f, dark); });
                    }
                }
                case Style.Keels:
                {
                    // A boat turned over, on low walls. Its keel is the ridge.
                    float wide = s * 1.02f, lon = s * 1.5f, rise = s * (look == 2 ? 1.65f : 1.25f), low = s * 0.62f;
                    w.Of(Craft.Kind.Stone, Stone).Box(Vector3.down * deep, lon * 1.12f, deep + 0.12f, wide * 1.5f);
                    w.Of(Craft.Kind.Wood, walls).Box(Vector3.up * 0.1f, lon * 1.0f, low + 0.25f, wide * 1.3f);
                    float Thin(float t) => Mathf.Max(0.03f, 1f - Mathf.Pow(Mathf.Abs(t * 2f - 1f), 2.1f));
                    float Rise(float t) => s * 0.62f * Mathf.Pow(Mathf.Abs(t * 2f - 1f), 3.2f);
                    Vector3 Hull(float u, float t) { float a = (u - 0.5f) * Mathf.PI, k = Thin(t); return V((t - 0.5f) * 2f * lon, low + rise * (0.42f + 0.58f * k) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.85f) + Rise(t), Mathf.Sin(a) * wide * Mathf.Max(0.03f, k) * 1.08f); }
                    // (Planks, a light one and a dark one in turn.)
                    const int planks = 10;
                    for (int i = 0; i < planks; i++)
                    {
                        float from = i / (float)planks, to = (i + 1f) / planks;
                        w.Of(Craft.Kind.Wood, i % 2 == 0 ? main : Color.Lerp(main, dark, 0.3f)).Skin(2, 16, (u, t) => Hull(Mathf.Lerp(from, to, u), t), t => V((t - 0.5f) * 2f * lon, low, 0f));
                    }
                    w.Of(Craft.Kind.Wood, dark).Skin(8, 12, (u, t) => { var p = Hull(u, t); p.y = low + 0.02f + Rise(t); return p; }, t => V((t - 0.5f) * 2f * lon, low + 5f, 0f));
                    // Ribs of rope and the keel.
                    foreach (float t in new[] { 0.2f, 0.5f, 0.8f }) { var p = new Vector3[11]; for (int i = 0; i < 11; i++) { p[i] = Hull(i / 10f, t); p[i] += (p[i] - V(p[i].x, low, 0f)).normalized * 0.03f; } w.Of(Craft.Kind.Wood, bright); Line(w, 0.07f, 5, p); }
                    { var p = new Vector3[13]; for (int i = 0; i < 13; i++) p[i] = Hull(0.5f, i / 12f) + Vector3.up * 0.06f; w.Of(Craft.Kind.Wood, dark); Line(w, 0.11f, 6, p); }
                    // A gable in its side with the door.
                    CityBuildings.Saddle(w, V(0f, low + s * 0.42f, wide * 0.72f), 1.75f * grand, 0.75f * grand, wide * 0.85f, main, walls, dark);
                    w.Of(Craft.Kind.Wood, walls).Box(V(0f, 0.1f, wide * 0.7f), 1.5f * grand, low + s * 0.4f, wide * 0.62f);
                    Door(w, wide * 1f, 0.92f, c.accent, dark);
                    foreach (float x in new[] { -0.55f, 0.55f }) foreach (float z in new[] { 0f, 180f }) At(w, V(x * lon * 0.62f, 0f, 0f), z, () => Window(w, 0f, wide * 0.66f, low * 0.72f, 0.24f, dark));
                    if (look == 1) { w.Of(Craft.Kind.Wood, Pale).Rod(V(-lon * 0.5f, low + rise * 0.8f, 0f), V(-lon * 0.5f, low + rise + s * 0.9f, 0f), 0.06f, 0.04f, 5); At(w, V(-lon * 0.5f, low + rise + s * 0.35f, 0f), 0f, () => w.Of(Craft.Kind.Cloth, c.accent).Cloth(4, t => (V(t * 1.1f, 0.1f + t * 0.22f, 0f), V(t * 1.1f, 0.6f - t * 0.26f, 0f)), 0.08f)); }
                    return low + rise;
                }
                case Style.Hives:
                {
                    // Coils laid one on the other.
                    Foot(w, s, deep, Stone);
                    var rings = look == 2 ? new[] { 0.98f, 1.06f, 1.03f, 0.95f, 0.82f, 0.62f, 0.34f } : new[] { 1.04f, 1.14f, 1.06f, 0.88f, 0.6f, 0.28f };
                    float each = s * 0.39f;
                    Hive(Vector3.zero, 1f);
                    if (look == 1) { Hive(V(-s * 0.95f, 0f, -s * 0.35f), 0.5f); }
                    // The way in is a short tunnel.
                    At(w, V(0f, 0f, s * 0.7f), 0f, () => { var was = w.at; w.at = was * Matrix4x4.TRS(V(0f, 0.72f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one); w.Of(Craft.Kind.Reeds, bright).Round(Vector3.zero, 14, (0f, 0.98f), (s * 0.48f, 0.98f)); w.at = was; });
                    Eye(w, V(0f, 0.72f, s * 1.19f), 0f, 0.74f, dark, c.accent, false);
                    foreach (float a in new[] { 62f, -62f, 128f, -128f }) Window(w, a, s * 1.03f, each * 2.4f, 0.22f, dark);
                    foreach (float a in new[] { 25f, 155f, -90f }) Window(w, a, s * (look == 2 ? 0.86f : 0.8f), each * (look == 2 ? 4.4f : 3.6f), 0.17f, dark);
                    return each * (rings.Length + 0.25f);
                    void Hive(Vector3 at, float k)
                    {
                        for (int j = 0; j < rings.Length; j++) w.Of(Craft.Kind.Reeds, j % 2 == 0 ? main : bright).Ball(at + Vector3.up * each * (j + 0.45f) * k, V(rings[j] * s, each * 0.74f, rings[j] * s) * k, 18, 7);
                        w.Of(Craft.Kind.Iron, Brass).Ball(at + Vector3.up * each * (rings.Length + 0.3f) * k, V(0.13f, 0.22f, 0.13f) * (0.5f + k * 0.5f), 8, 6);
                    }
                }
                case Style.Tents:
                {
                    // Striped cloth hanging from a tall pole.
                    float edge = s * 0.85f, up = s * (look == 2 ? 2f : 1.65f);
                    Foot(w, s * 1.12f, deep, Color.Lerp(Stone, Pale, 0.4f), 16);
                    w.Of(Craft.Kind.Wood, Pale).Round(Vector3.up * 0.08f, 16, (0f, s * 1.14f), (0.1f, s * 1.12f));
                    Tent(V(0f, 0f, 0f), 1f, up);
                    if (look == 1) Tent(V(s * 0.85f, 0f, -s * 0.45f), 0.55f, up * 0.62f);
                    // The way in, held open.
                    w.Of(Craft.Kind.Cloth, dark).Flat(Vector3.zero, V(-0.62f, 0.15f, s * 1.0f), V(0.62f, 0.15f, s * 1.0f), V(0.3f, 1.75f, s * 0.95f), V(-0.3f, 1.75f, s * 0.95f));
                    w.Of(Craft.Kind.Painted, Lit, true).Flat(Vector3.zero, V(-0.4f, 0.15f, s * 1.03f), V(0.4f, 0.15f, s * 1.03f), V(0.14f, 1.55f, s * 0.98f), V(-0.14f, 1.55f, s * 0.98f));
                    CityBuildings.Awning(w, V(0f, 2f, s * 0.93f), 1.7f, 0.95f, 0.3f, c.accent, Cream);
                    w.Of(Craft.Kind.Wood, Pale);
                    foreach (float x in new[] { -0.8f, 0.8f }) w.Rod(V(x, 0f, s * 0.93f + 0.9f), V(x, 1.7f, s * 0.93f + 0.9f), 0.05f, -1f, 5);
                    foreach (float a in new[] { 90f, -90f }) Window(w, a, s * 0.97f, s * 0.42f, 0.24f, dark);
                    return edge + up;
                    void Tent(Vector3 at, float k, float peak)
                    {
                        const int parts = 12;
                        float rim = s * 1.18f * k, eaves = edge * k;
                        for (int i = 0; i < parts; i++)
                        {
                            float from = i / (float)parts;
                            w.Of(Craft.Kind.Cloth, i % 2 == 0 ? main : Cream);
                            Vector3 On(float u, float t) { float a = (from + u / parts) * 2f * Mathf.PI, r = Mathf.Lerp(rim, 0.05f, t) * (1f - 0.12f * Mathf.Sin(t * Mathf.PI)) * (1f + 0.035f * Mathf.Sin(u * Mathf.PI) * (1f - t)); return at + V(Mathf.Sin(a) * r, eaves + peak * Mathf.Pow(t, 1.5f) - 0.07f * Mathf.Sin(u * Mathf.PI) * (1f - t), Mathf.Cos(a) * r); }
                            w.Skin(3, 6, On, t => at + V(0f, eaves + peak * t - 1f, 0f));
                            // (Its edge hangs down in points.)
                            Vector3 l = On(0f, 0f), r2 = On(1f, 0f), m = On(0.5f, 0f);
                            w.Flat(at, l, r2, m + Vector3.down * 0.32f * k);
                        }
                        w.Of(Craft.Kind.Cloth, walls).Round(at + Vector3.up * 0.1f, 16, (0f, s * 1f * k), (eaves + 0.1f, s * 0.96f * k));
                        w.Of(Craft.Kind.Wood, Pale).Rod(at + Vector3.up * (eaves + peak * 0.8f), at + Vector3.up * (eaves + peak + 0.35f), 0.07f, 0.05f, 6);
                        w.Of(Craft.Kind.Iron, Brass).Ball(at + Vector3.up * (eaves + peak + 0.4f), Vector3.one * 0.12f, 8, 6);
                        w.Of(Craft.Kind.Wood, Pale);
                        for (int i = 0; i < 6; i++) { var d = Way(i * 60f + 30f); w.Rod(at + d * rim * 0.99f + Vector3.up * eaves, at + d * rim * 1.22f + Vector3.down * 0.1f, 0.022f, -1f, 3); }
                    }
                }
                case Style.Blocks:
                {
                    // Boxes set crooked on one another, each with a garden on its roof.
                    w.Of(Craft.Kind.Stone, Stone).Box(Vector3.down * deep, s * 1.95f, deep + 0.1f, s * 1.95f);
                    float[] turns = look == 0 ? new[] { 0f, 19f } : look == 1 ? new[] { 0f, -16f } : new[] { 0f, 24f, 50f };
                    float[] wides = look == 2 ? new[] { 1.8f, 1.42f, 1.02f } : new[] { 1.86f, 1.28f };
                    float y = 0.08f;
                    for (int i = 0; i < wides.Length; i++)
                    {
                        float half = wides[i] * s * 0.5f, tall = s * (i == 0 ? 0.98f : 0.86f);
                        int n = i;
                        var off = look == 1 && i == 1 ? V(-s * 0.22f, 0f, -s * 0.2f) : Vector3.zero;
                        At(w, off + Vector3.up * y, turns[i], () =>
                        {
                            w.Of(Craft.Kind.Painted, n == 1 ? Color.Lerp(walls, main, 0.4f) : walls).Box(Vector3.zero, half * 2f, tall, half * 2f);
                            // (A broad edge in their colour, with a hollow where things grow.)
                            foreach (float a in new[] { 0f, 90f, 180f, 270f }) At(w, Way(a) * (half - 0.02f) + Vector3.up * (tall - 0.16f), a, () => w.Of(Craft.Kind.Painted, main).Box(Vector3.zero, half * 2f + 0.34f, 0.44f, 0.32f));
                            w.Of(Works.Leaves, Color.Lerp(Leaf, main, 0.12f)).Box(Vector3.up * tall, half * 2f - 0.3f, 0.14f, half * 2f - 0.3f);
                            for (int k = 0; k < 4; k++) { float r = n + 1 == wides.Length ? half * 0.55f : half * 0.86f; var p = Way(45f + k * 90f + n * 20f) * r * 1.2f + Vector3.up * (tall + 0.2f); w.Of(Works.Leaves, k % 2 == 0 ? Leaf : Color.Lerp(Leaf, main, 0.45f)).Ball(p, Vector3.one * s * (0.13f + 0.04f * (k % 3)), 8, 5); }
                            for (int k = n == 0 ? 1 : 0; k < 4; k++) foreach (float x in new[] { -0.45f, 0.45f }) At(w, Vector3.zero, k * 90f, () => CityBuildings.Window(w, V(x * half, tall * 0.3f, half + 0.01f), 0f, 0.42f));
                        });
                        y += tall;
                    }
                    Door(w, s * 0.95f, 0.95f, c.accent, dark);
                    if (look == 2) { w.Of(Craft.Kind.Wood, Pale).Rod(V(0f, y, 0f), V(0f, y + s * 0.7f, 0f), 0.06f, 0.04f, 5); w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, y + s * 0.72f, 0f), Vector3.one * 0.13f, 8, 6); }
                    return y + 0.1f;
                }
                case Style.Pots:
                {
                    // Big pots with lids, painted round their bellies.
                    Foot(w, s * 0.85f, deep, Stone);
                    float k = look == 2 ? 1.3f : 1f;
                    int round = s > 2.5f ? 36 : 24;
                    w.Of(Craft.Kind.Painted, Color.Lerp(walls, Brick, 0.28f)).Lathe(Vector3.zero, round, (0f, s * 0.72f), (s * 0.22f * k, s * 0.98f), (s * 0.55f * k, s * 1.14f), (s * 0.85f * k, s * 1.12f), (s * 1.15f * k, s * 0.92f), (s * 1.35f * k, s * 0.7f), (s * 1.45f * k, s * 0.72f), (s * 1.52f * k, s * 0.84f));
                    foreach (var (y0, y1, r) in new[] { (0.36f, 0.45f, 1.09f), (0.97f, 1.06f, 1.075f) }) w.Of(Craft.Kind.Painted, main).Round(Vector3.up * s * y0 * k, round, (0f, s * (r - 0.1f)), (0.01f, s * r), (s * (y1 - y0) * k, s * (y0 < 0.5f ? r + 0.045f : r - 0.06f)), (s * (y1 - y0) * k + 0.01f, s * (r - 0.1f)));
                    // Points all round between the two bands.
                    for (int i = 0; i < 14; i++) { float a = i * 360f / 14f + 12.8f; w.Of(Craft.Kind.Painted, i % 2 == 0 ? main : c.accent); float r = s * 1.165f; w.Flat(Vector3.up * s * 0.7f * k, Way(a - 8f) * r + Vector3.up * s * 0.52f * k, Way(a + 8f) * r + Vector3.up * s * 0.52f * k, Way(a) * r + Vector3.up * s * 0.8f * k); }
                    float lid = s * 1.5f * k;
                    w.Of(Craft.Kind.Painted, main).Round(Vector3.up * lid, round, (0f, s * 0.7f), (0.02f, s * 0.98f));
                    w.Lathe(Vector3.up * lid, round, (0.02f, s * 0.98f), (s * 0.1f, s * 1f), (s * 0.28f, s * 0.78f), (s * 0.42f, s * 0.42f), (s * 0.47f, s * 0.16f), (s * 0.55f, s * 0.13f));
                    w.Of(Craft.Kind.Painted, c.accent).Ball(Vector3.up * (lid + s * 0.66f), V(s * 0.2f, s * 0.17f, s * 0.2f), 12, 8);
                    // Two handles, or a spout that smokes.
                    foreach (float x in new[] { -1f, 1f })
                    {
                        if (look == 1 && x > 0f) { w.Of(Craft.Kind.Painted, main); Line(w, s * 0.13f, 9, V(s * 1.02f, s * 0.55f, 0f), V(s * 1.36f, s * 0.8f, 0f), V(s * 1.45f, s * 1.25f, 0f), V(s * 1.62f, s * 1.5f, 0f)); continue; }
                        w.Of(Craft.Kind.Painted, main);
                        Line(w, s * 0.085f, 7, V(x * s * 0.98f, s * 1.08f * k, 0f), V(x * s * 1.24f, s * 1.16f * k, 0f), V(x * s * 1.38f, s * 0.95f * k, 0f), V(x * s * 1.32f, s * 0.7f * k, 0f), V(x * s * 1.1f, s * 0.58f * k, 0f));
                    }
                    Door(w, s * 1.02f, 0.98f, c.accent, dark);
                    foreach (float a in new[] { 52f, -52f, 128f, -128f }) Window(w, a, s * 1.12f, s * 0.7f * k, 0.25f, dark);
                    return lid + s * 0.82f;
                }
                case Style.Lanterns:
                {
                    // Six sides of paper between posts: the whole house glows at night.
                    int floors = look == 2 ? 2 : 1;
                    // (A small one leans on it.)
                    if (look == 1) At(w, V(s * 0.92f, 0f, -s * 0.36f), 60f, () => House(w, Style.Lanterns, 0, s * 0.46f, deep, c));
                    Foot(w, s * 1.05f, deep, Stone, 6);
                    float y = 0.1f, r = s * 0.95f;
                    for (int f = 0; f < floors; f++)
                    {
                        float tall = s * (floors == 1 ? 1.35f : f == 0 ? 1.05f : 0.85f), here = r;
                        w.Of(Craft.Kind.Painted, walls).Round(Vector3.up * y, 6, (0f, here), (tall * 0.3f, here));
                        w.late = CityBuildings.Late(w, V(f, y, s)) * 0.6f;
                        w.Of(Craft.Kind.Painted, Color.Lerp(Lit, Cream, 0.35f), true).Round(Vector3.up * (y + tall * 0.3f), 6, (0f, here * 0.96f), (tall * 0.7f, here * 0.96f));
                        w.late = 0f;
                        w.Of(Craft.Kind.Wood, dark);
                        for (int i = 0; i < 6; i++)
                        {
                            Vector3 p = Quaternion.Euler(0f, i * 60f + 90f, 0f) * Vector3.forward * here, q = Quaternion.Euler(0f, i * 60f + 150f, 0f) * Vector3.forward * here;
                            w.Rod(p + Vector3.up * y, p + Vector3.up * (y + tall), 0.1f, -1f, 5);
                            foreach (float h in new[] { 0.3f, 0.64f }) w.Rod(p + Vector3.up * (y + tall * h), q + Vector3.up * (y + tall * h), 0.05f, -1f, 4);
                            var m = (p + q) * 0.5f;
                            w.Rod(m + Vector3.up * (y + tall * 0.3f), m + Vector3.up * (y + tall), 0.045f, -1f, 4);
                        }
                        y += tall;
                        bool top = f + 1 == floors;
                        w.Of(Craft.Kind.Painted, main).Round(Vector3.up * (y - 0.05f), 6, (0f, 0f), (0f, here * 1.28f), (0.12f, here * 1.3f), (s * 0.26f, here * (top ? 0.86f : 0.95f)), (s * (top ? 0.5f : 0.27f), here * (top ? 0.4f : 0.8f)), (s * (top ? 0.62f : 0.3f), top ? here * 0.3f : 0f), (s * (top ? 0.72f : 0.3f), 0f));
                        y += s * (top ? 0.66f : 0.2f);
                        r *= 0.74f;
                    }
                    // The ring it could be hung up by.
                    w.Of(Craft.Kind.Iron, Brass);
                    { var p = new Vector3[11]; for (int i = 0; i < 11; i++) { float a = i * Mathf.PI / 5f; p[i] = V(Mathf.Sin(a) * s * 0.17f, y + s * 0.17f + Mathf.Cos(a) * s * 0.17f, 0f); } Line(w, 0.055f, 5, p); }
                    Door(w, s * 0.86f, 0.9f, c.accent, dark);
                    return y;
                }
                case Style.Shells: return Shell(w, look, s, deep, c);
                default: return Bud(w, look, s, deep, c);
            }
        }

        /// A hill with a round door.
        static float Mound(Works w, int look, float s, float deep, CityBuildings.Colours c)
        {
            float r = s * 1.12f, high = s * (look == 2 ? 1.55f : 1.15f);
            var green = Color.Lerp(c.main, Leaf, 0.22f);
            Foot(w, r * 1.02f, deep, Earth, 18);
            w.Of(Works.Leaves, green).Lathe(Vector3.zero, s > 2.5f ? 32 : 20, Dome(r * 1.06f, high));
            if (look == 1) { w.Of(Craft.Kind.Stone, Earth).Round(V(-s * 0.9f, -deep, -s * 0.35f), 14, (0f, s * 0.7f), (deep, s * 0.66f)); w.Of(Works.Leaves, green).Round(V(-s * 0.9f, 0f, -s * 0.35f), 16, Dome(s * 0.68f, s * 0.72f)); At(w, V(-s * 0.9f, 0f, -s * 0.35f), -70f, () => Window(w, 0f, s * 0.6f, s * 0.32f, 0.22f, c.second)); }
            // Blossoms in their colour, thick on top.
            for (int i = 0; i < 16; i++) { float a = i * 137.5f, up = 0.45f + 0.5f * (i / 16f), k = Mathf.Sqrt(1f - up * up); w.Of(Craft.Kind.Painted, i % 3 == 0 ? Cream : i % 3 == 1 ? c.main : c.accent).Ball(Way(a) * r * 1.06f * k + Vector3.up * high * up, V(0.13f, 0.1f, 0.13f) * (0.8f + i % 4 * 0.15f), 6, 4); }
            // The front: a ring of stones round the door.
            At(w, V(0f, 0f, 0f), 0f, () =>
            {
                var was = w.at;
                w.at = was * Matrix4x4.TRS(V(0f, 0.86f, s * 0.6f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                w.Of(Craft.Kind.Painted, c.walls).Round(Vector3.zero, 18, (0f, 1.12f), (s * 0.55f, 1.12f));
                w.at = was;
                w.Of(Craft.Kind.Stone, Color.Lerp(Stone, Cream, 0.3f));
                for (int i = 0; i < 13; i++) { float a = i * 2f * Mathf.PI / 13f; w.Ball(V(Mathf.Sin(a) * 1.06f, 0.86f + Mathf.Cos(a) * 1.06f, s * 1.15f), V(0.25f, 0.25f, 0.16f), 7, 5); }
            });
            Eye(w, V(0f, 0.86f, s * 1.17f), 0f, 0.72f, c.second, c.accent, false);
            Eye(w, V(0f, 1.15f, s * 1.22f), 0f, 0.16f, c.second, Lit);
            foreach (float a in new[] { 70f, -70f, 180f }) { float y = high * 0.4f; Window(w, a, r * 0.95f, y, 0.28f, c.second); }
            w.Of(Craft.Kind.Stone, Brick).Rod(V(s * 0.4f, high * 0.7f, -s * 0.35f), V(s * 0.46f, high + 0.55f, -s * 0.4f), 0.19f, 0.15f, 8);
            if (look == 2) { w.Of(Craft.Kind.Painted, c.walls).Round(Vector3.up * high * 0.9f, 12, (0f, s * 0.36f), (s * 0.45f, s * 0.34f)); w.Of(Works.Leaves, green).Round(Vector3.up * (high * 0.9f + s * 0.42f), 14, Dome(s * 0.5f, s * 0.34f)); for (int i = 0; i < 4; i++) Window(w, i * 90f, s * 0.33f, high * 0.9f + s * 0.24f, 0.15f, c.second); return high * 0.9f + s * 0.76f; }
            return high;
        }

        /// A snail's shell that somebody lives in.
        static float Shell(Works w, int look, float s, float deep, CityBuildings.Colours c)
        {
            float turns = look == 2 ? 3.1f : 2.6f, climb = s * (look == 2 ? 2.7f : look == 1 ? 1.5f : 2f);
            Foot(w, s * 0.98f, deep, Stone, 16);
            float Tube(float t) => s * 0.7f * Mathf.Pow(1f - t, 0.95f) + 0.035f;
            Vector3 Mid(float t) { float a = -t * turns * 2f * Mathf.PI, r = s * 0.6f * Mathf.Pow(1f - t, 1.1f); return V((Mathf.Cos(a) * r - s * 0.12f), Tube(t) * 0.9f + climb * Mathf.Pow(t, 1.9f), Mathf.Sin(a) * r); }
            Vector3 On(float u, float t) { var m = Mid(t); var out_ = V(m.x + s * 0.12f, 0f, m.z); out_ = out_.sqrMagnitude > 1e-6f ? out_.normalized : Vector3.right; float b = u * 2f * Mathf.PI, k = Tube(t); return m + out_ * Mathf.Cos(b) * k + Vector3.up * Mathf.Sin(b) * k; }
            w.Of(Craft.Kind.Painted, c.main).Skin(14, 46, On, Mid);
            // Pale bands that run along it to the tip.
            w.Of(Craft.Kind.Painted, Cream);
            // (Along its very edges, so that they never sink into it.)
            float thick = Mathf.Max(0.075f, s * 0.028f);
            foreach (float u in new[] { 1f / 14f, 3f / 14f }) { var p = new Vector3[44]; for (int i = 0; i < 44; i++) { float t = i / 46f; var q = On(u, t); p[i] = q + (q - Mid(t)).normalized * 0.005f; } for (int i = 0; i + 1 < 44; i++) w.Rod(p[i], p[i + 1], thick * (1f - i / 46f), -1f, 4); }
            // Its mouth looks to the street.
            var mouth = Mid(0f);
            At(w, V(mouth.x, 0f, mouth.z), 0f, () =>
            {
                Eye(w, V(0f, mouth.y, 0.08f), 0f, Tube(0f) * 0.9f, Cream, c.walls, false);
                Door(w, 0.2f, Mathf.Min(1f, s * 0.52f), c.accent, c.second);
                foreach (float x in new[] { -1f, 1f }) Eye(w, V(x * s * 0.46f, mouth.y * 1.15f, 0.22f), 0f, 0.12f, c.second, Lit);
            });
            foreach (var (u, t) in new[] { (0.02f, 0.12f), (0.02f, 0.2f), (0.02f, 0.29f), (0.03f, 0.42f), (0.03f, 0.52f) }) { var p = On(u, t); var d = p - Mid(t); Eye(w, p, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Min(0.24f, Tube(t) * 0.4f), c.second, Lit); }
            return Mid(1f).y;
        }

        /// Leaves that close round a room, as in a bud.
        static float Bud(Works w, int look, float s, float deep, CityBuildings.Colours c)
        {
            float high = s * (look == 2 ? 2.7f : look == 1 ? 1.8f : 2.05f);
            Foot(w, s * 0.9f, deep, Stone);
            // (A young one beside it.)
            if (look == 1) At(w, V(s * 1.1f, 0f, -s * 0.52f), 70f, () =>
            {
                Foot(w, s * 0.38f, deep, Stone, 10);
                w.Of(Craft.Kind.Painted, Color.Lerp(c.main, Leaf, 0.35f)).Lathe(Vector3.zero, 12, (0f, s * 0.36f), (s * 0.35f, s * 0.46f), (s * 0.62f, s * 0.4f));
                w.Of(Craft.Kind.Painted, Color.Lerp(c.main, Cream, 0.22f)).Lathe(Vector3.up * s * 0.6f, 12, (0f, s * 0.37f), (s * 0.24f, s * 0.24f), (s * 0.46f, s * 0.03f), (s * 0.5f, 0f));
                Window(w, 0f, s * 0.44f, s * 0.38f, 0.16f, c.second);
            });
            w.Of(Craft.Kind.Painted, c.walls).Lathe(Vector3.zero, 18, (0f, s * 0.86f), (s * 0.5f, s * 0.9f), (s * 1.1f, s * 0.78f), (high * 0.8f, s * 0.3f));
            var green = Color.Lerp(c.main, Leaf, 0.35f);
            for (int layer = 0; layer < 2; layer++)
            {
                bool outer = layer == 0;
                float up = high * (outer ? 0.72f : 1f), fat = outer ? 1.14f : 1f, half = outer ? 34f : 40f;
                for (int k = 0; k < 5; k++)
                {
                    float turn = k * 72f + (outer ? 36f : 72f);
                    // (Nothing grows over the door.)
                    float low = !outer && k == 4 ? s * 0.95f : 0f;
                    Vector3 On(float u, float t)
                    {
                        float y = Mathf.Lerp(low, up, t) / up;
                        float r = s * fat * (0.86f + 0.3f * Mathf.Sin(Mathf.Min(1f, y * 1.5f) * Mathf.PI * 0.6f)) * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(y, 2.6f)), 0.62f);
                        // (The tips bend outward.)
                        r += s * (outer ? 0.42f : 0.05f) * Mathf.Pow(y, 6f) + 0.02f;
                        float across = (u - 0.5f) * 2f, a = turn + across * half * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, 2.4f)), 0.75f);
                        return Way(a) * r * (1f + 0.05f * (1f - across * across)) + Vector3.up * y * up;
                    }
                    w.Of(Craft.Kind.Painted, outer ? green : k % 2 == 0 ? c.main : Color.Lerp(c.main, Cream, 0.22f)).Skin(6, 9, On, t => Vector3.up * up * t);
                    if (outer) w.Skin(4, 6, (u, t) => On(u, t) - Way(turn) * 0.03f, t => Way(turn) * s * 4f + Vector3.up * up * t);
                    w.Of(Craft.Kind.Painted, outer ? Color.Lerp(green, Cream, 0.35f) : Color.Lerp(c.main, Cream, 0.5f));
                    for (int i = 0; i < 6; i++) { Vector3 a = On(0.5f, i / 6.5f), b = On(0.5f, (i + 1) / 6.5f); w.Rod(a, b, 0.05f * (1f - i / 8f), -1f, 4); }
                }
            }
            Door(w, s * 1.05f, 0.92f, c.accent, c.second);
            foreach (float a in new[] { 72f, -72f, 144f, -144f }) Window(w, a, s * 1.12f, s * 0.72f, 0.24f, c.second);
            foreach (float a in new[] { 36f, 108f, 180f, -108f }) Window(w, a, s * (look == 2 ? 1.02f : 0.92f), high * 0.55f, 0.18f, c.second);
            return high;
        }

        // ---------- The hall ----------

        /// How big the house in the middle of the hall is, for each style, and which one.
        static readonly (int look, float s)[] middle = { (2, 3.05f), (2, 3.1f), (2, 2.75f), (2, 2.35f), (2, 3.5f), (2, 3.1f), (2, 3.15f), (2, 3f), (2, 3.3f), (2, 3.2f), (2, 3.05f), (2, 3.35f) };
        /// Where the pole of the flag begins.
        public const float Top = 11.2f, Plinth = 0.9f;

        public static void Hall(Works w, Style style, float deep, CityBuildings.Colours c)
        {
            // Broad steps, with a band in their colour.
            w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * deep, 30, (0f, 5.5f), (deep + 0.3f, 5.4f));
            w.Of(Works.Cobbles, Color.Lerp(Stone, Cream, 0.45f)).Round(Vector3.up * 0.3f, 30, (0f, 5.1f), (0.3f, 5.05f));
            w.Of(Craft.Kind.Painted, c.main).Round(Vector3.up * 0.6f, 30, (0f, 4.75f), (0.1f, 4.75f));
            w.Of(Works.Cobbles, Color.Lerp(Stone, Cream, 0.6f)).Round(Vector3.up * 0.7f, 30, (0f, 4.7f), (Plinth - 0.7f, 4.66f));
            var (look, s) = middle[(int)style];
            float high = 0f;
            At(w, Vector3.up * Plinth, 0f, () => { grand = 1.7f; high = Plinth + House(w, style, look, s, 0.2f, c); grand = 1f; });
            // Four small ones at its corners.
            for (int i = 0; i < 4; i++) At(w, Way(45f + i * 90f) * 4.2f + Vector3.up * 0.6f, 45f + i * 90f, () => House(w, style, i % 2, 0.92f, 0.4f, c));
            for (int i = 0; i < 4; i++) Lamp(w, style, Way(i * 90f + 14f) * 4.5f + Vector3.up * 0.65f, c, i * 90f + 14f);
            w.Of(Craft.Kind.Wood, Wood).Rod(Vector3.up * (high - 0.6f), Vector3.up * (Top + 0.4f), 0.16f, 0.12f, 7);
            w.Of(Craft.Kind.Iron, Brass).Round(Vector3.up * (high - 0.1f), 10, (0f, 0.3f), (0.12f, 0.3f), (0.25f, 0.16f));
        }

        // ---------- What stands about ----------

        /// The lamp by the street. Says how high its light is.
        public static float Lamp(Works w, Style style, Vector3 at, CityBuildings.Colours c, float yaw)
        {
            float y = 2.1f;
            var was = w.at;
            w.at = was * Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            switch (style)
            {
                case Style.Mounds: case Style.Caps: case Style.Buds:
                    // It grows, and glows.
                    w.Of(Craft.Kind.Painted, Color.Lerp(Leaf, c.main, 0.3f)); Line(w, 0.07f, 6, Vector3.zero, V(0f, 1f, 0.08f), V(0f, 1.75f, 0.02f), V(0f, 2.1f, -0.2f), V(0f, 2.1f, -0.42f));
                    w.Of(Craft.Kind.Painted, c.main).Round(V(0f, 1.9f, -0.46f), 12, (0f, 0.42f), (0.12f, 0.28f), (0.24f, 0.08f), (0.25f, 0f));
                    w.Of(Craft.Kind.Painted, Lit, true).Ball(V(0f, 1.8f, -0.46f), V(0.3f, 0.27f, 0.3f), 10, 6);
                    y = 1.9f;
                    break;
                case Style.Stilts: case Style.Keels: case Style.Tents:
                    // A pole with an arm, and a paper lamp on a string.
                    w.Of(Craft.Kind.Wood, Wood).Rod(Vector3.zero, V(0f, 2.7f, 0f), 0.08f, 0.06f, 6);
                    w.Rod(V(0f, 2.5f, 0.15f), V(0f, 2.62f, -0.75f), 0.045f, -1f, 5);
                    w.Rod(V(0f, 2.6f, -0.65f), V(0f, 2.35f, -0.65f), 0.015f, -1f, 3);
                    w.Of(Craft.Kind.Painted, Lit, true).Ball(V(0f, 2.06f, -0.65f), V(0.32f, 0.34f, 0.32f), 10, 7);
                    foreach (float h in new[] { 1.7f, 2.34f }) w.Of(Craft.Kind.Painted, c.main).Round(V(0f, h, -0.65f), 9, (0f, 0.13f), (0.08f, 0.13f));
                    break;
                case Style.Hives: case Style.Pots: case Style.Blocks:
                    // A pillar with a bowl of light.
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, Cream, 0.4f)).Round(Vector3.zero, 9, (0f, 0.24f), (0.15f, 0.17f), (1.5f, 0.13f), (1.6f, 0.2f));
                    w.Of(Craft.Kind.Painted, c.main).Round(Vector3.up * 1.6f, 12, (0f, 0.14f), (0.12f, 0.33f), (0.28f, 0.38f), (0.3f, 0.3f));
                    w.Of(Craft.Kind.Painted, Lit, true).Ball(Vector3.up * 1.98f, V(0.33f, 0.31f, 0.33f), 10, 6);
                    y = 2f;
                    break;
                default:
                    CityBuildings.Lantern(w, Vector3.zero, 2.3f, style == Style.Shells ? Color.Lerp(Cream, c.main, 0.3f) : Iron);
                    y = 2.5f;
                    break;
            }
            w.at = was;
            return y;
        }

        /// What fills the gaps round the square: 0 the foot of the statue, 1 a stall, 2 a tree, 3 a well, 4 a bed of flowers with benches. How much room it takes.
        public const float ThingRoom = 1.35f, StatueFoot = 1.1f;
        public static void Thing(Works w, int which, Style style, float deep, CityBuildings.Colours c)
        {
            switch (which)
            {
                case 0:
                    w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * deep, 16, (0f, 1.35f), (deep + 0.2f, 1.3f));
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, Cream, 0.45f)).Round(Vector3.up * 0.2f, 16, (0f, 1.05f), (0.12f, 0.95f), (0.72f, 0.92f), (0.78f, 1.02f), (0.9f, 1.02f));
                    w.Of(Craft.Kind.Iron, Brass).Box(V(0f, 0.42f, 0.9f), 0.8f, 0.36f, 0.12f);
                    break;
                case 1:
                    w.Of(Craft.Kind.Wood, Pale).Box(V(0f, -deep, 0f), 2.3f, deep + 0.85f, 1f);
                    w.Of(Craft.Kind.Cloth, c.main).Box(V(0f, 0.3f, 0.52f), 2.35f, 0.5f, 0.05f);
                    w.Of(Craft.Kind.Wood, Wood);
                    foreach (float x in new[] { -1.1f, 1.1f }) foreach (float z in new[] { -0.45f, 0.45f }) w.Rod(V(x, 0f, z), V(x, z < 0f ? 2.35f : 1.98f, z), 0.05f, -1f, 5);
                    CityBuildings.Awning(w, V(0f, 2.36f, -0.5f), 2.6f, 1.45f, 0.5f, c.main, Cream, 8);
                    for (int i = 0; i < 9; i++) w.Of(Craft.Kind.Painted, i % 3 == 0 ? c.accent : i % 3 == 1 ? new Color(0.95f, 0.72f, 0.28f) : new Color(0.62f, 0.75f, 0.3f)).Ball(V(-0.85f + i % 5 * 0.42f, 0.95f, i < 5 ? 0.22f : -0.15f), Vector3.one * 0.15f, 8, 5);
                    break;
                case 2:
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, Cream, 0.3f)).Round(Vector3.down * deep, 14, (0f, 1.15f), (deep + 0.45f, 1.1f), (deep + 0.47f, 0.9f), (deep + 0.3f, 0.88f));
                    w.Of(Craft.Kind.Stone, Earth).Round(Vector3.up * 0.3f, 12, (0f, 0.9f), (0.04f, 0.88f));
                    w.Of(Craft.Kind.Wood, Wood); Line(w, 0.14f, 7, V(0f, 0.3f, 0f), V(0.1f, 1.2f, 0f), V(-0.05f, 2f, 0.08f));
                    foreach (var (p, r) in new[] { (V(0f, 2.7f, 0f), 0.95f), (V(0.6f, 2.3f, 0.25f), 0.62f), (V(-0.6f, 2.35f, -0.1f), 0.66f), (V(0f, 2.3f, -0.6f), 0.6f) }) w.Of(Works.Leaves, Color.Lerp(Leaf, c.main, 0.3f)).Ball(p, V(r, r * 0.82f, r), 11, 7);
                    for (int i = 0; i < 9; i++) w.Of(Craft.Kind.Painted, i % 2 == 0 ? c.main : c.accent).Ball(V(0f, 2.62f, 0f) + Quaternion.Euler(i * 37f, i * 101f, 0f) * Vector3.forward * 0.93f, Vector3.one * 0.1f, 6, 4);
                    break;
                case 3:
                    w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * deep, 18, (0f, 1.15f), (deep + 0.6f, 1.08f), (deep + 0.62f, 0.86f), (deep + 0.4f, 0.84f));
                    w.Of(Craft.Kind.Painted, Water).Round(Vector3.up * 0.4f, 18, (0f, 0.86f), (0.02f, 0.86f));
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, Cream, 0.45f)).Lathe(Vector3.up * 0.3f, 14, (0f, 0.3f), (0.3f, 0.16f), (0.8f, 0.13f), (0.95f, 0.5f), (1.05f, 0.55f));
                    w.Of(Craft.Kind.Painted, Water).Ball(Vector3.up * 1.36f, V(0.46f, 0.12f, 0.46f), 12, 5);
                    w.Of(Craft.Kind.Painted, c.main).Ball(Vector3.up * 1.6f, V(0.2f, 0.3f, 0.2f), 10, 7);
                    break;
                default:
                    w.Of(Craft.Kind.Stone, Earth).Round(Vector3.down * deep, 14, (0f, 1.2f), (deep + 0.18f, 1.15f));
                    for (int i = 0; i < 12; i++)
                    {
                        var p = Way(i * 137.5f) * 1f * Mathf.Sqrt((i + 0.5f) / 12f);
                        w.Of(Works.Leaves, Leaf).Ball(p + Vector3.up * 0.3f, V(0.24f, 0.26f, 0.24f), 6, 4);
                        w.Of(Craft.Kind.Painted, i % 3 == 0 ? c.main : i % 3 == 1 ? c.accent : Cream).Ball(p + Vector3.up * 0.58f, V(0.16f, 0.11f, 0.16f), 7, 4);
                    }
                    break;
            }
        }

        /// Something small beside a house.
        public static void Garden(Works w, int which, CityBuildings.Colours c)
        {
            switch (which % 5)
            {
                case 0: // Flowers.
                    for (int i = 0; i < 5; i++) { var p = V((i - 2) * 0.32f, 0f, i % 2 * 0.25f); w.Of(Works.Leaves, Leaf).Ball(p + Vector3.up * 0.12f, V(0.22f, 0.24f, 0.22f), 6, 4); w.Of(Craft.Kind.Painted, i % 2 == 0 ? c.accent : Cream).Ball(p + Vector3.up * 0.38f, V(0.13f, 0.09f, 0.13f), 6, 4); }
                    break;
                case 1: // Barrels.
                    w.Of(Craft.Kind.Wood, Pale).Round(Vector3.down * 0.2f, 9, (0f, 0.28f), (0.6f, 0.36f), (1f, 0.28f));
                    w.Round(V(0.68f, -0.2f, 0.12f), 9, (0f, 0.24f), (0.45f, 0.3f), (0.8f, 0.24f));
                    break;
                case 2: // A round bush in a pot.
                    w.Of(Craft.Kind.Painted, c.main).Round(Vector3.down * 0.2f, 10, (0f, 0.25f), (0.6f, 0.36f), (0.62f, 0.28f));
                    w.Of(Works.Leaves, Color.Lerp(Leaf, c.main, 0.2f)).Ball(Vector3.up * 0.75f, Vector3.one * 0.46f, 9, 6);
                    break;
                case 3: // Firewood.
                    w.Of(Craft.Kind.Wood, Wood);
                    for (int i = 0; i < 6; i++) { float x = i < 3 ? (i - 1) * 0.27f : i < 5 ? (i - 3.5f) * 0.27f : 0f, y = 0.1f + (i < 3 ? 0f : i < 5 ? 0.23f : 0.46f); w.Rod(V(x, y, -0.45f), V(x, y, 0.45f), 0.13f, -1f, 6); w.Ball(V(x, y, 0.45f), V(0.12f, 0.12f, 0.03f), 6, 4); }
                    break;
                default: // A bench.
                    w.Of(Craft.Kind.Wood, Pale).Box(V(0f, 0.38f, 0f), 1.4f, 0.1f, 0.42f);
                    w.Of(Craft.Kind.Stone, Stone);
                    foreach (float x in new[] { -0.5f, 0.5f }) w.Box(V(x, -0.2f, 0f), 0.2f, 0.6f, 0.36f);
                    break;
            }
        }

        // ---------- The square ----------

        /// The colour of a stone of the square: j of n rings from the middle, i of m round it.
        public static Color Paved(Style style, int j, int n, int i, int m, CityBuildings.Colours c)
        {
            Color stone = Color.Lerp(new Color(0.8f, 0.7f, 0.58f), c.main, 0.06f), dark = Color.Lerp(new Color(0.5f, 0.43f, 0.4f), c.main, 0.12f), own = Color.Lerp(stone, c.main, 0.6f);
            if (j == n - 1) return dark;
            float turn = i / (float)m;
            bool on = ((int)style % 6) switch
            {
                0 => j % 3 == 1,                                                  // rings
                1 => i / 3 % 2 == 0 && j > n / 2,                                 // rays
                2 => (i / 2 + j) % 2 == 0,                                        // checks
                3 => Mathf.Repeat(turn * 5f + j * 0.16f, 1f) < 0.4f,              // a whirl
                4 => Mathf.Abs(Mathf.Repeat(turn * 10f, 1f) - 0.5f) * 2f > (j - n * 0.45f) / (n * 0.5f) == j < n - 2, // a star
                _ => j == n - 3 || j > n / 2 && i % 6 == 0
            };
            return on ? own : j % 2 == 0 ? stone : Color.Lerp(stone, dark, 0.3f);
        }
    }
}

using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What buildings look like that somebody has designed: each part drawn for itself (see HouseDesign.cs for what there is).
    public static partial class CityBuildings
    {
        /// The whole of it, in metres, as it stands in a city. look: homes get slightly different roofs.
        public static Works Model(HouseDesign d, int look = 0)
        {
            var w = new Works();
            var c = ColoursOf(d);
            if (d.Kind == CityKind.Home) c.main = Shade(c.main, look);
            float u = HouseDesign.Unit(d.Kind);
            // (From the ground up, so that it grows that way.)
            var order = new int[d.parts.Count];
            var high = new float[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                var p = d.parts[i];
                order[i] = i;
                high[i] = p.Is(HouseSlot.Room) ? d.Base(i) : p.on < 0 ? 99f : d.Top(p.on) + (p.Is(HouseSlot.Roof) ? 0f : 0.01f);
            }
            System.Array.Sort(high, order);
            foreach (int i in order) { w.at = Matrix4x4.Scale(Vector3.one * u); Draw(w, d, i, c, Foot / u); }
            return w;
        }

        public static Colours ColoursOf(HouseDesign d) => new Colours { main = d.main, second = d.second, walls = d.walls, accent = Colours.Against(d.main) };

        /// Where smoke comes out of it, seen from its middle, in metres; null: nowhere.
        public static Vector3? Chimney(HouseDesign d)
        {
            foreach (var p in d.parts)
                if (p.id == "h-chimney") return (ChimneyAt(d, p) + Vector3.up * ChimneyHigh(d, p)) * HouseDesign.Unit(d.Kind);
            return null;
        }
        static Vector3 ChimneyAt(HouseDesign d, HousePart p)
        {
            var r = d.parts[p.on];
            var f = HouseDesign.FormOf(r);
            var o = f.round ? Vector3.ClampMagnitude(V(p.x, 0f, p.z), f.top * 0.72f) : V(Mathf.Clamp(p.x, -f.x * 0.72f, f.x * 0.72f), 0f, Mathf.Clamp(p.z, -f.z * 0.72f, f.z * 0.72f));
            return V(r.x, d.Top(p.on), r.z) + Quaternion.Euler(0f, r.turn, 0f) * o;
        }
        static float ChimneyHigh(HouseDesign d, HousePart p) => (0.55f + Mathf.Min(1.3f, d.RoofHigh(p.on)) * 0.75f) * Mathf.Sqrt(p.size);

        /// One part of it, in rooms (not metres). foot: how far down those on the ground reach.
        public static void Draw(Works w, HouseDesign d, int i, Colours c, float foot)
        {
            var p = d.parts[i];
            var was = w.at;
            switch (p.Def.slot)
            {
                case HouseSlot.Room:
                    w.at = was * Matrix4x4.TRS(V(p.x, d.Base(i), p.z), Quaternion.Euler(0f, p.turn, 0f), Vector3.one);
                    Room(w, p, HouseDesign.FormOf(p), c, foot);
                    if (d.Kind == CityKind.Tower && i == d.Peak) Fighting(w, HouseDesign.FormOf(p), c, 1f / HouseDesign.Unit(d.Kind));
                    break;
                case HouseSlot.Roof:
                {
                    // (On top of a tower stands the thrower.)
                    if (d.Kind == CityKind.Tower && p.on == d.Peak) break;
                    var r = d.parts[p.on];
                    w.at = was * Matrix4x4.TRS(V(r.x, d.Top(p.on), r.z), Quaternion.Euler(0f, r.turn, 0f), Vector3.one);
                    Roof(w, p, r, HouseDesign.FormOf(r), d.RoofHigh(p.on), d.Covered(p.on), c);
                    break;
                }
                case HouseSlot.Flag when p.id != "h-banner":
                {
                    var r = d.parts[p.on];
                    bool guarded = d.Kind == CityKind.Tower && p.on == d.Peak;
                    // (Beside the thrower, or beside the room above.)
                    var off = guarded || d.Covered(p.on) ? V(-0.82f, 0f, -0.45f) * HouseDesign.FormOf(r).x : Vector3.zero;
                    w.at = was * Matrix4x4.TRS(V(r.x, d.Top(p.on) + (off == Vector3.zero ? d.RoofHigh(p.on) - 0.12f : 0f), r.z) + off, Quaternion.identity, Vector3.one * p.size);
                    if (p.id == "h-pennant") Pennant(w, c); else Vane(w);
                    break;
                }
                case HouseSlot.Extra when p.id == "h-chimney":
                {
                    var a = ChimneyAt(d, p);
                    float h = ChimneyHigh(d, p), s = 0.21f * p.size;
                    w.at = was * Matrix4x4.Translate(a);
                    w.Of(Craft.Kind.Stone, Brick).Box(Vector3.down * 0.05f, s * 2f, h, s * 2f);
                    w.Box(V(0f, h - 0.12f, 0f), s * 2.6f, 0.12f, s * 2.6f);
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, h, 0f), 8, (0f, s * 0.7f), (0.14f, s * 0.55f));
                    break;
                }
                case HouseSlot.Lamp when p.id == "h-string":
                {
                    var r = d.parts[p.on];
                    w.at = was * Matrix4x4.TRS(V(r.x, d.Top(p.on), r.z), Quaternion.Euler(0f, r.turn, 0f), Vector3.one);
                    Lights(w, HouseDesign.FormOf(r), p.size);
                    break;
                }
                default:
                {
                    var (at, yaw) = d.Wall(p);
                    w.at = was * Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one * p.size);
                    OnWall(w, d, p, c, at.y / p.size, foot / p.size);
                    break;
                }
            }
            w.at = was;
        }

        static void Room(Works w, HousePart p, HouseDesign.Form f, Colours c, float foot)
        {
            bool ground = p.on < 0;
            var stone = Color.Lerp(Stone, c.walls, 0.35f);
            float y = f.lift, h = f.high;
            if (f.round)
            {
                int n = p.id == "h-eight" ? 8 : 20;
                var turned = w.at;
                // (A flat side to the front.)
                if (n == 8) w.at = turned * Matrix4x4.Rotate(Quaternion.Euler(0f, 22.5f, 0f));
                float a = f.foot, b = f.top;
                if (ground) w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * foot, n, (0f, a * 1.12f), (foot + 0.02f, a * 1.08f), (foot + 0.14f, a * 1.05f));
                else w.Of(Craft.Kind.Wood, c.second).Round(Vector3.down * 0.1f, n, (0f, a * 0.95f), (0.03f, a * 1.07f), (0.18f, a * 1.07f), (0.2f, a));
                w.Of(p.id == "h-tower" ? Craft.Kind.Stone : Craft.Kind.Painted, p.id == "h-tower" ? Color.Lerp(Stone, c.walls, 0.62f) : c.walls);
                if (p.id == "h-bell") w.Round(Vector3.zero, n, (0f, a), (h * 0.2f, a * 0.9f), (h * 0.5f, Mathf.Lerp(b, a, 0.3f)), (h * 0.8f, b), (h, b * 1.03f)); else w.Round(Vector3.zero, n, (0f, a), (h, b));
                w.Of(Craft.Kind.Stone, stone).Round(Vector3.up * 0.05f, n, (0f, a * 1.045f), (0.26f, a * 1.03f), (0.3f, a * 0.98f));
                w.Of(Craft.Kind.Wood, c.second).Round(Vector3.up * (h - 0.13f), n, (0f, b * 1.0f), (0.02f, b * 1.07f), (0.145f, b * 1.07f));
                if (n == 8) for (int k = 0; k < 8; k++) { var q = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * b; w.Box(q, 0.15f, h, 0.15f, k * 45f); }
                w.at = turned;
                return;
            }
            float x = f.x * 2f, z = f.z * 2f, s = p.size;
            if (y > 0f)
            {
                // Legs, with struts, and a floor on them.
                w.Of(Craft.Kind.Wood, Wood);
                foreach (float i in new[] { -1f, 1f }) foreach (float k in new[] { -1f, 1f })
                {
                    var top = V(i * f.x * 0.82f, y, k * f.z * 0.82f);
                    Beam(w, V(i * f.x * 0.98f, ground ? -foot : 0f, k * f.z * 0.98f), top, 0.11f * s);
                    Beam(w, V(i * f.x * 0.93f, y * 0.45f, k * f.z * 0.93f), V(0f, y, k * f.z * 0.82f), 0.055f * s, 5);
                    if (ground) w.Of(Craft.Kind.Stone, Stone).Round(V(i * f.x * 0.98f, -foot, k * f.z * 0.98f), 9, (0f, 0.3f * s), (foot + 0.12f, 0.24f * s));
                    w.Of(Craft.Kind.Wood, Wood);
                }
                w.Of(Craft.Kind.Wood, c.second).Box(V(0f, y - 0.14f, 0f), x + 0.34f, 0.16f, z + 0.34f);
            }
            else if (ground) w.Of(Craft.Kind.Stone, Stone).Box(Vector3.down * foot, x + 0.24f, foot + 0.1f, z + 0.24f);
            else w.Of(Craft.Kind.Wood, c.second).Box(Vector3.down * 0.08f, x + 0.2f, 0.18f, z + 0.2f);
            w.Of(Craft.Kind.Painted, c.walls).Box(V(0f, y, 0f), x, h, z);
            w.Of(Craft.Kind.Wood, c.second);
            foreach (float i in new[] { -1f, 1f }) foreach (float k in new[] { -1f, 1f }) w.Box(V(i * (f.x - 0.03f), y, k * (f.z - 0.03f)), 0.19f, h, 0.19f);
            w.Box(V(0f, y + h - 0.13f, 0f), x + 0.14f, 0.145f, z + 0.14f);
        }

        /// Battlements round the top, and the thrower that every tower has.
        static void Fighting(Works w, HouseDesign.Form f, Colours c, float metre)
        {
            var pale = Color.Lerp(Stone, c.walls, 0.6f);
            float y = f.Whole;
            Rim(w, f, y, 1.22f, 0.5f, pale, true);
            var was = w.at;
            w.at = was * Matrix4x4.TRS(V(0f, y + 0.12f, 0f), Quaternion.identity, Vector3.one * metre * Mathf.Clamp(Mathf.Min(f.x, f.z) * 0.85f, 0.6f, 0.95f));
            Thrower(w);
            w.at = was;
        }

        /// A flat top, a little wider than the room, with a low wall round it. notched: with gaps to shoot through.
        static void Rim(Works w, HouseDesign.Form f, float y, float wide, float high, Color stone, bool notched)
        {
            w.Of(Craft.Kind.Stone, stone);
            if (f.round)
            {
                float r = f.top * wide;
                w.Round(V(0f, y - 0.18f, 0f), 18, (0f, f.top * 1.02f), (0.2f, r), (0.32f, r));
                int n = notched ? 8 : 12;
                for (int k = 0; k < n; k++) w.Box(Quaternion.Euler(0f, k * 360f / n, 0f) * Vector3.forward * (r - 0.12f) + Vector3.up * (y + 0.12f), 2f * r * Mathf.Sin(Mathf.PI / n) * (notched ? 0.62f : 1.04f), high, 0.2f, k * 360f / n);
                return;
            }
            float x = f.x * wide, z = f.z * wide;
            w.Box(V(0f, y - 0.02f, 0f), x * 2f, 0.16f, z * 2f);
            foreach (float s in new[] { -1f, 1f })
            {
                if (!notched) { w.Box(V(0f, y + 0.12f, s * (z - 0.1f)), x * 2f, high, 0.2f); w.Box(V(s * (x - 0.1f), y + 0.12f, 0f), 0.2f, high, z * 2f - 0.38f); continue; }
                foreach (float t in new[] { -1f, 0f, 1f })
                {
                    w.Box(V(t * (x - 0.22f), y + 0.12f, s * (z - 0.1f)), 0.44f, high, 0.2f);
                    if (t == 0f) w.Box(V(s * (x - 0.1f), y + 0.12f, 0f), 0.2f, high, 0.44f);
                }
            }
        }

        static void Roof(Works w, HousePart p, HousePart room, HouseDesign.Form f, float high, bool covered, Colours c)
        {
            float x = f.x, z = f.z, s = p.size;
            var was = w.at;
            // Round ones fit a room with corners when they are stretched, with four sides.
            void Over(Craft.Kind k, Color colour, float y, params (float high, float wide)[] rings)
            {
                w.Of(k, colour);
                if (f.round) { w.Round(V(0f, y, 0f), 20, rings); return; }
                w.at = was * Matrix4x4.TRS(V(0f, y, 0f), Quaternion.identity, V(x / f.z, 1f, 1f)) * Matrix4x4.Rotate(Quaternion.Euler(0f, 45f, 0f));
                var four = new (float high, float wide)[rings.Length];
                for (int i = 0; i < four.Length; i++) four[i] = (rings[i].high, rings[i].wide * 1.38f);
                w.Round(Vector3.zero, 4, four);
                w.at = was;
            }
            float r = f.round ? f.top : f.z, o = 1f + 0.3f * s;
            switch (p.id)
            {
                case "h-point":
                    Over(Works.Tiles, c.main, -0.1f, (0f, r * o), (high * 0.2f, r * (0.3f + 0.45f * o)), (high * 0.55f, r * 0.44f * o * 0.9f), (high * 0.95f, r * 0.1f), (high, 0f));
                    Over(Craft.Kind.Wood, c.second, -0.2f, (0f, r * o * 0.95f), (0.02f, r * o * 1.015f), (0.12f, r * o * 1.015f), (0.13f, r * o * 0.98f));
                    if (!covered) Finial(w, V(0f, high - 0.18f, 0f), 0.75f);
                    break;
                case "h-saddle":
                {
                    if (f.round) { x = z = r * 0.92f; }
                    // (The ridge goes the long way.)
                    if (x > z) { w.at = was * Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f)); (x, z) = (z, x); }
                    Saddle(w, Vector3.down * 0.05f, x * 2f + 0.5f * s, high, z * 2f + 0.42f * s, c.main, c.walls, c.second);
                    break;
                }
                case "h-terrace":
                    Rim(w, f, 0f, 1.12f, 0.3f * s, Color.Lerp(Stone, c.walls, 0.5f), false);
                    if (covered) break;
                    w.Of(Works.Cobbles, Color.Lerp(Stone, c.walls, 0.35f));
                    if (f.round) w.Round(V(0f, 0.1f, 0f), 16, (0f, r * 0.98f), (0.05f, r * 0.98f)); else w.Box(V(0f, 0.1f, 0f), x * 1.96f, 0.05f, z * 1.96f);
                    break;
                case "h-dome":
                    Over(Craft.Kind.Stone, Color.Lerp(Stone, c.walls, 0.5f), -0.08f, (0f, r * 1.0f), (0.05f, r * 1.14f), (0.2f, r * 1.14f));
                    if (f.round) w.Of(Works.Tiles, c.main).Round(V(0f, 0.1f, 0f), 22, Dome(r * 1.04f, high));
                    else
                    {
                        w.at = was * Matrix4x4.TRS(V(0f, 0.1f, 0f), Quaternion.identity, V(x / z, 1f, 1f));
                        w.Of(Works.Tiles, c.main).Round(Vector3.zero, 22, Dome(z * 1.08f, high));
                        w.at = was;
                    }
                    w.Of(Craft.Kind.Iron, Brass);
                    var arc = Dome((f.round ? r * 1.05f : z * 1.09f), high * 1.012f);
                    for (int k = 0; k < 6; k++)
                    {
                        var out_ = Quaternion.Euler(0f, k * 60f + 30f, 0f) * Vector3.forward;
                        if (!f.round) out_.x *= x / z;
                        for (int i = 0; i + 2 < arc.Length; i += 2) Beam(w, out_ * arc[i].wide + Vector3.up * (0.1f + arc[i].high), out_ * arc[i + 2].wide + Vector3.up * (0.1f + arc[i + 2].high), 0.045f, 5);
                    }
                    if (!covered) Finial(w, V(0f, high + 0.05f, 0f), 0.8f);
                    break;
                case "h-onion":
                {
                    float m = Mathf.Min(x, z);
                    Over(Craft.Kind.Wood, c.second, -0.08f, (0f, r), (0.04f, r * 1.12f), (0.18f, r * 1.12f), (0.22f, r * 0.9f));
                    w.Of(Works.Tiles, c.main).Round(V(0f, 0.12f, 0f), 22, (0f, m * 0.82f), (high * 0.08f, m * 1.02f), (high * 0.18f, m * 1.12f), (high * 0.3f, m * 1.06f), (high * 0.44f, m * 0.78f), (high * 0.58f, m * 0.42f), (high * 0.74f, m * 0.18f), (high * 0.92f, m * 0.05f), (high * 0.95f, 0f));
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 0.1f + high * 0.17f, 0f), 22, (0f, m * 1.135f), (0.07f, m * 1.135f));
                    if (!covered) Finial(w, V(0f, high * 0.95f, 0f), 0.7f);
                    break;
                }
                case "h-garden":
                {
                    Rim(w, f, 0f, 1.12f, 0.2f * s, c.second, false);
                    w.Of(Craft.Kind.Stone, Earth);
                    if (f.round) w.Round(V(0f, 0.12f, 0f), 16, (0f, r), (0.08f, r)); else w.Box(V(0f, 0.12f, 0f), x * 2f, 0.08f, z * 2f);
                    for (int i = 0; i < 11; i++)
                    {
                        float a = i * 137.5f * Mathf.Deg2Rad, far = Mathf.Sqrt((i + 0.6f) / 11f) * (covered ? 1.08f : 0.95f);
                        if (covered) far = Mathf.Max(far, 0.9f);
                        var q = V(Mathf.Cos(a) * far * x, 0.22f, Mathf.Sin(a) * far * z);
                        float b = 0.2f + i * 7 % 5 * 0.035f;
                        w.Of(Works.Leaves, Color.Lerp(Leaf, new Color(0.5f, 0.66f, 0.25f), i % 3 * 0.4f)).Ball(q, V(b, b * 0.85f, b), 9, 6);
                        if (i % 2 == 0) for (int k = 0; k < 3; k++) w.Of(Craft.Kind.Painted, k == 0 ? Bloom : k == 1 ? Color.white : c.accent).Ball(q + Quaternion.Euler(0f, k * 120f + i * 40f, 0f) * V(b * 0.6f, b * 0.66f, 0f), Vector3.one * 0.06f, 6, 4);
                    }
                    if (!covered) Tree(w, V(x * 0.3f, 0.15f, -z * 0.3f), 0.62f, Leaf);
                    break;
                }
                default: // A tent.
                {
                    const int n = 12;
                    (float high, float wide)[] rings = { (-0.12f, o * 1.02f), (high * 0.16f, 0.86f), (high * 0.42f, 0.46f), (high * 0.72f, 0.18f), (high, 0.02f) };
                    float bx = f.round ? r : x * 1.16f, bz = f.round ? r : z * 1.16f;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n, b = (i + 1) * Mathf.PI * 2f / n;
                        w.Of(Craft.Kind.Cloth, i % 2 == 0 ? c.main : Cream);
                        Vector3 At(int k, float t) => V(Mathf.Cos(t) * rings[k].wide * bx, rings[k].high, Mathf.Sin(t) * rings[k].wide * bz);
                        for (int k = 0; k + 1 < rings.Length; k++)
                        {
                            Vector3 p0 = At(k, a), p1 = At(k, b), q1 = At(k + 1, b), q0 = At(k + 1, a);
                            w.Flat(Vector3.down * 3f, p0, p1, q1, q0);
                            if (k == 0) w.Flat(Vector3.up * 9f, p0, p1, q1, q0);
                        }
                        // (Its hem hangs down in points.)
                        var hem = (At(0, a) + At(0, b)) * 0.5f + Vector3.down * 0.26f;
                        w.Flat(Vector3.zero, At(0, a), At(0, b), hem);
                        w.Flat(hem * 9f, At(0, a), At(0, b), hem);
                    }
                    if (!covered) { w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, high + 0.05f, 0f), Vector3.one * 0.11f, 9, 6); }
                    break;
                }
            }
            w.at = was;
        }

        static void Pennant(Works w, Colours c)
        {
            w.Of(Craft.Kind.Wood, Wood).Round(Vector3.down * 0.1f, 6, (0f, 0.05f), (1.45f, 0.035f));
            w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 1.38f, 0f), Vector3.one * 0.08f, 8, 5);
            w.Of(Craft.Kind.Cloth, c.accent).Cloth(5, t => (V(0.03f + 0.95f * t, 0.82f + 0.2f * t, 0f), V(0.03f + 0.95f * t, 1.3f - 0.2f * t, 0f)), 0.12f);
        }

        /// A brass fish on a pole.
        static void Vane(Works w)
        {
            w.Of(Craft.Kind.Iron, Brass).Round(Vector3.down * 0.1f, 6, (0f, 0.045f), (1f, 0.03f));
            foreach (float a in new[] { 0f, 90f }) Beam(w, Quaternion.Euler(0f, a, 0f) * V(-0.24f, 0.5f, 0f), Quaternion.Euler(0f, a, 0f) * V(0.24f, 0.5f, 0f), 0.022f, 5);
            w.Ball(V(0.05f, 0.95f, 0f), V(0.34f, 0.17f, 0.07f), 12, 8);
            foreach (float s in new[] { -1f, 1f })
            {
                w.Flat(V(0f, 0.95f, -s * 9f), V(-0.24f, 0.95f, 0f), V(-0.56f, 1.18f, 0f), V(-0.46f, 0.95f, 0f), V(-0.56f, 0.72f, 0f));
                w.Flat(V(0f, 0.95f, -s * 9f), V(-0.06f, 1.09f, 0f), V(0.12f, 1.1f, 0f), V(-0.1f, 1.27f, 0f));
            }
            w.Of(Craft.Kind.Painted, Door_).Ball(V(0.24f, 1f, 0f), V(0.035f, 0.035f, 0.085f), 6, 4);
        }

        /// Little lights on a string, hanging in bows round a room.
        static void Lights(Works w, HouseDesign.Form f, float size)
        {
            Vector3 On(float a)
            {
                var d = V(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float far = f.round ? f.top * 1.16f : Mathf.Min(f.x / Mathf.Max(0.001f, Mathf.Abs(d.x)), f.z / Mathf.Max(0.001f, Mathf.Abs(d.z))) + 0.2f;
                return d * far;
            }
            const int n = 24;
            float Low(int i) => -0.3f - (i % 4 == 0 ? 0f : i % 4 == 2 ? 0.26f : 0.19f);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 p = On(a) + Vector3.up * Low(i), q = On(a + Mathf.PI * 2f / n) + Vector3.up * Low(i + 1);
                w.Of(Craft.Kind.Wood, Door_);
                Beam(w, p, q, 0.014f, 4);
                if (i % 4 != 0) w.Of(Craft.Kind.Painted, Lit, true).Ball(p + Vector3.down * 0.07f, V(0.065f, 0.085f, 0.065f) * size, 7, 5);
            }
        }

        /// Everything that hangs on a wall or stands before it: z is away from the wall. y: how high over the ground, foot: how far down the ground may be.
        static void OnWall(Works w, HouseDesign d, HousePart p, Colours c, float y, float foot)
        {
            var was = w.at;
            // (Its middle, not its foot.)
            void Down(float by) => w.at = was * Matrix4x4.Translate(Vector3.down * by);
            switch (p.id)
            {
                case "h-door": Leaf_(w, 0.9f, 1.42f, y); break;
                case "h-shade":
                    Leaf_(w, 0.9f, 1.42f, y);
                    Awning(w, V(0f, 1.68f, 0.02f), 1.4f, 0.72f, 0.28f, c.accent, Cream);
                    break;
                case "h-iron":
                    Leaf_(w, 1f, 1.45f, y);
                    w.Of(Craft.Kind.Iron, new Color(0.35f, 0.34f, 0.38f));
                    foreach (float h in new[] { 0.22f, 0.7f, 1.16f }) { w.Box(V(0f, h, 0.09f), 0.98f, 0.13f, 0.07f); foreach (float x in new[] { -0.36f, 0f, 0.36f }) w.Ball(V(x, h + 0.065f, 0.14f), Vector3.one * 0.045f, 6, 4); }
                    break;
                case "h-arch":
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, c.walls, 0.3f)).Box(V(0f, 0f, -0.03f), 1.56f, 1.15f, 0.14f);
                    w.at = was * Matrix4x4.TRS(V(0f, 1.15f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                    w.Round(Vector3.down * 0.1f, 20, (0f, 0.78f), (0.14f, 0.78f));
                    w.Of(Craft.Kind.Wood, c.accent).Round(Vector3.down * 0.05f, 20, (0f, 0.62f), (0.13f, 0.62f));
                    w.at = was;
                    w.Box(V(0f, 0f, 0.015f), 1.24f, 1.15f, 0.13f);
                    w.Of(Craft.Kind.Wood, Door_).Box(V(0f, 0f, 0.05f), 0.05f, 1.74f, 0.09f);
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float x in new[] { -0.14f, 0.14f }) w.Ball(V(x, 0.82f, 0.13f), Vector3.one * 0.06f, 7, 5);
                    if (y < 0.6f) w.Of(Craft.Kind.Stone, Stone).Box(V(0f, -0.14f, 0.36f), 1.6f, 0.18f, 0.6f); else Ladder(w, y);
                    break;
                case "h-window": Down(0.34f); Pretty(w, Vector3.zero, 0f, c, 0.52f, false); break;
                case "h-flowers": Down(0.34f); Pretty(w, Vector3.zero, 0f, c, 0.54f); break;
                case "h-eye":
                    w.at = was * Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f));
                    w.Of(Craft.Kind.Iron, Brass).Round(Vector3.down * 0.06f, 18, (0f, 0.36f), (0.12f, 0.36f), (0.13f, 0.3f));
                    w.Of(Craft.Kind.Painted, Lit, true).Round(Vector3.down * 0.04f, 18, (0f, 0.27f), (0.12f, 0.27f));
                    w.at = was;
                    w.Of(Craft.Kind.Iron, Brass).Box(V(0f, -0.28f, 0.09f), 0.04f, 0.56f, 0.03f);
                    w.Box(V(0f, -0.02f, 0.09f), 0.56f, 0.04f, 0.03f);
                    break;
                case "h-tall":
                    Down(0.6f);
                    var at = w.at;
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, c.walls, 0.3f)).Box(V(0f, -0.08f, -0.02f), 0.62f, 1.03f, 0.13f);
                    w.at = at * Matrix4x4.TRS(V(0f, 0.95f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                    w.Round(Vector3.down * 0.08f, 14, (0f, 0.31f), (0.13f, 0.31f));
                    w.Of(Craft.Kind.Painted, Lit, true).Round(Vector3.down * 0.05f, 14, (0f, 0.22f), (0.12f, 0.22f));
                    w.at = at;
                    w.Box(Vector3.zero, 0.44f, 0.95f, 0.14f);
                    w.Of(Craft.Kind.Wood, c.second).Box(V(0f, 0f, 0.06f), 0.04f, 1.14f, 0.05f);
                    w.Box(V(0f, 0.5f, 0.06f), 0.44f, 0.04f, 0.05f);
                    break;
                case "h-bay":
                    Down(0.5f);
                    w.at *= Matrix4x4.Rotate(Quaternion.Euler(0f, 22.5f, 0f));
                    w.Of(Craft.Kind.Wood, c.second).Round(V(0f, -0.42f, 0f), 8, (0f, 0.1f), (0.34f, 0.5f), (0.46f, 0.56f), (0.52f, 0.52f));
                    w.Of(Craft.Kind.Painted, Lit, true).Round(V(0f, 0.08f, 0f), 8, (0f, 0.46f), (0.72f, 0.46f));
                    w.Of(Craft.Kind.Wood, c.second);
                    for (int k = 0; k < 8; k++) w.Box(Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 0.47f + Vector3.up * 0.08f, 0.09f, 0.74f, 0.09f, k * 45f);
                    w.Of(Works.Tiles, c.main).Round(V(0f, 0.78f, 0f), 8, (0f, 0.66f), (0.2f, 0.4f), (0.46f, 0f));
                    break;
                case "h-balcony":
                {
                    // Its door is lit, the floor rests on two struts, and there is a rail round it.
                    w.Of(Craft.Kind.Wood, Door_).Box(V(0f, 0.04f, -0.02f), 0.74f, 1.2f, 0.12f);
                    w.Of(Craft.Kind.Painted, Lit, true).Box(V(0f, 0.1f, 0f), 0.56f, 1.06f, 0.12f);
                    w.Of(Craft.Kind.Wood, c.second).Box(V(0f, -0.08f, 0.36f), 1.5f, 0.13f, 0.86f);
                    foreach (float x in new[] { -0.55f, 0.55f }) Beam(w, V(x, -0.6f, 0.02f), V(x, -0.05f, 0.62f), 0.06f, 6);
                    w.Of(Craft.Kind.Wood, c.accent).Box(V(0f, 0.46f, 0.74f), 1.5f, 0.08f, 0.09f);
                    foreach (float x in new[] { -0.71f, 0.71f }) w.Box(V(x, 0.46f, 0.36f), 0.09f, 0.08f, 0.82f);
                    for (int k = 0; k < 7; k++) w.Box(V(-0.69f + k * 0.23f, 0.04f, 0.74f), 0.06f, 0.44f, 0.06f);
                    foreach (float x in new[] { -0.71f, 0.71f }) foreach (float z in new[] { 0.2f, 0.47f }) w.Box(V(x, 0.04f, z), 0.06f, 0.44f, 0.06f);
                    break;
                }
                case "h-steps":
                    w.Of(Craft.Kind.Stone, Stone);
                    if (y > 0.6f)
                    {
                        // (Up to a door high above the ground: a whole flight of them, with rails.)
                        int n = Mathf.CeilToInt(y / 0.3f);
                        for (int k = 0; k < n; k++) w.Box(V(0f, k == 0 ? -y - foot : -y + (k - 1f) * y / n, 0.55f + (n - k) * 0.13f), 1.15f, k == 0 ? foot + y / n : 2f * y / n, 0.16f);
                        w.Of(Craft.Kind.Wood, c.second).Box(V(0f, -0.12f, 0.38f), 1.3f, 0.12f, 0.76f);
                        foreach (float x in new[] { -0.6f, 0.6f })
                        {
                            Beam(w, V(x, -y + 0.55f, 0.55f + n * 0.13f), V(x, 0.6f, 0.7f), 0.045f, 6);
                            Beam(w, V(x, -y, 0.55f + n * 0.13f), V(x, -y + 0.6f, 0.55f + n * 0.13f), 0.045f, 6);
                            Beam(w, V(x, -0.1f, 0.7f), V(x, 0.62f, 0.7f), 0.045f, 6);
                        }
                        break;
                    }
                    for (int k = 0; k < 3; k++) w.Box(V(0f, -foot, 0.2f + k * 0.13f), 2.3f - k * 0.02f - (2 - k) * 0.4f, foot + 0.22f - k * 0.085f, 0.6f + k * 0.26f);
                    w.Of(Craft.Kind.Stone, Color.Lerp(Stone, c.walls, 0.35f));
                    foreach (float x in new[] { -0.98f, 0.98f }) { w.Box(V(x, -foot, 0.42f), 0.24f, foot + 0.42f, 0.5f); w.Ball(V(x, 0.54f, 0.42f), Vector3.one * 0.15f, 9, 6); }
                    break;
                case "h-ivy":
                    for (int k = 0; k < 15; k++)
                    {
                        // (It follows the wall, broad at the bottom.)
                        float up = k / 14f, wide = Mathf.Lerp(0.75f, 0.2f, up), x = Mathf.Sin(k * 2.4f) * wide;
                        var (on, yaw) = d.Wall(new HousePart { id = p.id, on = p.on, angle = p.angle + x * 38f, up = up * Mathf.Min(1f, 0.92f * p.size) });
                        var (mid, own) = d.Wall(p);
                        var here = Quaternion.Euler(0f, -own, 0f) * (on - mid) / p.size;
                        float b = 0.23f - up * 0.07f;
                        w.Of(Works.Leaves, Color.Lerp(Leaf, new Color(0.45f, 0.62f, 0.22f), k % 3 * 0.35f)).Ball(here, V(b * 1.25f, b, b * 0.7f), 8, 5);
                    }
                    break;
                case "h-wheel":
                    w.Of(Craft.Kind.Wood, Wood);
                    Beam(w, V(0f, 0f, -0.1f), V(0f, 0f, 0.42f), 0.1f);
                    Wheel(w, V(0f, 0f, 0.3f), 0.82f, 0.075f, c.second);
                    w.Of(Craft.Kind.Wood, Pale);
                    for (int k = 0; k < 8; k++) { var q = Quaternion.Euler(0f, 0f, k * 45f) * V(0f, 0.82f, 0f); w.at = was * Matrix4x4.TRS(q + V(0f, 0f, 0.3f), Quaternion.Euler(0f, 0f, k * 45f), Vector3.one); w.Box(V(0f, -0.1f, 0f), 0.05f, 0.24f, 0.34f); }
                    break;
                case "h-lamp":
                    DoorLamp(w, V(0f, -0.12f, -0.02f));
                    break;
                case "h-bowl":
                    w.at = was * Matrix4x4.Translate(V(0f, -y, 0.62f));
                    w.Of(Craft.Kind.Stone, Stone).Round(Vector3.down * foot, 10, (0f, 0.2f), (foot + 0.2f, 0.17f), (foot + 0.62f, 0.12f), (foot + 0.72f, 0.3f), (foot + 0.9f, 0.36f), (foot + 0.92f, 0.28f));
                    w.Of(Craft.Kind.Painted, new Color(1f, 0.55f, 0.2f), true).Round(V(0f, 0.88f, 0f), 9, (0f, 0.26f), (0.14f, 0.22f), (0.34f, 0.1f), (0.5f, 0f));
                    break;
                case "h-banner":
                    w.Of(Craft.Kind.Wood, Wood);
                    Beam(w, V(-0.36f, 0f, 0.09f), V(0.36f, 0f, 0.09f), 0.035f, 6);
                    for (int k = 0; k < 3; k++) foreach (float s in new[] { -9f, 9f })
                    {
                        float a = -0.3f + k * 0.2f, b = a + 0.2f;
                        w.Of(Craft.Kind.Cloth, k == 1 ? Cream : c.accent).Flat(V(0f, -0.5f, s), V(a, -0.02f, 0.09f), V(b, -0.02f, 0.09f), V(b, k == 1 ? -1.12f : k == 0 ? -1f : -0.86f, 0.11f), V(a, k == 1 ? -1.12f : k == 0 ? -0.86f : -1f, 0.11f));
                    }
                    break;
            }
            w.at = was;
        }

        /// A door, and what leads up to it.
        static void Leaf_(Works w, float wide, float high, float y)
        {
            w.Of(Craft.Kind.Wood, Wood).Box(V(0f, 0f, -0.04f), wide + 0.18f, high + 0.1f, 0.14f);
            w.Of(Craft.Kind.Wood, Door_).Box(V(0f, 0f, 0f), wide, high, 0.15f);
            w.Of(Craft.Kind.Iron, Brass).Ball(V(wide * 0.34f, high * 0.48f, 0.1f), Vector3.one * 0.055f, 7, 5);
            if (y < 0.6f) w.Of(Craft.Kind.Stone, Stone).Box(V(0f, -0.14f, 0.32f), wide + 0.35f, 0.18f, 0.55f);
            else Ladder(w, y);
        }

        static void Ladder(Works w, float y)
        {
            w.Of(Craft.Kind.Wood, Pale).Box(V(0f, -0.1f, 0.3f), 1.1f, 0.1f, 0.55f);
            foreach (float x in new[] { -0.3f, 0.3f }) Beam(w, V(x, -y - 0.4f, 1.15f), V(x, 0.1f, 0.5f), 0.05f, 6);
            int n = Mathf.Max(3, Mathf.RoundToInt(y / 0.27f));
            for (int k = 0; k < n; k++) { float t = (k + 0.5f) / n; Beam(w, V(-0.3f, Mathf.Lerp(-y, 0f, t), Mathf.Lerp(1.11f, 0.52f, t)), V(0.3f, Mathf.Lerp(-y, 0f, t), Mathf.Lerp(1.11f, 0.52f, t)), 0.035f, 5); }
        }
    }
}

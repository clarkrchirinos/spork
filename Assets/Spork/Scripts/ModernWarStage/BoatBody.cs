using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What a boat looks like: its hull, what moves it, and what stands in the middle of it. It floats with the water at height 0. All
    /// the weapons, armor and charms of the land vehicles fit on it as they are, for its hull comes out of the same formula.
    public partial class VehicleBody
    {
        /// A boat is made as big as a land vehicle, and then this much bigger. What it carries is packed close: this much smaller.
        public const float BoatSize = 2.1f, Packed = 0.56f;
        const int Tub = 20, Cutter = 21, Longboat = 22, Barge = 23;

        static float BoatLong(int body) => body switch { Tub => 5.1f, Cutter => 5.9f, Longboat => 6.5f, _ => 5.4f };
        /// Whether its end is cut off flat there (t: 0 behind, 1 in front).
        static bool Blunt(int body, float t) => body == Barge || body == Cutter && t < 0.5f || body == Twin || body == Raft;

        static Cut BoatAt(int body, float t)
        {
            float u = Mathf.Abs(t * 2f - 1f);
            float Taper(float x, float p) => Mathf.Sqrt(Mathf.Max(0.0006f, 1f - Mathf.Pow(Mathf.Clamp01(x), p)));
            switch (body)
            {
                case Tub: { float k = Taper(u, 3.4f); return new Cut { wide = 1.36f * k, up = 0.52f + 0.16f * u * u, down = 0.44f * Mathf.Lerp(0.35f, 1f, k), edge = 0.85f, top = 0.28f }; }
                case Cutter:
                {
                    float k = t < 0.42f ? Mathf.Lerp(0.74f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.42f)) : Taper((t - 0.42f) / 0.58f, 2.1f);
                    return new Cut { wide = 1.06f * k, up = 0.5f + 0.34f * t * t * t + 0.1f * (1f - t) * (1f - t), down = 0.46f * Mathf.Lerp(0.5f, 1f, k), edge = 1f, top = 0.28f };
                }
                case Longboat: { float k = Taper(u, 2.5f); return new Cut { wide = 0.98f * k, up = 0.42f + 0.62f * Mathf.Pow(u, 4f), down = 0.36f * Mathf.Lerp(0.3f, 1f, k), edge = 0.95f, top = 0.28f }; }
                default: { float k = Mathf.SmoothStep(1f, 0.16f, Mathf.InverseLerp(0.62f, 1f, u)); return new Cut { wide = 1.42f * (1f - 0.09f * Mathf.Pow(u, 5f)), up = 0.54f, down = 0.42f * k, edge = 0.35f, top = 0.2f }; }
            }
        }

        /// Armor sits on a boat's side above the water, not as far down as on land.
        static float Down(Shape s, float round) => s.body < Tub || s.Patched ? round : Mathf.Sign(round) * Mathf.LerpUnclamped(63f, 92f, (Mathf.Abs(round) - 88f) / 50f);

        /// Where the deck ends, all the way round: v from 0 to 1.
        static Vector3 Rim(Shape s, float v, float off = 0f)
        {
            v = Mathf.Repeat(v, 1f);
            const float side = 0.46f;
            float At(float t) => s.body == Ark ? Ends(t) : t;
            if (v < side) return s.On(At(v / side), 52f, off);
            if (v < 0.5f) return Vector3.Lerp(s.On(1f, 52f, off), s.On(1f, -52f, off), (v - side) / (0.5f - side));
            if (v < 0.5f + side) return s.On(At(1f - (v - 0.5f) / side), -52f, off);
            return Vector3.Lerp(s.On(0f, -52f, off), s.On(0f, 52f, off), (v - 0.5f - side) / (0.5f - side));
        }

        const float Bulwark = 0.17f;

        static void BoatHull(Works w, Design d, Shape s)
        {
            // (The great ship is bigger and rounder in front: it takes finer pieces to look as smooth, the shortest ones at its ends.)
            int body = s.body, fine = body == Ark ? 72 : 34, round = body == Ark ? 120 : 60;
            float At(float v) => body == Ark ? Ends(v) : v;
            Color main = d.main, low = Color.Lerp(d.second, Dark, 0.12f), deck = Color.Lerp(Pale, Cream, 0.32f);

            w.Of(Craft.Kind.Wood, deck).Skin(14, fine, (u, v) => s.On(At(v), Mathf.Lerp(-52f, 52f, u)), v => s.Core(At(v)));
            foreach (float a in new[] { 1f, -1f }) w.Of(Craft.Kind.Painted, main).Skin(10, fine, (u, v) => s.On(At(v), a * Mathf.Lerp(50f, 91f, u)), v => s.Core(At(v)));
            bool floats = body == Twin || body == Raft;
            if (floats) Floats(w, d, s); else w.Of(Craft.Kind.Painted, main).Skin(24, fine, (u, v) => s.On(At(v), Mathf.Lerp(91f, 269f, u)), v => s.Core(At(v)));

            foreach (float t in new[] { 0f, 1f })
            {
                if (!Blunt(body, t) || floats) continue;
                const int n = 28;
                var rim = new Vector3[n];
                for (int i = 0; i < n; i++) rim[i] = s.On(t, i * 360f / n);
                w.Of(Craft.Kind.Painted, main).Flat(s.Core(0.5f), rim);
                w.Of(Craft.Kind.Iron, Brass);
                Plate(w, s, t == 0f ? 0f : 0.965f, t == 0f ? 0.035f : 1f, 48f, 312f, 0.035f);
            }

            // The wall round the deck, with a rail of brass on it.
            var wall = body == Raft ? main : body == Barge ? Color.Lerp(d.second, Pale, 0.35f) : Color.Lerp(main, Cream, 0.72f);
            Vector3 Away(float v) { var p = Rim(s, v); return p + (p - s.Core(0.5f)) * 9f; }
            w.Of(Craft.Kind.Painted, wall).Skin(1, round, (u, v) => Rim(s, v) + Vector3.up * Mathf.Lerp(-0.06f, Bulwark, u), v => s.Core(0.5f));
            w.Skin(1, round, (u, v) => Rim(s, v, -0.05f) + Vector3.up * Mathf.Lerp(-0.06f, Bulwark, u), Away);
            w.Of(Craft.Kind.Iron, Brass);
            int parts = body == Ark ? 96 : 48;
            for (int i = 0; i < parts; i++)
            {
                Vector3 a = Rim(s, i / (float)parts, -0.025f) + Vector3.up * Bulwark, b = Rim(s, (i + 1f) / parts, -0.025f) + Vector3.up * Bulwark;
                if ((a - b).sqrMagnitude > 1e-5f) w.Rod(a, b, 0.04f, -1f, 5);
            }
            // A belt at the water, and hoops.
            foreach (float a in new[] { 1f, -1f })
            {
                if (floats) break;
                w.Of(Craft.Kind.Iron, body == Barge ? Iron : Brass);
                if (body == Ark) Line(w, 48, x => s.On(Ends(x), 91f * a), 0.05f, -1f, 7); else Plate(w, s, 0.015f, 0.985f, 85f * a, 90f * a, 0.035f);
                foreach (float t in new[] { 0.2f, 0.5f, 0.8f }) Plate(w, s, t - 0.01f, t + 0.01f, 54f * a, 128f * a, 0.03f);
                w.Of(Craft.Kind.Painted, Color.Lerp(main, Color.black, 0.2f));
                if (body == Ark) Line(w, 48, x => s.On(Ends(x), 56f * a), 0.035f, -1f, 6); else Plate(w, s, 0.02f, 0.98f, 53f * a, 58f * a, 0.03f);
            }

            // The bow (and what the longboat has at both ends).
            foreach (float t in new[] { 0f, 1f })
            {
                if (Blunt(body, t)) continue;
                float way = t * 2f - 1f;
                w.Of(Craft.Kind.Wood, Color.Lerp(low, Pale, 0.45f));

                Vector3 foot = s.On(t, 180f) + V(0f, 0.02f, 0f), top = s.On(t, 0f) + V(0f, Bulwark, 0.04f * way);
                w.Rod(foot, top, 0.07f, 0.075f, 8);

                if (body != Longboat) { if (t > 0.5f) w.Of(Craft.Kind.Iron, Brass).Ball(top + V(0f, 0.06f, 0f), Vector3.one * 0.12f, 10, 7); continue; }
                // It rolls up like a snail's house.
                var p = top;
                for (int i = 0; i < 17; i++)
                {
                    float a = i * 0.42f, r = 0.4f * (1f - i / 20f);
                    var q = top + V(0f, Mathf.Sin(a) * r + i * 0.005f, way * (-0.4f + Mathf.Cos(a) * r));
                    if (i > 0) w.Rod(p, q, Mathf.Lerp(0.085f, 0.03f, (i - 1) / 16f), Mathf.Lerp(0.085f, 0.03f, i / 16f), 7);
                    p = q;
                }
                w.Of(Craft.Kind.Iron, Brass).Ball(p, Vector3.one * 0.075f, 8, 6);
            }

            // Woven balls hang at the broad ones, against bumping.
            if (body == Tub || body == Barge)
                foreach (float side in new[] { 1f, -1f })
                    foreach (float t in new[] { 0.14f, 0.35f, 0.65f, 0.86f })
                    {
                        var hook = s.On(t, 52f * side) + Vector3.up * Bulwark;
                        var ball = s.On(t, 82f * side, 0.1f);
                        w.Of(Craft.Kind.Reeds, Cream * 0.85f).Rod(hook, ball, 0.018f, -1f, 4);
                        w.Of(Craft.Kind.Reeds, Pale).Ball(ball, V(0.1f, 0.14f, 0.1f), 9, 6);
                    }
        }

        // ---------- What stands in the middle ----------

        /// Where the vehicles it carries stand, on a deck for so many (as the boat is made; see BoatSize).
        static Vector3 Seat(Shape s, int which, int of)
        {
            float z = of <= 1 ? -0.1f : -1.45f + which * 1.22f;
            return V(0f, s.On(0.5f + z / s.len, 0f).y + 0.1f, z);
        }

        static void Middle(Works w, string id, float size, Shape s, Design d)
        {
            if (id == "roundhouse" || id == "tent") { MiddleMore(w, id, size, s, d); return; }
            float top = s.On(0.5f, 0f).y;
            Color main = d.main, trim = Color.Lerp(d.second, Dark, 0.25f);
            switch (id)
            {
                case "ferry":
                case "cart":
                {
                    int n = id == "ferry" ? 3 : 1;
                    float half = 0.52f, z0 = Seat(s, 0, n).z - 0.62f, z1 = Seat(s, n - 1, n).z + 0.62f, y = top + 0.04f;
                    w.Of(Craft.Kind.Wood, trim).Box(V(0f, y - 0.06f, (z0 + z1) * 0.5f), half * 2f + 0.1f, 0.1f, z1 - z0 + 0.08f);
                    for (int i = 0; i < n * 6; i++) w.Of(Craft.Kind.Wood, Color.Lerp(Pale, Cream, i % 2 * 0.35f)).Box(V(0f, y + 0.02f, Mathf.Lerp(z0, z1, (i + 0.5f) / (n * 6f))), half * 2f, 0.05f, (z1 - z0) / (n * 6f) * 0.88f);
                    foreach (float side in new[] { 1f, -1f })
                    {
                        // A low fence, with a lamp at each corner.
                        for (int i = 0; i <= n * 2; i++) w.Of(Craft.Kind.Wood, main).Rod(V(side * half, y, Mathf.Lerp(z0, z1, i / (n * 2f))), V(side * half, y + 0.3f, Mathf.Lerp(z0, z1, i / (n * 2f))), 0.035f, 0.03f, 6);
                        w.Of(Craft.Kind.Reeds, Cream).Rod(V(side * half, y + 0.26f, z0), V(side * half, y + 0.26f, z1), 0.022f, -1f, 5);
                        w.Rod(V(side * half, y + 0.15f, z0), V(side * half, y + 0.15f, z1), 0.022f, -1f, 5);
                        foreach (float z in new[] { z0, z1 })
                        {
                            w.Of(Craft.Kind.Painted, Lit, true).Ball(V(side * half, y + 0.36f, z), Vector3.one * 0.06f, 8, 6);
                            w.Of(Craft.Kind.Iron, Brass).Round(V(side * half, y + 0.4f, z), 8, (0f, 0.07f), (0.05f, 0f));
                        }
                    }
                    break;
                }
                case "cabin":
                {
                    w.at = Matrix4x4.TRS(V(0f, top - 0.02f, -0.35f), Quaternion.identity, Vector3.one * size);
                    float wide = Mathf.Min(1.15f, s.Wide(0.44f) * 1.25f), deep = 1.35f;
                    w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.45f)).Box(Vector3.zero, wide, 0.62f, deep);
                    w.Of(Craft.Kind.Wood, trim);
                    foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) w.Box(V(x * wide * 0.5f, 0f, z * deep * 0.5f), 0.1f, 0.66f, 0.1f);
                    // A roof like the back of a turtle.
                    w.Of(Craft.Kind.Painted, main).Skin(16, 16, (u, v) => { float a = Mathf.Lerp(-90f, 90f, u) * Mathf.Deg2Rad, k = Mathf.Sqrt(Mathf.Max(0.001f, 1f - Mathf.Pow(Mathf.Abs(v * 2f - 1f), 4f))); return V(Mathf.Sin(a) * (wide * 0.5f + 0.14f) * Mathf.Lerp(0.6f, 1f, k), 0.6f + Mathf.Cos(a) * 0.36f * k, (v - 0.5f) * (deep + 0.3f)); }, v => V(0f, 0.3f, (v - 0.5f) * deep * 0.6f));
                    w.Of(Craft.Kind.Wood, trim).Box(V(0f, 0.575f, 0f), wide + 0.22f, 0.05f, deep + 0.2f);
                    w.Of(Craft.Kind.Iron, Brass).Rod(V(0f, 0.95f, -0.5f), V(0f, 0.95f, 0.5f), 0.03f, -1f, 6);
                    foreach (float side in new[] { 1f, -1f })
                        foreach (float z in new[] { -0.36f, 0.36f })
                        {
                            w.Of(Craft.Kind.Iron, Brass).Box(V(side * wide * 0.5f, 0.2f, z), 0.06f, 0.3f, 0.34f);
                            w.Of(Craft.Kind.Painted, Lit, true).Box(V(side * (wide * 0.5f + 0.02f), 0.24f, z), 0.05f, 0.22f, 0.26f);
                        }
                    w.Of(Craft.Kind.Painted, Color.Lerp(main, Cream, 0.6f)).Box(V(0f, 0f, deep * 0.5f), 0.36f, 0.5f, 0.07f);
                    w.Of(Craft.Kind.Iron, Brass).Ball(V(0.11f, 0.25f, deep * 0.5f + 0.05f), Vector3.one * 0.03f, 6, 4);
                    w.at = Matrix4x4.identity;
                    break;
                }
                case "nest":
                {
                    w.at = Matrix4x4.TRS(V(0f, top - 0.05f, -0.45f), Quaternion.identity, Vector3.one * Mathf.Lerp(1f, size, 0.6f));
                    w.Of(Craft.Kind.Wood, trim).Round(Vector3.zero, 12, (0f, 0.24f), (0.12f, 0.2f), (0.14f, 0.1f));
                    w.Rod(Vector3.zero, V(0f, 2.75f, 0f), 0.09f, 0.05f, 9);
                    w.Of(Craft.Kind.Reeds, Pale).Round(V(0f, 1.95f, 0f), 14, (0f, 0.12f), (0.05f, 0.27f), (0.36f, 0.34f), (0.4f, 0.35f), (0.4f, 0.3f), (0.12f, 0.24f));
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 2.18f, 0f), 14, (0f, 0.3f), (0.005f, 0.345f), (0.05f, 0.35f), (0.055f, 0.3f));
                    w.Ball(V(0f, 2.78f, 0f), Vector3.one * 0.07f, 8, 6);
                    // (Somebody looks through a long glass.)
                    w.Of(Craft.Kind.Iron, Copper).Rod(V(0.12f, 2.42f, 0f), V(0.17f, 2.55f, 0.42f), 0.05f, 0.075f, 9);
                    w.Of(Craft.Kind.Reeds, Cream * 0.9f);
                    if (!one) foreach (float x in new[] { 1f, -1f })
                    {
                        Vector3 a = V(x * s.Wide(0.42f) * 0.85f, 0.12f, -0.18f), b = V(x * s.Wide(0.42f) * 0.85f, 0.12f, 0.18f), up = V(x * 0.1f, 1.95f, 0f);
                        w.Rod(a, up, 0.016f, -1f, 4); w.Rod(b, up, 0.016f, -1f, 4);
                        for (int i = 1; i < 8; i++) w.Rod(Vector3.Lerp(a, up, i / 9f), Vector3.Lerp(b, up, i / 9f), 0.013f, -1f, 4);
                    }
                    w.at = Matrix4x4.identity;
                    break;
                }
            }
        }

        // ---------- What moves it ----------

        static readonly float[] Rowers = { 0.22f, 0.38f, 0.54f, 0.7f };
        const float PaddleAt = 0.4f;

        static float PaddleBig(DesignPart p) => 0.62f * Mathf.Lerp(1f, p.size, 0.6f);
        static Vector3 PaddleHub(Shape s, DesignPart p, float side) => V(side * (s.Wide(PaddleAt) + 0.27f), 0.3f * Mathf.Lerp(1f, p.size, 0.6f), (PaddleAt - 0.5f) * s.len);
        static Vector3 Funnel(Shape s, DesignPart p, float side) => p.id == "paddles" ? PaddleHub(s, p, side) + V(0f, PaddleBig(p) + 0.05f, 0f) : V(side * s.Wide(0.13f) * 0.6f, s.On(0.13f, 0f).y, (0.13f - 0.5f) * s.len);

        /// What stands still of it.
        static void Rig(Works w, Shape s, DesignPart p, Design d)
        {
            if (RigMore(w, s, p, d)) return;
            Color trim = Color.Lerp(d.second, Dark, 0.25f);
            void Pipe(Vector3 at, float high)
            {
                w.Of(Craft.Kind.Iron, Copper).Round(at - Vector3.up * 0.06f, 12, (0f, 0.15f), (0.1f, 0.14f), (0.14f, 0.1f), (high, 0.095f), (high + 0.01f, 0.13f), (high + 0.12f, 0.15f), (high + 0.13f, 0.09f));
                w.Of(Craft.Kind.Painted, Color.Lerp(d.main, Cream, 0.6f)).Round(at + Vector3.up * high * 0.55f, 12, (0f, 0.09f), (0.005f, 0.11f), (0.12f, 0.11f), (0.125f, 0.09f));
            }
            // (A mast stands on both its legs.)
            foreach (float side in p.id == "sails" ? Both : Sides)
                switch (p.id)
                {
                    case "oars":
                        foreach (float t in Some(Rowers)) w.Of(Craft.Kind.Iron, Brass).Ball(s.On(t, 52f * side) + Vector3.up * (Bulwark + 0.03f), Vector3.one * 0.075f, 8, 6);
                        break;
                    case "paddles":
                    {
                        // A house over the wheel.
                        var hub = PaddleHub(s, p, side);
                        float r = PaddleBig(p) + 0.09f, half = 0.25f;
                        Vector3 Arc(float a, float x, float far) => hub + V(x, Mathf.Cos(a) * far, Mathf.Sin(a) * far);
                        w.Of(Craft.Kind.Painted, d.main).Skin(3, 18, (u, v) => Arc(Mathf.Lerp(-1.6f, 1.6f, v), Mathf.Lerp(-half, half, u), r), v => hub);
                        w.Of(Craft.Kind.Painted, Color.Lerp(d.main, Color.black, 0.3f)).Skin(3, 18, (u, v) => Arc(Mathf.Lerp(-1.6f, 1.6f, v), Mathf.Lerp(-half, half, u), r - 0.03f), v => hub + (Arc(Mathf.Lerp(-1.6f, 1.6f, v), 0f, r) - hub) * 9f);
                        // Its outer side is a half rose of boards.
                        for (int i = 0; i < 9; i++)
                        {
                            float a = Mathf.Lerp(-1.6f, 1.6f, i / 9f), b = Mathf.Lerp(-1.6f, 1.6f, (i + 1f) / 9f);
                            w.Of(Craft.Kind.Wood, i % 2 == 0 ? Color.Lerp(Pale, Cream, 0.5f) : Color.Lerp(d.second, Pale, 0.3f));
                            w.Flat(hub, Arc(a, side * half, 0.34f), Arc(b, side * half, 0.34f), Arc(b, side * half, r), Arc(a, side * half, r));
                        }
                        w.Of(Craft.Kind.Iron, Brass);
                        for (int i = 0; i < 16; i++) w.Rod(Arc(Mathf.Lerp(-1.6f, 1.6f, i / 16f), side * half, r), Arc(Mathf.Lerp(-1.6f, 1.6f, (i + 1f) / 16f), side * half, r), 0.035f, -1f, 5);
                        w.Rod(one ? hub : V(side * s.Wide(PaddleAt) * 0.8f, hub.y, hub.z), hub + V(side * (half + 0.05f), 0f, 0f), 0.08f, -1f, 8);
                        if (one) break;
                        Pipe(Funnel(s, p, side), 0.7f);
                        break;
                    }
                    case "sails":
                    {
                        // The mast stands with a leg on each side, so that there is room below it.
                        float k = Mathf.Lerp(1f, p.size, 0.7f);
                        var foot = s.On(0.5f, 46f * side);
                        var top = V(0f, foot.y + 3.35f * k, -0.12f);
                        w.Of(Craft.Kind.Wood, trim).Rod(foot, top, 0.085f, 0.055f, 9);
                        w.Of(Craft.Kind.Iron, Brass).Round(foot - Vector3.up * 0.03f, 10, (0f, 0.15f), (0.09f, 0.13f));
                        if (!one) w.Of(Craft.Kind.Reeds, Cream * 0.85f).Rod(top - V(0f, 0.08f, 0f), s.On(side > 0f ? 0.94f : 0.06f, 0f) + Vector3.up * Bulwark, 0.016f, -1f, 4);
                        if (side < 0f) break;
                        w.Of(Craft.Kind.Iron, Brass).Ball(top, Vector3.one * 0.11f, 9, 6);
                        float low = foot.y + 1.05f * k, high = foot.y + 2.85f * k, wide = 1.5f * k;
                        w.Of(Craft.Kind.Wood, Pale).Rod(V(-wide * 0.86f, high, -0.02f), V(wide * 0.86f, high, -0.02f), 0.05f, -1f, 7);
                        w.Rod(V(-wide, low, 0.06f), V(wide, low, 0.06f), 0.05f, -1f, 7);
                        // The sail, blown full, in stripes.
                        const int rows = 5;
                        for (int i = 0; i < rows; i++)
                        {
                            float a = i / (float)rows, b = (i + 1f) / rows;
                            Vector3 On(float x, float y) => V(Mathf.Lerp(-1f, 1f, x) * Mathf.Lerp(wide * 0.97f, wide * 0.83f, y), Mathf.Lerp(low, high, y), 0.05f + 0.62f * k * Mathf.Sin(x * Mathf.PI) * Mathf.Sin(Mathf.Lerp(0.16f, 0.94f, y) * Mathf.PI));
                            w.Of(Craft.Kind.Cloth, i % 2 == 0 ? d.main : Color.Lerp(d.main, Cream, 0.85f)).Cloth(12, t => (On(t, a), On(t, b)), 0f);
                        }
                        break;
                    }
                    case "screws":
                    {
                        // Copper pipes along the stern lead to them.
                        float r = 0.34f * p.size;
                        Vector3 hub = Screw(s, p, side);
                        if (one) { w.Of(Craft.Kind.Iron, Copper).Rod(hub + V(0f, 0f, 0.6f), hub, 0.1f, 0.08f, 9); w.Of(Craft.Kind.Iron, Brass).Ball(hub + V(0f, 0f, 0.6f), Vector3.one * 0.11f, 9, 6); break; }
                        w.Of(Craft.Kind.Iron, Copper).Rod(s.On(0.2f, 100f * side), hub, 0.09f, 0.075f, 9);
                        w.Of(Craft.Kind.Iron, Brass).Rod(V(hub.x, hub.y + r * 0.9f, hub.z + 0.05f), V(hub.x * 0.9f, s.On(0.03f, 0f).y, hub.z + 0.3f), 0.04f, -1f, 6);
                        Pipe(Funnel(s, p, side), 0.85f);
                        break;
                    }
                }
        }

        static Vector3 Screw(Shape s, DesignPart p, float side) => V(side * Mathf.Max(0.3f, s.Wide(0.06f) * 0.62f), -0.12f, -s.len * 0.5f - 0.14f);

        void Drives(string key, Shape s, DesignPart p, Design d, bool apart)
        {
            if (p.id == "boat-jets" || p.id == "boat-rocket" || p.id == "sails") return;
            var mesh = Mesh(key + "drive" + p.id, w => Driven(w, p, d));
            if (p.id == "boat-fan") { Add(FanHub(s, p.size), 1f, 0f); return; }
            if (p.id == "sternwheel") { Add(SternHub(s, p.size), 1f, 0f); return; }
            foreach (float side in new[] { 1f, -1f })
            {
                if (p.id == "paddles") Add(PaddleHub(s, p, side), side, 0f);
                else if (p.id == "screws") Add(Screw(s, p, side), side, 0f);
                else for (int i = 0; i < Rowers.Length; i++) Add(s.On(Rowers[i], 52f * side) + Vector3.up * (Bulwark + 0.05f), side, i * 0.05f);
            }
            void Add(Vector3 at, float side, float turn)
            {
                var t = Put(p.id, mesh, at, hull);
                movers.Add(new Mover { t = t, id = p.id, side = side, turn = turn, rest = at });
                if (apart) models.Add((p, t));
            }
        }

        /// What of it moves, round its own middle; for the right side.
        static void Driven(Works w, DesignPart p, Design d)
        {
            Color wood = Color.Lerp(d.second, Pale, 0.5f);
                switch (p.id)
                {
                    case "boat-fan": Airscrew(w, 0.9f * p.size, 5, d); break;
                    case "sternwheel": SternWheel(w, p.size, d); break;
                    case "oars":
                        // (It goes out to the right, and turns round the wall.)
                        w.Of(Craft.Kind.Wood, wood).Rod(V(-0.42f, 0.2f, 0f), V(1.15f * p.size, -0.52f, 0f), 0.035f, 0.03f, 6);
                        w.at = Matrix4x4.TRS(V(1.12f * p.size, -0.51f, 0f), Quaternion.Euler(0f, 0f, -24.6f), Vector3.one);
                        w.Of(Craft.Kind.Painted, d.main).Ball(V(0.2f, 0f, 0f), V(0.28f, 0.025f, 0.1f) * p.size, 12, 6);
                        w.at = Matrix4x4.identity;
                        break;
                    case "paddles":
                    {
                        float r = PaddleBig(p);
                        const int n = 10;
                        foreach (float x in new[] { -0.16f, 0.16f })
                            for (int i = 0; i < n; i++)
                            {
                                float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                                Vector3 A(float q, float f) => V(x, Mathf.Sin(q) * f, Mathf.Cos(q) * f);
                                w.Of(Craft.Kind.Iron, Iron).Rod(A(a, 0f), A(a, r * 0.95f), 0.025f, -1f, 5);
                                w.Of(Craft.Kind.Iron, Brass).Rod(A(a, r * 0.72f), A(b, r * 0.72f), 0.025f, -1f, 5);
                            }
                        for (int i = 0; i < n; i++)
                        {
                            w.at = Matrix4x4.Rotate(Quaternion.Euler(i * 360f / n, 0f, 0f));
                            w.Of(Craft.Kind.Wood, i % 2 == 0 ? wood : d.main).Box(V(0f, r * 0.68f, 0f), 0.4f, r * 0.32f, 0.045f);
                        }
                        w.at = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 90f));
                        w.Of(Craft.Kind.Iron, Brass).Round(Vector3.down * 0.22f, 10, (0f, 0f), (0.01f, 0.13f), (0.43f, 0.13f), (0.44f, 0f));
                        w.at = Matrix4x4.identity;
                        break;
                    }
                    case "screws":
                    {
                        float r = 0.36f * p.size;
                        w.Of(Craft.Kind.Iron, Brass);
                        w.at = Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f));
                        w.Round(V(0f, -0.1f, 0f), 10, (0f, 0.09f), (0.14f, 0.09f), (0.26f, 0f));
                        for (int i = 0; i < 4; i++)
                        {
                            w.at = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, i * 90f)) * Matrix4x4.TRS(V(0f, r * 0.55f, 0f), Quaternion.Euler(0f, 34f, 0f), Vector3.one);
                            w.Ball(Vector3.zero, V(0.15f * p.size, r * 0.5f, 0.03f), 9, 7);
                        }
                        w.at = Matrix4x4.identity;
                        break;
                    }
                }
        }

        /// A boat has come further: the oars pull, the wheels turn. (Metres as big as it is made.)
        void Sail()
        {
            foreach (var m in movers)
                switch (m.stand != null ? "" : m.id)
                {
                    case "oars":
                    {
                        float k = Mathf.Repeat(gone / 1.9f - m.turn, 1f) * 2f * Mathf.PI, on = gone == 0f ? 0f : 1f;
                        // (Back in the water, forward in the air.)
                        m.t.localRotation = Quaternion.Euler(0f, m.side > 0f ? 0f : 180f, 0f) * Quaternion.Euler(0f, Mathf.Cos(k) * 24f * m.side * on, 6f - Mathf.Sin(k) * 11f * on);
                        break;
                    }
                    case "boat-fan": m.t.localRotation = Quaternion.Euler(0f, 0f, gone * 300f); break;
                    case "sternwheel":
                    case "paddles": m.t.localRotation = Quaternion.Euler(gone / 0.6f * Mathf.Rad2Deg, 0f, 0f); break;
                    case "screws": m.t.localRotation = Quaternion.Euler(0f, 0f, gone * 260f * m.side); break;
                }
        }

        /// The place of one it carries, in the world; and how many places there are.
        public int Seats => design.Numbers().carries;
        public Vector3 SeatAt(int which)
        {
            var at = Seat(shape, which, Seats);
            var deck = design.Carrier;
            return hull.TransformPoint(deck != null && deck.free ? Moved(shape, design, deck).MultiplyPoint3x4(at) : at);
        }
    }
}

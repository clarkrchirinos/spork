using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The bodies and hulls that came later, four of each kind. All are plain shapes: a dome, a drum, a disc. They come out of the same
    /// formula as the first four, so that all the parts find their place on them.
    public partial class VehicleBody
    {
        const int Dome = 4, Gem = 5, Steps = 6, Balls = 7,
            Rhomb = Tub + 4, Twin = Tub + 5, Drop = Tub + 6, Raft = Tub + 7,
            Globe = Bumble + 4, Crate = Bumble + 5, Bunch = Bumble + 6, Delta = Bumble + 7,
            Egg = Ark + 4, Drum = Ark + 5, Cone = Ark + 6, Disc = Ark + 7;

        /// Round towards both ends: 1 in the middle (x 0), nearly 0 at x 1 and beyond.
        static float Oval(float x, float p) => Mathf.Sqrt(Mathf.Max(0.0006f, 1f - Mathf.Pow(Mathf.Clamp01(Mathf.Abs(x)), p)));

        // ---------- How they are bent ----------

        static float MoreLong(int body) => body switch
        {
            Dome => 3.7f, Gem => 4.4f, Steps => 4.2f, Balls => 5f, Rhomb => 6.2f, Twin => 5.6f, Drop => 6f, Raft => 5.2f,
            Globe => 2.6f, Crate => 3.8f, Bunch => 1.8f, Delta => 2.8f, Egg => 5.6f, Drum => 5.2f, Cone => 6.4f, _ => 5.4f
        };

        /// Where one step ends and the next begins, and how high each is.
        static readonly float[] StepAt = { 0f, 0.35f, 0.7f, 1f }, StepHigh = { 1.24f, 0.86f, 0.48f };
        const float Riser = 0.012f;

        static Cut MoreAt(int body, float t)
        {
            float u = Mathf.Abs(t * 2f - 1f);
            switch (body)
            {
                case Dome: { float k = Oval(u, 2f); return new Cut { wide = 1.25f * k, up = 1.2f * k, down = 0.36f * k, edge = 1f }; }
                case Gem: { float k = Mathf.Lerp(1f, 0.34f, u); return new Cut { wide = 1.32f * k, up = 0.84f, down = 0.5f, edge = 0.26f }; }
                case Steps:
                {
                    float up = StepHigh[0];
                    for (int i = 1; i < 3; i++) up = Mathf.Lerp(up, StepHigh[i], Mathf.InverseLerp(StepAt[i] - Riser, StepAt[i] + Riser, t));
                    return new Cut { wide = 0.98f, up = up, down = 0.5f, edge = 0.26f };
                }
                case Balls: { float x = (Mathf.Repeat(Mathf.Min(t, 0.9999f) * 3f, 1f) - 0.5f) * 2f, k = Mathf.Max(u > 0.7f ? 0.03f : 0.6f, Oval(x, 2f)); return new Cut { wide = 0.92f * k, up = 0.92f * k, down = 0.66f * k, edge = 1f }; }

                case Rhomb: { float k = Mathf.Lerp(1f, 0.05f, u); return new Cut { wide = 1.5f * k, up = 0.5f + 0.2f * u * u, down = 0.44f * Mathf.Lerp(0.4f, 1f, k), edge = 0.95f, top = 0.28f }; }
                // (Only the deck: its two floats are below.)
                case Twin: return new Cut { wide = 1.34f * (1f - 0.05f * Mathf.Pow(u, 6f)), up = 0.52f, down = -0.26f, edge = 0.3f, top = 0.2f };
                case Drop:
                {
                    float k = t < 0.62f ? Mathf.Lerp(0.03f, 1f, Mathf.Sin(t / 0.62f * Mathf.PI * 0.5f)) : Oval((t - 0.62f) / 0.38f, 2f);
                    return new Cut { wide = 1.28f * k, up = 0.5f + 0.16f * u * u, down = 0.48f * Mathf.Lerp(0.4f, 1f, k), edge = 1f, top = 0.28f };
                }
                case Raft: return new Cut { wide = 1.36f, up = 0.36f, down = 0.3f, edge = 0.3f, top = 0.18f };

                case Globe: { float k = Oval(u, 2f); return new Cut { wide = 0.98f * k, up = 0.98f * k, down = 0.86f * k, edge = 1f }; }
                case Crate: return new Cut { wide = 0.6f, up = 0.62f, down = 0.5f, edge = 0.24f };
                case Bunch: { float k = Oval(u, 3f); return new Cut { wide = 0.72f * k, up = 0.38f, down = 0.5f * Mathf.Lerp(0.6f, 1f, k), edge = 0.7f, top = 0.28f }; }
                case Delta: { float k = Oval(u, 2.6f); return new Cut { wide = 0.58f * k, up = 0.36f + 0.16f * u * u, down = 0.48f * Mathf.Lerp(0.3f, 1f, k), edge = 0.9f, top = 0.28f }; }

                case Egg: { float k = t < 0.58f ? Oval((0.58f - t) / 0.58f, 1.8f) : Oval((t - 0.58f) / 0.42f, 2f); return new Cut { wide = 1.45f * k, up = 1.35f * k, down = 1.2f * k, edge = 1f }; }
                case Drum: return new Cut { wide = 1.28f, up = 1.22f, down = 1.1f, edge = 1f };
                case Cone: { float k = Mathf.Lerp(1f, 0.02f, t); return new Cut { wide = 1.6f * k, up = 1.5f * k, down = 1.05f * k, edge = 1f }; }
                default: { float k = Oval(u, 2f); return new Cut { wide = 1.95f * k, up = 0.72f * k, down = 0.74f * k, edge = 1f }; }
            }
        }

        // ---------- What they have in common ----------

        /// A piece of a hull in one color, from t0 to t1, and from one side of it round to the other. ends: in short steps where it closes.
        static void Piece(Works w, Shape s, float t0, float t1, float a0, float a1, bool ends, int along = 36)
        {
            float T(float v) => Mathf.Lerp(t0, t1, ends ? Ends(v) : v);
            w.Skin(Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 7f)), along, (u, v) => s.On(T(v), Mathf.Lerp(a0, a1, u)), v => s.Core(T(v)));
        }
        /// A flat end.
        static void End(Works w, Shape s, float t)
        {
            const int n = 48;
            var rim = new Vector3[n];
            for (int i = 0; i < n; i++) rim[i] = s.On(t, i * 360f / n);
            w.Flat(s.Core(0.5f), rim);
        }
        /// A ring round it, or a part of one.
        static void Hoop(Works w, Shape s, float t, float half, float r) => Line(w, 40, x => s.On(t, Mathf.Lerp(-half, half, x), r * 0.3f), r, -1f, 7);
        /// A rail along both sides.
        static void Rail(Works w, Shape s, float t0, float t1, float round, float r) { foreach (float a in new[] { round, -round }) Line(w, 44, x => s.On(Mathf.Lerp(t0, t1, Ends(x)), a, r * 0.3f), r, -1f, 7); }

        // ---------- Land vehicles ----------

        static void LandMore(Works w, Design d, Shape s)
        {
            Color main = d.main, cream = Color.Lerp(main, Cream, 0.74f), dark = Color.Lerp(main, Color.black, 0.2f);
            void Hatch(float t)
            {
                w.at = Matrix4x4.Translate(s.On(t, 0f, -0.05f));
                w.Of(Craft.Kind.Iron, Brass).Round(Vector3.zero, 16, (0f, 0.34f), (0.13f, 0.33f), (0.15f, 0.27f));
                w.Of(Craft.Kind.Painted, dark).Round(V(0f, 0.13f, 0f), 16, (0f, 0.28f), (0.07f, 0.25f), (0.13f, 0.14f), (0.15f, 0f));
                w.Of(Craft.Kind.Iron, Brass).Rod(V(-0.1f, 0.25f, 0f), V(0.1f, 0.25f, 0f), 0.025f, -1f, 5);
                w.at = Matrix4x4.identity;
            }
            void Lamps(float t, float round)
            {
                foreach (float a in new[] { round, -round })
                {
                    w.at = Matrix4x4.TRS(s.On(t, a, 0.02f) + V(0f, 0.02f, 0.02f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.12f, 0f), 12, (0f, 0f), (0.04f, 0.09f), (0.2f, 0.135f), (0.22f, 0.11f));
                    w.Of(Craft.Kind.Painted, Lit, true).Round(V(0f, 0.08f, 0f), 12, (0f, 0.11f), (0.035f, 0.08f), (0.05f, 0f));
                    w.at = Matrix4x4.identity;
                }
            }
            switch (s.body)
            {
                case Dome:
                    // Half a ball, on a flat floor.
                    w.Of(Craft.Kind.Painted, main); Piece(w, s, 0f, 1f, -90f, 90f, true);
                    w.Of(Craft.Kind.Painted, main); Piece(w, s, 0f, 1f, 90f, 270f, true);
                    w.Of(Craft.Kind.Painted, cream); foreach (float t in new[] { 0.2f, 0.74f }) Plate(w, s, t, t + 0.06f, -88f, 88f, 0.02f);
                    w.Of(Craft.Kind.Iron, Brass); Rail(w, s, 0f, 1f, 90f, 0.07f);
                    Lamps(0.955f, 66f);
                    Hatch(0.39f);
                    break;
                case Gem:
                    // Flat walls that meet at a corner in the middle of each side.
                    foreach (var (a, b) in new[] { (0f, 0.5f), (0.5f, 1f) })
                    {
                        w.Of(Craft.Kind.Painted, main); Piece(w, s, a, b, -90f, 90f, false, 8);
                        w.Of(Craft.Kind.Painted, main); Piece(w, s, a, b, 90f, 270f, false, 8);
                    }
                    w.Of(Craft.Kind.Painted, main); End(w, s, 0f); w.Of(Craft.Kind.Painted, main); End(w, s, 1f);
                    w.Of(Craft.Kind.Painted, cream); foreach (float t in new[] { 0.16f, 0.78f }) Plate(w, s, t, t + 0.05f, -78f, 78f, 0.02f);
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float t in new[] { 0f, 0.5f, 1f }) Hoop(w, s, t, 180f, 0.045f);
                    foreach (float a in new[] { 90f, -90f }) Line(w, 24, x => s.On(x, a, 0.012f), 0.04f, -1f, 6);
                    Lamps(0.985f, 58f);
                    Hatch(0.39f);
                    break;
                case Steps:
                    // Three steps down to the front.
                    for (int i = 0; i < 3; i++)
                    {
                        float a = StepAt[i] + (i > 0 ? Riser : 0f), b = StepAt[i + 1] - (i < 2 ? Riser : 0f);
                        var paint = i == 1 ? cream : main;
                        w.Of(Craft.Kind.Painted, paint); Piece(w, s, a, b, -90f, 90f, false, 4);
                        if (i < 2) Piece(w, s, b, b + 2f * Riser, -90f, 90f, false, 2);
                        w.Of(Craft.Kind.Iron, Brass); Hoop(w, s, b, 90f, 0.04f);
                    }
                    w.Of(Craft.Kind.Painted, main); Piece(w, s, 0f, 1f, 90f, 270f, false, 8);
                    w.Of(Craft.Kind.Painted, main); End(w, s, 0f); w.Of(Craft.Kind.Painted, main); End(w, s, 1f);
                    w.Of(Craft.Kind.Iron, Brass); foreach (float a in new[] { 90f, -90f }) Line(w, 24, x => s.On(x, a, 0.012f), 0.04f, -1f, 6); Hoop(w, s, 0f, 180f, 0.045f); Hoop(w, s, 1f, 180f, 0.045f);
                    Lamps(0.985f, 58f);
                    Hatch(0.42f);
                    break;
                default:
                    // Three balls in a row, with a ring where they meet.
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i / 3f, b = (i + 1f) / 3f;
                        w.Of(Craft.Kind.Painted, i == 1 ? cream : main); Piece(w, s, a, b, -100f, 100f, true, 26);
                        w.Of(Craft.Kind.Painted, i == 1 ? cream : main); Piece(w, s, a, b, 100f, 260f, true, 26);
                        if (i > 0) { w.Of(Craft.Kind.Iron, Brass); Hoop(w, s, a, 180f, 0.085f); }
                    }
                    Lamps(0.955f, 66f);
                    Hatch(0.5f);
                    break;
            }
        }

        // ---------- Boats ----------

        /// What the two hulls and the raft have instead of a hull, below their deck.
        static void Floats(Works w, Design d, Shape s)
        {
            Color main = d.main, low = Color.Lerp(d.second, Dark, 0.12f);
            if (s.body == Twin)
            {
                foreach (float side in new[] { 1f, -1f })
                {
                    float length = s.len * 1.16f;
                    Vector3 Mid(float v) => V(side * 0.98f, 0f, (v - 0.5f) * length);
                    Vector3 On(float v, float round, float off = 0f)
                    {
                        float t = Ends(v), u = Mathf.Abs(t * 2f - 1f), k = Oval(u, 2.5f), a = round * Mathf.Deg2Rad;
                        float wide = 0.38f * k + off, up = 0.4f + 0.4f * Mathf.Pow(u, 4f) + off, down = 0.46f * Mathf.Lerp(0.2f, 1f, k) + off;
                        float y = Mathf.Cos(a);
                        return V(side * 0.98f + Mathf.Sin(a) * wide, y > 0f ? up * Mathf.Pow(y, 0.45f) : y * down, (t - 0.5f) * length);
                    }
                    w.Of(Craft.Kind.Painted, main).Skin(22, 34, (u, v) => On(v, Mathf.Lerp(-90f, 90f, u)), v => Mid(Ends(v)));
                    w.Of(Craft.Kind.Painted, main).Skin(18, 34, (u, v) => On(v, Mathf.Lerp(90f, 270f, u)), v => Mid(Ends(v)));
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float a in new[] { 90f, -90f }) Line(w, 30, x => On(x, a, 0.005f), 0.04f, -1f, 6);
                    foreach (float v in new[] { 0f, 1f })
                    {
                        w.Of(Craft.Kind.Wood, Color.Lerp(low, Pale, 0.45f)).Rod(On(v, 180f), On(v, 0f) + V(0f, 0.12f, 0f), 0.055f, -1f, 7);
                        w.Of(Craft.Kind.Iron, Brass).Ball(On(v, 0f) + V(0f, 0.17f, 0f), Vector3.one * 0.09f, 9, 6);
                    }
                    w.Of(Craft.Kind.Painted, Color.Lerp(main, Cream, 0.75f));
                    Line(w, 30, x => On(x, 62f * side, 0.006f), 0.035f, -1f, 6);
                }
                // Three beams lie across, below the deck.
                foreach (float t in new[] { 0.12f, 0.5f, 0.88f }) w.Of(Craft.Kind.Wood, Color.Lerp(low, Pale, 0.25f)).Rod(V(-1.05f, 0.26f, (t - 0.5f) * s.len), V(1.05f, 0.26f, (t - 0.5f) * s.len), 0.1f, -1f, 8);
                foreach (float t in new[] { 0f, 1f })
                {
                    float z = (t - 0.5f) * s.len;
                    w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.3f)).Box(V(0f, 0.24f, z), 2.5f, 0.3f, 0.1f);
                    // A net hangs between the floats.
                    w.Of(Craft.Kind.Reeds, Cream * 0.85f);
                    float far = z + (t * 2f - 1f) * 0.34f;
                    for (int i = 0; i <= 6; i++) w.Rod(V(-0.66f + i * 0.22f, 0.44f, z), V(-0.62f + i * 0.207f, 0.42f, far), 0.016f, -1f, 4);
                    for (int i = 1; i <= 3; i++) w.Rod(V(-0.68f, 0.43f, Mathf.Lerp(z, far, i / 3f)), V(0.68f, 0.43f, Mathf.Lerp(z, far, i / 3f)), i == 3 ? 0.03f : 0.016f, -1f, 4);
                }
                return;
            }
            // Big logs in the water, smaller ones across the top of them, all tied together.
            void Log(float x, float y, float r, float z0, float z1, Color c)
            {
                w.at = Matrix4x4.TRS(V(x, y, z0), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                w.Of(Craft.Kind.Wood, c).Round(Vector3.zero, 14, (0f, 0f), (0f, r * 0.94f), (0.05f, r), (z1 - z0 - 0.05f, r), (z1 - z0, r * 0.94f), (z1 - z0, 0f));
                w.Of(Craft.Kind.Wood, Color.Lerp(Pale, Cream, 0.45f)).Round(V(0f, -0.012f, 0f), 14, (0f, 0f), (0f, r * 0.8f), (z1 - z0 + 0.024f, r * 0.8f), (z1 - z0 + 0.024f, 0f));
                w.at = Matrix4x4.identity;
            }
            var step = new[] { 0f, 0.13f, 0.05f, 0.2f, 0.08f, 0.15f, 0.02f };
            for (int i = 0; i < 7; i++)
            {
                float half = s.len * 0.5f + step[i];
                Log(-1.2f + i * 0.4f, -0.05f, 0.215f, -half + 0.06f, half, Color.Lerp(d.second, i % 2 == 0 ? Pale : Dark, 0.22f));
            }
            w.Of(Craft.Kind.Reeds, Cream * 0.9f);
            foreach (float t in new[] { 0.1f, 0.36f, 0.64f, 0.9f })
                foreach (float dz in new[] { -0.045f, 0.045f })
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -1.2f + i * 0.4f, z = (t - 0.5f) * s.len + dz;
                        Line(w, 8, k => { float a = Mathf.Lerp(-1.75f, 1.75f, k); return V(x + Mathf.Sin(a) * 0.235f, -0.05f + Mathf.Cos(a) * 0.235f, z); }, 0.028f, -1f, 5);
                    }
            // Boards close it in front and behind, and four barrels at its corners keep it up.
            foreach (float z in new[] { -1f, 1f }) w.Of(Craft.Kind.Painted, main).Box(V(0f, 0.1f, z * (s.len * 0.5f - 0.03f)), 2.6f, 0.24f, 0.08f);
            foreach (float side in new[] { 1f, -1f }) foreach (float z in new[] { -1f, 1f })
            {
                w.at = Matrix4x4.TRS(V(side * 1.2f, 0.24f, z * (s.len * 0.5f + 0.02f) - 0.3f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                w.Of(Craft.Kind.Painted, main).Lathe(Vector3.zero, 16, (0f, 0.17f), (0.12f, 0.215f), (0.3f, 0.235f), (0.48f, 0.215f), (0.6f, 0.17f));
                w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.4f)).Round(V(0f, 0.01f, 0f), 16, (0f, 0f), (0f, 0.165f), (0.58f, 0.165f), (0.58f, 0f));
                w.Of(Craft.Kind.Iron, Brass);
                foreach (float y in new[] { 0.09f, 0.45f }) w.Round(V(0f, y, 0f), 16, (0f, 0.2f), (0.005f, 0.232f), (0.05f, 0.232f), (0.055f, 0.2f));
                w.at = Matrix4x4.identity;
            }
        }

        // ---------- Aircraft ----------

        /// Many small balloons in one bunch, or a big flat triangle.
        static void BagMore(Works w, Design d, Shape s)
        {
            Color main = d.main, cream = Color.Lerp(main, Cream, 0.82f), dark = Color.Lerp(main, Color.black, 0.18f);
            float foot = s.On(0.5f, 0f).y + Gap;
            if (s.body == Bunch)
            {
                var knot = V(0f, foot - 0.3f, 0f);
                // (Neighbors of your color, not mixed with others: that would be gray.)
                Color Near(float by) { Color.RGBToHSV(main, out float hue, out float full, out float light); return Color.HSVToRGB(Mathf.Repeat(hue + by, 1f), full, Mathf.Lerp(light, 1f, 0.35f)); }
                var colours = new[] { main, cream, Near(0.06f), Color.Lerp(main, Cream, 0.4f), dark, Near(-0.06f) };
                int n = 0;
                void One(float round, float out_, float up, float r)
                {
                    float a = round * Mathf.Deg2Rad;
                    var at = V(Mathf.Sin(a) * out_, foot + up, Mathf.Cos(a) * out_);
                    var way = (at - knot).normalized;
                    w.at = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, way), Vector3.one);
                    // (A drop with its tip below.)
                    w.Of(Craft.Kind.Cloth, colours[n++ % colours.Length]).Lathe(Vector3.zero, 20, (-1.18f * r, 0.03f * r), (-1.02f * r, 0.16f * r), (-0.82f * r, 0.42f * r), (-0.5f * r, 0.76f * r), (-0.15f * r, 0.96f * r), (0.2f * r, 1f * r), (0.55f * r, 0.86f * r), (0.82f * r, 0.6f * r), (1f * r, 0.27f * r), (1.05f * r, 0f));
                    w.Round(V(0f, -1.28f * r, 0f), 8, (0f, 0.1f * r), (0.12f * r, 0.03f * r));
                    w.at = Matrix4x4.identity;
                    w.Of(Craft.Kind.Reeds, Cream * 0.88f).Rod(at - way * 1.2f * r, knot, 0.012f, -1f, 4);
                }
                for (int i = 0; i < 5; i++) One(i * 72f + 20f, 0.92f, 0.78f, 0.66f);
                for (int i = 0; i < 7; i++) One(i * 51.4f, 1.3f, 1.85f, 0.7f);
                One(0f, 0f, 1.75f, 0.7f);
                for (int i = 0; i < 4; i++) One(i * 90f + 30f, 0.74f, 2.85f, 0.7f);
                One(0f, 0f, 3.65f, 0.62f);
                w.Of(Craft.Kind.Iron, Brass).Ball(knot, Vector3.one * 0.13f, 12, 8);
                w.Of(Craft.Kind.Reeds, Cream * 0.88f);
                foreach (float x in new[] { 1f, -1f }) foreach (float t in new[] { 0.12f, 0.5f, 0.88f }) w.Rod(s.On(t, 52f * x) + Vector3.up * 0.2f, knot, 0.022f, -1f, 5);
                return;
            }
            // The triangle: its point in front, thick in the middle and thin at its edges.
            const float half = 2.4f, length = 4.6f, thick = 0.78f;
            float high = foot + 0.66f;
            // (x -1 to 1 from tip to tip, v 0 in front to 1 behind, over 1 above and -1 below.)
            Vector3 On(float x, float v, float over)
            {
                float u = Mathf.Abs(x), chord = length * (1f - u) + 0.05f;
                return V(x * half, high + over * thick * (1f - 0.9f * u) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.8f))), 0.6f), -length * 0.45f + (1f - v) * chord);
            }
            foreach (float x in new[] { 1f, -1f })
            {
                // Three stripes on each half, as wide as each other.
                for (int i = 0; i < 3; i++)
                {
                    float a = i / 3f, b = (i + 1f) / 3f;
                    w.Of(Craft.Kind.Cloth, i == 1 ? cream : main).Skin(10, 22, (u, v) => On(x * Mathf.Lerp(a, b, u), Ends(v), 1f), v => On(x * 0.5f * (a + b), 0.5f, 0f) + Vector3.down * 40f);
                    w.Of(Craft.Kind.Cloth, i == 1 ? main : cream).Skin(10, 22, (u, v) => On(x * Mathf.Lerp(a, b, u), Ends(v), -0.8f), v => On(x * 0.5f * (a + b), 0.5f, 0f) + Vector3.up * 40f);
                    if (i > 0) { w.Of(Craft.Kind.Cloth, dark); Line(w, 22, k => On(x * a, Ends(k), 1f), 0.022f, -1f, 5); }
                }
                w.Of(Craft.Kind.Iron, Brass); Line(w, 20, k => On(x * k, 0f, 0f), 0.05f, -1f, 7); Line(w, 20, k => On(x * k, 1f, 0f), 0.05f, -1f, 7);
                w.Ball(On(x, 0.5f, 0f), Vector3.one * 0.1f, 10, 7);
                w.Of(Craft.Kind.Reeds, Cream * 0.88f);
                foreach (float t in new[] { 0.1f, 0.37f, 0.63f, 0.9f }) { w.Rod(s.On(t, 52f * x) + Vector3.up * 0.2f, On(0.16f * x, Mathf.Lerp(0.8f, 0.34f, t), -0.78f), 0.02f, -1f, 4); w.Rod(s.On(t, 52f * x) + Vector3.up * 0.2f, On(0.4f * x, Mathf.Lerp(0.8f, 0.3f, t), -0.78f), 0.02f, -1f, 4); }
            }
            w.Of(Craft.Kind.Iron, Brass).Ball(On(0f, 0f, 0f), Vector3.one * 0.11f, 10, 7);
        }

        // ---------- The great ship ----------

        static void ShipMore(Works w, Design d, Shape s)
        {
            Color main = d.main, cream = Color.Lerp(main, Cream, 0.76f), pale = Color.Lerp(main, Cream, 0.4f);
            switch (s.body)
            {
                case Egg:
                    w.Of(Craft.Kind.Painted, main); Piece(w, s, 0f, 1f, -98f, 98f, true, 60);
                    w.Of(Craft.Kind.Painted, main); Piece(w, s, 0f, 1f, 98f, 262f, true, 60);
                    w.Of(Craft.Kind.Painted, cream); foreach (float t in new[] { 0.16f, 0.8f }) Plate(w, s, t, t + 0.055f, -96f, 96f, 0.03f);
                    w.Of(Craft.Kind.Iron, Brass); Rail(w, s, 0.002f, 0.998f, 98f, 0.06f);
                    foreach (float t in new[] { 0.16f, 0.215f, 0.8f, 0.855f }) Hoop(w, s, t, 97f, 0.035f);
                    break;
                case Drum:
                {
                    // Rings of paint; the narrow ones between them shine at night.
                    var rings = new[] { 0f, 0.2f, 0.25f, 0.475f, 0.525f, 0.75f, 0.8f, 1f };
                    for (int i = 0; i < 7; i++)
                    {
                        bool lit = i % 2 == 1;
                        w.Of(Craft.Kind.Painted, lit ? Lit : main, lit); Piece(w, s, rings[i], rings[i + 1], -112f, 112f, false, 8);
                        w.Of(Craft.Kind.Painted, main); Piece(w, s, rings[i], rings[i + 1], 112f, 248f, false, 8);
                        w.Of(Craft.Kind.Iron, Brass); if (i > 0) Hoop(w, s, rings[i], 180f, 0.05f);
                    }
                    Rail(w, s, 0f, 1f, 112f, 0.045f);
                    foreach (float t in new[] { 0f, 1f })
                    {
                        float way = t * 2f - 1f;
                        w.Of(Craft.Kind.Painted, main); End(w, s, t);
                        w.Of(Craft.Kind.Iron, Brass); Hoop(w, s, t, 180f, 0.09f);
                        // Beams across the lid.
                        foreach (float y in new[] { 0.45f, -0.45f }) w.Of(Craft.Kind.Painted, cream).Box(s.Core(t) + V(0f, y - 0.09f, way * 0.02f), 2.2f, 0.18f, 0.08f);
                    }
                    break;
                }
                case Cone:
                {
                    // Bands from the wide end to the tip, one narrower than the other.
                    var bands = new[] { 0f, 0.2f, 0.38f, 0.54f, 0.68f, 0.8f, 0.9f, 1f };
                    for (int i = 0; i < 7; i++)
                    {
                        w.Of(Craft.Kind.Painted, i % 2 == 0 ? main : cream); Piece(w, s, bands[i], bands[i + 1], -106f, 106f, false, 8);
                        w.Of(Craft.Kind.Painted, i % 2 == 0 ? main : cream); Piece(w, s, bands[i], bands[i + 1], 106f, 254f, false, 8);
                        w.Of(Craft.Kind.Iron, Brass); if (i > 0) Hoop(w, s, bands[i], 180f, 0.035f);
                    }
                    Rail(w, s, 0f, 0.995f, 106f, 0.045f);
                    w.Of(Craft.Kind.Painted, main); End(w, s, 0f);
                    w.Of(Craft.Kind.Iron, Brass); Hoop(w, s, 0f, 180f, 0.09f);
                    w.Ball(s.Core(1f), Vector3.one * 0.12f, 12, 8);
                    break;
                }
                default:
                    // Two bowls, one upside down on the other.
                    w.Of(Craft.Kind.Painted, main); Piece(w, s, 0f, 1f, -90f, 90f, true, 60);
                    w.Of(Craft.Kind.Painted, main); Piece(w, s, 0f, 1f, 90f, 270f, true, 60);
                    // (Rings lie on it, seen from above.)
                    Vector3 Lie(float r, float x, float way, float off)
                    {
                        float a = x * 2f * Mathf.PI, h = Mathf.Sqrt(Mathf.Max(0f, 1f - r * r));
                        return V(Mathf.Sin(a) * r * 1.95f, s.ride + way * (h * (way > 0f ? 0.72f : 0.74f) + off), Mathf.Cos(a) * r * s.len * 0.5f);
                    }
                    w.Of(Craft.Kind.Painted, cream).Skin(72, 5, (u, v) => Lie(Mathf.Lerp(0.62f, 0.76f, v), u, 1f, 0.02f), _ => s.Core(0.5f) + Vector3.down * 20f);
                    w.Of(Craft.Kind.Painted, pale).Skin(72, 5, (u, v) => Lie(Mathf.Lerp(0.6f, 0.78f, v), u, -1f, 0.02f), _ => s.Core(0.5f) + Vector3.up * 20f);
                    w.Of(Craft.Kind.Iron, Brass);
                    Line(w, 72, x => Lie(1f, x, 1f, 0f), 0.1f, -1f, 9);
                    foreach (float r in new[] { 0.62f, 0.76f }) Line(w, 64, x => Lie(r, x, 1f, 0.02f), 0.03f, -1f, 6);
                    break;
            }
        }
    }
}

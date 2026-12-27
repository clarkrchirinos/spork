using System.Collections.Generic;
using Spork.Cell;
using Spork.Menu;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What the great ship looks like: its hull, its sails, the tower it is steered from, and the engine, whose fires burn downward
    /// to lift it. The hull comes out of the same formula as those of all the others, so that every part finds its place on every hull.
    public partial class VehicleBody
    {
        /// How much bigger than it is drawn it is, and how far its belly is from the ground.
        public const float ShipSize = 3.2f, ShipClear = 0.75f;
        const int Ark = 12, Seedpod = 13, Conch = 14, Glasshouse = 15;
        static readonly Color Glass = new Color(0.62f, 0.9f, 0.94f), Leaf = new Color(0.4f, 0.68f, 0.3f), Moon = new Color(1f, 0.9f, 0.62f);

        static float ShipLong(int body) => body switch { Ark => 6.4f, Seedpod => 6.9f, Conch => 6.2f, _ => 5.9f };

        static Cut ShipAt(int body, float t)
        {
            float u = Mathf.Abs(t * 2f - 1f);
            float Taper(float x, float p) => Mathf.Sqrt(Mathf.Max(0.0006f, 1f - Mathf.Pow(Mathf.Clamp01(x), p)));
            switch (body)
            {
                case Ark:
                {
                    float k = Taper(u, t > 0.5f ? 2.5f : 4f), end = t * 2f - 1f;
                    return new Cut { wide = 1.24f * k, up = 0.5f + (end > 0f ? 0.6f : 0.5f) * Mathf.Pow(u, 3f), down = 0.95f * Mathf.Lerp(0.3f, 1f, k), edge = 0.9f, top = 0.28f };
                }
                case Seedpod: { float k = Mathf.Max(0.04f, Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(u, 2.1f)), 0.85f)); return new Cut { wide = 1.08f * k, up = 1f * k, down = 0.96f * k, edge = 1f }; }
                case Conch:
                {
                    // (Whorl after whorl, each bigger than the last.)
                    float k = t < 0.74f ? Mathf.Lerp(0.1f, 1f, Mathf.Pow(t / 0.74f, 0.85f)) : Mathf.Lerp(1f, 0.76f, Mathf.SmoothStep(0f, 1f, (t - 0.74f) / 0.26f));
                    k *= 1f + 0.075f * Mathf.Sin(t * 2f * Mathf.PI * 5f) * Mathf.InverseLerp(0.95f, 0.7f, t);
                    return new Cut { wide = 1.22f * k, up = 1.14f * k, down = 1f * k, edge = 1f };
                }
                default: { float k = Taper(u, 4.2f); return new Cut { wide = 1.2f * k, up = 1.12f * k, down = 0.8f * Mathf.Lerp(0.3f, 1f, k), edge = 0.8f, top = 1f }; }
            }
        }

        /// From end to end in steps that are short at the ends, where a round hull bends most.
        static float Ends(float x) => 0.5f - 0.5f * Mathf.Cos(x * Mathf.PI);

        /// A thin sheet that is seen from both sides. away: which way one of them looks.
        static void Sheet(Works w, int across, int along, System.Func<float, float, Vector3> on, Vector3 away)
        {
            var mid = on(0.5f, 0.5f);
            w.Skin(across, along, on, _ => mid - away * 60f);
            w.Skin(across, along, on, _ => mid + away * 60f);
        }
        static void Line(Works w, int parts, System.Func<float, Vector3> on, float r, float end = -1f, int sides = 5)
        {
            if (end < 0f) end = r;
            for (int i = 0; i < parts; i++) w.Rod(on(i / (float)parts), on((i + 1f) / parts), Mathf.Lerp(r, end, i / (float)parts), Mathf.Lerp(r, end, (i + 1f) / parts), sides);
        }

        // ---------- Hulls ----------

        static void ShipHull(Works w, Design d, Shape s)
        {
            Color main = d.main, low = Color.Lerp(d.second, Dark, 0.12f), cream = Color.Lerp(main, Cream, 0.76f);
            switch (s.body)
            {
                case Ark:
                {
                    BoatHull(w, d, s);
                    // A second row of windows, a belt of paint, and ribs down to the keel.
                    w.Of(Craft.Kind.Painted, cream);
                    foreach (float a in new[] { 1f, -1f }) Line(w, 48, x => s.On(Ends(x), 98f * a), 0.032f, -1f, 6);
                    Panes(w, s, 108f, new[] { 0.24f, 0.36f, 0.48f, 0.6f, 0.72f }, 0.8f);
                    w.Of(Craft.Kind.Wood, Color.Lerp(low, Pale, 0.35f));
                    foreach (float t in new[] { 0.12f, 0.3f, 0.42f, 0.54f, 0.66f, 0.84f }) foreach (float a in new[] { 1f, -1f }) Plate(w, s, t - 0.009f, t + 0.009f, 118f * a, 176f * a, 0.05f);
                    w.Of(Craft.Kind.Iron, Brass);
                    Plate(w, s, 0.06f, 0.94f, 175f, 185f, 0.07f);
                    break;
                }
                case Seedpod:
                {
                    // Long stripes from end to end, with a seam between each two.
                    const int n = 12;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 30f - 15f;
                        bool below = i > 3 && i < 9;
                        w.Of(below ? Craft.Kind.Wood : Craft.Kind.Painted, below ? Color.Lerp(low, Pale, i % 2 * 0.25f) : i % 2 == 0 ? main : Color.Lerp(main, Cream, 0.42f)).Skin(4, 36, (u, v) => s.On(v, a + u * 30f, 0.035f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI)), s.Core);
                    }
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int i = 0; i < n; i++) { float a = i * 30f - 15f; Line(w, 24, x => s.On(Mathf.Lerp(0.03f, 0.97f, x), a), 0.022f, -1f, 5); }
                    Panes(w, s, 90f, new[] { 0.28f, 0.4f, 0.52f, 0.64f }, 1.05f);
                    // Leaves hold it at the back, and a sprout is in front.
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f + 30f;
                        w.Of(Craft.Kind.Cloth, Color.Lerp(Leaf, d.second, 0.18f + 0.12f * (i % 2)));
                        w.Skin(8, 12, (u, v) => s.On(0.012f + v * 0.3f, a + (u - 0.5f) * 62f * Mathf.Sqrt(Mathf.Max(0.0004f, 1f - v * v)), 0.05f + 0.16f * v * v + 0.05f * Mathf.Abs(u - 0.5f)), s.Core);
                        w.Of(Craft.Kind.Painted, Color.Lerp(Leaf, Cream, 0.4f));
                        Line(w, 8, x => s.On(0.02f + x * 0.28f, a, 0.07f + 0.15f * x * x), 0.022f, 0.008f, 5);
                    }
                    w.Of(Craft.Kind.Wood, low).Rod(s.On(0.01f, 0f), s.Core(0f) + V(0f, 0f, -0.42f), 0.12f, 0.07f, 9);
                    var nose = s.Core(1f);
                    w.Of(Craft.Kind.Iron, Brass).Ball(nose, V(0.1f, 0.1f, 0.13f), 10, 7);
                    w.Of(Craft.Kind.Painted, Leaf);
                    Line(w, 14, x => nose + V(0f, Mathf.Sin(x * 5.2f) * 0.26f * (1f - x * 0.55f) + 0.1f * x, 0.1f + 0.42f * x - 0.26f * x * x * Mathf.Cos(x * 3f)), 0.045f, 0.014f, 6);
                    break;
                }
                case Conch:
                {
                    const int n = 15;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i / (float)n, b = (i + 1f) / n;
                        w.Of(Craft.Kind.Painted, i % 3 == 2 ? cream : Color.Lerp(main, Cream, i % 3 == 0 ? 0.05f : 0.3f)).Skin(30, 4, (u, v) => s.On(Mathf.Lerp(a, b, v), u * 360f), s.Core);
                    }
                    // Its horns wind round it, bigger and bigger.
                    for (int i = 0; i < 26; i++)
                    {
                        float t = 0.1f + i * 0.0262f, a = i * 47f, r = Mathf.Lerp(0.05f, 0.2f, t);
                        w.at = Stand(s, t, a, -0.03f);
                        w.Of(Craft.Kind.Painted, i % 2 == 0 ? Cream : Color.Lerp(Rose, Cream, 0.4f)).Round(Vector3.zero, 9, (0f, r), (r * 0.7f, r * 0.72f), (r * 1.6f, r * 0.28f), (r * 1.95f, 0f));
                        w.at = Matrix4x4.identity;
                    }
                    // The mouth: a wide lip, and a round window as high as a house in it.
                    w.Of(Craft.Kind.Painted, Rose).Skin(40, 8, (u, v) => { float a = v * Mathf.PI; return s.On(1f - 0.02f + 0.05f * Mathf.Sin(a), u * 360f, 0.17f * Mathf.Sin(a) - 0.06f + 0.02f * Mathf.Cos(a)); }, _ => s.Core(0.93f));
                    var rim = new Vector3[32];
                    for (int i = 0; i < 32; i++) rim[i] = s.On(1f, i * 360f / 32f) ;
                    w.Of(Craft.Kind.Painted, Color.Lerp(Rose, Cream, 0.35f)).Flat(s.Core(0.5f), rim);
                    w.at = Matrix4x4.TRS(s.Core(1f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                    w.Of(Craft.Kind.Painted, Lit, true).Round(Vector3.zero, 24, (0f, 0.56f), (0.07f, 0.52f), (0.13f, 0.34f), (0.15f, 0f));
                    w.Of(Craft.Kind.Iron, Brass).Round(Vector3.down * 0.02f, 24, (0f, 0.68f), (0.09f, 0.66f), (0.1f, 0.54f));
                    w.at = Matrix4x4.identity;
                    for (int i = 0; i < 3; i++) { float a = i * Mathf.PI / 3f; var o = V(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.55f; w.Rod(s.Core(1f) + o + V(0f, 0f, 0.12f), s.Core(1f) - o + V(0f, 0f, 0.12f), 0.025f, -1f, 5); }
                    Panes(w, s, 74f, new[] { 0.42f, 0.55f, 0.68f, 0.81f }, 0.95f);
                    break;
                }
                default:
                {
                    // Below a wooden tub, above only thin ribs, and a garden between them.
                    foreach (float a in new[] { 1f, -1f }) w.Of(Craft.Kind.Painted, main).Skin(7, 48, (u, v) => s.On(Ends(v), a * Mathf.Lerp(82f, 116f, u)), v => s.Core(Ends(v)));
                    w.Of(Craft.Kind.Wood, low).Skin(20, 48, (u, v) => s.On(Ends(v), Mathf.Lerp(116f, 244f, u)), v => s.Core(Ends(v)));
                    w.Of(Works.Leaves, new Color(0.46f, 0.66f, 0.32f)).Skin(8, 40, (u, v) => Vector3.Lerp(s.On(Ends(v), 88f), s.On(Ends(v), -88f), u) + V(0f, 0.05f, 0f), v => s.Core(Ends(v)) + Vector3.down * 9f);
                    w.Of(Craft.Kind.Painted, new Color(0.9f, 0.82f, 0.66f)).Skin(2, 24, (u, v) => V(Mathf.Lerp(-0.13f, 0.13f, u) + 0.22f * Mathf.Sin(v * 9f), s.ride + 0.075f, Mathf.Lerp(-0.42f, 0.42f, v) * s.len), v => s.Core(0.5f) + Vector3.down * 9f);
                    var dice = new System.Random(5);
                    float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
                    for (int i = 0; i < 22; i++)
                    {
                        float t = 0.1f + 0.8f * (i + 0.5f) / 22f, x = (i % 2 == 0 ? 1f : -1f) * R(0.42f, 0.78f) * s.Wide(t);
                        var foot = V(x, s.ride + 0.03f, (t - 0.5f) * s.len);
                        Color green = Color.Lerp(Leaf, i % 3 == 0 ? new Color(0.72f, 0.78f, 0.3f) : new Color(0.2f, 0.5f, 0.36f), R(0f, 0.8f));
                        if (i % 3 == 1)
                        {
                            float high = R(0.32f, 0.5f) * Mathf.InverseLerp(0.0f, 0.25f, Mathf.Min(t, 1f - t));
                            w.Of(Craft.Kind.Wood, new Color(0.5f, 0.34f, 0.22f)).Rod(foot, foot + V(0f, high, 0f), 0.05f, 0.035f, 6);
                            w.Of(Works.Leaves, green).Ball(foot + V(0f, high + 0.08f, 0f), V(0.25f, 0.21f, 0.25f), 10, 7);
                            w.Of(Craft.Kind.Painted, i % 2 == 0 ? new Color(1f, 0.55f, 0.3f) : new Color(1f, 0.45f, 0.55f));
                            for (int k = 0; k < 5; k++) { float a = k * 1.26f + i; w.Ball(foot + V(Mathf.Cos(a) * 0.22f, high + 0.06f + 0.08f * Mathf.Sin(a * 2f), Mathf.Sin(a) * 0.22f), Vector3.one * 0.045f, 6, 4); }
                        }
                        else
                        {
                            w.Of(Works.Leaves, green).Ball(foot + V(0f, 0.08f, 0f), V(R(0.14f, 0.24f), R(0.13f, 0.22f), R(0.14f, 0.24f)), 9, 6);
                            w.Of(Craft.Kind.Painted, new[] { new Color(1f, 0.85f, 0.4f), new Color(1f, 0.6f, 0.75f), Cream }[i % 3]);
                            for (int k = 0; k < 4; k++) { float a = k * 1.57f + i; w.Ball(foot + V(Mathf.Cos(a) * 0.14f, 0.24f, Mathf.Sin(a) * 0.14f), Vector3.one * 0.035f, 6, 4); }
                        }
                    }
                    // The ribs: hoops across, and beams along.
                    w.Of(Craft.Kind.Iron, Color.Lerp(Brass, Cream, 0.2f));
                    foreach (float t in new[] { 0.07f, 0.18f, 0.31f, 0.44f, 0.57f, 0.7f, 0.82f, 0.93f }) Line(w, 18, x => s.On(t, Mathf.Lerp(-84f, 84f, x)), 0.035f, -1f, 6);
                    foreach (float a in new[] { -56f, -28f, 0f, 28f, 56f }) Line(w, 32, x => s.On(Ends(Mathf.Lerp(0.02f, 0.98f, x)), a), a == 0f ? 0.05f : 0.03f, -1f, 6);
                    // Glass is only seen where the light falls on it.
                    w.Of(Craft.Kind.Painted, Color.Lerp(Glass, Color.white, 0.35f));
                    foreach (float side in new[] { 1f, -1f }) for (int i = 0; i < 7; i++) { float t = 0.125f + i * 0.127f; Line(w, 4, x => s.On(t + 0.035f * x, side * Mathf.Lerp(38f, 48f, x), -0.01f), 0.012f, 0.004f, 4); Line(w, 4, x => s.On(t + 0.02f + 0.02f * x, side * Mathf.Lerp(37f, 42f, x), -0.01f), 0.009f, 0.003f, 4); }
                    foreach (float a in new[] { 1f, -1f }) { w.Of(Craft.Kind.Iron, Brass); Line(w, 40, x => s.On(Ends(x), 84f * a), 0.06f, -1f, 7); Line(w, 40, x => s.On(Ends(x), 116f * a), 0.04f, -1f, 6); }
                    Panes(w, s, 100f, new[] { 0.24f, 0.37f, 0.5f, 0.63f, 0.76f }, 0.8f);
                    break;
                }
            }
        }

        // ---------- Sails ----------

        static void ShipSails(Works w, DesignPart p, Shape s, Design d)
        {
            float k = p.size;
            Color wood = Color.Lerp(d.second, Pale, 0.3f), main = d.main, cream = Color.Lerp(main, Cream, 0.82f), pale = Color.Lerp(main, Cream, 0.45f);
            switch (p.id)
            {
                case "ship-fans":
                    foreach (float side in new[] { 1f, -1f })
                    {
                        // It opens from one place at the side, like a tail of feathers.
                        var root = s.On(0.52f, 62f * side, -0.05f);
                        var out_ = Quaternion.Euler(0f, 0f, side * -38f) * V(side, 0f, 0f);
                        out_ = V(side * 0.8f, 0.6f, 0f);
                        var face = Vector3.Cross(out_, Vector3.forward).normalized;
                        const int ribs = 7;
                        Vector3 On(float a, float r) => root + (out_ * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a)) * r + face * side * 0.16f * r * r * 0.4f;
                        float At_(int i) => Mathf.Lerp(-1.12f, 1.12f, i / (float)ribs);
                        float Far(float a) => 2.7f * k * (0.8f + 0.2f * Mathf.Cos(a * 1.3f));
                        for (int i = 0; i < ribs; i++)
                        {
                            float a0 = At_(i), a1 = At_(i + 1);
                            foreach (var (r0, r1, c) in new[] { (0.12f, 0.66f, i % 2 == 0 ? main : pale), (0.66f, 1f, cream) })
                            {
                                w.Of(Craft.Kind.Cloth, c);
                                Sheet(w, 6, 6, (u, v) => { float a = Mathf.Lerp(a0, a1, u), dip = Mathf.Sin(u * Mathf.PI); return On(a, Far(a) * Mathf.Lerp(r0, r1, v) * (1f - (r1 > 0.9f ? 0.09f * dip * v : 0f))) + face * side * 0.13f * dip * Mathf.Lerp(r0, r1, v); }, face);
                            }
                        }
                        for (int i = 0; i <= ribs; i++)
                        {
                            float a = At_(i);
                            w.Of(Craft.Kind.Wood, wood);
                            Line(w, 6, x => On(a, Far(a) * x * 1.03f), 0.055f, 0.03f, 6);
                            w.Of(Craft.Kind.Iron, Brass).Ball(On(a, Far(a) * 1.04f), Vector3.one * 0.065f, 8, 6);
                        }
                        w.Of(Craft.Kind.Iron, Brass).Ball(root, Vector3.one * 0.25f, 12, 8);
                    }
                    break;
                case "ship-leaves":
                    foreach (var (t, high, wide, lean) in new[] { (0.62f, 3.5f, 1.15f, 3f), (0.82f, 2.5f, 0.85f, 14f), (0.1f, 2.5f, 0.85f, -14f) })
                    {
                        var foot = s.On(t, 0f, -0.1f);
                        w.at = Matrix4x4.TRS(foot, Quaternion.Euler(lean, 0f, 0f), Vector3.one * k);
                        w.Of(Craft.Kind.Wood, wood).Round(Vector3.zero, 10, (0f, 0.17f), (0.18f, 0.13f));
                        Vector3 Stem(float v) => V(0f, 0.3f + (high - 0.3f) * v, 0.45f * Mathf.Sin(v * 2.4f) * high / 3.5f);
                        w.Rod(Vector3.zero, Stem(0f), 0.09f, -1f, 8);
                        Line(w, 12, Stem, 0.085f, 0.02f, 7);
                        Vector3 On(float u, float v) { float half = wide * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp(v, 0.001f, 0.999f), 0.72f)), 0.8f), x = u * 2f - 1f; return Stem(v) + V(x * half, 0.22f * Mathf.Abs(x) * half, 0.3f * x * x * half); }
                        // (Each half has its own shade, as leaves do.)
                        w.Of(Craft.Kind.Cloth, main); Sheet(w, 7, 16, (u, v) => On(u * 0.5f, v), Vector3.forward);
                        w.Of(Craft.Kind.Cloth, pale); Sheet(w, 7, 16, (u, v) => On(0.5f + u * 0.5f, v), Vector3.forward);
                        w.Of(Craft.Kind.Painted, cream);
                        for (int i = 0; i < 6; i++) foreach (float side in new[] { 1f, -1f }) { float v0 = 0.08f + i * 0.13f; Line(w, 4, x => On(0.5f + side * 0.46f * x, Mathf.Min(0.97f, v0 + 0.13f * x)) + V(0f, 0f, 0.012f), 0.022f, 0.008f, 4); Line(w, 4, x => On(0.5f + side * 0.46f * x, Mathf.Min(0.97f, v0 + 0.13f * x)) - V(0f, 0f, 0.012f), 0.022f, 0.008f, 4); }
                        w.at = Matrix4x4.identity;
                    }
                    break;
                case "ship-ring":
                {
                    float r = 2.25f * Mathf.Lerp(1f, k, 0.6f), z = 0.95f;
                    var mid = V(0f, Mathf.Max(s.ride - 1.72f, 0.26f) + r, z);
                    Vector3 Dir(float a) => V(Mathf.Sin(a), Mathf.Cos(a), 0f);
                    w.Of(Craft.Kind.Painted, main).Skin(48, 10, (u, v) => { float a = u * 2f * Mathf.PI, b = v * 2f * Mathf.PI; return mid + Dir(a) * (r + 0.11f * Mathf.Cos(b)) + V(0f, 0f, 0.17f * Mathf.Sin(b)); }, _ => mid);
                    // (Its inner side looks to the middle.)
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float dz in new[] { 0.15f, -0.15f }) Line(w, 48, x => mid + Dir(x * 2f * Mathf.PI) * (r + 0.02f) + V(0f, 0f, dz), 0.04f, -1f, 6);
                    const int vanes = 16;
                    for (int i = 0; i < vanes; i++)
                    {
                        float a0 = i * 2f * Mathf.PI / vanes, a1 = a0 + 2f * Mathf.PI / vanes * 0.86f;
                        w.Of(Craft.Kind.Cloth, i % 2 == 0 ? cream : pale);
                        Sheet(w, 5, 4, (u, v) => { float a = Mathf.Lerp(a0, a1, u); return mid + Dir(a) * Mathf.Lerp(r * 0.74f + 0.12f * Mathf.Sin(u * Mathf.PI), r - 0.06f, v) + V(0f, 0f, Mathf.Lerp(-0.12f, 0.12f, u)); }, Vector3.forward);
                        w.Of(Craft.Kind.Wood, wood).Rod(mid + Dir(a0) * r * 0.74f, mid + Dir(a0) * r, 0.025f, -1f, 5);
                    }
                    w.Of(Craft.Kind.Wood, wood);
                    float t = z / s.len + 0.5f;
                    foreach (float side in new[] { 1f, -1f }) foreach (float a in new[] { 42f, 84f, 128f })
                    {
                        var from = s.On(t, a * side, -0.05f);
                        var dir = (from - s.Core(t)).normalized;
                        // (As far as the ring, whose middle is higher than that of the hull.)
                        var o = from - mid; o.z = 0f;
                        float b = Vector3.Dot(o, dir), len = -b + Mathf.Sqrt(Mathf.Max(0f, b * b - o.sqrMagnitude + r * r));
                        w.Rod(from, from + dir * len, 0.055f, -1f, 7);
                    }
                    w.Of(Craft.Kind.Painted, Lit, true);
                    for (int i = 0; i < 8; i++) w.Ball(mid + Dir((i + 0.5f) * Mathf.PI / 4f) * (r + 0.15f), Vector3.one * 0.07f, 8, 6);
                    break;
                }
                default:
                    foreach (var (t, r, high) in new[] { (0.66f, 1.45f, 2.05f), (0.13f, 0.95f, 1.45f) })
                    {
                        var foot = s.On(t, 0f, -0.1f);
                        w.at = Matrix4x4.TRS(foot, Quaternion.identity, Vector3.one * k);
                        w.Of(Craft.Kind.Wood, wood).Round(Vector3.zero, 10, (0f, 0.17f), (0.18f, 0.13f));
                        var mid = V(0f, high, 0f);
                        w.Rod(Vector3.zero, mid + V(0f, -r * 0.92f, 0f), 0.1f, 0.08f, 8);
                        // A crescent, open above and a little to one side.
                        Vector3 On(float u, float v)
                        {
                            float a = Mathf.Lerp(-2.45f, 2.45f, u), thick = 0.62f * r * Mathf.Pow(Mathf.Cos(Mathf.Lerp(-1.5f, 1.5f, u)), 0.8f);
                            return mid + Quaternion.Euler(0f, 0f, -20f) * V(Mathf.Sin(a) * (r - thick * v), -Mathf.Cos(a) * (r - thick * v), 0.18f * r * Mathf.Sin(v * Mathf.PI) * Mathf.Cos(a * 0.5f));
                        }
                        w.Of(Craft.Kind.Cloth, Color.Lerp(Moon, main, 0.12f)); Sheet(w, 30, 6, (u, v) => On(u, v), Vector3.forward);
                        w.Of(Craft.Kind.Iron, Brass); Line(w, 30, x => On(x, 0f), 0.05f, -1f, 6); Line(w, 30, x => On(x, 1f), 0.035f, -1f, 6);
                        w.Of(Craft.Kind.Painted, main);
                        foreach (float u in new[] { 0.2f, 0.32f, 0.44f, 0.56f, 0.68f, 0.8f }) Line(w, 4, x => On(u, x), 0.028f, -1f, 5);
                        // A star hangs between its horns.
                        var star = mid + V(0.1f * r, 0.42f * r, 0f);
                        w.Of(Craft.Kind.Reeds, Cream).Rod(On(0.02f, 0f), star, 0.012f, -1f, 4); w.Rod(On(0.98f, 0f), star, 0.012f, -1f, 4);
                        w.Of(Craft.Kind.Painted, Lit, true).Ball(star, Vector3.one * 0.1f * r, 8, 6);
                        for (int i = 0; i < 5; i++) { float a = i * 1.2566f; w.Rod(star, star + V(Mathf.Sin(a), Mathf.Cos(a), 0f) * 0.28f * r, 0.07f * r, 0.004f, 5); }
                        w.at = Matrix4x4.identity;
                    }
                    break;
            }
        }

        // ---------- The tower ----------

        static void ShipTower(Works w, DesignPart p, Shape s, Design d)
        {
            Color main = d.main, trim = Color.Lerp(d.second, Dark, 0.2f), cream = Color.Lerp(main, Cream, 0.8f);
            w.at = Matrix4x4.TRS(s.On(s.body == Conch ? 0.47f : 0.35f, 0f), Quaternion.identity, Vector3.one * p.size);
            // (A round foot, so that it stands on every hull.)
            w.Of(Craft.Kind.Wood, trim).Round(V(0f, -0.4f, 0f), 18, (0f, 0.62f), (0.44f, 0.6f), (0.5f, 0.66f), (0.56f, 0.66f));
            w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 0.02f, 0f), 18, (0f, 0.62f), (0.02f, 0.68f), (0.07f, 0.68f), (0.09f, 0.62f));
            void Rail(float y, float r, int posts)
            {
                for (int i = 0; i < posts; i++) { float a = i * 2f * Mathf.PI / posts; w.Of(Craft.Kind.Wood, trim).Rod(V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), V(Mathf.Cos(a) * r, y + 0.24f, Mathf.Sin(a) * r), 0.022f, -1f, 5); }
                w.Of(Craft.Kind.Iron, Brass);
                Line(w, 20, x => V(Mathf.Cos(x * 2f * Mathf.PI) * r, y + 0.24f, Mathf.Sin(x * 2f * Mathf.PI) * r), 0.026f, -1f, 5);
            }
            void Panels(float y, float r, float wide, float high, int n, float from = 0f)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = from + i * 360f / n;
                    var was = w.at;
                    w.at = was * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, a, 0f), Vector3.one);
                    w.Of(Craft.Kind.Iron, Brass).Box(V(0f, y - 0.03f, r), wide + 0.07f, high + 0.07f, 0.05f);
                    w.Of(Craft.Kind.Painted, Lit, true).Box(V(0f, y, r + 0.015f), wide, high, 0.05f);
                    w.at = was;
                }
            }
            switch (p.id)
            {
                case "ship-lookout":
                    w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.4f)).Round(V(0f, 0.1f, 0f), 12, (0f, 0.5f), (1.05f, 0.36f));
                    foreach (float y in new[] { 0.35f, 0.75f }) w.Of(Craft.Kind.Iron, Brass).Round(V(0f, y, 0f), 12, (0f, 0.4f), (0.005f, 0.49f), (0.05f, 0.485f), (0.055f, 0.38f));
                    Panels(0.5f, 0.4f, 0.13f, 0.18f, 3, 30f);
                    w.Of(Craft.Kind.Wood, trim).Round(V(0f, 1.1f, 0f), 16, (0f, 0.38f), (0.08f, 0.68f), (0.13f, 0.68f), (0.131f, 0f));
                    Rail(1.23f, 0.64f, 10);
                    w.Of(Craft.Kind.Painted, cream).Round(V(0f, 1.22f, 0f), 12, (0f, 0.42f), (0.62f, 0.42f));
                    Panels(1.4f, 0.405f, 0.17f, 0.26f, 8);
                    w.Of(Works.Tiles, main).Round(V(0f, 1.82f, 0f), 16, (0f, 0.66f), (0.06f, 0.64f), (0.42f, 0.26f), (0.72f, 0.06f), (0.74f, 0f));
                    // (Seen from below, too.)
                    w.Of(Craft.Kind.Wood, trim).Round(V(0f, 1.82f, 0f), 16, (0f, 0f), (0.002f, 0.66f));
                    w.Of(Craft.Kind.Iron, Brass).Rod(V(0f, 2.5f, 0f), V(0f, 2.95f, 0f), 0.025f, 0.012f, 5);
                    w.Ball(V(0f, 2.62f, 0f), Vector3.one * 0.07f, 8, 6);
                    // The wheel it is steered with is as big as whoever turns it.
                    w.Of(Craft.Kind.Wood, Pale);
                    { var hub = V(0f, 1.5f, 0.55f); Line(w, 12, x => hub + V(Mathf.Cos(x * 6.2832f), Mathf.Sin(x * 6.2832f), 0f) * 0.15f, 0.02f, -1f, 5); for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 4f; var o = V(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.21f; w.Rod(hub - o, hub + o, 0.013f, -1f, 4); } }
                    break;
                case "ship-dome":
                    w.Of(Craft.Kind.Painted, main).Round(V(0f, 0.1f, 0f), 22, (0f, 0.66f), (0.5f, 0.66f));
                    Panels(0.24f, 0.63f, 0.16f, 0.2f, 9, 20f);
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 0.58f, 0f), 22, (0f, 0.66f), (0.02f, 0.78f), (0.1f, 0.78f), (0.12f, 0.66f));
                    Vector3 Dome(float a, float b, float r) => V(Mathf.Sin(a) * Mathf.Cos(b) * r, 0.68f + Mathf.Cos(a) * r, Mathf.Sin(a) * Mathf.Sin(b) * r);
                    // (Open in front, where the long glass looks out.)
                    w.Of(Craft.Kind.Painted, Color.Lerp(Glass, main, 0.12f)).Skin(26, 12, (u, v) => Dome(v * Mathf.PI * 0.5f, Mathf.PI * 0.5f + 0.2f + u * (2f * Mathf.PI - 0.4f), 0.72f), _ => V(0f, 0.68f, 0f));
                    w.Of(Craft.Kind.Painted, new Color(0.13f, 0.12f, 0.24f)).Skin(4, 12, (u, v) => Dome(v * Mathf.PI * 0.5f, Mathf.PI * 0.5f - 0.21f + u * 0.42f, 0.69f), _ => V(0f, 0.68f, 0f));
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int i = 0; i < 8; i++) { float b = Mathf.PI * 0.5f + 0.2f + i * (2f * Mathf.PI - 0.4f) / 7f; Line(w, 9, x => Dome(x * Mathf.PI * 0.5f, b, 0.725f), 0.024f, 0.03f, 5); }
                    w.Ball(V(0f, 1.42f, 0f), Vector3.one * 0.08f, 8, 6);
                    w.at *= Matrix4x4.TRS(V(0f, 0.95f, 0.3f), Quaternion.Euler(48f, 0f, 0f), Vector3.one);
                    w.Of(Craft.Kind.Iron, Copper).Round(V(0f, 0f, 0f), 14, (0f, 0.12f), (0.75f, 0.14f), (0.76f, 0.18f), (0.95f, 0.19f));
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 0.4f, 0f), 14, (0f, 0.12f), (0.01f, 0.165f), (0.07f, 0.165f), (0.08f, 0.12f));
                    w.Of(Craft.Kind.Painted, Lit, true).Round(V(0f, 0.93f, 0f), 14, (0f, 0.165f), (0.035f, 0.1f), (0.045f, 0f));
                    break;
                case "ship-light":
                    for (int i = 0; i < 5; i++) { float y0 = 0.1f + i * 0.34f, r0 = Mathf.Lerp(0.5f, 0.31f, i / 5f), r1 = Mathf.Lerp(0.5f, 0.31f, (i + 1) / 5f); w.Of(Craft.Kind.Painted, i % 2 == 0 ? cream : main).Round(V(0f, y0, 0f), 20, (0f, r0), (0.34f, r1)); }
                    Panels(0.35f, 0.44f, 0.12f, 0.17f, 2, 90f); Panels(0.95f, 0.36f, 0.12f, 0.17f, 2, 0f);
                    w.Of(Craft.Kind.Wood, trim).Round(V(0f, 1.78f, 0f), 18, (0f, 0.32f), (0.08f, 0.54f), (0.13f, 0.54f), (0.131f, 0f));
                    Rail(1.91f, 0.5f, 9);
                    w.Of(Craft.Kind.Painted, Lit, true).Round(V(0f, 1.9f, 0f), 14, (0f, 0.25f), (0.46f, 0.25f));
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int i = 0; i < 7; i++) { float a = i * 0.8976f; w.Rod(V(Mathf.Cos(a) * 0.29f, 1.9f, Mathf.Sin(a) * 0.29f), V(Mathf.Cos(a) * 0.29f, 2.37f, Mathf.Sin(a) * 0.29f), 0.022f, -1f, 5); }
                    w.Of(Works.Tiles, main).Round(V(0f, 2.34f, 0f), 18, (0f, 0.42f), (0.05f, 0.41f), (0.24f, 0.24f), (0.34f, 0.05f), (0.35f, 0f));
                    w.Of(Craft.Kind.Wood, trim).Round(V(0f, 2.34f, 0f), 18, (0f, 0f), (0.002f, 0.42f));
                    w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 2.74f, 0f), Vector3.one * 0.075f, 8, 6);
                    break;
                default:
                {
                    Color bark = new Color(0.52f, 0.36f, 0.24f);
                    w.Of(Works.Leaves, new Color(0.46f, 0.66f, 0.32f)).Ball(V(0f, 0.08f, 0f), V(0.58f, 0.13f, 0.58f), 14, 6);
                    w.Of(Craft.Kind.Wood, bark).Round(V(0f, 0.05f, 0f), 10, (0f, 0.36f), (0.2f, 0.24f), (0.9f, 0.18f), (1.5f, 0.15f));
                    foreach (var (a, y, len) in new[] { (20f, 1.05f, 0.75f), (140f, 1.2f, 0.7f), (260f, 0.95f, 0.72f) }) w.Rod(V(0f, y, 0f), V(0f, y + len * 0.55f, 0f) + Quaternion.Euler(0f, a, 0f) * V(0f, 0f, len), 0.09f, 0.04f, 6);
                    var greens = new[] { new Color(0.42f, 0.66f, 0.3f), new Color(0.55f, 0.74f, 0.33f), new Color(0.33f, 0.58f, 0.34f) };
                    int n = 0;
                    foreach (var b in new[] { V(0.26f, 1.62f, 0.7f), V(0.47f, 1.7f, -0.55f), V(-0.72f, 1.52f, -0.12f), V(0f, 2.12f, 0f), V(-0.35f, 1.95f, 0.45f), V(0.55f, 1.98f, 0.12f), V(-0.2f, 1.95f, -0.48f) }) w.Of(Works.Leaves, greens[n++ % 3]).Ball(b, V(0.46f, 0.36f, 0.46f), 12, 8);
                    w.Of(Craft.Kind.Painted, new Color(1f, 0.6f, 0.35f));
                    for (int i = 0; i < 9; i++) { float a = i * 0.7f; w.Ball(V(Mathf.Cos(a) * 0.85f, 1.5f + 0.1f * (i % 3), Mathf.Sin(a) * 0.85f), Vector3.one * 0.06f, 6, 5); }
                    // The house sits round the trunk, and a ladder goes up to it.
                    w.Of(Craft.Kind.Wood, trim).Round(V(0f, 0.62f, 0f), 14, (0f, 0.2f), (0.06f, 0.6f), (0.11f, 0.6f));
                    w.Of(Craft.Kind.Wood, Color.Lerp(Pale, main, 0.15f)).Box(V(0f, 0.72f, 0f), 0.66f, 0.44f, 0.62f);
                    w.Of(Works.Tiles, main).Gable(V(0f, 1.15f, 0f), 0.86f, 0.34f, 0.78f);
                    foreach (float z in new[] { 1f, -1f }) w.Of(Craft.Kind.Painted, Lit, true).Box(V(0f, 0.84f, z * 0.315f), 0.18f, 0.18f, 0.03f);
                    foreach (float x in new[] { 1f, -1f }) w.Box(V(x * 0.335f, 0.84f, 0f), 0.03f, 0.18f, 0.22f);
                    w.Of(Craft.Kind.Wood, Pale);
                    foreach (float x in new[] { 0.4f, 0.58f }) w.Rod(V(x, 0.05f, 0.42f), V(x, 0.74f, 0.32f), 0.02f, -1f, 5);
                    for (int i = 0; i < 5; i++) w.Rod(V(0.4f, 0.15f + i * 0.13f, 0.405f - i * 0.019f), V(0.58f, 0.15f + i * 0.13f, 0.405f - i * 0.019f), 0.015f, -1f, 5);
                    break;
                }
            }
            w.at = Matrix4x4.identity;
        }

        // ---------- The engine ----------

        /// Where its pods hang: on the right side, and the same on the left. mouth: how far below that the fire comes out, and how wide.
        static (Vector3[] at, float mouth, float wide) PodsAt(Shape s, DesignPart p)
        {
            float k = p.size;
            Vector3 P(float t, float off, float up) => V(Mathf.Max(0.5f, s.Wide(t)) + off * k, s.ride + up, (t - 0.5f) * s.len);
            return p.id switch
            {
                "ship-bells" => (new[] { P(0.34f, 0.72f, 0.12f) }, 0.62f * k, 0.62f * k),
                "ship-pipes" => (new[] { P(0.24f, 0.24f, -0.12f), P(0.76f, 0.24f, -0.12f) }, 0.72f * k, 0.3f * k),
                "ship-wheels" => (new[] { P(0.2f, 0.72f, -0.18f), P(0.8f, 0.72f, -0.18f) }, 0.28f * k, 0.5f * k),
                _ => (new[] { P(0.2f, 0.48f, -0.15f), P(0.8f, 0.48f, -0.15f) }, 0.84f * k, 0.32f * k)
            };
        }

        /// What holds them.
        static void Struts(Works w, Shape s, DesignPart p, Design d)
        {
            foreach (var at in PodsAt(s, p).at)
                foreach (float side in new[] { 1f, -1f })
                {
                    var hub = V(at.x * side, at.y, at.z);
                    float t = at.z / s.len + 0.5f;
                    w.Of(Craft.Kind.Iron, Iron).Rod(s.Core(t), hub, 0.11f * p.size, 0.09f * p.size, 9);
                    w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.3f));
                    foreach (float dt in new[] { -0.07f, 0.07f }) w.Rod(s.On(t + dt, 128f * side, -0.05f), hub + V(-side * 0.1f, -0.06f, 0f), 0.05f, -1f, 6);
                    w.Of(Craft.Kind.Iron, Brass).Ball(hub, Vector3.one * 0.16f * p.size, 9, 7);
                }
        }

        static void Pod(Works w, DesignPart p, Design d)
        {
            Color main = d.main, cream = Color.Lerp(main, Cream, 0.75f), soot = new Color(0.1f, 0.08f, 0.08f);
            w.at = Matrix4x4.Scale(Vector3.one * p.size);
            // (Inside, below, it is black.)
            void Hole(float y, float r) { w.Of(Craft.Kind.Painted, soot); const int n = 20; for (int i = 0; i < n; i++) { float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n; w.Flat(V(0f, y + 9f, 0f), V(0f, y + r * 0.7f, 0f), V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), V(Mathf.Cos(b) * r, y, Mathf.Sin(b) * r)); } }
            switch (p.id)
            {
                case "ship-kettles":
                    w.Of(Craft.Kind.Iron, Copper).Round(V(0f, -0.45f, 0f), 20, (0f, 0.24f), (0.1f, 0.38f), (0.3f, 0.45f), (0.62f, 0.45f), (0.82f, 0.36f), (0.93f, 0.2f), (0.96f, 0f));
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float y in new[] { -0.2f, 0.12f }) w.Round(V(0f, y, 0f), 20, (0f, 0.42f), (0.005f, 0.475f), (0.06f, 0.475f), (0.065f, 0.42f));
                    w.Round(V(0f, -0.84f, 0f), 20, (0f, 0.36f), (0.03f, 0.37f), (0.3f, 0.22f), (0.42f, 0.2f));
                    w.Round(V(0f, 0.48f, 0f), 10, (0f, 0.1f), (0.12f, 0.1f), (0.13f, 0.14f), (0.18f, 0.14f), (0.24f, 0.04f));
                    w.Of(Craft.Kind.Painted, cream).Round(V(0f, 0.17f, 0f), 20, (0f, 0.4f), (0.01f, 0.462f), (0.12f, 0.455f), (0.13f, 0.4f));
                    // A clock that shows how hard it boils.
                    foreach (float x in new[] { 1f, -1f }) { var was = w.at; w.at = was * Matrix4x4.TRS(V(x * 0.44f, -0.02f, 0f), Quaternion.Euler(0f, 0f, -90f * x), Vector3.one); w.Of(Craft.Kind.Iron, Brass).Round(Vector3.zero, 12, (0f, 0.12f), (0.04f, 0.12f), (0.045f, 0.095f)); w.Of(Craft.Kind.Painted, Cream).Round(V(0f, 0.035f, 0f), 12, (0f, 0.095f), (0.012f, 0.095f)); w.at = was; }
                    Hole(-0.835f, 0.35f);
                    break;
                case "ship-bells":
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.62f, 0f), 28, (0f, 0.78f), (0.05f, 0.8f), (0.1f, 0.72f), (0.32f, 0.55f), (0.62f, 0.44f), (0.86f, 0.34f), (0.98f, 0.14f), (1f, 0f));
                    w.Of(Craft.Kind.Painted, main).Round(V(0f, -0.24f, 0f), 28, (0f, 0.5f), (0.01f, 0.545f), (0.13f, 0.49f), (0.14f, 0.44f));
                    w.Of(Craft.Kind.Painted, cream).Round(V(0f, -0.46f, 0f), 28, (0f, 0.6f), (0.01f, 0.69f), (0.05f, 0.65f), (0.06f, 0.58f));
                    w.Of(Craft.Kind.Iron, Copper);
                    Line(w, 10, x => V(Mathf.Cos(x * Mathf.PI) * 0.16f, 0.36f + Mathf.Sin(x * Mathf.PI) * 0.2f, 0f), 0.05f, -1f, 7);
                    for (int i = 0; i < 3; i++) { float a = i * 120f; var was = w.at; w.at = was * Matrix4x4.Rotate(Quaternion.Euler(0f, a, 0f)); w.Rod(V(0f, 0.32f, 0.12f), V(0f, -0.52f, 0.72f), 0.035f, -1f, 6); w.at = was; }
                    Hole(-0.615f, 0.76f);
                    break;
                case "ship-pipes":
                    for (int i = 0; i < 5; i++)
                    {
                        float z = (i - 2f) * 0.27f, high = 0.5f + 0.24f * i, r = 0.12f;
                        w.Of(Craft.Kind.Iron, i % 2 == 0 ? Brass : Copper).Round(V(0f, -0.6f, z), 12, (0f, r * 0.9f), (0.6f + high, r * 0.9f), (0.61f + high, r * 1.15f), (0.67f + high, r * 1.15f), (0.68f + high, r * 0.7f));
                        w.Round(V(0f, -0.74f, z), 12, (0f, r * 1.25f), (0.02f, r * 1.25f), (0.16f, r * 0.85f));
                        w.Of(Craft.Kind.Painted, soot).Box(V(0.1f, high - 0.22f, z), 0.05f, 0.09f, 0.12f);
                        w.Of(Craft.Kind.Painted, soot).Ball(V(0f, 0.08f + high, z), V(r * 0.68f, 0.012f, r * 0.68f), 10, 4);
                        Hole2(z);
                    }
                    void Hole2(float z) { var was = w.at; w.at = was * Matrix4x4.Translate(V(0f, 0f, z)); Hole(-0.735f, 0.145f); w.at = was; }
                    w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.2f)).Box(V(0f, -0.14f, 0f), 0.34f, 0.24f, 1.45f);
                    w.Of(Craft.Kind.Painted, main).Box(V(0f, -0.09f, 0f), 0.38f, 0.13f, 1.49f);
                    break;
                default:
                    // It lies flat, turns, and each cup on it spits fire.
                    Vector3 Dir(float a) => V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    w.Of(Craft.Kind.Painted, main);
                    Line(w, 28, x => Dir(x * 2f * Mathf.PI) * 0.62f, 0.09f, -1f, 9);
                    w.Of(Craft.Kind.Iron, Brass);
                    Line(w, 28, x => Dir(x * 2f * Mathf.PI) * 0.62f + V(0f, 0.09f, 0f), 0.03f, -1f, 5);
                    w.Round(V(0f, -0.14f, 0f), 14, (0f, 0.12f), (0.03f, 0.19f), (0.26f, 0.19f), (0.36f, 0.08f), (0.38f, 0f));
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.35f)).Rod(Dir(a) * 0.1f, Dir(a) * 0.6f, 0.05f, 0.04f, 6);
                        var was = w.at;
                        w.at = was * Matrix4x4.TRS(Dir(a) * 0.62f, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f) * Quaternion.Euler(22f, 0f, 0f), Vector3.one);
                        w.Of(Craft.Kind.Iron, i % 2 == 0 ? Copper : Brass).Round(V(0f, -0.3f, 0f), 12, (0f, 0.155f), (0.02f, 0.16f), (0.24f, 0.09f), (0.36f, 0.06f));
                        Hole(-0.295f, 0.15f);
                        w.at = was;
                    }
                    break;
            }
            w.at = Matrix4x4.identity;
        }

        void Pods(string key, Shape s, DesignPart p, Design d, bool apart)
        {
            var mesh = Mesh(key + "pod", w => Pod(w, p, d));
            foreach (float side in new[] { 1f, -1f })
                foreach (var at in PodsAt(s, p).at)
                {
                    var t = Put("pod", mesh, V(at.x * side, at.y, at.z));
                    movers.Add(new Mover { t = t, side = side, turn = at.z > 0f ? 0f : 0.5f, rest = t.localPosition });
                    if (apart) models.Add((p, t));
                }
        }

        // ---------- Its fires ----------

        Transform fires;
        readonly List<Transform> flames = new List<Transform>();
        Material fireStuff;
        float spun;

        void NoFlames()
        {
            if (fires != null) CellAssets.Kill(fires.gameObject);
            if (fireStuff != null) CellAssets.Kill(fireStuff);
            (fires, fireStuff) = (null, null);
            flames.Clear();
        }

        /// Its fires burn: power 0 not at all, 1 as hard as they can. back: they push it forward and not up (0..1).
        public void Burn(float power, float clock, float dt, Camera cam, float back = 0f)
        {
            if (!design.Ship || design.In(PartSlot.Moves) == null) return;
            spun += dt * power * 420f;
            foreach (var m in movers)
                m.t.localRotation = Quaternion.Euler(84f * back, 0f, 0f) * Quaternion.Euler(0f, way == "ship-wheels" ? spun * m.side : 0f, 0f);
            if (power <= 0.01f) { if (fires != null) fires.gameObject.SetActive(false); return; }
            var (_, mouth, wide) = PodsAt(shape, design.In(PartSlot.Moves));
            if (fires == null)
            {
                fires = new GameObject("fires").transform;
                fireStuff = new Material(Sea.Look("Fire")) { name = "Ship's fire", hideFlags = HideFlags.DontSave };
                fireStuff.SetFloat("_Smoke", 0.25f);
                foreach (var _2 in movers) flames.Add(MenuArt.Card("flame", fires, fireStuff, null, new Color(2.4f, 0.5f, 0.12f, 1f), 5));
            }
            fires.gameObject.SetActive(true);
            float size = transform.lossyScale.y, r = wide * size;
            fireStuff.SetFloat("_Rock", r);
            fireStuff.SetFloat("_Clock", clock);
            for (int i = 0; i < flames.Count; i++)
            {
                var t = movers[i].t;
                var down = transform.rotation * Quaternion.Euler(84f * back, 0f, 0f) * Vector3.down;
                float flick = 1f + 0.08f * Mathf.Sin(clock * 23f + i * 2.1f) + 0.05f * Mathf.Sin(clock * 37f + i);
                var head = t.position + down * (mouth * size - r * 0.55f);
                MenuArt.Streak(flames[i], head, head + down * r * Mathf.Lerp(2.5f, 13f, power) * flick, r * 5f, cam);
            }
        }

        /// Where its fires come out, seen from the ship (for smoke and light).
        public IEnumerable<Vector3> Mouths() { if (!design.Ship || design.In(PartSlot.Moves) == null) yield break; float mouth = PodsAt(shape, design.In(PartSlot.Moves)).mouth; foreach (var m in movers) yield return m.t.position + transform.rotation * Vector3.down * mouth * transform.lossyScale.y; }
    }
}

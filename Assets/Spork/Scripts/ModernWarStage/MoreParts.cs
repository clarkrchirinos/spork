using System;
using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The parts that came later: windows, thrusters and other engines with their flames, and more of every other kind. Plain shapes, all of them.
    public partial class VehicleBody
    {
        static readonly Color Blaze = new Color(1f, 0.5f, 0.16f), Glow = new Color(0.42f, 0.84f, 1f), Soot = new Color(0.1f, 0.08f, 0.08f);
        /// So that up looks backward, or forward.
        static readonly Matrix4x4 Aft = Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f)), Fore = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f));

        // ---------- What they are made of ----------

        /// Draws something at another place, or turned.
        static void Turned(Works w, Matrix4x4 m, Action draw) { var was = w.at; w.at = was * m; draw(); w.at = was; }
        /// A ring of metal round something that stands up and is as wide as this there.
        static void Band(Works w, float y, float r, float high = 0.05f) => w.Round(V(0f, y, 0f), 18, (0f, r * 0.9f), (0.005f, r + 0.025f), (high, r + 0.025f), (high + 0.005f, r * 0.9f));
        /// Where fire comes out, upward: a short pipe that opens a little, with something that shines deep in it.
        static void Nozzle(Works w, float r, float len, Color shell, Color light)
        {
            w.Of(Craft.Kind.Iron, shell).Round(Vector3.zero, 20, (0f, 0.55f * r), (0.14f * len, 0.7f * r), (0.55f * len, 0.84f * r), (len, r), (len, 0.88f * r), (0.42f * len, 0.62f * r));
            w.Of(Craft.Kind.Iron, Brass); Band(w, 0.2f * len, 0.72f * r, 0.03f); Band(w, len - 0.045f, r * 0.98f, 0.035f);
            w.Of(Craft.Kind.Painted, light, true).Round(V(0f, 0.43f * len, 0f), 16, (0f, 0.6f * r), (0.02f, 0.5f * r));
        }
        /// The smooth body of an engine, from its round nose up to where the nozzle begins.
        static void Cowl(Works w, float r, float len, Color c)
        {
            w.Of(Craft.Kind.Painted, c).Lathe(Vector3.zero, 20, (0f, 0f), (0.02f * len, 0.36f * r), (0.1f * len, 0.72f * r), (0.24f * len, 0.95f * r), (0.42f * len, r), (0.75f * len, 0.94f * r), (len, 0.62f * r));
            w.Of(Craft.Kind.Iron, Brass); Band(w, 0.3f * len, 0.97f * r); Band(w, 0.78f * len, 0.92f * r, 0.035f);
        }
        /// An engine that is open below and has blades in there. (The blades themselves turn, and are put in by whoever has it.)
        static void Intake(Works w, float r, float len, Color c, Color rim)
        {
            w.Of(Craft.Kind.Painted, Soot).Round(Vector3.zero, 20, (0.34f * len, 0f), (0.34f * len, 0.8f * r), (0.04f * len, 0.86f * r));
            w.Of(Craft.Kind.Iron, rim).Round(Vector3.zero, 20, (0.04f * len, 0.86f * r), (0f, 0.92f * r), (0f, 0.98f * r), (0.08f * len, 1.04f * r), (0.12f * len, r));
            w.Of(Craft.Kind.Painted, c).Lathe(Vector3.zero, 20, (0.1f * len, r), (0.4f * len, 1.02f * r), (0.7f * len, 0.94f * r), (len, 0.62f * r));
            w.Of(Craft.Kind.Iron, Brass); Band(w, 0.62f * len, 0.98f * r, 0.035f);
        }
        /// A flat piece, as thick as from back to front, with this outline (seen from in front).
        static void Slab(Works w, Vector2[] edge, float back, float front, bool behind = false)
        {
            var mid = Vector2.zero;
            foreach (var p in edge) mid += p / edge.Length;
            Vector3 P(Vector2 p, float z) => V(p.x, p.y, z);
            var inside = P(mid, (back + front) * 0.5f);
            for (int i = 0; i < edge.Length; i++)
            {
                Vector2 a = edge[i], b = edge[(i + 1) % edge.Length];
                w.Flat(inside, P(mid, front), P(a, front), P(b, front));
                if (behind) w.Flat(inside, P(mid, back), P(a, back), P(b, back));
                w.Flat(inside, P(a, back), P(b, back), P(b, front), P(a, front));
            }
        }
        static Vector2[] Scaled(Vector2[] edge, float k) { var o = new Vector2[edge.Length]; for (int i = 0; i < edge.Length; i++) o[i] = edge[i] * k; return o; }
        static Vector2[] Star(float r, float inner, int points = 5) { var o = new Vector2[points * 2]; for (int i = 0; i < o.Length; i++) { float a = i * Mathf.PI / points; o[i] = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (i % 2 == 0 ? r : inner); } return o; }
        static Vector2[] Square(float x, float y) => new[] { new Vector2(-x, -y), new Vector2(x, -y), new Vector2(x, y), new Vector2(-x, y) };
        static Vector2[] Arch(float x, float low, float high)
        {
            var o = new List<Vector2> { new Vector2(-x, low), new Vector2(x, low) };
            for (int i = 0; i <= 12; i++) { float a = i * Mathf.PI / 12f; o.Add(new Vector2(Mathf.Cos(a) * x, high + Mathf.Sin(a) * x)); }
            return o.ToArray();
        }
        /// A ring of rods, standing across z.
        static void Wreath(Works w, Vector3 mid, float r, float thick, int parts = 24, int sides = 7) => Line(w, parts, x => mid + V(Mathf.Sin(x * 2f * Mathf.PI), Mathf.Cos(x * 2f * Mathf.PI), 0f) * r, thick, -1f, sides);
        /// The same, lying flat.
        static void Halo(Works w, Vector3 mid, float r, float thick, int parts = 28, int sides = 8) => Line(w, parts, x => mid + V(Mathf.Sin(x * 2f * Mathf.PI), 0f, Mathf.Cos(x * 2f * Mathf.PI)) * r, thick, -1f, sides);

        // ---------- Windows ----------

        static void Window(Works w, DesignPart p, Shape s, Design d)
        {
            float t = one ? p.T : Mathf.Lerp(0.07f, 0.93f, p.along), k = p.size * (d.Air ? 0.64f : d.Ship ? 1.1f : 0.95f);
            foreach (float side in !one && Pair(p) ? Both : Right)
            {
                float a = p.turn * side;
                if (p.id == "win-long")
                {
                    // It bends round the hull.
                    float half = Mathf.Min(0.62f * k / s.len, 0.3f), tall = 0.13f * k / Mathf.Max(0.3f, (s.On(t, a) - s.Core(t)).magnitude) * Mathf.Rad2Deg, rim = 0.045f * k / s.len;
                    float t0 = Mathf.Max(0.015f, t - half), t1 = Mathf.Min(0.985f, t + half);
                    w.Of(Craft.Kind.Iron, Brass); Plate(w, s, t0, t1, a - tall * 1.38f, a + tall * 1.38f, 0.045f);
                    w.Of(Craft.Kind.Painted, Lit, true); Plate(w, s, t0 + rim, t1 - rim, a - tall, a + tall, 0.06f);
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int i = 1; i < 4; i++) { float at = Mathf.Lerp(t0, t1, i / 4f); Plate(w, s, at - rim * 0.4f, at + rim * 0.4f, a - tall, a + tall, 0.075f); }
                    continue;
                }
                if (p.id == "win-shield") { w.at = Stand(s, t, a) * Matrix4x4.Scale(Vector3.one * k); Shield(w); w.at = Matrix4x4.identity; continue; }
                // (Upright on the side of the hull, and looking out of it.)
                var n = s.Away(t, a);
                var up = Vector3.ProjectOnPlane(Vector3.up, n);
                if (up.sqrMagnitude < 0.12f) up = Vector3.ProjectOnPlane(Vector3.forward, n);
                w.at = Matrix4x4.TRS(s.On(t, a), Quaternion.LookRotation(n, up), Vector3.one * k);
                Pane(w, p.id, d);
                w.at = Matrix4x4.identity;
            }
        }

        static void Pane(Works w, string id, Design d)
        {
            Color frame = Color.Lerp(d.second, Dark, 0.15f);
            void Glass(Vector2[] edge, float rim, Craft.Kind k, Color c)
            {
                w.Of(k, c); Slab(w, edge, -0.14f, 0.055f);
                w.Of(Craft.Kind.Painted, Lit, true); Slab(w, Scaled(edge, rim), 0f, 0.072f);
            }
            void Bars(float x, float y) { w.Rod(V(-x, 0f, 0.075f), V(x, 0f, 0.075f), 0.018f, -1f, 5); w.Rod(V(0f, -y, 0.075f), V(0f, y, 0.075f), 0.018f, -1f, 5); }
            switch (id)
            {
                case "win-round":
                    Turned(w, Fore, () =>
                    {
                        w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.1f, 0f), 18, (0f, 0.21f), (0.15f, 0.205f), (0.18f, 0.15f));
                        w.Of(Craft.Kind.Painted, Lit, true).Round(V(0f, 0.05f, 0f), 18, (0f, 0.16f), (0.035f, 0.13f), (0.045f, 0f));
                    });
                    break;
                case "win-square": Glass(Square(0.21f, 0.21f), 0.78f, Craft.Kind.Wood, frame); w.Of(Craft.Kind.Wood, frame); Bars(0.17f, 0.17f); break;
                case "win-arch":
                    Glass(Arch(0.17f, -0.27f, 0.12f), 0.79f, Craft.Kind.Iron, Brass);
                    w.Of(Craft.Kind.Iron, Brass).Rod(V(0f, -0.21f, 0.075f), V(0f, 0.21f, 0.075f), 0.016f, -1f, 5);
                    foreach (float y in new[] { -0.07f, 0.09f }) w.Rod(V(-0.13f, y, 0.075f), V(0.13f, y, 0.075f), 0.016f, -1f, 5);
                    break;
                case "win-star": Glass(Star(0.29f, 0.145f), 0.72f, Craft.Kind.Iron, Brass); break;
                case "win-shutters":
                    Glass(Square(0.17f, 0.21f), 0.8f, Craft.Kind.Wood, frame);
                    w.Of(Craft.Kind.Wood, frame); Bars(0.13f, 0.17f);
                    foreach (float x in new[] { 1f, -1f })
                        Turned(w, Matrix4x4.TRS(V(x * 0.18f, 0f, 0.05f), Quaternion.Euler(0f, x * -14f, 0f), Vector3.one), () =>
                        {
                            w.Of(Craft.Kind.Painted, d.main); Slab(w, Array.ConvertAll(Square(0.085f, 0.21f), q => q + new Vector2(x * 0.09f, 0f)), -0.05f, 0.03f);
                            w.Of(Craft.Kind.Painted, Color.Lerp(d.main, Cream, 0.6f));
                            for (int i = 0; i < 4; i++) w.Rod(V(x * 0.03f, -0.14f + i * 0.093f, 0.032f), V(x * 0.15f, -0.14f + i * 0.093f, 0.032f), 0.018f, -1f, 5);
                        });
                    break;
                default:
                    // A ball of glass that bulges out, held by three hoops.
                    Turned(w, Fore, () => w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.12f, 0f), 20, (0f, 0.31f), (0.16f, 0.3f), (0.19f, 0.25f)));
                    w.Of(Craft.Kind.Painted, Color.Lerp(Color.Lerp(d.main, Color.white, 0.35f), new Color(0.62f, 0.9f, 0.94f), 0.75f), true).Ball(V(0f, 0f, 0.04f), V(0.26f, 0.26f, 0.24f), 18, 12);
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int i = 0; i < 3; i++) { float a = i * Mathf.PI / 3f; Line(w, 12, x => { float b = Mathf.Lerp(-1.5f, 1.5f, x); return V(Mathf.Cos(a) * Mathf.Sin(b) * 0.265f, Mathf.Sin(a) * Mathf.Sin(b) * 0.265f, 0.04f + Mathf.Cos(b) * 0.245f); }, 0.014f, -1f, 5); }
                    w.Ball(V(0f, 0f, 0.285f), Vector3.one * 0.03f, 8, 6);
                    break;
            }
        }

        /// It stands before somebody, bent round, and keeps the wind off.
        static void Shield(Works w)
        {
            Vector3 On(float u, float v) { float a = Mathf.Lerp(-1.15f, 1.15f, u); return V(Mathf.Sin(a) * 0.46f, Mathf.Lerp(-0.05f, 0.4f * (1f - 0.35f * Mathf.Abs(u * 2f - 1f)), v), Mathf.Cos(a) * 0.46f - 0.2f - 0.16f * v); }
            w.Of(Craft.Kind.Painted, new Color(0.74f, 0.93f, 0.96f)); Sheet(w, 14, 3, On, Vector3.forward);
            w.Of(Craft.Kind.Iron, Brass);
            Line(w, 14, x => On(x, 1f), 0.024f, -1f, 6); Line(w, 14, x => On(x, 0.1f), 0.03f, -1f, 6);
            foreach (float u in new[] { 0f, 0.33f, 0.67f, 1f }) w.Rod(On(u, 0f), On(u, 1f), 0.02f, -1f, 5);
        }

        // ---------- Things on a foot: engines, weapons and extras ----------

        static void ThingMore(Works w, string id, Design d)
        {
            Color main = d.main, trim = Color.Lerp(d.second, Dark, 0.25f), cream = Color.Lerp(main, Cream, 0.78f), steel = Color.Lerp(Iron, Color.white, 0.2f);
            void Foot(float high, float half = 0.2f) { foreach (float z in new[] { half, -half }) { w.Of(Craft.Kind.Iron, Iron).Rod(V(0.18f, -0.14f, z), V(0f, high, z), 0.05f, -1f, 6); w.Rod(V(-0.18f, -0.14f, z), V(0f, high, z), 0.05f, -1f, 6); } }
            void Ring() => w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.1f, 0f), 18, (0f, 0.47f), (0.13f, 0.46f), (0.17f, 0.38f));
            switch (id)
            {
                // ---- Engines of land vehicles ----
                case "thruster":
                case "twinjet":
                    foreach (float x in id == "thruster" ? new[] { 0f } : new[] { 0.3f, -0.3f })
                    {
                        float r = id == "thruster" ? 0.3f : 0.23f;
                        Turned(w, Matrix4x4.Translate(V(x, 0f, 0f)), () => Foot(0.34f));
                        Turned(w, Matrix4x4.Translate(V(x, 0.42f, 0.56f)) * Aft, () => { Cowl(w, r, 0.84f, main); Turned(w, Matrix4x4.Translate(V(0f, 0.78f, 0f)), () => Nozzle(w, r * 1.02f, 0.36f, steel, Blaze)); });
                        // (A pipe brings it what it burns.)
                        w.Of(Craft.Kind.Iron, Copper); Line(w, 8, u => V(x + r * 0.7f * Mathf.Cos(u * 1.6f), 0.4f + r * 0.95f * Mathf.Sin(u * 2.6f), 0.18f - 0.36f * u), 0.035f, -1f, 6);
                    }
                    if (id == "twinjet") w.Of(Craft.Kind.Painted, cream).Box(V(0f, 0.36f, 0.02f), 0.34f, 0.12f, 0.34f);
                    break;
                case "turbine":
                    Foot(0.3f, 0.24f);
                    Turned(w, Matrix4x4.Translate(V(0f, 0.52f, 0.52f)) * Aft, () => { Intake(w, 0.42f, 0.86f, main, Brass); Turned(w, Matrix4x4.Translate(V(0f, 0.8f, 0f)), () => Nozzle(w, 0.32f, 0.3f, steel, Blaze)); });
                    break;
                case "rocket":
                    foreach (float z in new[] { 0.36f, -0.3f }) { w.Of(Craft.Kind.Wood, trim).Box(V(0f, -0.16f, z), 0.62f, 0.3f, 0.14f); Turned(w, Matrix4x4.Translate(V(0f, 0.44f, z)) * Fore, () => { w.Of(Craft.Kind.Iron, Iron); Band(w, -0.04f, 0.34f, 0.08f); }); }
                    Turned(w, Matrix4x4.Translate(V(0f, 0.44f, 0.6f)) * Aft, () =>
                    {
                        w.Of(Craft.Kind.Painted, main).Round(Vector3.zero, 20, (0f, 0.34f), (1.1f, 0.34f), (1.14f, 0.24f));
                        w.Of(Craft.Kind.Painted, cream).Round(V(0f, 0.42f, 0f), 20, (0f, 0.33f), (0.005f, 0.35f), (0.24f, 0.35f), (0.245f, 0.33f));
                        Turned(w, Matrix4x4.Translate(V(0f, 1.1f, 0f)), () => Nozzle(w, 0.38f, 0.4f, steel, Blaze));
                    });
                    Turned(w, Matrix4x4.Translate(V(0f, 0.44f, 0.6f)) * Fore, () => w.Of(Craft.Kind.Iron, Brass).Lathe(Vector3.zero, 20, (-0.02f, 0.36f), (0.04f, 0.35f), (0.22f, 0.27f), (0.4f, 0.13f), (0.48f, 0f)));
                    foreach (float a in new[] { 90f, -90f, 0f }) Turned(w, Matrix4x4.Translate(V(0f, 0.44f, 0f)) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, a)) * Matrix4x4.Rotate(Quaternion.Euler(0f, -90f, 0f)), () => { w.Of(Craft.Kind.Painted, cream); Slab(w, new[] { new Vector2(-0.06f, 0.3f), new Vector2(-0.52f, 0.3f), new Vector2(-0.74f, 0.66f), new Vector2(-0.5f, 0.66f) }, -0.03f, 0.03f, true); });
                    break;
                case "fan":
                    w.Of(Craft.Kind.Wood, trim).Box(V(0f, -0.16f, 0f), 0.6f, 0.26f, 0.5f);
                    w.Of(Craft.Kind.Iron, Iron).Rod(V(0f, 0f, 0.12f), V(0f, 0.84f, 0.12f), 0.07f, 0.05f, 8);
                    Turned(w, Matrix4x4.Translate(V(0f, 0.84f, 0.32f)) * Aft, () => { w.Of(Craft.Kind.Iron, Copper).Round(Vector3.zero, 14, (0f, 0f), (0.02f, 0.12f), (0.1f, 0.17f), (0.34f, 0.17f), (0.38f, 0.08f)); });
                    Cage(w, V(0f, 0.84f, -0.08f), 0.7f, main);
                    break;
                case "core":
                    w.Of(Craft.Kind.Iron, Iron).Round(V(0f, -0.14f, 0f), 18, (0f, 0.4f), (0.16f, 0.38f), (0.22f, 0.26f));
                    w.Of(Craft.Kind.Painted, main).Round(V(0f, -0.02f, 0f), 18, (0f, 0.38f), (0.01f, 0.41f), (0.08f, 0.41f), (0.09f, 0.36f));
                    w.Of(Craft.Kind.Painted, Glow, true).Ball(V(0f, 0.46f, 0f), Vector3.one * 0.27f, 18, 12);
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int i = 0; i < 3; i++) Turned(w, Matrix4x4.Translate(V(0f, 0.46f, 0f)) * Matrix4x4.Rotate(Quaternion.Euler(0f, i * 60f, 0f)), () => Wreath(w, Vector3.zero, 0.36f, 0.032f, 24, 6));
                    w.Of(Craft.Kind.Iron, Copper); Halo(w, V(0f, 0.46f, 0f), 0.4f, 0.05f);
                    w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 0.85f, 0f), Vector3.one * 0.075f, 9, 6);
                    break;

                // ---- Weapons ----
                case "slinger":
                    Ring();
                    w.Of(Craft.Kind.Painted, main).Round(Vector3.up * 0.05f, 16, (0f, 0.4f), (0.14f, 0.38f), (0.2f, 0.28f));
                    foreach (float x in new[] { 0.27f, -0.27f }) { w.Of(Craft.Kind.Wood, trim).Rod(V(x, 0.14f, 0.3f), V(x, 0.8f, 0f), 0.06f, -1f, 7); w.Rod(V(x, 0.14f, -0.34f), V(x, 0.8f, 0f), 0.06f, -1f, 7); w.Rod(V(x, 0.18f, -0.4f), V(x, 0.18f, 0.4f), 0.055f, -1f, 7); }
                    w.Of(Craft.Kind.Iron, Brass).Rod(V(-0.36f, 0.8f, 0f), V(0.36f, 0.8f, 0f), 0.05f, -1f, 9);
                    // The arm is drawn back, with a stone in its spoon and a heavy box in front.
                    w.Of(Craft.Kind.Wood, Pale).Rod(V(0f, 0.52f, 0.5f), V(0f, 1.36f, -0.76f), 0.075f, 0.05f, 8);
                    w.Of(Craft.Kind.Iron, Iron).Box(V(0f, 0.22f, 0.5f), 0.36f, 0.36f, 0.3f);
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 1.34f, -0.8f), 14, (0f, 0f), (0.01f, 0.12f), (0.13f, 0.2f), (0.14f, 0.16f), (0.06f, 0.1f));
                    w.Of(Craft.Kind.Stone, Stone).Ball(V(0f, 1.53f, -0.8f), V(0.17f, 0.16f, 0.17f), 10, 7);
                    w.Of(Craft.Kind.Reeds, Cream * 0.9f).Rod(V(0f, 1.2f, -0.55f), V(0f, 0.2f, -0.36f), 0.025f, -1f, 5);
                    break;
                case "doublerattler":
                    Ring();
                    w.Of(Craft.Kind.Painted, main).Round(Vector3.up * 0.05f, 16, (0f, 0.38f), (0.2f, 0.36f), (0.28f, 0.22f));
                    foreach (float side in new[] { 0.25f, -0.25f })
                    {
                        w.Of(Craft.Kind.Iron, Iron).Rod(V(side * 0.4f, 0.24f, 0f), V(side, 0.5f, 0f), 0.06f, -1f, 6);
                        for (int i = 0; i < 4; i++) { float a = (i + 0.5f) * Mathf.PI / 2f; w.Of(Craft.Kind.Iron, Iron * 1.1f).Rod(V(side + Mathf.Cos(a) * 0.08f, 0.5f + Mathf.Sin(a) * 0.08f, 0.1f), V(side + Mathf.Cos(a) * 0.08f, 0.5f + Mathf.Sin(a) * 0.08f, 1.06f), 0.045f, 0.04f, 7); }
                        Turned(w, Matrix4x4.Translate(V(side, 0.5f, -0.36f)) * Fore, () => { w.Of(Craft.Kind.Iron, Brass).Round(Vector3.zero, 14, (0f, 0f), (0.02f, 0.12f), (0.1f, 0.17f), (0.44f, 0.17f), (0.5f, 0.12f)); Band(w, 0.72f, 0.13f); Band(w, 1.26f, 0.13f); });
                        w.Of(Craft.Kind.Painted, cream).Round(V(side, 0.66f, -0.1f), 12, (0f, 0.13f), (0.02f, 0.16f), (0.2f, 0.16f), (0.26f, 0.06f));
                    }
                    break;
                case "pipes":
                    Ring();
                    w.Of(Craft.Kind.Wood, trim).Box(V(0f, 0.04f, 0f), 0.86f, 0.28f, 0.42f);
                    w.Of(Craft.Kind.Painted, main).Box(V(0f, 0.12f, 0f), 0.9f, 0.1f, 0.46f);
                    // Five pipes, the longest in the middle, all with a wide mouth that looks forward.
                    for (int i = 0; i < 5; i++)
                    {
                        float x = (i - 2) * 0.19f, high = 0.92f - 0.17f * Mathf.Abs(i - 2);
                        w.Of(Craft.Kind.Iron, i % 2 == 0 ? Brass : Copper);
                        Line(w, 9, u => u < 0.6f ? V(x, 0.3f + high * u / 0.6f, -0.05f) : V(x, 0.3f + high + 0.16f * Mathf.Sin((u - 0.6f) / 0.4f * 1.57f), -0.05f + 0.16f * (1f - Mathf.Cos((u - 0.6f) / 0.4f * 1.57f))), 0.075f, 0.085f, 9);
                        Turned(w, Matrix4x4.Translate(V(x, 0.46f + high, 0.09f)) * Fore, () => { w.Round(Vector3.zero, 14, (0f, 0.08f), (0.12f, 0.1f), (0.24f, 0.17f), (0.24f, 0.14f), (0.08f, 0.07f)); w.Of(Craft.Kind.Painted, Soot).Round(V(0f, 0.085f, 0f), 12, (0f, 0.07f), (0.004f, 0.07f)); });
                    }
                    break;

                // ---- Extras ----
                case "x-fin":
                    Turned(w, Matrix4x4.Rotate(Quaternion.Euler(0f, -90f, 0f)), () =>
                    {
                        Vector2 P(float z, float y) => new Vector2(z, y);
                        w.Of(Craft.Kind.Painted, main); Slab(w, new[] { P(0.4f, -0.1f), P(-0.42f, -0.1f), P(-0.52f, 0.42f), P(-0.02f, 0.42f) }, -0.045f, 0.045f, true);
                        w.Of(Craft.Kind.Painted, cream); Slab(w, new[] { P(-0.02f, 0.42f), P(-0.52f, 0.42f), P(-0.58f, 0.68f), P(-0.28f, 0.68f) }, -0.045f, 0.045f, true);
                    });
                    w.Of(Craft.Kind.Iron, Brass).Rod(V(0f, 0f, 0.42f), V(0f, 0.7f, -0.27f), 0.04f, -1f, 7);
                    break;
                case "x-spike":
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.08f, 0f), 16, (0f, 0.25f), (0.13f, 0.24f), (0.15f, 0.2f));
                    w.Of(Craft.Kind.Painted, main).Round(V(0f, 0.05f, 0f), 16, (0f, 0.2f), (0.42f, 0.08f));
                    w.Of(Craft.Kind.Painted, cream).Round(V(0f, 0.47f, 0f), 16, (0f, 0.08f), (0.22f, 0f));
                    break;
                case "x-dome":
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.1f, 0f), 20, (0f, 0.35f), (0.13f, 0.34f), (0.15f, 0.3f));
                    w.Of(Craft.Kind.Painted, main).Ball(V(0f, 0.03f, 0f), V(0.3f, 0.27f, 0.3f), 20, 12);
                    w.Of(Craft.Kind.Painted, cream).Ball(V(0f, 0.25f, 0f), V(0.12f, 0.075f, 0.12f), 12, 8);
                    break;
                case "x-pipe":
                    // Out of the hull, back along it, and open at its end.
                    w.Of(Craft.Kind.Iron, Copper); Line(w, 12, u => u < 0.6f ? V(0f, 0.3f * Mathf.Sin(u / 0.6f * 1.57f) - 0.05f, 0.35f - 0.3f * (1f - Mathf.Cos(u / 0.6f * 1.57f))) : V(0f, 0.25f, 0.05f - (u - 0.6f) * 1.4f), 0.09f, -1f, 10);
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.08f, 0.35f), 14, (0f, 0.17f), (0.1f, 0.16f), (0.12f, 0.1f));
                    Turned(w, Matrix4x4.Translate(V(0f, 0.25f, -0.48f)) * Aft, () => { w.Round(Vector3.zero, 14, (0f, 0.09f), (0.14f, 0.15f), (0.14f, 0.12f), (0.04f, 0.08f)); w.Of(Craft.Kind.Painted, Soot).Round(V(0f, 0.045f, 0f), 12, (0f, 0.085f), (0.004f, 0.085f)); });
                    break;
                case "x-aerial":
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.08f, 0f), 12, (0f, 0.15f), (0.13f, 0.12f), (0.2f, 0.04f));
                    w.Of(Craft.Kind.Iron, steel).Rod(Vector3.zero, V(0f, 1.2f, 0f), 0.028f, 0.016f, 6);
                    for (int i = 0; i < 3; i++) { float y = 0.62f + i * 0.2f, x = 0.26f - 0.07f * i; w.Of(Craft.Kind.Iron, steel).Rod(V(-x, y, 0f), V(x, y, 0f), 0.018f, -1f, 5); foreach (float k in new[] { x, -x }) w.Of(Craft.Kind.Iron, Brass).Ball(V(k, y, 0f), Vector3.one * 0.035f, 7, 5); }
                    w.Of(Craft.Kind.Painted, Blaze, true).Ball(V(0f, 1.24f, 0f), Vector3.one * 0.07f, 10, 7);
                    break;
                case "x-hoop":
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.08f, 0f), 12, (0f, 0.15f), (0.12f, 0.12f));
                    for (int i = 0; i < 6; i++) { int n = i; w.Of(Craft.Kind.Painted, i % 2 == 0 ? main : cream); Line(w, 5, x => V(Mathf.Sin((n + x) * 1.0472f) * 0.3f, 0.36f + Mathf.Cos((n + x) * 1.0472f) * 0.3f, 0f), 0.07f, -1f, 10); }
                    break;
                case "x-barrel":
                    foreach (float z in new[] { 0.2f, -0.2f }) w.Of(Craft.Kind.Wood, trim).Box(V(0f, -0.1f, z), 0.42f, 0.16f, 0.09f);
                    Turned(w, Matrix4x4.Translate(V(0f, 0.24f, -0.38f)) * Fore, () =>
                    {
                        w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.35f)).Round(Vector3.zero, 16, (0f, 0f), (0f, 0.2f), (0.14f, 0.25f), (0.38f, 0.27f), (0.62f, 0.25f), (0.76f, 0.2f));
                        w.Of(Craft.Kind.Iron, Iron); Band(w, 0.12f, 0.245f); Band(w, 0.58f, 0.25f);
                    });
                    break;
                case "x-star":
                    Turned(w, Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f)), () =>
                    {
                        w.Of(Craft.Kind.Iron, Brass); Slab(w, Star(0.42f, 0.2f), -0.12f, 0.05f);
                        w.Of(Craft.Kind.Painted, cream); Slab(w, Star(0.32f, 0.15f), 0f, 0.085f);
                        w.Of(Craft.Kind.Painted, main).Ball(V(0f, 0f, 0.08f), V(0.1f, 0.1f, 0.06f), 12, 8);
                    });
                    break;
            }
        }

        /// What keeps fingers out of a fan.
        static void Cage(Works w, Vector3 mid, float r, Color c)
        {
            foreach (float z in new[] { 0.13f, -0.13f })
            {
                w.Of(Craft.Kind.Painted, c); Wreath(w, mid + V(0f, 0f, z), r, 0.045f, 28, 7);
                w.Of(Craft.Kind.Iron, Brass); Wreath(w, mid + V(0f, 0f, z * 1.25f), r * 0.55f, 0.016f, 20, 5);
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; w.Rod(mid + V(0f, 0f, z * 1.35f), mid + V(Mathf.Sin(a) * r, Mathf.Cos(a) * r, z), 0.014f, -1f, 5); }
            }
            w.Of(Craft.Kind.Iron, Brass);
            for (int i = 0; i < 8; i++) { float a = (i + 0.5f) * Mathf.PI / 4f; var o = V(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f); w.Rod(mid + o + V(0f, 0f, 0.13f), mid + o - V(0f, 0f, 0.13f), 0.03f, -1f, 5); }
        }

        // ---------- Armor ----------

        static void ArmourMore(Works w, string id, float size, Shape s, Design d, float side)
        {
            Color cream = Color.Lerp(d.main, Cream, 0.75f);
            if (id == "shields")
            {
                for (int i = 0; i < 6; i++)
                {
                    w.at = Stand(s, 0.14f + i * 0.144f, Down(s, side * 106f), 0.02f) * Matrix4x4.Scale(Vector3.one * size);
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.03f, 0f), 18, (0f, 0.28f), (0.08f, 0.275f), (0.09f, 0.23f));
                    w.Of(Craft.Kind.Painted, i % 2 == 0 ? d.main : cream).Lathe(V(0f, 0.055f, 0f), 18, (0f, 0.245f), (0.035f, 0.2f), (0.055f, 0.1f), (0.06f, 0f));
                    w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 0.11f, 0f), V(0.085f, 0.06f, 0.085f), 10, 7);
                    w.at = Matrix4x4.identity;
                }
                return;
            }
            // Thick ropes along both sides, tied at three places.
            float r = 0.075f * size;
            for (int i = 0; i < 3; i++) { float a = Down(s, side * (95f + i * 13f)); w.Of(Craft.Kind.Reeds, Color.Lerp(Pale, Cream, i % 2 == 0 ? 0.55f : 0.25f)); Line(w, 22, x => s.On(Mathf.Lerp(0.1f, 0.9f, x), a, r * 0.6f), r, -1f, 7); foreach (float t in new[] { 0.1f, 0.9f }) w.Ball(s.On(t, a, r * 0.6f), Vector3.one * r * 1.35f, 9, 6); }
            foreach (float t in new[] { 0.26f, 0.5f, 0.74f }) { w.Of(Craft.Kind.Cloth, d.main); Plate(w, s, t - 0.022f, t + 0.022f, Down(s, side * 90f), Down(s, side * 127f), r * 0.5f, r * 1.35f); }
        }

        // ---------- Wheels ----------

        /// How wide a wheel is to each side of its middle.
        static float Broad(float roll, string id) => id switch { "bigwheels" => 0.17f, "ballwheels" => roll * 0.66f, "starwheels" => 0.16f, "hover" => 0.44f, _ => 0.13f };

        static void WheelMore(Works w, string id, float r, Design d)
        {
            Color cream = Color.Lerp(d.main, Cream, 0.75f);
            if (id == "ballwheels")
            {
                // A ball in four stripes, on an axle.
                for (int i = 0; i < 8; i++) { float a0 = i * Mathf.PI / 4f, a1 = a0 + Mathf.PI / 4f; w.Of(Craft.Kind.Painted, i % 2 == 0 ? d.main : cream).Skin(5, 14, (u, v) => { float a = Mathf.Lerp(a0, a1, u), b = v * Mathf.PI; return V(Mathf.Cos(b) * r * 0.66f, Mathf.Sin(b) * Mathf.Sin(a) * r, Mathf.Sin(b) * Mathf.Cos(a) * r); }, _ => Vector3.zero); }
                w.Of(Craft.Kind.Iron, Brass);
                foreach (float x in new[] { 1f, -1f }) w.Ball(V(x * r * 0.64f, 0f, 0f), V(0.05f, r * 0.2f, r * 0.2f), 12, 8);
                Line(w, 28, x => V(0f, Mathf.Sin(x * 6.2832f), Mathf.Cos(x * 6.2832f)) * (r - 0.012f), 0.025f, -1f, 5);
                return;
            }
            // Seven spokes, each with a foot of its own.
            w.Of(Craft.Kind.Iron, Brass).Rod(V(-0.2f, 0f, 0f), V(0.2f, 0f, 0f), r * 0.2f, -1f, 12);
            for (int i = 0; i < 7; i++)
                Turned(w, Matrix4x4.Rotate(Quaternion.Euler(i * 360f / 7f, 0f, 0f)), () =>
                {
                    w.Of(Craft.Kind.Painted, d.main).Rod(V(0f, r * 0.1f, 0f), V(0f, r * 0.86f, 0f), 0.085f, 0.06f, 8);
                    w.Of(Craft.Kind.Wood, Tyre).Box(V(0f, r * 0.84f, 0f), 0.32f, r * 0.15f, r * 0.42f);
                });
            w.Of(Craft.Kind.Iron, Brass);
            foreach (float x in new[] { 0.07f, -0.07f }) Line(w, 21, k => V(x, Mathf.Sin(k * 6.2832f), Mathf.Cos(k * 6.2832f)) * 1f * 1f + V(0f, Mathf.Sin(k * 6.2832f), Mathf.Cos(k * 6.2832f)) * (r * 0.52f - 1f), 0.03f, -1f, 6);
        }

        /// It floats a hand over the ground, on blue light.
        static void Hover(Works w, float r, Design d)
        {
            w.Of(Craft.Kind.Painted, d.main).Lathe(V(0f, 0f, 0f), 24, (-0.12f, 0.36f), (-0.09f, 0.45f), (0f, 0.47f), (0.08f, 0.4f), (0.17f, 0.2f), (0.19f, 0f));
            w.Of(Craft.Kind.Iron, Brass); Halo(w, V(0f, -0.02f, 0f), 0.47f, 0.035f); Halo(w, V(0f, -0.11f, 0f), 0.37f, 0.03f);
            w.Of(Craft.Kind.Painted, Glow, true).Lathe(V(0f, -0.12f, 0f), 20, (-0.1f, 0f), (-0.09f, 0.14f), (-0.04f, 0.27f), (0f, 0.34f));
            w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 0.17f, 0f), V(0.12f, 0.08f, 0.12f), 12, 8);
        }

        // ---------- What moves boats ----------

        static bool RigMore(Works w, Shape s, DesignPart p, Design d)
        {
            Color main = d.main, trim = Color.Lerp(d.second, Dark, 0.25f), steel = Color.Lerp(Iron, Color.white, 0.2f);
            float k = p.size;
            switch (p.id)
            {
                case "boat-jets":
                case "boat-rocket":
                    foreach (var j in Some(JetsOf(d, p, s)))
                    {
                        float r = j.r, len = r * 3f;
                        w.at = Matrix4x4.Translate(j.at);
                        foreach (float z in new[] { len * 0.45f, len * 0.95f }) foreach (float x in new[] { 0.6f, -0.6f }) w.Of(Craft.Kind.Iron, Iron).Rod(V(x * r * 1.2f, -r * 1.55f, z), V(0f, 0f, z), 0.055f, -1f, 6);
                        w.at = Matrix4x4.Translate(j.at + V(0f, 0f, len + r)) * Aft;
                        if (p.id == "boat-rocket") Intake(w, r * 1.05f, len, main, Brass); else Cowl(w, r * 1.05f, len, main);
                        w.at *= Matrix4x4.Translate(V(0f, len * 0.95f, 0f));
                        Nozzle(w, r, r * 1.15f, steel, Blaze);
                        w.at = Matrix4x4.identity;
                    }
                    return true;
                case "boat-fan":
                {
                    var hub = FanHub(s, k);
                    w.Of(Craft.Kind.Wood, trim).Box(V(0f, hub.y - 1.05f * k - 0.12f, hub.z), 0.9f, 0.16f, 0.7f);
                    foreach (float x in new[] { 0.4f, -0.4f }) { w.Of(Craft.Kind.Iron, Iron).Rod(V(x, hub.y - 1.1f * k, hub.z + 0.3f), hub + V(0f, 0f, 0.14f), 0.055f, -1f, 6); w.Rod(V(x, hub.y - 1.1f * k, hub.z - 0.3f), hub + V(0f, 0f, 0.14f), 0.055f, -1f, 6); }
                    w.at = Matrix4x4.Translate(hub + V(0f, 0f, 0.5f)) * Aft;
                    w.Of(Craft.Kind.Iron, Copper).Round(Vector3.zero, 14, (0f, 0f), (0.02f, 0.15f), (0.1f, 0.21f), (0.4f, 0.21f), (0.44f, 0.1f));
                    w.at = Matrix4x4.identity;
                    Cage(w, hub, 1f * k, main);
                    // Two blades behind it steer.
                    w.Of(Craft.Kind.Painted, Color.Lerp(main, Cream, 0.75f)); foreach (float x in new[] { 0.35f, -0.35f }) w.Box(hub + V(x * k, -0.62f * k, -0.38f), 0.05f, 1.24f * k, 0.3f);
                    w.Of(Craft.Kind.Iron, Brass); foreach (float y in new[] { 0.5f, -0.5f }) w.Rod(hub + V(-0.8f * k, y * k, -0.24f), hub + V(0.8f * k, y * k, -0.24f), 0.03f, -1f, 5);
                    return true;
                }
                case "sternwheel":
                {
                    var hub = SternHub(s, k);
                    foreach (float x in new[] { 0.74f, -0.74f })
                    {
                        w.Of(Craft.Kind.Wood, trim).Rod(one ? hub + V(x * 0.6f, 0.2f * k, 0.62f * k + 0.2f) : V(x * 0.55f, s.On(0.1f, 0f).y, (0.1f - 0.5f) * s.len), hub + V(x, 0f, 0f), 0.09f, -1f, 7);
                        w.Of(Craft.Kind.Iron, Brass).Ball(hub + V(x, 0f, 0f), Vector3.one * 0.13f, 10, 7);
                    }
                    // A guard over it, open behind.
                    float r = 0.62f * k + 0.09f;
                    Vector3 Arc(float a, float x, float far) => hub + V(x, Mathf.Cos(a) * far, Mathf.Sin(a) * far);
                    w.Of(Craft.Kind.Painted, main).Skin(4, 12, (u, v) => Arc(Mathf.Lerp(-0.6f, 1.2f, v), Mathf.Lerp(-0.66f, 0.66f, u), r), _ => hub);
                    w.Skin(4, 12, (u, v) => Arc(Mathf.Lerp(-0.6f, 1.2f, v), Mathf.Lerp(-0.66f, 0.66f, u), r - 0.03f), v => hub + (Arc(Mathf.Lerp(-0.6f, 1.2f, v), 0f, r) - hub) * 9f);
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float x in new[] { 0.66f, -0.66f }) { Line(w, 12, v => Arc(Mathf.Lerp(-0.6f, 1.2f, v), x, r), 0.035f, -1f, 6); foreach (float a in new[] { -0.6f, 0.3f, 1.2f }) w.Rod(hub + V(x, 0f, 0f), Arc(a, x, r), 0.03f, -1f, 5); }
                    return true;
                }
            }
            return false;
        }

        static Vector3 FanHub(Shape s, float k) => V(0f, s.On(0.13f, 0f).y + 1.05f * k + 0.02f, (0.13f - 0.5f) * s.len);
        static Vector3 SternHub(Shape s, float k) => V(0f, 0.3f * k, -s.len * 0.5f - 0.62f * k - (Blunt(s.body, 0f) ? 0.22f : 0.12f) - (s.body == Twin ? 0.4f : 0f));

        /// The wheel behind a boat; it lies along x.
        static void SternWheel(Works w, float k, Design d)
        {
            float r = 0.62f * k;
            const int n = 10;
            foreach (float x in new[] { -0.52f, 0f, 0.52f })
            {
                w.Of(Craft.Kind.Iron, Brass); Line(w, 20, u => V(x, Mathf.Sin(u * 6.2832f) * r * 0.74f, Mathf.Cos(u * 6.2832f) * r * 0.74f), 0.028f, -1f, 5);
                for (int i = 0; i < n; i++) { float a = i * 2f * Mathf.PI / n; w.Of(Craft.Kind.Iron, Iron).Rod(V(x, 0f, 0f), V(x, Mathf.Sin(a), Mathf.Cos(a)) + V(0f, Mathf.Sin(a), Mathf.Cos(a)) * (r * 0.95f - 1f), 0.024f, -1f, 5); }
            }
            for (int i = 0; i < n; i++) Turned(w, Matrix4x4.Rotate(Quaternion.Euler(i * 360f / n, 0f, 0f)), () => w.Of(Craft.Kind.Wood, i % 2 == 0 ? Color.Lerp(d.second, Pale, 0.5f) : d.main).Box(V(0f, r * 0.66f, 0f), 1.2f, r * 0.34f, 0.045f));
            w.Of(Craft.Kind.Iron, Brass).Rod(V(-0.72f, 0f, 0f), V(0.72f, 0f, 0f), 0.09f, -1f, 9);
        }

        /// What stands in the middle of a boat, besides the first four.
        static void MiddleMore(Works w, string id, float size, Shape s, Design d)
        {
            Color main = d.main, trim = Color.Lerp(d.second, Dark, 0.25f), cream = Color.Lerp(main, Cream, 0.8f);
            w.at = Matrix4x4.TRS(V(0f, s.On(0.5f, 0f).y - 0.03f, -0.35f), Quaternion.identity, Vector3.one * size);
            float r = Mathf.Clamp(s.Wide(0.44f) * 0.68f, 0.5f, 0.74f);
            if (id == "roundhouse")
            {
                w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.45f)).Round(Vector3.zero, 24, (0f, r), (0.55f, r));
                w.Of(Craft.Kind.Iron, Brass); Band(w, 0f, r, 0.08f); Band(w, 0.5f, r, 0.08f);
                w.Of(Craft.Kind.Painted, main).Ball(V(0f, 0.55f, 0f), V(r * 0.99f, 0.5f, r * 0.99f), 26, 14);
                w.Of(Craft.Kind.Painted, cream);
                for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Line(w, 9, x => { float b = x * 1.45f; return V(Mathf.Cos(b) * Mathf.Sin(a) * r, 0.56f + Mathf.Sin(b) * 0.51f, Mathf.Cos(b) * Mathf.Cos(a) * r); }, 0.03f, -1f, 6); }
                w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 1.07f, 0f), V(0.12f, 0.08f, 0.12f), 10, 7);
                w.Of(Craft.Kind.Painted, cream).Box(V(0f, 0.03f, r - 0.02f), 0.34f, 0.44f, 0.09f);
                w.Of(Craft.Kind.Iron, Brass).Ball(V(0.1f, 0.24f, r + 0.045f), Vector3.one * 0.03f, 6, 4);
            }
            else
            {
                // A striped tent, open below, on six poles.
                const int n = 12;
                float R = r * 1.3f;
                Vector3 At(float a, float far, float y) => V(Mathf.Sin(a) * far, y, Mathf.Cos(a) * far);
                var mid = V(0f, 0.8f, 0f);
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                    w.Of(Craft.Kind.Cloth, i % 2 == 0 ? main : cream);
                    foreach (float inside in new[] { 1f, -1f })
                    {
                        w.Skin(3, 8, (u, v) => At(Mathf.Lerp(a, b, u), Mathf.Lerp(R, 0.03f, v), 0.78f + 0.72f * v * v + 0.12f * v), _ => inside > 0f ? mid + Vector3.down * 9f : mid + Vector3.up * 40f);
                        w.Skin(3, 1, (u, v) => At(Mathf.Lerp(a, b, u), R + 0.01f, Mathf.Lerp(0.62f - 0.07f * Mathf.Sin(u * Mathf.PI), 0.79f, v)), _ => inside > 0f ? mid : mid + At((a + b) * 0.5f, 9f, 0f));
                    }
                }
                for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; w.Of(Craft.Kind.Wood, trim).Rod(At(a, R * 0.95f, 0f), At(a, R * 0.95f, 0.79f), 0.035f, -1f, 6); }
                w.Rod(Vector3.zero, V(0f, 1.62f, 0f), 0.045f, -1f, 7);
                w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 1.68f, 0f), Vector3.one * 0.075f, 9, 6);
            }
            w.at = Matrix4x4.identity;
        }

        // ---------- Aircraft ----------

        static void WingsMore(Works w, DesignPart p, Shape s, Design d, float side, float wide, float y, float z)
        {
            float k = p.size;
            Color tip = Color.Lerp(d.main, Cream, 0.8f), wood = Color.Lerp(d.second, Pale, 0.3f);
            switch (p.id)
            {
                case "deltawings":
                    Wing(w, side, V(side * wide * 0.7f, y, z - 0.25f), 1.6f * k, 2.1f * k, 0.3f * k, 0.75f, 0.12f, d.main, tip, 4, 0.05f);
                    break;
                case "threewings":
                    for (int i = 0; i < 3; i++) Wing(w, side, V(i == 0 || one ? side * wide : 0f, y - 0.12f + i * 0.56f, z - 0.05f + i * 0.08f), 1.5f * k + (i == 0 || one ? 0f : wide), 0.74f * k, 0.6f * k, 0.05f, 0.08f, i == 1 ? Color.Lerp(d.main, Cream, 0.4f) : d.main, tip, 3);
                    w.Of(Craft.Kind.Wood, wood);
                    foreach (float dz in new[] { -0.18f, 0.2f }) { w.Rod(V(side * (wide + 1.1f * k), y - 0.1f, z + dz * k), V(side * (wide + 1.1f * k), y + 1f, z + 0.1f + dz * k), 0.032f, -1f, 6); if (one) w.Rod(V(side * wide, y - 0.12f, z + dz * 0.5f), V(side * wide, y + 1f, z + 0.1f + dz * 0.5f), 0.05f, -1f, 7); else w.Rod(s.On(0.55f, 42f * side), V(side * 0.3f, y + 1f, z + dz * k), 0.035f, -1f, 6); }
                    break;
                case "ringwing":
                {
                    if (side < 0f) break;
                    float rx = wide + 1.2f * k, ry = Mathf.Min(rx * 0.56f, 0.95f * k), deep = 0.42f * k;
                    var mid = V(0f, Mathf.Max(s.ride + 0.18f, ry + 0.16f), z);
                    Vector3 On(float a, float b) { var o = V(Mathf.Sin(a) * rx, Mathf.Cos(a) * ry, 0f); var n = V(Mathf.Sin(a) / rx, Mathf.Cos(a) / ry, 0f).normalized; return mid + o + n * Mathf.Sin(b) * 0.055f + V(0f, 0f, Mathf.Cos(b) * deep); }
                    for (int i = 0; i < 12; i++)
                    {
                        float a0 = i * Mathf.PI / 6f, a1 = a0 + Mathf.PI / 6f, am = (a0 + a1) * 0.5f;
                        w.Of(Craft.Kind.Cloth, i % 2 == 0 ? d.main : tip);
                        // (Outside and inside, each seen from its own side.)
                        foreach (float half in new[] { 0f, Mathf.PI }) w.Skin(5, 8, (u, v) => On(Mathf.Lerp(a0, a1, u), half + v * Mathf.PI), _ => mid + V(Mathf.Sin(am) * rx, Mathf.Cos(am) * ry, 0f) * (half == 0f ? 0.6f : 1.6f));
                    }
                    w.Of(Craft.Kind.Iron, Brass); Line(w, 48, x => On(x * 2f * Mathf.PI, 0f), 0.035f, -1f, 6);
                    w.Of(Craft.Kind.Wood, wood);
                    if (one) { foreach (float dz in new[] { -0.2f, 0.22f }) { w.Rod(mid + V(-rx + 0.03f, 0f, dz), mid + V(rx - 0.03f, 0f, dz), 0.045f, -1f, 6); w.Rod(mid + V(0f, -ry - 0.2f, dz), mid + V(0f, ry, dz), 0.045f, -1f, 6); } break; }
                    foreach (float x in new[] { 1f, -1f }) foreach (float dz in new[] { -0.2f, 0.22f }) w.Rod(V(x * wide * 0.5f, s.ride, z + dz), V(x * (rx - 0.03f), mid.y, z + dz), 0.05f, -1f, 6);
                    break;
                }
            }
        }

        static void TailMore(Works w, DesignPart p, Vector3 root, Design d)
        {
            float k = p.size;
            Color tip = Color.Lerp(d.main, Cream, 0.8f), wood = Color.Lerp(d.second, Pale, 0.3f);
            if (p.id == "twinfins")
            {
                foreach (float side in new[] { 1f, -1f })
                {
                    Wing(w, side, root + V(side * 0.04f, 0.06f, 0f), 0.72f * k, 0.6f * k, 0.5f * k, 0.1f, 0f, d.main, d.main, 1);
                    Turned(w, Matrix4x4.TRS(root + V(side * 0.7f * k, 0.06f, -0.08f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * k), () =>
                    {
                        Vector2 P(float z, float y) => new Vector2(z, y);
                        w.Of(Craft.Kind.Painted, d.main); Slab(w, new[] { P(0.32f, -0.12f), P(-0.3f, -0.12f), P(-0.4f, 0.42f), P(0.02f, 0.42f) }, -0.03f, 0.03f, true);
                        w.Of(Craft.Kind.Painted, tip); Slab(w, new[] { P(0.02f, 0.42f), P(-0.4f, 0.42f), P(-0.44f, 0.64f), P(-0.16f, 0.64f) }, -0.03f, 0.03f, true);
                    });
                }
                w.Of(Craft.Kind.Iron, Brass).Ball(root, Vector3.one * 0.12f, 10, 7);
                return;
            }
            // A short tunnel of cloth on four sticks.
            float r = 0.5f * k;
            var mid = root + V(0f, 0.16f, -0.5f * k);
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * Mathf.PI / 4f, a1 = a0 + Mathf.PI / 4f, am = (a0 + a1) * 0.5f;
                w.Of(Craft.Kind.Cloth, i % 2 == 0 ? d.main : tip);
                Sheet(w, 4, 3, (u, v) => { float a = Mathf.Lerp(a0, a1, u); return mid + V(Mathf.Sin(a) * r, Mathf.Cos(a) * r, Mathf.Lerp(0.26f, -0.26f, v) * k); }, V(Mathf.Sin(am), Mathf.Cos(am), 0f));
            }
            w.Of(Craft.Kind.Iron, Brass); foreach (float z in new[] { 0.26f, -0.26f }) Wreath(w, mid + V(0f, 0f, z * k), r, 0.03f, 24, 6);
            w.Of(Craft.Kind.Wood, wood); for (int i = 0; i < 4; i++) { float a = (i + 0.5f) * Mathf.PI / 2f; w.Rod(root + V(0f, 0.04f, 0f), mid + V(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0.2f * k), 0.035f, -1f, 6); }
        }

        static Vector3 GlowAt(Shape s, float k) => V(s.Wide(0.35f) + 0.62f * k, s.ride + 0.1f, -0.25f);

        /// The engines of aircraft that came later; false: it is one of the first three.
        static bool HoldsMore(Works w, Shape s, DesignPart p, Design d)
        {
            Color main = d.main, wood = Color.Lerp(d.second, Pale, 0.3f), steel = Color.Lerp(Iron, Color.white, 0.2f);
            float k = p.size;
            switch (p.id)
            {
                case "air-jets":
                    foreach (var j in Some(JetsOf(d, p, s)))
                    {
                        w.at = Matrix4x4.Translate(j.at + V(0f, 0f, 0.98f * k)) * Aft * Matrix4x4.Scale(Vector3.one * k);
                        Cowl(w, 0.22f, 0.76f, main);
                        w.at *= Matrix4x4.Translate(V(0f, 0.72f, 0f)); Nozzle(w, 0.22f, 0.26f, steel, Blaze);
                        w.at = Matrix4x4.identity;
                        w.Of(Craft.Kind.Wood, wood);
                        if (!one) foreach (float z in new[] { 0.34f, 0.66f }) w.Rod(V(0f, s.ride, j.at.z + z * k), j.at + V(0f, 0f, z * k), 0.06f, -1f, 6);
                    }
                    return true;
                case "air-rocket":
                    foreach (var j in JetsOf(d, p, s))
                    {
                        if (!one) foreach (float z in new[] { 0.5f, 0.95f }) w.Of(Craft.Kind.Iron, Iron).Rod(V(0f, s.ride, j.at.z + z * k), j.at + V(0f, 0f, z * k), 0.07f, -1f, 7);
                        w.at = Matrix4x4.Translate(j.at + V(0f, 0f, 1.35f * k)) * Aft * Matrix4x4.Scale(Vector3.one * k);
                        Intake(w, 0.3f, 1.05f, main, Brass);
                        w.at *= Matrix4x4.Translate(V(0f, 1f, 0f)); Nozzle(w, 0.29f, 0.35f, steel, Blaze);
                        w.at = Matrix4x4.identity;
                    }
                    return true;
                case "ringfans":
                case "turbines":
                    foreach (var (at, r) in Some(Airscrews(s, p)))
                    {
                        if (!one) w.Of(Craft.Kind.Wood, wood).Rod(V(0f, s.ride + 0.03f, at.z - 0.02f), at - V(0f, 0f, 0.02f), 0.06f, 0.05f, 7);
                        if (p.id == "turbines")
                        {
                            w.at = Matrix4x4.Translate(at + V(0f, 0f, 0.1f)) * Aft * Matrix4x4.Scale(Vector3.one * r / 0.24f);
                            Intake(w, 0.29f, 0.72f, main, Brass);
                            w.at *= Matrix4x4.Translate(V(0f, 0.68f, 0f)); Nozzle(w, 0.2f, 0.2f, steel, Blaze);
                            w.at = Matrix4x4.identity;
                            continue;
                        }
                        // A short tunnel round it.
                        Vector3 On(float u, float b) { float a = u * 2f * Mathf.PI, far = r + 0.09f + 0.05f * Mathf.Sin(b); return at + V(Mathf.Sin(a) * far, Mathf.Cos(a) * far, 0.17f * Mathf.Cos(b)); }
                        w.Of(Craft.Kind.Painted, main).Skin(26, 7, (u, v) => On(u, v * Mathf.PI), _ => at);
                        w.Of(Craft.Kind.Painted, Color.Lerp(main, Color.black, 0.3f)).Skin(26, 5, (u, v) => { var q = On(u, 0f) - at; q.z = Mathf.Lerp(0.17f, -0.17f, v); return at + q; }, v => at + V(0f, 0f, 0f) + Vector3.zero);
                        w.Of(Craft.Kind.Iron, Brass); foreach (float z in new[] { 0.17f, -0.17f }) Wreath(w, at + V(0f, 0f, z), r + 0.09f, 0.03f, 26, 6);
                        w.Rod(at + V(-r - 0.08f, 0f, -0.12f), at + V(r + 0.08f, 0f, -0.12f), 0.03f, -1f, 6); w.Rod(at + V(0f, -r - 0.08f, -0.12f), at + V(0f, r + 0.08f, -0.12f), 0.03f, -1f, 6);
                    }
                    return true;
                case "air-glow":
                    foreach (float side in Sides)
                    {
                        var at = V(side, 1f, 1f);
                        at = Vector3.Scale(at, GlowAt(s, k));
                        if (!one) w.Of(Craft.Kind.Wood, wood).Rod(V(0f, s.ride, at.z), at - V(side * 0.42f * k, 0f, 0f), 0.07f, -1f, 7);
                        w.Of(Craft.Kind.Painted, main); Wreath(w, at, 0.42f * k, 0.085f * k, 28, 10);
                        w.Of(Craft.Kind.Painted, Glow, true); Wreath(w, at - V(0f, 0f, 0.055f * k), 0.42f * k, 0.06f * k, 28, 8); w.Ball(at, Vector3.one * 0.12f * k, 14, 9);
                        w.Of(Craft.Kind.Iron, Brass);
                        for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; var o = V(Mathf.Sin(a), Mathf.Cos(a), 0f); w.Rod(at + o * 0.1f * k, at + o * 0.36f * k, 0.02f, -1f, 5); w.Ball(at + o * 0.5f * k, Vector3.one * 0.05f * k, 8, 5); }
                    }
                    return true;
            }
            return false;
        }

        // ---------- Flames ----------

        /// Where fire comes out of it, backward: the place on the hull, how wide, and how long at most.
        static List<(Vector3 at, float r, float len)> JetsOf(Design d, DesignPart p, Shape s)
        {
            var o = new List<(Vector3, float, float)>();
            float k = p.size;
            Vector3 On(float x, float y, float z) => s.On(Mathf.Lerp(0.07f, 0.93f, p.along), p.turn) + V(x, y, z) * k;
            switch (p.id)
            {
                case "thruster": o.Add((On(0f, 0.42f, -0.58f), 0.24f * k, 1.25f * k)); break;
                case "twinjet": foreach (float x in new[] { 0.3f, -0.3f }) o.Add((On(x, 0.42f, -0.58f), 0.185f * k, 1.1f * k)); break;
                case "turbine": o.Add((On(0f, 0.52f, -0.58f), 0.25f * k, 0.7f * k)); break;
                case "rocket": o.Add((On(0f, 0.44f, -0.9f), 0.31f * k, 1.9f * k)); break;
                case "boat-jets": foreach (float x in new[] { 1f, -1f }) o.Add((V(x * Mathf.Max(0.3f, s.Wide(0.12f) * 0.55f), s.On(0.12f, 0f).y + 0.36f * k, -s.len * 0.5f + 0.05f), 0.24f * k, 1.2f * k)); break;
                case "boat-rocket": o.Add((V(0f, s.On(0.12f, 0f).y + 0.56f * k, -s.len * 0.5f), 0.37f * k, 1.9f * k)); break;
                case "air-jets": foreach (float x in new[] { 1f, -1f }) o.Add((V(x * (s.Wide(0.4f) + 0.42f * k), s.ride + 0.02f, -0.85f * k), 0.18f * k, 1f * k)); break;
                case "air-rocket": o.Add((V(0f, s.On(0.3f, 0f).y + 0.36f * k, (0.3f - 0.5f) * s.len - 0.78f * k), 0.24f * k, 1.5f * k)); break;
                case "turbines": foreach (var (at, r) in Airscrews(s, p)) o.Add((at + V(0f, 0f, 0.1f - r * 3.7f), r * 0.68f, r * 2.6f)); break;
            }
            return o;
        }
        /// (For its picture on the shelf: it is best seen from behind.)
        public static bool Backward(string id) => id is "thruster" or "twinjet" or "turbine" or "rocket" or "boat-jets" or "boat-rocket" or "air-jets" or "air-rocket" or "air-glow" or "sternwheel";

        class Jet { public Transform t; public float r, len; }
        readonly List<Jet> jets = new List<Jet>();
        readonly List<Transform> spinners = new List<Transform>();
        float ran, blaze;
        /// How many flames it has.
        public int Flames => jets.Count;
        public float FlameLong => jets.Count == 0 ? 0f : jets[0].t.localScale.z;

        /// The flames, and the fans of the engine: what moves by itself, and isn't part of its size.
        void Lively(string key, Shape s, Design d, bool apart)
        {
            jets.Clear();
            spinners.Clear();
            (ran, blaze) = (0f, 0.4f);
            if (d.Ship) return;
            foreach (var p in d.parts)
            {
                if (p.Def == null) continue;
                if (p.free) { FreeFlames(key, s, d, p, apart); continue; }
                var all = JetsOf(d, p, s);
                // (In the maker it goes where its engine goes.)
                var under = apart ? models.Find(m => m.part == p).model ?? hull : hull;
                foreach (var (at, r, len) in all) jets.Add(new Jet { t = Put("flame", Flame(), at, under), r = r, len = len });
                if (p.id != "fan" && p.id != "turbine") continue;
                var spin = Put("blades", Mesh(key + "blades" + p.id, w => Airscrew(w, p.id == "fan" ? 0.6f : 0.33f, p.id == "fan" ? 4 : 8, d)), s.On(Mathf.Lerp(0.07f, 0.93f, p.along), p.turn) + (p.id == "fan" ? V(0f, 0.84f, -0.08f) : V(0f, 0.52f, 0.36f)) * p.size, under);
                spin.localScale = Vector3.one * p.size;
                spinners.Add(spin);
            }
            Burning(0f);
        }

        Mesh Flame() => Mesh("flame", w =>
        {
            w.at = Aft;
            w.Of(Craft.Kind.Painted, new Color(1f, 0.86f, 0.5f), true).Lathe(Vector3.zero, 14, (-0.12f, 0.72f), (0.08f, 0.94f), (0.2f, 0.92f), (0.34f, 0.74f));
            w.Of(Craft.Kind.Painted, Blaze, true).Lathe(Vector3.zero, 14, (0.33f, 0.76f), (0.5f, 0.52f), (0.75f, 0.22f), (1f, 0f));
            w.at = Matrix4x4.identity;
        });

        /// The flames are longer the faster it goes, and flicker.
        void Burning(float clock)
        {
            for (int i = 0; i < jets.Count; i++) { var j = jets[i]; j.t.localScale = new Vector3(j.r, j.r, j.len * Mathf.Max(0.02f, blaze) * (1f + 0.12f * Mathf.Sin(clock * 31f + i * 2.4f) + 0.07f * Mathf.Sin(clock * 53f + i))); }
        }
        void Drive(float dt, float clock)
        {
            if (jets.Count == 0 && spinners.Count == 0) return;
            float want = design.Air ? 0.15f + 0.7f * whirls : dt <= 0f ? blaze : 0.22f + 0.78f * Mathf.Clamp01(ran * Scale / dt / 7f);
            ran = 0f;
            blaze = Mathf.MoveTowards(blaze, design.Air && whirls < 0.05f ? 0f : want, dt * 1.6f);
            Burning(clock);
            foreach (var t in spinners) t.localRotation = Quaternion.Euler(0f, 0f, clock * Mathf.Rad2Deg * 9f);
        }

        // ---------- The great ship ----------

        static bool SailsMore(Works w, DesignPart p, Shape s, Design d)
        {
            float k = p.size;
            Color wood = Color.Lerp(d.second, Pale, 0.3f), main = d.main, cream = Color.Lerp(main, Cream, 0.8f);
            if (p.id == "ship-panels")
            {
                // Four dark panels on a boom at each side; they drink light.
                Color night = Color.Lerp(new Color(0.1f, 0.16f, 0.4f), main, 0.15f);
                foreach (float side in Sides)
                {
                    var root = s.On(0.52f, 66f * side, -0.05f);
                    w.at = Matrix4x4.TRS(root, Quaternion.Euler(0f, 0f, side * 14f), new Vector3(side, 1f, 1f) * k);
                    w.at = Matrix4x4.TRS(root, Quaternion.Euler(0f, 0f, side * 14f) * Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f), Vector3.one * k);
                    w.Of(Craft.Kind.Iron, Brass).Rod(V(-0.2f, 0f, 0f), V(3.25f, 0f, 0f), 0.075f, 0.05f, 8); w.Ball(Vector3.zero, Vector3.one * 0.2f, 12, 8); w.Ball(V(3.27f, 0f, 0f), Vector3.one * 0.09f, 9, 6);
                    for (int i = 0; i < 4; i++)
                        Turned(w, Matrix4x4.TRS(V(0.68f + i * 0.72f, 0.04f, 0f), Quaternion.Euler(-16f, 0f, 0f), Vector3.one), () =>
                        {
                            w.Of(Craft.Kind.Painted, i % 2 == 0 ? main : cream).Box(V(0f, 0f, 0f), 0.66f, 0.06f, 1.9f);
                            w.Of(Craft.Kind.Painted, night).Box(V(0f, 0.03f, 0f), 0.56f, 0.05f, 1.8f);
                            w.Of(Craft.Kind.Iron, Color.Lerp(Brass, Cream, 0.4f)); w.Box(V(0f, 0.045f, 0f), 0.02f, 0.045f, 1.8f);
                            for (int n = 0; n < 5; n++) w.Box(V(0f, 0.045f, -0.6f + n * 0.3f), 0.56f, 0.045f, 0.02f);
                        });
                }
                w.at = Matrix4x4.identity;
                return true;
            }
            if (p.id == "ship-fins")
            {
                // Five long fins that sweep back, round the hinder half.
                foreach (float a in Some(new[] { 0f, 58f, -58f, 106f, -106f }))
                {
                    float r = a * Mathf.Deg2Rad;
                    var out_ = V(Mathf.Sin(r), Mathf.Cos(r), 0f);
                    // (Its foot follows the hull.)
                    w.at = Matrix4x4.identity;
                    Vector3 On(float u, float v)
                    {
                        float t = Mathf.Lerp(0.5f, 0.1f, u), far = Mathf.Lerp(0f, (Mathf.Abs(a) > 90f ? 1.35f : 1.9f) * k, v);
                        var q = s.On(t, a, -0.1f);
                        return q + out_ * far + V(0f, 0f, -1.15f * k * v * v - v * Mathf.Lerp(0.95f, 0.1f, u) * k);
                    }
                    var flat = Vector3.Cross(out_, Vector3.forward);
                    foreach (var (v0, v1, c) in new[] { (0f, 0.66f, main), (0.66f, 1f, cream) })
                    {
                        w.Of(Craft.Kind.Painted, c);
                        foreach (float side in new[] { 1f, -1f }) w.Skin(8, 8, (u, v) => { float at = Mathf.Lerp(v0, v1, v); return On(u, at) + flat * side * 0.075f * (1f - 0.6f * at) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)); }, _ => On(0.5f, 0.5f) - flat * side * 40f);
                    }
                    w.Of(Craft.Kind.Iron, Brass); Line(w, 10, x => On(0f, x), 0.05f, 0.03f, 7); Line(w, 8, x => On(x, 1f), 0.03f, -1f, 6); Line(w, 10, x => On(1f, x), 0.03f, -1f, 6);
                }
                return true;
            }
            return false;
        }

        /// (On the foot that every tower has.)
        static bool TowerMore(Works w, string id, Design d)
        {
            Color main = d.main, trim = Color.Lerp(d.second, Dark, 0.2f), cream = Color.Lerp(main, Cream, 0.8f);
            if (id == "ship-bridge")
            {
                w.Of(Craft.Kind.Painted, main).Round(V(0f, 0.1f, 0f), 24, (0f, 0.62f), (0.22f, 0.86f), (0.34f, 0.88f));
                w.Of(Craft.Kind.Painted, Lit, true).Round(V(0f, 0.43f, 0f), 24, (0f, 0.8f), (0.26f, 0.76f));
                w.Of(Craft.Kind.Iron, Brass); Band(w, 0.42f, 0.84f, 0.04f);
                for (int i = 0; i < 14; i++) { float a = i * Mathf.PI / 7f; w.Rod(V(Mathf.Sin(a) * 0.82f, 0.43f, Mathf.Cos(a) * 0.82f), V(Mathf.Sin(a) * 0.79f, 0.7f, Mathf.Cos(a) * 0.79f), 0.028f, -1f, 5); }
                w.Of(Craft.Kind.Painted, cream).Lathe(V(0f, 0.68f, 0f), 26, (0f, 0f), (0f, 0.88f), (0.05f, 0.93f), (0.1f, 0.86f), (0.2f, 0.5f), (0.24f, 0f));
                // Arms to both sides, to see along the hull from.
                foreach (float x in new[] { 1f, -1f }) { w.Of(Craft.Kind.Painted, main).Box(V(x * 1.05f, 0.24f, 0f), 0.62f, 0.16f, 0.5f); w.Of(Craft.Kind.Painted, cream).Round(V(x * 1.38f, 0.18f, 0f), 14, (0f, 0.22f), (0.05f, 0.27f), (0.3f, 0.27f), (0.32f, 0.2f)); w.Of(Craft.Kind.Painted, Lit, true).Ball(V(x * 1.38f, 0.5f, 0f), V(0.17f, 0.12f, 0.17f), 12, 8); }
                w.Of(Craft.Kind.Iron, Brass).Rod(V(0f, 0.9f, -0.2f), V(0f, 1.5f, -0.3f), 0.035f, 0.015f, 6); w.Ball(V(0f, 1.52f, -0.3f), Vector3.one * 0.06f, 8, 6);
                return true;
            }
            if (id == "ship-needle")
            {
                w.Of(Craft.Kind.Painted, main).Lathe(V(0f, 0.1f, 0f), 20, (0f, 0.56f), (0.14f, 0.4f), (0.45f, 0.26f), (1.1f, 0.17f), (2f, 0.1f), (2.7f, 0.04f));
                foreach (var (y, r) in new[] { (0.7f, 0.42f), (1.25f, 0.33f), (1.75f, 0.24f) }) { w.Of(Craft.Kind.Painted, cream); Halo(w, V(0f, y, 0f), r, 0.055f); w.Of(Craft.Kind.Iron, Brass); for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2f + y; w.Rod(V(0f, y, 0f), V(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), 0.028f, -1f, 5); } }
                w.Of(Craft.Kind.Painted, Lit, true).Ball(V(0f, 2.86f, 0f), Vector3.one * 0.14f, 14, 9);
                w.Of(Craft.Kind.Iron, Brass); Band(w, 2.68f, 0.07f, 0.05f);
                return true;
            }
            return false;
        }

        static (Vector3[] at, float mouth, float wide)? PodsMore(Shape s, DesignPart p)
        {
            float k = p.size;
            Vector3 P(float t, float off, float up) => V(Mathf.Max(0.5f, s.Wide(t)) + off * k, s.ride + up, (t - 0.5f) * s.len);
            return p.id switch
            {
                "ship-thrusters" => (new[] { P(0.2f, 0.46f, -0.05f), P(0.8f, 0.46f, -0.05f) }, 0.86f * k, 0.31f * k),
                "ship-rockets" => (new[] { P(0.36f, 0.6f, 0.35f) }, 1.24f * k, 0.44f * k),
                "ship-ringjet" => (new[] { P(0.44f, 0.98f, -0.1f) }, 0.2f * k, 0.72f * k),
                "ship-turbines" => (new[] { P(0.24f, 0.6f, 0f), P(0.74f, 0.6f, 0f) }, 0.7f * k, 0.36f * k),
                "ship-glow" => (new[] { P(0.24f, 0.52f, -0.05f), P(0.76f, 0.52f, -0.05f) }, 0.62f * k, 0.3f * k),
                "ship-swivels" => (new[] { P(0.16f, 0.36f, -0.12f), P(0.5f, 0.36f, -0.12f), P(0.84f, 0.36f, -0.12f) }, 0.55f * k, 0.22f * k),
                _ => ((Vector3[], float, float)?)null
            };
        }
        /// (The glow engine burns blue.)
        static Color FireOf(string id) => id == "ship-glow" ? new Color(0.25f, 1.1f, 2.6f, 1f) : id == "ship-ringjet" ? new Color(0.9f, 0.55f, 2.2f, 1f) : new Color(2.4f, 0.5f, 0.12f, 1f);

        static bool PodMore(Works w, string id, Design d)
        {
            Color main = d.main, cream = Color.Lerp(main, Cream, 0.75f), steel = Color.Lerp(Iron, Color.white, 0.2f);
            // (Everything here looks down.)
            var down = Matrix4x4.Rotate(Quaternion.Euler(180f, 0f, 0f));
            switch (id)
            {
                case "ship-thrusters":
                    Turned(w, Matrix4x4.Translate(V(0f, 0.62f, 0f)) * down, () =>
                    {
                        Cowl(w, 0.4f, 1.04f, main);
                        w.Of(Craft.Kind.Painted, cream).Round(V(0f, 0.46f, 0f), 20, (0f, 0.39f), (0.005f, 0.415f), (0.2f, 0.412f), (0.205f, 0.38f));
                        Turned(w, Matrix4x4.Translate(V(0f, 0.98f, 0f)), () => Nozzle(w, 0.4f, 0.5f, steel, Blaze));
                        w.Of(Craft.Kind.Iron, Copper); for (int i = 0; i < 4; i++) { float a = (i + 0.5f) * Mathf.PI / 2f; var o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)); w.Rod(o * 0.4f + V(0f, 0.5f, 0f), o * 0.33f + V(0f, 1.18f, 0f), 0.045f, -1f, 6); }
                    });
                    break;
                case "ship-rockets":
                    Turned(w, Matrix4x4.Translate(V(0f, 1.25f, 0f)) * down, () =>
                    {
                        w.Of(Craft.Kind.Painted, cream).Lathe(Vector3.zero, 22, (0f, 0f), (0.1f, 0.1f), (0.3f, 0.25f), (0.52f, 0.36f), (0.7f, 0.4f));
                        w.Of(Craft.Kind.Painted, main).Round(V(0f, 0.7f, 0f), 22, (0f, 0.4f), (1.24f, 0.4f), (1.32f, 0.3f));
                        w.Of(Craft.Kind.Iron, Brass); foreach (float y in new[] { 0.68f, 1.2f, 1.78f }) Band(w, y, 0.4f, 0.07f);
                        w.Of(Craft.Kind.Painted, cream).Round(V(0f, 1.36f, 0f), 22, (0f, 0.39f), (0.005f, 0.412f), (0.26f, 0.412f), (0.265f, 0.39f));
                        Turned(w, Matrix4x4.Translate(V(0f, 1.96f, 0f)), () => Nozzle(w, 0.52f, 0.52f, steel, Blaze));
                        // Three fins at its foot.
                        for (int i = 0; i < 3; i++) Turned(w, Matrix4x4.Rotate(Quaternion.Euler(0f, i * 120f + 90f, 0f)), () => { w.Of(Craft.Kind.Painted, main); Slab(w, new[] { new Vector2(0.36f, 1.25f), new Vector2(0.36f, 1.86f), new Vector2(0.78f, 2.2f), new Vector2(0.78f, 1.85f) }, -0.04f, 0.04f, true); });
                    });
                    break;
                case "ship-ringjet":
                    w.Of(Craft.Kind.Painted, main); Halo(w, Vector3.zero, 0.76f, 0.2f, 36, 12);
                    w.Of(Craft.Kind.Iron, Brass); Halo(w, V(0f, 0.17f, 0f), 0.76f, 0.05f, 36, 7); Halo(w, V(0f, -0.1f, 0f), 0.94f, 0.04f, 36, 6); Halo(w, V(0f, -0.1f, 0f), 0.58f, 0.04f, 36, 6);
                    w.Of(Craft.Kind.Painted, new Color(0.86f, 0.62f, 1f), true); Halo(w, V(0f, -0.13f, 0f), 0.76f, 0.115f, 36, 9);
                    w.Of(Craft.Kind.Iron, steel); for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; var o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)); w.Rod(o * 0.1f, o * 0.62f, 0.05f, -1f, 7); }
                    w.Of(Craft.Kind.Painted, cream).Ball(Vector3.zero, V(0.24f, 0.2f, 0.24f), 16, 10); w.Of(Craft.Kind.Painted, new Color(0.86f, 0.62f, 1f), true).Ball(V(0f, -0.1f, 0f), V(0.15f, 0.15f, 0.15f), 12, 8);
                    break;
                case "ship-turbines":
                    Turned(w, Matrix4x4.Translate(V(0f, 0.6f, 0f)) * down, () =>
                    {
                        Intake(w, 0.5f, 1f, main, Brass);
                        // Its blades, seen from above.
                        for (int i = 0; i < 11; i++) Turned(w, Matrix4x4.Rotate(Quaternion.Euler(0f, i * 360f / 11f, 0f)) * Matrix4x4.TRS(V(0.24f, 0.13f, 0f), Quaternion.Euler(32f, 0f, 0f), Vector3.one), () => w.Of(Craft.Kind.Iron, steel).Ball(Vector3.zero, V(0.2f, 0.018f, 0.075f), 8, 5));
                        w.Of(Craft.Kind.Iron, Brass).Lathe(Vector3.zero, 14, (-0.04f, 0f), (0f, 0.08f), (0.1f, 0.13f), (0.24f, 0.13f));
                        w.Of(Craft.Kind.Painted, cream).Round(V(0f, 0.28f, 0f), 20, (0f, 0.49f), (0.005f, 0.525f), (0.14f, 0.525f), (0.145f, 0.49f));
                        Turned(w, Matrix4x4.Translate(V(0f, 0.95f, 0f)), () => Nozzle(w, 0.4f, 0.36f, steel, Blaze));
                    });
                    break;
                case "ship-glow":
                    // A ball of light between two caps, with copper wound round it.
                    w.Of(Craft.Kind.Painted, main).Lathe(V(0f, 0.3f, 0f), 20, (0f, 0.32f), (0.08f, 0.36f), (0.2f, 0.3f), (0.32f, 0.14f), (0.36f, 0f));
                    w.Of(Craft.Kind.Painted, Glow, true).Ball(V(0f, 0.02f, 0f), V(0.29f, 0.34f, 0.29f), 18, 12);
                    w.Of(Craft.Kind.Iron, Copper); foreach (float y in new[] { 0.2f, 0.05f, -0.1f }) Halo(w, V(0f, y, 0f), 0.37f, 0.045f, 24, 8);
                    w.Of(Craft.Kind.Iron, Brass); for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; var o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.36f; w.Rod(o + V(0f, 0.32f, 0f), o + V(0f, -0.26f, 0f), 0.03f, -1f, 6); }
                    Turned(w, Matrix4x4.Translate(V(0f, -0.2f, 0f)) * down, () => Nozzle(w, 0.37f, 0.44f, Color.Lerp(main, Cream, 0.3f), Glow));
                    break;
                case "ship-swivels":
                    w.Of(Craft.Kind.Iron, Brass).Ball(Vector3.zero, Vector3.one * 0.2f, 14, 9);
                    foreach (float z in new[] { 0.22f, -0.22f }) w.Of(Craft.Kind.Iron, Iron).Rod(V(0f, 0.03f, z), V(0f, -0.2f, z * 0.8f), 0.05f, -1f, 6);
                    Turned(w, Matrix4x4.Translate(V(0f, 0.3f, 0f)) * down, () => { Cowl(w, 0.25f, 0.62f, main); Turned(w, Matrix4x4.Translate(V(0f, 0.55f, 0f)), () => Nozzle(w, 0.27f, 0.3f, steel, Blaze)); });
                    break;
                default: return false;
            }
            return true;
        }
    }
}

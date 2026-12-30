using System;
using System.Collections.Generic;
using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What a design looks like, standing on the ground and looking along z: the hull with everything that sits still on it, the weapon
    /// (which turns), and the wheels, tracks or legs. Every part finds its place on every body, for all bodies are bent out of one formula.
    public partial class VehicleBody : MonoBehaviour
    {
        // ---------- The hull ----------

        /// The body cut across: how wide it is to each side, how far up and down it goes from its middle, and how round it is there (1 round, near 0 square).
        /// (top: how round it is above its middle, if that is another way than below.)
        struct Cut { public float wide, up, down, edge, top; }

        static bool Later(int body) => body % 20 > 3;
        static float Long(int body) => Later(body) ? MoreLong(body) : body >= Ark ? ShipLong(body) : body >= Bumble ? PlaneLong(body) : body >= Tub ? BoatLong(body) : body switch { 0 => 3.9f, 1 => 4.3f, 2 => 4.5f, _ => 3.7f };
        static bool Flat(int body) => body != 0;

        static Cut At(int body, float t)
        {
            if (Later(body)) return MoreAt(body, t);
            if (body >= Ark) return ShipAt(body, t);
            if (body >= Bumble) return PlaneAt(body, t);
            if (body >= Tub) return BoatAt(body, t);
            float u = Mathf.Abs(t * 2f - 1f);
            switch (body)
            {
                case 0: { float k = Mathf.Sqrt(Mathf.Max(0.0004f, 1f - Mathf.Pow(u, 2.5f))); return new Cut { wide = 1.02f * k, up = 0.8f * k, down = 0.52f * k, edge = 0.9f }; }
                case 1: { float k = 1f - 0.07f * Mathf.Pow(u, 5f); return new Cut { wide = 0.98f * k, up = 0.66f * k, down = 0.52f * k, edge = 0.4f }; }
                case 2: return new Cut { wide = Mathf.Lerp(1.06f, 0.66f, t * t), up = Mathf.Lerp(0.7f, 0.05f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, t))), down = Mathf.Lerp(0.4f, 0.2f, t * t), edge = 0.48f };
                default: { float k = 1f - 0.24f * u * u; return new Cut { wide = 0.9f * k, up = 0.9f * k, down = 0.74f * k, edge = 1f }; }
            }
        }

        public readonly struct Shape
        {
            public readonly int body;
            /// How far over the ground the middle of the hull is, how long it is, and how big its wheels are.
            public readonly float ride, len, roll;
            public Shape(Design d)
            {
                body = Array.IndexOf(DesignParts.BodiesOf(d.kind), d.Body) + (d.Boat ? Tub : d.Air ? Bumble : d.Ship ? Ark : 0);
                len = Long(body);
                (ride, roll) = (0f, 0f);
                (face, pt, pa, t0, a0, kt, reach, spot, Patched) = (0, 0f, 0f, 0f, 0f, 1f, 0f, Vector3.zero, false);
                if (d.Built) { ride = RideOfPlaced(this, d); return; }
                if (d.Boat) return;
                // (A set of wheels says how high it stands; free ones, and what hangs below, lift it.)
                var m = d.kind == 0 ? d.parts.Find(p => !p.free && p.Def?.slot == PartSlot.Moves) : null;
                float high = d.Air ? PlaneRide(body) : At(body, 0.5f).down + (d.Ship ? ShipClear : 0.12f);
                if (m != null)
                {
                    roll = RollOf(m);
                    high = At(body, 0.5f).down + m.id switch { "wheels" => roll * 0.9f, "bigwheels" => roll * 0.72f, "tracks" => roll * 0.95f, "ballwheels" => roll * 0.8f, "starwheels" => roll * 0.74f, "hover" => 0.42f, _ => roll * 0.82f };
                }
                var low = this;
                foreach (var p in d.parts) if (p.free && p.Def != null) high = Mathf.Max(high, RideFor(low, d, p));
                ride = high;
            }

            /// A hull by itself, with its middle at nothing.
            internal Shape(int body)
            {
                this = default;
                this.body = body;
                len = Long(body);
                kt = 1f;
            }

            /// A flat patch, lying down: across is x, out is up, and forward is forward. (What is drawn round t 0.5 and a0 is in its middle.)
            internal Shape(Shape of, float a0, float kt)
            {
                this = of;
                Patched = true;
                (face, t0, this.a0, this.kt, spot, reach) = (Lying, 0.5f, a0, kt, Vector3.zero, 0.55f);
                ride = 0f;
            }
            const int Lying = 3;

            // A patch of it, somewhere else: what would be drawn round t0 and a0 comes to where a part is. (On a flat end it is flat.)
            public readonly bool Patched;
            readonly int face;
            readonly float pt, pa, t0, a0, kt, reach;
            readonly Vector3 spot;
            internal Shape(Shape of, DesignPart p, float t0, float a0, float kt)
            {
                this = of;
                Patched = true;
                (this.t0, this.a0, this.kt) = (t0, a0, kt);
                face = of.HasFace(p.face) ? p.face : 0;
                // (It doesn't go over the ends.)
                pt = p.face == 0 ? kt < 1f ? Mathf.Clamp(p.T, 0.42f * kt + 0.02f, 0.98f - 0.42f * kt) : p.T : p.face == 1 ? 0.2f : 0.8f;
                pa = Mathf.Abs(p.turn);
                spot = Spot(of, p).at;
                reach = 0.55f;
            }

            /// Is it cut off flat there? (1 behind, 2 in front.)
            public bool HasFace(int which)
            {
                if (which == 0 || which == Lying) return false;
                var c = At(body, which - 1f);
                return c.wide > 0.2f && c.up + c.down > 0.2f;
            }
            /// The middle of a flat end.
            public Vector3 Middle(float t) => (On(t, 0f) + On(t, 180f)) * 0.5f;

            /// A place on the hull: how far forward, how far round (0 on top, 90 at the right side), and how far off it.
            public Vector3 On(float t, float round, float off = 0f)
            {
                if (Patched)
                {
                    if (face == Lying) return new Vector3((round - a0) * Mathf.Deg2Rad * reach, off, (t - t0) * kt * len);
                    if (face != 0) return spot + new Vector3((t - t0) * kt * len, (a0 - round) * Mathf.Deg2Rad * reach, face == 1 ? -off : off);
                    (t, round) = (Mathf.Clamp(pt + (t - t0) * kt, 0.004f, 0.996f), pa + round - a0);
                }
                var c = At(body, t);
                float a = round * Mathf.Deg2Rad, s = Mathf.Sin(a), k = Mathf.Cos(a), edge = k > 0f && c.top > 0f ? c.top : c.edge;
                float x = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), edge), y = Mathf.Sign(k) * Mathf.Pow(Mathf.Abs(k), edge);
                return new Vector3(x * (c.wide + off), ride + y * ((k > 0f ? c.up : c.down) + off), (t - 0.5f) * len);
            }
            public Vector3 Core(float t) => !Patched ? new Vector3(0f, ride, (t - 0.5f) * len) : face != 0 ? On(t, a0, -reach) : new Vector3(0f, ride, (Mathf.Clamp(pt + (t - t0) * kt, 0.004f, 0.996f) - 0.5f) * len);
            public Vector3 Away(float t, float round)
            {
                if (Patched && face == Lying) return Vector3.up;
                if (Patched && face != 0) return face == 1 ? Vector3.back : Vector3.forward;
                float t0 = Mathf.Max(0.02f, t - 0.02f), t1 = Mathf.Min(0.98f, t + 0.02f);
                var n = Vector3.Cross(On(t1, round) - On(t0, round), On(t, round + 2f) - On(t, round - 2f));
                return (Vector3.Dot(n, On(t, round) - Core(t)) < 0f ? -n : n).normalized;
            }
            public float Wide(float t) => At(body, t).wide;
        }

        static readonly Color Brass = new Color(0.92f, 0.68f, 0.28f), Iron = new Color(0.36f, 0.35f, 0.38f), Dark = new Color(0.2f, 0.15f, 0.13f), Tyre = new Color(0.27f, 0.19f, 0.15f), Lit = new Color(1f, 0.8f, 0.42f),
            Cream = new Color(0.97f, 0.91f, 0.78f), Pale = new Color(0.74f, 0.55f, 0.35f), Copper = new Color(0.88f, 0.5f, 0.3f), Stone = new Color(0.52f, 0.48f, 0.46f), Rose = new Color(1f, 0.72f, 0.66f);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// A bent plate on the hull, as thick as given, with its edges.
        static void Plate(Works w, Shape s, float t0, float t1, float a0, float a1, float thick, float from = 0f)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 11f)), m = Mathf.Max(1, Mathf.CeilToInt((t1 - t0) * (s.body >= Ark ? 72f : Later(s.body) ? 32f : 14f)));
            Vector3 P(float u, float v, float off) => s.On(Mathf.Lerp(t0, t1, v), Mathf.Lerp(a0, a1, u), off);
            w.Skin(n, m, (u, v) => P(u, v, from + thick), v => s.Core(Mathf.Lerp(t0, t1, v)));
            var mid = P(0.5f, 0.5f, from);
            foreach (float v in new[] { 0f, 1f }) for (int i = 0; i < n; i++) w.Flat(mid, P(i / (float)n, v, from - 0.02f), P((i + 1f) / n, v, from - 0.02f), P((i + 1f) / n, v, from + thick), P(i / (float)n, v, from + thick));
            if (Mathf.Abs(a1 - a0) > 359f) return;
            foreach (float u in new[] { 0f, 1f }) for (int j = 0; j < m; j++) w.Flat(mid, P(u, j / (float)m, from - 0.02f), P(u, (j + 1f) / m, from - 0.02f), P(u, (j + 1f) / m, from + thick), P(u, j / (float)m, from + thick));
        }

        /// Turned so that up is away from the hull there.
        static Matrix4x4 Stand(Shape s, float t, float round, float off = 0f)
        {
            var n = s.Away(t, round);
            var ahead = Vector3.ProjectOnPlane(Vector3.forward, n);
            return Matrix4x4.TRS(s.On(t, round, off), Quaternion.LookRotation(ahead.sqrMagnitude > 1e-4f ? ahead : Vector3.up, n), Vector3.one);
        }

        static void Knob(Works w, Shape s, float t, float round, float r, float off = 0f) => w.Ball(s.On(t, round, off), Vector3.one * r, 6, 4);

        static void Hull(Works w, Design d, Shape s)
        {
            if (d.Boat) { BoatHull(w, d, s); return; }
            if (d.Air) { PlaneHull(w, d, s); return; }
            if (d.Ship) { ShipHull(w, d, s); return; }
            if (Later(s.body)) { LandMore(w, d, s); return; }
            int body = s.body;
            Color main = d.main;
            // Painted above and below, with a brass rail between them.
            w.Of(Craft.Kind.Painted, main).Skin(22, 30, (u, v) => s.On(v, Mathf.Lerp(-70f, 70f, u)), s.Core);
            w.Of(Craft.Kind.Painted, main).Skin(26, 30, (u, v) => s.On(v, Mathf.Lerp(70f, 290f, u)), s.Core);
            float e0 = body == 0 ? 0.03f : 0f, e1 = 1f - e0;
            w.Of(Craft.Kind.Iron, Brass);
            foreach (float a in new[] { 1f, -1f }) Plate(w, s, e0, e1, 67f * a, 75f * a, 0.045f);
            if (Flat(body))
                foreach (float t in new[] { 0f, 1f })
                {
                    // The ends, and a rim round them.
                    const int n = 28;
                    var rim = new Vector3[n];
                    for (int i = 0; i < n; i++) rim[i] = s.On(t, i * 360f / n);
                    w.Of(Craft.Kind.Painted, main).Flat(s.Core(0.5f), rim);
                    if (body != 2) { w.Of(Craft.Kind.Iron, body == 3 ? Iron : Brass); Plate(w, s, t == 0f ? 0f : 0.95f, t == 0f ? 0.05f : 1f, 0f, 360f, 0.04f); }
                }
            // Hoops hold it together, with a stripe of paint between them.
            w.Of(Craft.Kind.Iron, body == 3 ? Iron : Brass);
            foreach (float t in body == 3 ? new[] { 0.24f, 0.74f } : body == 0 ? new[] { 0.2f, 0.8f } : new[] { 0.33f, 0.7f }) Plate(w, s, t - 0.014f, t + 0.014f, body == 3 ? 0f : -112f, body == 3 ? 360f : 112f, 0.035f);
            foreach (float a in new[] { 71f, -71f }) for (float t = 0.1f; t < 0.95f; t += 0.105f) Knob(w, s, t, a, 0.036f, 0.045f);
            w.Of(Craft.Kind.Painted, Color.Lerp(main, Cream, 0.72f));
            Plate(w, s, body == 0 ? 0.8f : 0.86f, body == 0 ? 0.835f : 0.9f, -66f, 66f, 0.03f);
            // The hatch the crew climbs in by.
            w.at = Matrix4x4.Translate(s.On(0.39f, 0f, -0.05f));
            w.Of(Craft.Kind.Iron, Brass).Round(Vector3.zero, 16, (0f, 0.34f), (0.13f, 0.33f), (0.15f, 0.27f));
            w.Of(Craft.Kind.Painted, Color.Lerp(main, Color.black, 0.22f)).Round(V(0f, 0.13f, 0f), 16, (0f, 0.28f), (0.07f, 0.25f), (0.13f, 0.14f), (0.15f, 0f));
            w.Of(Craft.Kind.Iron, Brass).Rod(V(-0.1f, 0.25f, 0f), V(0.1f, 0.25f, 0f), 0.025f, -1f, 5);
            w.at = Matrix4x4.identity;
            // Two lamps in front.
            float front = body == 0 ? 0.9f : 0.985f, low = body == 2 ? 78f : 66f;
            foreach (float a in new[] { low, -low })
            {
                w.at = Matrix4x4.TRS(s.On(front, a, 0.02f) + V(0f, 0.02f, 0.02f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.12f, 0f), 12, (0f, 0f), (0.04f, 0.09f), (0.2f, 0.135f), (0.22f, 0.11f));
                w.Of(Craft.Kind.Painted, Lit, true).Round(V(0f, 0.08f, 0f), 12, (0f, 0.11f), (0.035f, 0.08f), (0.05f, 0f));
                w.at = Matrix4x4.identity;
            }
        }

        static void Armour(Works w, string id, float size, Shape s, Design d)
        {
            float k = 0.075f * size;
            foreach (float side in Sides)
                switch (id)
                {
                    case "planks":
                        for (int i = 0; i < 3; i++)
                        {
                            w.Of(Craft.Kind.Wood, Color.Lerp(Pale, d.second, 0.2f + 0.22f * (i % 2)));
                            Plate(w, s, 0.13f + i * 0.012f, 0.86f - i * 0.02f, Down(s, side * (94f + i * 15f)), Down(s, side * (107f + i * 15f)), k);
                        }
                        w.Of(Craft.Kind.Iron, Iron);
                        foreach (float t in new[] { 0.2f, 0.5f, 0.78f }) { Plate(w, s, t - 0.02f, t + 0.02f, Down(s, side * 91f), Down(s, side * 139f), 0.03f, k); Knob(w, s, t, Down(s, side * 100f), 0.04f, k + 0.03f); Knob(w, s, t, Down(s, side * 129f), 0.04f, k + 0.03f); }
                        break;
                    case "scales":
                        for (int j = 2; j >= 0; j--)
                            for (int i = 0; i < 8; i++)
                            {
                                float t = 0.13f + (i + (j % 2) * 0.5f) * 0.1f, a = Down(s, side * (92f + j * 19f));
                                if (t > 0.9f) continue;
                                w.at = Stand(s, t, a, 0.02f) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, side * 14f));
                                w.Of(Craft.Kind.Painted, Color.Lerp(Color.Lerp(Cream, Rose, 0.25f + 0.25f * ((i * 3 + j) % 4)), d.main, 0.1f)).Ball(Vector3.zero, V(0.23f, 0.075f, 0.24f) * size, 9, 6);
                                w.at = Matrix4x4.identity;
                            }
                        break;
                    case "iron":
                        for (int i = 0; i < 3; i++)
                        {
                            float t0 = 0.12f + i * 0.255f, t1 = t0 + 0.235f;
                            w.Of(Craft.Kind.Iron, Color.Lerp(Iron, Color.white, 0.12f + 0.06f * (i % 2)));
                            Plate(w, s, t0, t1, Down(s, side * 88f), Down(s, side * 138f), k * 1.25f);
                            w.Of(Craft.Kind.Iron, Brass);
                            foreach (float t in new[] { t0 + 0.025f, t1 - 0.025f }) foreach (float a in new[] { 93f, 132f }) Knob(w, s, t, Down(s, side * a), 0.045f, k * 1.25f);
                        }
                        break;
                    case "shields":
                    case "ropes":
                        ArmourMore(w, id, size, s, d, side);
                        break;
                    default:
                        for (int i = 0; i < 9; i++)
                        {
                            float t = 0.1f + i * 0.1f;
                            w.at = Stand(s, t, Down(s, side * (90f + 9f * (i % 2))));
                            w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.03f, 0f), 7, (0f, 0.09f), (0.07f, 0.075f));
                            w.Of(Craft.Kind.Painted, Cream).Rod(Vector3.zero, V(0f, 0.4f, 0.03f) * size, 0.045f, 0.03f, 6);
                            w.Of(Craft.Kind.Painted, Dark).Rod(V(0f, 0.4f, 0.03f) * size, V(0f, 0.66f, 0.05f) * size, 0.03f, 0.002f, 6);
                            w.at = Matrix4x4.identity;
                        }
                        break;
                }
        }

        // ---------- What stands on it ----------

        /// Weapons, engines and charms, each round its own foot.
        static void Thing(Works w, string id, Design d)
        {
            Color main = d.main, trim = Color.Lerp(d.second, Dark, 0.25f);
            void Ring() { w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.1f, 0f), 18, (0f, 0.47f), (0.13f, 0.46f), (0.17f, 0.38f)); }
            // A tube along z.
            void Tube(Craft.Kind k, Color c, Vector3 from, params (float, float)[] rings) { var was = w.at; w.at = was * Matrix4x4.TRS(from, Quaternion.Euler(90f, 0f, 0f), Vector3.one); w.Of(k, c).Round(Vector3.zero, 14, rings); w.at = was; }
            void Mouth(Vector3 at, float r) { var was = w.at; w.at = was * Matrix4x4.TRS(at, Quaternion.Euler(90f, 0f, 0f), Vector3.one); w.Of(Craft.Kind.Painted, new Color(0.06f, 0.05f, 0.05f)).Round(Vector3.zero, 12, (0f, r), (0.004f, r)); w.at = was; }
            switch (id)
            {
                case "thrower":
                {
                    Ring();
                    w.Of(Craft.Kind.Painted, main).Round(Vector3.up * 0.05f, 16, (0f, 0.4f), (0.16f, 0.38f), (0.24f, 0.28f));
                    w.Of(Craft.Kind.Wood, trim);
                    foreach (float x in new[] { -0.29f, 0.29f }) { w.Box(V(x, 0.12f, -0.02f), 0.1f, 0.46f, 0.42f); }
                    var was = w.at;
                    w.at = was * Matrix4x4.TRS(V(0f, 0.46f, 0f), Quaternion.Euler(-17f, 0f, 0f), Vector3.one);
                    Tube(Craft.Kind.Iron, Color.Lerp(Iron, Copper, 0.25f), V(0f, 0f, -0.42f), (0f, 0f), (0.02f, 0.14f), (0.12f, 0.235f), (0.55f, 0.23f), (1.25f, 0.175f), (1.32f, 0.23f), (1.48f, 0.24f), (1.5f, 0.17f));
                    foreach (float z in new[] { -0.18f, 0.18f, 0.55f }) Tube(Craft.Kind.Iron, Brass, V(0f, 0f, z), (0f, 0.2f), (0.01f, 0.255f), (0.08f, 0.255f), (0.09f, 0.2f));
                    Mouth(V(0f, 0f, 1.083f), 0.15f);
                    w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 0f, -0.46f), Vector3.one * 0.075f, 8, 6);
                    w.at = was;
                    w.Of(Craft.Kind.Stone, Stone);
                    foreach (var p in new[] { V(-0.12f, 0.3f, -0.42f), V(0.12f, 0.3f, -0.42f), V(0f, 0.46f, -0.44f) }) w.Ball(p, Vector3.one * 0.115f, 8, 6);
                    w.Of(Craft.Kind.Wood, Pale).Box(V(0f, 0.1f, -0.44f), 0.56f, 0.13f, 0.32f);
                    break;
                }
                case "rattler":
                {
                    Ring();
                    w.Of(Craft.Kind.Painted, main).Round(Vector3.up * 0.05f, 16, (0f, 0.36f), (0.2f, 0.34f), (0.28f, 0.2f));
                    w.Of(Craft.Kind.Wood, trim).Box(V(0f, 0.22f, -0.05f), 0.2f, 0.2f, 0.4f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        Tube(Craft.Kind.Iron, Iron * 1.1f, V(Mathf.Cos(a) * 0.12f, 0.5f + Mathf.Sin(a) * 0.12f, 0.1f), (0f, 0.05f), (1.02f, 0.046f), (1.03f, 0.02f));
                    }
                    foreach (float z in new[] { 0.28f, 0.98f }) Tube(Craft.Kind.Iron, Brass, V(0f, 0.5f, z), (0f, 0.1f), (0.005f, 0.19f), (0.06f, 0.19f), (0.065f, 0.1f));
                    Tube(Craft.Kind.Iron, Brass, V(0f, 0.5f, -0.3f), (0f, 0f), (0.02f, 0.15f), (0.1f, 0.22f), (0.4f, 0.22f), (0.45f, 0.15f));
                    // The drum on top, and the crank.
                    w.Of(Craft.Kind.Painted, Color.Lerp(main, Cream, 0.55f)).Round(V(0f, 0.7f, -0.05f), 14, (0f, 0.2f), (0.02f, 0.24f), (0.26f, 0.24f), (0.3f, 0.16f), (0.36f, 0.05f));
                    w.Of(Craft.Kind.Iron, Brass).Rod(V(0.2f, 0.5f, -0.12f), V(0.42f, 0.5f, -0.12f), 0.03f, -1f, 6);
                    w.Rod(V(0.4f, 0.5f, -0.12f), V(0.4f, 0.32f, -0.2f), 0.028f, -1f, 6);
                    w.Of(Craft.Kind.Wood, Pale).Rod(V(0.36f, 0.32f, -0.2f), V(0.54f, 0.32f, -0.2f), 0.045f, -1f, 6);
                    break;
                }
                case "ram":
                    // (Its foot is the front of the hull.)
                    Tube(Craft.Kind.Wood, Pale, V(0f, 0f, -0.5f), (0f, 0f), (0.01f, 0.25f), (1.05f, 0.25f));
                    foreach (float z in new[] { 0.12f, 0.36f }) Tube(Craft.Kind.Iron, Brass, V(0f, 0f, z), (0f, 0.24f), (0.005f, 0.285f), (0.07f, 0.285f), (0.075f, 0.24f));
                    Tube(Craft.Kind.Iron, Iron, V(0f, 0f, 0.5f), (0f, 0.3f), (0.03f, 0.36f), (0.2f, 0.36f), (0.34f, 0.28f), (0.46f, 0.13f), (0.5f, 0f));
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; w.Ball(V(Mathf.Cos(a) * 0.36f, Mathf.Sin(a) * 0.36f, 0.62f), Vector3.one * 0.06f, 6, 4); }
                    w.Of(Craft.Kind.Reeds, Pale * 0.9f);
                    foreach (float x in new[] { -0.3f, 0.3f }) w.Rod(V(x, 0.34f, -0.1f), V(x * 0.75f, 0f, 0.24f), 0.04f, -1f, 5);
                    break;
                case "net":
                    Ring();
                    w.Of(Craft.Kind.Painted, main).Round(Vector3.up * 0.05f, 16, (0f, 0.38f), (0.18f, 0.36f), (0.26f, 0.22f));
                    Tube(Craft.Kind.Wood, trim, V(0f, 0.5f, -0.4f), (0f, 0f), (0.02f, 0.2f), (0.5f, 0.24f), (0.95f, 0.42f), (1f, 0.42f), (1.01f, 0.36f));
                    foreach (var (z, r) in new[] { (-0.25f, 0.24f), (0.12f, 0.275f), (0.5f, 0.42f) }) Tube(Craft.Kind.Iron, Brass, V(0f, 0.5f, z), (0f, r - 0.03f), (0.005f, r + 0.015f), (0.05f, r + 0.02f), (0.055f, r - 0.03f));
                    // The net looks out, with its stones.
                    w.Of(Craft.Kind.Reeds, Cream * 0.9f);
                    for (int i = 0; i < 5; i++) { float x = -0.24f + i * 0.12f, h = Mathf.Sqrt(0.1f - x * x); w.Rod(V(x, 0.5f - h, 0.62f), V(x, 0.5f + h, 0.62f), 0.018f, -1f, 4); w.Rod(V(-h, 0.5f + x, 0.63f), V(h, 0.5f + x, 0.63f), 0.018f, -1f, 4); }
                    w.Of(Craft.Kind.Stone, Stone);
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; w.Ball(V(Mathf.Cos(a) * 0.36f, 0.5f + Mathf.Sin(a) * 0.36f, 0.66f), Vector3.one * 0.075f, 7, 5); }
                    break;
                case "smoke":
                    Ring();
                    w.Of(Craft.Kind.Iron, Color.Lerp(Iron, Dark, 0.3f)).Round(Vector3.up * 0.06f, 18, (0f, 0.24f), (0.1f, 0.42f), (0.32f, 0.5f), (0.5f, 0.42f), (0.58f, 0.3f), (0.64f, 0.34f), (0.68f, 0.3f));
                    w.Of(Craft.Kind.Painted, new Color(0.55f, 0.5f, 0.62f)).Round(Vector3.up * 0.7f, 14, (0f, 0.28f), (0.02f, 0.26f));
                    w.Of(Craft.Kind.Iron, Brass);
                    for (int i = 0; i < 3; i++) { float a = i * 2f * Mathf.PI / 3f; w.Rod(V(Mathf.Cos(a) * 0.47f, 0.42f, Mathf.Sin(a) * 0.47f), V(Mathf.Cos(a) * 0.7f, 0.74f, Mathf.Sin(a) * 0.7f), 0.07f, 0.11f, 9); }
                    w.Of(Craft.Kind.Painted, main).Round(Vector3.up * 0.3f, 18, (0f, 0.49f), (0.01f, 0.515f), (0.09f, 0.515f), (0.1f, 0.49f));
                    break;
                case "horn":
                {
                    Ring();
                    w.Of(Craft.Kind.Wood, trim).Round(Vector3.zero, 10, (0f, 0.2f), (0.3f, 0.11f), (0.5f, 0.1f));
                    // A big flower of brass.
                    Tube(Craft.Kind.Iron, Brass, V(0f, 0.62f, -0.55f), (0f, 0f), (0.01f, 0.07f), (0.1f, 0.06f), (0.5f, 0.1f), (0.85f, 0.18f), (1.08f, 0.33f), (1.2f, 0.52f), (1.24f, 0.62f));
                    var was = w.at;
                    w.at = was * Matrix4x4.TRS(V(0f, 0.62f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                    w.Of(Craft.Kind.Painted, main).Skin(20, 7, (u, v) => { float a = u * 2f * Mathf.PI, r = Mathf.Lerp(0.6f, 0.09f, Mathf.Pow(v, 0.6f)), y = Mathf.Lerp(0.69f, 0.1f, v); return V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }, v => V(0f, -9f, 0f));
                    w.at = was;
                    w.Of(Craft.Kind.Painted, Color.Lerp(main, Cream, 0.7f));
                    for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f; w.Ball(V(Mathf.Cos(a) * 0.61f, 0.62f + Mathf.Sin(a) * 0.61f, 0.68f), Vector3.one * 0.075f, 7, 5); }
                    w.Of(Craft.Kind.Cloth, Rose).Ball(V(0f, 0.58f, -0.62f), V(0.16f, 0.15f, 0.12f), 9, 6);
                    break;
                }
                case "gifts":
                {
                    w.Of(Craft.Kind.Reeds, Pale).Round(Vector3.zero, 16, (0f, 0.36f), (0.16f, 0.43f), (0.36f, 0.5f), (0.4f, 0.54f), (0.45f, 0.5f), (0.4f, 0.44f));
                    w.Of(Craft.Kind.Reeds, Pale * 0.8f);
                    for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f; w.Rod(V(Mathf.Cos(a) * 0.5f, 0.4f + Mathf.Sin(a) * 0.62f, 0f), V(Mathf.Cos(b) * 0.5f, 0.4f + Mathf.Sin(b) * 0.62f, 0f), 0.035f, -1f, 6); }
                    foreach (var (p, r, c) in new[] { (V(-0.2f, 0.48f, 0.15f), 0.17f, new Color(0.95f, 0.36f, 0.3f)), (V(0.2f, 0.5f, 0.12f), 0.16f, new Color(1f, 0.72f, 0.25f)), (V(0f, 0.52f, -0.2f), 0.18f, new Color(0.6f, 0.8f, 0.35f)), (V(0.26f, 0.48f, -0.18f), 0.13f, Rose), (V(-0.27f, 0.48f, -0.14f), 0.14f, main) })
                        w.Of(Craft.Kind.Painted, c).Ball(p, Vector3.one * r, 10, 7);
                    w.Of(Craft.Kind.Cloth, Rose);
                    foreach (float x in new[] { -0.13f, 0.13f }) w.Ball(V(x, 1.05f, 0f), V(0.14f, 0.09f, 0.07f), 9, 6);
                    w.Ball(V(0f, 1.05f, 0f), Vector3.one * 0.06f, 7, 5);
                    break;
                }
                case "kettle":
                    w.Of(Craft.Kind.Iron, Copper).Round(V(0f, -0.12f, 0f), 18, (0f, 0.4f), (0.2f, 0.47f), (0.46f, 0.44f), (0.62f, 0.3f), (0.68f, 0.12f), (0.7f, 0f));
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 0.14f, 0f), 18, (0f, 0.45f), (0.005f, 0.485f), (0.06f, 0.485f), (0.065f, 0.45f));
                    w.Round(V(0f, 0.55f, 0f), 10, (0f, 0.1f), (0.08f, 0.09f), (0.13f, 0f));
                    w.Of(Craft.Kind.Iron, Iron).Round(V(-0.3f, 0.2f, -0.22f), 10, (0f, 0.11f), (0.85f, 0.1f), (0.86f, 0.15f), (1f, 0.17f), (1.01f, 0.1f));
                    w.Of(Craft.Kind.Iron, Copper).Rod(V(0.3f, 0.3f, 0.2f), V(0.5f, 0.02f, 0.3f), 0.055f);
                    w.Of(Craft.Kind.Painted, Lit, true).Box(V(0f, 0f, -0.47f), 0.26f, 0.18f, 0.06f);
                    w.Of(Craft.Kind.Painted, Cream).Round(V(0.18f, 0.44f, 0.1f), 9, (0f, 0.09f), (0.07f, 0.08f));
                    break;
                case "tread":
                    foreach (float x in new[] { -0.33f, 0.33f })
                    {
                        w.Of(Craft.Kind.Wood, trim);
                        const int n = 14;
                        for (int i = 0; i < n; i++)
                        {
                            float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                            Vector3 p = V(x, 0.5f + Mathf.Sin(a) * 0.56f, Mathf.Cos(a) * 0.56f), q = V(x, 0.5f + Mathf.Sin(b) * 0.56f, Mathf.Cos(b) * 0.56f);
                            w.Rod(p, q, 0.045f, -1f, 5);
                            if (i % 2 == 0) w.Rod(V(x, 0.5f, 0f), p, 0.03f, -1f, 5);
                        }
                        w.Of(Craft.Kind.Iron, Brass).Ball(V(x, 0.5f, 0f), Vector3.one * 0.09f, 8, 6);
                    }
                    w.Of(Craft.Kind.Wood, Pale);
                    for (int i = 0; i < 14; i++) { float a = i * 2f * Mathf.PI / 14f; w.Rod(V(-0.33f, 0.5f + Mathf.Sin(a) * 0.53f, Mathf.Cos(a) * 0.53f), V(0.33f, 0.5f + Mathf.Sin(a) * 0.53f, Mathf.Cos(a) * 0.53f), 0.035f, -1f, 5); }
                    w.Of(Craft.Kind.Wood, trim);
                    foreach (float x in new[] { -0.42f, 0.42f }) { w.Rod(V(x, -0.15f, -0.3f), V(x, 0.5f, 0f), 0.05f); w.Rod(V(x, -0.15f, 0.3f), V(x, 0.5f, 0f), 0.05f); }
                    break;
                case "sail":
                    w.Of(Craft.Kind.Wood, trim).Rod(V(0f, -0.2f, 0f), V(0f, 2.5f, -0.1f), 0.075f, 0.045f);
                    w.Of(Craft.Kind.Wood, Pale).Rod(V(-0.95f, 2.2f, -0.03f), V(0.95f, 2.2f, -0.03f), 0.04f);
                    w.Rod(V(-1.05f, 0.62f, 0.05f), V(1.05f, 0.62f, 0.05f), 0.04f);
                    w.Of(Craft.Kind.Cloth, main).Cloth(8, t => (V(-1f + 2f * t, 0.65f, 0.08f + 0.42f * Mathf.Sin(t * Mathf.PI)), V(-0.9f + 1.8f * t, 2.17f, 0.02f + 0.3f * Mathf.Sin(t * Mathf.PI))), 0f);
                    w.Of(Craft.Kind.Cloth, Cream).Cloth(8, t => (V(-1f + 2f * t, 1.2f, 0.1f + 0.41f * Mathf.Sin(t * Mathf.PI)), V(-0.96f + 1.92f * t, 1.5f, 0.09f + 0.385f * Mathf.Sin(t * Mathf.PI))), 0f);
                    w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 2.53f, -0.1f), Vector3.one * 0.09f, 8, 6);
                    break;
                case "spring":
                {
                    w.Of(Craft.Kind.Wood, trim).Box(V(0f, -0.12f, 0f), 0.95f, 0.18f, 0.72f);
                    w.Of(Craft.Kind.Iron, Color.Lerp(Iron, Color.white, 0.25f));
                    const int n = 46;
                    Vector3 P(int i) { float a = i * 2f * Mathf.PI / 11f; return V(-0.4f + 0.8f * i / n, 0.4f + Mathf.Cos(a) * 0.27f, Mathf.Sin(a) * 0.27f); }
                    for (int i = 0; i < n; i++) w.Rod(P(i), P(i + 1), 0.045f, -1f, 5);
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float x in new[] { -0.46f, 0.46f }) { var was = w.at; w.at = was * Matrix4x4.TRS(V(x, 0.4f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one); w.Round(V(0f, -0.04f, 0f), 16, (0f, 0f), (0f, 0.36f), (0.08f, 0.36f), (0.08f, 0f)); w.at = was; }
                    // The key to wind it up with.
                    w.Rod(V(0.46f, 0.4f, 0f), V(0.72f, 0.4f, 0f), 0.05f);
                    foreach (float y in new[] { -0.14f, 0.14f }) w.Ball(V(0.78f, 0.4f + y, 0f), V(0.045f, 0.13f, 0.09f), 9, 6);
                    break;
                }
                case "pennant":
                    w.Of(Craft.Kind.Wood, Pale).Rod(V(0f, -0.1f, 0f), V(0f, 1.5f, 0f), 0.03f, 0.02f, 6);
                    w.Of(Craft.Kind.Iron, Brass).Ball(V(0f, 1.53f, 0f), Vector3.one * 0.055f, 7, 5);
                    {
                        var was = w.at;
                        w.at = was * Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f));
                        w.Of(Craft.Kind.Cloth, main).Cloth(6, t => (V(0.02f + t * 0.95f, 0.98f + t * 0.2f, 0f), V(0.02f + t * 0.95f, 1.46f - t * 0.2f, 0f)), 0.09f);
                        w.at = was;
                    }
                    break;
                case "horns":
                {
                    Vector3 a = V(0f, -0.05f, 0f);
                    float thick = 0.13f;
                    for (int i = 0; i < 7; i++)
                    {
                        float k = (i + 1) / 7f;
                        Vector3 b = V(0f, Mathf.Sin(k * 1.5f) * 0.62f, 0.5f * k * k);
                        w.Of(Craft.Kind.Painted, Color.Lerp(Cream, new Color(0.5f, 0.34f, 0.24f), k * k)).Rod(a, b, thick, 0.13f * (1f - k) + 0.004f, 9);
                        (a, thick) = (b, 0.13f * (1f - k) + 0.004f);
                    }
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.04f, 0f), 10, (0f, 0.17f), (0.09f, 0.15f));
                    break;
                }
                case "lantern":
                    w.Of(Craft.Kind.Wood, trim).Rod(V(0f, -0.1f, 0f), V(0f, 0.55f, 0f), 0.04f, 0.03f, 6);
                    w.Of(Craft.Kind.Painted, Lit, true).Round(V(0f, 0.55f, 0f), 10, (0f, 0.09f), (0.1f, 0.15f), (0.28f, 0.15f), (0.34f, 0.09f));
                    w.Of(Craft.Kind.Iron, Brass).Round(V(0f, 0.87f, 0f), 10, (0f, 0.19f), (0.14f, 0f));
                    break;
                case "shell":
                    for (int i = 0; i < 11; i++)
                    {
                        float a = i * 0.72f, k = 1f - i / 12f;
                        w.Of(Craft.Kind.Painted, Color.Lerp(Rose, Cream, 0.5f + 0.5f * Mathf.Sin(i * 1.9f))).Ball(V(Mathf.Cos(a) * 0.17f * k, 0.05f + i * 0.035f, Mathf.Sin(a) * 0.17f * k), Vector3.one * (0.155f * k + 0.02f), 9, 6);
                    }
                    break;
                default: ThingMore(w, id, d); break;
            }
        }

        /// Where its shots come out, seen from its foot, and where the smoke of an engine does.
        static Vector3 Muzzle(string id) => id switch { "thrower" => V(0f, 0.78f, 1.05f), "rattler" => V(0f, 0.5f, 1.15f), "ram" => V(0f, 0f, 1f), "net" => V(0f, 0.5f, 0.7f), "smoke" => V(0f, 0.75f, 0f), "horn" => V(0f, 0.62f, 0.75f), "slinger" => V(0f, 1.3f, 0.3f), "doublerattler" => V(0f, 0.5f, 1.12f), "pipes" => V(0f, 1.2f, 0.35f), _ => V(0f, 0.7f, 0f) };

        // ---------- What it moves on ----------

        static void Wheel(Works w, float r, bool big, Design d)
        {
            // (Its axle lies along x.)
            float half = big ? 0.17f : 0.13f;
            w.at = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 90f));
            w.Of(Craft.Kind.Wood, Tyre).Round(Vector3.down * half, 20, (0f, r * 0.74f), (0f, r * 0.95f), (half * 0.4f, r), (half * 1.6f, r), (half * 2f, r * 0.95f), (half * 2f, r * 0.74f), (half * 2f, 0f));
            w.Of(Craft.Kind.Painted, d.main).Round(Vector3.down * (half + 0.012f), 20, (0f, 0f), (0f, r * 0.74f), (half * 2f + 0.024f, r * 0.74f), (half * 2f + 0.024f, 0f));
            w.Of(Craft.Kind.Iron, Brass).Round(Vector3.down * (half + 0.07f), 10, (0f, 0f), (0.01f, r * 0.17f), (half * 2f + 0.13f, r * 0.17f), (half * 2f + 0.14f, 0f));
            w.at = Matrix4x4.identity;
            int n = big ? 8 : 6;
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n;
                var o = V(0f, Mathf.Sin(a), Mathf.Cos(a));
                w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.5f));
                foreach (float x in new[] { -half - 0.02f, half + 0.02f }) w.Rod(o * r * 0.12f + V(x, 0f, 0f), o * r * 0.76f + V(x, 0f, 0f), r * 0.065f, -1f, 5);
            }
            if (!big) return;
            // Studs that grip.
            w.Of(Craft.Kind.Iron, Iron);
            for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f; w.at = Matrix4x4.Rotate(Quaternion.Euler(a * Mathf.Rad2Deg, 0f, 0f)); w.Box(V(0f, r * 0.965f, 0f), half * 1.5f, r * 0.06f, r * 0.13f); }
            w.at = Matrix4x4.identity;
        }

        public const int Phases = 4;
        /// One side's chain of wooden links; phase: how far it has run on, in parts of a link.
        static void Chain(Works w, float r, float len, int phase)
        {
            float straight = len - 2f * r, whole = 2f * straight + 2f * Mathf.PI * r;
            int n = Mathf.RoundToInt(whole / 0.27f);
            float each = whole / n;
            for (int i = 0; i < n; i++)
            {
                float s = (i + phase / (float)Phases) * each, a;
                Vector3 p;
                if (s < straight) (p, a) = (V(0f, 0f, straight * 0.5f - s), 180f);
                else if (s < straight + Mathf.PI * r) { float k = (s - straight) / r; (p, a) = (V(0f, r - Mathf.Cos(k) * r, -straight * 0.5f - Mathf.Sin(k) * r), 180f + k * Mathf.Rad2Deg); }
                else if (s < 2f * straight + Mathf.PI * r) (p, a) = (V(0f, 2f * r, -straight * 0.5f + s - straight - Mathf.PI * r), 0f);
                else { float k = (s - 2f * straight - Mathf.PI * r) / r; (p, a) = (V(0f, r + Mathf.Cos(k) * r, straight * 0.5f + Mathf.Sin(k) * r), k * Mathf.Rad2Deg); }
                w.at = Matrix4x4.TRS(p, Quaternion.Euler(a, 0f, 0f), Vector3.one);
                w.Of(Craft.Kind.Wood, i % 2 == 0 ? Tyre : Tyre * 1.25f).Box(V(0f, -0.05f, 0f), 0.5f, 0.09f, each * 0.86f);
                w.Of(Craft.Kind.Iron, Iron).Box(V(0f, 0.03f, 0f), 0.54f, 0.035f, each * 0.3f);
            }
            w.at = Matrix4x4.identity;
        }

        static void Leg(Works w, float high, Design d)
        {
            // (Its hip is at the middle, the ground this far below; it goes out to the right.)
            Vector3 knee = V(0.52f, 0.16f, 0f), foot = V(0.72f, -high, 0f);
            w.Of(Craft.Kind.Iron, Brass).Ball(Vector3.zero, Vector3.one * 0.17f, 10, 7);
            w.Of(Craft.Kind.Painted, d.main).Rod(Vector3.zero, knee, 0.12f, 0.1f, 9);
            w.Of(Craft.Kind.Iron, Brass).Ball(knee, Vector3.one * 0.135f, 10, 7);
            w.Of(Craft.Kind.Wood, Color.Lerp(d.second, Pale, 0.4f)).Rod(knee, foot + V(0f, 0.12f, 0f), 0.095f, 0.06f, 8);
            w.Of(Craft.Kind.Iron, Iron).Round(foot, 10, (0f, 0.17f), (0.06f, 0.16f), (0.16f, 0.06f));
        }

        // ---------- Putting it together ----------

        /// The weapon turns by itself; a wheel's or a leg's place, its side (-1 left) and its turn in the order of steps.
        public Transform hull, weapon;
        /// (A free one has also how it stands there, and how big it is.)
        class Mover { public Transform t; public string id; public float side, turn, roll, len, mouth, wide; public Vector3 rest; public bool wing; public Quaternion? stand; public Mesh[] links; }
        readonly List<Mover> movers = new List<Mover>();
        Mesh[] chain;
        /// (For the maker: which things belong to which part; the hull itself has none.)
        public readonly List<(DesignPart part, Transform model)> models = new List<(DesignPart, Transform)>();
        public Shape shape { get; private set; }
        public Design design { get; private set; }
        string way;
        Vector3 weaponAt, engineAt;
        /// The second one of a pair of weapons.
        Transform weapon2;
        bool smokes, second;
        /// Which way it looks when it rests. (Built by hand it can look anywhere.)
        Quaternion weaponRest = Quaternion.identity;
        float weaponSize = 1f, gone, kick;
        bool own;
        readonly List<Mesh> made = new List<Mesh>();
        /// The whole thing's size: half as wide, how high, half as long.
        public Vector3 Size { get; private set; }
        /// How much bigger than its meshes it is.
        public float Scale { get; private set; } = 1f;

        /// In the maker, what is made of blocks: a mesh for each part, for as long as it stays as it is. (Only what changes is made again.)
        readonly Dictionary<string, Mesh> mine = new Dictionary<string, Mesh>();
        readonly HashSet<string> used = new HashSet<string>();
        string all_ = "";
        string KeyOf(DesignPart p)
        {
            // (All that says how it looks, in one number: it is asked for every part at every step of the mouse.)
            ulong h = 14695981039346656037UL;
            void F(float v) { h = (h ^ (uint)BitConverter.SingleToInt32Bits(v)) * 1099511628211UL; h ^= h >> 29; }
            void V3(Vector3 v) { F(v.x); F(v.y); F(v.z); }
            V3(p.at); V3(p.lean); V3(p.stretch); V3(p.foot); V3(p.n);
            F(p.size); F((p.Both ? 2f : p.Left ? 1f : 0f) + (Bare ? 4f : 0f));
            if (p.drape != null) foreach (float v in p.drape) F(v);
            if (p.dabs != null) foreach (var c in p.dabs) { F(c.panel); F(c.side); F(c.color.r); F(c.color.g); F(c.color.b); }
            return "/" + p.id + h.ToString("x") + all_;
        }

        static readonly Dictionary<string, Mesh> kept = new Dictionary<string, Mesh>();
        /// Forgets all meshes that were made for the game.
        public static void Forget() { foreach (var m in kept.Values) if (m != null) CellAssets.Kill(m); kept.Clear(); }

        Mesh Mesh(string key, Action<Works> draw)
        {
            bool stays = own && key.StartsWith("/");
            if (stays) used.Add(key);
            if (!own && kept.TryGetValue(key, out var m) && m != null) return m;
            if (stays && mine.TryGetValue(key, out m) && m != null) return m;
            var w = new Works();
            draw(w);
            m = w.Build("vehicle");
            if (own) panels[m] = w.panels.ToArray();
            if (stays) mine[key] = m; else if (own) made.Add(m); else kept[key] = m;
            return m;
        }

        Transform Put(string what, Mesh mesh, Vector3 at, Transform under = null)
        {
            var go = new GameObject(what);
            go.transform.SetParent(under != null ? under : transform, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            return go.transform;
        }

        void Clean()
        {
            NoFlames();
            Unpreview();
            foreach (var m in made) panels.Remove(m);
            blades_.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--) { var c = transform.GetChild(i).gameObject; c.SetActive(false); CellAssets.Kill(c); }
            foreach (var m in made) CellAssets.Kill(m);
            made.Clear();
            movers.Clear();
            models.Clear();
            chain = null;
            jets.Clear();
            spinners.Clear();
            hull = weapon = weapon2 = null;
            smokes = second = false;
            weaponRest = Quaternion.identity;
        }

        /// What isn't there any more in the maker is thrown away.
        void Sweep()
        {
            if (mine.Count > used.Count) foreach (var old in new List<string>(mine.Keys)) if (!used.Contains(old)) { felt.Remove(mine[old]); panels.Remove(mine[old]); CellAssets.Kill(mine[old]); mine.Remove(old); }
            used.Clear();
        }

        void OnDestroy() { NoFlames(); foreach (var m in made) if (m != null) CellAssets.Kill(m); foreach (var m in mine.Values) if (m != null) CellAssets.Kill(m); }

        static bool Pair(DesignPart p) => DesignParts.Several(p.Def.slot) && Mathf.Abs(p.turn) > 9f && Mathf.Abs(p.turn) < 171f;
        static bool Upright(string id) => id == "pennant" || id == "lantern" || id == "x-aerial";

        /// apart: every part for itself, for the maker (nothing is shared then, and it can be built again and again).
        /// stay: it is as high as this, whatever is on it now (while something is dragged).
        public void Build(Design d, bool apart = false, float? stay = null)
        {
            held = stay;
            try { Make(d, apart); }
            finally { held = null; }
        }
        void Make(Design d, bool apart)
        {
            foreach (var m in made) felt.Remove(m);
            Clean();
            own = apart;
            design = d;
            transform.localScale = Vector3.one * (Scale = d.Boat ? BoatSize : d.Air ? AirSize : d.Ship ? ShipSize : 1f);
            // (Weapons and charms are smaller on an aircraft.)
            float fits = d.Air ? AirArms : 1f;
            var s = shape = new Shape(d);
            string key = apart ? "" : JsonUtility.ToJson(d);
            bool built = d.Built;
            blocks = built ? RoomOfBlocks(d) : default;
            if (built) blocks.center += Vector3.up * s.ride;
            all_ = built && apart ? $"{d.kind} {d.body} {d.main} {d.second} {s.ride:0.000}" : "";
            var sets = d.parts.FindAll(p => !p.free && p.Def?.slot == PartSlot.Moves);
            way = d.In(PartSlot.Moves)?.id;
            var arms = d.In(PartSlot.Weapon);
            var engine = d.parts.Find(p => p.id == "kettle");
            var still = new List<(DesignPart part, Action<Works> draw)>();
            foreach (var p in d.parts)
            {
                var def = p.Def;
                if (def == null) continue;
                if (p.free) still.Add((p, w => Free(w, p, s, d)));
                else if (d.Ship && def.slot == PartSlot.Wings) still.Add((p, w => ShipSails(w, p, s, d)));
                else if (d.Ship && def.slot == PartSlot.Deck) still.Add((p, w => ShipTower(w, p, s, d)));
                else if (def.slot == PartSlot.Window) still.Add((p, w => Window(w, p, s, d)));
                else if (def.slot == PartSlot.Armour) still.Add((p, w => Armour(w, def.Model, p.size, s, d)));
                else if (def.slot == PartSlot.Wings) still.Add((p, w => Wings(w, p, s, d)));
                else if (def.slot == PartSlot.Tail) still.Add((p, w => Tail(w, p, s, d)));
                else if (def.slot == PartSlot.Deck) still.Add((p, w => Middle(w, p.id, p.size, s, d)));
                else if (def.slot == PartSlot.Engine || def.slot == PartSlot.Charm)
                    still.Add((p, w =>
                    {
                        foreach (float side in Pair(p) ? new[] { 1f, -1f } : new[] { 1f })
                        {
                            float t = Mathf.Lerp(0.07f, 0.93f, p.along);
                            var stand = def.slot == PartSlot.Engine || Upright(def.Model) ? Matrix4x4.Translate(s.On(t, p.turn * side)) : Stand(s, t, p.turn * side);
                            w.at = stand * Matrix4x4.Scale(new Vector3(side, 1f, 1f) * p.size * fits);
                            if (side < 0f) w.at = stand * Matrix4x4.Scale(Vector3.one * p.size * fits);
                            Thing(w, def.Model, d);
                            w.at = Matrix4x4.identity;
                        }
                    }));
            }
            // What the hull needs for its wheels.
            foreach (var moves in sets) still.Add((moves, w => { if (d.Boat) Rig(w, s, moves, d); else if (d.Air) Holds(w, s, moves, d); else if (d.Ship) Struts(w, s, moves, d); else Axles(w, s, moves, d); }));
            hull = Put("hull", Mesh(key + "hull", w => { if (!built) Hull(w, d, s); if (!apart) foreach (var (_, draw) in still) draw(w); }), Vector3.zero);
            if (apart) foreach (var (p, draw) in still) models.Add((p, Put(p.id, Mesh(built ? KeyOf(p) : "", draw), Vector3.zero, hull)));

            if (arms != null)
            {
                weaponSize = arms.size;
                weaponAt = arms.Def.arm == Arm.Ram ? d.Boat ? new Vector3(0f, 0.12f, s.len * 0.5f - 0.1f) : new Vector3(0f, s.ride + (s.body == 2 ? 0f : 0.06f), s.len * 0.5f - 0.1f) : s.On(Mathf.Lerp(0.1f, 0.9f, arms.along), 0f, -0.04f);
                Mesh Armed(bool left) => Mesh(key + (left ? "armsleft" : "arms"), w => { w.at = Matrix4x4.Scale(Vector3.one * fits); Thing(w, arms.Def.Model, d); w.at = Matrix4x4.identity; if (left) w.Flip((0, 0)); Dabs(w, arms, 0, w.Here.vert, Moving, left ? -1f : 1f); });
                weapon = Put("weapon", Armed(arms.free && arms.Left), weaponAt, hull);
                weapon.localScale = Vector3.one * arms.size;
                if (arms.free)
                {
                    var at = New(s, d, arms);
                    weaponAt = at.GetColumn(3);
                    weaponRest = arms.placed ? Quaternion.Euler(arms.lean) : at.rotation;
                    if (arms.placed) weapon.localScale = arms.stretch * arms.size;
                    if (arms.Left) (weaponAt.x, weaponRest) = (-weaponAt.x, Mirrored(weaponRest));
                    weapon.localPosition = weaponAt;
                    weapon.localRotation = weaponRest;
                    if (arms.Both) { weapon2 = Put("weapon", Armed(true), V(-weaponAt.x, weaponAt.y, weaponAt.z), hull); weapon2.localScale = weapon.localScale; weapon2.localRotation = Mirrored(weaponRest); }
                }
                if (apart) models.Add((arms, weapon));
                if (apart && weapon2 != null) models.Add((arms, weapon2));
            }
            if (engine != null)
            {
                smokes = true;
                engineAt = engine.free ? New(s, d, engine).MultiplyPoint3x4(V(-0.3f, 1.2f, -0.22f) * engine.size) : s.On(Mathf.Lerp(0.07f, 0.93f, engine.along), 0f) + V(-0.3f, 1.2f, -0.22f) * engine.size;
                if (engine.free && engine.Left) engineAt.x = -engineAt.x;
            }
            foreach (var moves in sets)
            {
                if (d.Boat) { Drives(key, s, moves, d, apart); if (moves.id == "paddles" || moves.id == "screws") (smokes, engineAt) = (true, Funnel(s, moves, 1f) + Vector3.up * 0.9f); }
                else if (d.Ship) Pods(key, s, moves, d, apart);
                else if (!d.Air) Movers(key, s, moves, d, apart);
            }
            if (d.Air) Flyers(key, s, d, apart);
            FreeMovers(key, s, d, apart);

            var box = new Bounds();
            bool any = false;
            foreach (var f in GetComponentsInChildren<MeshFilter>())
            {
                if (built && f.sharedMesh.vertexCount == 0) continue;
                var b = f.sharedMesh.bounds;
                var to = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++) { var q = to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, V(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1))); if (any) box.Encapsulate(q); else box = new Bounds(q, Vector3.zero); any = true; }
            }
            Size = new Vector3(Mathf.Max(box.max.x, -box.min.x), box.max.y, Mathf.Max(box.max.z, -box.min.z)) * Scale;
            Lively(key, s, d, apart);
            if (apart) Sweep();
            gone = 0f;
            Roll(0f);
        }

        static float[] Along(string id) => id switch { "bigwheels" or "ballwheels" or "starwheels" or "hover" => new[] { 0.2f, 0.8f }, "wheels" => new[] { 0.17f, 0.5f, 0.83f }, _ => new[] { 0.2f, 0.5f, 0.8f } };

        static float Beside(Shape s, float t, float half) => Mathf.Max(s.Wide(t) * 0.96f, 0.62f) + half + 0.05f;

        static void Axles(Works w, Shape s, DesignPart p, Design d)
        {
            foreach (float side in new[] { 1f, -1f })
                switch (p.id)
                {
                    case "tracks": TrackFrame(w, side * (s.Wide(0.5f) + 0.3f), s.roll, s.len * 0.94f, d); break;
                    case "legs":
                        foreach (float t in Along(p.id)) w.Of(Craft.Kind.Iron, Iron).Rod(V(0f, s.ride - 0.1f, (t - 0.5f) * s.len), V(side * (s.Wide(t) + 0.06f), s.ride - 0.1f, (t - 0.5f) * s.len), 0.1f);
                        break;
                    default:
                        foreach (float t in Along(p.id))
                        {
                            float z = (t - 0.5f) * s.len, x = Beside(s, t, Broad(s.roll, p.id));
                            // (Something below the hull has lifted it off its wheels: it stands on posts.)
                            var under = s.On(t, 180f);
                            if (side > 0f && under.y > s.roll * 1.02f) w.Of(Craft.Kind.Iron, Iron).Rod(V(0f, s.roll, z), under + V(0f, 0.1f, 0f), 0.1f, -1f, 9);
                            w.Of(Craft.Kind.Iron, Iron).Rod(V(0f, s.roll, z), V(side * x, s.roll, z), 0.07f);
                            w.Of(Craft.Kind.Wood, d.second).Rod(V(side * s.Wide(t) * 0.55f, s.ride - 0.2f, z), V(side * (x - 0.22f), s.roll, z), 0.075f);
                            if (p.id == "bigwheels") Guard(w, V(side * x, s.roll, z), s.roll, d);
                        }
                        break;
                }
        }
        static void Guard(Works w, Vector3 mid, float roll, Design d)
        {
            // Mudguards.
            w.Of(Craft.Kind.Painted, Color.Lerp(d.main, Color.black, 0.15f));
            Vector3 Arc(float a, float r, float dx) => mid + V(dx, Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            float out_ = roll + 0.1f;
            w.Skin(3, 10, (u, v) => Arc(Mathf.Lerp(-1.15f, 1.15f, v), out_ + 0.04f, Mathf.Lerp(-0.23f, 0.23f, u)), v => mid);
            w.Skin(3, 10, (u, v) => Arc(Mathf.Lerp(-1.15f, 1.15f, v), out_, Mathf.Lerp(-0.23f, 0.23f, u)), v => mid + (Arc(Mathf.Lerp(-1.15f, 1.15f, v), out_, 0f) - mid) * 9f);
        }
        static void TrackFrame(Works w, float x, float roll, float len, Design d)
        {
            w.Of(Craft.Kind.Wood, d.second).Box(V(x, roll * 0.55f, 0f), 0.3f, roll * 0.95f, len - 2f * roll);
            for (int i = 0; i < 4; i++)
            {
                w.at = Matrix4x4.TRS(V(x, roll, (i - 1.5f) / 3f * (len - 2f * roll)), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                float r = roll * 0.82f;
                w.Of(Craft.Kind.Painted, d.main).Round(Vector3.down * 0.22f, 14, (0f, 0f), (0f, r), (0.44f, r), (0.44f, 0f));
                w.Of(Craft.Kind.Iron, Brass).Round(Vector3.down * 0.26f, 9, (0f, 0f), (0f, r * 0.35f), (0.52f, r * 0.35f), (0.52f, 0f));
                w.at = Matrix4x4.identity;
            }
            // A guard over the chain.
            w.Of(Craft.Kind.Painted, Color.Lerp(d.main, Color.black, 0.15f)).Box(V(x, roll * 2f + 0.13f, 0f), 0.62f, 0.06f, len - roll * 0.7f);
        }

        void Movers(string key, Shape s, DesignPart p, Design d, bool apart)
        {
            if (p.id == "tracks")
            {
                chain = new Mesh[Phases];
                for (int i = 0; i < Phases; i++) { int n = i; chain[i] = Mesh(key + "chain" + i, w => Chain(w, s.roll, s.len * 0.94f, n)); }
            }
            var shared = p.id == "tracks" ? chain[0] : Mesh(key + "roll", w => Roller(w, p, s.ride - 0.1f, d));
            foreach (float side in new[] { 1f, -1f })
            {
                if (p.id == "tracks") { Add(Put("track", shared, V(side * (s.Wide(0.5f) + 0.3f), 0.05f, 0f)), side, 0f); continue; }
                int i = 0;
                foreach (float t in Along(p.id))
                {
                    float z = (t - 0.5f) * s.len;
                    if (p.id == "legs") { var leg = Put("leg", shared, V(side * (s.Wide(t) + 0.06f), s.ride - 0.1f, z)); Add(leg, side, (i + (side > 0f ? 0 : 1)) % 2 * 0.5f); }
                    else Add(Put("wheel", shared, V(side * Beside(s, t, Broad(s.roll, p.id)), s.roll, z)), side, i * 0.13f);
                    i++;
                }
            }
            void Add(Transform t, float side, float turn) { movers.Add(new Mover { t = t, id = p.id, side = side, turn = turn, rest = t.localPosition }); if (apart) models.Add((p, t)); }
        }

        // ---------- Moving ----------

        /// It has come this much further.
        public void Roll(float metres)
        {
            gone += metres / Scale;
            ran += Mathf.Abs(metres) / Scale;
            if (design.Air || design.Ship) return;
            FreeTurn();
            if (design.Boat) { Sail(); return; }
            foreach (var m in movers)
                if (m.stand != null) continue;
                else if (m.id == "tracks")
                {
                    float len = shape.len * 0.94f, whole = 2f * (len - 2f * shape.roll) + 2f * Mathf.PI * shape.roll, each = whole / Mathf.RoundToInt(whole / 0.27f);
                    m.t.GetComponent<MeshFilter>().sharedMesh = chain[(int)Mathf.Repeat(gone / each * Phases, Phases) % Phases];
                }
                else if (m.id == "legs")
                {
                    // Half the time on the ground going back, half in the air going forward.
                    float k = Mathf.Repeat(gone / 1.5f + m.turn, 1f), reach = metres == 0f && gone == 0f ? 0f : 1f;
                    float swing = (k < 0.5f ? 1f - 4f * k : 4f * k - 3f) * reach, lift = k < 0.5f ? 0f : Mathf.Sin((k - 0.5f) * 2f * Mathf.PI) * reach;
                    m.t.localRotation = (m.side > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f)) * Quaternion.Euler(0f, -swing * 20f * m.side, lift * 17f);
                }
                else if (shape.roll > 0f && m.id != "hover") m.t.localRotation = Quaternion.Euler(gone / shape.roll * Mathf.Rad2Deg + m.turn * 360f, 0f, 0f);
        }

        /// A shot was fired: the weapon jumps back (a ram forward).
        public void Kick(float much) { kick = much; second = !second && weapon2 != null; }
        public float Aim { get; private set; }

        /// Turns the weapon to this side (seen from the hull), and lets it come to rest. shake: how much the engine makes it tremble.
        public void Step(float dt, float aim, float clock, float shake)
        {
            Drive(dt, clock);
            kick = Mathf.MoveTowards(kick, 0f, Mathf.Max(Mathf.Abs(kick), 0.08f) * 6f * dt);
            // (How a boat goes up and down is for the waves to say.)
            if (design.Air) Whirl(dt, clock);
            else if (hull != null && !design.Boat && !design.Ship) hull.localPosition = Vector3.up * (Mathf.Sin(clock * 31f) * 0.006f * shake + (way == "hover" ? Mathf.Sin(clock * 2.1f) * 0.05f : way == "legs" ? 0f : Mathf.Abs(Mathf.Sin(gone * 1.9f)) * 0.012f));
            if (weapon == null) return;
            bool turns = design.In(PartSlot.Weapon).Def.arm != Arm.Ram;
            Aim = Mathf.MoveTowardsAngle(Aim, turns ? aim : 0f, 170f * dt);
            // (One that was turned by hand looks that way at rest, and at whoever it aims at all the same.)
            float aside = turns ? Mathf.DeltaAngle(0f, weaponRest.eulerAngles.y) * Mathf.Clamp01(Mathf.Abs(Aim) / 12f) : 0f;
            var turn = weaponRest * Quaternion.Euler(0f, Aim - aside, 0f);
            weapon.localRotation = turn;
            weapon.localPosition = weaponAt + turn * Vector3.back * (second ? 0f : kick);
            if (weapon2 == null) return;
            turn = Mirrored(weaponRest) * Quaternion.Euler(0f, Aim + aside, 0f);
            weapon2.localRotation = turn;
            weapon2.localPosition = V(-weaponAt.x, weaponAt.y, weaponAt.z) + turn * Vector3.back * (second ? kick : 0f);
        }

        /// (Of a pair one shoots after the other.)
        public Vector3 MuzzleAt => weapon != null ? (weapon2 != null && !second ? weapon2 : weapon).TransformPoint(Muzzle(design.In(PartSlot.Weapon).Def.Model) * (design.Air ? AirArms : 1f)) : transform.position + Vector3.up * 1.5f;
        /// The chimney's mouth; null: it doesn't smoke.
        public Vector3? Chimney => smokes && !design.Air && !design.Ship ? hull.TransformPoint(engineAt) : (Vector3?)null;
        public IEnumerable<Transform> Loose() { foreach (var m in movers) yield return m.t; if (weapon != null) yield return weapon; if (weapon2 != null) yield return weapon2; }
    }
}

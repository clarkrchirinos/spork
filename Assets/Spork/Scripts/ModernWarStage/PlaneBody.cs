using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What an aircraft looks like: its hull (under a balloon: the basket), wings, propellers and tail. The hull comes out of the same
    /// formula as those of the land vehicles and boats, so that weapons and charms find their place on it.
    public partial class VehicleBody
    {
        /// How much bigger than it is drawn it is, and how big weapons and charms are on it.
        public const float AirSize = 1.2f, AirArms = 0.72f;
        const int Bumble = 40, Whale = 41, Dart = 42, Puff = 43;
        static bool Balloon(int body) => body == Whale || body == Puff || body == Bunch || body == Delta;

        static float PlaneLong(int body) => body switch { Bumble => 3.8f, Whale => 3.1f, Dart => 4.8f, _ => 1.8f };

        static Cut PlaneAt(int body, float t)
        {
            float u = Mathf.Abs(t * 2f - 1f);
            float Taper(float x, float p) => Mathf.Sqrt(Mathf.Max(0.0006f, 1f - Mathf.Pow(Mathf.Clamp01(x), p)));
            switch (body)
            {
                case Bumble: { float k = t < 0.64f ? Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.64f)) : Mathf.Max(0.3f, Taper((t - 0.64f) / 0.4f, 2.6f)); return new Cut { wide = 0.66f * k, up = 0.7f * k, down = 0.56f * k, edge = 0.95f }; }
                case Dart: { float k = t < 0.42f ? Mathf.Lerp(0.17f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.42f)) : Mathf.Max(0.12f, 1f - Mathf.Pow((t - 0.42f) / 0.6f, 1.9f)); return new Cut { wide = 0.48f * k, up = 0.46f * k, down = 0.4f * k, edge = 0.9f }; }
                case Whale: { float k = Taper(u, 3.2f); return new Cut { wide = 0.6f * k, up = 0.36f + 0.1f * u * u, down = 0.46f * Mathf.Lerp(0.35f, 1f, k), edge = 0.85f, top = 0.28f }; }
                default: { float k = Taper(u, 4.5f); return new Cut { wide = 0.68f * k, up = 0.36f, down = 0.48f * Mathf.Lerp(0.55f, 1f, k), edge = 0.55f, top = 0.28f }; }
            }
        }

        /// How high the middle of its hull is when it stands on the ground.
        static float PlaneRide(int body) => At(body, 0.5f).down + (Balloon(body) ? 0.1f : 0.4f);

        // ---------- The hull ----------

        static void PlaneHull(Works w, Design d, Shape s)
        {
            if (Balloon(s.body)) { Basket(w, d, s); Bag(w, d, s); return; }
            int body = s.body;
            Color main = d.main, side = d.second, cream = Color.Lerp(main, Cream, 0.78f);
            w.Of(Craft.Kind.Painted, main).Skin(22, 34, (u, v) => s.On(v, Mathf.Lerp(-104f, 104f, u)), s.Core);
            w.Of(Craft.Kind.Painted, main).Skin(16, 34, (u, v) => s.On(v, Mathf.Lerp(104f, 256f, u)), s.Core);
            foreach (float t in new[] { 0f, 1f })
            {
                const int n = 20;
                var rim = new Vector3[n];
                for (int i = 0; i < n; i++) rim[i] = s.On(t, i * 360f / n);
                w.Of(body == Crate ? Craft.Kind.Painted : Craft.Kind.Iron, body == Crate ? main : Brass).Flat(s.Core(0.5f), rim);
                if (body == Crate) { w.Of(Craft.Kind.Iron, Brass); Hoop(w, s, t, 180f, 0.035f); }
            }
            w.Of(Craft.Kind.Iron, Brass);
            foreach (float a in new[] { 1f, -1f }) Plate(w, s, 0.02f, 0.97f, 101f * a, 107f * a, 0.025f);
            if (body == Bumble || body == Dart) Plate(w, s, body == Dart ? 0.9f : 0.91f, body == Dart ? 0.93f : 0.95f, 0f, 360f, 0.03f);
            if (body != Globe) Plate(w, s, 0.02f, 0.045f, 0f, 360f, 0.03f);
            // Bands of cream round it: the plump one looks like a bee, the dart has a stripe down its back.
            w.Of(Craft.Kind.Painted, cream);
            if (body == Globe) foreach (float t in new[] { 0.12f, 0.76f }) Plate(w, s, t, t + 0.08f, -100f, 100f, 0.02f);
            else if (body == Bumble) foreach (float t in new[] { 0.13f, 0.25f }) Plate(w, s, t, t + 0.055f, -100f, 100f, 0.02f);
            else { Plate(w, s, 0.08f, 0.88f, -9f, 9f, 0.02f); foreach (float a in new[] { 1f, -1f }) Plate(w, s, 0.1f, 0.84f, 62f * a, 72f * a, 0.018f); }
            // Where the pilot sits: a padded hole. (A windshield is one of the windows.)
            w.at = Stand(s, body == Dart ? 0.36f : 0.4f, 0f, -0.02f);
            float r = body == Dart ? 0.25f : 0.31f;
            w.Of(Craft.Kind.Painted, Dark).Round(V(0f, 0.02f, 0f), 18, (0f, r), (0.03f, r));
            w.Of(Craft.Kind.Cloth, Color.Lerp(side, Copper, 0.4f));
            for (int i = 0; i < 18; i++) { float a = i * Mathf.PI / 9f, b = (i + 1) * Mathf.PI / 9f; w.Rod(V(Mathf.Sin(a) * r, 0.05f, Mathf.Cos(a) * r), V(Mathf.Sin(b) * r, 0.05f, Mathf.Cos(b) * r), 0.06f, -1f, 7); }
            w.Of(Craft.Kind.Cloth, Color.Lerp(side, Dark, 0.3f)).Ball(V(0f, 0.08f, -r * 0.75f), V(r * 0.6f, 0.17f, 0.08f), 10, 7);
            w.at = Matrix4x4.identity;
            // Two wheels on legs, and a skid under the tail.
            float z = (0.66f - 0.5f) * s.len;
            foreach (float x in new[] { 1f, -1f })
            {
                Vector3 hub = V(x * 0.62f, 0.23f, z);
                w.Of(Craft.Kind.Wood, Color.Lerp(side, Dark, 0.2f)).Rod(s.On(0.6f, 150f * x), hub, 0.05f, -1f, 6);
                w.Rod(s.On(0.74f, 150f * x), hub, 0.05f, -1f, 6);
                w.at = Matrix4x4.TRS(hub, Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                w.Of(Craft.Kind.Wood, Tyre).Round(Vector3.down * 0.08f, 16, (0f, 0.15f), (0f, 0.21f), (0.03f, 0.23f), (0.13f, 0.23f), (0.16f, 0.21f), (0.16f, 0.15f));
                w.Of(Craft.Kind.Painted, cream).Round(Vector3.down * 0.09f, 16, (0f, 0f), (0f, 0.155f), (0.18f, 0.155f), (0.18f, 0f));
                w.Of(Craft.Kind.Iron, Brass).Round(Vector3.down * 0.12f, 8, (0f, 0f), (0f, 0.05f), (0.24f, 0.05f), (0.24f, 0f));
                w.at = Matrix4x4.identity;
            }
            w.Of(Craft.Kind.Wood, side).Rod(s.On(0.12f, 180f), V(0f, 0.05f, (0.04f - 0.5f) * s.len), 0.05f, 0.04f, 6);
        }

        /// The basket under a balloon: a small wooden boat, or a woven tub.
        static void Basket(Works w, Design d, Shape s)
        {
            bool woven = s.body == Puff || s.body == Bunch;
            Color main = d.main;
            w.Of(Craft.Kind.Wood, Color.Lerp(Pale, Cream, 0.3f)).Skin(12, 24, (u, v) => s.On(v, Mathf.Lerp(-52f, 52f, u)), s.Core);
            foreach (float a in new[] { 1f, -1f }) w.Of(woven ? Craft.Kind.Reeds : Craft.Kind.Painted, woven ? Color.Lerp(Pale, main, 0.12f) : main).Skin(10, 26, (u, v) => s.On(v, a * Mathf.Lerp(50f, woven ? 128f : 92f, u)), s.Core);
            w.Of(woven ? Craft.Kind.Reeds : Craft.Kind.Painted, woven ? Color.Lerp(Pale, main, 0.12f) : main).Skin(18, 26, (u, v) => s.On(v, Mathf.Lerp(woven ? 128f : 92f, woven ? 232f : 268f, u)), s.Core);
            Vector3 Away(float v) { var p = Rim(s, v); return p + (p - s.Core(0.5f)) * 9f; }
            w.Of(woven ? Craft.Kind.Reeds : Craft.Kind.Painted, woven ? Pale : Color.Lerp(main, Cream, 0.72f)).Skin(1, 48, (u, v) => Rim(s, v) + Vector3.up * Mathf.Lerp(-0.06f, 0.2f, u), _ => s.Core(0.5f));
            w.Skin(1, 48, (u, v) => Rim(s, v, -0.05f) + Vector3.up * Mathf.Lerp(-0.06f, 0.2f, u), Away);
            w.Of(woven ? Craft.Kind.Cloth : Craft.Kind.Iron, woven ? main : Brass);
            for (int i = 0; i < 40; i++)
            {
                Vector3 a = Rim(s, i / 40f, -0.025f) + Vector3.up * 0.2f, b = Rim(s, (i + 1f) / 40f, -0.025f) + Vector3.up * 0.2f;
                if ((a - b).sqrMagnitude > 1e-5f) w.Rod(a, b, woven ? 0.065f : 0.04f, -1f, 6);
            }
            w.Of(Craft.Kind.Iron, Brass);
            foreach (float a in new[] { 1f, -1f }) foreach (float t in new[] { 0.24f, 0.76f }) Plate(w, s, t - 0.014f, t + 0.014f, 56f * a, 176f * a, 0.028f);
            if (!woven) { foreach (float a in new[] { 1f, -1f }) Plate(w, s, 0.03f, 0.97f, 89f * a, 95f * a, 0.03f); }
            // Bags of sand hang outside, and runners to stand on.
            foreach (float x in new[] { 1f, -1f })
            {
                foreach (float t in woven ? new[] { 0.34f, 0.66f } : new[] { 0.16f, 0.84f })
                {
                    var hook = s.On(t, 52f * x) + Vector3.up * 0.2f;
                    var bag = s.On(t, 96f * x, 0.11f);
                    w.Of(Craft.Kind.Reeds, Cream * 0.85f).Rod(hook, bag, 0.015f, -1f, 4);
                    w.Of(Craft.Kind.Cloth, new Color(0.86f, 0.72f, 0.5f)).Ball(bag, V(0.1f, 0.15f, 0.1f), 9, 6);
                }
                w.Of(Craft.Kind.Painted, main);
                float z = s.len * 0.36f;
                w.Rod(V(x * 0.34f, 0.05f, -z), V(x * 0.34f, 0.05f, z), 0.05f, -1f, 6);
                foreach (float t in new[] { 0.28f, 0.72f }) w.Rod(V(x * 0.34f, 0.05f, (t - 0.5f) * s.len), s.On(t, 150f * x), 0.04f, -1f, 5);
            }
        }

        /// How high the balloon's lower side is, over the middle of the hull's top.
        const float Gap = 1.3f;
        const float WhaleThick = 1.2f, WhaleLong = 5.8f, PuffThick = 1.75f, PuffHigh = 3.7f;

        /// The balloon itself, in stripes.
        static void Bag(Works w, Design d, Shape s)
        {
            Color main = d.main, cream = Color.Lerp(main, Cream, 0.82f), dark = Color.Lerp(main, Color.black, 0.18f);
            float foot = s.On(0.5f, 0f).y + Gap;
            if (Later(s.body)) { BagMore(w, d, s); return; }
            if (s.body == Whale)
            {
                var mid = V(0f, foot + WhaleThick, -0.1f);
                float Thick(float t) { float x = t * 2f - 1f; return WhaleThick * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x), x > 0f ? 2.6f : 2.1f))) * (x < 0f ? Mathf.Lerp(1f, 0.92f, -x) : 1f); }
                Vector3 On(float t, float a, float off = 0f) => mid + V(Mathf.Sin(a) * (Thick(t) + off), Mathf.Cos(a) * (Thick(t) + off), (t - 0.5f) * WhaleLong);
                const int gores = 12;
                for (int i = 0; i < gores; i++)
                {
                    float a0 = (i - 0.5f) * 2f * Mathf.PI / gores, a1 = (i + 0.5f) * 2f * Mathf.PI / gores;
                    w.Of(Craft.Kind.Cloth, i % 2 == 0 ? main : cream).Skin(4, 30, (u, v) => { float t = 0.5f - 0.5f * Mathf.Cos(v * Mathf.PI), bulge = Mathf.Sin(u * Mathf.PI) * 0.035f * Mathf.Sin(t * Mathf.PI); return On(t, Mathf.Lerp(a0, a1, u), bulge); }, _ => mid);
                }
                w.Of(Craft.Kind.Iron, Brass);
                foreach (float t in new[] { 0.3f, 0.7f }) for (int i = 0; i < 28; i++) w.Rod(On(t, i * Mathf.PI / 14f, 0.035f), On(t, (i + 1) * Mathf.PI / 14f, 0.035f), 0.028f, -1f, 5);
                w.Ball(On(1f, 0f), V(0.14f, 0.14f, 0.18f), 10, 7);
                w.Ball(On(0f, 0f), V(0.12f, 0.12f, 0.14f), 10, 7);
                // Four fins at its end.
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2f;
                    Vector3 Edge(float t, float off) => On(t, a, off);
                    w.Of(Craft.Kind.Cloth, i % 2 == 0 ? dark : Color.Lerp(d.second, Cream, 0.35f)).Cloth(6, k => { float t = Mathf.Lerp(0.03f, 0.25f, k); return (Edge(t, -0.03f), Edge(t, Mathf.Lerp(0.85f, 0.05f, k * k))); }, 0f);
                    w.Of(Craft.Kind.Wood, Pale).Rod(Edge(0.03f, 0f), Edge(0.03f, 0.86f), 0.035f, -1f, 6);
                    w.Rod(Edge(0.03f, 0.86f), Edge(0.25f, 0.05f), 0.03f, -1f, 6);
                }
                w.Of(Craft.Kind.Reeds, Cream * 0.88f);
                foreach (float x in new[] { 1f, -1f }) foreach (float t in new[] { 0.1f, 0.36f, 0.64f, 0.9f }) { w.Rod(s.On(t, 52f * x) + Vector3.up * 0.2f, On(Mathf.Lerp(0.26f, 0.74f, t), Mathf.PI - 0.62f * x, 0.01f), 0.02f, -1f, 4); w.Rod(s.On(t, 52f * x) + Vector3.up * 0.2f, On(Mathf.Lerp(0.26f, 0.74f, t) + (t < 0.5f ? 0.12f : -0.12f), Mathf.PI - 0.62f * x, 0.01f), 0.02f, -1f, 4); }
                return;
            }
            // The round one: a drop standing on its tip, open below.
            {
                float Thick(float k) => k < 0.55f ? PuffThick * Mathf.Lerp(0.24f, 1f, Mathf.Sin(k / 0.55f * Mathf.PI * 0.5f)) : PuffThick * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((k - 0.55f) / 0.45f, 2.15f)));
                Vector3 On(float k, float a, float off = 0f) => V(Mathf.Sin(a) * (Thick(k) + off), foot + k * PuffHigh, Mathf.Cos(a) * (Thick(k) + off));
                const int gores = 14;
                for (int i = 0; i < gores; i++)
                {
                    float a0 = i * 2f * Mathf.PI / gores, a1 = (i + 1) * 2f * Mathf.PI / gores;
                    w.Of(Craft.Kind.Cloth, i % 2 == 0 ? main : cream).Skin(4, 26, (u, v) => On(1f - Mathf.Pow(1f - v, 1.4f), Mathf.Lerp(a0, a1, u), Mathf.Sin(u * Mathf.PI) * 0.06f * Mathf.Sin(v * Mathf.PI)), v => V(0f, foot + v * PuffHigh * 0.8f, 0f));
                }
                // A frill at its mouth, a belt round it, and a knob on top.
                w.Of(Craft.Kind.Cloth, dark).Skin(28, 1, (u, v) => { float a = u * 2f * Mathf.PI; return V(Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Lerp(0.5f, 0.42f, v) + V(0f, foot + Mathf.Lerp(-0.22f, 0.03f, v), 0f); }, _ => V(0f, foot, 0f));
                w.Skin(28, 1, (u, v) => { float a = u * 2f * Mathf.PI; return V(Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Lerp(0.49f, 0.41f, v) + V(0f, foot + Mathf.Lerp(-0.22f, 0.03f, v), 0f); }, _ => V(0f, -99f, 0f));
                w.Of(Craft.Kind.Iron, Brass);
                for (int i = 0; i < 32; i++) w.Rod(On(0.42f, i * Mathf.PI / 16f, 0.04f), On(0.42f, (i + 1) * Mathf.PI / 16f, 0.04f), 0.03f, -1f, 5);
                w.Round(V(0f, foot + PuffHigh - 0.06f, 0f), 14, (0f, 0.34f), (0.07f, 0.3f), (0.12f, 0.1f), (0.2f, 0.09f), (0.3f, 0f));
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; w.Of(Craft.Kind.Painted, i % 2 == 0 ? Lit : cream, i % 2 == 0).Ball(On(0.42f, a, 0.09f) + Vector3.down * 0.1f, Vector3.one * 0.075f, 8, 6); }
                w.Of(Craft.Kind.Reeds, Cream * 0.88f);
                foreach (float x in new[] { 1f, -1f }) foreach (float t in new[] { 0.12f, 0.5f, 0.88f }) w.Rod(s.On(t, 52f * x) + Vector3.up * 0.2f, On(0.1f, Mathf.Atan2(x, (t - 0.5f) * 2.4f), 0.02f), 0.02f, -1f, 4);
                // The fire that lifts it, in a copper pot.
                var pot = V(0f, s.On(0.5f, 0f).y, -0.32f);
                w.Of(Craft.Kind.Iron, Copper).Round(pot, 12, (0f, 0.16f), (0.12f, 0.22f), (0.36f, 0.2f), (0.44f, 0.12f), (0.66f, 0.1f), (0.7f, 0.17f), (0.72f, 0.12f));
                w.Of(Craft.Kind.Painted, Lit, true).Round(pot + Vector3.up * 0.7f, 9, (0f, 0.1f), (0.1f, 0.13f), (0.3f, 0.06f), (0.42f, 0f));
            }
        }

        // ---------- Wings ----------

        /// One wing: from the hull outward (side: 1 right), bent and pointed as told. Its tip has another colour.
        static void Wing(Works w, float side, Vector3 root, float span, float deep0, float deep1, float back, float up, Color main, Color tip, int ribs, float thick = 0.055f)
        {
            float Deep(float v) => Mathf.Lerp(deep0, deep1, v) * Mathf.Sqrt(Mathf.Max(0.0004f, 1f - Mathf.Pow(v, 7f)));
            Vector3 On(float u, float v, float off = 0f)
            {
                float a = u * 2f * Mathf.PI, z = Mathf.Cos(a), y = Mathf.Sin(a), k = Deep(v);
                // (Thick in front, thin behind.)
                return root + V(side * span * v, up * v * v + (y * thick * (y > 0f ? 1.5f : 0.6f) * (0.55f + 0.45f * z) + off * Mathf.Sign(y)) * Mathf.Max(0.35f, k), z * k * 0.5f - back * v);
            }
            void Part(float v0, float v1, Color c, float off, int steps) => w.Of(Craft.Kind.Cloth, c).Skin(18, steps, (u, v) => On(u, Mathf.Lerp(v0, v1, v), off), v => root + V(side * span * Mathf.Lerp(v0, v1, v), up * Mathf.Pow(Mathf.Lerp(v0, v1, v), 2f), -back * Mathf.Lerp(v0, v1, v)));
            Part(0f, 0.74f, main, 0f, 7);
            Part(0.74f, 1f, tip, 0f, 7);
            Part(0.7f, 0.75f, Brass, 0.012f, 1);
            w.Of(Craft.Kind.Wood, Color.Lerp(main, Color.black, 0.3f));
            for (int i = 1; i <= ribs; i++) { float v = i * 0.7f / (ribs + 1f); for (int k = 0; k < 6; k++) w.Rod(On(k / 12f, v, 0.004f), On((k + 1) / 12f, v, 0.004f), 0.014f, -1f, 4); }
        }

        /// What stands still of the wings.
        static void Wings(Works w, DesignPart p, Shape s, Design d)
        {
            float k = p.size, wide = s.Wide(0.55f) * 0.8f, y = s.ride + (Balloon(s.body) ? 0.02f : 0.1f), z = 0.12f;
            Color tip = Color.Lerp(d.main, Cream, 0.8f), wood = Color.Lerp(d.second, Pale, 0.3f);
            // (One alone begins at the hull, and nothing holds it there.)
            float from = one ? wide : 0f;
            foreach (float side in Sides)
                switch (p.id)
                {
                    case "broadwings":
                        Wing(w, side, V(side * wide, y, z), 2.35f * k, 1.3f * k, 0.8f * k, 0.25f, 0.3f, d.main, tip, 4);
                        if (!one) w.Of(Craft.Kind.Wood, wood).Rod(s.On(0.55f, 140f * side), V(side * (wide + 1.05f * k), y + 0.04f, z), 0.04f, -1f, 6);
                        break;
                    case "twowings":
                    {
                        float high = y + 0.98f;
                        Wing(w, side, V(side * wide, y - 0.12f, z - 0.05f), 1.75f * k, 0.92f * k, 0.74f * k, 0.05f, 0.1f, d.main, tip, 3);
                        Wing(w, side, V(side * from, high, z + 0.12f), 1.75f * k + wide - from, 0.95f * k, 0.78f * k, 0.05f, 0.1f, d.main, tip, 4);
                        w.Of(Craft.Kind.Wood, wood);
                        foreach (float x in new[] { 0.55f, 1.35f }) foreach (float dz in new[] { -0.24f, 0.26f }) w.Rod(V(side * (wide + x * k), y - 0.1f, z + dz * k), V(side * (wide + x * k), high, z + 0.1f + dz * k), 0.032f, -1f, 6);
                        if (one) w.Rod(V(side * wide, y - 0.12f, z), V(side * wide, high, z + 0.1f), 0.06f, -1f, 7);
                        else { w.Rod(s.On(0.6f, 42f * side), V(side * 0.32f, high, z + 0.2f), 0.035f, -1f, 6); w.Rod(s.On(0.48f, 42f * side), V(side * 0.32f, high, z - 0.1f), 0.035f, -1f, 6); }
                        w.Of(Craft.Kind.Iron, Brass).Rod(V(side * (wide + 0.55f * k), y - 0.08f, z), V(side * (wide + 1.35f * k), high, z + 0.1f), 0.014f, -1f, 4);
                        w.Rod(V(side * (wide + 1.35f * k), y - 0.08f, z), V(side * (wide + 0.55f * k), high, z + 0.1f), 0.014f, -1f, 4);
                        break;
                    }
                    case "finlets":
                        Wing(w, side, V(side * wide, y, z - 0.05f), 1.35f * k, 1.35f * k, 0.42f * k, 0.95f, 0.45f, d.main, tip, 2);
                        break;
                    case "feathers":
                        w.Of(Craft.Kind.Iron, Brass).Ball(FeatherRoot(s, side), Vector3.one * 0.17f, 10, 7);
                        break;
                    default: WingsMore(w, p, s, d, side, wide, y, z); break;
                }
        }

        static Vector3 FeatherRoot(Shape s, float side) => V(side * s.Wide(0.58f) * 0.92f, s.ride + 0.16f, 0.2f);

        /// A wing of long feathers, that beats. (Its shoulder is at the middle.)
        static void Feather(Works w, float side, float k, Design d)
        {
            Vector3 elbow = V(side * 1.05f * k, 0.12f, 0.16f), hand = V(side * 1.75f * k, 0.05f, 0f);
            Color tip = Color.Lerp(d.main, Cream, 0.8f);
            void Quill(Vector3 at, float turn, float len, Color c)
            {
                w.at = Matrix4x4.TRS(at, Quaternion.Euler(4f, side * turn, side * -3f), Vector3.one);
                w.Of(Craft.Kind.Cloth, c).Ball(V(0f, -0.02f, -len * 0.5f), V(0.17f * k, 0.022f, len * 0.56f), 10, 8);
                w.Of(Craft.Kind.Painted, Cream).Rod(V(0f, 0.012f, 0f), V(0f, 0.012f, -len * 0.92f), 0.016f, 0.006f, 4);
                w.at = Matrix4x4.identity;
            }
            for (int i = 0; i < 5; i++) Quill(Vector3.Lerp(Vector3.zero, elbow, (i + 0.4f) / 5f), Mathf.Lerp(-2f, -14f, i / 4f), Mathf.Lerp(0.85f, 1.05f, i / 4f) * k, i % 2 == 0 ? d.main : Color.Lerp(d.main, Color.black, 0.12f));
            for (int i = 0; i < 8; i++) Quill(Vector3.Lerp(elbow, hand, i / 7f) + Vector3.up * 0.015f * (i % 2), Mathf.Lerp(-16f, -84f, i / 7f), Mathf.Lerp(1.08f, 1.3f, Mathf.Sin(i / 7f * Mathf.PI)) * k, i > 3 ? i % 2 == 0 ? tip : Color.Lerp(tip, d.main, 0.35f) : i % 2 == 0 ? d.main : Color.Lerp(d.main, Color.black, 0.12f));
            // Small feathers over their roots, and the arm.
            for (int i = 0; i < 9; i++) { w.at = Matrix4x4.TRS(i < 5 ? Vector3.Lerp(Vector3.zero, elbow, i / 5f) : Vector3.Lerp(elbow, hand, (i - 5) / 4f), Quaternion.Euler(4f, side * -(i * 7f), 0f), Vector3.one); w.Of(Craft.Kind.Cloth, Color.Lerp(d.main, Cream, 0.35f)).Ball(V(0f, 0.035f, -0.2f * k), V(0.14f, 0.03f, 0.27f) * k, 9, 6); w.at = Matrix4x4.identity; }
            w.Of(Craft.Kind.Painted, d.main).Rod(Vector3.zero, elbow, 0.1f, 0.08f, 8);
            w.Rod(elbow, hand, 0.08f, 0.03f, 8);
            w.Of(Craft.Kind.Iron, Brass).Ball(elbow, Vector3.one * 0.1f, 9, 6);
        }

        // ---------- Propellers ----------

        /// Where the propellers are: the place of each, seen from the ground below the middle, and how big they are.
        static (Vector3 at, float r)[] Airscrews(Shape s, DesignPart p)
        {
            float k = p.size, y = s.ride;
            switch (p.id)
            {
                case "air-jets":
                case "air-rocket":
                case "air-glow": return new (Vector3, float)[0];
                case "ringfans": { float x = s.Wide(0.5f) + 0.68f * k; return new[] { (V(x, y + 0.14f, 0.15f), 0.44f * k), (V(-x, y + 0.14f, 0.15f), 0.44f * k) }; }
                case "turbines": { float a = s.Wide(0.6f) + 0.48f * k, b = a + 0.78f * k, z = 0.72f; return new[] { (V(a, y + 0.02f, z), 0.24f * k), (V(b, y + 0.06f, z - 0.2f), 0.24f * k), (V(-a, y + 0.02f, z), 0.24f * k), (V(-b, y + 0.06f, z - 0.2f), 0.24f * k) }; }
                case "puller": return new[] { (V(0f, y, s.len * 0.5f + 0.16f), 0.85f * k) };
                case "pushers": { float x = s.Wide(0.3f) + 0.55f * k, z = (0.2f - 0.5f) * s.len - 0.42f; return new[] { (V(x, y + 0.08f, z), 0.5f * k), (V(-x, y + 0.08f, z), 0.5f * k) }; }
                default: { float a = s.Wide(0.6f) + 0.6f * k, b = a + 0.95f * k, z = 1.12f; return new[] { (V(a, y + 0.12f, z), 0.4f * k), (V(b, y + 0.2f, z - 0.05f), 0.4f * k), (V(-a, y + 0.12f, z), 0.4f * k), (V(-b, y + 0.2f, z - 0.05f), 0.4f * k) }; }
            }
        }

        /// What holds them.
        static void Holds(Works w, Shape s, DesignPart p, Design d)
        {
            Color wood = Color.Lerp(d.second, Pale, 0.3f);
            if (HoldsMore(w, s, p, d)) return;
            var all = Airscrews(s, p);
            void Pod(Vector3 at, float len, float r, float way)
            {
                w.at = Matrix4x4.TRS(at, Quaternion.Euler(90f * way, 0f, 0f), Vector3.one);
                w.Of(Craft.Kind.Iron, Copper).Round(V(0f, -len, 0f), 12, (0f, 0f), (0.03f, r * 0.55f), (len * 0.4f, r), (len * 0.8f, r * 0.9f), (len * 0.96f, r * 0.6f));
                w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -len * 0.55f, 0f), 12, (0f, r * 0.9f), (0.005f, r * 1.08f), (0.06f, r * 1.08f), (0.065f, r * 0.9f));
                w.at = Matrix4x4.identity;
            }
            switch (p.id)
            {
                case "puller": if (one) Pod(all[0].at - V(0f, 0f, 0.02f), 0.62f, 0.2f, 1f); else w.Of(Craft.Kind.Iron, Iron).Rod(s.Core(0.9f), all[0].at, 0.09f, -1f, 9); break;
                case "pushers":
                    foreach (var (at, _) in Some(all))
                    {
                        Pod(at + V(0f, 0f, 0.02f), 0.75f, 0.2f, -1f);
                        if (one) break;
                        w.Of(Craft.Kind.Wood, wood).Rod(s.Core(0.3f), at + V(0f, 0f, 0.42f), 0.055f, -1f, 6);
                        w.Rod(s.On(0.3f, 40f * Mathf.Sign(at.x)), at + V(0f, 0.1f, 0.42f), 0.04f, -1f, 6);
                    }
                    break;
                default:
                    if (!one) foreach (float side in new[] { 1f, -1f }) w.Of(Craft.Kind.Wood, wood).Rod(V(0f, s.ride + 0.02f, 0.85f), V(side * (Mathf.Abs(all[1].at.x) + 0.05f), all[1].at.y, 0.85f), 0.065f, 0.045f, 7);
                    foreach (var (at, _) in Some(all)) Pod(at - V(0f, 0f, 0.02f), 0.46f, 0.13f, 1f);
                    break;
            }
        }

        static void Airscrew(Works w, float r, int blades, Design d)
        {
            // (It turns round z.)
            w.at = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f));
            w.Of(Craft.Kind.Iron, Brass).Round(V(0f, -0.08f, 0f), 12, (0f, 0f), (0f, 0.1f + r * 0.05f), (0.12f, 0.1f + r * 0.05f), (0.26f, 0.05f), (0.3f, 0f));
            for (int i = 0; i < blades; i++)
            {
                var turn = Quaternion.Euler(0f, 0f, i * 360f / blades);
                w.at = Matrix4x4.Rotate(turn) * Matrix4x4.TRS(V(0f, r * 0.5f, 0f), Quaternion.Euler(0f, 24f, 0f), Vector3.one);
                w.Of(Craft.Kind.Wood, Color.Lerp(Pale, d.second, 0.2f)).Ball(Vector3.zero, V(r * 0.15f, r * 0.5f, 0.035f), 10, 9);
                w.at = Matrix4x4.Rotate(turn) * Matrix4x4.TRS(V(0f, r * 0.88f, 0f), Quaternion.Euler(0f, 24f, 0f), Vector3.one);
                w.Of(Craft.Kind.Painted, d.main).Ball(Vector3.zero, V(r * 0.115f, r * 0.13f, 0.04f), 9, 7);
            }
            w.at = Matrix4x4.identity;
        }

        // ---------- Tails ----------

        static Vector3 TailRoot(Shape s) => Balloon(s.body) ? s.Core(0.02f) + V(0f, 0.05f, -0.3f) : s.Core(0.03f);
        static void Tail(Works w, DesignPart p, Shape s, Design d)
        {
            float k = p.size;
            Color tip = Color.Lerp(d.main, Cream, 0.8f), wood = Color.Lerp(d.second, Pale, 0.3f);
            Vector3 root = TailRoot(s);
            if (Balloon(s.body) && !one) { w.Of(Craft.Kind.Wood, wood).Rod(s.Core(0.2f) + V(0f, 0.05f, 0f), root, 0.07f, 0.05f, 7); }
            switch (p.id)
            {
                case "twinfins":
                case "ringtail": TailMore(w, p, root, d); break;
                case "fishtail":
                    foreach (var (up, len) in new[] { (52f, 1.02f), (-38f, 0.7f) })
                    {
                        w.at = Matrix4x4.TRS(root, Quaternion.Euler(up, 0f, 0f), Vector3.one * k);
                        w.Of(Craft.Kind.Cloth, d.main).Ball(V(0f, 0f, -len * 0.46f), V(0.045f, 0.25f, len * 0.56f), 9, 12);
                        w.Of(Craft.Kind.Cloth, tip).Ball(V(0f, 0f, -len * 0.84f), V(0.05f, 0.16f, len * 0.24f), 9, 9);
                        w.Of(Craft.Kind.Wood, wood);
                        foreach (float a in new[] { -0.09f, 0f, 0.09f }) w.Rod(V(0f, a * 0.4f, -0.05f), V(0f, a * 1.3f, -len * 0.82f), 0.055f, 0.045f, 5);
                    }
                    w.at = Matrix4x4.identity;
                    foreach (float side in new[] { 1f, -1f }) Wing(w, side, root + V(side * 0.06f, 0.02f, 0.05f), 0.85f * k, 0.62f * k, 0.4f * k, 0.3f, 0.08f, d.main, tip, 1);
                    break;
                case "kitetail":
                {
                    // Two boxes of cloth on four sticks.
                    float half = 0.42f * k, z0 = root.z + 0.12f, z1 = root.z - 1.15f * k, y = root.y + 0.12f;
                    Vector3 C(int i, float z) => V((i % 4 == 0 || i % 4 == 3 ? 1f : -1f) * half, y + (i % 4 < 2 ? 1f : -1f) * half, z);
                    w.Of(Craft.Kind.Wood, wood);
                    for (int i = 0; i < 4; i++) { w.Rod(C(i, z0), C(i, z1), 0.035f, -1f, 6); w.Rod(root, C(i, z0 - 0.15f), 0.035f, -1f, 6); }
                    foreach (var (a, b, c) in new[] { (z0, Mathf.Lerp(z0, z1, 0.36f), d.main), (Mathf.Lerp(z0, z1, 0.64f), z1, tip) })
                        for (int i = 0; i < 4; i++) { int n = i; w.Of(Craft.Kind.Cloth, c).Cloth(3, t => (Vector3.Lerp(C(n, a), C(n + 1, a), t), Vector3.Lerp(C(n, b), C(n + 1, b), t)), 0f); }
                    w.Of(Craft.Kind.Reeds, Cream);
                    var end = V(0f, y - half, z1);
                    for (int i = 0; i < 5; i++) { var next = end + V(0.07f * (i % 2 == 0 ? 1f : -1f), -0.06f, -0.17f) * k; w.Of(Craft.Kind.Reeds, Cream).Rod(end, next, 0.014f, -1f, 4); w.Of(Craft.Kind.Cloth, i % 2 == 0 ? d.main : tip).Ball(next, V(0.09f, 0.045f, 0.03f) * k, 7, 5); end = next; }
                    break;
                }
                case "peacock":
                    for (int i = 0; i < 9; i++)
                    {
                        float a = Mathf.Lerp(-78f, 78f, i / 8f), len = Mathf.Lerp(0.98f, 1.3f, Mathf.Cos(a * Mathf.Deg2Rad)) * k;
                        w.at = Matrix4x4.TRS(root + V(0f, 0f, 0.012f * (i % 2)), Quaternion.Euler(-38f, 0f, 0f) * Quaternion.Euler(0f, 0f, a), Vector3.one);
                        w.Of(Craft.Kind.Painted, Cream).Rod(Vector3.zero, V(0f, len * 0.85f, 0f), 0.028f, 0.015f, 5);
                        w.Of(Craft.Kind.Cloth, i % 2 == 0 ? d.main : Color.Lerp(d.main, Color.black, 0.15f)).Ball(V(0f, len * 0.66f, 0f), V(0.17f * k, len * 0.4f, 0.025f), 10, 9);
                        w.Of(Craft.Kind.Cloth, tip).Ball(V(0f, len * 0.86f, 0f), V(0.125f, 0.16f, 0.04f) * k, 10, 7);
                        w.Of(Craft.Kind.Painted, d.second).Ball(V(0f, len * 0.87f, 0f), V(0.065f, 0.085f, 0.055f) * k, 9, 6);
                        w.at = Matrix4x4.identity;
                    }
                    w.Of(Craft.Kind.Iron, Brass).Ball(root, Vector3.one * 0.13f, 10, 7);
                    break;
            }
        }

        // ---------- Putting it together, and moving ----------

        static int Blades(string id) => id == "puller" ? 3 : id == "ringfans" ? 6 : id == "turbines" ? 7 : 4;

        void Flyers(string key, Shape s, Design d, bool apart)
        {
            foreach (var screws in d.parts.FindAll(p => !p.free && p.Def?.slot == PartSlot.Moves))
            {
                var all = Airscrews(s, screws);
                var mesh = all.Length == 0 ? null : Mesh(key + "screw" + screws.id, w => Airscrew(w, all[0].r, Blades(screws.id), d));
                for (int i = 0; i < all.Length; i++) Add(screws, Put("propeller", mesh, all[i].at, hull), i % 2 == 0 ? 1f : -1f, i * 0.17f, false);
            }
            foreach (var wings in d.parts.FindAll(p => !p.free && p.id == "feathers"))
                foreach (float side in new[] { 1f, -1f }) Add(wings, Put("wing", Mesh(key + "wing" + side, w => Feather(w, side, wings.size, d)), FeatherRoot(s, side), hull), side, 0f, true);
            void Add(DesignPart p, Transform t, float side, float turn, bool wing) { movers.Add(new Mover { t = t, id = p.id, side = side, turn = turn, rest = t.localPosition, wing = wing }); if (apart) models.Add((p, t)); }
        }

        /// How fast its propellers turn now (0 when it stands on the ground, 1 in the air).
        public float whirls = 1f;
        float whirled;

        void Whirl(float dt, float clock)
        {
            whirled += dt * whirls;
            FreeWhirl();
            foreach (var m in movers)
                if (m.stand != null) continue;
                else if (m.wing)
                {
                    float beat = Mathf.Sin(whirled * 6.5f), rest = 1f - whirls;
                    m.t.localRotation = Quaternion.Euler(0f, rest * 38f * m.side, (beat * 24f * whirls + 7f - rest * 16f) * m.side);
                }
                else m.t.localRotation = Quaternion.Euler(0f, 0f, whirled * 1150f * m.side + m.turn * 360f);
            if (hull != null) hull.localPosition = Vector3.up * (Mathf.Sin(clock * 1.4f) * 0.09f * whirls + (movers.Exists(m => m.wing) ? Mathf.Sin(whirled * 6.5f - 1.9f) * 0.09f * whirls : 0f));
        }
    }
}

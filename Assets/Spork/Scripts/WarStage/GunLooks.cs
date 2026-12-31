using System.Collections.Generic;
using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// What every part of a gun looks like: turned iron, carved bone, wound leather, shells, horns and glowing stones.
    public partial class GunBody
    {
        // ---------- Tools ----------

        static float Wave(float a) => Mathf.Sin(a * StrangerHuts.Whole);

        /// Turned on a lathe: round the z axis, through these places (how far along, how thick). Going back again inside makes it hollow.
        static void Lathe(MeshKit.Builder b, int sides, params (float z, float r)[] p) => Lathe(b, Matrix4x4.identity, sides, p);
        static void Lathe(MeshKit.Builder b, Matrix4x4 xf, int sides, params (float z, float r)[] p)
        {
            Vector3 On((float z, float r) at, int k) { float a = k * StrangerHuts.Whole / sides; return xf.MultiplyPoint3x4(new Vector3(Mathf.Cos(a) * at.r, Mathf.Sin(a) * at.r, at.z)); }
            for (int i = 0; i < p.Length - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    Vector3 u = On(p[i], k), v = On(p[i], k + 1), w = On(p[i + 1], k), x = On(p[i + 1], k + 1);
                    if (p[i].r > 1e-5f) b.Tri(u, v, w);
                    if (p[i + 1].r > 1e-5f) b.Tri(v, x, w);
                }
        }

        /// Upright on the lathe: along y.
        static Matrix4x4 Upright(Vector3 at) => Matrix4x4.TRS(at, Quaternion.Euler(-90f, 0f, 0f), Vector3.one);

        /// A flat strap along a way: this side is its outside.
        static void Strap(MeshKit.Builder b, int n, System.Func<float, Vector3> at, System.Func<float, Vector3> outside, float half, float thick)
        {
            const int S = 10;
            bool closed = (at(0f) - at(1f)).sqrMagnitude < 1e-8f;
            var ring = new Vector3[n + 1, S];
            var mid = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = at(t), way = at(closed ? Mathf.Repeat(t + 0.004f, 1f) : Mathf.Min(1f, t + 0.004f)) - at(closed ? Mathf.Repeat(t - 0.004f, 1f) : Mathf.Max(0f, t - 0.004f));
                var up = Vector3.ProjectOnPlane(outside(t), way).normalized;
                var side = Vector3.Cross(way.normalized, up);
                mid[i] = p;
                for (int k = 0; k < S; k++)
                {
                    float c = Mathf.Cos(k * StrangerHuts.Whole / S), s = Mathf.Sin(k * StrangerHuts.Whole / S);
                    ring[i, k] = p + side * (Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c)) * half) + up * (s * thick);
                }
            }
            for (int i = 0; i < n; i++)
            {
                b.Grain = (mid[i + 1] - mid[i]).normalized;
                var inside = (mid[i] + mid[i + 1]) * 0.5f;
                for (int k = 0; k < S; k++)
                {
                    int l = (k + 1) % S;
                    b.TriOut(ring[i, k], ring[i, l], ring[i + 1, k], inside);
                    b.TriOut(ring[i, l], ring[i + 1, l], ring[i + 1, k], inside);
                    if (closed) continue;
                    if (i == 0) b.TriOut(ring[0, k], ring[0, l], mid[0], inside);
                    if (i == n - 1) b.TriOut(ring[n, k], ring[n, l], mid[n], inside);
                }
            }
            b.Grain = Vector3.zero;
        }

        /// A body through rings of any shape: at(how far along, round it). core: its middle, if its ends are hollow.
        static void Loft(MeshKit.Builder b, int n, int sides, System.Func<float, float, Vector3> at, bool grain = true, Vector3? core = null)
        {
            var ring = new Vector3[n + 1, sides];
            var mid = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                for (int k = 0; k < sides; k++) mid[i] += (ring[i, k] = at(i / (float)n, k * StrangerHuts.Whole / sides)) / sides;
            }
            for (int i = 0; i < n; i++)
            {
                if (grain) b.Grain = (mid[i + 1] - mid[i]).normalized;
                var inside = core ?? (mid[i] + mid[i + 1]) * 0.5f;
                for (int k = 0; k < sides; k++)
                {
                    int l = (k + 1) % sides;
                    b.TriOut(ring[i, k], ring[i, l], ring[i + 1, k], inside);
                    b.TriOut(ring[i, l], ring[i + 1, l], ring[i + 1, k], inside);
                    if (i == 0) b.TriOut(ring[0, k], ring[0, l], mid[0], inside);
                    if (i == n - 1) b.TriOut(ring[n, k], ring[n, l], mid[n], inside);
                }
            }
            b.Grain = Vector3.zero;
        }

        /// Between round and square.
        static Vector2 Squarish(float a, float w, float h, float round = 0.6f)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), round) * w, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), round) * h);
        }

        static void Ring(MeshKit.Builder b, float r, float thick, float z, float y = 0f, int n = 36) => StrangerHuts.Tube(b, n, 10, k => Circle(k, r, y, z), k => thick);

        /// A tooth or claw: thick at its root, bent, with a sharp end.
        static void Fang(MeshKit.Builder b, Vector3 root, Vector3 way, Vector3 bend, float long_, float thick, int sides = 12)
        {
            StrangerHuts.Tube(b, 12, sides, k => root + way * (long_ * k) + bend * (long_ * k * k), k => thick * Mathf.Pow(Mathf.Clamp01(1.01f - k), 0.62f));
        }

        // ---------- Barrels ----------

        static void Barrel(Transform t, string id, Frame f, GunDesign d)
        {
            float l = LengthOf(id, f), r = WideOf(id, f);
            string key = id + d.type;
            // (You can look into it.)
            void Deep(float inner, params float[] x) => Part(t, "hole", Dark, key, b => { foreach (float at in x) Lathe(b, Matrix4x4.Translate(new Vector3(at, 0f, 0f)), 28, (l - 0.0048f, inner), (l - 0.0047f, 0f)); }, CellAssets.glow);
            switch (id)
            {
                case "long":
                {
                    float hang = r + 0.0075f;
                    Part(t, "barrel", Iron, key, b => Lathe(b, 34, (-0.02f, r * 1.12f), (0.012f, r * 1.16f), (0.016f, r * 1.3f), (0.026f, r * 1.3f), (0.03f, r * 1.1f), (l * 0.4f, r * 0.96f), (l * 0.8f, r * 0.86f), (l - 0.034f, r * 0.85f), (l - 0.03f, r * 1.02f), (l - 0.022f, r * 1.06f),
                        (l - 0.006f, r * 1.12f), (l, r * 1.04f), (l, r * 0.64f), (l - 0.005f, r * 0.6f)));
                    // A rod to push the powder down hangs below it, in loops.
                    Part(t, "wood", GunDesign.Wood * 1.25f, key, b => StrangerHuts.Tube(b, 8, 12, k => new Vector3(0f, -hang, Mathf.Lerp(0.02f, l * 0.9f, k)), k => 0.0042f));
                    Part(t, "hoops", Gold, key, b =>
                    {
                        Lathe(b, Matrix4x4.Translate(new Vector3(0f, -hang, l * 0.9f)), 14, (-0.004f, 0.0048f), (0f, 0.0062f), (0.008f, 0.0066f), (0.012f, 0.004f), (0.0125f, 0f));
                        foreach (float z in new[] { 0.26f, 0.72f })
                        {
                            Ring(b, r * 0.99f + 0.001f, 0.0024f, l * z);
                            StrangerHuts.Tube(b, 20, 8, k => new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * 0.0066f, -hang + Mathf.Sin(k * StrangerHuts.Whole) * 0.0066f, l * z), k => 0.0022f);
                        }
                        Ring(b, r * 1.31f, 0.0018f, 0.021f);
                    });
                    Part(t, "bands", d.b, key, b => { for (int i = 0; i < 4; i++) Strap(b, 34, k => Circle(k, r * 0.97f + 0.0018f, 0f, l * 0.46f + i * 0.0105f + 0.003f * Wave(k)), k => Circle(k, 1f), 0.006f, 0.0022f); });
                    Deep(r * 0.61f, 0f);
                    break;
                }
                case "wide":
                    Part(t, "barrel", Iron, key, b => Lathe(b, 36, (-0.02f, r * 0.8f), (0.006f, r * 0.8f), (0.01f, r * 0.9f), (0.022f, r * 0.9f), (0.026f, r * 0.76f), (l * 0.45f, r * 0.74f), (l * 0.7f, r * 0.8f), (l * 0.86f, r * 0.9f), (l - 0.012f, r * 1.02f), (l - 0.006f, r * 1.09f), (l, r * 1.08f),
                        (l + 0.0005f, r * 0.96f), (l - 0.005f, r * 0.88f)));
                    Part(t, "hoops", Gold, key, b =>
                    {
                        // Broad hoops with nails in them, and a rim.
                        foreach (var (z, k) in new[] { (0.3f, 0.75f), (0.66f, 0.79f) })
                        {
                            Lathe(b, 36, (l * z - 0.009f, r * k), (l * z - 0.0075f, r * k + 0.0034f), (l * z + 0.0075f, r * k + 0.0038f), (l * z + 0.009f, r * k));
                            for (int i = 0; i < 9; i++) Ball(b, Circle(i / 9f, r * k + 0.0038f, 0f, l * z), new Vector3(0.0032f, 0.0032f, 0.0032f), 8);
                        }
                        Ring(b, r * 1.09f, 0.0028f, l - 0.004f, 0f, 40);
                    });
                    Deep(r * 0.89f, 0f);
                    break;
                case "twin":
                {
                    float x = r * 0.62f, w = r * 0.58f;
                    Part(t, "barrel", Iron, key, b => { foreach (float s in new[] { -1f, 1f }) Lathe(b, Matrix4x4.Translate(new Vector3(s * x, 0f, 0f)), 26, (-0.02f, w * 1.06f), (l * 0.5f, w * 0.98f), (l - 0.03f, w * 0.94f), (l - 0.024f, w * 1.1f), (l - 0.004f, w * 1.14f), (l, w * 1.06f), (l, w * 0.7f), (l - 0.005f, w * 0.65f)); });
                    // One strap of metal holds both, a rib runs between them.
                    void Both(MeshKit.Builder b, float z, float half, float thick) => Strap(b, 52, k =>
                    {
                        float a = k * StrangerHuts.Whole, c = Mathf.Cos(a), s = Mathf.Sin(a);
                        return new Vector3(Mathf.Clamp(c * 1.7f, -1f, 1f) * x + c * (w + 0.0016f), s * (w + 0.0016f), z);
                    }, k => Circle(k, 1f), half, thick);
                    Part(t, "hoops", Gold, key, b =>
                    {
                        foreach (float z in new[] { 0.14f, 0.8f }) { Both(b, l * z, 0.0055f, 0.0022f); foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(0f, s * (w + 0.003f), l * z), new Vector3(0.0036f, 0.0036f, 0.0036f), 8); }
                        StrangerHuts.Tube(b, 6, 10, k => new Vector3(0f, w * 0.72f, Mathf.Lerp(0f, l - 0.012f, k)), k => 0.0036f);
                    });
                    Part(t, "bands", d.b, key, b => { for (int i = 0; i < 4; i++) Both(b, l * 0.4f + i * 0.0115f, 0.0066f, 0.0026f + 0.0006f * (i % 2)); });
                    Deep(w * 0.66f, -x, x);
                    break;
                }
                default:
                    Part(t, "barrel", Iron, key, b => Lathe(b, 34, (-0.02f, r), (0.004f, r), (0.008f, r * 1.2f), (0.02f, r * 1.2f), (0.024f, r * 1f), (l * 0.5f, r * 0.9f), (l * 0.76f, r * 0.94f), (l - 0.03f, r * 1.04f), (l - 0.024f, r * 1.2f), (l - 0.016f, r * 1.24f), (l - 0.005f, r * 1.36f), (l, r * 1.3f),
                        (l, r * 0.78f), (l - 0.005f, r * 0.72f)));
                    Part(t, "hoops", Gold, key, b => { foreach (float z in new[] { 0.42f, 0.52f }) Ring(b, r * 0.915f, 0.002f, l * z); Ring(b, r * 1.21f, 0.0018f, 0.014f); });
                    Deep(r * 0.73f, 0f);
                    break;
            }
        }

        // ---------- Grips ----------

        /// The way a grip goes: down, and a little back.
        static Vector3 Down(float k, float len = 0.15f) => new Vector3(0f, -len * k, -0.055f * k * k);
        /// Round it at this height: x to the side, y to the front.
        static Vector3 AtGrip(float k, float side, float ahead)
        {
            var way = (Down(k + 0.02f) - Down(k - 0.02f)).normalized;
            return Down(k) + Vector3.right * side + Vector3.Cross(way, Vector3.right) * ahead;
        }
        /// Lying across the grip at this height.
        static Quaternion Across(float k) => Quaternion.FromToRotation(Vector3.up, Down(k - 0.02f) - Down(k + 0.02f));

        static void Grip(Transform t, string id, GunDesign d)
        {
            switch (id)
            {
                case "bone":
                    Part(t, "bone", Bone, id, b =>
                    {
                        // A shaft with a waist, and the two round heads of a real one, with a hollow between.
                        Loft(b, 26, 26, (k, a) =>
                        {
                            float r = 0.0178f + 0.011f * Mathf.Pow(Mathf.Abs(k * 2f - 0.92f), 2.6f);
                            return AtGrip(k * 0.96f, Mathf.Cos(a) * r * (0.92f - 0.05f * Mathf.Cos(3f * a)), Mathf.Sin(a) * r * 1.12f);
                        });
                        foreach (float s in new[] { -1f, 1f }) MeshKit.Sphere(b, Matrix4x4.TRS(AtGrip(0.99f, 0f, s * 0.0165f), Quaternion.Euler(0f, 0f, 0f), new Vector3(0.0205f, 0.0215f, 0.0195f)), 20, 13);
                    });
                    // Rings and little marks cut into it.
                    Part(t, "marks", new Color(0.42f, 0.29f, 0.2f), id, b =>
                    {
                        foreach (float k in new[] { 0.33f, 0.62f }) StrangerHuts.Tube(b, 34, 6, u => AtGrip(k, Mathf.Cos(u * StrangerHuts.Whole) * 0.0168f, Mathf.Sin(u * StrangerHuts.Whole) * 0.0202f), u => 0.0014f);
                        for (int i = 0; i < 5; i++) foreach (float s in new[] { -1f, 1f }) StrangerHuts.Tube(b, 4, 6, u => AtGrip(0.395f + i * 0.038f + 0.028f * u, s * 0.0166f * Mathf.Cos((u - 0.5f) * 0.9f), (u - 0.5f) * 0.016f), u => 0.0013f);
                    });
                    Part(t, "hoops", Gold, id, b => Strap(b, 34, u => AtGrip(0.2f, Mathf.Cos(u * StrangerHuts.Whole) * 0.0212f, Mathf.Sin(u * StrangerHuts.Whole) * 0.0245f), u => new Vector3(Mathf.Cos(u * StrangerHuts.Whole), 0f, Mathf.Sin(u * StrangerHuts.Whole)), 0.0055f, 0.002f));
                    break;
                case "shell":
                {
                    // One long pointed shell, wound seven times.
                    const float winds = 6.5f;
                    float Big(float k) => Mathf.Lerp(0.0315f, 0.0085f, Mathf.Pow(k, 0.85f));
                    float Bulge(float k, float a) => Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * (k * winds - a / StrangerHuts.Whole))), 0.55f);
                    Part(t, "shell", Shell, id, b => Loft(b, 84, 26, (k, a) => { float r = Big(k) * (0.74f + 0.28f * Bulge(k, a)) * Mathf.Sqrt(Mathf.Clamp01((1.005f - k) * 9f)); return AtGrip(k * 1.06f, Mathf.Cos(a) * r * 0.92f, Mathf.Sin(a) * r); }, false), null, Craft.Kind.Painted);
                    Part(t, "swirl", new Color(0.72f, 0.24f, 0.22f), id, b => StrangerHuts.Tube(b, 170, 7, u =>
                    {
                        // (In the seam between two windings.)
                        float k = 0.03f + u * 0.9f, a = StrangerHuts.Whole * k * winds, r = Big(k) * 0.775f;
                        return AtGrip(k * 1.06f, Mathf.Cos(a) * r * 0.92f, Mathf.Sin(a) * r);
                    }, u => 0.0026f * (1f - 0.5f * u)), null, Craft.Kind.Painted);
                    break;
                }
                case "wrapped":
                    Part(t, "wood", d.a * 0.85f, id, b =>
                    {
                        Loft(b, 20, 22, (k, a) => { float r = 0.0195f + 0.0075f * Mathf.Pow(k, 6f); return AtGrip(k, Mathf.Cos(a) * r, Mathf.Sin(a) * r * 1.15f); });
                    });
                    Part(t, "hoops", Gold, id, b =>
                    {
                        MeshKit.Sphere(b, Matrix4x4.TRS(Down(1.01f), Across(1f), new Vector3(0.0285f, 0.0095f, 0.032f)), 26, 10);
                        Ball(b, Down(1.07f), Vector3.one * 0.0078f, 14);
                    });
                    // One leather strap, wound from top to bottom.
                    Part(t, "bands", d.b, id, b =>
                    {
                        Vector3 Out(float u) { float a = u * 8f * StrangerHuts.Whole; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
                        Strap(b, 190, u => { float a = u * 8f * StrangerHuts.Whole; return AtGrip(0.1f + u * 0.78f, Mathf.Cos(a) * 0.0208f, Mathf.Sin(a) * 0.0238f); }, Out, 0.0068f, 0.0024f);
                        // (Its end hangs out.)
                        Strap(b, 14, u => AtGrip(0.86f + 0.2f * u, -0.021f - 0.008f * Mathf.Sin(u * 2.2f), 0.004f + 0.008f * u), u => Vector3.left, 0.005f * 1f, 0.0016f);
                    });
                    break;
                default:
                    Part(t, "stick", d.a * 1.2f, id, b =>
                    {
                        // A branch, as it grew: knots, and where a twig was cut off.
                        Loft(b, 34, 20, (k, a) =>
                        {
                            float knot = 0.0042f * Mathf.Exp(-Mathf.Pow((k - 0.36f) * 13f, 2f)) + 0.0035f * Mathf.Exp(-Mathf.Pow((k - 0.72f) * 12f, 2f));
                            float r = 0.0205f - 0.0035f * k + knot * (1f + 0.6f * Mathf.Cos(a - 1f)) + 0.0009f * Mathf.Sin(a * 5f + k * 9f);
                            return AtGrip(k, Mathf.Cos(a) * r + 0.003f * Mathf.Sin(k * 8f), Mathf.Sin(a) * r);
                        });
                        StrangerHuts.Tube(b, 6, 12, u => AtGrip(0.74f - 0.05f * u, 0f, -0.012f - 0.026f * u), u => 0.0092f - 0.0022f * u);
                    });
                    Part(t, "cut ends", new Color(0.93f, 0.76f, 0.5f), id, b =>
                    {
                        MeshKit.Sphere(b, Matrix4x4.TRS(AtGrip(1.0f, 0.003f, 0f), Across(1f), new Vector3(0.0138f, 0.0014f, 0.0138f)), 18, 6);
                        MeshKit.Sphere(b, Matrix4x4.TRS(AtGrip(0.69f, 0f, -0.038f), Quaternion.FromToRotation(Vector3.up, AtGrip(0.69f, 0f, -0.038f) - AtGrip(0.74f, 0f, -0.012f)), new Vector3(0.0058f, 0.0012f, 0.0058f)), 12, 6);
                    });
                    // One leaf still grows on it.
                    Part(t, "leaf", new Color(0.36f, 0.62f, 0.2f), id, b =>
                    {
                        StrangerHuts.Tube(b, 6, 6, u => AtGrip(0.42f - 0.05f * u, -0.018f - 0.012f * u, 0.004f), u => 0.0015f);
                        StrangerHuts.Sheet(b, 9, 4, (u, v) => AtGrip(0.37f - 0.17f * u, -0.03f - 0.016f * Mathf.Sin(u * 2.4f) - 0.004f * Mathf.Abs(v - 0.5f), 0.004f + (v - 0.5f) * 0.026f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.75f))));
                    }, null, Craft.Kind.Painted);
                    Part(t, "bands", d.b, id, b => { for (int i = 0; i < 2; i++) Strap(b, 30, u => AtGrip(0.16f + 0.055f * i, Mathf.Cos(u * StrangerHuts.Whole) * 0.0215f + 0.0018f, Mathf.Sin(u * StrangerHuts.Whole) * 0.0215f), u => new Vector3(Mathf.Cos(u * StrangerHuts.Whole), 0f, Mathf.Sin(u * StrangerHuts.Whole)), 0.0046f, 0.002f); });
                    break;
            }
        }

        // ---------- Powder ----------

        // (Round the gun's middle line, hanging below.)
        static void Powder(Transform t, string id, GunDesign d)
        {
            const float y = -0.085f;
            switch (id)
            {
                case "jar":
                    Part(t, "jars", Clay, id, b =>
                    {
                        Lathe(b, Upright(new Vector3(0f, y, 0f)), 34, (-0.0605f, 0f), (-0.06f, 0.019f), (-0.053f, 0.0205f), (-0.0495f, 0.0175f), (-0.044f, 0.024f), (-0.032f, 0.0355f), (-0.018f, 0.0415f), (-0.004f, 0.0425f), (0.008f, 0.038f), (0.017f, 0.0285f), (0.024f, 0.021f), (0.034f, 0.0195f), (0.04f, 0.0245f), (0.0445f, 0.0265f), (0.047f, 0.0245f), (0.047f, 0f));
                        // Two little handles.
                        foreach (float s in new[] { -1f, 1f }) StrangerHuts.Tube(b, 16, 9, u => new Vector3(0f, y + Mathf.Lerp(0.036f, 0.004f, u), s * (Mathf.Lerp(0.0215f, 0.037f, u) + 0.017f * Mathf.Sin(u * Mathf.PI))), u => 0.0043f);
                    });
                    // Painted: two rings with a zigzag between them.
                    Part(t, "paint", d.b, id, b =>
                    {
                        float Out(float h) => Mathf.Lerp(0.0418f, 0.0428f, Mathf.InverseLerp(-0.018f, -0.004f, h));
                        foreach (float h in new[] { -0.0205f, 0.0025f }) StrangerHuts.Tube(b, 44, 7, u => new Vector3(Mathf.Cos(u * StrangerHuts.Whole) * 0.0412f, y + h, Mathf.Sin(u * StrangerHuts.Whole) * 0.0412f), u => 0.0021f);
                        StrangerHuts.Tube(b, 88, 6, u => { float z = Mathf.PingPong(u * 22f, 1f), h = Mathf.Lerp(-0.0165f, -0.0015f, z), r = Out(h); return new Vector3(Mathf.Cos(u * StrangerHuts.Whole) * r, y + h, Mathf.Sin(u * StrangerHuts.Whole) * r); }, u => 0.0015f);
                    }, null, Craft.Kind.Painted);
                    Part(t, "cord", Old, id, b => { for (int i = 0; i < 3; i++) StrangerHuts.Bent(b, 30, 0.0026f, u => StrangerHuts.Round(u * StrangerHuts.Whole, 0.0215f, y + 0.0255f + i * 0.0043f)); });
                    break;
                case "drum":
                {
                    // A rolled-up shell, whose mouth opens into the gun.
                    const float turns = 2.75f, big = 0.0385f;
                    float Far(float u) => big * Mathf.Exp((u - 1f) * 1.9f);
                    Vector3 On(float u) { float a = Mathf.PI * 0.46f - (1f - u) * turns * StrangerHuts.Whole; return new Vector3(0f, y - 0.004f + Mathf.Sin(a) * Far(u), Mathf.Cos(a) * Far(u)); }
                    Part(t, "shell", Shell, id, b => StrangerHuts.Tube(b, 150, 18, On, u => Far(u) * 0.56f * (1f + 0.055f * Mathf.Sin(u * u * 205f))), null, Craft.Kind.Painted);
                    Part(t, "swirl", new Color(0.72f, 0.24f, 0.22f), id, b =>
                    {
                        foreach (float s in new[] { -1f, 1f }) StrangerHuts.Tube(b, 120, 6, u => On(0.12f + 0.86f * u) + Vector3.right * s * Far(0.12f + 0.86f * u) * 0.585f, u => 0.0019f * (0.35f + 0.65f * u));
                    }, null, Craft.Kind.Painted);
                    Part(t, "hoops", Gold, id, b =>
                    {
                        var end = On(0.985f); var way = (On(1f) - On(0.96f)).normalized;
                        var side = Vector3.Cross(way, Vector3.right);
                        StrangerHuts.Tube(b, 40, 12, k => end + way * 0.004f + (Vector3.right * Mathf.Cos(k * StrangerHuts.Whole) + side * Mathf.Sin(k * StrangerHuts.Whole)) * big * 0.585f, k => 0.0036f);
                        foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(s * 0.0075f, y - 0.004f, 0f), new Vector3(0.0045f, 0.0075f, 0.0075f), 14);
                    });
                    break;
                }
                case "ember":
                    // Glowing crystals in a claw of gold.
                    void Grown(MeshKit.Builder b, Vector3 at, Quaternion turn, float r, float up, float down) => Loft(b, 4, 5, (k, a) =>
                    {
                        var (h, w) = k < 0.1f ? (-down, 0.001f) : k < 0.3f ? (-down * 0.5f, 0.92f) : k < 0.6f ? (up * 0.45f, 1f) : k < 0.8f ? (up * 0.62f, 0.9f) : (up, 0.001f);
                        return at + turn * new Vector3(Mathf.Cos(a) * r * w, h, Mathf.Sin(a) * r * w);
                    }, false);
                    Part(t, "ember stone", new Color(2f, 0.62f, 0.12f), id, b => Ball(b, new Vector3(0f, y + 0.004f, 0f), new Vector3(0.0135f, 0.0145f, 0.0135f), 16), CellAssets.glow);
                    Part(t, "crystals", new Color(1f, 0.42f, 0.08f), id, b =>
                    {
                        Grown(b, new Vector3(0f, y - 0.012f, 0f), Quaternion.Euler(180f, 12f, 0f), 0.019f, 0.052f, 0.032f);
                        for (int i = 0; i < 5; i++) Grown(b, new Vector3(0f, y - 0.004f, 0f), Quaternion.Euler(0f, i * 72f + 20f, 0f) * Quaternion.Euler(180f - 34f - 7f * (i % 2), 0f, 0f), 0.0098f, 0.044f - 0.006f * (i % 2), 0.01f);
                    }, null, Craft.Kind.Crystal);
                    Part(t, "claws", Gold, id, b =>
                    {
                        Lathe(b, Upright(new Vector3(0f, y, 0f)), 26, (0.018f, 0.019f), (0.02f, 0.0225f), (0.03f, 0.0225f), (0.034f, 0.017f), (0.046f, 0.0145f), (0.05f, 0.018f), (0.054f, 0.018f), (0.0545f, 0f));
                        for (int i = 0; i < 4; i++)
                        {
                            var turn = Quaternion.Euler(0f, 45f + i * 90f, 0f);
                            StrangerHuts.Tube(b, 16, 9, k => turn * new Vector3(0f, y + 0.024f - 0.052f * k, 0.019f + 0.0155f * Mathf.Sin(k * 2.75f)), k => 0.0046f * (1f - 0.62f * k));
                        }
                    });
                    break;
                default:
                {
                    // A leather bag, drawn together at the neck by a cord with beads.
                    const float neck = 0.79f;
                    Part(t, "hide", new Color(0.74f, 0.5f, 0.32f), id, b => Loft(b, 30, 40, (k, a) =>
                    {
                        float h = Mathf.Lerp(-0.062f, 0.043f, k), fat = k < neck ? Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(k / neck * 0.985f + 0.005f, 0.72f)), 0.62f) * 0.031f + 0.0118f * Mathf.SmoothStep(0f, 1f, k / neck) : Mathf.Lerp(0.0118f, 0.0225f, Mathf.Sqrt((k - neck) / (1f - neck)));
                        float fold = Mathf.SmoothStep(0.25f, neck, k);
                        fat *= 1f + 0.085f * fold * Mathf.Sin(a * 9f) + 0.02f * Mathf.Sin(a * 2f + k * 5f);
                        return new Vector3(Mathf.Cos(a) * fat * 0.92f, y + h, Mathf.Sin(a) * fat * 1.12f);
                    }, false));
                    Part(t, "band", d.b, id, b =>
                    {
                        float h = y + Mathf.Lerp(-0.062f, 0.043f, neck);
                        for (int i = 0; i < 2; i++) StrangerHuts.Bent(b, 28, 0.0028f, k => new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * 0.0128f, h + (i - 0.5f) * 0.0048f, Mathf.Sin(k * StrangerHuts.Whole) * 0.0148f));
                        foreach (float s in new[] { -1f, 1f }) StrangerHuts.Bent(b, 14, 0.0019f, k => new Vector3(-0.0128f - 0.0205f * Mathf.Sin(k * 1.7f), h - 0.036f * k, s * (0.003f + 0.011f * k)));
                    }, null, Craft.Kind.Cloth);
                    Part(t, "hoops", Gold, id, b =>
                    {
                        float h = y + Mathf.Lerp(-0.062f, 0.043f, neck);
                        foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(-0.0335f, h - 0.0385f, s * 0.0143f), Vector3.one * 0.0046f, 12);
                    });
                    break;
                }
            }
        }

        // ---------- Stocks ----------

        static void Stock(Transform t, string id, GunDesign d)
        {
            switch (id)
            {
                case "hoop":
                {
                    // A branch bent into a loop, and tied.
                    Vector3 On(float k) { float a = k * StrangerHuts.Whole; return new Vector3(0f, -0.03f + Mathf.Sin(a) * 0.044f * (1f - 0.35f * Mathf.Cos(a)), -0.092f + Mathf.Cos(a) * 0.092f); }
                    Part(t, "frame", d.a * 1.15f, id, b => StrangerHuts.Tube(b, 60, 14, On, k => 0.0098f + 0.0022f * Mathf.Cos(k * StrangerHuts.Whole)));
                    Part(t, "wood", d.a * 0.85f, id, b => StrangerHuts.Tube(b, 10, 12, k => Vector3.Lerp(On(0.3f), On(0.7f), k), k => 0.0055f + 0.002f * Mathf.Abs(k - 0.5f)));
                    Part(t, "bands", d.b, id, b =>
                    {
                        // (Wound round the wood at the shoulder, and where both ends meet.)
                        for (int i = 0; i < 9; i++) { float m = 0.5f + (i - 4) * 0.0225f; var way = (On(m + 0.01f) - On(m - 0.01f)).normalized; var side = Vector3.Cross(way, Vector3.right); Strap(b, 22, k => On(m) + (Vector3.right * Mathf.Cos(k * StrangerHuts.Whole) + side * Mathf.Sin(k * StrangerHuts.Whole)) * 0.0092f, k => Vector3.right * Mathf.Cos(k * StrangerHuts.Whole) + side * Mathf.Sin(k * StrangerHuts.Whole), 0.0058f, 0.0021f); }
                        foreach (float at in new[] { 0.3f, 0.7f }) for (int i = 0; i < 2; i++) { float m = at + (i - 0.5f) * 0.024f; var way = (On(m + 0.01f) - On(m - 0.01f)).normalized; var side = Vector3.Cross(way, Vector3.right); Strap(b, 20, k => On(m) + (Vector3.right * Mathf.Cos(k * StrangerHuts.Whole) + side * Mathf.Sin(k * StrangerHuts.Whole)) * 0.0104f, k => Vector3.right * Mathf.Cos(k * StrangerHuts.Whole) + side * Mathf.Sin(k * StrangerHuts.Whole), 0.0045f, 0.0019f); }
                    });
                    Part(t, "hoops", Gold, id, b => Ball(b, Vector3.Lerp(On(0.3f), On(0.7f), 0.5f), new Vector3(0.0105f, 0.0075f, 0.0105f), 16));
                    break;
                }
                case "cushion":
                    Part(t, "wood", d.a, id, b => Loft(b, 40, 20, (k, a) =>
                    {
                        // (Turned, with a few rings.)
                        float r = 0.0205f + 0.004f * k * k + 0.0028f * Mathf.Max(0f, Mathf.Sin((k - 0.3f) * 31f)) * (k > 0.3f && k < 0.72f ? 1f : 0f);
                        return new Vector3(Mathf.Cos(a) * r, -0.02f * k + Mathf.Sin(a) * r * 1.1f, -0.122f * k);
                    }));
                    Part(t, "hoops", Gold, id, b => { Strap(b, 30, k => new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * 0.0245f, -0.0185f + Mathf.Sin(k * StrangerHuts.Whole) * 0.0268f, -0.113f), k => Circle(k, 1f), 0.0045f, 0.0022f); foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(s * 0.0285f, -0.03f, -0.148f), new Vector3(0.0035f, 0.0062f, 0.0062f), 12); });
                    Part(t, "cloth", d.b, id, b => Loft(b, 26, 34, (k, a) =>
                    {
                        // A fat cushion: pulled in by a button on each side, with four corners.
                        float th = Mathf.PI * Mathf.Lerp(0.02f, 0.98f, k), x = Mathf.Cos(th);
                        var s = Squarish(a, 1f, 1f, 0.72f) * Mathf.Pow(Mathf.Sin(th), 0.5f);
                        float pull = 1f - 0.34f * Mathf.Exp(-s.sqrMagnitude * 7f), crease = 1f - 0.05f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4f)), 8f) * Mathf.Clamp01(s.magnitude * 2f);
                        return new Vector3(x * 0.036f * pull * crease, -0.03f + s.y * 0.057f, -0.148f + s.x * 0.0335f);
                    }, false, new Vector3(0f, -0.03f, -0.148f)));
                    Part(t, "cord", Bone, id, b => StrangerHuts.Tube(b, 60, 8, k => { var s = Squarish(k * StrangerHuts.Whole, 0.0342f, 0.0578f, 0.72f); return new Vector3(0f, -0.03f + s.y, -0.148f + s.x); }, k => 0.003f + 0.0006f * Mathf.Sin(k * 260f)));
                    break;
                case "horn":
                {
                    // A ram's horn that curls up at its end.
                    Vector3 On(float k) { float a = k * 3.5f; return new Vector3(0f, 0.004f - 0.056f * (1f - Mathf.Cos(a)) + 0.02f * k * k, -0.168f * Mathf.Sin(Mathf.Min(a, 1.57f)) + (a > 1.57f ? 0.052f * (1f - Mathf.Sin(a)) : 0f)); }
                    float Thick(float k) => 0.0285f * (1f - 0.84f * Mathf.Pow(k, 1.15f));
                    Part(t, "horns", new Color(0.95f, 0.74f, 0.47f), id, b => StrangerHuts.Tube(b, 96, 18, On, k => Thick(k) * (1f + 0.055f * Mathf.Pow(Mathf.Abs(Mathf.Sin(k * 48f)), 0.7f) * (1f - k)) * Mathf.Sqrt(Mathf.Clamp01((1.004f - k) * 14f))), null, Craft.Kind.Painted);
                    Part(t, "hoops", Gold, id, b =>
                    {
                        foreach (float m in new[] { 0.13f, 0.2f })
                        {
                            var way = (On(m + 0.01f) - On(m - 0.01f)).normalized; var side = Vector3.Cross(way, Vector3.right);
                            Strap(b, 34, k => On(m) + (Vector3.right * Mathf.Cos(k * StrangerHuts.Whole) + side * Mathf.Sin(k * StrangerHuts.Whole)) * (Thick(m) + 0.0012f), k => Vector3.right * Mathf.Cos(k * StrangerHuts.Whole) + side * Mathf.Sin(k * StrangerHuts.Whole), 0.0042f, 0.0022f);
                        }
                        Ball(b, On(1f), Vector3.one * 0.0068f, 14);
                    });
                    break;
                }
                default:
                {
                    // Carved to fit a shoulder, with a plate at its end.
                    float High(float k) => 0.013f - 0.007f * Mathf.Sin(k * Mathf.PI) + 0.004f * k;
                    float Low(float k) => Mathf.Lerp(-0.021f, -0.094f, Mathf.SmoothStep(0f, 1f, Mathf.Pow(k, 0.9f)));
                    float Wide(float k) => 0.0165f + 0.0035f * Mathf.Sin(k * Mathf.PI * 0.9f);
                    Vector3 On(float k, float a, float more = 0f) { var s = Squarish(a, Wide(k) + more, (High(k) - Low(k)) * 0.5f + more, 0.62f); return new Vector3(s.x, (High(k) + Low(k)) * 0.5f + s.y, -0.178f * k); }
                    Part(t, "planks", d.a * 1.12f, id, b => Loft(b, 30, 32, (k, a) => On(k, a)));
                    Part(t, "hoops", Gold, id, b =>
                    {
                        Loft(b, 5, 32, (k, a) => { var p = On(1f, a, k < 0.1f || k > 0.9f ? 0f : 0.0016f); p.z = -0.176f - 0.0095f * k; return p; }, false);
                        foreach (float h in new[] { 0.004f, -0.08f }) Ball(b, new Vector3(0f, h, -0.186f), new Vector3(0.0046f, 0.0046f, 0.0022f), 12);
                    });
                    // A wave cut into both sides.
                    Part(t, "marks", d.a * 0.42f, id, b =>
                    {
                        foreach (float s in new[] { -1f, 1f })
                        {
                            float Side(float k) => s * (Wide(k) * 0.985f);
                            StrangerHuts.Tube(b, 60, 6, u => { float a = u * 2.35f * StrangerHuts.Whole, r = 0.019f * (1f - 0.86f * u); return new Vector3(Side(0.7f), -0.03f + Mathf.Sin(a) * r, -0.122f - Mathf.Cos(a) * r); }, u => 0.0016f);
                            StrangerHuts.Tube(b, 24, 6, u => { float k = 0.2f + 0.36f * u; return new Vector3(Side(k), Mathf.Lerp(-0.012f, -0.0305f, u) + 0.005f * Mathf.Sin(u * 9f), -0.178f * k); }, u => 0.0015f);
                        }
                    }, null, Craft.Kind.Painted);
                    Part(t, "bands", d.b, id, b => { for (int i = 0; i < 3; i++) { float k0 = 0.1f + i * 0.058f; Strap(b, 36, u => On(k0, u * StrangerHuts.Whole, 0.0012f), u => { var s = Squarish(u * StrangerHuts.Whole, 1f, 1f); return new Vector3(s.x, s.y, 0f); }, 0.0052f, 0.0022f); } });
                    break;
                }
            }
        }

        // ---------- Sights ----------

        /// What a sight stands on: a saddle of iron on the gun's back.
        static void Saddle(MeshKit.Builder b, float half, float wide = 0.0125f) => Loft(b, 22, 32, (k, a) =>
        {
            var s = Squarish(a, 1f, 1f, 0.8f) * Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.012f, 0.988f, Round(k)))), 0.32f);
            return new Vector3(s.x * wide, -0.0045f + s.y * 0.0052f, Mathf.Lerp(-half, half, Round(k)));
        }, false);

        // (Standing on the body's top. One looks between the teeth and the stalks, and through the rings.)
        static void Sight(Transform t, string id, GunDesign d)
        {
            float mid = EyeOf(id);
            switch (id)
            {
                case "ring":
                    Part(t, "body", Steel, id, b => Saddle(b, 0.021f));
                    Part(t, "hoops", Gold, id, b =>
                    {
                        // A broad ring on a turned foot, with four small points that lead the eye to the middle.
                        Lathe(b, Matrix4x4.Translate(new Vector3(0f, mid, 0f)), 40, (-0.005f, 0.0262f), (-0.0052f, 0.0285f), (-0.002f, 0.0302f), (0.002f, 0.0302f), (0.0052f, 0.0285f), (0.005f, 0.0262f), (0f, 0.0252f), (-0.005f, 0.0262f));
                        Lathe(b, Upright(Vector3.zero), 18, (-0.002f, 0.0088f), (0.002f, 0.0092f), (0.005f, 0.0052f), (0.009f, 0.0044f), (0.0115f, 0.0072f), (0.014f, 0.0072f), (mid - 0.0275f, 0.005f));
                        for (int i = 0; i < 4; i++) { var way = Circle(i / 4f, 1f); StrangerHuts.Tube(b, 4, 8, k => new Vector3(0f, mid, 0f) + way * Mathf.Lerp(0.0262f, 0.0195f, k), k => 0.0019f * (1.02f - k)); }
                    });
                    Part(t, "ember stone", Ember * 0.8f, id, b => Ball(b, new Vector3(0f, mid + 0.0315f, 0f), new Vector3(0.0042f, 0.0052f, 0.0042f), 12), CellAssets.glow);
                    break;
                case "crystal":
                    Part(t, "body", Steel, id, b =>
                    {
                        Saddle(b, 0.03f);
                        // A short tube to look through, on two feet.
                        Lathe(b, Matrix4x4.Translate(new Vector3(0f, mid, 0f)), 40, (-0.024f, 0.0272f), (-0.024f, 0.0312f), (-0.02f, 0.0322f), (-0.015f, 0.0302f), (0.012f, 0.0302f), (0.02f, 0.0335f), (0.024f, 0.0335f), (0.024f, 0.0292f), (0.014f, 0.0276f), (-0.024f, 0.0272f));
                        foreach (float z in new[] { -0.0155f, 0.0125f }) StrangerHuts.Tube(b, 6, 12, k => new Vector3(0f, Mathf.Lerp(-0.004f, mid - 0.0295f, k), z), k => 0.0072f - 0.002f * Mathf.Sin(k * Mathf.PI));
                    });
                    Part(t, "hoops", Gold, id, b => { Ring(b, 0.0312f, 0.0021f, -0.0165f, mid, 40); Ring(b, 0.0312f, 0.0021f, 0.011f, mid, 40); });
                    // Crystals grow round its front like the petals of a flower.
                    Part(t, "crystals", new Color(0.45f, 0.8f, 1f), id, b =>
                    {
                        for (int i = 0; i < 9; i++)
                        {
                            float a = (i + 0.5f) / 9f, long_ = i % 2 == 0 ? 0.0235f : 0.0175f;
                            // (None below, where the gun is.)
                            if (Wave(a) < -0.75f) continue;
                            var root = Circle(a, 0.0315f, mid, 0.0125f); var way = (Circle(a, 1f) + Vector3.forward * 0.85f).normalized;
                            Loft(b, 3, 5, (k, u) => { float w = k < 0.1f ? 0.0036f : k < 0.5f ? 0.0052f : k < 0.9f ? 0.0047f : 0.0002f, h = k < 0.1f ? -0.003f : k < 0.5f ? long_ * 0.35f : k < 0.9f ? long_ * 0.68f : long_; return root + Quaternion.LookRotation(way) * new Vector3(Mathf.Cos(u) * w, Mathf.Sin(u) * w, h); }, false);
                        }
                    }, null, Craft.Kind.Crystal);
                    Part(t, "ember stone", new Color(0.4f, 1.6f, 2f), id, b => Ring(b, 0.0285f, 0.0011f, 0.0238f, mid, 40), CellAssets.glow);
                    break;
                case "stalks":
                    Part(t, "body", Steel, id, b => Saddle(b, 0.016f, 0.0155f));
                    // The eyes of a snail.
                    Vector3 Stalk(float s, float k) => new Vector3(s * (0.008f + 0.0235f * Mathf.Sin(k * 1.6f)), -0.004f + 0.034f * k, -0.004f * Mathf.Sin(k * 3f));
                    Part(t, "stalks", d.b, id, b => { foreach (float s in new[] { -1f, 1f }) StrangerHuts.Tube(b, 30, 14, k => Stalk(s, k), k => (0.0082f - 0.0032f * k) * (1f + 0.07f * Mathf.Sin(k * 42f))); }, null, Craft.Kind.Painted);
                    Part(t, "eyes", Color.white, id, b => { foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(s * 0.0325f, 0.038f, 0f), Vector3.one * 0.0135f, 28); });
                    // (Half asleep: a lid over each.)
                    Part(t, "lids", d.b * 0.8f, id, b =>
                    {
                        foreach (float s in new[] { -1f, 1f }) Loft(b, 8, 22, (k, a) => { float th = Mathf.Lerp(0.02f, 1.42f, k); return new Vector3(s * 0.0325f, 0.038f, 0f) + Quaternion.Euler(-24f, 0f, 0f) * (new Vector3(Mathf.Sin(th) * Mathf.Cos(a), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(a)) * 0.0147f); }, false);
                    }, null, Craft.Kind.Painted);
                    Part(t, "pupils", new Color(0.03f, 0.03f, 0.05f), id, b => { foreach (float s in new[] { -1f, 1f }) MeshKit.Sphere(b, Matrix4x4.TRS(new Vector3(s * 0.0325f, 0.038f, 0f) + Quaternion.Euler(8f, 0f, 0f) * Vector3.forward * 0.0118f, Quaternion.Euler(8f, 0f, 0f), new Vector3(0.0066f, 0.0072f, 0.0026f)), 26, 12); });
                    Part(t, "shine", Color.white * 1.4f, id, b => { foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(s * 0.0325f + 0.0024f, 0.0392f, 0.0139f), Vector3.one * 0.0016f, 10); }, CellAssets.glow);
                    break;
                default:
                    Part(t, "body", Steel, id, b =>
                    {
                        Loft(b, 30, 32, (u, a) =>
                        {
                            float k = Round(u), z = Mathf.Lerp(-0.0125f, 0.0445f, k), w = Mathf.Lerp(0.0225f, 0.009f, Mathf.SmoothStep(0f, 1f, (k - 0.4f) * 2.6f)), e = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.012f, 0.988f, k))), 0.32f);
                            var s = Squarish(a, 1f, 1f, 0.8f);
                            return new Vector3(s.x * w * e, -0.0045f + s.y * 0.005f * e, z);
                        }, false);
                    });
                    // Two fangs to look between, and a small one in front.
                    Part(t, "fangs", Bone, id, b =>
                    {
                        foreach (float s in new[] { -1f, 1f }) Fang(b, new Vector3(s * 0.0155f, -0.002f, 0f), new Vector3(s * 0.34f, 1f, -0.05f), new Vector3(-s * 0.3f, 0f, 0.12f), 0.0375f, 0.0075f, 16);
                        Fang(b, new Vector3(0f, -0.002f, 0.035f), Vector3.up, new Vector3(0f, 0f, -0.12f), 0.0262f, 0.0052f, 14);
                    }, null, Craft.Kind.Painted);
                    Part(t, "hoops", Gold, id, b =>
                    {
                        foreach (var (p, r) in new[] { (new Vector3(-0.0155f, 0.0012f, 0f), 0.0084f), (new Vector3(0.0155f, 0.0012f, 0f), 0.0084f), (new Vector3(0f, 0.0012f, 0.035f), 0.006f) })
                            for (int i = 0; i < 2; i++) { float r1 = r - 0.0004f * i, y1 = 0.0027f * i; StrangerHuts.Tube(b, 24, 8, k => p + StrangerHuts.Round(k * StrangerHuts.Whole, r1, y1), k => 0.0016f); }
                    });
                    break;
            }
        }

        // ---------- Muzzles ----------

        // (Made for a barrel 0.026 thick.)
        static void Muzzle(Transform t, string id, GunDesign d)
        {
            switch (id)
            {
                case "moss":
                {
                    // A tube of bark, thick with moss. It swallows the noise.
                    float Lump(float k, float a) => 0.0385f + 0.0032f * Mathf.Sin(a * 3f + k * 7f) + 0.0024f * Mathf.Sin(a * 5f - k * 12f) + 0.0014f * Mathf.Sin(a * 9f + k * 21f);
                    Vector3 Skin(float k, float a, float more = 0f) { float r = Lump(k, a) * Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.06f, 0.94f, k)) * 2.6f), 0.4f) + more; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Lerp(0.004f, 0.07f, k)); }
                    Part(t, "wood", GunDesign.Wood * 0.9f, id, b => Lathe(b, 26, (-0.006f, 0f), (-0.006f, 0.0325f), (0.004f, 0.0335f), (0.07f, 0.0325f), (0.078f, 0.031f), (0.078f, 0.0225f), (0.0725f, 0.021f)));
                    Part(t, "hole", Dark, id, b => Lathe(b, 28, (0.0728f, 0.0215f), (0.0729f, 0f)), CellAssets.glow);
                    Part(t, "moss", new Color(0.27f, 0.43f, 0.15f), id, b => Loft(b, 16, 40, (k, a) => Skin(k, a), false), null, Craft.Kind.Painted);
                    void Tufts(string name, Color c, int seed, int many) => Part(t, name, c, id, b =>
                    {
                        var rnd = new System.Random(seed);
                        float R(float from, float to) => Mathf.Lerp(from, to, (float)rnd.NextDouble());
                        for (int i = 0; i < many; i++)
                        {
                            float k = R(0.06f, 0.94f), a = R(0f, StrangerHuts.Whole);
                            Vector3 at = Skin(k, a, -0.0012f), way = (new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) + new Vector3(R(-0.5f, 0.5f), R(-0.5f, 0.5f), R(-0.5f, 0.7f))).normalized;
                            MeshKit.Cone(b, Matrix4x4.TRS(at, Quaternion.LookRotation(way), Vector3.one), 4, R(0.0013f, 0.0024f), R(0.0045f, 0.0085f));
                        }
                    }, null, Craft.Kind.Painted);
                    Tufts("tufts", new Color(0.4f, 0.6f, 0.2f), 3, 210);
                    Tufts("light tufts", new Color(0.62f, 0.78f, 0.3f), 8, 90);
                    Part(t, "petals", new Color(1f, 0.93f, 0.7f), id, b =>
                    {
                        foreach (var (k, a) in new[] { (0.3f, 2.5f), (0.62f, 1.2f), (0.7f, 3.6f), (0.35f, 0.3f), (0.5f, 5.2f) })
                        {
                            var at = Skin(k, a, 0.0052f); var turn = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
                            for (int i = 0; i < 5; i++) Ball(b, at + turn * Circle(i / 5f, 0.0028f), Vector3.one * 0.0019f, 8);
                        }
                    }, null, Craft.Kind.Painted);
                    Part(t, "band", d.b, id, b => { for (int i = 0; i < 2; i++) StrangerHuts.Tube(b, 44, 9, k => { float a = k * StrangerHuts.Whole; return Skin(0.44f + i * 0.09f, a, 0.0006f); }, k => 0.0028f); }, null, Craft.Kind.Cloth);
                    break;
                }
                case "trumpet":
                    Part(t, "horn", Gold, id, b =>
                    {
                        var p = new List<(float, float)> { (-0.012f, 0f), (-0.012f, 0.032f), (-0.006f, 0.0335f), (0f, 0.032f), (0.002f, 0.0295f) };
                        float Bell(float k) => 0.0282f + 0.0215f * Mathf.Pow(k, 3.2f);
                        for (int i = 1; i <= 12; i++) { float k = i / 12f; p.Add((Mathf.Lerp(0.002f, 0.083f, k), Bell(k))); }
                        // The lip is rolled over.
                        for (int i = 1; i < 6; i++) { float a = i / 6f * 3.6f - 1f; p.Add((0.0832f + Mathf.Cos(a) * 0.0024f, 0.0494f + Mathf.Sin(a) * -0.0024f + 0.001f)); }
                        for (int i = 11; i >= 5; i--) { float k = i / 12f; p.Add((Mathf.Lerp(0.002f, 0.083f, k) + 0.001f, Bell(k) - 0.0024f)); }
                        Lathe(b, 40, p.ToArray());
                        Ring(b, 0.0494f, 0.0027f, 0.0835f, 0f, 46);
                        foreach (float z in new[] { 0.026f, 0.032f }) Ring(b, 0.0287f + 0.0215f * Mathf.Pow(z / 0.083f, 3.2f), 0.0015f, z, 0f, 40);
                    });
                    Part(t, "hole", Dark, id, b => Lathe(b, 30, (0.036f, 0.028f), (0.0361f, 0f)), CellAssets.glow);
                    Part(t, "bands", d.b, id, b => { for (int i = 0; i < 2; i++) Strap(b, 36, k => Circle(k, 0.0296f + 0.0004f * i, 0f, 0.0085f + i * 0.0085f), k => Circle(k, 1f), 0.0048f, 0.002f); });
                    break;
                case "crown":
                    Part(t, "hoops", Steel, id, b => Lathe(b, 38, (-0.006f, 0f), (-0.006f, 0.0325f), (-0.003f, 0.0345f), (0.03f, 0.0355f), (0.034f, 0.034f), (0.034f, 0.0265f), (0.02f, 0.0265f)));
                    Part(t, "rivets", Gold, id, b =>
                    {
                        foreach (float z in new[] { -0.001f, 0.0285f }) Ring(b, 0.0348f, 0.0016f, z, 0f, 40);
                        for (int i = 0; i < 7; i++) { float a = i / 7f; Ball(b, Circle(a, 0.0352f, 0f, 0.0138f), Vector3.one * 0.0042f, 10); }
                    });
                    // Claws all round, bent inwards at their tips.
                    Part(t, "claws", Bone, id, b => { for (int i = 0; i < 7; i++) { var way = Circle((i + 0.5f) / 7f, 1f); Fang(b, way * 0.0335f + Vector3.forward * 0.022f, Vector3.forward + way * 0.55f, way * -0.42f, 0.0515f, 0.0088f, 14); } }, null, Craft.Kind.Painted);
                    break;
                default:
                {
                    // Pebbles in two rings, held by wire.
                    void Pebbles(string name, Color c, int odd) => Part(t, name, c, id, b =>
                    {
                        for (int r = 0; r < 2; r++)
                            for (int i = odd; i < 10; i += 2)
                            {
                                float a = (i + r * 0.5f) / 10f;
                                MeshKit.Sphere(b, Matrix4x4.TRS(Circle(a, 0.0325f, 0f, 0.0125f + r * 0.0245f), Quaternion.Euler(0f, 0f, a * 360f), new Vector3(0.0088f, 0.0112f + 0.0008f * Mathf.Sin(i * 3f), 0.0122f)), 14, 9, 0.07f, i + r * 10 + 1);
                            }
                    }, null, Craft.Kind.Stone);
                    Pebbles("stones", new Color(0.66f, 0.64f, 0.7f), 0);
                    Pebbles("more stones", new Color(0.44f, 0.45f, 0.52f), 1);
                    Part(t, "hoops", Steel, id, b => Lathe(b, 34, (-0.004f, 0f), (-0.004f, 0.0315f), (0.002f, 0.0315f), (0.0025f, 0.0275f), (0.048f, 0.0275f), (0.0485f, 0.0325f), (0.055f, 0.0325f), (0.0555f, 0.0205f), (0.042f, 0.0195f)));
                    Part(t, "wire", Gold, id, b => { foreach (float z in new[] { 0.0005f, 0.0248f, 0.0515f }) Ring(b, z > 0.02f && z < 0.03f ? 0.0375f : 0.0325f, 0.0017f, z, 0f, 40); });
                    Part(t, "hole", Dark, id, b => Lathe(b, 24, (0.043f, 0.02f), (0.0431f, 0f)), CellAssets.glow);
                    break;
                }
            }
        }

        // ---------- Charms ----------

        // (On the left, the side you see while carrying it.)
        static void Charm(Transform t, string id, GunDesign d)
        {
            const float x = -0.043f;
            Part(t, "cord", Old, id == "flower" ? "short" : "", b => { foreach (float s in new[] { -1f, 1f }) StrangerHuts.Bent(b, 40, 0.0016f, k => new Vector3(x - 0.004f * Mathf.Sin(k * 3f) + s * 0.0014f * Mathf.Sin(k * 26f), 0.012f - 0.045f * k, s * 0.0014f * Mathf.Cos(k * 26f))); });
            switch (id)
            {
                case "tooth":
                    // The tooth of something big, in a gold cap.
                    Part(t, "teeth", Bone, id, b => Fang(b, new Vector3(x, -0.034f, -0.003f), new Vector3(0f, -1f, 0.5f), new Vector3(0f, 0f, -0.62f), 0.054f, 0.0128f, 20), null, Craft.Kind.Painted);
                    Part(t, "hoops", Gold, id, b =>
                    {
                        MeshKit.Sphere(b, Matrix4x4.TRS(new Vector3(x, -0.034f, -0.002f), Quaternion.Euler(-24f, 0f, 0f), new Vector3(0.0138f, 0.0092f, 0.0138f)), 20, 11);
                        for (int i = 0; i < 9; i++) Ball(b, new Vector3(x, -0.0385f, 0f) + Quaternion.Euler(-24f, 0f, 0f) * StrangerHuts.Round(i / 9f * StrangerHuts.Whole, 0.0132f, 0f), Vector3.one * 0.0021f, 8);
                    });
                    Part(t, "marks", new Color(0.42f, 0.29f, 0.2f), id, b => { for (int i = 0; i < 3; i++) { float k = 0.36f + i * 0.13f; var at = new Vector3(x, -0.034f, -0.003f) + new Vector3(0f, -1f, 0.5f) * (0.054f * k) + new Vector3(0f, 0f, -0.62f) * (0.054f * k * k); float r = 0.0128f * Mathf.Pow(1.01f - k, 0.62f); StrangerHuts.Tube(b, 22, 6, u => at + StrangerHuts.Round(u * StrangerHuts.Whole, r, 0f), u => 0.0009f); } });
                    break;
                case "bell":
                    Part(t, "horn", Gold, id, b =>
                    {
                        Lathe(b, Upright(new Vector3(x, -0.034f, 0f)) * Matrix4x4.Scale(new Vector3(1f, 1f, -1f)), 30, (0f, 0f), (0.0002f, 0.006f), (0.003f, 0.0105f), (0.009f, 0.0135f), (0.02f, 0.0155f), (0.03f, 0.0185f), (0.037f, 0.0245f), (0.04f, 0.0262f), (0.0425f, 0.0245f), (0.0405f, 0.0215f), (0.03f, 0.0155f), (0.012f, 0.0105f));
                    }, null, Craft.Kind.Iron);
                    Part(t, "hoops", Gold, id, b => { StrangerHuts.Bent(b, 20, 0.0019f, k => new Vector3(x, -0.0315f + Mathf.Sin(k * StrangerHuts.Whole) * 0.0042f, Mathf.Cos(k * StrangerHuts.Whole) * 0.0042f)); foreach (var (h, r) in new[] { (-0.05f, 0.0152f), (-0.0535f, 0.0158f) }) StrangerHuts.Bent(b, 30, 0.0011f, k => StrangerHuts.Round(k * StrangerHuts.Whole, r, h) + Vector3.right * x); });
                    Part(t, "rock", Steel, id, b => { StrangerHuts.Stick(b, new Vector3(x, -0.05f, 0f), new Vector3(x, -0.076f, 0f), 0.0018f, 0.0018f); Ball(b, new Vector3(x, -0.0785f, 0f), Vector3.one * 0.0068f, 14); });
                    break;
                case "flower":
                    void Petals(string name, Color c, int many, float far, float turn, float up, float broad) => Part(t, name, c, id, b =>
                    {
                        for (int i = 0; i < many; i++)
                        {
                            float a = (i / (float)many) * StrangerHuts.Whole + turn;
                            Vector3 way = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)), side = new Vector3(0f, Mathf.Cos(a), -Mathf.Sin(a));
                            StrangerHuts.Sheet(b, 7, 6, (u, v) =>
                            {
                                float w = (v - 0.5f) * 2f, wide = broad * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.93f, u)), 0.7f);
                                return new Vector3(x - up - 0.007f * Mathf.Sin(u * 2.6f) + 0.0035f * (1f - w * w) * u, -0.035f, 0f) + way * (0.004f + far * u) + side * (w * wide);
                            });
                        }
                    }, null, Craft.Kind.Painted);
                    Petals("petals", d.b, 7, 0.0275f, 0f, 0f, 0.0104f);
                    Petals("inner petals", Color.Lerp(d.b, Color.white, 0.5f), 7, 0.0175f, 0.45f, 0.0034f, 0.006f);
                    Part(t, "seeds", Gold, id, b =>
                    {
                        Ball(b, new Vector3(x - 0.0055f, -0.035f, 0f), new Vector3(0.0045f, 0.0066f, 0.0066f), 14);
                        for (int i = 0; i < 9; i++) { float a = i * 40f * Mathf.Deg2Rad; Ball(b, new Vector3(x - 0.0088f, -0.035f + Mathf.Sin(a) * 0.0064f, Mathf.Cos(a) * 0.0064f), Vector3.one * 0.0014f, 6); }
                    }, null, Craft.Kind.Amber);
                    Part(t, "leaf", new Color(0.33f, 0.58f, 0.2f), id, b =>
                    {
                        foreach (float s in new[] { -1f, 1f }) StrangerHuts.Sheet(b, 7, 4, (u, v) => new Vector3(x + 0.003f - 0.005f * Mathf.Sin(u * 2.5f), -0.044f - 0.02f * u, s * (0.006f + 0.026f * u)) + new Vector3(0f, s * 0.7f, 0.7f) * ((v - 0.5f) * 0.0135f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f))) * s);
                    }, null, Craft.Kind.Painted);
                    break;
                default:
                    for (int n = 0; n < 3; n++)
                    {
                        int i = n;
                        // Down a quill, wide and then pointed, with a few gaps in the vane.
                        Vector3 On(float u, float v)
                        {
                            float w = (v - 0.5f) * 2f, wide = 0.0118f * Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.05f, 1f, Mathf.Pow(u, 0.75f)))), 0.7f);
                            float gap = 0.0065f * Mathf.Max(0f, 1f - Mathf.Abs(u - (w > 0f ? 0.5f + 0.07f * i : 0.66f - 0.08f * i)) / 0.045f);
                            return new Vector3(x - 0.003f * i, -0.036f, 0f) + Quaternion.Euler((i - 1) * 27f, 0f, 0f) * new Vector3(-0.011f * Mathf.Sin(u * 1.9f) - 0.0035f * Mathf.Abs(w), -0.084f * u + 0.006f * Mathf.Abs(w) * (1f - u), w * (wide - gap * Mathf.Abs(w)));
                        }
                        var c = i == 1 ? Bone : d.b;
                        Part(t, "feather", c, id + i, b => StrangerHuts.Sheet(b, 40, 8, (u, v) => On(u * 0.76f, v)), null, Craft.Kind.Painted);
                        Part(t, "feather tip", i == 1 ? d.b : Color.Lerp(d.b, Dark, 0.72f), id + i, b => StrangerHuts.Sheet(b, 14, 8, (u, v) => On(0.76f + u * 0.24f, v)), null, Craft.Kind.Painted);
                        Part(t, "quill", Color.Lerp(Bone, Color.white, 0.5f), id + i, b => StrangerHuts.Tube(b, 20, 7, u => On(u * 0.95f, 0.5f) + Vector3.left * 0.0006f, u => 0.0015f * (1.15f - u)));
                    }
                    Part(t, "hoops", Gold, id, b => { Ball(b, new Vector3(x - 0.002f, -0.033f, 0f), new Vector3(0.0058f, 0.0052f, 0.0062f), 14); });
                    Part(t, "bead", d.b, id, b => Ball(b, new Vector3(x - 0.002f, -0.0245f, 0f), new Vector3(0.0046f, 0.004f, 0.0046f), 12), null, Craft.Kind.Painted);
                    break;
            }
        }
    }
}

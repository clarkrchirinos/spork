using Spork.Cell;
using Spork.Creature;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What a chief wears: a beaded band that follows the shape of its head, tall fronds that curl over at the top round a
    /// glowing seed, a row of golden petals before them, and a glowing stone in front. Made to measure for every body.
    public static class Headdress
    {
        const float Along = 0.79f;
        static readonly Color Gold = new Color(1f, 0.74f, 0.24f), Cream = new Color(1f, 0.95f, 0.84f), Glow = new Color(1.7f, 0.75f, 0.2f);

        public static Transform Put(CreatureBody b)
        {
            var root = new GameObject("headdress").transform;
            root.SetParent(b.Torso, false);
            float s = b.PartSize;
            string key = "headdress " + JsonUtility.ToJson(b.design) + " ";
            var tribe = JobWear.PaintColor(b.design.bodyColor);
            var ahead = (b.Surface(Along + 0.05f, 0f, out _) - b.Surface(Along - 0.05f, 0f, out _)).normalized;
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build, Material mat = null) => Village.Piece(root, name, MeshKit.Cached(key + name, build), mat != null ? mat : CellAssets.part, c);
            Vector3 On(float along, float around, float off) { var p = b.Surface(along, around, out var n); return p + n * off * s; }

            void Band(MeshKit.Builder m, float along, float thick)
            {
                for (int a = -110; a < 110; a += 10)
                {
                    Vector3 p = On(along, a, 0.01f), q = On(along, a + 10, 0.01f);
                    MeshKit.Cone(m, Matrix4x4.TRS(p, Quaternion.LookRotation(q - p), Vector3.one), 6, thick * s, (q - p).magnitude * 1.12f, thick * s);
                }
            }
            Piece("band", Gold, m => { Band(m, Along + 0.018f, 0.032f); Band(m, Along - 0.018f, 0.032f); });
            Piece("weave", tribe, m => Band(m, Along, 0.04f));
            Piece("beads", Cream, m =>
            {
                for (int a = -100; a <= 100; a += 20) MeshKit.Sphere(m, Matrix4x4.TRS(On(Along, a, 0.055f), Quaternion.identity, Vector3.one * 0.036f * s), 7, 5);
                // Strings hanging down on both sides.
                foreach (int side in new[] { -1, 1 })
                    for (int i = 0; i < 3; i++) MeshKit.Sphere(m, Matrix4x4.TRS(On(Along, side * 104f, 0.08f) + Vector3.down * (0.05f + i * 0.07f) * s, Quaternion.identity, Vector3.one * (0.036f - i * 0.004f) * s), 7, 5);
            });

            // Where frond or petal number i of a row stands, and how: fanned out like the sun, leaning back a little.
            void Row(System.Action<Matrix4x4, float> each, int count, float step, float tall, float back)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = (i - (count - 1) * 0.5f) * step, k = Mathf.Cos(a * Mathf.Deg2Rad * 1.05f);
                    var p = b.Surface(Along, a, out var n);
                    var dir = (Vector3.Slerp(n, Vector3.up, 0.35f) - ahead * back).normalized;
                    var face = Vector3.ProjectOnPlane(ahead, dir).normalized;
                    each(Matrix4x4.TRS(p - ahead * back * 0.06f * s, Quaternion.LookRotation(face, dir), Vector3.one * s), tall * Mathf.Lerp(0.55f, 1f, k));
                }
            }
            void Tall(System.Action<Matrix4x4, float> each) => Row(each, 5, 30f, 0.95f, 0.3f);
            void Short(System.Action<Matrix4x4, float> each) => Row(each, 9, 17f, 0.34f, 0.1f);
            Piece("fronds", tribe, m => Tall((at, l) => Frond(m, at, l, false)));
            Piece("seeds", Glow, m => Tall((at, l) => Frond(m, at, l, true)), CellAssets.glow);
            Piece("petals", Gold, m => Short((at, l) => Petal(m, at, l, 0.1f, 0f, 0.6f)));
            Piece("petal tips", Cream, m => Short((at, l) => Petal(m, at, l, 0.1f, 0.6f, 1f)));

            // The stone in front, in a ring of gold.
            var front = b.Surface(Along + 0.03f, 0f, out var up);
            var out_ = (up + ahead * 0.6f).normalized;
            var seat = Matrix4x4.TRS(front + out_ * 0.05f * s, Quaternion.FromToRotation(Vector3.up, out_), Vector3.one * s);
            Piece("setting", Gold, m => { for (int i = 0; i < 10; i++) MeshKit.Sphere(m, seat * MeshKit.TRS(new Vector3(Mathf.Cos(i * 0.628f), 0f, Mathf.Sin(i * 0.628f)) * 0.095f, Vector3.zero, Vector3.one * 0.032f), 6, 4); });
            Piece("glowing stone", Glow, m => MeshKit.Crystal(m, seat * MeshKit.TRS(new Vector3(0f, 0.03f, 0f), new Vector3(0f, 45f, 0f), new Vector3(0.085f, 0.1f, 0.085f))), CellAssets.glow);
            return root;
        }

        /// A young fern: a stalk with small leaves on both sides that curls over forwards into a spiral, or just the seed in the
        /// middle of the spiral. It stands up along y and faces z.
        static void Frond(MeshKit.Builder m, Matrix4x4 at, float tall, bool seed)
        {
            const int straight = 7, curl = 11;
            var p = Vector3.zero;
            float lean = -14f, step = tall / (straight + 1.5f);
            for (int i = 0; i < straight + curl; i++)
            {
                if (i >= straight) { lean += 47f; step *= 0.89f; }
                else lean += 2f;
                var way = Quaternion.Euler(lean, 0f, 0f) * Vector3.up;
                float thick = Mathf.Lerp(0.05f, 0.026f, i / (float)(straight + curl));
                if (!seed) MeshKit.Cone(m, at * Matrix4x4.TRS(p, Quaternion.LookRotation(way), Vector3.one), 6, thick, step * 1.1f, thick * 0.94f);
                if (!seed && i > 0 && i < straight + 3)
                    foreach (float side in new[] { -1f, 1f })
                        MeshKit.Sphere(m, at * Matrix4x4.TRS(p, Quaternion.Euler(lean, 0f, 0f) * Quaternion.Euler(0f, 0f, side * -52f), Vector3.one) * MeshKit.TRS(new Vector3(0f, 0.085f, 0f), Vector3.zero, new Vector3(0.035f, 0.085f - i * 0.004f, 0.014f)), 6, 5);
                p += way * step;
                // (The middle of the curl.)
                if (seed && i == straight + 3) MeshKit.Sphere(m, at * MeshKit.TRS(p + Quaternion.Euler(lean + 90f, 0f, 0f) * Vector3.up * step * 1.1f, Vector3.zero, Vector3.one * 0.075f), 9, 6);
            }
        }

        /// Part of a petal (from..to of its length): a pointed leaf with a ridge down the middle that bends back at the top.
        /// It stands up along y and faces z.
        static void Petal(MeshKit.Builder m, Matrix4x4 at, float tall, float wide, float from, float to)
        {
            const int steps = 5;
            Vector3 P(float t, float side, float ridge) =>
                at.MultiplyPoint3x4(new Vector3(side * wide * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp(t, 0.02f, 1f), 0.75f)), 0.7f), t * tall, ridge - 0.16f * tall * t * t));
            for (int i = 0; i < steps; i++)
            {
                float t0 = Mathf.Lerp(from, to, i / (float)steps), t1 = Mathf.Lerp(from, to, (i + 1f) / steps);
                foreach (float ridge in new[] { 0.028f, -0.028f })
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var inside = P((t0 + t1) * 0.5f, side * 0.4f, 0f);
                        Vector3 a = P(t0, 0f, ridge), b = P(t1, 0f, ridge), c = P(t0, side, 0f), d = P(t1, side, 0f);
                        m.TriOut(a, b, c, inside);
                        if (t1 < 0.999f) m.TriOut(b, c, d, inside);
                    }
            }
        }
    }
}

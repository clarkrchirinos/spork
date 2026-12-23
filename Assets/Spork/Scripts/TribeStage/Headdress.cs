using Spork.Cell;
using Spork.Creature;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What a chief wears: a beaded band that follows the shape of its head, a glowing stone in front, and on it what its kind of
    /// tribe is proud of. Yours: tall fronds that curl over at the top round a glowing seed, behind a row of golden petals.
    /// The strangers': leaves and flowers, painted horns, standing stones, or coral and pearls. Made to measure for every body.
    public static class Headdress
    {
        const float Along = 0.79f;
        static readonly Color Gold = new Color(1f, 0.74f, 0.24f), Cream = new Color(1f, 0.95f, 0.84f), Glow = new Color(1f, 0.52f, 0.12f);

        public static Transform Put(CreatureBody b, Color tribe, int style)
        {
            var root = new GameObject("headdress").transform;
            root.SetParent(b.Torso, false);
            float s = b.PartSize;
            string key = "headdress " + style + JsonUtility.ToJson(b.design) + " ";

            var ahead = (b.Surface(Along + 0.05f, 0f, out _) - b.Surface(Along - 0.05f, 0f, out _)).normalized;
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build, Material mat = null) => Village.Piece(root, name, MeshKit.Cached(key + name, build), mat != null ? mat : CellAssets.part, c);
            Vector3 On(float along, float around, float off) { var p = b.Surface(along, around, out var n); return p + n * off * s; }

            void Band(MeshKit.Builder m, float along, float thick)
            {
                StrangerHuts.Bent(m, 26, thick * s, t => On(along, Mathf.Lerp(-110f, 110f, t), 0.01f));
            }
            Piece("band", Gold, m => { Band(m, Along + 0.018f, 0.032f); Band(m, Along - 0.018f, 0.032f); });
            Piece("weave", tribe, m => Band(m, Along, 0.04f));
            Piece("beads", Cream, m =>
            {
                for (int a = -100; a <= 100; a += 20) MeshKit.Sphere(m, Matrix4x4.TRS(On(Along, a, 0.055f), Quaternion.identity, Vector3.one * 0.036f * s), 11, 8);
                // Strings hanging down on both sides.
                foreach (int side in new[] { -1, 1 })
                    for (int i = 0; i < 3; i++) MeshKit.Sphere(m, Matrix4x4.TRS(On(Along, side * 104f, 0.08f) + Vector3.down * (0.05f + i * 0.07f) * s, Quaternion.identity, Vector3.one * (0.036f - i * 0.004f) * s), 11, 8);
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
            Stone();
            switch (style)
            {
                case 0: Flowers(); return root;
                case 1: Horns(); return root;
                case 2: Stones(); return root;
                case 3: Coral(); return root;
            }
            void Tall(System.Action<Matrix4x4, float> each) => Row(each, 5, 30f, 0.95f, 0.3f);
            void Short(System.Action<Matrix4x4, float> each) => Row(each, 9, 17f, 0.34f, 0.1f);
            Piece("fronds", tribe, m => Tall((at, l) => Frond(m, at, l, false)));
            Piece("seeds", Glow, m => Tall((at, l) => Frond(m, at, l, true)));
            Piece("petals", Gold, m => Short((at, l) => Petal(m, at, l, 0.1f, 0f, 0.6f)));
            Piece("petal tips", Cream, m => Short((at, l) => Petal(m, at, l, 0.1f, 0.6f, 1f)));
            return root;

            // The stone in front, in a ring of gold.
            void Stone()
            {
                var front = b.Surface(Along + 0.03f, 0f, out var up);
                var out_ = (up + ahead * 0.6f).normalized;
                var seat = Matrix4x4.TRS(front + out_ * 0.05f * s, Quaternion.FromToRotation(Vector3.up, out_), Vector3.one * s);
                Piece("setting", Gold, m => { for (int i = 0; i < 10; i++) MeshKit.Sphere(m, seat * MeshKit.TRS(new Vector3(Mathf.Cos(i * 0.628f), 0f, Mathf.Sin(i * 0.628f)) * 0.095f, Vector3.zero, Vector3.one * 0.032f), 10, 7); });
                Piece("glowing stone", Glow, m => MeshKit.Crystal(m, seat * MeshKit.TRS(new Vector3(0f, 0.03f, 0f), new Vector3(0f, 45f, 0f), new Vector3(0.085f, 0.1f, 0.085f))));
            }

            // Big leaves standing up, smaller pale ones before them, and three flowers on stalks between.
            void Flowers()
            {
                Piece("leaves", tribe, m => Row((at, l) => Petal(m, at, l, 0.17f, 0f, 1f), 7, 25f, 0.82f, 0.32f));
                Piece("young leaves", Color.Lerp(tribe, Cream, 0.45f), m => Row((at, l) => Petal(m, at, l, 0.11f, 0f, 1f), 8, 21f, 0.44f, 0.12f));
                void Heads(System.Action<Matrix4x4> each) => Row((at, l) => each(at * MeshKit.TRS(new Vector3(0f, l, 0.12f), new Vector3(62f, 0f, 0f), Vector3.one)), 3, 44f, 0.62f, 0.1f);
                Piece("stem", new Color(0.36f, 0.6f, 0.3f), m => Row((at, l) => StrangerHuts.Bent(m, 6, 0.022f * s, t => at.MultiplyPoint3x4(new Vector3(0f, l * t, 0.12f * t * t))), 3, 44f, 0.62f, 0.1f));
                Piece("petals", Cream, m => Heads(at => { for (int i = 0; i < 7; i++) MeshKit.Sphere(m, at * Matrix4x4.Rotate(Quaternion.Euler(0f, i * 360f / 7f, 0f)) * MeshKit.TRS(new Vector3(0f, 0.02f, 0.13f), new Vector3(-20f, 0f, 0f), new Vector3(0.062f, 0.02f, 0.1f)), 10, 6); }));
                Piece("seeds", Glow, m => Heads(at => MeshKit.Sphere(m, at * MeshKit.TRS(new Vector3(0f, 0.035f, 0f), Vector3.zero, new Vector3(0.075f, 0.05f, 0.075f)), 12, 8)));
            }

            // Horns in a ring that bend towards each other, painted at the foot and at the point.
            void Horns()
            {
                void Each(System.Action<System.Func<float, Vector3>, float> one)
                {
                    foreach (float a in new[] { -74f, -40f, 40f, 74f, 0f })
                    {
                        var p = b.Surface(Along, a, out var n);
                        float tall = a == 0f ? 0.5f : Mathf.Abs(a) < 50f ? 1.02f : 0.72f;
                        var away = Vector3.ProjectOnPlane(n, Vector3.up);
                        // Out to the side first, then up and in again, leaning back.
                        one(t => p + (away * 0.42f * Mathf.Sin(t * Mathf.PI * 0.95f) + Vector3.up * tall * t - ahead * (0.1f + 0.34f * tall) * t * t) * s, a == 0f ? 0.075f : 0.095f);
                    }
                }
                float Fat(float t, float w) => w * Mathf.Lerp(1f, 0.1f, Mathf.Pow(t, 1.3f)) * s;
                Piece("horns", new Color(0.9f, 0.86f, 0.78f), m => Each((at, w) => StrangerHuts.Tube(m, 14, 11, at, t => Fat(t, w))));
                Piece("painted horns", tribe, m => Each((at, w) =>
                {
                    foreach (var (from, to) in new[] { (0.1f, 0.24f), (0.32f, 0.39f), (0.74f, 1f) })
                        StrangerHuts.Tube(m, 5, 11, t => at(Mathf.Lerp(from, to, t)), t => Fat(Mathf.Lerp(from, to, t), w) + 0.008f * s);
                }));
                Piece("gold rings", Gold, m => Each((at, w) => StrangerHuts.Tube(m, 2, 11, t => at(0.27f + 0.03f * t), t => Fat(0.28f, w) + 0.02f * s)));
            }

            // Flat stones on end, like a ring of old stones on a hill, painted across, with crystals between them.
            void Stones()
            {
                void Slabs(System.Action<Matrix4x4, float> each) => Row((at, l) => each(at, l), 5, 32f, 0.66f, 0.22f);
                Piece("slabs", new Color(0.7f, 0.7f, 0.76f), m => Slabs((at, l) => MeshKit.Sphere(m, at * MeshKit.TRS(new Vector3(0f, l * 0.46f, 0f), Vector3.zero, new Vector3(0.155f, l * 0.56f, 0.075f)), 12, 9, 0.05f, 3)));
                Piece("painted band", tribe, m => Slabs((at, l) =>
                {
                    foreach (float y in new[] { 0.36f, 0.66f })
                    {
                        float w = Mathf.Sqrt(1f - Mathf.Pow((y - 0.46f) / 0.56f, 2f));
                        StrangerHuts.Bent(m, 18, 0.026f * s, t => at.MultiplyPoint3x4(new Vector3(Mathf.Cos(t * StrangerHuts.Whole) * 0.158f * w, l * y, Mathf.Sin(t * StrangerHuts.Whole) * 0.08f * w)));
                    }
                }));
                Piece("crystals", TribeDress.Ice, m => Row((at, l) => MeshKit.Crystal(m, at * MeshKit.TRS(new Vector3(0f, l * 0.5f, 0.03f), new Vector3(0f, 30f, 0f), new Vector3(0.06f, l * 0.6f, 0.06f))), 4, 32f, 0.52f, 0.14f));
            }

            // Branches of coral with pearls on their ends, and a row of little shells before them.
            void Coral()
            {
                void Branches(System.Action<System.Func<float, Vector3>, float> each) => Row((at, l) =>
                {
                    each(t => at.MultiplyPoint3x4(new Vector3(0.05f * Mathf.Sin(t * 5f), l * t, -0.12f * t * t)), 0.05f);
                    foreach (float side in new[] { -1f, 1f })
                        each(t => at.MultiplyPoint3x4(new Vector3(0.05f * Mathf.Sin(2f + side * 0.4f) + side * (0.2f * Mathf.Sin(t * 1.8f)), l * (0.42f + side * 0.08f + 0.4f * t), -0.03f)), 0.036f);
                }, 5, 32f, 0.85f, 0.28f);
                Piece("coral", tribe, m => Branches((at, w) => StrangerHuts.Tube(m, 10, 9, at, t => w * Mathf.Lerp(1f, 0.55f, t) * s)));
                Piece("pearls", new Color(0.98f, 0.96f, 1f), m => Branches((at, w) => MeshKit.Sphere(m, Matrix4x4.TRS(at(1f), Quaternion.identity, Vector3.one * (w + 0.018f) * s), 12, 8)));
                Piece("shells", new Color(1f, 0.82f, 0.74f), m => Row((at, l) =>
                {
                    // A fan with ribs.
                    for (int i = -2; i <= 2; i++) MeshKit.Sphere(m, at * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, i * 19f)) * MeshKit.TRS(new Vector3(0f, l * 0.5f, 0f), Vector3.zero, new Vector3(0.036f, l * 0.5f, 0.028f)), 9, 7);
                }, 7, 23f, 0.27f, 0.06f));
            }
        }

        /// A young fern: a stalk with small leaves on both sides that curls over forwards into a spiral, or just the seed in the
        /// middle of the spiral. It stands up along y and faces z.
        static void Frond(MeshKit.Builder m, Matrix4x4 at, float tall, bool seed)
        {
            // The stalk goes up to `top`, and then once and a half round the seed, closer and closer.
            const float round = 0.17f;
            float stalk = tall * 0.8f;
            var top = new Vector3(0f, stalk, -0.12f * tall);
            var middle = top + new Vector3(0f, 0f, round);
            Vector3 At(float t)
            {
                if (t < 0.5f) { float k = t * 2f; return new Vector3(0f, stalk * k, -0.12f * tall * Mathf.Sin(k * Mathf.PI * 0.5f)); }
                float w = (t - 0.5f) * 2f, a = w * Mathf.PI * 2.9f;
                return middle + new Vector3(0f, Mathf.Sin(a), -Mathf.Cos(a)) * round * Mathf.Lerp(1f, 0.42f, w);
            }
            if (seed) { MeshKit.Sphere(m, at * MeshKit.TRS(middle, Vector3.zero, new Vector3(0.085f, 0.07f, 0.07f)), 14, 9); return; }
            float s = at.lossyScale.x;
            StrangerHuts.Tube(m, 44, 9, t => at.MultiplyPoint3x4(At(t)), t => Mathf.Lerp(0.05f, 0.022f, t) * s);
            for (int i = 1; i < 11; i++)
            {
                float t = i * 0.066f;
                var way = At(t + 0.01f) - At(t - 0.01f);
                foreach (float side in new[] { -1f, 1f })
                    MeshKit.Sphere(m, at * Matrix4x4.TRS(At(t), Quaternion.LookRotation(Vector3.Cross(Vector3.right, way), way) * Quaternion.Euler(0f, 0f, side * -56f), Vector3.one) * MeshKit.TRS(new Vector3(0f, 0.085f, 0f), Vector3.zero, new Vector3(0.034f, 0.095f - i * 0.004f, 0.014f)), 9, 8);
            }
        }

        /// Part of a petal (from..to of its length): a pointed leaf with a ridge down the middle that bends back at the top.
        /// It stands up along y and faces z.
        static void Petal(MeshKit.Builder m, Matrix4x4 at, float tall, float wide, float from, float to)
        {
            const int steps = 5;
            Vector3 P(float t, float side, float ridge) =>
                at.MultiplyPoint3x4(new Vector3(side * wide * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp(t, 0.02f, 1f), 0.75f))), 0.7f), t * tall, ridge - 0.16f * tall * t * t));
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

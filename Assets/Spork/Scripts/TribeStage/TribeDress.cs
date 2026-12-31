using Spork.Cell;
using Spork.Creature;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What everybody of a tribe wears, in its colour and made to measure: each kind of tribe has clothes of its own. The kinds go
    /// by the hut they live in (see TribeLibrary.Huts), and yours is the last.
    public static class TribeDress
    {
        public const int Home = 4;
        /// The crystals of those who live in long houses.
        public static readonly Color Ice = new Color(0.5f, 0.85f, 1f);
        static readonly Color Gold = new Color(1f, 0.74f, 0.24f), Cream = new Color(1f, 0.95f, 0.84f), Clay = new Color(0.86f, 0.48f, 0.3f), Shell = new Color(1f, 0.82f, 0.74f);

        public static Transform Put(CreatureBody b, int style, Color tribe)
        {
            var root = new GameObject("dress").transform;
            root.SetParent(b.Torso, false);
            float s = b.PartSize;
            string key = "dress " + style + JsonUtility.ToJson(b.design) + " ";
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached(key + name, build), CellAssets.part, c);
            Vector3 On(float along, float around, float off) { var p = b.Surface(along, around, out var n); return p + n * off * s; }
            // A cloth over the shoulders: from this far to the front to its hem, which can be any shape (u: 0 one side, 1 the other).
            void Cape(MeshKit.Builder m, float side, float front, System.Func<float, float> hem, float off) =>
                StrangerHuts.Sheet(m, 30, 5, (u, v) => On(Mathf.Lerp(front, hem(u), v), Mathf.Lerp(-side, side, u), off * Mathf.Lerp(0.6f, 1.25f, v)));
            void Along(MeshKit.Builder m, float side, System.Func<float, float> at, float thick, float off, int n = 30) =>
                StrangerHuts.Bent(m, n, thick * s, t => On(at(t), Mathf.Lerp(-side, side, t), off));
            void Bead(MeshKit.Builder m, float along, float around, float size, float off) => MeshKit.Sphere(m, Matrix4x4.TRS(On(along, around, off), Quaternion.identity, Vector3.one * size * s), 10, 7);

            switch (style)
            {
                case 0:
                {
                    // Leaves, one over the other like the tiles of a roof, a string of clay beads, and a flower on one shoulder.
                    void Leaves(MeshKit.Builder m, float from, float length, int count, float off)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            float mid = (i - (count - 1) * 0.5f) * 222f / count, wide = 128f / count, lift = off + (i % 2) * 0.014f;
                            StrangerHuts.Sheet(m, 6, 6, (u, v) =>
                            {
                                float x = u * 2f - 1f, w = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.2f, 1f, v))), 0.6f);
                                return On(from - length * v, mid + x * w * wide, lift + 0.05f * v + 0.03f * (1f - Mathf.Abs(x)));
                            });
                        }
                    }
                    Piece("leaves", tribe, m => Leaves(m, 0.72f, 0.15f, 9, 0.03f));
                    Piece("young leaves", Color.Lerp(tribe, Cream, 0.42f), m => Leaves(m, 0.765f, 0.1f, 11, 0.06f));
                    Piece("beads", Clay, m => { for (int i = 0; i < 13; i++) Bead(m, 0.77f, (i - 6) * 18f, i % 2 == 0 ? 0.052f : 0.036f, 0.06f); });
                    var at = On(0.72f, 48f, 0.12f);
                    b.Surface(0.72f, 48f, out var up);
                    var seat = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, up), Vector3.one * s);
                    Piece("petals", Cream, m => { for (int i = 0; i < 6; i++) MeshKit.Sphere(m, seat * Matrix4x4.Rotate(Quaternion.Euler(0f, i * 60f, 0f)) * MeshKit.TRS(new Vector3(0f, 0.01f, 0.11f), new Vector3(-18f, 0f, 0f), new Vector3(0.062f, 0.02f, 0.085f)), 10, 6); });
                    Piece("gold", Gold, m => MeshKit.Sphere(m, seat * MeshKit.TRS(new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(0.06f, 0.045f, 0.06f)), 10, 7));
                    break;
                }
                case 1:
                {
                    // A jagged cape with a pale zigzag, and a tooth of horn at each of its points.
                    const int points = 7;
                    float Zig(float u) => Mathf.Abs(Mathf.Repeat(u * points, 1f) - 0.5f) * 2f;
                    float Hem(float u) => Mathf.Lerp(0.555f, 0.64f, Zig(u));
                    Piece("mantle", tribe, m => StrangerHuts.Sheet(m, points * 6, 5, (u, v) => On(Mathf.Lerp(0.765f, Hem(u), v), Mathf.Lerp(-108f, 108f, u), Mathf.Lerp(0.03f, 0.06f, v))));
                    Piece("stripe", Cream, m => StrangerHuts.Sheet(m, points * 6, 1, (u, v) => On(Hem(u) + Mathf.Lerp(0.052f, 0.08f, v), Mathf.Lerp(-108f, 108f, u), 0.075f)));
                    Piece("teeth", new Color(0.86f, 0.84f, 0.8f), m =>
                    {
                        for (int i = 0; i < points; i++)
                        {
                            float a = Mathf.Lerp(-108f, 108f, (i + 0.5f) / points);
                            Vector3 p = On(0.57f, a, 0.07f), q = On(0.47f, a, 0.13f);
                            MeshKit.Cone(m, Matrix4x4.TRS(p, Quaternion.LookRotation(q - p), Vector3.one), 9, 0.045f * s, 0.2f * s);
                        }
                    });
                    Piece("cord", new Color(0.42f, 0.26f, 0.2f), m => Along(m, 108f, t => 0.765f, 0.035f, 0.045f));
                    break;
                }
                case 2:
                {
                    // A thick blanket with borders, and rows of round stones sewn on it.
                    Piece("mantle", tribe, m => Cape(m, 100f, 0.755f, u => 0.55f, 0.05f));
                    Piece("stripe", Cream, m => { foreach (float at in new[] { 0.583f, 0.715f }) StrangerHuts.Sheet(m, 30, 1, (u, v) => On(at + v * 0.018f, Mathf.Lerp(-100f, 100f, u), 0.075f)); });
                    Piece("cord", new Color(0.36f, 0.3f, 0.3f), m =>
                    {
                        foreach (float at in new[] { 0.55f, 0.755f }) Along(m, 100f, t => at, 0.036f, 0.05f);
                        foreach (float a in new[] { -100f, 100f }) StrangerHuts.Bent(m, 8, 0.036f * s, t => On(Mathf.Lerp(0.55f, 0.755f, t), a, 0.05f));
                    });
                    Piece("studs", new Color(0.74f, 0.74f, 0.8f), m =>
                    {
                        for (int i = 0; i < 9; i++)
                        {
                            float a = (i - 4) * 22f;
                            var p = b.Surface(0.655f, a, out var n);
                            MeshKit.Sphere(m, Matrix4x4.TRS(p + n * 0.06f * s, Quaternion.FromToRotation(Vector3.up, n), new Vector3(0.075f, 0.045f, 0.075f) * (i % 2 == 0 ? 1.15f : 0.8f) * s), 10, 6, 0.07f, i + 1);
                        }
                    });
                    break;
                }
                case 3:
                {
                    // A long scarf: once round the neck, its two ends down the sides, with pale stripes and little shells.
                    Vector3 End(float side, float u, float v, float off) => On(Mathf.Lerp(0.73f, 0.4f, v), side * (62f + 9f * Mathf.Sin(v * 5f)) + (u * 2f - 1f) * Mathf.Lerp(11f, 17f, v), off + 0.035f + 0.02f * Mathf.Sin(v * 11f + side));
                    Piece("mantle", tribe, m =>
                    {
                        StrangerHuts.Sheet(m, 30, 6, (u, v) => On(Mathf.Lerp(0.785f, 0.695f, v), u * 360f, 0.02f + 0.09f * Mathf.Sin(v * Mathf.PI)));
                        foreach (float side in new[] { -1f, 1f }) StrangerHuts.Sheet(m, 4, 16, (u, v) => End(side, u, v, 0f));
                    });
                    Piece("stripe", Cream, m =>
                    {
                        foreach (float side in new[] { -1f, 1f })
                            foreach (float from in new[] { 0.72f, 0.86f }) StrangerHuts.Sheet(m, 4, 2, (u, v) => End(side, u, from + v * 0.06f, 0.016f));
                    });
                    Piece("shells", Shell, m =>
                    {
                        foreach (float side in new[] { -1f, 1f })
                            for (int i = 0; i < 3; i++)
                            {
                                var p = End(side, i * 0.5f, 1f, 0.02f);
                                var way = (p - End(side, i * 0.5f, 0.92f, 0.02f)).normalized;
                                MeshKit.Cone(m, Matrix4x4.TRS(p, Quaternion.LookRotation(way), Vector3.one), 8, 0.02f * s, 0.12f * s, 0.05f * s);
                            }
                    });
                    Piece("beads", new Color(0.97f, 0.97f, 1f), m => { for (int i = 0; i < 14; i++) Bead(m, 0.74f, (i + 0.5f) * 360f / 14f, 0.036f, 0.125f); });
                    break;
                }
                default:
                {
                    // Yours: a cape with a scalloped hem, edged with gold, and a golden spiral on each shoulder.
                    float Hem(float u) => 0.625f - 0.055f * Mathf.Abs(Mathf.Sin(Mathf.PI * 5f * u));
                    Piece("mantle", tribe, m => Cape(m, 108f, 0.765f, Hem, 0.045f));
                    Piece("trim", Gold, m =>
                    {
                        Along(m, 108f, Hem, 0.024f, 0.055f, 50);
                        Along(m, 108f, t => 0.765f, 0.034f, 0.04f);
                    });
                    Piece("gold", Gold, m =>
                    {
                        foreach (float a in new[] { -52f, 52f })
                        {
                            var p = b.Surface(0.69f, a, out var n);
                            var on = Matrix4x4.TRS(p + n * 0.075f * s, Quaternion.FromToRotation(Vector3.up, n), Vector3.one * s);
                            StrangerHuts.Bent(m, 26, 0.02f * s, t => { float w = t * 12f; return on.MultiplyPoint3x4(new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)) * Mathf.Lerp(0.012f, 0.125f, t)); });
                        }
                    });
                    break;
                }
            }
            return root;
        }
    }
}

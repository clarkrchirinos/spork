using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// The four shapes of the strangers' huts (see TribeLibrary.Huts) and the raft they come on. Simple, until there are
    /// drawings. Doors look along z.
    public static class StrangerHuts
    {
        public const float Radius = 2.3f;
        static readonly Color Straw = new Color(0.88f, 0.7f, 0.4f), Hide = new Color(0.9f, 0.8f, 0.66f), Plank = new Color(0.66f, 0.47f, 0.33f), Dark = new Color(0.16f, 0.1f, 0.1f), Reed = new Color(0.72f, 0.56f, 0.34f);

        static Matrix4x4 Up(float x, float y, float z, float lean = 0f, float turn = 0f) => MeshKit.TRS(new Vector3(x, y, z), new Vector3(-90f + lean, turn, 0f), Vector3.one);
        /// A stick from one place to another.
        static void Stick(MeshKit.Builder b, Vector3 from, Vector3 to, float r0, float r1) => MeshKit.Cone(b, Matrix4x4.TRS(from, Quaternion.LookRotation(to - from), Vector3.one), 6, r0, (to - from).magnitude, r1);

        /// A wall that bends: a sheet through rows of points, seen from both sides.
        static void Sheet(MeshKit.Builder b, int n, int k, System.Func<float, float, Vector3> at)
        {
            for (int i = 0; i < n; i++)
                for (int j = 0; j < k; j++)
                {
                    Vector3 p = at(i / (float)n, j / (float)k), q = at((i + 1f) / n, j / (float)k), r = at(i / (float)n, (j + 1f) / k), s = at((i + 1f) / n, (j + 1f) / k);
                    b.Tri(p, q, r); b.Tri(r, q, s); b.Tri(p, r, q); b.Tri(r, s, q);
                }
        }

        public static Transform Hut(int shape, Transform parent, Color colour)
        {
            var root = new GameObject(TribeLibrary.Huts[shape].ToLowerInvariant()).transform;
            root.SetParent(parent, false);
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("stranger hut " + shape + " " + name, build), CellAssets.part, c);
            if (shape == 0)
            {
                // A round basket upside down: ribs, painted rings and a porch.
                Piece("basket", Straw, b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(2.15f, 2.5f, 2.15f)), 16, 10));
                Piece("ribs", Island.Bark, b =>
                {
                    for (int i = 0; i < 8; i++)
                        for (int k = 0; k < 6; k++)
                        {
                            Vector3 P(int j) { float t = j * 15f * Mathf.Deg2Rad, a = (i + 0.5f) * Mathf.PI / 4f; return new Vector3(Mathf.Cos(a) * Mathf.Cos(t) * 2.2f, Mathf.Sin(t) * 2.56f, Mathf.Sin(a) * Mathf.Cos(t) * 2.2f); }
                            Stick(b, P(k), P(k + 1), 0.075f, 0.075f);
                        }
                });
                Piece("rings", colour, b =>
                {
                    MeshKit.Cone(b, Up(0f, 0.85f, 0f), 16, 2.08f, 0.24f, 2.03f);
                    MeshKit.Cone(b, Up(0f, 1.65f, 0f), 16, 1.68f, 0.2f, 1.56f);
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 2.72f, 0f), Vector3.zero, Vector3.one * 0.3f), 9, 6);
                });
                Piece("porch", Reed, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0f, 1.85f), Vector3.zero, new Vector3(0.95f, 1.45f, 0.7f)), 12, 8));
                Piece("door", Dark, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0f, 2.2f), Vector3.zero, new Vector3(0.65f, 1.12f, 0.42f)), 12, 8));
            }
            else if (shape == 1)
            {
                // Hides over bent ribs, like a great horn that curls over to the front, with spines down its back.
                Vector3 Mid(float t) => new Vector3(0f, Mathf.Sin(t * 1.9f) * 3.5f, -0.25f - Mathf.Sin(t * Mathf.PI) * 0.75f + t * t * 2.3f);
                float Wide(float t) => 2.05f * Mathf.Pow(1f - t, 0.8f) + 0.03f;
                void Ring(MeshKit.Builder b, float t0, float t1, float more)
                {
                    Vector3 p = Mid(t0), q = Mid(t1);
                    var turn = Quaternion.LookRotation(Mid(t0 + 0.02f) - Mid(t0 - 0.02f));
                    MeshKit.Cone(b, Matrix4x4.TRS(p, turn, Vector3.one), 12, Wide(t0) + more, (q - p).magnitude * 1.08f, Wide(t1) + more);
                }
                Piece("hides", Hide, b => { for (int i = -3; i < 11; i++) Ring(b, i / 11f, (i + 1) / 11f, 0f); });
                Piece("bands", colour, b => { foreach (float t in new[] { 0.2f, 0.42f, 0.62f, 0.8f }) Ring(b, t, t + 0.055f, 0.06f); });
                Piece("spines", Island.Bark, b =>
                {
                    for (int i = 1; i < 9; i++)
                    {
                        float t = i / 10f;
                        var along = (Mid(t + 0.02f) - Mid(t - 0.02f)).normalized;
                        var back = Vector3.Cross(along, Vector3.right).normalized;
                        if (back.z > 0f) back = -back;
                        Vector3 p = Mid(t) + back * Wide(t) * 0.92f;
                        Stick(b, p, p + (back + Vector3.up * 0.3f).normalized * (0.95f - t * 0.5f), 0.09f, 0.01f);
                    }
                });
                Piece("door", Dark, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.3f, 1.62f), new Vector3(-24f, 0f, 0f), new Vector3(0.72f, 1.15f, 0.42f)), 12, 8));
            }
            else if (shape == 2)
            {
                // Long and heavy: a round roof of bark right down to the ground, with big ribs and a horned door.
                Vector3 Arch(float t, float z, float r) => new Vector3(-Mathf.Cos(t * Mathf.PI) * 1.55f * r, Mathf.Sin(t * Mathf.PI) * 2.1f * r, z);
                Piece("roof", Plank, b => Sheet(b, 12, 1, (t, k) => Arch(t, Mathf.Lerp(-2.1f, 2.1f, k), 1f)));
                Piece("ends", Straw, b => { foreach (float z in new[] { -2f, 2f }) MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, z), Vector3.zero, new Vector3(1.5f, 2.04f, 1f)), 20, 1f, 0.06f, 1f); });
                Piece("ribs", Island.Bark, b =>
                {
                    for (int i = 0; i < 5; i++)
                        for (int k = 0; k < 10; k++) Stick(b, Arch(k / 10f, -2.1f + i * 1.05f, 1.03f), Arch((k + 1) / 10f, -2.1f + i * 1.05f, 1.03f), 0.11f, 0.11f);
                });
                Piece("ridge", colour, b =>
                {
                    MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 2.2f, -2.2f), Vector3.zero, Vector3.one), 7, 0.17f, 4.4f, 0.17f);
                    foreach (float x in new[] { -1f, 1f }) { Stick(b, new Vector3(x * 0.1f, 2.2f, 2.15f), new Vector3(x * 0.75f, 2.75f, 2.2f), 0.14f, 0.1f); Stick(b, new Vector3(x * 0.75f, 2.75f, 2.2f), new Vector3(x * 0.7f, 3.35f, 2.2f), 0.1f, 0.02f); }
                });
                Piece("door", Dark, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0f, 2.05f), Vector3.zero, new Vector3(0.62f, 1.25f, 0.12f)), 12, 8));
            }
            else
            {
                // A little round house high up on legs, with a ladder, a tall reed roof and hanging shells.
                Piece("legs", Island.Bark, b =>
                {
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Stick(b, new Vector3(Mathf.Cos(a) * 1.85f, -0.4f, Mathf.Sin(a) * 1.85f), new Vector3(Mathf.Cos(a) * 1.35f, 1.6f, Mathf.Sin(a) * 1.35f), 0.12f, 0.1f); }
                    foreach (float x in new[] { -0.32f, 0.32f }) Stick(b, new Vector3(x, -0.1f, 2.3f), new Vector3(x, 1.75f, 1.55f), 0.06f, 0.06f);
                    for (int i = 0; i < 5; i++) { float t = (i + 0.5f) / 5f; Stick(b, new Vector3(-0.32f, Mathf.Lerp(-0.1f, 1.75f, t), Mathf.Lerp(2.3f, 1.55f, t)), new Vector3(0.32f, Mathf.Lerp(-0.1f, 1.75f, t), Mathf.Lerp(2.3f, 1.55f, t)), 0.05f, 0.05f); }
                });
                Piece("floor", Plank, b => MeshKit.Cone(b, Up(0f, 1.55f, 0f), 12, 1.8f, 0.18f, 1.8f));
                Piece("wall", Hide, b => MeshKit.Cone(b, Up(0f, 1.7f, 0f), 12, 1.3f, 1.2f, 1.4f));
                Piece("roof", Reed, b => { MeshKit.Cone(b, Up(0f, 2.75f, 0f), 12, 2f, 1.1f, 0.85f); MeshKit.Cone(b, Up(0f, 3.5f, 0f), 12, 1.1f, 1.7f, 0.04f); });
                Piece("trim", colour, b =>
                {
                    MeshKit.Cone(b, Up(0f, 2.66f, 0f), 12, 2.04f, 0.16f, 2.02f);
                    for (int i = 0; i < 12; i++) { float a = (i + 0.5f) * Mathf.PI / 6f; MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 1.96f, 2.42f, Mathf.Sin(a) * 1.96f), Vector3.zero, new Vector3(0.1f, 0.16f, 0.1f)), 6, 4); }
                });
                Piece("door", Dark, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 2.15f, 1.3f), Vector3.zero, new Vector3(0.42f, 0.52f, 0.14f)), 10, 7));
            }
            return root;
        }

        /// How high its deck is above the water, and the places on it: the chief in front, everyone round the mast.
        public const float Deck = 0.36f;
        public static readonly Vector3[] Places =
        {
            new Vector3(0f, Deck, 2.5f), new Vector3(-1.6f, Deck, 1.3f), new Vector3(1.6f, Deck, 1.3f), new Vector3(-1.6f, Deck, -0.5f), new Vector3(1.6f, Deck, -0.5f), new Vector3(0f, Deck, 0.6f),
            new Vector3(-1.3f, Deck, -2.3f), new Vector3(1.3f, Deck, -2.3f),
        };

        /// Tied logs with a leaf-shaped sail in the tribe's colour. It sails along z.
        public static Transform Raft(Transform parent, Color colour)
        {
            var root = new GameObject("raft").transform;
            root.SetParent(parent, false);
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("raft " + name, build), CellAssets.part, c);
            Piece("foam", new Color(0.86f, 0.96f, 0.98f), b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, -0.08f, -0.1f), Vector3.zero, new Vector3(3.5f, 0.05f, 4.3f)), 22, 4, 0.05f, 4));
            Piece("logs", Plank, b =>
            {
                for (int i = -4; i <= 4; i++)
                {
                    float l = 7.4f - Mathf.Abs(i) * 0.42f;
                    MeshKit.Cone(b, MeshKit.TRS(new Vector3(i * 0.62f, 0.02f, -l * 0.48f), Vector3.zero, Vector3.one), 8, 0.33f, l, 0.3f);
                }
            });
            Piece("ties", Straw, b => { foreach (float z in new[] { -2.4f, 0f, 2.2f }) MeshKit.Cone(b, MeshKit.TRS(new Vector3(-2.75f, 0.3f, z), new Vector3(0f, 90f, 0f), Vector3.one), 6, 0.11f, 5.5f, 0.11f); });
            Piece("mast", Island.Bark, b =>
            {
                Stick(b, new Vector3(0f, 0f, -1.2f), new Vector3(0f, 6.4f, -1.2f), 0.14f, 0.07f);
                Stick(b, new Vector3(0.9f, 0.7f, -2.6f), new Vector3(1.6f, -0.5f, -4.5f), 0.07f, 0.07f);
                Stick(b, new Vector3(0f, 1.35f, -1.05f), new Vector3(-1.7f, 3.1f, -0.75f), 0.06f, 0.04f);
                Stick(b, new Vector3(0f, 1.35f, -1.05f), new Vector3(1.7f, 3.1f, -0.75f), 0.06f, 0.04f);
            });
            // A big leaf, full of wind.
            Vector3 Leaf(float u, float v, float off) { float w = 2.05f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.8f)), 0.75f), x = u * 2f - 1f; return new Vector3(x * w, 1.35f + v * 4.8f, -1f + (1f - x * x) * 0.85f * Mathf.Sin(Mathf.PI * v) + off); }
            Piece("sail", Hide, b => Sheet(b, 8, 8, (u, v) => Leaf(u, v, 0f)));
            Piece("paint", colour, b =>
            {
                foreach (float off in new[] { 0.03f, -0.03f })
                {
                    Sheet(b, 8, 2, (u, v) => Leaf(u, 0.16f + v * 0.1f, off));
                    Sheet(b, 8, 2, (u, v) => Leaf(u, 0.72f + v * 0.12f, off));
                    // A big round eye that looks where they are going.
                    Sheet(b, 14, 1, (t, k) => { float a = t * Mathf.PI * 2f, r = 0.55f + k * 0.35f; return Leaf(0.5f + Mathf.Cos(a) * r / 3.9f, 0.48f + Mathf.Sin(a) * r / 4.8f, off); });
                    Sheet(b, 10, 1, (t, k) => { float a = t * Mathf.PI * 2f; return Leaf(0.5f + Mathf.Cos(a) * k * 0.28f / 3.9f, 0.48f + Mathf.Sin(a) * k * 0.28f / 4.8f, off); });
                }
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 6.25f, -1.2f), new Vector3(10f, 180f, 0f), new Vector3(0.25f, 1f, 1f)), 4, 0.25f, 1.3f);
            });
            return root;
        }
    }
}

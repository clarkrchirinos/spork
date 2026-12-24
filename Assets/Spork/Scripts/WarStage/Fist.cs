using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// What you see of a punch: a round fist, a flash where it lands, and stars round their head.
    public static class Fist
    {
        public const float Size = 0.105f;

        /// A plain round ball.
        public static Transform Make(Transform parent, Color skin)
        {
            var root = new GameObject("fist").transform;
            root.SetParent(parent, false);
            Village.Piece(root, "skin", MeshKit.Cached("fist ball", m => MeshKit.Sphere(m, MeshKit.TRS(Vector3.zero, Vector3.zero, Vector3.one * Size), 32, 20)), CellAssets.part, skin);
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        /// A jagged flash that faces you, and a ring.
        public static Transform Flash(Transform parent)
        {
            var root = new GameObject("punch flash").transform;
            root.SetParent(parent, false);
            void Star(string name, Color c, float size, float z, int points, float inner, float hole) => Village.Piece(root, name, MeshKit.Cached("punch " + name, m => StrangerHuts.Sheet(m, points * 2, 1, (u, v) =>
            {
                int i = Mathf.RoundToInt(u * points * 2) % (points * 2);
                float a = i * Mathf.PI / points, r = Mathf.Lerp(hole, size * (i % 2 == 0 ? 1f + 0.3f * Mathf.Sin(i * 2.7f) : inner), v);
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            })), CellAssets.glow, c);
            Star("rays", new Color(2.1f, 0.92f, 0.2f), 0.3f, 0.01f, 11, 0.48f, 0.1f);
            Star("heart", new Color(2.4f, 2.1f, 1.4f), 0.21f, -0.01f, 11, 0.55f, 0.09f);
            var ring = new GameObject("ring").transform;
            ring.SetParent(root, false);
            Village.Piece(ring, "ring", MeshKit.Cached("punch ring", m => StrangerHuts.Bent(m, 40, 0.006f, t => new Vector3(Mathf.Cos(t * StrangerHuts.Whole) * 0.3f, Mathf.Sin(t * StrangerHuts.Whole) * 0.3f, 0f))), CellAssets.glow, new Color(1.7f, 1.5f, 1.1f));
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            root.gameObject.SetActive(false);
            return root;
        }

        /// Little stars that go round a dizzy head.
        public static Transform Stars(Transform parent)
        {
            var root = new GameObject("dizzy stars").transform;
            root.SetParent(parent, false);
            for (int i = 0; i < 4; i++)
            {
                var s = new GameObject("star").transform;
                s.SetParent(root, false);
                Village.Piece(s, "star", MeshKit.Cached("dizzy star", m =>
                {
                    foreach (float side in new[] { -1f, 1f })
                        StrangerHuts.Sheet(m, 10, 1, (u, v) =>
                        {
                            int k = Mathf.RoundToInt(u * 10f) % 10;
                            float a = side * k * Mathf.PI / 5f + Mathf.PI / 2f, r = v * (k % 2 == 0 ? 0.13f : 0.058f);
                            return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, side * 0.032f * (1f - v));
                        });
                }), CellAssets.glow, new Color(1.7f, 1.2f, 0.28f));
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            root.gameObject.SetActive(false);
            return root;
        }
    }
}

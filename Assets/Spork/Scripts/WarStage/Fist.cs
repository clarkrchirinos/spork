using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// What you see of a punch: a round fist on a strong arm, and stars round their head.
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

        /// The arm behind it: along -z from the middle of the ball, wound with cloth between two golden rings.
        public static Transform Arm(Transform parent, Color skin, Color cloth)
        {
            var root = new GameObject("punch arm").transform;
            root.SetParent(parent, false);
            float Thick(float z) => Mathf.Lerp(0.052f, 0.074f, Mathf.SmoothStep(0f, 1f, (z - 0.08f) / 0.42f));
            Vector3 On(float a, float z, float more) { float r = Thick(z) + more; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -z); }
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("punch arm " + name, build), CellAssets.part, c);
            Piece("skin", skin, m => StrangerHuts.Tube(m, 30, 30, k => Vector3.back * k * 1.15f, k => Thick(k * 1.15f)));
            Piece("painted band", cloth, m =>
            {
                // (One long strip, wound round and round.)
                const float from = 0.17f, to = 0.33f, turns = 7f;
                StrangerHuts.Tube(m, 190, 9, k => On(k * turns * StrangerHuts.Whole, Mathf.Lerp(from, to, k), 0.0015f), k => 0.0125f * Mathf.Sqrt(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.004f, 0.996f, k)) * 12f)));
            });
            Piece("hoops", new Color(1f, 0.74f, 0.24f), m => { foreach (float z in new[] { 0.148f, 0.352f }) StrangerHuts.Tube(m, 44, 12, k => On(k * StrangerHuts.Whole, z, 0.002f), k => 0.0072f); });
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// What you see of a punch: a clenched fist, a flash where it lands, and stars round their head.
    public static class Fist
    {
        /// Along z it goes forward; about 0.2 wide.
        public static Transform Make(Transform parent, Color skin)
        {
            var root = new GameObject("fist").transform;
            root.SetParent(parent, false);
            void Part(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("fist " + name, build), CellAssets.part, c);
            var dark = Color.Lerp(skin, Color.black, 0.16f);
            Part("skin", skin, m =>
            {
                MeshKit.Sphere(m, MeshKit.TRS(new Vector3(0f, 0f, 0.012f), Vector3.zero, new Vector3(0.094f, 0.062f, 0.082f)), 26, 16);
                // (Thinner to the wrist.)
                StrangerHuts.Tube(m, 12, 20, t => new Vector3(0f, -0.004f, Mathf.Lerp(0f, -0.085f, t)), t => Mathf.Lerp(0.062f, 0.026f, t * t));
            });
            // Four fingers, curled in: over the knuckles, down in front and back under.
            for (int half = 0; half < 2; half++)
            {
                int from = half;
                Part(half == 0 ? "finger skin" : "other finger skin", half == 0 ? skin : Color.Lerp(skin, Color.black, 0.07f), m =>
                {
                    for (int i = from; i < 4; i += 2)
                    {
                        float x = (i - 1.5f) * 0.05f, big = i is 1 or 2 ? 1f : 0.9f;
                        StrangerHuts.Tube(m, 18, 14, t =>
                        {
                            float a = Mathf.Lerp(2.0f, -2.5f, t);
                            return new Vector3(x * (1f - 0.08f * t), 0.004f + Mathf.Sin(a) * 0.056f * big, 0.07f + Mathf.Cos(a) * 0.05f * big);
                        }, t => 0.0285f * big * Mathf.Lerp(1.08f, 0.9f, t));
                    }
                });
            }
            // (Hard pale knuckles, and a ridge from each over the back of the hand.)
            Part("knuckles", Color.Lerp(skin, new Color(1f, 0.95f, 0.82f), 0.72f), m => { for (int i = 0; i < 4; i++) { float big = i is 1 or 2 ? 1f : 0.86f; MeshKit.Sphere(m, MeshKit.TRS(new Vector3((i - 1.5f) * 0.05f, 0.084f * big, 0.072f), new Vector3(-10f, 0f, 0f), new Vector3(0.019f, 0.014f, 0.026f) * big), 16, 10); } });
            Part("ridge skin", Color.Lerp(skin, Color.white, 0.08f), m => { for (int i = 0; i < 4; i++) { float x = (i - 1.5f) * 0.05f; StrangerHuts.Tube(m, 10, 10, t => new Vector3(Mathf.Lerp(x, x * 0.45f, t), Mathf.Lerp(0.062f, 0.033f, t), Mathf.Lerp(0.06f, -0.04f, t)), t => Mathf.Lerp(0.025f, 0.012f, t)); } });
            Part("thumb skin", dark, m => { StrangerHuts.Tube(m, 18, 14, t => Vector3.Lerp(Vector3.Lerp(new Vector3(0.088f, -0.02f, 0.0f), new Vector3(0.092f, -0.062f, 0.075f), t), Vector3.Lerp(new Vector3(0.092f, -0.062f, 0.075f), new Vector3(-0.012f, -0.052f, 0.112f), t), t), t => Mathf.Lerp(0.034f, 0.027f, t)); MeshKit.Sphere(m, MeshKit.TRS(new Vector3(-0.012f, -0.052f, 0.112f), Vector3.zero, Vector3.one * 0.0272f), 14, 9); });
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

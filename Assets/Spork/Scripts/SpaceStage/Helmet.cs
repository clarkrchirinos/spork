using Spork.Cell;
using Spork.Creature;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// A helmet that fits every head: a ball of glass round all that is on it, a collar in your people's color, and a small lamp.
    public static class Helmet
    {
        /// From here on (0 tail, 1 nose) something belongs to the head.
        const float Head = 0.74f;

        public static Transform Put(CreatureBody b, Color colour)
        {
            // How much room the head and all that grows on it takes.
            var back = b.Torso.worldToLocalMatrix;
            var room = new Bounds(b.Surface(0.97f, 0f, out _), Vector3.zero);
            for (float along = 0.82f; along <= 1f; along += 0.06f) for (int a = 0; a < 360; a += 45) room.Encapsulate(b.Surface(along, a, out _));
            foreach (var p in b.design.parts)
            {
                if (p.along < Head) continue;
                var t = b.PartModel(p.uid);
                if (t == null) continue;
                foreach (var f in t.GetComponentsInChildren<MeshFilter>())
                {
                    if (f.sharedMesh == null) continue;
                    var m = back * f.transform.localToWorldMatrix;
                    var o = f.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++) room.Encapsulate(m.MultiplyPoint3x4(o.center + Vector3.Scale(o.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1))));
                }
            }
            // (Long horns stick out of it: there are seals round them.)
            float thick = Mathf.Max(b.Skin.MaxWidth, b.Skin.MaxHeight), r = Mathf.Clamp(room.extents.magnitude * 0.82f, thick * 0.62f, thick * 1.9f);
            Vector3 nose = b.Surface(1f, 0f, out _), neck = (b.Surface(Head, 0f, out _) + b.Surface(Head, 180f, out _)) * 0.5f, way = (nose - neck).normalized;
            var mid = room.center;

            var root = new GameObject("helmet").transform;
            root.SetParent(b.Torso, false);
            root.localPosition = mid;
            root.localRotation = Quaternion.LookRotation(way, Mathf.Abs(way.y) < 0.95f ? Vector3.up : Vector3.back);
            root.localScale = Vector3.one * r;
            Transform Part(string name, Mesh mesh, Material mat)
            {
                var g = new GameObject(name).transform;
                g.SetParent(root, false);
                g.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var x = g.gameObject.AddComponent<MeshRenderer>();
                x.sharedMaterial = mat;
                x.shadowCastingMode = ShadowCastingMode.Off;
                return g;
            }
            Part("glass", MeshKit.CachedMesh("helmet glass", () => { var w = new Works().Of(Craft.Kind.Crystal, Color.white); w.Ball(Vector3.zero, Vector3.one, 40, 26); return w.Build("helmet glass"); }), Sea.Look("SiteGlass"));
            // The collar sits where the neck comes in.
            float at = Mathf.Clamp(-Vector3.Dot(mid - neck, way) / r, -0.92f, -0.45f), wide = Mathf.Sqrt(1f - at * at);
            string key = $"helmet collar {at:0.00} {ColorUtility.ToHtmlStringRGB(colour)}";
            Part("collar", MeshKit.CachedMesh(key, () =>
            {
                var w = new Works();
                void Ring(float z, float far, float fat, Craft.Kind kind, Color c)
                {
                    w.Of(kind, c);
                    w.Skin(10, 44, (v, u) => { float a = u * 2f * Mathf.PI, e = v * 2f * Mathf.PI, d = far + Mathf.Cos(e) * fat; return new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, z + Mathf.Sin(e) * fat * 1.2f); }, u => new Vector3(Mathf.Cos(u * 2f * Mathf.PI) * far, Mathf.Sin(u * 2f * Mathf.PI) * far, z));
                }
                Ring(at, wide, 0.085f, Craft.Kind.Painted, colour);
                Ring(at + 0.1f, Mathf.Sqrt(1f - (at + 0.1f) * (at + 0.1f)), 0.035f, Craft.Kind.Iron, new Color(0.86f, 0.84f, 0.8f));
                w.Of(Craft.Kind.Crystal, new Color(1f, 0.86f, 0.55f), true);
                w.Ball(new Vector3(0f, wide + 0.08f, at + 0.02f), Vector3.one * 0.06f, 10, 7);
                return w.Build("helmet collar");
            }), Sea.Look("Works"));
            return root;
        }
    }
}

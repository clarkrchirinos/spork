using System.Collections.Generic;
using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The model of a gun you built: wood, iron, bone, shell and a glowing stone. It points along z; the grip is near 0.
    public partial class GunBody : MonoBehaviour
    {
        /// The body of each type: from where to where it goes, how thick it is, and how long and thick a plain barrel is.
        public struct Frame { public float back, front, thick, barrel, wide; }
        public static Frame Of(GunType t) => t switch
        {
            GunType.Sniper => new Frame { back = -0.14f, front = 0.3f, thick = 0.031f, barrel = 0.5f, wide = 0.02f },
            GunType.Shotgun => new Frame { back = -0.12f, front = 0.25f, thick = 0.039f, barrel = 0.34f, wide = 0.031f },
            GunType.Fast => new Frame { back = -0.11f, front = 0.23f, thick = 0.035f, barrel = 0.2f, wide = 0.022f },
            _ => new Frame { back = -0.1f, front = 0.17f, thick = 0.031f, barrel = 0.24f, wide = 0.025f },
        };

        /// The middle of the barrel, and the top of the body.
        public const float Axis = 0.075f, Top = 0.108f;
        public GunDesign design;
        public Transform handle, front, muzzle, powder, hammer;
        /// How high the eye looks along it, aiming.
        public float eye;
        public Renderer glow;
        public readonly List<(GunPart part, Transform model)> models = new List<(GunPart, Transform)>();
        Transform all;

        static readonly Color Iron = new Color(0.4f, 0.39f, 0.41f), Bone = new Color(1f, 0.89f, 0.68f), Clay = new Color(0.78f, 0.42f, 0.27f), Gold = new Color(1f, 0.74f, 0.24f), Ember = new Color(2.2f, 0.8f, 0.16f), Shell = new Color(1f, 0.6f, 0.46f),
            Steel = new Color(0.27f, 0.265f, 0.285f), Dark = new Color(0.02f, 0.02f, 0.02f), Old = new Color(0.6f, 0.48f, 0.33f);

        static void Part(Transform parent, string name, Color c, string key, System.Action<MeshKit.Builder> build, Material mat = null, Craft.Kind? of = null)
        {
            var mesh = MeshKit.Cached("gun " + key + " " + name, build);
            if (mat != null) { Village.Piece(parent, name, mesh, mat, c); return; }
            // (Seen from close by: the grain is as fine as the gun is small. The workbench is as big as other things.)
            bool metal = c == Iron || c == Gold || c == Steel || name == "fins";
            Craft.Piece(parent, name, mesh, c, of ?? (metal ? Craft.Kind.Iron : name is "stock" or "wood" or "stick" ? Craft.Kind.Wood : (Craft.Kind?)null), key == "bench" ? 1f : 7f);
        }
        static Transform Group(Transform parent, string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = at; return t; }
        static Vector3 Circle(float t, float r, float y = 0f, float z = 0f) => new Vector3(Mathf.Cos(t * StrangerHuts.Whole) * r, y + Mathf.Sin(t * StrangerHuts.Whole) * r, z);
        // (Close together at both ends, so they are round.)
        static float Round(float t) => 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI);
        static float Ends(float t, float sharp) => Mathf.Sqrt(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.03f, 0.97f, t)) * sharp));
        static void Ball(MeshKit.Builder b, Vector3 at, Vector3 size, int n = 16, float rough = 0f, int seed = 1) => MeshKit.Sphere(b, MeshKit.TRS(at, Vector3.zero, size), n, n / 2 + 1, rough, seed);

        public void Build(GunDesign d)
        {
            design = d;
            if (all != null) { all.gameObject.SetActive(false); CellAssets.Kill(all.gameObject); }
            models.Clear();
            all = Group(transform, "all", Vector3.zero);
            var f = Of(d.type);
            MakeFrame(f);
            handle = Group(all, "handle", new Vector3(0.02f, -0.055f, Along(GunSlot.Grip, f, 0.4f) - 0.02f));
            front = Group(all, "front", new Vector3(-0.022f, 0.02f, Mathf.Min(f.front + 0.02f, 0.235f)));
            powder = Group(all, "powder place", new Vector3(0f, -0.06f, Along(GunSlot.Powder, f, 0.5f)));
            eye = Top + 0.026f;
            float end = f.front;
            foreach (var p in d.parts)
            {
                var def = p.Def;
                if (def == null || def.slot == GunSlot.Muzzle) continue;
                var t = Model(all, def, d);
                Set(p, t, f);
                models.Add((p, t));
                if (def.slot == GunSlot.Barrel) end = f.front + LengthOf(def.id, f) * p.size;
                if (def.slot == GunSlot.Grip) handle.localPosition = new Vector3(0.02f, -0.055f * Mathf.Sqrt(p.size), t.localPosition.z - 0.025f);
                if (def.slot == GunSlot.Powder) powder.position = t.TransformPoint(Vector3.down * 0.115f);
                if (def.slot == GunSlot.Sight) eye = Top + EyeOf(def.id) * p.size;
            }
            var barrel = d.In(GunSlot.Barrel);
            float mid = barrel == null ? Axis : MiddleOf(barrel.id, f, barrel.size), wide = barrel == null ? f.wide : WideOf(barrel.id, f) * Mathf.Sqrt(barrel.size);
            if (d.In(GunSlot.Muzzle) is GunPart m)
            {
                var t = Model(all, m.Def, d);
                t.localPosition = new Vector3(0f, mid, end - 0.012f);
                t.localScale = Vector3.one * (wide / 0.026f * m.size);
                models.Add((m, t));
                end += 0.075f * t.localScale.z;
            }
            muzzle = Group(all, "muzzle", new Vector3(0f, mid, end + 0.02f));
        }

        /// Puts a part where it belongs.
        static void Set(GunPart p, Transform t, Frame f)
        {
            var slot = p.Def.slot;
            float s = p.size;
            t.localScale = Vector3.one * s;
            switch (slot)
            {
                case GunSlot.Barrel:
                    t.localPosition = new Vector3(0f, MiddleOf(p.id, f, s), f.front);
                    t.localScale = new Vector3(Mathf.Sqrt(s), Mathf.Sqrt(s), s);
                    break;
                case GunSlot.Stock: t.localPosition = new Vector3(0f, 0.045f, f.back + 0.015f); break;
                case GunSlot.Grip: t.localPosition = new Vector3(0f, 0.02f, Along(slot, f, p.along)); break;
                case GunSlot.Sight: t.localPosition = new Vector3(0f, Top, Along(slot, f, p.along)); break;
                default:
                    t.localPosition = new Vector3(0f, 0.055f, Along(slot, f, p.along));
                    t.localRotation = Quaternion.Euler(0f, 0f, p.turn);
                    break;
            }
        }

        /// Between which places a kind of part can slide.
        public static (float from, float to) Range(GunSlot slot, Frame f) => slot switch
        {
            GunSlot.Grip => (f.back + 0.03f, f.back + 0.12f),
            GunSlot.Powder => (f.back + 0.18f, f.front - 0.01f),
            GunSlot.Sight => (f.back + 0.04f, f.front - 0.03f),
            GunSlot.Charm => (f.back + 0.02f, f.front + 0.04f),
            GunSlot.Stock => (f.back, f.back),
            _ => (f.front, f.front),
        };
        static float Along(GunSlot slot, Frame f, float along) { var (a, b) = Range(slot, f); return Mathf.Lerp(a, b, along); }

        static float LengthOf(string barrel, Frame f) => f.barrel * (barrel == "long" ? 1.4f : barrel == "short" ? 0.62f : barrel == "wide" ? 0.85f : 0.95f);
        static float WideOf(string barrel, Frame f) => f.wide * (barrel == "wide" ? 1.5f : barrel == "short" ? 1.12f : barrel == "twin" ? 1.25f : 1f);
        /// (Thick ones hang lower, so that one can always see over them.)
        static float MiddleOf(string barrel, Frame f, float size) => Axis - Mathf.Max(0f, WideOf(barrel, f) * Mathf.Sqrt(size) - 0.027f);
        static float EyeOf(string sight) => sight == "teeth" ? 0.03f : sight == "ring" ? 0.044f : sight == "crystal" ? 0.049f : 0.034f;

        void MakeFrame(Frame f)
        {
            string key = design.type.ToString();
            float len = f.front - f.back;
            Part(all, "stock", design.a, key, b => StrangerHuts.Tube(b, 44, 34, t => new Vector3(0f, 0.036f + 0.01f * Mathf.Sin(Round(t) * 3.1f), Mathf.Lerp(f.back, f.front + 0.03f, Round(t))), t => f.thick * Mathf.Lerp(1.1f, 0.85f, Round(t)) * Mathf.Sqrt(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Round(t)) * 3f))));
            // A knob and a ring of metal at the back of the wood, and rings cut into it.
            Part(all, "butt cap", Gold, key, b =>
            {
                Vector3 On(float k, float a, float more) { float r = f.thick * Mathf.Lerp(1.1f, 0.85f, k) * Mathf.Sqrt(Mathf.Clamp01(Mathf.Sin(Mathf.PI * k) * 3f)) + more; return new Vector3(Mathf.Cos(a) * r, 0.036f + 0.01f * Mathf.Sin(k * 3.1f) + Mathf.Sin(a) * r, Mathf.Lerp(f.back, f.front + 0.03f, k)); }
                Ball(b, new Vector3(0f, 0.036f, f.back + 0.001f), new Vector3(0.0125f, 0.0125f, 0.005f), 22);
                StrangerHuts.Tube(b, 40, 12, t => On(0.13f, t * StrangerHuts.Whole, 0f), t => 0.0048f);
                StrangerHuts.Tube(b, 40, 10, t => On(0.165f, t * StrangerHuts.Whole, 0f), t => 0.0026f);
                for (int i = 0; i < 7; i++) Ball(b, On(0.2f + 0.02f * Mathf.Sin(i * 1.7f), -0.35f - i * 0.4f, -0.0005f), Vector3.one * 0.0042f, 10);
            });
            Part(all, "trigger guard", Iron, key, b =>
            {
                float z = f.back + 0.105f;
                StrangerHuts.Tube(b, 26, 10, t => new Vector3(0f, 0.006f - 0.04f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 0.6f), z + 0.062f * Round(t)), t => 0.0038f);
                StrangerHuts.Tube(b, 10, 10, t => new Vector3(0f, 0.004f - 0.026f * t, z + 0.028f + 0.009f * Mathf.Sin(t * 2.6f)), t => 0.0042f - 0.0012f * t);
            });
            Part(all, "body", Iron, key, b =>
            {
                StrangerHuts.Tube(b, 40, 36, t => new Vector3(0f, Axis, Mathf.Lerp(f.back + 0.045f, f.front + 0.012f, Round(t))), t => f.thick * Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Round(t)) * 7f), 0.42f));
                // The plug at the back, with its knob.
                StrangerHuts.Tube(b, 14, 20, t => new Vector3(0f, Axis, f.back + 0.05f - 0.024f * t), t => t < 0.45f ? f.thick * 0.55f : f.thick * (0.34f + 0.16f * Mathf.Sin((t - 0.45f) / 0.55f * Mathf.PI)) * Mathf.Sqrt(Mathf.Clamp01((1.02f - t) * 6f)));
                Ball(b, new Vector3(0f, Axis, f.back + 0.0275f), new Vector3(0.0085f, 0.0085f, 0.004f), 18);
                foreach (float k in new[] { 0.16f, 0.84f }) StrangerHuts.Tube(b, 36, 10, t => new Vector3(Mathf.Cos(t * StrangerHuts.Whole) * f.thick, Axis + Mathf.Sin(t * StrangerHuts.Whole) * f.thick, Mathf.Lerp(f.back + 0.045f, f.front + 0.012f, k)), t => 0.0034f);
            });
            Part(all, "bands", design.b, key, b =>
            {
                foreach (float k in new[] { 0.5f, 0.93f })
                    for (int i = 0; i < 3; i++)
                    {
                        // (Leather straps, each lying a little over the one before.)
                        float z = f.back + len * k + (i - 1) * 0.0125f, more = i == 1 ? 0.0012f : 0f;
                        Strap(b, 44, a => new Vector3(Mathf.Cos(a * StrangerHuts.Whole) * (f.thick + 0.004f + more), 0.057f + Mathf.Sin(a * StrangerHuts.Whole) * (f.thick + 0.019f + more), z + 0.002f * Mathf.Sin(a * StrangerHuts.Whole + i)), a => new Vector3(Mathf.Cos(a * StrangerHuts.Whole), Mathf.Sin(a * StrangerHuts.Whole), 0f), 0.0072f, 0.0028f);
                    }
            });
            // Each type can be told by its back: a rail, studs, or fins.
            if (design.type == GunType.Sniper) Part(all, "teeth", Bone, key, b => StrangerHuts.Bent(b, 12, 0.0065f, t => new Vector3(0f, Top - 0.002f, Mathf.Lerp(f.back + 0.07f, f.front - 0.02f, t))));
            if (design.type == GunType.Shotgun) Part(all, "studs", Gold, key, b => { for (int i = 0; i < 4; i++) foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(s * f.thick * 0.93f, Axis + 0.01f, f.back + 0.09f + i * 0.045f), Vector3.one * 0.008f, 8); });
            if (design.type == GunType.Fast) Part(all, "fins", Iron * 1.35f, key, b => { for (int i = 0; i < 6; i++) MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, Axis, f.front - 0.075f + i * 0.017f), Vector3.zero, Vector3.one), 18, f.thick * 1.12f, 0.006f, f.thick * 1.12f); });
            // The glowing stones, which light the powder.
            var stone = Group(all, "ember", new Vector3(0f, 0.07f, f.back + 0.13f));
            float x = f.thick * 0.97f;
            Part(stone, "ember stone", Ember, key, b => { foreach (float s in new[] { -1f, 1f }) Ball(b, Vector3.right * s * x, new Vector3(0.01f, 0.016f, 0.02f), 12); }, CellAssets.glow);
            glow = stone.GetComponentInChildren<Renderer>();
            Part(stone, "setting", Gold, key, b => { foreach (float s in new[] { -1f, 1f }) StrangerHuts.Bent(b, 18, 0.0055f, t => new Vector3(s * x, Mathf.Sin(t * StrangerHuts.Whole) * 0.02f, Mathf.Cos(t * StrangerHuts.Whole) * 0.025f)); });
            hammer = Group(all, "hammer", new Vector3(f.thick + 0.004f, 0.066f, f.back + 0.07f));
            Part(hammer, "rock", new Color(0.55f, 0.52f, 0.58f), "", b =>
            {
                StrangerHuts.Tube(b, 12, 14, t => new Vector3(0f, 0.034f * t, -0.018f * t * t), t => Mathf.Lerp(0.0085f, 0.0065f, t));
                Ball(b, new Vector3(0f, 0.001f, 0f), new Vector3(0.008f, 0.012f, 0.012f), 16);
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.038f, -0.01f), Vector3.zero, new Vector3(0.012f, 0.0115f, 0.019f)), 18, 12, 0.035f, 3);
            });
        }

        /// One part on its own, round its own place.
        public static Transform Model(Transform parent, GunPartDef def, GunDesign d)
        {
            var t = Group(parent, def.id, Vector3.zero);
            var f = Of(d.type);
            if (def.slot == GunSlot.Barrel) Barrel(t, def.id, f, d);
            else if (def.slot == GunSlot.Grip) Grip(t, def.id, d);
            else if (def.slot == GunSlot.Powder) Powder(t, def.id, d);
            else if (def.slot == GunSlot.Stock) Stock(t, def.id, d);
            else if (def.slot == GunSlot.Sight) Sight(t, def.id, d);
            else if (def.slot == GunSlot.Muzzle) Muzzle(t, def.id, d);
            else Charm(t, def.id, d);
            return t;
        }

        /// A workbench: a thick board on four legs, with a jar, a hammer and shavings. (0.82 high, 1.7 long.)
        public static Transform Bench(Transform parent, Color colour)
        {
            var t = Group(parent, "workbench", Vector3.zero);
            Part(t, "legs", StrangerHuts.Log, "bench", b =>
            {
                foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) StrangerHuts.Stick(b, new Vector3(x * 0.34f, -0.3f, z * 0.74f), new Vector3(x * 0.27f, 0.76f, z * 0.66f), 0.07f, 0.055f);
                foreach (float z in new[] { -1f, 1f }) StrangerHuts.Stick(b, new Vector3(-0.31f, 0.3f, z * 0.7f), new Vector3(0.31f, 0.3f, z * 0.7f), 0.035f, 0.035f);
            });
            Part(t, "planks", StrangerHuts.Plank, "bench", b =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var xf = MeshKit.TRS(new Vector3(-0.3f + i * 0.2f, 0.78f, -0.85f + 0.02f * (i % 2)), Vector3.zero, new Vector3(1f, 0.38f, 1f));
                    MeshKit.Cone(b, xf, 8, 0.105f, 1.7f, 0.105f);
                }
            });
            Part(t, "cloth", colour, "bench", b => StrangerHuts.Sheet(b, 12, 10, (u, v) =>
            {
                float x = Mathf.Lerp(-0.5f, 0.5f, u), over = Mathf.Max(0f, Mathf.Abs(x) - 0.39f);
                return new Vector3(Mathf.Clamp(x, -0.415f, 0.415f), 0.825f - over * 1.7f, Mathf.Lerp(-0.3f, 0.3f, v) + 0.015f * Mathf.Sin(u * 9f));
            }));
            Part(t, "jars", Clay, "bench", b => { Ball(b, new Vector3(-0.22f, 0.92f, 0.62f), new Vector3(0.09f, 0.1f, 0.09f), 16); MeshKit.Cone(b, StrangerHuts.Up(-0.22f, 1f, 0.62f), 14, 0.045f, 0.05f, 0.065f); });
            Part(t, "hammer handle", StrangerHuts.Pole, "bench", b => StrangerHuts.Stick(b, new Vector3(0.1f, 0.85f, 0.48f), new Vector3(-0.12f, 0.85f, 0.4f), 0.016f, 0.014f));
            Part(t, "hammer head", new Color(0.55f, 0.55f, 0.6f), "bench", b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(-0.13f, 0.86f, 0.4f), new Vector3(0f, 20f, 0f), new Vector3(0.04f, 0.045f, 0.075f)), 10, 6, 0.1f, 2));
            return t;
        }
    }
}

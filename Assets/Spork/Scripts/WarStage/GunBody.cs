using System.Collections.Generic;
using Spork.Cell;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The model of a gun you built: wood, iron, bone, shell and a glowing stone. It points along z; the grip is near 0.
    public class GunBody : MonoBehaviour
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

        static readonly Color Iron = new Color(0.4f, 0.39f, 0.41f), Bone = new Color(0.96f, 0.9f, 0.77f), Clay = new Color(0.78f, 0.42f, 0.27f), Gold = new Color(1f, 0.74f, 0.24f), Ember = new Color(2.2f, 0.8f, 0.16f), Shell = new Color(1f, 0.78f, 0.7f);

        static void Part(Transform parent, string name, Color c, string key, System.Action<MeshKit.Builder> build, Material mat = null)
        {
            var mesh = MeshKit.Cached("gun " + key + " " + name, build);
            if (mat != null) { Village.Piece(parent, name, mesh, mat, c); return; }
            // (Seen from close by: the grain is as fine as the gun is small. The workbench is as big as other things.)
            bool metal = c == Iron || c == Gold || name == "fins";
            Craft.Piece(parent, name, mesh, c, metal ? Craft.Kind.Iron : name is "stock" or "wood" or "stick" ? Craft.Kind.Wood : null, key == "bench" ? 1f : 7f);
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
                    for (int i = 0; i < 3; i++) StrangerHuts.Bent(b, 22, 0.008f, t => new Vector3(Mathf.Cos(t * StrangerHuts.Whole) * (f.thick + 0.006f), 0.057f + Mathf.Sin(t * StrangerHuts.Whole) * (f.thick + 0.02f), f.back + len * k + (i - 1) * 0.013f));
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

        static void Barrel(Transform t, string id, Frame f, GunDesign d)
        {
            float l = LengthOf(id, f), r = WideOf(id, f);
            string key = id + d.type;
            void Hole(params float[] x) => Part(t, "hole", new Color(0.02f, 0.02f, 0.02f), key, b => { foreach (float at in x) Ball(b, new Vector3(at, 0f, l + 0.001f), new Vector3(r, r, 0.005f) * (x.Length > 1 ? 0.42f : 0.72f)); }, CellAssets.glow);
            void Wraps(float r0, params float[] at) => Part(t, "band", d.b, key, b => { foreach (float z in at) for (int i = 0; i < 3; i++) StrangerHuts.Bent(b, 20, 0.0055f, k => Circle(k, r0, 0f, l * z + i * 0.009f)); });
            switch (id)
            {
                case "long":
                    Part(t, "barrel", Iron, key, b => StrangerHuts.Tube(b, 30, 28, k => Vector3.forward * Mathf.Lerp(-0.02f, l, k), k => r * (Mathf.Lerp(1.05f, 0.85f, k) + (k > 0.94f ? 0.25f : 0f))));
                    Wraps(r + 0.003f, 0.3f, 0.6f);
                    Hole(0f);
                    break;
                case "wide":
                    Part(t, "barrel", Iron, key, b => StrangerHuts.Tube(b, 24, 28, k => Vector3.forward * Mathf.Lerp(-0.02f, l, k), k => r * (0.78f + 0.22f * k * k + (k > 0.93f ? 0.08f : 0f))));
                    Part(t, "hoops", Gold, key, b => { foreach (float z in new[] { 0.2f, 0.62f }) StrangerHuts.Bent(b, 22, 0.006f, k => Circle(k, r * (0.8f + 0.22f * z * z), 0f, l * z)); });
                    Hole(0f);
                    break;
                case "twin":
                    Part(t, "barrel", Iron, key, b => { foreach (float s in new[] { -1f, 1f }) StrangerHuts.Tube(b, 20, 22, k => new Vector3(s * r * 0.62f, 0f, Mathf.Lerp(-0.02f, l, k)), k => r * (k > 0.93f ? 0.68f : 0.58f)); });
                    Wraps(r * 1.28f, 0.45f);
                    Hole(-r * 0.62f, r * 0.62f);
                    break;
                default:
                    Part(t, "barrel", Iron, key, b => StrangerHuts.Tube(b, 24, 28, k => Vector3.forward * Mathf.Lerp(-0.02f, l, k), k => r * (0.95f + 0.4f * Mathf.Pow(k, 7f))));
                    Hole(0f);
                    break;
            }
        }

        static void Grip(Transform t, string id, GunDesign d)
        {
            Vector3 Down(float k, float len = 0.15f) => new Vector3(0f, -len * k, -0.055f * k * k);
            switch (id)
            {
                case "bone":
                    Part(t, "bone", Bone, id, b =>
                    {
                        StrangerHuts.Tube(b, 16, 12, k => Down(k), k => 0.021f + 0.006f * Mathf.Abs(k - 0.5f));
                        foreach (float s in new[] { -1f, 1f }) Ball(b, Down(1f) + new Vector3(0f, 0f, s * 0.016f), Vector3.one * 0.024f, 12);
                    });
                    break;
                case "shell":
                    Part(t, "shell", Shell, id, b => { for (int i = 0; i < 6; i++) Ball(b, Down(0.05f + i * 0.175f), new Vector3(0.029f, 0.02f, 0.031f) * (1f - 0.075f * i), 14); });
                    break;
                case "wrapped":
                    Part(t, "wood", d.a * 0.8f, id, b => { StrangerHuts.Tube(b, 14, 12, k => Down(k), k => 0.022f); Ball(b, Down(1.02f), new Vector3(0.028f, 0.014f, 0.03f), 12); });
                    Part(t, "band", d.b, id, b => { for (int i = 0; i < 8; i++) { float y = 0.12f + i * 0.1f; StrangerHuts.Bent(b, 16, 0.0085f, k => Down(y) + new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * 0.022f, 0.004f * Mathf.Sin(k * StrangerHuts.Whole), Mathf.Sin(k * StrangerHuts.Whole) * 0.022f)); } });
                    break;
                default:
                    Part(t, "stick", d.a * 1.2f, id, b =>
                    {
                        StrangerHuts.Tube(b, 16, 10, k => Down(k) + Vector3.forward * 0.005f * Mathf.Sin(k * 7f), k => 0.021f - 0.004f * k);
                        StrangerHuts.Stick(b, Down(0.75f), Down(0.7f) + new Vector3(0f, -0.022f, -0.035f), 0.009f, 0.006f);
                    });
                    break;
            }
        }

        // (Round the gun's middle line, hanging below.)
        static void Powder(Transform t, string id, GunDesign d)
        {
            const float y = -0.085f;
            switch (id)
            {
                case "jar":
                    Part(t, "jars", Clay, id, b =>
                    {
                        Ball(b, new Vector3(0f, y - 0.012f, 0f), new Vector3(0.042f, 0.046f, 0.042f), 18);
                        MeshKit.Cone(b, StrangerHuts.Up(0f, y + 0.02f, 0f), 16, 0.021f, 0.045f, 0.026f);
                    });
                    Part(t, "band", d.b, id, b => { for (int i = 0; i < 2; i++) StrangerHuts.Bent(b, 22, 0.0045f, k => StrangerHuts.Round(k * StrangerHuts.Whole, 0.0425f - i * 0.002f, y - 0.008f + i * 0.012f)); });
                    break;
                case "drum":
                    Part(t, "shell", Shell, id, b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(-0.026f, y - 0.008f, 0f), new Vector3(0f, 90f, 0f), Vector3.one), 26, 0.058f, 0.052f, 0.058f));
                    Part(t, "swirl", Clay, id, b => { foreach (float s in new[] { -1f, 1f }) StrangerHuts.Bent(b, 44, 0.0045f, k => { float a = k * 14f, r = 0.056f * (1f - 0.86f * k); return new Vector3(s * 0.027f, y - 0.008f + Mathf.Sin(a) * r, Mathf.Cos(a) * r); }); });
                    break;
                case "ember":
                    Part(t, "ember stone", new Color(2f, 0.62f, 0.12f), id, b => MeshKit.Crystal(b, MeshKit.TRS(new Vector3(0f, y - 0.01f, 0f), Vector3.zero, new Vector3(0.03f, 0.056f, 0.03f))), CellAssets.glow);
                    Part(t, "claws", Gold, id, b => { for (int i = 0; i < 4; i++) { var turn = Quaternion.Euler(0f, 45f + i * 90f, 0f); StrangerHuts.Bent(b, 10, 0.0055f, k => turn * new Vector3(0f, y + 0.05f - 0.06f * k, 0.012f + 0.022f * Mathf.Sin(k * 2.6f))); } });
                    break;
                default:
                    Part(t, "hide", new Color(0.72f, 0.52f, 0.36f), id, b =>
                    {
                        Ball(b, new Vector3(0f, y - 0.01f, 0f), new Vector3(0.034f, 0.045f, 0.044f), 18, 0.05f, 4);
                        MeshKit.Cone(b, StrangerHuts.Up(0f, y + 0.022f, 0f), 14, 0.014f, 0.036f, 0.026f);
                    });
                    Part(t, "band", d.b, id, b => StrangerHuts.Bent(b, 18, 0.006f, k => StrangerHuts.Round(k * StrangerHuts.Whole, 0.017f, y + 0.03f)));
                    break;
            }
        }

        static void Stock(Transform t, string id, GunDesign d)
        {
            switch (id)
            {
                case "hoop":
                    Part(t, "frame", d.a, id, b => StrangerHuts.Bent(b, 34, 0.011f, k => { float a = k * StrangerHuts.Whole; return new Vector3(0f, -0.03f + Mathf.Sin(a) * 0.042f * (1f - 0.35f * Mathf.Cos(a)), -0.092f + Mathf.Cos(a) * 0.092f); }));
                    Part(t, "band", d.b, id, b => { for (int i = 0; i < 4; i++) StrangerHuts.Bent(b, 14, 0.006f, k => new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * 0.014f, -0.045f + i * 0.011f, -0.182f + Mathf.Sin(k * StrangerHuts.Whole) * 0.014f)); });
                    break;
                case "cushion":
                    Part(t, "wood", d.a, id, b => StrangerHuts.Tube(b, 14, 12, k => new Vector3(0f, -0.02f * k, -0.13f * k), k => 0.023f));
                    Part(t, "cloth", d.b, id, b => Ball(b, new Vector3(0f, -0.03f, -0.148f), new Vector3(0.036f, 0.056f, 0.04f), 20));
                    Part(t, "cord", Bone, id, b => StrangerHuts.Bent(b, 26, 0.005f, k => new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * 0.037f, -0.03f + Mathf.Sin(k * StrangerHuts.Whole) * 0.057f, -0.148f)));
                    break;
                case "horn":
                    Part(t, "horns", new Color(0.86f, 0.78f, 0.66f), id, b => StrangerHuts.Tube(b, 24, 14, k => new Vector3(0f, 0.005f - 0.1f * k * k, -0.17f * Mathf.Sin(k * 1.5f)), k => 0.028f * (1f - 0.8f * k)));
                    Part(t, "hoops", Gold, id, b => { foreach (float k0 in new[] { 0.22f, 0.4f }) StrangerHuts.Bent(b, 18, 0.0045f, k => new Vector3(Mathf.Cos(k * StrangerHuts.Whole), Mathf.Sin(k * StrangerHuts.Whole), 0f) * (0.03f * (1f - 0.8f * k0)) + new Vector3(0f, 0.005f - 0.1f * k0 * k0, -0.17f * Mathf.Sin(k0 * 1.5f))); });
                    break;
                default:
                    Part(t, "planks", d.a * 1.1f, id, b =>
                    {
                        // A board that gets higher to the back.
                        for (int i = 0; i < 12; i++)
                        {
                            Vector3 P(float k, float up, float side) => new Vector3(side * 0.017f, (up > 0f ? 0.012f : Mathf.Lerp(-0.02f, -0.095f, Mathf.SmoothStep(0f, 1f, k))), -0.185f * k);
                            float k0 = i / 12f, k1 = (i + 1) / 12f;
                            var mid = (P(k0, 1f, 0f) + P(k1, -1f, 0f)) * 0.5f;
                            foreach (float s in new[] { -1f, 1f }) { b.TriOut(P(k0, 1f, s), P(k1, 1f, s), P(k0, -1f, s), mid); b.TriOut(P(k1, 1f, s), P(k1, -1f, s), P(k0, -1f, s), mid); }
                            foreach (float u in new[] { -1f, 1f }) { b.TriOut(P(k0, u, -1f), P(k1, u, -1f), P(k0, u, 1f), mid); b.TriOut(P(k1, u, -1f), P(k1, u, 1f), P(k0, u, 1f), mid); }
                            if (i == 11) { b.TriOut(P(1f, 1f, -1f), P(1f, 1f, 1f), P(1f, -1f, -1f), mid); b.TriOut(P(1f, 1f, 1f), P(1f, -1f, 1f), P(1f, -1f, -1f), mid); }
                        }
                    });
                    break;
            }
        }

        // (Standing on the body's top. One looks between the teeth and the stalks, and through the rings.)
        static void Sight(Transform t, string id, GunDesign d)
        {
            float mid = EyeOf(id);
            switch (id)
            {
                case "ring":
                    Part(t, "hoops", Gold, id, b => { StrangerHuts.Bent(b, 26, 0.0045f, k => Circle(k, 0.026f, mid)); StrangerHuts.Stick(b, Vector3.down * 0.012f, Vector3.up * (mid - 0.026f), 0.007f, 0.005f); });
                    Part(t, "ember stone", Ember * 0.8f, id, b => Ball(b, new Vector3(0f, mid - 0.022f, 0f), Vector3.one * 0.0042f, 8), CellAssets.glow);
                    break;
                case "crystal":
                    Part(t, "crystals", new Color(0.55f, 0.85f, 1f), id, b =>
                    {
                        for (int i = 0; i < 9; i++) { float a = i / 9f; MeshKit.Crystal(b, Matrix4x4.TRS(Circle(a, 0.034f, mid), Quaternion.Euler(0f, 0f, a * 360f - 90f), new Vector3(0.0085f, 0.013f, 0.0085f))); }
                    });
                    Part(t, "hoops", Iron, id, b =>
                    {
                        foreach (float z in new[] { -0.02f, 0.02f }) StrangerHuts.Bent(b, 28, 0.0042f, k => Circle(k, 0.031f, mid, z));
                        foreach (float z in new[] { -0.02f, 0.02f }) StrangerHuts.Stick(b, new Vector3(0f, -0.012f, z), new Vector3(0f, mid - 0.031f, z), 0.007f, 0.006f);
                    });
                    Part(t, "ember stone", new Color(0.4f, 1.6f, 2f), id, b => Ball(b, new Vector3(0f, mid - 0.027f, 0.02f), Vector3.one * 0.004f, 8), CellAssets.glow);
                    break;
                case "stalks":
                    Part(t, "stalks", d.b, id, b => { foreach (float s in new[] { -1f, 1f }) StrangerHuts.Bent(b, 10, 0.0065f, k => new Vector3(s * (0.008f + 0.022f * Mathf.Sin(k * 1.6f)), -0.012f + 0.045f * k, 0f)); });
                    Part(t, "eyes", Color.white, id, b => { foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(s * 0.031f, 0.038f, 0f), Vector3.one * 0.0145f, 14); });
                    Part(t, "pupils", new Color(0.03f, 0.03f, 0.05f), id, b => { foreach (float s in new[] { -1f, 1f }) Ball(b, new Vector3(s * 0.031f, 0.038f, 0.0085f), Vector3.one * 0.0082f, 12); });
                    break;
                default:
                    Part(t, "teeth", Bone, id, b =>
                    {
                        foreach (float s in new[] { -1f, 1f }) MeshKit.Cone(b, MeshKit.TRS(new Vector3(s * 0.017f, -0.01f, 0f), new Vector3(-90f, s * 8f, 0f), Vector3.one), 10, 0.009f, 0.044f, 0.003f);
                        MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, -0.01f, 0.035f), new Vector3(-90f, 0f, 0f), Vector3.one), 8, 0.006f, 0.034f, 0.002f);
                    });
                    break;
            }
        }

        // (Made for a barrel 0.026 thick.)
        static void Muzzle(Transform t, string id, GunDesign d)
        {
            switch (id)
            {
                case "moss":
                    Part(t, "moss", new Color(0.36f, 0.52f, 0.24f), id, b => { for (int i = 0; i < 9; i++) { float a = i * 40f * Mathf.Deg2Rad; for (int k = 0; k < 2; k++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a + k) * 0.027f, Mathf.Sin(a + k) * 0.027f, 0.018f + k * 0.03f), Vector3.zero, new Vector3(0.016f, 0.016f, 0.022f)), 9, 6, 0.22f, i + k * 9); } });
                    Part(t, "band", d.b, id, b => StrangerHuts.Bent(b, 20, 0.0055f, k => Circle(k, 0.04f, 0f, 0.032f)));
                    break;
                case "trumpet":
                    Part(t, "horn", Gold, id, b => StrangerHuts.Tube(b, 24, 20, k => Vector3.forward * Mathf.Lerp(-0.01f, 0.085f, k), k => 0.028f + 0.02f * k * k * k));
                    Part(t, "hole", new Color(0.02f, 0.02f, 0.02f), id, b => Ball(b, new Vector3(0f, 0f, 0.085f), new Vector3(0.041f, 0.041f, 0.004f), 20), CellAssets.glow);
                    break;
                case "crown":
                    Part(t, "hoops", Iron, id, b => { foreach (float z in new[] { 0.006f, 0.03f }) StrangerHuts.Bent(b, 22, 0.008f, k => Circle(k, 0.029f, 0f, z)); });
                    Part(t, "teeth", Bone, id, b => { for (int i = 0; i < 7; i++) { float a = (i + 0.5f) / 7f; MeshKit.Cone(b, Matrix4x4.TRS(Circle(a, 0.031f, 0f, 0.025f), Quaternion.LookRotation(Vector3.forward + Circle(a, 0.16f)), Vector3.one), 8, 0.0085f, 0.058f, 0.0015f); } });
                    break;
                default:
                    Part(t, "stones", new Color(0.6f, 0.58f, 0.64f), id, b => { for (int r = 0; r < 3; r++) StrangerHuts.Bent(b, 22, 0.0105f, k => Circle(k, 0.029f, 0f, 0.008f + r * 0.022f)); });
                    break;
            }
        }

        // (On the left, the side you see while carrying it.)
        static void Charm(Transform t, string id, GunDesign d)
        {
            const float x = -0.043f;
            Part(t, "cord", Bone, id == "flower" ? "short" : "", b => StrangerHuts.Bent(b, 8, 0.0032f, k => new Vector3(x - 0.004f * Mathf.Sin(k * 3f), 0.012f - 0.045f * k, 0f)));
            switch (id)
            {
                case "tooth":
                    Part(t, "teeth", Bone, id, b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(x, -0.028f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.75f, 1f, 1f)), 10, 0.014f, 0.055f, 0.0015f));
                    Part(t, "hoops", Gold, id, b => StrangerHuts.Bent(b, 14, 0.004f, k => StrangerHuts.Round(k * StrangerHuts.Whole, 0.0125f, -0.031f) + Vector3.right * x));
                    break;
                case "bell":
                    Part(t, "horn", Gold, id, b => StrangerHuts.Tube(b, 16, 16, k => new Vector3(x, -0.03f - 0.04f * k, 0f), k => 0.009f + 0.014f * k * k + 0.007f * Mathf.Sin(k * 3f)));
                    Part(t, "rock", Iron, id, b => Ball(b, new Vector3(x, -0.073f, 0f), Vector3.one * 0.008f, 10));
                    break;
                case "flower":
                    Part(t, "petals", d.b, id, b => { for (int i = 0; i < 6; i++) { float a = i * 60f * Mathf.Deg2Rad; Ball(b, new Vector3(x, -0.035f + Mathf.Sin(a) * 0.017f, Mathf.Cos(a) * 0.017f), new Vector3(0.006f, 0.0125f, 0.0125f), 10); } });
                    Part(t, "seeds", Gold, id, b => Ball(b, new Vector3(x - 0.004f, -0.035f, 0f), new Vector3(0.007f, 0.0105f, 0.0105f), 10));
                    break;
                default:
                    for (int n = 0; n < 3; n++)
                    {
                        int i = n;
                        Part(t, "feather", i == 1 ? Bone : d.b, id + i, b =>
                        {
                            var turn = Quaternion.Euler((i - 1) * 24f, 0f, 0f);
                            StrangerHuts.Sheet(b, 8, 4, (u, v) => new Vector3(x, -0.03f, 0f) + turn * new Vector3(-0.004f * Mathf.Abs(v - 0.5f), -0.075f * u, (v - 0.5f) * 0.03f * Mathf.Sin(Mathf.Lerp(0.25f, 3f, u))));
                        });
                    }
                    break;
            }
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

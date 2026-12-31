using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.WarStage
{
    /// What makes the camps and towns look lived in: strings of little flags, lanterns, barrels, crates, a gun rack, logs to sit
    /// on, pointed stakes; the cloth round your arms; and the war stage's stronger light.
    public static class Trimmings
    {
        public const float LanternHigh = 2.75f;
        static readonly Color Dark = new Color(0.36f, 0.24f, 0.19f), Iron = new Color(0.34f, 0.35f, 0.42f), Cream = new Color(0.97f, 0.9f, 0.76f);

        static Transform New(Transform parent, string name, Vector3 at, float turn)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
            return t;
        }

        /// A rope with little flags from one point to another, hanging a little.
        public static void Bunting(Transform parent, Vector3 a, Vector3 b, Color colour)
        {
            float far = (b - a).magnitude;
            int n = Mathf.Clamp(Mathf.RoundToInt(far / 0.62f), 3, 30);
            var t = new GameObject("bunting").transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(a, Quaternion.LookRotation(b - a));
            t.localScale = new Vector3(1f, 1f, far / (n * 0.62f));
            float length = n * 0.62f, sag = length * 0.07f;
            Vector3 On(float k) => new Vector3(0f, -4f * sag * k * (1f - k), k * length);
            Camps.Part(t, $"bunting {n} cord", StrangerHuts.Thatch, m => StrangerHuts.Tube(m, n * 2, 5, On, k => 0.014f));
            for (int odd = 0; odd < 2; odd++)
            {
                int o = odd;
                Camps.Part(t, $"bunting {n} {o} cloth", o == 0 ? colour : Cream, m =>
                {
                    for (int i = o; i < n; i += 2)
                    {
                        Vector3 p = On((i + 0.14f) / n), q = On((i + 0.86f) / n);
                        float lean = 0.05f * Mathf.Sin(i * 2.3f);
                        StrangerHuts.Sheet(m, 2, 3, (u, v) => Vector3.Lerp(Vector3.Lerp(p, q, u), (p + q) * 0.5f, v * 0.96f) + new Vector3(lean * v + 0.03f * Mathf.Sin(v * 4f + i), -0.4f * v, 0f));
                    }
                });
            }
        }

        /// A post with a lantern that hangs from its arm. Gives the place its light is at.
        public static Vector3 Lantern(Transform parent, Vector3 at, float turn, Color colour)
        {
            var t = New(parent, "lantern", at, turn);
            Camps.Part(t, "lantern post", Dark, m =>
            {
                StrangerHuts.Tube(m, 10, 9, k => new Vector3(0.05f * Mathf.Sin(k * 5f), -0.4f + (LanternHigh + 0.45f) * k, 0f), k => Mathf.Lerp(0.105f, 0.065f, k));
                StrangerHuts.Tube(m, 8, 8, k => new Vector3(0f, LanternHigh - 0.16f + 0.16f * Mathf.Sin(k * 2.4f), 0.62f * k), k => Mathf.Lerp(0.055f, 0.035f, k));
            });
            Camps.Part(t, "lantern painted band", colour, m => { foreach (float y in new[] { 1.5f, 1.72f }) StrangerHuts.Stick(m, new Vector3(0.045f, y, 0f), new Vector3(0.045f, y + 0.11f, 0f), 0.108f, 0.108f); });
            Camps.Part(t, "lantern cord", StrangerHuts.Thatch, m => StrangerHuts.Stick(m, new Vector3(0f, LanternHigh - 0.05f, 0.56f), new Vector3(0f, LanternHigh - 0.36f, 0.56f), 0.012f, 0.012f));
            Camps.Part(t, "lantern frame", Dark, m =>
            {
                MeshKit.Cone(m, MeshKit.TRS(new Vector3(0f, LanternHigh - 0.46f, 0.56f), new Vector3(-90f, 0f, 0f), Vector3.one), 10, 0.19f, 0.14f, 0.03f);
                MeshKit.Cone(m, MeshKit.TRS(new Vector3(0f, LanternHigh - 0.82f, 0.56f), new Vector3(-90f, 0f, 0f), Vector3.one), 10, 0.13f, 0.05f, 0.15f);
                for (int i = 0; i < 5; i++) { var o = StrangerHuts.Round(i * 1.2566f, 0.142f, 0f); StrangerHuts.Stick(m, new Vector3(o.x, LanternHigh - 0.8f, 0.56f + o.z), new Vector3(o.x, LanternHigh - 0.44f, 0.56f + o.z), 0.014f, 0.014f); }
            });
            Village.Piece(t, "lantern light", MeshKit.Cached("lantern light", m => MeshKit.Sphere(m, MeshKit.TRS(new Vector3(0f, LanternHigh - 0.62f, 0.56f), Vector3.zero, new Vector3(0.115f, 0.15f, 0.115f)), 14, 10)), CellAssets.glow, new Color(1.9f, 0.95f, 0.34f));
            return t.TransformPoint(0f, LanternHigh - 0.62f, 0.56f);
        }

        /// Barrels with iron rings, one of them on its side.
        public static void Barrels(Transform parent, Vector3 at, float turn, Color colour)
        {
            var t = New(parent, "barrels", at, turn);
            var places = new[] { (new Vector3(-0.42f, 0.5f, 0f), Quaternion.Euler(-90f, 0f, 0f)), (new Vector3(0.44f, 0.5f, 0.12f), Quaternion.Euler(-90f, 30f, 0f)), (new Vector3(0.1f, 0.38f, -0.82f), Quaternion.Euler(0f, 74f, 0f)) };
            Camps.Part(t, "barrel planks", new Color(0.56f, 0.37f, 0.25f), m => { foreach (var (p, q) in places) StrangerHuts.Tube(m, 10, 16, k => p + q * new Vector3(0f, 0f, (k - 0.5f) * 1f), k => 0.3f + 0.09f * Mathf.Sin(k * Mathf.PI)); });
            Camps.Part(t, "barrel floor", new Color(0.42f, 0.28f, 0.2f), m => { foreach (var (p, q) in places) foreach (float e in new[] { -0.49f, 0.44f }) MeshKit.Cone(m, Matrix4x4.TRS(p + q * new Vector3(0f, 0f, e), q, Vector3.one), 16, 0.29f, 0.05f, 0.29f); });
            Camps.Part(t, "barrel ring iron", Iron, m => { foreach (var (p, q) in places) foreach (float z in new[] { -0.4f, -0.17f, 0.17f, 0.4f }) { float r = 0.305f + 0.09f * Mathf.Cos(z * Mathf.PI); StrangerHuts.Tube(m, 24, 6, k => p + q * new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * r, Mathf.Sin(k * StrangerHuts.Whole) * r, z), k => 0.024f); } });
            Camps.Part(t, "barrel painted band", colour, m => { foreach (var (p, q) in places) StrangerHuts.Tube(m, 2, 18, k => p + q * new Vector3(0f, 0f, (k - 0.5f) * 0.12f), k => 0.398f); });
        }

        static void Plank(MeshKit.Builder m, Vector3 a, Vector3 b, Vector3 wide, Vector3 thick)
        {
            // (A board: rounded a little, so the light catches its edges.)
            var way = b - a;
            MeshKit.Cone(m, Matrix4x4.TRS(a, Quaternion.LookRotation(way, thick), new Vector3(wide.magnitude, thick.magnitude, 1f)) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 45f)), 4, 0.7071f, way.magnitude, 0.7071f);
        }

        /// Two crates of boards, one on the other, with a cloth over them.
        public static void Crates(Transform parent, Vector3 at, float turn, Color colour)
        {
            var t = New(parent, "crates", at, turn);
            var boxes = new[] { (new Vector3(0f, 0.4f, 0f), 0.4f, 0f), (new Vector3(0.05f, 1.05f, 0.03f), 0.27f, 24f), (new Vector3(0.82f, 0.3f, 0.2f), 0.3f, -14f) };
            Camps.Part(t, "crate boards", new Color(0.66f, 0.47f, 0.31f), m =>
            {
                foreach (var (p, h, a) in boxes)
                    for (int side = 0; side < 5; side++)
                    {
                        var q = Quaternion.Euler(0f, a, 0f) * (side < 4 ? Quaternion.Euler(0f, side * 90f, 0f) : Quaternion.Euler(-90f, 0f, 0f));
                        for (int i = 0; i < 4; i++)
                        {
                            float y = (i - 1.5f) * h * 0.5f;
                            Plank(m, p + q * new Vector3(-h, y, h * 0.96f), p + q * new Vector3(h, y, h * 0.96f), q * Vector3.up * h * 0.46f, q * Vector3.forward * h * 0.08f);
                        }
                    }
            });
            Camps.Part(t, "crate frame", Dark, m =>
            {
                foreach (var (p, h, a) in boxes)
                    for (int i = 0; i < 4; i++)
                    {
                        var q = Quaternion.Euler(0f, a + i * 90f, 0f);
                        Plank(m, p + q * new Vector3(h, -h, h), p + q * new Vector3(h, h * 1.04f, h), q * Vector3.right * h * 0.24f, q * Vector3.forward * h * 0.24f);
                        Plank(m, p + q * new Vector3(-h, h, h), p + q * new Vector3(h, h, h), Vector3.up * h * 0.2f, q * Vector3.forward * h * 0.24f);
                    }
            });
            Camps.Part(t, "crate cloth", colour, m => StrangerHuts.Sheet(m, 10, 10, (u, v) =>
            {
                float x = (u - 0.5f) * 0.74f, z = (v - 0.5f) * 0.94f, over = Mathf.Max(0f, Mathf.Abs(z) - 0.285f);
                return new Vector3(0.05f, 1.35f, 0.03f) + Quaternion.Euler(0f, 24f, 0f) * new Vector3(x * 0.72f, -over * 1.5f + 0.012f * Mathf.Sin(u * 14f) * (over > 0f ? 1f : 0.2f), Mathf.Sign(z) * Mathf.Min(Mathf.Abs(z), 0.3f + over * 0.12f));
            }));
        }

        /// A rack with guns leaning in it.
        public static void Rack(Transform parent, Vector3 at, float turn, Color colour)
        {
            var t = New(parent, "gun rack", at, turn);
            Camps.Part(t, "rack posts", Dark, m =>
            {
                foreach (float s in new[] { -0.85f, 0.85f }) { StrangerHuts.Stick(m, new Vector3(s, -0.3f, -0.2f), new Vector3(s, 1.45f, 0f), 0.06f, 0.05f); StrangerHuts.Stick(m, new Vector3(s, -0.3f, 0.45f), new Vector3(s, 0.9f, -0.05f), 0.045f, 0.04f); }
                StrangerHuts.Stick(m, new Vector3(-1f, 1.2f, -0.03f), new Vector3(1f, 1.2f, -0.03f), 0.045f, 0.045f);
                StrangerHuts.Stick(m, new Vector3(-0.95f, 0.22f, 0.24f), new Vector3(0.95f, 0.22f, 0.24f), 0.05f, 0.05f);
            });
            Camps.Part(t, "rack gun stick", new Color(0.6f, 0.38f, 0.24f), m => { for (int i = 0; i < 4; i++) { float x = -0.57f + i * 0.38f; StrangerHuts.Tube(m, 6, 8, k => new Vector3(x, 0.24f + 0.5f * k, 0.27f - 0.13f * k), k => Mathf.Lerp(0.085f, 0.05f, k)); } });
            Camps.Part(t, "rack gun iron", Iron, m => { for (int i = 0; i < 4; i++) { float x = -0.57f + i * 0.38f, high = 1.35f + 0.16f * (i % 2); StrangerHuts.Stick(m, new Vector3(x, 0.72f, 0.145f), new Vector3(x, high, -0.02f), 0.042f, 0.034f); StrangerHuts.Stick(m, new Vector3(x, high - 0.05f, -0.01f), new Vector3(x, high + 0.05f, -0.04f), 0.052f, 0.06f); } });
            Camps.Part(t, "rack painted band", colour, m => { for (int i = 0; i < 4; i++) { float x = -0.57f + i * 0.38f; StrangerHuts.Stick(m, new Vector3(x, 0.8f, 0.125f), new Vector3(x, 0.88f, 0.103f), 0.052f, 0.052f); } });
        }

        /// A log to sit on, with a hide over it.
        public static void Seat(Transform parent, Vector3 at, float turn, Color colour)
        {
            var t = New(parent, "seat", at, turn);
            Camps.Part(t, "seat log", new Color(0.45f, 0.3f, 0.24f), m => StrangerHuts.Tube(m, 8, 14, k => new Vector3((k - 0.5f) * 1.7f, 0.24f + 0.02f * Mathf.Sin(k * 9f), 0f), k => 0.25f + 0.015f * Mathf.Sin(k * 7f)));
            Camps.Part(t, "seat cut ends", new Color(0.87f, 0.7f, 0.48f), m => { foreach (float s in new[] { -1f, 1f }) MeshKit.Cone(m, MeshKit.TRS(new Vector3(s * 0.845f, 0.24f, 0f), new Vector3(0f, s * 90f, 0f), Vector3.one), 14, 0.235f, 0.02f, 0.225f); });
            Camps.Part(t, "seat cloth", colour, m => StrangerHuts.Sheet(m, 6, 12, (u, v) => { float a = Mathf.Lerp(-1.9f, 1.9f, v); return new Vector3((u - 0.5f) * 0.75f, 0.24f + Mathf.Cos(a) * 0.285f, Mathf.Sin(a) * 0.29f); }));
        }

        /// Pointed stakes that lean outwards, in the ground together. (Its z looks outwards.)
        public static void Stakes(Transform parent, Vector3 at, float turn, Color colour)
        {
            var t = New(parent, "stakes", at, turn);
            Camps.Part(t, "stakes logs", new Color(0.5f, 0.34f, 0.26f), m => { for (int i = 0; i < 5; i++) { float x = (i - 2) * 0.42f, l = 1.45f + 0.22f * (i * 7 % 3); StrangerHuts.Stick(m, new Vector3(x, -0.35f, -0.35f), new Vector3(x * 1.08f, l * 0.8f, l * 0.42f), 0.1f, 0.085f); } });
            Camps.Part(t, "stakes cut ends", new Color(0.9f, 0.74f, 0.52f), m => { for (int i = 0; i < 5; i++) { float x = (i - 2) * 0.42f, l = 1.45f + 0.22f * (i * 7 % 3); Vector3 a = new Vector3(x, -0.35f, -0.35f), b = new Vector3(x * 1.08f, l * 0.8f, l * 0.42f); MeshKit.Cone(m, Matrix4x4.TRS(b, Quaternion.LookRotation(b - a), Vector3.one), 6, 0.085f, 0.3f); } });
            Camps.Part(t, "stakes rope", StrangerHuts.Thatch, m => { foreach (float y in new[] { 0.42f, 0.5f }) StrangerHuts.Bent(m, 20, 0.03f, k => new Vector3((k - 0.5f) * 2f, y + 0.03f * Mathf.Sin(k * 25f), 0.02f + 0.12f * Mathf.Cos(k * 29f))); });
            Camps.Part(t, "stakes cloth", colour, m => StrangerHuts.Sheet(m, 3, 5, (u, v) => new Vector3(0.36f + u * 0.24f, 0.56f - v * 0.5f, 0.2f + 0.05f * Mathf.Sin(v * 5f) + 0.02f)));
        }

        /// Everything of this for one camp or town, in the places that are free. Gives where the lanterns shine.
        public static void Dress(Camps camps, Camp c, Plot plot, float out_, int lanterns, bool guns, bool stakes = true)
        {
            var g = camps.game;
            Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
            float To(Vector3 p) => Quaternion.LookRotation(Flat(c.at - p) + Vector3.forward * 1e-4f).eulerAngles.y;
            foreach (float a in new[] { 95f, 265f })
                if (plot.Room(a, 2.75f, 0.75f) is Vector3 p) { float y = To(p); Seat(c.root, p, y, c.colour); foreach (float s in new[] { -0.5f, 0f, 0.5f }) camps.Block(p + Quaternion.Euler(0f, y, 0f) * Vector3.right * s, 0.3f, 0.45f); }
            var tops = new List<Vector3>();
            for (int i = 0; i < lanterns; i++)
                if (plot.Room(180f / lanterns + i * 360f / lanterns, out_ * 0.82f, 0.35f, 2.4f) is Vector3 p)
                {
                    camps.lamps.Add(Lantern(c.root, p, To(p), c.colour));
                    camps.Block(p, 0.14f, LanternHigh);
                    tops.Add(p + Vector3.up * (LanternHigh - 0.02f));
                }
            // (High enough to walk under.)
            foreach (var p in tops) Bunting(c.root, c.flagAt + Vector3.up * 4.1f, p, c.colour);
            if (plot.Room(118f, out_ * 0.8f, 0.95f) is Vector3 b) { Barrels(c.root, b, To(b), c.colour); camps.Block(b, 0.85f, 1f); }
            if (plot.Room(-112f, out_ * 0.8f, 0.95f) is Vector3 k) { Crates(c.root, k, To(k), c.colour); camps.Block(k, 0.62f, 1.3f); }
            if (guns && plot.Room(-42f, out_ * 0.68f, 0.95f) is Vector3 r) { float y = To(r); Rack(c.root, r, y, c.colour); foreach (float s in new[] { -0.6f, 0f, 0.6f }) camps.Block(r + Quaternion.Euler(0f, y, 0f) * Vector3.right * s, 0.35f, 1.3f); }
            if (stakes) foreach (float a in new[] { 62f, -78f, 150f, 214f })
                if (plot.Room(a, out_ * 1.28f, 1.1f, 3f) is Vector3 s) { float y = To(s) + 180f; Stakes(c.root, s, y, c.colour); foreach (float x in new[] { -0.7f, 0f, 0.7f }) camps.Block(s + Quaternion.Euler(0f, y, 0f) * Vector3.right * x, 0.4f, 1.1f); }
        }

        /// Strips of cloth and a painted band round the lower half of a limb, whatever its shape.
        public static void Wrap(Transform shin, Color colour)
        {
            var f = shin.GetComponentInChildren<MeshFilter>();
            if (f == null || f.sharedMesh == null) return;
            var mesh = f.sharedMesh;
            var to = shin.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var v = mesh.vertices;
            float z0 = float.MaxValue, z1 = float.MinValue;
            for (int i = 0; i < v.Length; i++) { v[i] = to.MultiplyPoint3x4(v[i]); z0 = Mathf.Min(z0, v[i].z); z1 = Mathf.Max(z1, v[i].z); }
            if (z1 - z0 < 1e-4f) return;
            // How thick the limb is along its length.
            const int steps = 24;
            var thick = new float[steps + 1];
            foreach (var p in v) { float k = (p.z - z0) / (z1 - z0) * steps, r = new Vector2(p.x, p.y).magnitude; foreach (int i in new[] { Mathf.FloorToInt(k), Mathf.CeilToInt(k) }) thick[i] = Mathf.Max(thick[i], r); }
            for (int i = 1; i <= steps; i++) if (thick[i] == 0f) thick[i] = thick[i - 1];
            for (int i = steps - 1; i >= 0; i--) if (thick[i] == 0f) thick[i] = thick[i + 1];
            float Thick(float k) { k = Mathf.Clamp01(k) * steps; int i = Mathf.Min(steps - 1, (int)k); return Mathf.Lerp(thick[i], thick[i + 1], k - i); }
            void Sleeve(string name, Color c, float from, float till, System.Func<float, float> more)
            {
                var b = new MeshKit.Builder();
                StrangerHuts.Tube(b, 36, 22, k => new Vector3(0f, 0f, Mathf.Lerp(z0, z1, Mathf.Lerp(from, till, k))), k => Thick(Mathf.Lerp(from, till, k)) * more(k));
                var m = b.Build("wrap");
                m.hideFlags = HideFlags.DontSave;
                Craft.Piece(shin, name, m, c);
            }
            // Turn over turn, a little thicker at each edge.
            Sleeve("cloth", Cream, 0.4f, 0.86f, k => 1.05f + 0.07f * Mathf.Repeat(k * 6f, 1f));
            Sleeve("painted band", colour, 0.3f, 0.41f, k => 1.13f + 0.04f * Mathf.Sin(k * Mathf.PI));
        }

        // ---------- The light ----------

        /// Warmer light, cooler shadows and stronger colours than in the stages seen from further off.
        public static void Grade(GameObject on)
        {
            if (on.GetComponent<Volume>() != null) return;
            var volume = on.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 8f;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.hideFlags = HideFlags.DontSave;
            var c = p.Add<ColorAdjustments>(false);
            c.postExposure.Override(0.17f);
            c.contrast.Override(16f);
            c.saturation.Override(11f);
            var w = p.Add<WhiteBalance>(false);
            w.temperature.Override(9f);
            var s = p.Add<SplitToning>(false);
            s.shadows.Override(new Color(0.42f, 0.44f, 0.62f));
            s.highlights.Override(new Color(0.6f, 0.53f, 0.43f));
            s.balance.Override(-8f);
            var v = p.Add<Vignette>(false);
            v.intensity.Override(0.24f);
            v.smoothness.Override(0.55f);
            v.color.Override(new Color(0.08f, 0.04f, 0.14f));
            volume.sharedProfile = p;
        }
    }
}

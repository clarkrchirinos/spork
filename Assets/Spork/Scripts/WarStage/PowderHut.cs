using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The hut in which the black powder is discovered: your own kind of hut from outside, with windows, and a room for the
    /// inside. (The room is a little bigger than the hut and stands somewhere else, so that there is space to look at it.)
    public static class PowderHut
    {
        static readonly int SootId = Shader.PropertyToID("_Soot"), ColorId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock block;

        /// Blackens everything of this (0 clean, 1 black), but for the eyes.
        public static void Soot(Transform root, float much)
        {
            block ??= new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "ball") continue;
                r.GetPropertyBlock(block);
                block.SetFloat(SootId, much);
                r.SetPropertyBlock(block);
            }
        }

        /// How black it is now (for the checks).
        public static float SootOf(Renderer r)
        {
            block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.GetFloat(SootId);
        }

        /// The colour it was painted in.
        public static bool Painted(Renderer r, out Color c)
        {
            c = default;
            if (!r.HasPropertyBlock()) return false;
            block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            if (!block.HasColor(ColorId)) return false;
            c = block.GetColor(ColorId);
            return true;
        }

        public static void Paint(Renderer r, Color c)
        {
            block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }

        static Transform Part(Transform root, string name, Color c, System.Action<MeshKit.Builder> build, Material mat = null)
        {
            Village.Piece(root, name, MeshKit.Cached("powder hut " + root.name + " " + name, build), mat != null ? mat : CellAssets.part, c);
            return root.GetChild(root.childCount - 1);
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static readonly Color Rim = new Color(0.36f, 0.23f, 0.15f), Gold = new Color(1f, 0.74f, 0.24f), Clay = new Color(0.76f, 0.42f, 0.28f);

        // ---------- From outside ----------

        /// A way out of the hut for the explosion: where, which way it looks, and how big it is.
        public struct Opening { public Vector3 at, out_; public float size; public Renderer dark; }

        public class Outside
        {
            public Transform root;
            public readonly List<Opening> openings = new List<Opening>();
            /// What hops when it goes off: the layers of the roof.
            public readonly List<Transform> roof = new List<Transform>();
            /// The cloths of the two flags beside it.
            public readonly List<Transform> flags = new List<Transform>();
        }

        /// The home hut with windows and a flag on each side. Its door looks along z.
        public static Outside MakeOutside(Transform parent, Color colour)
        {
            var o = new Outside { root = Group(parent, "powder hut") };
            StrangerHuts.HomeHut(o.root, colour);
            StrangerHuts.Jars(o.root);
            var aside = Vector3.left * StrangerHuts.HomeAside;
            foreach (Transform t in o.root) if (t.name == "roof" || t.name == "dark reeds" || t.name == "dyed" || t.name == "hem") o.roof.Add(t);
            var door = o.root.Find("door").GetComponent<Renderer>();
            o.openings.Add(new Opening { at = aside + new Vector3(0f, 0.85f, 1.95f), out_ = Vector3.forward, size = 1f, dark = door });
            // The windows sit between the logs (there are 14 of those). None on the side of the shed at the back.
            int n = 0;
            foreach (int gap in new[] { -2, 2, 4 })
            {
                float a = StrangerHuts.Front + gap * StrangerHuts.Whole / 14f;
                const float half = 0.158f, low = 0.72f, high = 1.36f, r = 1.97f;
                var w = Group(o.root, "window " + n++);
                w.localPosition = aside;
                Vector3 At(float side, float y, float off = 0f) => StrangerHuts.Round(a + side * half, r + off, y);
                var pane = Part(w, "pane", HutLife.DoorDay, b => StrangerHuts.Sheet(b, 4, 1, (u, v) => At(u * 2f - 1f, Mathf.Lerp(low, high, v))), CellAssets.glow);
                Part(w, "frame", Rim, b =>
                {
                    foreach (float y in new[] { low, high }) StrangerHuts.Stick(b, At(-1.25f, y, 0.05f), At(1.25f, y, 0.05f), 0.06f, 0.06f);
                    foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(b, At(s, low - 0.05f, 0.04f), At(s, high + 0.05f, 0.04f), 0.055f, 0.055f);
                });
                // A cloth rolled up over it, in the tribe's colour.
                Part(w, "cloth", colour, b => StrangerHuts.Stick(b, At(-1.1f, high - 0.06f, 0.09f), At(1.1f, high - 0.06f, 0.09f), 0.075f, 0.075f));
                o.openings.Add(new Opening { at = aside + At(0f, (low + high) * 0.5f, 0.1f), out_ = StrangerHuts.Round(a, 1f, 0f), size = 0.62f, dark = pane.GetComponent<Renderer>() });
            }
            foreach (float side in new[] { -1f, 1f })
            {
                var pole = Group(o.root, "flag pole");
                pole.localPosition = new Vector3(side * 3.3f + (side > 0f ? 0.5f : -0.4f), 0f, 1.7f);
                Part(pole, "pole", Rim, b => StrangerHuts.Stick(b, Vector3.down * 0.4f, Vector3.up * 3.3f, 0.075f, 0.05f));
                Part(pole, "gold", Gold, b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.up * 3.34f, Vector3.zero, Vector3.one * 0.1f), 10, 7));
                var flag = Group(pole, "flag");
                flag.localPosition = Vector3.up * 3.15f;
                // (A long cloth that hangs from the pole and waves along x.)
                Part(flag, "cloth", colour, b => StrangerHuts.Sheet(b, 8, 4, (u, v) => new Vector3(u * 1.35f, -v * Mathf.Lerp(0.95f, 0.55f, u) - 0.05f * u, 0.12f * Mathf.Sin(u * 5f + v))));
                o.flags.Add(flag);
            }
            return o;
        }

        // ---------- Inside ----------

        public const float Wide = 2.8f, WallTop = 2.25f, RoofTop = 4.35f;
        const float WindowTurn = 35f, WindowHalf = 10f, WindowLow = 0.95f, WindowHigh = 1.62f, DoorHalf = 14f, DoorHigh = 1.95f;

        public class Room
        {
            public Transform root, table, heap, lantern, bulb, rays;
            public Renderer embers, lamp;
            public readonly Transform[] rocks = new Transform[2];
            /// Things that are thrown over by the blast.
            public readonly List<Transform> loose = new List<Transform>();
        }

        /// The room: its door is at z, two windows at the back. The chief works at a low table in the middle.
        public static Room MakeRoom(Transform parent, Color colour)
        {
            var room = new Room { root = Group(parent, "room") };
            var root = room.root;
            Vector3 Round(float degrees, float r, float y) => StrangerHuts.Round(degrees * Mathf.Deg2Rad, r, y);
            bool Window(float d) => Mathf.Abs(Mathf.DeltaAngle(d, -90f + WindowTurn)) < WindowHalf || Mathf.Abs(Mathf.DeltaAngle(d, -90f - WindowTurn)) < WindowHalf;
            bool Door(float d) => Mathf.Abs(Mathf.DeltaAngle(d, 90f)) < DoorHalf;

            Part(root, "wall", StrangerHuts.Hide, b =>
            {
                void Panel(float from, float low, float high) => StrangerHuts.Sheet(b, 1, 3, (u, v) => Round(from + u, Wide, Mathf.Lerp(low, high, v)));
                for (int d = 0; d < 360; d++)
                {
                    if (Door(d + 0.5f)) Panel(d, DoorHigh, WallTop);
                    else if (Window(d + 0.5f)) { Panel(d, 0f, WindowLow); Panel(d, WindowHigh, WallTop); }
                    else Panel(d, 0f, WallTop);
                }
            });
            Part(root, "logs", StrangerHuts.Log, b =>
            {
                for (int i = 0; i < 24; i++) if (!Window(i * 15f) && !Door(i * 15f)) StrangerHuts.Stick(b, Round(i * 15f, Wide - 0.06f, 0f), Round(i * 15f, Wide - 0.06f, WallTop), 0.1f, 0.085f);
                StrangerHuts.Bent(b, 40, 0.1f, t => Round(t * 360f, Wide - 0.07f, WallTop));
                // The poles that hold up the roof, and a ring where they meet.
                for (int i = 0; i < 12; i++) StrangerHuts.Stick(b, Round(i * 30f + 15f, Wide, WallTop - 0.02f), Round(i * 30f + 15f, 0.25f, RoofTop - 0.12f), 0.075f, 0.05f);
                StrangerHuts.Bent(b, 30, 0.06f, t => Round(t * 360f, 1.45f, Mathf.Lerp(WallTop, RoofTop, 0.5f) - 0.06f));
            });
            Part(root, "frame", Rim, b =>
            {
                foreach (float mid in new[] { -90f - WindowTurn, -90f + WindowTurn })
                {
                    foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(b, Round(mid + s * WindowHalf, Wide - 0.05f, 0f), Round(mid + s * WindowHalf, Wide - 0.05f, WallTop), 0.085f, 0.08f);
                    foreach (float y in new[] { WindowLow, WindowHigh }) StrangerHuts.Stick(b, Round(mid - WindowHalf * 1.15f, Wide - 0.07f, y), Round(mid + WindowHalf * 1.15f, Wide - 0.07f, y), 0.075f, 0.075f);
                }
                foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(b, Round(90f + s * DoorHalf, Wide, 0f), Round(90f + s * DoorHalf, Wide, WallTop), 0.12f, 0.1f);
                StrangerHuts.Stick(b, Round(90f - DoorHalf * 1.1f, Wide, DoorHigh), Round(90f + DoorHalf * 1.1f, Wide, DoorHigh), 0.1f, 0.1f);
            });
            Vector3 Roof(float u, float t, float in_) => Round(u * 360f, Mathf.Lerp(Wide + 0.35f, 0.1f, t) - in_, Mathf.Lerp(WallTop - 0.12f, RoofTop, t) - in_ * 0.4f);
            Part(root, "roof", StrangerHuts.Thatch, b => StrangerHuts.Sheet(b, 48, 6, (u, t) => Roof(u, t, 0f)));
            Part(root, "dyed", colour, b => StrangerHuts.Sheet(b, 48, 2, (u, t) => Roof(u, Mathf.Lerp(0.2f, 0.42f, t), 0.05f)));
            Part(root, "earth", new Color(0.58f, 0.42f, 0.31f), b => MeshKit.Cone(b, StrangerHuts.Up(0f, -0.1f, 0f), 40, Wide + 0.6f, 0.1f, Wide + 0.6f));
            // A round mat, woven in the tribe's colour.
            Vector3 Flat(float u, float r, float y) => Round(u * 360f, r, y);
            Part(root, "weave", StrangerHuts.Tan, b => StrangerHuts.Sheet(b, 40, 1, (u, v) => Flat(u, Mathf.Lerp(0.02f, 1.62f, v), 0.012f)));
            Part(root, "band", colour, b => { foreach (var (from, to) in new[] { (0.72f, 0.95f), (1.32f, 1.5f) }) StrangerHuts.Sheet(b, 40, 1, (u, v) => Flat(u, Mathf.Lerp(from, to, v), 0.02f)); });

            // On the wall between the windows: a cloth with a golden swirl.
            Part(root, "panels", colour, b => StrangerHuts.Sheet(b, 8, 6, (u, v) => Round(-90f + Mathf.Lerp(-15f, 15f, u), Wide - 0.2f, Mathf.Lerp(0.78f, 1.98f, v) - (v < 0.01f ? 0.16f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)) : 0f))));
            Part(root, "gold", Gold, b =>
            {
                StrangerHuts.Bent(b, 34, 0.026f, t => { float a = t * 13f, r = 0.34f * (1f - t * 0.88f); return Round(-90f + Mathf.Cos(a) * r * 21f, Wide - 0.24f, 1.42f + Mathf.Sin(a) * r); });
                StrangerHuts.Bent(b, 8, 0.045f, t => Round(-90f + Mathf.Lerp(-17f, 17f, t), Wide - 0.2f, 2f));
            });

            // A shelf with jars on one side, a bed of hides on the other, and bundles that hang from the roof.
            Part(root, "boards", StrangerHuts.Plank, b =>
            {
                foreach (float y in new[] { 0.62f, 1.28f }) StrangerHuts.Sheet(b, 10, 2, (u, v) => Round(Mathf.Lerp(166f, 212f, u), Mathf.Lerp(Wide - 0.08f, Wide - 0.5f, v), y));
                foreach (float y in new[] { 0.62f, 1.28f }) StrangerHuts.Bent(b, 8, 0.045f, t => Round(Mathf.Lerp(166f, 212f, t), Wide - 0.5f, y));
            });
            for (int i = 0; i < 6; i++)
            {
                var jar = Group(root, "jar");
                jar.name = "jar " + i % 3;
                jar.localPosition = Round(171f + i % 3 * 15f, Wide - 0.3f, i < 3 ? 0.62f : 1.28f);
                float s = 0.8f + 0.2f * (i * 2 % 3);
                Part(jar, "jars", i % 2 == 0 ? Clay : new Color(0.62f, 0.5f, 0.42f), b =>
                {
                    MeshKit.Sphere(b, MeshKit.TRS(Vector3.up * 0.14f, Vector3.zero, new Vector3(0.14f, 0.15f, 0.14f)), 14, 9);
                    MeshKit.Cone(b, StrangerHuts.Up(0f, 0.25f, 0f), 14, 0.075f, 0.075f, 0.1f);
                });
                jar.localScale = Vector3.one * s;
                room.loose.Add(jar);
            }
            Part(root, "hides", StrangerHuts.Hide, b => MeshKit.Sphere(b, MeshKit.TRS(Round(-8f, 1.95f, 0.1f), new Vector3(0f, 8f, 0f), new Vector3(0.62f, 0.2f, 1f)), 20, 8, 0.05f, 4));
            Part(root, "patches", colour, b => MeshKit.Sphere(b, MeshKit.TRS(Round(-26f, 1.98f, 0.3f), new Vector3(0f, 20f, 0f), new Vector3(0.36f, 0.14f, 0.27f)), 16, 8, 0.04f, 6));
            Part(root, "low leaves", new Color(0.45f, 0.58f, 0.33f), b =>
            {
                foreach (float d in new[] { 200f, 228f, -20f })
                    for (int i = 0; i < 7; i++) StrangerHuts.Stick(b, Round(d, 2.15f, 2.3f), Round(d, 2.15f, 1.72f) + new Vector3(0.11f * Mathf.Cos(i * 0.9f), 0.03f * (i % 3), 0.11f * Mathf.Sin(i * 0.9f)), 0.02f, 0.045f);
            });

            // What can be seen out of the windows: the land in the evening, and trees.
            void Far(string name, Color c, System.Action<MeshKit.Builder> build) => Part(root, name, c, build, CellAssets.glow);
            Far("far land", new Color(0.34f, 0.1f, 0.33f), b => StrangerHuts.Sheet(b, 40, 1, (u, v) => Round(Mathf.Lerp(-185f, 5f, u), 14f, Mathf.Lerp(-6f, 0.2f + 0.25f * Mathf.Sin(u * 17f), v))));
            Far("far trees", new Color(0.52f, 0.17f, 0.45f), b => { for (int i = 0; i < 13; i++) MeshKit.Sphere(b, MeshKit.TRS(Round(-175f + i * 14.5f, 13f, 1.15f + 0.35f * (i * 2 % 3)), Vector3.zero, new Vector3(1.1f, 0.9f, 1.1f) * (0.8f + 0.2f * (i % 3))), 14, 9, 0.06f, i); });
            Far("far trunks", new Color(0.2f, 0.1f, 0.15f), b => { for (int i = 0; i < 13; i++) StrangerHuts.Stick(b, Round(-175f + i * 14.5f, 13.2f, 0f), Round(-175f + i * 14.5f, 13.2f, 1.5f), 0.13f, 0.09f); });

            // A lantern.
            room.lantern = Group(root, "lantern");
            room.lantern.localPosition = Round(12f, 1.45f, 2.9f);
            Part(room.lantern, "cord", Rim, b => { StrangerHuts.Stick(b, Vector3.zero, Vector3.down * 0.78f, 0.018f, 0.018f); MeshKit.Cone(b, StrangerHuts.Up(0f, -0.86f, 0f), 12, 0.15f, 0.1f, 0.04f); MeshKit.Cone(b, StrangerHuts.Up(0f, -1.14f, 0f), 12, 0.08f, 0.06f, 0.12f); });
            room.lamp = Part(room.lantern, "lamp", Gold, b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.down * 0.97f, Vector3.zero, new Vector3(0.12f, 0.13f, 0.12f)), 14, 9), CellAssets.glow).GetComponent<Renderer>();

            // The table: a flat stone on short logs. (One high, so it can be made as high as the chief needs it.)
            room.table = Group(root, "table");
            Part(room.table, "logs", StrangerHuts.Log, b => { for (int i = 0; i < 4; i++) StrangerHuts.Stick(b, Round(i * 90f + 45f, 0.4f, 0f), Round(i * 90f + 45f, 0.34f, 0.9f), 0.09f, 0.08f); });
            Part(room.table, "slabs", new Color(0.6f, 0.58f, 0.64f), b => MeshKit.Cone(b, StrangerHuts.Up(0f, 0.84f, 0f), 22, 0.56f, 0.16f, 0.6f));

            // The powder, and the embers in it when it catches.
            room.heap = Group(root, "heap");
            Part(room.heap, "powder", new Color(0.34f, 0.34f, 0.37f), b =>
            {
                MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.36f, 0.13f, 0.3f)), 22, 10, 0.05f, 3);
                var rnd = new System.Random(4);
                for (int i = 0; i < 34; i++) { float a = i * 2.4f, r = 0.34f + 0.2f * (float)rnd.NextDouble(); MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * r, 0.008f, Mathf.Sin(a) * r * 0.85f), Vector3.zero, new Vector3(0.022f, 0.012f, 0.022f)), 6, 4); }
            });
            room.embers = Part(room.heap, "embers", Color.black, b =>
            {
                for (int i = 0; i < 22; i++) { float a = i * 2.4f, r = 0.055f * Mathf.Sqrt(i); MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * r, 0.128f * Mathf.Sqrt(Mathf.Max(0f, 1f - r * r * 8f)), Mathf.Sin(a) * r * 0.85f), Vector3.zero, Vector3.one * (0.02f + 0.01f * (i % 3))), 7, 5); }
            }, CellAssets.glow).GetComponent<Renderer>();

            for (int i = 0; i < 2; i++)
            {
                int k = i;
                room.rocks[i] = Group(root, "rock " + i);
                Part(room.rocks[i], "rock", new Color(0.6f, 0.57f, 0.6f), b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, new Vector3(k * 40f, 30f, 0f), new Vector3(0.15f, 0.12f, 0.13f)), 11, 7, 0.16f, k + 5));
            }

            // The light bulb, with rays round it.
            room.bulb = Group(root, "light bulb");
            Part(room.bulb, "glass", new Color(1.75f, 1.05f, 0.36f), b =>
            {
                // (Round above, narrow where it goes into its cap.)
                float Fat(float t) => t < 0.62f ? Mathf.Lerp(0.085f, 0.2f, Mathf.SmoothStep(0f, 1f, t / 0.62f)) : 0.2f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((t - 0.62f) / 0.38f, 2f)));
                StrangerHuts.Tube(b, 18, 20, t => Vector3.up * t * 0.46f, t => Mathf.Max(0.004f, Fat(t)));
            }, CellAssets.glow);
            Part(room.bulb, "cap", new Color(0.66f, 0.68f, 0.74f), b =>
            {
                MeshKit.Cone(b, StrangerHuts.Up(0f, -0.12f, 0f), 16, 0.075f, 0.13f, 0.085f);
                for (int i = 0; i < 3; i++) StrangerHuts.Bent(b, 16, 0.016f, t => StrangerHuts.Round(t * StrangerHuts.Whole, 0.085f, -0.085f + i * 0.042f));
                MeshKit.Sphere(b, MeshKit.TRS(Vector3.up * -0.13f, Vector3.zero, new Vector3(0.045f, 0.03f, 0.045f)), 10, 6);
            });
            room.rays = Group(room.bulb, "rays");
            room.rays.localPosition = Vector3.up * 0.27f;
            Part(room.rays, "ray", new Color(1.9f, 1.05f, 0.25f), b =>
            {
                for (int i = 0; i < 9; i++)
                {
                    float a = (-40f + i * 32.5f) * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    StrangerHuts.Tube(b, 6, 8, t => d * Mathf.Lerp(0.3f, i % 2 == 0 ? 0.47f : 0.4f, t), t => 0.018f * Mathf.Sqrt(Mathf.Max(0.02f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.05f, 0.95f, t)))));
                }
            }, CellAssets.glow);
            room.bulb.gameObject.SetActive(false);
            return room;
        }
    }
}

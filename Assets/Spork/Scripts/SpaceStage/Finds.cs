using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// What can be found on a planet, by number: 0 to 3 its animals, 4 to 6 what grows there, 8 its wonder, 10 to 12 treasures. And their pictures.
    public static class Finds
    {
        public static int Key(PlanetPlan p, int n) => p.Key * 16 + n;

        /// All there is on that planet.
        public static List<int> On(PlanetPlan p)
        {
            var all = BeastKinds.Of(p).Select(k => k.number).ToList();
            all.AddRange(new[] { 4, 5, 6 });
            if (p.wonder != Wonder.None) all.Add(8);
            for (int i = 0; i < Explore.Treasures; i++) all.Add(10 + i);
            return all;
        }

        public static string Name(PlanetPlan p, int n) => n < 4 ? BeastKinds.Of(p)[n].name : n < 7 ? PlantName(p, n - 4) : n == 8 ? PlanetPlan.Called(p.wonder) : TreasureName(p, n - 10);
        public static string About(PlanetPlan p, int n)
        {
            if (n < 4) { var s = BeastKinds.Of(p)[n].About; return char.ToUpper(s[0]) + s.Substring(1); }
            return n < 7 ? n == 4 ? "The tallest that grows there" : n == 5 ? "Grows in groups" : "Small, close to the ground" : n == 8 ? "A wonder" : "A treasure";
        }

        static readonly string[] Shapes = { "Parasol", "Bulbstalk", "Fountain leaf", "Coil", "Branchling", "Pipes", "Ballstack", "Great fan", "Hoops", "Spikeball", "Shardbunch", "Splinter", "Tiered leaf", "Weeper", "Sunflower crown", "Heavyhead" };
        static readonly string[] First = { "Pale", "Velvet", "Sweet", "Whispering", "Crooked", "Shy", "Morning", "Silver", "Sleepy", "Singing", "Royal", "Little", "Wild", "Old" };
        static readonly Dictionary<int, int[]> shapes = new Dictionary<int, int[]>();
        public static string PlantName(PlanetPlan p, int sort)
        {
            // (Where life has come other things grow than before.)
            int key = (p.Key * 1000 + (int)(p.seed.z * 90f)) * 2 + (p.life > 0.3f ? 1 : 0);
            if (!shapes.TryGetValue(key, out var s)) shapes[key] = s = Growths.ShapesOf(p);
            var d = new System.Random(p.Key * 19 + 5);
            int a = d.Next(First.Length);
            return First[(a + sort * 5) % First.Length] + " " + Shapes[Mathf.Clamp(s[sort], 0, Shapes.Length - 1)].ToLower();
        }

        static readonly string[][] Treasure = { new[] { "Moon pearl", "Dawn pearl", "Deep pearl", "Smoke pearl" }, new[] { "Traveler's lamp", "Lamp of nobody", "Lamp that never goes out", "Little beacon" }, new[] { "Star compass", "Broken compass", "Wind compass", "Compass to somewhere" } };
        public static string TreasureName(PlanetPlan p, int i) => Treasure[i][new System.Random(p.Key * 41 + i * 3 + 1).Next(4)];

        public static Mesh TreasureModel(int i) => MeshKit.CachedMesh("treasure " + i, () =>
        {
            var w = new Works();
            Color brass = new Color(0.92f, 0.66f, 0.26f), glow = new Color(1f, 0.82f, 0.45f);
            void Hoop(Vector3 at, Quaternion turn, float r, float fat, Color c) { w.Of(Craft.Kind.Iron, c); w.Skin(8, 32, (v, u) => { float a = u * 2f * Mathf.PI, e = v * 2f * Mathf.PI, d = r + Mathf.Cos(e) * fat; return at + turn * new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, Mathf.Sin(e) * fat); }, u => at + turn * new Vector3(Mathf.Cos(u * 2f * Mathf.PI) * r, Mathf.Sin(u * 2f * Mathf.PI) * r, 0f)); }
            if (i == 0)
            {
                // A pearl in an open bowl of leaves.
                w.Of(Craft.Kind.Crystal, new Color(0.95f, 0.9f, 1f), true);
                w.Ball(Vector3.up * 0.1f, Vector3.one * 0.22f, 24, 16);
                for (int k = 0; k < 6; k++) { float a = k * 1.047f; var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); w.Of(Craft.Kind.Painted, k % 2 == 0 ? new Color(0.55f, 0.42f, 0.85f) : new Color(0.75f, 0.5f, 0.85f)); w.Rod(o * 0.08f + Vector3.down * 0.22f, o * 0.3f, 0.05f, 0.1f, 12); w.Ball(o * 0.32f + Vector3.up * 0.04f, new Vector3(0.1f, 0.13f, 0.1f), 14, 9); }
                w.Of(Craft.Kind.Iron, brass);
                w.Ball(Vector3.down * 0.24f, new Vector3(0.12f, 0.07f, 0.12f), 16, 9);
            }
            else if (i == 1)
            {
                w.Of(Craft.Kind.Iron, brass);
                w.Round(Vector3.down * 0.32f, 24, (0f, 0.2f), (0.06f, 0.2f), (0.1f, 0.13f));
                w.Round(Vector3.up * 0.2f, 24, (0f, 0.17f), (0.05f, 0.18f), (0.17f, 0.05f), (0.2f, 0.02f));
                for (int k = 0; k < 5; k++) { float a = k * 1.2566f; var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.155f; w.Rod(o + Vector3.down * 0.24f, o + Vector3.up * 0.22f, 0.014f, 0.014f, 8); }
                w.Of(Craft.Kind.Crystal, glow, true);
                w.Ball(Vector3.down * 0.01f, new Vector3(0.1f, 0.17f, 0.1f), 18, 12);
                Hoop(Vector3.up * 0.47f, Quaternion.identity, 0.08f, 0.013f, brass);
            }
            else
            {
                Hoop(Vector3.zero, Quaternion.identity, 0.3f, 0.028f, brass);
                Hoop(Vector3.zero, Quaternion.Euler(0f, 62f, 0f), 0.25f, 0.018f, new Color(0.8f, 0.82f, 0.88f));
                Hoop(Vector3.zero, Quaternion.Euler(70f, 0f, 0f), 0.2f, 0.018f, brass);
                w.Of(Craft.Kind.Crystal, new Color(0.45f, 0.85f, 1f), true);
                w.Ball(Vector3.zero, Vector3.one * 0.085f, 16, 10);
                foreach (var o in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right }) w.Rod(o * 0.06f, o * 0.23f, 0.04f, 0.004f, 8);
            }
            return w.Build("treasure");
        });
    }

    /// Takes the pictures for the book of finds, once each: the thing itself, on its own, in good light.
    public class Photos
    {
        const int Dots = 384, High = 192;
        /// Only the cameras of the pictures see this layer.
        public const int Layer = 31;
        public const float Wide = Dots / (float)High;
        static readonly Vector3 Room = new Vector3(0f, -900f, 0f);
        readonly Dictionary<int, Texture2D> known = new Dictionary<int, Texture2D>();
        public Light sun;
        public int Taken => known.Count;
        public bool Has(int key) => known.ContainsKey(key);

        public Texture2D Of(PlanetPlan p, int n)
        {
            int key = Finds.Key(p, n);
            if (!known.TryGetValue(key, out var t) || t == null) known[key] = t = Take(p, n);
            return t;
        }

        Texture2D Take(PlanetPlan p, int n)
        {
            var root = new GameObject("being pictured").transform;
            root.position = Room;
            var loose = new List<Object>();
            var side = new Vector3(0.75f, 0.24f, 1f);
            if (n < 4)
            {
                var b = root.gameObject.AddComponent<CreatureBody>();
                b.Build(BeastKinds.Of(p)[n].design);
                b.groundAt = q => Room.y;
                bool flies = BeastKinds.Of(p)[n].way == BeastKind.Way.Floats;
                if (flies) side = new Vector3(0.6f, 0.75f, 1f);
                b.walk = flies ? 1f : 0f;
                b.Tick(0f, 0f);
                b.Animate(0.4f);
            }
            else if (n < 7 || n == 8)
            {
                var g = Growths.Alone(p, n == 8 ? -1 : n - 4);
                var m = new Material(Sea.Look("SiteGround")) { hideFlags = HideFlags.DontSave };
                m.SetFloat("_Things", 1f);
                m.SetFloat("_Kind", (int)p.kind);
                m.SetColor("_B", p.mid);
                loose.Add(m);
                foreach (var h in g.heaps.Values)
                {
                    if (h.verts.Count == 0) continue;
                    var mesh = new Mesh { hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
                    mesh.SetVertices(h.verts);
                    mesh.SetNormals(h.normals);
                    mesh.SetColors(h.colours.Select(c => c.linear).ToList());
                    // (No wind in here.)
                    mesh.SetUVs(0, h.kinds.Select(k => new Vector4(0f, k.y, k.z, k.w)).ToList());
                    mesh.SetTriangles(h.tris, 0);
                    mesh.RecalculateBounds();
                    loose.Add(mesh);
                    var t = new GameObject("growth");
                    t.transform.SetParent(root, false);
                    t.AddComponent<MeshFilter>().sharedMesh = mesh;
                    t.AddComponent<MeshRenderer>().sharedMaterial = m;
                }
            }
            else
            {
                root.gameObject.AddComponent<MeshFilter>().sharedMesh = Finds.TreasureModel(n - 10);
                root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
                side = new Vector3(0.5f, 0.5f, 1f);
            }
            var all = new Bounds();
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) { r.gameObject.layer = Layer; if (!any) all = r.bounds; else all.Encapsulate(r.bounds); any = true; }
            var pic = Shoot(p, all, side.normalized);
            root.gameObject.SetActive(false);
            CellAssets.Kill(root.gameObject);
            foreach (var o in loose) CellAssets.Kill(o);
            return pic;
        }

        Texture2D Shoot(PlanetPlan p, Bounds room, Vector3 side)
        {
            var c = new GameObject("picture camera").AddComponent<Camera>();
            c.enabled = false;
            c.cullingMask = 1 << Layer;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Color.Lerp(p.air > 0.05f ? p.sky : new Color(0.1f, 0.1f, 0.18f), new Color(0.12f, 0.14f, 0.24f), 0.5f);
            c.fieldOfView = 26f;
            c.aspect = Wide;
            var across = Vector3.Cross(Vector3.up, side).normalized;
            float wide = Mathf.Abs(across.x) * room.size.x + Mathf.Abs(across.z) * room.size.z, far = Mathf.Max(0.5f, room.size.y, wide / Wide) * 0.5f / Mathf.Tan(13f * Mathf.Deg2Rad) * 1.12f + room.extents.magnitude * 0.5f;
            (c.nearClipPlane, c.farClipPlane) = (Mathf.Max(0.02f, far * 0.02f), far * 3f);
            c.transform.position = room.center + side * far;
            c.transform.LookAt(room.center);
            var rt = new RenderTexture(Dots, High, 24, RenderTextureFormat.ARGB32);
            Light(sun, side, () => Render(c, rt));
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(Dots, High, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            t.ReadPixels(new Rect(0, 0, Dots, High), 0, 0);
            t.Apply();
            RenderTexture.active = was;
            rt.Release();
            CellAssets.Kill(rt);
            CellAssets.Kill(c.gameObject);
            return t;
        }

        public static void Render(Camera c, RenderTexture to) => RenderPipeline.SubmitRenderRequest(c, new RenderPipeline.StandardRequest { destination = to });

        /// Does this in the good light of the pictures, whatever the day is like outside. (side: from the thing to the camera.)
        public static void Light(Light sun, Vector3 side, System.Action shoot)
        {
            var across = Vector3.Cross(Vector3.up, side).normalized;
            var (fog, mode, sky, mid, low) = (RenderSettings.fog, RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);
            var (turn, light, strong, shade) = (sun.transform.rotation, sun.color, sun.intensity, sun.shadowStrength);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (new Color(0.62f, 0.68f, 0.82f), new Color(0.5f, 0.52f, 0.6f), new Color(0.36f, 0.34f, 0.38f));
            sun.transform.rotation = Quaternion.LookRotation(-(side + Vector3.up * 0.9f - across * 0.7f));
            (sun.color, sun.intensity, sun.shadowStrength) = (new Color(1f, 0.96f, 0.88f), 2.1f, 0f);
            shoot();
            (RenderSettings.fog, RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (fog, mode, sky, mid, low);
            sun.transform.rotation = turn;
            (sun.color, sun.intensity, sun.shadowStrength) = (light, strong, shade);
        }

        public void Forget() { foreach (var t in known.Values) if (t != null) CellAssets.Kill(t); known.Clear(); }
    }
}

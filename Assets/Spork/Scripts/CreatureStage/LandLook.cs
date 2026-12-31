using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.CreatureStage
{
    /// How the land looks and moves, for the creature stage and the tribe stage: thick grass round the view that sways and is
    /// trodden down, specks in the air, dust, spray, smoke and sparks, the sky, and what the land's shaders need to know.
    public class LandLook : MonoBehaviour
    {
        /// The grass: how many blades, five to a tuft, in a square this wide (as in its material).
        public const int Tufts = 24000, BladesPerTuft = 5;
        public const float Box = 60f;
        /// The view from above: with the camera this far off the grass starts to get shorter, and is gone.
        public const float GrassFades = 34f, GrassGone = 66f;
        public const int MostTreads = 48;

        public Puffs puffs;
        Footprints prints;
        public Transform grass, motes;
        /// The leaves of the trees near you, and stones and plants on the ground (only where Rich was called).
        public Leaves leaves;
        Transform bits, lawn;
        /// How high the ground is (another stage may have more than one island).
        public System.Func<float, float, float> ground = Island.Height;
        /// How wide the second, thicker layer of grass round your feet is.
        public const float LawnBox = 27f;
        /// Where the grass is trodden down (x, z, how wide, 0 for feet or 1 for a place kept clear).
        public readonly List<Vector4> treads = new List<Vector4>();
        readonly Vector4[] sent = new Vector4[MostTreads];
        readonly Dictionary<Object, Vector3> steps = new Dictionary<Object, Vector3>();
        Camera cam;
        Volume grade;

        static Texture2D heights, colours;
        static float[] heightAt;
        /// How many points a side the picture of one island has; and where the islands are, when there are many in one sea.
        static int points;
        static Vector4[] isles;
        static Vector4 sheet;
        public const int MostIsles = 16;
        static Color[] colourAt;

        static readonly int HeightId = Shader.PropertyToID("_SporkLandHeight"), ColorId = Shader.PropertyToID("_SporkLandColor"), LandId = Shader.PropertyToID("_SporkLand"), IslesId = Shader.PropertyToID("_SporkIsles"), SheetId = Shader.PropertyToID("_SporkIsleSheet"),
            WindId = Shader.PropertyToID("_SporkWind"), SunToId = Shader.PropertyToID("_SporkSunTo"), SunColorId = Shader.PropertyToID("_SporkSunColor"),
            LowId = Shader.PropertyToID("_SporkSkyLow"), MidId = Shader.PropertyToID("_SporkSkyMid"), TopId = Shader.PropertyToID("_SporkSkyTop"),
            TreadsId = Shader.PropertyToID("_SporkTreads"), TreadCountId = Shader.PropertyToID("_SporkTreadCount"), ViewId = Shader.PropertyToID("_SporkView");

        /// Which way the wind blows, and how strong.
        public static readonly Vector3 Wind = new Vector3(0.8f, 0f, 0.6f);

        // ---------- What the shaders know of the island ----------

        /// The island's height and colour at every corner of its grid (side by side points a row), as pictures for the shaders.
        /// In the colours, alpha is how much grass grows there.
        public static void Bake(float[] height, Color[] colour, int side)
        {
            (isles, sheet) = (null, Vector4.zero);
            points = side;
            Fill(height, colour, side, side);
        }

        /// The same for many islands in one sea, each with its middle at its own place.
        public static void Bake(IReadOnlyList<(float[] height, Color[] colour, Vector3 at)> all, int side)
        {
            int wide = Mathf.CeilToInt(Mathf.Sqrt(all.Count)), high = Mathf.CeilToInt(all.Count / (float)wide);
            var h = new float[side * wide * side * high];
            var c = new Color[h.Length];
            isles = new Vector4[MostIsles];
            for (int i = 0; i < all.Count; i++)
            {
                isles[i] = new Vector4(all[i].at.x, all[i].at.z, 0f, 0f);
                for (int row = 0; row < side; row++)
                {
                    int to = ((i / wide) * side + row) * side * wide + i % wide * side;
                    System.Array.Copy(all[i].height, row * side, h, to, side);
                    System.Array.Copy(all[i].colour, row * side, c, to, side);
                }
            }
            sheet = new Vector4(all.Count, wide, high, 0f);
            points = side;
            Fill(h, c, side * wide, side * high);
        }

        static void Fill(float[] height, Color[] colour, int wide, int high)
        {
            Texture2D New(TextureFormat f, bool linear) => new Texture2D(wide, high, f, false, linear) { name = "island", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            if (heights == null || heights.width != wide || heights.height != high)
            {
                if (heights != null) { CellAssets.Kill(heights); CellAssets.Kill(colours); }
                heights = New(TextureFormat.RFloat, true);
                colours = New(TextureFormat.RGBA32, false);
            }
            (heightAt, colourAt) = (height, colour);
            heights.SetPixelData(height, 0);
            heights.Apply(false);
            colours.SetPixels(colour);
            colours.Apply(false);
            Tell();
        }

        /// (Again when a stage starts, in case something forgot it.)
        static void Tell()
        {
            if (heights == null) return;
            Shader.SetGlobalTexture(HeightId, heights);
            Shader.SetGlobalTexture(ColorId, colours);
            Shader.SetGlobalVector(LandId, new Vector4(Island.Extent, Island.Step, points, 1f));
            Shader.SetGlobalVector(SheetId, sheet);
            if (isles != null) Shader.SetGlobalVectorArray(IslesId, isles);
            Shader.SetGlobalVector(WindId, new Vector4(Wind.x, Wind.z, 1f, 0f));
        }

        /// How high the shaders think the ground is (for the checks).
        public static float BakedHeight(float x, float z) => Baked(x, z, i => heightAt[i]);
        /// How much grass grows there: 0 none, 1 thick.
        public static float BakedGrass(float x, float z) => Baked(x, z, i => colourAt[i].a);

        static float Baked(float x, float z, System.Func<int, float> at)
        {
            int side = heights.width;
            float u = Mathf.Clamp((x + Island.Extent) / Island.Step, 0f, side - 1.001f), v = Mathf.Clamp((z + Island.Extent) / Island.Step, 0f, side - 1.001f);
            int i = (int)u, j = (int)v, k = j * side + i;
            return Mathf.Lerp(Mathf.Lerp(at(k), at(k + 1), u - i), Mathf.Lerp(at(k + side), at(k + side + 1), u - i), v - j);
        }

        /// The sky's colours and the sun (see DayCycle).
        public static void Air(Color low, Color mid, Color top, Light sun, float night)
        {
            Shader.SetGlobalVector(LowId, low.linear);
            Shader.SetGlobalVector(MidId, mid.linear);
            Shader.SetGlobalVector(TopId, top.linear);
            var to = sun != null ? -sun.transform.forward : Vector3.up;
            Shader.SetGlobalVector(SunToId, new Vector4(to.x, to.y, to.z, night));
            if (sun != null) Shader.SetGlobalVector(SunColorId, sun.color.linear * sun.intensity);
        }

        // ---------- Setting up ----------

        public static LandLook Make(Camera camera, Island island)
        {
            var look = new GameObject("Land look").AddComponent<LandLook>();
            look.cam = camera;
            Tell();
            Shader.SetGlobalFloat(WornOnId, 0f);
            look.puffs = new GameObject("Puffs").AddComponent<Puffs>();
            look.puffs.transform.SetParent(look.transform, false);
            look.puffs.Init(camera);
            look.prints = new GameObject("Footprints").AddComponent<Footprints>();
            look.prints.transform.SetParent(look.transform, false);
            look.prints.Init(look, camera);
            look.grass = look.NewGrass();
            look.motes = Sea.Specks(look.transform, "LandMotes", 260, 30f, 5);
            look.Grade();
            look.CloseBy(island);
            look.Step(0f, camera != null ? camera.transform.position : Vector3.zero, 1f);
            return look;
        }

        Transform NewGrass()
        {
            var mesh = MeshKit.CachedMesh("landGrass", () =>
            {
                var rnd = new System.Random(12);
                float R() => (float)rnd.NextDouble();
                const int blades = Tufts * BladesPerTuft;
                var v = new Vector3[blades * 5];
                var at = new Vector4[blades * 5];
                var t = new int[blades * 9];
                for (int i = 0, n = 0, k = 0; i < Tufts; i++)
                {
                    float x = R(), z = R(), size = R();
                    for (int b = 0; b < BladesPerTuft; b++, n += 5, k += 9)
                    {
                        float a = R() * 6.283f, r = Mathf.Sqrt(R()) * 0.26f / Box;
                        var place = new Vector4(Mathf.Repeat(x + Mathf.Cos(a) * r, 1f), Mathf.Repeat(z + Mathf.Sin(a) * r, 1f), Mathf.Clamp01(size * 0.7f + R() * 0.3f), R());
                        (v[n], v[n + 1], v[n + 2], v[n + 3], v[n + 4]) = (new Vector3(-1f, 0f), new Vector3(1f, 0f), new Vector3(-1f, 0.5f), new Vector3(1f, 0.5f), new Vector3(0f, 1f));
                        for (int j = 0; j < 5; j++) at[n + j] = place;
                        (t[k], t[k + 1], t[k + 2], t[k + 3], t[k + 4], t[k + 5], t[k + 6], t[k + 7], t[k + 8]) = (n, n + 2, n + 1, n + 1, n + 2, n + 3, n + 2, n + 4, n + 3);
                    }
                }
                var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = v };
                m.SetUVs(0, at);
                m.triangles = t;
                m.bounds = new Bounds(Vector3.zero, new Vector3(Box, 80f, Box));
                return m;
            });
            var go = new GameObject("thick grass");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r2 = go.AddComponent<MeshRenderer>();
            r2.sharedMaterial = Sea.Look("LandGrass");
            r2.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        /// What you see from close by: leaves on the trees, stones, plants, and low grass between the long blades.
        void CloseBy(Island island)
        {
            // (A planet in the space stage has no trees of this kind.)
            if (island != null) leaves = Leaves.On(island);
            var go = new GameObject("stones and plants");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Bits();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Sea.Look("LandBits");
            r.shadowCastingMode = ShadowCastingMode.Off;
            bits = go.transform;
            // Low, thick grass between the long blades.
            lawn = new GameObject("low grass").transform;
            lawn.SetParent(grass, false);
            lawn.gameObject.AddComponent<MeshFilter>().sharedMesh = grass.GetComponent<MeshFilter>().sharedMesh;
            var l = lawn.gameObject.AddComponent<MeshRenderer>();
            var mat = new Material(grass.GetComponent<MeshRenderer>().sharedMaterial) { name = "low grass", hideFlags = HideFlags.DontSave };
            mat.SetFloat("_Near", 1f);
            mat.SetFloat("_Box", LawnBox);
            mat.SetFloat("_Wide", 0.013f);
            mat.SetVector("_Tall", new Vector4(0.12f, 0.27f, 0f, 0f));
            l.sharedMaterial = mat;
            l.shadowCastingMode = ShadowCastingMode.Off;
        }
        static readonly int FeetId = Shader.PropertyToID("_SporkFeet");

        /// Stones and broad-leaved plants, each with its place in a square that goes along with the view (see LandBits.shader).
        static Mesh Bits() => MeshKit.CachedMesh("landBits", () =>
        {
            const int stones = 3400, plants = 620, around = 6, fronds = 8, parts = 5;
            var rnd = new System.Random(77);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var at = new List<Vector4>();
            var part = new List<Vector2>();
            var t = new List<int>();
            Vector4 place = default;
            void Point(Vector3 p, Vector3 way, float kind, float along) { v.Add(p); n.Add(way.normalized); at.Add(place); part.Add(new Vector2(kind, along)); }
            void Next() => place = new Vector4((float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble());
            for (int i = 0; i < stones; i++)
            {
                Next();
                int k = v.Count;
                foreach (var (y, r) in new[] { (0f, 1f), (0.42f, 0.8f) })
                    for (int j = 0; j < around; j++)
                    {
                        float a = (j + y) * Mathf.PI * 2f / around, far = r * (0.82f + 0.3f * (float)rnd.NextDouble());
                        Point(new Vector3(Mathf.Cos(a) * far, y, Mathf.Sin(a) * far), new Vector3(Mathf.Cos(a), 0.25f + y * 1.6f, Mathf.Sin(a)), 0f, 0f);
                    }
                Point(Vector3.up * 0.6f, Vector3.up, 0f, 0f);
                for (int j = 0; j < around; j++)
                {
                    int j1 = (j + 1) % around;
                    t.AddRange(new[] { k + j, k + around + j, k + j1, k + j1, k + around + j, k + around + j1, k + around + j, k + around * 2, k + around + j1 });
                }
            }
            for (int i = 0; i < plants; i++)
            {
                Next();
                for (int f = 0; f < fronds; f++)
                {
                    float a = f * 2.39996f + (float)rnd.NextDouble() * 0.5f, high = 0.45f + 0.5f * (float)rnd.NextDouble(), far = 0.5f + 0.4f * (float)rnd.NextDouble(), wide = 0.09f + 0.05f * (float)rnd.NextDouble();
                    var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var side = new Vector3(-out_.z, 0f, out_.x);
                    int k = v.Count;
                    for (int j = 0; j <= parts; j++)
                    {
                        // Up and over, folded along the middle.
                        float u = j / (float)parts, w = wide * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.05f, 1f, u))), 0.75f);
                        var mid = out_ * (far * u) + Vector3.up * (high * Mathf.Sin(u * 2.3f));
                        var up = (Vector3.up * far - out_ * (high * 2.3f * Mathf.Cos(u * 2.3f))).normalized;
                        Point(mid + side * w + up * w * 0.35f, up - side * 0.4f, 1f, u);
                        Point(mid, up, 1f, u * 0.55f);
                        Point(mid - side * w + up * w * 0.35f, up + side * 0.4f, 1f, u);
                        if (j == parts) continue;
                        int b = k + j * 3;
                        t.AddRange(new[] { b, b + 3, b + 1, b + 1, b + 3, b + 4, b + 1, b + 4, b + 2, b + 2, b + 4, b + 5 });
                    }
                }
            }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, at);
            m.SetUVs(1, part);
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, new Vector3(Box, 80f, Box));
            return m;
        });

        /// The land is brighter at the edges of the screen than the sea is.
        void Grade()
        {
            grade = gameObject.AddComponent<Volume>();
            grade.isGlobal = true;
            grade.priority = 5f;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.hideFlags = HideFlags.DontSave;
            var v = p.Add<Vignette>(false);
            v.intensity.Override(0.16f);
            v.smoothness.Override(0.6f);
            v.color.Override(new Color(0.08f, 0.04f, 0.14f));
            var c = p.Add<ColorAdjustments>(false);
            c.postExposure.Override(0.12f);
            c.contrast.Override(12f);
            c.saturation.Override(10f);
            grade.sharedProfile = p;
        }

        // ---------- Worn earth ----------

        /// How many points the picture of the worn earth has a side.
        const int WornSide = 1024;
        static readonly int WornId = Shader.PropertyToID("_SporkWorn"), WornOnId = Shader.PropertyToID("_SporkWornOn");
        Texture2D wornPicture;
        byte[] worn;

        /// No earth is worn any more. Then call Wear and WearPath, and WearDone.
        public void WearNone()
        {
            if (worn == null) worn = new byte[WornSide * WornSide];
            else System.Array.Clear(worn, 0, worn.Length);
        }

        /// Feet have worn the grass away here: all of it in the middle, less toward the edge.
        public void Wear(Vector3 at, float radius, float much = 1f) => WearPath(at, at, radius, much);

        /// The same along a way from one place to another.
        public void WearPath(Vector3 from, Vector3 to, float half, float much = 1f)
        {
            const float gap = 2f * Island.Extent / WornSide;
            int Cell(float x) => Mathf.Clamp((int)((x + Island.Extent) / gap), 0, WornSide - 1);
            Vector2 a = new Vector2(from.x, from.z), d = new Vector2(to.x, to.z) - a;
            float reach = half * 1.35f;
            for (int j = Cell(Mathf.Min(from.z, to.z) - reach); j <= Cell(Mathf.Max(from.z, to.z) + reach); j++)
                for (int i = Cell(Mathf.Min(from.x, to.x) - reach); i <= Cell(Mathf.Max(from.x, to.x) + reach); i++)
                {
                    var p = new Vector2((i + 0.5f) * gap - Island.Extent, (j + 0.5f) * gap - Island.Extent) - a;
                    float along = d.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p, d) / d.sqrMagnitude) : 0f;
                    float k = Mathf.InverseLerp(reach, half * 0.65f, (p - d * along).magnitude) * much;
                    worn[j * WornSide + i] = (byte)Mathf.Max(worn[j * WornSide + i], (int)(k * 255f));
                }
        }

        public void WearDone()
        {
            if (wornPicture == null) wornPicture = new Texture2D(WornSide, WornSide, TextureFormat.R8, false, true) { name = "worn earth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            wornPicture.SetPixelData(worn, 0);
            wornPicture.Apply(false);
            Shader.SetGlobalTexture(WornId, wornPicture);
            Shader.SetGlobalFloat(WornOnId, 1f);
        }

        /// How worn the earth is at a place, 0..1 (for the checks).
        public float WornAt(Vector3 p)
        {
            if (worn == null) return 0f;
            int Cell(float x) => Mathf.Clamp((int)((x + Island.Extent) / (2f * Island.Extent) * WornSide), 0, WornSide - 1);
            return worn[Cell(p.z) * WornSide + Cell(p.x)] / 255f;
        }

        // ---------- Flowers ----------

        const int Flowers = 2600;
        Transform flowers;

        /// Flowers grow in patches in the thick grass.
        public void PlantFlowers()
        {
            var mesh = MeshKit.CachedMesh("landFlowers", () =>
            {
                var rnd = new System.Random(31);
                float R() => (float)rnd.NextDouble();
                var v = new List<Vector3>();
                var at = new List<Vector4>();
                var part = new List<Vector2>();
                var t = new List<int>();
                for (int i = 0; i < Flowers; i++)
                {
                    var place = new Vector4(R(), R(), R(), R());
                    int from = v.Count;
                    void Tri(float kind, Vector3 a, Vector3 b, Vector3 c)
                    {
                        t.Add(v.Count); t.Add(v.Count + 1); t.Add(v.Count + 2);
                        v.Add(a); v.Add(b); v.Add(c);
                        for (int k = 0; k < 3; k++) { at.Add(place); part.Add(new Vector2(kind, 0f)); }
                    }
                    Tri(0f, new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f));
                    for (int k = 0; k < 5; k++)
                    {
                        Vector3 On(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                        float a0 = k * Mathf.PI * 0.4f;
                        Tri(1f, new Vector3(0f, 1f, 0f), On(a0 - 0.5f, 0.42f, 1.1f), On(a0 + 0.5f, 0.42f, 1.1f));
                        Tri(1f, On(a0 - 0.5f, 0.42f, 1.1f), On(a0, 0.62f, 1.06f), On(a0 + 0.5f, 0.42f, 1.1f));
                    }
                    Tri(2f, new Vector3(-0.15f, 1.16f, -0.12f), new Vector3(0.17f, 1.16f, -0.08f), new Vector3(0f, 1.16f, 0.18f));
                    Tri(2f, new Vector3(-0.15f, 1.17f, 0.1f), new Vector3(0.15f, 1.17f, 0.1f), new Vector3(0f, 1.17f, -0.17f));
                }
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v);
                m.SetUVs(0, at);
                m.SetUVs(1, part);
                m.SetTriangles(t, 0);
                m.bounds = new Bounds(Vector3.zero, new Vector3(Box, 80f, Box));
                return m;
            });
            var go = new GameObject("flowers");
            go.transform.SetParent(grass, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r2 = go.AddComponent<MeshRenderer>();
            r2.sharedMaterial = Sea.Look("LandFlower");
            r2.shadowCastingMode = ShadowCastingMode.Off;
            flowers = go.transform;
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(WornOnId, 0f);
            if (wornPicture != null) CellAssets.Kill(wornPicture);
            if (lawn != null) CellAssets.Kill(lawn.GetComponent<MeshRenderer>().sharedMaterial);
            if (grade != null) CellAssets.Kill(grade.sharedProfile);
            Shader.SetGlobalInteger(TreadCountId, 0);
            Shader.SetGlobalInteger(BurntCountId, 0);
        }

        // ---------- Burnt ground ----------

        /// Ground that burnt: how wide, and how long ago (it takes a moment to spread, glows a while, and in time grass grows again).
        public class Burn { public Vector3 at; public float radius, age, grows; }
        public const int MostBurns = 32;
        public const float BurnGlows = 14f, BurnStays = 100f, BurnHeals = 40f;
        public readonly List<Burn> burns = new List<Burn>();
        readonly Vector4[] sentBurns = new Vector4[MostBurns];
        static readonly int BurntId = Shader.PropertyToID("_SporkBurnt"), BurntCountId = Shader.PropertyToID("_SporkBurntCount");

        public Burn Scorch(Vector3 at, float radius, float grows = 0.15f)
        {
            if (burns.Count >= MostBurns) burns.RemoveAt(0);
            var b = new Burn { at = at, radius = radius, grows = Mathf.Max(0.01f, grows) };
            burns.Add(b);
            return b;
        }

        /// How black the ground is there, 0..1 (for the checks).
        public float BurntAt(Vector3 p)
        {
            float k = 0f;
            foreach (var b in burns) if (new Vector2(p.x - b.at.x, p.z - b.at.z).magnitude < b.radius * 0.6f) k = Mathf.Max(k, Black(b));
            return k;
        }

        static float Black(Burn b) => Mathf.Clamp01(b.age / b.grows) * (1f - Mathf.InverseLerp(BurnStays, BurnStays + BurnHeals, b.age));

        void StepBurns(float dt)
        {
            foreach (var b in burns) b.age += dt;
            burns.RemoveAll(b => b.age > BurnStays + BurnHeals);
            for (int i = 0; i < burns.Count; i++)
            {
                var b = burns[i];
                float k = Mathf.Clamp01(b.age / b.grows);
                sentBurns[i] = new Vector4(b.at.x, b.at.z, b.radius * Mathf.Lerp(0.35f, 1f, k), Black(b) + k * Mathf.Clamp01(1f - b.age / BurnGlows));
            }
            if (burns.Count > 0) Shader.SetGlobalVectorArray(BurntId, sentBurns);
            Shader.SetGlobalInteger(BurntCountId, burns.Count);
        }

        // ---------- Every moment ----------

        /// Somebody stands here: the grass lies down, and water makes rings.
        public void Tread(Vector3 at, float radius)
        {
            if (treads.Count < MostTreads) treads.Add(new Vector4(at.x, at.z, radius, 0f));
        }

        /// Nothing tall grows here.
        public void Keep(Vector3 at, float radius)
        {
            if (treads.Count < MostTreads) treads.Add(new Vector4(at.x, at.z, radius, 1f));
        }

        /// How high the grass stands, seen from this far above.
        public static float GrassFrom(float distance) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GrassFades, GrassGone, distance));

        /// focus: what the view is about; the grass grows round it. tall: how high it stands (0..1). Then forgets the treads.
        public void Step(float dt, Vector3 focus, float tall)
        {
            StepBurns(dt);
            for (int i = 0; i < treads.Count; i++) sent[i] = treads[i];
            Shader.SetGlobalVectorArray(TreadsId, sent);
            Shader.SetGlobalInteger(TreadCountId, treads.Count);
            treads.Clear();
            Shader.SetGlobalVector(ViewId, new Vector4(focus.x, focus.z, tall, 0f));
            if (grass.gameObject.activeSelf != tall > 0.01f) grass.gameObject.SetActive(tall > 0.01f);
            grass.position = focus;
            if (cam != null) motes.position = cam.transform.position;
            if (bits != null) bits.position = focus;
            if (lawn != null && cam != null)
            {
                // (Round your feet, and mostly ahead of you. From high up nobody sees it.)
                Vector3 eye = cam.transform.position, ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                bool low = !Menu.GameSettings.SimpleGraphics && tall > 0.01f && eye.y - ground(eye.x, eye.z) < 14f;
                if (lawn.gameObject.activeSelf != low) lawn.gameObject.SetActive(low);
                var feet = eye + ahead * (LawnBox * 0.32f);
                Shader.SetGlobalVector(FeetId, new Vector4(feet.x, feet.z, 0f, 0f));
            }
            if (leaves != null && cam != null) leaves.Step(cam.transform.position);
            puffs.Step(dt);
        }

        // ---------- Dust, spray, smoke ----------

        /// What the dust of a place looks like: the ground's own colour, paler.
        public static Color Dust(Vector3 at, float thick)
        {
            var c = Color.Lerp(Island.GroundColor(at.x, at.z), new Color(0.95f, 0.9f, 0.88f), 0.45f);
            c.a = thick;
            return c;
        }

        static readonly Color Spray = new Color(0.92f, 0.98f, 1f, 0.7f);

        /// Somebody is here now: every few steps leaves a little dust, or spray in shallow water. fast: it runs.
        public void Walk(Object who, Vector3 at, float size, bool fast, bool firstPerson = false)
        {
            if (!steps.TryGetValue(who, out var was)) { steps[who] = at; return; }
            float gone = new Vector2(at.x - was.x, at.z - was.z).magnitude;
            if (gone < size * (fast ? 0.75f : 1.05f)) return;
            steps[who] = at;
            // (Put somewhere else, not walked.)
            if (gone > size * 6f) return;
            float deep = Island.Depth(at.x, at.z);
            var side = new Vector3(puffs.R(-1f, 1f), 0f, puffs.R(-1f, 1f)) * (size * 0.18f);
            if (deep > 0.04f)
            {
                var top = new Vector3(at.x, at.y + deep + 0.05f, at.z);
                for (int i = 0; i < (fast ? 5 : 2); i++)
                    puffs.Add(top + side, new Vector3(puffs.R(-1f, 1f), puffs.R(1.4f, 2.6f) * (fast ? 1.2f : 0.8f), puffs.R(-1f, 1f)), 0.55f, 0.05f * size, 0.13f * size, Spray, 7f);
                return;
            }
            if (firstPerson) prints?.FirstPerson(at, at - was);
            float bare = 1f - BakedGrass(at.x, at.z);
            float thick = (fast ? 0.42f : 0.2f) * (0.45f + 0.55f * bare);
            for (int i = 0; i < (fast ? 2 : 1); i++)
                puffs.Add(at + side + Vector3.up * 0.08f, new Vector3(puffs.R(-0.4f, 0.4f), puffs.R(0.25f, 0.7f), puffs.R(-0.4f, 0.4f)), puffs.R(0.6f, 1f), 0.1f * size, (fast ? 0.42f : 0.28f) * size, Dust(at, thick));
        }

        /// A light, short-lived scattering of soil or spray at a hit.
        public void Impact(Vector3 at, float radius)
        {
            if (puffs == null || cam == null || (at - cam.transform.position).sqrMagnitude > 50f * 50f) return;
            float y = ground(at.x, at.z), water = Island.WaterY(at.x, at.z);
            float size = Mathf.Clamp(radius, 0.25f, 1.5f);
            at.y = Mathf.Max(y, water) + 0.03f;
            puffs.Burst(at, size * 0.65f, 7, 1.8f + size, 0.48f, 0.14f * size, y < water ? Spray : Dust(at, 0.52f), 6f);
        }

        /// It comes down from a jump, this fast.
        public void Land(Vector3 at, float size, float speed)
        {
            float k = Mathf.InverseLerp(2f, 11f, speed), deep = Island.Depth(at.x, at.z);
            if (deep > 0.04f) puffs.Burst(new Vector3(at.x, at.y + deep, at.z), size * 0.3f, 14, 1.6f + k * 2f, 0.7f, 0.14f * size, Spray, 6f);
            else puffs.Burst(at, size * 0.25f, 8 + Mathf.RoundToInt(k * 8f), (0.9f + k * 1.6f) * size * 0.6f, 0.9f, (0.2f + 0.2f * k) * size, Dust(at, 0.3f + 0.25f * k));
        }

        /// A fire burns here (call it every step): smoke that drifts off, and sparks.
        public void Fire(Vector3 at, float much, float night, float dt)
        {
            if (much < 0.3f || cam == null || (cam.transform.position - at).sqrMagnitude > 140f * 140f) return;
            if (puffs.R(0f, 1f) < dt * 7f * much)
                puffs.Add(at + new Vector3(puffs.R(-0.25f, 0.25f), 1.6f, puffs.R(-0.25f, 0.25f)), Vector3.up * puffs.R(2.2f, 3.4f) + Wind * puffs.R(2.2f, 3.6f), puffs.R(2.6f, 4f), 0.2f, puffs.R(0.7f, 1.2f),
                    Color.Lerp(new Color(0.8f, 0.76f, 0.82f, 0.15f), new Color(0.6f, 0.42f, 0.5f, 0.11f), night));
            if (puffs.R(0f, 1f) < dt * (3f + 5f * night) * much)
                puffs.Add(at + new Vector3(puffs.R(-0.4f, 0.4f), 0.9f, puffs.R(-0.4f, 0.4f)), new Vector3(puffs.R(-0.6f, 0.6f), puffs.R(2.6f, 4.2f), puffs.R(-0.6f, 0.6f)) + Wind * 0.4f, puffs.R(0.9f, 1.7f), 0.06f, 0.015f, new Color(1f, 0.72f, 0.25f, 1f), 0f, 1f);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Spork.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Paints the menu's pictures: the logo, and the home planet's map made from the user's drawing.
    public static partial class SporkBuilder
    {
        /// Paints both again, remakes the materials that use them, and saves close-up pictures of them.
        [MenuItem("Spork/Build Menu Look")]
        public static void BuildMenuLook()
        {
            PaintLogo();
            RefinePlanet();
            MapRocks();
            AssetDatabase.Refresh();
            MakeSeaMaterials();
            MakeMenuMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built the menu look");
        }

        /// The home planet's map from PlanetRough.png: red = land (soft at the coast), (the zigzags drawn on it are left out),
        /// blue = how near land is (for the pale shallows).
        static void RefinePlanet()
        {
            var rough = new Texture2D(2, 2);
            rough.LoadImage(File.ReadAllBytes(MenuArtDir + "/PlanetRough.png"));
            const int n = 512;
            var land = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Outside the drawn circle, carry its edge outward, so nothing dark bleeds in.
                    var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                    if (p.magnitude > 0.985f) p = p.normalized * 0.985f;
                    var c = rough.GetPixelBilinear(p.x * 0.5f + 0.5f, p.y * 0.5f + 0.5f);
                    bool isLand = c.a > 0.5f && c.r > 0.32f;
                    land[y * n + x] = isLand ? 1f : 0f;
                }
            float[] Blur(float[] from, int r, int times)
            {
                var a = (float[])from.Clone();
                var b = new float[a.Length];
                for (int t = 0; t < times * 2; t++)
                {
                    int step = t % 2 == 0 ? 1 : n;
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            float s = 0f;
                            int at = step == 1 ? x : y, i0 = y * n + x;
                            for (int k = -r; k <= r; k++) s += a[i0 + (Mathf.Clamp(at + k, 0, n - 1) - at) * step];
                            b[i0] = s / (2 * r + 1);
                        }
                    (a, b) = (b, a);
                }
                return a;
            }
            var coast = Blur(land, 2, 2);
            var near = Blur(land, 14, 3);
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(coast[i], 0f, Mathf.Clamp01(near[i] * 1.6f), 1f);
            tex.SetPixels(px);
            File.WriteAllBytes(MenuArtDir + "/Planet.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rough);
        }

        /// The material of the solid asteroid (SpaceRock), which the game loads by name.
        [MenuItem("Spork/Build Asteroid Look")]
        public static void MakeAsteroidLook()
        {
            string path = Root + "/Resources/Look/Asteroid.mat";
            var shader = SeaShader("Asteroid");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) AssetDatabase.CreateAsset(new Material(shader), path);
            else m.shader = shader;
            AssetDatabase.SaveAssets();
        }

        /// Not a check: pictures of the asteroid (whole, cracking, broken) in the light of space, of dawn and of the sea.
        public static void ShowAsteroid()
        {
            MakeAsteroidLook();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var mesh = Spork.Menu.SpaceRock.Whole;
            Debug.Log($"[Spork] asteroid made in {watch.ElapsedMilliseconds} ms: {mesh.vertexCount} corners, pieces {string.Join(", ", Enumerable.Range(0, 3).Select(i => Spork.Menu.SpaceRock.Piece(i).vertexCount))}");
            var cam = new GameObject("cam").AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.orthographic = true; cam.orthographicSize = 1.8f; cam.aspect = 16f / 9f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.08f, 0.2f);
            Material M(Vector3 l, Color sun, Color sky, float heat, float crack, float wet)
            {
                var m = new Material(AssetDatabase.LoadAssetAtPath<Material>(Root + "/Resources/Look/Asteroid.mat"));
                m.SetVector("_Light", l); m.SetColor("_Sun", sun); m.SetColor("_Sky", sky); m.SetFloat("_Heat", heat); m.SetFloat("_Crack", crack); m.SetFloat("_Wet", wet);
                return m;
            }
            Vector3 space = new Vector3(-0.6f, 0.55f, 0.55f), under = new Vector3(-0.25f, 0.85f, 0.45f);
            Color s1 = new Color(1.7f, 1.5f, 1.35f), s2 = new Color(0.13f, 0.08f, 0.2f), u1 = new Color(0.75f, 1.12f, 1.25f), u2 = new Color(0.09f, 0.22f, 0.32f);
            var mats = new[] { M(space, s1, s2, 0f, 0f, 0f), M(space, s1, s2, 0.95f, 0f, 0f), M(under, u1, u2, 0f, 0f, 1f), M(under, u1, u2, 0f, 0.9f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                var t = Spork.Menu.SpaceRock.Make("rock", null, mesh, mats[i]);
                t.position = new Vector3(-2.4f + 1.6f * i, 0.85f, 0f);
                t.localScale = Vector3.one * 1.8f;
                t.rotation = i == 3 ? Quaternion.identity : Quaternion.Euler(40f * i, 70f * i, 0f);
            }
            for (int i = 0; i < 3; i++)
            {
                var t = Spork.Menu.SpaceRock.Make("piece", null, Spork.Menu.SpaceRock.Piece(i), mats[2]);
                t.position = new Vector3(-2.2f + 1.7f * i, -0.85f, 0f);
                t.localScale = Vector3.one * 2f;
                t.rotation = Quaternion.Euler(i == 1 ? 75f : 10f, i == 0 ? 95f : i == 2 ? -95f : 0f, 0f);
            }
            var chip = Spork.Menu.SpaceRock.Make("chip", null, Spork.Menu.SpaceRock.Chip, mats[2]);
            chip.position = new Vector3(2.7f, -0.85f, 0f);
            Render(cam, Path.GetFullPath("Logs/previews/asteroid-rock.png"));
            Debug.Log("[Spork] asteroid shown");
        }

        static string RockMap(int piece) => CutsceneArtDir + (piece == 0 ? "/AsteroidMap.png" : "/PieceMap" + piece + ".png");

        /// The shape of the asteroid (0) and its pieces (1 to 3), from their drawings: which way each spot faces (red, green),
        /// the crystals (blue) and the craters (alpha). Rounded toward the edges, with dented craters.
        static void MapRocks()
        {
            for (int piece = 0; piece < 4; piece++)
            {
                string end = piece == 0 ? "" : piece.ToString(), name = piece == 0 ? "Asteroid" : "Piece";
                Texture2D Load(string p) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(CutsceneArtDir + "/" + p + ".png")); return t; }
                var fine = Load(name + end);
                var rough = Load(name + "Rough" + end);
                int w = fine.width, h = fine.height;
                var solid = new bool[w * h];
                float[] crystal = new float[w * h], crater = new float[w * h], far = new float[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        Color f = fine.GetPixel(x, y), r = rough.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h);
                        solid[i] = f.a > 0.5f;
                        crystal[i] = f.a > 0.02f ? Mathf.Clamp01((f.b - f.r - 0.06f) * 6f) : 0f;
                        crater[i] = solid[i] && r.a > 0.5f && r.b < r.r + 0.1f && (r.r + r.g + r.b) / 3f < 0.44f ? 1f : 0f;
                        far[i] = solid[i] ? 1e6f : 0f;
                    }
                Object.DestroyImmediate(fine);
                Object.DestroyImmediate(rough);
                // How far each spot is from the rock's edge: swept forward, then back.
                float At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0f : far[y * w + x];
                for (int pass = 0; pass < 2; pass++)
                    for (int k = 0; k < w * h; k++)
                    {
                        int i = pass == 0 ? k : w * h - 1 - k, x = i % w, y = i / w, s = pass == 0 ? -1 : 1;
                        far[i] = Mathf.Min(far[i], At(x + s, y) + 1f, At(x, y + s) + 1f, Mathf.Min(At(x + s, y + s), At(x - s, y + s)) + 1.4142f);
                    }
                float most = 0f;
                foreach (float f in far) most = Mathf.Max(most, f);
                float[] Soft(float[] a, int r, int times)
                {
                    for (int t = 0; t < times * 2; t++)
                    {
                        var b = new float[a.Length];
                        for (int y = 0; y < h; y++)
                            for (int x = 0; x < w; x++)
                            {
                                float s = 0f;
                                for (int k = -r; k <= r; k++) s += t % 2 == 0 ? a[y * w + Mathf.Clamp(x + k, 0, w - 1)] : a[Mathf.Clamp(y + k, 0, h - 1) * w + x];
                                b[y * w + x] = s / (2 * r + 1);
                            }
                        a = b;
                    }
                    return a;
                }
                var high = new float[w * h];
                for (int i = 0; i < high.Length; i++)
                {
                    float k = 1f - Mathf.Clamp01(far[i] / (most * 0.95f));
                    int x = i % w, y = i / w;
                    float lumps = Mathf.PerlinNoise(x * 0.021f + piece * 9f, y * 0.021f + 3f) * 26f + Mathf.PerlinNoise(x * 0.055f + 8f, y * 0.055f + piece * 5f) * 9f;
                    high[i] = Mathf.Sqrt(1f - k * k) * most * 0.75f + lumps * Mathf.Clamp01(far[i] / 30f);
                }
                high = Soft(high, 4, 2);
                var dent = Soft(crater, 4, 2);
                var lip = Soft(crater, 9, 2);
                for (int i = 0; i < high.Length; i++) high[i] += lip[i] * 15f - dent[i] * 34f;
                crystal = Soft(crystal, 1, 1);
                crater = Soft(crater, 3, 1);
                float H(int x, int y) => high[Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)];
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), 2f).normalized;
                        // The crystals' faces are drawn already: they stand up flat.
                        n = Vector3.Lerp(n, Vector3.forward, crystal[i] * 0.7f).normalized;
                        px[i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, crystal[i], crater[i]);
                    }
                tex.SetPixels(px);
                File.WriteAllBytes(RockMap(piece), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
        }

        /// A picture that holds numbers, not colours.
        static Texture2D ImportMap(string path)
        {
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti.sRGBTexture || ti.alphaIsTransparency || ti.textureCompression != TextureImporterCompression.Uncompressed)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.alphaIsTransparency = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// A stroke of the logo: a line of points with a thickness at each.
        class Stroke
        {
            public Vector2[] p;
            public float[] r;
            public float Distance(Vector2 q)
            {
                float best = 9f;
                for (int i = 1; i < p.Length; i++)
                {
                    var ab = p[i] - p[i - 1];
                    float k = Mathf.Clamp01(Vector2.Dot(q - p[i - 1], ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    best = Mathf.Min(best, (q - p[i - 1] - ab * k).magnitude - Mathf.Lerp(r[i - 1], r[i], k));
                }
                return best;
            }
        }

        /// WILD FORM in fat, glossy letters, one word above the other, and the M has a curly tail.
        static void PaintLogo()
        {
            const int W = Logo.Width, H = Logo.Height;
            const float U = Logo.Letter, Fat = 0.118f;
            var letters = new List<(Vector2 at, float turn, float size, List<Stroke> strokes)>();
            List<Stroke> Letter(float x, float y, float turn, float size = 1f)
            {
                var l = new List<Stroke>();
                letters.Add((Logo.Middle + new Vector2(x, y) * U, turn * Mathf.Deg2Rad, size, l));
                return l;
            }
            Stroke Line(float r, params float[] xy) => Tapered(new[] { r }, xy);
            Stroke Tapered(float[] r, params float[] xy)
            {
                var s = new Stroke { p = V(xy) };
                s.r = new float[s.p.Length];
                for (int i = 0; i < s.r.Length; i++) s.r[i] = r[Mathf.Min(i, r.Length - 1)];
                return s;
            }
            // A curve round (cx, cy) from one angle to another (degrees), wide by high.
            Stroke Arc(float cx, float cy, float rx, float ry, float a0, float a1, float r = Fat, float rEnd = -1f)
            {
                int n = Mathf.Max(28, Mathf.RoundToInt(Mathf.Abs(a1 - a0) / 3f));
                var s = new Stroke { p = new Vector2[n + 1], r = new float[n + 1] };
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
                    s.p[i] = new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry);
                    s.r[i] = rEnd < 0f ? r : Mathf.Lerp(r, rEnd, i / (float)n);
                }
                return s;
            }

            // A bowl: from the stem out, round and back again, in one stroke.
            Stroke Bowl(float x, float y, float rx, float ry)
            {
                var s = Arc(x, y, rx, ry, 90f, -90f);
                var p = new List<Vector2>(s.p);
                p.Insert(0, new Vector2(0f, y + ry));
                p.Add(new Vector2(0f, y - ry));
                s.p = p.ToArray();
                s.r = new float[s.p.Length];
                for (int i = 0; i < s.r.Length; i++) s.r[i] = Fat;
                return s;
            }
            Stroke Stem() => Line(Fat, 0f, -0.47f, 0f, 0.46f);
            // A smooth curve through points, with a thickness at each.
            Stroke Bend(float[] r, params float[] xy)
            {
                const int n = 10;
                var q = V(xy);
                int m = q.Length - 1;
                var s = new Stroke { p = new Vector2[m * n + 1], r = new float[m * n + 1] };
                for (int i = 0; i <= m * n; i++)
                {
                    int j = Mathf.Min(m - 1, i / n);
                    float t = i / (float)n - j;
                    Vector2 a = q[Mathf.Max(0, j - 1)], b = q[j], c = q[j + 1], e = q[Mathf.Min(m, j + 2)];
                    s.p[i] = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - e) * t * t + (3f * b - a - 3f * c + e) * t * t * t);
                    s.r[i] = Mathf.Lerp(r[j], r[j + 1], t);
                }
                return s;
            }
            // How far the second word is below the first, in letters.
            const float Below = 1.254f;
            // WILD, over FORM. (Every place is seen from the middle of the O.)
            var Wi = Letter(-0.106f, Below + 0.03f, -4f);
            Wi.Add(Line(Fat, -0.56f, 0.46f, -0.3f, -0.47f, 0f, 0.2f, 0.3f, -0.47f, 0.56f, 0.46f));
            Letter(0.78f, Below, 3f).Add(Stem());
            var L = Letter(1.106f, Below + 0.03f, -2f);
            L.Add(Stem());
            L.Add(Line(Fat, 0f, -0.47f, 0.38f, -0.47f));
            var D0 = Letter(1.812f, Below, 3f);
            D0.Add(Stem());
            D0.Add(Bowl(0.1f, 0f, 0.42f, 0.465f));
            var F = Letter(-1.166f, 0.03f, -4f);
            F.Add(Stem());
            F.Add(Line(Fat, 0f, 0.46f, 0.38f, 0.46f));
            F.Add(Line(Fat, 0f, 0f, 0.31f, 0f));
            var O = Letter(0f, 0f, 3f);
            O.Add(Arc(0f, 0f, 0.46f, 0.47f, 0f, 360f));
            var R = Letter(0.786f, 0.03f, -2f);
            R.Add(Stem());
            R.Add(Bowl(0.17f, 0.19f, 0.25f, 0.27f));
            R.Add(Line(Fat, 0.13f, -0.05f, 0.4f, -0.47f));
            // The M's last leg goes on into a curly tail.
            var M = Letter(1.982f, 0f, 3f);
            M.Add(Line(Fat, -0.45f, -0.47f, -0.36f, 0.46f, 0f, -0.17f, 0.36f, 0.46f, 0.45f, -0.47f));
            M.Add(Bend(new[] { 0.112f, 0.095f, 0.082f, 0.07f, 0.06f, 0.05f, 0.04f, 0.028f },
                0.45f, -0.46f, 0.7f, -0.49f, 0.95f, -0.37f, 1.05f, -0.12f, 0.94f, 0.11f, 0.73f, 0.11f, 0.66f, -0.06f, 0.78f, -0.15f));

            var d = new float[W * H];
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    var q = new Vector2(x + 0.5f, y + 0.5f);
                    float best = 9f;
                    foreach (var (at, turn, size, strokes) in letters)
                    {
                        var v = (q - at) / (U * size);
                        if (v.x < -1.1f || v.x > 1.6f || Mathf.Abs(v.y) > 1.9f) continue;
                        float c = Mathf.Cos(-turn), s = Mathf.Sin(-turn);
                        v = new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
                        // The strokes of a letter melt softly into each other.
                        double sum = 0.0;
                        foreach (var k in strokes) sum += System.Math.Exp(-k.Distance(v) * 85f);
                        best = Mathf.Min(best, -(float)System.Math.Log(System.Math.Max(sum, 1e-300)) / 85f * size);
                    }
                    d[y * W + x] = best * U;
                }
            });
            float D(int x, int y) => d[Mathf.Clamp(y, 0, H - 1) * W + Mathf.Clamp(x, 0, W - 1)];

            Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
            Color outline = Hex("#3a1247"), side = Hex("#a8321f");
            Color[] ramp = { Hex("#ff6a2b"), Hex("#ffa928"), Hex("#ffd94a"), Hex("#fff3a0") };
            Color Ramp(float k) { k = Mathf.Clamp01(k) * 3f; int i = Mathf.Min(2, (int)k); return Color.Lerp(ramp[i], ramp[i + 1], k - i); }
            var mid = Logo.Middle;
            var light = new Vector3(-0.45f, 0.72f, 0.55f).normalized;
            var px = new Color[W * H];
            Color Over(Color under, Color over, float a)
            {
                a = Mathf.Clamp01(a) * over.a;
                float outA = a + under.a * (1f - a);
                if (outA <= 1e-5f) return new Color(over.r, over.g, over.b, 0f);
                var c = Color.Lerp(under, over, a / outA);
                c.a = outA;
                return c;
            }
            float Smooth(float a, float b, float x) { float k = Mathf.Clamp01((x - a) / (b - a)); return k * k * (3f - 2f * k); }
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    float at = D(x, y);
                    // A warm glow behind everything.
                    var c = new Color(1f, 0.5f, 0.2f, 0.42f * Mathf.Exp(-Mathf.Max(0f, at - 20f) / 34f) * Smooth(105f, 40f, at));
                    // The letters' thick side, seen from a little above, and the dark line round it all.
                    float deep = at;
                    for (int s = 4; s <= 24; s += 2) deep = Mathf.Min(deep, D(x, y + s));
                    c = Over(c, outline, 0.5f - (deep - 15f) / 1.6f);
                    c = Over(c, side, 0.5f - deep / 1.6f);
                    // The front: a bevel worked out from how far each point is from the letter's edge.
                    if (at < 2f)
                    {
                        float fat = Fat * U, k = Mathf.Clamp01(-at / (fat * 0.8f));
                        var g = new Vector2(D(x + 3, y) - D(x - 3, y), D(x, y + 3) - D(x, y - 3)) / 6f;
                        float lean = Mathf.Pow(1f - k, 1.5f) * 0.92f;
                        var n = new Vector3(g.x * lean, g.y * lean, 1f);
                        n.z = Mathf.Sqrt(Mathf.Max(0.05f, 1f - lean * lean * Mathf.Min(1f, g.sqrMagnitude)));
                        n.Normalize();
                        // Each word goes from light at the top to orange at the bottom.
                        float row = y > mid.y + Below * 0.5f * U ? mid.y + Below * U : mid.y;
                        var face = Ramp((y - row) / (U * 1.24f) + 0.5f);
                        float lit = Mathf.Max(0f, Vector3.Dot(n, light));
                        var front = face * Mathf.Lerp(0.8f, 1.14f, lit);
                        // Light coming through from below, and a wet shine on top.
                        front = Color.Lerp(front, Hex("#ff8f4a"), Smooth(0.2f, 0.9f, -n.y) * 0.45f);
                        float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(n, (light + Vector3.forward).normalized)), 46f);
                        front = Color.Lerp(front, new Color(1f, 1f, 0.94f), Mathf.Clamp01(spec * 0.95f));
                        front.a = 1f;
                        c = Over(c, front, 0.5f - at / 1.6f);
                    }
                    px[y * W + x] = c;
                }
            });
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            File.WriteAllBytes(MenuArtDir + "/Logo.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}

using System.Linq;
using System.Collections.Generic;
using System.IO;
using Spork.Cell;
using Spork.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.EditorTools
{
    /// Builds the cell stage's materials, post-processing and scene, and renders preview screenshots.
    /// Menu: Spork > Build Cell Stage / Render Previews. Batchmode: -executeMethod Spork.EditorTools.SporkBuilder.BuildAll
    public static partial class SporkBuilder
    {
        const string Root = "Assets/Spork";
        const string ScenePath = Root + "/Scenes/CellStage.unity";

        [MenuItem("Spork/Build Cell Stage")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Settings");
            AssetDatabase.Refresh();

            var seaweedTex = ImportSprite(Root + "/Art/Food/Seaweed.png");
            var meatTex = ImportSprite(Root + "/Art/Food/Meat.png");
            // Obstacles: Obstacle 1 is the bubble (made perfectly round from the drawing), Obstacle 2 the snowflake.
            Roundify(Root + "/Art/Obstacles/Obstacle1.png", Root + "/Art/Obstacles/Bubble.png");
            AssetDatabase.ImportAsset(Root + "/Art/Obstacles/Bubble.png");
            var bubbleTex = ImportSprite(Root + "/Art/Obstacles/Bubble.png");
            var snowTex = ImportSprite(Root + "/Art/Obstacles/Obstacle2.png");
            // Obstacle 3 is the stone, Obstacle 4 the shell.
            // (The drawings are copied with any plain background made see-through, so a white page doesn't show.)
            ClearBackground(Root + "/Art/Obstacles/Obstacle3.png", Root + "/Art/Obstacles/Stone.png");
            ClearBackground(Root + "/Art/Obstacles/Obstacle4.png", Root + "/Art/Obstacles/Shell.png");
            AssetDatabase.ImportAsset(Root + "/Art/Obstacles/Stone.png");
            AssetDatabase.ImportAsset(Root + "/Art/Obstacles/Shell.png");
            var stoneTex = ImportSprite(Root + "/Art/Obstacles/Stone.png");
            var shellTex = ImportSprite(Root + "/Art/Obstacles/Shell.png");
            var spriteShader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/SporkSprite.shader");
            var bubbleMat = Mat("Bubble", spriteShader, m =>
            {
                m.SetTexture("_BaseMap", bubbleTex);
                m.SetFloat("_WaveAmp", 0f);
                m.SetFloat("_ShadeStrength", 1.4f);
                m.SetFloat("_Highlight", 0.35f);
            });
            var snowMat = Mat("Snowflake", spriteShader, m =>
            {
                // Sways like the seaweed, but all over rather than from a root.
                m.SetTexture("_BaseMap", snowTex);
                m.SetFloat("_WaveAmp", 0.035f);
                m.SetFloat("_WaveFreq", 5f);
                m.SetFloat("_WaveSpeed", 1.4f);
                m.SetFloat("_WaveRoot", 0f);
                m.SetFloat("_ShadeStrength", 1.4f);
                m.SetFloat("_Highlight", 0.35f);
            });
            var stoneMat = Mat("Stone", spriteShader, m =>
            {
                // A rough, matt stone: deep shading and dark edges, hardly any shine.
                m.SetTexture("_BaseMap", stoneTex);
                m.SetFloat("_WaveAmp", 0f);
                m.SetFloat("_ShadeStrength", 2.4f);
                m.SetFloat("_ShadeRadius", 0.022f);
                m.SetFloat("_Highlight", 0.12f);
                m.SetFloat("_RimDark", 0.42f);
                m.SetColor("_ShadowColor", new Color(0f, 0.1f, 0.13f, 0.45f));
            });
            var shellMat = Mat("Shell", spriteShader, m =>
            {
                // A smooth shell: rounded shading and a bright shine.
                m.SetTexture("_BaseMap", shellTex);
                m.SetFloat("_WaveAmp", 0f);
                m.SetFloat("_ShadeStrength", 2.1f);
                m.SetFloat("_ShadeRadius", 0.018f);
                m.SetFloat("_Highlight", 0.55f);
                m.SetFloat("_RimDark", 0.36f);
                m.SetColor("_ShadowColor", new Color(0f, 0.1f, 0.13f, 0.45f));
            });
            AssetDatabase.DeleteAsset(Root + "/Materials/Obstacle1.mat");
            AssetDatabase.DeleteAsset(Root + "/Materials/Obstacle2.mat");

            var sprite = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/SporkSprite.shader");

            var seaweed = Mat("Seaweed", sprite, m =>
            {
                m.SetTexture("_BaseMap", seaweedTex);
                m.SetFloat("_WaveAmp", 0.065f);
                m.SetFloat("_WaveFreq", 7f);
                m.SetFloat("_WaveSpeed", 2f);
                m.SetFloat("_WaveRoot", 0.14f);
                m.SetFloat("_ShadeStrength", 1.5f);
            });
            var meat = Mat("Meat", sprite, m =>
            {
                m.SetTexture("_BaseMap", meatTex);
                m.SetFloat("_WaveAmp", 0f);
                m.SetFloat("_ShadeStrength", 1.7f);
                m.SetFloat("_Highlight", 0.4f);
            });
            MakeSeaMaterials();
            var (body, nucleus, part, glow) = MakeCellMaterials();
            FinishBubble();
            var blob = Mat("OceanShape", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/SoftBlob.shader"), m => m.SetColor("_BaseColor", new Color(0f, 0.1f, 0.15f, 0.5f)));
            AssetDatabase.DeleteAsset(Root + "/Materials/Seabed.mat");
            AssetDatabase.DeleteAsset(Root + "/Materials/Rock.mat");

            var menuArt = MakeMenuMaterials();
            var profile = Profile();
            var icons = RenderPartIcons(part, glow);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Decor.Water;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 10f, -8f), Quaternion.Euler(52f, 0f, 0f));

            var lightGo = new GameObject("Sun through water");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.86f);
            light.intensity = 1.35f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.55f;
            lightGo.transform.rotation = Quaternion.Euler(58f, -35f, 0f);

            var volGo = new GameObject("Post processing");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            var gameGo = new GameObject("Cell stage");
            var game = gameGo.AddComponent<CellStageGame>();
            game.seaweedMaterial = seaweed;
            game.meatMaterial = meat;
            game.bubbleMaterial = bubbleMat;
            game.snowflakeMaterial = snowMat;
            game.stoneMaterial = stoneMat;
            game.shellMaterial = shellMat;
            game.bodyMaterial = body;
            game.nucleusMaterial = nucleus;
            game.partMaterial = part;
            game.glowMaterial = glow;
            game.blobMaterial = blob;
            game.partIcons = icons;
            UseMenuArt(game, menuArt);

            Decor.Atmosphere(cam);
            EditorSceneManager.SaveScene(scene, ScenePath);
            // The main menu comes first in the build: the game opens on it.
            BuildMenuScene(menuArt);
            UseBuildOrder();
            PlayFromMenu.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built " + ScenePath);
            // The fish stage uses the same post-processing profile, which was just made again.
            BuildFishStage();
            BuildCreatureStage();
            BuildTribeStage();
            BuildWarStage();
        }

        /// Renders a picture of every cell part for the editor's tiles, into Art/Parts/<id>.png.
        /// Replace any of these PNGs with your own drawing (same file name) to change its tile.
        static Texture2D[] RenderPartIcons(Material part, Material glow)
        {
            string dir = Root + "/Art/Parts";
            Directory.CreateDirectory(dir);
            CellAssets.part = part;
            CellAssets.glow = glow;

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.58f, 0.62f);

            var key = new GameObject("key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.35f;
            key.color = new Color(1f, 0.97f, 0.9f);
            key.transform.rotation = Quaternion.Euler(38f, -140f, 0f);
            var rim = new GameObject("rim").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.5f;
            rim.color = new Color(0.6f, 0.85f, 1f);
            rim.transform.rotation = Quaternion.Euler(20f, 60f, 0f);

            var cam = new GameObject("icon camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Spork.UI.UiKit.Well;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var view = new Vector3(0.7f, 0.62f, 0.95f).normalized;
            foreach (var def in PartCatalog.All)
            {
                var root = PartFactory.Build(def, null);
                var renderers = root.GetComponentsInChildren<Renderer>();
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float dist = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.95f;
                cam.transform.position = b.center + view * dist;
                cam.transform.LookAt(b.center);
                Render(cam, Path.GetFullPath(dir + "/" + def.id + ".png"), 256, 256);
                Object.DestroyImmediate(root);
            }

            AssetDatabase.Refresh();
            var list = new System.Collections.Generic.List<Texture2D>();
            foreach (var def in PartCatalog.All)
            {
                string path = dir + "/" + def.id + ".png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.sRGBTexture = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
                list.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            return list.ToArray();
        }

        /// Makes a hand-drawn round outline perfectly round: for each direction, stretches the drawing so its outer
        /// edge lands on one circle. The strokes and highlights keep their hand-drawn look.
        /// Makes a drawing's plain background see-through: fills in from the edges over every pixel close to the corner
        /// colour (like a paint bucket), so the colours inside the outline stay, and softens the pixels along the outline.
        /// A drawing that is already see-through is copied as it is.
        static void ClearBackground(string srcPath, string dstPath)
        {
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(srcPath));
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            var bg = px[0];
            if (bg.a > 0.5f)
            {
                float Near(Color c) => Mathf.Max(Mathf.Abs(c.r - bg.r), Mathf.Max(Mathf.Abs(c.g - bg.g), Mathf.Abs(c.b - bg.b)));
                var outside = new bool[w * h];
                var todo = new Stack<int>();
                for (int x = 0; x < w; x++) { todo.Push(x); todo.Push((h - 1) * w + x); }
                for (int y = 0; y < h; y++) { todo.Push(y * w); todo.Push(y * w + w - 1); }
                while (todo.Count > 0)
                {
                    int i = todo.Pop();
                    if (outside[i] || Near(px[i]) > 0.06f) continue;
                    outside[i] = true;
                    int x = i % w, y = i / w;
                    if (x > 0) todo.Push(i - 1);
                    if (x < w - 1) todo.Push(i + 1);
                    if (y > 0) todo.Push(i - w);
                    if (y < h - 1) todo.Push(i + w);
                }
                var outPx = new Color[w * h];
                for (int i = 0; i < w * h; i++)
                {
                    var c = px[i];
                    if (outside[i]) c.a = 0f;
                    else
                    {
                        // A pixel on the outline, next to the background, is part background: fade it by how close it is.
                        int x = i % w, y = i / w;
                        bool edge = (x > 0 && outside[i - 1]) || (x < w - 1 && outside[i + 1]) || (y > 0 && outside[i - w]) || (y < h - 1 && outside[i + w]);
                        if (edge) c.a *= Mathf.Clamp01(Near(c) / 0.25f + 0.35f);
                    }
                    outPx[i] = c;
                }
                px = outPx;
            }
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels(px);
            dst.Apply();
            File.WriteAllBytes(dstPath, dst.EncodeToPNG());
        }

        static void Roundify(string srcPath, string dstPath)
        {
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(srcPath));
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            int minX = w, maxX = 0, minY = h, maxY = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a > 0.3f) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
            var c = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);

            // Outer edge distance in each of 360 directions, smoothed.
            const int B = 360;
            var edge = new float[B];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a <= 0.3f) continue;
                    var d = new Vector2(x, y) - c;
                    int b = ((int)(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg) + 360) % B;
                    edge[b] = Mathf.Max(edge[b], d.magnitude);
                }
            var smooth = new float[B];
            for (int b = 0; b < B; b++)
            {
                float s = 0f; int n = 0;
                for (int k = -6; k <= 6; k++) { float e = edge[(b + k + B) % B]; if (e > 0f) { s += e; n++; } }
                smooth[b] = n > 0 ? s / n : 0f;
            }
            var sorted = (float[])smooth.Clone();
            System.Array.Sort(sorted);
            float target = sorted[B / 2];

            var outPx = new Color[w * h];
            var centre = new Vector2(w * 0.5f, h * 0.5f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var d = new Vector2(x, y) - centre;
                    float r = d.magnitude;
                    int b = ((int)(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg) + 360) % B;
                    float scale = smooth[b] > 0f ? smooth[b] / target : 1f;
                    var s = c + (r > 0f ? d / r : Vector2.zero) * r * scale;
                    outPx[y * w + x] = s.x < 0 || s.y < 0 || s.x >= w - 1 || s.y >= h - 1 ? Color.clear : src.GetPixelBilinear((s.x + 0.5f) / w, (s.y + 0.5f) / h);
                }
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels(outPx);
            dst.Apply();
            File.WriteAllBytes(dstPath, dst.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);
        }

        static Texture2D ImportSprite(string path)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.sRGBTexture = true;
            ti.maxTextureSize = 512;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Mat(string name, Shader shader, System.Action<Material> setup)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
        }

        static VolumeProfile Profile()
        {
            string path = Root + "/Settings/CellStagePost.asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);

            var bloom = p.Add<Bloom>(true);
            bloom.intensity.Override(0.9f);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.72f);
            var vignette = p.Add<Vignette>(true);
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.01f, 0.1f, 0.12f));
            var grade = p.Add<ColorAdjustments>(true);
            grade.postExposure.Override(0.15f);
            grade.contrast.Override(14f);
            grade.saturation.Override(12f);
            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            foreach (var c in p.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, p);
            }
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        // ---------- Previews ----------

        [MenuItem("Spork/Render Previews")]
        /// Check: in the editor, a ray at each part's own mesh picks that part, empty water picks nothing,
        /// and a part's hit area grows and shrinks with its size.
        public static void CheckHitboxes()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            game.OpenEditor();
            var body = game.editor.Body;
            body.Animate(0f);
            int fails = 0;

            // Straight down onto each part's pieces: the part itself must be picked.
            foreach (var tag in body.GetComponentsInChildren<PartHit>())
            {
                var r = tag.GetComponentInChildren<MeshRenderer>();
                var c = r.bounds.center;
                var hit = body.PartUnder(new Ray(c + Vector3.up * 20f, Vector3.down));
                bool ok = hit != null && hit.uid == tag.uid;
                Debug.Log($"[Spork] aim at {body.design.Find(tag.uid).id}#{tag.uid}: picked {(hit != null ? hit.id + "#" + hit.uid : "nothing")} {(ok ? "ok" : "WRONG")}");
                if (!ok) fails++;
            }

            var empty = body.PartUnder(new Ray(body.transform.position + new Vector3(4f, 20f, 0f), Vector3.down));
            Debug.Log("[Spork] aim at empty water: " + (empty == null ? "nothing ok" : "picked " + empty.id + " WRONG"));
            if (empty != null) fails++;

            // Count how much of a grid over the cell picks the tail, small and then big.
            var tail = body.design.parts.Find(q => q.id == "flagellum");
            int Area()
            {
                body.Build(body.design);
                body.Animate(0f);
                int n = 0;
                for (float x = -3f; x <= 3f; x += 0.05f)
                    for (float z = -5f; z <= 5f; z += 0.05f)
                    {
                        var h = body.PartUnder(new Ray(body.transform.position + new Vector3(x, 20f, z), Vector3.down));
                        if (h != null && h.uid == tail.uid) n++;
                    }
                return n;
            }
            tail.scale = 0.6f; int small = Area();
            tail.scale = 1f; int normal = Area();
            tail.scale = 1.6f; int big = Area();
            bool grows = small < normal && normal < big;
            Debug.Log($"[Spork] tail hit area at 0.6x/1x/1.6x: {small}/{normal}/{big} {(grows ? "ok" : "WRONG")}");
            if (!grows) fails++;
            Debug.Log("[Spork] hitbox check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: food at the mouth is eaten; food touching the side or back of the body is not.
        public static void CheckEating()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var player = game.player;
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            player.body.Animate(0f);
            var tryEat = typeof(PlayerCell).GetMethod("TryEat", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int fails = 0;

            bool Eats(FoodKind kind, Vector3 at)
            {
                foreach (var f in game.food.items) f.gameObject.SetActive(false);
                var food = game.food.items.Find(x => x.kind == kind);
                food.gameObject.SetActive(true);
                food.eaten = false;
                food.transform.position = at;
                tryEat.Invoke(player, new object[] { game });
                return food.eaten;
            }

            Vector3 tip = default;
            foreach (var m in player.body.MouthTips()) { tip = m.tip; break; }
            tip.y = 0f;
            float r = player.body.Radius * player.transform.localScale.x;
            var cases = new (string name, FoodKind kind, Vector3 at, bool expect)[]
            {
                ("seaweed at the mouth", FoodKind.Plant, tip + Vector3.forward * 0.3f, true),
                ("meat at the mouth", FoodKind.Meat, tip + Vector3.forward * 0.3f, true),
                ("seaweed touching the side", FoodKind.Plant, new Vector3(r * 0.95f, 0f, 0f), false),
                ("meat touching the back", FoodKind.Meat, new Vector3(0f, 0f, -r * 0.95f), false),
            };
            foreach (var c in cases)
            {
                bool got = Eats(c.kind, c.at);
                Debug.Log($"[Spork] {c.name}: {(got ? "eaten" : "not eaten")} {(got == c.expect ? "ok" : "WRONG")}");
                if (got != c.expect) fails++;
            }
            Debug.Log("[Spork] eating check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: food the body runs into is pushed outside it and drifts off, and the cell loses some speed;
        /// the editor won't close without a mouth, and closes once one is added.
        public static void CheckShoveAndMouth()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }

            // A piece of meat overlapping the right side of the cell, which is swimming right into it.
            var player = game.player;
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var x in game.food.items) x.gameObject.SetActive(false);
            var food = game.food.items.Find(x => x.kind == FoodKind.Meat);
            food.gameObject.SetActive(true);
            food.transform.position = new Vector3(player.body.W * 0.9f, 0f, 0f);
            var velField = typeof(PlayerCell).GetField("velocity", Any);
            velField.SetValue(player, new Vector3(3f, 0f, 0f));
            typeof(PlayerCell).GetMethod("Shove", Any).Invoke(player, new object[] { game });
            var v = (Vector3)velField.GetValue(player);
            float gap = food.transform.position.x - player.transform.position.x;
            Debug.Log($"[Spork] after bump: food {gap:0.00} from cell centre (needs >= {player.body.W + food.Radius - 0.01f:0.00}), cell speed {v.x:0.00} (was 3), food drift {food.drift.x:0.00}");
            Expect("food pushed outside the body", gap >= player.body.W + food.Radius - 0.01f);
            Expect("cell slowed by the push", v.x < 3f && v.x > 0.5f);
            Expect("food drifts away", food.drift.x > 0f);
            Expect("food not eaten by the side of the body", !food.eaten);

            // Editor: take every mouth off, press Done.
            game.OpenEditor();
            var editor = game.editor;
            var working = (CellDesign)typeof(Spork.UI.CellEditor).GetField("working", Any).GetValue(editor);
            working.parts.RemoveAll(p => PartCatalog.Get(p.id).group == PartGroup.Mouth);
            var close = typeof(Spork.UI.CellEditor).GetMethod("Close", Any);
            close.Invoke(editor, null);
            Expect("Done with no mouth keeps the editor open", editor.IsOpen);
            working.Add("sieve", 0f, 1f);
            close.Invoke(editor, null);
            Expect("Done with a mouth closes the editor", !editor.IsOpen);
            Debug.Log("[Spork] shove and mouth check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: creature sizes and counts, a hunter's bite, spikes hurting the biter, swallowing a small creature,
        /// meat from a dead creature, and the editor's creature mode. Uses creatures in memory only (no file is written).
        /// Also saves previews of creatures in the pool and the creature maker.
        public static void CheckCreatures()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }

            CellDesign Make(string name, string mouth, Color col, params string[] extra)
            {
                var d = new CellDesign { name = name, bodyColor = col };
                d.Add(mouth, 0f);
                d.Add("flagellum", 180f);
                d.Add("eye", 30f);
                foreach (var x in extra) d.Add(x, 90f);
                return d;
            }
            var grazer = new CreatureEntry { design = Make("Driftlet", "sieve", new Color(0.6f, 0.85f, 0.4f, 0.62f)), size = CreatureSize.Small };
            var hunter = new CreatureEntry { design = Make("Gnasher", "jaw", new Color(0.9f, 0.45f, 0.4f, 0.62f), "spike"), size = CreatureSize.Normal };
            var giant = new CreatureEntry { design = Make("Leviathan", "jaw", new Color(0.55f, 0.4f, 0.85f, 0.62f), "spark"), size = CreatureSize.Big };
            var upstairs = new CreatureEntry { design = Make("Kelp lurker", "jaw", new Color(0.3f, 0.6f, 0.5f, 0.62f)), size = CreatureSize.Normal, zone = 1 };
            CreatureLibrary.UseForNow(new List<CreatureEntry> { grazer, hunter, giant, upstairs });

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Random.InitState(3);
            game.BuildWorld();
            var cam = game.cam.Cam;
            var player = game.player;
            var spawner = game.creatures;

            int Count(CreatureEntry e) => spawner.creatures.FindAll(c => c.entry == e).Count;
            float ScaleOf(CreatureEntry e) => spawner.creatures.Find(c => c.entry == e).Scale;
            Debug.Log($"[Spork] spawned: small {Count(grazer)} at {ScaleOf(grazer)}x, normal {Count(hunter)} at {ScaleOf(hunter)}x, big {Count(giant)} at {ScaleOf(giant)}x");
            var bigs = spawner.creatures.FindAll(c => c.entry == giant);
            float minApart = float.MaxValue;
            for (int i = 0; i < bigs.Count; i++)
                for (int j = i + 1; j < bigs.Count; j++) minApart = Mathf.Min(minApart, (bigs[i].transform.position - bigs[j].transform.position).magnitude);
            Debug.Log($"[Spork] big cells: {string.Join(", ", bigs.ConvertAll(b => b.transform.position.ToString("0")))}; closest two are {minApart:0} apart");
            Expect("big cells start far apart round the edge", bigs.Count == CreatureLibrary.SpawnCount(CreatureSize.Big) && minApart > 2f * PlayerCell.ArenaRadius * 0.8f * Mathf.Sin(Mathf.PI / bigs.Count) - 1f);
            Expect("sizes are 0.4x, 1x and 3x", Mathf.Approximately(ScaleOf(grazer), 0.4f) && Mathf.Approximately(ScaleOf(hunter), 1f) && Mathf.Approximately(ScaleOf(giant), 3f));
            int nSmall = CreatureLibrary.SpawnCount(CreatureSize.Small), nNormal = CreatureLibrary.SpawnCount(CreatureSize.Normal), nBig = CreatureLibrary.SpawnCount(CreatureSize.Big);
            Expect($"{nSmall} small, {nNormal} normal, {nBig} big, more than before (5, 3, 3)", Count(grazer) == nSmall && Count(hunter) == nNormal && Count(giant) == nBig && nSmall > 5 && nNormal > 3 && nBig > 3);
            Expect("a creature made for the next level is not in the Tide pool", Count(upstairs) == 0);
            int wildMeat = game.food.items.FindAll(x => x.kind == FoodKind.Meat && !x.dropped).Count;
            int wildPlants = game.food.items.FindAll(x => x.kind == FoodKind.Plant).Count;
            Debug.Log($"[Spork] food in the pool: {wildPlants} seaweed, {wildMeat} meat");
            Expect("meat is rare in the wild (no more than one piece for every 7 seaweed)", wildMeat * 7 <= wildPlants && wildPlants >= 80);

            // Line a creature up so its mouth tip sits on the player's centre.
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            void MouthOnPlayer(CreatureCell c)
            {
                c.transform.SetPositionAndRotation(new Vector3(0f, 0f, -20f), Quaternion.identity);
                c.body.Animate(0f);
                Vector3 tip = default;
                foreach (var m in c.body.MouthTips()) { tip = m.tip; break; }
                c.transform.position += player.transform.position - new Vector3(tip.x, 0f, tip.z);
            }
            var bite = typeof(CreatureCell).GetMethod("BitePlayer", Any);
            var biteReady = typeof(CreatureCell).GetField("biteReady", Any);
            var h = spawner.creatures.Find(c => c.entry == hunter);
            MouthOnPlayer(h);
            float before = player.health;
            bite.Invoke(h, new object[] { game, player, 1f });
            Debug.Log($"[Spork] hunter bite: player health {before:0} -> {player.health:0}");
            Expect("a hunter's bite takes exactly a quarter", Mathf.Approximately(player.health, before - 25f));
            {
                // Getting hit makes the cell jump and shake hard, then settle.
                var pb = player.body;
                float hit = pb.hitAt;
                var (jSway, jStretch) = pb.Wiggle(hit + 0.03f);
                float jumpAngle = Quaternion.Angle(jSway, Quaternion.Euler(0f, 0f, 0f));
                Debug.Log($"[Spork] hit jolt: shakes {jumpAngle:0} degrees, pops to {jStretch.y:0.00} high");
                Expect("a bitten cell jumps and shakes, then settles", Mathf.Approximately(hit, Time.time) && jumpAngle > 12f && jStretch.y > 1.05f
                    && pb.HitShake(hit + CellBody.HitTime + 0.1f) == 0f);
            }

            // Give the player a spike on its right side. Spikes beat mouths: biting the spike does nothing to the player
            // and hurts the hunter; biting where there is no spike still hurts the player.
            var spiky = CellDesign.Starter();
            spiky.Add("spike", 90f);
            player.Apply(spiky);
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            player.body.Animate(0f);
            var spikeGo = player.body.PartModel(spiky.parts.Find(q => q.id == "spike").uid);
            var spikePoint = spikeGo.position + spikeGo.forward * 0.25f;
            player.Heal();
            biteReady.SetValue(h, 0f);
            float hBefore = h.health;
            h.transform.SetPositionAndRotation(new Vector3(0f, 0f, -20f), Quaternion.identity);
            h.body.Animate(0f);
            Vector3 htip = default;
            foreach (var m in h.body.MouthTips()) { htip = m.tip; break; }
            h.transform.position += new Vector3(spikePoint.x - htip.x, 0f, spikePoint.z - htip.z);
            bite.Invoke(h, new object[] { game, player, 1f });
            Debug.Log($"[Spork] bite on the spike: player health {player.health:0} (was 100), hunter health {hBefore:0} -> {h.health:0}");
            Expect("biting a spike does nothing to the player", Mathf.Approximately(player.health, 100f));
            Expect("biting a spike hurts the biter", h.health < hBefore);
            var awayFromPlayer = h.transform.position - player.transform.position; awayFromPlayer.y = 0f;
            Debug.Log($"[Spork] spiked hunter: speed {h.velocity.magnitude:0.0}, heading away {Vector3.Dot(h.velocity.normalized, awayFromPlayer.normalized):0.00}, jumping {h.Jumping}");
            Expect("a spiked creature jumps back, away from the spike", h.Jumping && h.velocity.magnitude >= CreatureCell.SpikeJump * 0.9f && Vector3.Dot(h.velocity.normalized, awayFromPlayer.normalized) > 0.9f);
            var facing = h.transform.forward;
            var hUpd = typeof(CreatureCell).GetMethod("Update", Any);
            hUpd.Invoke(h, null);
            Expect("it keeps facing the same way while it flies back", Vector3.Dot(facing, h.transform.forward) > 0.999f);
            h.velocity = Vector3.zero;
            typeof(CreatureCell).GetField("jumpUntil", Any).SetValue(h, 0f);
            biteReady.SetValue(h, 0f);
            MouthOnPlayer(h);
            bite.Invoke(h, new object[] { game, player, 1f });
            Debug.Log($"[Spork] bite away from the spike: player health {player.health:0}");
            Expect("biting away from the spike still hurts", player.health < 100f);

            // Notice range: the big hunter ignores the player 15 away, chases at 10, and leaves a fresh cell alone.
            var big = spawner.creatures.Find(c => c.entry == giant);
            var upd = typeof(CreatureCell).GetMethod("Update", Any);
            var chasingF = typeof(CreatureCell).GetField("chasing", Any);
            bool ChasesFrom(float d, float safeUntil)
            {
                game.safeUntil = safeUntil;
                chasingF.SetValue(big, false);
                big.transform.position = player.transform.position + new Vector3(0f, 0f, d);
                upd.Invoke(big, null);
                return (bool)chasingF.GetValue(big);
            }
            Expect("big hunter ignores the player 20 away", !ChasesFrom(20f, -1f));
            Expect("big hunter chases the player 14 away", ChasesFrom(14f, -1f));
            float bh = big.health;
            big.Hurt(Combat.SpikeDamage, player.transform.position);
            Expect("big hunter keeps coming after being spiked", (float)typeof(CreatureCell).GetField("fleeUntil", Any).GetValue(big) <= Time.time && big.health < bh);
            Expect("hunters leave a freshly spawned cell alone", !ChasesFrom(6f, Time.time + 5f));

            // The player swallows a small creature whole with a meat mouth.
            var jawPlayer = CellDesign.Starter();
            jawPlayer.parts.RemoveAll(p => p.id == "siphon");
            jawPlayer.Add("jaw", 0f);
            player.Apply(jawPlayer);
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            player.body.Animate(0f);
            Vector3 ptip = default;
            foreach (var m in player.body.MouthTips()) { ptip = m.tip; break; }
            var small = spawner.creatures.Find(c => c.entry == grazer);
            small.transform.position = new Vector3(ptip.x, 0f, ptip.z);
            int dnaBefore = game.dna;
            int dropsBefore = game.food.items.FindAll(x => x.dropped && x.gameObject.activeSelf).Count;
            typeof(PlayerCell).GetMethod("BiteCreatures", Any).Invoke(player, new object[] { game });
            Expect("swallowing a small cell drops no meat", game.food.items.FindAll(x => x.dropped && x.gameObject.activeSelf).Count == dropsBefore);
            Debug.Log($"[Spork] swallow: DNA {dnaBefore} -> {game.dna}, small creatures left {Count(grazer)}");
            Expect("a small creature is swallowed whole", Count(grazer) == nSmall - 1 && game.dna == dnaBefore + game.meatDna);

            // Killing the big one leaves meat where it died.
            var g = spawner.creatures.Find(c => c.entry == giant);
            var at = new Vector3(20f, 0f, 0f);
            g.transform.position = at;
            g.Hurt(99999f, Vector3.zero);
            int near = game.food.items.FindAll(f => f.kind == FoodKind.Meat && f.gameObject.activeSelf && (f.transform.position - at).magnitude < 5f).Count;
            Debug.Log($"[Spork] big creature died: {near} meat pieces nearby, big creatures left {Count(giant)}");
            Expect("a dead creature drops meat", near >= 4 && Count(giant) == nBig - 1);

            // Previews: the pool with creatures, then the maker.
            spawner.Rebuild();
            player.Apply(CellDesign.Starter());
            player.transform.SetPositionAndRotation(new Vector3(1.5f, 0f, 2f), Quaternion.Euler(0f, 25f, 0f));
            var spots = new[] { new Vector3(-3f, 0f, 4.5f), new Vector3(5.5f, 0f, 5f), new Vector3(-5.5f, 0f, -1f), new Vector3(4.5f, 0f, -2.5f), new Vector3(-1f, 0f, -4f), new Vector3(9f, 0f, 9f), new Vector3(-9f, 0f, 7f), new Vector3(0f, 0f, 12f), new Vector3(-13f, 0f, 0f) };
            for (int i = 0; i < spawner.creatures.Count && i < spots.Length; i++)
            {
                spawner.creatures[i].transform.SetPositionAndRotation(spots[i] + player.transform.position, Quaternion.Euler(0f, i * 70f, 0f));
                spawner.creatures[i].body.Animate(i);
            }
            var bigOne = spawner.creatures.Find(c => c.entry == giant);
            bigOne.transform.position = player.transform.position + new Vector3(-8f, 0f, 7f);
            game.cam.Snap();
            game.food.FaceAll(cam);
            UiKit_Capture(game.hud.Canvas, cam);
            player.health = 75f;
            game.hud.SetHealth(0.75f);
            game.hud.Refresh();
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(cam, Path.Combine(outDir, "7-creatures.png"));

            game.OpenMaker();
            UiKit_Capture(game.maker.Canvas, cam);
            Render(cam, Path.Combine(outDir, "8-maker.png"));

            // Editor creature mode: pick Big, rename, Done hands back the edited creature.
            CreatureEntry got = null;
            game.EditCreature(hunter, e => got = e);
            var editor = game.editor;
            Expect("editor is in creature mode", editor.CreatureMode);
            typeof(Spork.UI.CellEditor).GetMethod("SetSize", Any).Invoke(editor, new object[] { CreatureSize.Big });
            ((CellDesign)typeof(Spork.UI.CellEditor).GetField("working", Any).GetValue(editor)).name = "Big Gnasher";
            UiKit_Capture(editor.Canvas, cam);
            editor.Body.Animate(1f);
            Render(cam, Path.Combine(outDir, "9-creature-editor.png"));
            typeof(Spork.UI.CellEditor).GetMethod("Close", Any).Invoke(editor, null);
            Debug.Log($"[Spork] creature editor returned: {(got != null ? got.design.name + ", " + got.size : "nothing")}");
            Expect("creature mode saves name and size", got != null && got.size == CreatureSize.Big && got.design.name == "Big Gnasher" && !editor.CreatureMode);

            // lvlup: fills the bar to the next zone and gives some DNA.
            game.mode = CellStageGame.Mode.Swimming;
            game.progress = 0.1f;
            int dnaNow = game.dna;
            game.LevelUp();
            Debug.Log($"[Spork] lvlup: progress {game.progress:0.000}, DNA {dnaNow} -> {game.dna}, mode {game.mode}");
            Expect("lvlup reaches the next zone", Zones.At(game.progress) == 1 && game.dna == dnaNow + CellStageGame.LevelUpDna && game.mode == CellStageGame.Mode.Transition);

            // Each part of the bar takes its own number of foods, whatever they are.
            {
                var snack = game.food.items.First(f => f.kind == FoodKind.Plant);
                int dnaKeep = game.dna;
                var took = new List<int>();
                for (int z = 0; z < Zones.All.Length; z++)
                {
                    game.zone = z;
                    game.progress = z / (float)Zones.All.Length;
                    int n = 0;
                    while (n < 50)
                    {
                        game.mode = CellStageGame.Mode.Swimming;
                        snack.eaten = false;
                        snack.gameObject.SetActive(true);
                        snack.kind = n % 2 == 0 ? FoodKind.Plant : FoodKind.Meat;
                        game.Eat(snack);
                        n++;
                        if (game.mode == CellStageGame.Mode.Transition || game.progress >= 1f) break;
                    }
                    took.Add(n);
                }
                snack.kind = FoodKind.Plant;
                game.dna = dnaKeep;
                Debug.Log("[Spork] food to fill each part of the bar: " + string.Join(", ", took));
                Expect("the four parts take 10, 15, 15 and 20 food", took.SequenceEqual(new[] { 10, 15, 15, 20 }) && game.progress == 1f);
            }

            // lvld: typing it takes the cell straight down a zone, with no swim animation; nothing happens in the first zone.
            var onTyped = typeof(CellStageGame).GetMethod("OnTyped", Any);
            void TypeCode(string code) { foreach (var ch in code) onTyped.Invoke(game, new object[] { ch }); }
            game.mode = CellStageGame.Mode.Swimming;
            game.zone = 2;
            game.progress = 0.75f;
            int dnaDown = game.dna;
            TypeCode(CellStageGame.LevelDownCode);
            Debug.Log($"[Spork] lvld from zone 2: zone {game.zone}, progress {game.progress:0.000}, DNA {dnaDown} -> {game.dna}, mode {game.mode}");
            Expect("lvld takes the cell down a zone straight away", game.zone == 1 && Zones.At(game.progress) == 1
                && Mathf.Approximately(game.progress, 1f / Zones.All.Length) && game.dna == dnaDown && game.mode == CellStageGame.Mode.Swimming);
            TypeCode(CellStageGame.LevelDownCode);
            TypeCode(CellStageGame.LevelDownCode);
            Expect("and stops at the first zone", game.zone == 0 && game.progress == 0f && game.mode == CellStageGame.Mode.Swimming);

            // Big cells sway much less than the rest as they swim.
            var heavyCell = game.creatures.creatures.Find(c => c != null && c.entry.size == CreatureSize.Big);
            var smallOne = game.creatures.creatures.Find(c => c != null && c.entry.size != CreatureSize.Big);
            float MaxSway(CellBody b)
            {
                float old = b.swim, most = 0f;
                b.swim = 1f;
                for (float t = 0f; t < 1f; t += 0.02f) most = Mathf.Max(most, Quaternion.Angle(Quaternion.identity, b.Wiggle(t).sway));
                b.swim = old;
                return most;
            }
            if (heavyCell != null && smallOne != null)
            {
                float bs = MaxSway(heavyCell.body), ss = MaxSway(smallOne.body);
                Debug.Log($"[Spork] swimming sway: big cell {bs:0.0} degrees, others {ss:0.0}");
                Expect("big cells wiggle less", bs < ss * 0.5f && bs > 0f);
            }
            else Expect("found a big cell and a smaller one to compare", false);
            Debug.Log("[Spork] creature check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: there is life wherever the player goes (cells in sight at the start, and company along the way), food all over
        /// the pool, and now and then a chunk of asteroid that crumbles into a new part. Pictures 12a and 12b.
        public static void CheckCellLife()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            CreatureLibrary.UseForNow(null);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

            // Life at the start of every zone, in a few different pools.
            int least = 99, leastFood = 99;
            for (int seed = 1; seed <= 6; seed++)
            {
                ReleaseUiInput();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                game = Object.FindAnyObjectByType<CellStageGame>();
                Random.InitState(seed);
                game.BuildWorld();
                // (A batch run's own window is nearly square; the game is played on a wide screen, as in the pictures.)
                game.cam.Cam.aspect = 16f / 9f;
                game.cam.Snap();
                least = Mathf.Min(least, game.creatures.creatures.Count(c => { var s = game.cam.Cam.WorldToViewportPoint(c.transform.position); return s.x > 0f && s.x < 1f && s.y > 0f && s.y < 1f; }));
                game.cam.Cam.ResetAspect();
                if (seed != 1) continue;
                game.food.FaceAll(game.cam.Cam);
                Render(game.cam.Cam, Path.Combine(outDir, "12-cell-start.png"));
            }
            Expect($"there are cells in sight as soon as you start ({least} or more)", least >= CreatureSpawner.InSight);

            // Food reaches the edge of the pool.
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                var spot = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (PlayerCell.ArenaRadius - 25f);
                leastFood = Mathf.Min(leastFood, game.food.items.Count(f => !f.eaten && Flat(f.transform.position, spot) < 25f));
            }
            Expect($"there is food near the edge too, all the way round ({leastFood} or more pieces)", leastFood >= 1);

            // Company on a long swim: hold still in an empty corner, and cells come.
            int lonely = 99;
            foreach (var spot in new[] { new Vector3(95f, 0f, 0f), new Vector3(-70f, 0f, 70f), new Vector3(0f, 0f, -110f) })
            {
                game.player.transform.position = spot;
                game.cam.Snap();
                foreach (var c in game.creatures.creatures) if (Flat(c.transform.position, spot) < 60f) c.transform.position = -spot;
                bool popped = false;
                for (int i = 0; i < 20; i++)
                {
                    var was = game.creatures.creatures.Select(c => c.transform.position).ToList();
                    if (!game.creatures.KeepCompany()) break;
                    for (int k = 0; k < was.Count; k++)
                        if (was[k] != game.creatures.creatures[k].transform.position) popped |= Flat(was[k], spot) < game.cam.ViewReach || Flat(game.creatures.creatures[k].transform.position, spot) < game.cam.ViewReach;
                }
                lonely = Mathf.Min(lonely, game.creatures.creatures.Count(c => Flat(c.transform.position, spot) < game.cam.ViewReach + 19f));
                Expect("cells never appear or vanish in sight", !popped);
            }
            Expect($"wherever you swim there are cells about ({lonely} or more)", lonely >= CreatureSpawner.Company);

            // The chunk of asteroid.
            game.player.transform.position = Vector3.zero;
            game.cam.Snap();
            var chunks = game.chunks;
            int came = 0;
            for (int i = 0; i < 40; i++) { chunks.NewPool(); if (chunks.chunk != null) came++; }
            Expect($"some pools have a chunk of asteroid, not all ({came} of 40)", came > 10 && came < 38);
            chunks.Clear();
            Expect("one drifts in out of sight", chunks.DriftIn() && Flat(chunks.chunk.position, Vector3.zero) > game.cam.ViewReach);
            foreach (var c in game.creatures.creatures) if (Flat(c.transform.position, Vector3.zero) < 12f) c.transform.position += Vector3.right * 40f;
            chunks.Make(new Vector3(6f, 0f, 2f));
            chunks.Step(0.02f);
            Expect("it doesn't crumble until it is touched", chunks.chunk != null);
            game.food.FaceAll(game.cam.Cam);
            UiKit_Capture(game.hud.Canvas, game.cam.Cam);
            Render(game.cam.Cam, Path.Combine(outDir, "12a-asteroid-chunk.png"));
            int drops0 = game.drops.items.Count;
            game.player.transform.position = chunks.chunk.position - new Vector3(chunks.Radius, 0f, 0f);
            chunks.Step(0.02f);
            Expect("touching it makes it crumble", chunks.chunk == null && chunks.Crumbs > 10);
            Expect("and it leaves a part you don't have", game.drops.items.Count == drops0 + 1 && !game.IsUnlocked(game.drops.items[drops0].partId));
            for (int i = 0; i < 8; i++) chunks.Step(0.03f);
            Render(game.cam.Cam, Path.Combine(outDir, "12b-asteroid-crumbles.png"));
            for (int i = 0; i < 40; i++) chunks.Step(0.03f);
            Expect("the crumbs are gone soon after", chunks.Crumbs == 0);
            foreach (var id in PartDrops.Droppable) if (!game.IsUnlocked(id)) game.drops.Make(id, new Vector3(50f, 0f, 50f));
            chunks.Clear();
            Expect("none come once there is no part left to find", !chunks.DriftIn());
            Debug.Log("[Spork] cell life check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: bubbles are solid, vary in size and pop on spikes; snowflakes slow cells; eating heals; creatures steer round.
        /// Saves a preview of bubbles and snowflakes in the pool.
        public static void CheckObstacles()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            CreatureLibrary.UseForNow(new List<CreatureEntry> { new CreatureEntry { design = CellDesign.Starter(), size = CreatureSize.Normal } });

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Random.InitState(5);
            game.BuildWorld();
            var field = game.obstacles;
            var bubbles = field.obstacles.FindAll(o => o.kind == ObstacleKind.Bubble);
            var flakes = field.obstacles.FindAll(o => o.kind == ObstacleKind.Snowflake);
            float minB = bubbles.ConvertAll(o => o.size).Min(), maxB = bubbles.ConvertAll(o => o.size).Max();
            Debug.Log($"[Spork] {bubbles.Count} bubbles (sizes {minB:0.0} to {maxB:0.0}), {flakes.Count} snowflakes");
            Expect("bubbles and snowflakes are both in the pool", bubbles.Count > 0 && flakes.Count > 0);
            Expect("bubbles vary in size", maxB - minB > 3f);

            var player = game.player;
            var velF = typeof(PlayerCell).GetField("velocity", Any);

            // Bubble: solid.
            var bubble = field.Make(ObstacleKind.Bubble, 7f, new Vector3(30f, 0f, 30f));
            // Clear the space round it, so no other obstacle (wherever the random layout put them) joins in.
            foreach (var o in field.obstacles) if (o != bubble && (o.transform.position - bubble.transform.position).magnitude < o.radius + bubble.radius + 6f) o.transform.position += new Vector3(0f, 0f, -60f);
            player.transform.SetPositionAndRotation(bubble.transform.position + new Vector3(bubble.radius * 0.5f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f));
            velF.SetValue(player, new Vector3(-3f, 0f, 0f));
            field.Resolve(0.02f);
            float pr = player.body.Radius * player.transform.localScale.x * 0.8f;
            Expect("player pushed out of a bubble", (player.transform.position - bubble.transform.position).magnitude >= bubble.radius + pr - 0.01f);
            Expect("player stops swimming into a bubble", ((Vector3)velF.GetValue(player)).x >= -0.001f);
            Expect("a cell with no spike doesn't pop it", !bubble.popped);
            float back = ((Vector3)velF.GetValue(player)).x;
            Expect($"it bounces off a little (came in at 3, goes back at {back:0.0})", back > 1f && back < 3f);
            Expect("and the bubble jiggles", bubble.Jiggling);
            float thin = 1f, fat = 1f;
            for (int i = 0; i < 10; i++) { bubble.StepJiggle(0.03f, game.cam.Cam.transform); thin = Mathf.Min(thin, bubble.Shown.x / bubble.Shown.y); fat = Mathf.Max(fat, bubble.Shown.x / bubble.Shown.y); }
            Expect($"squashing and stretching ({thin:0.00} to {fat:0.00})", thin < 0.93f && fat > 1.03f);
            for (int i = 0; i < 40; i++) bubble.StepJiggle(0.03f, game.cam.Cam.transform);
            Expect("until it is round again", !bubble.Jiggling && bubble.Shown == Vector3.one * bubble.size);

            // Bubble: a spike pops it.
            var spiky = CellDesign.Starter();
            spiky.Add("spike", 0f);
            player.Apply(spiky);
            player.body.Animate(0f);
            var spike = player.body.PartModel(spiky.parts.Find(q => q.id == "spike").uid);
            var tip = spike.position + spike.forward * 0.3f;
            var bubble2 = field.Make(ObstacleKind.Bubble, 4f, new Vector3(tip.x, 0f, tip.z) + spike.forward * 1.0f);
            field.Resolve(0.02f);
            Expect("a spike pops a bubble", bubble2.popped);
            Expect("popping plays the round pop", game.sounds.pops == 1 && game.sounds.pop.Count == 6);
            int bitCount = field.bits.Count;
            Expect("the bubble bursts into small bubbles", bitCount >= 6);
            var bitStart = field.bits.ConvertAll(x => x.transform.position);
            for (int i = 0; i < 6; i++) foreach (var x in field.bits) x.Step(0.05f);
            float spread = 0f;
            for (int i = 0; i < bitCount; i++) spread = Mathf.Max(spread, (field.bits[i].transform.position - bitStart[i]).magnitude);
            Expect("the small bubbles fly outward", spread > 0.3f);
            int popped0 = game.sounds.smallPops;
            for (int i = 0; i < 24; i++) foreach (var x in field.bits) x.Step(0.05f);
            int gone = field.bits.FindAll(x => !x.gameObject.activeSelf).Count;
            Debug.Log($"[Spork] {bitCount} small bubbles, spread {spread:0.0}; after 1.5 s {gone} have popped ({game.sounds.smallPops} tiny pop sounds)");
            Expect("the small bubbles pop shortly after", gone == bitCount && game.sounds.smallPops == bitCount);
            var camF = game.cam.Cam.transform.forward;
            Debug.Log($"[Spork] camera looks along {camF}");
            Expect("the camera looks straight down", camF.y < -0.999f);
            var camT = game.cam.Cam.transform;
            var upScreen = Vector3.ProjectOnPlane(camT.forward + camT.up, Vector3.up).normalized;
            Expect("W swims up the screen", Vector3.Dot(upScreen, camT.up) > 0.99f);

            // Snowflake: not solid, but slow going.
            player.Apply(CellDesign.Starter());
            var flake = field.Make(ObstacleKind.Snowflake, 7f, new Vector3(-30f, 0f, -30f));
            // (Again with nothing else in the way.)
            var near = field.obstacles.FindAll(o => o != flake && (o.transform.position - flake.transform.position).magnitude < o.radius + 3f);
            Debug.Log($"[Spork] beside the snowflake: {near.Count} other obstacles ({string.Join(", ", near.Select(o => $"{o.kind} {(o.transform.position - flake.transform.position).magnitude - o.radius:0.0} away"))})");
            foreach (var o in near) o.transform.position += new Vector3(0f, 0f, 90f);
            player.transform.position = flake.transform.position;
            velF.SetValue(player, new Vector3(3f, 0f, 0f));
            for (int i = 0; i < 25; i++) field.Resolve(0.02f);
            var v = (Vector3)velF.GetValue(player);
            Debug.Log($"[Spork] after half a second in a snowflake: speed {v.magnitude:0.00} (was 3), moved {(player.transform.position - flake.transform.position).magnitude:0.00}");
            Expect("a snowflake slows the cell", v.magnitude < 1.5f && v.magnitude > 0.05f);
            Expect("a snowflake doesn't push the cell out", (player.transform.position - flake.transform.position).magnitude < 0.01f);

            // Eating heals an eighth.
            player.health = 50f;
            var food = game.food.items.Find(x => x.kind == FoodKind.Plant);
            food.eaten = false;
            game.Eat(food);
            Debug.Log($"[Spork] eat while at 50 health: now {player.health:0.0}");
            Expect("eating food heals", Mathf.Approximately(player.health, 62.5f));

            var steered = field.Steer(bubble.transform.position + new Vector3(0f, 0f, -(bubble.radius + 2f)), Vector3.forward, 1f);
            Expect("creatures steer round obstacles", Mathf.Abs(steered.x) > 0.3f);

            // Preview: bubbles of different sizes and snowflakes around the player.
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 20f, 0f));
            field.Make(ObstacleKind.Bubble, 8.5f, new Vector3(-7f, 0f, 5f));
            field.Make(ObstacleKind.Bubble, 3f, new Vector3(-2f, 0f, -5f));
            field.Make(ObstacleKind.Bubble, 5f, new Vector3(6f, 0f, -5f));
            field.Make(ObstacleKind.Snowflake, 7.5f, new Vector3(7f, 0f, 4f));
            foreach (var o in field.obstacles) typeof(Obstacle).GetMethod("LateUpdate", Any).Invoke(o, null);
            // A bubble bursting into small bubbles, caught just after the pop.
            foreach (var x in field.bits) CellAssets.Kill(x.gameObject);
            field.bits.Clear();
            typeof(ObstacleField).GetMethod("Burst", Any).Invoke(field, new object[] { new Vector3(-1f, 0f, 6.5f), 1.75f });
            for (int i = 0; i < 3; i++) foreach (var x in field.bits) x.Step(0.05f);
            game.cam.Snap();
            game.food.FaceAll(game.cam.Cam);
            UiKit_Capture(game.hud.Canvas, game.cam.Cam);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(game.cam.Cam, Path.Combine(outDir, "10-obstacles.png"));
            Debug.Log("[Spork] obstacle check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: the three picked sounds are built with small differences, swim strokes keep one length,
        /// and swimming, eating and big cells play them.
        public static void CheckSounds()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            float Rms(AudioClip c) { var d = new float[c.samples]; c.GetData(d, 0); double s = 0; foreach (var x in d) s += x * x; return (float)System.Math.Sqrt(s / d.Length); }
            // The checks hear every sound at full volume, whatever the player has set.
            Spork.Menu.GameSettings.UseDefaults();
            var giant = new CreatureEntry { design = CellDesign.Starter(), size = CreatureSize.Big };
            CreatureLibrary.UseForNow(new List<CreatureEntry> { giant, new CreatureEntry { design = CellDesign.Starter(), size = CreatureSize.Normal } });

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var snd = game.sounds;
            Debug.Log($"[Spork] built {snd.swish.Count} swishes, {snd.blub.Count} blubs, {snd.orca.Count} orca calls");
            Debug.Log("[Spork] swish lengths: " + string.Join(", ", snd.swish.ConvertAll(c => c.length.ToString("0.000"))));
            Debug.Log("[Spork] blub lengths: " + string.Join(", ", snd.blub.ConvertAll(c => c.length.ToString("0.000"))) + "; orca: " + string.Join(", ", snd.orca.ConvertAll(c => c.length.ToString("0.00"))));
            Expect("six versions of the swim and blub sounds", snd.swish.Count == 6 && snd.blub.Count == 6);
            Expect("the real orca call loaded, in four depths", snd.orca.Count == 4 && Mathf.Abs(snd.orca[0].length - 3.0f) < 0.05f);
            Expect("every swim stroke is the same length", snd.swish.TrueForAll(c => c.samples == snd.swish[0].samples));
            var rms = new List<float>();
            foreach (var c in snd.swish) rms.Add(Rms(c));
            foreach (var c in snd.blub) rms.Add(Rms(c));
            foreach (var c in snd.orca) rms.Add(Rms(c));
            Debug.Log("[Spork] loudness: " + string.Join(" ", rms.ConvertAll(r => r.ToString("0.000"))));
            Expect("every version has real sound in it", rms.TrueForAll(r => r > 0.01f && !float.IsNaN(r)));
            var a = new float[snd.swish[0].samples]; var b = new float[a.Length];
            snd.swish[0].GetData(a, 0); snd.swish[1].GetData(b, 0);
            Expect("versions differ from each other", !System.Linq.Enumerable.SequenceEqual(a, b));

            // Swimming plays one soft stroke for each wag of the flagellum, and none while the cell is still.
            var player = game.player;
            typeof(PlayerCell).GetField("clickTarget", Any).SetValue(player, (Vector3?)(player.transform.position + new Vector3(40f, 0f, 0f)));
            var pUpd = typeof(PlayerCell).GetMethod("Update", Any);
            pUpd.Invoke(player, null);
            int wags0 = player.body.strokes, swims0 = snd.swims;
            for (int f = 0; f < 300; f++)
            {
                player.body.Beat(1f / 60f);
                pUpd.Invoke(player, null);
            }
            int wags = player.body.strokes - wags0, plays = snd.swims - swims0;
            Debug.Log($"[Spork] 5 s of swimming: {wags} flagellum wags, {plays} swim sounds");
            Expect("a swim sound for every wag", wags >= 2 && plays == wags);
            typeof(PlayerCell).GetField("clickTarget", Any).SetValue(player, null);
            int stillSwims = snd.swims;
            for (int f = 0; f < 300; f++)
            {
                player.body.Beat(1f / 60f);
                pUpd.Invoke(player, null);
            }
            int stillWags = player.body.strokes - wags0 - wags;
            float Bright(AudioClip c) { var d = new float[c.samples]; c.GetData(d, 0); double jump = 0, all = 1e-9; for (int i = 1; i < d.Length; i++) { jump += (d[i] - d[i - 1]) * (d[i] - d[i - 1]); all += d[i] * d[i]; } return (float)System.Math.Sqrt(jump / all); }
            float fastBright = snd.swish.Average(Bright), slowBright = snd.slowSwish.Average(Bright);
            Debug.Log($"[Spork] 5 s of drifting: {stillWags} wags, {snd.slowSwims} slow strokes of {snd.slowSwish[0].length:0.00} s; brightness {fastBright:0.0000} swimming, {slowBright:0.0000} drifting; loudness {snd.swish.Average(Rms) * CellSounds.SwimVolume:0.000} and {snd.slowSwish.Average(Rms) * CellSounds.SlowVolume:0.000}");
            Expect("drifting, each wag plays the slow stroke instead", snd.swims == stillSwims && stillWags >= 2 && snd.slowSwims == stillWags);
            const float echoes = 1.2f; // (every sound rings on this long after it ends)
            Expect("the slow stroke is longer, muffled and quieter, but can be heard", snd.slowSwish[0].length - echoes > (snd.swish[0].length - echoes) * 1.6f && slowBright < fastBright * 0.7f
                && snd.slowSwish.Average(Rms) * CellSounds.SlowVolume < snd.swish.Average(Rms) * CellSounds.SwimVolume * 0.9f && snd.slowSwish.Average(Rms) * CellSounds.SlowVolume > 0.004f);
            float wagFast = 2f * Mathf.PI / (CellBody.BeatRest + CellBody.BeatSwim);
            Debug.Log($"[Spork] one wag takes {wagFast:0.00}s at full speed, {2f * Mathf.PI / CellBody.BeatRest:0.00}s at rest; the sound is {CellSounds.SwimStroke:0.00}s");
            Expect("each sound finishes before the next wag", wagFast >= CellSounds.SwimStroke);

            // Eating and swallowing blub.
            var food = game.food.items.Find(x => x.kind == FoodKind.Plant);
            food.eaten = false;
            game.Eat(food);
            Expect("eating food blubs", snd.blubs == 1);

            // A big cell roars when it starts chasing: a growl from where it is, and red lines out of its mouths.
            var big = game.creatures.creatures.Find(c => c.entry.size == CreatureSize.Big);
            var cUpd = typeof(CreatureCell).GetMethod("Update", Any);
            Expect("the roar is built, with real sound in it", snd.roar.Count == 4 && snd.roar.TrueForAll(c => Rms(c) > 0.02f && c.length > 1.2f));
            game.safeUntil = -1f;
            big.transform.position = player.transform.position + new Vector3(0f, 0f, 40f);
            cUpd.Invoke(big, null);
            int callsBefore = snd.calls, roarsBefore = snd.roars;
            big.transform.position = player.transform.position + new Vector3(0f, 0f, 12f);
            cUpd.Invoke(big, null);
            var roarSrc = big.GetComponentsInChildren<AudioSource>().FirstOrDefault(a => a.name == "Roar");
            Expect("a big cell roars when it starts the chase (instead of an orca call)", snd.roars == roarsBefore + 1 && snd.calls == callsBefore && roarSrc != null);
            Expect("the roar comes from the big cell, louder than the orca calls", roarSrc != null && roarSrc.transform.IsChildOf(big.transform) && roarSrc.volume > CellSounds.OrcaVolume && roarSrc.spatialBlend > 0.3f && roarSrc.spatialBlend < 1f);
            var roarLines = big.GetComponentInChildren<RoarLines>();
            int mouthCount = big.body.MouthTips().Count();
            float roarStart = Time.time;
            Expect("red lines burst out of its mouths", roarLines != null && mouthCount > 0 && roarLines.Step(roarStart + 0.06f) >= RoarLines.PerWave * mouthCount);
            int midway = roarLines != null ? roarLines.Step(roarStart + RoarLines.WaveGap * 2f + 0.1f) : 0;
            Debug.Log($"[Spork] roar: {mouthCount} mouths, {midway} lines showing mid-roar of {mouthCount * RoarLines.Waves * RoarLines.PerWave}");
            Expect("several waves of lines show at once", midway > RoarLines.PerWave * mouthCount);

            // A picture of the roar, from the game camera.
            player.transform.position = big.transform.position - new Vector3(0f, 0f, 9f);
            big.transform.rotation = Quaternion.LookRotation(Vector3.back);
            game.cam.Snap();
            big.body.Animate(0f);
            if (roarLines != null) roarLines.Step(roarStart + 0.4f);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(game.cam.Cam, Path.Combine(outDir, "18-roar.png"));
            Expect("the lines are gone once the roar is over", roarLines != null && roarLines.Step(roarStart + RoarLines.Waves * RoarLines.WaveGap + RoarLines.LineLife + 0.1f) == 0);
            cUpd.Invoke(big, null);
            Expect("it doesn't roar again straight away", snd.roars == roarsBefore + 1);


            // Getting hurt: normal cells (and the player) give a soft quick squeak, big cells a low grunt.
            Expect("the hurt sounds are built, with real sound in them", snd.hurt.Count == 6 && snd.bigHurt.Count == 6
                && snd.hurt.TrueForAll(c => Rms(c) > 0.01f) && snd.bigHurt.TrueForAll(c => Rms(c) > 0.01f));
            float Pitch(AudioClip c) { var d = new float[Mathf.Min(c.samples, CellSounds.Rate / 8)]; c.GetData(d, 0); int z = 0; for (int i = 1; i < d.Length; i++) if ((d[i - 1] < 0f) != (d[i] < 0f)) z++; return z * 0.5f / (d.Length / (float)CellSounds.Rate); }
            float squeakHz = snd.hurt.Average(Pitch), gruntHz = snd.bigHurt.Average(Pitch);
            Debug.Log($"[Spork] hurt: squeak about {squeakHz:0} Hz, {snd.hurt[0].length:0.00}s; big grunt about {gruntHz:0} Hz, {snd.bigHurt[0].length:0.00}s");
            Expect("the big cell's grunt is much lower than the squeak", gruntHz < squeakHz * 0.7f);
            var small = game.creatures.creatures.Find(c => c.entry.size != CreatureSize.Big && !c.kin);
            // Both close by, so the player can hear them.
            small.transform.position = player.transform.position + new Vector3(4f, 0f, 0f);
            big.transform.position = player.transform.position + new Vector3(-8f, 0f, 0f);
            int hurts0 = snd.hurts, big0 = snd.bigHurts;
            small.Hurt(0.01f, player.transform.position);
            Expect("a normal cell squeaks when hurt", snd.hurts == hurts0 + 1 && snd.bigHurts == big0);
            big.Hurt(0.01f, player.transform.position);
            Expect("a big cell grunts when hurt", snd.bigHurts == big0 + 1 && snd.hurts == hurts0 + 1);
            game.mode = CellStageGame.Mode.Swimming;
            player.Hurt(0f, big.transform.position);
            Expect("the player squeaks when hurt", snd.hurts == hurts0 + 2 && snd.bigHurts == big0 + 1);
            player.Heal();
            // Orca calls still come from big cells now and then, quietly, and are spaced out across the pool.
            typeof(CellSounds).GetField("orcaQuietUntil", Any).SetValue(snd, 0f);
            int quiet = snd.calls;
            Expect("a big cell can still call", snd.Call(big.transform) && snd.calls == quiet + 1);
            var src = big.GetComponentsInChildren<AudioSource>().FirstOrDefault(a => a.name == "Orca call");
            Expect("the call comes from the big cell, quietly in the background", src != null && src.spatialBlend > 0.3f && src.spatialBlend < 1f && src.volume <= 0.35f && src.transform.IsChildOf(big.transform));
            Debug.Log($"[Spork] call pitch: chosen x{snd.lastPitch:0.000}, source reports x{(src != null ? src.pitch : 0f):0.000}");
            Expect("no other big cell can call right after (about 2 calls every 30 s)", !snd.Call(big.transform) && CellSounds.OrcaGap.x >= 13f && CellSounds.OrcaGap.y <= 17f);

            // Call Mate: the cell sings the longer Three-note song.
            Expect("the mating call is built, with real sound in it", snd.mate.Count == 3 && snd.mate.TrueForAll(c => Rms(c) > 0.02f));
            var song = CellSounds.MateSong(1f);
            float songLen = song.Length / (float)CellSounds.Rate;
            float NoteHz(float from) { int a = (int)(from * CellSounds.Rate), n = CellSounds.Rate / 10, z = 0; for (int i = a + 1; i < a + n; i++) if ((song[i - 1] < 0f) != (song[i] < 0f)) z++; return z * 0.5f / (n / (float)CellSounds.Rate); }
            float n1 = NoteHz(0.1f), n2 = NoteHz(CellSounds.SongNote + 0.15f), n3 = NoteHz(CellSounds.SongNote * 2f + 0.15f);
            Debug.Log($"[Spork] mating song: {songLen:0.00}s (the picker's was 1.00s); notes about {n1:0}, {n2:0}, {n3:0} Hz");
            Expect("it's a little longer than the picker's Three-note song", songLen > 1.3f && songLen < 1.8f);
            Expect("its three notes go up, higher, then settle back", n2 > n1 * 1.2f && n3 < n2 * 0.92f && n3 > n1);
            game.mode = CellStageGame.Mode.Swimming;
            int mates0 = snd.mateCalls;
            game.CallMate();
            Expect("pressing Call Mate sings the mating call", snd.mateCalls == mates0 + 1 && game.courtship.Active);
            game.CallMate();
            Expect("only once per call (not again while the mate is coming)", snd.mateCalls == mates0 + 1);
            game.courtship.Cancel();

            // The menu music and the cutscene's effects: built with real sound in them, and scaled by their volumes.
            var ms = new GameObject("Menu sounds").AddComponent<Spork.Menu.MenuSounds>();
            ms.Build(true);
            var fxClips = new[] { ms.hum, ms.roar, ms.splash, ms.boom, ms.rumble, ms.crack };
            Debug.Log("[Spork] cutscene effects: " + string.Join(", ", fxClips.Select(c => $"{c.name} {c.length:0.0}s loudness {Rms(c):0.000}")));
            Expect("the cutscene effects are built, with real sound in them", fxClips.All(c => c != null && Rms(c) > 0.02f));
            var tune = ms.music;
            Debug.Log($"[Spork] menu music: {tune.name} {tune.length:0.0}s loudness {Rms(tune):0.000}");
            Expect("the menu music is Deep space, a 16 s loop with real sound in it", tune.name == "Tune Deep space" && Rms(tune) > 0.03f && Mathf.Abs(tune.length - Spork.Menu.MenuSounds.TuneLength) < 0.01f);
            var td = new float[tune.samples];
            tune.GetData(td, 0);
            Expect("it loops without a jump", Mathf.Abs(td[0] - td[td.Length - 1]) < 0.05f);
            Expect("the music loops through the music source", ms.musicSource != null && ms.musicSource.loop && ms.musicSource.clip == ms.music);
            ms.musicFade = 1f; ms.humFade = 1f; ms.rumbleFade = 1f;
            Spork.Menu.GameSettings.UseVolumes(1f, 0.3f, 0.5f);
            ms.StepVolumes();
            Expect("the music volume scales the music", Mathf.Abs(ms.musicSource.volume - Spork.Menu.MenuSounds.MusicBase * 0.3f) < 1e-4f);
            Expect("the effects volume scales the cutscene loops", Mathf.Abs(ms.humSource.volume - Spork.Menu.MenuSounds.HumBase * 0.5f) < 1e-4f && Mathf.Abs(ms.rumbleSource.volume - Spork.Menu.MenuSounds.RumbleBase * 0.5f) < 1e-4f);
            snd.Roar(big.transform);
            var halfRoar = big.GetComponentsInChildren<AudioSource>().Last(a => a.name == "Roar");
            Expect("the effects volume scales the cell sounds", Mathf.Abs(halfRoar.volume - CellSounds.RoarVolume * 0.5f) < 1e-4f);
            snd.NearCurrent(0f);
            snd.StepRush(5f);
            Expect("and the current's rush", Mathf.Abs(snd.RushSourceVolume - snd.RushVolume * 0.5f) < 1e-4f && snd.RushVolume > 0.1f);
            Spork.Menu.GameSettings.UseVolumes(1f, 0f, 1f);
            ms.StepVolumes();
            Expect("music at 0 is silent, effects at full are untouched", ms.musicSource.volume == 0f && Mathf.Abs(ms.humSource.volume - Spork.Menu.MenuSounds.HumBase) < 1e-4f);
            Spork.Menu.GameSettings.Load();
            Object.DestroyImmediate(ms.gameObject);
            Debug.Log("[Spork] sound check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: the player's own kind (8 friendly copies of the player's cell) swim about, never fight the player,
        /// and change when the player changes their cell; pops and hurts are only heard near the player.
        [MenuItem("Spork/Check Kin And Hearing")]
        public static void CheckKinAndHearing()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var hunterDesign = CellDesign.Starter();
            hunterDesign.Add("jaw", 0f);
            CreatureLibrary.UseForNow(new List<CreatureEntry> { new CreatureEntry { design = hunterDesign, size = CreatureSize.Normal } });
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Random.InitState(11);
            game.BuildWorld();
            var player = game.player;
            var spawner = game.creatures;

            // The player makes a spiky, biting cell on the new-game screen.
            var mine = new CellDesign { name = "Pal" };
            mine.Add("jaw", 0f);
            mine.Add("flagellum", 180f);
            mine.Add("spike", 90f);
            mine.Add("spike", 270f);
            game.FinishNewGame(mine);
            var kin = spawner.Kin.ToList();
            float nearest = kin.Min(k => (k.transform.position - player.transform.position).magnitude);
            float spread = 0f;
            foreach (var a in kin) foreach (var b in kin) spread = Mathf.Max(spread, (a.transform.position - b.transform.position).magnitude);
            Debug.Log($"[Spork] kin: {kin.Count} named {string.Join(", ", kin.Select(k => k.entry.design.name).Distinct())}; nearest {nearest:0} from the player, {spread:0} between the farthest two; others {spawner.creatures.Count(c => !c.kin)}");
            Expect("4 of the player's kind swim in the pool", kin.Count == CreatureSpawner.KinCount && CreatureSpawner.KinCount == 4);
            Expect("they look like the player's cell", kin.All(k => k.entry.design.name == "Pal" && k.entry.design.parts.Count == mine.parts.Count && k.Scale == player.transform.localScale.x));
            Expect("they are scattered round the pool", nearest > 10f && spread > PlayerCell.ArenaRadius * 0.6f);
            Expect("the other creatures are still there too", spawner.creatures.Count(c => !c.kin) == CreatureLibrary.SpawnCount(CreatureSize.Normal));

            // They swim about on their own.
            var starts = kin.Select(k => k.transform.position).ToList();
            for (int f = 0; f < 240; f++) foreach (var k in kin) k.Step(1f / 60f);
            float moved = kin.Select((k, i) => (k.transform.position - starts[i]).magnitude).Min();
            Debug.Log($"[Spork] in 4 s the kin that moved least went {moved:0.0}");
            Expect("they swim around", moved > 1f);

            // Friends: the player's bite and spikes do nothing to them, and theirs do nothing to the player.
            game.safeUntil = -1f;
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            player.body.Animate(0f);
            Vector3 tip = default;
            foreach (var m in player.body.MouthTips()) { tip = m.tip; break; }
            var pal = kin[0];
            pal.transform.position = new Vector3(tip.x, 0f, tip.z);
            float palHp = pal.health, myHp = player.health;
            typeof(PlayerCell).GetMethod("BiteCreatures", Any).Invoke(player, new object[] { game });
            Expect("the player can't hurt them", pal.health == palHp && player.health == myHp && spawner.creatures.Contains(pal));
            // Put one face to face with the player, mouth and spikes against the player's body, for two seconds.
            pal.transform.SetPositionAndRotation(new Vector3(0f, 0f, 2f), Quaternion.Euler(0f, 180f, 0f));
            for (int f = 0; f < 120; f++)
            {
                pal.Step(1f / 60f);
                pal.transform.SetPositionAndRotation(new Vector3(0f, 0f, 2f), Quaternion.Euler(0f, 180f, 0f));
            }
            Expect("they can't hurt the player, spikes and all", player.health == myHp && pal.health == palHp);
            // The same from behind one shoulder, where the player has no jaw to meet its jaw.
            var spot = Quaternion.Euler(0f, 135f, 0f) * new Vector3(0f, 0f, 1.7f);
            var facing = Quaternion.Euler(0f, 315f, 0f);
            for (int f = 0; f < 120; f++)
            {
                pal.transform.SetPositionAndRotation(spot, facing);
                pal.Step(1f / 60f);
            }
            Expect("nor from behind", player.health == myHp && pal.health == palHp);
            pal.transform.position = new Vector3(30f, 0f, 30f);
            // A wild creature with the same jaw: jaw against jaw they bounce, from behind it bites (so the checks above mean something).
            var wild = spawner.creatures.First(c => !c.kin);
            wild.transform.SetPositionAndRotation(new Vector3(0f, 0f, 2f), Quaternion.Euler(0f, 180f, 0f));
            wild.body.Animate(0f);
            Expect("a wild creature's jaw against the player's jaw touches it", Combat.JawsClash(wild.body, player.body, out _));
            wild.transform.SetPositionAndRotation(spot, facing);
            Expect("and from behind there is no jaw in the way", !Combat.JawsClash(wild.body, player.body, out _));
            for (int f = 0; f < 120 && player.health == myHp; f++)
            {
                wild.transform.SetPositionAndRotation(spot, facing);
                wild.Step(1f / 60f);
            }
            Expect("a wild creature in the same spot does bite", player.health < myHp);
            player.Heal();
            // A creature whose only mouth is a sieve mouth can't bite, however long it sits against the player.
            var grazerDesign = new CellDesign { name = "Sieve only" };
            grazerDesign.Add("sieve", 0f);
            grazerDesign.Add("flagellum", 180f);
            var grazerCell = spawner.Spawn(new CreatureEntry { design = grazerDesign, size = CreatureSize.Big }, new Vector3(0f, 0f, 2f));
            wild.transform.position = new Vector3(-30f, 0f, 30f);
            float fullHp = player.health;
            for (int f = 0; f < 180; f++)
            {
                grazerCell.Step(1f / 60f);
                grazerCell.transform.SetPositionAndRotation(new Vector3(0f, 0f, 2f), Quaternion.Euler(0f, 180f, 0f));
            }
            Expect("a creature with only a sieve mouth can't bite", player.health == fullHp && !grazerCell.stats.CanEatMeat);
            // Nor can the player, with only a sieve mouth.
            var sieveMe = new CellDesign { name = "Sieve me" };
            sieveMe.Add("sieve", 0f);
            var keepDesign = game.design;
            player.Apply(sieveMe);
            player.body.Animate(0f);
            Vector3 sieveTip = default;
            foreach (var m in player.body.MouthTips()) { sieveTip = m.tip; break; }
            grazerCell.transform.position = new Vector3(sieveTip.x, 0f, sieveTip.z);
            float gHp = grazerCell.health;
            typeof(PlayerCell).GetField("biteReady", Any)?.SetValue(player, -99f);
            typeof(PlayerCell).GetMethod("BiteCreatures", Any).Invoke(player, new object[] { game });
            Expect("and a player with only a sieve mouth can't bite either", grazerCell.health == gHp);
            player.Apply(keepDesign);
            spawner.creatures.Remove(grazerCell);
            Object.DestroyImmediate(grazerCell.gameObject);
            // However many tails and jets a hunter has, the player is always a little faster.
            var racerDesign = new CellDesign { name = "Racer" };
            racerDesign.Add("jaw", 0f);
            foreach (var (id, a) in new[] { ("flagellum", 180f), ("cilia", 120f), ("jet", 150f) }) racerDesign.Add(id, a);
            var racer = spawner.Spawn(new CreatureEntry { design = racerDesign, size = CreatureSize.Normal }, new Vector3(0f, 0f, -7f));
            game.safeUntil = -1f;
            player.transform.position = Vector3.zero;
            // The player keeps just ahead, so the racer chases flat out the whole time.
            for (int f = 0; f < 300; f++) { player.transform.position = racer.transform.position + new Vector3(0f, 0f, 7f); racer.Step(1f / 60f); }
            float racerTop = racer.velocity.magnitude;
            Debug.Log($"[Spork] a racer with speed {racer.stats.speed:0.0} chases at {racerTop:0.00}; the player's top speed is {player.stats.speed:0.00}");
            Expect("the player is a little faster than any other cell", racer.stats.speed * 0.8f > player.stats.speed && racerTop < player.stats.speed && racerTop > player.stats.speed * 0.75f);
            spawner.creatures.Remove(racer);
            Object.DestroyImmediate(racer.gameObject);

            // The player changes their cell: their kind change too, and stay where they were.
            var spots = spawner.Kin.Select(k => k.transform.position).ToList();
            var changed = mine.Clone();
            changed.name = "Pal two";
            changed.Add("eye", 20f);
            game.mode = CellStageGame.Mode.Editing;
            game.player.health = game.player.maxHealth * 0.3f;
            game.CloseEditor(changed, game.dna);
            var after = spawner.Kin.ToList();
            Expect("they change when the player changes their cell", after.Count == CreatureSpawner.KinCount && after.All(k => k.entry.design.name == "Pal two" && k.entry.design.parts.Count == changed.parts.Count));
            Expect("and stay where they were", spots.All(p => after.Any(k => (k.transform.position - p).magnitude < 0.01f)));
            Expect("leaving the editor heals the cell fully", game.player.health == game.player.maxHealth);

            // Hearing: loud up close, gone far away.
            var snd = game.sounds;
            float[] at = { 0f, CellSounds.HearFull, 20f, 30f, CellSounds.HearMax, 90f };
            Debug.Log("[Spork] loudness by distance: " + string.Join(", ", at.Select(d => $"{d:0} away {CellSounds.Nearness(d):0.00}")));
            Expect("sounds are full loudness close by and fade away with distance", CellSounds.Nearness(0f) == 1f && CellSounds.Nearness(CellSounds.HearFull) == 1f
                && CellSounds.Nearness(20f) > CellSounds.Nearness(30f) && CellSounds.Nearness(30f) > 0f && CellSounds.Nearness(CellSounds.HearMax) == 0f);
            var here = player.transform.position;
            var far = here + new Vector3(60f, 0f, 0f);
            int pops = snd.pops, small = snd.smallPops, hurts = snd.hurts, bigs = snd.bigHurts;
            snd.Pop(far); snd.PopSmall(far); snd.Hurt(false, far); snd.Hurt(true, far);
            Expect("a bubble popped far away can't be heard (nor hurts)", snd.pops == pops && snd.smallPops == small && snd.hurts == hurts && snd.bigHurts == bigs);
            snd.Pop(here + new Vector3(5f, 0f, 0f)); snd.PopSmall(here); snd.Hurt(false, here); snd.Hurt(true, here + new Vector3(0f, 0f, 8f));
            Expect("one popped nearby can", snd.pops == pops + 1 && snd.smallPops == small + 1 && snd.hurts == hurts + 1 && snd.bigHurts == bigs + 1);
            Debug.Log("[Spork] kin and hearing check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: Call Mate sends pink waves out of the mouth, a look-alike mate with spinning hearts turns up close by and
        /// slowly swims over; touching it makes it lay an egg and swim off, the camera zooms into the egg and the editor opens;
        /// closing the editor hatches the player from the egg. Saves previews of the mate coming and the zoom into the egg.
        [MenuItem("Spork/Check Mating")]
        public static void CheckMating()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var nibbler = CellDesign.Starter();
            nibbler.name = "Nibbler";
            CreatureLibrary.UseForNow(new List<CreatureEntry> { new CreatureEntry { design = nibbler, size = CreatureSize.Normal } });
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Random.InitState(4);
            game.BuildWorld();
            var player = game.player;
            var cam = game.cam;
            var court = game.courtship;
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);

            var mine = new CellDesign { name = "Lovebug", bodyColor = new Color(0.95f, 0.6f, 0.75f, 0.62f) };
            mine.Add("jaw", 0f);
            mine.Add("flagellum", 180f);
            mine.Add("eye", 25f);
            game.FinishNewGame(mine);
            foreach (var o in game.obstacles.obstacles) o.transform.position += new Vector3(500f, 0f, 0f);
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            float s = player.transform.localScale.x;

            // Call Mate: the song, pink waves from the mouth, and a mate close by.
            int songs = game.sounds.mateCalls;
            // A wild cell and one of the player's kind nearby, to see them run from the egg.
            game.creatures.creatures.First(c => !c.kin).transform.position = new Vector3(-12f, 0f, 0f);
            game.creatures.creatures.First(c => c.kin).transform.position = new Vector3(10f, 0f, -8f);
            game.CallMate();
            float now = Time.time;
            Expect("Call Mate sings the mating call", game.sounds.mateCalls == songs + 1 && court.phase == Courtship.Phase.Approach);
            Expect("pink waves come out of the cell's mouth", court.waves != null && court.waves.transform.IsChildOf(player.transform)
                && court.waves.Step(now + 0.06f) > 0 && RoarLines.Pink.r > 0.9f && RoarLines.Pink.b > 0.6f && RoarLines.Pink.g < 0.6f);
            var mate = court.mate;
            float start = (mate.position - player.transform.position).magnitude;
            Debug.Log($"[Spork] mate '{court.mateBody.design.name}' with {court.mateBody.design.parts.Count} parts turned up {start:0.0} away; {court.hearts.Count} hearts");
            Expect("a mate turns up close by", Mathf.Abs(start - Courtship.SpawnDistance * s) < 0.5f);
            Expect("it looks just like the player's cell", court.mateBody.design.name == "Lovebug" && court.mateBody.design.parts.Count == mine.parts.Count && Mathf.Approximately(mate.localScale.x, s));
            var ringMiddle = court.hearts.Aggregate(Vector3.zero, (a, h) => a + h.localPosition) / court.hearts.Count;
            Expect("hearts spin round its head", court.hearts.Count == Courtship.Hearts && court.hearts.All(h => h.gameObject.activeSelf && h.localPosition.y > 1f)
                && (new Vector3(ringMiddle.x, 0f, ringMiddle.z) - new Vector3(court.Head.x, 0f, court.Head.z)).magnitude < 0.25f && court.Head.z > 0f);
            var heart0 = court.hearts[0].localPosition;
            court.Step(0.25f);
            Expect("the hearts move round", (court.hearts[0].localPosition - heart0).magnitude > 0.3f);
            Expect("pressing Call Mate again doesn't bring another", !court.Call() && court.mate == mate);

            // It swims over, slowly.
            float t = 0f, lastGap = start;
            bool closing = true;
            Vector3 eggAt = default;
            bool shot = false;
            while (court.phase == Courtship.Phase.Approach && t < 20f)
            {
                court.Step(1f / 60f);
                t += 1f / 60f;
                if (court.phase != Courtship.Phase.Approach) break;
                float gap = (mate.position - player.transform.position).magnitude;
                if (gap > lastGap + 0.01f) closing = false;
                lastGap = gap;
                if (!shot && t > 1.5f)
                {
                    shot = true;
                    cam.Snap();
                    court.mateBody.Animate(t);
                    Render(cam.Cam, Path.Combine(outDir, "19-mate-coming.png"));
                }
            }
            Debug.Log($"[Spork] the mate reached the player after {t:0.0}s (it started {start:0.0} away)");
            Expect("it swims over to the player", closing && court.phase == Courtship.Phase.Leaving);
            Expect("slowly", t > (start - 2f) / (Courtship.ApproachSpeed * s) && t < 15f);

            // Touching: an egg, and the mate swims off as the camera zooms in.
            Expect("it lays an egg", court.egg != null && court.egg.gameObject.activeInHierarchy);
            Expect("the hearts disappear once the egg is laid", court.hearts.Count == 0 && !mate.GetComponentsInChildren<Transform>().Any(x => x.name == "heart"));
            // The egg: a round, flat circle, light yellow in the middle and darker yellow at the edge.
            var eggTex = Courtship.EggTexture();
            int en = eggTex.width;
            Color Px(float u, float v) => eggTex.GetPixel((int)((u * 0.5f + 0.5f) * (en - 1)), (int)((v * 0.5f + 0.5f) * (en - 1)));
            Color mid = Px(0f, 0f), rim = Px(0.9f, 0f), rimUp = Px(0f, 0.9f), corner = Px(0.95f, 0.95f);
            bool flatCircle = court.egg.GetComponentsInChildren<Renderer>().Length == 1 && court.egg.Find("shell").GetComponent<MeshFilter>().sharedMesh == FoodSpawner.Quad;
            Debug.Log($"[Spork] egg: middle {mid}, edge {rim}, corner alpha {corner.a:0.00}");
            Expect("the egg is a round circle (one flat disc, nothing outside the circle)", flatCircle && corner.a < 0.01f && rim.a > 0.9f && rimUp.a > 0.9f && Mathf.Abs(rim.r - rimUp.r) < 0.02f);
            Expect("light yellow in the middle, darker yellow at the edges", mid.r > 0.95f && mid.g > 0.9f && mid.b < 0.75f
                && rim.r > 0.8f && rim.g < mid.g - 0.15f && rim.b < 0.3f);
            eggAt = court.egg.position;
            Expect("the egg is right by the player", (new Vector3(eggAt.x, 0f, eggAt.z) - player.transform.position).magnitude < 3f * s);
            // Every creature round about swims away from the egg, even while the game holds still.
            var nearEgg = game.creatures.creatures.Where(c => (c.transform.position - court.egg.position).magnitude < Courtship.ScareRadius * s).ToList();
            Debug.Log($"[Spork] {nearEgg.Count} creatures near the egg ({nearEgg.Count(c => c.kin)} of them the player's kind)");
            Expect("creatures near the egg are scared off", nearEgg.Count > 0 && nearEgg.All(c => c.Scared));
            var scaredOne = nearEgg.OrderBy(c => (c.transform.position - court.egg.position).magnitude).First();
            float scaredGap = (scaredOne.transform.position - court.egg.position).magnitude;
            for (int f = 0; f < 60; f++) scaredOne.Step(1f / 60f);
            Debug.Log($"[Spork] the nearest went from {scaredGap:0.0} to {(scaredOne.transform.position - court.egg.position).magnitude:0.0} from the egg in 1 s");
            Expect("and swim away from it", (scaredOne.transform.position - court.egg.position).magnitude > scaredGap + 1f);
            Expect("the game holds still and the camera turns to the egg", game.mode == CellStageGame.Mode.Transition && cam.target == court.egg);
            float atEgg = (mate.position - eggAt).magnitude;
            while (court.clock < Courtship.ZoomTime * 0.7f) court.Step(1f / 60f);
            float away = (mate.position - eggAt).magnitude;
            Debug.Log($"[Spork] after {court.clock:0.0} s the mate is {away:0.0} from the egg (was {atEgg:0.0}); camera close-up {cam.closeUp:0.00}");
            Expect("the mate swims off", away > atEgg + 1.5f);
            Expect("the camera zooms into the egg", cam.closeUp < 0.6f);
            cam.Snap();
            Render(cam.Cam, Path.Combine(outDir, "20-egg-zoom.png"));
            while (court.phase == Courtship.Phase.Leaving && court.clock < 5f) court.Step(1f / 60f);
            Expect("then the body editor opens", game.mode == CellStageGame.Mode.Editing && game.editor.IsOpen && court.phase == Courtship.Phase.Hatching);
            Expect("the mate is gone and the view is back to normal", court.mate == null && Mathf.Approximately(cam.closeUp, 1f) && cam.target == player.transform);

            // Closing the editor: the new cell hatches from the egg.
            var changed = mine.Clone();
            changed.Add("eye", -25f);
            // Something in the middle of the pool, to be cleared away.
            var midRock = game.obstacles.Make(ObstacleKind.Bubble, 6f, new Vector3(3f, 0f, 2f));
            var midWild = game.creatures.creatures.First(c => !c.kin);
            midWild.transform.position = new Vector3(-4f, 0f, 3f);
            var midKin = game.creatures.creatures.First(c => c.kin);
            midKin.transform.position = new Vector3(5f, 0f, -5f);
            game.CloseEditor(changed, game.dna);
            float clearR = Courtship.ClearRadius * s;
            Expect("the player hatches in the middle of the pool", court.egg == null && court.phase == Courtship.Phase.None && game.mode == CellStageGame.Mode.Swimming
                && player.transform.position.magnitude < 0.01f);
            Debug.Log($"[Spork] after hatching: nearest creature {game.creatures.creatures.Min(c => c.transform.position.magnitude):0.0} from the middle, bubble moved to {midRock.transform.position.magnitude:0.0}");
            Expect("everything close by is cleared away", !game.creatures.creatures.Any(c => c.transform.position.magnitude < clearR)
                && !game.creatures.creatures.Contains(midWild) && game.creatures.Kin.Count() == CreatureSpawner.KinCount && midRock.transform.position.magnitude >= clearR);

            // A mate that can't reach the player gives up and swims off.
            game.CallMate();
            court.clock = Courtship.GiveUpTime + 0.1f;
            court.Step(1f / 60f);
            Expect("a mate that can't reach you gives up", court.phase == Courtship.Phase.GivingUp);
            for (int f = 0; f < 200; f++) court.Step(1f / 60f);
            Expect("and swims away", court.phase == Courtship.Phase.None && court.mate == null);
            // Dying or swimming up clears it all away.
            game.CallMate();
            court.Cancel();
            Expect("cancelling clears the mate away", !court.Active && court.mate == null && court.egg == null);
            Debug.Log("[Spork] mating check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: stones and shells (obstacles 3 and 4) are in the pool from their own shaded drawings, vary in size and turn,
        /// and can be shoved: a stone slowly, a shell of the same size hardly at all. Saves a preview.
        [MenuItem("Spork/Check Stones And Shells")]
        public static void CheckStonesAndShells()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Random.InitState(9);
            game.BuildWorld();
            var field = game.obstacles;
            var player = game.player;

            var stones = field.obstacles.FindAll(o => o.kind == ObstacleKind.Stone);
            var shells = field.obstacles.FindAll(o => o.kind == ObstacleKind.Shell);
            string MatName(Obstacle o) => o.GetComponentInChildren<MeshRenderer>().sharedMaterial?.name ?? "none";
            string Range(List<Obstacle> l, System.Func<Obstacle, float> f) => l.Count == 0 ? "-" : $"{l.Min(f):0} to {l.Max(f):0}";
            Debug.Log($"[Spork] {stones.Count} stones ({(stones.Count > 0 ? MatName(stones[0]) : "-")}, sizes {Range(stones, o => o.size)}, turned {Range(stones, o => o.roll)} degrees)");
            Debug.Log($"[Spork] {shells.Count} shells ({(shells.Count > 0 ? MatName(shells[0]) : "-")}, sizes {Range(shells, o => o.size)}, turned {Range(shells, o => o.roll)} degrees)");
            Expect("stones and shells are in the pool, each with its own drawing", stones.Count == field.stones && shells.Count == field.shells
                && MatName(stones[0]) == "Stone" && MatName(shells[0]) == "Shell");
            Expect("they vary in size", stones.Max(o => o.size) - stones.Min(o => o.size) > 2.5f && shells.Max(o => o.size) - shells.Min(o => o.size) > 2.5f);
            Expect("they lie at random turns (nearly all different)", stones.Concat(shells).Select(o => Mathf.Round(o.roll)).Distinct().Count() >= (stones.Count + shells.Count) * 0.9f
                && stones.Concat(shells).Max(o => o.roll) - stones.Concat(shells).Min(o => o.roll) > 180f);
            var mat = stones[0].GetComponentInChildren<MeshRenderer>().sharedMaterial;
            // No white page round the drawings: the background is see-through, the drawing itself solid.
            foreach (var tm in new[] { mat, shells[0].GetComponentInChildren<MeshRenderer>().sharedMaterial })
            {
                var tex = (Texture2D)tm.GetTexture("_BaseMap");
                var readable = new Texture2D(2, 2);
                readable.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(tex)));
                float corner = readable.GetPixel(3, 3).a, middle = readable.GetPixel(readable.width / 2, readable.height / 2).a;
                Debug.Log($"[Spork] {tm.name} drawing: corner see-through {1f - corner:0.00}, middle solid {middle:0.00}");
                Expect($"the {tm.name.ToLower()} has no background round it", corner < 0.01f && middle > 0.95f);
            }
            Debug.Log($"[Spork] stone shading {mat.GetFloat("_ShadeStrength"):0.0}, shine {mat.GetFloat("_Highlight"):0.00}; shell shine {shells[0].GetComponentInChildren<MeshRenderer>().sharedMaterial.GetFloat("_Highlight"):0.00}");
            var glass = field.obstacles.First(o => o.kind == ObstacleKind.Bubble).GetComponentInChildren<MeshRenderer>().sharedMaterial;
            Expect("bubbles have no shadow line under them, big or tiny", glass.GetColor("_ShadowColor").a == 0f && field.BitMaterial.GetColor("_ShadowColor").a == 0f && glass.GetFloat("_Glass") > 0.2f);
            {
                // The shapes drifting over the deep water: whenever one jumps round to the other side, nobody can see it.
                var water = game.decor;
                var keep = game.player.transform.position;
                var was = water.Shapes().ToList();
                int jumps = 0;
                float worst = 0f, quickest = 0f;
                for (int f = 0; f < 1800; f++)
                {
                    game.player.transform.position += new Vector3(6f, 0f, 2.5f) / 30f;
                    water.Step(1f / 30f, f / 30f);
                    var now = water.Shapes().ToList();
                    for (int i = 0; i < now.Count; i++)
                    {
                        quickest = Mathf.Max(quickest, Mathf.Abs(now[i].shown - was[i].shown));
                        if ((now[i].at - was[i].at).magnitude < 5f) continue;
                        jumps++;
                        worst = Mathf.Max(worst, was[i].shown, now[i].shown);
                    }
                    was = now;
                }
                game.player.transform.position = keep;
                water.Step(0f, 0f);
                Debug.Log($"[Spork] a minute of swimming: {jumps} shapes went round to the other side, showing at most {worst:0.000}; the quickest fade was {quickest:0.000} in a frame");
                Expect("shapes on the sea floor fade away before they go, and fade in", jumps > 20 && worst < 0.02f && quickest < 0.05f);
                Expect("the ones near the player show fully", was.Count > 0 && Decor.Shown(new Vector3(20f, 0f, 10f), 62f) == 1f);
            }
            Expect("both are shaded, with a drop shadow", mat.shader.name == "Spork/Sprite" && mat.GetFloat("_ShadeStrength") > 1.5f
                && shells[0].GetComponentInChildren<MeshRenderer>().sharedMaterial.GetColor("_ShadowColor").a > 0.2f);
            // However each one is turned, its light still comes from the top left of the screen.
            var turned = stones.OrderBy(o => Mathf.Abs(o.roll - 180f)).First();
            var mpb = new MaterialPropertyBlock();
            turned.GetComponentInChildren<MeshRenderer>().GetPropertyBlock(mpb);
            var lightOnScreen = Quaternion.Euler(0f, 0f, turned.roll) * (Vector3)(Vector2)mpb.GetVector("_LightDir");
            Debug.Log($"[Spork] a stone turned {turned.roll:0} degrees is lit from ({lightOnScreen.x:0.00}, {lightOnScreen.y:0.00}) on screen");
            Expect("the light stays top left however they're turned", lightOnScreen.x < -0.4f && lightOnScreen.y > 0.5f);

            // (Calm water for these tests: the currents are put back afterwards.)
            var keptCurrents = game.currents.currents.ToList();
            game.currents.currents.Clear();
            // Push test: the player swims straight at a stone, then at a shell of the same size, for 3 seconds each.
            foreach (var o in field.obstacles) o.transform.position += new Vector3(0f, 0f, 500f);
            foreach (var c in game.creatures.creatures) c.transform.position += new Vector3(0f, 0f, -500f);
            foreach (var f in game.food.items) f.transform.position += new Vector3(0f, 0f, -500f);
            float Push(ObstacleKind kind, out float swum)
            {
                var start = new Vector3(-40f, 0f, 0f);
                player.transform.SetPositionAndRotation(start, Quaternion.Euler(0f, 90f, 0f));
                player.Velocity = Vector3.zero;
                float r = player.body.Radius * player.transform.localScale.x * 0.8f;
                var o = field.Make(kind, 6f, start + new Vector3(r + 6f * 0.31f + 0.05f, 0f, 0f));
                var from = o.transform.position;
                var dir = Vector3.right;
                const float dt = 1f / 60f;
                for (int f = 0; f < 180; f++)
                {
                    // Swims like the player does: speeding up toward full speed ahead.
                    player.Velocity = Vector3.Lerp(player.Velocity, dir * player.stats.speed, 1f - Mathf.Exp(-3.5f * dt));
                    player.transform.position += player.Velocity * dt;
                    field.Resolve(dt);
                }
                swum = player.stats.speed * 3f;
                float moved = (o.transform.position - from).magnitude;
                o.transform.position += new Vector3(0f, 0f, 500f);
                return moved;
            }
            float stoneMoved = Push(ObstacleKind.Stone, out float free);
            float shellMoved = Push(ObstacleKind.Shell, out _);
            Debug.Log($"[Spork] pushing for 3 s (free swimming would go {free:0.0}): a stone moved {stoneMoved:0.00}, a shell of the same size {shellMoved:0.00}");
            Expect("a stone can be pushed", stoneMoved > 1f);
            Expect("but it's hard (much slower than swimming)", stoneMoved < free * 0.4f);
            Expect("a shell is super hard to move", shellMoved > 0.02f && shellMoved < stoneMoved * 0.2f);

            // A shoved stone stops against a bubble instead of going through it, and keeps sliding a little after a push.
            var stone = field.Make(ObstacleKind.Stone, 6f, new Vector3(40f, 0f, 0f));
            var wall = field.Make(ObstacleKind.Bubble, 6f, new Vector3(40f + stone.radius + 1.5f + 1f, 0f, 0f));
            stone.drift = new Vector3(6f, 0f, 0f);
            field.Slide(0.05f);
            float slid = stone.transform.position.x - 40f;
            for (int f = 0; f < 120; f++) field.Slide(1f / 60f);
            float gapToBubble = (wall.transform.position - stone.transform.position).magnitude - stone.radius - wall.radius;
            Debug.Log($"[Spork] a stone sliding into a bubble stopped {gapToBubble:0.00} from it");
            Expect("a stone keeps sliding a little after a shove", slid > 0.1f);
            Expect("and stops against a bubble", gapToBubble > -0.02f && !wall.popped);
            CellAssets.Kill(stone.gameObject); field.obstacles.Remove(stone);
            CellAssets.Kill(wall.gameObject); field.obstacles.Remove(wall);

            // A current carries a stone along with it (slower than the water), but not a heavy shell.
            var flowing = new CurrentField.Current { centre = new Vector3(40f, 0f, 0f), dir = Vector3.right, length = 60f, width = 20f, strength = CurrentField.Speed };
            game.currents.currents.Add(flowing);
            var drifter = field.Make(ObstacleKind.Stone, 6f, new Vector3(30f, 0f, 0f));
            var anchor = field.Make(ObstacleKind.Shell, 6f, new Vector3(30f, 0f, 6f));
            for (int f = 0; f < 180; f++) field.Slide(1f / 60f);
            float carried = drifter.transform.position.x - 30f, shellCarried = (anchor.transform.position - new Vector3(30f, 0f, 6f)).magnitude;
            Debug.Log($"[Spork] in a current for 3 s a stone drifted {carried:0.0} (the water goes {CurrentField.Speed * 3f:0.0}), a shell {shellCarried:0.00}");
            Expect("currents carry stones along, slower than the water", carried > 1.5f && carried < CurrentField.Speed * 3f && Mathf.Abs(drifter.transform.position.z) < 0.01f);
            Expect("but not shells", shellCarried < 0.01f);
            CellAssets.Kill(drifter.gameObject); field.obstacles.Remove(drifter);
            CellAssets.Kill(anchor.gameObject); field.obstacles.Remove(anchor);
            game.currents.currents.Clear();
            game.currents.currents.AddRange(keptCurrents);

            // Preview: stones and shells of different sizes and turns around the player.
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 20f, 0f));
            field.Make(ObstacleKind.Stone, 9f, new Vector3(-7.5f, 0f, 4f));
            field.Make(ObstacleKind.Stone, 4f, new Vector3(-3f, 0f, -5f));
            field.Make(ObstacleKind.Stone, 6f, new Vector3(9f, 0f, 5.5f));
            field.Make(ObstacleKind.Shell, 9.5f, new Vector3(6f, 0f, -4f));
            field.Make(ObstacleKind.Shell, 5f, new Vector3(1f, 0f, 6.5f));
            foreach (var o in field.obstacles) typeof(Obstacle).GetMethod("LateUpdate", Any).Invoke(o, null);
            game.cam.Snap();
            game.food.FaceAll(game.cam.Cam);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(game.cam.Cam, Path.Combine(outDir, "22-stones-and-shells.png"));
            Debug.Log("[Spork] stones and shells check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the editor's Front/Back tag hides over its arrow; the player is knocked back when their spike sticks in; toxin glands leave poison trails that sting
        /// others; creatures with parts the player lacks drop them, glowing gold, and picking one up unlocks it.
        [MenuItem("Spork/Check Spikes Poison Drops")]
        public static void CheckSpikesPoisonDrops()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            CellDesign Make(string name, params (string id, float angle)[] parts)
            {
                var d = new CellDesign { name = name };
                foreach (var (id, a) in parts) d.Add(id, a);
                return d;
            }
            var stinger = new CreatureEntry { design = Make("Stinger", ("jaw", 0f), ("toxin", 160f), ("flagellum", 180f)), size = CreatureSize.Normal };
            var sparky = new CreatureEntry { design = Make("Sparky", ("sieve", 0f), ("spark", 90f), ("cilia", 270f)), size = CreatureSize.Small };
            var plain = new CreatureEntry { design = Make("Plain", ("sieve", 0f), ("flagellum", 180f)), size = CreatureSize.Normal };
            CreatureLibrary.UseForNow(new List<CreatureEntry> { stinger, sparky, plain });
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Random.InitState(21);
            game.BuildWorld();
            var player = game.player;
            var velF = typeof(PlayerCell).GetField("velocity", Any);
            game.FinishNewGame(Make("Prickle", ("jaw", 0f), ("spike", 90f), ("flagellum", 180f), ("eye", 25f)));
            game.safeUntil = float.MaxValue;
            var field = game.obstacles;

            foreach (var o in field.obstacles) o.transform.position += new Vector3(500f, 0f, 0f);
            foreach (var c in game.creatures.creatures) c.transform.position += new Vector3(0f, 0f, 400f);

            float pr = player.body.Radius * player.transform.localScale.x * 0.8f;
            void Reset(Vector3 at) { player.transform.SetPositionAndRotation(at, Quaternion.identity); player.body.Animate(0f); velF.SetValue(player, Vector3.zero); }
            Vector3 SpikeTip() => player.body.SpikeTips().First();

            // The player's spike pops a bubble: the player is knocked back off it.
            Reset(new Vector3(30f, 0f, 30f));
            var tip = SpikeTip();
            var bubble = field.Make(ObstacleKind.Bubble, 4f, tip + (tip - player.transform.position).normalized * 0.8f);
            field.Resolve(0.02f);
            var kick = (Vector3)velF.GetValue(player);
            var awayFromBubble = (player.transform.position - bubble.transform.position).normalized;
            Debug.Log($"[Spork] spike popped a bubble: knocked back at {kick.magnitude:0.0}, {Vector3.Dot(kick.normalized, awayFromBubble):0.00} of it away from the bubble");
            Expect("popping a bubble with a spike knocks the player back", bubble.popped && kick.magnitude >= PlayerCell.SpikeBump * 0.9f && Vector3.Dot(kick.normalized, awayFromBubble) > 0.8f);

            // A creature bites the player's spike: it is hurt and jumps back, and the player is knocked back too.
            Reset(new Vector3(-30f, 0f, -30f));
            tip = SpikeTip();
            var biter = game.creatures.creatures.First(c => c.entry == stinger);
            var outward = (tip - player.transform.position).normalized;
            biter.transform.rotation = Quaternion.LookRotation(-outward);
            biter.body.Animate(0f);
            var mouth = biter.body.MouthTips().First().tip - biter.transform.position;
            biter.transform.position = tip - mouth;
            float biterHp = biter.health;
            typeof(CreatureCell).GetField("biteReady", Any).SetValue(biter, 0f);
            typeof(CreatureCell).GetMethod("BitePlayer", Any).Invoke(biter, new object[] { game, player, 1f });
            kick = (Vector3)velF.GetValue(player);
            var awayFromBiter = (player.transform.position - biter.transform.position).normalized;
            Debug.Log($"[Spork] a creature bit the spike: it lost {biterHp - biter.health:0} health; player knocked back at {kick.magnitude:0.0}");
            Expect("a creature biting the spike is hurt", biter.health < biterHp && player.health == player.maxHealth);
            Expect("and the player is knocked back too", kick.magnitude >= PlayerCell.SpikeBump * 0.9f && Vector3.Dot(kick.normalized, awayFromBiter) > 0.8f);

            // Snapper jaw meets snapper jaw, mouth to mouth: both bounce backwards and nobody is bitten.
            foreach (var playerBites in new[] { false, true })
            {
                player.Heal();
                Reset(new Vector3(30f, 0f, -30f));
                var jawTip = player.body.MouthTips().First(m => m.def.id == "jaw").tip;
                biter.transform.rotation = Quaternion.LookRotation(Vector3.back);
                biter.body.Animate(0f);
                biter.transform.position = Vector3.zero;
                var theirTip = biter.body.MouthTips().First(m => m.def.id == "jaw").tip;
                biter.transform.position = jawTip - theirTip + Vector3.forward * 0.05f;
                biter.health = biter.maxHealth;
                biter.velocity = Vector3.zero;
                typeof(CreatureCell).GetField("biteReady", Any).SetValue(biter, 0f);
                typeof(CreatureCell).GetField("jumpUntil", Any).SetValue(biter, 0f);
                typeof(PlayerCell).GetField("biteReady", Any).SetValue(player, 0f);
                if (playerBites) typeof(PlayerCell).GetMethod("BiteCreatures", Any).Invoke(player, new object[] { game });
                else typeof(CreatureCell).GetMethod("BitePlayer", Any).Invoke(biter, new object[] { game, player, 1f });
                var pv = (Vector3)velF.GetValue(player);
                Debug.Log($"[Spork] jaw meets jaw ({(playerBites ? "player" : "creature")} bites): player knocked back at {pv.z:0.0}, creature at {biter.velocity.z:0.0}; health {player.health:0}/{biter.health:0}");
                Expect($"jaws hitting mouth to mouth bounce both cells backwards ({(playerBites ? "player" : "creature")} bites)", pv.z < -Combat.JawBounce * 0.9f && biter.velocity.z > Combat.JawBounce * 0.9f
                    && player.health == player.maxHealth && biter.health == biter.maxHealth);
            }
            // Jaws that only pass near each other don't bounce, from in front or from the side; as soon as they touch, they do.
            {
                Reset(new Vector3(30f, 0f, -30f));
                biter.transform.position = Vector3.zero;
                var meet = player.body.MouthTips().First(m => m.def.id == "jaw").tip - biter.body.MouthTips().First(m => m.def.id == "jaw").tip;
                bool Clash(Vector3 off) { biter.transform.position = meet + off; return Combat.JawsClash(player.body, biter.body, out _); }
                float ahead = 0f, beside = 0f;
                for (float g = 0f; g < 3f; g += 0.01f) { if (Clash(Vector3.forward * g)) ahead = g; if (Clash(Vector3.right * g)) beside = g; }
                float wide = player.body.Jaws().First().radius * 2f;
                Debug.Log($"[Spork] jaws bounce up to {ahead:0.00} apart in front and {beside:0.00} to the side (a jaw is {wide:0.00} wide)");
                Expect("jaws bounce only when they touch", ahead < 0.15f && beside <= wide + 0.15f && Clash(Vector3.zero));
                // The tip is a real point of the jaw.
                var jawModel = player.body.PartModel(player.body.design.parts.First(x => x.id == "jaw").uid);
                float real = jawModel.GetComponentsInChildren<MeshFilter>().SelectMany(mf => mf.sharedMesh.vertices.Select(v => jawModel.InverseTransformPoint(mf.transform.TransformPoint(v)).z)).Max();
                float used = jawModel.InverseTransformPoint(player.body.MouthTips().First(m => m.def.id == "jaw").tip).z;
                Expect($"a jaw's reach ends where its drawing does ({used:0.00} and {real:0.00})", Mathf.Abs(real - used) < 0.03f);

                // Long thin cells side by side: pushed apart only when their sides touch.
                var needle = Make("Needle", ("sieve", 0f));
                needle.length = 1.9f;
                needle.width = 0.55f;
                var n1 = game.creatures.Spawn(new CreatureEntry { design = needle, size = CreatureSize.Normal }, new Vector3(0f, 0f, 60f));
                var n2 = game.creatures.Spawn(new CreatureEntry { design = needle, size = CreatureSize.Normal }, new Vector3(0f, 0f, 60f));
                n1.transform.rotation = n2.transform.rotation = Quaternion.identity;
                var apart = typeof(CreatureSpawner).GetMethod("Separate", Any | System.Reflection.BindingFlags.Static);
                float Pushed(Vector3 off)
                {
                    n1.transform.position = new Vector3(0f, 0f, 60f);
                    n2.transform.position = n1.transform.position + off;
                    apart.Invoke(null, new object[] { n1.transform, n1.body, 1f, n2.transform, n2.body, 1f });
                    return (n2.transform.position - n1.transform.position).magnitude - off.magnitude;
                }
                float side = n1.body.W * n1.Scale * 2f, end = n1.body.L * n1.Scale * 2f;
                float clearSide = Pushed(Vector3.right * (side + 0.05f)), clearEnd = Pushed(Vector3.forward * (end + 0.05f)), into = Pushed(Vector3.right * side * 0.6f), nose = Pushed(Vector3.forward * end * 0.6f);
                Debug.Log($"[Spork] two needles ({side:0.0} wide, {end:0.0} long together): pushed {clearSide:0.00} beside each other, {clearEnd:0.00} end to end; overlapping {into:0.00} and {nose:0.00}");
                Expect("bodies push each other only when their outlines meet", clearSide < 0.001f && clearEnd < 0.001f && into > 0.1f && nose > 0.1f);
                foreach (var c in new[] { n1, n2 }) { game.creatures.creatures.Remove(c); Object.DestroyImmediate(c.gameObject); }
            }
            // Biting a cell with a toxin gland is safe: only its trail stings.
            {
                Reset(new Vector3(-30f, 0f, 30f));
                player.Heal();
                biter.health = biter.maxHealth;
                biter.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
                biter.body.Animate(0f);
                biter.transform.position = player.body.MouthTips().First(m => m.def.id == "jaw").tip + Vector3.forward * biter.body.W * biter.Scale * 0.95f;
                typeof(PlayerCell).GetField("biteReady", Any).SetValue(player, 0f);
                typeof(PlayerCell).GetMethod("BiteCreatures", Any).Invoke(player, new object[] { game });
                Debug.Log($"[Spork] biting the side of a cell with a toxin gland: it has {biter.health:0}/{biter.maxHealth:0} left, the player {player.health:0}");
                Expect("biting a cell with a toxin gland doesn't hurt the player", biter.health < biter.maxHealth && player.health == player.maxHealth);
                biter.health = biter.maxHealth;
                typeof(CreatureCell).GetField("fleeUntil", Any).SetValue(biter, 0f);
            }
            biter.velocity = Vector3.zero;
            typeof(CreatureCell).GetField("jumpUntil", Any).SetValue(biter, 0f);

            // Meat-eaters sometimes hunt other cells: the hunter picks a cell nearby, chases it and bites it; the bitten
            // cell runs away from the hunter.
            {
                var hunted = game.creatures.creatures.First(c => c.entry == plain);
                // (In still water: a current that happens to lie here would carry them both off sideways.)
                var streams = game.currents;
                game.currents = null;
                var huntSpot = new Vector3(60f, 0f, 60f);
                biter.transform.SetPositionAndRotation(huntSpot, Quaternion.LookRotation(Vector3.forward));
                hunted.transform.SetPositionAndRotation(huntSpot + new Vector3(0f, 0f, 5f), Quaternion.LookRotation(Vector3.forward));
                biter.health = biter.maxHealth;
                hunted.health = hunted.maxHealth;
                biter.velocity = hunted.velocity = Vector3.zero;
                typeof(CreatureCell).GetField("biteReady", Any).SetValue(biter, 0f);
                typeof(CreatureCell).GetField("fleeUntil", Any).SetValue(hunted, 0f);
                typeof(CreatureCell).GetField("fleeUntil", Any).SetValue(biter, 0f);
                var picked = biter.PickPrey(game);
                var notPlant = game.creatures.creatures.First(c => c.entry == plain).PickPrey(game);
                Expect("a meat-eater can pick another cell to hunt (a plant-eater never does)", picked == hunted && notPlant == null && CreatureCell.HuntChance > 0f && CreatureCell.HuntChance < 1f);
                biter.huntTarget = hunted;
                biter.huntUntil = Time.time + CreatureCell.HuntTime;
                biter.nextHuntRoll = float.MaxValue;
                float startGap = 5f, gapAtBite = 0f;
                bool bit = false;
                for (int f = 0; f < 240; f++)
                {
                    biter.Step(1f / 30f);
                    if (!bit) hunted.velocity = Vector3.zero;
                    hunted.Step(1f / 30f);
                    if (!bit && hunted.health < hunted.maxHealth) { bit = true; gapAtBite = (hunted.transform.position - biter.transform.position).magnitude; }
                    if (bit && f > 200) break;
                }
                float gapAfter = (hunted.transform.position - biter.transform.position).magnitude;
                Debug.Log($"[Spork] hunt: bitten {bit} (health {hunted.health:0}/{hunted.maxHealth:0}), gap {startGap:0.0} -> {gapAtBite:0.0} at the bite -> {gapAfter:0.0} after; player health {player.health:0}");
                Expect("the hunter chases the other cell and bites it", bit && hunted.health < hunted.maxHealth);
                Expect("the bitten cell runs away from the hunter (not from the player)", gapAfter > gapAtBite + 0.5f);
                game.currents = streams;
                biter.huntTarget = null;
                biter.nextHuntRoll = 0f;
                hunted.health = hunted.maxHealth;
                foreach (var c in new[] { biter, hunted }) { c.transform.position += new Vector3(0f, 0f, 300f); c.velocity = Vector3.zero; }
                typeof(CreatureCell).GetField("fleeUntil", Any).SetValue(hunted, 0f);
            }

            // The render distance: things far from the player are hidden (and far cells stop animating); near ones show.
            {
                var rd = game.renderDistance;
                var keepPos = player.transform.position;
                player.transform.position = Vector3.zero;
                var nearCell = game.creatures.creatures.First(c => c.entry == plain);
                var farCell = biter;
                var keepNear = nearCell.transform.position;
                var keepFar = farCell.transform.position;
                nearCell.transform.position = new Vector3(6f, 0f, 0f);
                farCell.transform.position = new Vector3(0f, 0f, RenderDistance.Distance + 20f);
                var farFood = game.food.items.First(f => f.gameObject.activeSelf);
                var nearFood = game.food.items.Last(f => f.gameObject.activeSelf);
                farFood.transform.position = new Vector3(-(RenderDistance.Distance + 10f), 0f, 0f);
                nearFood.transform.position = new Vector3(0f, 0f, 5f);
                rd.Check();
                bool Drawn(Component c) => c.GetComponentsInChildren<Renderer>(true).All(r => r.enabled);
                bool Undrawn(Component c) => c.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled);
                Debug.Log($"[Spork] render distance {RenderDistance.Distance}: {rd.HiddenCount} things hidden; far cell hidden {Undrawn(farCell)}, near cell drawn {Drawn(nearCell)}");
                Expect("far cells and food are hidden, and far cells stop animating", Undrawn(farCell) && farCell.far && !farCell.body.enabled && Undrawn(farFood) && !farFood.enabled);
                Expect("near cells and food are drawn as usual", Drawn(nearCell) && !nearCell.far && nearCell.body.enabled && Drawn(nearFood));
                farCell.transform.position = new Vector3(0f, 0f, 10f);
                farFood.transform.position = new Vector3(3f, 0f, 3f);
                rd.Check();
                Expect("they come back when the player gets near", Drawn(farCell) && !farCell.far && farCell.body.enabled && Drawn(farFood) && farFood.enabled);
                rd.ShowAll();
                nearCell.transform.position = keepNear;
                farCell.transform.position = keepFar;
                player.transform.position = keepPos;
                Expect("the drifting background wasn't made bigger (it follows the player anyway)", game.decor.GetComponentsInChildren<Renderer>(true).Length < 500);
                int seaweed = game.food.items.Count(f => f.kind == FoodKind.Plant);
                // Food used to stop 80 out from the middle, with 190 pieces of seaweed there: counted the same way, for the same space.
                float thick = seaweed * (80f * 80f) / (game.food.radius * game.food.radius);
                Debug.Log($"[Spork] seaweed in the pool: {seaweed}, {thick:0} in the space that used to hold 190");
                Expect("the seaweed is thinner than it used to be (190)", thick <= 120f && thick >= 80f);
            }

            // Poison: a toxin gland leaves a trail of clouds as the cell swims.
            var poison = game.poison;
            poison.Clear();
            Reset(new Vector3(0f, 0f, -60f));
            biter.transform.SetPositionAndRotation(new Vector3(0f, 0f, 20f), Quaternion.Euler(0f, 90f, 0f));
            biter.velocity = biter.transform.forward * 3f;
            biter.health = biter.maxHealth;
            for (int f = 0; f < 90; f++) { biter.Step(1f / 60f); poison.Step(1f / 60f); }
            int trail = poison.clouds.Count;
            Debug.Log($"[Spork] a swimming cell with a toxin gland left {trail} poison clouds in 1.5 s");
            Expect("a toxin gland leaves a poison trail while swimming", trail >= 4 && poison.clouds.All(c => c.r != null && c.owner == biter));
            Expect("not on the cell that left it", !poison.InPoison(biter, biter.body, false, out _));
            var cloud = poison.clouds[0];
            Reset(cloud.at);
            float hp0 = player.health;
            poison.Step(0.01f);
            float afterSting = player.health;
            poison.Step(0.01f);
            Debug.Log($"[Spork] player in the poison: health {hp0:0} -> {afterSting:0}, then {player.health:0} straight after");
            Expect("anything swimming into the trail is hurt", Mathf.Approximately(hp0 - afterSting, player.maxHealth * PlayerCell.PoisonShare));
            Expect("a little at a time, not every frame", Mathf.Approximately(player.health, afterSting));
            {
                // Close to a cloud, but with nothing of it on the body: no sting. Nor once it has all but faded.
                player.Heal();
                var one = poison.clouds.OrderBy(c => c.age).First();
                float edge = player.body.W * player.transform.localScale.x + one.radius;
                bool At(float share) { player.transform.SetPositionAndRotation(one.at + Vector3.right * edge * share, Quaternion.identity); return poison.clouds.Where(c => c != one).ToList() is var rest && Alone(rest); }
                bool Alone(List<PoisonTrail.Cloud> rest) { foreach (var c in rest) poison.clouds.Remove(c); bool hit = poison.InPoison(player, player.body, true, out _); poison.clouds.AddRange(rest); return hit; }
                bool inside = At(0.6f), beside = At(1f);
                float age = one.age;
                one.age = one.life * 0.9f;
                bool faded = At(0f);
                one.age = age;
                Debug.Log($"[Spork] sting: body in the cloud {inside}, body just beside it {beside}, in a cloud nearly gone {faded}");
                Expect("the trail stings only where it can be seen", inside && !beside && !faded);
                Reset(cloud.at);
            }
            var victim = game.creatures.creatures.First(c => c.entry == plain);
            victim.transform.position = poison.clouds[1].at;
            float vHp = victim.health;
            poison.Step(0.01f);
            Expect("creatures are hurt by it too", victim.health < vHp);
            player.Heal();

            // The player's own trail stings wild creatures, but never the player's own kind.
            poison.Clear();
            var toxic = game.design.Clone();
            toxic.Add("toxin", 200f);
            player.Apply(toxic);
            Reset(new Vector3(40f, 0f, 0f));
            player.body.swim = 1f;
            poison.Leak(player, player.body, 1f);
            var mine = poison.clouds.Single();
            var pal = game.creatures.creatures.First(c => c.kin);
            pal.transform.position = mine.at;
            victim.transform.position = mine.at + new Vector3(0.2f, 0f, 0f);
            float palHp = pal.health;
            vHp = victim.health;
            // Wait out the sting gap (this creature was stung a moment ago).
            poison.Step(PoisonTrail.StingGap + 0.01f);
            Expect("the player's trail stings wild cells, not the player's kind", victim.health < vHp && pal.health == palHp && player.health == player.maxHealth);
            poison.Clear();
            poison.Leak(player, player.body, 0f);
            Expect("a cell sitting still leaves no trail", poison.clouds.Count == 0);
            {
                // A small creature's trail is small too: smaller even than its size alone would make it.
                var leaker = CellDesign.Starter();
                leaker.Add("toxin", 180f);
                var tiny = game.creatures.Spawn(new CreatureEntry { design = leaker, size = CreatureSize.Small }, new Vector3(-40f, 0f, -40f));
                var usual = game.creatures.Spawn(new CreatureEntry { design = leaker, size = CreatureSize.Normal }, new Vector3(40f, 0f, -40f));
                poison.Leak(tiny, tiny.body, 1f);
                poison.Leak(usual, usual.body, 1f);
                float tinyR = poison.clouds[0].radius, usualR = poison.clouds[1].radius;
                Debug.Log($"[Spork] toxin puffs: small creature {tinyR:0.00} (size {tiny.Scale:0.0}), normal creature {usualR:0.00} (size {usual.Scale:0.0})");
                Expect("a small creature leaves a small trail", tinyR < usualR * tiny.Scale / usual.Scale * 0.6f);
                // A swimming small creature leaves one steady stream (puffs overlapping, no gaps), and it fades sooner.
                poison.Clear();
                tiny.transform.rotation = Quaternion.identity;
                for (int f = 0; f < 60; f++)
                {
                    tiny.transform.position += Vector3.forward * 4f / 60f;
                    poison.Leak(tiny, tiny.body, 1f);
                }
                var stream = poison.clouds.Where(c => c.owner == tiny).ToList();
                float widest = 0f;
                for (int i = 1; i < stream.Count; i++) widest = Mathf.Max(widest, (stream[i].at - stream[i - 1].at).magnitude / (stream[i].radius + stream[i - 1].radius));
                Debug.Log($"[Spork] small creature swimming 4 units left {stream.Count} puffs; the widest step is {widest:0.00} of two puffs' radii; they last {stream[0].life:0.0} s (normal {PoisonTrail.Life:0.0} s)");
                Expect("a small cell's poison is a steady stream, not dots", stream.Count >= 10 && widest < 0.5f);
                Expect("and its trail is short", stream.All(c => c.life < PoisonTrail.Life * 0.6f) && PoisonTrail.LifeFor(usual) == PoisonTrail.Life);
                poison.Clear();
                foreach (var c in new[] { tiny, usual }) { game.creatures.creatures.Remove(c); Object.DestroyImmediate(c.gameObject); }
            }
            {
                // Spark organs shock whatever touches them: the cell is hurt and sparks dance all over it.
                var shocks = game.shocks;
                shocks.Clear();
                var away = game.creatures.creatures.ToDictionary(c => c, c => c.transform.position);
                foreach (var c in away.Keys) c.transform.position += new Vector3(0f, 0f, 900f);
                var keepMine = game.design;
                var sparkMe = game.design.Clone();
                sparkMe.Add("spark", 90f);
                player.Apply(sparkMe);
                player.Heal();
                Reset(new Vector3(20f, 0f, -20f));
                var plainDesign = CellDesign.Starter();
                plainDesign.Add("sieve", 0f);
                var touched = game.creatures.Spawn(new CreatureEntry { design = plainDesign, size = CreatureSize.Normal }, player.transform.position + new Vector3(player.body.Radius * player.transform.localScale.x * 1.9f, 0f, 0f));
                float tHp = touched.health;
                int heard = game.sounds != null ? game.sounds.shocks : 0;
                shocks.Step(0.02f);
                Debug.Log($"[Spork] the player's spark: creature health {tHp:0} -> {touched.health:0}, {shocks.zaps.Count} cell crackling with {shocks.zaps.Sum(z => z.pieces.Count)} spark pieces");
                Expect("the player's spark organ shocks a creature that touches it", touched.health < tHp && shocks.zaps.Count == 1 && shocks.zaps[0].target == touched.transform
                    && shocks.zaps[0].pieces.Count == SparkShocks.Bolts * SparkShocks.Kinks && player.health == player.maxHealth);
                Expect("with a shock sound", game.sounds == null || game.sounds.shocks == heard + 1);
                game.cam.Snap();
                game.food.FaceAll(game.cam.Cam);
                Render(game.cam.Cam, Path.Combine(Path.GetFullPath("Logs/previews"), "38-spark-shock.png"));
                var before = shocks.zaps[0].pieces.Select(p => p.t.position).ToList();
                shocks.Step(SparkShocks.Flicker + 0.01f);
                Expect("the sparks dance about over it", shocks.zaps.Count == 1 && shocks.zaps[0].pieces.Select(p => p.t.position).Zip(before, (a, b) => (a - b).magnitude).Max() > 0.05f
                    && shocks.zaps[0].pieces.All(p => (p.t.position - touched.transform.position).magnitude < touched.body.Radius * touched.Scale * 1.6f));
                float tHp2 = touched.health;
                shocks.Step(0.2f);
                Expect("then it has to charge up before it can shock again", touched.health == tHp2);
                shocks.Step(SparkShocks.ShockTime);
                Expect("and the sparks die away", shocks.zaps.Count == 0);
                shocks.Step(1.8f);
                Expect("the organ takes 3 seconds to charge up again (still nothing after 2.9 s)", SparkShocks.Charge == 3f && touched.health == tHp2);
                shocks.Step(SparkShocks.Charge);
                Expect("charged again, it shocks again", touched.health < tHp2);
                // A shock that kills: the creature leaves the pool in the middle of the step, with another still to look at.
                game.creatures.creatures.Remove(touched);
                game.creatures.creatures.Insert(0, touched);
                touched.health = 1f;
                shocks.Step(SparkShocks.Charge + 0.1f);
                Expect("a shock can kill, and the creature is gone from the pool", touched == null && !game.creatures.creatures.Contains(touched));
                // (Its dropped part goes, so the drops below start from none.)
                game.drops.Clear();
                shocks.Clear();

                // A wild creature's spark shocks the player; the player's own kind never do.
                player.Apply(keepMine);
                player.Heal();
                var zapper = CellDesign.Starter();
                zapper.Add("spark", 0f);
                var wildZapper = game.creatures.Spawn(new CreatureEntry { design = zapper, size = CreatureSize.Normal }, player.transform.position + new Vector3(0f, 0f, player.body.Radius * player.transform.localScale.x * 1.9f));
                shocks.Step(0.02f);
                Expect("a creature's spark organ shocks the player", player.health < player.maxHealth && shocks.zaps.Count == 1 && shocks.zaps[0].target == player.transform);
                shocks.Clear();
                player.Heal();
                wildZapper.kin = true;
                shocks.Step(SparkShocks.Charge + 0.1f);
                Expect("but the player's own kind never shock", player.health == player.maxHealth && shocks.zaps.Count == 0);
                game.creatures.creatures.Remove(wildZapper);
                Object.DestroyImmediate(wildZapper.gameObject);
                shocks.Clear();
                foreach (var kv in away) if (kv.Key != null) kv.Key.transform.position = kv.Value;

                // The shock sound: the "Underwater BZZT" the user picked.
                var clips = game.sounds != null ? game.sounds.shock : new List<AudioClip>();
                Debug.Log("[Spork] shock sounds: " + string.Join(", ", clips.Select(c => $"{c.name} {c.length:0.00}s, loudness {Loudness(c):0.00}")));
                Expect("there is one shock sound, the Underwater BZZT, and it can be heard", clips.Count == 1 && clips[0].name == "Shock bzzt" && Loudness(clips[0]) > 0.03f && clips[0].length > 0.3f);
            }

            // Dropped parts: a creature with a part the player hasn't got drops it when killed, glowing gold.
            var drops = game.drops;
            var stingerOne = game.creatures.creatures.First(c => c.entry == stinger);
            var at = new Vector3(-20f, 0f, 20f);
            stingerOne.transform.position = at;
            stingerOne.Hurt(9999f, Vector3.zero);
            var drop = drops.items.FirstOrDefault();
            Debug.Log($"[Spork] killed a {stinger.design.name}: dropped {(drop != null ? drop.partId : "nothing")}");
            Expect("a creature with a part the player lacks drops it", drop != null && drop.partId == "toxin" && (drop.root.position - at).magnitude < 0.01f);
            Expect("with a gold aura round it", drop != null && drop.aura != null && drop.auraR.enabled);
            var plainOne = game.creatures.creatures.First(c => c.entry == plain);
            plainOne.Hurt(9999f, Vector3.zero);
            Expect("a creature with nothing new drops nothing", drops.items.Count == 1);
            var smallOne = game.creatures.creatures.First(c => c.entry == sparky);
            smallOne.transform.position = new Vector3(-26f, 0f, 22f);
            game.SwallowCreature(smallOne);
            Debug.Log($"[Spork] swallowed a {sparky.design.name}: drops now {string.Join(", ", drops.items.Select(d => d.partId))}");
            Expect("swallowing one whole drops its part too", drops.items.Count == 2 && drops.items.Any(d => d.partId == "spark" || d.partId == "cilia"));

            // Preview: the drops and a poison trail.
            Reset(new Vector3(-23f, 0f, 14f));
            game.cam.Snap();
            drops.Step(0.3f);
            poison.Clear();
            biter.health = biter.maxHealth;
            if (!game.creatures.creatures.Contains(biter)) biter = game.creatures.creatures.First(c => c.entry == stinger);
            biter.transform.SetPositionAndRotation(new Vector3(-30f, 0f, 10f), Quaternion.Euler(0f, 90f, 0f));
            biter.velocity = biter.transform.forward * 3f;
            for (int f = 0; f < 60; f++) { biter.Step(1f / 60f); poison.Step(1f / 60f); }
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(game.cam.Cam, Path.Combine(outDir, "21-drops-and-poison.png"));

            // Picking one up unlocks it.
            Reset(drop.root.position);
            drops.Step(0.01f);
            Expect("swimming into a dropped part unlocks it", game.IsUnlocked("toxin") && !drops.items.Contains(drop));

            // The editor: hovering a spine arrow hides the Front or Back tag next to it.
            game.OpenEditor();
            var editor = game.editor;
            var T = typeof(Spork.UI.CellEditor);
            var frontTag = (RectTransform)T.GetField("frontTag", Any).GetValue(editor);
            var backTag = (RectTransform)T.GetField("backTag", Any).GetValue(editor);
            var spine = T.GetMethod("UpdateSpine", Any);
            spine.Invoke(editor, new object[] { false, 0 });
            Expect("over the front arrow, Front hides (Back stays)", !frontTag.gameObject.activeSelf && backTag.gameObject.activeSelf);
            spine.Invoke(editor, new object[] { false, 1 });
            Expect("over the back arrow, Back hides (Front stays)", frontTag.gameObject.activeSelf && !backTag.gameObject.activeSelf);
            spine.Invoke(editor, new object[] { false, -1 });
            Expect("off the arrows, both show", frontTag.gameObject.activeSelf && backTag.gameObject.activeSelf);
            Debug.Log("[Spork] spikes, poison and drops check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: most seaweed grows in patches, with some stragglers, before and after swimming up.
        public static void CheckSeaweed()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var food = game.food;
            void Count(string when)
            {
                var plants = food.items.FindAll(x => x.kind == FoodKind.Plant && x.gameObject.activeSelf);
                int inPatch = plants.FindAll(x => food.patches.Exists(c => (x.transform.position - c).magnitude <= food.patchRadius + 0.01f)).Count;
                int loners = plants.Count - inPatch;
                Debug.Log($"[Spork] {when}: {food.patches.Count} patches, {inPatch} seaweed in patches, {loners} stragglers");
                Expect(when + ": most seaweed is in patches", inPatch >= plants.Count * 0.7f);
                Expect(when + ": some stragglers", loners >= 5);
                Expect(when + ": patches are spread out", food.patches.Count >= 10);
            }
            Count("at the start");
            food.ScatterAll();
            Count("after swimming up");
            Debug.Log("[Spork] seaweed check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: the swim-up looks left, then right, then rises, takes 4 seconds, and lands the cell in the middle
        /// of the new zone with room around it.
        public static void CheckSwimUp()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            foreach (var at in new[] { 0f, 0.4f, 0.8f, 1.2f, 1.46f, 1.9f, 2.3f, 2.7f, 3.0f, 3.1f, 3.5f, 4f })
            {
                var p = CellStageGame.SwimUpPose(at);
                Debug.Log($"[Spork] t={at:0.00}s turn {p.turn:0} rise {p.rise:0.0} tip {p.tip:0.00} wash {p.wash:0.00}{(p.arrived ? " (new zone)" : "")}");
            }
            var left = CellStageGame.SwimUpPose(0.8f); var right = CellStageGame.SwimUpPose(1.46f); var mid = CellStageGame.SwimUpPose(1.9f);
            Expect("looks left first", left.turn < -50f && left.rise == 0f);
            Expect("then looks right", right.turn > 50f && right.rise == 0f);
            Expect("then faces forward and rises", Mathf.Abs(mid.turn) < 1f && CellStageGame.SwimUpPose(2.7f).rise > 1f);
            Expect("the screen is fully washed over as it arrives", CellStageGame.SwimUpPose(3.09f).wash > 0.95f);
            bool flat = true;
            for (float s = 0f; s <= 4f; s += 0.05f) flat &= CellStageGame.SwimUpPose(s).tip == 0f;
            bool steadyRise = true;
            for (float s = 1.9f; s < 3.1f; s += 0.05f) steadyRise &= CellStageGame.SwimUpPose(s).turn == 0f;
            Expect("it rises facing forward, without tipping or turning", flat && steadyRise);
            Expect("the whole swim-up takes 4 seconds", CellStageGame.SwimUpTime == 4f && CellStageGame.SwimUpPose(3.99f).wash < 0.05f && !CellStageGame.SwimUpPose(3f).arrived && CellStageGame.SwimUpPose(3.2f).arrived);

            CreatureLibrary.UseForNow(new List<CreatureEntry> { new CreatureEntry { design = CellDesign.Starter(), size = CreatureSize.Normal, zone = 1 } });
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var player = game.player;
            player.transform.SetPositionAndRotation(new Vector3(35f, 0f, -20f), Quaternion.Euler(0f, 130f, 0f));
            typeof(CellStageGame).GetMethod("EnterZone", Any).Invoke(game, new object[] { 1 });
            var pos = player.transform.position;
            Debug.Log($"[Spork] after swimming up: zone {game.zone}, player at {pos}, facing {player.transform.forward}");
            Expect("the cell starts in the middle of the new zone", game.zone == 1 && pos.sqrMagnitude < 0.0001f);
            Expect("it faces up the screen", Vector3.Dot(player.transform.forward, game.cam.Cam.transform.up) > 0.99f);
            float nearFood = game.food.items.FindAll(x => x.gameObject.activeSelf).ConvertAll(x => (x.transform.position - pos).magnitude).Min();
            float nearBubble = game.obstacles.obstacles.ConvertAll(o => (o.transform.position - pos).magnitude - o.radius).DefaultIfEmpty(99f).Min();
            Debug.Log($"[Spork] nearest food {nearFood:0.0} away, nearest obstacle edge {nearBubble:0.0} away, {game.creatures.creatures.Count} creatures");
            Expect("nothing is dropped right on top of it", nearFood > 5.9f && nearBubble > 5f);
            Expect("the camera is over it", (new Vector3(game.cam.Cam.transform.position.x, 0f, game.cam.Cam.transform.position.z) - pos).magnitude < 0.01f);
            Debug.Log("[Spork] swim-up check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: the stalk eye only shows in the dev creature maker, and swimming bodies wiggle with their parts riding along.
        /// Saves a picture of a stalk-eyed creature in the creature editor.
        public static void CheckStalkAndWiggle()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var snail = CellDesign.Starter();
            snail.parts.RemoveAll(p => p.id == "eye");
            snail.Add("eye_stalk", -28f);
            snail.Add("eye_stalk", 28f);
            snail.name = "Snail eyes";
            var entry = new CreatureEntry { design = snail, size = CreatureSize.Normal };
            CreatureLibrary.UseForNow(new List<CreatureEntry> { entry });

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var editor = game.editor;
            var tilesF = typeof(Spork.UI.CellEditor).GetField("tiles", Any);
            GameObject StalkTile()
            {
                foreach (var tile in (System.Collections.IList)tilesF.GetValue(editor))
                {
                    var def = (PartDef)tile.GetType().GetField("def").GetValue(tile);
                    if (def.id == "eye_stalk") return (GameObject)tile.GetType().GetField("go").GetValue(tile);
                }
                return null;
            }
            Expect("the stalk eye has a picture tile", StalkTile() != null && game.Icon("eye_stalk") != null);
            game.OpenEditor();
            Expect("players don't see the stalk eye", StalkTile() != null && !StalkTile().activeSelf);
            typeof(Spork.UI.CellEditor).GetMethod("Close", Any).Invoke(editor, null);
            game.OpenMaker();
            game.EditCreature(entry, e => { });
            Expect("the creature maker offers the stalk eye", editor.CreatureMode && StalkTile().activeSelf);
            Expect("a stalk-eyed creature can see", CellStats.From(snail).sight > 0f);

            var cam = game.cam.Cam;
            UiKit_Capture(editor.Canvas, cam);
            editor.Body.Animate(1f);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(cam, Path.Combine(outDir, "11-stalk-eyes.png"));

            // Wiggle: a swimming body sways and squashes, and its parts stay stuck to it.
            var body = game.player.body;
            var shell = (Transform)typeof(CellBody).GetField("shell", Any).GetValue(body);
            var mouth = body.PartModel(game.player.body.design.parts.Find(p => p.id == "siphon").uid);
            var restF = (System.Collections.IDictionary)typeof(CellBody).GetField("rest", Any).GetValue(body);
            body.swim = 1f;
            float maxSway = 0f, worstDrift = 0f;
            for (float t = 0f; t < 1f; t += 0.05f)
            {
                body.Animate(t);
                float yaw = Mathf.DeltaAngle(0f, shell.localEulerAngles.y);
                maxSway = Mathf.Max(maxSway, Mathf.Abs(yaw));
                // Where the mouth sits, seen from the wiggling membrane, should match its resting spot.
                var restPos = (((Vector3 pos, Quaternion rot))restF[mouth]).pos;
                var seen = Quaternion.Inverse(shell.localRotation) * mouth.localPosition;
                var (_, stretch) = body.Wiggle(t);
                worstDrift = Mathf.Max(worstDrift, (Vector3.Scale(seen, new Vector3(1f / stretch.x, 1f, 1f / stretch.z)) - restPos).magnitude);
            }
            Debug.Log($"[Spork] swimming: body sways up to {maxSway:0.0} degrees; mouth drifts at most {worstDrift:0.0000} from the membrane");
            Expect("a swimming body wiggles", maxSway > 5f);
            Expect("parts ride along with the wiggle", worstDrift < 0.001f);
            body.swim = 0f;
            body.Animate(0.37f);
            var still = (((Vector3 pos, Quaternion rot))restF[mouth]).pos;
            body.swim = 1f;
            body.wiggle = false;
            body.Animate(0.37f);
            Expect("wiggle can be held off (during the swim-up)", Quaternion.Angle(shell.localRotation, Quaternion.identity) < 0.01f);
            body.wiggle = true;
            body.swim = 0f;
            body.Animate(0.37f);
            Expect("a still body doesn't wiggle", Quaternion.Angle(shell.localRotation, Quaternion.identity) < 0.01f && (mouth.localPosition - still).magnitude < 1e-4f);
            // Flagella in a mirrored pair sweep opposite ways: the left one is the right one's mirror image.
            var twinTails = CellDesign.Starter();
            twinTails.parts.RemoveAll(p => p.id == "flagellum");
            var rightTail = twinTails.Add("flagellum", 130f);
            var leftTail = twinTails.Add("flagellum", -130f);
            body.Build(twinTails);
            body.swim = 1f;
            body.beat = 1.1f;
            body.Animate(0.5f);
            var rv = body.PartModel(rightTail.uid).GetComponent<PartVisual>();
            var lv = body.PartModel(leftTail.uid).GetComponent<PartVisual>();
            float ry = Mathf.DeltaAngle(0f, rv.joints[0].localEulerAngles.y), ly = Mathf.DeltaAngle(0f, lv.joints[0].localEulerAngles.y);
            Debug.Log($"[Spork] flagellum bend: right {ry:0.0} degrees, left {ly:0.0} degrees");
            Expect("the left flagellum sweeps opposite to the right one", Mathf.Abs(ry) > 5f && Mathf.Abs(ry + ly) < 0.01f && !rv.mirrored && lv.mirrored);
            body.swim = 0f;
            Debug.Log("[Spork] stalk and wiggle check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: snapper jaws pop bubbles (and snap doing it); mouths sit still until they bite or eat, then the jaw
        /// snaps shut and the sieve folds its bristles in. Saves 16-jaw-bite.png and 17-sieve-gulp.png.
        public static void CheckMouths()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var field = game.obstacles;
            var player = game.player;
            foreach (var o in field.obstacles) o.transform.position += new Vector3(500f, 0f, 0f);

            PartVisual Mouth(CellBody b, string id) => b.PartModel(b.design.parts.Find(q => q.id == id).uid).GetComponent<PartVisual>();
            (PartDef def, Vector3 tip) Tip(CellBody b, string id)
            {
                foreach (var m in b.MouthTips()) if (m.def.id == id) return (m.def, m.tip);
                return (null, default);
            }

            // A jaw at the front of the cell bites into a bubble and pops it; a sieve mouth doesn't.
            var jawCell = new CellDesign();
            jawCell.Add("jaw", 0f);
            player.Apply(jawCell);
            player.body.Animate(0f);
            var jaw = Mouth(player.body, "jaw");
            jaw.actAt = -99f;
            var jt = Tip(player.body, "jaw").tip;
            var fwd = player.transform.forward;
            var b1 = field.Make(ObstacleKind.Bubble, 4f, new Vector3(jt.x, 0f, jt.z) + fwd * 1.0f);
            field.Resolve(0.02f);
            Expect("a snapper jaw pops a bubble", b1.popped);
            Expect("the jaw snaps as it pops it", jaw.actAt > -99f);

            var sieveCell = new CellDesign();
            sieveCell.Add("sieve", 0f);
            player.Apply(sieveCell);
            player.body.Animate(0f);
            var st = Tip(player.body, "sieve").tip;
            var b2 = field.Make(ObstacleKind.Bubble, 4f, new Vector3(st.x, 0f, st.z) + fwd * 1.0f);
            field.Resolve(0.02f);
            Expect("a sieve mouth doesn't pop bubbles", !b2.popped);
            CellAssets.Kill(b2.gameObject);
            field.obstacles.Remove(b2);

            // Eating with the sieve makes it gulp.
            var sieve = Mouth(player.body, "sieve");
            sieve.actAt = -99f;
            var food = game.food.items.Find(f => f.kind == FoodKind.Plant && f.gameObject.activeSelf);
            food.eaten = false;
            food.transform.position = new Vector3(st.x, 0f, st.z);
            typeof(PlayerCell).GetMethod("TryEat", Any).Invoke(player, new object[] { game });
            Expect("eating makes the sieve gulp", food.eaten && sieve.actAt > -99f);

            // The motions themselves, on a cell with both mouths.
            var both = new CellDesign();
            both.Add("jaw", 0f);
            both.Add("sieve", 180f);
            var body = player.body;
            player.Apply(both);
            jaw = Mouth(body, "jaw");
            sieve = Mouth(body, "sieve");
            float Open(float t) { body.Animate(t); return Mathf.DeltaAngle(0f, jaw.joints[1].localEulerAngles.y); }
            float Fold(float t) { body.Animate(t); return Quaternion.Angle(Quaternion.Euler(0f, 0f, 0f) * sieve.joints[0].localRotation, Quaternion.Euler(0f, 0f, 0f) * RestOf(sieve)); }
            Quaternion RestOf(PartVisual v) => ((List<Quaternion>)typeof(PartVisual).GetField("rest", Any).GetValue(v))[0];
            jaw.actAt = sieve.actAt = -99f;
            float restOpen = Open(10f), restFold = Fold(10f);
            jaw.Act(10f);
            sieve.Act(10f);
            float wide = Open(10f + PartVisual.BiteTime * 0.35f), shut = Open(10f + PartVisual.BiteTime * 0.5f), after = Open(10f + PartVisual.BiteTime * 1.1f);
            float folded = Fold(10f + PartVisual.GulpTime * 0.5f), unfolded = Fold(10f + PartVisual.GulpTime * 1.1f);
            Debug.Log($"[Spork] jaw opening: rest {restOpen:0}, bite wide {wide:0}, snapped {shut:0}, after {after:0}; sieve bristles: rest {restFold:0}, gulp {folded:0}, after {unfolded:0}");
            Expect("the jaw sits a little open at rest", restOpen > 5f && restOpen < 18f);
            Expect("a bite opens it wide and snaps it shut", wide > 35f && shut < 0f && Mathf.Abs(after - restOpen) < 6f);
            Expect("a gulp folds the sieve bristles in, then lets them go", folded > 35f && unfolded < 8f && restFold < 8f);

            // Pictures: the jaw mid-bite and the sieve mid-gulp, up close in the editor.
            game.OpenEditor();
            var editor = game.editor;
            T_SetWorking(editor, both);
            var eb = editor.Body;
            var ej = Mouth(eb, "jaw");
            var es = Mouth(eb, "sieve");
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            ej.Act(20f);
            eb.Animate(20f + PartVisual.BiteTime * 0.35f);
            Render(game.cam.Cam, Path.Combine(outDir, "16-jaw-bite.png"));
            ej.actAt = -99f;
            es.Act(30f);
            eb.Animate(30f + PartVisual.GulpTime * 0.5f);
            Render(game.cam.Cam, Path.Combine(outDir, "17-sieve-gulp.png"));
            Debug.Log("[Spork] mouths check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        static void T_SetWorking(Spork.UI.CellEditor editor, CellDesign d)
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            var w = d.Clone();
            typeof(Spork.UI.CellEditor).GetField("working", Any).SetValue(editor, w);
            editor.Body.Build(w);
        }

        /// Check: movement parts add their speed once however many there are; currents push the player, other cells
        /// and food downstream and leave the player's start calm. Saves 15-current.png.
        public static void CheckCurrentsAndSpeed()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            float Speed(params string[] ids)
            {
                var d = new CellDesign();
                for (int i = 0; i < ids.Length; i++) d.Add(ids[i], -150f + i * 37f, i % 2 == 0 ? 0.6f : 1.6f);
                return CellStats.From(d).speed;
            }
            float bare = Speed();
            Debug.Log($"[Spork] speed: bare {bare:0.0}, 1 flagellum {Speed("flagellum"):0.0}, 3 flagella {Speed("flagellum", "flagellum", "flagellum"):0.0}, " +
                      $"2 cilia {Speed("cilia", "cilia"):0.0}, 1 jet {Speed("jet"):0.0}, 3 jets {Speed("jet", "jet", "jet"):0.0}, flagellum+cilia+jet {Speed("flagellum", "cilia", "jet"):0.0}");
            Expect("flagella give 1 speed however many", Mathf.Approximately(Speed("flagellum"), bare + 1f) && Mathf.Approximately(Speed("flagellum", "flagellum", "flagellum"), bare + 1f));
            Expect("cilia give 1 speed however many", Mathf.Approximately(Speed("cilia"), bare + 1f) && Mathf.Approximately(Speed("cilia", "cilia", "cilia"), bare + 1f));
            Expect("pulse jets give 2 speed however many", Mathf.Approximately(Speed("jet"), bare + 2f) && Mathf.Approximately(Speed("jet", "jet", "jet"), bare + 2f));
            Expect("different movement parts add up", Mathf.Approximately(Speed("flagellum", "cilia", "jet"), bare + 4f));

            CreatureLibrary.UseForNow(new List<CreatureEntry> { new CreatureEntry { design = CellDesign.Starter(), size = CreatureSize.Normal } });
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var field = game.currents;
            Debug.Log($"[Spork] {field.currents.Count} currents, {field.currents.Sum(c => c.bubbles.Count)} tiny bubbles; Time.deltaTime {Time.deltaTime}");
            Expect("there are currents", field.currents.Count == CurrentField.Count);
            Expect("each current shows tiny bubbles", field.currents.All(c => c.bubbles.Count > 20 && c.bubbles.All(b => b.size < 0.4f)));
            Expect("the player starts in calm water", field.Flow(game.player.transform.position) == Vector3.zero);
            var cur = field.currents[0];
            var mid = cur.centre;
            Expect("the water flows along the current, full strength in the middle", Vector3.Dot(field.Flow(mid).normalized, cur.dir) > 0.999f && Mathf.Abs(field.Flow(mid).magnitude - cur.strength) < 0.01f || field.currents.Count(c => c.Strength(mid) > 0f) > 1);
            Expect("and not at all outside it", field.Flow(mid + new Vector3(cur.dir.z, 0f, -cur.dir.x) * cur.width).magnitude < 0.01f || field.currents.Count(c => c.Strength(mid + new Vector3(cur.dir.z, 0f, -cur.dir.x) * cur.width) > 0f) > 0);

            // Bubbles stream downstream.
            var along0 = cur.bubbles[0].along;
            field.Step(cur, 0.2f);
            var along1 = cur.bubbles[0].along;
            Expect("the bubbles move downstream", along1 > along0 || along1 < along0 - cur.length * 0.5f);

            // The player, a creature and a piece of food in the current all get carried along.
            var player = game.player;
            var creature = game.creatures.creatures[0];
            var food = game.food.items.Find(f => f.gameObject.activeSelf && !f.eaten);
            player.transform.position = mid;
            creature.transform.position = mid + cur.dir * 3f;
            food.transform.position = mid - cur.dir * 3f;
            food.drift = Vector3.zero;
            var p0 = player.transform.position; var c0 = creature.transform.position; var f0 = food.transform.position;
            var pVel = typeof(PlayerCell).GetField("velocity", Any);
            for (int i = 0; i < 10; i++) { pVel.SetValue(player, Vector3.zero); player.Step(1f / 60f); creature.velocity = Vector3.zero; creature.Step(1f / 60f); food.Step(1f / 60f); }
            float pm = Vector3.Dot(player.transform.position - p0, cur.dir), cm = Vector3.Dot(creature.transform.position - c0, cur.dir), fm = Vector3.Dot(food.transform.position - f0, cur.dir);
            Debug.Log($"[Spork] carried downstream in 10 frames: player {pm:0.000}, creature {cm:0.000}, food {fm:0.000}");
            Expect("the current pushes the player, other cells and food", pm > 0.01f && cm > 0.01f && fm > 0.01f);

            // A look at a current from the game camera.
            player.transform.position = mid;
            game.cam.Snap();
            field.Step(cur, 0f);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(game.cam.Cam, Path.Combine(outDir, "15-current.png"));


            // The current's rushing water: Deep rush, one seamless loop, louder the closer the player is.
            var snd = game.sounds;
            var loop = snd.currentLoop;
            var data = new float[loop.samples];
            loop.GetData(data, 0);
            float Rms(int from, int count) { double s = 0; for (int i = from; i < from + count; i++) s += data[i] * data[i]; return (float)System.Math.Sqrt(s / count); }
            int w = CellSounds.Rate / 20;
            float seam = Mathf.Abs(data[data.Length - 1] - data[0]), headRms = Rms(0, w), tailRms = Rms(data.Length - w, w);
            Debug.Log($"[Spork] current loop: {loop.length:0.0}s, seam jump {seam:0.000}, loudness at start {headRms:0.000} and end {tailRms:0.000}");
            var rushSrc = snd.GetComponents<AudioSource>().FirstOrDefault(a => a.clip == loop);
            Expect("the current sound is one long loop that plays on and on", loop.length >= 6f && rushSrc != null && rushSrc.loop);
            Expect("the loop has no click where it wraps round", seam < 0.1f && headRms > 0.02f && Mathf.Abs(headRms - tailRms) < headRms * 0.6f);
            float[] at = { 0f, 5f, 12f, 20f, 26f, 40f };
            Debug.Log("[Spork] current loudness by distance: " + string.Join(", ", at.Select(d => $"{d:0} away {CellSounds.CurrentLoudness(d):0.00}")));
            Expect("it is loudest at the current and fades with distance", Mathf.Approximately(CellSounds.CurrentLoudness(0f), CellSounds.CurrentVolume)
                && CellSounds.CurrentLoudness(5f) > CellSounds.CurrentLoudness(12f) && CellSounds.CurrentLoudness(12f) > CellSounds.CurrentLoudness(20f)
                && CellSounds.CurrentLoudness(20f) > 0f && CellSounds.CurrentLoudness(40f) == 0f);
            var fieldUpd = typeof(CurrentField).GetMethod("Update", Any);
            player.transform.position = mid;
            fieldUpd.Invoke(field, null);
            snd.StepRush(5f);
            float inside = snd.RushVolume;
            // A spot about 12 from the nearest current (whichever that is: with several currents, it may not be this one).
            var nearSpot = Enumerable.Range(0, 72).Select(k => mid + Quaternion.Euler(0f, k * 5f, 0f) * Vector3.forward * (cur.width * 0.5f + 12f + (k / 36) * 6f))
                .FirstOrDefault(q => q.magnitude < PlayerCell.ArenaRadius && Mathf.Abs(field.DistanceTo(q) - 12f) < 2f);
            Debug.Log($"[Spork] near spot is {field.DistanceTo(nearSpot):0.0} from the nearest current");
            player.transform.position = nearSpot;
            fieldUpd.Invoke(field, null);
            snd.StepRush(5f);
            float near = snd.RushVolume;
            player.transform.position = mid + new Vector3(cur.dir.z, 0f, -cur.dir.x) * 500f;
            fieldUpd.Invoke(field, null);
            snd.StepRush(5f);
            float far = snd.RushVolume;
            Debug.Log($"[Spork] rush volume: in the current {inside:0.00}, about 12 away {near:0.00}, far away {far:0.00}");
            Expect("the rush gets louder as you get closer", inside > near && near > far && far == 0f);
            var zoneBefore = field.currents.Select(c => c.centre).ToList();
            typeof(CellStageGame).GetMethod("EnterZone", Any).Invoke(game, new object[] { 1 });
            Expect("a new level has new currents", field.currents.Count == CurrentField.Count && !field.currents.Select(c => c.centre).SequenceEqual(zoneBefore) && field.Flow(game.player.transform.position) == Vector3.zero);
            Debug.Log("[Spork] currents and speed check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: only the six starting parts are open in the player's editor, a mirrored pair costs one part's price,
        /// and the creature maker still offers everything. Saves 14-locked-parts.png.
        public static void CheckLocksAndMirror()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            game.StartNewGame();
            var editor = game.editor;
            var T = typeof(Spork.UI.CellEditor);
            CellDesign Working() => (CellDesign)T.GetField("working", Any).GetValue(editor);
            int Budget() => (int)T.GetField("budget", Any).GetValue(editor);
            object Held() => T.GetField("held", Any).GetValue(editor);
            void Pick(string id) => T.GetMethod("Pick", Any).Invoke(editor, new object[] { PartCatalog.Get(id), true });
            void Place(float angle) => T.GetMethod("Place", Any).Invoke(editor, new object[] { angle });
            var tilesF = T.GetField("tiles", Any);
            List<string> LockedTiles()
            {
                var ids = new List<string>();
                foreach (var tile in (System.Collections.IList)tilesF.GetValue(editor))
                {
                    var def = (PartDef)tile.GetType().GetField("def").GetValue(tile);
                    var shade = (GameObject)tile.GetType().GetField("locked").GetValue(tile);
                    var go = (GameObject)tile.GetType().GetField("go").GetValue(tile);
                    if (go.activeSelf && shade.activeSelf) ids.Add(def.id);
                }
                return ids;
            }

            var locked = LockedTiles();
            Debug.Log("[Spork] locked at the start: " + string.Join(", ", locked));
            Expect("only sieve, jaw, both eyes and flagellum are open (the spike is locked too)", locked.Count == 6
                && new[] { "siphon", "cilia", "jet", "toxin", "spark", "spike" }.All(locked.Contains));
            Expect("spiked creatures drop the spike so it can be unlocked", System.Array.IndexOf(PartDrops.Droppable, "spike") >= 0);
            Expect("the first cell starts as a bare body", Working().parts.Count == 0);
            Pick("jet");
            Expect("a locked part can't be picked up", Held() == null);
            var hintText = ((UnityEngine.UI.Text)T.GetField("infoText", Any).GetValue(editor)).text;
            Debug.Log("[Spork] clicking a locked part says: " + hintText);
            Expect("clicking a locked part says how to unlock it", hintText == "This part is locked. Kill creatures that have it to unlock it.");

            // Parts are dragged on: let go on the cell and it goes on; let go anywhere else and it's put back.
            {
                int n0 = Working().parts.Count, dna0 = Budget();
                editor.Pick(PartCatalog.Get("flagellum"), true);
                editor.LetGo(false, 0f);
                Expect("letting go of a dragged part off the cell puts it back (nothing placed, no DNA spent)", !editor.Holding && Working().parts.Count == n0 && Budget() == dna0);
                editor.Pick(PartCatalog.Get("flagellum"), true);
                editor.LetGo(true, 180f);
                Expect("letting go of it on the cell puts it on", !editor.Holding && Working().parts.Count == n0 + 1 && Working().parts[n0].id == "flagellum");
                T.GetMethod("Remove", Any).Invoke(editor, new object[] { Working().parts[n0] });
                Expect("taking it off again gives its DNA back", Working().parts.Count == n0 && Budget() == dna0);
            }

            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            editor.Body.Animate(1f);
            UiKit_Capture(editor.Canvas, game.cam.Cam);
            Render(game.cam.Cam, Path.Combine(outDir, "14-locked-parts.png"));

            // Mirror on: an eye off the centre line makes two eyes for the price of one.
            T.GetField("mirror", Any).SetValue(editor, true);
            int before = Budget(), parts = Working().parts.Count;
            Pick("eye");
            Place(60f);
            Debug.Log($"[Spork] mirrored eye: DNA {before} -> {Budget()}, parts {parts} -> {Working().parts.Count}");
            Expect("a mirrored pair of eyes costs 10, not 20", Budget() == before - 10 && Working().parts.Count == parts + 2);
            var placed = Working().parts[Working().parts.Count - 1];
            T.GetMethod("PickUp", Any).Invoke(editor, new object[] { placed });
            Place(-100f);
            Expect("moving a pair costs nothing", Budget() == before - 10 && Working().parts.Count == parts + 2);
            T.GetMethod("Remove", Any).Invoke(editor, new object[] { Working().parts[Working().parts.Count - 1] });
            Expect("removing the pair gives back 10", Budget() == before && Working().parts.Count == parts);
            T.GetField("mirror", Any).SetValue(editor, false);
            // The spike is locked at the start now; unlock it as killing a spiked creature would.
            game.Unlock("spike");
            Pick("spike");
            Place(90f);
            Expect("a spike costs 20", PartCatalog.Get("spike").cost == 20);
            Expect("one part with mirror off costs its price", Budget() == before - 20 && Working().parts.Count == parts + 1);

            Expect("a part can be unlocked later", game.Unlock("jet") && !LockedTiles().Contains("jet") && !game.Unlock("jet"));
            T.GetMethod("Close", Any).Invoke(editor, null);
            var entry = new CreatureEntry { design = CellDesign.Starter(), size = CreatureSize.Normal };
            game.OpenMaker();
            game.EditCreature(entry, e => { });
            Expect("the creature maker has no locks", LockedTiles().Count == 0);
            Pick("spark");
            Expect("the creature maker can use any part", Held() != null);
            Debug.Log("[Spork] locks and mirror check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: a new game opens on the creation screen; Swim! starts the game with the named cell. Saves 13-new-game.png.
        public static void CheckNewGame()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            game.StartNewGame();
            var editor = game.editor;
            var T = typeof(Spork.UI.CellEditor);
            var working = (CellDesign)T.GetField("working", Any).GetValue(editor);
            var doneLabel = ((UnityEngine.UI.Button)T.GetField("doneBtn", Any).GetValue(editor)).GetComponentInChildren<UnityEngine.UI.Text>();
            var hint = (UnityEngine.UI.Text)T.GetField("newGameHint", Any).GetValue(editor);
            var dnaText = (UnityEngine.UI.Text)T.GetField("dnaText", Any).GetValue(editor);
            Expect("a new game opens on the creation screen", editor.IsOpen && editor.NewGame && game.mode == CellStageGame.Mode.Editing);
            Expect("it says what to do and the button says Swim!", hint.gameObject.activeSelf && doneLabel.text == "Swim!");
            Expect("there is DNA to spend on the first cell", dnaText.text == CellStageGame.CreationDna.ToString());
            Expect("a new cell starts with no parts", working.parts.Count == 0);
            // The die rolls a new name, always with at least two vowels.
            var rolled = new List<string>();
            for (int i = 0; i < 2000; i++) rolled.Add(Spork.UI.CellEditor.RandomName());
            Debug.Log("[Spork] some rolled names: " + string.Join(", ", rolled.GetRange(0, 12)));
            Expect("every rolled name has at least two vowels", rolled.TrueForAll(n => Spork.UI.CellEditor.VowelCount(n) >= 2));
            Expect("rolled names vary", rolled.Distinct().Count() > 1000);
            var nameBefore = working.name;
            T.GetMethod("RollName", Any).Invoke(editor, null);
            Expect("the die gives the cell a new name and shows it", working.name != nameBefore
                && ((UnityEngine.UI.InputField)T.GetField("nameField", Any).GetValue(editor)).text == working.name);

            working.name = "Blubby";
            ((UnityEngine.UI.InputField)T.GetField("nameField", Any).GetValue(editor)).SetTextWithoutNotify("Blubby");
            editor.Body.Animate(1f);
            var cam = game.cam.Cam;
            UiKit_Capture(editor.Canvas, cam);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(cam, Path.Combine(outDir, "13-new-game.png"));

            // No mouth: Swim! is held back.
            var mouths = working.parts.FindAll(p => PartCatalog.Get(p.id).diet != Diet.None);
            working.parts.RemoveAll(p => PartCatalog.Get(p.id).diet != Diet.None);
            var close = T.GetMethod("Close", Any);
            close.Invoke(editor, null);
            Expect("a cell with no mouth can't start", editor.IsOpen && editor.NewGame);
            working.parts.AddRange(mouths);
            working.Add("sieve", 0f);
            working.Add("cilia", 90f);
            close.Invoke(editor, null);
            Debug.Log($"[Spork] started as '{game.design.name}' with {game.design.parts.Count} parts and {game.dna} DNA, mode {game.mode}");
            Expect("Swim! starts the game", !editor.IsOpen && !editor.NewGame && game.mode == CellStageGame.Mode.Swimming);
            Expect("the player is the cell they made", game.design.name == "Blubby" && game.design.parts.Exists(p => p.id == "cilia") && game.player.body.design.parts.Exists(p => p.id == "cilia"));
            Expect("creation DNA doesn't carry over", game.dna == game.startingDna);
            Expect("the cell starts in the middle", game.player.transform.position.sqrMagnitude < 1e-4f);
            Expect("the editor goes back to normal", doneLabel.text == "Done" && !hint.gameObject.activeSelf);
            game.OpenEditor();
            Expect("the normal editor has no new-game hint", editor.IsOpen && !editor.NewGame && !hint.gameObject.activeSelf && doneLabel.text == "Done");

            // Front and Back tags show which way the cell faces, and follow the view as it turns.
            var frontTag = (RectTransform)T.GetField("frontTag", Any).GetValue(editor);
            var backTag = (RectTransform)T.GetField("backTag", Any).GetValue(editor);
            var (frontSpot, backSpot) = editor.TagSpots();
            float mouthZ = editor.Body.MouthTips().Max(m => m.tip.z);
            Debug.Log($"[Spork] tags: front at z {frontSpot.z - Spork.UI.CellEditor.StagePos.z:0.0} (mouth tip {mouthZ - Spork.UI.CellEditor.StagePos.z:0.0}), back at z {backSpot.z - Spork.UI.CellEditor.StagePos.z:0.0}; on screen front y {frontTag.anchoredPosition.y:0}, back y {backTag.anchoredPosition.y:0}");
            Expect("Front and Back tags show in the editor", frontTag.gameObject.activeSelf && backTag.gameObject.activeSelf
                && frontTag.GetComponentInChildren<UnityEngine.UI.Text>().text == "Front" && backTag.GetComponentInChildren<UnityEngine.UI.Text>().text == "Back");
            Expect("Front sits past the mouth end, Back past the tail end", frontSpot.z > mouthZ && backSpot.z < Spork.UI.CellEditor.StagePos.z - editor.Body.L);
            Expect("seen from behind, Front is at the top of the screen", frontTag.anchoredPosition.y > backTag.anchoredPosition.y + 100f);
            T.GetField("yaw", Any).SetValue(editor, 180f);
            T.GetMethod("PlaceCamera", Any).Invoke(editor, null);
            Expect("turn the view round and the tags follow", frontTag.anchoredPosition.y < backTag.anchoredPosition.y - 100f);
            T.GetField("yaw", Any).SetValue(editor, 0f);
            T.GetMethod("PlaceCamera", Any).Invoke(editor, null);
            Debug.Log("[Spork] new game check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Check: bodies swing round at a gentle turn rate, and a dead player cell rolls belly up. Saves 12-belly-up.png.
        public static void CheckTurnAndDeath()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var stats = CellStats.From(CellDesign.Starter());
            // A full about-turn, stepped at 60 frames a second.
            var rot = Quaternion.identity;
            float time = 0f;
            while (Quaternion.Angle(rot, Quaternion.LookRotation(Vector3.back + Vector3.right * 0.01f)) > 1f && time < 10f)
            {
                rot = CellStats.Turn(rot, Vector3.back + Vector3.right * 0.01f, stats.turn, 1f / 60f);
                time += 1f / 60f;
            }
            float before = 180f / stats.turn;
            Debug.Log($"[Spork] starter cell turn stat {stats.turn:0} deg/s: an about-turn takes {time:0.00}s (it took {before:0.00}s before)");
            // Turning was slowed to a 2.7 s about-turn, then sped up again: quicker than that, but still slower than the full turn stat.
            Expect("turning round is quicker than the 2.7 s it was, but not instant", time < 2f && time > before);
            var r1 = CellStats.Turn(Quaternion.identity, Vector3.right, stats.turn, 0.1f);
            Expect("no turn is faster than its share of the turn stat", Quaternion.Angle(Quaternion.identity, r1) <= stats.turn * CellStats.TurnShare * 0.1f + 0.01f);

            foreach (var at in new[] { 0f, 0.2f, 0.35f, 0.5f, 0.7f, 1.2f, 2.2f })
                Debug.Log($"[Spork] dead t={at:0.00}s roll {CellStageGame.BellyUpRoll(at):0}");
            Expect("it starts upright", CellStageGame.BellyUpRoll(0f) == 0f);
            Expect("it is belly up after the roll and stays there", Mathf.Approximately(CellStageGame.BellyUpRoll(CellStageGame.RollTime), 180f) && Mathf.Approximately(CellStageGame.BellyUpRoll(CellStageGame.DeathTime), 180f));
            Expect("it lies belly up a while before the fade", CellStageGame.DeathTime - 0.8f - CellStageGame.RollTime >= 0.5f);

            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var player = game.player;
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(game.cam.Cam.transform.up));
            var upright = player.transform.rotation;
            player.transform.rotation = upright * Quaternion.Euler(0f, 0f, CellStageGame.BellyUpRoll(1f));
            Expect("its top faces down", Vector3.Dot(player.transform.up, Vector3.down) > 0.99f);
            Expect("it still points the way it was going", Vector3.Dot(player.transform.forward, upright * Vector3.forward) > 0.99f);
            game.cam.Snap();
            player.body.Animate(0.5f);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(game.cam.Cam, Path.Combine(outDir, "12-belly-up.png"));
            Debug.Log("[Spork] turn and death check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        public static void RenderPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Random.InitState(7);
            game.BuildWorld();
            var cam = game.cam.Cam;

            game.player.transform.SetPositionAndRotation(new Vector3(1.5f, 0f, 2f), Quaternion.Euler(0f, 25f, 0f));
            PlaceFoodNear(game);
            game.cam.Snap();
            game.food.FaceAll(cam);
            game.player.body.Animate(1.3f);
            UiKit_Capture(game.hud.Canvas, cam);

            game.dna = 48;
            game.progress = 0.62f;
            game.hud.Refresh();
            Render(cam, Path.Combine(outDir, "1-swimming.png"));

            game.progress = 1f;
            game.hud.Refresh();
            Render(cam, Path.Combine(outDir, "2-ready.png"));

            game.Advance();
            Render(cam, Path.Combine(outDir, "3-advance.png"));
            game.KeepSwimming();

            // Second zone: brighter water, a bigger cell
            game.progress = 0.3f;
            game.zone = 1;
            Decor.Atmosphere(cam, 1);
            game.decor.ApplyZone(1);
            game.player.transform.localScale = Vector3.one * (1f + game.growthPerZone);
            game.cam.grow = 1f + game.growthPerZone;
            game.cam.Snap();
            game.food.FaceAll(cam);
            game.hud.Refresh();
            Render(cam, Path.Combine(outDir, "5-shallows.png"));

            // No eyes: the world fades to black around the cell
            var blindDesign = game.design.Clone();
            blindDesign.parts.RemoveAll(p => p.id.StartsWith("eye"));
            game.player.Apply(blindDesign);
            game.player.body.Animate(1.3f);
            game.hud.SetBlind(true, true);
            Render(cam, Path.Combine(outDir, "6-blind.png"));
            game.hud.SetBlind(false, true);
            game.player.Apply(game.design);

            game.dna = 18;
            game.design.length = 1.45f;
            game.design.width = 0.8f;
            game.OpenEditor();
            var e = game.editor;
            UiKit_Capture(e.Canvas, cam);
            e.Body.Animate(1.3f);
            e.PreviewSpine();
            Render(cam, Path.Combine(outDir, "4-editor.png"));

            // The new body types and textures, in the creator.
            foreach (var (type, skin, file) in new[] { (BodyType.UShaped, BodyTexture.Normal, "31-body-u.png"), (BodyType.Sideways, BodyTexture.Smooth, "32-body-sideways-smooth.png"), (BodyType.Noodle, BodyTexture.Polygon, "33-body-noodle-polygon.png"), (BodyType.Normal, BodyTexture.MorePolygon, "34-body-more-polygon.png") })
            {
                e.SetBodyType(type);
                e.SetTexture(skin);
                e.Body.Animate(1.3f);
                e.PreviewSpine();
                Render(cam, Path.Combine(outDir, file));
            }
            e.SetBodyType(BodyType.Normal);
            e.SetTexture(BodyTexture.Normal);
            // Eyes out on the sides instead of up on top.
            var w = (CellDesign)typeof(Spork.UI.CellEditor).GetField("working", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(e);
            foreach (var p in w.parts) if (PartCatalog.Get(p.id).onTop) p.spot = 0.95f;
            e.Body.Build(w);
            e.Body.Animate(1.3f);
            Render(cam, Path.Combine(outDir, "36-eyes-on-the-side.png"));
            foreach (var p in w.parts) p.spot = 0f;

            Debug.Log("[Spork] Previews saved to " + outDir);
        }

        static void UiKit_Capture(Canvas c, Camera cam) => Spork.UI.UiKit.CaptureWith(c, cam);

        static void PlaceFoodNear(CellStageGame game)
        {
            var spots = new[]
            {
                new Vector3(-3.5f, 0f, 3.5f), new Vector3(4.5f, 0f, 4.8f), new Vector3(-1.5f, 0f, 6.5f),
                new Vector3(5.5f, 0f, 0.2f), new Vector3(-5f, 0f, -0.5f), new Vector3(2.5f, 0f, -2.5f),
            };
            int plants = 0, meats = 0;
            foreach (var f in game.food.items)
            {
                if (f.kind == FoodKind.Plant && plants < 3) f.transform.position = spots[plants++ * 2];
                else if (f.kind == FoodKind.Meat && meats < 3) f.transform.position = spots[meats++ * 2 + 1];
            }
        }

        static void Render(Camera cam, string file, int w = 1600, int h = 900)
        {
            Canvas.ForceUpdateCanvases();
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            rt.Create();
            var req = new RenderPipeline.StandardRequest();
            if (RenderPipeline.SupportsRenderRequest(cam, req))
            {
                req.destination = rt;
                RenderPipeline.SubmitRenderRequest(cam, req);
            }
            else
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
            }
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}

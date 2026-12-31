using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Fish;
using Spork.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The materials that make the underwater stages look the way they do, and the check on them.
    public static partial class SporkBuilder
    {
        /// Makes (or remakes) every material of the cell and fish stages' look, and the pictures of their parts. The scenes
        /// point at these materials, so they don't need to be built again for a change of look.
        [MenuItem("Spork/Build Sea Look")]
        public static void BuildSeaLook()
        {
            MakeSeaMaterials();
            var (_, _, part, glow) = MakeCellMaterials();
            FinishBubble();
            MakeFishMaterials();
            RenderPartIcons(part, glow);
            RenderFishPartIcons();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built the sea look");
        }

        /// Check: both water stages have their look (materials, shared skins, sunlight, plants kept out of the way), and are
        /// still quick to draw.
        [MenuItem("Spork/Check Sea Look")]
        public static void CheckSeaLook()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            foreach (var name in new[] { "SeaSkin", "SeaDeep", "SeaMotes", "SeaSpecks", "SeaBubbles", "SeaRays", "SeaSky", "SeaPlant", "SeaTurf" })
            {
                var m = Sea.Look(name);
                Expect($"the {name} look is there and its shader works", m != null && m.shader != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader));
            }
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            rt.Create();
            var tiny = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            float Ms(int times, System.Action a)
            {
                var w = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < times; i++) a();
                return (float)w.Elapsed.TotalMilliseconds / times;
            }
            void Speed(string where, Camera cam)
            {
                void Draw()
                {
                    var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, req);
                    RenderTexture.active = rt;
                    tiny.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                }
                // (The first pictures of a scene are slow, while everything is handed to the graphics card.)
                Ms(40, Draw);
                float draw = Mathf.Min(Ms(15, Draw), Ms(15, Draw), Ms(15, Draw));
                var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                int seen = Object.FindObjectsByType<MeshRenderer>().Count(r => r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds));
                Debug.Log($"[Spork] sea speed {where}: drawing {draw:0.00} ms, things in view {seen}");
                Expect($"{where} there aren't too many separate things to draw", seen < SpeedMaxThings);
                Expect($"{where} drawing leaves plenty of room for 60 pictures a second", draw < 10f);
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cells = Object.FindAnyObjectByType<Spork.Gameplay.CellStageGame>();
            cells.BuildWorld();
            Expect("light ripples down through the cell stage's water", Shader.GetGlobalVector("_SporkSea").x > 0f);
            Speed("in the cell stage", cells.cam.Cam);

            var game = OpenFishStage();
            var bay = game.bay;
            var sea = Shader.GetGlobalVector("_SporkSea");
            Expect("sunlight ripples on the sea floor, from the water's surface", sea.x > 0f && Mathf.Approximately(sea.y, Spork.FishStage.Bay.WaterY));
            var spots = bay.garden.spots;
            Debug.Log($"[Spork] the garden has {spots.Count} plants and corals in {bay.garden.patches} joined meshes");
            Expect("the bay is full of plants and corals, joined into few meshes", spots.Count > 800 && bay.garden.patches < 120);
            Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
            Expect("none of them hides the cave", spots.All(s => (Flat(s) - Spork.FishStage.Bay.CaveSpot).magnitude >= Spork.FishStage.SeaGarden.CaveClear));
            Expect("or grows where the fish starts", spots.All(s => (Flat(s) - Flat(Spork.FishStage.Bay.StartSpot)).magnitude >= Spork.FishStage.SeaGarden.StartClear));
            Expect("or on dry land", spots.All(s => s.y < Spork.FishStage.Bay.WaterY - 1f));
            Expect("and they are only to look at (nothing to bump into)", bay.garden.GetComponentsInChildren<Collider>().Length == 0);
            var skin = game.player.body.GetComponentInChildren<MeshFilter>().GetComponent<MeshRenderer>().sharedMaterial;
            Expect("the fish has scales, and fish of the same colour share one skin", skin.GetFloat("_Scales") > 0f && skin == FishSkins.Of(game.player.body.design.bodyColor, game.player.body.design.bodyTexture));
            var eyes = game.player.body.GetComponentsInChildren<Spork.Creature.CreatureEye>();
            Expect("its eyes blink together", eyes.Length == 2 && Mathf.Approximately(eyes[0].phase, eyes[1].phase));

            game.cam.Snap();
            Speed("where the fish starts", game.cam.Cam);
            float step = Ms(60, () => game.Step(1f / 60f));
            Debug.Log($"[Spork] fish stage thinking {step:0.00} ms");
            Expect("the fish stage's thinking is quick", step < SpeedMaxStep);
            var view = game.view;
            view.Follow();
            float murk = RenderSettings.fogDensity;
            Expect("under water the view fades into the blue", !view.InAir && murk > 0.01f);
            var c = game.cam.Cam.transform;
            var was = c.position;
            c.position = new Vector3(0f, Spork.FishStage.Bay.WaterY + 5f, Spork.FishStage.Bay.ShoreZ);
            view.Follow();
            Expect("above the water the air is clear", view.InAir && RenderSettings.fogDensity < murk * 0.5f);
            Speed("above the beach", game.cam.Cam);
            c.position = was;
            view.Follow();
            Expect("and it is as it was once back under", !view.InAir && Mathf.Approximately(RenderSettings.fogDensity, murk));

            OpenCreatureStage();
            Expect("the rippling light doesn't follow onto the land", Shader.GetGlobalVector("_SporkSea").x == 0f);
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tiny);
            Debug.Log("[Spork] sea look check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Close-up pictures: every cell part on two cells, the four skins, a meat eater, and a bubble.
        public static void RenderCellStudio()
        {
            ReleaseUiInput();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<Spork.Gameplay.CellStageGame>();
            game.BuildWorld();
            foreach (var o in Object.FindObjectsByType<Spork.Gameplay.Obstacle>()) o.gameObject.SetActive(false);
            foreach (var f in Object.FindObjectsByType<Spork.Gameplay.FoodItem>()) f.gameObject.SetActive(false);
            game.player.gameObject.SetActive(false);
            game.hud.gameObject.SetActive(false);
            var cam = game.cam.Cam;
            CellBody Cell(CellDesign d, float x, float z, float turn, float size = 1f)
            {
                var b = new GameObject("studio cell").AddComponent<CellBody>();
                b.Build(d);
                b.swim = 0.7f;
                b.beat = 1f + x;
                b.Animate(3f);
                b.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, turn, 0f));
                b.transform.localScale = Vector3.one * size;
                return b;
            }
            CellDesign Make(Color c, BodyTexture skin, params (string id, float angle)[] parts)
            {
                var d = CellDesign.Starter();
                d.parts.Clear();
                d.bodyColor = c;
                d.bodyTexture = skin;
                foreach (var (id, angle) in parts) { d.Add(id, angle); if (angle != 0f && angle != 180f) d.Add(id, -angle); }
                return d;
            }
            var made = new[]
            {
                Cell(Make(new Color(0.95f, 0.5f, 0.35f), BodyTexture.Smooth, ("jaw", 0f), ("eye_brown", 28f), ("spike", 90f), ("cilia", 135f), ("flagellum", 180f)), -4.6f, 1.6f, 20f),
                Cell(Make(new Color(0.45f, 0.86f, 0.74f), BodyTexture.Normal, ("sieve", 0f), ("eye", 32f), ("toxin", 100f), ("jet", 150f)), 0f, 1.6f, -8f),
                Cell(Make(new Color(0.68f, 0.55f, 0.95f), BodyTexture.Normal, ("siphon", 0f), ("eye_stalk", 30f), ("spark", 100f), ("flagellum", 160f)), 4.6f, 1.6f, -25f),
                Cell(Make(new Color(0.95f, 0.8f, 0.35f), BodyTexture.Polygon, ("sieve", 0f), ("eye", 30f), ("flagellum", 180f)), -2.6f, -3f, 10f),
                Cell(Make(new Color(0.95f, 0.55f, 0.72f), BodyTexture.MorePolygon, ("jaw", 0f), ("eye", 30f), ("flagellum", 180f)), 2.6f, -3f, -10f),
            };
            cam.transform.SetPositionAndRotation(new Vector3(0f, 14f, -0.6f), Quaternion.Euler(90f, 0f, 0f));
            string dir = Path.GetFullPath("Logs/previews");
            Render(cam, dir + "/70-cells-close.png");
            Render(cam, dir + "/70-cells-close.png");
            foreach (var m in made) m.gameObject.SetActive(false);
            int shown = 0;
            foreach (var o in Object.FindObjectsByType<Spork.Gameplay.Obstacle>(FindObjectsInactive.Include).GroupBy(o => o.kind).Select(g => g.First()))
            {
                o.gameObject.SetActive(true);
                o.transform.SetPositionAndRotation(new Vector3(-6f + shown++ * 4f, 0f, 0f), cam.transform.rotation);
                var box = o.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                o.transform.localScale *= 3.4f / Mathf.Max(0.1f, box.size.x, box.size.z);
            }
            Render(cam, dir + "/71-obstacles-close.png");
            Debug.Log("[Spork] cell studio pictures saved");
        }

        static Shader SeaShader(string name) => AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/" + name + ".shader");

        /// The materials the game loads by name (Sea.Look), from Resources/Look.
        static void MakeSeaMaterials()
        {
            string dir = Root + "/Resources/Look";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root + "/Resources", "Look");
            Material Look(string name, string shader, System.Action<Material> setup)
            {
                string path = dir + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(SeaShader(shader)); AssetDatabase.CreateAsset(m, path); }
                m.shader = SeaShader(shader);
                setup(m);
                EditorUtility.SetDirty(m);
                return m;
            }
            Look("SeaSkin", "CreatureSkin", m => { m.SetColor("_BaseColor", Color.white); m.SetFloat("_Shine", 0.6f); });
            Look("SeaDeep", "SeaDeep", m => { });
            Look("SeaMotes", "SeaDust", m =>
            {
                m.SetVector("_Box", new Vector4(92f, 16f, 92f, 0f));
                m.SetVector("_Size", new Vector4(0.035f, 0.17f, 0f, 0f));
                m.SetVector("_Level", new Vector4(0f, -3f, 0f, 1f));
                m.SetFloat("_Drift", 0.9f);
            });
            Look("SeaSpecks", "SeaDust", m =>
            {
                m.SetColor("_BaseColor", new Color(0.8f, 1f, 0.95f, 0.55f));
                m.SetVector("_Box", new Vector4(34f, 20f, 34f, 0f));
                m.SetVector("_Size", new Vector4(0.012f, 0.05f, 0f, 0f));
                m.SetFloat("_Drift", 0.7f);
                m.SetFloat("_Top", Spork.FishStage.Bay.WaterY - 0.05f);
            });
            Look("SeaBubbles", "SeaDust", m =>
            {
                m.SetColor("_BaseColor", new Color(0.88f, 1f, 1f, 0.75f));
                m.SetVector("_Box", new Vector4(44f, 26f, 44f, 0f));
                m.SetVector("_Size", new Vector4(0.025f, 0.11f, 0f, 0f));
                m.SetFloat("_Rise", 0.9f);
                m.SetFloat("_Drift", 0.25f);
                m.SetFloat("_Bubble", 1f);
                m.SetFloat("_Top", Spork.FishStage.Bay.WaterY - 0.05f);
            });
            // The sun's own direction in the fish stage (see BuildFishStage), so the beams, the glow and the shadows agree.
            var sun = Quaternion.Euler(62f, -30f, 0f) * Vector3.forward;
            Look("SeaRays", "SeaRays", m =>
            {
                m.SetColor("_BaseColor", new Color(0.62f, 1f, 0.92f, 0.13f));
                m.SetVector("_Slant", sun);
                m.SetFloat("_Box", 90f);
                m.SetFloat("_Length", 24f);
                m.SetFloat("_Top", Spork.FishStage.Bay.WaterY);
            });
            Look("SeaSky", "SeaSky", m =>
            {
                m.SetColor("_Water", Spork.FishStage.Bay.Water);
                m.SetVector("_Sun", -sun);
                m.SetFloat("_Top", Spork.FishStage.Bay.WaterY);
            });
            Look("SeaPlant", "SeaPlant", m => { });
            // Space: the menu, and the start of the cutscene.
            Look("SpaceSky", "SpaceSky", m => m.SetFloat("_Strength", 0.8f));
            Look("SpaceSun", "SpaceSun", m => m.SetFloat("_Fill", SolarSystem.SunFill));
            Look("SpacePath", "SpacePath", m => { });
            Look("SpaceBody", "SpaceBody", m => m.SetFloat("_Fill", PlanetView.PlanetFill));
            // The asteroid scene: its fire, sky and sea.
            Look("Fire", "Fire", m => { });
            Look("DawnSky", "DawnSky", m => { });
            Look("DawnSea", "DawnSea", m => { });
            Look("Splash", "Splash", m => { });
            // The ground under the purple grass on the beach (its colour comes from the bay).
            Look("SeaTurf", "SeaGround", m => { m.SetFloat("_Sand", 0f); m.SetFloat("_Weed", 0f); });
        }

        static (Material body, Material nucleus, Material part, Material glow) MakeCellMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var body = Mat("CellMembrane", SeaShader("CellJelly"), m =>
            {
                m.SetColor("_BaseColor", new Color(0.45f, 0.86f, 0.74f, 0.6f));
                m.SetFloat("_Middle", 0.4f);
                m.SetFloat("_Grain", 1f);
                m.SetFloat("_Core", 0f);
                m.renderQueue = -1;
            });
            var nucleus = Mat("Nucleus", SeaShader("CellJelly"), m =>
            {
                m.SetColor("_BaseColor", new Color(0.3f, 0.35f, 0.55f, 1f));
                m.SetFloat("_Middle", 0.9f);
                m.SetFloat("_Facet", 0f);
                m.SetFloat("_Grain", 0f);
                m.SetFloat("_Core", 1f);
                // Inside the body, so drawn before it.
                m.renderQueue = 2990;
            });
            var part = Mat("CellPart", lit, m => { m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.45f); });
            var glow = Mat("Glow", Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", Color.white));
            return (body, nucleus, part, glow);
        }

        /// The bubble is glass: a clear ball behind the drawing, just as big as the drawing is.
        static void FinishBubble()
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(Root + "/Art/Obstacles/Bubble.png"));
            int w = tex.width, y = tex.height / 2;
            int first = Enumerable.Range(0, w).First(x => tex.GetPixel(x, y).a > 0.3f), last = Enumerable.Range(0, w).Last(x => tex.GetPixel(x, y).a > 0.3f);
            float glass = (last - first) * 0.5f / w;
            Object.DestroyImmediate(tex);
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + n + ".mat");
            void Set(string n, float edge, float g = 0f)
            {
                var m = M(n);
                m.SetFloat("_EdgeLight", edge);
                m.SetFloat("_Glass", g);
                EditorUtility.SetDirty(m);
            }
            Set("Bubble", 0f, glass);
            // No drop shadow: under a see-through ring it showed as a second line below the bubble.
            M("Bubble").SetColor("_ShadowColor", Color.clear);
            Set("Snowflake", 0.25f);
            Set("Stone", 0.4f);
            Set("Shell", 0.4f);
            Set("Seaweed", 0.45f);
            Set("Meat", 0.4f);
        }

        static (Material sand, Material rock, Material cave, Material water) MakeFishMaterials()
        {
            var ground = SeaShader("SeaGround");
            var sand = Mat("FishSand", ground, m =>
            {
                m.SetTexture("_BaseMap", ImportTiled(FishArtDir + "/Sand.png"));
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Sand", 1f);
                m.SetFloat("_Weed", 0f);
            });
            var rock = Mat("FishRock", ground, m =>
            {
                m.SetTexture("_BaseMap", ImportTiled(FishArtDir + "/Rock.png"));
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Weed", 1f);
            });
            var cave = Mat("FishCave", ground, m =>
            {
                m.SetTexture("_BaseMap", ImportTiled(FishArtDir + "/Cave.png"));
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Weed", 0.8f);
            });
            var water = Mat("FishWaterSurface", SeaShader("SeaSurface"), m =>
            {
                m.SetColor("_Water", Spork.FishStage.Bay.Water);
                m.renderQueue = -1;
            });
            return (sand, rock, cave, water);
        }
    }
}

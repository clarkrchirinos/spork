using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Gameplay;
using Spork.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Spork.EditorTools
{
    /// The main menu and the asteroid cutscene: their pictures, materials, the menu scene and their checks.
    public static partial class SporkBuilder
    {
        const string MenuScenePath = Root + "/Scenes/MainMenu.unity";
        const string MenuArtDir = Root + "/Art/Menu", CutsceneArtDir = Root + "/Art/Cutscene";

        /// The menu's and the cutscene's materials, made from the drawings.
        class MenuMaterials
        {
            public Material planet, flat, asteroid;
            public Material[] pieces;
            public Texture2D logo;
        }

        // ---------- Pictures ----------

        /// Makes the blank rough pictures for the user to draw on, and simple placeholder clean copies so everything
        /// runs before any drawing is done. Neither is ever made over a picture that is already there.
        static void MakeMenuArt()
        {
            Directory.CreateDirectory(MenuArtDir);
            Directory.CreateDirectory(CutsceneArtDir);
            void Blank(string path, int w, int h)
            {
                if (File.Exists(path)) return;
                new Pic(w, h).Save(path);
            }
            Blank(MenuArtDir + "/PlanetRough.png", 512, 512);
            Blank(MenuArtDir + "/LogoRough.png", 1024, 512);
            Blank(CutsceneArtDir + "/AsteroidRough.png", 512, 512);
            for (int i = 1; i <= 3; i++) Blank(CutsceneArtDir + "/PieceRough" + i + ".png", 512, 512);

            if (!File.Exists(MenuArtDir + "/Planet.png")) RefinePlanet();
            if (!File.Exists(MenuArtDir + "/Logo.png")) PaintLogo();
            if (!File.Exists(CutsceneArtDir + "/Asteroid.png")) AsteroidPlaceholder().Save(CutsceneArtDir + "/Asteroid.png");
            for (int i = 1; i <= 3; i++)
                if (!File.Exists(CutsceneArtDir + "/Piece" + i + ".png")) PiecePlaceholder(i).Save(CutsceneArtDir + "/Piece" + i + ".png");
            AssetDatabase.Refresh();
        }

        /// A small painting surface for the placeholders, in the user's style: a flat fill, a soft darker outline
        /// and a few thin lines.
        class Pic
        {
            public readonly int w, h;
            readonly Color[] px;

            public Pic(int w, int h)
            {
                this.w = w;
                this.h = h;
                px = new Color[w * h];
                for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);
            }

            void Over(int i, Color c, float a)
            {
                if (a <= 0f) return;
                var d = px[i];
                float outA = a + d.a * (1f - a);
                var rgb = outA > 0f ? (new Color(c.r, c.g, c.b) * a + new Color(d.r, d.g, d.b) * d.a * (1f - a)) / outA : Color.black;
                px[i] = new Color(rgb.r, rgb.g, rgb.b, outA);
            }

            /// Fills a shape given by its signed distance in pixels (below zero is inside), with an outline band of
            /// lineWidth pixels just inside its edge. clip (optional) limits it to where clip is below zero.
            public void Shape(System.Func<Vector2, float> sdf, Color fill, Color line, float lineWidth, System.Func<Vector2, float> clip = null)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float d = sdf(p);
                        if (d > 1f) continue;
                        float cover = Mathf.Clamp01(0.5f - d);
                        if (clip != null) cover *= Mathf.Clamp01(0.5f - clip(p));
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-lineWidth - 1.5f, -lineWidth + 1.5f, d));
                        Over(y * w + x, Color.Lerp(fill, line, k), cover);
                    }
            }

            /// A thin line through the points, round at the ends.
            public void Line(Vector2[] pts, float width, Color c, System.Func<Vector2, float> clip = null)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float d = float.MaxValue;
                        for (int i = 1; i < pts.Length; i++) d = Mathf.Min(d, MenuArt.SegmentDistance(p, pts[i - 1], pts[i]));
                        float cover = Mathf.Clamp01(width * 0.5f - d + 0.5f);
                        if (cover <= 0f) continue;
                        if (clip != null) cover *= Mathf.Clamp01(0.5f - clip(p));
                        Over(y * w + x, c, cover * c.a);
                    }
            }

            public void Save(string path)
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.SetPixels(px);
                t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }
        }

        /// A lumpy round shape: its radius in each direction.
        static System.Func<Vector2, float> Blob(Vector2 c, float r, params (float k, float amp, float phase)[] bumps) => p =>
        {
            var d = p - c;
            float a = Mathf.Atan2(d.y, d.x), rr = r;
            foreach (var (k, amp, phase) in bumps) rr += r * amp * Mathf.Sin(k * a + phase);
            return d.magnitude - rr;
        };

        static System.Func<Vector2, float> Polygon(params Vector2[] pts) => p =>
        {
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
            {
                d = Mathf.Min(d, MenuArt.SegmentDistance(p, pts[j], pts[i]));
                if ((pts[i].y > p.y) != (pts[j].y > p.y) && p.x < (pts[j].x - pts[i].x) * (p.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) inside = !inside;
            }
            return inside ? -d : d;
        };

        static Vector2[] V(params float[] xy)
        {
            var o = new Vector2[xy.Length / 2];
            for (int i = 0; i < o.Length; i++) o[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return o;
        }

        static readonly Color RockFill = new Color(0.55f, 0.47f, 0.43f), RockLine = new Color(0.3f, 0.24f, 0.22f), RockDent = new Color(0.47f, 0.4f, 0.37f);

        static Pic AsteroidPlaceholder()
        {
            var p = new Pic(512, 512);
            var rock = Blob(new Vector2(256f, 256f), 200f, (3f, 0.07f, 1f), (5f, 0.05f, 2.3f), (8f, 0.03f, 0.5f));
            p.Shape(rock, RockFill, RockLine, 10f);
            System.Func<Vector2, float> inner = q => rock(q) + 10f;
            foreach (var (at, r) in new[] { (new Vector2(190f, 310f), 34f), (new Vector2(320f, 200f), 26f), (new Vector2(300f, 340f), 18f), (new Vector2(170f, 180f), 14f) })
                p.Shape(Blob(at, r, (3f, 0.1f, at.x)), RockDent, RockLine, 4f, inner);
            p.Line(V(250, 120, 270, 160, 258, 200), 2.5f, RockLine, inner);
            p.Line(V(360, 300, 390, 280, 410, 300), 2.5f, RockLine, inner);
            return p;
        }

        static Pic PiecePlaceholder(int i)
        {
            var p = new Pic(512, 512);
            var shape = i == 1 ? Polygon(V(120, 150, 330, 95, 420, 235, 360, 400, 170, 420, 90, 285))
                : i == 2 ? Polygon(V(150, 115, 390, 155, 410, 330, 260, 430, 110, 320))
                : Polygon(V(205, 95, 385, 185, 350, 385, 180, 420, 120, 240));
            p.Shape(shape, RockFill, RockLine, 9f);
            System.Func<Vector2, float> inner = q => shape(q) + 9f;
            var dent = i == 1 ? new Vector2(230f, 270f) : i == 2 ? new Vector2(280f, 250f) : new Vector2(250f, 290f);
            p.Shape(Blob(dent, 30f, (3f, 0.12f, i)), RockDent, RockLine, 4f, inner);
            p.Line(i == 1 ? V(300, 150, 320, 210, 300, 250) : i == 2 ? V(180, 200, 220, 220, 230, 260) : V(300, 220, 270, 250, 290, 300), 2.5f, RockLine, inner);
            return p;
        }

        static Texture2D ImportSpriteSized(string path, int maxSize)
        {
            var tex = ImportSprite(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti.maxTextureSize != maxSize)
            {
                ti.maxTextureSize = maxSize;
                ti.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return tex;
        }

        static MenuMaterials MakeMenuMaterials()
        {
            MakeMenuArt();
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/SporkSprite.shader");
            var noShadow = new Color(0f, 0f, 0f, 0f);
            var planetTex = ImportSpriteSized(MenuArtDir + "/Planet.png", 512);
            // (The planet's map holds numbers, not colours.)
            var map = (TextureImporter)AssetImporter.GetAtPath(MenuArtDir + "/Planet.png");
            if (map.sRGBTexture) { map.sRGBTexture = false; map.SaveAndReimport(); planetTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MenuArtDir + "/Planet.png"); }
            if (!File.Exists(RockMap(0))) MapRocks();
            var asteroidTex = ImportSpriteSized(CutsceneArtDir + "/Asteroid.png", 512);
            var m = new MenuMaterials
            {
                logo = ImportSpriteSized(MenuArtDir + "/Logo.png", 2048),
                planet = Mat("Planet", SeaShader("SpaceBody"), x =>
                {
                    x.SetTexture("_BaseMap", planetTex);
                    x.SetFloat("_Kind", 2f);
                    x.SetFloat("_Fill", PlanetView.PlanetFill);
                    // The drawing's blue seas and purple land, with pale pink beaches and a pink sky.
                    x.SetColor("_A", new Color(0.03f, 0.3f, 0.72f));
                    x.SetColor("_B", new Color(0.64f, 0.29f, 0.66f));
                    x.SetColor("_C", new Color(1f, 0.74f, 0.8f));
                    x.SetColor("_Air", new Color(1f, 0.5f, 0.78f, 1f));
                }),
                flat = Mat("MenuFlat", shader, x =>
                {
                    x.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    x.SetFloat("_WaveAmp", 0f);
                    x.SetFloat("_ShadeStrength", 0f);
                    x.SetFloat("_Highlight", 0f);
                    x.SetFloat("_RimDark", 0f);
                    x.SetColor("_ShadowColor", noShadow);
                }),
                asteroid = Mat("Asteroid", SeaShader("SpaceRock"), x => Rocky(x, asteroidTex, 0)),
                pieces = new Material[3],
            };
            for (int i = 0; i < 3; i++)
            {
                var tex = ImportSpriteSized(CutsceneArtDir + "/Piece" + (i + 1) + ".png", 512);
                m.pieces[i] = Mat("Piece" + (i + 1), SeaShader("SpaceRock"), x => Rocky(x, tex, i + 1));
            }
            return m;
        }

        /// The asteroid (0) or one of its pieces (1 to 3): the drawing and its shape. The cutscene sets the light.
        static void Rocky(Material x, Texture2D tex, int piece)
        {
            x.SetTexture("_BaseMap", tex);
            x.SetTexture("_Map", ImportMap(RockMap(piece)));
        }

        static void UseMenuArt(CellStageGame game, MenuMaterials m)
        {
            game.planetMaterial = m.planet;
            game.menuFlatMaterial = m.flat;
            game.asteroidMaterial = m.asteroid;
            game.pieceMaterials = m.pieces;
            game.pieceCentres = new Vector2[3];
            for (int i = 0; i < 3; i++) game.pieceCentres[i] = RockRefiner.Centre(CutsceneArtDir + "/Piece" + (i + 1) + ".png");
            if (!File.Exists(RockRefiner.CracksPath)) { RockRefiner.MakeCracks(); AssetDatabase.Refresh(); }
            game.crackTexture = File.Exists(RockRefiner.CracksPath) ? ImportSpriteSized(RockRefiner.CracksPath, 512) : null;
        }

        // ---------- The menu scene ----------

        [MenuItem("Spork/Build Main Menu")]
        public static void BuildMenu()
        {
            var m = MakeMenuMaterials();
            // The cell stage needs the same pictures for its cutscene.
            if (File.Exists(ScenePath))
            {
                var s = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var game = Object.FindAnyObjectByType<CellStageGame>();
                if (game != null)
                {
                    UseMenuArt(game, m);
                    EditorUtility.SetDirty(game);
                    EditorSceneManager.SaveScene(s);
                }
            }
            BuildMenuScene(m);
            UseBuildOrder();
            PlayFromMenu.Apply();
            AssetDatabase.SaveAssets();
        }

        /// The menu first, then the cell stage.
        static void UseBuildOrder()
        {
            var order = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(MenuScenePath, true), new EditorBuildSettingsScene(ScenePath, true) };
            if (File.Exists(FishScenePath)) order.Add(new EditorBuildSettingsScene(FishScenePath, true));
            if (File.Exists(CreatureScenePath)) order.Add(new EditorBuildSettingsScene(CreatureScenePath, true));
            if (File.Exists(TribeScenePath)) order.Add(new EditorBuildSettingsScene(TribeScenePath, true));
            if (File.Exists(WarScenePath)) order.Add(new EditorBuildSettingsScene(WarScenePath, true));
            if (File.Exists(ModernScenePath)) order.Add(new EditorBuildSettingsScene(ModernScenePath, true));
            if (File.Exists(SpaceScenePath)) order.Add(new EditorBuildSettingsScene(SpaceScenePath, true));
            EditorBuildSettings.scenes = order.ToArray();
        }

        static void BuildMenuScene(MenuMaterials m)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.4f, 0.5f);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = AsteroidCutscene.SpaceDark;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 0f, -14f), Quaternion.identity);

            var vol = new GameObject("Post processing").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = MenuProfile();

            var menu = new GameObject("Main menu").AddComponent<MainMenu>();
            menu.planetMaterial = m.planet;
            menu.flatMaterial = m.flat;
            menu.logo = m.logo;
            EditorSceneManager.SaveScene(scene, MenuScenePath);
            Debug.Log("[Spork] Built " + MenuScenePath);
        }

        static VolumeProfile MenuProfile()
        {
            string path = Root + "/Settings/MenuPost.asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true);
            bloom.intensity.Override(1.1f);
            bloom.threshold.Override(0.9f);
            bloom.scatter.Override(0.7f);
            var vignette = p.Add<Vignette>(true);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(Color.black);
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

        /// How long one picture takes to draw (ms), once everything has been handed to the graphics card.
        static float DrawTime(Camera cam)
        {
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var tiny = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            float best = float.MaxValue;
            for (int go = 0; go < 6; go++)
            {
                var w = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 12; i++)
                {
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt });
                    // Reading a pixel back waits for the graphics card to finish.
                    RenderTexture.active = rt;
                    tiny.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                }
                best = Mathf.Min(best, (float)w.Elapsed.TotalMilliseconds / 12f);
            }
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tiny);
            return best;
        }

        // ---------- Checks ----------

        static readonly string[] FloatKeys = { GameSettings.MasterKey, GameSettings.MusicKey, GameSettings.EffectsKey };
        static readonly string[] IntKeys = { GameSettings.DifficultyKey, GameSettings.FullscreenKey, GameSettings.WidthKey, GameSettings.HeightKey };

        /// Remembers the player's saved settings, so a check can change them and put them back after.
        static System.Action KeepPrefs()
        {
            var floats = FloatKeys.Select(k => (k, PlayerPrefs.HasKey(k), PlayerPrefs.GetFloat(k))).ToList();
            var ints = IntKeys.Select(k => (k, PlayerPrefs.HasKey(k), PlayerPrefs.GetInt(k))).ToList();
            return () =>
            {
                foreach (var (k, had, v) in floats) { if (had) PlayerPrefs.SetFloat(k, v); else PlayerPrefs.DeleteKey(k); }
                foreach (var (k, had, v) in ints) { if (had) PlayerPrefs.SetInt(k, v); else PlayerPrefs.DeleteKey(k); }
                PlayerPrefs.Save();
                GameSettings.Load();
            };
        }

        /// In the editor's checks a scene's UI input is never switched off as it is in the game, so its shared default
        /// actions would outlive the scene broken. Releasing them first lets the next scene's UI make fresh ones.
        static void ReleaseUiInput()
        {
            foreach (var m in Object.FindObjectsByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>()) m.UnassignActions();
        }

        static float Loudness(AudioClip c)
        {
            var d = new float[c.samples];
            c.GetData(d, 0);
            double s = 0;
            foreach (var x in d) s += x * x;
            return (float)System.Math.Sqrt(s / d.Length);
        }

        /// Check: the menu scene comes first and has its four buttons (Continue greyed out); Settings changes stick
        /// after PlayerPrefs are read back; Quit is wired; New Game leads to the cutscene; and Esc in the cell stage
        /// opens the pause panel, whose Main Menu goes back. Saves 23-main-menu.png, 24-settings.png and 28-menu-fly-in.png.
        [MenuItem("Spork/Check Main Menu")]
        public static void CheckMainMenu()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var restore = KeepPrefs();
            bool plain = GameSettings.plain;
            GameSettings.plain = false;
            GameSettings.Load(); // (does the one-time reset to full volume first, if it has not happened yet)
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var scenes = EditorBuildSettings.scenes;
                Debug.Log("[Spork] build scenes: " + string.Join(", ", scenes.Select(s => s.path)));
                Expect("the menu scene is first in the build, then the cell stage", scenes.Length >= 2 && scenes[0].path == MenuScenePath && scenes[1].path == ScenePath && scenes[0].enabled);
                PlayFromMenu.Apply();
                var start = EditorSceneManager.playModeStartScene;
                Expect("pressing Play in Unity starts at the main menu", !PlayFromMenu.On || (start != null && AssetDatabase.GetAssetPath(start) == MenuScenePath));
                Expect("the menu scene path matches", PlayFromMenu.MenuScene == MenuScenePath);

                GameSettings.UseDefaults();
                Expect("by default every volume is at full", GameSettings.Master == 1f && GameSettings.Music == 1f && GameSettings.Effects == 1f);
                ReleaseUiInput();
                // The checks use their own save file (empty here), never the player's.
                Spork.Gameplay.SaveGame.pathOverride = TestSavePath(true);
                EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
                var menu = Object.FindAnyObjectByType<MainMenu>();
                Expect("the menu scene has the menu, with its pictures", menu != null && menu.planetMaterial != null && menu.flatMaterial != null && menu.logo != null);
                menu.Build();
                var labels = menu.buttons.Select(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text).ToList();
                Debug.Log("[Spork] menu buttons: " + string.Join(", ", labels));
                Expect("it has 4 buttons: New Game, Continue, Settings, Quit", labels.SequenceEqual(new[] { "New Game", "Continue", "Settings", "Quit" }));
                Expect("with no saved game, Continue is greyed out", !menu.continueGame.interactable && menu.newGame.interactable && menu.settingsButton.interactable && menu.quit.interactable);
                menu.ShowSoon(true);
                Expect("hovering it says there is no saved game yet", menu.comingSoon.gameObject.activeSelf && menu.comingSoon.text == MainMenu.NoSaveText);
                menu.ShowSoon(false);
                var sys = menu.system;
                Expect("the solar system is there: a sun, 5 planets and stars", sys != null && sys.sun != null && sys.bodies.Count == 5 && sys.stars.Count > 800
                    && sys.bodies.All(b => b.path != null));
                Expect("the third planet is home, with its glow and haze", sys.Home == sys.bodies[2] && menu.planet == sys.Home.home
                    && menu.planet.planet != null && menu.planet.glow != null && menu.planet.rim != null);
                float turned = menu.planet.turned;
                var angles = sys.bodies.Select(b => b.angle).ToArray();
                var homeAt = menu.planet.transform.position;
                sys.Step(2f);
                Expect("the home planet turns slowly", Mathf.Abs(menu.planet.turned - turned - PlanetView.Spin * 2f) < 0.01f);
                float Moved(int i) => Mathf.DeltaAngle(angles[i], sys.bodies[i].angle);
                Debug.Log("[Spork] planets moved (degrees in 2 s): " + string.Join(", ", sys.bodies.Select((b, i) => $"{b.name} {Moved(i):0.0}")));
                Expect("the planets go round the sun, inner ones faster", Enumerable.Range(0, 5).All(i => Moved(i) > 0f)
                    && Enumerable.Range(0, 4).All(i => Moved(i) > Moved(i + 1)) && (menu.planet.transform.position - homeAt).magnitude > 0.05f);
                var near = sys.bodies.OrderBy(b => b.Position.z).First();
                var far = sys.bodies.OrderBy(b => b.Position.z).Last();
                int Order(SolarSystem.Body b) => (b.home != null ? b.home.planet : b.ball).GetComponent<Renderer>().sortingOrder;
                Expect("near planets draw over the sun, far ones behind it", Order(near) > sys.sun.GetComponent<Renderer>().sortingOrder
                    && Order(far) < sys.sun.GetComponent<Renderer>().sortingOrder);
                var lit = sys.bodies[0];
                var toSun = (Vector2)(sys.sun.position - lit.Position);
                Expect("the planets are lit from the sun",Vector2.Dot(lit.shade.right, toSun.normalized) > 0.99f);
                var music = menu.sounds.music;
                Debug.Log($"[Spork] menu music: {music.name} {music.length:0.0} s, loudness {Loudness(music):0.000} (Deep space: {Loudness(MenuSounds.Tune(MenuSounds.TuneName)):0.000})");
                Expect("the menu music is the piano and strings song, all of it", music.name == "Tune " + MenuSounds.MenuTuneName && music.length > 75f && music.channels == 2);
                Expect("calm music plays, with real sound in it", music != null && Loudness(music) > 0.02f && menu.sounds.musicSource.loop
                    && Mathf.Abs(menu.sounds.musicSource.volume - MenuSounds.MenuMusicBase * GameSettings.Music) < 1e-4f);

                var cam = Camera.main;
                UiKit_Capture(menu.canvas, cam);
                Render(cam, Path.Combine(outDir, "23-main-menu.png"));

                // The title is just the letters (nothing in the O) and sways. Buttons swell under the mouse.
                var logoPic = new Texture2D(2, 2);
                logoPic.LoadImage(File.ReadAllBytes(MenuArtDir + "/Logo.png"));
                Expect("the O in the title is empty", logoPic.GetPixel((int)Logo.Middle.x, (int)Logo.Middle.y).a < 0.3f && menu.title.transform.childCount == 0);
                Expect("the game is called Odd Breed", Application.productName == "Odd Breed");
                // Saves from when it was called Spork come along, once, and never over a newer one.
                string moving = Path.GetFullPath("Logs/test-move"), was = moving + "/Spork", now = moving + "/Odd Breed";
                if (Directory.Exists(moving)) Directory.Delete(moving, true);
                Directory.CreateDirectory(was);
                File.WriteAllText(was + "/" + Spork.Gameplay.SaveGame.FileName, "old");
                File.WriteAllText(was + "/" + Spork.Gameplay.SaveGame.FileName + ".bak", "older");
                File.WriteAllText(was + "/Player.log", "log");
                int came = Spork.Gameplay.SaveGame.CopyMissing(was, now);
                Expect("old saves come along to the new name", came == 2 && File.ReadAllText(now + "/" + Spork.Gameplay.SaveGame.FileName) == "old"
                    && File.Exists(was + "/" + Spork.Gameplay.SaveGame.FileName) && !File.Exists(now + "/Player.log"));
                File.WriteAllText(now + "/" + Spork.Gameplay.SaveGame.FileName, "new");
                Expect("but never over a newer save", Spork.Gameplay.SaveGame.CopyMissing(was, now) == 0 && File.ReadAllText(now + "/" + Spork.Gameplay.SaveGame.FileName) == "new");
                Directory.Delete(moving, true);
                var swayFrom = menu.title.transform.localRotation;
                for (int i = 0; i < 30; i++) menu.title.Step(0.05f);
                Expect("the title sways", Quaternion.Angle(swayFrom, menu.title.transform.localRotation) > 0.2f);
                var swell = menu.newGame.GetComponent<MenuButton>();
                swell.OnPointerEnter(null);
                for (int i = 0; i < 20; i++) swell.Step(0.05f);
                bool grew = menu.newGame.transform.localScale.x > 1.03f;
                swell.OnPointerExit(null);
                for (int i = 0; i < 20; i++) swell.Step(0.05f);
                Expect("a button swells under the mouse, and goes back", grew && menu.newGame.transform.localScale == Vector3.one);
                var hoverSoon = menu.continueGame.GetComponent<MenuButton>();
                hoverSoon.OnPointerEnter(null);
                hoverSoon.Step(0.5f);
                Expect("but a greyed out one doesn't", menu.continueGame.transform.localScale == Vector3.one);
                hoverSoon.OnPointerExit(null);
                float drawing = DrawTime(cam);
                Debug.Log($"[Spork] menu: drawing {drawing:0.00} ms");
                Expect("the menu is quick to draw", drawing < 10f);

                // The hidden joke: clicking a planet blows it up; it comes back a few seconds later.
                var amber = sys.bodies[1];
                Vector2 amberOnScreen = cam.WorldToScreenPoint(amber.Position);
                Expect("clicking empty space does nothing", !menu.Click(new Vector2(30f, 30f)) && sys.blasts.Count == 0);
                int booms0 = menu.sounds.explosions;
                Expect("clicking a planet blows it up, with a boom", menu.Click(amberOnScreen) && sys.IsBlownUp(amber) && !amber.holder.gameObject.activeSelf
                    && sys.blasts.Count == 1 && menu.sounds.explosions == booms0 + 1);
                var blast = sys.blasts[0];
                float bitsNear = blast.bits.Average(p => (p.t.localPosition - blast.at).magnitude);
                sys.Step(0.3f);
                float bitsFar = blast.bits.Average(p => (p.t.localPosition - blast.at).magnitude);
                Debug.Log($"[Spork] planet blast: pieces {bitsNear:0.00} > {bitsFar:0.00} from where it was");
                Expect("its pieces fly out", blast.bits.Count == SolarSystem.Bits && bitsFar > bitsNear + amber.radius);
                Render(cam, Path.Combine(outDir, "29-planet-boom.png"));
                Expect("clicking where it was does nothing while it is gone", !menu.Click(cam.WorldToScreenPoint(amber.Position)));
                for (int i = 0; i < 30; i++) sys.Step(0.1f);
                Expect("the blast clears away", sys.blasts.Count == 0 && Object.FindObjectsByType<Transform>().All(t => t.name != "Blast bit"));
                for (int i = 0; i < 30; i++) sys.Step(0.1f);
                Expect("and a few seconds later the planet is back, whole", !sys.IsBlownUp(amber) && amber.holder.gameObject.activeSelf && amber.holder.localScale == Vector3.one);
                Expect("home can blow up too", menu.Click(cam.WorldToScreenPoint(sys.Home.Position)) && sys.IsBlownUp(sys.Home));
                sys.Restore(sys.Home);
                Expect("and comes back when needed", !sys.IsBlownUp(sys.Home) && sys.Home.holder.gameObject.activeSelf);
                sys.Step(0.1f);

                // Settings: the sliders, toggle and dropdown change GameSettings, and they are kept.
                menu.settingsButton.onClick.Invoke();
                var sp = menu.settings;
                Expect("Settings opens the settings panel", sp.IsOpen);
                Debug.Log($"[Spork] sliders at the start: {sp.master.value} {sp.music.value} {sp.effects.value} {sp.masterPct.text} {sp.musicPct.text} {sp.effectsPct.text}");
                Expect("the sliders start at 100", sp.master.value == 1f && sp.music.value == 1f && sp.effects.value == 1f && sp.masterPct.text == "100%" && sp.musicPct.text == "100%" && sp.effectsPct.text == "100%");
                Render(cam, Path.Combine(outDir, "24a-settings-at-start.png"));
                Expect("it shows the current settings", Mathf.Approximately(sp.music.value, GameSettings.Music) && sp.fullscreen.isOn == GameSettings.Fullscreen && sp.resolution.options.Count > 0);
                bool On(int i) => sp.levels[i].GetComponent<UnityEngine.UI.Image>().color == Spork.UI.UiKit.Accent;
                Expect("the difficulty starts at Regular", GameSettings.Difficulty == Difficulty.Regular && !On(0) && On(1) && !On(2));
                sp.levels[0].onClick.Invoke();
                Expect("Easy: " + sp.levelSays.text, GameSettings.Difficulty == Difficulty.Easy && GameSettings.Hurts == 0.5f && On(0) && !On(1));
                sp.levels[2].onClick.Invoke();
                Expect("Hard: " + sp.levelSays.text, GameSettings.Difficulty == Difficulty.Hard && GameSettings.Hurts == 2f && On(2) && !On(0));
                sp.master.value = 0.6f;
                sp.music.value = 0.25f;
                sp.effects.value = 0.4f;
                sp.fullscreen.isOn = false;
                int pick = sp.resolution.options.Count > 1 ? (sp.resolution.value == 0 ? 1 : 0) : 0;
                sp.resolution.value = pick;
                var size = sp.sizes[pick];
                Debug.Log($"[Spork] settings now: master {GameSettings.Master:0.00}, music {GameSettings.Music:0.00}, effects {GameSettings.Effects:0.00}, fullscreen {GameSettings.Fullscreen}, size {GameSettings.Size}; listener {AudioListener.volume:0.00}");
                Expect("the sliders change the volumes", Mathf.Approximately(GameSettings.Master, 0.6f) && Mathf.Approximately(GameSettings.Music, 0.25f) && Mathf.Approximately(GameSettings.Effects, 0.4f));
                Expect("the master volume is the listener's volume", Mathf.Approximately(AudioListener.volume, 0.6f));
                Expect("the music follows the music volume straight away", Mathf.Abs(menu.sounds.musicSource.volume - MenuSounds.MenuMusicBase * 0.25f) < 1e-4f);
                Expect("the toggle and the dropdown change the screen settings", !GameSettings.Fullscreen && GameSettings.Size == size);
                Expect("each slider shows its value", sp.musicPct.text == "25%" && sp.masterPct.text == "60%");
                Render(cam, Path.Combine(outDir, "24-settings.png"));
                GameSettings.UseDefaults();
                GameSettings.Load();
                Expect("the settings survive reading PlayerPrefs back", Mathf.Approximately(GameSettings.Master, 0.6f) && Mathf.Approximately(GameSettings.Music, 0.25f)
                    && Mathf.Approximately(GameSettings.Effects, 0.4f) && !GameSettings.Fullscreen && GameSettings.Size == size && GameSettings.Difficulty == Difficulty.Hard);
                sp.back.onClick.Invoke();
                Expect("Back closes the panel", !sp.IsOpen);

                int quits = menu.quits;
                menu.quit.onClick.Invoke();
                Expect("Quit is wired", menu.quits == quits + 1);
                int loads0 = MainMenu.Loads;
                menu.continueGame.onClick.Invoke();
                Expect("with no saved game, Continue does nothing", MainMenu.Loads == loads0 && menu.leaving < 0f);

                // New Game: the buttons go, the camera flies in to the home planet, a fade to black, then the cell stage
                // loads and plays the cutscene.
                MainMenu.TakeNewGameRequest();
                int loads = MainMenu.Loads;
                var camFrom = cam.transform.position;
                float startDist = (camFrom - menu.HomeView()).magnitude;
                menu.newGame.onClick.Invoke();
                menu.Step(0.7f);
                menu.Step(0.7f);
                float midDist = (cam.transform.position - menu.HomeView()).magnitude;
                Debug.Log($"[Spork] fly-in: {startDist:0.0} from the home view at the start, {midDist:0.00} after 1.4 s");
                Expect("New Game hides the title and buttons", menu.uiGroups.All(g => g.alpha < 0.01f));
                Expect("and flies the camera in toward the home planet, before any black", midDist < startDist * 0.4f && menu.fade.color.a < 0.01f && MainMenu.Loads == loads);
                Render(cam, Path.Combine(outDir, "28-menu-fly-in.png"));
                menu.Step(MainMenu.ZoomTime - 1.4f - MainMenu.FadeTime * 0.5f);
                Expect("then it fades to black", MainMenu.Loads == loads && menu.fade.color.a > 0.4f && menu.fade.color.a < 0.6f);
                for (int i = 0; i < 10; i++) menu.Step(0.1f);
                Expect("ending in front of the home planet", (cam.transform.position - menu.HomeView()).magnitude < 0.05f);
                Expect("then it loads the cell stage, once", MainMenu.Loads == loads + 1 && MainMenu.LastLoad == MainMenu.GameScene && MainMenu.NewGameRequested && menu.fade.color.a > 0.99f);

                restore();
                GameSettings.UseDefaults();
                CreatureLibrary.UseForNow(new List<CreatureEntry>());
                ReleaseUiInput();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var game = Object.FindAnyObjectByType<CellStageGame>();
                bool asked = MainMenu.TakeNewGameRequest();
                game.Begin(asked);
                Expect("the cell stage, opened by New Game, plays the cutscene", asked && game.cutscene != null && game.cutscene.phase == AsteroidCutscene.Phase.Space
                    && game.mode == CellStageGame.Mode.Transition && !game.editor.IsOpen);
                Expect("only once", !MainMenu.TakeNewGameRequest());
                var editorButtons = Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include).Select(b => b.name).ToList();
                Expect("the cell editor has no Undo or Redo buttons", editorButtons.Contains("Mirror") && !editorButtons.Contains("Undo") && !editorButtons.Contains("Redo"));
                var swim = game.cellMusic;
                swim.Step(2f);
                Expect("the cell stage music stays out of the cutscene", swim.level == 0f && swim.source.volume == 0f);
                for (int i = 0; i < 30 && game.cutscene != null; i++) game.cutscene.Step(0.1f, true);
                Expect("after the cutscene the new-game screen opens", game.cutscene == null && game.mode == CellStageGame.Mode.Editing && game.editor.NewGame);
                // The creature creator's music: "Curious", fading in while the creator is open and out when it closes.
                var cm = game.creatorMusic;
                Debug.Log($"[Spork] creator music: {cm.clip.name} {cm.clip.length:0.0}s loudness {Loudness(cm.clip):0.000}");
                Expect("the creator music is Curious, a 16 s loop with real sound in it", cm.clip.name == "Tune Curious" && Loudness(cm.clip) > 0.02f && Mathf.Abs(cm.clip.length - MenuSounds.TuneLength) < 0.01f && cm.source.loop);
                for (int i = 0; i < 12; i++) cm.Step(0.1f);
                swim.Step(2f);
                Expect("the cell stage music is quiet in the creator", swim.level == 0f);
                Expect("it fades in while the creator is open, at the music volume", cm.level == 1f && Mathf.Abs(cm.source.volume - CreatorMusic.Base * GameSettings.Music) < 1e-4f);

                // The pause panel.
                game.FinishNewGame(CellDesign.Starter());
                for (int i = 0; i < 12; i++) game.creatorMusic.Step(0.1f);
                Expect("and fades out when you swim", game.creatorMusic.level == 0f && game.creatorMusic.source.volume == 0f);
                // The background music: the user's pick, "Tiny explorer with bells".
                swim.Step(2f);
                Debug.Log($"[Spork] cell stage music: {swim.clip.name} {swim.clip.length:0.0}s loudness {Loudness(swim.clip):0.000}");
                Expect("swimming plays Tiny explorer with bells, a 16 s loop with real sound in it, at the music volume", swim.clip.name == "Tune Tiny explorer with bells" && Loudness(swim.clip) > 0.02f
                    && Mathf.Abs(swim.clip.length - MenuSounds.TuneLength) < 0.01f && swim.source.loop && swim.level == 1f && Mathf.Abs(swim.source.volume - MenuSounds.CellMusicBase * GameSettings.Music) < 1e-4f);
                Expect("with a flute for the tune and bells between the beats", TuneMaker.CellNotes().Count(x => x.voice == TuneMaker.Flute) == 13 && TuneMaker.CellNotes().Count(x => x.voice == TuneMaker.Bell) == 16);
                game.mode = CellStageGame.Mode.Transition;
                swim.Step(2f);
                Expect("it plays on while growing or being eaten", swim.level == 1f);
                game.mode = CellStageGame.Mode.Swimming;
                Expect("swimming", game.mode == CellStageGame.Mode.Swimming && !game.Paused);
                game.PressEscape();
                Expect("Esc opens the pause panel and stops the game", game.Paused && Time.timeScale == 0f && AudioListener.pause);
                var labelsP = new[] { game.pause.resume, game.pause.settingsButton, game.pause.mainMenu }.Select(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text);
                Expect("it has Resume, Settings and Main Menu", labelsP.SequenceEqual(new[] { "Resume", "Settings", "Main Menu" }));
                game.pause.settingsButton.onClick.Invoke();
                Expect("its Settings opens the settings panel", game.pause.settings.IsOpen);
                game.PressEscape();
                Expect("Esc closes the settings first", !game.pause.settings.IsOpen && game.Paused);
                game.pause.resume.onClick.Invoke();
                Expect("Resume carries on", !game.Paused && Time.timeScale == 1f && !AudioListener.pause);
                game.PressEscape();
                game.PressEscape();
                Expect("Esc again also resumes", !game.Paused && Time.timeScale == 1f);
                game.OpenEditor();
                game.PressEscape();
                Expect("Esc does nothing in the cell editor", !game.Paused);
                typeof(Spork.UI.CellEditor).GetMethod("Close", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(game.editor, null);
                Expect("closing the editor goes back to swimming", game.mode == CellStageGame.Mode.Swimming && !game.editor.IsOpen);
                game.PressEscape();
                int before = MainMenu.Loads;
                game.pause.mainMenu.onClick.Invoke();
                Expect("Main Menu goes back to the menu", MainMenu.Loads == before + 1 && MainMenu.LastLoad == MainMenu.SceneName && !game.Paused && Time.timeScale == 1f);
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
                GameSettings.plain = plain;
                restore();
            }
            Debug.Log("[Spork] main menu check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: stepping through the cutscene, the phases run in order over about 20 s; the asteroid moves toward
        /// the planet, then sinks; the pieces separate and a cell comes out toward the camera; it ends in the
        /// new-game screen; and hold-to-skip needs a full second. Saves 25, 26 and 27 (space, impact, crack).
        [MenuItem("Spork/Check Asteroid Cutscene")]
        public static void CheckAsteroidCutscene()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            GameSettings.UseDefaults();
            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            ReleaseUiInput();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Expect("the cell stage has the cutscene's pictures", game.planetMaterial != null && game.menuFlatMaterial != null && game.asteroidMaterial != null
                && game.pieceMaterials != null && game.pieceMaterials.Length == 3 && game.pieceMaterials.All(m => m != null));
            game.BuildWorld();
            bool fogBefore = RenderSettings.fog;
            var mainCam = game.cam.Cam;
            game.PlayIntro();
            var c = game.cutscene;
            Expect("the cutscene starts in space, before the world is shown", c != null && c.phase == AsteroidCutscene.Phase.Space && !mainCam.enabled && c.cam.enabled
                && game.mode == CellStageGame.Mode.Transition && !game.editor.IsOpen);
            Expect("it is far from the pool", (c.transform.position - game.player.transform.position).magnitude > c.cam.farClipPlane * 0.5f + 100f);
            var snd = c.sounds;
            Expect("its sounds are built, with real sound in them", snd.hum != null && new[] { snd.hum, snd.roar, snd.splash, snd.boom, snd.rumble, snd.crack, snd.music }.All(a => a != null && Loudness(a) > 0.02f));

            const float dt = 1f / 30f;
            var phases = new List<AsteroidCutscene.Phase> { c.phase };
            var toPlanet = new List<float>();
            var depth = new List<float>();
            float spreadEarly = -1f, spreadLate = -1f, cellEarly = -1f, cellLate = -1f, end = -1f;
            bool piecesBefore = false, cellBefore = false, underwaterSinking = true, dustBefore = false;
            float dustEarly = -1f, dustLate = -1f;
            bool cellStill = false;
            float trailMiss = 0f; int trailFrames = 0, ripplesSeen = 0; bool crownSeen = false, foamSeen = false;
            int dustShown = 0;
            // How far the dust cloud reaches from the rock, on average.
            float DustSize(AsteroidCutscene cs) => cs.dust.Where(d => d.t.gameObject.activeSelf).Select(d => (d.t.localPosition - AsteroidCutscene.Bottom).magnitude + d.t.localScale.x * 0.5f).DefaultIfEmpty(0f).Average();
            bool shotFar = false, shotSink = false;
            var slow = new List<float>();
            bool shot35 = false, shot25 = false, shot26 = false, shot27 = false, shot30 = false;
            Vector3 asteroidSink0 = Vector3.zero;
            int roars = 0, booms = 0, cracks = 0;
            for (int i = 0; i < 30 * 30 && game.cutscene != null; i++)
            {
                float t = c.clock;
                if (c.phase == AsteroidCutscene.Phase.Approach) toPlanet.Add((c.AsteroidAt - AsteroidCutscene.PlanetAt).magnitude);
                if (c.phase == AsteroidCutscene.Phase.Sinking)
                {
                    depth.Add(c.AsteroidAt.y);
                    underwaterSinking &= c.underwater;
                }
                if (t < AsteroidCutscene.BreakAt - 0.05f && c.phase == AsteroidCutscene.Phase.Crack) piecesBefore |= c.pieces.Any(p => p.gameObject.activeSelf);
                if (t < AsteroidCutscene.CellAt - 0.05f) cellBefore |= c.cell.gameObject.activeSelf;
                if (spreadEarly < 0f && t >= AsteroidCutscene.BreakAt + 0.05f) spreadEarly = c.PieceSpread();
                if (c.trail.gameObject.activeSelf)
                {
                    // The trail's bright end must sit right on the rock, as the camera sees it.
                    var tc = c.cam;
                    var headEnd = c.trail.position + c.trail.up * c.trail.localScale.y * 0.5f;
                    float miss = ((Vector2)tc.WorldToViewportPoint(headEnd) - (Vector2)tc.WorldToViewportPoint(c.asteroid.position)).magnitude;
                    trailMiss = Mathf.Max(trailMiss, miss);
                    trailFrames++;
                }
                if (!c.underwater) ripplesSeen = Mathf.Max(ripplesSeen, c.ripples.Count(r => r.gameObject.activeSelf));
                crownSeen |= c.crown.gameObject.activeSelf; foamSeen |= c.foam.gameObject.activeSelf;
                if (t < AsteroidCutscene.BreakAt - 0.05f) dustBefore |= c.dust.Any(d => d.t.gameObject.activeSelf);
                if (dustEarly < 0f && t >= AsteroidCutscene.BreakAt + 0.15f) dustEarly = DustSize(c);
                if (dustLate < 0f && t >= AsteroidCutscene.BreakAt + 1.5f) { dustLate = DustSize(c); dustShown = c.dust.Count(d => d.t.gameObject.activeSelf); }
                if (cellEarly < 0f && t >= AsteroidCutscene.CellAt + 0.1f) cellStill = !c.cell.enabled && c.cell.swim == 0f;
                if (cellEarly < 0f && t >= AsteroidCutscene.CellAt + 0.1f) cellEarly = (c.cell.transform.position - c.cam.transform.position).magnitude;
                if (t >= AsteroidCutscene.CrackEnd - 0.1f && spreadLate < 0f)
                {
                    spreadLate = c.PieceSpread();
                    cellLate = (c.cell.transform.position - c.cam.transform.position).magnitude;
                }
                if (!shot25 && t >= 3.2f) { shot25 = true; Shot(c, "25-cutscene-space.png"); }
                if (!shotFar && t >= 6.9f) { shotFar = true; Shot(c, "25b-cutscene-approach.png"); }
                if (!shotSink && t >= 13.2f) { shotSink = true; Shot(c, "26b-cutscene-sinking.png"); }
                if (!shot30 && t >= 9.3f) { shot30 = true; Shot(c, "30-cutscene-fall.png"); slow.Add(DrawTime(c.cam)); }
                if (!shot26 && t >= 10.75f) { shot26 = true; Shot(c, "26-cutscene-impact.png"); }
                if (!shot35 && t >= 17.1f) { shot35 = true; Shot(c, "35-cutscene-cracks-glow.png"); }
                if (!shot27 && t >= 18.1f) { shot27 = true; Shot(c, "27-cutscene-crack.png"); slow.Add(DrawTime(c.cam)); }
                roars = snd.roars; booms = snd.booms; cracks = snd.cracks;
                c.Step(dt);
                if (c.phase != phases[phases.Count - 1]) phases.Add(c.phase);
                if (c.phase == AsteroidCutscene.Phase.Done) end = c.clock;
            }
            roars = snd.roars; booms = snd.booms; cracks = snd.cracks;
            Debug.Log("[Spork] phases: " + string.Join(" > ", phases) + $"; ended at {end:0.00}s");
            Debug.Log("[Spork] cutscene: drawing " + string.Join(", ", slow.Select(x => x.ToString("0.00"))) + " ms (falling, breaking)");
            Expect("the cutscene is quick to draw", slow.Count == 2 && slow.All(x => x < 10f));
            Expect("the phases run in order", phases.SequenceEqual(new[] { AsteroidCutscene.Phase.Space, AsteroidCutscene.Phase.Approach, AsteroidCutscene.Phase.Entry, AsteroidCutscene.Phase.Impact,
                AsteroidCutscene.Phase.Sinking, AsteroidCutscene.Phase.Crack, AsteroidCutscene.Phase.Into, AsteroidCutscene.Phase.Done }));
            Expect("the whole cutscene takes 18 to 22 s", end >= 18f && end <= 22f);
            Debug.Log($"[Spork] asteroid to planet: {toPlanet.First():0.0} > {toPlanet.Last():0.0}; depth while sinking {depth.First():0.0} > {depth.Last():0.0}");
            Expect("the asteroid moves toward the planet", toPlanet.Count > 10 && toPlanet.Last() < toPlanet.First() * 0.4f && Enumerable.Range(1, toPlanet.Count - 1).All(k => toPlanet[k] <= toPlanet[k - 1] + 1e-3f));
            Expect("it ends up over the planet's face", toPlanet.Last() < AsteroidCutscene.PlanetRadius);
            Expect("then it sinks", depth.Count > 10 && depth.Last() < depth.First() - 15f && Enumerable.Range(1, depth.Count - 1).All(k => depth[k] <= depth[k - 1] + 1e-3f));
            Expect("the camera is under the water while it sinks", underwaterSinking);
            Debug.Log($"[Spork] pieces apart: {spreadEarly:0.0} > {spreadLate:0.0}; cell to camera: {cellEarly:0.0} > {cellLate:0.0}");
            Expect("the pieces only show once it breaks, then separate", !piecesBefore && spreadEarly > 0f && spreadLate > spreadEarly + 3f);
            Debug.Log($"[Spork] fire trail: {trailFrames} frames, its head at most {trailMiss * 100f:0.00}% of the screen from the rock; ripples at once: {ripplesSeen}");
            Expect("the red trail runs from right behind the rock", trailFrames > 20 && trailMiss < 0.005f && AsteroidCutscene.TrailRed.r > AsteroidCutscene.TrailRed.g * 5f);
            Expect("the splash spreads several rings over the sea", ripplesSeen >= 4 && crownSeen && foamSeen);
            Debug.Log($"[Spork] dust cloud: {dustShown} puffs, reaching {dustEarly:0.0} > {dustLate:0.0}");
            Expect("a dust cloud billows out round the rock only once it cracks", !dustBefore && dustShown == AsteroidCutscene.DustPuffs && dustEarly > 0f && dustLate > dustEarly * 1.5f);
            Expect("a cell comes out and moves toward the camera", !cellBefore && cellEarly > 0f && cellLate < cellEarly * 0.75f);
            Expect("the cell comes out still, without wiggling", cellStill);
            Expect("the entry roar, the splash and boom, and the crack each play once", roars == 1 && booms == 1 && cracks == 1);
            Expect("it ends in the new-game screen", game.cutscene == null && game.mode == CellStageGame.Mode.Editing && game.editor.IsOpen && game.editor.NewGame);
            Expect("the world is back as it was", mainCam.enabled && RenderSettings.fog == fogBefore && Object.FindAnyObjectByType<AsteroidCutscene>() == null);

            // Hold to skip: under a second does nothing; a full second goes to the end.
            ReleaseUiInput();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            game.PlayIntro();
            c = game.cutscene;
            for (int i = 0; i < 9; i++) c.Step(0.1f, true);
            Expect("holding for 0.9 s shows the circle filling, but doesn't skip", !c.skipped && c.phase == AsteroidCutscene.Phase.Space && c.skipBox.gameObject.activeSelf
                && Mathf.Abs(c.skipFill.fillAmount - 0.9f) < 0.02f);
            c.Step(0.1f, false);
            Expect("letting go resets it", c.skipHeld == 0f && !c.skipBox.gameObject.activeSelf && !c.skipped && Mathf.Abs(c.clock - 1f) < 1e-3f);
            for (int i = 0; i < 9; i++) c.Step(0.1f, true);
            Expect("holding again starts from nothing", !c.skipped);
            for (int i = 0; i < 3; i++) c.Step(0.1f, true);
            Expect("a full second skips to the fade into the game", c.skipped && c.phase == AsteroidCutscene.Phase.Into);
            snd = c.sounds;
            for (int i = 0; i < 15 && game.cutscene != null; i++) c.Step(0.1f, true);
            Expect("and then the new-game screen opens", game.cutscene == null && game.mode == CellStageGame.Mode.Editing && game.editor.NewGame && game.cam.Cam.enabled);
            Expect("skipped sounds don't play", snd.roars == 0 && snd.booms == 0 && snd.cracks == 0);
            Debug.Log("[Spork] asteroid cutscene check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        static void Shot(AsteroidCutscene c, string file)
        {
            UiKit_Capture(c.canvas, c.cam);
            Render(c.cam, Path.Combine(Path.GetFullPath("Logs/previews"), file));
            c.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }


        /// The body texture and body type choices, the purple poison and the crack picture.
        [MenuItem("Spork/Check Body Shapes")]
        public static void CheckBodyShapes()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }

            var old = JsonUtility.FromJson<CellDesign>("{\"name\":\"Old save\",\"length\":1.2}");
            Expect("an old save (from before these choices) has the normal texture and type", old.bodyTexture == BodyTexture.Normal && old.bodyType == BodyType.Normal);
            var starter = CellDesign.Starter();
            Expect("a new cell starts normal and normal", starter.bodyTexture == BodyTexture.Normal && starter.bodyType == BodyType.Normal);

            int Tris(BodyTexture k) => CellShape.Membrane(BodyType.Normal, k).triangles.Length / 3;
            Debug.Log($"[Spork] facets: smooth {Tris(BodyTexture.Smooth)}, normal {Tris(BodyTexture.Normal)}, polygon {Tris(BodyTexture.Polygon)}, more polygon {Tris(BodyTexture.MorePolygon)}");
            Expect("smooth has the most facets, then normal, polygon, more polygon",
                Tris(BodyTexture.Smooth) > Tris(BodyTexture.Normal) && Tris(BodyTexture.Normal) > Tris(BodyTexture.Polygon) && Tris(BodyTexture.Polygon) > Tris(BodyTexture.MorePolygon));
            var smooth = CellShape.Membrane(BodyType.Normal, BodyTexture.Smooth);
            Expect("smooth shares its corners so it is lit smoothly", smooth.vertexCount * 3 < smooth.triangles.Length);
            var normal = CellShape.Membrane(BodyType.Normal, BodyTexture.Normal);
            Expect("normal keeps its flat facets", normal.vertexCount == normal.triangles.Length);

            // The normal oval's edge is the same as before (parts on old cells stay put).
            bool same = true;
            for (float a = 0f; a < 360f; a += 15f)
            {
                var r = CellShape.Rim(BodyType.Normal, a, 1.3f, 0.8f, out _);
                float w = CellBody.Width * 1.3f, l = CellBody.Length * 0.8f, t = a * Mathf.Deg2Rad;
                same &= (r - new Vector3(Mathf.Sin(t) * w, 0f, Mathf.Cos(t) * l)).magnitude < 1e-4f;
            }
            Expect("the normal body's edge is where it was", same);

            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            game.StartNewGame();
            var e = game.editor;
            var body = e.Body;
            Expect("the creator has 4 texture buttons and 3 type buttons, with no U shape", e.textureButtons.Count == 4 && e.typeButtons.Count == 3 && !e.typeButtons.Exists(x => x.Item2 == BodyType.UShaped));
            string Label(Button b) => b.GetComponentInChildren<Text>().text.Replace("\n", " ");
            Debug.Log("[Spork] texture buttons: " + string.Join(", ", e.textureButtons.ConvertAll(x => Label(x.button))) + "; type buttons: " + string.Join(", ", e.typeButtons.ConvertAll(x => Label(x.button))));
            Expect("in the order asked for", Label(e.textureButtons[0].button) == "Smooth" && Label(e.textureButtons[3].button) == "More polygon"
                && Label(e.typeButtons[1].button) == "Sideways" && Label(e.typeButtons[2].button) == "Noodle");
            var designF = typeof(Spork.UI.CellEditor).GetField("working", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            CellDesign Working() => (CellDesign)designF.GetValue(e);
            bool Lit(Button b) => b.GetComponent<Image>().color == Spork.UI.UiKit.Accent;
            Expect("the normal buttons start lit", Lit(e.textureButtons[1].button) && Lit(e.typeButtons[0].button) && !Lit(e.typeButtons[2].button));
            Mesh Membrane() => body.transform.Find("shell/form/membrane").GetComponent<MeshFilter>().sharedMesh;
            int parts = Working().parts.Count;

            foreach (var (button, type) in e.typeButtons)
            {
                button.onClick.Invoke();
                var mesh = Membrane();
                var form = body.transform.Find("shell/form");
                Expect($"{type}: pressing it changes the body and lights the button", Working().bodyType == type && mesh.name.Contains(type.ToString()) && Lit(button) && Working().parts.Count == parts);
                // Every spot round the edge lies on the skin: some point of the mesh is close by.
                var verts = mesh.vertices;
                float worst = 0f;
                for (float a = 0f; a < 360f; a += 10f)
                {
                    var rim = CellShape.Rim(type, a, Mathf.Clamp(Working().width, CellDesign.MinWidth, CellDesign.MaxWidth), Mathf.Clamp(Working().length, CellDesign.MinLength, CellDesign.MaxLength), out _);
                    float near = float.MaxValue;
                    foreach (var v in verts) near = Mathf.Min(near, (Vector3.Scale(v, form.localScale) - rim).magnitude);
                    worst = Mathf.Max(worst, near);
                }
                // The insides stay inside.
                bool inside = true;
                foreach (Transform c in form)
                    if (c.name != "membrane") inside &= body.EdgeRatio(Vector3.Scale(c.localPosition, form.localScale)) < 0.9f;
                Debug.Log($"[Spork] {type}: {mesh.triangles.Length / 3} facets, size {body.W:0.00} x {body.L:0.00}, edge at most {worst:0.000} from the skin");
                Expect($"{type}: parts sit on the skin and the insides are inside", worst < 0.12f && inside);
                if (type == BodyType.Sideways) Expect("sideways is wider than long", body.W > body.L);
                if (type == BodyType.Noodle) Expect("the noodle is long and thin", body.L > body.W * 3.5f);
            }
            foreach (var (button, k) in e.textureButtons)
            {
                button.onClick.Invoke();
                Expect($"{k}: pressing it changes the skin and lights the button", Working().bodyTexture == k && Membrane().name.EndsWith(k.ToString()) && Lit(button));
            }
            e.SetBodyType(BodyType.Noodle);
            e.SetTexture(BodyTexture.Polygon);
            var made = (CellDesign)typeof(Spork.UI.CellEditor).GetField("working", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(e);
            game.FinishNewGame(made.Clone());
            e.GetType().GetField("open", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(e, false);
            var probe = new GameObject("eye probe");
            Expect("the cell you swim with keeps its type and texture", game.design.bodyType == BodyType.Noodle && game.design.bodyTexture == BodyTexture.Polygon
                && game.player.body.transform.Find("shell/form/membrane").GetComponent<MeshFilter>().sharedMesh.name.Contains("Noodle"));
            var copy = JsonUtility.FromJson<CellDesign>(JsonUtility.ToJson(game.design));
            Expect("and saving remembers them", copy.bodyType == BodyType.Noodle && copy.bodyTexture == BodyTexture.Polygon);

            // Creatures keep their bodies when saved and opened again (they used to come back as the Sporkling).
            var made2 = CellDesign.Starter();
            made2.name = "Test noodle";
            made2.bodyType = BodyType.Noodle;
            made2.Add("spike", 90f);
            var entry = new CreatureEntry { design = made2, size = CreatureSize.Big, zone = 2 };
            var back = entry.Clone();
            Expect("a creature keeps its own body when it is copied or saved", back.design.name == "Test noodle" && back.design.parts.Count == made2.parts.Count && back.design.bodyType == BodyType.Noodle);
            CreatureLibrary.Load();
            var lib = CreatureLibrary.All;
            Debug.Log("[Spork] creatures in the game: " + string.Join(", ", lib.ConvertAll(c => c.design.name + " (" + c.design.parts.Count + " parts)")));
            Expect("every saved creature has its own body, not the Sporkling", lib.Count > 0 && lib.TrueForAll(c => c.design.name != "Sporkling" && c.design.parts.Count > 0));
            CreatureLibrary.UseForNow(new List<CreatureEntry>());

            // Eyes: anywhere from high on top down to the side, never underneath; old cells keep the usual spot.
            game.design.bodyType = BodyType.Normal;
            game.player.Apply(game.design);
            game.player.body.Place(probe.transform, PartCatalog.Get("eye"), 40f, 1f);
            var usual = probe.transform.localPosition;
            var rimP = game.player.body.RimPoint(40f, out _);
            Expect("an eye placed before this stays where it was", (usual - new Vector3(rimP.x * 0.55f, game.player.body.H * 0.78f, rimP.z * 0.55f)).magnitude < 1e-4f);
            float lowest = float.MaxValue, prevOut = -1f;
            bool outward = true;
            foreach (var bt in new[] { BodyType.Normal, BodyType.UShaped, BodyType.Sideways, BodyType.Noodle })
            {
                game.design.bodyType = bt;
                game.player.Apply(game.design);
                var pb = game.player.body;
                prevOut = -1f;
                for (float s = CellBody.MinSpot; s <= CellBody.MaxSpot + 1e-4f; s += 0.05f)
                {
                    pb.Place(probe.transform, PartCatalog.Get("eye"), 60f, 1f, s);
                    var q = probe.transform.localPosition;
                    lowest = Mathf.Min(lowest, q.y / pb.H);
                    float o = new Vector2(q.x, q.z).magnitude;
                    if (bt != BodyType.UShaped) { outward &= o > prevOut; prevOut = o; }
                }
                pb.Place(probe.transform, PartCatalog.Get("eye"), 60f, 1f, CellBody.MaxSpot);
                var side = probe.transform.localPosition;
                var spotBack = pb.SpotAt(new Vector3(side.x, 0f, side.z));
                Expect($"{bt}: pointing at the side puts the eye on the side", spotBack > 0.85f);
            }
            Debug.Log($"[Spork] eyes: lowest at {lowest:0.00} of the body's height above the middle");
            Expect("eyes go further out the further out you point, and never underneath the cell", outward && lowest > 0.15f);
            Object.DestroyImmediate(probe);

            Expect("the toxin gland's trail is purple", PoisonTrail.Purple.b > 0.8f && PoisonTrail.Purple.r > PoisonTrail.Purple.g + 0.2f && PoisonTrail.Purple.b > PoisonTrail.Purple.g + 0.4f);
            Expect("the asteroid's cracks come from the seams between its pieces", game.crackTexture != null && File.Exists(RockRefiner.CracksPath));
            Debug.Log("[Spork] body shapes check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        /// Runs every check in a row, in one go (each check also runs on its own).
        public static void CheckEverything()
        {
            CheckCellAndFish();
            CheckCreature();
            CheckTribe();
            CheckWar();
        }

        /// The first half of CheckEverything: the menus, the cell stage and the fish stage. It shares nothing with the
        /// creature half (CheckCreature), so the two can run at the same time in two copies of the project.
        public static void CheckCellAndFish()
        {
            RunChecks(new System.Action[]
            {
                CheckHitboxes, CheckEating, CheckShoveAndMouth, CheckCreatures, CheckObstacles, CheckCellLife, CheckSounds, CheckKinAndHearing, CheckMating,
                CheckStonesAndShells, CheckSpikesPoisonDrops, CheckSeaweed, CheckSwimUp, CheckStalkAndWiggle, CheckMouths, CheckCurrentsAndSpeed,
                CheckLocksAndMirror, CheckNewGame, CheckTurnAndDeath, CheckBodyShapes, RenderPreviews, CheckMainMenu, CheckAsteroidCutscene,
                CheckFishDesign, RenderFishStudio, CheckFishSwimming, CheckFishObjectives, CheckFishCreatures, CheckFishEditor, CheckSkipToFish, CheckFishMating, RenderFishStagePreviews, CheckSaving, CheckBugHunt, CheckSeaLook, CheckSeaLife, CheckBayAhead, CheckCellSpeed,
            });
        }

        static void RunChecks(System.Action[] checks)
        {
            foreach (var check in checks)
            {
                Debug.Log("[Spork] ===== " + check.Method.Name);
                ReleaseUiInput();
                try { check(); }
                catch (System.Exception e) { Debug.LogError("[Spork] " + check.Method.Name + " FAILED with an error: " + e); }
            }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Fish;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The fish stage: its checks and preview pictures.
    public static partial class SporkBuilder
    {
        const string FishScenePath = Root + "/Scenes/FishStage.unity";
        const string FishArtDir = Root + "/Art/Fish";

        // ---------- Placeholder pictures (used until the user's drawings are refined) ----------

        static void PaintTexture(string path, int size, System.Func<int, int, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = pixel(x, y);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        /// Tileable noise: Perlin noise wrapped on a torus so the picture repeats without seams.
        static float TileNoise(int x, int y, int size, float scale, float seed)
        {
            float a = 2f * Mathf.PI * x / size, b = 2f * Mathf.PI * y / size;
            float r = scale / (2f * Mathf.PI);
            float nx = Mathf.Cos(a) * r, ny = Mathf.Sin(a) * r, nz = Mathf.Cos(b) * r, nw = Mathf.Sin(b) * r;
            return (Mathf.PerlinNoise(nx + nz + seed, ny + nw + seed * 0.7f) + Mathf.PerlinNoise(nx - nw + seed * 1.3f, ny + nz - seed)) * 0.5f;
        }

        /// TileNoise stretched to fill 0..1 (it mostly sits near the middle).
        static float Spread(float n, float k = 2.6f) => Mathf.Clamp01((n - 0.5f) * k + 0.5f);

        /// The rock picture: grey-brown stone in blotches, faint layered bands, light and dark mineral flecks, and dark
        /// cracks with a lit edge along one side, so it reads as hard, broken rock.
        static Color RockPixel(int x, int y)
        {
            const int S = 256;
            float n = Spread(TileNoise(x, y, S, 4f, 2f), 2f), blot = Spread(TileNoise(x, y, S, 9f, 4f), 3f), fine = Spread(TileNoise(x, y, S, 60f, 8f), 4f);
            var c = Color.Lerp(new Color(0.42f, 0.42f, 0.44f), new Color(0.66f, 0.62f, 0.55f), n);
            c = Color.Lerp(c, new Color(0.5f, 0.45f, 0.4f), Mathf.Max(0f, blot - 0.6f) * 1.2f);
            // Layered bands, wavy.
            float band = Mathf.Sin((y + TileNoise(x, y, S, 4f, 6f) * 60f) / S * 2f * Mathf.PI * 6f);
            c *= 0.94f + band * 0.06f;
            // A light grain, and only a few flecks.
            c *= 0.96f + Spread(TileNoise(x, y, S, 28f, 9f)) * 0.08f;
            if (fine > 0.97f) c = Color.Lerp(c, new Color(0.8f, 0.78f, 0.74f), 0.35f);
            else if (fine < 0.03f) c *= 0.82f;
            // Cracks: where a big wiggly noise crosses its middle, plus finer ones.
            float Crack(float scale, float seed, float width)
            {
                float v = Mathf.Abs(TileNoise(x, y, S, scale, seed) - 0.5f);
                return 1f - Mathf.SmoothStep(0f, 1f, v / width);
            }
            float big = Crack(5f, 11f, 0.02f), small = Crack(12f, 13f, 0.011f) * 0.6f;
            float crack = Mathf.Max(big, small);
            float edge = Mathf.Max(Crack(5f, 11f, 0.045f) - big, 0f) * (TileNoise(x, y + 2, S, 5f, 11f) > 0.5f ? 1f : 0f);
            c = Color.Lerp(c, c * 0.38f, crack);
            c = Color.Lerp(c, c * 1.25f, edge * 0.6f);
            c.a = 1f;
            return c;
        }

        /// Makes the placeholder sand, rock and cave pictures if they don't exist yet (they are replaced by refined drawings later).
        static void MakeFishPlaceholders()
        {
            Directory.CreateDirectory(FishArtDir);
            const int S = 256;
            string sand = FishArtDir + "/Sand.png", rock = FishArtDir + "/Rock.png", cave = FishArtDir + "/Cave.png";
            if (!File.Exists(sand))
                PaintTexture(sand, S, (x, y) =>
                {
                    float n = TileNoise(x, y, S, 9f, 1f), fine = TileNoise(x, y, S, 40f, 5f);
                    float ripple = Mathf.Sin((y + n * 30f) / S * 2f * Mathf.PI * 6f) * 0.5f + 0.5f;
                    var c = Color.Lerp(new Color(0.78f, 0.7f, 0.52f), new Color(0.9f, 0.83f, 0.64f), n * 0.6f + ripple * 0.4f);
                    if (fine > 0.72f) c *= 0.85f;
                    c.a = 1f;
                    return c;
                });
            if (!File.Exists(rock)) PaintTexture(rock, S, RockPixel);
            if (!File.Exists(cave))
                PaintTexture(cave, S, (x, y) =>
                {
                    float n = TileNoise(x, y, S, 5f, 3f), moss = TileNoise(x, y, S, 12f, 9f);
                    var c = Color.Lerp(new Color(0.3f, 0.28f, 0.3f), new Color(0.5f, 0.46f, 0.42f), n);
                    if (moss > 0.58f) c = Color.Lerp(c, new Color(0.3f, 0.5f, 0.28f), Mathf.InverseLerp(0.58f, 0.75f, moss));
                    c.a = 1f;
                    return c;
                });
            AssetDatabase.Refresh();
        }

        static Texture2D ImportTiled(string path)
        {
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------- The fish stage scene ----------

        /// Pictures of each fish part for the editor's list (Art/Fish/Parts/id.png), made from the real part models.
        static Texture2D[] RenderFishPartIcons()
        {
            string dir = FishArtDir + "/Parts";
            Directory.CreateDirectory(dir);
            CellAssets.part = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/CellPart.mat");
            CellAssets.glow = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Glow.mat");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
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
            var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            foreach (var def in FishPartCatalog.All)
            {
                var root = FishPartFactory.Build(def, null);
                // Fins lie flat in their own Y-Z plane, so they're seen from the side; mouths from a three-quarter view.
                var view = def.mount == FishPartDef.Mount.Tip ? new Vector3(0.7f, 0.5f, 0.95f).normalized : new Vector3(0.95f, 0.4f, 0.3f).normalized;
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
            var list = new List<Texture2D>();
            foreach (var def in FishPartCatalog.All)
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

        [MenuItem("Spork/Build Fish Stage")]
        public static void BuildFishStage()
        {
            MakeFishPlaceholders();
            var fishIcons = RenderFishPartIcons();
            var (sand, rock, caveMat, water) = MakeFishMaterials();
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + n + ".mat");
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(Root + "/Settings/CellStagePost.asset");

            ReleaseUiInput();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 260f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var lightGo = new GameObject("Sun through water");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.88f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.5f;
            lightGo.transform.rotation = Quaternion.Euler(62f, -30f, 0f);

            if (profile != null)
            {
                var vol = new GameObject("Post processing").AddComponent<UnityEngine.Rendering.Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            var game = new GameObject("Fish stage").AddComponent<Spork.FishStage.FishStageGame>();
            game.partMaterial = M("CellPart");
            game.glowMaterial = M("Glow");
            game.seaweedMaterial = M("Seaweed");
            game.meatMaterial = M("Meat");
            game.stoneMaterial = M("Stone");
            game.shellMaterial = M("Shell");
            game.bubbleMaterial = M("Bubble");
            game.sandMaterial = sand;
            game.rockMaterial = rock;
            game.caveMaterial = caveMat;
            game.waterMaterial = water;
            game.blobMaterial = M("OceanShape");
            game.partIcons = fishIcons;
            Spork.FishStage.FishStageGame.Atmosphere(cam);
            EditorSceneManager.SaveScene(scene, FishScenePath);
            UseBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built " + FishScenePath);
        }

        /// Opens the fish stage scene and builds its world, ready for a check to drive it.
        static Spork.FishStage.FishStageGame OpenFishStage()
        {
            ReleaseUiInput();
            EditorSceneManager.OpenScene(FishScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<Spork.FishStage.FishStageGame>();
            Random.InitState(5);
            game.BuildWorld();
            game.player.scripted = true;
            return game;
        }

        /// Check: the fish swims where it's told, the mouse turns it, Space/Ctrl move it up and down, it never goes into the
        /// seabed, a rock or the sky, and the camera stays behind it.
        [MenuItem("Spork/Check Fish Swimming")]
        public static void CheckFishSwimming()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenFishStage();
            var p = game.player;
            var cam = game.cam;
            const float dt = 1f / 30f;
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            Expect("the fish starts in the water at the start spot", (p.transform.position - Spork.FishStage.Bay.StartSpot).magnitude < 0.5f && p.transform.position.y < 0f);

            cam.yaw = 0f; cam.pitch = 0f;
            var start = p.transform.position;
            p.move = new Vector2(0f, 1f);
            Run(3f);
            var moved = p.transform.position - start;
            Debug.Log($"[Spork] 3 s of W: moved {moved}, speed {p.velocity.magnitude:0.0} (top {p.MaxSpeed:0.0})");
            Expect("W swims forward (the way the camera looks)", moved.z > 4f && Mathf.Abs(moved.x) < 0.5f);
            Expect("it faces the way it swims", Vector3.Dot(p.transform.forward, Vector3.forward) > 0.95f);
            Expect("it reaches about its top speed", p.velocity.magnitude > p.MaxSpeed * 0.85f);

            cam.Turn(new Vector2(90f / Spork.FishStage.FishCamera.MouseTurn, 0f));
            Run(2.5f);
            Debug.Log($"[Spork] after turning the mouse right 90 degrees: facing {p.transform.forward}");
            Expect("turning the mouse turns the fish", Vector3.Dot(p.transform.forward, Vector3.right) > 0.9f);

            p.move = Vector2.zero;
            float y0 = p.transform.position.y;
            p.rise = 1f; Run(1.5f);
            float y1 = p.transform.position.y;
            p.rise = -1f; Run(1.5f);
            float y2 = p.transform.position.y;
            Debug.Log($"[Spork] height {y0:0.0} -> Space {y1:0.0} -> Ctrl {y2:0.0}");
            Expect("Space swims up and Ctrl swims down", y1 > y0 + 1.5f && y2 < y1 - 1.5f);

            // Dive into the sand, rise into the sky, ram a rock: never through.
            p.rise = -1f; Run(12f);
            var pos = p.transform.position;
            Expect("it can't go into the seabed", pos.y >= Spork.FishStage.Bay.SeabedY(pos.x, pos.z) + p.Radius * 0.5f);
            p.rise = 1f; Run(14f);
            Expect("it can't leave the water", p.transform.position.y <= Spork.FishStage.Bay.WaterY);
            p.rise = 0f;
            var rock = game.bay.rocks[0];
            {
                // Rocks look rocky: chiselled flat faces (many triangles share one face), not a smooth round lump, and
                // broken-off chunks round their feet.
                var rm = rock.model.GetComponent<MeshFilter>().sharedMesh;
                var rv = rm.vertices; var rt = rm.triangles;
                var ns = new List<Vector3>();
                for (int i = 0; i + 2 < rt.Length; i += 3) { var cr = Vector3.Cross(rv[rt[i + 1]] - rv[rt[i]], rv[rt[i + 2]] - rv[rt[i]]); if (cr.sqrMagnitude > 1e-10f) ns.Add(cr.normalized); }
                int onFace = ns.Count(a => ns.Count(o => Vector3.Dot(a, o) > 0.9995f) >= 4);
                float share = onFace / (float)Mathf.Max(1, ns.Count);
                Debug.Log($"[Spork] rock: {share:P0} of its {ns.Count} triangles lie on flat chiselled faces; {game.bay.rubbleCount} rubble chunks round {game.bay.rocks.Count} rocks");
                Expect("rocks have flat chiselled faces and sharp edges, with rubble round their feet", share > 0.25f && game.bay.rubbleCount >= game.bay.rocks.Count * 2);
            }
            {
                // The cave mouth is round: its edge stays close to one circle all the way round (no square steps).
                var cv = game.bay.cave.GetComponent<MeshFilter>().sharedMesh.vertices;
                var axis = game.bay.caveOpening;
                var edge = new float[36];
                for (int i = 0; i < edge.Length; i++) edge[i] = 999f;
                var ua = Vector3.Cross(axis, Vector3.up).normalized; var va = Vector3.Cross(axis, ua);
                foreach (var cvx in cv)
                {
                    float ang = Vector3.Angle(cvx, axis);
                    int col = Mathf.FloorToInt((Mathf.Atan2(Vector3.Dot(cvx, va), Vector3.Dot(cvx, ua)) / (2f * Mathf.PI) + 1f) % 1f * edge.Length) % edge.Length;
                    edge[col] = Mathf.Min(edge[col], ang);
                }
                float lo = edge.Min(), hi = edge.Max(), jump = 0f;
                for (int i = 0; i < edge.Length; i++) jump = Mathf.Max(jump, Mathf.Abs(edge[i] - edge[(i + 1) % edge.Length]));
                Debug.Log($"[Spork] cave mouth edge: {lo:0.0} to {hi:0.0} degrees from its middle, biggest step between neighbours {jump:0.0}");
                Expect("the cave mouth is a smooth round hole (no corners)", lo > Spork.FishStage.Bay.CaveOpening - Spork.FishStage.Bay.MouthWobble - 0.5f && hi < Spork.FishStage.Bay.CaveOpening + Spork.FishStage.Bay.MouthWobble + 0.5f && jump < 2f);
            }
            {
                // The background music: the user's pick, "Deep current, no bells", playing while swimming.
                var sm = game.seaMusic;
                var oldMode = game.mode;
                game.mode = Spork.FishStage.FishStageGame.Mode.Swimming;
                sm.Step(2f);
                bool plays = sm.clip != null && sm.clip.name.Contains(Spork.Menu.MenuSounds.FishTuneName) && Mathf.Abs(sm.clip.length - Spork.Menu.MenuSounds.TuneLength) < 0.05f && sm.source.loop
                    && sm.level == 1f && Mathf.Abs(sm.source.volume - Spork.Menu.MenuSounds.FishMusicBase * Spork.Menu.GameSettings.Music) < 1e-4f;
                bool noBells = Spork.Menu.MenuSounds.FishNotes().All(x => x.voice != Spork.Menu.MenuSounds.Bell);
                game.mode = Spork.FishStage.FishStageGame.Mode.Editing;
                sm.Step(2f);
                bool quietInEditor = sm.level == 0f && sm.source.volume == 0f;
                // The fish creator has the cell creator's tune, only while it is open.
                var tune = game.creatorMusic;
                game.mode = oldMode;
                game.OpenEditor(false);
                tune.Step(2f);
                bool creatorPlays = tune.level == 1f && tune.source.loop && tune.clip.name.Contains(Spork.Menu.MenuSounds.CreatorTuneName);
                game.editor.Close();
                game.mode = oldMode;
                tune.Step(2f);
                Expect("the fish creator plays the same music as the cell creator, and it stops when you leave", creatorPlays && tune.level == 0f && tune.source.volume == 0f);
                sm.Step(2f);
                Expect("the sea music (Deep current, no bells) loops while swimming at the music volume, and fades out in the editor", plays && noBells && quietInEditor);
            }
            p.transform.position = rock.centre + new Vector3(rock.radii.x + 6f, 0f, 0f);
            p.velocity = Vector3.zero;
            cam.yaw = -90f; cam.pitch = 0f;
            p.transform.rotation = Quaternion.LookRotation(Vector3.left);
            p.move = new Vector2(0f, 1f);
            bool inside = false;
            for (float t = 0f; t < 6f; t += dt)
            {
                game.Step(dt);
                var local = Quaternion.Inverse(rock.turn) * (p.transform.position - rock.centre);
                if (new Vector3(local.x / rock.radii.x, local.y / rock.radii.y, local.z / rock.radii.z).magnitude < 0.98f) inside = true;
            }
            Expect("it can't swim into a rock", !inside);

            p.move = Vector2.zero;
            p.transform.position = Spork.FishStage.Bay.StartSpot;
            cam.yaw = 30f; cam.pitch = 10f;
            Run(1.5f);
            var toFish = p.transform.position - cam.Cam.transform.position;
            Debug.Log($"[Spork] camera {cam.Cam.transform.position}, {toFish.magnitude:0.0} from the fish");
            Expect("the camera is behind the fish and looks at it", Vector3.Dot(toFish.normalized, cam.Look * Vector3.forward) > 0.9f && Vector3.Dot(cam.Cam.transform.forward, toFish.normalized) > 0.95f);
            Expect("the camera stays under the water", cam.Cam.transform.position.y < 0f);

            // Sprinting: Shift makes it faster and its tail beat faster, using up stamina; it fills again slowly.
            p.transform.position = Spork.FishStage.Bay.StartSpot;
            p.velocity = Vector3.zero;
            cam.yaw = 0f; cam.pitch = 0f;
            p.move = new Vector2(0f, 1f);
            p.sprintHeld = false;
            Run(2f);
            float normalSpeed = p.velocity.magnitude;
            Expect("swimming normally, the stamina bar is hidden", !game.hud.StaminaShowing);
            float beat0 = p.body.beat; Run(1f); float normalBeat = p.body.beat - beat0;
            {
                // The tail whoosh (the user's pick) plays once for every swish of the tail while swimming, and never while still.
                int sw0 = game.sounds.swishes, tail0 = p.body.swishes;
                Run(1f);
                int played = game.sounds.swishes - sw0, tails = p.body.swishes - tail0;
                var keepMove = p.move;
                p.move = Vector2.zero;
                Run(3f);
                int stillTails = p.body.swishes - tail0 - tails;
                int sw1 = game.sounds.swishes;
                Run(2f);
                bool quietStill = game.sounds.swishes == sw1;
                Debug.Log($"[Spork] tail whoosh: {played} whooshes for {tails} tail swishes in 1 s of swimming; still: {stillTails} lazy swishes, quiet {quietStill}");
                Expect("each swish of the tail while swimming plays the Tail whoosh, and sitting still is quiet", tails >= 2 && played == tails && quietStill
                    && game.sounds.swish.Count == Spork.FishStage.FishSounds.Versions && game.sounds.swish[0].name.StartsWith(Spork.FishStage.FishSounds.SwishName));
                p.move = keepMove;
                Run(2f);
            }
            p.sprintHeld = true;
            // (Sprint length depends on the diet: the starter fish eats both, so it has a little more than the base.)
            Run(1.5f + (p.SprintSeconds - Spork.FishStage.FishPlayer.SprintTime));
            float sprintSpeed = p.velocity.magnitude;
            beat0 = p.body.beat; Run(1f); float sprintBeat = p.body.beat - beat0;
            Debug.Log($"[Spork] speed {normalSpeed:0.0} -> sprinting {sprintSpeed:0.0}; tail beats {normalBeat:0.0} -> {sprintBeat:0.0} a second; stamina {p.stamina:0.00}");
            Expect("Shift sprints faster", sprintSpeed > normalSpeed * 1.5f);
            Expect("the tail beats faster while sprinting", sprintBeat > normalBeat * 1.5f);
            Expect("sprinting uses up stamina", p.stamina < 0.5f && p.stamina > 0f);
            var sBox = game.hud.staminaGroup.GetComponent<RectTransform>();
            Expect("the stamina bar shows it while sprinting, at the bottom middle of the screen", Mathf.Abs(game.hud.stamina - p.stamina) < 0.02f && game.hud.StaminaShowing
                && sBox.anchorMin == new Vector2(0.5f, 0f) && Mathf.Abs(sBox.offsetMin.x + sBox.offsetMax.x) < 1f && sBox.offsetMin.y < 60f);
            Run(3f);
            Expect("when stamina runs out the fish is tired and slows down", p.stamina < 0.2f && p.tired && !p.Sprinting && p.velocity.magnitude < normalSpeed * 1.1f);
            Run(2f);
            Expect("tired, it can't sprint even holding Shift (and the stamina bar goes away once it stops sprinting)", p.tired && !p.Sprinting && !game.hud.StaminaShowing);
            p.sprintHeld = false;
            Run(4f);
            float partly = p.stamina;
            Run(Spork.FishStage.FishPlayer.RechargeTime);
            Debug.Log($"[Spork] stamina refills: {partly:0.00} after 4 s, {p.stamina:0.00} after {4f + Spork.FishStage.FishPlayer.RechargeTime:0} s");
            Expect("stamina fills up again slowly", partly > 0.3f && partly < 0.9f && p.stamina >= 1f && !p.tired);
            var burst = p.design.Clone();
            burst.AddPair("burstfin", 0.4f, 100f);
            Expect("a burst fin makes sprints faster and longer", FishStats.From(burst).dash > 0f && FishStats.From(p.design).dash == 0f);
            p.move = Vector2.zero;

            // Zoom: the scroll wheel brings the camera in and out, within limits.
            float d0 = cam.distance;
            cam.Zoom(120f);
            float din = cam.distance;
            for (int i = 0; i < 40; i++) cam.Zoom(-120f);
            float dmax = cam.distance;
            for (int i = 0; i < 40; i++) cam.Zoom(1f);
            float dmin = cam.distance;
            Debug.Log($"[Spork] zoom: {d0:0.00} -> in one notch {din:0.00}; all the way out {dmax:0.00}, all the way in {dmin:0.00}");
            Expect("scrolling up zooms in, down zooms out, within limits", din < d0 && dmax == Spork.FishStage.FishCamera.MaxDistance && dmin == Spork.FishStage.FishCamera.MinDistance);
            cam.distance = d0;

            // The cave: a small fish gets in through the mouth; a big one doesn't.
            var bay = game.bay;
            var mouth = bay.caveCentre + bay.caveOpening * (Spork.FishStage.Bay.CaveOuter + 3f);
            var smallIn = mouth;
            for (int i = 0; i < 200; i++) smallIn = bay.Constrain(Vector3.MoveTowards(smallIn, bay.caveCentre, 0.1f), 0.8f);
            var bigIn = mouth;
            for (int i = 0; i < 200; i++) bigIn = bay.Constrain(Vector3.MoveTowards(bigIn, bay.caveCentre, 0.1f), 3.5f);
            Expect("a small fish can swim into the cave", bay.InCave(smallIn));
            Expect("a big fish can't fit through the cave's mouth", !bay.InCave(bigIn));
            var wall = bay.caveCentre - bay.caveOpening * (Spork.FishStage.Bay.CaveOuter + 3f);
            var back = wall;
            for (int i = 0; i < 200; i++) back = bay.Constrain(Vector3.MoveTowards(back, bay.caveCentre, 0.1f), 0.8f);
            Expect("the cave can't be entered through its back wall", !bay.InCave(back));

            // What stops a fish is the rock it can see: the drawn wall, all over, and nothing where there is water.
            {
                var verts = bay.cave.GetComponent<MeshFilter>().sharedMesh.vertices;
                float worst = 0f, worstLip = 0f;
                foreach (var v in verts)
                {
                    float off = Mathf.Abs(bay.CaveGap(bay.caveCentre + v, out _));
                    worst = Mathf.Max(worst, off);
                    if (Vector3.Angle(v, bay.caveOpening) < Spork.FishStage.Bay.CaveOpening + 5f) worstLip = Mathf.Max(worstLip, off);
                }
                Expect($"the cave's wall is where it is drawn (within {worst:0.00} m, {worstLip:0.00} round the mouth)", worst < 0.62f && worstLip < 0.3f);
                // Fish of a few sizes swim straight in at spots all over the mouth: they're never stopped short of the rock.
                bool never = true;
                int tried = 0, entered = 0;
                var ax = bay.caveOpening;
                var across = Vector3.Cross(ax, Vector3.up).normalized;
                var upward = Vector3.Cross(across, ax);
                foreach (float r in new[] { 0.5f, 1f, 1.6f })
                    for (int k = 0; k < 24; k++)
                    {
                        float a = k * 2.399f, o = Mathf.Sqrt((k + 0.5f) / 24f) * 4.5f;
                        var q = bay.caveCentre + (across * Mathf.Cos(a) + upward * Mathf.Sin(a)) * o + ax * 11f;
                        for (int i = 0; i < 90; i++)
                        {
                            var want = q - ax * 0.1f;
                            var got = bay.Constrain(want, r);
                            // Pushed aside by something? Then rock, the sand or the surface must really be touching it.
                            if ((got - want).magnitude > 0.001f)
                                never &= bay.CaveGap(want, out _) < r + 0.001f || Spork.FishStage.Bay.SeabedY(want.x, want.z) + r * 0.7f > want.y - 0.05f || want.y > Spork.FishStage.Bay.WaterY - r;
                            q = got;
                        }
                        tried++;
                        if (bay.InCave(q)) entered++;
                    }
                Expect($"nothing invisible stops a fish at the cave's mouth ({entered} of {tried} tries swam in)", never && entered > tried / 2);
            }

            // Inside the cave the camera comes in too, so the fish stays in view whichever way it looks.
            bool seen = true;
            foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
            {
                p.transform.position = smallIn;
                cam.yaw = yaw; cam.pitch = 15f;
                cam.Snap();
                Run(0.5f);
                var cp = cam.Cam.transform.position;
                bool clearView = true;
                for (int i = 1; i < 20; i++) if (bay.Blocked(Vector3.Lerp(cam.Focus, cp, i / 20f), 0.1f)) clearView = false;
                Debug.Log($"[Spork] in the cave looking {yaw:0}: camera {(cp - bay.caveCentre).magnitude:0.0} from the middle, clear view {clearView}");
                seen &= clearView && !bay.Blocked(cp, 0.1f);
            }
            Expect("inside the cave nothing hides the fish, whichever way the camera looks", seen);

            // No eyes: the fish is blind, and the screen goes dark all round it, with a clear circle on the fish.
            {
                var hud = game.hud;
                var seeing = p.design.Clone();
                Expect("a fish with eyes can see (no dark)", !game.Blind && !hud.BlindShowing);
                var eyeless = p.design.Clone();
                eyeless.parts.RemoveAll(x => FishPartCatalog.Get(x.id).group == FishPartGroup.Eyes);
                p.Apply(eyeless);
                p.transform.position = new Vector3(0f, -8f, 0f);
                cam.yaw = 0f; cam.pitch = 12f;
                cam.Snap();
                Run(0.5f);
                float partWay = hud.blindNow;
                Run(1f / Spork.UI.FishHud.BlindFadeSpeed);
                var fishOnScreen = cam.Cam.WorldToScreenPoint(p.transform.position) / Mathf.Max(0.0001f, hud.Canvas.scaleFactor);
                float off = (new Vector2(fishOnScreen.x, fishOnScreen.y) - hud.blindCentre).magnitude;
                Debug.Log($"[Spork] blind: dark {partWay:0.00} after half a second, then {hud.blindNow:0.00}; clear circle {hud.blindRadius:0} wide, {off:0} from the fish");
                Expect("with no eyes the fish is blind: the dark fades in all round it", game.Blind && partWay > 0.1f && partWay < 0.9f && hud.blindNow > 0.99f);
                Expect("the clear circle sits on the fish and is a little bigger than it", off < 5f && hud.blindRadius > 60f && hud.blindRadius < 900f);
                Spork.UI.UiKit.CaptureWith(hud.Canvas, cam.Cam);
                {
                    // Place the circle for the picture's own size (the batch run's pretend screen is much smaller).
                    var big = new RenderTexture(1600, 900, 24);
                    cam.Cam.targetTexture = big;
                    Canvas.ForceUpdateCanvases();
                    hud.PlaceBlind(cam.Cam, p.transform.position, p.Radius);
                    cam.Cam.targetTexture = null;
                    big.Release();
                }
                Render(cam.Cam, Path.GetFullPath("Logs/previews/52-fish-blind.png"));
                hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                p.Apply(seeing);
                Run(1f / Spork.UI.FishHud.BlindFadeSpeed + 0.2f);
                Expect("giving it eyes again clears the dark", !game.Blind && !hud.BlindShowing);
            }

            // The beach: a wide band of bare sand between the water and the purple grass.
            {
                var widths = new List<float>();
                for (float x = -60f; x <= 60f; x += 10f)
                {
                    float edge = Spork.FishStage.ShoreCrawl.EdgeZ(x);
                    widths.Add(Spork.FishStage.ShoreCrawl.GrassZ(x, edge) - edge);
                }
                Debug.Log($"[Spork] bare sand from the water to the grass: {widths.Min():0.0} to {widths.Max():0.0} m (average {widths.Average():0.0})");
                Expect("the beach has a wide band of sand before the grass starts", widths.Average() > 10f && widths.Min() > 4f);
                // The grass edge winds in and out along the beach (not a straight line).
                var line = new List<float>();
                for (float x = -70f; x <= 70f; x += 2f) line.Add(Spork.FishStage.ShoreCrawl.GrassZ(x, Spork.FishStage.ShoreCrawl.EdgeZ(x)));
                int turns = 0;
                // Count each time it turns from going up the beach to coming back down (or back again), ignoring flat bits.
                float lastDir = 0f;
                for (int i = 1; i < line.Count; i++)
                {
                    float step = line[i] - line[i - 1];
                    if (Mathf.Abs(step) < 0.3f) continue;
                    if (lastDir != 0f && Mathf.Sign(step) != lastDir) turns++;
                    lastDir = Mathf.Sign(step);
                }
                float spread = line.Max() - line.Min();
                Debug.Log("[Spork] grass edge z every 2 m: " + string.Join(" ", line.Select(z => z.ToString("0"))));
                Debug.Log($"[Spork] grass edge: winds {turns} times along the beach, {spread:0.0} m between its nearest and furthest points");
                Expect("the edge where the sand meets the grass is wavy", turns >= 5 && spread > 8f);
            }
            Debug.Log("[Spork] fish swimming check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: each diet eats the right food, eating heals and gives DNA, and the objectives fill the brain bar in order:
        /// the cave, 15 food, (the intruder), the shore. Dying wakes the fish in its cave.
        [MenuItem("Spork/Check Fish Objectives")]
        public static void CheckFishObjectives()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenFishStage();
            var p = game.player;
            const float dt = 1f / 30f;
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            var bay = game.bay;
            // Takes the fish somewhere at a steady swimming speed (round the rocks, never hurt on the way), to within `near` of it.
            void Swim(Vector3 to, float near = 0.6f)
            {
                p.move = Vector2.zero;
                // Out of the cave through its mouth, not its walls.
                var outside = bay.caveCentre + bay.caveOpening * 14f;
                if (bay.InCave(p.transform.position) && !bay.InCave(to) && to != outside) Swim(outside);
                for (float t = 0f; t < 60f && (to - p.transform.position).magnitude > near; t += dt)
                {
                    var goal = game.objectives.current;
                    var was = p.transform.position;
                    p.transform.position = bay.Constrain(Vector3.MoveTowards(was, to, 9f * dt), p.Radius);
                    // Something in the way: up and over it.
                    if ((to - was).magnitude - (to - p.transform.position).magnitude < 2f * dt) p.transform.position = bay.Constrain(was + (Vector3.up + Vector3.Cross(to - was, Vector3.up).normalized) * 6f * dt, p.Radius);
                    p.velocity = Vector3.zero;
                    p.health = 1f;
                    game.Step(dt);
                    if (game.objectives.current != goal) break;
                }
            }

            // Put a seaweed tuft and a chunk of meat right at the mouth and see which gets eaten.
            FishDesign WithMouth(string mouth)
            {
                var d = FishDesign.Starter();
                d.parts.RemoveAll(x => x.id == "snout");
                d.Add(mouth, 1f, 0f);
                return d;
            }
            var plant = game.food.items.First(f => f.plant);
            (bool plantEaten, bool meatEaten) TryDiet(string mouth)
            {
                p.Apply(WithMouth(mouth));
                p.transform.SetPositionAndRotation(Spork.FishStage.Bay.StartSpot, Quaternion.identity);
                foreach (var f in game.food.items) f.gameObject.SetActive(false);
                plant.gameObject.SetActive(true);
                plant.transform.position = p.body.MouthPoint - Vector3.up * 0.75f * plant.transform.localScale.y;
                var meat = game.food.DropMeat(p.body.MouthPoint + Vector3.up * 0.1f);
                meat.sinkTo = meat.transform.position;
                p.move = Vector2.zero;
                p.clickHeld = false;
                game.Step(dt);
                game.Step(dt);
                // Seaweed needs the left click held for a second; meat doesn't.
                bool plantByTouch = !plant.Active;
                p.clickHeld = true;
                game.Step(dt);
                bool munchingShown = game.hud.MunchShowing;
                for (float t = dt; t < Spork.FishStage.FishStageGame.MunchTime * 0.6f; t += dt) game.Step(dt);
                bool plantTooSoon = !plant.Active;
                for (float t = 0f; t < Spork.FishStage.FishStageGame.MunchTime * 0.6f; t += dt) game.Step(dt);
                p.clickHeld = false;
                if (plantByTouch || plantTooSoon) Debug.Log($"[Spork] {mouth}: seaweed went too soon (by touch {plantByTouch}, before a second {plantTooSoon})");
                if (!plant.Active && !munchingShown) Debug.Log($"[Spork] {mouth}: no eating bar shown");
                return (!plant.Active && !plantByTouch && !plantTooSoon && munchingShown, !meat.Active);
            }
            var herb = TryDiet("lips");
            var carn = TryDiet("fangs");
            var omni = TryDiet("snout");
            Debug.Log($"[Spork] eaten (seaweed after holding the click for a second, meat): lips {herb}, fangs {carn}, snout {omni}");
            {
                // Letting go part way starts the munch again.
                p.Apply(WithMouth("lips"));
                p.transform.SetPositionAndRotation(Spork.FishStage.Bay.StartSpot, Quaternion.identity);
                foreach (var f in game.food.items) f.gameObject.SetActive(false);
                plant.gameObject.SetActive(true);
                plant.transform.position = p.body.MouthPoint - Vector3.up * 0.75f * plant.transform.localScale.y;
                for (int round = 0; round < 3; round++)
                {
                    p.clickHeld = true;
                    for (float t = 0f; t < Spork.FishStage.FishStageGame.MunchTime * 0.7f; t += dt) game.Step(dt);
                    p.clickHeld = false;
                    game.Step(dt);
                }
                Expect("letting go of the click part way starts the munch again", plant.Active && game.munched == 0f && game.hud.MunchShowing && game.hud.munchText.text.Contains("Hold left click"));
                // Drifting a little while munching keeps the munch going; swimming right away starts it again.
                int crunch0 = game.sounds.crunches;
                p.clickHeld = true;
                for (float t = 0f; t < Spork.FishStage.FishStageGame.MunchTime * 0.5f; t += dt) game.Step(dt);
                float before = game.munched;
                p.transform.position += p.transform.right * 0.6f + Vector3.up * 0.3f;
                game.Step(dt);
                float afterNudge = game.munched;
                for (float t = 0f; t < Spork.FishStage.FishStageGame.MunchTime * 0.6f && plant.Active; t += dt) game.Step(dt);
                Debug.Log($"[Spork] munch: {before:0.00} s, nudged 0.7 away -> {afterNudge:0.00} s; eaten {!plant.Active}");
                Expect("a plant-eater moving a tiny bit while eating doesn't start the munch again", afterNudge > before && !plant.Active);
                int munchCrunches = game.sounds.crunches - crunch0;
                Debug.Log($"[Spork] crunches while munching one tuft of seaweed: {munchCrunches}");
                Expect("munching seaweed plays the Potato chip crunch with each nibble and when it's eaten", munchCrunches >= 3 && game.sounds.crunch.Count == Spork.FishStage.FishSounds.Versions && game.sounds.crunch[0].name.StartsWith(Spork.FishStage.FishSounds.CrunchName));
                plant.gameObject.SetActive(true);
                plant.transform.position = p.body.MouthPoint - Vector3.up * 0.75f * plant.transform.localScale.y;
                for (float t = 0f; t < Spork.FishStage.FishStageGame.MunchTime * 0.5f; t += dt) game.Step(dt);
                p.transform.position += p.transform.forward * 5f;
                game.Step(dt);
                Expect("swimming right away from it does start it again", game.munched == 0f && plant.Active);
                p.clickHeld = false;
            }
            Expect("grazer lips eat seaweed but not meat", herb.plantEaten && !herb.meatEaten);
            Expect("a fang jaw eats meat but not seaweed", !carn.plantEaten && carn.meatEaten);
            Expect("a snout mouth eats both", omni.plantEaten && omni.meatEaten);

            p.Apply(FishDesign.Starter());
            p.health = 0.5f;
            int dna0 = game.dna;
            var tuft = game.food.items.First(f => f.plant);
            game.Eat(tuft.Active ? tuft : game.food.items.First(f => f.plant));
            Expect("eating heals and gives DNA", p.health > 0.6f && game.dna == dna0 + Spork.FishStage.FishStageGame.PlantDna);
            Expect("eaten seaweed grows back later", game.food.items.Any(f => f.plant && !f.Active && f.regrowAt < float.MaxValue));

            // Objective 1: the cave.
            Expect("the first objective is to find a cave, with an arrow pointing to it", game.objectives.current == Spork.FishStage.Goal.FindCave && game.hud.objectiveText.text.Contains("cave") && game.ObjectivePlace() != null);
            float size0 = p.size;
            p.transform.position = bay.caveCentre + bay.caveOpening * (Spork.FishStage.Bay.CaveOuter + 4f);
            p.transform.rotation = Quaternion.LookRotation(-bay.caveOpening);
            game.cam.yaw = p.transform.eulerAngles.y;
            game.cam.pitch = Vector3.Angle(Vector3.ProjectOnPlane(-bay.caveOpening, Vector3.up), -bay.caveOpening);
            p.move = new Vector2(0f, 1f);
            Run(4f);
            p.move = Vector2.zero;
            Debug.Log($"[Spork] swam into the cave: in it {bay.InCave(p.transform.position)}, objective {game.objectives.current}, brain {game.objectives.BrainLevel}, size {p.size:0.00}");
            Expect("swimming into the cave makes it home and fills the first brain segment", game.hasHome && game.objectives.BrainLevel == 1 && game.hud.brainLevel == 1 && game.hud.brainFill[0].fillAmount == 1f && game.hud.brainFill[1].fillAmount == 0f);
            Expect("the brain grew, and so did the fish", p.size > size0 + 0.1f && game.hud.LastToast.Contains("brain grew"));
            Expect("the cave's glow goes out once it's home", game.caveGlow.All(g => !g.gameObject.activeSelf));

            // Objective 2: eat 15 food.
            Expect("next: eat 15 food, counted on screen", game.objectives.current == Spork.FishStage.Goal.EatFood && game.hud.objectiveText.text.Contains("0 / 15"));
            Expect("the message says how this fish eats, and stays up 5 seconds longer", game.hud.LastToast.Contains("seaweed") && game.hud.LastToast.Contains("hold left click") && game.hud.LastToast.Contains("arrow")
                && Spork.FishStage.FishStageGame.EatingTipTime >= 14f);
            {
                // The arrow: it glides (no jumps), stays on screen pointing the right way, and shows the distance.
                var hud = game.hud;
                var cam = game.cam.Cam;
                var me = p.transform.position;
                hud.PointAt(null, cam, 1f, me);
                var right = me + cam.transform.right * 60f;
                var left = me - cam.transform.right * 60f;
                for (int i = 0; i < 60; i++) hud.PointAt(right, cam, 1f / 30f, me);
                var atRight = hud.PointerScreenPos;
                float angRight = hud.PointerAngle;
                hud.PointAt(left, cam, 1f / 30f, me);
                var oneStep = hud.PointerScreenPos;
                for (int i = 0; i < 60; i++) hud.PointAt(left, cam, 1f / 30f, me);
                var atLeft = hud.PointerScreenPos;
                float w = cam.pixelWidth, h = cam.pixelHeight;
                bool inside = atRight.x > 0f && atRight.x < w && atRight.y > 0f && atRight.y < h && atLeft.x > 0f && atLeft.x < w;
                float stepShare = (oneStep - atRight).magnitude / Mathf.Max(1f, (atLeft - atRight).magnitude);
                Debug.Log($"[Spork] arrow: right {atRight} at {angRight:0} deg, left {atLeft} at {hud.PointerAngle:0} deg; one step moves {stepShare:0.00} of the way; distance shows '{hud.distanceText.text}'");
                Expect("the arrow points the right way and stays on screen", inside && atRight.x > w * 0.5f && atLeft.x < w * 0.5f && Mathf.Abs(Mathf.DeltaAngle(angRight, 0f)) < 30f && Mathf.Abs(Mathf.DeltaAngle(hud.PointerAngle, 180f)) < 30f);
                Expect("it glides there instead of jumping", stepShare > 0.05f && stepShare < 0.6f);
                Expect("it shows how far away the place is", hud.distanceText.text == "60 m" && hud.PointerShowing);
                for (int i = 0; i < 60; i++) hud.PointAt(me + Vector3.up * 0.5f, cam, 1f / 30f, me);
                Expect("it fades away once the fish is there", !hud.PointerShowing);
            }
            {
                // The arrow points at the nearest food the fish can eat: seaweed for plant-eaters, meat for meat-eaters.
                var keep = p.design;
                // (The diet test above hid the seaweed; it is all back for this.)
                foreach (var f in game.food.items) f.gameObject.SetActive(f.plant);
                var chunk = game.food.DropMeat(p.transform.position + Vector3.forward * 3f);
                p.Apply(WithMouth("lips"));
                var toPlant = game.ObjectivePlace();
                bool plantTip = game.EatingTip.Contains("seaweed") && !game.EatingTip.Contains("meat");
                p.Apply(WithMouth("fangs"));
                var toMeat = game.ObjectivePlace();
                bool meatTip = game.EatingTip.Contains("meat") && game.EatingTip.Contains("left click");
                Debug.Log($"[Spork] eat-food arrow: plant-eater -> {toPlant}, meat-eater -> {toMeat} (meat at {chunk.transform.position})");
                Expect("for a plant-eater the arrow points at seaweed", toPlant.HasValue && game.food.items.Any(f => f.plant && f.Active && (f.transform.position - toPlant.Value).magnitude < 2f) && plantTip);
                Expect("for a meat-eater the arrow points at meat", toMeat.HasValue && (toMeat.Value - chunk.transform.position).magnitude < 0.01f && meatTip);
                // Meat is a solid 3D chunk now, not a flat picture.
                var rends = chunk.GetComponentsInChildren<MeshRenderer>();
                var flesh = chunk.transform.Find("flesh");
                Expect("meat is a solid 3D chunk", flesh != null && rends.Length >= 2 && rends.All(r => r.GetComponent<MeshFilter>().sharedMesh.name.StartsWith("fishMeat"))
                    && flesh.GetComponent<MeshFilter>().sharedMesh.bounds.size.y > 0.4f);
                chunk.gameObject.SetActive(false);
                p.Apply(keep);
            }
            int meatCrunch0 = game.sounds.crunches;
            for (int i = 0; i < 14; i++) game.Eat(game.food.DropMeat(Vector3.zero));
            Expect("eating meat plays the Potato chip crunch, once a piece", game.sounds.crunches - meatCrunch0 == 14);
            Expect("14 food isn't enough", game.objectives.current == Spork.FishStage.Goal.EatFood && game.hud.objectiveText.text.Contains("14 / 15"));
            game.Eat(game.food.DropMeat(Vector3.zero));
            Expect("15 food fills the second segment", game.objectives.BrainLevel == 2 && game.hud.brainFill[1].fillAmount == 1f);

            // Objective 3: the intruder (its own check drives the fight; here it's just marked done).
            Expect("next: the intruder in the cave", game.objectives.current == Spork.FishStage.Goal.Intruder && game.hud.objectiveText.text.Contains("intruder"));
            game.CompleteObjective();
            if (game.creatures.intruder != null) game.creatures.Remove(game.creatures.intruder);
            Expect("seeing it off fills the third segment, and the fish has grown at each one", game.objectives.BrainLevel == 3 && game.hud.brainFill[2].fillAmount == 1f
                && Mathf.Abs(p.size - (1f + 3f * Spork.FishStage.FishStageGame.GrowthPerBrain)) < 0.001f);

            // Objective 4: the lost young. Each follows when the fish comes close, and is safe once it is in the cave.
            {
                var quests = game.quests;
                var y = quests.young;
                Debug.Log($"[Spork] lost young: {string.Join(", ", y.Select(a => a.t.position.ToString("0")))}; cave at {bay.caveCentre:0}");
                Expect("next: four lost young of the player's kind, spread over the bay, with the arrow on the nearest", game.objectives.current == Spork.FishStage.Goal.Young && y.Count == 4
                    && y.All(a => (a.t.position - bay.caveCentre).magnitude > 25f && !bay.Blocked(a.t.position, 0.2f)) && game.hud.objectiveText.text.Contains("0 / 4")
                    && game.ObjectivePlace().HasValue && y.Any(a => (a.t.position - game.ObjectivePlace().Value).magnitude < 0.1f)
                    && y.All(a => a.body.Radius == p.body.Radius && a.t.localScale.x < p.size * 0.5f));
                Swim(bay.caveCentre + bay.caveOpening * 14f);
                Expect("none follows before it is found", y.All(a => !a.following));
                foreach (var a in y.ToList()) Swim(a.t.position, 2.2f);
                Expect("each one follows once the fish swims up to it, and the arrow points home when all do", y.All(a => a.following) && (game.ObjectivePlace().Value - bay.caveCentre).magnitude < 0.1f);
                // Being eaten: they wait where they are.
                game.quests.PlayerDied();
                Expect("they wait if the fish is eaten", y.All(a => !a.following && (a.spot - a.t.position).magnitude < 0.1f));
                Run(1f);
                foreach (var a in y.ToList()) Swim(a.t.position, 2.2f);
                float far = y.Max(a => (a.t.position - p.transform.position).magnitude);
                Swim(bay.caveCentre + bay.caveOpening * 14f);
                float behind = y.Max(a => (a.t.position - p.transform.position).magnitude);
                Debug.Log($"[Spork] leading them home: at most {behind:0.0} behind outside the cave");
                Expect("they keep up on the way home", y.All(a => a.following) && behind < 16f);
                Swim(bay.caveCentre + Vector3.down);
                for (float t = 0f; t < 20f && game.objectives.current == Spork.FishStage.Goal.Young; t += dt) game.Step(dt);
                Debug.Log($"[Spork] young home: {game.objectives.youngHome} of 4; now {game.objectives.current}, brain {game.objectives.BrainLevel}");
                Expect("in the cave they are home, and the fourth brain segment fills", game.objectives.youngHome == 4 && game.objectives.current == Spork.FishStage.Goal.Pearls && game.hud.brainFill[3].fillAmount == 1f && y.All(a => a.home));
                Run(4f);
                Expect("they go on living in the cave", quests.young.Count == 4 && quests.young.All(a => bay.InCave(a.t.position)));

                // Objective 5: the pearls.
                Debug.Log($"[Spork] pearls: {string.Join(", ", quests.pearls.Select(a => a.at.ToString("0")))}");
                float nearest = float.MaxValue;
                for (int i = 0; i < quests.pearls.Count; i++) for (int j = i + 1; j < quests.pearls.Count; j++) nearest = Mathf.Min(nearest, (quests.pearls[i].at - quests.pearls[j].at).magnitude);
                Expect("eight pearls lie in shells all over the seabed", quests.pearls.Count == 8 && nearest > 15f && quests.pearls.All(a => a.pearl != null && Mathf.Abs(a.at.y - Spork.FishStage.Bay.SeabedY(a.at.x, a.at.z)) < 1.2f));
                int pearlDna = game.dna;
                bool reachable = true;
                for (int i = 0; i < 8; i++)
                {
                    if (i == 7) Expect("each pearl counts, and seven aren't enough", game.objectives.PearlsFound == 7 && game.hud.objectiveText.text.Contains("7 / 8") && game.objectives.current == Spork.FishStage.Goal.Pearls);
                    var next = game.ObjectivePlace();
                    if (!next.HasValue) { reachable = false; break; }
                    int had = game.objectives.PearlsFound;
                    Swim(next.Value + Vector3.up * 0.3f, 0.2f);
                    if (game.objectives.PearlsFound == had && game.objectives.current == Spork.FishStage.Goal.Pearls) { reachable = false; Debug.Log($"[Spork] couldn't take the pearl at {next.Value} from {p.transform.position}"); break; }
                }
                Expect("swimming to all eight fills the fifth segment and gives DNA", reachable && game.objectives.current == Spork.FishStage.Goal.Star && game.hud.brainFill[4].fillAmount == 1f && game.dna >= pearlDna + 8 * Spork.FishStage.FishQuests.PearlDna);

                // Objective 6: the shard of the fallen rock.
                Expect("the fallen rock lies in the deep end, with the arrow on it", quests.star != null && quests.star.position.z < Spork.FishStage.Bay.DeepZ + 40f && !bay.Blocked(quests.shardSpot, 1f) && (game.ObjectivePlace().Value - quests.shardSpot).magnitude < 0.1f);
                Swim(quests.shardSpot, 2f);
                var hunter = game.creatures.all.Where(c => c.Kind == FishKind.Predator).OrderBy(c => (c.transform.position - p.transform.position).magnitude).FirstOrDefault();
                Debug.Log($"[Spork] shard taken: {game.objectives.carrying}; the hunter is {(hunter != null ? (hunter.transform.position - p.transform.position).magnitude : -1f):0} away, chasing {game.creatures.PredatorChasing}");
                Expect("swimming up to it takes the shard, and a hunter comes", game.objectives.carrying && hunter != null && game.creatures.PredatorChasing && game.hud.objectiveText.text.Contains("home") && (game.ObjectivePlace().Value - bay.caveCentre).magnitude < 0.1f);
                game.quests.PlayerDied();
                Expect("if the fish is eaten, the shard goes back to its rock", !game.objectives.carrying && (quests.shard.position - quests.shardSpot).magnitude < 0.5f);
                Run(0.2f);
                Expect("and can be taken again", game.objectives.carrying && (quests.shard.position - p.body.MouthPoint).magnitude < 1f);
                Swim(bay.caveCentre + bay.caveOpening * 14f);
                Swim(bay.caveCentre + Vector3.down);
                Run(0.2f);
                Debug.Log($"[Spork] shard home: now {game.objectives.current}, brain {game.objectives.BrainLevel}, size {p.size:0.00}");
                Expect("bringing it home fills the last segment, and the shard lights the cave", game.objectives.current == Spork.FishStage.Goal.Shore && game.hud.brainFill.All(b => b.fillAmount == 1f) && game.hud.brainFill.Length == 6
                    && quests.shard != null && (quests.shard.position - bay.caveCentre).magnitude < Spork.FishStage.Bay.CaveInner && quests.star == null && quests.pearls.Count == 0);
                // The biggest fish the editor can make, fully grown, swimming home for real (not every fish is a slim one).
                {
                    var keep = p.design;
                    var huge = p.design.Clone();
                    while (huge.sections.Count < FishDesign.MaxSections) huge.Lengthen(1);
                    foreach (var s in huge.sections) s.width = s.height = FishDesign.MaxRadius;
                    p.Apply(huge);
                    var gate = bay.caveCentre + bay.caveOpening * 13f;
                    p.transform.position = gate;
                    p.velocity = Vector3.zero;
                    var inward = Quaternion.LookRotation(-bay.caveOpening).eulerAngles;
                    game.cam.yaw = inward.y; game.cam.pitch = Mathf.DeltaAngle(0f, inward.x);
                    p.move = new Vector2(0f, 1f);
                    float took = 0f;
                    for (; took < 12f && !bay.InCave(p.transform.position); took += dt) p.Step(dt);
                    Debug.Log($"[Spork] the biggest fish (radius {p.Radius:0.00}, cave mouth {Spork.FishStage.Bay.OpeningRadius:0.00}) {(bay.InCave(p.transform.position) ? "is home after" : "can't get in, after")} {took:0.0} s");
                    Expect("even the biggest fish can get into its cave", !Spork.FishStage.Bay.FitsInCave(p.Radius) && bay.InCave(p.transform.position));
                    p.move = Vector2.zero;
                    p.velocity = Vector3.zero;
                    p.Apply(keep);
                    p.transform.position = bay.caveCentre + Vector3.down;
                }
                Expect("a fully grown fish still fits in its cave", bay.InCave(p.transform.position) && Mathf.Abs(p.size - (1f + 6f * Spork.FishStage.FishStageGame.GrowthPerBrain)) < 0.001f);
            }

            // Objective 7: the shore.
            Expect("last: swim to the shore, with the arrow pointing that way", game.objectives.current == Spork.FishStage.Goal.Shore && game.ObjectivePlace().Value.z > Spork.FishStage.Bay.ShoreZ - 10f);
            bool reached = false;
            p.transform.position = new Vector3(0f, -4f, Spork.FishStage.Bay.ShoreZ - 30f);
            game.cam.yaw = 0f; game.cam.pitch = 10f;
            p.move = new Vector2(0f, 1f);
            for (float t = 0f; t < 12f && !reached; t += dt)
            {
                game.Step(dt);
                reached = game.objectives.current == Spork.FishStage.Goal.Done;
            }
            p.move = Vector2.zero;
            Debug.Log($"[Spork] swimming to the shore: reached {reached} at {p.transform.position}, depth there {Spork.FishStage.Bay.DepthAt(p.transform.position.x, p.transform.position.z):0.0}");
            Expect("swimming into the shallows by the beach finishes it", reached);

            // The ending: the fish crawls up the beach, then the "comes next" card.
            {
                var shore = game.shore;
                var cam = game.cam.Cam;
                string shots = System.IO.Path.GetFullPath("Logs/previews");
                Expect("reaching the shore starts the ending scene (the game stops, the HUD hides)", shore.Active && game.mode == Spork.FishStage.FishStageGame.Mode.Ending && !game.hud.Canvas.enabled);
                var camStart = cam.transform.position;
                Run(Spork.FishStage.ShoreCrawl.SwimTime * 0.6f);
                Render(cam, System.IO.Path.Combine(shots, "51-fish-crawl-swim.png"));
                Run(Spork.FishStage.ShoreCrawl.SwimTime * 0.4f + 0.2f);
                game.view.Follow();
                Render(cam, System.IO.Path.Combine(shots, "51b-fish-crawl-splash.png"));
                Expect("it swims into the shallows and splashes out", shore.phase == Spork.FishStage.ShoreCrawl.Phase.Crawl && shore.splashed && shore.drops.Count > 0);
                // Heaves: the fish moves up the beach in pulls with rests between, not at a steady speed.
                var speeds = new List<float>();
                var last = p.transform.position;
                for (float t = 0f; t < Spork.FishStage.ShoreCrawl.CrawlTime - 0.3f; t += 0.1f)
                {
                    Run(0.1f);
                    speeds.Add((p.transform.position - last).magnitude / 0.1f);
                    last = p.transform.position;
                    if (Mathf.Abs(t - 2f) < 0.05f) { game.view.Follow(); Render(cam, System.IO.Path.Combine(shots, "51c-fish-crawl-beach.png")); }
                }
                Run(0.4f);
                var end = p.transform.position;
                var side = cam.transform.position - end;
                Debug.Log($"[Spork] crawl: ended at {end} (sand {Spork.FishStage.Bay.SeabedY(end.x, end.z):0.00} above the water), speeds {speeds.Min():0.0} to {speeds.Max():0.0}; camera {side}");
                Expect("it pulls itself up the beach in heaves, ending on the dry sand", Spork.FishStage.Bay.SeabedY(end.x, end.z) > Spork.FishStage.Bay.WaterY + 0.3f
                    && end.z - Spork.FishStage.ShoreCrawl.EdgeZ(end.x) > 6f && end.y > Spork.FishStage.Bay.WaterY && speeds.Max() > speeds.Min() * 3f + 0.5f);
                Expect("the camera swung round to watch from the side", Mathf.Abs(Vector3.Dot(side, Vector3.right)) > 5f && (cam.transform.position - camStart).magnitude > 3f);
                int loads = Spork.Menu.MainMenu.Loads;
                Spork.Gameplay.StageHandoff.TakeFish();
                Run(Spork.FishStage.ShoreCrawl.FadeTime * 0.5f);
                Expect("then the screen fades, with nothing to read or press", shore.phase == Spork.FishStage.ShoreCrawl.Phase.Fade && shore.fade.color.a > 0.2f && Spork.Menu.MainMenu.Loads == loads
                    && shore.cover.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length == 0 && shore.cover.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length == 0);
                Run(Spork.FishStage.ShoreCrawl.FadeTime + 1f);
                var (carried, carriedDna) = Spork.Gameplay.StageHandoff.TakeFish();
                Expect("and the creature stage opens by itself (once), carrying this fish and its DNA, with the mouse free", shore.fade.color.a > 0.99f && Spork.Menu.MainMenu.Loads == loads + 1
                    && Spork.Menu.MainMenu.LastLoad == Spork.Gameplay.StageHandoff.CreatureScene && Cursor.lockState == CursorLockMode.None && Cursor.visible
                    && carried != null && carried.parts.Count == game.design.parts.Count && carried.bodyColor == game.design.bodyColor && carriedDna == game.dna);
                shore.Stop();

                // Whatever the fish's shape, no part of it goes into the sand, and it doesn't hover over it either.
                var own = game.design;
                float worst = float.MinValue, highest = 0f, hover = 0f;
                string worstName = "";
                int shot = 0;
                var shapes = FishLibrary.All.Select(e => e.design).ToList();
                FishDesign Shape(string name, FishShape s)
                {
                    var d = FishDesign.Starter();
                    d.name = name;
                    d.SetShape(s);
                    shapes.Add(d);
                    return d;
                }
                Shape("eel", FishShape.Eel);
                var ball = Shape("round with a belly fin", FishShape.Round);
                ball.Add("backfin", 0.5f, 180f).scale = 1.6f;
                var flat = Shape("flat with big fins", FishShape.Flat);
                flat.AddPair("burstfin", 0.3f, 130f);
                foreach (var part in flat.parts) part.scale = 1.6f;
                var tall = Shape("as big as they get", FishShape.Normal);
                foreach (var s in tall.sections) s.height = FishDesign.MaxRadius;
                foreach (var design in shapes)
                {
                    p.Apply(design);
                    p.transform.SetPositionAndRotation(new Vector3(shot * 9f - 30f, -4f, Spork.FishStage.Bay.ShoreZ - 12f), Quaternion.identity);
                    shore.Begin();
                    float all = Spork.FishStage.ShoreCrawl.SwimTime + Spork.FishStage.ShoreCrawl.CrawlTime + 0.4f;
                    for (float t = 0f; t < all; t += 0.1f)
                    {
                        shore.Step(0.1f);
                        float deep = shore.DeepInSand();
                        if (deep > worst) { worst = deep; worstName = design.name; }
                        if (Mathf.Abs(t - 5f) < 0.04f) { game.view.Follow(); Render(cam, System.IO.Path.Combine(shots, $"51e-crawl-{shot}.png")); }
                    }
                    // At the end it lies on its belly, or on the fin under its belly if it has one.
                    if (design != ball) highest = Mathf.Max(highest, -shore.BodyInSand());
                    hover = Mathf.Max(hover, -shore.DeepInSand());
                    Debug.Log($"[Spork] crawl {shot} ({design.name}): belly {-shore.BodyInSand():0.00} m above the sand at the end; lowest part {-shore.DeepInSand():0.00}; bent {string.Join(", ", shore.Bent.Select(b => design.parts.Find(x => x.uid == b.Key).id + " " + b.Value.ToString("0")))}");
                    shore.Stop();
                    shot++;
                }
                p.Apply(own);
                game.mode = Spork.FishStage.FishStageGame.Mode.Ending;
                Expect($"{shot} different fish crawl up the beach without a single corner in the sand (deepest {worst:0.000} m: {worstName}; at the end nothing hovers: bellies at most {highest:0.00} m above it, lowest parts {hover:0.00})", shot >= 7 && worst < 0f && highest < 0.1f && hover < 0.1f);
            }

            // Dying wakes the fish in its cave.
            game.objectives.current = Spork.FishStage.Goal.Shore;
            game.mode = Spork.FishStage.FishStageGame.Mode.Swimming;
            p.transform.position = Spork.FishStage.Bay.StartSpot;
            p.Hurt(1f);
            Run(0.5f);
            Expect("at no health the fish dies", game.Dying && game.mode == Spork.FishStage.FishStageGame.Mode.Transition);
            Run(Spork.FishStage.FishStageGame.DeathTime + Spork.FishStage.FishStageGame.WakeFade + 0.3f);
            Debug.Log($"[Spork] woke at {p.transform.position}, in the cave {bay.InCave(p.transform.position)}, health {p.health:0.00}");
            Expect("it wakes up in its cave with full health", !game.Dying && game.mode == Spork.FishStage.FishStageGame.Mode.Swimming && bay.InCave(p.transform.position) && p.health > 0.99f);
            Debug.Log("[Spork] fish objectives check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: prey flee a meat-eater, a predator chases and bites, ink loses it, it can't get into the cave, dead fish drop
        /// meat, small prey is swallowed whole, friends follow, and the intruder can be driven out by biting or (for plant-eaters)
        /// by ink and sprinting into it.
        [MenuItem("Spork/Check Fish Creatures")]
        public static void CheckFishCreatures()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            FishLibrary.UseForNow(FishLibrary.Defaults());
            var game = OpenFishStage();
            var p = game.player;
            var fish = game.creatures;
            var bay = game.bay;
            const float dt = 1f / 30f;
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            FishDesign WithMouth(string mouth, params string[] more)
            {
                var d = FishDesign.Starter();
                d.parts.RemoveAll(x => x.id == "snout");
                d.Add(mouth, 1f, 0f);
                foreach (var m in more) d.AddPair(m, 0.45f, 100f);
                return d;
            }
            var open = new Vector3(20f, -10f, -50f);
            void ClearWild() { foreach (var c in fish.all.ToList()) if (c.role == Spork.FishStage.FishCreature.Role.Wild) fish.Remove(c); }

            Expect("the bay starts with prey, normal fish, predators and peers", fish.all.Any(c => c.Kind == FishKind.Prey) && fish.all.Any(c => c.Kind == FishKind.Normal) && fish.all.Any(c => c.Kind == FishKind.Peer) && fish.all.Any(c => c.Kind == FishKind.Predator));
            float SizeOf(FishKind k) => fish.all.First(c => c.Kind == k && c.role == Spork.FishStage.FishCreature.Role.Wild).scale;
            Debug.Log($"[Spork] sizes: prey {SizeOf(FishKind.Prey)}, normal {SizeOf(FishKind.Normal)}, predator {SizeOf(FishKind.Predator)}, peer {SizeOf(FishKind.Peer)}, player {p.size}");
            Expect("prey are small, normal fish are the player's starting size, predators are big, peers are the player's size", SizeOf(FishKind.Prey) < 0.6f && SizeOf(FishKind.Normal) == 1f && SizeOf(FishKind.Predator) > 2f && SizeOf(FishKind.Peer) == p.size && p.size == 1f);
            p.SetSize(1.3f);
            game.Step(1f / 30f);
            Expect("when the player grows, peers grow with it but normal fish stay normal", Mathf.Abs(SizeOf(FishKind.Peer) - 1.3f) < 0.001f && SizeOf(FishKind.Normal) == 1f);
            p.SetSize(1f);
            game.Step(1f / 30f);
            Expect("there's one placeholder fish of each kind until the designer makes their own", FishLibrary.Defaults().Select(e => e.kind).Distinct().Count() == 4);
            var lib = FishLibrary.Defaults()[2].Clone();
            Expect("a fish entry saves and loads", lib.kind == FishKind.Predator && lib.design.parts.Count == FishLibrary.Defaults()[2].design.parts.Count);

            // Prey flee a meat-eater.
            ClearWild();
            p.Apply(WithMouth("fangs"));
            p.transform.SetPositionAndRotation(open, Quaternion.identity);
            var prey = fish.Spawn(FishLibrary.Defaults()[0], Spork.FishStage.FishCreature.Role.Wild, FishLibrary.Scale(FishKind.Prey), open + new Vector3(0f, 0f, 7f));
            Run(2f);
            float preyD = (prey.transform.position - p.transform.position).magnitude;
            Debug.Log($"[Spork] prey 7 away from a meat-eater -> {preyD:0.0} away after 2 s");
            Expect("prey flee a meat-eating fish", preyD > 9f);

            // A carnivore swallows small prey whole.
            int dna0 = game.dna;
            prey.transform.position = p.body.MouthPoint + p.transform.forward * 0.2f;
            prey.velocity = Vector3.zero;
            p.bitePressed = true;
            game.Step(dt);
            Expect("biting small prey swallows it whole, for DNA", !fish.all.Contains(prey) && game.dna == dna0 + Spork.FishStage.FishStageGame.MeatDna);

            // A predator chases and bites.
            p.Apply(WithMouth("lips", "inksack"));
            p.health = 1f;
            p.transform.SetPositionAndRotation(open, Quaternion.identity);
            var pred = fish.Spawn(FishLibrary.Defaults()[2], Spork.FishStage.FishCreature.Role.Wild, FishLibrary.Scale(FishKind.Predator), open + new Vector3(0f, 0f, 16f));
            Run(5f);
            Debug.Log($"[Spork] predator: chasing {pred.chaseUntil > pred.clock}, player health {p.health:0.00}");
            Expect("a predator chases and bites the player", p.health < 0.9f);

            // Ink: it loses track.
            p.health = 1f;
            p.transform.position = pred.transform.position + pred.transform.forward * 8f;
            pred.chaseUntil = pred.clock + 10f; pred.restUntil = 0f;
            Run(0.2f);
            p.inkPressed = true;
            Run(0.1f);
            Expect("Q squirts a cloud of ink", game.ink.clouds.Count == 1 && game.ink.Hiding);
            float hBefore = p.health;
            float dBefore = (pred.transform.position - p.transform.position).magnitude;
            p.move = new Vector2(0f, 1f);
            game.cam.yaw = Quaternion.LookRotation(p.transform.position - pred.transform.position).eulerAngles.y;
            game.cam.pitch = 0f;
            Run(3f);
            p.move = Vector2.zero;
            float dAfter = (pred.transform.position - p.transform.position).magnitude;
            Debug.Log($"[Spork] after ink: predator {dBefore:0.0} -> {dAfter:0.0} away, health {hBefore:0.00} -> {p.health:0.00}, chasing {pred.chaseUntil > pred.clock}");
            Expect("the predator loses track of the fish in the ink", pred.chaseUntil <= pred.clock && p.health >= hBefore && dAfter > dBefore);
            p.inkPressed = true; Run(0.1f);
            Expect("the ink sack takes a while to fill up again", game.ink.clouds.Count == 1);

            // Predators can't get into the cave.
            var mouthOut = bay.caveCentre + bay.caveOpening * (Spork.FishStage.Bay.CaveOuter + 5f);
            var q = mouthOut;
            for (int i = 0; i < 300; i++) q = bay.Constrain(Vector3.MoveTowards(q, bay.caveCentre, 0.1f), pred.Radius, pred.CanEnterCave);
            Expect("a predator can't get into the cave", !bay.InCave(q));
            p.transform.position = bay.caveCentre + Vector3.down;
            pred.transform.position = mouthOut;
            pred.lostUntil = 0f; pred.chaseUntil = 0f; pred.restUntil = 0f;
            p.health = 1f;
            Run(5f);
            Expect("the player is safe from it inside the cave", p.health >= 0.99f && !bay.InCave(pred.transform.position));
            fish.Remove(pred);

            // A dead fish drops meat.
            p.Apply(WithMouth("fangs"));
            p.transform.SetPositionAndRotation(open, Quaternion.identity);
            var peer = fish.Spawn(FishLibrary.Defaults()[1], Spork.FishStage.FishCreature.Role.Wild, 1f, open + new Vector3(0f, 0f, 3f));
            int meat0 = game.food.items.Count(f => !f.plant && f.Active);
            for (int i = 0; i < 10 && fish.all.Contains(peer); i++) fish.PlayerBit(peer, 0.35f);
            int meat1 = game.food.items.Count(f => !f.plant && f.Active);
            Expect("bitten enough, a fish dies and drops meat", !fish.all.Contains(peer) && meat1 >= meat0 + 2);

            // Friends.
            foreach (var old in fish.all.Where(c => c.role == Spork.FishStage.FishCreature.Role.Friend).ToList()) fish.Remove(old);
            game.objectives = new Spork.FishStage.Objectives();
            game.hasHome = true;
            game.CompleteObjective();
            Expect("a bigger brain no longer brings a friend", fish.FriendCount == 0);

            // The intruder: a meat-eater bites it out.
            for (int i = 0; i < 14; i++) game.Eat(game.food.DropMeat(Vector3.zero));
            game.Eat(game.food.DropMeat(Vector3.zero));
            var intr = fish.intruder;
            Expect("after the food objective, an intruder turns up in the cave", game.objectives.current == Spork.FishStage.Goal.Intruder && intr != null && bay.InCave(intr.transform.position));
            int bites = 0;
            for (int i = 0; i < 6 && !intr.leaving; i++)
            {
                p.transform.position = intr.transform.position - p.transform.forward * (p.body.HeadZ * p.size + 0.3f);
                p.bitePressed = true;
                game.Step(dt);
                bites++;
                Run(1f);
            }
            Debug.Log($"[Spork] intruder leaving after {bites} bites");
            Expect("a meat-eater bites the intruder until it leaves", intr.leaving && bites == Spork.FishStage.FishCreatures.ScaresToLeave);
            p.transform.position = open;
            for (float t = 0f; t < 20f && game.objectives.current == Spork.FishStage.Goal.Intruder; t += dt) game.Step(dt);
            Debug.Log($"[Spork] after leaving: objective {game.objectives.current}, friends {fish.FriendCount}, intruder {(intr != null && fish.all.Contains(intr) ? (intr.transform.position - bay.caveCentre).magnitude.ToString("0.0") + " from the cave, role " + intr.role : "gone")}");
            Expect("once it's out of the cave, the third segment fills", game.objectives.current == Spork.FishStage.Goal.Young && game.objectives.BrainLevel == 3 && fish.FriendCount == 0);

            // A plant-eater scares it out with ink and by sprinting into it.
            game.objectives.current = Spork.FishStage.Goal.Intruder;
            p.Apply(WithMouth("lips", "inksack"));
            intr = fish.SpawnIntruder();
            p.transform.position = intr.transform.position + Vector3.forward * 3f;
            game.ink.readyAt = 0f;
            p.inkPressed = true;
            game.Step(dt);
            int afterInk = intr.scares;
            p.bitePressed = true;
            Run(1f);
            int afterClick = intr.scares;
            for (int i = 0; i < 6 && !intr.leaving; i++)
            {
                p.stamina = 1f; p.tired = false;
                p.transform.position = intr.transform.position - Vector3.forward * (intr.Radius + p.Radius + 2.5f);
                p.transform.rotation = Quaternion.identity;
                game.cam.yaw = 0f; game.cam.pitch = 0f;
                p.velocity = Vector3.zero;
                p.move = new Vector2(0f, 1f);
                p.sprintHeld = true;
                Run(1.2f);
            }
            p.move = Vector2.zero; p.sprintHeld = false;
            Debug.Log($"[Spork] plant-eater: ink scared it {afterInk} time(s), a click {afterClick - afterInk}, then sprinting in -> {intr.scares}, leaving {intr.leaving}");
            Expect("a plant-eater's ink scares the intruder, but it can't bite", afterInk == 1 && afterClick == afterInk);
            Expect("sprinting into it scares it too, and it leaves", intr.leaving);
            Debug.Log("[Spork] fish creatures check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the stage starts in the fish editor with the cell turned into a fish and the cell's DNA plus the bonus;
        /// parts go on (with twins) and come off for their DNA, a new mouth replaces the old one, the spine stretches and
        /// sections get fatter, the mouse finds the body and the handles, there's no swimming without a mouth, and Swim!
        /// starts the stage with the new fish. The fish maker edits other fish for free. Also makes the editor pictures.
        [MenuItem("Spork/Check Fish Editor")]
        public static void CheckFishEditor()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            FishLibrary.UseForNow(FishLibrary.Defaults());
            var game = OpenFishStage();
            var ed = game.editor;
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);

            var cell = new CellDesign { name = "Blorbi", bodyColor = new Color(1f, 0.62f, 0.74f, 1f) };
            cell.parts.Add(new PlacedPart { uid = 1, id = "jaw", angle = 0f });
            cell.parts.Add(new PlacedPart { uid = 2, id = "flagellum", angle = 180f });
            cell.parts.Add(new PlacedPart { uid = 3, id = "eye", angle = 40f });
            cell.parts.Add(new PlacedPart { uid = 4, id = "eye", angle = -40f });
            game.Begin((cell, 30));
            Expect("after the cell stage, the fish editor opens first", game.mode == Spork.FishStage.FishStageGame.Mode.Editing && ed.IsOpen && ed.NewFish);
            Expect("the fish is the cell turned into a fish (same name, colour and a fang jaw)", ed.working.name == "Blorbi" && ed.working.parts.Any(p => p.id == "fangs"));
            Expect("it has the cell's DNA plus " + Spork.FishStage.FishStageGame.StartBonusDna, ed.budget == 30 + Spork.FishStage.FishStageGame.StartBonusDna);
            Debug.Log($"[Spork] fish start DNA: cell had 5 -> {Spork.FishStage.FishStageGame.StartDna(5)}, 30 -> {Spork.FishStage.FishStageGame.StartDna(30)}, 200 -> {Spork.FishStage.FishStageGame.StartDna(200)}");
            Expect("a cell with lots of DNA left still starts the fish with only a little", Spork.FishStage.FishStageGame.StartDna(200) == Spork.FishStage.FishStageGame.MaxCarriedDna + Spork.FishStage.FishStageGame.StartBonusDna && Spork.FishStage.FishStageGame.StartDna(200) <= 40);
            Expect("the HUD is hidden while editing", !game.hud.Canvas.enabled);

            int dna0 = ed.budget, parts0 = ed.working.parts.Count;
            var burst = FishPartCatalog.Get("burstfin");
            ed.PlacePart(burst, 0.4f, 100f);
            Expect("a side part goes on with its mirror twin, for the same DNA as one", ed.working.parts.Count == parts0 + 2 && ed.budget == dna0 - burst.cost
                && ed.working.parts.Count(p => p.id == "burstfin" && p.around > 0f) == 1 && ed.working.parts.Count(p => p.id == "burstfin" && p.around < 0f) == 1);
            ed.RemovePart(ed.working.parts.First(p => p.id == "burstfin"));
            Expect("taking it off takes the twin too and gives the DNA back", ed.working.parts.Count == parts0 && ed.budget == dna0);
            var lips = FishPartCatalog.Get("lips");
            ed.PlacePart(lips, 0.5f, 30f);
            Color MouthColour()
            {
                var mouth = ed.working.parts.First(p => FishPartCatalog.Get(p.id).group == FishPartGroup.Mouth);
                var r = ed.body.PartModel(mouth.uid).GetComponentsInChildren<Renderer>().First(x => x.name == "m");
                var mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                return mpb.GetColor("_BaseColor");
            }
            bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;
            Expect("the mouth is the same colour as the body", Same(MouthColour(), ed.working.bodyColor));
            bool allVowels = true, changed = false;
            for (int i = 0; i < 25; i++)
            {
                string was = ed.working.name;
                ed.RollName();
                allVowels &= Spork.UI.CellEditor.VowelCount(ed.working.name) >= 2 && ed.ShownName == ed.working.name;
                changed |= ed.working.name != was;
            }
            Expect("the die next to the name rolls new names, each with at least two vowels", allVowels && changed);
            ed.working.name = "Blorbi";
            Expect("a new mouth replaces the old one (and the old one's DNA comes back)",
                ed.working.parts.Count(p => FishPartCatalog.Get(p.id).group == FishPartGroup.Mouth) == 1 && ed.working.parts.Any(p => p.id == "lips")
                && ed.budget == dna0 + FishPartCatalog.Get("fangs").cost - lips.cost);
            ed.PlacePart(FishPartCatalog.Get("backfin"), 0.5f, 70f);
            var back = ed.working.parts.Last();
            Expect("a back fin sits on the middle of the back, with no twin", back.id == "backfin" && back.around == 0f && back.pairUid == 0);
            ed.budget = burst.cost - 1;
            Expect("a part you can't afford doesn't go on", !ed.PlacePart(burst, 0.5f, 90f) && ed.budget == burst.cost - 1);
            ed.budget = burst.cost;
            int pairsBefore = ed.working.parts.Count;
            Expect("with just enough DNA for one, the mirrored pair goes on", ed.PlacePart(burst, 0.5f, 90f) && ed.working.parts.Count == pairsBefore + 2 && ed.budget == 0);
            ed.budget = 500;

            int n0 = ed.working.sections.Count;
            float len0 = ed.body.Length;
            ed.Stretch(1);
            Expect("the head or tail arrow makes the spine longer, a section at a time", ed.working.sections.Count == n0 + 1 && ed.body.Length > len0);
            for (int i = 0; i < 10; i++) ed.Stretch(1);
            Expect("up to " + FishDesign.MaxSections + " sections", ed.working.sections.Count == FishDesign.MaxSections);
            for (int i = 0; i < 10; i++) ed.Stretch(-1);
            Expect("and down to " + FishDesign.MinSections, ed.working.sections.Count == FishDesign.MinSections);
            ed.Stretch(2);
            float h0 = ed.working.sections[1].height;
            ed.Fatten(1, 0.15f);
            Expect("a section's dot makes that part of the body fatter", ed.working.sections[1].height > h0 + 0.1f && ed.body.MaxHeight >= ed.working.sections[1].height - 0.01f);
            ed.Fatten(1, -5f);
            Expect("or thinner (never thinner than the smallest size)", Mathf.Abs(ed.working.sections[1].height - FishDesign.MinRadius) < 0.01f);
            ed.SetShape(FishShape.Normal);

            // The mouse: pointing at the fish's side finds the body there; the arrows and dots are found on the screen.
            ed.yaw = 90f; ed.pitch = 0f; ed.PlaceCamera();
            var cam = game.cam.Cam;
            var side = ed.body.transform.TransformPoint(ed.body.SurfacePoint(0.5f, -90f, out _));
            bool hit = ed.HitBody(cam.ScreenPointToRay(cam.WorldToScreenPoint(side)), out float along, out float around);
            Debug.Log($"[Spork] pointing at the middle of the fish's side: hit {hit}, along {along:0.00}, around {around:0}");
            Expect("pointing at the fish finds the spot on its body", hit && Mathf.Abs(along - 0.5f) < 0.08f && Mathf.Abs(Mathf.DeltaAngle(around, -90f)) < 20f);
            Expect("pointing past the fish finds nothing", !ed.HitBody(cam.ScreenPointToRay(new Vector3(5f, 5f, 0f)), out _, out _));
            Expect("the head arrow is found under the cursor", ed.HandleAt(ed.HandleScreen(100)) == 100);
            Expect("the tail arrow is found under the cursor", ed.HandleAt(ed.HandleScreen(101)) == 101);
            Expect("a section dot is found under the cursor", ed.HandleAt(ed.HandleScreen(2)) == 2);

            // Eyes go anywhere but the belly: on top (one eye, no twin), down the sides, but never underneath.
            {
                var eye = FishPartCatalog.Get("fisheye");
                var top = Spork.UI.FishEditor.Settle(eye, 0.8f, 4f);
                var flank = Spork.UI.FishEditor.Settle(eye, 0.7f, -70f);
                var belly = Spork.UI.FishEditor.Settle(eye, 0.7f, 175f);
                var nearTail = Spork.UI.FishEditor.Settle(eye, 0.15f, 20f);
                Debug.Log($"[Spork] eyes dropped on top -> {top}, on the side -> {flank}, on the belly -> {belly}, near the tail -> {nearTail}");
                Expect("an eye can go on top of the fish, near its tail, or down its side", top.around == 0f && Mathf.Abs(flank.around + 70f) < 0.01f
                    && Mathf.Abs(nearTail.along - 0.15f) < 0.01f && Mathf.Abs(nearTail.around - 20f) < 0.01f);
                Expect("but not on its belly (it stops partway down the side)", Mathf.Abs(belly.around) <= Spork.UI.FishEditor.EyeLowest && Mathf.Abs(belly.around) < 140f);
                int eyeParts0 = ed.working.parts.Count;
                ed.PlacePart(eye, 0.6f, 0f);
                Expect("an eye on top is one eye in the middle (no mirror twin)", ed.working.parts.Count == eyeParts0 + 1);
                ed.RemovePart(ed.working.parts.Last());
            }

            // Parts are dragged on: let go on the fish and it goes on; let go anywhere else and it's put nearTail.
            {
                var fin = FishPartCatalog.Get(FishPartCatalog.All.First(x => x.group == FishPartGroup.Fins && x.mount == FishPartDef.Mount.Side && !x.devOnly).id);
                int dragParts0 = ed.working.parts.Count, budget0 = ed.budget;
                ed.Pick(fin, true);
                ed.LetGo(false, 0f, 0f);
                Expect("letting go of a dragged part off the fish puts it nearTail (nothing placed, no DNA spent)", !ed.Holding && ed.working.parts.Count == dragParts0 && ed.budget == budget0);
                ed.Pick(fin, true);
                ed.LetGo(true, 0.5f, 90f);
                Expect("letting go of it on the fish puts it on", !ed.Holding && ed.working.parts.Count > dragParts0 && ed.working.parts.Last().id == fin.id);
                ed.RemovePart(ed.working.parts.Last());
            }

            // No mouth, no swimming.
            ed.RemovePart(ed.working.parts.First(p => p.id == "lips"));
            ed.Close();
            Expect("without a mouth, Swim! doesn't close the editor", ed.IsOpen && ed.InfoText == Spork.UI.FishEditor.NoMouth);
            ed.PlacePart(FishPartCatalog.Get("snout"), 1f, 0f);

            // A picture of the editor.
            ed.yaw = 125f; ed.pitch = 14f; ed.PlaceCamera();
            ed.Refresh();
            Spork.UI.UiKit.CaptureWith(ed.Canvas, cam);
            Render(cam, Path.Combine(outDir, "40-fish-editor.png"));

            int left = ed.budget;
            var made = ed.working.Clone();
            ed.Close();
            Expect("Swim! starts the stage with the fish as it was made", game.mode == Spork.FishStage.FishStageGame.Mode.Swimming && !ed.IsOpen
                && game.player.design.parts.Count == made.parts.Count && game.player.design.sections.Count == made.sections.Count && game.dna == left);
            Expect("the HUD is back, and the camera follows the fish again", game.hud.Canvas.enabled && game.cam.follow);
            // Hiding the editor with its name box still on made Unity throw "Object reference not set to an instance of an object" every frame.
            Expect("closing the editor switches its name box off (no error every frame)", !ed.Canvas.GetComponentInChildren<UnityEngine.UI.InputField>(true).gameObject.activeSelf);

            // Back in the editor later (from the cave): the fish keeps its size from the brain.
            game.objectives.current = Spork.FishStage.Goal.EatFood;
            float grown = 1f + Spork.FishStage.FishStageGame.GrowthPerBrain;
            game.player.SetSize(grown);
            game.OpenEditor();
            Expect("opening it again shows Done (not Swim!) and the same fish", ed.IsOpen && !ed.NewFish && ed.working.parts.Count == made.parts.Count);
            ed.PlacePart(FishPartCatalog.Get("spines"), 0.6f, 0f);
            ed.Close();
            Expect("closing it keeps the fish's brain size and puts the change on", Mathf.Abs(game.player.size - grown) < 0.001f && game.player.design.parts.Any(p => p.id == "spines"));

            // The designer's fish maker.
            game.OpenMaker();
            Expect("the secret code's fish maker lists the bay's fish", game.maker.IsOpen && game.mode == Spork.FishStage.FishStageGame.Mode.Editing);
            Spork.UI.UiKit.CaptureWith(game.maker.Canvas, cam);
            Render(cam, Path.Combine(outDir, "40c-fish-maker.png"));
            FishEntry saved = null;
            var newFish = new FishEntry { kind = FishKind.Predator };
            game.EditFish(newFish, e => saved = e);
            Expect("New fish opens the editor with free DNA", ed.IsOpen && ed.MakerMode && ed.budget > 10000 && !game.maker.IsOpen);
            ed.PlacePart(FishPartCatalog.Get("fisheye_stalk"), 0.8f, 0f);
            ed.PlacePart(FishPartCatalog.Get("fangs"), 1f, 0f);
            ed.yaw = 125f; ed.PlaceCamera(); ed.Refresh();
            Spork.UI.UiKit.CaptureWith(ed.Canvas, cam);
            Render(cam, Path.Combine(outDir, "40b-fish-maker-editor.png"));
            ed.Close();
            Expect("Done hands the made fish back (stalk eye and all) and shows the list again",
                saved != null && saved.kind == FishKind.Predator && saved.design.parts.Any(p => p.id == "fisheye_stalk") && game.maker.IsOpen);
            game.CloseMaker();
            Expect("closing the maker goes back to swimming", game.mode == Spork.FishStage.FishStageGame.Mode.Swimming && !game.maker.IsOpen);
            Debug.Log("[Spork] fish editor check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: typing the skip code in the cell stage leaves for the fish stage straight away, with the cell and its DNA,
        /// even with the bar empty.
        [MenuItem("Spork/Check Skip To Fish")]
        public static void CheckSkipToFish()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            Spork.Menu.GameSettings.UseDefaults();
            CreatureLibrary.UseForNow(new List<CreatureEntry>());
            ReleaseUiInput();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<Spork.Gameplay.CellStageGame>();
            game.BuildWorld();
            game.mode = Spork.Gameplay.CellStageGame.Mode.Swimming;
            game.progress = 0f;
            game.dna = 33;
            Spork.Gameplay.StageHandoff.Take();
            game.SkipToFish();
            Expect("the code \"" + Spork.Gameplay.CellStageGame.FishCode + "\" leaves the pool even with the bar empty", game.mode == Spork.Gameplay.CellStageGame.Mode.Advanced);
            var (cell, dna) = Spork.Gameplay.StageHandoff.Take();
            Expect("the fish stage gets the cell and its DNA", cell != null && cell.name == game.design.name && dna == 33);
            Debug.Log("[Spork] skip to fish check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: E calls a mate only in the home cave; the mate swims in with hearts, lays an egg, the editor opens, and the
        /// new fish hatches from the egg. Also: leaving a stage gives the mouse back.
        [MenuItem("Spork/Check Fish Mating")]
        public static void CheckFishMating()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenFishStage();
            var p = game.player;
            var bay = game.bay;
            var mating = game.mating;
            const float dt = 1f / 30f;
            game.hasSwum = true;
            game.dna = 200;
            // Past the cave objective (finding the cave shows its own message instead of the reminder).
            game.objectives.current = Spork.FishStage.Goal.EatFood;
            foreach (var c in game.creatures.all.ToList()) game.creatures.Remove(c);

            // Not home yet: E only explains.
            p.transform.position = Spork.FishStage.Bay.StartSpot;
            int songs0 = game.sounds.mateCalls;
            p.matePressed = true;
            game.Step(dt);
            Expect("with no home yet, E says to find a cave first", !mating.Active && game.hud.LastToast.Contains("cave"));
            game.hasHome = true;
            p.matePressed = true;
            game.Step(dt);
            Expect("outside the home cave, E says to swim into it", !mating.Active && game.hud.LastToast.Contains("Swim into your cave"));

            // In the cave: the reminder, then E calls a mate.
            p.transform.position = bay.caveCentre + Vector3.down * 1f;
            p.transform.rotation = Quaternion.LookRotation(new Vector3(bay.caveOpening.x, 0f, bay.caveOpening.z));
            game.cam.yaw = p.transform.eulerAngles.y;
            game.cam.Snap();
            game.Step(dt);
            Expect("swimming into the home cave reminds you to press E", game.hud.LastToast.Contains("Press E"));
            p.matePressed = true;
            game.Step(dt);
            Expect("in the home cave, E calls a mate that looks like your fish, with hearts", mating.Active && mating.mate != null && mating.hearts.Count == Spork.FishStage.FishMating.Hearts
                && mating.mateBody.design.parts.Count == p.design.parts.Count && !bay.InCave(mating.mate.position));
            Expect("calling a mate sings Low song, soft (only when the call works: the refused calls before it stayed quiet)", game.sounds.mateCalls - songs0 == 1
                && game.sounds.mate.Count == 3 && game.sounds.mate[0].name.StartsWith(Spork.FishStage.FishSounds.MateName) && game.sounds.mate[0].length > 1.6f);
            for (int i = 0; i < 75; i++) game.Step(dt);
            if (mating.mate != null)
            {
                // A picture of the mate on its way in, hearts and all.
                game.cam.follow = false;
                var look = mating.mate.position + mating.mate.forward * 3.5f + mating.mate.right * 1.2f + Vector3.up * 0.8f;
                game.cam.Cam.transform.SetPositionAndRotation(look, Quaternion.LookRotation(mating.mate.position + Vector3.up * 0.4f - look));
                game.Step(dt);
                Render(game.cam.Cam, System.IO.Path.Combine(System.IO.Path.GetFullPath("Logs/previews"), "48-fish-mate.png"));
                game.cam.follow = true;
                game.cam.Snap();
            }
            float t = 0f;
            bool cameIn = false;
            while (mating.phase == Spork.FishStage.FishMating.Phase.Approach && t < 30f)
            {
                game.Step(dt);
                t += dt;
                if (mating.mate != null && bay.InCave(mating.mate.position)) cameIn = true;
            }
            Debug.Log($"[Spork] the mate reached the player after {t:0.0} s; phase {mating.phase}; egg {(mating.egg != null ? mating.egg.position.ToString() : "none")}");
            Expect("it swims in through the opening and lays an egg in the cave", cameIn && mating.phase == Spork.FishStage.FishMating.Phase.Leaving && mating.egg != null && bay.InCave(mating.egg.position + Vector3.up * 0.5f));
            {
                // One smooth shell with nothing stuck on it, and a new colour and design each time.
                var shell = mating.egg.GetComponentsInChildren<MeshFilter>();
                var sm = shell[0].sharedMesh;
                var sv = sm.vertices; var sn = sm.normals;
                Expect("an egg is one smooth 3D shell, with no bumps", shell.Length == 1 && sv.Length > 800 && Mathf.Abs(sm.bounds.size.y - 1f) < 0.01f
                    && Enumerable.Range(0, sv.Length - 1).All(i => Vector3.Dot(sn[i], sv[i]) > 0f && ((sv[i + 1] - sv[i]).magnitude > 0.2f || Vector3.Angle(sn[i], sn[i + 1]) < 25f)));
                var looks = new List<(Color c, Color m, float d)>();
                var row = new List<GameObject>();
                for (int i = 0; i < 12; i++)
                {
                    var e = mating.MakeEgg(new Vector3(0f, 300f, 0f) + new Vector3(i % 6 * 0.95f - 2.4f, i / 6 * -1.25f + 0.6f, 0f), 2f);
                    var r = e.GetComponent<MeshRenderer>();
                    r.sharedMaterial = new Material(r.sharedMaterial);
                    looks.Add((r.sharedMaterial.GetColor("_BaseColor"), r.sharedMaterial.GetColor("_AccentColor"), r.sharedMaterial.GetFloat("_Pattern")));
                    row.Add(e);
                }
                bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;
                Expect("each egg gets a random colour and a random design, and the design shows", looks.Select(l => l.d).Distinct().Count() >= 3
                    && looks.All(l => l.d > 0f && !Same(l.c, l.m)) && Enumerable.Range(1, 11).All(i => !Same(looks[i].c, looks[i - 1].c)));
                var eye = game.cam.Cam.transform;
                var (was, wasRot) = (eye.position, eye.rotation);
                eye.SetPositionAndRotation(new Vector3(0f, 300f, -4f), Quaternion.identity);
                Render(game.cam.Cam, System.IO.Path.Combine(System.IO.Path.GetFullPath("Logs/previews"), "48c-fish-eggs.png"));
                eye.SetPositionAndRotation(was, wasRot);
                foreach (var e in row) Object.DestroyImmediate(e);
                var fresh = mating.MakeEgg(mating.egg.position, game.player.size).transform;
                Object.DestroyImmediate(mating.egg.gameObject);
                mating.egg = fresh;
            }
            var eggAt = mating.egg.position;
            {
                var keep = game.cam.Cam.transform.position;
                var keepRot = game.cam.Cam.transform.rotation;
                var look = p.transform.position + p.transform.right * 2.2f + Vector3.up * 0.6f;
                game.cam.Cam.transform.SetPositionAndRotation(look, Quaternion.LookRotation(eggAt - look));
                Render(game.cam.Cam, System.IO.Path.Combine(System.IO.Path.GetFullPath("Logs/previews"), "48b-fish-egg.png"));
                game.cam.Cam.transform.SetPositionAndRotation(keep, keepRot);
            }
            float camGap0 = (game.cam.Cam.transform.position - eggAt).magnitude;
            for (int i = 0; i < 30; i++) game.Step(dt);
            float camGap1 = (game.cam.Cam.transform.position - eggAt).magnitude;
            Expect("the camera moves in on the egg", camGap1 < camGap0 - 0.3f);
            for (float s = 0f; s < Spork.FishStage.FishMating.EditorAt + 0.5f && !game.editor.IsOpen; s += dt) game.Step(dt);
            Expect("then the fish editor opens", game.editor.IsOpen && game.mode == Spork.FishStage.FishStageGame.Mode.Editing && mating.mate == null);
            var ed = game.editor;
            int parts0 = ed.working.parts.Count;
            ed.PlacePart(FishPartCatalog.Get("backfin"), 0.5f, 0f, 1f);
            p.health = 0.4f;
            ed.Close();
            Debug.Log($"[Spork] hatched at {p.transform.position} (egg was at {eggAt}); parts {parts0} -> {p.design.parts.Count}; message '{game.hud.LastToast}'");
            Expect("closing the editor hatches the new fish from the egg", game.mode == Spork.FishStage.FishStageGame.Mode.Swimming && !mating.Active && mating.egg == null
                && (p.transform.position - eggAt).magnitude < 1.5f && p.design.parts.Count == parts0 + 1 && p.health == 1f && game.hud.LastToast.Contains("hatched"));

            // While the intruder is in the cave, no mate comes.
            game.creatures.SpawnIntruder();
            p.matePressed = true;
            game.Step(dt);
            Expect("with the intruder in the cave, E says to chase it out first", !mating.Active && game.hud.LastToast.Contains("intruder"));
            foreach (var c in game.creatures.all.ToList()) game.creatures.Remove(c);
            game.creatures.intruder = null;

            // The Call mate button: locked with a padlock outside the cave, unlocked inside it.
            p.transform.position = Spork.FishStage.Bay.StartSpot;
            game.Step(dt);
            var hud = game.hud;
            Expect("outside the cave, the Call mate button is locked, with a padlock and 'Only available in your cave'", !hud.MateUnlocked && hud.padlock.gameObject.activeSelf
                && hud.mateNote.gameObject.activeSelf && hud.mateNote.text == "Only available in your cave" && !hud.mateButton.interactable && hud.mateButton.GetComponentInChildren<UnityEngine.UI.Text>().text.StartsWith("Call mate"));
            var bPos = hud.mateButton.GetComponent<RectTransform>();
            Expect("it sits at the top left of the screen", bPos.anchorMin == new Vector2(0f, 1f) && bPos.offsetMin.x < 40f);
            p.transform.position = bay.caveCentre + Vector3.down * 1f;
            game.Step(dt);
            Expect("in the cave, the padlock goes and the button works", hud.MateUnlocked && !hud.padlock.gameObject.activeSelf && !hud.mateNote.gameObject.activeSelf && hud.mateButton.interactable);
            {
                // Picture of the HUD in the cave, with the ink bar and the unlocked button.
                var inky = p.design.Clone();
                inky.AddPair("inksack", 0.45f, 100f);
                game.mode = Spork.FishStage.FishStageGame.Mode.Editing;
                game.CloseEditor(inky, game.dna);
                Expect("getting an ink sack says how to use it (Q)", hud.LastToast.Contains("Press Q"));
                game.Step(dt);
                Expect("with an ink sack, the Ink bar shows, saying Press Q when it's full", hud.InkShowing && hud.inkReadyText.gameObject.activeSelf);
                p.inkPressed = true;
                game.Step(dt);
                Expect("squirting shows Hidden!", hud.popText.text == "Hidden!");
                p.inkPressed = true;
                game.Step(dt);
                Expect("then the bar empties, and pressing Q again too soon says it's still filling", hud.InkShowing && !hud.inkReadyText.gameObject.activeSelf && hud.LastToast.Contains("still filling"));
                Spork.UI.UiKit.CaptureWith(hud.Canvas, game.cam.Cam);
                Render(game.cam.Cam, System.IO.Path.Combine(System.IO.Path.GetFullPath("Logs/previews"), "49-fish-cave-hud.png"));
                // A predator chasing you, ink ready: the warning says to press Q.
                game.ink.readyAt = 0f;
                var pred = game.creatures.Spawn(FishLibrary.All.First(e => e.kind == FishKind.Predator), Spork.FishStage.FishCreature.Role.Wild, FishLibrary.Scale(FishKind.Predator), p.transform.position + new Vector3(0f, 0f, 6f));
                pred.chaseUntil = pred.clock + 5f;
                game.Step(dt);
                Expect("a predator chasing you (ink ready) brings up 'Press Q to squirt ink'", hud.LastToast == Spork.FishStage.FishStageGame.InkWarning);
                game.creatures.Remove(pred);
                var plain = p.design.Clone();
                plain.parts.RemoveAll(x => x.id == "inksack");
                game.mode = Spork.FishStage.FishStageGame.Mode.Editing;
                game.CloseEditor(plain, game.dna);
                game.Step(dt);
                Expect("no ink sack, no Ink bar", !hud.InkShowing);
            }

            // Stamina: plant-eaters have the most, meat-eaters the least.
            {
                float Secs(string mouth)
                {
                    var d = FishDesign.Starter();
                    d.parts.RemoveAll(x => FishPartCatalog.Get(x.id).group == FishPartGroup.Mouth);
                    d.Add(mouth, 1f, 0f);
                    p.Apply(d);
                    return p.SprintSeconds;
                }
                float herb = Secs("lips"), omni = Secs("snout"), carn = Secs("fangs");
                Debug.Log($"[Spork] sprint seconds on a full bar: plant-eater {herb:0.0}, both {omni:0.0}, meat-eater {carn:0.0}");
                Expect("a plant-eating fish has more stamina than a meat-eater", herb > carn * 1.4f && omni > carn && herb > omni);
            }

            // The beach above the water is purple grass.
            {
                var grass = bay.beachGrass;
                float beachZ = Spork.FishStage.Bay.ShoreZ + 30f;
                bool dry = Spork.FishStage.Bay.IsGrass(0f, beachZ) && !Spork.FishStage.Bay.IsGrass(0f, Spork.FishStage.Bay.ShoreZ - 30f);
                var rends = grass != null ? grass.GetComponentsInChildren<MeshRenderer>() : new MeshRenderer[0];
                Color Tint(Renderer r) { var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb); return mpb.GetColor("_BaseColor"); }
                bool purple = rends.Length >= 2 && rends.All(r => { var c = Tint(r); return c.b > c.g + 0.2f && c.r > c.g; });
                int blades = rends.Where(r => r.name.StartsWith("blades")).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount);
                var groundMesh = grass.Find("ground").GetComponent<MeshFilter>().sharedMesh;
                bool aboveWater = groundMesh.vertices.All(v => v.y > Spork.FishStage.Bay.WaterY - 1f);
                Debug.Log($"[Spork] beach grass: {rends.Length} pieces, {blades} blade points, ground from z {groundMesh.bounds.min.z:0} to {groundMesh.bounds.max.z:0}");
                Expect("the beach (dry land) is purple grass, the seabed stays sand", dry && purple && blades > 1000 && aboveWater && groundMesh.bounds.min.z > Spork.FishStage.Bay.ShoreZ - 20f);
                var hills = grass.Find("hills").GetComponent<MeshFilter>().sharedMesh;
                Expect("the grass on the hills beside the bay stays above the water too", hills.vertexCount > 0 && hills.vertices.All(v => v.y > Spork.FishStage.Bay.WaterY));
            }

            // The mouse: leaving for the menu frees it (it was hidden and held while swimming).
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Spork.Menu.MainMenu.Load(Spork.Menu.MainMenu.SceneName);
            Debug.Log($"[Spork] after leaving for the menu: mouse lock {Cursor.lockState}, visible {Cursor.visible}");
            Expect("leaving the fish stage for the menu gives the mouse back", Cursor.lockState == CursorLockMode.None && Cursor.visible);
            Debug.Log("[Spork] fish mating check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the bay and the fish swimming in it.
        public static void RenderFishStagePreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            var game = OpenFishStage();
            var p = game.player;
            p.move = new Vector2(0f, 1f);
            for (int i = 0; i < 40; i++) game.Step(1f / 30f);
            p.move = Vector2.zero;
            game.cam.Snap();
            Render(game.cam.Cam, Path.Combine(outDir, "41-fish-swimming.png"));
            // The brain bar with two segments full, some food in front of the fish, and the HUD showing.
            Spork.UI.UiKit.CaptureWith(game.hud.Canvas, game.cam.Cam);
            game.objectives.current = Spork.FishStage.Goal.EatFood;
            game.objectives.foodEaten = 9;
            game.dna = 132;
            p.health = 0.7f;
            p.stamina = 0.45f;
            game.RefreshHud();
            var ahead = p.transform.position + p.transform.forward * 7f;
            int placed = 0;
            foreach (var f in game.food.items.Where(f => f.plant).Take(5))
            {
                var off = new Vector3((placed - 2) * 1.6f, 0f, placed % 2 * 1.5f);
                var at = ahead + p.transform.rotation * off;
                f.transform.position = new Vector3(at.x, Spork.FishStage.Bay.SeabedY(at.x, at.z), at.z);
                f.gameObject.SetActive(true);
                placed++;
            }
            game.cam.pitch = 22f;
            game.cam.Snap();
            game.hud.SetObjective(game.objectives.Text);
            Render(game.cam.Cam, Path.Combine(outDir, "43-fish-brain-bar.png"));
            game.objectives.current = Spork.FishStage.Goal.FindCave;
            game.RefreshHud();
            // A predator coming at the fish, then the fish escaping in a cloud of ink.
            {
                var d = FishDesign.Starter();
                d.AddPair("inksack", 0.45f, 100f);
                p.Apply(d);
                var spot = new Vector3(15f, -9f, -45f);
                p.transform.SetPositionAndRotation(spot, Quaternion.identity);
                foreach (var c in game.creatures.all.ToList()) if ((c.transform.position - spot).magnitude < 30f) game.creatures.Remove(c);
                var pred = game.creatures.Spawn(FishLibrary.All.First(e => e.kind == FishKind.Predator), Spork.FishStage.FishCreature.Role.Wild, FishLibrary.Scale(FishKind.Predator), spot + new Vector3(4f, 1f, 11f));
                pred.transform.rotation = Quaternion.LookRotation(spot - pred.transform.position);
                pred.body.swim = 1f;
                pred.body.Tick(0.3f);
                pred.body.Animate(0.3f);
                for (int i = 0; i < 6; i++)
                {
                    var prey = game.creatures.Spawn(FishLibrary.All.First(e => e.kind == FishKind.Prey), Spork.FishStage.FishCreature.Role.Wild, FishLibrary.Scale(FishKind.Prey), spot + new Vector3(-5f + i * 1.3f, 2f + (i % 2), 5f + (i % 3)));
                    prey.transform.rotation = Quaternion.Euler(0f, 250f, 0f);
                    prey.body.Animate(i);
                }
                game.cam.yaw = 15f;
                game.cam.pitch = 8f;
                game.cam.distance = 3.2f;
                game.cam.Snap();
                game.objectives.current = Spork.FishStage.Goal.Shore;
                game.RefreshHud();
                p.health = 0.5f;
                game.hud.SetHealth(0.5f);
                {
                    // Place the arrow for the picture's own size (the batch run's pretend screen is much smaller).
                    var big = new RenderTexture(1600, 900, 24);
                    game.cam.Cam.targetTexture = big;
                    Canvas.ForceUpdateCanvases();
                    for (int i = 0; i < 30; i++) game.hud.PointAt(game.ObjectivePlace(), game.cam.Cam, 1f / 30f, p.transform.position);
                    game.cam.Cam.targetTexture = null;
                    big.Release();
                }
                Render(game.cam.Cam, Path.Combine(outDir, "44-fish-predator.png"));
                p.inkPressed = true;
                p.scripted = true;
                for (int i = 0; i < 20; i++) game.Step(1f / 30f);
                game.cam.yaw = 15f;
                game.cam.Snap();
                Render(game.cam.Cam, Path.Combine(outDir, "45-fish-ink.png"));
                game.cam.distance = 2.6f;
                p.Apply(FishDesign.Starter());
            }
            {
                // The 3D meat a beaten fish leaves, sinking beside the player.
                foreach (var c in game.creatures.all.ToList()) if ((c.transform.position - p.transform.position).magnitude < 30f) game.creatures.Remove(c);
                var at = p.transform.position + p.transform.forward * 2.2f + Vector3.up * 0.3f;
                for (int i = 0; i < 4; i++)
                {
                    var m = game.food.DropMeat(at + new Vector3((i - 1.5f) * 0.9f, (i % 2) * 0.4f, (i % 3) * 0.3f));
                    m.sinkTo = m.transform.position;
                    m.transform.rotation = Quaternion.Euler(0f, i * 70f, 0f);
                }
                game.cam.yaw = p.transform.eulerAngles.y + 25f;
                game.cam.pitch = 12f;
                game.cam.distance = 3.4f;
                game.cam.Snap();
                Render(game.cam.Cam, Path.Combine(outDir, "46-fish-meat.png"));
                // Close up on one piece of meat.
                {
                    var piece = game.food.items.Last(f => !f.plant && f.Active).transform;
                    var camT = game.cam.Cam.transform;
                    bool follow = game.cam.follow;
                    game.cam.follow = false;
                    var look = piece.position + new Vector3(0.9f, 0.85f, -1.1f);
                    camT.SetPositionAndRotation(look, Quaternion.LookRotation(piece.position - look));
                    Render(game.cam.Cam, Path.Combine(outDir, "46b-fish-meat-close.png"));
                    game.cam.follow = follow;
                }
                foreach (var f in game.food.items) if (!f.plant) f.gameObject.SetActive(false);
                game.cam.distance = 2.6f;
            }
            {
                // A plant-eater munching seaweed (holding the click), with the arrow showing the way to more.
                var keep = p.design;
                var lips = FishDesign.Starter();
                lips.parts.RemoveAll(x => x.id == "snout");
                lips.Add("lips", 1f, 0f);
                p.Apply(lips);
                game.objectives.current = Spork.FishStage.Goal.EatFood;
                game.RefreshHud();
                var tuft = game.food.items.First(f => f.plant);
                tuft.gameObject.SetActive(true);
                tuft.transform.position = p.body.MouthPoint - Vector3.up * 0.75f * tuft.transform.localScale.y;
                game.cam.yaw = p.transform.eulerAngles.y + 35f;
                game.cam.pitch = 10f;
                game.cam.Snap();
                p.clickHeld = true;
                for (int i = 0; i < 18; i++) game.Step(1f / 30f);
                p.clickHeld = false;
                Render(game.cam.Cam, Path.Combine(outDir, "47-fish-munch.png"));
                game.munched = 0f;
                p.Apply(keep);
                game.objectives.current = Spork.FishStage.Goal.Shore;
                game.RefreshHud();
            }

            // The cave from outside, near its mouth.
            var bay = game.bay;
            p.transform.position = bay.Constrain(bay.caveCentre + bay.caveOpening * 13f + Vector3.up * 1f, p.Radius);
            p.transform.rotation = Quaternion.LookRotation(-new Vector3(bay.caveOpening.x, 0f, bay.caveOpening.z));
            game.cam.yaw = p.transform.eulerAngles.y;
            game.cam.pitch = 8f;
            game.cam.Snap();
            Render(game.cam.Cam, Path.Combine(outDir, "42-fish-cave.png"));
            // And from inside it.
            p.transform.position = bay.caveCentre + Vector3.down * 1.5f;
            game.hasHome = true; // (the bay at this point has its home cave: the Call mate button unlocks in here)
            game.cam.yaw += 140f;
            game.cam.pitch = 15f;
            game.cam.Snap();
            for (int i = 0; i < 10; i++) game.Step(1f / 30f);
            Spork.UI.UiKit.CaptureWith(game.hud.Canvas, game.cam.Cam);
            game.hud.SetStamina(0.6f, false);
            game.hud.staminaGroup.alpha = 1f; // (as if sprinting, to show the stamina bar)
            Render(game.cam.Cam, Path.Combine(outDir, "42b-fish-inside-cave.png"));
            // Looking toward the shore from the shallows.
            p.transform.position = bay.Constrain(new Vector3(10f, -3f, 80f), p.Radius);
            p.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            game.cam.yaw = 0f;
            game.cam.pitch = 4f;
            game.cam.Snap();
            Render(game.cam.Cam, Path.Combine(outDir, "46-fish-shore.png"));
            {
                // The purple grass beach, seen from just above the water.
                game.hud.Show(false);
                game.cam.follow = false;
                var eye = new Vector3(-8f, 2.2f, Spork.FishStage.Bay.ShoreZ - 6f);
                game.cam.Cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(new Vector3(6f, 2.5f, Spork.FishStage.Bay.ShoreZ + 22f) - eye));
                Render(game.cam.Cam, Path.Combine(outDir, "50-fish-purple-beach.png"));
                game.cam.follow = true;
                game.hud.Show(true);
            }
            {
                // The lost young, a pearl in its shell, and the rock that fell from the sky.
                void Shot(string name, Vector3 at, Vector3 from, float back = 0.8f)
                {
                    var away = from; away.y = 0f;
                    p.transform.position = bay.Constrain(at + away.normalized * back, p.Radius);
                    p.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(at - p.transform.position, Vector3.up));
                    p.velocity = Vector3.zero;
                    p.move = Vector2.zero;
                    game.cam.yaw = p.transform.eulerAngles.y + 28f;
                    game.cam.pitch = 14f;
                    game.cam.distance = 3f;
                    p.Step(0.001f);
                    game.quests.Step(0.03f);
                    game.cam.Snap();
                    game.RefreshHud();
                    for (int i = 0; i < 40; i++) game.hud.PointAt(game.ObjectivePlace(), game.cam.Cam, 0.05f, p.transform.position);
                    UiKit_Capture(game.hud.Canvas, game.cam.Cam);
                    Render(game.cam.Cam, Path.Combine(outDir, name));
                }
                game.objectives.current = Spork.FishStage.Goal.Young;
                game.quests.Begin(Spork.FishStage.Goal.Young);
                Shot("53-fish-lost-young.png", game.quests.young[0].t.position, Vector3.back, 3f);
                game.objectives.current = Spork.FishStage.Goal.Pearls;
                game.quests.Begin(Spork.FishStage.Goal.Pearls);
                Shot("53b-fish-pearl.png", game.quests.pearls[0].at, Vector3.back, 3f);
                game.objectives.current = Spork.FishStage.Goal.Star;
                game.quests.Begin(Spork.FishStage.Goal.Star);
                Shot("53c-fish-fallen-rock.png", game.quests.shardSpot, Vector3.forward, 7f);
                Shot("53d-fish-shard.png", game.quests.shardSpot + Vector3.up, Vector3.forward, 2f);
            }
            Debug.Log("[Spork] Fish stage previews saved to " + outDir);
        }
        static void UseCellMaterials()
        {
            CellAssets.part = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/CellPart.mat");
            CellAssets.glow = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Glow.mat");
            CellAssets.body = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/CellMembrane.mat");
            CellAssets.nucleus = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Nucleus.mat");
            Spork.Creature.CreatureSkins.template = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/CreatureSkin.mat");
        }

        /// Check: cells become the right fish, the spine keeps to its limits, fish save and load, and the parts give the right stats.
        [MenuItem("Spork/Check Fish Design")]
        public static void CheckFishDesign()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }

            // Every cell part has a fish part (besides mouths, which come from the diet).
            foreach (var cp in PartCatalog.All)
                Expect($"cell part {cp.id} has a fish part", FishPartCatalog.FromCellPart(cp.id) != null);
            Expect("spike becomes fin spines, toxin an ink sack, spark a glow bulb",
                FishPartCatalog.FromCellPart("spike").id == "spines" && FishPartCatalog.FromCellPart("toxin").id == "inksack" && FishPartCatalog.FromCellPart("spark").id == "bulb");

            CellDesign Cell(string mouth, params string[] more)
            {
                var c = new CellDesign { bodyColor = new Color(0.9f, 0.3f, 0.5f, 0.6f), bodyTexture = BodyTexture.Polygon };
                c.Add(mouth, 0f);
                foreach (var m in more) c.Add(m, 150f);
                return c;
            }
            var herb = FishDesign.FromCell(Cell("sieve"));
            var carn = FishDesign.FromCell(Cell("jaw"));
            var omni = FishDesign.FromCell(Cell("siphon"));
            var both = FishDesign.FromCell(Cell("sieve", "jaw"));
            Expect("a sieve cell becomes a plant-eating fish", FishStats.From(herb).diet == Diet.Herbivore && herb.parts.Any(p => p.id == "lips"));
            Expect("a jaw cell becomes a meat-eating fish", FishStats.From(carn).diet == Diet.Carnivore && carn.parts.Any(p => p.id == "fangs"));
            Expect("a siphon cell becomes a fish that eats both", FishStats.From(omni).diet == Diet.Omnivore && omni.parts.Any(p => p.id == "snout"));
            Expect("a cell with two mouths gets one mouth that eats both", both.parts.Count(p => FishPartCatalog.Get(p.id).group == FishPartGroup.Mouth) == 1 && FishStats.From(both).diet == Diet.Omnivore);
            Expect("colour and skin carry over (and the fish isn't see-through)", herb.bodyColor.r > 0.85f && herb.bodyColor.a == 1f && herb.bodyTexture == BodyTexture.Polygon);

            var starter = CellDesign.Starter();
            starter.Add("spike", 90f);
            starter.Add("toxin", -90f);
            starter.Add("spark", 180f);
            var f = FishDesign.FromCell(starter);
            Debug.Log("[Spork] starter cell as a fish: " + string.Join(", ", f.parts.Select(p => $"{p.id}@{p.along:0.00}/{p.around:0}")));
            Expect("its flagellum is a tail fin on the tail", f.parts.Any(p => p.id == "tailfin"));
            var eyes = f.parts.Where(p => p.id == "fisheye").ToList();
            Expect("its two eyes are a mirrored pair on the head", eyes.Count == 2 && eyes[0].pairUid == eyes[1].uid && Mathf.Approximately(eyes[0].around, -eyes[1].around) && eyes[0].along > 0.7f);
            Expect("the spike becomes spines along the back", f.parts.Find(p => p.id == "spines").around == 0f);
            Expect("the toxin gland on the left is an ink sack on the left", f.parts.Find(p => p.id == "inksack").around < 0f);

            var d = FishDesign.Bare();
            Expect("a new fish has 5 sections", d.sections.Count == FishDesign.StartSections);
            while (d.Lengthen(1)) { }
            Expect("the spine stops at 9 sections", d.sections.Count == FishDesign.MaxSections);
            while (d.Lengthen(-1)) { }
            Expect("and at 3", d.sections.Count == FishDesign.MinSections);
            foreach (FishShape s in System.Enum.GetValues(typeof(FishShape)))
            {
                d.SetShape(s);
                Expect($"the {s} shape keeps every section within limits", d.sections.All(x => x.width >= FishDesign.MinRadius && x.width <= FishDesign.MaxRadius && x.height >= FishDesign.MinRadius && x.height <= FishDesign.MaxRadius)
                    && d.sections.Count >= FishDesign.MinSections && d.sections.Count <= FishDesign.MaxSections);
            }
            d.SetShape(FishShape.Eel);
            Expect("an eel is long", d.sections.Count >= 7);

            var clone = f.Clone();
            Expect("a fish saves and loads (through JSON)", clone.parts.Count == f.parts.Count && clone.sections.Count == f.sections.Count && clone.name == f.name && clone.parts[0].id == f.parts[0].id);

            var plain = FishStats.From(FishDesign.Bare());
            var withTail = FishDesign.Bare(); withTail.Add("tailfin", 0f, 0f);
            var twoTails = withTail.Clone(); twoTails.Add("tailfin", 0f, 0f);
            var burst = FishDesign.Bare(); burst.AddPair("burstfin", 0.4f, 100f);
            var ink = FishDesign.Bare(); ink.Add("inksack", 0.4f, 100f);
            var deco = FishDesign.Bare(); deco.Add("spines", 0.5f, 0f); deco.Add("bulb", 0.8f, 0f);
            Expect("a tail fin adds speed (once)", FishStats.From(withTail).speed > plain.speed && FishStats.From(twoTails).speed == FishStats.From(withTail).speed);
            Expect("a burst fin gives a dash", FishStats.From(burst).dash > 0f && plain.dash == 0f);
            Expect("an ink sack gives ink", FishStats.From(ink).ink > 0f && plain.ink == 0f);
            var ds = FishStats.From(deco);
            Expect("decoration parts add nothing", ds.speed == plain.speed && ds.turn == plain.turn && ds.bite == 0f && ds.dash == 0f && ds.ink == 0f && ds.sight == 0f);
            Expect("every part has a name, a description and a cost", FishPartCatalog.All.All(p => !string.IsNullOrEmpty(p.name) && !string.IsNullOrEmpty(p.description) && p.cost > 0));

            // Build the body: the mesh is closed round the spine and every part ends up on the skin.
            UseCellMaterials();
            var go = new GameObject("fish probe");
            var body = go.AddComponent<FishBody>();
            foreach (BodyTexture skin in System.Enum.GetValues(typeof(BodyTexture)))
            {
                f.bodyTexture = skin;
                body.Build(f);
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                var b = mesh.bounds;
                Expect($"{skin} skin: the body runs head to tail along the spine", b.size.z > b.size.x * 1.5f && mesh.triangles.Length > 60 && Mathf.Abs(b.max.z - body.HeadZ) < 0.05f);
                int inward = 0;
                var v = mesh.vertices; var t = mesh.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    var a = v[t[i]]; var c = (a + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                    var nrm = Vector3.Cross(v[t[i + 1]] - a, v[t[i + 2]] - a);
                    if (nrm.sqrMagnitude < 1e-12f) continue;
                    var axis = new Vector3(0f, 0f, c.z);
                    if (c.z < body.HeadZ - 0.3f && c.z > body.TailZ + 0.3f && Vector3.Dot(nrm, c - axis) < 0f) inward++;
                }
                Expect($"{skin} skin: every face points outward", inward == 0);
            }
            foreach (var p in f.parts)
            {
                var model = body.PartModel(p.uid);
                var def = FishPartCatalog.Get(p.id);
                bool onSkin = model != null;
                if (onSkin && def.mount != FishPartDef.Mount.Tip && def.mount != FishPartDef.Mount.Tail)
                {
                    var pos = body.SurfacePoint(p.along, p.around, out _);
                    onSkin = (model.localPosition - pos).magnitude < 0.25f;
                }
                Expect($"part {p.id} is on the body", onSkin);
            }
            body.swim = 1f;
            body.Tick(0.3f);
            body.Animate(0.3f);
            var tail = body.PartModel(f.parts.Find(p => p.id == "tailfin").uid);
            float sway0 = tail.localPosition.x;
            body.Tick(0.25f);
            body.Animate(0.55f);
            Expect("swimming swings the tail from side to side", Mathf.Abs(tail.localPosition.x - sway0) > 0.02f);
            Object.DestroyImmediate(go);
            Debug.Log("[Spork] fish design check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// The save file the checks use (in Logs, never the player's own). clear: start with no save.
        static string TestSavePath(bool clear)
        {
            var path = Path.GetFullPath("Logs/test-save/" + Spork.Gameplay.SaveGame.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (clear) foreach (var f in new[] { path, path + ".bak", path + ".tmp" }) if (File.Exists(f)) File.Delete(f);
            return path;
        }

        /// Check: Save in the pause menu writes the game; Continue on the main menu then opens the stage it was saved in
        /// and carries on from there (cell stage and fish stage).
        [MenuItem("Spork/Check Saving")]
        public static void CheckSaving()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            Spork.Gameplay.SaveGame.pathOverride = TestSavePath(true);
            var startMethod = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

            // Continue on the menu: carries on from the save, in the stage it was saved in.
            string Continue()
            {
                ReleaseUiInput();
                EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
                var menu = Object.FindAnyObjectByType<Spork.Menu.MainMenu>();
                menu.Build();
                bool on = menu.continueGame.interactable;
                menu.ShowSoon(true);
                bool quiet = !menu.comingSoon.gameObject.activeSelf;
                int loads = Spork.Menu.MainMenu.Loads;
                menu.continueGame.onClick.Invoke();
                Expect("with a saved game, Continue can be pressed (no 'no saved game' note) and opens a stage", on && quiet && Spork.Menu.MainMenu.Loads == loads + 1);
                return Spork.Menu.MainMenu.LastLoad;
            }

            // ---- The cell stage ----
            {
                ReleaseUiInput();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var game = Object.FindAnyObjectByType<Spork.Gameplay.CellStageGame>();
                game.BuildWorld();
                var d = CellDesign.Starter();
                d.name = "Saved Sporkling";
                game.FinishNewGame(d);
                game.dna = 77;
                game.progress = 0.55f;
                game.zone = Spork.Gameplay.Zones.At(0.55f);
                game.unlocked.Add("spike");
                game.pause.Open();
                Expect("the pause menu has Resume, Save, Settings, Main Menu", game.pause.saveButton != null && game.pause.saveButton.GetComponentInChildren<UnityEngine.UI.Text>().text == "Save");
                game.pause.saveButton.onClick.Invoke();
                Expect("Save in the cell stage writes the game and says so", File.Exists(Spork.Gameplay.SaveGame.FilePath) && game.pause.savedText.text == "Game saved!");
                game.pause.Close();

                Expect("Continue opens the cell stage", Continue() == Spork.Menu.MainMenu.GameScene);
                ReleaseUiInput();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var again = Object.FindAnyObjectByType<Spork.Gameplay.CellStageGame>();
                typeof(Spork.Gameplay.CellStageGame).GetMethod("Start", startMethod).Invoke(again, null);
                Debug.Log($"[Spork] cell stage from the save: {again.design.name}, DNA {again.dna}, bar {again.progress:0.00}, zone {again.zone}, mode {again.mode}");
                Expect("it carries on with the same cell, DNA, bar, zone and unlocked parts, swimming", again.design.name == "Saved Sporkling" && again.dna == 77
                    && Mathf.Approximately(again.progress, 0.55f) && again.zone == Spork.Gameplay.Zones.At(0.55f) && again.unlocked.Contains("spike") && again.mode == Spork.Gameplay.CellStageGame.Mode.Swimming);
                again.pause.Close();
            }

            // ---- The fish stage ----
            {
                var game = OpenFishStage();
                var p = game.player;
                var d = FishDesign.Starter();
                d.name = "Saved Finling";
                game.CloseEditor(d, 140);
                game.CompleteObjective();
                game.objectives.foodEaten = 6;
                var spot = new Vector3(12f, -6f, 20f);
                p.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, 40f, 0f));
                p.health = 0.7f;
                game.pause.Open();
                game.pause.saveButton.onClick.Invoke();
                Expect("Save in the fish stage writes the game and says so", File.Exists(Spork.Gameplay.SaveGame.FilePath) && game.pause.savedText.text == "Game saved!");
                game.pause.Close();

                Expect("Continue opens the fish stage", Continue() == Spork.Gameplay.StageHandoff.FishScene);
                ReleaseUiInput();
                EditorSceneManager.OpenScene(FishScenePath, OpenSceneMode.Single);
                var again = Object.FindAnyObjectByType<Spork.FishStage.FishStageGame>();
                Random.InitState(5);
                typeof(Spork.FishStage.FishStageGame).GetMethod("Start", startMethod).Invoke(again, null);
                var at = again.player.transform.position;
                Debug.Log($"[Spork] fish stage from the save: {again.design.name}, DNA {again.dna}, objective {again.objectives.current} ({again.objectives.foodEaten}), home {again.hasHome}, at {at}, health {again.player.health:0.00}, mode {again.mode}");
                Expect("it carries on with the same fish, DNA, objective, home cave, place and health, swimming", again.design.name == "Saved Finling" && again.dna == 140
                    && again.objectives.current == Spork.FishStage.Goal.EatFood && again.objectives.foodEaten == 6 && again.hasHome && (at - spot).magnitude < 0.5f
                    && Mathf.Abs(Mathf.DeltaAngle(again.player.transform.eulerAngles.y, 40f)) < 1f && Mathf.Approximately(again.player.health, 0.7f)
                    && again.mode == Spork.FishStage.FishStageGame.Mode.Swimming && again.hud.brainLevel == 1);
                again.pause.Close();

                // Halfway through the newer objectives, and a save from before they existed (it had 3 for the shore).
                again.objectives.current = Spork.FishStage.Goal.Young;
                again.objectives.youngHome = 3;
                var data = Spork.Gameplay.SaveGame.Read();
                Spork.FishStage.FishStageGame Load(int goal, int young, int pearls)
                {
                    data.goal = goal; data.youngHome = young; data.pearls = pearls;
                    again.quests.Clear();
                    again.LoadSave(data);
                    return again;
                }
                Load((int)Spork.FishStage.Goal.Young, 3, 0);
                Expect("the young already home are home after a save, and only the lost ones are still to find", again.quests.young.Count == 4 && again.quests.young.Count(y => y.home) == 3 && again.hud.objectiveText.text.Contains("3 / 4"));
                Load((int)Spork.FishStage.Goal.Pearls, 4, 0b10110);
                Expect("pearls already found stay found", again.quests.pearls.Count == 8 && again.quests.pearls.Count(x => x.found) == 3 && again.hud.objectiveText.text.Contains("3 / 8") && again.hud.brainLevel == 4);
                Load((int)Spork.FishStage.Goal.Star, 4, 0);
                Expect("the fallen rock is there after a save", again.quests.star != null && again.quests.shard != null && again.quests.young.Count == 4);
                Load((int)Spork.FishStage.Goal.Shore, 4, 0);
                Expect("the shard brought home still lies in the cave after a save", again.quests.star == null && again.quests.shard != null && again.bay.InCave(again.quests.shard.position));
                Load(3, 0, 0);
                Expect("an older save, already on its way to the shore, carries on with the new objectives", again.objectives.current == Spork.FishStage.Goal.Young && again.quests.young.Count(y => !y.home) == 4 && again.hud.brainLevel == 3);
            }
            Debug.Log("[Spork] saving check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Runs just the fish stage's checks and pictures, in one go (CheckEverything runs these too).
        public static void CheckFish()
        {
            foreach (var check in new System.Action[] { BuildFishStage, CheckFishDesign, RenderFishStudio, CheckFishSwimming, CheckFishObjectives, CheckFishCreatures, CheckFishEditor, CheckSkipToFish, CheckFishMating, RenderFishStagePreviews, CheckSaving })
            {
                Debug.Log("[Spork] ===== " + check.Method.Name);
                ReleaseUiInput();
                try { check(); }
                catch (System.Exception e) { Debug.LogError("[Spork] " + check.Method.Name + " FAILED with an error: " + e); }
            }
        }

        /// Pictures of fish bodies in an empty studio (before the fish stage scene exists).
        [MenuItem("Spork/Render Fish Previews")]
        public static void RenderFishStudio()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            ReleaseUiInput();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            UseCellMaterials();
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.38f, 0.5f);
            RenderSettings.ambientLight = new Color(0.45f, 0.6f, 0.65f);
            var sun = Object.FindAnyObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var cell = CellDesign.Starter();
            cell.bodyColor = new Color(0.95f, 0.55f, 0.3f, 0.6f);
            cell.Add("jet", 120f).pairUid = 0;
            cell.Add("spike", 90f);
            cell.Add("toxin", -100f);
            cell.Add("spark", 170f);
            var designs = new List<(FishDesign d, string file)>
            {
                (FishDesign.FromCell(cell), "39a-fish-from-cell.png"),
                (FishDesign.Starter(), "39b-fish-starter.png"),
            };
            var eel = FishDesign.Starter(); eel.SetShape(FishShape.Eel); eel.bodyColor = new Color(0.4f, 0.75f, 0.35f); eel.bodyTexture = BodyTexture.Smooth;
            designs.Add((eel, "39c-fish-eel-smooth.png"));
            var round = FishDesign.Starter(); round.SetShape(FishShape.Round); round.bodyColor = new Color(0.85f, 0.75f, 0.3f); round.parts.RemoveAll(p => p.id == "snout"); round.Add("fangs", 1f, 0f); round.Add("backfin", 0.5f, 0f);
            designs.Add((round, "39d-fish-round-fangs.png"));
            var flat = FishDesign.Starter(); flat.SetShape(FishShape.Flat); flat.bodyColor = new Color(0.55f, 0.5f, 0.95f); flat.bodyTexture = BodyTexture.MorePolygon; flat.parts.RemoveAll(p => p.id == "snout"); flat.Add("lips", 1f, 0f); flat.Add("bulb", 0.85f, 0f); flat.AddPair("burstfin", 0.3f, 120f);
            designs.Add((flat, "39e-fish-flat-lips.png"));

            var go = new GameObject("fish");
            var body = go.AddComponent<FishBody>();
            foreach (var (d, file) in designs)
            {
                body.Build(d);
                body.swim = 0.6f;
                body.Tick(0.4f);
                body.Animate(1.3f);
                go.transform.rotation = Quaternion.Euler(0f, -60f, 0f);
                cam.transform.position = new Vector3(0f, 1.1f, -4.2f);
                cam.transform.LookAt(new Vector3(0f, 0f, 0f));
                Render(cam, Path.Combine(outDir, file));
            }
            Debug.Log("[Spork] Fish previews saved to " + outDir);
        }
    }
}

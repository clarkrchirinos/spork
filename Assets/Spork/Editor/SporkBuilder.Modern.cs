using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.ModernWarStage;
using Spork.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.EditorTools
{
    /// The modern war stage: building its scene, its checks and its pictures.
    public static partial class SporkBuilder
    {
        const string ModernScenePath = Root + "/Scenes/ModernWarStage.unity";

        /// Runs the checks of the modern war stage's sea and its pictures, in one go.
        public static void CheckModern() => RunChecks(new System.Action[] { CheckSeaWorld, CheckModernStage, CheckModernStart, CheckCityWork, CheckModernSaves, CheckPlainDesigns, CheckDesigns, CheckVehicles, CheckVehicleFights, CheckBoatDesigns, CheckSeaWays, CheckFerries, CheckSeaTowns, CheckLosing, CheckCivDeal, CheckCivsAlone, CheckCivs, CheckThreeWays, CheckNewCities, CheckAirDesigns, CheckFlying, CheckAirFights, CheckHouseDesigns, CheckHouseMaker, CheckModernOpening, CheckModernLessons, CheckModernGoals, CheckModernWholeForce, CheckModernWholePeace, CheckModernWholeReady, CheckLastCities, CheckCivStyles, CheckGreatShip, CheckShipyard, CheckShipyardPlaces, CheckModernEnding, CheckModernSounds, CheckModernSpeed, RenderModernPreviews, RenderCityPreviews, RenderVehiclePreviews, RenderBoatPreviews, RenderRivalPreviews, RenderAirPreviews, RenderHousePreviews, RenderGoalPreviews, RenderShipyard, RenderEnding });

        /// Makes the modern war stage's scene: a camera, the sun, and the stage itself (which builds everything else when it starts).
        [MenuItem("Spork/Build Modern War Stage")]
        public static void BuildModernStage()
        {
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + n + ".mat");
            if (M("LandGround") == null || M("CreatureSkin") == null) BuildCreatureStage();
            ReleaseUiInput();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1700f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.86f);
            light.intensity = 1.35f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.6f;
            light.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(Root + "/Settings/CellStagePost.asset");
            if (profile != null)
            {
                var vol = new GameObject("Post processing").AddComponent<UnityEngine.Rendering.Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }
            var game = new GameObject("Modern war stage").AddComponent<ModernWarGame>();
            game.partMaterial = M("CellPart");
            game.glowMaterial = M("Glow");
            game.skinMaterial = M("CreatureSkin");
            game.waterMaterial = M("LandWater");
            game.groundMaterial = M("LandGround");
            CreatureStageGame.Atmosphere(cam);
            EditorSceneManager.SaveScene(scene, ModernScenePath);
            UseBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built " + ModernScenePath);
        }

        /// Opens the modern war stage on its own. own: which island is yours. full: a city in all twenty places.
        static ModernWarGame OpenModernStage(int own = 1, bool full = true)
        {
            SaveGame.pathOverride = TestSavePath(true);
            ModernWarGame.full = full;
            Island.Use(own);
            StageHandoff.StoreModern(Spork.WarStage.WarStageGame.OnItsOwn(own), true);
            var g = StartStage<ModernWarGame>(ModernScenePath);
            ModernWarGame.full = false;
            return g;
        }

        /// Check: ten seas of seven islands. The land is as high as on a single island, yours is exactly as it was, no two islands
        /// touch, there is room for twenty cities, everything stands or drives where it should, and it all goes away again.
        [MenuItem("Spork/Check Sea World")]
        public static void CheckSeaWorld()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] sea world: " + (ok ? "ok    " : "WRONG ") + what); }
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + n + ".mat");
            Material part = M("CellPart"), water = M("LandWater"), ground = M("LandGround");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                int meshesAfterFirst = 0;
                for (int sea = 0; sea < 10; sea++)
                {
                    int own = sea == 0 ? 1 : 1000 + sea * 77731;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var plan = SeaPlan.For(own);
                    var same = SeaPlan.For(own);
                    var world = SeaWorld.Make(plan, part, water, ground);
                    double took = watch.Elapsed.TotalMilliseconds;
                    string name = $"sea {sea}: ";
                    Say(plan.maps.SequenceEqual(same.maps) && plan.at.SequenceEqual(same.at) && plan.kinds.SequenceEqual(same.kinds), name + "the same sea every time");
                    Say(plan.maps.Distinct().Count() == 7 && plan.maps[0] == own && plan.at[0] == Vector3.zero, name + "seven different islands, yours in the middle");
                    float near = plan.at.Skip(1).Min(p => p.magnitude), far = plan.at.Skip(1).Max(p => p.magnitude), gap = 9999f, wide = 0f;
                    var isles = world.islands;
                    // (Between the coasts, wherever they are nearest to each other; and from each of the others to the one it is nearest to.)
                    for (int i = 0; i < 7; i++)
                    {
                        float mine_ = 9999f;
                        for (int k = 0; k < 7; k++) if (k != i) foreach (var p in isles[i].coast) foreach (var q in isles[k].coast) mine_ = Mathf.Min(mine_, (p - q).sqrMagnitude);
                        gap = Mathf.Min(gap, Mathf.Sqrt(mine_)); wide = Mathf.Max(wide, Mathf.Sqrt(mine_));
                    }
                    Say(far <= SeaPlan.Farthest && gap > 45f && wide < 130f, $"{name}{near:0} to {far:0} m from yours; from each island {gap:0} to {wide:0} m of water to the next, built in {took:0} ms");
                    Say(plan.outlines.Skip(1).Distinct().Count() == 6, name + "six different outlines");
                    bool whole = true;
                    for (int i = 1; i < 7; i++) { plan.Use(i); if (!SeaPlan.Whole()) { whole = false; Debug.Log($"[Spork] sea world: outline {plan.outlines[i]}, land {plan.kinds[i]} is not whole"); } Island.Give(plan.maps[i], LandKind.Usual, Color.white); }
                    Say(whole, name + "every island has its lake, woods, beach and hills");
                    Island.Use(own);
                    Say(Island.Land.coast == null && isles.All(c => c.coast.All(p => Mathf.Abs(p.x - c.at.x) < Island.Extent - 5f && Mathf.Abs(p.z - c.at.z) < Island.Extent - 5f)), name + "yours has the usual outline, and all fit in their pictures");

                    // The heights: at the corners of the ground's grid as the single island's, and between them on its triangles.
                    float corner = 0f, between = 0f, sum = 0f;
                    int points = 0;
                    var dice = new System.Random(sea);
                    for (int i = 0; i < 7; i++)
                    {
                        plan.Use(i);
                        var c = isles[i];
                        for (int k = 0; k < 4000; k++)
                        {
                            int a = dice.Next(Island.BakeSide), b = dice.Next(Island.BakeSide);
                            float x = -Island.Extent + a * Island.Step, z = -Island.Extent + b * Island.Step;
                            corner = Mathf.Max(corner, Mathf.Abs(c.Height(c.at.x + x, c.at.z + z) - Island.Height(x, z)));
                            x = (float)(dice.NextDouble() * 2 - 1) * Island.CoastRadius; z = (float)(dice.NextDouble() * 2 - 1) * Island.CoastRadius;
                            // (Past half way to the next island it is the next one's sea.)
                            if (world.At(c.at.x + x, c.at.z + z) != c) continue;
                            float off = Mathf.Abs(world.Height(c.at.x + x, c.at.z + z) - Island.Height(x, z));
                            between = Mathf.Max(between, off); sum += off; points++;
                        }
                        if (i > 0) Island.Give(plan.maps[i], LandKind.Usual, Color.white);
                    }
                    Say(corner < 0.02f && sum / points < 0.12f, $"{name}as high as on a single island (corners {corner:0.0000} m off, between them {sum / points:0.000} on average, {between:0.0} at most)");
                    var meshHit = isles[2].root.GetComponentsInChildren<MeshFilter>().First(f => f.sharedMesh.name == "ground");
                    var corners = meshHit.sharedMesh.vertices;
                    var three = meshHit.sharedMesh.triangles;
                    float drawn = 0f;
                    for (int k = 0; k < 3000; k++)
                    {
                        int t = dice.Next(three.Length / 3) * 3;
                        float u = (float)dice.NextDouble(), v = (float)dice.NextDouble() * (1f - u);
                        var p = isles[2].at + corners[three[t]] * (1f - u - v) + corners[three[t + 1]] * u + corners[three[t + 2]] * v;
                        drawn = Mathf.Max(drawn, Mathf.Abs(p.y - world.Height(p.x, p.z)));
                    }
                    Say(drawn < 0.03f, $"{name}what is asked is what is drawn ({drawn:0.000} m off at most)");

                    // Your own island, made on its own as in the stages before.
                    Island.Use(own);
                    var before = new HashSet<Mesh>(Resources.FindObjectsOfTypeAll<Mesh>());
                    var alone = new GameObject("alone").AddComponent<Island>();
                    alone.Build(part, water, ground);
                    var mine = isles[0];
                    Say(alone.BakedHeight.SequenceEqual(mine.high) && alone.BakedColour.SequenceEqual(mine.colour) && alone.obstacles.Count == mine.obstacles.Count
                        && alone.obstacles.Zip(mine.obstacles, (a, b) => a.at == b.at && a.radius == b.radius && a.top == b.top).All(b => b) && alone.crowns.Count == mine.crowns.Count,
                        $"{name}your island is exactly as it was ({mine.obstacles.Count} trees and rocks)");
                    Object.DestroyImmediate(alone.gameObject);
                    foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) if (!before.Contains(m) && !AssetDatabase.Contains(m)) Object.DestroyImmediate(m);

                    // The places for cities.
                    var sites = isles.SelectMany((c, i) => c.sites.Select(s => (c, i, s))).ToList();
                    bool dry = true, clear = true;
                    float steep = 0f, apart = 999f;
                    foreach (var (c, i, s) in sites)
                    {
                        float low = 999f, high = -999f;
                        for (int k = 0; k < 24; k++) { float a = k * Mathf.PI / 12f; for (float r = 0f; r < 28f; r += 6f) { float x = s.x + Mathf.Cos(a) * r, z = s.z + Mathf.Sin(a) * r, h = c.Height(x, z); low = Mathf.Min(low, h); high = Mathf.Max(high, h); dry &= c.Depth(x, z) < 0f; } }
                        steep = Mathf.Max(steep, high - low);
                        if (i > 0) clear &= !c.obstacles.Any(o => (o.at - new Vector2(s.x, s.z)).magnitude < 26f);
                        foreach (var (c2, _, s2) in sites) if (c2 == c && s2 != s) apart = Mathf.Min(apart, (s2 - s).magnitude);
                    }
                    Say(sites.Count == 19 && dry && clear && apart >= 85f, $"{name}{sites.Count} places for cities, and yours: dry, cleared, {apart:0} m apart or more, at most {steep:0.0} m of slope across");

                    // What stands and goes about.
                    var all = PretendWorld.Fill(world, Color.red, true);
                    Say(all.cities.Count == PretendWorld.MostCities && all.cities.All(c => !c.empty) && all.vehicles.Count == PretendWorld.MostVehicles, $"{name}{all.cities.Count} cities and {all.vehicles.Count} vehicles");
                    Say(Enumerable.Range(1, 12).All(k => all.cities.Any(c => c.owner == k)) && all.peoples.Distinct().Count() == 13, name + "twelve different others");
                    int bad = 0;
                    string first = "";
                    for (int k = 0; k < 40; k++)
                    {
                        all.Step(4f, null, 100f);
                        foreach (var v in all.vehicles)
                        {
                            var p = v.body.position;
                            float deep = world.Depth(p.x, p.z);
                            bool right = v.way == PretendWorld.Way.Land ? deep < 0.3f && Mathf.Abs(p.y - world.Height(p.x, p.z)) < 0.8f : v.way == PretendWorld.Way.Sea ? deep > 1f : p.y > world.Top(p.x, p.z) + 5f;
                            if (!right && bad++ == 0) first = $"{v.way} at {p - world.Nearest(p).at}, depth {deep:0.0}, ground {world.Height(p.x, p.z):0.0}";
                        }
                    }
                    Say(bad == 0, $"{name}carts on land, boats in water, balloons in the air ({bad} of {40 * all.vehicles.Count} wrong {first})");
                    all.Clear();
                    Object.DestroyImmediate(all.gameObject);

                    world.Clear();
                    Object.DestroyImmediate(world.gameObject);
                    int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                    if (sea == 0) meshesAfterFirst = meshes;
                    else Say(meshes <= meshesAfterFirst + 12, $"{name}nothing is left over ({meshes} shapes, {meshesAfterFirst} after the first)");
                }
            }
            finally { Island.Room.Clear(); Island.Use(0); }
            Debug.Log("[Spork] sea world check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the stage itself. It opens, the camera goes near and far and stays in the sea, the map shows and goes everywhere,
        /// the test word works, and nothing is saved.
        [MenuItem("Spork/Check Modern Stage")]
        public static void CheckModernStage()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] modern stage: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                Say(EditorBuildSettings.scenes.Any(s => s.path == ModernScenePath && s.enabled), "the scene is in the game");
                var g = OpenModernStage(1, false);
                Say(g.world.islands.Count == 7 && g.pretend.cities.Count(c => !c.empty) == 13 && g.pretend.cities.Count(c => c.empty) == 7, "seven islands, thirteen cities, seven free places");
                float haze = RenderSettings.fogStartDistance;
                for (int i = 0; i < 60; i++) { g.view.Zoom(-1f); g.Step(0.05f); }
                for (int i = 0; i < 60; i++) g.Step(0.05f);
                Say(g.view.distance > SeaCamera.MaxDistance * 0.98f && RenderSettings.fogStartDistance > haze, $"the wheel goes out to {g.view.distance:0} m");
                int inView = 0;
                foreach (var isle in g.world.islands) if (isle.coast.All(q => { var p = g.cam.WorldToViewportPoint(q); return p.z > 0f && p.x > 0.02f && p.x < 0.98f && p.y > 0.02f && p.y < 0.98f; })) inView++;
                Say(inView == 7, $"from there all islands are to be seen ({inView})");
                Say(g.world.islands.All(i => i.coast.All(q => { var p = SeaMap.Spot(q); return Mathf.Abs(p.x) < 530f && Mathf.Abs(p.y) < 375f; })), "and all fit on the map");
                Say(g.world.islands.All(i => i.blocks.All(b => !b.close || b.far == null)), "and all are drawn simply");
                g.view.Pan(Vector2.one, 100f); g.view.Snap();
                Say(new Vector2(g.view.focus.x, g.view.focus.z).magnitude <= SeaWorld.Reach + 1f, "the view stays in this sea");
                g.HomeKey();
                for (int i = 0; i < 120; i++) g.Step(0.05f);
                Say((g.view.focus - g.Home).magnitude < 3f && Mathf.Abs(g.view.distance - SeaCamera.CityDistance) < 1f, "H goes home");
                Say(g.world.islands[0].blocks.Any(b => b.close) && g.world.islands.SelectMany(i => i.blocks).All(b => !b.close || b.bounds.SqrDistance(g.cam.transform.position) < 260f * 260f), "only the land near you is drawn with all its leaves");
                Say(g.world.Under(g.cam.ViewportPointToRay(new Vector3(0.5f, 0.5f)), out var hit) && (hit - g.view.focus).magnitude < 3f, "the pointer finds the ground");
                var c = g.pretend.cities.Last(k => !k.empty);
                g.map.Open();
                Say(g.map.IsOpen, "M opens the map");
                g.map.Go(SeaMap.Spot(c.at));
                g.view.Snap();
                Say(!g.map.IsOpen && (g.view.focus - c.at).magnitude < 3f, "a click on a sign goes to the city of the " + c.name);
                g.map.Open(); g.Escape();
                Say(!g.map.IsOpen && !g.Paused, "Esc closes the map");
                g.Escape();
                Say(g.Paused && !g.pause.saveButton.interactable, "Esc opens the menu, and there is nothing to save");
                g.pause.Escape();
                Say(!File.Exists(SaveGame.pathOverride), "nothing is saved");

                // The test word, in the tribe and the war stage.
                foreach (string stage in new[] { "tribe", "war" })
                {
                    StageHandoff.TakeModern();
                    MainMenu.LastLoad = null;
                    if (stage == "tribe") { var t = OpenTribeStage(); foreach (char k in ModernWarGame.Code) t.TypeForCheck(k); }
                    else { var w = OpenOutside(); foreach (char k in ModernWarGame.Code) w.TypeForCheck(k); }
                    string to = MainMenu.LastLoad;
                    var (d, trial) = StageHandoff.TakeModern();
                    Say(to == StageHandoff.ModernScene && d != null && trial && d.war.version > 0, $"typing \"{ModernWarGame.Code}\" in the {stage} stage opens it");
                }
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log("[Spork] modern stage check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: how long it takes to load, and how long a frame takes, near and far, with everything there can ever be: twenty
        /// cities and 120 vehicles, and ten real ones of yours and six of theirs.
        [MenuItem("Spork/Check Modern Speed")]
        public static void CheckModernSpeed()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] modern speed: " + (ok ? "ok    " : "WRONG ") + what); }
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            rt.Create();
            var tiny = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var g = OpenModernStage();
                double load = watch.Elapsed.TotalMilliseconds;
                var land = g.fleet.ways.On(g.world.Yours);
                for (int i = 0; i < 16; i++)
                {
                    var spot = land.Snap(g.city.at + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * (12f + i % 3 * 9f), 0);
                    var v = g.fleet.Add(i < 10 ? g.data.modern.book[i % 3] : Design.Surprise(new System.Random(i), p => true, Color.red, true), spot, i * 40f, i < 10 ? 0 : 1);
                    // (They drive and shoot all the while.)
                    v.most = v.strength = 1e6f;
                    v.Send(Vehicle.Order.Go, land.Snap(g.city.at - (spot - g.city.at) * 1.5f, 0));
                }
                // Six aircraft over them, and every other building somebody's own design.
                for (int i = 0; i < Fleet.MostAir; i++)
                {
                    var v = g.fleet.Add(g.data.modern.aircraft[i % 3], g.city.at + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 25f, 0f, 0);
                    v.most = v.strength = 1e6f;
                }
                int k_ = 0;
                foreach (var b in g.city.buildings.ToList()) if (HouseDesign.Can(b.kind) && k_++ % 2 == 0) g.city.Again(b, HouseDesign.Surprise(b.kind, new System.Random(k_), p => true, g.Colour), 1f);
                Say(load < 6000, $"loads in {load:0} ms (at most 6000)");
                foreach (var (name, at, far) in ModernSpots(g))
                {
                    g.LookAt(at, far);
                    var steps = new List<double>();
                    for (int i = 0; i < 90; i++) { watch.Restart(); g.Step(1f / 60f); steps.Add(watch.Elapsed.TotalMilliseconds); }
                    steps.Sort();
                    double draw = DrawTime(g.cam, rt, tiny), all = draw + steps[45];
                    var planes = GeometryUtility.CalculateFrustumPlanes(g.cam);
                    var seen = Object.FindObjectsByType<MeshFilter>().Where(f => f.sharedMesh != null && f.TryGetComponent<MeshRenderer>(out var r) && r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)).ToList();
                    long tris = seen.Sum(f => { long n = 0; for (int k = 0; k < f.sharedMesh.subMeshCount; k++) n += f.sharedMesh.GetIndexCount(k) / 3; return n; });
                    Say(all < 14, $"{name}: {all:0.0} ms a frame at 1920x1080 (at most 14): {draw:0.0} to draw, {steps[45]:0.00} to work out; {seen.Count} things, {tris / 1000} k triangles in view");
                }
            }
            finally { Object.DestroyImmediate(rt); Object.DestroyImmediate(tiny); SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log("[Spork] modern speed check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// The places the speed is measured at and pictures are taken of.
        static (string name, Vector3 at, float far)[] ModernSpots(ModernWarGame g)
        {
            var other = g.pretend.cities.First(c => c.isle == 2);
            return new[]
            {
                ("near", g.Home, 32f), ("city", other.at, SeaCamera.CityDistance), ("low", g.Home, 140f), ("island", other.at, 330f), ("between", (g.Home + other.at) * 0.5f, 700f), ("far", Vector3.zero, SeaCamera.MaxDistance),
            };
        }

        /// Pictures: near, middle and far, by day and by night, and the map.
        [MenuItem("Spork/Render Modern Previews")]
        public static void RenderModernPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                UiKit.CaptureWith(g.hud.canvas, g.cam);
                void Take(string name, Vector3 at, float far, float yaw = 0f, int warm = 6)
                {
                    g.LookAt(at, far, yaw);
                    for (int i = 0; i < 30; i++) g.Step(0.02f);
                    UiKit.CaptureWith(g.hud.canvas, g.cam);
                    // (The edges get smooth over a few frames.)
                    for (int i = 0; i < warm; i++) Render(g.cam, Path.Combine(outDir, "modern-" + name + ".png"));
                }
                foreach (var (name, at, far) in ModernSpots(g)) Take(name, at, far);
                Take("harbour", g.pretend.vehicles.First(v => v.way == PretendWorld.Way.Sea).body.position, 45f, 40f);
                UiKit.CaptureWith(g.map.canvas, g.cam);
                g.map.Open();
                for (int i = 0; i < 4; i++) Render(g.cam, Path.Combine(outDir, "modern-map.png"));
                g.map.Close();
                g.day.time = 0.75f;
                foreach (var (name, at, far) in ModernSpots(g)) if (name is "city" or "far") Take(name + "-night", at, far);
                Debug.Log("[Spork] modern pictures done");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
        }
    }
}

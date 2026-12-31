using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The tribe stage's scene, and the checks of its first piece: the view from above, orders and finding the way.
    public static partial class SporkBuilder
    {
        const string TribeScenePath = Root + "/Scenes/TribeStage.unity";

        /// Builds the tribe stage's scene: a camera, the sun, post-processing and the stage's runner (which builds the rest in
        /// code when it starts). Fifth in the build, after the creature stage.
        [MenuItem("Spork/Build Tribe Stage")]
        public static void BuildTribeStage()
        {
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + n + ".mat");
            if (M("LandGround") == null || M("CreatureSkin") == null) BuildCreatureStage();
            ReleaseUiInput();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 460f;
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
            var game = new GameObject("Tribe stage").AddComponent<TribeStageGame>();
            game.partMaterial = M("CellPart");
            game.glowMaterial = M("Glow");
            game.skinMaterial = M("CreatureSkin");
            game.waterMaterial = M("LandWater");
            game.groundMaterial = M("LandGround");
            CreatureStageGame.Atmosphere(cam);
            EditorSceneManager.SaveScene(scene, TribeScenePath);
            UseBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built " + TribeScenePath);
        }

        static TribeStageGame OpenTribeStage(int map = 0, CreatureDesign creature = null)
        {
            ReleaseUiInput();
            if (!File.Exists(TribeScenePath)) BuildTribeStage();
            EditorSceneManager.OpenScene(TribeScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<TribeStageGame>();
            Random.InitState(5);
            creature ??= CreatureDesign.Starter();
            game.BuildWorld(map, creature);
            game.Begin(creature);
            return game;
        }

        static float Length(Vector3 from, List<Vector3> way)
        {
            float sum = 0f;
            foreach (var p in way) { sum += new Vector2(p.x - from.x, p.z - from.z).magnitude; from = p; }
            return sum;
        }

        /// Walks along a way in small steps on the real ground, and says what is wrong with it (null if nothing is).
        static string Trouble(Island island, WayFinder finder, Vector3 from, List<Vector3> way)
        {
            const float step = 0.5f;
            foreach (var to in way)
            {
                if (finder.CrossesWall(from, to)) return "goes through a wall";
                var d = new Vector3(to.x - from.x, 0f, to.z - from.z);
                int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / step));
                var heights = new List<float>();
                for (int i = 0; i <= n; i++)
                {
                    var p = from + d * (i / (float)n);
                    p.y = finder.GroundY(p.x, p.z);
                    heights.Add(p.y);
                    bool bridge = finder.OnBridge(p.x, p.z, out _);
                    if (!bridge && Island.Depth(p.x, p.z) > Island.WadeDepth + 0.1f) return "goes through deep water at " + p;
                    // (The first bit doesn't count: it may be standing against a trunk.)
                    if (!bridge && (p - from).magnitude > 1.5f && island.InObstacle(p, 0.1f, out var o)) return "goes through a " + (o.tree ? "tree" : "rock") + " at " + p;
                    // As steep as a creature can climb, measured over a metre and a half like the finder does.
                    if (i >= 3 && p.y - heights[i - 3] > Island.MaxClimb * d.magnitude / n * 3f + 0.1f) return "goes up a cliff at " + p;
                }
                from = to;
            }
            return null;
        }

        /// Check: on 20 islands there is a way from home to four landing spots far apart, and back; no way goes through deep
        /// water, up a cliff, or through a trunk, a rock or a wall; walls are gone round or through the gate; a bridge gives a
        /// shorter way; finding one is quick.
        [MenuItem("Spork/Check Way Finder")]
        public static void CheckWayFinder()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenTribeStage();
            var island = game.island;
            var maps = new List<int> { 0 };
            for (int i = 1; maps.Count < 20 && i < 400; i++) { Island.Use(i * 7717); if (Island.Whole(out _)) maps.Add(i * 7717); }
            var way = new List<Vector3>();
            var watch = new System.Diagnostics.Stopwatch();
            var times = new List<double>();
            bool Find(WayFinder f, Vector3 a, Vector3 b)
            {
                watch.Restart();
                bool ok = f.Find(a, b, way);
                times.Add(watch.Elapsed.TotalMilliseconds);
                return ok;
            }
            bool allLand = true, allGo = true, allRight = true;
            int hilltops = 0, tried = 0, found = 0;
            float nearest = float.MaxValue;
            double slowestMake = 0;
            foreach (int map in maps)
            {
                Island.Use(map);
                island.Build(game.partMaterial, game.waterMaterial, game.groundMaterial);
                var home = new Vector3(Island.NestSpot.x, Island.Height(Island.NestSpot.x, Island.NestSpot.y), Island.NestSpot.y);
                watch.Restart();
                var f = new WayFinder(island, home);
                slowestMake = System.Math.Max(slowestMake, watch.Elapsed.TotalMilliseconds);
                var land = f.Landings(4);
                float gap = float.MaxValue;
                for (int i = 0; i < land.Count; i++)
                {
                    gap = Mathf.Min(gap, (land[i] - home).magnitude);
                    for (int j = 0; j < i; j++) gap = Mathf.Min(gap, (land[i] - land[j]).magnitude);
                }
                nearest = Mathf.Min(nearest, gap);
                bool goodLand = land.Count == 4 && gap >= 90f && land.All(p => p.y < 3f && Island.Out(p.x, p.z) > 0.8f);
                if (!goodLand) Debug.Log($"[Spork] island {map}: landing spots {gap:0} m apart: {string.Join(" ", land)}");
                allLand &= goodLand;
                var pairs = land.SelectMany(p => new[] { (home, p), (p, home) }).ToList();
                foreach (var (a, b) in pairs)
                {
                    bool ok = Find(f, a, b) && (way.Last() - b).magnitude < 3f;
                    allGo &= ok;
                    if (!ok) { Debug.Log($"[Spork] island {map}: no way from {a} to {b}"); continue; }
                    var t = Trouble(island, f, a, way);
                    if (t != null) { allRight = false; Debug.Log($"[Spork] island {map}: the way from {a} to {b} {t}"); }
                }
                // Any two places on land that can be walked to.
                var rnd = new System.Random(map + 1);
                Vector3 Place()
                {
                    while (true)
                    {
                        var p = new Vector3((float)rnd.NextDouble() * 2f - 1f, 0f, (float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius;
                        if (f.Snap(p, 4f, out p)) return p;
                    }
                }
                for (int i = 0; i < 15; i++)
                {
                    var a = Place();
                    var b = Place();
                    tried++;
                    if (!Find(f, a, b)) { Debug.Log($"[Spork] island {map}: no way from {a} to {b}"); continue; }
                    found++;
                    var t = Trouble(island, f, a, way);
                    if (t != null) { allRight = false; Debug.Log($"[Spork] island {map}: the way from {a} to {b} {t}"); }
                }
                if (Find(f, home, Island.HighestPoint) || f.Snap(Island.HighestPoint, 8f, out _)) hilltops++;
            }
            Debug.Log($"[Spork] {maps.Count} islands; landing spots at least {nearest:0} m apart; the hilltop can be reached on {hilltops}; looking at an island takes {slowestMake:0} ms at most; a way {times.Average():0.00} ms on average, {times.Max():0.00} ms at most");
            Expect("there are 20 islands to try", maps.Count == 20);
            Expect("each has four landing spots on the beach, at least 90 m from home and from each other", allLand);
            Expect("there is a way from home to every one, and back", allGo);
            Expect("and between any two places a member can be sent to", found == tried);
            Expect("no way goes through deep water, up a cliff, or through a tree or a rock", allRight);
            Expect("finding a way is quick (6 ms at most on average over the slowest ten)", times.OrderByDescending(t => t).Take(10).Average() < 6.0);

            // Walls and a bridge, on the first island.
            Island.Use(0);
            island.Build(game.partMaterial, game.waterMaterial, game.groundMaterial);
            var nest = new Vector3(Island.NestSpot.x, Island.Height(Island.NestSpot.x, Island.NestSpot.y), Island.NestSpot.y);
            var finder = new WayFinder(island, nest);
            Expect("out at sea and in the middle of the lake there is no way to go", !finder.Find(nest, new Vector3(0f, 0f, -262f), way) && !finder.Find(nest, new Vector3(Island.LakeSpot.x, 0f, Island.LakeSpot.y), way));
            // A square wall round the village, with a gate in the north side.
            Vector3 C(float x, float z) => nest + new Vector3(x, 0f, z);
            const float s = 12f, gate = 3f;
            void Wall(Vector3 a, Vector3 b) => finder.walls.Add(new WayFinder.Strip { a = a, b = b, width = 0.8f });
            finder.Snap(C(30f, 0f), 6f, out var outside);
            finder.Find(nest, outside, way);
            float open = Length(nest, way);
            Wall(C(-s, -s), C(s, -s)); Wall(C(s, -s), C(s, s)); Wall(C(-s, -s), C(-s, s)); Wall(C(-s, s), C(-gate, s)); Wall(C(gate, s), C(s, s));
            finder.Changed(nest, s * 1.5f);
            bool through = finder.Find(nest, outside, way);
            Expect($"a wall is gone round by the gate ({open:0} m before, {Length(nest, way):0} m now)", through && Trouble(island, finder, nest, way) == null && Length(nest, way) > open + 5f);
            Wall(C(-gate, s), C(gate, s));
            finder.Changed(nest, s * 1.5f);
            Expect("with the gate shut there is no way out", !finder.Find(nest, outside, way));
            finder.walls.Clear();
            finder.Changed(nest, s * 1.5f);
            Expect("and with the walls broken it's as before", finder.Find(nest, outside, way) && Mathf.Abs(Length(nest, way) - open) < 0.5f);
            // A bridge right across the lake, from shore to shore.
            var lake = new Vector3(Island.LakeSpot.x, 0f, Island.LakeSpot.y);
            Vector3 Shore(Vector3 dir)
            {
                for (float r = 10f; r < 60f; r += 0.5f)
                {
                    var p = lake + dir * r;
                    if (Island.Depth(p.x, p.z) < -0.15f) return new Vector3(p.x, Island.Height(p.x, p.z), p.z);
                }
                return lake;
            }
            var west = Shore(Vector3.left);
            var east = Shore(Vector3.right);
            finder.Snap(west + Vector3.left * 3f, 8f, out var from);
            finder.Snap(east + Vector3.right * 3f, 8f, out var to);
            bool round = finder.Find(from, to, way);
            float before = Length(from, way);
            finder.bridges.Add(new WayFinder.Strip { a = west, b = east, width = 4f });
            finder.Changed(lake, 50f);
            bool over = finder.Find(from, to, way);
            Expect($"a bridge over the lake gives a shorter way ({before:0} m round, {Length(from, way):0} m over it)", round && over && Trouble(island, finder, from, way) == null && Length(from, way) < before * 0.85f);
            finder.bridges.Clear();
            finder.Changed(lake, 50f);
            Expect("without the bridge it's round the lake again", finder.Find(from, to, way) && Mathf.Abs(Length(from, way) - before) < 0.5f);
            Debug.Log("[Spork] way finder check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the view moves, turns, zooms and stays over the island; a click, a box and a double click pick the right
        /// members; a member that is sent gets there and goes back to its job, even right across the island; the chief stays;
        /// F and Esc do what they should.
        [MenuItem("Spork/Check Tribe Orders")]
        public static void CheckTribeOrders()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenTribeStage();
            var scenes = EditorBuildSettings.scenes;
            Expect("the tribe stage is in the build, right after the creature stage", scenes.Length == 8 && scenes[5].path == WarScenePath && scenes[6].path == ModernScenePath && scenes[7].path == SpaceScenePath && scenes[3].path == CreatureScenePath && scenes[4].path == TribeScenePath && scenes[4].enabled);
            var view = game.view;
            var orders = game.orders;
            var cam = view.Cam;
            const float dt = 1f / 30f;
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            Vector2 On(Member m) => cam.WorldToScreenPoint(m.Middle);

            Expect("the tribe starts with five by a fire on the home beach: the chief and four with jobs", game.home.members.Count == 5 && game.home.members.Count(m => m.chief) == 1 && game.home.Chief.job == Job.None
                && game.home.members.All(m => m.chief || m.job != Job.None) && (game.home.at - new Vector3(Island.NestSpot.x, game.home.at.y, Island.NestSpot.y)).magnitude < 0.1f);
            Expect("the chief is bigger and wears a headdress", game.home.members.All(m => m.chief || m.size < game.home.Chief.size) && game.home.Chief.GetComponentsInChildren<Transform>().Any(t => t.name == "headdress"));

            // The view.
            var was = view.focus;
            for (int i = 0; i < 30; i++) { view.Pan(Vector2.up, dt); game.Step(dt); }
            Run(1f);
            Expect("moving the view forward moves it that way over the ground", view.focus.z > was.z + 10f && Mathf.Abs(view.focus.x - was.x) < 1f && Mathf.Abs(view.focus.y - Island.Height(view.focus.x, view.focus.z)) < 0.5f);
            view.Turn(90f);
            Run(1f);
            was = view.focus;
            for (int i = 0; i < 15; i++) { view.Pan(Vector2.up, dt); game.Step(dt); }
            Run(1f);
            Expect("turned round a quarter, forward is another way", Mathf.Abs(Mathf.DeltaAngle(cam.transform.eulerAngles.y, 90f)) < 1f && view.focus.x > was.x + 5f && Mathf.Abs(view.focus.z - was.z) < 1f);
            bool stays = true, above = true;
            foreach (var way in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left, new Vector2(0.7f, 0.7f) })
                for (int i = 0; i < 400; i++)
                {
                    view.Pan(way, dt);
                    view.Step(dt);
                    stays &= Island.Out(view.focus.x, view.focus.z) < 1.02f;
                    var c = cam.transform.position;
                    above &= c.y > Island.Height(c.x, c.z) + 2f && c.y > 1f;
                }
            Expect("the view never leaves the island, and never goes into the ground", stays && above);
            for (int i = 0; i < 60; i++) view.Zoom(1f);
            view.LookAt(game.home.at);
            Run(2f);
            float low = (cam.transform.position - view.focus).magnitude, lowPitch = cam.transform.eulerAngles.x;
            for (int i = 0; i < 60; i++) view.Zoom(-1f);
            Run(2f);
            float highUp = (cam.transform.position - view.focus).magnitude, highPitch = cam.transform.eulerAngles.x;
            Expect($"the wheel zooms from close by ({low:0} m) to far above ({highUp:0} m), looking more steeply down", low < 9f && highUp > 100f && highPitch > lowPitch + 20f);
            var screen = new Vector2(1600f, 900f);
            Expect("the pointer at an edge moves the view that way, but not from the middle or outside", TribeStageGame.EdgeWay(new Vector2(2f, 400f), screen) == Vector2.left && TribeStageGame.EdgeWay(new Vector2(1598f, 898f), screen) == Vector2.one
                && TribeStageGame.EdgeWay(new Vector2(800f, 400f), screen) == Vector2.zero && TribeStageGame.EdgeWay(new Vector2(-50f, 400f), screen) == Vector2.zero);
            view.LookAt(new Vector3(60f, 0f, 60f));
            Run(1f);
            game.HomeKey();
            Run(2f);
            Expect("F flies back to the village", (view.focus - game.home.at).magnitude < 1f);
            game.home.Chief.transform.position = OnGround(game.home.at + new Vector3(14f, 0f, 14f));
            game.home.Chief.Order(game.home.Chief.Position);
            game.HomeKey();
            Run(2f);
            Expect("F again to the chief", (view.focus - game.home.Chief.Position).magnitude < 1.5f);
            Run(6f);
            game.HomeKey();
            Expect("and later to the village again", (view.wantFocus - game.home.at).magnitude < 1f);

            // Picking: everyone stands still in a row for this.
            void Line()
            {
                for (int i = 0; i < game.home.members.Count; i++)
                {
                    var m = game.home.members[i];
                    m.transform.position = OnGround(game.home.at + new Vector3(i * 4f - 8f, 0f, 6f));
                }
                view.LookAt(game.home.at + Vector3.forward * 3f, 30f);
                view.wantYaw = 0f;
                view.Snap();
                orders.Step(1f);
            }
            Line();
            bool each = true;
            foreach (var m in game.home.members) { orders.Click(On(m)); each &= orders.picked.Count == 1 && orders.picked[0] == m; orders.Step(1f); }
            Expect("a click picks just the one that is clicked", each);
            orders.Step(0f);
            game.hud.Step(0f, orders, cam);
            Expect("a ring lies at its feet, a dot over its head, and the screen says who it is", orders.GetComponentsInChildren<MeshRenderer>().Count(r => r.name == "ring") == 1 && game.hud.DotsShowing == 1 && game.hud.pickedText.text == "1 guard");
            orders.Click(On(game.home.members[0]) + new Vector2(0f, cam.pixelHeight * 0.3f));
            Expect("a click on the ground sends it there, and it stays picked", orders.picked.Count == 1 && orders.picked[0].state == Member.State.Ordered);
            foreach (var m in game.home.members) m.Order(m.Position);
            var here = new Vector2(400f, 300f);
            orders.ReadRight(true, true, here);
            orders.ReadRight(false, true, here + new Vector2(60f, 0f));
            orders.ReadRight(false, false, here + new Vector2(60f, 0f));
            Expect("dragging with the right button only turns the view", orders.picked.Count == 1);
            orders.ReadRight(true, true, here);
            orders.ReadRight(false, false, here + Vector2.one);
            Expect("a short right click lets go", orders.picked.Count == 0);
            orders.Click(On(game.home.members[0]) + new Vector2(0f, cam.pixelHeight * 0.3f));
            Expect("with nobody picked a click on the ground does nothing", orders.picked.Count == 0 && game.home.members.All(m => (m.goal - m.Position).magnitude < 0.6f));
            var gatherers = game.home.members.Where(m => m.job == Job.Gatherer).ToList();
            orders.Step(1f);
            orders.Click(On(gatherers[0]));
            orders.Step(0.1f);
            orders.Click(On(gatherers[0]));
            Expect("a double click picks everyone with that job in view", orders.picked.Count == 2 && orders.picked.All(m => m.job == Job.Gatherer));
            orders.Step(1f);
            gatherers[1].transform.position = OnGround(new Vector3(80f, 0f, 80f));
            orders.Click(On(gatherers[0]));
            orders.Step(0.1f);
            orders.Click(On(gatherers[0]));
            Expect("but nobody out of view", orders.picked.Count == 1 && orders.picked[0] == gatherers[0]);
            orders.Step(1f);
            orders.Click(On(gatherers[0]));
            orders.Step(1f);
            orders.Click(On(gatherers[0]));
            Expect("two slow clicks aren't a double click", orders.picked.Count == 1);
            Line();
            var a0 = On(game.home.members[1]);
            var b0 = On(game.home.members[3]);
            var rect = Rect.MinMaxRect(Mathf.Min(a0.x, b0.x) - 5f, Mathf.Min(a0.y, b0.y) - 5f, Mathf.Max(a0.x, b0.x) + 5f, Mathf.Max(a0.y, b0.y) + 5f);
            orders.PickBox(rect);
            Expect("a box picks those inside it and no others", orders.picked.SequenceEqual(game.home.members.GetRange(1, 3)));
            orders.box = rect;
            game.hud.Step(0f, orders, cam);
            Expect("the box is drawn while it is dragged", game.hud.BoxShowing);
            orders.box = null;

            // Sending.
            var target = OnGround(game.home.at + new Vector3(3f, 0f, 14f));
            var goals = game.home.members.ToDictionary(m => m, m => m.goal);
            game.finder.Snap(target, 5f, out target);
            foreach (var m in game.home.members) { m.Found(); goals[m] = m.goal; }
            orders.Click(cam.WorldToScreenPoint(target));
            Expect("a left click sends the picked ones", orders.picked.Count == 3 && orders.picked.All(m => m.state == Member.State.Ordered));
            var sent = orders.picked.ToList();
            Expect("nobody else is sent", game.home.members.Except(sent).All(m => m.goal == goals[m]) && sent.All(m => m.goal != goals[m]));
            bool There(Member m, Vector3 at, float within) => new Vector2(m.Position.x - at.x, m.Position.z - at.z).magnitude < within;
            float took = 0f;
            while (took < 20f && !sent.All(m => !m.Walking && There(m, target, 5f))) { game.Step(dt); took += dt; }
            Expect($"they get there ({took:0.0} s) and don't stand in each other", took < 20f && sent.All(m => sent.All(o => o == m || (o.Position - m.Position).magnitude > m.Radius)));
            Run(Member.StayTime * 0.5f);
            Expect("they stay a little while", sent.All(m => m.state == Member.State.Ordered && There(m, target, 6f)));
            Run(Member.StayTime * 0.5f + 1.5f);
            Expect("then they go back to their jobs by themselves", sent.All(m => m.state == Member.State.Working));

            // Far: right across the island, one with a job and the chief.
            var far = game.finder.Landings(1)[0];
            var chief = game.home.Chief;
            orders.picked.Clear();
            orders.picked.Add(chief);
            orders.picked.Add(gatherers[0]);
            Expect("they can be sent right across the island", orders.SendTo(far));
            took = 0f;
            bool dry = true;
            bool chiefThere = false, otherThere = false;
            while (took < 240f && !(chiefThere && otherThere))
            {
                game.Step(dt);
                took += dt;
                chiefThere |= There(chief, far, 5f);
                otherThere |= There(gatherers[0], far, 5f);
                foreach (var m in orders.picked) dry &= Island.Depth(m.Position.x, m.Position.z) <= Island.WadeDepth + 0.05f && Mathf.Abs(m.Position.y - Island.Height(m.Position.x, m.Position.z)) < 0.05f;
            }
            Expect($"they cross it ({(far - game.home.at).magnitude:0} m as the crow flies) in {took:0} s, on the ground and out of deep water", chiefThere && otherThere && dry);
            Run(20f);
            Expect("the chief stays where it was sent; the other sets off home to its job", There(chief, far, 6f) && chief.state == Member.State.Ordered && gatherers[0].state == Member.State.Working && !There(gatherers[0], far, 10f));

            orders.picked.Clear();
            orders.picked.Add(chief);
            var stood = chief.goal;
            Expect("nobody can be sent out to sea", !orders.SendTo(new Vector3(0f, 0f, -262f)) && chief.goal == stood);
            view.LookAt(new Vector3(0f, 0f, -230f), 40f);
            view.Snap();
            orders.Send(cam.WorldToScreenPoint(new Vector3(0f, -10f, -262f)));
            Expect("and the screen says so", game.hud.ToastShowing && game.hud.toastText.text.Contains("on foot"));

            // Everyone goes on with their job for two minutes without getting stuck or lost.
            chief.Order(game.home.at + Vector3.right * 4f);
            var trips = game.home.members.ToDictionary(m => m, m => 0f);
            var last = game.home.members.ToDictionary(m => m, m => m.Position);
            for (float t = 0f; t < 150f; t += dt)
            {
                game.Step(dt);
                foreach (var m in game.home.members) { trips[m] += (m.Position - last[m]).magnitude; last[m] = m.Position; }
            }
            Debug.Log("[Spork] walked in 150 s: " + string.Join(", ", trips.Select(k => k.Key.name + " " + k.Value.ToString("0") + " m")));
            Expect("everyone with a job keeps at it, near the village", game.home.members.Where(m => !m.chief).All(m => trips[m] > 60f && There(m, game.home.at, Village.TreeReach + 5f)));

            // Esc.
            orders.picked.Clear();
            orders.picked.Add(chief);
            game.Escape();
            Expect("Esc lets go of the picked ones first", orders.picked.Count == 0 && !game.Paused);
            game.Escape();
            var frozen = game.home.members.Select(m => m.Position).ToList();
            game.Step(0.5f);
            Expect("then it opens the pause panel, and everything stands still", game.Paused && game.home.members.Select(m => m.Position).SequenceEqual(frozen));
            game.Escape();
            Expect("and Esc closes it again", !game.Paused);
            Debug.Log("[Spork] tribe orders check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        static Vector3 OnGround(Vector3 p) => new Vector3(p.x, Island.Height(p.x, p.z), p.z);

        /// Check: with the most creatures there can ever be, a step takes under 5 ms and fewer than 1,500 separate things are
        /// drawn, from close by, from the middle and from high up, and with a big crowd in one place.
        [MenuItem("Spork/Check Tribe Speed")]
        public static void CheckTribeSpeed()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenTribeStage();
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            rt.Create();
            var tiny = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            const float dt = 1f / 60f;
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                foreach (char c in "hello " + TribeStageGame.CrowdCode) game.TypeForCheck(c);
                Debug.Log($"[Spork] the crowd took {watch.ElapsedMilliseconds} ms to make");
                Expect("the crowd is all there: 20 of yours, 26 strangers, 36 wild ones, 2 giants and 3 of a pack", game.everyone.Count == 87 && game.home.members.Count == 20);
                var view = game.view;
                for (int i = 0; i < 300; i++) game.Step(dt);
                void Measure(string name, Vector3 at, float distance)
                {
                    view.LookAt(at, distance);
                    view.Snap();
                    for (int i = 0; i < 40; i++) game.Step(dt);
                    var steps = new List<double>();
                    for (int i = 0; i < 240; i++) { watch.Restart(); game.Step(dt); steps.Add(watch.Elapsed.TotalMilliseconds); }
                    var planes = GeometryUtility.CalculateFrustumPlanes(view.Cam);
                    var seen = Object.FindObjectsByType<MeshRenderer>().Where(r => r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)).ToList();
                    int near = game.everyone.Count(m => m.far.Near), creatures = seen.Count(r => r.GetComponentInParent<Member>() != null);
                    void Draw()
                    {
                        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(view.Cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt });
                        RenderTexture.active = rt;
                        tiny.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                        RenderTexture.active = null;
                    }
                    for (int i = 0; i < 5; i++) Draw();
                    watch.Restart();
                    for (int i = 0; i < 20; i++) Draw();
                    double draw = watch.Elapsed.TotalMilliseconds / 20;
                    Debug.Log($"[Spork] speed from {name}: a step {steps.Average():0.00} ms (at most {steps.Max():0.0}), drawing {draw:0.0} ms, things drawn {seen.Count} (creatures {creatures}, {near} of them with all their parts)");
                    Expect($"from {name} a step takes under 5 ms", steps.Average() < 5.0);
                    Expect($"from {name} fewer than 1,500 separate things are drawn", seen.Count < 1500);
                }
                Measure("close by", game.home.at, TribeCamera.MinDistance);
                Measure("the usual height", game.home.at, TribeCamera.StartDistance);
                Measure("the highest", game.home.at, TribeCamera.MaxDistance);
                Measure("the highest over the middle", Vector3.zero, TribeCamera.MaxDistance);
                // A feast or a big fight: as many as can be in one village.
                foreach (var m in game.everyone.Skip(20).Take(26)) m.GoTo(game.home.at + new Vector3(m.seed % 17 - 8f, 0f, m.seed % 13 - 6f));
                foreach (var m in game.everyone.Skip(20).Take(26)) m.transform.position = OnGround(game.home.at + new Vector3(m.seed % 23 - 11f, 0f, m.seed % 19 - 9f));
                Measure("above a crowd of 46", game.home.at, 24f);
                // All of yours sent across the island at once: the busiest moment for finding ways.
                foreach (var m in game.home.members) m.Order(OnGround(game.finder.Landings(1)[0]));
                var busy = new List<double>();
                for (int i = 0; i < 30; i++) { watch.Restart(); game.Step(dt); busy.Add(watch.Elapsed.TotalMilliseconds); }
                Debug.Log($"[Spork] sending 20 right across the island: {busy.Average():0.0} ms a step, {busy.Max():0.0} at most");
                Expect("sending all 20 right across the island doesn't make it stutter (under 16 ms a step)", busy.Max() < 16.0);

                // The game as it is played: all four tribes ashore, with their huts, fires and favours.
                game = OpenTribeStage();
                view = game.view;
                for (int k = 0; k < 4; k++)
                {
                    game.strangers.LevelUp();
                    for (float t = 0f; t < 52f; t += 0.1f) game.strangers.Step(0.1f);
                    game.strangers.LevelUp();
                }
                Expect("all four tribes are ashore", game.strangers.tribes.All(t => t.Here));
                foreach (var t in game.strangers.tribes) { t.hearts = 0; game.strangers.AskFrom(t, Ask.Lost); }
                Measure("the usual height, with four tribes ashore", game.home.at, TribeCamera.StartDistance);
                Measure("the usual height over strangers", game.strangers.tribes[3].at, TribeCamera.StartDistance);
                Measure("the highest over strangers", game.strangers.tribes[3].at, TribeCamera.MaxDistance);
            }
            finally
            {
                RenderTexture.active = null;
                rt.Release();
                if (shadows > 0f) TribeStageGame.SetShadows(shadows);
            }
            Debug.Log("[Spork] tribe speed check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the village from above, near and far, and of creatures drawn with all their parts beside the same ones
        /// drawn as one piece.
        public static void RenderTribePreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenTribeStage();
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            var cam = game.view.Cam;
            void Shot(string file)
            {
                Spork.UI.UiKit.CaptureWith(game.hud.Canvas, cam);
                Render(cam, Path.Combine(outDir, file));
                Render(cam, Path.Combine(outDir, file));
                game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            try
            {
                for (int i = 0; i < 200; i++) game.Step(1f / 30f);
                game.orders.picked.AddRange(game.home.members.Where(m => m.chief || m.job == Job.Gatherer));
                game.view.LookAt(game.home.at, 26f);
                game.view.Snap();
                game.Step(0f);
                Shot("81-village.png");
                game.view.LookAt(game.home.Chief.Position, 8f);
                game.view.Snap();
                for (int i = 0; i < 8; i++) game.Step(1f / 30f);
                Shot("81b-village-close.png");
                game.orders.Drop();
                game.StandInCrowd();
                for (int i = 0; i < 200; i++) game.Step(1f / 30f);
                game.view.LookAt(game.home.at, TribeCamera.MaxDistance);
                game.view.Snap();
                game.Step(0.3f);
                Shot("81c-village-high.png");
                game.view.LookAt(new Vector3(20f, 0f, 0f), TribeCamera.MaxDistance);
                game.view.Snap();
                game.Step(0.3f);
                Shot("81d-forest-high.png");
                // The same creatures twice: behind with all their parts, in front as one piece.
                var row = game.everyone.GroupBy(m => m.body.design.name).Select(g => g.First()).Where(m => m.size < 2f).Take(7).ToList();
                var open = game.home.at + new Vector3(0f, 0f, 14f);
                foreach (var v in game.villages) if (v != game.home) v.gameObject.SetActive(true);
                game.view.LookAt(open + Vector3.back * 1f, 13f);
                game.view.Snap();
                foreach (bool near in new[] { true, false })
                {
                    foreach (var m in game.everyone) m.gameObject.SetActive(row.Contains(m));
                    for (int i = 0; i < row.Count; i++)
                    {
                        row[i].transform.SetPositionAndRotation(OnGround(open + new Vector3((i - 3f) * 2.6f, 0f, 0f)), Quaternion.Euler(0f, 150f, 0f));
                        row[i].body.walk = 0f;
                        row[i].body.Animate(1.5f);
                        row[i].far.Show(near);
                        row[i].far.Pose();
                    }
                    game.hud.gameObject.SetActive(false);
                    Render(cam, Path.Combine(outDir, near ? "81e-all-parts.png" : "81f-one-piece.png"));
                }
            }
            finally { if (shadows > 0f) TribeStageGame.SetShadows(shadows); }
            Debug.Log("[Spork] Tribe stage previews saved to " + outDir);
        }
    }
}

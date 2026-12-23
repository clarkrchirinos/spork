using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The war stage: building its scene, its checks and its pictures.
    public static partial class SporkBuilder
    {
        const string WarScenePath = Root + "/Scenes/WarStage.unity";

        /// Runs just the war stage's checks and pictures, in one go (CheckEverything runs these too).
        public static void CheckWar() => RunChecks(new System.Action[] { BuildWarStage, CheckDiscovery, CheckWarSaves, RenderDiscoveryPreviews });

        /// Makes the war stage's scene: a camera, the sun, and the stage itself (which builds everything else when it starts).
        [MenuItem("Spork/Build War Stage")]
        public static void BuildWarStage()
        {
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + n + ".mat");
            if (M("LandGround") == null || M("CreatureSkin") == null) BuildCreatureStage();
            ReleaseUiInput();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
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
            var game = new GameObject("War stage").AddComponent<WarStageGame>();
            game.partMaterial = M("CellPart");
            game.glowMaterial = M("Glow");
            game.skinMaterial = M("CreatureSkin");
            game.waterMaterial = M("LandWater");
            game.groundMaterial = M("LandGround");
            CreatureStageGame.Atmosphere(cam);
            EditorSceneManager.SaveScene(scene, WarScenePath);
            UseBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built " + WarScenePath);
        }

        /// Opens the war stage with this creature as the chief, on its own.
        static WarStageGame OpenWarStage(CreatureDesign chief = null, int map = 0)
        {
            var d = WarStageGame.OnItsOwn(map);
            if (chief != null) { d.creature = chief; d.war = WarSave.Of(chief, TribeColours.For(chief)); }
            StageHandoff.StoreWar(d, true);
            return StartStage<WarStageGame>(WarScenePath);
        }

        /// Chiefs that have to hold their rocks in different ways: in front feet, arms, or the mouth.
        static List<(string name, CreatureDesign design, Discovery.Grip grip)> WarChiefs()
        {
            var arms = CreatureDesign.Starter();
            arms.bodyColor = new Color(0.95f, 0.55f, 0.35f);
            arms.AddPair("arms", 0.7f, 82f);
            var two = CreatureDesign.Starter();
            two.bodyColor = new Color(0.55f, 0.5f, 0.95f);
            two.RemoveLegs(two.legs.OrderByDescending(l => l.along).First().uid);
            var none = CreatureDesign.Starter();
            none.bodyColor = new Color(0.95f, 0.8f, 0.3f);
            none.legs.Clear();
            none.lift = 0f;
            return new List<(string, CreatureDesign, Discovery.Grip)> { ("front feet", CreatureDesign.Starter(), Discovery.Grip.FrontFeet), ("arms", arms, Discovery.Grip.Arms), ("two legs", two, Discovery.Grip.Mouth), ("no legs", none, Discovery.Grip.Mouth) };
        }

        /// Check: the discovery's three scenes follow each other and take about 25 seconds; the rocks meet over the powder, however
        /// the chief has to hold them; fire comes out of the door and every window, and everybody jumps and turns to look;
        /// afterwards all of the room and the chief are black but for its eyes, and the bulb lights up above its head; skipping;
        /// and that it can be seen on other islands.
        [MenuItem("Spork/Check Discovery")]
        public static void CheckDiscovery()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            var made = TribeLibrary.All.ToList();
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                TribeLibrary.UseForNow(TribeLibrary.StandIns());
                AutoSave.On = false;
                WarStageGame war = null;
                Discovery show = null;
                void Until(System.Func<bool> ready, float most) { for (float t = 0f; t < most && !ready(); t += dt) war.Step(dt); }
                var scenes = EditorBuildSettings.scenes;
                Expect("the war stage is in the build, right after the tribe stage", scenes.Length == 6 && scenes[4].path == TribeScenePath && scenes[5].path == WarScenePath && scenes[5].enabled);

                // ---------- The scenes, with every kind of chief ----------
                foreach (var (name, design, grip) in WarChiefs())
                {
                    war = OpenWarStage(design);
                    show = war.discovery;
                    var room = show.room;
                    Expect($"{name}: it opens inside the hut, at the powder", show.phase == Discovery.Phase.Powder && room.root.gameObject.activeSelf && room.heap.gameObject.activeSelf && !show.card.gameObject.activeSelf && show.grip == grip);
                    // (What is drawn as wood, cloth, stone or skin. Lamps and embers shine by themselves.)
                    List<Renderer> Pieces() => room.root.GetComponentsInChildren<Renderer>(true).Where(r => r.name != "ball" && r.sharedMaterial.HasProperty("_Soot") && !r.transform.IsChildOf(room.bulb)).ToList();
                    int pieces = Pieces().Count;
                    Expect($"{name}: nothing is black yet ({pieces} pieces)", pieces > 40 && Pieces().All(r => PowderHut.SootOf(r) == 0f));

                    float total = 0f, met = 9f, wide = 0f, hands = 0f, inCamera = 0f;
                    int bangs = 0;
                    bool wasMet = false;
                    var cam = war.cam;
                    while (show.phase == Discovery.Phase.Powder && total < 20f)
                    {
                        war.Step(dt);
                        total += dt;
                        if (show.phase != Discovery.Phase.Powder) break;
                        float gap = Vector3.Distance(room.rocks[0].position, room.rocks[1].position);
                        if (show.clock < Discovery.Caught + 0.05f)
                        {
                            bool now = show.Apart < 0.05f;
                            if (now) { met = Mathf.Min(met, gap); if (!wasMet) bangs++; }
                            else wide = Mathf.Max(wide, gap);
                            wasMet = now;
                            // It really holds them.
                            if (grip == Discovery.Grip.FrontFeet)
                                foreach (var l in design.legs.OrderByDescending(l => l.along).Take(2)) hands = Mathf.Max(hands, Vector3.Distance(show.chief.LegJoints(l.uid).foot, room.rocks[l.Left ? 1 : 0].position));
                            else if (grip == Discovery.Grip.Arms) hands = Mathf.Max(hands, Vector3.Distance(show.chief.HandPoint, room.rocks[0].position));
                            else if (show.Apart > 0.4f) hands = Mathf.Max(hands, Vector3.Distance(show.chief.MouthPoint, room.rocks[0].position));
                            var on = cam.WorldToViewportPoint(room.root.TransformPoint(show.Heap));
                            if (on.z < 0f || on.x < 0.2f || on.x > 0.8f || on.y < 0.08f || on.y > 0.8f) inCamera++;
                        }
                    }
                    Expect($"{name}: the rocks meet {bangs} times over the powder ({met:0.00} apart, and up to {wide:0.00} between)", bangs == Discovery.Bangs.Length && met < 0.3f && wide > met + 0.2f);
                    Expect($"{name}: it holds them all the while (at most {hands:0.00} off)", hands < 0.36f);
                    Expect($"{name}: and they are well in the picture", inCamera == 0f);

                    Expect($"{name}: then we are outside, where it is quiet", show.phase == Discovery.Phase.Blast && !room.root.gameObject.activeSelf && Vector3.Distance(cam.transform.position, war.hutAt) < 14f && cam.transform.position.y < 100f);
                    Transform[] Fires() => show.GetComponentsInChildren<Transform>(true).Where(t => t.name == "flames" && t.gameObject.activeInHierarchy).ToArray();
                    war.Step(dt);
                    total += dt;
                    var before = show.folk.Select(f => f.body.transform.rotation).ToList();
                    Expect($"{name}: nothing burns yet, and the village stands about ({show.folk.Count})", Fires().Length == 0 && show.folk.Count >= 3 && show.folk.All(f => f.body.transform.position.y - Island.Height(f.at.x, f.at.z) < 0.02f));
                    while (show.clock < Discovery.Boom + 0.12f) { war.Step(dt); total += dt; }
                    bool all = show.hut.openings.All(o => Fires().Any(f => Vector3.Distance(f.position, show.hut.root.TransformPoint(o.at)) < 2f));
                    Expect($"{name}: fire comes out of the door and all {show.hut.openings.Count - 1} windows", show.hut.openings.Count >= 3 && Fires().Length == show.hut.openings.Count && all && war.look.puffs.Count > 60);
                    Expect($"{name}: the door and at least one window can be seen", show.hut.openings.Count(o =>
                    {
                        Vector3 at = show.hut.root.TransformPoint(o.at), to = cam.transform.position - at, on = cam.WorldToViewportPoint(at);
                        return Vector3.Dot(show.hut.root.TransformDirection(o.out_), to.normalized) > 0.25f && on.z > 0f && on.x > 0.05f && on.x < 0.95f && on.y > 0.05f && on.y < 0.95f;
                    }) >= 2 && Vector3.Dot(show.hut.root.forward, (cam.transform.position - war.hutAt).normalized) > 0.25f);
                    float roof = 0f, jumped = 0f;
                    var high = new float[show.folk.Count];
                    while (show.clock < Discovery.Boom + 2f)
                    {
                        war.Step(dt);
                        total += dt;
                        roof = Mathf.Max(roof, show.hut.roof[0].localPosition.y);
                        for (int i = 0; i < high.Length; i++) high[i] = Mathf.Max(high[i], show.folk[i].body.transform.position.y - show.folk[i].at.y);
                    }
                    jumped = high.Min();
                    Expect($"{name}: the roof hops ({roof:0.0} m) and comes down again", roof > 0.6f && show.hut.roof.All(r => r.localPosition.y < 0.01f));
                    Expect($"{name}: everybody jumps (at least {jumped:0.0} m), lands and looks at the hut", jumped > 0.4f && show.folk.All(f => f.body.transform.position.y - f.at.y < 0.01f && Vector3.Angle(f.body.transform.forward, Vector3.ProjectOnPlane(war.hutAt - f.at, Vector3.up)) < 5f)
                        && Enumerable.Range(0, before.Count).Any(i => Quaternion.Angle(before[i], show.folk[i].body.transform.rotation) > 60f));
                    while (show.phase == Discovery.Phase.Blast && total < 40f)
                    {
                        war.Step(dt);
                        total += dt;
                        if (show.phase == Discovery.Phase.Blast && show.clock > Discovery.BlastTime - dt * 1.5f) Expect($"{name}: the view goes in at the door", Vector3.Distance(cam.transform.position, show.hut.root.TransformPoint(show.hut.openings[0].at)) < 1.6f && show.fade.color.a > 0.8f);
                    }

                    Expect($"{name}: inside again, all of the room and the chief are black", show.phase == Discovery.Phase.Black && room.root.gameObject.activeSelf && Pieces().Count == pieces && Pieces().All(r => PowderHut.SootOf(r) == 1f) && Pieces().Count(r => r.transform.IsChildOf(show.chief.transform)) > 10 && !room.heap.gameObject.activeSelf);
                    Expect($"{name}: but not its eyes, and they are shut", show.chief.eyes.Count == 2 && show.chief.eyes.All(e => PowderHut.SootOf(e.ball.GetComponent<Renderer>()) == 0f && e.Closed > 0.95f));
                    while (show.clock < Discovery.Wake + 0.35f) { war.Step(dt); total += dt; }
                    Expect($"{name}: they open; there is no bulb yet", show.chief.eyes.All(e => e.shut == 0f) && !room.bulb.gameObject.activeSelf);
                    float dim = Shader.GetGlobalColor("_SporkFireColor").maxColorComponent;
                    while (show.clock < Discovery.IdeaAt - dt * 2f) { war.Step(dt); total += dt; }
                    Expect($"{name}: still none after the cough", !room.bulb.gameObject.activeSelf && show.Bulb == 0f);
                    while (show.clock < Discovery.IdeaAt + 1.2f) { war.Step(dt); total += dt; }
                    var bulbOn = cam.WorldToViewportPoint(room.bulb.position + Vector3.up * 0.45f);
                    float headTop = show.headdress.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
                    Expect($"{name}: then the bulb hangs above its head, in the picture, and lights the room", room.bulb.gameObject.activeSelf && Mathf.Abs(show.Bulb - 1f) < 0.05f && room.bulb.position.y > headTop - 0.05f && room.bulb.position.y < headTop + 0.7f
                        && bulbOn.z > 0f && bulbOn.x > 0.3f && bulbOn.x < 0.7f && bulbOn.y < 0.98f && Shader.GetGlobalColor("_SporkFireColor").maxColorComponent > dim * 3f);
                    while (!show.CardShowing && total < 60f) { war.Step(dt); total += dt; }
                    Expect($"{name}: it takes about 25 seconds ({total:0.0})", total > 22f && total < 28f);
                    for (int i = 0; i < 40; i++) war.Step(dt);
                    Expect($"{name}: the card says that the gun maker comes next", show.CardShowing && show.card.gameObject.activeInHierarchy && show.title.text == Discovery.Title && show.words.text.Contains("The gun maker comes next") && show.fade.color.a < 0.01f);
                    var chiefOn = cam.WorldToViewportPoint(show.chief.transform.position + Vector3.up);
                    Expect($"{name}: with the chief and its bulb beside it", chiefOn.x > 0.5f && chiefOn.x < 0.85f && room.bulb.gameObject.activeSelf);
                    Expect($"{name}: on its own there is no village to go back to", !show.villageButton.gameObject.activeSelf && show.menuButton.gameObject.activeInHierarchy);
                }

                // ---------- Skipping ----------
                foreach (var (what, wait) in new[] { ("the powder", 1.5f), ("the explosion", Discovery.PowderTime + 2f), ("the black room", Discovery.PowderTime + Discovery.BlastTime + 2f) })
                {
                    war = OpenWarStage();
                    show = war.discovery;
                    for (float t = 0f; t < wait; t += dt) { war.Step(dt); if (t < 1f) show.Step(0f, true); }
                    for (float t = 0f; t < HoldToSkip.Hold * 0.6f; t += dt) show.Step(dt, true);
                    bool notYet = !show.CardShowing;
                    show.Step(dt, false);
                    for (float t = 0f; t < HoldToSkip.Hold + 0.2f; t += dt) show.Step(dt, true);
                    war.Step(dt);
                    Expect($"holding a key skips {what} to the card, a tap doesn't", notYet && show.CardShowing && show.Black && show.Bulb > 0.95f && show.room.bulb.gameObject.activeSelf && show.room.root.gameObject.activeSelf && show.fade.color.a < 0.01f);
                }

                // Other islands: there is always room to see it.
                int seen = 0, tried = 0;
                var bad = new List<string>();
                for (int i = 1; tried < 6 && i < 400; i++)
                {
                    int map = i * 7717;
                    Island.Use(map);
                    if (!Island.Whole(out _)) continue;
                    tried++;
                    war = OpenWarStage(null, map);
                    Until(() => war.discovery.phase == Discovery.Phase.Blast && war.discovery.clock > Discovery.Boom, 14f);
                    Vector3 eye = war.cam.transform.position, door = war.discovery.hut.root.TransformPoint(war.discovery.hut.openings[0].at + Vector3.forward * 1.2f);
                    string why = Island.Depth(war.hutAt.x, war.hutAt.z) > -0.1f ? "wet" : null;
                    for (float k = 0f; k < 1f; k += 0.02f)
                    {
                        var p = Vector3.Lerp(eye, door, k);
                        if (Island.Height(p.x, p.z) > p.y) why = "behind a hill";
                        // (Of course the hut itself stands there.)
                        if ((war.Ground(p) - war.hutAt).magnitude < Buildings.Of(BuildingKind.Hut).radius + 0.5f) break;
                        if (war.island.InObstacle(p, 0.2f, out _)) why = "behind something";
                    }
                    if (why == null) seen++; else bad.Add(map + " " + why);
                }
                Expect($"on other islands the door can be seen as well ({seen} of {tried}{string.Concat(bad.Select(b => ", " + b))})", tried == 6 && seen == tried);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; TribeLibrary.UseForNow(made); Island.Use(0); }
            Debug.Log("[Spork] discovery check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the way here from the tribe stage with the right chief, colour, island and village, from the card, the pause panel
        /// and the test word; saving, Continue, going back to the village; and older saves.
        [MenuItem("Spork/Check War Saves")]
        public static void CheckWarSaves()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            var made = TribeLibrary.All.ToList();
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                TribeLibrary.UseForNow(TribeLibrary.StandIns());
                AutoSave.On = false;
                WarStageGame war = null;
                Discovery show = null;
                void Until(System.Func<bool> ready, float most) { for (float t = 0f; t < most && !ready(); t += dt) war.Step(dt); }

                // ---------- From the tribe stage's ending ----------
                var other = WarChiefs()[1].design;
                TribeStageGame Tribe(int map)
                {
                    var g = OpenTribeStage(map);
                    BigVillage(g);
                    // The chief is one that came from another tribe.
                    var old = g.home.Chief;
                    old.chief = false;
                    var m = g.Join(g.home, other, Job.None, true);
                    m.strong = true;
                    g.strangers.peaceful = true;
                    g.wild.next = 1e6f;
                    return g;
                }
                int far = 0;
                for (int i = 1; far == 0 && i < 400; i++) { Island.Use(i * 7717); if (Island.Whole(out _)) far = i * 7717; }
                var tribe = Tribe(far);
                AutoSave.On = true;
                tribe.strangers.SettleAll(TribeEnding.Kind.Gathering);
                tribe.ending.Begin(TribeEnding.Kind.Gathering);
                for (float t = 0f; t < 2f; t += dt) tribe.Step(dt);
                Expect("the ending's button does nothing before its card shows", !tribe.ending.card.gameObject.activeSelf);
                tribe.ending.warButton.onClick.Invoke();
                Expect("(it really doesn't)", !StageHandoff.WarWaiting);
                for (float t = 0f; t < 60f && !tribe.ending.CardShowing; t += dt) tribe.Step(dt);
                Expect("the tribe's ending has a button to the war stage, and keeps its other two", tribe.ending.CardShowing && new[] { tribe.ending.warButton, tribe.ending.menuButton, tribe.ending.goOnButton }.All(b => b.gameObject.activeInHierarchy && b.interactable));
                var colour = tribe.home.Colour;
                var hut = tribe.home.buildings.First(b => b.kind == BuildingKind.Hut);
                Vector3 hutAt = hut.at, hutLooks = hut.model.forward;
                int people = tribe.home.members.Count, huts = tribe.home.buildings.Count, dna = tribe.dna;
                string looks = JsonUtility.ToJson(tribe.home.Chief.body.design);
                MainMenu.LastLoad = null;
                tribe.ending.warButton.onClick.Invoke();
                Expect("it opens the war stage", MainMenu.LastLoad == StageHandoff.WarScene && StageHandoff.WarWaiting);
                war = StartStage<WarStageGame>(WarScenePath);
                show = war.discovery;
                Expect("the chief is the tribe's own chief, not the creature it began with", JsonUtility.ToJson(show.chief.design) == looks && JsonUtility.ToJson(war.data.creature) != looks && show.grip == Discovery.Grip.Arms);
                Expect("with its headdress and its clothes, in the tribe's colour", show.headdress != null && show.dress != null && show.headdress.childCount > 5 && war.Colour == colour);
                Expect("on the same island, with the hut where the village's first hut stood", Island.Map == far && war.hutAt == hutAt && Vector3.Angle(war.hutTurn * Vector3.forward, hutLooks) < 1f && !StageHandoff.WarWaiting);
                Expect("and it was saved at once, with the whole village", SaveGame.Read().stage == StageHandoff.WarScene && !SaveGame.Read().war.discovered && SaveGame.Read().tribe.members.Count == people && SaveGame.Read().tribe.buildings.Count == huts && SaveGame.Read().dna == dna);
                for (float t = 0f; t < 12f; t += dt) war.Step(dt);

                // ---------- Saving and Continue ----------
                var (scene, said) = PressContinue();
                Expect("Continue on the main menu opens the war stage, and says so", scene == StageHandoff.WarScene && said.Contains("War stage"));
                war = StartStage<WarStageGame>(WarScenePath);
                show = war.discovery;
                Expect("closed during the scene, it starts again from its beginning", show.phase == Discovery.Phase.Powder && !war.trial && JsonUtility.ToJson(show.chief.design) == looks && war.Colour == colour && Island.Map == far);
                Until(() => show.CardShowing, 40f);
                Expect("at the card it is saved that it has been seen", show.CardShowing && SaveGame.Read().war.discovered);
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                show = war.discovery;
                war.Step(dt);
                Expect("after that Continue shows the card at once, in the black room", show.CardShowing && show.Black && show.room.bulb.gameObject.activeSelf && show.Bulb > 0.95f && show.fade.color.a < 0.01f);

                // The test word shows it again; nothing is saved.
                string file = File.ReadAllText(SaveGame.FilePath);
                MainMenu.LastLoad = null;
                foreach (char c in WarStageGame.AgainCode) war.TypeForCheck(c);
                Expect("the test word shows it again", MainMenu.LastLoad == StageHandoff.WarScene);
                war = StartStage<WarStageGame>(WarScenePath);
                show = war.discovery;
                Expect("from the start, with the same chief", show.phase == Discovery.Phase.Powder && war.trial && JsonUtility.ToJson(show.chief.design) == looks);
                Until(() => show.CardShowing, 40f);
                Expect("and saves nothing", show.CardShowing && File.ReadAllText(SaveGame.FilePath) == file);

                MainMenu.LastLoad = null;
                show.menuButton.onClick.Invoke();
                Expect("Main menu goes there", MainMenu.LastLoad == MainMenu.SceneName);

                // ---------- Back to the village ----------
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("there is a village to go back to", war.discovery.villageButton.gameObject.activeInHierarchy);
                war.discovery.villageButton.onClick.Invoke();
                Expect("Back to my village opens the tribe stage, and Continue would, too", MainMenu.LastLoad == StageHandoff.TribeScene && SaveGame.Read().stage == StageHandoff.TribeScene);
                AutoSave.On = false;
                tribe = StartStage<TribeStageGame>(TribeScenePath);
                Expect("everybody and everything is still there", tribe.home.members.Count == people && tribe.home.buildings.Count == huts && JsonUtility.ToJson(tribe.home.Chief.body.design) == looks && tribe.ending.seen && tribe.strangers.tribes.Count == 4 && tribe.strangers.tribes.All(t => t.Settled));
                tribe.Step(dt);

                // The ending comes only once, so from now on the pause panel leads on.
                tribe.pause.Open();
                Expect("the pause panel has a button to the war stage once the ending was seen", tribe.pause.more.gameObject.activeInHierarchy);
                MainMenu.LastLoad = null;
                tribe.pause.more.onClick.Invoke();
                var (from, trial) = StageHandoff.TakeWar();
                Expect("which goes there", MainMenu.LastLoad == StageHandoff.WarScene && from != null && !trial && JsonUtility.ToJson(from.war.chief) == looks && !tribe.pause.IsOpen && Time.timeScale == 1f);

                // ---------- Straight from the tribe stage with the test word; older saves ----------
                tribe = OpenTribeStage();
                tribe.pause.Open();
                Expect("before the ending there is no such button", !tribe.pause.more.gameObject.activeSelf);
                tribe.pause.Close();
                tribe.firstFire.Finish();
                foreach (char c in TribeStageGame.WarCode) tribe.TypeForCheck(c);
                AutoSave.On = true;
                file = File.ReadAllText(SaveGame.FilePath);
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("the test word in the tribe stage goes straight there, even with no hut yet", war.trial && war.discovery.phase == Discovery.Phase.Powder && war.HasVillage && war.hutAt != Vector3.zero && Island.Depth(war.hutAt.x, war.hutAt.z) < 0f);
                Until(() => war.discovery.CardShowing, 40f);
                Expect("and never saves", war.discovery.CardShowing && File.ReadAllText(SaveGame.FilePath) == file);
                AutoSave.On = false;

                // A save from before there was a war stage has no word of it.
                string old = Regex.Replace(file, ",\\s*\"war\": \\{.*\\}(?=\\s*\\}\\s*$)", "", RegexOptions.Singleline);
                Expect("(an older save, without a word about the war stage)", !old.Contains("\"war\"") && old.Contains("\"tribe\""));
                File.WriteAllText(SaveGame.FilePath, old);
                (scene, said) = PressContinue();
                AutoSave.On = false;
                tribe = StartStage<TribeStageGame>(TribeScenePath);
                Expect("older saves still open", scene == StageHandoff.TribeScene && said.Contains("Tribe stage") && tribe.home.members.Count == people && tribe.home.buildings.Count == huts);
                tribe.ToWar(false);
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("and lead on to the war stage", war.discovery.phase == Discovery.Phase.Powder && JsonUtility.ToJson(war.discovery.chief.design) == looks);

            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; TribeLibrary.UseForNow(made); Island.Use(0); }
            Debug.Log("[Spork] war save check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of every moment of the discovery (100a and on), and of every way to hold the rocks.
        public static void RenderDiscoveryPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "100*.png")) File.Delete(f);
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                // (A real village, with huts and others.)
                var tribe = OpenTribeStage();
                BigVillage(tribe);
                tribe.ToWar(true);
                var (data, _) = StageHandoff.TakeWar();
                int n = 0;
                void Shoot(WarStageGame war, string what)
                {
                    UiKit.CaptureWith(war.discovery.canvas, war.cam);
                    Canvas.ForceUpdateCanvases();
                    war.Tidy(0f);
                    string file = Path.Combine(outDir, $"100{(char)('a' + n++)}-{what}.png");
                    Render(war.cam, file);
                    war.Tidy(0f);
                    Render(war.cam, file);
                    war.discovery.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                void Run(WarStageGame war, params (Discovery.Phase phase, float at, string what)[] shots)
                {
                    foreach (var s in shots)
                    {
                        for (float t = 0f; t < 40f && (war.discovery.phase < s.phase || war.discovery.phase == s.phase && war.discovery.clock < s.at); t += dt) war.Step(dt);
                        Shoot(war, s.what);
                    }
                }
                StageHandoff.StoreWar(data, true);
                Run(StartStage<WarStageGame>(WarScenePath), (Discovery.Phase.Powder, 1.4f, "rocks-apart"), (Discovery.Phase.Powder, 1.97f, "first-bang"), (Discovery.Phase.Powder, 4f, "puzzled"), (Discovery.Phase.Powder, 5.95f, "hard-bang"), (Discovery.Phase.Powder, 7.4f, "fizz"), (Discovery.Phase.Powder, 8.6f, "out-of-the-door"),
                    (Discovery.Phase.Blast, 1.2f, "quiet"), (Discovery.Phase.Blast, 1.68f, "explosion"), (Discovery.Phase.Blast, 1.9f, "explosion-2"), (Discovery.Phase.Blast, 2.5f, "jump"), (Discovery.Phase.Blast, 4.2f, "smoke"), (Discovery.Phase.Blast, 5.9f, "in-at-the-door"),
                    (Discovery.Phase.Black, 0.9f, "black-eyes-shut"), (Discovery.Phase.Black, 1.6f, "eyes-open"), (Discovery.Phase.Black, 3.45f, "cough"), (Discovery.Phase.Black, 4.75f, "bulb-pops"), (Discovery.Phase.Black, 7.6f, "idea"), (Discovery.Phase.Card, 1.2f, "card"));
                foreach (var (name, design, grip) in WarChiefs().Skip(1))
                    Run(OpenWarStage(design), (Discovery.Phase.Powder, 5.6f, name.Replace(' ', '-') + "-apart"), (Discovery.Phase.Powder, 5.92f, name.Replace(' ', '-') + "-bang"), (Discovery.Phase.Black, 7.6f, name.Replace(' ', '-') + "-idea"));
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

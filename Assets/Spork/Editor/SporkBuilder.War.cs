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
        public static void CheckWar() => RunChecks(new System.Action[] { BuildWarStage, CheckDiscovery, CheckWarSaves, CheckFirstPerson, CheckGunMaker, CheckCamps, CheckTown, CheckSquad, CheckIsles, CheckSpears, CheckTowns, CheckPunch, CheckStory, CheckKin, CheckLands, CheckWarSounds, CheckWarMusic, CheckFriends, CheckWarLessons, CheckHomecoming, CheckLanding, CheckLandingIsles, CheckWarGoals, CheckWarWhole, CheckWarWholeFight, CheckWarLook, RenderWarLook, RenderDiscoveryPreviews, RenderWalkPreviews, RenderGunPreviews, RenderCampPreviews, RenderTownPreviews, RenderIslePreviews, RenderSpearPreviews, RenderTownsPreviews, RenderPunchPreviews, RenderStoryPreviews, RenderFriendsPreviews, RenderLessonsPreviews, RenderHomecomingPreviews, RenderKinPreviews, RenderLandPreviews, RenderLandingPreviews });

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
                Expect("the war stage is in the build, right after the tribe stage, then the modern one, and space last", scenes.Length == 8 && scenes[7].path == SpaceScenePath && scenes[7].enabled && scenes[6].path == ModernScenePath && scenes[6].enabled && scenes[4].path == TribeScenePath && scenes[5].path == WarScenePath && scenes[5].enabled);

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
                    Expect($"{name}: the card leads to the gun maker", show.CardShowing && show.card.gameObject.activeInHierarchy && show.title.text == Discovery.Title && show.words.text.Contains("It wants to build a gun!") && show.makeButton.gameObject.activeInHierarchy && show.makeButton.GetComponentInChildren<UnityEngine.UI.Text>().text == "Make your gun" && show.fade.color.a < 0.01f);
                    var chiefOn = cam.WorldToViewportPoint(show.chief.transform.position + Vector3.up);
                    Expect($"{name}: with the chief and its bulb beside it", chiefOn.x > 0.5f && chiefOn.x < 0.85f && room.bulb.gameObject.activeSelf);
                    Expect($"{name}: two buttons, and none that goes back to the tribe stage", show.menuButton.gameObject.activeInHierarchy && show.card.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length == 2);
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
                Expect("after that Continue starts in the gun maker, as there is no gun yet", war.Making && !war.Walking && !show.canvas.gameObject.activeSelf);
                war.maker.Finish();
                Expect("which one can't leave without a gun", war.Making);
                war.data.war.guns[0] = GunDesign.Ready(GunType.Pistol, war.Colour);
                war.maker.Choose(GunType.Pistol);
                war.maker.Finish();
                PassStory(war);
                war.Step(dt);
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                show = war.discovery;
                war.Step(dt);
                Expect("with a gun, Continue starts outside at once, with the same chief", war.Walking && !show.CardShowing && !show.canvas.gameObject.activeSelf && !show.room.root.gameObject.activeSelf && JsonUtility.ToJson(war.hands.body.design) == looks && Vector3.Distance(war.cam.transform.position, war.hutAt) < 9f);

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
                show.makeButton.onClick.Invoke();
                war.Step(dt);
                Expect("Make your gun on its card does that, and saves nothing either", war.Making && !show.CardShowing && File.ReadAllText(SaveGame.FilePath) == file);
                MainMenu.LastLoad = null;
                foreach (char c in WarStageGame.AgainCode) war.TypeForCheck(c);
                Expect("the test word works out there, too", MainMenu.LastLoad == StageHandoff.WarScene);
                war = StartStage<WarStageGame>(WarScenePath);
                show = war.discovery;
                for (float t = 0f; t < 40f && !show.CardShowing; t += dt) war.Step(dt);

                MainMenu.LastLoad = null;
                show.menuButton.onClick.Invoke();
                Expect("Main menu goes there", MainMenu.LastLoad == MainMenu.SceneName);

                // ---------- No way back to the tribe stage; but what you made there is still in the save ----------
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                war.pause.Open();
                var words = war.pause.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text).ToList();
                Expect("in the pause panel nothing goes back to the village", war.Walking && war.HasVillage && words.Count > 0 && !words.Any(t => t.ToLowerInvariant().Contains("village")));
                war.pause.Close();
                var back = SaveGame.Read();
                back.stage = StageHandoff.TribeScene;
                SaveGame.Write(back);
                SaveGame.Open(back);
                AutoSave.On = false;
                tribe = StartStage<TribeStageGame>(TribeScenePath);
                Expect("everybody and everything is still there", tribe.home.members.Count == people && tribe.home.buildings.Count == huts && JsonUtility.ToJson(tribe.home.Chief.body.design) == looks && tribe.ending.seen && tribe.strangers.tribes.Count == 4 && tribe.strangers.tribes.All(t => t.Settled));
                tribe.Step(dt);

                // The ending comes only once, so from now on the pause panel leads on.
                tribe.pause.Open();
                Expect("the pause panel has a button to the war stage once the ending was seen", tribe.pause.more[0].gameObject.activeInHierarchy);
                MainMenu.LastLoad = null;
                tribe.pause.more[0].onClick.Invoke();
                var (from, trial) = StageHandoff.TakeWar();
                Expect("which goes there", MainMenu.LastLoad == StageHandoff.WarScene && from != null && !trial && JsonUtility.ToJson(from.war.chief) == looks && !tribe.pause.IsOpen && Time.timeScale == 1f);

                // ---------- Straight from the tribe stage with the test word; older saves ----------
                tribe = OpenTribeStage();
                tribe.pause.Open();
                Expect("before the ending there is no such button", !tribe.pause.more[0].gameObject.activeSelf);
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

        /// Opens the war stage outside, after the discovery.
        static WarStageGame OpenOutside(CreatureDesign chief = null, int map = 0, SaveData from = null, GunType gun = GunType.Pistol)
        {
            var d = from ?? WarStageGame.OnItsOwn(map);
            if (chief != null) { d.creature = chief; d.war = WarSave.Of(chief, TribeColours.For(chief)); }
            d.war.discovered = true;
            d.war.GunOf(gun);
            d.war.guns[(int)gun] = GunDesign.Ready(gun, TribeColours.All[Mathf.Max(0, d.war.colour)]);
            d.war.carried = (int)gun;
            StageHandoff.StoreWar(d, true);
            return StartStage<WarStageGame>(WarScenePath);
        }

        /// Looks straight at a point.
        static void LookAt(WarStageGame war, Vector3 at)
        {
            var a = Quaternion.LookRotation(at - war.player.Eye).eulerAngles;
            war.player.yaw = a.y;
            war.player.pitch = Mathf.DeltaAngle(0f, a.x);
        }

        /// Check: walking outside in first person. Walking, running, ducking, jumping; never through trunks, huts, the village's wall
        /// or into deep water, but over a bridge; every kind of chief holds the gun; shots, spread, reloading; every target can be
        /// seen, hit, and comes back; trunks, huts and walls stop shots; pausing; and there is room for it on other islands.
        [MenuItem("Spork/Check First Person")]
        public static void CheckFirstPerson()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                Random.InitState(5);
                var war = OpenWarStage();
                var show = war.discovery;
                for (float t = 0f; t < 2f; t += dt) show.Step(dt, t > 0.1f);
                Expect("the discovery's card has a button to make a gun", show.CardShowing && show.makeButton.gameObject.activeInHierarchy && !war.Walking);
                show.makeButton.onClick.Invoke();
                Expect("that opens the gun maker", war.Making && !war.Walking);
                war.data.war.guns[0] = GunDesign.Ready(GunType.Pistol, war.Colour);
                war.maker.Choose(GunType.Pistol);
                war.maker.doneButton.onClick.Invoke();
                PassStory(war);
                var p = war.player;
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                Run(0.5f);
                Expect("it leads outside, near the hut, in the morning", war.Walking && !show.canvas.gameObject.activeSelf && Vector3.Distance(p.transform.position, war.hutAt) < 9f && war.day.time < 0.1f);
                Expect("the view is at the chief's eyes", Vector3.Distance(war.cam.transform.position, p.Eye) < 0.1f && p.tall > 1f && p.tall < 2.3f && Mathf.Abs(p.Eye.y - p.transform.position.y - p.tall) < 0.01f);
                Expect("the screen lists the keys", war.hud.tips.Count == 11 && war.hud.shots.text == $"{war.shooting.n.shots} / {war.shooting.n.shots}");

                // ---------- Moving ----------
                // (A long free stretch, so that nothing is in the way.)
                void Free(float len)
                {
                    float best = -1f;
                    Vector3 at = default;
                    float way = 0f;
                    for (int i = 0; i < 500 && best < len; i++)
                    {
                        var from = war.Ground(war.fireAt + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (12f + i * 0.12f));
                        for (int a = 0; a < 8; a++)
                        {
                            float ok = 0f, y = from.y;
                            for (float d = 0f; d < len + 1f; d += 0.4f)
                            {
                                var q = war.Ground(from + Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward * d);
                                if (!war.Free(q, 1f) || Mathf.Abs(q.y - y) > 0.2f || (war.Aside(q, 1f) - q).magnitude > 0.01f) break;
                                (ok, y) = (d, q.y);
                            }
                            if (ok > best) (best, at, way) = (ok, from, a * 45f);
                        }
                    }
                    p.LetGo();
                    p.Stand(at, way);
                }
                float Gone(float secs, System.Action keys) { Free(14f); var a = p.transform.position; Run(0.5f, keys); a = p.transform.position; Run(secs, keys); var b = p.transform.position; b.y = a.y; p.LetGo(); return (b - a).magnitude / secs; }
                float walk = Gone(1f, () => p.move = Vector2.up), run = Gone(1f, () => { p.move = Vector2.up; p.runHeld = true; }), duck = Gone(1f, () => { p.move = Vector2.up; p.duckHeld = true; }), aim = Gone(1f, () => { p.move = Vector2.up; p.aimHeld = true; });
                Expect($"walking is as fast as its legs ({walk:0.0} m/s), running is faster ({run:0.0}), ducking ({duck:0.0}) and aiming ({aim:0.0}) slower", Mathf.Abs(walk - p.TopSpeed) < 0.35f && Mathf.Abs(p.TopSpeed - p.stats.speed) < 0.5f && run > walk * 1.45f && duck < walk * 0.6f && aim < walk * 0.7f);
                Free(6f);
                var was = p.transform.position;
                float yaw = p.yaw;
                Run(0.6f, () => p.move = Vector2.right);
                var side = p.transform.position - was;
                Expect("D goes to the right", Vector3.Dot(side.normalized, Quaternion.Euler(0f, yaw, 0f) * Vector3.right) > 0.9f);
                p.LetGo();
                p.look = new Vector2(200f, 100f);
                Run(dt);
                Expect("the mouse turns the view right and up", Mathf.DeltaAngle(yaw, p.yaw) > 15f && p.pitch < -5f);
                p.look = new Vector2(0f, 9999f);
                Run(dt);
                Expect("but not over the top", p.pitch >= -FirstPerson.MostPitch - 0.01f && Vector3.Dot(war.cam.transform.up, Vector3.up) > 0f);
                Free(6f);
                Run(0.4f, () => p.duckHeld = true);
                Expect("ducking brings the eyes down", p.Eye.y - p.transform.position.y < p.tall * 0.62f);
                p.LetGo();
                Run(0.4f);
                float foot = p.transform.position.y, high = 0f;
                p.jumpPressed = true;
                Run(1.6f, () => high = Mathf.Max(high, p.transform.position.y - foot));
                Expect($"it jumps ({high:0.0} m) and lands", high > 0.35f && p.grounded && p.jumps == 1 && Mathf.Abs(p.transform.position.y - war.finder.GroundY(p.transform.position.x, p.transform.position.z)) < 0.01f);
                Expect("steps and jumps are heard, as in the creature stage", war.sounds.steps > 5 && war.sounds.jumps == 1);

                // ---------- What stops it ----------
                bool wet = false, inside = false, under = false, stuck = false;
                float worst = 0f;
                var rnd = new System.Random(3);
                for (int i = 0; i < 24; i++)
                {
                    p.LetGo();
                    p.Stand(war.startAt, i * 15f);
                    Vector3 mark = p.transform.position;
                    for (float t = 0f; t < 14f; t += dt)
                    {
                        p.move = Vector2.up;
                        p.runHeld = i % 2 == 0;
                        if (rnd.Next(90) == 0) p.jumpPressed = true;
                        var a = p.transform.position;
                        p.Step(dt);
                        var b = p.transform.position;
                        worst = Mathf.Max(worst, new Vector2(b.x - a.x, b.z - a.z).magnitude / dt);
                        wet |= Island.Depth(b.x, b.z) > Island.WadeDepth + 0.05f;
                        inside |= war.island.InObstacle(b, FirstPerson.Radius - 0.12f, out _);
                        under |= war.cam.transform.position.y < Island.Height(war.cam.transform.position.x, war.cam.transform.position.z) + 0.2f;
                    }
                    stuck |= (p.transform.position - mark).magnitude < 1f;
                }
                Expect("running about for minutes it never gets into deep water", !wet);
                Expect("nor into a trunk, a rock or a hut", !inside);
                Expect("nor does the view go under the ground", !under);
                Expect($"nor is it thrown about ({worst:0.0} m/s at most)", worst < p.TopSpeed * FirstPerson.RunBoost * 1.6f);
                Expect("and it can leave the start on every side", !stuck);
                // A villager and the fire are walked round.
                var friend = show.folk[0];
                p.LetGo();
                p.Stand(friend.at + (war.startAt - friend.at).normalized * 2f, 0f);
                LookAt(war, friend.at + Vector3.up);
                float close = 9f;
                Run(1.5f, () => { p.move = Vector2.up; close = Mathf.Min(close, Vector3.ProjectOnPlane(p.transform.position - friend.at, Vector3.up).magnitude); });
                Expect($"it doesn't walk through villagers ({close:0.0} m)", close > 0.7f);

                // ---------- The gun ----------
                var s = war.shooting;
                p.LetGo();
                p.Stand(war.startAt, war.startFacing);
                Run(0.6f);
                Expect("a gun is in the view, at the lower right", war.hands.gun.gameObject.activeInHierarchy && war.cam.WorldToViewportPoint(war.hands.gun.position) is var on && on.z > 0.1f && on.x > 0.5f && on.x < 0.95f && on.y < 0.5f && on.y > 0f);
                Run(0.6f, () => p.aimHeld = true);
                var sight = war.cam.WorldToViewportPoint(war.hands.muzzle.position);
                Expect("aiming brings it to the middle, and the view closer", Mathf.Abs(sight.x - 0.5f) < 0.02f && sight.y > 0.35f && sight.y < 0.5f && war.cam.fieldOfView < 45f);
                float calm = s.Spread;
                p.LetGo();
                Run(0.6f);
                float hip = s.Spread;
                Run(0.6f, () => { p.move = Vector2.up; p.runHeld = true; });
                float running = s.Spread;
                Expect($"shots stray least aiming ({calm:0.0}°), more from the hip ({hip:0.0}°), most running ({running:0.0}°)", calm < hip && hip < running);

                // ---------- The targets ----------
                Expect($"there are nine targets ({war.Targets.Count}): discs, jars and one that slides", war.Targets.Count == 9 && war.Targets.Count(t => t.kind == RangeTarget.Kind.Jar) == 3 && war.Targets.Count(t => t.kind == RangeTarget.Kind.Slider) == 1);
                float nearest = war.Targets.Min(t => (t.at - war.startAt).magnitude), farthest = war.Targets.Max(t => (t.at - war.startAt).magnitude);
                Expect($"from near ({nearest:0} m) to far ({farthest:0} m)", nearest < 10f && farthest > 28f);
                Vector3 slid = war.Targets.First(t => t.kind == RangeTarget.Kind.Slider).Middle;
                p.LetGo();
                p.Stand(war.startAt, war.startFacing);
                Run(1.5f);
                Expect("the sliding one slides", (war.Targets.First(t => t.kind == RangeTarget.Kind.Slider).Middle - slid).magnitude > 0.3f);
                int inView = 0, n = 0;
                foreach (var t in war.Targets) { var v = war.cam.WorldToViewportPoint(t.Middle); if (v.z > 0f && Mathf.Abs(v.x - 0.5f) < 0.75f) inView++; }
                Expect($"you look toward them at the start ({inView} of 9 in view or nearly)", inView >= 7);
                var missed = new List<string>();
                foreach (var t in war.Targets)
                {
                    // Aiming straight at it: ten shots at the most, for the far ones.
                    for (int i = 0; i < 10 && t.hits == 0; i++)
                    {
                        Run(0.45f, () => { p.aimHeld = !s.Reloading; LookAt(war, t.Middle); });
                        while (s.Reloading) Run(dt, () => p.aimHeld = false);
                        Run(0.3f, () => { p.aimHeld = true; LookAt(war, t.Middle); });
                        p.shootPressed = true;
                        LookAt(war, t.Middle);
                        war.Step(dt);
                    }
                    if (t.hits == 0) missed.Add(t.kind + " at " + (t.at - war.startAt).magnitude.ToString("0"));
                    else n++;
                }
                Expect($"every one can be hit from the start ({n} of 9{string.Concat(missed.Select(m => ", not the " + m))})", n == war.Targets.Count);
                Expect("and the screen says so", war.hud.events.Last == "You hit every target!");
                var last = war.Targets.Last();
                Expect("a jar that was hit is gone", last.kind == RangeTarget.Kind.Jar && !last.Up);
                p.LetGo();
                Run(6.5f);
                Expect("they all come back", war.Targets.All(t => t.Up && t.thing.gameObject.activeSelf && (t.kind == RangeTarget.Kind.Jar || Quaternion.Angle(t.thing.localRotation, Quaternion.identity) < 2f)));
                var disc = war.Targets.First(t => t.kind == RangeTarget.Kind.Disc);
                Expect("a shot past its edge misses it", Shooting.Trace(war, p.Eye, (disc.Middle + Vector3.up * (RangeTarget.DiscSize + 0.15f) - p.Eye).normalized, 60f, out _) != disc && Shooting.Trace(war, p.Eye, (disc.Middle + Vector3.up * (RangeTarget.DiscSize - 0.15f) - p.Eye).normalized, 60f, out _) == disc);

                // ---------- Shots left, reloading ----------
                if (s.left < s.n.shots) { p.reloadPressed = true; Run(s.n.reload + 0.2f); }
                Expect("R reloads it full", s.left == s.n.shots && !s.Reloading);
                int fired = s.fired;
                p.pitch = -60f;
                for (int i = 0; i < 3; i++) { p.shootPressed = true; war.Step(dt); }
                Expect("one click is one shot, and not faster than it can", s.fired == fired + 1 && s.left == s.n.shots - 1);
                Expect("the view jumps up a little, and smoke comes out", p.kick > 0.5f && war.look.puffs.Count > 4);
                for (int i = 0; i < s.n.shots - 1; i++) { Run(s.n.gap + 0.05f); p.shootPressed = true; war.Step(dt); }
                Expect("then it is empty", s.left == 0 && s.fired == fired + s.n.shots);
                Run(0.6f);
                p.shootPressed = true;
                war.Step(dt);
                Expect("then it reloads by itself, and can't shoot meanwhile", s.Reloading && s.fired == fired + s.n.shots && war.hud.shots.text == "Reloading");
                Run(s.n.reload);
                Expect("and is full again", s.left == s.n.shots && war.hud.shots.text == $"{s.n.shots} / {s.n.shots}");
                p.hidePressed = true;
                Run(0.5f);
                Expect("H puts the gun away", p.gunAway && !war.hands.gun.gameObject.activeSelf && war.hud.shots.text.Contains("take out"));
                p.shootPressed = true;
                Run(0.5f);
                Expect("a click takes it out again without a shot", !p.gunAway && war.hands.gun.gameObject.activeSelf && s.left == s.n.shots);
                p.squadPressed = true;
                Run(0.1f);
                p.squadPressed = true;
                Run(0.1f);
                p.punchPressed = true;
                Run(0.1f);
                p.mapPressed = true;
                war.Step(dt);
                Expect("M shows the sea map; away from the boat only to look", war.map.IsOpen && war.map.sail.All(b => !b.gameObject.activeSelf));
                war.map.Close();
                Expect("the keys that were used are no longer listed", war.hud.tips.Count == 0);

                // ---------- What stops a shot ----------
                var tree = war.island.obstacles.Where(o => o.tree && Island.Depth(o.at.x, o.at.y) < -0.2f).OrderBy(o => (new Vector3(o.at.x, 0f, o.at.y) - war.startAt).sqrMagnitude).First();
                Vector3 trunk = war.Ground(new Vector3(tree.at.x, 0f, tree.at.y)) + Vector3.up, beside = trunk + (war.startAt - trunk).normalized * 3f;
                Expect("a trunk stops it", Shooting.Trace(war, beside, (trunk - beside).normalized, 30f, out var end) == null && (end - trunk).magnitude < tree.radius + 0.3f);
                var hutMiddle = war.hutAt + Vector3.up;
                var before = war.hutAt + war.hutTurn * Vector3.forward * 5f + Vector3.up;
                Shooting.Trace(war, before, (hutMiddle - before).normalized, 30f, out end);
                Expect("a hut stops it", (end - before).magnitude < 5f);
                Shooting.Trace(war, p.Eye, Vector3.down, 30f, out end);
                Expect("the ground stops it", Mathf.Abs(end.y - Island.Height(end.x, end.z)) < 0.05f);
                Run(2.2f);
                float jump = show.folk.Min(f => f.since);
                war.Bang(friend.at + Vector3.right * 2f + Vector3.up, friend.at + Vector3.right * 9f);
                Run(0.25f);
                Expect("a villager close by jumps, and nothing worse", jump > 0.1f && friend.since < 0.5f && friend.body.transform.position.y > friend.at.y + 0.1f && friend.body.gameObject.activeSelf);

                // ---------- Pausing ----------
                war.pause.Open();
                was = p.transform.position;
                float then = war.day.time;
                Run(0.5f, () => p.move = Vector2.up);
                Expect("paused, everything stands still", p.transform.position == was && war.day.time == then && Time.timeScale == 0f);
                Expect("on its own there is no village to go back to", !war.pause.more[0].gameObject.activeSelf);
                war.pause.Escape();
                p.LetGo();
                Run(0.2f);
                Expect("Esc goes on", !war.Paused && Time.timeScale == 1f && war.day.time > then);

                // ---------- The village's wall, a bridge, its huts ----------
                var tribe = OpenTribeStage();
                BigVillage(tribe);
                tribe.ToWar(true);
                var (data, _) = StageHandoff.TakeWar();
                var fire = tribe.home.at;
                var ring = new TribeSave.SavedBuilding { kind = (int)BuildingKind.Wall, at = fire, far = fire + Vector3.right * 30f, progress = 1f, gates = new List<float> { 0f }, yaw = -1f };
                data.tribe.buildings.RemoveAll(b => b.kind == (int)BuildingKind.Wall || b.kind == (int)BuildingKind.Bridge);
                data.tribe.buildings.Add(ring);
                // (A bridge over the deep water off the beach, only for this check.)
                Island.Use(data.map);
                Vector3 shore = default, off = default;
                for (int a = 0; a < 72 && off == default; a++)
                {
                    var d = Quaternion.Euler(0f, a * 5f, 0f) * Vector3.forward;
                    for (float r = 40f; r < 200f; r += 1f)
                    {
                        Vector3 q = fire + d * r, o = q + d * 28f;
                        if (Island.Depth(q.x, q.z) < -0.15f && Island.Depth(q.x, q.z) > -0.8f && Island.Depth(o.x, o.z) > 1.4f && Island.Depth((q + d * 17f).x, (q + d * 17f).z) > Island.WadeDepth + 0.3f) { shore = q; off = o; break; }
                    }
                }
                bool sea = off != default;
                shore.y = Island.Height(shore.x, shore.z) + 0.05f;
                off.y = shore.y;
                data.tribe.buildings.Add(new TribeSave.SavedBuilding { kind = (int)BuildingKind.Bridge, at = shore, far = off, progress = 1f, gates = new List<float>(), yaw = -1f });
                war = OpenOutside(null, 0, data);
                p = war.player;
                s = war.shooting;
                Expect($"in a whole village there is room for the targets, too ({war.Targets.Count})", war.Targets.Count >= 7);
                Expect("the wall and the bridge stand", war.finder.walls.Count > 20 && war.finder.bridges.Count == 1 && sea);
                int through = 0, reached = 0;
                for (int a = 30; a < 330; a += 15)
                {
                    float rad = a * Mathf.Deg2Rad;
                    var way = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                    var from = war.Ground(fire + way * 26f);
                    if (!war.Free(from, 0.8f)) continue;
                    p.LetGo();
                    p.Stand(from, Quaternion.LookRotation(way).eulerAngles.y);
                    Run(3f, () => { p.move = Vector2.up; p.jumpPressed |= p.grounded; });
                    float r = Vector3.ProjectOnPlane(p.transform.position - fire, Vector3.up).magnitude;
                    if (r > 30.2f) through++;
                    if (r > 28f) reached++;
                }
                Expect($"nobody gets through the village's wall ({reached} tries reached it), not even jumping", through == 0 && reached >= 4);
                var gap = war.finder.walls[war.finder.walls.Count / 2];
                Vector3 mid = war.Ground((gap.a + gap.b) * 0.5f), outward = Vector3.ProjectOnPlane(mid - fire, Vector3.up).normalized, low = war.Ground(mid - outward * 3f) + Vector3.up * 0.9f;
                Shooting.Trace(war, low, Vector3.ProjectOnPlane(mid - low, Vector3.up).normalized, 20f, out end);
                bool stops = (end - low).magnitude < 4f;
                Shooting.Trace(war, low + Vector3.up * 3f, outward, 6f, out end);
                Expect("it stops shots, and one can shoot over it", stops && (end - low - Vector3.up * 3f).magnitude > 5f);
                p.LetGo();
                p.Stand(shore + (off - shore).normalized * 0.5f, Quaternion.LookRotation(off - shore).eulerAngles.y);
                float lowest = 9f;
                Run(28f / p.TopSpeed + 2f, () => { p.move = Vector3.Distance(p.transform.position, off) > 1f ? Vector2.up : Vector2.zero; lowest = Mathf.Min(lowest, p.transform.position.y); });
                Expect("it walks over a bridge above deep water", Vector3.Distance(p.transform.position, off) < 1.6f && lowest > shore.y - 0.2f && Island.Depth(p.transform.position.x, p.transform.position.z) > 1.4f);
                Run(2f, () => p.move = Vector2.right);
                Expect($"and doesn't fall off its side into it (water {Island.Depth(p.transform.position.x, p.transform.position.z):0.0} m deep there)", Island.Depth(p.transform.position.x, p.transform.position.z) > Island.WadeDepth && war.finder.OnBridge(p.transform.position.x, p.transform.position.z, out _));

                // ---------- Every kind of chief ----------
                foreach (var (name, design, grip) in WarChiefs())
                {
                    war = OpenOutside(design);
                    p = war.player;
                    var want = grip == Discovery.Grip.Arms ? GunHands.Grip.Arms : grip == Discovery.Grip.FrontFeet ? GunHands.Grip.FrontFeet : GunHands.Grip.Shoulder;
                    float slip = 0f;
                    void Look() { for (int i = 0; i < 2; i++) { var (hand, place) = war.hands.Hold(i); slip = Mathf.Max(slip, Vector3.Distance(hand, place)); } }
                    Run(1f, Look);
                    Run(0.7f, () => { p.aimHeld = true; Look(); });
                    p.shootPressed = true;
                    Run(0.5f, Look);
                    p.LetGo();
                    p.reloadPressed = true;
                    Run(1.8f, Look);
                    int drawn = war.hands.body.GetComponentsInChildren<Renderer>().Count(r => r.enabled), rest = war.hands.body.GetComponentsInChildren<Renderer>(true).Length;
                    Expect($"{name}: holds the gun ({want}, at most {slip:0.00} off), and only those limbs are drawn ({drawn} of {rest} pieces)", war.hands.grip == want && slip < 0.03f && (want == GunHands.Grip.Shoulder ? drawn == 0 : drawn >= 2 && drawn < rest));
                }

                // ---------- Other islands ----------
                int good = 0, tried = 0;
                var bad = new List<string>();
                for (int i = 1; tried < 6 && i < 400; i++)
                {
                    int map = i * 7717;
                    Island.Use(map);
                    if (!Island.Whole(out _)) continue;
                    tried++;
                    war = OpenOutside(null, map);
                    war.Step(dt);
                    if (war.Targets.Count >= 7 && war.Free(war.startAt, 0.5f)) good++;
                    else bad.Add($"{map}: {war.Targets.Count}");
                }
                Expect($"on other islands there is room for the targets as well ({good} of {tried}{string.Concat(bad.Select(b => ", " + b))})", tried == 6 && good == tried);

                // ---------- How long a step takes ----------
                war = OpenOutside();
                p = war.player;
                Run(0.5f);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 300; i++) { p.move = Vector2.up; p.look = new Vector2(6f, 0f); p.shootPressed = true; war.Step(dt); }
                float ms = (float)watch.Elapsed.TotalMilliseconds / 300f;
                Expect($"a step takes under 5 ms ({ms:0.0})", ms < 5f);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] first person check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: building guns. From the discovery's card to the maker; a gun without a needed part can't leave; each part has a
        /// good and a bad side; dragging, sliding, turning, sizing, taking off, undo and paint; padlocks; each type is carried and
        /// shoots in its own way; the workbench outside; every kind of chief holds every type; saved and loaded.
        [MenuItem("Spork/Check Gun Maker")]
        public static void CheckGunMaker()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            GunParts.AllOpen = true;
            try
            {
                // ---------- The parts ----------
                Expect("there are 28 parts, four of each kind, and 14 to begin with", GunParts.All.Length == 28 && GunParts.Slots.All(s => GunParts.All.Count(p => p.slot == s.slot) == 4) && GunParts.All.Count(p => p.start) == 14);
                Expect("every kind has some to begin with", GunParts.Slots.All(s => GunParts.All.Any(p => p.slot == s.slot && p.start)));
                var oneSided = new List<string>();
                foreach (var part in GunParts.All.Where(p => p.slot != GunSlot.Charm))
                    foreach (GunType t in System.Enum.GetValues(typeof(GunType)))
                    {
                        var bare = new GunDesign { type = t };
                        GunNumbers a = bare.Numbers();
                        bare.Put(part.id);
                        GunNumbers b = bare.Numbers();
                        bool good = false, worse = false;
                        foreach (GunStat s in System.Enum.GetValues(typeof(GunStat))) { float d = (b.Of(s) - a.Of(s)) * (GunParts.MoreIsGood(s) ? 1f : -1f); good |= d > 1e-4f; worse |= d < -1e-4f; }
                        if (!good || !worse) oneSided.Add(part.id + " on " + t);
                    }
                Expect("every part makes something better and something worse" + string.Concat(oneSided.Select(x => " (not " + x + ")")), oneSided.Count == 0);
                Expect("charms change nothing", GunParts.All.Where(p => p.slot == GunSlot.Charm).All(p => p.does.Length == 0));
                var small = new GunDesign(); small.Put("long").size = GunDesign.Small;
                var big = new GunDesign(); big.Put("long").size = GunDesign.Big;
                Expect("a bigger part does more, good and bad", big.Numbers().reach > small.Numbers().reach && big.Numbers().weight > small.Numbers().weight);

                // ---------- Into the maker ----------
                AutoSave.On = false;
                Random.InitState(5);
                var war = OpenWarStage();
                for (float t = 0f; t < 2f; t += dt) war.discovery.Step(dt, t > 0.1f);
                war.discovery.makeButton.onClick.Invoke();
                var m = war.maker;
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                Run(0.2f);
                Expect("the card's button opens the maker, with a bare pistol", war.Making && m.canvas.enabled && m.type == GunType.Pistol && m.Design.parts.Count == 0);
                m.doneButton.onClick.Invoke();
                Run(0.1f);
                Expect("it can't leave, and the help line says why: " + m.Tip, war.Making && !war.Walking && m.Tip.Contains("a barrel, a grip and something for the powder"));

                // ---------- The mouse ----------
                Vector2 Screen(Vector3 p) => war.cam.WorldToScreenPoint(p);
                Vector2 On(Vector3 local) => Screen(m.body.transform.TransformPoint(local));
                Vector2 last = default;
                void Hold(Vector2 at, bool ui = false, bool press = false, float wheel = 0f) { m.Mouse(at, ui, press, true, wheel, at - last, dt); last = at; war.Step(dt); }
                void Off(Vector2 at, bool ui = false, float wheel = 0f) { m.Mouse(at, ui, false, false, wheel, Vector2.zero, dt); last = at; war.Step(dt); }
                Transform TileOf(string id) => m.canvas.transform.Find("Shelf/tiles/" + id);
                void Press(string id) => UnityEngine.EventSystems.ExecuteEvents.Execute(TileOf(id).gameObject, new UnityEngine.EventSystems.PointerEventData(null), UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                Expect("the barrels lie on the shelf, the other parts don't", TileOf("long").gameObject.activeInHierarchy && !TileOf("bone").gameObject.activeInHierarchy);
                Press("long");
                Hold(On(new Vector3(0f, 0.9f, 0.2f)));
                Off(On(new Vector3(0f, 0.9f, 0.2f)));
                Expect("a part let go far from the gun isn't put on", m.Design.parts.Count == 0 && m.Held == null);
                Press("long");
                Hold(On(new Vector3(0f, 0.3f, 0.3f)));
                Hold(On(new Vector3(0f, 0.08f, 0.3f)));
                Off(On(new Vector3(0f, 0.08f, 0.3f)));
                Expect("dragged onto the gun it is", m.Design.In(GunSlot.Barrel)?.id == "long" && m.body.models.Count == 1);
                Press("short");
                Off(Vector2.zero, true);
                Expect("a click does it as well, and it takes the other one's place", m.Design.In(GunSlot.Barrel).id == "short" && m.Design.parts.Count == 1);
                m.folderButtons[1].onClick.Invoke();
                Expect("the folders open", TileOf("bone").gameObject.activeInHierarchy && !TileOf("long").gameObject.activeInHierarchy);
                m.Put(GunParts.Get("stick"));
                m.Finish();
                Expect("with only the powder missing it still can't leave", war.Making && m.Design.Missing() == "something for the powder");
                m.Put(GunParts.Get("jar"));
                m.Put(GunParts.Get("feather"));
                Run(0.1f);

                Vector2 PartOn(GunSlot slot) => Screen(m.body.models.First(x => x.part.Def.slot == slot).model.GetComponentsInChildren<Renderer>().Select(r => r.bounds.center).Aggregate(Vector3.zero, (a, b) => a + b) / m.body.models.First(x => x.part.Def.slot == slot).model.GetComponentsInChildren<Renderer>().Length);
                var jar = PartOn(GunSlot.Powder);
                Off(jar);
                Expect("the cursor finds the jar on the gun, and the help line says what to do", m.Hover?.id == "jar" && m.Tip == GunMaker.TurnHelp);
                float along = m.Design.In(GunSlot.Powder).along;
                Vector2 forth = (On(new Vector3(0f, 0f, 0.03f)) - On(Vector3.zero)), up = On(new Vector3(0f, 0.08f, 0f)) - On(Vector3.zero);
                Hold(jar, false, true);
                Hold(jar + forth);
                Off(jar + forth);
                Expect("dragged forward it slides forward", m.Design.In(GunSlot.Powder).along > along + 0.1f && m.Design.In(GunSlot.Powder).turn == 0f);
                m.undoButton.onClick.Invoke();
                Run(dt);
                Expect("Undo puts it back", Mathf.Abs(m.Design.In(GunSlot.Powder).along - along) < 0.001f && m.Design.parts.Count == 4);
                jar = PartOn(GunSlot.Powder);
                Off(jar);
                Hold(jar, false, true);
                Hold(jar + up);
                Off(jar + up);
                Expect("dragged up it turns round the gun", m.Design.In(GunSlot.Powder).turn > 20f);
                m.undoButton.onClick.Invoke();
                Run(dt);
                jar = PartOn(GunSlot.Powder);
                Off(jar);
                for (int i = 0; i < 30; i++) Off(jar, false, 1f);
                float size = m.Design.In(GunSlot.Powder).size;
                Expect("scrolling makes it bigger, but not too big", size > 1.3f && size <= GunDesign.Big);
                for (int i = 0; i < 60; i++) { jar = PartOn(GunSlot.Powder); Off(jar, false, -1f); }
                Expect("and smaller, but not too small", m.Design.In(GunSlot.Powder).size < 0.75f && m.Design.In(GunSlot.Powder).size >= GunDesign.Small);
                m.undoButton.onClick.Invoke();
                Run(dt);
                Expect("one run of scrolling is one step to undo", Mathf.Abs(m.Design.In(GunSlot.Powder).size - 1f) < 0.001f);
                var feather = PartOn(GunSlot.Charm);
                Off(feather);
                Hold(feather, false, true);
                Hold(On(new Vector3(0f, -0.7f, 0f)));
                Expect("dragged away, the help line says it comes off", m.Tip == GunMaker.OffHelp);
                Off(On(new Vector3(0f, -0.7f, 0f)));
                Expect("and it does", m.Design.In(GunSlot.Charm) == null && m.Design.In(GunSlot.Powder) != null);
                float yaw = m.yaw;
                Vector2 empty = On(new Vector3(0f, 0.6f, 0f));
                Hold(empty, false, true);
                Hold(empty + Vector2.right * 80f);
                Off(empty);
                Expect("dragging the background turns the gun", Mathf.Abs(m.yaw - yaw) > 10f);
                var blue = new Color(0.36f, 0.5f, 0.86f);
                m.PaintIt(blue, false);
                m.PaintIt(blue, true);
                Expect("it can be painted", m.Design.a == blue && m.Design.b == blue);

                // ---------- Padlocks ----------
                GunParts.AllOpen = false;
                m.OpenFolder(0);
                Expect("parts you haven't found have a padlock and can't be put on", TileOf("wide").Find("Padlock").gameObject.activeSelf && !TileOf("long").Find("Padlock").gameObject.activeSelf && !m.Put(GunParts.Get("wide")) && m.Design.In(GunSlot.Barrel).id == "short");
                for (int i = 0; i < 20; i++) m.Surprise();
                Expect("Surprise makes finished guns, only of parts you have", m.Design.Finished && m.Design.parts.All(x => x.Def.start));
                war.data.war.gunParts.Add("wide");
                m.OpenFolder(0);
                Expect("a found one can", !TileOf("wide").Find("Padlock").gameObject.activeSelf && m.Put(GunParts.Get("wide")));
                GunParts.AllOpen = true;

                // ---------- Out with it ----------
                m.doneButton.onClick.Invoke();
                PassStory(war);
                Run(0.3f);
                var p = war.player;
                Expect("with a finished gun it goes outside, with that gun", war.Walking && !war.Making && !m.canvas.enabled && war.hands.model.design == war.data.war.Gun && war.data.war.Gun.In(GunSlot.Barrel).id == "wide" && war.hands.model.models.Count == war.data.war.Gun.parts.Count && war.shooting.left == war.data.war.Gun.Numbers().shots);
                Expect("it is morning there, and the workbench stands near by", war.day.time < 0.1f && (war.bench.position - war.startAt).magnitude < 8f && !war.AtBench | (war.bench.position - war.startAt).magnitude < 2.4f);
                float bench = 9f;
                p.Stand(war.startAt, 0f);
                LookAt(war, war.bench.position + Vector3.up);
                Run(3f, () => { p.move = Vector2.up; bench = Mathf.Min(bench, Vector3.ProjectOnPlane(p.transform.position - war.bench.position, Vector3.up).magnitude); });
                p.LetGo();
                Expect($"one can walk up to the bench ({bench:0.0} m) but not through it, and the screen says what E does", war.AtBench && bench > 0.55f && war.hud.prompt.text.Contains("change your gun"));
                float time = war.day.time;
                p.usePressed = true;
                war.Step(dt);
                Expect("E opens the maker", war.Making && !war.hud.canvas.enabled && !war.hands.gameObject.activeSelf);

                // ---------- Each type in its own way ----------
                foreach (GunType t in System.Enum.GetValues(typeof(GunType)))
                {
                    if (!war.Making) { time = war.day.time; war.OpenMaker(); }
                    m.typeButtons[(int)t].onClick.Invoke();
                    war.data.war.guns[(int)t] = GunDesign.Ready(t, war.Colour);
                    m.Choose(t);
                    Run(dt);
                    var bare = m.Design.Numbers();
                    Expect($"{GunDesign.NameOf(t)}: the bars are between empty and full", Enumerable.Range(0, 6).All(i => bare.Bar(i) > 0.02f && bare.Bar(i) < 1f));
                    m.Finish();
                    Run(0.5f);
                    var s = war.shooting;
                    Expect($"{GunDesign.NameOf(t)}: carried outside, loaded, at the same time of day as before", !war.Making && war.hands.model.design.type == t && s.left == s.n.shots && Mathf.Abs(war.day.time - time) < 0.02f && war.hud.canvas.enabled);
                    p.Stand(war.startAt, war.startFacing);
                    p.pitch = -50f;
                    int fired = s.fired;
                    p.shootPressed = p.shootHeld = true;
                    Run(1f, () => p.shootHeld = true);
                    p.LetGo();
                    int shot = s.fired - fired;
                    Expect($"{GunDesign.NameOf(t)}: holding the button for a second shoots {shot} times", t == GunType.Fast ? shot >= 9 && shot <= 13 : shot == 1);
                    Run(0.2f + s.n.reload * 2f, () => p.reloadPressed = s.left < s.n.shots && !s.Reloading);
                    Expect($"{GunDesign.NameOf(t)}: reloaded in its time", s.left == s.n.shots);
                    // At the nearest disc.
                    var disc = war.Targets.First(x => x.kind == RangeTarget.Kind.Disc);
                    Run(3f);
                    Run(0.6f, () => { p.aimHeld = true; LookAt(war, disc.Middle); });
                    float wide = war.cam.fieldOfView;
                    Vector2 mouth = war.cam.WorldToViewportPoint(war.hands.muzzle.position);
                    p.shootPressed = true;
                    war.Step(dt);
                    float far = (disc.Middle - p.Eye).magnitude, full = s.n.damage * s.n.pellets;
                    Expect($"{GunDesign.NameOf(t)}: aimed at a disc {far:0} m away it does {s.lastDamage:0} of {full:0} damage (view {wide:0}°)", s.lastHit == disc && s.lastDamage > full * (t == GunType.Shotgun ? 0.3f : 0.95f) && s.lastDamage <= full + 0.01f && war.hud.damage.text == Mathf.RoundToInt(s.lastDamage).ToString());
                    Expect($"{GunDesign.NameOf(t)}: looking along it, the view isn't blocked", mouth.y < 0.49f && Mathf.Abs(mouth.x - 0.5f) < 0.02f);
                    p.LetGo();
                    Run(0.3f);
                }
                GunNumbers Of(GunType t) => GunDesign.Ready(t, Color.white).Numbers();
                Expect("the sniper reaches furthest and hits hardest, the shotgun least far; the submachine gun is the fastest, the pistol the quietest",
                    Of(GunType.Sniper).reach > Of(GunType.Pistol).reach && Of(GunType.Pistol).reach > Of(GunType.Fast).reach && Of(GunType.Fast).reach > Of(GunType.Shotgun).reach && Of(GunType.Sniper).damage > 60f
                    && Of(GunType.Fast).gap < 0.12f && Of(GunType.Pistol).loud < Of(GunType.Fast).loud && Of(GunType.Sniper).loud > Of(GunType.Shotgun).loud);
                Expect("beyond its reach a gun does less and less damage, down to a third", Of(GunType.Shotgun).DamageAt(5f) == Of(GunType.Shotgun).damage && Of(GunType.Shotgun).DamageAt(20f) < Of(GunType.Shotgun).damage * 0.75f && Of(GunType.Shotgun).DamageAt(500f) > Of(GunType.Shotgun).damage * 0.32f);

                // ---------- Every chief, every type, any parts ----------
                foreach (var (name, design, _) in WarChiefs())
                {
                    war = OpenOutside(design);
                    p = war.player;
                    float slip = 0f, blocked = 0f;
                    for (int i = 0; i < 12; i++)
                    {
                        var t = (GunType)(i % 4);
                        war.OpenMaker();
                        war.maker.Choose(t);
                        war.maker.Surprise();
                        war.maker.Finish();
                        void Look() { for (int k = 0; k < 2; k++) { var (hand, place) = war.hands.Hold(k); slip = Mathf.Max(slip, Vector3.Distance(hand, place)); } }
                        Run(0.4f, Look);
                        Run(0.4f, () => { p.aimHeld = true; Look(); });
                        blocked = Mathf.Max(blocked, war.cam.WorldToViewportPoint(war.hands.muzzle.position).y);
                        p.shootPressed = true;
                        Run(0.3f, Look);
                        p.LetGo();
                        p.reloadPressed = true;
                        Run(0.8f, Look);
                    }
                    Expect($"{name}: its hands stay on twelve guns of any parts (at most {slip:0.00} off), and it can see over them ({blocked:0.00})", slip < 0.05f && blocked < 0.49f);
                }

                // ---------- Saved ----------
                AutoSave.On = true;
                var data = WarStageGame.OnItsOwn(0);
                data.war.discovered = true;
                StageHandoff.StoreWar(data, false);
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("seen the discovery but no gun: it starts in the maker", war.Making);
                war.maker.Choose(GunType.Shotgun);
                war.maker.Surprise();
                war.maker.PaintIt(blue, true);
                string made = JsonUtility.ToJson(war.maker.Design);
                war.maker.Finish();
                Expect("leaving the maker saves the gun", JsonUtility.ToJson(SaveGame.Read().war.Gun) == made && SaveGame.Read().war.carried == (int)GunType.Shotgun);
                PassStory(war);
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                war.Step(dt);
                Expect("Continue: outside, with the same gun", war.Walking && JsonUtility.ToJson(war.hands.model.design) == made);

                // ---------- Speed ----------
                war.OpenMaker();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 50; i++) war.maker.body.Build(war.maker.Design);
                float ms = (float)watch.Elapsed.TotalMilliseconds / 50f;
                Expect($"building the model again while dragging takes under 5 ms ({ms:0.0})", ms < 5f);
            }
            finally { GunParts.AllOpen = false; AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] gun maker check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the gun maker and of the four types outside (102a and on).
        public static void RenderGunPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "102*.png")) File.Delete(f);
            GunParts.AllOpen = true;
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(5);
                var war = OpenWarStage();
                int n = 0;
                for (float t = 0f; t < 2f; t += dt) war.discovery.Step(dt, t > 0.1f);
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Shoot(string what, Canvas c)
                {
                    UiKit.CaptureWith(c, war.cam);
                    Canvas.ForceUpdateCanvases();
                    string file = Path.Combine(outDir, $"102{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { if (!war.Making) war.Tidy(0f); Render(war.cam, file); }
                    c.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                Shoot("card", war.discovery.canvas);
                war.OpenMaker();
                var m = war.maker;
                Run(0.1f);
                Shoot("bare", m.canvas);
                // Every part from close by, two sheets.
                const int cell = 400;
                for (int sheet = 0; sheet < 2; sheet++)
                {
                    var all = GunParts.All.Skip(sheet * 16).Take(16).ToList();
                    var big = new Texture2D(cell * 4, cell * ((all.Count + 3) / 4), TextureFormat.RGB24, false);
                    for (int i = 0; i < all.Count; i++)
                    {
                        var photo = GunMaker.Photo(all[i], cell);
                        RenderTexture.active = photo;
                        big.ReadPixels(new Rect(0f, 0f, cell, cell), i % 4 * cell, big.height - (i / 4 + 1) * cell);
                        RenderTexture.active = null;
                        Object.DestroyImmediate(photo);
                    }
                    big.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, $"102z-parts-{sheet + 1}.png"), big.EncodeToPNG());
                    Object.DestroyImmediate(big);
                }
                foreach (var id in new[] { "long", "wrapped", "jar", "plank", "ring", "crown", "feather" }) m.Put(GunParts.Get(id));
                Run(0.1f);
                Shoot("pistol", m.canvas);
                m.Choose(GunType.Sniper);
                foreach (var id in new[] { "long", "bone", "pouch", "cushion", "crystal", "stones", "tooth" }) m.Put(GunParts.Get(id));
                m.OpenFolder(4);
                Run(0.1f);
                Shoot("sniper", m.canvas);
                m.Choose(GunType.Shotgun);
                foreach (var id in new[] { "twin", "stick", "ember", "horn", "teeth", "trumpet", "bell" }) m.Put(GunParts.Get(id));
                m.OpenFolder(2);
                Run(0.1f);
                Shoot("shotgun", m.canvas);
                m.Choose(GunType.Fast);
                foreach (var id in new[] { "wide", "shell", "drum", "hoop", "stalks", "moss", "flower" }) m.Put(GunParts.Get(id));
                m.OpenFolder(GunMaker.Paint);
                m.yaw = 60f;
                m.pitch = 18f;
                Run(0.1f);
                Shoot("fast", m.canvas);
                GunParts.AllOpen = false;
                m.OpenFolder(5);
                Run(0.1f);
                Shoot("padlocks", m.canvas);
                GunParts.AllOpen = true;
                m.Finish();
                PassStory(war);
                Run(1.5f);
                for (int i = 0; i < 4; i++)
                {
                    war.OpenMaker();
                    m.Choose((GunType)i);
                    m.Finish();
                    war.player.Stand(war.startAt, war.startFacing);
                    Run(1f);
                    Shoot("outside-" + (GunType)i, war.hud.canvas);
                    var disc = war.Targets.First(t => t.kind == RangeTarget.Kind.Disc);
                    Run(0.6f, () => { war.player.aimHeld = true; LookAt(war, disc.Middle); });
                    if (i == 2) { war.player.shootPressed = true; war.Step(dt); war.Step(dt); }
                    Shoot("aim-" + (GunType)i, war.hud.canvas);
                    war.player.LetGo();
                }
                LookAt(war, war.bench.position + Vector3.up * 0.6f);
                Run(0.6f, () => war.player.move = Vector2.up);
                war.player.LetGo();
                Run(0.3f);
                Shoot("bench", war.hud.canvas);
                war.shooting.left = 5;
                war.player.reloadPressed = true;
                Run(0.75f);
                Shoot("reload", war.hud.canvas);
                war = OpenOutside(WarChiefs().First(c => c.grip == Discovery.Grip.Arms).design, 0, null, GunType.Sniper);
                Run(1f);
                Shoot("arms", war.hud.canvas);
            }
            finally { GunParts.AllOpen = false; SaveGame.pathOverride = null; Island.Use(0); }
        }

        /// Pictures of walking outside in first person (101a and on).
        public static void RenderWalkPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "101*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(5);
                var tribe = OpenTribeStage();
                BigVillage(tribe);
                tribe.ToWar(true);
                var (data, _) = StageHandoff.TakeWar();
                int n = 0;
                WarStageGame war = OpenOutside(null, 0, data);
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Shoot(string what)
                {
                    UiKit.CaptureWith(war.hud.canvas, war.cam);
                    Canvas.ForceUpdateCanvases();
                    war.Tidy(0f);
                    string file = Path.Combine(outDir, $"101{(char)('a' + n++)}-{what}.png");
                    Render(war.cam, file);
                    war.Tidy(0f);
                    Render(war.cam, file);
                    war.hud.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                var p = war.player;
                Run(1.5f);
                Shoot("start");
                var disc = war.Targets.First(t => t.kind == RangeTarget.Kind.Disc);
                Run(0.6f, () => { p.aimHeld = true; LookAt(war, disc.Middle); });
                Shoot("aim");
                p.shootPressed = true;
                war.Step(dt);
                war.Step(dt);
                Shoot("shot");
                Run(1f, () => { p.aimHeld = true; LookAt(war, war.Ground(disc.Middle + Vector3.right * 1.4f) + Vector3.back * 2f); });
                p.shootPressed = true;
                war.Step(dt);
                Run(0.1f);
                Shoot("shot-in-the-ground");
                Run(0.35f);
                Shoot("disc-down");
                p.LetGo();
                var jar = war.Targets.First(t => t.kind == RangeTarget.Kind.Jar);
                Run(0.5f, () => LookAt(war, jar.Middle));
                for (int i = 0; i < 6 && jar.hits == 0; i++) { Run(0.4f, () => LookAt(war, jar.Middle)); p.shootPressed = true; war.Step(dt); }
                Run(0.08f);
                Shoot("jar");
                p.reloadPressed = true;
                Run(0.8f);
                Shoot("reload");
                Run(1.2f);
                Run(0.5f, () => { p.move = Vector2.up; p.runHeld = true; });
                Shoot("run");
                p.LetGo();
                p.Stand(war.startAt, 0f);
                LookAt(war, war.hutAt + Vector3.up * 1.5f);
                Run(0.5f);
                Shoot("hut");
                var friend = war.discovery.folk[0];
                p.Stand(friend.at + (war.fireAt - friend.at).normalized * 2.4f, 0f);
                LookAt(war, friend.at + Vector3.up * 0.8f);
                Run(1.5f);
                Shoot("villager");
                // In the high grass, standing and ducking.
                var wild = war.startAt;
                for (int i = 0; i < 400; i++) { var q = war.Ground(war.fireAt + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (24f + i * 0.1f)); if (LandLook.BakedGrass(q.x, q.z) > 0.95f && war.Free(q, 2f)) { wild = q; break; } }
                p.Stand(wild, Quaternion.LookRotation(war.fireAt - wild).eulerAngles.y);
                Run(0.4f);
                Shoot("grass");
                Run(0.5f, () => p.duckHeld = true);
                Shoot("duck");
                p.LetGo();
                p.Stand(war.startAt, war.startFacing);
                war.day.time = 0.75f;
                Run(0.5f);
                Shoot("night");
                foreach (var (name, design, grip) in WarChiefs().Skip(1))
                {
                    war = OpenOutside(design);
                    p = war.player;
                    Run(1.5f);
                    Shoot(name.Replace(' ', '-'));
                    Run(0.6f, () => p.aimHeld = true);
                    Shoot(name.Replace(' ', '-') + "-aim");
                    p.LetGo();
                }
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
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

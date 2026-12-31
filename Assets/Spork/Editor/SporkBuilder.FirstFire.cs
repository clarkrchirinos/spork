using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The checks and pictures of how the tribe stage begins, and of saving it.
    public static partial class SporkBuilder
    {
        /// Opens a scene and starts it just as the game does.
        static T StartStage<T>(string scene) where T : MonoBehaviour
        {
            ReleaseUiInput();
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<T>();
            Random.InitState(5);
            typeof(T).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(game, null);
            if (game is Spork.ModernWarStage.ModernWarGame modern && !plainBooks) Fill(modern);
            return game;
        }

        /// Presses Continue on the main menu (checking that it can be pressed), and says which scene it opens and what it said.
        static (string scene, string words) PressContinue()
        {
            ReleaseUiInput();
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            var menu = Object.FindAnyObjectByType<Spork.Menu.MainMenu>();
            menu.Build();
            string words = menu.saveInfo.text;
            if (!menu.continueGame.interactable) return (null, words);
            menu.continueGame.onClick.Invoke();
            return (Spork.Menu.MainMenu.LastLoad, words);
        }

        /// Check: a saved creature with a full brain bar goes on to the hilltop, the creator and the tribe stage, taking its
        /// looks, DNA, island and pack along; the night of the first fire: the branch, the campfire, four others and the pack out
        /// of the dark, dawn; then the game, with nobody having a job yet. Skipping it ends up the same. Pictures 80.
        [MenuItem("Spork/Check First Fire")]
        public static void CheckFirstFire()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            SaveGame.pathOverride = TestSavePath(true);
            StageHandoff.TakeTribe();
            float shadows = -1f;
            try
            {
                // A creature with a full brain bar, saved on some island with two friends in its pack.
                ReleaseUiInput();
                EditorSceneManager.OpenScene(CreatureScenePath, OpenSceneMode.Single);
                var land = Object.FindAnyObjectByType<CreatureStageGame>();
                land.BuildWorld(3 * 7717);
                land.design.name = "Sparky";
                land.dna = 41;
                land.xp = Brain.Total;
                var nest = land.wild.nests.First(n => n.entry.kind == CreatureKind.Calm && n.members.Count >= 2);
                foreach (var m in nest.members.Take(2)) { m.friend = true; land.wild.Invite(m); }
                string friend = nest.entry.design.name;
                Expect("it is saved", land.Save());

                var opened = PressContinue();
                AutoSave.On = false;
                land = StartStage<CreatureStageGame>(CreatureScenePath);
                Expect("a saved creature with a full brain bar goes to the hilltop when continued", opened.scene == StageHandoff.CreatureScene && land.mode == CreatureStageGame.Mode.Ending && land.ending.Active && land.wild.pack.Count == 2);
                for (float t = 0f; t < 40f && !land.editor.IsOpen; t += dt) land.Step(dt);
                Expect("and then to the creator", land.editor.IsOpen && land.editor.LastTime);
                // One last change.
                land.editor.SetColor(new Color(0.9f, 0.3f, 0.5f));
                land.editor.DoneButton.onClick.Invoke();
                Expect("Light the fire! opens the tribe stage", Spork.Menu.MainMenu.LastLoad == StageHandoff.TribeScene);

                var game = StartStage<TribeStageGame>(TribeScenePath);
                shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
                var v = game.home;
                var fire = game.firstFire;
                var cam = game.view.Cam;
                float From(Member m) => new Vector2(m.Position.x - v.at.x, m.Position.z - v.at.z).magnitude;
                void Until(System.Func<bool> done, float most) { for (float t = 0f; t < most && !done(); t += dt) game.Step(dt); }
                var look = v.Chief.body.design;
                Expect("the creature came along with its name, its last change and its DNA", look.name == "Sparky" && look.bodyColor.r > 0.85f && look.bodyColor.b < 0.55f && game.dna == 41);
                Expect("on the same island, and the hand-off is used up", Island.Map == 3 * 7717 && !StageHandoff.TribeWaiting);
                Expect("the tribe begins with five just like it, one of them the chief", v.members.Count == 5 && v.members.Count(m => m.chief) == 1 && v.members.All(m => JsonUtility.ToJson(m.body.design) == JsonUtility.ToJson(look)));
                Expect("the pack came along too, and can't be hunted", game.pack != null && game.pack.members.Count == 2 && game.pack.members.All(m => m.body.design.name == friend) && !game.prey.Any(p => p.body.design.name == friend));
                Expect("it is night, there is no fire yet, and only the scene is on the screen", game.mode == TribeStageGame.Mode.FirstFire && game.day.Night == 1f && v.burning == 0f && !game.hud.Canvas.enabled && fire.canvas.enabled);
                Expect("it can't be saved until the morning", !game.Save());
                bool Seen(string name) => v.GetComponentsInChildren<MeshRenderer>().Any(r => r.transform.parent.name == name);
                Expect("no headdress, no thinking stone and no heaps of goods in the scene", !Seen("headdress") && !v.HeapsShown && !v.stone.Built && v.buildings.Count == 0 && !Seen("meat"));
                Expect("the others are far off", v.members.Where(m => !m.chief).All(m => From(m) > 9f));

                for (float t = 0f; t < 1.4f; t += dt) game.Step(dt);
                Expect("the creature comes with the burning branch in its mouth", (fire.branch.position - v.Chief.body.MouthPoint).magnitude < 0.6f * v.Chief.size && v.Chief.Walking
                    && fire.branch.lossyScale.y > 0.8f && fire.branch.Find("flames").lossyScale.y > 0.3f && v.torch.HasValue);
                Render(cam, Path.Combine(outDir, "80-first-fire-branch.png"));
                float chiefFrom = From(v.Chief);
                Until(() => fire.phase == FirstFire.Phase.Flare, 12f);
                Expect($"it lays it down by the fireplace ({From(v.Chief):0.0} m from the middle)", fire.phase == FirstFire.Phase.Flare && From(v.Chief) < chiefFrom && From(v.Chief) < 5f);
                float most = 0f;
                for (float t = 0f; t < 5f && fire.phase == FirstFire.Phase.Flare; t += dt)
                {
                    game.Step(dt);
                    if (v.burning > 1.4f && most <= 1.4f) Render(cam, Path.Combine(outDir, "80b-first-fire-flare.png"));
                    most = Mathf.Max(most, v.burning);
                }
                Expect("the campfire flares up", most > 1.4f && v.burning == 1f && fire.branch == null);
                Until(() => fire.phase == FirstFire.Phase.Dawn, 12f);
                Render(cam, Path.Combine(outDir, "80c-first-fire-round-it.png"));
                var others = v.members.Where(m => !m.chief).Concat(game.pack.members).ToList();
                Debug.Log("[Spork] distances from the fire: " + string.Join(", ", others.Select(m => From(m).ToString("0.0"))));
                Expect("four others and the pack come out of the dark and sit round it", others.Count == 6 && others.All(m => From(m) < 9f && !m.Walking && Vector3.Angle(Vector3.ProjectOnPlane(v.at - m.Position, Vector3.up), m.transform.forward) < 45f));
                for (float t = 0f; t < FirstFire.DawnTime * 0.6f; t += dt) game.Step(dt);
                Render(cam, Path.Combine(outDir, "80d-first-fire-dawn.png"));
                var before = cam.transform.position;
                Until(() => game.mode == TribeStageGame.Mode.Playing, 10f);
                Expect("now the chief has its headdress, and the goods lie there", Seen("headdress") && v.HeapsShown && Seen("meat"));
                Expect("the sun comes up, and the view rises to the one from above without a jump", game.day.Night == 0f && (cam.transform.position - before).magnitude < 25f && Vector3.Angle(cam.transform.forward, game.home.at - cam.transform.position) < 3f && cam.transform.position.y > v.at.y + 12f);
                var last = cam.transform.position;
                game.Step(dt);
                Expect("the game carries on from exactly there", (cam.transform.position - last).magnitude < 0.2f);
                Expect("it says what to do, and the screen is there", game.hud.Canvas.enabled && !fire.canvas.enabled && game.hud.tutorial.On && game.hud.tutorial.At == Spork.UI.Tutorial.Lesson.Look && game.hud.tutorial.Title == "Look around" && game.hud.tribeButton.gameObject.activeInHierarchy && game.Goal().Contains("no job") && v.CountOf(Job.None) == 4);
                Spork.UI.UiKit.CaptureWith(game.hud.Canvas, cam);
                Render(cam, Path.Combine(outDir, "80e-first-morning.png"));
                Render(cam, Path.Combine(outDir, "80e-first-morning.png"));
                game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                for (float t = 0f; t < 30f; t += dt) game.Step(dt);
                Expect("the pack stays with them", game.pack.members.All(m => From(m) < 14f));
                foreach (var job in new[] { Job.Gatherer, Job.Gatherer, Job.Builder, Job.Guard }) game.hud.jobButton[(job, 1)].onClick.Invoke();
                Expect("they can be given jobs", v.CountOf(Job.None) == 0 && v.CountOf(Job.Gatherer) == 2);
                int had = v.Count(Good.Wood) + v.Count(Good.Stone);
                for (float t = 0f; t < 90f && v.Count(Good.Wood) + v.Count(Good.Stone) == had; t += dt) game.Step(dt);
                Expect("and go to work", v.Count(Good.Wood) + v.Count(Good.Stone) > had);
                game.day.time = DayCycle.MidnightAt;
                for (float t = 0f; t < 40f; t += dt) game.Step(dt);
                Expect("at night the pack sits by the fire too", game.pack.members.All(m => From(m) < 9f && !m.Walking));

                // Skipped, on a few islands, at any moment.
                bool good = true;
                foreach (float after in new[] { 0.5f, 4f, 7f })
                {
                    StageHandoff.StoreTribe(CreatureDesign.Starter(), 5, (int)(after * 2f) * 7717, new List<SpeciesEntry> { nest == null ? null : SpeciesLibrary.All[0] });
                    game = StartStage<TribeStageGame>(TribeScenePath);
                    v = game.home;
                    for (float t = 0f; t < after; t += dt) game.Step(dt);
                    for (float t = 0f; t < Spork.UI.HoldToSkip.Hold + 0.1f; t += dt) game.firstFire.Step(dt, true);
                    good &= game.mode == TribeStageGame.Mode.Playing && v.HeapsShown && v.Chief.headdress.gameObject.activeSelf && v.burning == 1f && game.firstFire.branch == null && game.day.Night == 0f && game.hud.Canvas.enabled && game.everyone.Where(m => !m.Wild).All(m => From(m) < 10f);
                    game.Step(dt);
                }
                Expect("holding a key skips to the first morning, with everyone by the fire", good);
            }
            finally
            {
                if (shadows > 0f) TribeStageGame.SetShadows(shadows);
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                StageHandoff.TakeTribe();
                Island.Use(0);
            }
            Debug.Log("[Spork] first fire check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: Save in the pause menu writes the tribe stage, and Continue brings everything back: the creature, DNA, island,
        /// goods, everyone with their job, place and load, young ones, eggs, buildings finished and not, ideas, crossed-off pairs,
        /// what lies on the stone, the pack, the time and the view; it saves by itself; saves from the older stages still open.
        [MenuItem("Spork/Check Tribe Save")]
        public static void CheckTribeSave()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                var design = CreatureDesign.Starter();
                design.name = "Emberfoot";
                design.bodyColor = new Color(0.3f, 0.5f, 0.9f);
                var friends = SpeciesLibrary.All.Where(e => e.kind == CreatureKind.Calm).Take(3).ToList();
                ReleaseUiInput();
                EditorSceneManager.OpenScene(TribeScenePath, OpenSceneMode.Single);
                var game = Object.FindAnyObjectByType<TribeStageGame>();
                game.BuildWorld(2 * 7717);
                game.Begin(design, friends);
                game.dna = 64;
                var v = game.home;
                void Set(Good g, int n) { v.Pay((g, v.Count(g))); v.Put(g, n); }

                // A village with some of everything in it.
                foreach (var idea in new[] { Idea.Garden, Idea.Bridge, Idea.Paths, Idea.Fishing, Idea.FacePaint, Idea.Baskets }) { v.stone.found.Add(idea); v.Learned(idea); }
                void Raise(BuildingKind kind, float upTo)
                {
                    foreach (Good g in System.Enum.GetValues(typeof(Good))) Set(g, 50);
                    Vector3? at = kind == BuildingKind.Bridge ? BridgeSpot(game) : RoomFor(game, kind);
                    var b = game.buildings.Place(kind, at.Value);
                    if (game.buildings.Raise(b, Buildings.Of(kind).time * upTo)) v.Finished(b);
                }
                Raise(BuildingKind.Hut, 1.01f);
                Raise(BuildingKind.Store, 1.01f);
                Raise(BuildingKind.Gathering, 1.01f);
                Raise(BuildingKind.Fishing, 1.01f);
                Raise(BuildingKind.Garden, 1.01f);
                Raise(BuildingKind.Bridge, 1.01f);
                Raise(BuildingKind.Thinking, 1.01f);
                Raise(BuildingKind.Hut, 0.4f);
                v.buildings.Find(b => b.kind == BuildingKind.Garden).crop = 7.5f;
                Set(Good.Food, 61); Set(Good.Wood, 33); Set(Good.Stone, 22); Set(Good.Shell, 80); Set(Good.Meat, 14); Set(Good.Hide, 7); Set(Good.Fish, 9);
                v.stone.tried.Add((Thing.Fruit, Thing.Stone));
                v.stone.tried.Add((Thing.Fire, Thing.Fire));
                game.Join(v, design, Job.None).Grow(0.3f);
                v.LayEgg();
                foreach (var m in v.members) { m.Leave(); v.GiveJob(m, m.job == Job.Guard ? Job.Hunter : m.job); }
                for (int i = 0; i < 400; i++) game.Step(dt);
                Expect("two things are laid on the stone", v.stone.Begin(Thing.Fire, Thing.Meat));
                v.stone.progress = 0.35f;
                foreach (var m in v.members) m.Leave();
                var carrier = v.members.First(m => m.job == Job.Builder);
                carrier.carrying = Good.Wood;
                carrier.load = 4;
                carrier.wear.Carry(Good.Wood);
                game.day.time = 0.4f;
                game.view.LookAt(v.at + new Vector3(12f, 0f, 9f), 55f);
                game.view.Turn(40f);

                string Whole(TribeStageGame g)
                {
                    var t = new TribeSave();
                    g.home.SaveTo(t);
                    t.ideas.Sort();
                    return JsonUtility.ToJson(t, true);
                }
                string was = Whole(game);
                int beds = v.Beds, limit = v.Limit, sites = game.sites.all.Count(s => s.work == Work.Garden || s.work == Work.Build);
                var herds = game.prey.Select(p => p.body.design.name).ToList();
                var garden = v.buildings.Find(b => b.kind == BuildingKind.Garden);
                var way = new List<Vector3>();
                var bridge = v.buildings.Find(b => b.kind == BuildingKind.Bridge);

                game.pause.Open();
                Expect("Save can be pressed in the tribe stage", game.pause.saveButton.interactable && game.pause.saveButton.gameObject.activeInHierarchy);
                game.pause.saveButton.onClick.Invoke();
                Expect("it writes the game and says so", File.Exists(SaveGame.FilePath) && game.pause.savedText.text == "Game saved!");
                game.pause.Close();

                Island.Use(0);
                var (scene, words) = PressContinue();
                Expect("the main menu says Tribe stage, and whose", words.Contains("Emberfoot") && words.Contains("Tribe stage"));
                Expect("Continue opens the tribe stage", scene == StageHandoff.TribeScene && AutoSave.On);
                var again = StartStage<TribeStageGame>(TribeScenePath);
                var w = again.home;
                Expect("it carries on at once, on the same island, without the first fire", again.mode == TribeStageGame.Mode.Playing && again.hud.Canvas.enabled && !again.firstFire.canvas.enabled && Island.Map == 2 * 7717 && again.hud.toastText.text.Contains("Welcome back"));
                Expect("with the same creature and DNA", w.members.All(m => JsonUtility.ToJson(m.body.design) == JsonUtility.ToJson(design)) && again.dna == 64);
                string now = Whole(again);
                if (now != was) { var (p, q) = (was.Split('\n'), now.Split('\n')); for (int i = 0; i < Mathf.Min(p.Length, q.Length); i++) if (p[i] != q[i]) Debug.Log($"[Spork] line {i}: {p[i]} became {q[i]}"); }
                Expect("goods, members, buildings, eggs, ideas, crossed-off pairs and the stone are just as they were", now == was);
                Expect("that was a village with some of everything", w.members.Count >= 6 && w.buildings.Count == 8 && w.buildings.Count(b => b.Done) == 7 && w.stone.Built && w.eggs.Count == 1 && w.stone.found.Count == 6 && w.stone.tried.Count == 2 && w.stone.lying.HasValue);
                Expect("the buildings do what they did: beds, room, a garden to pick and one to go on building", w.Beds == beds && w.Limit == limit && w.Limit == 100 && again.sites.all.Count(s => s.work == Work.Garden || s.work == Work.Build) == sites
                    && w.buildings.All(b => (b.model.position - b.at).magnitude < 0.01f));
                Expect("the bridge can be walked on", again.finder.OnBridge((bridge.at.x + bridge.far.x) * 0.5f, (bridge.at.z + bridge.far.z) * 0.5f, out _) && again.finder.Find(bridge.at, bridge.far, way) && Length(bridge.at, way) < (bridge.far - bridge.at).magnitude * 1.2f);
                Expect("what was learned still counts: fishing, paint, paths, full baskets", again.sites.fishing && w.members.All(m => m.GetComponentsInChildren<Transform>(true).Any(t => t.name == "paint")) && w.PathPace(w.at) > 1f && w.transform.Find("paths") != null && w.Knows(Idea.Baskets));
                Expect("whoever carried something still does", w.members.Any(m => m.load == 4 && m.wear.Carried == Good.Wood && m.job == Job.Builder));
                Expect("the pack is there, and the same herds", again.pack.members.Select(m => m.body.design.name).SequenceEqual(friends.Select(f => f.design.name)) && again.prey.Select(p => p.body.design.name).SequenceEqual(herds));
                Expect("it is the same time of day, and the view is where it was", Mathf.Abs(again.day.time - 0.4f) < 1e-3f && (again.view.focus - (v == null ? w.at : w.at) - new Vector3(12f, again.view.focus.y - w.at.y, 9f)).magnitude < 0.5f && Mathf.Abs(again.view.distance - 55f) < 0.1f && Mathf.Abs(again.view.yaw - 40f) < 0.1f);
                for (float t = 0f; t < 60f; t += dt) again.Step(dt);
                Expect("and it goes on: the stone gives its idea, the hut gets built, the egg hatches or is nearly there", w.stone.found.Contains(Idea.Cooking) && w.buildings.Last().progress > 0.4f && (w.eggs.Count == 0 || w.eggs[0].left < 5f));

                // By itself.
                File.Delete(SaveGame.FilePath);
                for (float t = 0f; t < AutoSave.First + 0.5f; t += dt) again.StepAutoSave(dt);
                Expect("it saves by itself", again.autoSave.saves == 1 && SaveGame.Read()?.stage == StageHandoff.TribeScene);
                again.pause.Open();
                File.Delete(SaveGame.FilePath);
                again.pause.mainMenu.onClick.Invoke();
                Expect("and when going to the main menu", File.Exists(SaveGame.FilePath) && Spork.Menu.MainMenu.LastLoad == Spork.Menu.MainMenu.SceneName);
                AutoSave.On = false;

                // Saves from the older stages, as they were written before there was a tribe.
                foreach (var (stage, body) in new[] { (Spork.Menu.MainMenu.GameScene, "\"cell\":{\"name\":\"Old\"}"), (StageHandoff.FishScene, "\"fish\":{\"name\":\"Old\"}"), (StageHandoff.CreatureScene, "\"creature\":{\"name\":\"Old\"}") })
                {
                    File.WriteAllText(SaveGame.FilePath, "{\"stage\":\"" + stage + "\",\"savedAt\":\"2026-01-01 12:00\",\"dna\":9,\"xp\":120," + body + "}");
                    var old = PressContinue();
                    var d = SaveGame.TakePending(stage);
                    Expect($"a save from the {stage} still opens there", old.scene == stage && d != null && d.dna == 9 && old.words.Contains("Old") && !old.words.Contains("Tribe"));
                }
            }
            finally
            {
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] tribe save check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using Spork.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Checks for the bugs found by reading through the whole game, and the upgrades made after it
    /// (see plans/bug-hunt-and-upgrades.md).
    public static partial class SporkBuilder
    {
        [MenuItem("Spork/Check Bug Hunt")]
        public static void CheckBugHunt()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            SaveGame.pathOverride = TestSavePath(true);
            bool autoWas = AutoSave.On;
            try
            {
                // ---- Saving: the backup, and damaged saves.
                Expect("with nothing saved there is no save", !SaveGame.Exists && SaveGame.Read() == null);
                SaveGame.Write(new SaveData { stage = StageHandoff.FishScene, dna = 1 });
                SaveGame.Write(new SaveData { stage = StageHandoff.FishScene, dna = 2 });
                Expect("the newest save is read, and the one before is kept", SaveGame.Read().dna == 2 && File.Exists(SaveGame.BackupPath) && !File.Exists(SaveGame.FilePath + ".tmp"));
                File.WriteAllText(SaveGame.FilePath, "{ \"stage\": \"Fish");
                Expect("a damaged save falls back to the one before it", SaveGame.Exists && SaveGame.Read() != null && SaveGame.Read().dna == 1);
                SaveGame.Write(new SaveData { stage = StageHandoff.FishScene, dna = 3 });
                File.WriteAllText(SaveGame.FilePath, "nonsense");
                Expect("a damaged save never replaces a good backup", SaveGame.Read() != null && SaveGame.Read().dna == 1);
                File.WriteAllText(SaveGame.BackupPath, "nonsense");

                Spork.Menu.MainMenu Menu()
                {
                    ReleaseUiInput();
                    EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
                    var m = Object.FindAnyObjectByType<Spork.Menu.MainMenu>();
                    m.Build();
                    return m;
                }
                var menu = Menu();
                Expect("with only damaged saves Continue is greyed out (not a button that does nothing)", !menu.continueGame.interactable);
                AutoSave.On = false;
                menu.newGame.onClick.Invoke();
                Expect("with no save, New Game starts straight away", !menu.Asking && menu.leaving >= 0f);

                SaveGame.pathOverride = TestSavePath(true);
                var fishSave = FishDesign.Starter();
                fishSave.name = "Bubbles";
                SaveGame.Write(new SaveData { stage = StageHandoff.FishScene, fish = fishSave });
                menu = Menu();
                Debug.Log("[Spork] Continue says: " + menu.saveInfo.text.Replace("\n", " / "));
                Expect("Continue says what it carries on with", menu.saveInfo.text.Contains("Bubbles") && menu.saveInfo.text.Contains("Fish stage"));
                Spork.UI.UiKit.CaptureWith(menu.canvas, Camera.main);
                menu.canvas.sortingOrder = 30000; // over the planets, as it always is in the game
                Render(Camera.main, Path.Combine(outDir, "80-menu-continue.png"));
                menu.newGame.onClick.Invoke();
                Expect("with a save, New Game asks first", menu.Asking && menu.leaving < 0f);
                Render(Camera.main, Path.Combine(outDir, "80b-menu-ask.png"));
                menu.Escape();
                Expect("Esc goes back", !menu.Asking && menu.leaving < 0f);
                menu.newGame.onClick.Invoke();
                menu.askYes.onClick.Invoke();
                Expect("New game starts it", !menu.Asking && menu.leaving >= 0f);
                menu = Menu();
                menu.OpenSettings();
                menu.Escape();
                Expect("Esc closes the settings on the main menu", !menu.settings.IsOpen);

                // ---- The cell stage.
                SaveGame.pathOverride = TestSavePath(true);
                ReleaseUiInput();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var cell = Object.FindAnyObjectByType<CellStageGame>();
                cell.BuildWorld();
                cell.FinishNewGame(CellDesign.Starter());
                AutoSave.On = false;
                for (int i = 0; i < 20; i++) cell.StepAutoSave(10f);
                Expect("a stage opened on its own never saves by itself", !SaveGame.Exists);
                AutoSave.On = true;
                cell.StepAutoSave(AutoSave.First + 0.1f);
                Expect("a game from the menu saves itself a few seconds in", SaveGame.Exists && cell.autoSave.saves == 1);
                cell.StepAutoSave(AutoSave.Every * 0.5f);
                bool notYet = cell.autoSave.saves == 1;
                cell.StepAutoSave(AutoSave.Every * 0.5f + 1f);
                Expect("and again every couple of minutes", notYet && cell.autoSave.saves == 2);
                cell.dna = 4321;
                cell.pause.Open();
                cell.player.Velocity = new Vector3(5f, 0f, 0f);
                var before = cell.player.transform.position;
                cell.player.Step(0.1f);
                Expect("nothing moves while paused", cell.player.transform.position == before);
                cell.pause.GoToMenu();
                Expect("leaving for the main menu saves first", SaveGame.Read().dna == 4321);
                AutoSave.On = false;
                cell.zone = 1;
                cell.CallMate();
                bool coming = cell.courtship.Active;
                cell.LevelDown();
                Expect("dropping back a zone sends a mate on its way home", coming && cell.zone == 0 && !cell.courtship.Active);

                // ---- The fish stage: one clock for every fish.
                var fish = OpenFishStage();
                fish.StartSwimming(FishDesign.Starter());
                var all = fish.creatures;
                const float dt = 1f / 30f;
                // Some time goes by, then a fish turns up new (as one does after another was eaten).
                fish.player.transform.position = new Vector3(0f, -10f, -60f);
                for (int i = 0; i < 40; i++) all.Step(1f);
                var peer = FishLibrary.All.First(e => e.kind == FishKind.Peer);
                var late = all.Spawn(peer, Spork.FishStage.FishCreature.Role.Wild, 1f, new Vector3(30f, -10f, -40f));
                all.PlayerBit(late, 0.05f);
                float mad = Mathf.Max(late.angryUntil, late.fleeUntil) - late.clock;
                Debug.Log($"[Spork] a fish that came late stays angry or running for {mad:0.0} s after a bite");
                Expect("a bitten fish is angry (or runs) for about 6 seconds, however late it turned up", mad > 5f && mad < 7f);

                // A meat-eater with no meat about is shown a fish to catch.
                var hunter = FishDesign.Bare();
                hunter.Add("fangs", 1f, 0f);
                hunter.AddPair("fisheye", 0.86f, 62f);
                fish.StartSwimming(hunter);
                fish.objectives.current = Spork.FishStage.Goal.EatFood;
                foreach (var f in fish.food.items) if (!f.plant) f.gameObject.SetActive(false);
                var way = fish.ObjectivePlace();
                var near = all.NearestPrey(fish.player.transform.position);
                Expect("a meat-eater's arrow points at the nearest small fish when no meat is about", way.HasValue && near != null && (way.Value - near.transform.position).magnitude < 0.01f);
                var meat = fish.food.DropMeat(fish.player.transform.position + Vector3.forward * 12f);
                Expect("and at the meat when there is some", (fish.ObjectivePlace().Value - meat.transform.position).magnitude < 0.01f);

                // How long a moment of the sea takes to work out.
                for (int i = 0; i < 30; i++) fish.Step(dt);
                var w = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 90; i++) fish.Step(dt);
                float ms = (float)w.Elapsed.TotalMilliseconds / 90f;
                Debug.Log($"[Spork] fish stage: {ms:0.00} ms of thinking a frame, {all.all.Count} fish");
                Expect("the fish stage thinks quickly", ms < 6f);
            }
            finally
            {
                AutoSave.On = autoWas;
                SaveGame.pathOverride = null;
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
            Debug.Log("[Spork] bug hunt check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        [MenuItem("Spork/Check Creature Upgrades")]
        public static void CheckCreatureUpgrades()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenCreatureStage();
            var wild = game.wild;
            var p = game.player;
            var cam = game.cam.Cam;
            const float dt = 1f / 30f;
            void Stand(Vector3 at, float yaw = 0f)
            {
                at.y = Island.Height(at.x, at.z);
                p.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero; p.move = Vector2.zero; p.vy = 0f; p.grounded = true;
                game.cam.yaw = yaw;
                game.cam.Snap();
            }
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }

            // ---- Friendship asks for all three moves.
            bool allThree = true, varied = false;
            for (int seed = 13; seed < 13 + 7919 * 60; seed += 7919)
            {
                for (int round = 0; round < 4; round++)
                    allThree &= Enumerable.Range(round * 3, 3).Select(t => Friendship.MoveAt(seed, t)).Distinct().Count() == 3;
                varied |= Friendship.MoveAt(seed, 0) != Friendship.MoveAt(seed, 3);
            }
            Expect("making friends asks for all three moves, in a changing order", allThree && varied);

            // ---- Meeting nests, and the book.
            Stand(CreatureStageGame.NestFront);
            game.Step(dt);
            var nearest = wild.nests.OrderBy(n => (n.at - p.transform.position).sqrMagnitude).First();
            Run(0.6f);
            Expect("there is no arrow on the screen", game.hud.Canvas.GetComponentsInChildren<Transform>(true).All(t => t.name != "Pointer"));
            Spork.UI.UiKit.CaptureWith(game.hud.Canvas, cam);
            // Drawn twice: the very first frame a batch run draws can have mixed-up colours.
            Render(cam, Path.Combine(outDir, "81-creature-screen.png"));
            Render(cam, Path.Combine(outDir, "81-creature-screen.png"));
            game.cam.transform.position = game.mating.marker.position + Vector3.back * 2f;
            game.mating.Step(dt);
            bool hidden = game.mating.marker.localScale.x < 0.01f;
            game.cam.transform.position = game.mating.marker.position + Vector3.back * 12f;
            game.mating.Step(dt);
            Expect("the golden nest marker never fills the screen", hidden && game.mating.marker.localScale.x > 0.99f);
            Run(10f);
            Stand(nearest.at + new Vector3(0f, 0f, -16f));
            Run(1f);
            Expect("coming near meets the species, and says how it acts", nearest.met && game.hud.LastToast.Contains(nearest.Name));
            game.book.Show(true);
            var stood = p.transform.position;
            p.move = Vector2.up;
            Run(0.5f);
            p.move = Vector2.zero;
            Expect("the game stands still while the creature book is open", game.book.IsOpen && p.transform.position == stood);
            Expect("the book counts what you've found", game.book.Totals().Contains("Species met  " + wild.nests.Count(n => n.met) + "/20"));
            game.book.Show(false);
            foreach (var n in wild.nests.Take(13)) n.met = true;
            var pals = wild.nests.First(n => n.met && n.entry.kind == CreatureKind.Calm);
            pals.members[0].friend = true;
            var lost = wild.nests.First(n => n.met && n != pals);
            lost.beaten = lost.fought = true;
            game.book.Show(true);
            Expect("it says how things stand with each species", Spork.UI.SpeciesBook.Standing(pals).StartsWith("Friends  1 of") && Spork.UI.SpeciesBook.Standing(lost).StartsWith("Beaten"));
            Spork.UI.UiKit.CaptureWith(game.book.Canvas, cam);
            Render(cam, Path.Combine(outDir, "82-creature-book.png"));
            game.book.Show(false);
            pals.members[0].friend = false;
            lost.beaten = lost.fought = false;
            foreach (var n in wild.nests) n.met = true;
            Stand(CreatureStageGame.NestFront);

            // ---- Hunger.
            {
                var hudH = game.hud;
                p.health = 1f; p.hunger = 1f;
                game.Step(dt);
                float full = hudH.hunger;
                Run(6f);
                float used = full - p.hunger;
                Expect($"the belly empties slowly (a full one lasts {CreatureStageGame.BellyTime / 60f:0.0} minutes)", full > 0.99f && used > 5f / CreatureStageGame.BellyTime && used < 8f / CreatureStageGame.BellyTime && hudH.hunger == p.hunger);
                Expect("no growling while it is full", game.sounds.growls == 0);
                p.hunger = CreatureStageGame.HungryAt - 0.01f;
                Run(1f);
                Expect("when it gets low the stomach growls, and the game says so", game.sounds.growls == 1 && hudH.LastToast.Contains("growling"));
                Run(CreatureStageGame.GrowlGap + 1f);
                Expect("and growls again now and then", game.sounds.growls == 2 && p.health == 1f);
                Spork.UI.UiKit.CaptureWith(hudH.Canvas, cam);
                p.health = 0.7f;
                game.Step(dt);
                Render(cam, Path.Combine(outDir, "83-creature-hungry.png"));
                Render(cam, Path.Combine(outDir, "83-creature-hungry.png"));
                p.hunger = 0f; p.health = 1f;
                Run(CreatureStageGame.StarveGap * 2f + 0.5f);
                Expect($"an empty belly hurts, a little at a time (health {p.health:0.00})", p.health < 0.95f && p.health > 0.85f);
                Stand(CreatureStageGame.NestFront);
                p.health = CreatureStageGame.StarveHurt * 0.5f;
                int faints = game.deaths;
                Run(CreatureStageGame.StarveGap + 0.5f);
                Expect("starving too long, it wakes up at the nest, not so hungry", game.deaths == faints + 1 && p.health > 0.9f && p.hunger > CreatureStageGame.HungryAt);
                Run(6f);
                p.hunger = 0.5f;
                p.Feed(CreatureStageGame.FoodFill);
                Expect("food fills it", Mathf.Approximately(p.hunger, 0.5f + CreatureStageGame.FoodFill));
                p.hunger = 1f; p.health = 1f;
                Stand(CreatureStageGame.NestFront);
            }

            // ---- A friend in a fierce nest: the rest leave you be.
            var fierce = wild.nests.First(n => n.entry.kind == CreatureKind.Fierce);
            Stand(fierce.at + new Vector3(0f, 0f, -5f));
            Run(2f);
            bool attacked = fierce.members.Any(m => m.state == WildCreature.State.Chase);
            fierce.members[0].friend = true;
            p.Heal();
            Run(1f);
            float health = p.health;
            Run(4f);
            Expect("a fierce nest guards itself, but not once you have a friend there", attacked && fierce.members.All(m => m.state != WildCreature.State.Chase) && p.health >= health);
            fierce.members[0].friend = false;

            // ---- Up in the air you can't be bitten from the ground.
            game.Die();
            p.Heal();
            Stand(fierce.at + new Vector3(0f, 0f, -3f));
            Run(1f);
            p.Heal();
            for (float t = 0f; t < 3f; t += dt)
            {
                p.transform.position = new Vector3(p.transform.position.x, Island.Height(p.transform.position.x, p.transform.position.z) + 12f, p.transform.position.z);
                p.grounded = false; p.vy = 0f;
                game.Step(dt);
            }
            Expect("creatures on the ground can't bite you high in the air", p.health > 0.99f);

            // ---- Hits: numbers, a flinch and a knock back.
            game.Die();
            var calm = wild.nests.First(n => n.entry.kind == CreatureKind.Calm);
            var target = calm.members[0];
            foreach (var m in calm.members.Skip(1)) { m.gone = true; }
            Stand(target.Position + new Vector3(0f, 0f, -(target.Radius + p.Radius + 0.4f)));
            Run(0.5f);
            Stand(target.Position + new Vector3(0f, 0f, -(target.Radius + p.Radius + 0.4f)));
            target.velocity = Vector3.zero;
            bool hit = game.Attack(target);
            Expect("a hit shows a number and knocks the creature back", hit && game.hud.NumbersShowing == 1 && target.velocity.z > 1f);
            game.Step(dt * 3f);
            bool squashed = target.transform.localScale.x > target.size * 1.02f;
            Spork.UI.UiKit.CaptureWith(game.hud.Canvas, cam);
            Render(cam, Path.Combine(outDir, "83-creature-hit.png"));
            Run(1.2f);
            Expect("it flinches, then is itself again", squashed && Mathf.Approximately(target.transform.localScale.x, target.size) && game.hud.NumbersShowing == 0);

            // ---- Fierce creatures hunt.
            game.Die();
            foreach (var m in calm.members) m.gone = false;
            var lion = fierce.members[0];
            var deer = wild.nests.First(n => n.entry.kind == CreatureKind.Shy).members[0];
            var home = deer.home;
            var spot = fierce.at + new Vector3(14f, 0f, 0f);
            spot.y = Island.Height(spot.x, spot.z);
            deer.transform.position = spot;
            deer.goal = spot; deer.nextGoal = deer.clock + 60f;
            Stand(fierce.at + new Vector3(0f, 0f, -26f));
            foreach (var m in fierce.members) m.nextHunt = m.clock + 999f;
            lion.nextHunt = 0f;
            bool chased = false, ran = false;
            int xp = game.xp;
            for (float t = 0f; t < Wildlife.HuntTime + 2f; t += dt)
            {
                game.Step(dt);
                chased |= lion.prey == deer;
                ran |= deer.state == WildCreature.State.Flee && deer.hunter == lion;
                if (deer.state == WildCreature.State.Beaten) break;
            }
            Expect("a fierce creature goes hunting, and its prey runs", chased && ran);
            Expect("the hunt ends one way or the other, and gives the player nothing", lion.prey == null && deer.hunter == null && game.xp == xp && !deer.beatenOnce && !deer.nest.fought);
            if (deer.state != WildCreature.State.Beaten) { lion.prey = deer; wild.Catch(lion); }
            Expect("caught prey falls and leaves meat", deer.state == WildCreature.State.Beaten && deer.transform.up.y < 0.5f);
            Run(1f);
            deer.until = 0f;
            Run(0.2f);
            Expect("later it is back at its nest", deer.state != WildCreature.State.Beaten && (deer.Position - home).magnitude < 6f);
            deer.friend = true;
            lion.nextHunt = 0f;
            deer.transform.position = spot;
            Run(0.1f);
            Expect("your friends are never hunted", lion.prey != deer);
            wild.packTarget = null;
            deer.friend = false;

            // ---- Calling a mate, then walking off.
            Stand(LandMating.NestAt + new Vector3(0f, 0f, 2f));
            p.usePressed = true;
            game.Step(dt);
            bool called = game.mating.Active;
            game.OpenMaker();
            Run(30f);
            Expect("a mate waits while the species maker is open", called && game.mode == CreatureStageGame.Mode.Editing && game.mating.phase == LandMating.Phase.Approach);
            game.CloseMaker();
            Stand(LandMating.NestAt + new Vector3(0f, 0f, 34f));
            game.Step(dt);
            Expect("walking off sends the mate away (no egg far behind you)", !game.mating.Active && game.mating.mate == null && game.mode == CreatureStageGame.Mode.Walking && game.hud.LastToast.Contains("left your nest"));

            // ---- The time of day.
            Stand(CreatureStageGame.NestFront, 20f);
            Spork.UI.UiKit.CaptureWith(game.hud.Canvas, cam);
            var noonSky = cam.backgroundColor;
            foreach (var (name, time) in new[] { ("evening", DayCycle.SunsetAt), ("night", DayCycle.MidnightAt), ("dawn", 0.93f) })
            {
                game.day.time = time;
                game.Step(dt);
                Render(cam, Path.Combine(outDir, "84-creature-" + name + ".png"));
            }
            game.day.time = DayCycle.MidnightAt;
            game.Step(dt);
            Expect("at night the sky is dark, the moon still lights the way, and fireflies are out", cam.backgroundColor.grayscale < noonSky.grayscale * 0.5f && game.day.sun.intensity > 0.4f
                && game.day.flies.All(f => f.gameObject.activeSelf && Vector2.Distance(new Vector2(f.position.x, f.position.z), new Vector2(p.transform.position.x, p.transform.position.z)) < 28f));
            game.OpenEditor();
            Expect("the editor always has daylight", (Color)cam.backgroundColor == Island.Sky && game.day.flies.All(f => !f.gameObject.activeSelf));
            game.editor.Close();
            game.day.time = 0.99f;
            for (float t = 0f; t < DayCycle.DayLength * 0.02f; t += 1f) game.day.Step(1f, p.transform.position);
            Expect("morning comes round again", game.day.time < 0.1f && game.day.Night == 0f);

            // ---- Hurt in the same moment the brain fills.
            game.AddXp(Brain.Total);
            var spikes = wild.nests.First(n => n.entry.kind == CreatureKind.Fierce).members[0];
            p.health = 0.01f;
            game.WildHitsPlayer(spikes);
            Expect("being hit as the ending starts doesn't break it", game.mode == CreatureStageGame.Mode.Ending && game.ending.Active && p.health > 0f && !game.cam.follow);
            game.ending.Stop();
            Debug.Log("[Spork] creature upgrades check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.EditorTools
{
    /// The tribe stage of creatures that eat only plants, or only meat.
    public static partial class SporkBuilder
    {
        /// The creature everybody starts with, with another mouth.
        static CreatureDesign Eater(Diet diet)
        {
            var d = CreatureDesign.Starter();
            foreach (var p in d.parts) if (CreaturePartCatalog.Get(p.id)?.group == CreaturePartGroup.Mouth) p.id = diet == Diet.Herbivore ? "beak" : diet == Diet.Carnivore ? "maw" : "snout_land";
            return d;
        }

        /// Check: plant eaters have no meat or fish anywhere in their tribe stage, and meat eaters no fruit or berries: not on the
        /// island, in the store, in the words on the screen, on the thinking stone or in what others bring. They can still have
        /// every idea there is for them, nobody goes hungry in ten minutes, and a save from before keeps what it was worth.
        [MenuItem("Spork/Check Tribe Diet")]
        public static void CheckTribeDiet()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 20f;
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            SaveGame.pathOverride = TestSavePath(true);
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            try
            {
                // Somebody who eats anything, with one of everything, for the saves from before.
                var game = OpenTribeStage(0, Eater(Diet.Omnivore));
                var v = game.home;
                Expect("whoever eats anything has all of it", TribeDiet.Plants && TribeDiet.Meat && Ideas.Count == 15 && v.Count(Good.Fruit) == 14 && v.Count(Good.Meat) == 6 && game.sites.food.bushes.Count > 50);
                RaiseStone(game);
                foreach (var i in Ideas.All) { v.stone.found.Add(i.idea); v.Learned(i.idea); }
                // (A garden can only be built with a gathering hut.)
                foreach (var kind in new[] { BuildingKind.Hut, BuildingKind.Store, BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Fishing, BuildingKind.Garden })
                {
                    var at = RoomFor(game, kind).Value;
                    v.Finished(game.buildings.Put(kind, at, at, 1f), false);
                }
                v.GiveJob(v.members[1], Job.Fisher);
                v.members[2].carrying = Good.Meat;
                v.members[2].load = 3;
                v.members[3].carrying = Good.Fruit;
                v.members[3].load = 3;
                foreach (var (a, b) in new[] { (Thing.Fruit, Thing.Fire), (Thing.Meat, Thing.Wood), (Thing.Stone, Thing.Fire), (Thing.Fruit, Thing.Meat), (Thing.Fire, Thing.Fire) }) v.stone.tried.Add((a, b));
                Expect("that game can be saved", game.Save());

                foreach (var diet in new[] { Diet.Herbivore, Diet.Carnivore })
                {
                    bool plants = diet == Diet.Herbivore;
                    string who = plants ? "plant eaters" : "meat eaters";
                    string[] never = plants ? new[] { "meat", "fish" } : new[] { "fruit", "berr" };
                    Good food = plants ? Good.Fruit : Good.Meat;
                    var none = plants ? new[] { Good.Meat, Good.Fish } : new[] { Good.Fruit };
                    bool Clean(string words) => never.All(n => words == null || words.IndexOf(n, System.StringComparison.OrdinalIgnoreCase) < 0);

                    // The save from before.
                    var old = SaveGame.Read();
                    old.creature = Eater(diet);
                    int had = old.tribe.goods[(int)Good.Fruit] + old.tribe.goods[(int)Good.Meat] + old.tribe.goods[(int)Good.Fish], wood = old.tribe.goods[(int)Good.Wood];
                    ReleaseUiInput();
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(TribeScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
                    game = Object.FindAnyObjectByType<TribeStageGame>();
                    game.BuildWorld(old.map, old.creature);
                    game.LoadSave(old);
                    v = game.home;
                    var gone = plants ? BuildingKind.Fishing : BuildingKind.Garden;
                    int back = Buildings.Of(gone).food;
                    Expect($"{who}: an older save's food is all {food.ToString().ToLowerInvariant()} now ({had} and {back} back, {v.Count(food)})", v.Count(food) == had + back && none.All(g => v.Count(g) == 0));
                    Expect($"{who}: the {Buildings.Of(gone).name.ToLowerInvariant()} is gone, what it cost is back ({wood} to {v.Count(Good.Wood)} wood), and it says so", v.buildings.Count == 6 && !v.Stands(gone) && v.Count(Good.Wood) == wood + Buildings.Of(gone).wood && game.hud.events.Last.Contains("back in your store"));
                    Expect($"{who}: the fisher has a job that is there, and what they carried is {food.ToString().ToLowerInvariant()}", (plants ? v.CountOf(Job.Fisher) == 0 : v.CountOf(Job.Fisher) == 1) && v.members.Where(m => m.load > 0).All(m => m.carrying == food) && v.members.Count(m => m.load > 0) == 2);
                    Expect($"{who}: it knows all that it can, and no pair is crossed off that leads to something", v.stone.found.Count == Ideas.Count && v.stone.tried.Count > 0 && v.stone.tried.All(p => Ideas.From(p.Item1, p.Item2) == Idea.None && TribeDiet.Has(p.Item1) && TribeDiet.Has(p.Item2)));
                    for (float t = 0f; t < 5f; t += dt) game.Step(dt);

                    // A new game.
                    game = OpenTribeStage(0, Eater(diet));
                    v = game.home;
                    var hud = game.hud;
                    game.strangers.peaceful = true;
                    game.wild.next = 1e6f;
                    void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                    void Fill() { foreach (Good g in System.Enum.GetValues(typeof(Good))) v.Put(g, 50); }
                    List<string> Words(Canvas c) => c.GetComponentsInChildren<Text>().Where(t => t.enabled).Select(t => t.text).Where(t => !Clean(t)).ToList();
                    void Say(string where, List<string> bad) => Expect($"{who}: nothing about {string.Join(" or ", never)} {where}{(bad.Count > 0 ? " (but: " + string.Join(" | ", bad) + ")" : "")}", bad.Count == 0);

                    Expect($"{who}: they start with 20 {food.ToString().ToLowerInvariant()} and two who bring more", v.Count(food) == 20 && v.Count(Good.Food) == 20 && v.CountOf(plants ? Job.Gatherer : Job.Hunter) == 2);
                    int trees = game.island.obstacles.Count(o => o.tree && o.fruit);
                    Expect($"{who}: {(plants ? "there is fruit in the trees and on the bushes" : "there is none in the trees or on bushes, and those trees give wood")}",
                        plants ? game.sites.food.trees.Count == trees && game.sites.food.bushes.Count > 50 : game.sites.food.transform.childCount == 0 && !game.sites.all.Exists(s => s.work == Work.Fruit) && game.sites.all.Count(s => s.work == Work.Wood) == game.island.obstacles.Count(o => o.tree));
                    Run(1f);
                    hud.ShowJobs(true);
                    Run(0.2f);
                    Say("on the screen", Words(hud.Canvas));
                    Expect($"{who}: the first good on the screen is what they eat", hud.goodText[(int)food].gameObject.activeInHierarchy && none.All(g => !hud.goodText[(int)g].gameObject.activeInHierarchy));
                    game.view.LookAt(v.at, 30f);
                    game.view.Snap();
                    game.Step(0.01f);
                    void Shot(string name, Canvas canvas)
                    {
                        UiKit.CaptureWith(canvas, game.view.Cam);
                        for (int i = 0; i < 2; i++) Render(game.view.Cam, Path.Combine(outDir, "85-diet-" + (plants ? "plants" : "meat") + "-" + name + ".png"));
                        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    }
                    Shot("1start", hud.Canvas);
                    hud.ShowJobs(false);

                    // Ten minutes, with nothing said to anybody.
                    int least = 99, hides = 0, shells = 0;
                    bool only = true;
                    var goals = new HashSet<string>();
                    for (float t = 0f; t < 600f; t += dt)
                    {
                        game.Step(dt);
                        if (Mathf.Repeat(t, 5f) >= dt) continue;
                        least = Mathf.Min(least, v.Count(Good.Food));
                        only &= none.All(g => v.Count(g) == 0) && game.everyone.All(m => m.load <= 0 || !none.Contains(m.carrying));
                        goals.Add(game.Goal());
                    }
                    hides = v.Count(Good.Hide);
                    shells = v.Count(Good.Shell);
                    Expect($"{who}: in ten minutes nobody goes hungry (never under {least} food, {v.Count(Good.Food)} at the end; {hides} hides, {shells} shells, {v.Count(Good.Wood)} wood)", least > 0 && v.Count(Good.Food) >= 20);
                    Expect($"{who}: and nobody ever brings anything else", only);

                    // The other job: hunters bring only hides to plant eaters, and gatherers only shells to meat eaters.
                    foreach (var m in v.members) { m.Leave(); m.load = m.hides = 0; m.wear.Carry(null); v.GiveJob(m, plants ? Job.Hunter : Job.Gatherer); }
                    var other = plants ? Good.Hide : Good.Shell;
                    v.Pay((other, v.Count(other)));
                    v.Put(Good.Food, 50);
                    int before = v.Count(Good.Food);
                    float waited = 0f;
                    while (waited < 240f && v.Count(other) == 0) { game.Step(dt); waited += dt; }
                    Expect($"{who}: {(plants ? "hunters bring hides" : "gatherers bring shells")} ({v.Count(other)} after {waited:0} s), and no food", v.Count(other) >= 2 && v.Count(Good.Food) <= before);
                    foreach (int food0 in new[] { 0, 30 })
                    {
                        v.Pay((Good.Food, v.Count(Good.Food)));
                        v.Put(Good.Food, food0);
                        goals.Add(game.Goal());
                    }

                    // The thinking stone: every pair of what there is.
                    RaiseStone(game);
                    Fill();
                    var things = ((Thing[])System.Enum.GetValues(typeof(Thing))).Where(TribeDiet.Has).ToArray();
                    int good = 0, silly = 0;
                    var said = new List<string>();
                    foreach (var a in things)
                        foreach (var b in things)
                        {
                            if (a > b) continue;
                            var idea = Ideas.From(a, b);
                            Expect($"{who}: {a} and {b} can be tried", Ideas.From(b, a) == idea && v.stone.Begin(a, b));
                            v.stone.Tinker(999f, v.Chief);
                            Fill();
                            if (idea == Idea.None) { silly++; said.Add(Ideas.Joke(a, b)); }
                            else { good++; var i = Ideas.Of(idea); said.AddRange(new[] { i.how, i.does, i.hint }); }
                        }
                    Expect($"{who}: they lead to {good} ideas and {silly} silly things, and every idea they can have is among them", good == 14 && silly == 7 && Ideas.Count == 14 && v.stone.found.Count == 14 && said.All(s => s.Length > 5));
                    said.AddRange(((BuildingKind[])System.Enum.GetValues(typeof(BuildingKind))).Where(TribeDiet.Has).SelectMany(k => new[] { Buildings.Of(k).name, Buildings.Of(k).does }));
                    Say("in the ideas and buildings", said.Where(s => !Clean(s)).ToList());
                    Say("in what to do next", goals.Where(s => !Clean(s)).ToList());
                    game.OpenIdeas();
                    game.ideas.Show(plants ? Idea.Cooking : Idea.Baskets);
                    Expect($"{who}: the page has only those things and ideas", game.ideas.thingButton.Count == things.Length && game.ideas.ideaPicture.Count == 14 && game.ideas.countText.text == "Ideas: 14 of 14");
                    Say("on the ideas page", Words(game.ideas.Canvas));
                    Shot("2ideas", game.ideas.Canvas);
                    game.ideas.Close();

                    // Whatever strangers like can be thought of, and what they bring can be used.
                    bool liked = true;
                    for (int a = 1; a <= 15; a++) for (int b = 1; b <= 15; b++) if (a != b) { var l = Ideas.Liked(new[] { a, b }); liked &= l.Length == 2 && l[0] != l[1] && l.All(i => Ideas.Of((Idea)i) != null); }
                    Expect($"{who}: whatever other tribes like, there are two ideas they can have", liked);
                    game.fights.Drop(TribeDiet.Kind(Good.Meat), 1, v.at + Vector3.right * 6f);

                    // Huts for work: what is in them helps, and the menu has nothing they can't use.
                    hud.menu.Open();
                    Run(0.3f);
                    Expect($"{who}: the {Buildings.Of(gone).name.ToLowerInvariant()} can't be built, and isn't on the menu", game.buildings.Locked(gone) != null && !hud.menu.Has(gone) && hud.menu.Has(plants ? BuildingKind.Garden : BuildingKind.Fishing));
                    Say("on the build menu", Words(hud.Canvas));
                    Shot("3build", hud.Canvas);
                    hud.menu.Close();
                    foreach (var kind in new[] { BuildingKind.Hut, BuildingKind.Store, BuildingKind.Gathering, BuildingKind.Hunting, plants ? BuildingKind.Garden : BuildingKind.Fishing })
                    {
                        var at = RoomFor(game, kind).Value;
                        v.Finished(game.buildings.Put(kind, at, at, 1f), false);
                    }
                    var feeds = new Worksite { work = plants ? Work.Fruit : Work.Hunt };
                    Expect($"{who}: with cooking and baskets they bring four times as much food ({v.Carries(feeds)})", v.Uses(Idea.Cooking) && v.Uses(Idea.Baskets) && v.Carries(feeds) == feeds.Brings * 4);
                    foreach (var b in v.buildings) if (b.kind == BuildingKind.Garden) b.crop = 9f;
                    Run(3f);
                    var hut = v.buildings.Find(b => b.kind == BuildingKind.Gathering);
                    game.view.LookAt(hut.at, 15f);
                    game.view.wantYaw = hut.model.eulerAngles.y + 180f;
                    game.view.Snap();
                    game.Step(0.01f);
                    Shot("4hut", hud.Canvas);
                    var ground = new GameObject("tables").transform;
                    ground.position = v.at + Vector3.up * 0.1f;
                    FeastGround.Food(ground);
                    bool wrong = ground.GetComponentsInChildren<MeshFilter>().Any(m => none.Any(g => m.sharedMesh == JobWear.GoodMesh(g, 3)) || m.name == "roast" && plants);
                    Expect($"{who}: nor is it on the tables of a feast", !wrong);
                    Object.DestroyImmediate(ground.gameObject);
                }
            }
            finally
            {
                TribeStageGame.SetShadows(shadows);
                SaveGame.pathOverride = null;
                TribeDiet.Set(null);
            }
            Debug.Log("[Spork] tribe diet check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

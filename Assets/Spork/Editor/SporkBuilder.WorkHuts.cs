using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The checks and pictures of the huts for work (gathering, hunting, fishing), the fishers, and the build menu.
    public static partial class SporkBuilder
    {
        /// Check: which idea belongs in which hut; the huts can be built from the start; an idea helps once its hut stands and its
        /// thing can be seen there; fishers and fish; the build menu; saving, and what an older save gets; room on ten islands.
        [MenuItem("Spork/Check Work Huts")]
        public static void CheckWorkHuts()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            var huts = new[] { BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Fishing };
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Expect("baskets and garden go in the gathering hut, spears, slings and cooking in the hunting hut, fishing in the fishing hut, the rest in none",
                    new HashSet<Idea>(Ideas.In(huts[0])).SetEquals(new[] { Idea.Baskets, Idea.Garden }) && new HashSet<Idea>(Ideas.In(huts[1])).SetEquals(new[] { Idea.Spears, Idea.Slings, Idea.Cooking })
                    && Ideas.In(huts[2]).SequenceEqual(new[] { Idea.Fishing }) && Ideas.All.Count(i => Ideas.HutOf(i.idea) == null) == 9);

                var game = OpenTribeStage();
                game.strangers.peaceful = true;
                RaiseStone(game);
                var v = game.home;
                var hud = game.hud;
                var menu = hud.menu;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.Step(dt); t += dt; } return t; }
                void Set(Good g, int n) { v.Pay((g, v.Count(g))); v.Put(g, n); }
                void Learn(Idea idea) { v.stone.found.Add(idea); v.Learned(idea); }

                // The menu.
                Expect("the menu is closed at first, with one button for it and one for eggs", !menu.IsOpen && hud.menuButton.gameObject.activeInHierarchy && hud.eggButton.gameObject.activeInHierarchy);
                hud.menuButton.onClick.Invoke();
                Expect("the Build button opens it, with a card for every kind", menu.IsOpen && System.Enum.GetValues(typeof(BuildingKind)).Cast<BuildingKind>().All(k => menu.Of(k).gameObject.activeInHierarchy));
                Expect("the game goes on meanwhile", !game.Paused);
                var big = new[] { BuildingKind.Garden, BuildingKind.Bridge, BuildingKind.Wall };
                Expect("what nobody has thought of is locked; huts, store and feast ground aren't, and neither are the huts for work", big.All(menu.ShowsLock) && huts.Concat(new[] { BuildingKind.Hut, BuildingKind.Store, BuildingKind.Feast }).All(k => !menu.ShowsLock(k) && menu.ShowsPrice(k)) && !menu.ShowsPrice(BuildingKind.Wall));
                Expect("a big idea stays a riddle", menu.Words(BuildingKind.Bridge).StartsWith("?"));
                menu.Of(BuildingKind.Garden).onClick.Invoke();
                Expect("a locked one can't be placed", !game.buildings.placing.HasValue && menu.IsOpen && !game.buildings.Fits(BuildingKind.Garden, OnGround(v.at + Vector3.right * 15f), out _));
                game.Escape();
                Expect("Esc closes it", !menu.IsOpen && !game.Paused);

                // Each hut, one after the other.
                foreach (var (kind, idea, other) in new[] { (huts[0], Idea.Baskets, Idea.Garden), (huts[1], Idea.Spears, Idea.Cooking), (huts[2], Idea.Fishing, Idea.None) })
                {
                    string name = Buildings.Of(kind).name;
                    Expect($"{name}: it can be built from the start", game.buildings.Locked(kind) == null && v.stone.found.All(i => Ideas.HutOf(i) != kind));
                    Learn(idea);
                    Run(0.3f);
                    menu.Open();
                    Expect($"{idea} makes it worth more, and the Build button says so", hud.menuButton.GetComponentInChildren<UnityEngine.UI.Text>().text.Contains(name.ToLowerInvariant()) && menu.ThingsLit(kind) == 1);
                    Expect("but doesn't help yet", v.Knows(idea) && !v.Uses(idea));
                    Set(Good.Wood, 50); Set(Good.Stone, 50);
                    menu.Of(kind).onClick.Invoke();
                    Expect("a click on its card closes the menu and puts its shadow on the pointer", !menu.IsOpen && game.buildings.placing == kind);
                    var at = RoomFor(game, kind).Value;
                    game.view.LookAt(at, 25f);
                    game.view.Snap();
                    game.buildings.Point(game.view.Cam.WorldToScreenPoint(at));
                    Expect("it can be put down near the fire", game.buildings.fits && game.buildings.Drop());
                    var b = v.buildings.Last();
                    b.progress = 0.99f;
                    game.buildings.Raise(b, 9f);
                    v.Finished(b);
                    Expect("once it stands the idea helps, and its things lie there", v.Uses(idea) && b.tools != null && b.tools.childCount > 0 && b.toolCount == 1);
                    Expect("one is enough", !game.buildings.Fits(kind, OnGround(v.at + Vector3.back * 20f), out string why) && why.Contains("One"));
                    if (other == Idea.None) continue;
                    int before = b.tools.childCount;
                    Learn(other);
                    Expect($"{other} goes in it too, and helps at once", v.Uses(other) && b.toolCount == 2 && b.tools.childCount > before);
                }
                Expect("they look different: no two have the same parts", huts.Select(k => string.Join(",", v.buildings.Find(b => b.kind == k).model.Cast<Transform>().Where(t => t.name != "tools" && t.name != "door").Select(t => t.name))).Distinct().Count() == 3);
                var site = game.sites.all.First(s => s.work == Work.Hunt);
                Expect("with cooking and baskets a hunter brings 24 meat", v.Carries(site) == 24);
                Expect("the garden can be built now", game.buildings.Locked(BuildingKind.Garden) == null);

                // The fishers.
                hud.ShowJobs(true);
                Run(0.3f);
                Expect("there is a line for fishers now", hud.FishersShowing && hud.jobButton[(Job.Fisher, 1)].gameObject.activeInHierarchy);
                var spots = game.sites.all.Where(s => s.work == Work.Fish).ToList();
                Expect($"all {spots.Count} places to fish are in the sea", spots.Count >= 6 && spots.All(s => Island.WaterY(s.at.x, s.at.z) == Island.SeaY && Island.Depth(s.at.x, s.at.z) > 0f && s.fish.gameObject.activeSelf));
                foreach (var m in v.members) { m.Leave(); m.load = 0; m.wear.Carry(null); v.GiveJob(m, Job.None); }
                Set(Good.Fruit, 10); Set(Good.Meat, 0); Set(Good.Fish, 0);
                game.day.time = 0.05f;
                hud.jobButton[(Job.Fisher, 1)].onClick.Invoke();
                var fisher = v.members.Find(m => m.job == Job.Fisher);
                Expect("+ makes a fisher, with a rod", fisher != null && fisher.wear.Shown == Job.Fisher && fisher.body.Torso.Find("rod") != null);
                bool dry = true, seen = false;
                float took = Until(200f, () => { dry &= Island.Depth(fisher.Position.x, fisher.Position.z) <= Island.WadeDepth + 0.05f; seen |= fisher.wear.Carried == Good.Fish; return v.Count(Good.Fish) > 0; });
                Expect($"it walks to the sea and brings fish home ({took:0} s)", took < 200f && dry && seen && v.Count(Good.Fish) == 6);
                Expect("which is food, with its own number on the screen", v.Count(Good.Food) >= 14 && v.MostFood == Good.Fruit);
                Run(0.3f);
                Expect("the number is right", hud.goodText[(int)Good.Fish].text == v.Count(Good.Fish).ToString());
                foreach (var m in v.members) { m.Leave(); m.load = 0; m.wear.Carry(null); v.GiveJob(m, Job.Gatherer); }
                Until(20f, () => false);
                Expect("gatherers leave the fish alone", v.members.All(m => m.site?.work != Work.Fish));

                // Saving.
                fisher = v.members[1];
                v.GiveJob(fisher, Job.Fisher);
                Set(Good.Fish, 17);
                AutoSave.On = false;
                Expect("saved", game.Save());
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                v = game.home;
                Expect("after loading the huts, their things, the fish and the fisher are all there", huts.All(v.Stands) && v.buildings.Find(b => b.kind == huts[1]).toolCount == 2 && v.Uses(Idea.Fishing) && game.sites.fishing && v.Count(Good.Fish) == 17 && v.CountOf(Job.Fisher) == 1);

                // A save from before there was fish: six kinds of goods, and no huts.
                var old = SaveGame.Read();
                old.tribe.version = 1;
                old.tribe.goods = new[] { 11, 12, 13, 14, 15, 16 };
                old.tribe.buildings.RemoveAll(b => huts.Contains((BuildingKind)b.kind));
                old.tribe.ideas.Remove((int)Idea.Fishing);
                foreach (var t in old.tribe.strangers) t.stores = new[] { 1, 2, 3, 4, 5, 6 };
                SaveGame.Write(old);
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                v = game.home;
                Expect("an older save keeps its goods, and has no fish", new[] { Good.Fruit, Good.Wood, Good.Stone, Good.Shell, Good.Meat, Good.Hide, Good.Fish }.Select(v.Count).SequenceEqual(new[] { 11, 12, 13, 14, 15, 16, 0 }) && game.strangers.tribes.All(t => t.stores.Length == Village.Kinds));
                Expect("it gets the huts for what was known already, and only those", v.Stands(huts[0]) && v.Stands(huts[1]) && !v.Stands(huts[2]) && v.Uses(Idea.Baskets) && v.Uses(Idea.Spears));

                // Every game has another island.
                int looked = 0;
                for (int n = 1; looked < 10; n++)
                {
                    Island.Use(n * 7717);
                    if (!Island.Whole(out _)) continue;
                    looked++;
                    game = OpenTribeStage(n * 7717);
                    v = game.home;
                    foreach (var i in Ideas.All) v.stone.found.Add(i.idea);
                    int fit = 0;
                    foreach (var kind in new[] { BuildingKind.Thinking, BuildingKind.Store, huts[0], huts[1], huts[2], BuildingKind.Hut, BuildingKind.Hut, BuildingKind.Hut, BuildingKind.Hut })
                    {
                        if (!(RoomFor(game, kind) is Vector3 p)) continue;
                        v.Finished(game.buildings.Put(kind, p, p, 1f), false);
                        fit++;
                    }
                    v.Learned(Idea.Fishing);
                    game.Step(dt);
                    int sea = game.sites.all.Count(s => s.work == Work.Fish);
                    bool reach = game.sites.Nearest(Work.Fish, v.members[1], out var stand) != null && game.finder.Find(v.members[1].Position, stand, new List<Vector3>());
                    Expect($"island {n * 7717}: room for {fit} of 9 buildings, {sea} places to fish in the sea, the nearest {(reach ? FlatGap(stand, v.at) : 0f):0} m off", fit == 9 && sea >= 4 && reach);
                }
            }
            finally
            {
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] work huts check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: every hut has a shed (yours and all four kinds of the strangers'), made of its own pieces and inside the hut's
        /// ground; the goods lie under the shed of your first hut and are brought there; what is too much for it is in the store.
        [MenuItem("Spork/Check Sheds")]
        public static void CheckSheds()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                var game = OpenTribeStage();
                game.strangers.peaceful = true;
                var v = game.home;
                var hutInfo = Buildings.Of(BuildingKind.Hut);
                var huts3 = new[] { BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Fishing };
                float Reach(Transform hut) => hut.GetComponentsInChildren<MeshFilter>().Where(m => m.name.StartsWith("shed")).Max(m => m.sharedMesh.vertices.Max(p => { var w = hut.InverseTransformPoint(m.transform.TransformPoint(p)); return new Vector2(w.x, w.z).magnitude; }));
                // (Max passes over points that are no number at all, so those are looked for too.)
                bool Whole(Transform hut) => hut.GetComponentsInChildren<MeshFilter>().All(m => m.sharedMesh.vertices.All(p => !float.IsNaN(p.x + p.y + p.z)));
                bool Within(Transform hut, float r) => Whole(hut) && Reach(hut) < r + 0.45f;
                foreach (var kind in huts3) { var h = Buildings.Model(kind, null, Color.red); WorkHuts.Tools(kind, h, _ => true); Expect($"every point of the {kind.ToString().ToLowerInvariant()} hut is a real place", Whole(h)); Object.DestroyImmediate(h.gameObject); }
                bool Sheds(Transform hut) => hut.Cast<Transform>().Count(t => t.name.StartsWith("shed ")) >= 2;

                var shapes = Enumerable.Range(0, 4).Select(i => StrangerHuts.Hut(i, null, Color.red)).ToList();
                Debug.Log("[Spork] the sheds reach " + string.Join(", ", shapes.Select(h => Reach(h).ToString("0.00") + " m with " + h.Cast<Transform>().Count(t => t.name.StartsWith("shed ")) + " parts")));
                Expect("all four kinds of strangers' huts have a shed in their colour, with things under it, and it stays on the hut's ground",
                    shapes.All(h => Sheds(h) && h.Cast<Transform>().Count(t => t.name == "shed goods") == 3 && Within(h, StrangerHuts.Radius)));
                Expect("no two of them are made of the same parts", shapes.Select(h => string.Join(",", h.Cast<Transform>().Where(t => t.name.StartsWith("shed ")).Select(t => t.name))).Distinct().Count() == 4);
                foreach (var h in shapes) Object.DestroyImmediate(h.gameObject);

                Transform Heap(Good g) => v.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == g.ToString().ToLowerInvariant() && t.parent.name == "goods");
                Transform Extra(Good g) => v.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == g.ToString().ToLowerInvariant() && t.parent.name == "stored goods");
                void Set(Good g, int n) { v.Pay((g, v.Count(g))); v.Put(g, n); }
                Building Put(BuildingKind kind) { var p = RoomFor(game, kind).Value; var made = game.buildings.Put(kind, p, p, 1f); v.Finished(made, false); return made; }
                var goods = Enumerable.Range(0, Village.Kinds).Select(i => (Good)i).ToArray();
                foreach (var g in goods) Set(g, 50);
                Expect("before there is a hut everything lies by the fire", FlatGap(v.StoreAt, v.at) < 4f && goods.All(g => FlatGap(Heap(g).position, v.StoreAt) < 2f));

                var hut = Put(BuildingKind.Hut);
                Expect("your hut has a shed too", Sheds(hut.model) && Within(hut.model, hutInfo.radius));
                bool Under(Building b, Vector3 p) { var l = Quaternion.Inverse(b.model.rotation) * (p - b.at); return l.x > 1.3f && l.x < 3f && Mathf.Abs(l.z) < 1.4f; }
                Expect("with the first hut all seven goods move under its shed, away from the fire", goods.All(g => Under(hut, Heap(g).position) && FlatGap(Heap(g).position, v.at) > 5f));
                Expect("none lies in another", goods.All(g => goods.All(o => o == g || FlatGap(Heap(g).position, Heap(o).position) > 0.6f)));

                var second = Put(BuildingKind.Hut);
                Expect("a second hut has jars in its shed, and the goods stay where they are", second.model.Find("jars") != null && hut.model.Find("jars") == null && goods.All(g => Under(hut, Heap(g).position)));
                var store = Put(BuildingKind.Store);
                Expect("a store is empty as long as the shed is enough", goods.All(g => Extra(g) == null && Under(hut, Heap(g).position)));
                v.Put(Good.Wood, 30);
                Expect("what is too much for the shed lies in the store", v.Count(Good.Wood) == 80 && FlatGap(Extra(Good.Wood).position, store.at) < 2.6f && Heap(Good.Wood) != null && Extra(Good.Fruit) == null);

                // They bring things there, from every side.
                Set(Good.Fruit, 0);
                Set(Good.Wood, 0);
                foreach (var m in v.members)
                {
                    float gap = FlatGap(v.StoreSpot(m), v.StoreAt);
                    Expect($"there is a place to stand by the shed ({gap:0.0} m from the goods)", gap < v.StoreReach && !game.island.InObstacle(v.StoreSpot(m), 0.2f, out _));
                }
                foreach (var m in v.members) if (!m.chief) v.GiveJob(m, Job.Gatherer);
                game.day.time = 0.05f;
                float t = 0f;
                while (t < 200f && v.Count(Good.Fruit) == 0) { game.Step(dt); t += dt; }
                Expect($"a gatherer brings fruit to it ({t:0} s)", v.Count(Good.Fruit) > 0 && Under(hut, Heap(Good.Fruit).position));
                AutoSave.On = false;
                Expect("saved", game.Save());
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                v = game.home;
                var again = v.buildings.Find(b => b.kind == BuildingKind.Hut);
                Expect("after loading the goods are under the shed again", again.Done && Under(again, Heap(Good.Stone).position));
            }
            finally
            {
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] sheds check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures 92: each hut with its shed close by, and the village with the goods under it.
        public static void RenderShedPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenTribeStage();
            game.strangers.peaceful = true;
            var v = game.home;
            var cam = game.view.Cam;
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            try
            {
                foreach (var g in new[] { Good.Fruit, Good.Wood, Good.Stone, Good.Shell, Good.Meat, Good.Hide, Good.Fish }) v.Put(g, 30);
                RaiseStone(game);
                foreach (var kind in new[] { BuildingKind.Hut, BuildingKind.Hut }) { var p = RoomFor(game, kind).Value; v.Finished(game.buildings.Put(kind, p, p, 1f), false); }
                RaiseHuts(game, BuildingKind.Fishing);
                void Shot(string file) { game.hud.Canvas.enabled = false; Render(cam, Path.Combine(outDir, file)); Render(cam, Path.Combine(outDir, file)); }
                void Look(Vector3 at, float from) { game.view.LookAt(at, from); game.view.Snap(); game.Step(0.02f); }
                for (float t = 0f; t < 2f; t += 1f / 30f) game.Step(1f / 30f);
                Look(v.at, 32f);
                Shot("92-village-sheds.png");
                var hut = v.buildings.Find(b => b.kind == BuildingKind.Hut);
                var middle = hut.at + Vector3.up;
                Look(hut.at, 12f);
                Shot("92b-your-hut-above.png");
                // From lower down, from the side the drawing shows.
                void Low(Transform model, string file)
                {
                    cam.transform.position = model.TransformPoint(new Vector3(4.6f, 3.4f, 8.2f));
                    cam.transform.LookAt(model.TransformPoint(new Vector3(0.2f, 1.3f, 0f)));
                    Shot(file);
                }
                Low(hut.model, "92c-your-hut.png");
                Low(v.buildings.Find(b => b.kind == BuildingKind.Fishing).model, "92d-fishing-hut.png");
                var open = OnGround(v.at + new Vector3(0f, 0f, -14f));
                for (int i = 0; i < 4; i++)
                {
                    var h = StrangerHuts.Hut(i, null, new[] { new Color(0.86f, 0.25f, 0.2f), new Color(0.95f, 0.6f, 0.15f), new Color(0.3f, 0.45f, 0.9f), new Color(0.6f, 0.3f, 0.8f) }[i]);
                    h.SetPositionAndRotation(open, Quaternion.Euler(0f, 180f, 0f));
                    Low(h, "92" + (char)('e' + i) + "-" + TribeLibrary.Huts[i].ToLowerInvariant().Replace(" ", "") + ".png");
                    Object.DestroyImmediate(h.gameObject);
                }
            }
            finally { TribeStageGame.SetShadows(shadows); }
        }

        /// Pictures 91: the build menu at the start and later, each hut close by, the village with all of them, and a fisher.
        public static void RenderWorkHutPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenTribeStage();
            game.strangers.peaceful = true;
            var v = game.home;
            var cam = game.view.Cam;
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            void Run(float secs) { for (float t = 0f; t < secs; t += 1f / 30f) game.Step(1f / 30f); }
            void Shot(string file, bool hud = true)
            {
                if (hud) UiKit.CaptureWith(game.hud.Canvas, cam);
                game.hud.Canvas.enabled = hud;
                Render(cam, Path.Combine(outDir, file));
                Render(cam, Path.Combine(outDir, file));
                game.hud.Canvas.enabled = true;
                game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            void Look(Vector3 at, float from) { game.view.LookAt(at, from); game.view.Snap(); game.Step(0.02f); }
            void Learn(params Idea[] ideas) { foreach (var i in ideas) { v.stone.found.Add(i); v.Learned(i); } }
            try
            {
                RaiseStone(game);
                Learn(Idea.Spears, Idea.Paths);
                Run(1f);
                Look(v.at, 30f);
                game.hud.menu.Open();
                Shot("91-build-menu.png");
                game.hud.menu.Close();
                RaiseHuts(game);
                Learn(Idea.Baskets, Idea.Garden, Idea.Slings, Idea.Cooking, Idea.Fishing, Idea.Bridge);
                foreach (var job in new[] { Job.Fisher, Job.Gatherer, Job.Hunter }) game.Join(v, v.Chief.body.design, job);
                v.Put(Good.Fish, 30); v.Put(Good.Wood, 30); v.Put(Good.Meat, 20);
                Run(3f);
                Look(v.at, 30f);
                Shot("91b-village-huts.png");
                game.hud.menu.Open();
                Shot("91c-build-menu-later.png");
                game.hud.menu.Close();
                int n = 0;
                foreach (var kind in new[] { BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Fishing })
                {
                    var b = v.buildings.Find(o => o.kind == kind);
                    // (Turned to the front, as the camera sees it.)
                    b.model.rotation = Quaternion.Euler(0f, 205f, 0f);
                    Look(b.at + Vector3.up, 9f);
                    Shot("91" + (char)('d' + n++) + "-" + kind.ToString().ToLowerInvariant() + "-hut.png", false);
                }
                var spot = game.sites.all.First(s => s.work == Work.Fish);
                var who = v.members.First(m => m.job == Job.Fisher);
                who.transform.position = spot.stand.Value;
                who.OrderWork(spot, spot.stand.Value);
                Look(spot.stand.Value, 9f);
                Run(1.5f);
                Shot("91g-fisher.png");
            }
            finally { TribeStageGame.SetShadows(shadows); }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.EditorTools
{
    /// The tribe stage: the tribe maker's check and pictures, and running all the stage's checks (the others are in TribeView).
    public static partial class SporkBuilder
    {
        static readonly System.Action[] TribeChecksA = { CheckTribeMaker, BuildTribeStage, CheckWayFinder, CheckTribeOrders, CheckVillage, CheckIdeas, CheckIdeasIslands, CheckWorkHuts, CheckHutJobs, CheckSheds, CheckFirstFire, CheckTribeSave, CheckTutorial, CheckFireParty, CheckDances, CheckTribeSounds, CheckTribeMusic, CheckSharedIsland, CheckTribeDress, CheckTribeEnding };
        static readonly System.Action[] TribeChecksB = { CheckStrangers, CheckStrangersIslands, CheckTribeFights, CheckRaids, CheckFeast, CheckTribeMap, CheckTribeWall, CheckTribeWallIslands, CheckDream, CheckTribeColours, CheckTribeFeel, CheckThinkingHut, CheckTribeWild, CheckTribeDiet, CheckTribeSpeed,
            RenderTribePreviews, RenderVillagePreviews, RenderIdeasPreviews, RenderStrangersPreviews, RenderFightPreviews, RenderWorkHutPreviews, RenderShedPreviews, RenderFeastPreviews, RenderSharedPreviews, RenderEndingPreviews };

        /// Runs just the tribe stage's checks, in one go (CheckEverything runs these too).
        public static void CheckTribe() => RunChecks(TribeChecksA.Concat(TribeChecksB).ToArray());
        /// The same in two halves, for two copies of the project side by side.
        public static void CheckTribeA() => RunChecks(TribeChecksA);
        public static void CheckTribeB() => RunChecks(TribeChecksB);

        /// Check: the code word opens the tribe maker; New, Edit and Delete (asks twice) work; the name, mood, likes and hut
        /// are set with the real buttons, and everything comes back from the file; picking four for a game is fair, never
        /// doubles, and only uses stand-ins to fill up. (It saves to a scratch file here, never the real list.)
        /// (That a change in the maker leaves a saved game alone is in CheckStrangers.)
        [MenuItem("Spork/Check Tribe Maker")]
        public static void CheckTribeMaker()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenCreatureStage();
            var maker = game.tribeMaker;
            var ed = game.editor;
            var cam = game.cam.Cam;
            string scratch = Path.GetFullPath("Temp/tribes-check.json");
            string realBefore = File.Exists(TribeLibrary.ProjectFile) ? File.ReadAllText(TribeLibrary.ProjectFile) : null;
            if (File.Exists(scratch)) File.Delete(scratch);
            TribeLibrary.TestFile = scratch;
            TribeLibrary.Load();

            // Presses a button that can be seen and pressed, by its name (in a row of the list, or anywhere).
            void Press(string name, int row = -1)
            {
                Transform under = row < 0 ? maker.Canvas.transform : maker.Canvas.GetComponentsInChildren<Image>().Where(i => i.name == "row").ElementAt(row).transform;
                under.GetComponentsInChildren<Button>().Single(b => b.name == name && b.interactable).onClick.Invoke();
            }
            bool Shows(string text) => maker.Canvas.GetComponentsInChildren<Text>().Any(t => t.text.Contains(text));
            void Picture(Canvas canvas, string file)
            {
                Spork.UI.UiKit.CaptureWith(canvas, cam);
                Render(cam, Path.Combine(outDir, file));
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            try
            {
                Expect("with nothing saved the list is empty", TribeLibrary.All.Count == 0);
                var stand = TribeLibrary.StandIns();
                Expect("the four stand-ins are the Mudlarks, Quillbacks, Driftfolk and Rumblers", stand.Select(t => t.name).SequenceEqual(new[] { "Mudlarks", "Quillbacks", "Driftfolk", "Rumblers" }));
                Expect("each has its own mood, hut, likes and colour", stand.Select(t => t.mood).Distinct().Count() == 4 && stand.Select(t => t.hut).Distinct().Count() == 4
                    && stand.SelectMany(t => t.likes).Distinct().Count() == 8 && stand.Select(t => t.design.bodyColor).Distinct().Count() == 4);
                Expect("each can eat, see and walk, and they don't all eat the same", stand.All(t => { var s = CreatureStats.From(t.design); return s.diet != Diet.None && s.sight > 0f && s.legPairs > 0; })
                    && stand.Select(t => CreatureStats.From(t.design).diet).Distinct().Count() == 3);

                game.book.Show(true);
                foreach (char c in "hello" + CreatureStageGame.TribeCode) game.TypeForCheck(c);
                Expect("typing the code while walking opens the tribe maker", maker.IsOpen && !game.maker.IsOpen && game.mode == CreatureStageGame.Mode.Editing && !game.hud.Canvas.enabled);
                Expect("the creature book (its key is the code's last letter) isn't left open over it", !game.book.IsOpen);
                Expect("the empty list says what to do", Shows("No tribes yet") && Shows("0 of 12 made"));

                Press("new");
                Expect("New opens the creature creator with every part and free DNA", ed.IsOpen && ed.MakerMode && !maker.IsOpen
                    && ed.PlacePart(CreaturePartCatalog.Get("horn"), 0.95f, 0f) && ed.PlacePart(CreaturePartCatalog.Get("eye_reptile"), 0.85f, 50f));
                Expect("without the wild creatures' kind picker", ed.Canvas.transform.Find("Kind") != null && !ed.Canvas.transform.Find("Kind").gameObject.activeSelf);
                ed.working.name = "Check Folk";
                var orange = new Color(0.9f, 0.5f, 0.3f);
                ed.SetColor(orange);
                ed.Close();
                var all = TribeLibrary.All;
                Expect("Done adds the tribe and opens its details", all.Count == 1 && all[0].name == "Check Folk" && all[0].design.parts.Any(p => p.id == "horn") && maker.IsOpen && maker.Shown == all[0]);

                Press("mood Grumpy");
                Press("hut Stilt house");
                Press("idea Drums");
                Press("idea Face paint");
                Expect("mood, hut and two likes are set with the buttons", all[0].Mood == TribeMood.Grumpy && TribeLibrary.Huts[all[0].hut] == "Stilt house"
                    && all[0].likes.SequenceEqual(new[] { (int)Idea.Drums, (int)Idea.FacePaint }));
                Press("idea Face paint");
                Press("idea Rafts");
                Expect("there are always two different likes: a third takes the place of the oldest", all[0].likes.SequenceEqual(new[] { (int)Idea.FacePaint, (int)Idea.Rafts }));
                var field = maker.Canvas.GetComponentsInChildren<InputField>().Single();
                field.text = "  Reef Folk ";
                field.onEndEdit.Invoke(field.text);
                Expect("a new name is taken by the tribe and its creature", all[0].name == "Reef Folk" && all[0].design.name == "Reef Folk" && Shows("Reef Folk"));
                field.text = "   ";
                field.onEndEdit.Invoke(field.text);
                Expect("an empty name keeps the old one", all[0].name == "Reef Folk" && field.text == "Reef Folk");
                Picture(maker.Canvas, "79b-tribe-details.png");

                string was = JsonUtility.ToJson(all[0]);
                TribeLibrary.Load();
                Expect("everything about it comes back from the file", TribeLibrary.All.Count == 1 && TribeLibrary.All[0] != all[0] && JsonUtility.ToJson(TribeLibrary.All[0]) == was);
                all = TribeLibrary.All;

                Press("done");
                Expect("Done goes back to the list, which shows the tribe", maker.Shown == null && Shows("Reef Folk") && Shows("Likes Face paint, Rafts") && Shows("1 of 12 made"));
                Press("details", 0);
                Expect("Details opens it again", maker.Shown == all[0]);
                Press("edit creature");
                Expect("its creature can be changed from there", ed.IsOpen && ed.working.name == "Reef Folk");
                ed.Close();
                Expect("which leads back to the details", maker.IsOpen && maker.Shown == all[0]);
                Press("done");
                Press("edit", 0);
                Expect("Edit opens its creature", ed.IsOpen && ed.working.parts.Any(p => p.id == "horn"));
                Expect("in the colour it was painted", ed.working.bodyColor == orange && ed.body.SkinMaterial.GetColor("_BaseColor") == orange
                    && ed.body.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterial == ed.body.SkinMaterial));
                ed.working.name = "Renamed";
                Picture(ed.Canvas, "79c-tribe-creator.png");
                Picture(ed.Canvas, "79c-tribe-creator.png");
                ed.Close();
                Expect("and Done changes it in place, keeping the rest", maker.IsOpen && maker.Shown == null && all.Count == 1 && all[0].name == "Renamed" && all[0].design.bodyColor == orange && all[0].Mood == TribeMood.Grumpy
                    && all[0].likes.SequenceEqual(new[] { (int)Idea.FacePaint, (int)Idea.Rafts }) && File.ReadAllText(scratch).Contains("Renamed"));

                Press("new");
                ed.working.name = "Second";
                ed.Close();
                Press("done");
                Press("delete", 0);
                Expect("Delete asks first", all.Count == 2 && Shows("Sure?"));
                Press("delete", 1);
                Expect("pressing it on another tribe asks about that one instead", all.Count == 2);
                Press("delete", 1);
                Expect("and the second press deletes it, in the file too", all.Count == 1 && all[0].name == "Renamed" && !File.ReadAllText(scratch).Contains("Second"));

                // Picking four for a new game.
                var standNames = stand.Select(t => t.name).ToList();
                List<TribeEntry> Made(int n) => Enumerable.Range(0, n).Select(i =>
                {
                    var t = stand[i % 4].Clone();
                    t.name = t.design.name = "Own " + i;
                    t.mood = (i + i / 4) % 4;
                    t.hut = (i + i / 4) % 4;
                    t.likes = new[] { i + 1, i + 4 };
                    return t;
                }).ToList();
                var rnd = new System.Random(7);
                (bool four, HashSet<string> seen) Picks(int own)
                {
                    TribeLibrary.UseForNow(Made(own));
                    bool four = true;
                    var seen = new HashSet<string>();
                    for (int i = 0; i < 200; i++)
                    {
                        var names = TribeLibrary.Pick(TribeLibrary.PerGame, rnd).Select(t => t.name).ToList();
                        four &= names.Count == 4 && names.Distinct().Count() == 4 && names.Count(n => n.StartsWith("Own")) == Mathf.Min(own, 4);
                        seen.UnionWith(names);
                    }
                    return (four, seen);
                }
                var twelve = Picks(12);
                Expect("with 12 tribes, 200 picks give four different ones each time, every tribe turns up, and no stand-in does", twelve.four && twelve.seen.Count == 12 && !twelve.seen.Overlaps(standNames));
                var exact = Picks(4);
                Expect("with 4 tribes it is always those four", exact.four && exact.seen.Count == 4 && !exact.seen.Overlaps(standNames));
                var two = Picks(2);
                Expect("with 2, both come and two stand-ins fill up (each of the four turns up)", two.four && two.seen.Count == 6);
                var none = Picks(0);
                Expect("with none, it is the four stand-ins", none.four && none.seen.SetEquals(standNames));

                TribeLibrary.UseForNow(Made(12));
                var picked = TribeLibrary.Pick(12, rnd).Single(t => t.name == "Own 0");
                string copy = JsonUtility.ToJson(picked);
                var source = TribeLibrary.All[0];
                source.name = source.design.name = "Changed";
                source.design.bodyColor = Color.black;
                source.likes[0] = (int)Idea.Rafts;
                Expect("a picked tribe is a copy that later changes don't touch", JsonUtility.ToJson(picked) == copy);

                // A list of twelve, over two pages.
                TribeLibrary.UseForNow(Made(12));
                maker.Show(true);
                Expect("twelve tribes take two pages", Shows("12 of 12 made") && Shows("1 / 2"));
                Press("delete", 1);
                Picture(maker.Canvas, "79-tribe-maker.png");
                Press("next");
                Expect("and the arrow shows the rest", Shows("Own 11") && !Shows("Own 6"));

                Press("close");
                Expect("Close goes back to walking", !maker.IsOpen && game.mode == CreatureStageGame.Mode.Walking && game.hud.Canvas.enabled);
                foreach (char c in CreatureStageGame.MakerCode) game.TypeForCheck(c);
                Expect("the wild creatures' code still opens their own maker", game.maker.IsOpen && !maker.IsOpen);
                game.CloseMaker();
            }
            finally
            {
                TribeLibrary.TestFile = null;
                TribeLibrary.Load();
                if (File.Exists(scratch)) File.Delete(scratch);
            }
            Expect("the real list of tribes wasn't touched", realBefore == (File.Exists(TribeLibrary.ProjectFile) ? File.ReadAllText(TribeLibrary.ProjectFile) : null));
            RenderStandIns(outDir);
            Debug.Log("[Spork] tribe maker check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// A picture of the four stand-in tribes' creatures side by side.
        static void RenderStandIns(string outDir)
        {
            ReleaseUiInput();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            UseCellMaterials();
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.78f, 0.9f);
            cam.fieldOfView = 30f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            Object.FindAnyObjectByType<Light>().transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 5f;
            ground.GetComponent<Renderer>().sharedMaterial = CellAssets.part;
            CellAssets.Tint(ground.GetComponent<Renderer>(), new Color(0.6f, 0.5f, 0.72f));
            var tribes = TribeLibrary.StandIns();
            for (int i = 0; i < tribes.Count; i++)
            {
                var go = new GameObject(tribes[i].name);
                var body = go.AddComponent<CreatureBody>();
                body.Build(tribes[i].design);
                body.Animate(0.5f);
                go.transform.SetPositionAndRotation(new Vector3((i - 1.5f) * 2.4f, 0f, 0f), Quaternion.Euler(0f, 140f, 0f));
            }
            cam.transform.position = new Vector3(0f, 3.2f, -12.5f);
            cam.transform.LookAt(new Vector3(0f, 0.7f, 0f));
            string file = Path.Combine(outDir, "79d-stand-in-tribes.png");
            Render(cam, file);   // the first picture of a new scene can miss its light
            Render(cam, file);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using Spork.ModernWarStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.EditorTools
{
    /// The modern war stage: the civilization maker's check and pictures.
    public static partial class SporkBuilder
    {
        /// Check: the code word opens the civilization maker; New, Edit and Delete (asks twice) work with the real buttons; no
        /// empty name and no two alike; everything comes back from the file; stand-ins fill up to twelve; drawing twelve for
        /// a game is fair and never doubles. (It saves to a scratch file here, never the real list.)
        [MenuItem("Spork/Check Civilization Maker")]
        public static void CheckCivMaker()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenCreatureStage();
            var maker = game.civMaker;
            var ed = game.editor;
            var cam = game.cam.Cam;
            string scratch = Path.GetFullPath("Temp/civilizations-check.json");
            string realBefore = File.Exists(CivLibrary.ProjectFile) ? File.ReadAllText(CivLibrary.ProjectFile) : null;
            if (File.Exists(scratch)) File.Delete(scratch);
            CivLibrary.TestFile = scratch;
            CivLibrary.Load();

            // Presses a button that can be seen and pressed, by its name (in a row of the list, or anywhere).
            void Press(string name, int row = -1)
            {
                Transform under = row < 0 ? maker.Canvas.transform : maker.Canvas.GetComponentsInChildren<Image>().Where(i => i.name == "row").ElementAt(row).transform;
                under.GetComponentsInChildren<Button>().Single(b => b.name == name && b.interactable).onClick.Invoke();
            }
            bool Shows(string text) => maker.Canvas.GetComponentsInChildren<Text>().Any(t => t.text.Contains(text));
            int StandInsShown() => maker.Canvas.GetComponentsInChildren<Text>().Count(t => t.text == "stand-in");
            void Picture(Canvas canvas, string file)
            {
                Spork.UI.UiKit.CaptureWith(canvas, cam);
                Render(cam, Path.Combine(outDir, file));
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            try
            {
                var stand = CivLibrary.StandIns();
                Expect("with nothing saved the list is empty, and twelve stand-ins fill it", CivLibrary.All.Count == 0 && CivLibrary.Fillers().Count == 12 && stand.Count == 12 && stand.All(s => s.standIn));
                Expect("they have twelve names and twelve looks", stand.Select(s => s.Name).Distinct().Count() == 12 && stand.Select(s => Looks(s.design)).Distinct().Count() == 12);
                var others = SpeciesLibrary.Defaults().Concat(SpeciesLibrary.All).Select(e => e.design).Concat(TribeLibrary.StandIns().Concat(TribeLibrary.All).Select(t => t.design)).ToList();
                var copies = stand.Where(s => others.Any(o => o.name == s.Name || Looks(o) == Looks(s.design) || SameSpine(o, s.design))).Select(s => s.Name).ToList();
                Expect("none is a copy of a wild creature or a tribe" + (copies.Count > 0 ? " (" + string.Join(", ", copies) + ")" : ""), copies.Count == 0);
                Expect("each can eat and see", stand.All(s => { var n = CreatureStats.From(s.design); return n.diet != Diet.None && n.sight > 0f; }));

                foreach (char c in "hello" + CreatureStageGame.CivCode) game.TypeForCheck(c);
                Expect("typing the code while walking opens the civilization maker, and only that", maker.IsOpen && !game.maker.IsOpen && !game.tribeMaker.IsOpen && !game.book.IsOpen
                    && game.mode == CreatureStageGame.Mode.Editing && !game.hud.Canvas.enabled);
                Expect("the list says nothing is made yet and shows the stand-ins, which can't be changed", Shows("0 of 12 made") && StandInsShown() == 7 && Shows("1 / 2")
                    && !maker.Canvas.GetComponentsInChildren<Button>().Any(b => b.name == "edit" || b.name == "delete"));
                Press("next");
                Expect("the arrow shows the other five", StandInsShown() == 5);
                Press("prev");

                Press("new");
                Expect("New opens the creature creator with every part and free DNA", ed.IsOpen && ed.MakerMode && !maker.IsOpen
                    && ed.PlacePart(CreaturePartCatalog.Get("horn"), 0.95f, 0f) && ed.PlacePart(CreaturePartCatalog.Get("eye_reptile"), 0.85f, 50f));
                Expect("without the wild creatures' kind picker", !ed.Canvas.transform.Find("Kind").gameObject.activeSelf);
                ed.working.name = "   ";
                ed.Close();
                Expect("Done with no name stays in the creator and says why", ed.IsOpen && !maker.IsOpen && ed.InfoText.Contains("name") && CivLibrary.All.Count == 0);
                ed.working.name = "  Check Folk ";
                ed.SetColor(new Color(0.9f, 0.5f, 0.3f));
                ed.Close();
                var all = CivLibrary.All;
                Expect("Done adds it to the list and saves it", all.Count == 1 && all[0].Name == "Check Folk" && !all[0].standIn && all[0].design.parts.Any(p => p.id == "horn")
                    && maker.IsOpen && Shows("Check Folk") && Shows("1 of 12 made") && File.ReadAllText(scratch).Contains("Check Folk"));
                Expect("and it takes a stand-in's place", CivLibrary.Fillers().Count == 11 && StandInsShown() == 6);

                Press("new");
                ed.working.name = "check FOLK ";
                ed.Close();
                Expect("a name that is taken (whatever its big letters) stays in the creator and says so", ed.IsOpen && all.Count == 1 && ed.InfoText.Contains("already") && ed.InfoText.Contains("Check Folk"));
                Picture(ed.Canvas, "110b-civ-creator.png");
                Picture(ed.Canvas, "110b-civ-creator.png");
                ed.working.name = "Second";
                ed.Close();
                Expect("with another name it is added", !ed.IsOpen && all.Count == 2 && all[1].Name == "Second");

                Press("edit", 0);
                Expect("Edit opens that creature", ed.IsOpen && ed.working.name == "Check Folk" && ed.working.parts.Any(p => p.id == "horn"));
                ed.Close();
                Expect("which may keep its own name", !ed.IsOpen && all.Count == 2 && all[0].Name == "Check Folk");
                Press("edit", 0);
                ed.working.name = "Second";
                ed.Close();
                Expect("but not take another's", ed.IsOpen && all[0].Name == "Check Folk");
                ed.working.name = "Renamed";
                ed.Close();
                Expect("a new name is changed in place", !ed.IsOpen && maker.IsOpen && all.Count == 2 && all[0].Name == "Renamed" && File.ReadAllText(scratch).Contains("Renamed"));

                string was = JsonUtility.ToJson(all[0]);
                CivLibrary.Load();
                Expect("everything about it comes back from the file", CivLibrary.All.Count == 2 && CivLibrary.All[0] != all[0] && JsonUtility.ToJson(CivLibrary.All[0]) == was);
                all = CivLibrary.All;
                maker.Show(true);

                Press("delete", 0);
                Expect("Delete asks first", all.Count == 2 && Shows("Sure?"));
                Press("delete", 1);
                Expect("pressing it on another asks about that one instead", all.Count == 2);
                Press("delete", 1);
                Expect("and the second press deletes it, in the file too", all.Count == 1 && all[0].Name == "Renamed" && !File.ReadAllText(scratch).Contains("Second"));

                File.WriteAllText(scratch, File.ReadAllText(scratch).Replace("Renamed", ""));
                CivLibrary.Load();
                Expect("a file with an empty name in it is put right", CivLibrary.All.Count == 1 && CivLibrary.All[0].Name.StartsWith("Civilization"));

                // Something very odd: no legs, no mouth, no eyes.
                CivLibrary.UseForNow(new List<CivEntry>());
                maker.Show(true);
                Press("new");
                ed.working.name = "Odd";
                ed.working.legs.Clear();
                ed.working.parts.Clear();
                ed.Close();
                Expect("a creature of any kind is allowed", !ed.IsOpen && CivLibrary.All.Count == 1 && Shows("no mouth") && Shows("no legs"));

                // Drawing twelve for a new game.
                var standNames = stand.Select(t => t.Name).ToList();
                List<CivEntry> Made(int n) => Enumerable.Range(0, n).Select(i =>
                {
                    var c = stand[i % 12].Clone();
                    c.standIn = false;
                    c.Name = "Own " + i;
                    return c;
                }).ToList();
                var rnd = new System.Random(7);
                (bool right, HashSet<string> seen) Picks(int own)
                {
                    CivLibrary.UseForNow(Made(own));
                    bool right = true;
                    var seen = new HashSet<string>();
                    for (int i = 0; i < 200; i++)
                    {
                        var names = CivLibrary.Pick(CivLibrary.PerGame, rnd).Select(t => t.Name).ToList();
                        right &= names.Count == 12 && names.Distinct().Count() == 12 && names.Count(n => n.StartsWith("Own")) == Mathf.Min(own, 12);
                        seen.UnionWith(names);
                    }
                    return (right, seen);
                }
                var twenty = Picks(20);
                Expect("with 20 made, 200 games have twelve different ones each time, every one turns up, and no stand-in does", twenty.right && twenty.seen.Count == 20 && !twenty.seen.Overlaps(standNames));
                var five = Picks(5);
                Expect("with 5, all five always come and stand-ins fill up", five.right && five.seen.Count(n => n.StartsWith("Own")) == 5);
                var none = Picks(0);
                Expect("with none, it is the twelve stand-ins", none.right && none.seen.SetEquals(standNames));
                var taken = Made(3);
                taken[0].Name = stand[4].Name;
                CivLibrary.UseForNow(taken);
                var mixed = CivLibrary.Pick(12, rnd);
                Expect("a stand-in whose name the designer used stays away", mixed.Count == 12 && mixed.Select(e => e.Name).Distinct().Count() == 12 && mixed.Single(e => e.Name == stand[4].Name).standIn == false);

                CivLibrary.UseForNow(Made(12));
                var picked = CivLibrary.Pick(12, rnd).Single(t => t.Name == "Own 0");
                string copy = JsonUtility.ToJson(picked);
                CivLibrary.All[0].Name = "Changed";
                CivLibrary.All[0].design.bodyColor = Color.black;
                Expect("a drawn one is a copy that later changes don't touch", JsonUtility.ToJson(picked) == copy);

                // A list with some of each.
                CivLibrary.UseForNow(Made(4));
                maker.Show(true);
                Press("delete", 1);
                Expect("four made: they come first, and eight stand-ins after them", Shows("4 of 12 made") && StandInsShown() == 3 && Shows("Own 3"));
                Picture(maker.Canvas, "110a-civ-maker.png");

                Press("close");
                Expect("Close goes back to walking", !maker.IsOpen && game.mode == CreatureStageGame.Mode.Walking && game.hud.Canvas.enabled);
                foreach (char c in CreatureStageGame.MakerCode) game.TypeForCheck(c);
                Expect("the wild creatures' code still opens their own maker", game.maker.IsOpen && !maker.IsOpen);
                game.CloseMaker();
                foreach (char c in CreatureStageGame.TribeCode) game.TypeForCheck(c);
                Expect("and the tribes' code theirs", game.tribeMaker.IsOpen && !maker.IsOpen);
                game.CloseMaker();
            }
            finally
            {
                CivLibrary.TestFile = null;
                CivLibrary.Load();
                if (File.Exists(scratch)) File.Delete(scratch);
            }
            Expect("the real list of civilizations wasn't touched", realBefore == (File.Exists(CivLibrary.ProjectFile) ? File.ReadAllText(CivLibrary.ProjectFile) : null));
            RenderCivStandIns(outDir);
            Debug.Log("[Spork] civilization maker check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// A creature's parts and feet in a few letters, to tell two shapes apart whatever their colours.
        static string Looks(CreatureDesign d) => string.Join(",", d.parts.Select(p => p.id).OrderBy(i => i)) + "|" + string.Join(",", d.legs.Select(l => l.footId).OrderBy(i => i));

        static bool SameSpine(CreatureDesign a, CreatureDesign b) => a.sections.Count == b.sections.Count
            && a.sections.Zip(b.sections, (s, t) => Mathf.Abs(s.width - t.width) + Mathf.Abs(s.height - t.height) + Mathf.Abs(s.rise - t.rise)).Sum() < 0.05f * a.sections.Count;

        /// A picture of the twelve stand-ins in three rows.
        static void RenderCivStandIns(string outDir)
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
            var civs = CivLibrary.StandIns();
            for (int i = 0; i < civs.Count; i++)
            {
                var go = new GameObject(civs[i].Name);
                var body = go.AddComponent<CreatureBody>();
                body.Build(civs[i].design);
                body.Animate(0.5f);
                go.transform.SetPositionAndRotation(new Vector3((i % 4 - 1.5f) * 2.7f, 0f, (i / 4 - 1f) * -2.6f), Quaternion.Euler(0f, 140f, 0f));
            }
            cam.transform.position = new Vector3(0f, 8f, -14f);
            cam.transform.LookAt(new Vector3(0f, 0.3f, 0f));
            string file = Path.Combine(outDir, "110c-civ-stand-ins.png");
            Render(cam, file);   // the first picture of a new scene can miss its light
            Render(cam, file);
        }
    }
}

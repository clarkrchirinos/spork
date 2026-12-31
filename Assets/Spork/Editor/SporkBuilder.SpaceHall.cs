using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The hall of creatures (specs/space-stage.md): who finishes the creature stage lives in space in later games.
    public static partial class SporkBuilder
    {
        /// Check: a finished creature is kept once, with its name, and is there in the next game but not in its own; old saved games give theirs
        /// and stay as they are; a damaged or missing list; and without a test file the checks have no hall at all.
        [MenuItem("Spork/Check Creature Hall")]
        public static void CheckCreatureHall()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] creature hall: " + (ok ? "ok    " : "WRONG ") + what); }
            var dir = Path.GetFullPath("Logs/test-save/hall");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, CreatureHall.FileName);
            void Again() => CreatureHall.TestFile = file;
            // (What the player really has: it is only looked at.)
            string real = Path.Combine(Application.persistentDataPath, CreatureHall.FileName);
            var before = SaveGame.OldSaves().Append(real).ToDictionary(f => f, f => File.Exists(f) ? File.GetLastWriteTimeUtc(f).Ticks + " " + System.Convert.ToBase64String(File.ReadAllBytes(f)) : "");
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                CreatureHall.TestFile = null;
                CreatureHall.Keep(CreatureDesign.Starter());
                Say(CreatureHall.All.Count == 1 && File.Exists(real) == (before[real] != ""), "a check without a list of its own writes none");

                Again();
                Say(CreatureHall.All.Count == 0, "nobody is there at first");

                // As in the game: the brain is full, the hilltop, the creator for the last time, Light the fire!
                var game = OpenCreatureStage();
                game.AddXp(Brain.Total);
                for (int i = 0; i < 1200 && !game.editor.IsOpen; i++) game.Step(0.05f);
                Say(game.editor.IsOpen && game.editor.LastTime && CreatureHall.All.Count == 0, "before the last creator nobody is kept");
                game.editor.working.name = "Tumblefoot";
                game.editor.working.bodyColor = new Color(0.8f, 0.3f, 0.5f);
                game.editor.DoneButton.onClick.Invoke();
                var made = game.design.Clone();
                Say(CreatureHall.All.Count == 1 && CreatureHall.All[0].name == "Tumblefoot" && CreatureHall.SameLooks(CreatureHall.All[0], made), "who lights the fire is in the hall, with its name and looks");
                StageHandoff.TakeTribe();
                CreatureHall.Keep(made);
                Again();
                Say(CreatureHall.All.Count == 1 && CreatureHall.SameLooks(CreatureHall.All[0], made), "once only, also after the game was closed and opened again");
                Say(CreatureHall.Others(made).Count == 0, "it isn't out there in its own game");
                var changed = made.Clone();
                changed.sections[2].width += 0.05f;
                Say(CreatureHall.Others(changed).Count == 0, "nor when it was changed a little");
                var next = CreatureDesign.Starter();
                next.name = "Somebody else";
                var others = CreatureHall.Others(next);
                Say(others.Count == 1 && others[0].name == "Tumblefoot", "in the next game it is, under its own name");
                var body = new GameObject("body").AddComponent<CreatureBody>();
                body.Build(others[0]);
                Say(body.Height > 0.2f, "and a body can be made of it");
                Object.DestroyImmediate(body.gameObject);
                next.name = "  ";
                CreatureHall.Keep(next);
                Say(CreatureHall.All.Count == 2 && CreatureHall.All[1].name == "Walker", "without a name it is called Walker");

                // Old saved games.
                string Old(string name, string stage, CreatureDesign c)
                {
                    var path = Path.Combine(dir, name);
                    File.WriteAllText(path, JsonUtility.ToJson(new SaveData { stage = stage, creature = c, savedAt = "2026-01-01 10:00" }, true));
                    File.SetLastWriteTimeUtc(path, new System.DateTime(2026, 1, 1));
                    return path;
                }
                CreatureDesign Named(string n, float green) { var d = CreatureDesign.Starter(); d.name = n; d.bodyColor = new Color(0.3f, green, 0.4f); return d; }
                var files = new[]
                {
                    Old("a.json", StageHandoff.TribeScene, Named("Oldest", 0.2f)), Old("b.json", StageHandoff.ModernScene, Named("Older", 0.4f)), Old("c.json", StageHandoff.WarScene, Named("Older", 0.4f)),
                    Old("d.json", StageHandoff.CreatureScene, Named("Not finished", 0.6f)), Old("e.json", StageHandoff.TribeScene, new CreatureDesign { name = "Nothing" }), Path.Combine(dir, "f.json"), Path.Combine(dir, "not there.json"),
                };
                File.WriteAllText(files[5], "{ \"stage\": \"TribeStage\", \"creat");
                var were = files.Take(6).Select(f => File.ReadAllText(f) + File.GetLastWriteTimeUtc(f).Ticks).ToList();
                CreatureHall.BringFrom(files);
                Say(CreatureHall.All.Select(c => c.name).SequenceEqual(new[] { "Tumblefoot", "Walker", "Oldest", "Older" }), "old saved games bring those who were finished, each once: " + string.Join(", ", CreatureHall.All.Select(c => c.name)));
                Say(were.SequenceEqual(files.Take(6).Select(f => File.ReadAllText(f) + File.GetLastWriteTimeUtc(f).Ticks)), "and are exactly as they were");
                Again();
                CreatureHall.BringFrom(new[] { Old("g.json", StageHandoff.TribeScene, Named("Too late", 0.9f)) });
                Say(CreatureHall.All.Count == 4, "they are looked through only once");

                // Damaged, and gone.
                CreatureHall.Keep(Named("Newest", 0.7f));
                string whole = File.ReadAllText(file);
                File.WriteAllText(file, whole.Substring(0, whole.Length / 2));
                Again();
                Say(CreatureHall.All.Count == 4 && File.Exists(file + ".damaged"), "a damaged list: the one before it is used, and the damaged one is put aside");
                CreatureHall.Keep(Named("After", 0.1f));
                Again();
                Say(CreatureHall.All.Count == 5 && CreatureHall.All[4].name == "After", "and it goes on from there");
                File.WriteAllText(file, whole.Replace("snout_land", "no_such_part"));
                Again();
                Say(CreatureHall.All.All(c => c.parts.All(p => CreaturePartCatalog.Get(p.id) != null)), $"who can't be drawn is left out ({CreatureHall.All.Count} are left)");
                foreach (var f in new[] { file, file + ".bak" }) File.Delete(f);
                Again();
                Say(CreatureHall.All.Count == 0, "without a list it begins anew");

                // The real old saves, read into the test list.
                CreatureHall.BringFromOldSaves();
                Debug.Log("[Spork] creature hall: from this computer: " + string.Join(", ", CreatureHall.All.Select(c => c.name)));
                Say(before.All(b => (File.Exists(b.Key) ? File.GetLastWriteTimeUtc(b.Key).Ticks + " " + System.Convert.ToBase64String(File.ReadAllBytes(b.Key)) : "") == b.Value), "the player's own files are exactly as they were");
            }
            finally { CreatureHall.TestFile = null; SaveGame.pathOverride = null; }
            Debug.Log("[Spork] creature hall check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

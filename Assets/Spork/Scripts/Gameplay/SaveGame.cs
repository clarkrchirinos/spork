using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.Fish;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Everything a saved game needs to carry on where the player left off, in any stage.
    [System.Serializable]
    public class SaveData
    {
        /// Which scene to open.
        public string stage;
        public string savedAt;
        public int dna;
        // The cell stage.
        public CellDesign cell;
        public float progress;
        public int zone;
        public List<string> unlocked = new List<string>();
        // The fish stage.
        public FishDesign fish;
        public int goal, foodEaten, youngHome, pearls;
        public bool hasHome;
        public Vector3 position;
        public float yaw, health = 1f;
        // The creature stage. Creatures are named "nest.member" (their place in the wildlife lists).
        public CreatureDesign creature;
        public int xp, deaths;
        /// Which island it is (a save from before the islands differed has 0, the first one).
        public int map;
        /// How full its belly is (a save from before there was hunger starts full).
        public float hunger = 1f;
        /// Which goal it is at, and how much of it is done (see LandGoals).
        public int landGoal, landCount;
        public List<string> places = new List<string>(), friends = new List<string>(), beatenOnce = new List<string>(), pack = new List<string>();
        public List<int> foughtNests = new List<int>(), beatenNests = new List<int>(), metNests = new List<int>(), dugPiles = new List<int>();
        // The tribe stage (with the creature, the DNA and the island above).
        public TribeSave tribe;
        // The war stage. (The tribe stage above stays in the save, so the village is still there to go back to.)
        public WarSave war;
        // The modern war stage, many years later. (The island, the creature and the war above are still needed there.)
        public Spork.ModernWarStage.ModernSave modern;
        /// The space stage (version 0: not begun).
        public Spork.SpaceStage.SpaceSave space;
    }

    /// One saved game, kept in a file on the player's computer. Save (in the pause menu) writes it; Continue on the main
    /// menu reads it back and opens the stage it was saved in, which picks it up with TakePending.
    public static class SaveGame
    {
        public const string FileName = "spork-save.json";
        /// The checks point this somewhere else, so they never touch the player's own save.
        public static string pathOverride;
        public static string FilePath => pathOverride ?? System.IO.Path.Combine(Application.persistentDataPath, FileName);

        /// The game was called Spork first, then Odd Breed, Wild Form and Odd Form for a short while each, and Odd Breed again. Unity keeps a player's files in a folder with the game's name.
        static readonly string[] OldNames = { "Odd Form", "Wild Form", "Spork" };

        /// Brings the saves (and what the player designed) along from the folder of an old name (the last one first), once. The old files stay there.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void BringOldSaves()
        {
            if (pathOverride != null || Application.isBatchMode) return;
            var here = Application.persistentDataPath;
            foreach (var old in OldNames) CopyMissing(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here) ?? "", old), here);
        }

        /// Copies the game's files from one folder to another, but only when there is no saved game yet in the other. Returns how many.
        public static int CopyMissing(string from, string to)
        {
            int copied = 0;
            try
            {
                if (!System.IO.Directory.Exists(from) || System.IO.File.Exists(System.IO.Path.Combine(to, FileName))) return 0;
                System.IO.Directory.CreateDirectory(to);
                foreach (var file in System.IO.Directory.GetFiles(from))
                {
                    var name = System.IO.Path.GetFileName(file);
                    var there = System.IO.Path.Combine(to, name);
                    // (Not Unity's own log files, nor half-written ones.)
                    if (name.EndsWith(".log") || name.EndsWith(".tmp") || System.IO.File.Exists(there)) continue;
                    System.IO.File.Copy(file, there);
                    copied++;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Spork] couldn't bring the old saves along: " + e.Message);
            }
            return copied;
        }

        /// A save the next stage to open should load (set by Continue).
        static SaveData pending;

        /// The save before this one, kept in case the newest can't be read.
        public static string BackupPath => FilePath + ".bak";

        /// Is there a saved game that can really be opened? (A damaged one doesn't count, unless the one before it is fine.)
        public static bool Exists => Read() != null;

        public static bool Write(SaveData d)
        {
            try
            {
                d.savedAt = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                var path = FilePath;
                var dir = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
                // Write to a spare file first, so a crash halfway never spoils the old save.
                System.IO.File.WriteAllText(path + ".tmp", JsonUtility.ToJson(d, true));
                // Swapped in one go; the old save becomes the backup (unless it was damaged: then the older backup stays).
                if (!System.IO.File.Exists(path)) System.IO.File.Move(path + ".tmp", path);
                else System.IO.File.Replace(path + ".tmp", path, ReadFile(path) != null ? BackupPath : null);
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Spork] couldn't save: " + e.Message);
                return false;
            }
        }

        /// The saved game, or the one before it if the newest is damaged or missing. Null if there is none.
        public static SaveData Read() => ReadFile(FilePath) ?? ReadFile(BackupPath);

        /// The saved games there may be on this computer: this one, and those under the game's old names, each with the one before it.
        public static IEnumerable<string> OldSaves()
        {
            var here = Application.persistentDataPath;
            yield return System.IO.Path.Combine(here, FileName);
            yield return System.IO.Path.Combine(here, FileName + ".bak");
            foreach (var old in OldNames)
            {
                var there = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here) ?? "", old, FileName);
                yield return there;
                yield return there + ".bak";
            }
        }

        /// Looks into any saved game, without changing anything. Null if there is none, or it can't be read.
        public static SaveData Peek(string path) => ReadFile(path);

        static SaveData ReadFile(string path)
        {
            try
            {
                if (!System.IO.File.Exists(path)) return null;
                var d = JsonUtility.FromJson<SaveData>(System.IO.File.ReadAllText(path));
                return d != null && !string.IsNullOrEmpty(d.stage) ? d : null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Spork] couldn't read the save: " + e.Message);
                return null;
            }
        }

        /// A save in a few words for the menu: "Creature stage" and when it was saved.
        public static string Describe(SaveData d)
        {
            if (d == null) return "";
            string stage = d.stage == StageHandoff.SpaceScene ? "Space stage" : d.stage == StageHandoff.ModernScene ? "Modern war stage" : d.stage == StageHandoff.WarScene ? "War stage" : d.stage == StageHandoff.TribeScene ? "Tribe stage" : d.stage == StageHandoff.CreatureScene ? "Creature stage" : d.stage == StageHandoff.FishScene ? "Fish stage" : "Cell stage";
            string name = d.stage == StageHandoff.CreatureScene || d.stage == StageHandoff.TribeScene || d.stage == StageHandoff.WarScene || d.stage == StageHandoff.ModernScene || d.stage == StageHandoff.SpaceScene ? d.creature?.name : d.stage == StageHandoff.FishScene ? d.fish?.name : d.cell?.name;
            return (string.IsNullOrEmpty(name) ? "" : name + "  \u00b7  ") + stage + "\nSaved " + d.savedAt;
        }

        /// Continue: reads the save and marks it for the stage that opens next. Returns the scene to open, or null.
        public static string Continue()
        {
            pending = Read();
            return pending?.stage;
        }

        /// Marks this for the stage that opens next, without reading a file. Returns the scene to open.
        public static string Open(SaveData d)
        {
            pending = d;
            return d.stage;
        }

        /// Takes the save waiting for this stage (once), or null.
        public static SaveData TakePending(string stage)
        {
            if (pending == null || pending.stage != stage) return null;
            var d = pending;
            pending = null;
            return d;
        }
    }
}

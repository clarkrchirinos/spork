using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.Fish;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Everything a saved game needs to carry on where the player left off, in any stage.
    [System.Serializable]
    public class SaveData
    {
        /// Which scene to open: the cell stage or the fish stage.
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
        public int goal, foodEaten;
        public bool hasHome;
        public Vector3 position;
        public float yaw, health = 1f;
        // The creature stage. Creatures are named "nest.member" (their place in the wildlife lists).
        public CreatureDesign creature;
        public int xp, deaths;
        public List<string> places = new List<string>(), friends = new List<string>(), beatenOnce = new List<string>(), pack = new List<string>();
        public List<int> foughtNests = new List<int>(), beatenNests = new List<int>(), dugPiles = new List<int>();
    }

    /// One saved game, kept in a file on the player's computer. Save (in the pause menu) writes it; Continue on the main
    /// menu reads it back and opens the stage it was saved in, which picks it up with TakePending.
    public static class SaveGame
    {
        public const string FileName = "spork-save.json";
        /// The checks point this somewhere else, so they never touch the player's own save.
        public static string pathOverride;
        public static string FilePath => pathOverride ?? System.IO.Path.Combine(Application.persistentDataPath, FileName);

        /// A save the next stage to open should load (set by Continue).
        static SaveData pending;

        public static bool Exists => System.IO.File.Exists(FilePath);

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
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                System.IO.File.Move(path + ".tmp", path);
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Spork] couldn't save: " + e.Message);
                return false;
            }
        }

        public static SaveData Read()
        {
            try
            {
                if (!Exists) return null;
                var d = JsonUtility.FromJson<SaveData>(System.IO.File.ReadAllText(FilePath));
                return d != null && !string.IsNullOrEmpty(d.stage) ? d : null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Spork] couldn't read the save: " + e.Message);
                return null;
            }
        }

        /// Continue: reads the save and marks it for the stage that opens next. Returns the scene to open, or null.
        public static string Continue()
        {
            pending = Read();
            return pending?.stage;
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

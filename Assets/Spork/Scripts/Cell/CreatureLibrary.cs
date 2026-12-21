using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Spork.Cell
{
    public enum CreatureSize { Small, Normal, Big }

    /// One creature the designer made: its body and how big it is.
    [Serializable]
    public class CreatureEntry
    {
        public CellDesign design = CellDesign.Starter();
        public CreatureSize size = CreatureSize.Normal;
        /// Which level of the pool it lives in (0 = Tide pool, then each zone above).
        public int zone;

        public CreatureEntry Clone() => JsonUtility.FromJson<CreatureEntry>(JsonUtility.ToJson(this));
    }

    /// The other creatures of the cell stage, saved as JSON.
    /// In the Unity editor they are saved into the project (Assets/Spork/Resources/Creatures.json) so they ship with the game;
    /// in a built game they are saved next to the player's data.
    public static class CreatureLibrary
    {
        [Serializable]
        class Saved
        {
            public List<CreatureEntry> creatures = new List<CreatureEntry>();
        }

        static List<CreatureEntry> all;

        public static List<CreatureEntry> All
        {
            get
            {
                if (all == null) Load();
                return all;
            }
        }

        /// Size of a creature compared to the player's cell.
        public static float Scale(CreatureSize s) => s switch
        {
            CreatureSize.Small => 0.4f,
            CreatureSize.Big => 3f,
            _ => 1f,
        };

        /// How many of each design swim around at once.
        public static int SpawnCount(CreatureSize s) => s switch
        {
            CreatureSize.Small => 20,
            CreatureSize.Big => 7,
            _ => 13,
        };

        static string ProjectFile => Path.Combine(Application.dataPath, "Spork/Resources/Creatures.json");
        static string PlayerFile => Path.Combine(Application.persistentDataPath, "creatures.json");

        public static void Load()
        {
            string json = null;
            if (Application.isEditor && File.Exists(ProjectFile)) json = File.ReadAllText(ProjectFile);
            else if (!Application.isEditor && File.Exists(PlayerFile)) json = File.ReadAllText(PlayerFile);
            else
            {
                var shipped = Resources.Load<TextAsset>("Creatures");
                if (shipped != null) json = shipped.text;
            }
            var saved = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Saved>(json);
            all = saved?.creatures ?? new List<CreatureEntry>();
        }

        /// Replaces the list in memory without touching any file (used by checks).
        public static void UseForNow(List<CreatureEntry> list) => all = list;

        public static void Save()
        {
            var json = JsonUtility.ToJson(new Saved { creatures = All }, true);
            var path = Application.isEditor ? ProjectFile : PlayerFile;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json);
        }
    }
}

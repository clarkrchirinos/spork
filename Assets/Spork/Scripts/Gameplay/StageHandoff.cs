using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.Fish;

namespace Spork.Gameplay
{
    /// Carries the player's creature from one stage into the next (scenes don't share objects): the cell into the fish
    /// stage, the fish into the creature stage, the creature (with its island and its pack) into the tribe stage, and the whole
    /// tribe into the war stage. A stage
    /// played on its own finds nothing here and starts with a starter.
    public static class StageHandoff
    {
        public const string FishScene = "FishStage";
        public const string CreatureScene = "CreatureStage";
        public const string TribeScene = "TribeStage";
        public const string WarScene = "WarStage";
        public const string ModernScene = "ModernWarStage";
        public const string SpaceScene = "SpaceStage";

        public static CellDesign cell;
        public static int dna;


        public static void Store(CellDesign c, int d)
        {
            cell = c?.Clone();
            dna = d;
        }

        /// Takes the stored cell (once), or null if there is none.
        public static (CellDesign cell, int dna) Take()
        {
            var r = (cell, dna);
            cell = null;
            dna = 0;
            return r;
        }

        public static FishDesign fish;
        public static int fishDna;
        public static bool FishWaiting => fish != null;

        /// The fish stage's ending: the fish (and its DNA) going on to the creature stage.
        public static void StoreFish(FishDesign f, int d)
        {
            fish = f?.Clone();
            fishDna = d;
        }

        /// Takes the stored fish (once), or null if there is none.
        public static (FishDesign fish, int dna) TakeFish()
        {
            var r = (fish, fishDna);
            fish = null;
            fishDna = 0;
            return r;
        }

        static (CreatureDesign creature, int dna, int map, List<SpeciesEntry> pack) tribe;
        public static bool TribeWaiting => tribe.creature != null;

        /// Light the fire!: the creature, its DNA, the island it lives on and the friends that come along.
        public static void StoreTribe(CreatureDesign creature, int dna, int map, List<SpeciesEntry> pack) =>
            tribe = (creature?.Clone(), dna, map, pack.ConvertAll(e => e.Clone()));

        /// Takes the stored creature and all that comes with it (once); the creature is null if there is none.
        public static (CreatureDesign creature, int dna, int map, List<SpeciesEntry> pack) TakeTribe()
        {
            var r = tribe;
            tribe = default;
            return r;
        }

        static (SaveData game, bool trial) war;
        public static bool WarWaiting => war.game != null;

        /// On to the war stage: the whole game as the tribe stage would save it (a copy). trial: only to look at, so it is never saved.
        /// again: the discovery is shown though it was seen.
        public static void StoreWar(SaveData game, bool trial, bool again = false)
        {
            var copy = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(game));
            copy.stage = WarScene;
            if (again) copy.war.discovered = false;
            war = (copy, trial);
        }

        /// Takes the game that goes on to the war stage (once), or null if there is none.
        public static (SaveData game, bool trial) TakeWar()
        {
            var r = war;
            war = default;
            return r;
        }

        static (SaveData game, bool trial) modern;
        public static bool ModernWaiting => modern.game != null;

        /// On to the modern war stage: the whole game (a copy). trial: only to look at, so it is never saved.
        public static void StoreModern(SaveData game, bool trial)
        {
            var copy = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(game));
            copy.stage = ModernScene;
            modern = (copy, trial);
        }

        /// Takes the game that goes on to the modern war stage (once), or null if there is none.
        public static (SaveData game, bool trial) TakeModern()
        {
            var r = modern;
            modern = default;
            return r;
        }

        static (SaveData game, bool trial) space;
        public static bool SpaceWaiting => space.game != null;

        /// On to the space stage: the whole game (a copy). trial: only to look at, so it is never saved.
        public static void StoreSpace(SaveData game, bool trial)
        {
            var copy = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(game));
            copy.stage = SpaceScene;
            space = (copy, trial);
        }

        /// Takes the game that goes on to the space stage (once), or null if there is none.
        public static (SaveData game, bool trial) TakeSpace()
        {
            var r = space;
            space = default;
            return r;
        }
    }
}

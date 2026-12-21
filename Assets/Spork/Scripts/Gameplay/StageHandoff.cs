using Spork.Cell;
using Spork.Fish;

namespace Spork.Gameplay
{
    /// Carries the player's creature from one stage into the next (scenes don't share objects): the cell into the fish
    /// stage, and the fish into the creature stage. A stage played on its own finds nothing here and starts with a starter.
    public static class StageHandoff
    {
        public const string FishScene = "FishStage";
        public const string CreatureScene = "CreatureStage";

        public static CellDesign cell;
        public static int dna;
        public static bool Waiting => cell != null;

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
    }
}

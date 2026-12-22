namespace Spork.FishStage
{
    /// The fish stage's objectives, in order. Doing each one before the shore fills one brain segment.
    /// (A save from before the lost young, pearls and fallen rock existed has 3 for the shore: it carries on with those three.)
    public enum Goal { FindCave, EatFood, Intruder, Young, Pearls, Star, Shore, Done }

    public class Objectives
    {
        public const int FoodNeeded = 15, YoungNeeded = 4, PearlsNeeded = 8;

        public Goal current = Goal.FindCave;
        /// Food eaten since the "eat 15 food" objective appeared.
        public int foodEaten;

        /// Young ones led home, pearls found (one bit for each), and whether the fish has the glowing shard in its mouth.
        public int youngHome, pearls;
        public bool carrying;
        public int PearlsFound { get { int n = 0; for (int p = pearls; p != 0; p >>= 1) n += p & 1; return n; } }

        /// How many brain segments are full: one for each objective done before the shore.
        public int BrainLevel => current >= Goal.Shore ? (int)Goal.Shore : (int)current;

        public string Text
        {
            get
            {
                switch (current)
                {
                    case Goal.FindCave: return "Find a cave to call home";
                    case Goal.EatFood: return $"Eat {FoodNeeded} food   ({foodEaten} / {FoodNeeded})";
                    case Goal.Intruder: return "An intruder is in your cave! Get it out";
                    case Goal.Young: return $"Find your lost young and lead them home   ({youngHome} / {YoungNeeded})";
                    case Goal.Pearls: return $"Find glowing pearls   ({PearlsFound} / {PearlsNeeded})";
                    case Goal.Star: return carrying ? "Get the glowing shard home to your cave!" : "Find the glowing rock that fell from the sky";
                    case Goal.Shore: return "Swim to the shore";
                    default: return "";
                }
            }
        }

        /// Marks the current objective done and moves on to the next. Returns the new one.
        public Goal Complete()
        {
            if (current < Goal.Done) current++;
            if (current == Goal.EatFood) foodEaten = 0;
            if (current == Goal.Young) youngHome = 0;
            if (current == Goal.Pearls) pearls = 0;
            carrying = false;
            return current;
        }

        /// Counts a bite of food; true if that finished the "eat 15 food" objective.
        public bool Ate()
        {
            if (current != Goal.EatFood) return false;
            foodEaten++;
            return foodEaten >= FoodNeeded;
        }
    }
}

namespace Spork.FishStage
{
    /// The fish stage's objectives, in order. Doing each of the first three fills one brain segment.
    public enum Goal { FindCave, EatFood, Intruder, Shore, Done }

    public class Objectives
    {
        public const int FoodNeeded = 15;

        public Goal current = Goal.FindCave;
        /// Food eaten since the "eat 15 food" objective appeared.
        public int foodEaten;

        /// How many brain segments are full: one for each of the first three objectives done.
        public int BrainLevel => current >= Goal.Shore ? 3 : (int)current;

        public string Text
        {
            get
            {
                switch (current)
                {
                    case Goal.FindCave: return "Find a cave to call home";
                    case Goal.EatFood: return $"Eat {FoodNeeded} food   ({foodEaten} / {FoodNeeded})";
                    case Goal.Intruder: return "An intruder is in your cave! Get it out";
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

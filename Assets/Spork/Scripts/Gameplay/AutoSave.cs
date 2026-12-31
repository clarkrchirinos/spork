namespace Spork.Gameplay
{
    /// The game saving itself: a few seconds after a stage starts (or a new body hatches), then every couple of minutes,
    /// and when leaving. Only for games started from the main menu, so trying out one scene in Unity never writes over
    /// the player's save.
    public class AutoSave
    {
        /// True once New Game or Continue has been pressed.
        public static bool On;
        /// Seconds of play between saves, and until the first one.
        public const float Every = 120f, First = 5f;
        public float left = First;
        /// How many times it has saved (for the checks).
        public int saves;

        /// Something worth keeping just happened: save in a few seconds.
        public void Soon() => left = System.Math.Min(left, First);

        /// Counts down while the player is playing (dt seconds), and saves when it's time. Returns true if it just saved.
        public bool Step(float dt, System.Func<bool> save)
        {
            if (!On || save == null) return false;
            left -= dt;
            if (left > 0f) return false;
            left = Every;
            if (!save()) return false;
            saves++;
            return true;
        }
    }
}

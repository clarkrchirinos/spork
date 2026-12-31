using UnityEngine;

namespace Spork.WarStage
{
    /// How hard the fights are, on each of the four islands: your own is the easiest, the one of the best fighters the hardest.
    public static class Tough
    {
        /// How much more an enemy can take, how far its shots stray and what they do to you, how many shoot at you at once, and how
        /// many more come out of the huts of the three camps and of the town.
        static readonly float[] Healths = { 1.55f, 1.7f, 1.85f, 1.9f }, Strays = { 0.68f, 0.6f, 0.52f, 0.52f }, Hurts = { 1.55f, 1.45f, 1.6f, 1.4f };
        static readonly int[] Together = { 4, 4, 5, 5 }, Town = { 4, 4, 5, 6 };
        static readonly int[][] Camp = { new[] { 2, 4, 5 }, new[] { 3, 5, 5 }, new[] { 4, 5, 5 }, new[] { 4, 5, 6 } };
        /// Your squad can take a little more, too.
        public const float SquadHealth = 1.3f;

        static int In(int island) => Mathf.Clamp(island, 0, Healths.Length - 1);
        public static float Health(int island) => Healths[In(island)];
        public static float Stray(int island) => Strays[In(island)];
        public static float Hurt(int island) => Hurts[In(island)];
        public static int AtOnce(int island) => Together[In(island)];
        public static int InHuts(int island, int camp) => Camp[In(island)][Mathf.Clamp(camp, 0, 2)];
        public static int InTown(int island) => Town[In(island)];
    }
}

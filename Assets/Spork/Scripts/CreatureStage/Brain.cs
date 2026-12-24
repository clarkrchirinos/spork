using UnityEngine;

namespace Spork.CreatureStage
{
    /// The creature stage's brain bar: 8 segments, each filled by 100 XP. There are no set objectives: XP comes from the
    /// things the creature does. Each filled segment grows the creature a little; a full bar ends the stage.
    public static class Brain
    {
        public const int Segments = 8, PerSegment = 100;
        public const int Total = Segments * PerSegment;
        /// How much bigger the creature gets with each segment: the first few make it grow up, and after that it is mostly its
        /// brain that grows (or it would be too big for its own nest).
        public const float GrowthPerSegment = 0.128f, GrowthLater = 0.03f;
        public const int GrownUp = 5;

        /// XP for each thing (see the spec's table). Every reward is 5 more than first planned, to keep the bar moving.
        public const int EatXp = 6, PlaceXp = 15, FriendXp = 20, BeatXp = 20, SpeciesFriendXp = 65, SpeciesBeatXp = 65, GiantXp = 155;

        /// How many segments are full.
        public static int LevelOf(int xp) => Mathf.Clamp(xp / PerSegment, 0, Segments);
        /// XP into the segment being filled now.
        public static int IntoSegment(int xp) => LevelOf(xp) >= Segments ? PerSegment : Mathf.Max(0, xp) % PerSegment;
        /// How full segment i is, 0..1.
        public static float SegmentFill(int xp, int i) => Mathf.Clamp01((xp - i * PerSegment) / (float)PerSegment);
        public static bool Full(int xp) => xp >= Total;
        public static float SizeAt(int xp) => 1f + GrowthPerSegment * Mathf.Min(LevelOf(xp), GrownUp) + GrowthLater * Mathf.Max(0, LevelOf(xp) - GrownUp);
    }
}

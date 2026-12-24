using Spork.Creature;

namespace Spork.TribeStage
{
    /// What your tribe eats, which follows from its creature's mouth. Plant eaters have no meat and no fish in their tribe stage,
    /// meat eaters no fruit and no berries, and those who eat anything have all of it. What they don't eat isn't anywhere: not on
    /// the island, not in the store, not on the tables, and not among the things to try on the thinking stone.
    public static class TribeDiet
    {
        public static bool Plants { get; private set; } = true;
        public static bool Meat { get; private set; } = true;

        /// (A creature without a mouth, or none at all: everything is there.)
        public static void Set(CreatureDesign creature)
        {
            var stats = creature != null ? CreatureStats.From(creature) : default;
            bool any = stats.CanEatPlants == stats.CanEatMeat;
            Plants = any || stats.CanEatPlants;
            Meat = any || stats.CanEatMeat;
        }

        public static bool Eats(Good g) => g == Good.Fruit ? Plants : g != Good.Meat && g != Good.Fish || Meat;

        /// This good, or the food they have in its place if they don't eat it. (Food: what they mostly eat.)
        public static Good Kind(Good g) => g == Good.Food || !Eats(g) ? Plants ? Good.Fruit : Good.Meat : g;

        public static bool Has(Thing t) => t == Thing.Fruit ? Plants : t != Thing.Meat || Meat;

        /// Only plant eaters have use for a garden, and only meat eaters for a place to fish from. (Who eats anything has both.)
        public static bool Has(BuildingKind k) => k == BuildingKind.Garden ? Plants : k != BuildingKind.Fishing || Meat;
    }
}

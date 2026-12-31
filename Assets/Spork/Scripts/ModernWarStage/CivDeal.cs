using System;
using System.Collections.Generic;
using System.Linq;

namespace Spork.ModernWarStage
{
    /// Deals the twelve for a new game: three of each character, and for everybody one ally and one or two rivals.
    public static class CivDeal
    {
        public const float Ally = 0.75f, Rival = -0.7f;

        /// creatures: twelve different ones (see CivLibrary.Pick).
        public static List<Civ> Deal(List<CivEntry> creatures, Random dice)
        {
            int n = creatures.Count;
            List<int> Mixed() { var l = Enumerable.Range(0, n).ToList(); for (int i = n - 1; i > 0; i--) { int k = dice.Next(i + 1); (l[i], l[k]) = (l[k], l[i]); } return l; }
            var kinds = Mixed();
            var civs = new List<Civ>();
            for (int i = 0; i < n; i++) civs.Add(new Civ { id = i + 1, creature = creatures[i], character = (Character)(kinds[i] % 4), feeling = new float[n + 1], shells = 40f + dice.Next(40), force = 1f + (float)dice.NextDouble() * 1.5f });
            foreach (var a in civs) foreach (var b in civs) if (a.id < b.id) Between(a, b, (float)dice.NextDouble() * 0.4f - 0.2f);
            // Pairs of allies.
            var pairs = Mixed();
            for (int i = 0; i + 1 < n; i += 2) Between(civs[pairs[i]], civs[pairs[i + 1]], Ally);
            // Rivals: a ring that goes through everybody, without two allies beside each other. Then a few let go of each other, so that some have only one.
            List<int> ring;
            do ring = Mixed(); while (Enumerable.Range(0, n).Any(i => civs[ring[i]].Likes(ring[(i + 1) % n] + 1)));
            bool before = false;
            for (int i = 0; i < n; i++)
            {
                before = !before && i < n - 1 && dice.Next(5) < 2;
                if (!before) Between(civs[ring[i]], civs[ring[(i + 1) % n]], Rival);
            }
            foreach (var c in civs) c.mind.Add(new Civ.Memory { deed = (int)Deed.Nature, much = Civ.NatureOf(c.character) });
            return civs;
        }

        static void Between(Civ a, Civ b, float f) => (a.feeling[b.id], b.feeling[a.id]) = (f, f);
    }
}

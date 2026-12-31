using System;
using System.Collections.Generic;

namespace Spork.ModernWarStage
{
    /// Names for cities, put together from made-up syllables: new ones in every game, no two alike.
    public static class CityNames
    {
        static readonly string[] first = { "Bo", "Dra", "Fe", "Gla", "Hu", "Ji", "Ka", "Lo", "Mi", "Ne", "Oo", "Pru", "Qui", "Ri", "Sna", "Tu", "Ve", "Wo", "Yu", "Zi", "Bre", "Clo", "Flu", "Gro", "Ple", "Sko", "Tri", "Umbe", "Elli", "Ashi" };
        static readonly string[] middle = { "", "", "", "li", "ro", "mu", "ne", "da", "bi", "so", "va", "lu" };
        static readonly string[] last = { "bble", "dden", "ffin", "lloway", "mmet", "ndle", "ppin", "rrow", "sk", "tter", "vik", "wick", "zzle", "lm", "nsk", "rn", "lla", "moor", "dle", "nto", "shel", "bury", "quin", "stead" };
        /// (What would sound like something real or not nice.)
        static readonly string[] never = { "tribble", "titt", "nerd", "hunsk", "snatt" };

        public static string Make(Random dice, ICollection<string> taken)
        {
            for (int i = 0; ; i++)
            {
                string name = first[dice.Next(first.Length)] + middle[dice.Next(middle.Length)] + last[dice.Next(last.Length)];
                string low = name.ToLowerInvariant();
                if (name.Length < 4 || name.Length > 10 || taken.Contains(name) || Array.Exists(never, low.Contains)) continue;
                // (Also none that is nearly like another one.)
                bool like = false;
                if (i < 400) foreach (var t in taken) like |= t.Length >= 3 && t.Substring(0, 3) == name.Substring(0, 3);
                if (!like) return name;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Spork.SpaceStage
{
    public enum Good { Silk, Glass, Tea, Amber, Salt, Wax, Bells, Plums }

    /// What is bought and sold between the stars. Every people makes one thing and wants another.
    public static class Trade
    {
        public const int Goods = 8;
        /// So much fits into your hold at first (see Harbor.Room).
        public const int Room = 20;
        public static string Name(Good g) => g switch { Good.Silk => "cloud silk", Good.Glass => "singing glass", Good.Tea => "moss tea", Good.Amber => "warm amber", Good.Salt => "fire salt", Good.Wax => "star wax", Good.Bells => "bell metal", _ => "frost plums" };
        static readonly int[] worth = { 26, 32, 18, 34, 20, 24, 30, 16 };
        public static int Worth(Good g) => worth[(int)g];

        public static int Load(SpaceSave s) { int n = 0; foreach (int x in s.hold) n += x; return n; }
        public static int Has(SpaceSave s, Good g) => s.hold[(int)g];

        /// What one of it costs them to give away, and what they pay for one: friends get better prices.
        public static int Buys(People p, SpaceSave s) => Mathf.RoundToInt(Worth(p.makes) * (s.Mood(p) >= SpaceSave.Friend ? 1.05f : s.Mood(p) >= SpaceSave.Fine ? 1.25f : 1.45f));
        public static int Pays(People p, Good g, SpaceSave s) => Mathf.RoundToInt(Worth(g) * (g == p.wants ? 2.1f : g == p.makes ? 0.5f : 0.8f) * (s.Mood(p) >= SpaceSave.Friend ? 1.15f : 1f));

        /// You buy so many of what they make, as far as shells and room go. Says how many it were.
        public static int Buy(People p, SpaceSave s, int many)
        {
            int each = Buys(p, s), n = Mathf.Min(many, Harbor.Room(s) - Load(s), Mathf.FloorToInt(s.shells / each));
            if (n <= 0) return 0;
            s.shells -= n * each;
            s.hold[(int)p.makes] += n;
            return n;
        }

        /// You sell all you have of it. Says how many shells it brought.
        public static int Sell(People p, Good g, SpaceSave s)
        {
            int n = Has(s, g), got = n * Pays(p, g, s);
            s.hold[(int)g] = 0;
            s.shells += got;
            return got;
        }

        /// What you carry, in words.
        public static string Hold(SpaceSave s)
        {
            var all = new List<string>();
            for (int i = 0; i < Goods; i++) if (s.hold[i] > 0) all.Add($"{s.hold[i]} {Name((Good)i)}");
            return all.Count == 0 ? "nothing" : string.Join(", ", all);
        }
    }
}

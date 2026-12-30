using System.Collections.Generic;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// The things in your ship that do something. What it looks like is another matter: these always fit.
    public enum Fitting { Engine, Shield, Hull, Cannon, Burst, Seeker, Net, Hold, Scanner }

    /// What there is to buy in a harbor, in three strengths each, and what it does.
    public static class Harbor
    {
        public const int Many = 9, Best = 3;
        static readonly int[][] prices =
        {
            new[] { 500, 1800, 5000 }, new[] { 300, 1000, 2800 }, new[] { 300, 1000, 2800 }, new[] { 400, 1300, 3500 }, new[] { 500, 1400, 3600 }, new[] { 900, 2200, 4800 }, new[] { 700, 1700, 3800 },
            new[] { 200, 600, 1500 }, new[] { 250, 700, 1700 },
        };
        static readonly float[] shield = { 1f, 1.4f, 1.9f, 2.6f }, hull = { 1f, 1.45f, 2f, 2.7f }, cannon = { 1f, 1.35f, 1.8f, 2.4f }, seeker = { 0f, 5f, 7.5f, 11f }, net = { 0f, 4f, 6f, 8.5f }, quick = { 1f, 1.1f, 1.2f, 1.3f };
        static readonly int[] burst = { 0, 5, 7, 9 }, hold = { 20, 30, 45, 65 };
        static readonly float[] scanner = { 1f, 1.35f, 1.75f, 2.3f };

        public static int Level(SpaceSave s, Fitting f) => f == Fitting.Engine ? Mathf.Clamp(s.engine, 0, Best) : Mathf.Clamp(s.fittings[(int)f], 0, Best);
        /// What the next strength costs (0: you have the best one).
        public static int Price(SpaceSave s, Fitting f) { int l = Level(s, f); return l >= Best ? 0 : prices[(int)f][l]; }
        public static bool Buy(SpaceSave s, Fitting f)
        {
            int price = Price(s, f);
            if (price == 0 || s.shells < price) return false;
            s.shells -= price;
            if (f == Fitting.Engine) s.engine++; else s.fittings[(int)f]++;
            return true;
        }

        public static float Shield(SpaceSave s) => shield[Level(s, Fitting.Shield)];
        public static float Hull(SpaceSave s) => hull[Level(s, Fitting.Hull)];
        public static float Cannon(SpaceSave s) => cannon[Level(s, Fitting.Cannon)];
        public static int Burst(SpaceSave s) => burst[Level(s, Fitting.Burst)];
        public static float Seeker(SpaceSave s) => seeker[Level(s, Fitting.Seeker)];
        public static float Net(SpaceSave s) => net[Level(s, Fitting.Net)];
        public static float Quick(SpaceSave s) => quick[Level(s, Fitting.Engine)];
        public static int Room(SpaceSave s) => hold[Level(s, Fitting.Hold)];
        public static float Scan(SpaceSave s) => scanner[Level(s, Fitting.Scanner)];

        /// The weapons of the ship, 1 to 4 on the keys.
        public static readonly Fitting[] Guns = { Fitting.Cannon, Fitting.Burst, Fitting.Seeker, Fitting.Net };
        public static bool Has(SpaceSave s, int gun) => gun == 0 || gun > 0 && gun < Guns.Length && Level(s, Guns[gun]) > 0;

        public static string Name(Fitting f) => f switch { Fitting.Engine => "Engine", Fitting.Shield => "Shield", Fitting.Hull => "Hull", Fitting.Cannon => "Cannon", Fitting.Burst => "Burst", Fitting.Seeker => "Seeker", Fitting.Net => "Net", Fitting.Hold => "Hold", _ => "Scanner" };
        /// What it does with this strength.
        public static string About(Fitting f, int l) => f switch
        {
            Fitting.Engine => $"Leaps {Stars.Engines[l]:0.#} light years" + (l > 0 ? $", flies {(quick[l] - 1f) * 100f:0}% faster" : ""),
            Fitting.Shield => l == 0 ? "The one it was built with" : $"Holds {(shield[l] - 1f) * 100f:0}% more",
            Fitting.Hull => l == 0 ? "The one it was built with" : $"Holds {(hull[l] - 1f) * 100f:0}% more",
            Fitting.Cannon => l == 0 ? "Quick, straight shots" : $"Quick, straight shots, {(cannon[l] - 1f) * 100f:0}% stronger",
            Fitting.Burst => l == 0 ? "Many shots at once, for near ones" : $"{burst[l]} shots at once, for near ones",
            Fitting.Seeker => l == 0 ? "Flies after them by itself" : $"Flies after them by itself, as strong as {seeker[l]:0} shots",
            Fitting.Net => l == 0 ? "Holds a ship still for a while" : $"Holds a ship still for {net[l]:0} seconds",
            Fitting.Hold => $"Room for {hold[l]} goods",
            _ => $"Sees {Explore.ScanFar * scanner[l]:0} meters far, on foot",
        };
    }
}

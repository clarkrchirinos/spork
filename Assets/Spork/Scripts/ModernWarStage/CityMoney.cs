using System.Collections.Generic;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What things cost, how many shells a city makes in a day, and how content its people are.
    public static class CityMoney
    {
        /// Shells for each metre of street.
        public const float StreetMetre = 0.4f;
        /// What comes back when something is taken away.
        public const float Back = 0.5f;
        /// Shells a day: the hall; a workshop; and as much again for each home near it, up to this many.
        public const int Hall = 60, Shop = 60, ShopHome = 60, MostHomes = 3;
        /// How near a home has to be to help, and how near is too near to sleep well.
        public const float NearHome = 26f, NextDoor = 9.5f;

        /// How content one can be: below the first of these gloomy, then uneasy, then content, and from the last on delighted.
        public const float Gloomy = 0.3f, Uneasy = 0.5f, Delighted = 0.75f;
        /// How fast it changes, in a second.
        public const float Changes = 0.012f;
        public static readonly string[] Feels = { "Gloomy", "Uneasy", "Content", "Delighted" };
        public static int Feeling(float content) => content < Gloomy ? 0 : content < Uneasy - 0.001f ? 1 : content < Delighted ? 2 : 3;

        public static int Street(float metres) => Mathf.Max(1, Mathf.CeilToInt(metres * StreetMetre));

        static float Far(City.Building a, City.Building b) => new Vector2(a.at.x - b.at.x, a.at.z - b.at.z).magnitude;

        /// How many homes help this workshop.
        public static int Helped(City c, City.Building shop)
        {
            int n = 0;
            foreach (var b in c.buildings) if (b.kind == CityKind.Home && b.Done && Far(b, shop) < NearHome) n++;
            // (Those who lived there before work, too.)
            if (c.old != null) foreach (var h in c.old.houses) if (new Vector2(h.x - shop.at.x, h.z - shop.at.z).magnitude < NearHome) n++;
            return Mathf.Min(n, MostHomes);
        }

        /// Roomy workshops make more, and roomy homes send more people to work.
        public static int ShellsADay(City c)
        {
            float all = c.old != null ? 0f : Hall * HouseNumbers.Counts(c.Hall?.numbers.room ?? 1f);
            foreach (var b in c.buildings) if (b.kind == CityKind.Workshop && b.Done) all += Shop * HouseNumbers.Counts(b.numbers.room) + ShopHome * Helped(c, b) * Roomy(c, b);
            return Mathf.RoundToInt(Feeling(c.content) == 0 ? all / 2f : all);
        }

        /// How roomy the homes near a workshop are, on the whole.
        static float Roomy(City c, City.Building shop)
        {
            float sum = 0f;
            int n = 0;
            foreach (var b in c.buildings) if (b.kind == CityKind.Home && b.Done && Far(b, shop) < NearHome) { sum += HouseNumbers.Counts(b.numbers.room); n++; }
            return n == 0 ? 1f : sum / n;
        }

        /// How much prettier than usual the city is: what every building adds.
        static float Pretty(City c)
        {
            float sum = 0f;
            foreach (var b in c.buildings) if (b.Done && b.design != null) sum += (HouseNumbers.Counts(b.numbers.beauty) - 1f) * (b.kind == CityKind.Joy ? 0.12f : b.kind == CityKind.Hall ? 0.05f : 0.025f);
            return Mathf.Clamp(sum, -0.12f, 0.2f);
        }

        /// How well homes and workshops keep what is in them, when somebody comes to take it (1: as usual, 2: they get only half).
        public static float Safe(City c)
        {
            float sum = 0f;
            int n = 0;
            foreach (var b in c.buildings) if (b.kind == CityKind.Home || b.kind == CityKind.Workshop) { sum += HouseNumbers.Counts(b.numbers.strength); n++; }
            return n == 0 ? 1f : sum / n;
        }

        /// How many homes have a workshop next door.
        public static int Disturbed(City c)
        {
            int n = 0;
            foreach (var h in c.buildings) if (h.kind == CityKind.Home && c.buildings.Exists(b => b.kind == CityKind.Workshop && Far(b, h) < NextDoor)) n++;
            return n;
        }

        /// How content they will be if everything stays like this.
        public static float Wanted(City c)
        {
            int homes = c.Count(CityKind.Home, true), joys = c.Count(CityKind.Joy, true), shops = c.Count(CityKind.Workshop, true);
            return Mathf.Clamp01(Uneasy + 0.02f + homes * 0.025f + joys * 0.13f - shops * 0.06f - Disturbed(c) * 0.06f + Pretty(c));
        }

        /// Why they feel as they do, in a few words.
        public static string Why(City c)
        {
            int homes = c.Count(CityKind.Home, true), joys = c.Count(CityKind.Joy, true), shops = c.Count(CityKind.Workshop, true), bad = Disturbed(c);
            var good = new List<string>();
            var not = new List<string>();
            if (homes > 0) good.Add(homes == 1 ? "a home" : homes + " homes");
            if (joys > 0) good.Add(joys == 1 ? "a joy place" : joys + " joy places");
            float pretty = Pretty(c);
            if (pretty > 0.015f) good.Add("pretty houses");
            else if (pretty < -0.015f) not.Add("plain houses");
            if (shops > 0) not.Add(shops == 1 ? "a noisy workshop" : shops + " noisy workshops");
            if (bad > 0) not.Add(bad == 1 ? "a home right next to one" : bad + " homes right next to one");
            string s = Feels[Feeling(c.content)] + ".";
            if (good.Count > 0) s += " Glad of: " + string.Join(", ", good) + ".";
            if (not.Count > 0) s += " Not so glad of: " + string.Join(", ", not) + ".";
            return Feeling(c.content) == 0 ? s + " A gloomy city makes only half as many shells." : s;
        }
    }
}

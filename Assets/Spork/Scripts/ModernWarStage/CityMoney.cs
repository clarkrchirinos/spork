using System.Collections.Generic;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What things cost, how many shells a city makes in a second, and how content its people are.
    public static class CityMoney
    {
        /// Shells for each metre of street.
        public const float StreetMetre = 5f;
        /// What comes back when something is taken away.
        public const float Back = 0.5f;
        /// Shells a second: the hall, and a workshop whose people are neither happy nor unhappy.
        public const int Hall = 100, Shop = 500;
        /// How near to a workshop is too near to sleep well.
        public const float NextDoor = 9.5f;
        /// Everything costs so many times what it did at first. The other peoples still count their own shells as they did then.
        public const float Dearer = 40f;

        /// How content one can be: below the first of these gloomy, then uneasy, then content, and from the last on delighted.
        public const float Gloomy = 0.3f, Uneasy = 0.5f, Delighted = 0.75f;
        /// How fast it changes, in a second.
        public const float Changes = 0.012f;
        public static readonly string[] Feels = { "Gloomy", "Uneasy", "Content", "Delighted" };
        public static int Feeling(float content) => content < Gloomy ? 0 : content < Uneasy - 0.001f ? 1 : content < Delighted ? 2 : 3;

        public static int Street(float metres) => Mathf.Max(1, Mathf.CeilToInt(metres * StreetMetre));

        static float Far(City.Building a, City.Building b) => new Vector2(a.at.x - b.at.x, a.at.z - b.at.z).magnitude;

        /// How fast people work: 1 between uneasy and content, less than half as fast when all is lost, and more than half as fast again when nobody could be happier.
        public static float Pace(float content) => content < Uneasy ? Mathf.Lerp(0.4f, 1f, content / Uneasy) : Mathf.Lerp(1f, 1.6f, (content - Uneasy) / (1f - Uneasy));

        /// Roomy workshops make more.
        public static int ShellsASecond(City c)
        {
            float all = c.old != null ? 0f : Hall * HouseNumbers.Counts(c.Hall?.numbers.room ?? 1f);
            foreach (var b in c.buildings) if (b.kind == CityKind.Workshop && b.Done) all += Shop * HouseNumbers.Counts(b.numbers.room);
            return Mathf.RoundToInt(all * Pace(c.content));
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
            int joys = c.Count(CityKind.Joy, true), shops = c.Count(CityKind.Workshop, true);
            // (Nobody likes it cramped.)
            float homes = 0f;
            foreach (var b in c.buildings) if (b.kind == CityKind.Home && b.Done) homes += HouseNumbers.Counts(b.numbers.room);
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
            return s + $" So they work at {Mathf.RoundToInt(Pace(c.content) * 100f)}% speed.";
        }
    }
}

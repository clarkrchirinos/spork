using System.Collections.Generic;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// A sun with its planets.
    public class Star
    {
        public int id;
        public string name = "";
        public Color light = new Color(1f, 0.95f, 0.87f);
        public float radius = 1150f;
        public readonly List<PlanetPlan> planets = new List<PlanetPlan>();
        /// How far from the sun there is anything at all.
        public float reach = 24000f;

        /// The star your own world belongs to: your world with its moon, and four others.
        public static Star Home(int number, string yours)
        {
            var s = new Star { id = 0, name = "Home" };
            // (Always the same colors, whatever game it is: this is the planet from the menu.)
            var home = PlanetPlan.Of(PlanetKind.Sea, Landform.Islands, 1);
            (home.home, home.radius, home.lean, home.turns, home.pull, home.caps, home.life) = (true, 760f, 17f, 900f, 0.5f, 0f, 1f);
            (home.low, home.mid, home.high, home.sky, home.cloud) = (new Color(0.03f, 0.3f, 0.72f), new Color(0.64f, 0.29f, 0.66f), new Color(1f, 0.74f, 0.8f), new Color(1f, 0.5f, 0.78f), new Color(1f, 0.95f, 0.98f, 0.5f));
            s.Put(home, string.IsNullOrWhiteSpace(yours) ? "Home" : yours, 9000f, 0f, 0f);
            var moon = PlanetPlan.Of(PlanetKind.Rock, Landform.Craters, 1);
            (moon.radius, moon.moonOf, moon.pull) = (210f, 0, 0.12f);
            s.Put(moon, "Your moon", 0f, 0f, 0f);
            moon.at = home.at + new Vector3(1900f, 620f, 1150f);

            var dice = new System.Random(number * 31 + 5);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            float way = R(0f, 360f);
            s.Put(PlanetPlan.Of(PlanetKind.Ash, Landform.Canyons, number), Name(dice), 4300f, 118f, R(-250f, 250f));
            s.Put(PlanetPlan.Of(PlanetKind.Moss, Landform.Plateaus, number), Name(dice), 12200f, 58f, R(-500f, 500f));
            var storm = PlanetPlan.Of(PlanetKind.Storm, Landform.Dunes, number).Ring(1.45f, 2.5f, new Color(0.95f, 0.84f, 0.72f), new Color(0.74f, 0.8f, 0.95f));
            (storm.radius, storm.lean) = (1350f, 24f);
            s.Put(storm, Name(dice), 16500f, -34f, R(-300f, 900f));
            s.Put(PlanetPlan.Of(PlanetKind.Crystal, Landform.Needles, number), Name(dice), 19000f, -92f, R(-700f, 700f));
            return s;
        }

        /// round: how far round its sun, in degrees; the first planet is at 0.
        void Put(PlanetPlan p, string called, float far, float round, float up)
        {
            (p.star, p.index, p.name) = (id, planets.Count, called);
            p.at = Quaternion.Euler(0f, round, 0f) * Vector3.forward * far + Vector3.up * up;
            planets.Add(p);
        }

        static readonly string[] First = { "Ba", "Lu", "Mo", "Ti", "Os", "Ve", "Ki", "Dra", "Pel", "Sho", "Um", "Fen", "Ga", "Ny", "Tol", "Ira" }, Then = { "ro", "mi", "la", "bu", "ne", "sti", "go", "va", "dri", "pa" },
            Last = { "n", "x", "ra", "th", "lo", "s", "mbe", "k", "nia", "ll" };
        /// A name nobody has thought of.
        public static string Name(System.Random dice) => First[dice.Next(First.Length)] + (dice.Next(3) > 0 ? Then[dice.Next(Then.Length)] : "") + Last[dice.Next(Last.Length)];
    }
}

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
        /// Where it is among the stars, in light years (y: a little over or under the rest); its own number; whose it is (-1: nobody's).
        public Vector3 at;
        public int seed, people = -1;
        /// The ball itself: its brightest, its own and its darkest color.
        public Color hot = new Color(1f, 0.93f, 0.62f), warm = new Color(1f, 0.55f, 0.12f), edge = new Color(0.95f, 0.2f, 0.04f);
        /// What kind of sun it is.
        public string sort = "golden sun";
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

        /// Its color: gold, white, orange, red, yellow-green, blue or violet.
        public void Shine(int which)
        {
            static Color C(float r, float g, float b) => new Color(r, g, b);
            (sort, light, hot, warm, edge) = which switch
            {
                1 => ("white sun", C(1f, 1f, 1f), C(1f, 1f, 1f), C(0.72f, 0.82f, 1f), C(0.35f, 0.5f, 0.95f)),
                2 => ("orange sun", C(1f, 0.86f, 0.7f), C(1f, 0.82f, 0.5f), C(1f, 0.42f, 0.08f), C(0.8f, 0.12f, 0.03f)),
                3 => ("red sun", C(1f, 0.76f, 0.66f), C(1f, 0.6f, 0.42f), C(0.95f, 0.2f, 0.1f), C(0.55f, 0.03f, 0.08f)),
                4 => ("pale green sun", C(0.92f, 1f, 0.84f), C(0.96f, 1f, 0.8f), C(0.55f, 0.85f, 0.25f), C(0.1f, 0.5f, 0.2f)),
                5 => ("blue sun", C(0.78f, 0.89f, 1f), C(0.85f, 0.95f, 1f), C(0.2f, 0.55f, 1f), C(0.12f, 0.16f, 0.85f)),
                6 => ("violet sun", C(0.94f, 0.84f, 1f), C(1f, 0.86f, 1f), C(0.72f, 0.3f, 1f), C(0.4f, 0.06f, 0.75f)),
                _ => ("golden sun", C(1f, 0.95f, 0.87f), C(1f, 0.93f, 0.62f), C(1f, 0.55f, 0.12f), C(0.95f, 0.2f, 0.04f)),
            };
        }

        /// Its planets, from the inside out: these kinds and shapes, each on its own way round, so that none is near another (but the moons).
        public void Fill(IReadOnlyList<(PlanetKind kind, Landform form, bool moon)> deal)
        {
            var dice = new System.Random(seed);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            radius = R(700f, 1650f);
            float far = radius * 2.2f + R(1500f, 2600f), last = 0f;
            for (int i = 0; i < deal.Count; i++)
            {
                var (kind, form, moon) = deal[i];
                var p = PlanetPlan.Of(kind, form, seed % 100000 * 8 + i);
                string called = Name(dice);
                if (moon)
                {
                    var mother = planets[i - 1];
                    (p.radius, p.moonOf) = (R(130f, 260f), i - 1);
                    p.pull = Mathf.InverseLerp(100f, 900f, p.radius);
                    // (Beyond its mother's ring.)
                    float away = Mathf.Max(mother.ringTo, 1.5f) * mother.radius + p.radius + R(450f, 900f), a = R(0f, 6.283f);
                    Put(p, called, 0f, 0f, 0f);
                    p.at = mother.at + new Vector3(Mathf.Cos(a), R(0.1f, 0.4f), Mathf.Sin(a)).normalized * away;
                    last = Mathf.Max(last, away + p.radius);
                    continue;
                }
                if (kind == PlanetKind.Storm && dice.Next(100) < 65 || dice.Next(100) < 14)
                {
                    Color one = Color.Lerp(p.high, new Color(0.95f, 0.84f, 0.72f), 0.5f), two = Color.HSVToRGB(R(0f, 1f), 0.25f, 0.92f);
                    p.Ring(R(1.35f, 1.6f), R(1.95f, 2.6f), one, two);
                }
                float room = Mathf.Max(p.radius, p.radius * p.ringTo) + (i + 1 < deal.Count && deal[i + 1].moon ? 1500f : 0f);
                far += last + room;
                Put(p, called, far, R(0f, 360f), R(-1f, 1f) * far * 0.06f);
                last = room + R(700f, 2400f);
            }
            reach = Mathf.Max(20000f, far + 9000f);
        }

        /// round: how far round its sun, in degrees; the first planet is at 0.
        void Put(PlanetPlan p, string called, float far, float round, float up)
        {
            (p.star, p.index, p.name, p.first) = (id, planets.Count, called, called);
            p.at = Quaternion.Euler(0f, round, 0f) * Vector3.forward * far + Vector3.up * up;
            planets.Add(p);
        }

        static readonly string[] First = { "Ba", "Lu", "Mo", "Ti", "Os", "Ve", "Ki", "Dra", "Pel", "Sho", "Um", "Fen", "Ga", "Ny", "Tol", "Ira" }, Then = { "ro", "mi", "la", "bu", "ne", "sti", "go", "va", "dri", "pa" },
            Last = { "n", "x", "ra", "th", "lo", "s", "mbe", "k", "nia", "ll" };
        /// A name nobody has thought of.
        public static string Name(System.Random dice) => First[dice.Next(First.Length)] + (dice.Next(3) > 0 ? Then[dice.Next(Then.Length)] : "") + Last[dice.Next(Last.Length)];
    }
}

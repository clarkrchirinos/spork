using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    public enum Temper { Friendly, Careful, Proud, Pirates }

    /// Somebody who lives out there, as they are in this game.
    public class People
    {
        public int number;
        public string name;
        public PeopleDesign plan;
        /// Their body in this game's colors.
        public CreatureDesign body;
        public Color colour;
        public Temper temper;
        public Good makes, wants;
        public Design ship;
        /// One of the player's own creatures from an earlier game.
        public bool yours;
        public string Those => yours ? name + "'s kin" : "the " + name;
        public string Big => yours ? Those : "The " + name;

        public static Color Light(Temper t) => t switch { Temper.Friendly => new Color(0.3f, 1f, 0.5f), Temper.Careful => new Color(1f, 0.88f, 0.25f), Temper.Proud => new Color(1f, 0.52f, 0.1f), _ => new Color(1f, 0.16f, 0.12f) };
        public static string Word(Temper t) => t switch { Temper.Friendly => "friendly", Temper.Careful => "careful", Temper.Proud => "proud", _ => "pirates" };
    }

    /// Everybody who lives among the stars of one game: who they are, what they are like, and where. Out of the game's number, and the creatures
    /// you brought along.
    public class Peoples
    {
        public const int Many = PeopleDesigns.Many, MostYours = 8;
        public readonly List<People> all = new List<People>();
        readonly Stars stars;
        /// The peoples from the nearest to the farthest (from home, first those your first engine reaches).
        public readonly List<int> order;

        public Peoples(Stars s, IReadOnlyList<CreatureDesign> yours)
        {
            stars = s;
            var dice = new System.Random(s.seed * 389 + 71);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            void Mix<T>(IList<T> l) { for (int i = l.Count - 1; i > 0; i--) { int j = dice.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }
            var near = s.Group(0, Stars.Engines[0]);
            float Far(int p) => s.all.Where(x => x.people == p).Select(x => (near.Contains(x.id) ? 0f : 500f) + (x.at - s.all[0].at).magnitude).DefaultIfEmpty(9999f).Min();
            order = Enumerable.Range(0, Many).OrderBy(Far).ToList();

            // Near home first somebody kind, then a careful one, and a band of pirates not far off.
            var tempers = new Temper[Many];
            var left = new List<Temper>();
            void Some(Temper t, int n) { for (int i = 0; i < n; i++) left.Add(t); }
            Some(Temper.Friendly, 8); Some(Temper.Careful, 6); Some(Temper.Proud, 4); Some(Temper.Pirates, 1);
            Mix(left);
            var first = new[] { Temper.Friendly, Temper.Careful, Temper.Pirates, Temper.Friendly, Temper.Proud };
            for (int i = 0; i < Many; i++) tempers[order[i]] = i < first.Length ? first[i] : left[i - first.Length];

            // Yours take the nearest places that aren't pirates'; Claude's the others.
            var places = order.Where(p => tempers[p] != Temper.Pirates).ToList();
            var own = new Dictionary<int, CreatureDesign>();
            for (int i = 0; yours != null && i < yours.Count && i < MostYours; i++) own[places[i]] = yours[i];
            var designs = new List<PeopleDesign>(PeopleDesigns.All);
            Mix(designs);
            // (The pirates look like it: those two are thought up for that.)
            var rough = designs.Where(d => d.name == "Kettlejacks" || d.name == "Sandrapeens").ToList();
            designs.RemoveAll(rough.Contains);
            int next = 0;
            float hue = R(0f, 1f);
            var goods = Enumerable.Range(0, Many).Select(i => i % Trade.Goods).ToList();
            Mix(goods);
            int other = 1 + dice.Next(Trade.Goods - 1);
            for (int i = 0; i < Many; i++)
            {
                var p = new People { number = i, temper = tempers[i], makes = (Good)goods[i] };
                p.wants = (Good)((goods[i] + other) % Trade.Goods);
                // (Hues that lie far apart for one after the other.)
                float h = Mathf.Repeat(hue + order.IndexOf(i) * 0.618f, 1f), sat = R(0.42f, 0.82f), val = R(0.62f, 0.96f);
                p.colour = Color.HSVToRGB(h, Mathf.Clamp(sat, 0.55f, 0.8f), Mathf.Max(0.78f, val));
                if (own.TryGetValue(i, out var mine))
                {
                    p.yours = true;
                    p.name = string.IsNullOrWhiteSpace(mine.name) ? "Somebody" : mine.name.Trim();
                    p.plan = Yours(mine, p.name, dice);
                    p.body = mine.Clone();
                    Color.RGBToHSV(mine.bodyColor, out h, out _, out _);
                    p.colour = Color.HSVToRGB(h, 0.7f, 0.9f);
                }
                else
                {
                    if (p.temper == Temper.Pirates) { p.plan = rough[0]; rough.RemoveAt(0); }
                    else { if (next >= designs.Count) next = 0; p.plan = designs[next++]; }
                    p.name = p.plan.name;
                    p.body = p.plan.body.Clone();
                    p.body.bodyColor = Color.HSVToRGB(h, sat, val);
                    p.body.accentColor = Color.HSVToRGB(Mathf.Repeat(h + new[] { 0.08f, 0.42f, -0.14f, 0.55f }[dice.Next(4)], 1f), R(0.35f, 0.85f), val > 0.8f ? R(0.22f, 0.5f) : R(0.85f, 1f));
                }
                p.ship = new Design { kind = 3, name = p.name, main = p.colour, body = p.plan.hull };
                foreach (var part in p.plan.parts) p.ship.Put(part);
                all.Add(p);
            }
        }

        static PeopleDesign Yours(CreatureDesign d, string name, System.Random dice)
        {
            string One(params string[] of) => "ship-" + of[dice.Next(of.Length)];
            return new PeopleDesign
            {
                name = name, body = d, greet = (Greet)dice.Next(8), style = (CivStyles.Style)dice.Next(CivStyles.Count), hull = dice.Next(8), tall = 1.8f,
                parts = new[] { One("fans", "leaves", "ring", "moons", "panels", "fins"), One("kettles", "pipes", "wheels", "ringjet", "glow"), One("lookout", "dome", "light", "bridge") },
                about = "You knew them long ago, before they went to the stars.", hello = "It is you! We told our children of you.",
            };
        }

        public People Of(Star s) => s.people >= 0 ? all[s.people] : null;
        public People Of(PlanetPlan p) => p.people >= 0 ? all[p.people] : null;
        /// Their stars.
        public IEnumerable<Star> StarsOf(People p) => stars.all.Where(s => s.people == p.number);
        public Star Nearest(People p, Star from) => StarsOf(p).OrderBy(s => (s.at - from.at).sqrMagnitude).FirstOrDefault();
    }
}

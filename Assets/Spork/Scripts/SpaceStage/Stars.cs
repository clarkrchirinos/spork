using System.Collections.Generic;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// All three hundred stars, out of one number: the same number always gives the same ones. Where they are and what their planets are made of is
    /// dealt out at once (so that no neighbors are alike); a star's planets themselves are made when somebody goes there.
    public class Stars
    {
        public const int Many = 300;
        /// How far the engines reach that there are (light years). The first one is in every ship.
        public static readonly float[] Engines = { 12.5f, 16f, 22f, 31f };
        /// How far out the last stars are.
        public const float Wide = 100f;
        const float Apart = 5.2f;

        public readonly int seed;
        readonly List<Star> stars = new List<Star>();
        public IReadOnlyList<Star> all => stars;
        /// What each star's planets will be, from the inside out.
        readonly List<(PlanetKind kind, Landform form, bool moon)>[] deal = new List<(PlanetKind, Landform, bool)>[Many];
        static readonly Dictionary<int, Stars> known = new Dictionary<int, Stars>();

        /// The stars of this number (kept, for they are asked for again and again).
        public static Stars Of(int seed) { if (!known.TryGetValue(seed, out var s)) { if (known.Count > 3) known.Clear(); known[seed] = s = new Stars(seed); } return s; }

        public Stars(int number)
        {
            seed = number;
            for (int again = 0; ; again++)
            {
                Place(new System.Random(number * 7907 + again * 101 + 17));
                // (With the first engine there must be plenty to see, but not everything; with the last one all of it.)
                int first = Reached(Engines[0]);
                if (Reached(Engines[Engines.Length - 1]) == Many && first >= 40 && first <= 240 || again > 60) break;
            }
            Deal(new System.Random(number * 5147 + 29));
        }

        /// How many stars one can get to from home, leap by leap.
        public int Reached(float reach) => Group(0, reach).Count;
        /// Those one gets to from here with an engine that reaches so far, leap by leap.
        public HashSet<int> Group(int from, float reach)
        {
            var got = new HashSet<int> { from };
            var todo = new Stack<int>();
            todo.Push(from);
            while (todo.Count > 0) foreach (var s in Within(stars[todo.Pop()], reach)) if (got.Add(s.id)) todo.Push(s.id);
            return got;
        }

        public IEnumerable<Star> Within(Star from, float reach)
        {
            foreach (var s in stars) if (s != from && (s.at - from.at).sqrMagnitude <= reach * reach) yield return s;
        }

        // ---------- Where they are ----------

        /// The angle of one of the two arms, so far from the middle.
        public static float Arm(float r) => Mathf.Log(Mathf.Max(r, 6f) / 6f) * 1.75f;
        public static readonly Vector3 HomeAt = new Vector3(Mathf.Cos(Arm(58f)) * 58f, 0f, Mathf.Sin(Arm(58f)) * 58f);

        void Place(System.Random dice)
        {
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            stars.Clear();
            var names = new HashSet<string>();
            for (int tries = 0; stars.Count < Many && tries < 60000; tries++)
            {
                Vector3 at;
                if (stars.Count == 0) at = HomeAt;
                else
                {
                    float r = Wide * Mathf.Sqrt(R(0.004f, 1f)), a = R(0f, 6.2832f);
                    // (Most of them on the two arms.)
                    if (R(0f, 1f) < 0.7f) a = Arm(r) + (dice.Next(2) == 0 ? 0f : Mathf.PI) + (R(-1f, 1f) + R(-1f, 1f)) * 0.36f;
                    at = new Vector3(Mathf.Cos(a) * r, R(-1f, 1f) * Mathf.Lerp(5f, 2f, r / Wide), Mathf.Sin(a) * r);
                }
                bool free = true;
                foreach (var o in stars) if ((o.at - at).sqrMagnitude < Apart * Apart) { free = false; break; }
                if (!free) continue;
                var s = new Star { id = stars.Count, at = at, seed = dice.Next(1, 1 << 24), name = stars.Count == 0 ? "Home" : Star.Name(dice) };
                for (int i = 0; !names.Add(s.name); i++) s.name = Star.Name(dice) + (i > 4 ? " " + Star.Name(dice) : "");
                s.Shine(s.id == 0 ? 0 : Pick(dice));
                stars.Add(s);
            }
        }
        /// (Gold and white ones are common, blue and violet ones rare.)
        static int Pick(System.Random dice) { int n = dice.Next(100); return n < 26 ? 0 : n < 44 ? 1 : n < 60 ? 2 : n < 74 ? 3 : n < 86 ? 4 : n < 94 ? 5 : 6; }

        // ---------- What goes round them ----------

        static readonly PlanetKind[] Hot = { PlanetKind.Ash, PlanetKind.Desert, PlanetKind.Salt, PlanetKind.Amber, PlanetKind.Rust, PlanetKind.Spring, PlanetKind.Rock, PlanetKind.Glow },
            Mild = { PlanetKind.Sea, PlanetKind.Moss, PlanetKind.Reef, PlanetKind.Bloom, PlanetKind.Marsh, PlanetKind.Spring, PlanetKind.Glow, PlanetKind.Amber, PlanetKind.Hollow, PlanetKind.Marble, PlanetKind.Crystal, PlanetKind.Bloom, PlanetKind.Desert },
            Cold = { PlanetKind.Ice, PlanetKind.Crystal, PlanetKind.Storm, PlanetKind.Hollow, PlanetKind.Marble, PlanetKind.Glow, PlanetKind.Rust, PlanetKind.Rock, PlanetKind.Marsh, PlanetKind.Ice },
            Moons = { PlanetKind.Rock, PlanetKind.Ice, PlanetKind.Salt, PlanetKind.Hollow, PlanetKind.Marble, PlanetKind.Crystal, PlanetKind.Moss, PlanetKind.Bloom, PlanetKind.Rust };

        void Deal(System.Random dice)
        {
            foreach (var s in stars)
            {
                var mine = deal[s.id] = new List<(PlanetKind, Landform, bool)>();
                if (s.id == 0) { foreach (var p in Star.Home(seed, "").planets) mine.Add((p.kind, p.form, p.Moon)); continue; }
                // What the neighbors have, nobody has again.
                var near = new HashSet<(PlanetKind, Landform)>();
                foreach (var o in Within(s, 14f)) if (deal[o.id] != null) foreach (var (k, f, _) in deal[o.id]) near.Add((k, f));
                int many = new[] { 1, 2, 2, 3, 3, 3, 4, 4, 5, 5 }[dice.Next(10)], shapes = 0;
                for (int i = 0; i < many; i++)
                {
                    bool moon = i > 0 && !mine[i - 1].Item3 && dice.Next(100) < 28;
                    var from = moon ? Moons : i == 0 && many > 1 ? Hot : i <= (many + 1) / 2 ? Mild : Cold;
                    for (int tries = 0; ; tries++)
                    {
                        var kind = tries > 40 ? (PlanetKind)dice.Next(PlanetPlan.Kinds) : from[dice.Next(from.Length)];
                        int form = dice.Next(PlanetPlan.Forms);
                        if (tries < 200 && ((shapes & 1 << form) != 0 || mine.Exists(o => o.Item1 == kind) || near.Contains((kind, (Landform)form)) || moon && kind == PlanetKind.Storm)) continue;
                        shapes |= 1 << form;
                        mine.Add((kind, (Landform)form, moon));
                        break;
                    }
                }
                // About one in five has a people. (Who it is, comes last.)
                s.people = dice.Next(100) < 20 && mine.Exists(o => o.Item1 != PlanetKind.Storm) ? dice.Next(PeopleDesigns.Many) : -1;
            }
            Settle(new System.Random(seed * 2851 + 43));
        }

        /// Near home there is always somebody, and then all the peoples are dealt out, so that each has a few stars and no neighbors are the same.
        void Settle(System.Random dice)
        {
            bool Fits(Star s) => s.id > 0 && deal[s.id].Exists(o => o.kind != PlanetKind.Storm);
            float Far(Star s) => (s.at - stars[0].at).sqrMagnitude;
            var near = Group(0, Engines[0]);
            var first = stars.FindAll(s => near.Contains(s.id) && Fits(s));
            first.Sort((a, b) => Far(a).CompareTo(Far(b)));
            // (Not at the very first star, but one or two leaps away.)
            if (first.Count > 1 && !first.GetRange(0, System.Math.Min(4, first.Count)).Exists(s => s.people >= 0)) first[1].people = 0;
            for (int i = 3, many = first.FindAll(s => s.people >= 0).Count; i < first.Count && many < 7; i += 2) if (first[i].people < 0) { first[i].people = 0; many++; }
            var all = stars.FindAll(s => s.people >= 0);
            for (int i = 0; all.Count < PeopleDesigns.Many + 6 && i < stars.Count; i++) if (stars[i].people < 0 && Fits(stars[i])) { stars[i].people = 0; all.Add(stars[i]); }
            all.Sort((a, b) => Far(a).CompareTo(Far(b)));
            foreach (var s in all) s.people = -1;
            var deck = new List<int>();
            foreach (var s in all)
            {
                if (deck.Count == 0) { for (int i = 0; i < PeopleDesigns.Many; i++) deck.Add(i); for (int i = deck.Count - 1; i > 0; i--) { int j = dice.Next(i + 1); (deck[i], deck[j]) = (deck[j], deck[i]); } }
                int at = deck.FindIndex(p => { foreach (var o in Within(s, 14f)) if (o.people == p) return false; return true; });
                if (at < 0) at = 0;
                s.people = deck[at];
                deck.RemoveAt(at);
            }
        }

        /// The next star on the shortest way there with leaps that long (null: there is none).
        public Star NextOn(Star from, Star to, float reach)
        {
            if (from == to) return null;
            var after = new Dictionary<int, int> { [to.id] = to.id };
            var todo = new Queue<Star>();
            todo.Enqueue(to);
            while (todo.Count > 0)
            {
                var s = todo.Dequeue();
                foreach (var o in Within(s, reach))
                {
                    if (after.ContainsKey(o.id)) continue;
                    after[o.id] = s.id;
                    if (o == from) return s;
                    todo.Enqueue(o);
                }
            }
            return null;
        }

        /// Which of a star's worlds its people live on: the one with the most life, never one of clouds.
        public PlanetPlan WorldOf(Star s)
        {
            if (s.people < 0) return null;
            // (They stay where they are, whatever you make of the others.)
            var best = Open(s.id).planets.Find(p => p.people >= 0);
            if (best != null) return best;
            float most = -1f;
            foreach (var p in Open(s.id).planets) { float v = p.kind == PlanetKind.Storm ? -2f : p.life * 2f + p.air + p.radius / 1000f - (p.Moon ? 0.5f : 0f); if (v > most) (most, best) = (v, p); }
            return best;
        }

        public int CountOf(Star s) => deal[s.id].Count;
        public IReadOnlyList<(PlanetKind kind, Landform form, bool moon)> DealOf(Star s) => deal[s.id];

        /// This star with its planets, made now if nobody has been there yet.
        public Star Open(int id, string home = "Your world")
        {
            var s = stars[id];
            if (s.planets.Count > 0) return s;
            if (id == 0) { var h = Star.Home(seed, home); s.planets.AddRange(h.planets); s.reach = h.reach; s.radius = h.radius; s.light = h.light; return s; }
            s.Fill(deal[id]);
            if (s.people >= 0) WorldOf(s).people = s.people;
            return s;
        }
    }
}

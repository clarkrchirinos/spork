using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What the twelve do by themselves: earn, build up strength, send settlers, trade, raid their rivals, take or win over cities, help
    /// their allies, quarrel and make up. Only sums, without any pictures, so that a whole game can also play itself in a moment.
    /// Your own cities are not touched here: those are what the raids want (see Raids.cs).
    public class Minds
    {
        /// A place for a city. owner: -1 while it is free, 0 you, else a number of the twelve.
        public class Spot
        {
            public Vector3 at;
            public int isle, owner = -1;
            /// How large it has grown (0.3 to 1), how much of it is broken (0 to 1), and how strong its place is.
            public float size = 1f, hurt, walls = 1f;
            /// Seconds since it changed hands.
            public float since = 9999f;
            /// Nobody else may come here (the free place on your own island), and somebody fights there for real just now.
            public bool closed, busy;
        }

        public enum Aim { Settle, Raid, Take, Woo, Trade }
        /// Something one of them has set out to do: a boat on its way, and what happens when it is there.
        public class Plan
        {
            public Aim aim;
            public int civ;
            public Spot from, to;
            public float force, age, sail, stay;
            /// 0 on the way there, 1 there, 2 on the way home.
            public int stage;
            /// Whoever comes to help the one who is attacked.
            public int helper;
            /// It is decided by real vehicles, not by dice, for now.
            public bool real;
        }

        public const int MostCities = 4;
        public const float SettleCost = 340f, Siege = 80f, Boat = 7.5f, Decide = 17f, Grown = 1500f;
        public const float Young = 420f;

        public readonly List<Civ> civs;
        public readonly List<Spot> spots;
        public readonly List<Plan> plans = new List<Plan>();
        readonly System.Random dice;
        public float clock;
        /// Only the last few are left: they stay where they are, and leave each other alone (see LastCities.cs).
        public bool resting;
        /// How much slower everything goes (the checks leave it as it is).
        public float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        /// What happened, for whoever shows it: a city was founded; one changed hands (who had it, and was it by force?); somebody arrived before a city; it was driven off.
        public Action<Spot, int> founded;
        public Action<Spot, int, int, bool> taken;
        public Action<Plan> arrived, driven;
        /// How often what happened (for the checks).
        public int settled, takes, wooed, raids, helps, trades;

        public Minds(List<Civ> civs, List<Spot> spots, int seed) { (this.civs, this.spots) = (civs, spots); dice = new System.Random(seed); foreach (var c in civs) c.think = R(5f, 60f); }

        public Civ Of(int id) => civs[id - 1];
        public List<Spot> CitiesOf(int id) => spots.FindAll(s => s.owner == id);
        public int Count(int id) { int n = 0; foreach (var s in spots) if (s.owner == id) n++; return n; }
        static float Far(Spot a, Spot b) => new Vector2(a.at.x - b.at.x, a.at.z - b.at.z).magnitude;

        /// The feeling of two for each other changes.
        public void Change(int a, int b, float by)
        {
            if (a == b || a < 1 || b < 1) return;
            Of(a).feeling[b] = Mathf.Clamp(Of(a).feeling[b] + by, -1f, 1f);
        }

        // ---------- What they have ----------

        static float Earns(Civ c) => c.character == Character.Trading ? 1.5f : c.character == Character.Careful ? 1f : 0.9f;
        static float Attacks(Civ c) => c.character == Character.Fierce ? 1.45f : c.character == Character.Flying ? 1.25f : c.character == Character.Trading ? 0.8f : 0.5f;
        static float Holds(Civ c) => c.character == Character.Careful ? 1.35f : c.character == Character.Flying ? 0.95f : 1.05f;
        /// How many cities they want at most.
        static int Wants(Civ c) => c.character == Character.Careful ? 2 : c.character == Character.Fierce ? MostCities : 3;
        float MostForce(Civ c, int cities) => (2.6f + 1.7f * cities) * (c.character == Character.Fierce ? 1.3f : 1f);

        /// How strong a city is against somebody who comes: its walls, what its people have, and whoever has only this one gives all.
        public float Defence(Spot s)
        {
            var c = Of(s.owner);
            int n = Count(s.owner);
            return (1.9f * s.walls * (0.5f + 0.5f * s.size) * (1f - 0.55f * s.hurt) + c.force * (n == 1 ? 0.75f : 0.5f)) * Holds(c) * (n == 1 ? 1.75f : 1f);
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            foreach (var s in spots)
            {
                if (s.owner < 1) continue;
                s.since += dt;
                s.size = Mathf.Min(1f, s.size + dt / Grown);
                if (!s.busy) s.hurt = Mathf.Max(0f, s.hurt - dt / 420f);
            }
            foreach (var c in civs)
            {
                int n = Count(c.id);
                c.truce = Mathf.Max(0f, c.truce - dt);
                c.Fade(dt);
                if (n == 0) continue;
                float all = 0f;
                foreach (var s in spots) if (s.owner == c.id) all += s.size * (1f - 0.5f * s.hurt);
                c.shells = Mathf.Min(900f, c.shells + all * Earns(c) * dt * 4.2f / 60f);
                float most = MostForce(c, n);
                if (c.force < most) c.force = Mathf.Min(most, c.force + dt * (0.3f + 0.17f * n) / 60f); else c.force = Mathf.Max(most, c.force - dt / 60f);
                if ((c.think -= dt) > 0f) continue;
                c.think = Decide * R(0.7f, 1.5f);
                Think(c, n);
            }
            foreach (var p in plans.ToArray()) if (plans.Contains(p) && Go(p, dt)) plans.Remove(p);
        }

        /// One thing at a time, each after its own character.
        void Think(Civ c, int n)
        {
            if (resting) return;
            Quarrel(c, n);
            if (plans.Exists(p => p.civ == c.id && p.aim != Aim.Trade)) return;
            // (After each time they rest.)
            if (c.rest > clock) return;
            var mine = CitiesOf(c.id);
            if (n < Wants(c) && c.shells >= SettleCost * (0.6f + 0.4f * n) && clock > Next())
            {
                var free = spots.Where(s => s.owner == -1 && !s.closed && !s.busy && !plans.Exists(p => p.aim == Aim.Settle && p.to == s)).OrderBy(s => mine.Min(m => Far(m, s)) * R(0.8f, 1.3f)).FirstOrDefault();
                if (free != null) { c.shells -= SettleCost * (0.6f + 0.4f * n); Set(Aim.Settle, c, Nearest(mine, free), free, 0f); return; }
            }
            // Those that love to fight go for a rival as soon as they can; others only if they feel strong.
            if (clock > Young * 1.5f && c.force > (c.character == Character.Fierce ? 3f : 3.8f) && dice.NextDouble() < Attacks(c) * Attacks(c) * (clock - lately > 900f ? 0.4f : 0.1f))
            {
                Spot best = null;
                float most = 0f;
                foreach (var s in spots)
                {
                    if (s.owner < 1 || !c.Hates(s.owner) || s.busy || s.since < 300f || plans.Exists(p => p.to == s && p.aim != Aim.Trade)) continue;
                    float worth = c.force * Attacks(c) / Defence(s) * R(0.75f, 1.25f) - mine.Min(m => Far(m, s)) / 2500f;
                    if (worth > most) (most, best) = (worth, s);
                }
                if (best != null && most > (c.character == Character.Fierce ? 0.75f : 0.95f)) { float go = c.force * 0.75f; c.force -= go; Set(n < Wants(c) && dice.NextDouble() < 0.65 ? Aim.Take : Aim.Raid, c, Nearest(mine, best), best, go); return; }
            }
            // Whoever is rich and patient buys a small city, or talks it into coming over.
            if (n < Wants(c) && (c.character == Character.Trading || c.character == Character.Careful) && c.shells > 330f && clock > Young * 3f && dice.NextDouble() < 0.05)
            {
                var weak = spots.Where(s => s.owner > 0 && s.owner != c.id && !c.Likes(s.owner) && !s.busy && s.since > 600f && Count(s.owner) > 1 && (s.size < 0.95f || s.hurt > 0.3f)).OrderBy(s => mine.Min(m => Far(m, s))).FirstOrDefault();
                if (weak != null) { c.shells -= 220f; Set(Aim.Woo, c, Nearest(mine, weak), weak, 0f); return; }
            }
            // And in between boats go to and fro between friends.
            if (dice.NextDouble() < (c.character == Character.Trading ? 0.6 : 0.22) && plans.Count(p => p.civ == c.id) < 2)
            {
                var friend = spots.Where(s => s.owner > 0 && c.Likes(s.owner) && !s.busy).OrderBy(_ => dice.Next()).FirstOrDefault();
                if (friend != null) Set(Aim.Trade, c, Nearest(mine, friend), friend, 0f);
            }
        }

        /// (For the checks: they attack that city at once.)
        public void Force(Civ c, Spot from, Spot to, float force) { Set(Aim.Raid, c, from, to, force); plans[plans.Count - 1].sail = 0f; }

        /// When the next free place is settled at the earliest: the best ones go first, and the fewer are left, the longer everybody looks
        /// at them (so there is time for you to take one, too).
        float Next() => Young * (1f + 1.7f * Mathf.Max(0, 6 - spots.Count(s => s.owner == -1 && !s.closed) + plans.Count(p => p.aim == Aim.Settle)));

        /// When somebody last set out for more than trade: after a long quiet time they get restless.
        float lately;

        static Spot Nearest(List<Spot> mine, Spot to) { Spot best = null; foreach (var m in mine) if (best == null || Far(m, to) < Far(best, to)) best = m; return best; }

        void Set(Aim aim, Civ c, Spot from, Spot to, float force)
        {
            if (aim != Aim.Trade) lately = clock;
            if (aim != Aim.Trade) c.rest = clock + (c.character == Character.Fierce ? R(420f, 800f) : R(600f, 1200f));
            plans.Add(new Plan { aim = aim, civ = c.id, from = from, to = to, force = force, sail = 14f + Far(from, to) * 1.3f / (c.character == Character.Trading ? Boat * 1.25f : Boat), stay = aim == Aim.Settle ? 6f : aim == Aim.Trade ? 14f : aim == Aim.Woo ? 40f : Siege });
        }

        /// They get over things, find somebody new to be angry with, and all of them distrust whoever is large.
        void Quarrel(Civ c, int n)
        {
            if ((c.quarrel -= Decide) > 0f) return;
            c.quarrel = R(200f, 420f);
            var others = civs.FindAll(o => o != c && Count(o.id) > 0);
            if (others.Count == 0) return;
            foreach (var o in others)
            {
                int m = Count(o.id);
                if (m > 2) Change(c.id, o.id, -0.05f * (m - 2));
                // (Nothing lasts for ever.)
                if (!c.Likes(o.id)) c.feeling[o.id] = Mathf.MoveTowards(c.feeling[o.id], 0f, 0.03f);
            }
            if (!others.Exists(o => c.Hates(o.id)))
            {
                var foe = others.OrderBy(o => c.feeling[o.id] - 0.12f * Count(o.id) + R(0f, 0.3f)).First();
                if (!c.Likes(foe.id)) { c.feeling[foe.id] = Mathf.Min(c.feeling[foe.id], -0.6f); Change(foe.id, c.id, -0.35f); }
            }
            if (!others.Exists(o => c.Likes(o.id)))
            {
                var friend = others.OrderByDescending(o => c.feeling[o.id] + o.feeling[c.id] + R(0f, 0.2f)).First();
                if (!friend.Hates(c.id)) { c.feeling[friend.id] = Mathf.Max(c.feeling[friend.id], 0.55f); friend.feeling[c.id] = Mathf.Max(friend.feeling[c.id], 0.55f); }
            }
        }

        /// A plan goes on for a moment. True: it is over.
        bool Go(Plan p, float dt)
        {
            var c = Of(p.civ);
            if (p.real) return false;
            p.age += dt;
            if (p.stage == 0)
            {
                if (p.age < p.sail) return false;
                // Is it still worth it?
                bool still = p.aim == Aim.Settle ? p.to.owner == -1 && !p.to.busy : p.to.owner > 0 && p.to.owner != c.id && !(p.to.busy && p.aim != Aim.Trade);
                if (!still) { Back(p); return false; }
                (p.stage, p.age) = (1, 0f);
                if (p.aim == Aim.Raid || p.aim == Aim.Take) Come(p);
                arrived?.Invoke(p);
                return false;
            }
            if (p.stage == 2) { if (p.age < p.sail) return false; c.force += p.force; return true; }
            if (p.age < p.stay) return false;
            return Done(p, c);
        }

        void Back(Plan p) => (p.stage, p.age) = (2, 0f);

        /// They stand before the city: whoever is a friend of its people comes to help.
        void Come(Plan p)
        {
            int owner = p.to.owner;
            Change(owner, p.civ, -0.35f);
            foreach (var o in civs) if (o.id != p.civ && o.id != owner && o.Likes(owner)) Change(o.id, p.civ, -0.18f);
            var friend = civs.Where(o => o.id != p.civ && o.Likes(owner) && !o.Likes(p.civ) && Count(o.id) > 0 && o.force > 1.2f).OrderByDescending(o => o.force).FirstOrDefault();
            if (friend == null) return;
            p.helper = friend.id;
            helps++;
            Change(owner, friend.id, 0.2f);
        }

        bool Done(Plan p, Civ c)
        {
            var s = p.to;
            if (p.aim == Aim.Settle)
            {
                if (s.owner != -1 || s.busy || Count(c.id) >= MostCities) { Back(p); return false; }
                (s.owner, s.size, s.hurt, s.since) = (c.id, 0.3f, 0f, 0f);
                settled++;
                founded?.Invoke(s, c.id);
                return true;
            }
            int owner = s.owner;
            if (owner < 1 || owner == c.id) { Back(p); return false; }
            var them = Of(owner);
            if (p.aim == Aim.Trade)
            {
                (c.shells, them.shells) = (c.shells + 2.5f, them.shells + 2.5f);
                Change(c.id, owner, 0.04f);
                Change(owner, c.id, 0.04f);
                trades++;
                Back(p);
                return false;
            }
            if (s.busy) { Back(p); return false; }
            if (p.aim == Aim.Woo)
            {
                if (Count(owner) < 2 || Count(c.id) >= MostCities || dice.NextDouble() < 0.45) { c.shells += 120f; Back(p); return false; }
                them.shells += 160f;
                Change(owner, c.id, -0.3f);
                wooed++;
                Over(s, c.id, owner, false);
                return true;
            }
            float a = p.force * Attacks(c), d = Defence(s) + (p.helper > 0 ? Of(p.helper).force * 0.45f : 0f);
            bool won = dice.NextDouble() < a * a / (a * a + d * d);
            them.force *= won ? 0.6f : 0.82f;
            if (p.helper > 0) Of(p.helper).force *= 0.85f;
            p.force *= won ? 0.65f : 0.35f;
            s.hurt = Mathf.Min(1f, s.hurt + (won ? 0.6f : 0.25f));
            if (!won) { driven?.Invoke(p); Back(p); return false; }
            float loot = Mathf.Min(them.shells * 0.3f, 90f);
            (them.shells, c.shells) = (them.shells - loot, c.shells + loot);
            if (p.aim == Aim.Raid || Count(c.id) >= MostCities) { raids++; Back(p); return false; }
            c.force += p.force;
            Change(owner, c.id, -0.3f);
            takes++;
            Over(s, c.id, owner, true);
            return true;
        }

        void Over(Spot s, int to, int from, bool force)
        {
            (s.owner, s.since) = (to, 0f);
            plans.RemoveAll(p => p.stage == 0 && p.aim == Aim.Trade && p.to == s);
            taken?.Invoke(s, to, from, force);
        }

        /// Beaten by somebody who came to help: they go home with little.
        public void Drive(Plan p) { p.real = false; p.force *= 0.25f; driven?.Invoke(p); Back(p); }
    }
}

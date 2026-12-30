using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// A raid on one of your towns: whose it is, how many ships are left, how long until they are there, and how much of the town's strength is gone.
    [System.Serializable]
    public class Raid
    {
        /// The world of the town (PlanetPlan.Key; -1: there is no raid), and the people who come.
        public int key = -1, people, ships;
        /// Seconds until they are there (0: they are), and from there on 0 to 1.
        public float left, harm;
        /// You have been there while it went on.
        public bool met;
        public bool On => key >= 0;
        public bool There => On && left <= 0f;
    }

    /// Pirates and peoples you have wronged come for your towns, one raid at a time. It goes on wherever you are: at another star by the clock, over the
    /// town in space (see Skies), or in its streets (see RaidSky). There are always as many ships as were left before.
    public class Raids
    {
        /// From the end of one raid to the next at least; from your first town to the first raid; and how long before they come you hear of it.
        public const float Quiet = 600f, First = 480f, WarnLeast = 120f, WarnMost = 240f;
        /// What they take: for each ship, and for each house.
        public const int PerShip = 30, PerHouse = 4, MostFall = 3;
        public const int MostGuns = 3;
        /// With so many houses the town buys its own next gun; and what one costs when you buy it.
        static readonly int[] GunFrom = { 10, 18, 26 }, GunPrice = { 200, 300, 400 };
        public static int GunsAt(int houses) => GunFrom.Count(h => houses >= h);
        public static int PriceOf(int gun) => GunPrice[Mathf.Clamp(gun, 0, MostGuns - 1)];
        /// How long one gun needs for one ship, when nobody looks on (seconds).
        const float GunTakes = 34f;

        readonly SpaceStageGame game;
        readonly System.Random dice;
        float shot;
        SpaceSave S => game.space;
        public Raid Now => S.raid;
        public bool On => S.raid.On;
        public bool There => S.raid.There;
        public Star Star => On ? game.stars.all[S.raid.key / 8] : null;
        public PlanetPlan Town => On ? game.worlds.Plan(S.raid.key) : null;
        public People Who => game.peoples.all[S.raid.people];
        public string Name => S.NameOf(Town);
        /// They are at this world now, and you stand on its ground.
        public bool OnFoot => There && game.visit != null && game.visit.plan.Key == S.raid.key && game.visit.part == Visit.Part.Walk;

        public Raids(SpaceStageGame g) => (game, dice) = (g, new System.Random(g.space.seed + g.space.bands * 7 + (int)g.space.shells));

        // ---------- When, who and where ----------

        /// Everybody who would come: pirates who haven't given up, and those who are angry with you.
        List<People> Foes() => game.peoples.all.FindAll(p => S.Foe(p));
        public int Many(Change c) => Mathf.Clamp(1 + (S.bands + 1) / 2 + (c.houses >= 20 && S.bands > 0 ? 1 : 0), 1, Skies.MostFoes);

        void Wait(float dt)
        {
            if (!game.worlds.Towns.Any()) { S.raidNext = First; return; }
            // (Not while you have your hands full.)
            if (game.hud.lessons.On || game.talk.On || game.leap.On || game.skies.fighting || game.skies.tow > 0f || game.visit?.explore?.dare != null) return;
            if ((S.raidNext -= dt) > 0f) return;
            var foes = Foes();
            if (foes.Count == 0) { S.raidNext = 60f; return; }
            // (Not even pirates go where the Smother is.)
            var towns = game.worlds.Towns.Where(x => game.smother.Of(x.key) == null).ToList();
            if (towns.Count == 0) { S.raidNext = 60f; return; }
            var c = towns[dice.Next(towns.Count)];
            var angry = foes.FindAll(p => p.temper != Temper.Pirates);
            var at = game.stars.all[c.key / 8].at;
            // (The pirates who live nearest.)
            var p = angry.Count > 0 && dice.Next(100) < 40 ? angry[dice.Next(angry.Count)] : foes.OrderBy(x => { var s = game.peoples.StarsOf(x).OrderBy(y => (y.at - at).sqrMagnitude).FirstOrDefault(); return s == null ? 1e9f : (s.at - at).sqrMagnitude; }).First();
            Begin(c, p, Many(c));
        }

        /// How many leaps it is from here (12: very many, or it is out of reach).
        int Leaps(Star to)
        {
            var at = game.system.star;
            int n = 0;
            while (at != null && at != to && n < 12) { at = game.stars.NextOn(at, to, S.Reach); n++; }
            return at == null ? 12 : n;
        }

        /// (To try it out.) Pirates are there in half a minute.
        public void Try()
        {
            if (On) { S.raid.left = Mathf.Min(S.raid.left, 5f); return; }
            var foes = Foes();
            var c = game.worlds.Towns.OrderBy(x => x.key / 8 == game.system.star.id ? 0 : 1).FirstOrDefault();
            if (c == null || foes.Count == 0) { game.hud.events.Add(c == null ? "Build a town first, then they come." : "Nobody is left who would come.", 6f); return; }
            Begin(c, foes[0], 3);
            S.raid.left = 30f;
        }

        /// They set out for that town.
        public void Begin(Change c, People p, int ships)
        {
            var star = game.stars.all[c.key / 8];
            S.raid = new Raid { key = c.key, people = p.number, ships = Mathf.Clamp(ships, 1, Skies.MostFoes), left = Mathf.Clamp(90f + 30f * Leaps(star), WarnLeast, WarnMost) };
            shot = 0f;
            game.sounds.Once("Horn");
            string many = S.raid.ships == 1 ? "One ship" : S.raid.ships + " ships";
            game.hud.events.Add(p.temper == Temper.Pirates ? $"<b>Pirates!</b> {many} of {p.Those} set out for your town on <b>{Name}</b>." : $"{p.Big} haven't forgotten what you did. {many} of theirs set out for your town on <b>{Name}</b>.", 14f, true);
            game.Keep();
        }

        // ---------- Every moment ----------

        /// How fast a town loses its strength to so many ships.
        static float Rate(int ships) => ships <= 0 ? 0f : (0.5f + 0.5f * ships) / 150f;

        public void Step(float dt)
        {
            if (!On) { Wait(dt); return; }
            var c = S.changed.Find(x => x.key == S.raid.key);
            if (c == null || c.houses <= 0) { Clear(); return; }
            if (game.talk.On) return;
            var r = S.raid;
            if (r.left > 0f)
            {
                if ((r.left -= dt) > 0f) return;
                r.left = 0f;
                game.hud.events.Add($"{(Who.temper == Temper.Pirates ? "The pirates" : Who.Big)} are at your town on <b>{Name}</b>.{(c.guns > 0 ? " Its guns shoot back." : "")}", 9f, true);
            }
            bool here = Star == game.system.star && !game.leap.On;
            int on = r.ships;
            // (Somebody else is after you already: until that is over the town is on its own.)
            if (here && game.visit == null && !(game.skies.fighting && game.skies.raid == null))
            {
                var sky = game.skies;
                if (sky.tow > 0f || game.hud.lessons.On) return;
                r.met = true;
                if (sky.raid == null) sky.Raid(Who, r.ships, Town);
                // (They went without a fight: you have paid them, or said sorry.)
                else if (sky.Foes == 0 && !sky.fighting) { sky.raid = null; Clear(); return; }
                else r.ships = sky.Foes;
                on = sky.AtTown;
            }
            else if (OnFoot) r.met = true;
            else Afar(c, dt);
            if (!On) return;
            r.harm += Rate(on) * dt;
            if (r.harm >= 1f) Lost();
        }

        /// Nobody looks on: the guns of the town, and friends who are near it, shoot by the clock.
        void Afar(Change c, float dt)
        {
            float guns = c.guns + (game.skies.Friend(Star, Who) != null ? 1f : 0f);
            shot += guns * dt / GunTakes;
            if (shot < 1f) return;
            shot = 0f;
            if (--S.raid.ships > 0) return;
            game.hud.events.Add($"Your town on <b>{Name}</b> has driven {(Who.temper == Temper.Pirates ? "the pirates" : Who.Those)} away.", 10f);
            Clear();
        }

        // ---------- How it ends ----------

        void Clear()
        {
            S.raid = new Raid();
            S.raidNext = Quiet + dice.Next(240);
            S.raidIn = Mathf.Max(S.raidIn, Skies.Quiet * 0.5f);
            game.Keep();
        }

        /// One was shot down over the houses, by you or by the town.
        public void Fell()
        {
            if (!On) return;
            var p = Who;
            game.skies.Pay(p);
            if (--S.raid.ships > 0) return;
            game.skies.Reward(p);
            Won();
        }

        /// The last of them is beaten, and you were there.
        public void Won()
        {
            if (!On) return;
            game.hud.events.Add($"Your town on <b>{Name}</b> is safe. Everybody there cheers for you.", 11f);
            Clear();
        }

        /// The town could hold out no longer: they take what they find, and go. (Nothing else, and it builds up again.)
        public void Lost()
        {
            if (!On) return;
            var p = Town;
            var c = game.worlds.Of(p);
            string who = Who.temper == Temper.Pirates ? "The pirates" : Who.Big;
            int takes = Mathf.Min(Mathf.FloorToInt(S.shells), S.raid.ships * PerShip + c.houses * PerHouse);
            int fall = Mathf.Min(Mathf.Clamp(S.raid.ships, 1, MostFall), Mathf.Max(0, c.houses - Worlds.First));
            S.shells -= takes;
            c.houses -= fall;
            game.hud.events.Add($"{who} took {takes} shells from your town on <b>{Name}</b>, and left.{(fall > 0 ? $" {(fall == 1 ? "One house" : fall + " houses")} fell. {(fall == 1 ? "It grows" : "They grow")} again." : " Nothing else is lost.")}", 14f, true);
            game.skies.Leave();
            if (fall > 0) game.worlds.Fell(p);
            Clear();
        }
    }
}

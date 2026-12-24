using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// One of the three islands over the sea, and how things stand there.
    [Serializable]
    public class Isle
    {
        /// Which island it is (see Island.Use), whose it is, and their colour.
        public int map;
        /// 1: it has been given land like its tribe (see Island.Give). 0: a save from before that.
        public int land;
        public TribeEntry tribe = new TribeEntry { name = "" };
        public int colour = -1;
        /// You have been there; the camps you have taken there.
        public bool landed;
        public List<int> camps = new List<int>(), baskets = new List<int>();
        /// How often they came to your village to win one back, and that you beat them there (see Landing).
        public int came;
        public bool repelled;
        /// Its town, and how things stand with it.
        public Town.Save town = new Town.Save();
    }

    /// The four islands of a game: yours (0), and three others: the tribe with the thick walls, the one with the big guns, and the
    /// one that is good at everything.
    public static class Isles
    {
        public const int Many = 4;
        public static readonly string[] About = { "Your village and a small town", "Thick walls", "Big guns", "Good at everything" };
        public static readonly string[] Hard = { "Easy", "Medium", "Medium", "Hard" };

        /// Chooses the islands and their tribes, once for each game. (The raiders and the weak town have been chosen before.)
        public static void Pick(SaveData d)
        {
            var war = d.war;
            war.isles ??= new List<Isle>();
            if (war.isles.Count == Many - 1) { war.at = Mathf.Clamp(war.at, 0, Many - 1); Lay(d); return; }
            war.isles.Clear();
            war.at = 0;
            var used = new List<string> { war.raiders.name, war.town.tribe.name };
            var colours = new List<int> { war.colour, war.raiderColour, war.town.colour };
            // The others you met, the better friends first; then some of the library.
            var met = (d.tribe?.strangers ?? new List<StrangerTribe>()).Where(s => s.entry != null && s.entry.design.sections.Count > 0).OrderByDescending(s => s.friends).ThenByDescending(s => s.hearts).Select(s => (s.entry, s.colour));
            var more = TribeLibrary.Pick(8, new System.Random(d.map + 5)).Concat(TribeLibrary.StandIns()).Select(e => (entry: e, colour: -1));
            var all = met.Concat(more).ToList();
            for (int i = 0; i < Many - 2; i++)
            {
                var (entry, colour) = all.FirstOrDefault(a => !string.IsNullOrEmpty(a.entry.name) && !used.Contains(a.entry.name));
                if (entry == null) (entry, colour) = (all[i].entry, -1);
                var isle = new Isle { tribe = entry.Clone() };
                isle.colour = colour >= 0 && !colours.Contains(colour) ? colour : TribeColours.For(isle.tribe.design, colours);
                used.Add(isle.tribe.name);
                colours.Add(isle.colour);
                war.isles.Add(isle);
            }
            // (The mountain of fire is the home of the Rumblers, if they are one of the two.)
            if (war.isles[0].tribe.name == TribeColours.Fiery) war.isles.Reverse();
            war.isles.Add(new Isle { tribe = war.raiders.Clone(), colour = war.raiderColour });
            Lay(d);
        }

        /// Whoever lives on the island with the mountain of fire wears its colour. The tribe that had it takes theirs. (In older games
        /// everything had other colours before.)
        static void Paint(WarSave war)
        {
            var fire = war.isles[Kin.Guns - 1];
            int want = TribeColours.Fire(war.colour), had = fire.colour;
            if (had == want) return;
            // (They have been made into versions of your creature already: once more, in their new colour.)
            void Wear(TribeEntry t, int kind, int colour) { if (war.kin) t.design = Kin.Of(war.chief, kind, TribeColours.All[Mathf.Clamp(colour, 0, TribeColours.All.Length - 1)]); }
            fire.colour = want;
            Wear(fire.tribe, Kin.Guns, want);
            if (war.town.colour == want) { war.town.colour = had; Wear(war.town.tribe, Kin.Village, had); }
            if (war.raiderColour == want) { war.raiderColour = had; Wear(war.raiders, Kin.Best, had); }
            for (int i = 0; i < war.isles.Count; i++)
                if (war.isles[i] != fire && war.isles[i].colour == want) { war.isles[i].colour = had; Wear(war.isles[i].tribe, i + 1, had); }
        }

        /// Their land, like those who live there: other islands than yours, each with everything in its place.
        static void Lay(SaveData d)
        {
            var war = d.war;
            Paint(war);
            var dice = new System.Random(d.map * 31 + 7);
            for (int i = 0; i < war.isles.Count; i++)
            {
                var isle = war.isles[i];
                void Give() { Island.Give(isle.map, i + 1, TribeColours.All[Mathf.Clamp(isle.colour, 0, TribeColours.All.Length - 1)]); Island.Use(isle.map); }
                if (isle.map != 0) Give();
                if (isle.land == 1) continue;
                // (An island from an older save stays, if one can still get everywhere on it.)
                for (int tries = 0; tries < 200 && (isle.map == 0 || !Island.Whole(out _)); tries++)
                {
                    if (isle.map != 0) Island.Give(isle.map, LandKind.Usual, Color.white);
                    do isle.map = dice.Next(1, int.MaxValue); while (isle.map == d.map || war.isles.Exists(o => o != isle && o.map == isle.map));
                    Give();
                }
                isle.land = 1;
            }
            Island.Use(d.map);
        }
    }
}

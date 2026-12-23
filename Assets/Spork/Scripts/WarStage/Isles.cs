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
        public TribeEntry tribe = new TribeEntry { name = "" };
        public int colour = -1;
        /// You have been there; the camps you have taken there.
        public bool landed;
        public List<int> camps = new List<int>();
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
            if (war.isles.Count == Many - 1) { war.at = Mathf.Clamp(war.at, 0, Many - 1); return; }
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
            war.isles.Add(new Isle { tribe = war.raiders.Clone(), colour = war.raiderColour });
            // Their land: other islands than yours, each with everything in its place.
            var dice = new System.Random(d.map * 31 + 7);
            var maps = new List<int> { d.map };
            foreach (var isle in war.isles)
            {
                for (int tries = 0; tries < 200; tries++)
                {
                    isle.map = dice.Next(1, int.MaxValue);
                    if (maps.Contains(isle.map)) continue;
                    Island.Use(isle.map);
                    if (Island.Whole(out _)) break;
                }
                maps.Add(isle.map);
            }
            Island.Use(d.map);
        }
    }
}

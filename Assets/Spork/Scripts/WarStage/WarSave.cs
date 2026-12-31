using System;
using System.Collections.Generic;
using Spork.Creature;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// Everything of the war stage in a saved game. (The creature, its island and the village are saved as they were in the tribe
    /// stage, next to this.)
    [Serializable]
    public class WarSave
    {
        /// 0: a save from before there was a war stage.
        public int version;
        public const int Now = 1;
        /// What your chief looks like. (It may have come from another tribe, so it isn't always the creature of the save.)
        public CreatureDesign chief = new CreatureDesign();
        /// Your tribe's colour (see TribeColours).
        public int colour;
        /// The discovery of the black powder has been seen.
        public bool discovered;
        /// Your first gun is made, and the story of the four islands is to be told now.
        public bool story;
        /// Which of the first lessons outside you are at, counted from 1 (0: none, or all done).
        public int lesson;
        /// The end has been seen.
        public bool ended;

        /// The other tribes have been made into versions of your creature (see Kin).
        public bool kin;

        /// Your guns, one of each type (perhaps not finished), and which one you carry.
        public List<GunDesign> guns = new List<GunDesign>();
        public int carried;
        /// The gun parts you have found.
        public List<string> gunParts = new List<string>();

        /// The tribe that loves guns most: it has the camps on your island. And its colour.
        public TribeEntry raiders = new TribeEntry { name = "" };
        public int raiderColour = -1;
        /// The camps you have taken, and those whose basket of shells you have emptied.
        public List<int> camps = new List<int>(), baskets = new List<int>();

        /// The shells you carry, all you have ever found here, and that some came along from your village.
        public int shells, found;
        public bool purse;

        /// The weak town, and how things stand with it.
        public Town.Save town = new Town.Save();
        /// Those who come along with you, and those who never got home.
        public bool squadMade;
        public List<Squad.Mate> squad = new List<Squad.Mate>();
        public List<string> lost = new List<string>();

        /// The island you are on (0: yours), and the three others.
        public int at;
        public List<Isle> isles = new List<Isle>();
        /// On the way over the sea; and what you are told on the other side.
        public bool sailing;
        public List<string> tell = new List<string>();

        public int MapOf(int island, int home) => island == 0 ? home : isles[island - 1].map;
        /// The town of an island, with the tribe it belongs to.
        public Town.Save TownOf(int island)
        {
            if (island == 0) return town;
            var isle = isles[island - 1];
            isle.town ??= new Town.Save();
            (isle.town.tribe, isle.town.colour) = (isle.tribe, isle.colour);
            return isle.town;
        }
        /// Every town is yours or your friend.
        public bool AllSettled => town.state != 0 && isles.Count == Isles.Many - 1 && isles.TrueForAll(i => i.town != null && i.town.state != 0);
        public List<int> CampsOf(int island) => island == 0 ? camps : isles[island - 1].camps;
        public List<int> BasketsOf(int island) => island == 0 ? baskets ??= new List<int>() : isles[island - 1].baskets ??= new List<int>();
        /// Whose camps there are on an island: at home the weak town's own tribe; on the one with the thick walls those of the big guns bother them.
        public (TribeEntry who, int colour) RaidersOf(int island) => island == 0 ? (town.tribe, town.colour) : (isles[Mathf.Max(island, 2) - 1].tribe, isles[Mathf.Max(island, 2) - 1].colour);

        public GunDesign GunOf(GunType t)
        {
            while (guns.Count < 4) guns.Add(new GunDesign { type = (GunType)guns.Count, b = TribeColours.All[Mathf.Clamp(colour, 0, TribeColours.All.Length - 1)] });
            return guns[(int)t];
        }
        /// The one you carry.
        public GunDesign Gun => GunOf((GunType)Mathf.Clamp(carried, 0, 3));

        public static WarSave Of(CreatureDesign chief, int colour) => new WarSave { version = Now, chief = chief.Clone(), colour = Mathf.Max(0, colour) };
    }
}

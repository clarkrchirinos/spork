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

        /// Your guns, one of each type (perhaps not finished), and which one you carry.
        public List<GunDesign> guns = new List<GunDesign>();
        public int carried;
        /// The gun parts you have found.
        public List<string> gunParts = new List<string>();

        /// The tribe that loves guns most: it has the camps on your island. And its colour.
        public TribeEntry raiders = new TribeEntry { name = "" };
        public int raiderColour = -1;
        /// The camps you have taken.
        public List<int> camps = new List<int>();

        /// The weak town, and how things stand with it.
        public Town.Save town = new Town.Save();
        /// Those who come along with you, and those who never got home.
        public bool squadMade;
        public List<Squad.Mate> squad = new List<Squad.Mate>();
        public List<string> lost = new List<string>();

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

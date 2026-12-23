using System;
using Spork.Creature;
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

        public static WarSave Of(CreatureDesign chief, int colour) => new WarSave { version = Now, chief = chief.Clone(), colour = Mathf.Max(0, colour) };
    }
}

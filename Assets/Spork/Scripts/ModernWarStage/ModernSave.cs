using System;
using System.Collections.Generic;
using Spork.CreatureStage;
using Spork.Gameplay;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Everything of the modern war stage in a saved game. (The creature, its island and the war before are saved next to it.)
    [Serializable]
    public class ModernSave
    {
        /// 0: a save of somebody who has never been here.
        public int version;
        public const int Now = 1;
        /// What you have at the start, and how much of what you found in the war comes along at most.
        public const int Start = 150, Purse = 150;
        public float shells;
        /// The time of day, and where the view was.
        public float time = DayCycle.StartAt;
        public Vector3 focus;
        public float yaw, distance;
        /// Yours is the first.
        public List<City.Save> cities = new List<City.Save>();

        public static ModernSave Of(SaveData d) => new ModernSave { version = Now, shells = Start + Mathf.Clamp(d.war != null ? d.war.shells : 0, 0, Purse) };
    }
}

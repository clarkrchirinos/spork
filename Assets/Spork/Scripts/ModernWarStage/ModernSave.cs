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
        /// Your book of designs, the parts you have won, your vehicles (their places as seen from the middle of your island), and what the
        /// yard is still building (left: how much of it is done).
        public List<Design> book = new List<Design>();
        public List<string> parts = new List<string>();
        public List<Vehicle.Save> vehicles = new List<Vehicle.Save>(), jobs = new List<Vehicle.Save>();
        /// Seconds until somebody comes next, how many have come, and whether their lookout on your island is taken (1).
        public float raidIn;
        public int raids, lookout;

        public static ModernSave Of(SaveData d) => new ModernSave { version = Now, shells = Start + Mathf.Clamp(d.war != null ? d.war.shells : 0, 0, Purse) };
    }
}

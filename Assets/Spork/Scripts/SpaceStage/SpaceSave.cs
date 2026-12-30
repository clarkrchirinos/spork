using System.Collections.Generic;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// What the space stage knows of your game. (It is written into the saved game from piece 4 on.)
    [System.Serializable]
    public class SpaceSave
    {
        /// Nobody brings more shells along than this, so that all begin about the same.
        public const float MostShells = 10000f;

        public int version, seed, step, lesson;
        public float shells;
        public int star;
        public Vector3 at;
        public Design ship;
        /// Which planets you have looked at from near.
        public List<int> seen = new List<int>();
        /// Which ones you have walked on.
        public List<int> walked = new List<int>();

        public static Color ColourOf(SaveData d) => TribeColours.All[Mathf.Clamp(d.war != null && d.war.version > 0 ? d.war.colour : 0, 0, TribeColours.All.Length - 1)];

        /// How it begins, out of the game so far: your own great ship, or the plain first one if you have none (that could fly).
        public static SpaceSave Of(SaveData d)
        {
            var ships = d.modern != null && d.modern.version > 0 ? d.modern.ships : null;
            var ship = ships != null && ships.Count > 0 && ships[0].Ship && ships[0].Missing() == null ? ships[0].Clone() : Design.ShipStarter(ColourOf(d));
            return new SpaceSave { version = 1, seed = d.map * 7 + 3, ship = ship, lesson = 1, shells = Mathf.Min(MostShells, d.modern != null ? d.modern.shells : 0f) };
        }
    }
}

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
        /// 2: with the scanner and the challenges on the golden line.
        public const int Version = 2;

        public int version, seed, step, lesson;
        public float shells;
        public int star;
        /// Where the ship is, seen from that star's sun, and which way it looks.
        public Vector3 at, way;
        public Design ship;
        /// Which planets you have looked at from near (their numbers: PlanetPlan.Key).
        public List<int> seen = new List<int>();
        /// Which ones you have walked on.
        public List<int> walked = new List<int>();
        /// Those whose challenge you have won.
        public List<int> dared = new List<int>();
        /// What the scanner has found, and the treasures picked up (see Finds.Key).
        public List<int> finds = new List<int>();
        /// The stars you have been to, how good your engine is, and the star your course is set for (0: none; else its number + 1).
        public List<int> stars = new List<int>();
        public int engine, course;
        /// The names you gave.
        public List<Named> names = new List<Named>();
        [System.Serializable] public class Named { public int key; public string name; }

        public string NameOf(PlanetPlan p) { var n = names.Find(x => x.key == p.Key); return n != null ? n.name : p.first; }
        /// An empty name takes yours away again.
        public void Call(PlanetPlan p, string name)
        {
            names.RemoveAll(x => x.key == p.Key);
            name = (name ?? "").Trim();
            if (name != "" && name != p.first) names.Add(new Named { key = p.Key, name = name.Length > 24 ? name.Substring(0, 24) : name });
            p.name = NameOf(p);
        }
        public float Reach => Stars.Engines[Mathf.Clamp(engine, 0, Stars.Engines.Length - 1)];
        public bool Begun => version > 0;

        public static Color ColourOf(SaveData d) => TribeColours.All[Mathf.Clamp(d.war != null && d.war.version > 0 ? d.war.colour : 0, 0, TribeColours.All.Length - 1)];

        /// How it begins, out of the game so far: your own great ship, or the plain first one if you have none (that could fly).
        public static SpaceSave Of(SaveData d)
        {
            // (It has been played before.)
            if (d.space != null && d.space.Begun)
            {
                var s = d.space;
                if (s.ship == null || !s.ship.Ship || s.ship.Missing() != null) s.ship = Design.ShipStarter(ColourOf(d));
                s.star = Mathf.Clamp(s.star, 0, Stars.Many - 1);
                // (Older ones: two steps have come between.)
                if (s.version < 2) s.step = s.step switch { 0 => 0, 1 => 1, 2 => 3, 3 => 5, 4 => 6, _ => 7 };
                s.version = Version;
                return s;
            }
            var ships = d.modern != null && d.modern.version > 0 ? d.modern.ships : null;
            var ship = ships != null && ships.Count > 0 && ships[0].Ship && ships[0].Missing() == null ? ships[0].Clone() : Design.ShipStarter(ColourOf(d));
            return new SpaceSave { version = Version, seed = d.map * 7 + 3, ship = ship, lesson = 1, stars = { 0 }, shells = Mathf.Min(MostShells, d.modern != null ? d.modern.shells : 0f) };
        }
    }
}

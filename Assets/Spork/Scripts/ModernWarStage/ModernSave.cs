using System;
using System.Collections.Generic;
using Spork.CreatureStage;
using Spork.Gameplay;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Everything of the modern war stage in a saved game. (The creature, its island and the war before are saved next to it.)
    [Serializable]
    public class ModernSave : ISerializationCallbackReceiver
    {
        /// 0: a save of somebody who has never been here.
        public int version;
        public const int Now = 2;
        /// What you have at the start, how much of what you found in the war comes along at most, and what each of those is worth here.
        public const int Start = 2500, Purse = 150, Worth = 10;
        public float shells;
        /// The time of day, and where the view was.
        public float time = DayCycle.StartAt;
        public Vector3 focus;
        public float yaw, distance;
        /// Yours is the first.
        public List<City.Save> cities = new List<City.Save>();
        /// Who has which city, and what is left of their defences, in the order they are in the world (yours is the first here, too).
        public List<Town.Save> towns = new List<Town.Save>();
        /// How many mornings there have been, and a number of its own for each game (for the mornings to go back to, see Mornings.cs).
        public int days, game;
        /// Your book of designs, the parts you have won, your vehicles (their places as seen from the middle of your island), and what the
        /// yard is still building (left: how much of it is done).
        public List<Design> book = new List<Design>(), boats = new List<Design>(), aircraft = new List<Design>();
        /// The book of designs of a kind (see Design.kind).
        public List<Design> Book(int kind) => kind == 1 ? boats : kind == 2 ? aircraft : kind == 3 ? ships : book;
        /// The great ship (one page), where its yard is (as seen from the middle of your island) and how it is turned, whether you have
        /// put it together, how much of it is built (0..1), and whether you have seen it fly. (What has been brought is in parts.)
        public List<Design> ships = new List<Design>();
        public bool yard, designed, ended;
        public Vector3 yardAt;
        public float yardYaw, built;
        public List<string> parts = new List<string>();
        /// Your books of buildings, and which page of each is built from now on (see HouseDesign.cs).
        public List<HouseBook> houses = new List<HouseBook>();
        public HouseBook House(CityKind k) => houses.Find(h => h.kind == (int)k);
        public List<Vehicle.Save> vehicles = new List<Vehicle.Save>(), jobs = new List<Vehicle.Save>();
        /// Seconds until somebody comes next, how many have come, and whether their lookout on your island is taken (1).
        public float raidIn;
        public int raids, lookout;
        /// How many boats and aircraft you have built.
        public int boatsBuilt, flown;
        /// The twelve others, all places for a city as they are now, how long all of it has gone on, and the day the presents of today are counted for.
        public List<Civ.Save> civs = new List<Civ.Save>();
        public List<PretendWorld.Save> places = new List<PretendWorld.Save>();
        public float clock;
        public int today;
        /// How far you are with the golden line (see ModernGoals.cs), and whether you have looked at another island. The lesson it is at,
        /// and one (0: none). The opening: 1 to be seen, 2 at the design of your first vehicle, 0 over. The last few: 1 they have banded
        /// together, 2 it is over. (All 0 in games from before there was any of it.)
        public int step, lesson, opening, band;
        public bool looked;

        public void OnBeforeSerialize() { }
        /// (Who was brought the two bells has the rockets that came instead.)
        public void OnAfterDeserialize()
        {
            int i = parts == null ? -1 : parts.IndexOf(Design.Bells);
            if (i < 0) return;
            if (parts.Contains(Design.InsteadOfBells)) parts.RemoveAt(i); else parts[i] = Design.InsteadOfBells;
        }

        public static ModernSave Of(SaveData d) => new ModernSave { version = Now, game = Guid.NewGuid().GetHashCode() | 1, shells = Start + Worth * Mathf.Clamp(d.war != null ? d.war.shells : 0, 0, Purse) };

        /// A game from when everything cost less, and the books began with finished designs: its shells are worth as much as they were, and
        /// the finished designs that nobody has changed make way for plain ones. What you made yourself stays, and so does what stands.
        public void Renew(Color colour)
        {
            if (version >= Now) return;
            version = Now;
            shells *= CityMoney.Dearer;
            for (int k = 0; k < 3; k++)
            {
                var old = new HashSet<string>();
                foreach (var d in Design.StartersOf(k, colour)) old.Add(JsonUtility.ToJson(d));
                Book(k).RemoveAll(d => old.Contains(JsonUtility.ToJson(d)));
            }
            foreach (var h in houses)
            {
                string old = JsonUtility.ToJson(HouseDesign.Starter((CityKind)h.kind, colour));
                for (int i = 0; i < h.pages.Count; i++) if (h.chosen != i + 1 && JsonUtility.ToJson(h.pages[i]) == old) h.pages[i] = HouseDesign.Plain((CityKind)h.kind, colour);
            }
        }
    }
}

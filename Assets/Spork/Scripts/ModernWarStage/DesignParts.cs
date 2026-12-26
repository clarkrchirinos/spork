using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Where on a vehicle a part belongs.
    public enum PartSlot { Body, Moves, Armour, Weapon, Engine, Charm }
    /// What a weapon does. The last two break nothing: whoever hears or gets enough of them goes home in peace.
    public enum Arm { None, Thrower, Rattler, Ram, Net, Smoke, Horn, Gifts }

    /// One part a land vehicle can have: what it is called, and what it makes better and worse.
    public class DesignPartDef
    {
        public string id, name, about;
        public PartSlot slot;
        /// Is it there from the start? (The others are won.)
        public bool start;
        /// Metres a second, how much it can take, metres of reach, how well it climbs (0..1), and shells.
        public float speed, strength, reach, climb, price;
        /// Weapons: what each shot breaks (or how much it moves a heart), and how many seconds there are between two.
        public Arm arm;
        public float hit, every;
    }

    /// All the parts of land vehicles. The four bodies come first, in the order of Design.body.
    public static class DesignParts
    {
        /// For the checks: everything is there.
        public static bool AllOpen;

        public static readonly (PartSlot slot, string name)[] Slots =
        {
            (PartSlot.Body, "Body"), (PartSlot.Moves, "Wheels"), (PartSlot.Weapon, "Weapon"), (PartSlot.Armour, "Armor"), (PartSlot.Engine, "Engine"), (PartSlot.Charm, "Charms")
        };

        static DesignPartDef D(string id, PartSlot slot, string name, bool start, float speed, float strength, float reach, float climb, float price, string about, Arm arm = Arm.None, float hit = 0f, float every = 1f)
            => new DesignPartDef { id = id, slot = slot, name = name, start = start, speed = speed, strength = strength, reach = reach, climb = climb, price = price, about = about, arm = arm, hit = hit, every = every };

        public static readonly DesignPartDef[] All =
        {
            D("nut", PartSlot.Body, "Nutshell", true, 7.6f, 90f, 0f, 0.4f, 20f, "Round and light, like the shell of a nut. Good at everything, best at nothing."),
            D("wagon", PartSlot.Body, "Wagon", true, 6.2f, 135f, 0f, 0.28f, 26f, "A long box of planks. It takes a lot, but it is slow."),
            D("wedge", PartSlot.Body, "Wedge", false, 9.4f, 62f, 0f, 0.34f, 22f, "Low and sharp. The quickest one, but it breaks easily."),
            D("barrel", PartSlot.Body, "Barrel", false, 6.8f, 110f, 0f, 0.52f, 30f, "A big barrel on its side. It climbs well and costs more."),

            D("wheels", PartSlot.Moves, "Quick wheels", true, 1.6f, 0f, 0f, -0.06f, 6f, "Six small wheels. Quick on streets, poor on hills."),
            D("bigwheels", PartSlot.Moves, "Big wheels", true, 0.4f, 8f, 0f, 0.12f, 8f, "Four big wheels that roll over stones."),
            D("tracks", PartSlot.Moves, "Tracks", false, -1.1f, 30f, 0f, 0.28f, 14f, "Wooden links on a chain. Slow and sturdy, and good on hills."),
            D("legs", PartSlot.Moves, "Legs", false, -1.9f, -4f, 0f, 0.55f, 13f, "Six legs that walk by themselves. They get up almost anything."),

            D("thrower", PartSlot.Weapon, "Thrower", true, -0.5f, 0f, 27f, 0f, 14f, "Throws a heavy stone far. Slow, but good against towers.", Arm.Thrower, 24f, 3.1f),
            D("rattler", PartSlot.Weapon, "Rattler", true, -0.2f, 0f, 14f, 0f, 12f, "Many small shots, one after the other. Only good from close by, and poor against towers.", Arm.Rattler, 2.5f, 0.24f),
            D("ram", PartSlot.Weapon, "Ram", true, 0.2f, 22f, 2.6f, -0.05f, 8f, "A log with an iron head. It hits hardest, but it has to get there first.", Arm.Ram, 30f, 1.7f),
            D("net", PartSlot.Weapon, "Net thrower", false, -0.2f, 0f, 18f, 0f, 12f, "Whoever is caught in the net is slow for a while.", Arm.Net, 9f, 3f),
            D("smoke", PartSlot.Weapon, "Smoke pot", false, 0f, 6f, 9f, 0f, 9f, "Hides everybody near it in smoke, so that most shots miss.", Arm.Smoke, 0f, 9f),
            D("horn", PartSlot.Weapon, "Loudhorn", true, -0.1f, 0f, 15f, 0f, 10f, "It breaks nothing. Whoever hears enough of it turns round and goes home.", Arm.Horn, 9f, 1.4f),
            D("gifts", PartSlot.Weapon, "Gift basket", false, 0.1f, 0f, 8f, 0f, 7f, "It breaks nothing. Who gets enough presents doesn't want to fight any more.", Arm.Gifts, 16f, 1.8f),

            D("planks", PartSlot.Armour, "Planks", true, -0.4f, 26f, 0f, 0f, 5f, "Thick boards at the sides."),
            D("scales", PartSlot.Armour, "Shell scales", true, -0.7f, 42f, 0f, -0.03f, 10f, "Rows of big shells. They are light for how much they hold."),
            D("iron", PartSlot.Armour, "Iron plates", false, -1.6f, 74f, 0f, -0.1f, 15f, "The strongest, and the heaviest."),
            D("quills", PartSlot.Armour, "Quills", false, -0.4f, 14f, 1.5f, 0f, 8f, "Long quills that keep others away. Whoever rams it hurts itself."),

            D("kettle", PartSlot.Engine, "Steam kettle", true, 1.7f, -6f, 0f, 0f, 9f, "Boils water and pushes hard. It doesn't like to be hit."),
            D("tread", PartSlot.Engine, "Treadwheel", true, 0.8f, 4f, 0f, -0.05f, 4f, "The crew runs in a wheel. Cheap, but it gets tired on hills."),
            D("sail", PartSlot.Engine, "Sail", false, 2.4f, -10f, 0f, -0.14f, 6f, "The wind does the work. Quick on level ground."),
            D("spring", PartSlot.Engine, "Big spring", false, 1.1f, -4f, 0f, 0.18f, 10f, "Wound up in the yard. It pushes it up hills."),

            D("pennant", PartSlot.Charm, "Pennant", true, 0.3f, -3f, 0f, 0f, 2f, "Everybody drives a little faster under a flag."),
            D("horns", PartSlot.Charm, "Horns", true, -0.1f, 8f, 0f, 0f, 3f, "They look fierce, and they are hard."),
            D("eyes", PartSlot.Charm, "Big eyes", true, 0f, -2f, 1.6f, 0f, 3f, "It sees further with them. So the painter says."),
            D("lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 1f, 0.02f, 2f, "Shines in the night."),
            D("shell", PartSlot.Charm, "Lucky shell", true, 0f, 5f, 0f, -0.01f, 2f, "Found on the beach. It has always helped."),
        };

        static readonly Dictionary<string, DesignPartDef> byId = Make();
        static Dictionary<string, DesignPartDef> Make() { var d = new Dictionary<string, DesignPartDef>(); foreach (var p in All) d[p.id] = p; return d; }
        public static DesignPartDef Of(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;
        /// The bodies, in order.
        public static readonly DesignPartDef[] Bodies = Array.FindAll(All, d => d.slot == PartSlot.Body);
        /// Those that are won, one after the other.
        public static readonly string[] Won = { "tracks", "net", "wedge", "iron", "sail", "gifts", "legs", "barrel", "smoke", "spring", "quills" };
        /// Can it be slid forward and back? Can it be turned round the body? Is there room for several?
        public static bool Slides(PartSlot s) => s == PartSlot.Weapon || s == PartSlot.Engine || s == PartSlot.Charm;
        public static bool Turns(PartSlot s) => s == PartSlot.Charm;
        public const int MostCharms = 4;
    }
}

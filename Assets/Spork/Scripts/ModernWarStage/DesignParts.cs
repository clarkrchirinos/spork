using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Where on a vehicle a part belongs.
    public enum PartSlot { Body, Moves, Armour, Weapon, Engine, Charm, Deck }
    /// What a weapon does. The last two break nothing: whoever hears or gets enough of them goes home in peace.
    public enum Arm { None, Thrower, Rattler, Ram, Net, Smoke, Horn, Gifts }

    /// One part a vehicle or a boat can have: what it is called, and what it makes better and worse.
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
        /// Boats: how many land vehicles have room on it; and which part of land vehicles it is like. (Who has won that one has this one, too.)
        public int carries;
        public string like;
        public string Model => like ?? id;
    }

    /// All the parts, of land vehicles (All) and of boats (Boats). The four bodies come first in both, in the order of Design.body.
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

        static DesignPartDef B(string id, PartSlot slot, string name, bool start, float speed, float strength, float reach, float price, string about, Arm arm = Arm.None, float hit = 0f, float every = 1f, string like = null, int carries = 0)
        {
            var d = D(id, slot, name, start, speed, strength, reach, 0f, price, about, arm, hit, every);
            (d.like, d.carries) = (like, carries);
            return d;
        }

        public static readonly DesignPartDef[] Boats =
        {
            B("tub", PartSlot.Body, "Tub", true, 8.4f, 250f, 0f, 40f, "Broad and round, like a big bowl. Slow, but it takes a lot."),
            B("cutter", PartSlot.Body, "Cutter", true, 10.6f, 165f, 0f, 36f, "Narrow and sharp. It cuts through the waves."),
            B("longboat", PartSlot.Body, "Longboat", false, 12.2f, 130f, 0f, 38f, "Long and light, with both ends high out of the water. The quickest one."),
            B("barge", PartSlot.Body, "Barge", false, 7.2f, 310f, 0f, 44f, "A floating box. Nothing sinks it soon, but it is in no hurry."),

            B("oars", PartSlot.Moves, "Oars", true, 0.3f, 0f, 0f, 5f, "The crew rows. Cheap, and it always works."),
            B("sails", PartSlot.Moves, "Sails", true, 2.8f, -25f, 0f, 11f, "The wind does the work. Quick, but easily torn."),
            B("paddles", PartSlot.Moves, "Paddle wheels", true, 1.5f, 25f, 0f, 16f, "Two big wheels, and a kettle that turns them. Sturdy, and it costs more."),
            B("screws", PartSlot.Moves, "Screws", false, 3.6f, 0f, 0f, 23f, "Two brass screws at the back push it hard. They cost the most."),

            B("ferry", PartSlot.Deck, "Ferry deck", true, -1.5f, -15f, 0f, 16f, "Room for three land vehicles. It fetches them by itself and brings them where you send them.", carries: 3),
            B("cart", PartSlot.Deck, "Small deck", true, -0.5f, -5f, 0f, 7f, "Room for one land vehicle.", carries: 1),
            B("cabin", PartSlot.Deck, "Cabin", true, -0.7f, 55f, 0f, 12f, "Dry beds for the crew, and thick walls."),
            B("nest", PartSlot.Deck, "Crow's nest", false, -0.2f, -10f, 6f, 9f, "From up there one sees far, and shoots further."),

            B("boat-thrower", PartSlot.Weapon, "Long thrower", true, -0.7f, 0f, 38f, 20f, "Throws heavy stones very far. Good against towers near the shore.", Arm.Thrower, 32f, 3.2f, "thrower"),
            B("boat-rattler", PartSlot.Weapon, "Rattler", true, -0.3f, 0f, 21f, 16f, "Many small shots. Good against other boats, poor against towers.", Arm.Rattler, 3.4f, 0.24f, "rattler"),
            B("boat-ram", PartSlot.Weapon, "Ram", true, 0.3f, 40f, 4.5f, 12f, "An iron nose. It hits other boats hardest, and can do nothing against the land.", Arm.Ram, 62f, 2.1f, "ram"),
            B("boat-net", PartSlot.Weapon, "Net thrower", false, -0.3f, 0f, 25f, 15f, "Whoever is caught in the net is slow for a while.", Arm.Net, 13f, 3f, "net"),
            B("boat-horn", PartSlot.Weapon, "Loudhorn", true, -0.2f, 0f, 24f, 14f, "It breaks nothing. Whoever hears enough of it turns round and goes home.", Arm.Horn, 13f, 1.4f, "horn"),
            B("boat-gifts", PartSlot.Weapon, "Gift basket", false, 0f, 0f, 14f, 10f, "It breaks nothing. Who gets enough presents doesn't want to fight any more.", Arm.Gifts, 22f, 1.8f, "gifts"),

            B("boat-planks", PartSlot.Armour, "Planks", true, -0.5f, 50f, 0f, 9f, "Thick boards at the sides.", like: "planks"),
            B("boat-scales", PartSlot.Armour, "Shell scales", true, -0.9f, 80f, 0f, 16f, "Rows of big shells. They are light for how much they hold.", like: "scales"),
            B("boat-iron", PartSlot.Armour, "Iron plates", false, -2f, 140f, 0f, 24f, "The strongest, and the heaviest.", like: "iron"),
            B("boat-quills", PartSlot.Armour, "Quills", false, -0.5f, 28f, 2f, 13f, "Long quills that keep others away. Whoever rams it hurts itself.", like: "quills"),

            B("boat-pennant", PartSlot.Charm, "Pennant", true, 0.35f, -5f, 0f, 3f, "Everybody sails a little faster under a flag.", like: "pennant"),
            B("boat-horns", PartSlot.Charm, "Horns", true, -0.1f, 15f, 0f, 4f, "They look fierce, and they are hard.", like: "horns"),
            B("boat-eyes", PartSlot.Charm, "Big eyes", true, 0f, -4f, 2f, 4f, "So that it finds the way.", like: "eyes"),
            B("boat-lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 1.3f, 3f, "Shines in the night.", like: "lantern"),
            B("boat-shell", PartSlot.Charm, "Lucky shell", true, -0.05f, 10f, 0f, 3f, "Back on the sea at last. It has always helped.", like: "shell"),
        };

        static readonly Dictionary<string, DesignPartDef> byId = Make();
        static Dictionary<string, DesignPartDef> Make() { var d = new Dictionary<string, DesignPartDef>(); foreach (var p in All) d[p.id] = p; foreach (var p in Boats) d[p.id] = p; return d; }
        public static DesignPartDef Of(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;
        /// The bodies, in order.
        public static readonly DesignPartDef[] Bodies = Array.FindAll(All, d => d.slot == PartSlot.Body);
        public static readonly DesignPartDef[] Hulls = Array.FindAll(Boats, d => d.slot == PartSlot.Body);
        /// The same for each kind of design: 0 land vehicles, 1 boats.
        public static DesignPartDef[] AllOf(int kind) => kind == 1 ? Boats : All;
        public static DesignPartDef[] BodiesOf(int kind) => kind == 1 ? Hulls : Bodies;
        static readonly (PartSlot slot, string name)[] BoatSlots =
        {
            (PartSlot.Body, "Hull"), (PartSlot.Moves, "Moved by"), (PartSlot.Deck, "Middle"), (PartSlot.Weapon, "Weapon"), (PartSlot.Armour, "Armor"), (PartSlot.Charm, "Charms")
        };
        public static (PartSlot slot, string name)[] SlotsOf(int kind) => kind == 1 ? BoatSlots : Slots;
        /// What has to be won to have it: itself, or the part of land vehicles it is like.
        public static string WonBy(DesignPartDef d) => d.like ?? d.id;
        /// Those that are won, one after the other.
        public static readonly string[] Won = { "tracks", "net", "wedge", "longboat", "iron", "sail", "gifts", "screws", "legs", "barrel", "nest", "smoke", "spring", "barge", "quills" };
        /// Can it be slid forward and back? Can it be turned round the body? Is there room for several?
        public static bool Slides(PartSlot s) => s == PartSlot.Weapon || s == PartSlot.Engine || s == PartSlot.Charm;
        public static bool Turns(PartSlot s) => s == PartSlot.Charm;
        public const int MostCharms = 4;
    }
}

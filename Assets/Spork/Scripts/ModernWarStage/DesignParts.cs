using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Where on a vehicle a part belongs.
    public enum PartSlot { Body, Moves, Armour, Weapon, Engine, Charm, Deck, Wings, Tail }
    /// What a weapon does. The last two break nothing: whoever hears or gets enough of them goes home in peace.
    public enum Arm { None, Thrower, Rattler, Ram, Net, Smoke, Horn, Gifts }

    /// One part a vehicle or a boat can have: what it is called, and what it makes better and worse.
    public class DesignPartDef
    {
        public string id, name, about;
        public PartSlot slot;
        /// Is it there from the start? (The others are won.)
        public bool start;
        /// Metres a second, how much it can take, metres of reach, how well it climbs (0..1), and how much there is to build.
        public float speed, strength, reach, climb, work;
        /// Weapons: what each shot breaks (or how much it moves a heart), and how many seconds there are between two.
        public Arm arm;
        public float hit, every;
        /// Aircraft: is it held up by a balloon? (Then it needs no wings.)
        public bool balloon;
        /// Boats: how many land vehicles have room on it; and which part of land vehicles it is like. (Who has won that one has this one, too.)
        public int carries;
        public string like;
        public string Model => like ?? id;
    }

    /// All the parts, of land vehicles (All), of boats (Boats), of aircraft (Planes) and of the great ship (Ships). The four bodies come first in each, in the order of Design.body.
    public static class DesignParts
    {
        /// For the checks: everything is there.
        public static bool AllOpen;

        public static readonly (PartSlot slot, string name)[] Slots =
        {
            (PartSlot.Body, "Body"), (PartSlot.Moves, "Wheels"), (PartSlot.Weapon, "Weapon"), (PartSlot.Armour, "Armor"), (PartSlot.Engine, "Engine"), (PartSlot.Charm, "Charms")
        };

        static DesignPartDef D(string id, PartSlot slot, string name, bool start, float speed, float strength, float reach, float climb, float work, string about, Arm arm = Arm.None, float hit = 0f, float every = 1f)
            => new DesignPartDef { id = id, slot = slot, name = name, start = start, speed = speed, strength = strength, reach = reach, climb = climb, work = work, about = about, arm = arm, hit = hit, every = every };

        public static readonly DesignPartDef[] All =
        {
            D("nut", PartSlot.Body, "Nutshell", true, 7.6f, 90f, 0f, 0.4f, 20f, "Round and light, like the shell of a nut. Good at everything, best at nothing."),
            D("wagon", PartSlot.Body, "Wagon", true, 6.2f, 135f, 0f, 0.28f, 26f, "A long box of planks. It takes a lot, but it is slow."),
            D("wedge", PartSlot.Body, "Wedge", false, 9.4f, 62f, 0f, 0.34f, 22f, "Low and sharp. The quickest one, but it breaks easily."),
            D("barrel", PartSlot.Body, "Barrel", false, 6.8f, 110f, 0f, 0.52f, 30f, "A big barrel on its side. It climbs well, and takes longer to build."),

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
            D("tread", PartSlot.Engine, "Treadwheel", true, 0.8f, 4f, 0f, -0.05f, 4f, "The crew runs in a wheel. Quickly built, but it gets tired on hills."),
            D("sail", PartSlot.Engine, "Sail", false, 2.4f, -10f, 0f, -0.14f, 6f, "The wind does the work. Quick on level ground."),
            D("spring", PartSlot.Engine, "Big spring", false, 1.1f, -4f, 0f, 0.18f, 10f, "Wound up in the yard. It pushes it up hills."),

            D("pennant", PartSlot.Charm, "Pennant", true, 0.3f, -3f, 0f, 0f, 2f, "Everybody drives a little faster under a flag."),
            D("horns", PartSlot.Charm, "Horns", true, -0.1f, 8f, 0f, 0f, 3f, "They look fierce, and they are hard."),
            D("eyes", PartSlot.Charm, "Big eyes", true, 0f, -2f, 1.6f, 0f, 3f, "It sees further with them. So the painter says."),
            D("lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 1f, 0.02f, 2f, "Shines in the night."),
            D("shell", PartSlot.Charm, "Lucky shell", true, 0f, 5f, 0f, -0.01f, 2f, "Found on the beach. It has always helped."),
        };

        static DesignPartDef B(string id, PartSlot slot, string name, bool start, float speed, float strength, float reach, float work, string about, Arm arm = Arm.None, float hit = 0f, float every = 1f, string like = null, int carries = 0)
        {
            var d = D(id, slot, name, start, speed, strength, reach, 0f, work, about, arm, hit, every);
            (d.like, d.carries) = (like, carries);
            return d;
        }

        public static readonly DesignPartDef[] Boats =
        {
            B("tub", PartSlot.Body, "Tub", true, 8.4f, 250f, 0f, 40f, "Broad and round, like a big bowl. Slow, but it takes a lot."),
            B("cutter", PartSlot.Body, "Cutter", true, 10.6f, 165f, 0f, 36f, "Narrow and sharp. It cuts through the waves."),
            B("longboat", PartSlot.Body, "Longboat", false, 12.2f, 130f, 0f, 38f, "Long and light, with both ends high out of the water. The quickest one."),
            B("barge", PartSlot.Body, "Barge", false, 7.2f, 310f, 0f, 44f, "A floating box. Nothing sinks it soon, but it is in no hurry."),

            B("oars", PartSlot.Moves, "Oars", true, 0.3f, 0f, 0f, 5f, "The crew rows. Quickly built, and it always works."),
            B("sails", PartSlot.Moves, "Sails", true, 2.8f, -25f, 0f, 11f, "The wind does the work. Quick, but easily torn."),
            B("paddles", PartSlot.Moves, "Paddle wheels", true, 1.5f, 25f, 0f, 16f, "Two big wheels, and a kettle that turns them. Sturdy, and it takes longer to build."),
            B("screws", PartSlot.Moves, "Screws", false, 3.6f, 0f, 0f, 23f, "Two brass screws at the back push it hard. They take the longest to build."),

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

        /// (turn: how quickly it goes round a bend, 0..1.)
        static DesignPartDef F(string id, PartSlot slot, string name, bool start, float speed, float strength, float reach, float turn, float work, string about, Arm arm = Arm.None, float hit = 0f, float every = 1f, string like = null, bool balloon = false)
        {
            var d = D(id, slot, name, start, speed, strength, reach, turn, work, about, arm, hit, every);
            (d.like, d.balloon) = (like, balloon);
            return d;
        }

        public static readonly DesignPartDef[] Planes =
        {
            F("bumble", PartSlot.Body, "Bumbler", true, 14.5f, 92f, 0f, 0.42f, 34f, "Plump, with bands like a bee. It does everything well enough. It needs wings."),
            F("whale", PartSlot.Body, "Sky whale", true, 9.6f, 172f, 0f, 0.22f, 42f, "A small ship under a long balloon. Slow, but it takes a lot, and it can hang still in the air.", balloon: true),
            F("dart", PartSlot.Body, "Dart", false, 18.6f, 60f, 0f, 0.5f, 38f, "Thin and pointed. The quickest one, but it breaks easily. It needs wings."),
            F("puff", PartSlot.Body, "Fire balloon", false, 8f, 128f, 0f, 0.4f, 25f, "A basket under a round balloon with a fire in it. The quickest to build, and in no hurry at all.", balloon: true),

            F("broadwings", PartSlot.Wings, "Broad wings", true, 1f, 14f, 0f, 0.02f, 9f, "One big wing on each side. A good beginning."),
            F("twowings", PartSlot.Wings, "Double wings", true, -1f, 30f, 0f, 0.16f, 13f, "Two on each side, with sticks between them. Sturdy, and good in a bend, but slower."),
            F("finlets", PartSlot.Wings, "Swept fins", true, 2.8f, -6f, 0f, -0.08f, 7f, "Short and sharp. Quick, but they don't like bends."),
            F("feathers", PartSlot.Wings, "Feather wings", false, 0.2f, 4f, 0f, 0.3f, 14f, "They beat like those of a bird, and turn like one."),

            F("puller", PartSlot.Moves, "Nose propeller", true, 1.6f, 0f, 0f, 0.02f, 7f, "One big propeller in front."),
            F("pushers", PartSlot.Moves, "Two pushers", true, 3.4f, -4f, 0f, -0.05f, 14f, "One on each side, at the back. They push hard."),
            F("twirlers", PartSlot.Moves, "Four twirlers", false, 1.2f, 10f, 0f, 0.18f, 16f, "Four little ones in a row. They pull it round any corner."),

            F("fishtail", PartSlot.Tail, "Fish tail", true, 0.5f, 0f, 0f, 0.08f, 4f, "It has always worked in the water."),
            F("kitetail", PartSlot.Tail, "Kite tail", true, -0.4f, 12f, 0f, 0.05f, 5f, "Two boxes of cloth and a string with bows. It holds a lot."),
            F("peacock", PartSlot.Tail, "Peacock tail", false, -0.5f, 2f, 0f, 0.24f, 10f, "Nine long feathers. It turns on the spot, and everybody looks."),

            F("air-thrower", PartSlot.Weapon, "Stone dropper", true, -0.9f, 0f, 17f, 0f, 17f, "Throws heavy stones down. Good against towers and slow vehicles, poor against other aircraft.", Arm.Thrower, 23f, 2.9f, "thrower"),
            F("air-rattler", PartSlot.Weapon, "Rattler", true, -0.3f, 0f, 15f, 0f, 15f, "Many small shots. The best against other aircraft, poor against towers.", Arm.Rattler, 2.5f, 0.24f, "rattler"),
            F("air-net", PartSlot.Weapon, "Net thrower", false, -0.3f, 0f, 15f, 0f, 13f, "Whoever is caught in the net is slow for a while.", Arm.Net, 9f, 3f, "net"),
            F("air-smoke", PartSlot.Weapon, "Smoke pot", false, 0f, 6f, 10f, 0f, 9f, "Hides everybody under it in smoke, so that most shots miss.", Arm.Smoke, 0f, 9f, "smoke"),
            F("air-horn", PartSlot.Weapon, "Loudhorn", true, -0.2f, 0f, 17f, 0f, 12f, "Music from above. It breaks nothing. Whoever hears enough of it turns round and goes home.", Arm.Horn, 9f, 1.4f, "horn"),
            F("air-gifts", PartSlot.Weapon, "Gift basket", false, 0.1f, 0f, 11f, 0f, 8f, "Presents fall out of the sky. Who gets enough of them doesn't want to fight any more.", Arm.Gifts, 16f, 1.8f, "gifts"),

            F("air-pennant", PartSlot.Charm, "Pennant", true, 0.5f, -3f, 0f, 0f, 2f, "Everybody flies a little faster with a flag.", like: "pennant"),
            F("air-horns", PartSlot.Charm, "Horns", true, -0.1f, 8f, 0f, 0f, 3f, "They look fierce, and they are hard.", like: "horns"),
            F("air-eyes", PartSlot.Charm, "Big eyes", true, 0f, -2f, 1.4f, 0f, 3f, "From up here it sees everything.", like: "eyes"),
            F("air-lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 0.8f, 0.02f, 2f, "A star that moves.", like: "lantern"),
            F("air-shell", PartSlot.Charm, "Lucky shell", true, -0.05f, 5f, 0f, 0f, 2f, "It has come a long way from the beach.", like: "shell"),
        };

        /// (far: how far it gets, 0..10; turn: how well it steers, 0..1; room: for how many.)
        static DesignPartDef G(string id, PartSlot slot, string name, bool start, float speed, float strength, float far, float turn, int room, string about, string like = null)
        {
            var d = D(id, slot, name, start, speed, strength, far, turn, 0f, about);
            (d.like, d.carries) = (like, room);
            return d;
        }

        /// The great ship. What isn't there from the start is brought by the peoples of the other cities (see Shipyard).
        public static readonly DesignPartDef[] Ships =
        {
            G("ship-ark", PartSlot.Body, "Ark", true, 3.4f, 55f, 3f, 0.16f, 6, "A great wooden ship with a round belly. Sturdy, with room for many."),
            G("ship-pod", PartSlot.Body, "Seedpod", false, 5.4f, 34f, 4f, 0.3f, 4, "Smooth and pointed at both ends. The quickest one, but rather thin."),
            G("ship-conch", PartSlot.Body, "Conch", false, 3f, 74f, 3f, 0.24f, 4, "A huge shell. Nothing breaks it, and inside you hear the sea."),
            G("ship-glass", PartSlot.Body, "Glasshouse", false, 2.8f, 26f, 6f, 0.12f, 7, "A garden flies along, so there is always something to eat. It gets the furthest, but it is fragile."),

            G("ship-fans", PartSlot.Wings, "Fan sails", true, 1.2f, 0f, 1f, 0.2f, 0, "Two big fans that open at the sides. Good for everything."),
            G("ship-leaves", PartSlot.Wings, "Leaf sails", false, 2.6f, -4f, 1.4f, 0.04f, 0, "Three tall leaves. They catch the most light, and are the quickest."),
            G("ship-ring", PartSlot.Wings, "Ring sail", false, 0.4f, 14f, 1f, 0.34f, 0, "A ring all round the ship. It turns on the spot."),
            G("ship-moons", PartSlot.Wings, "Moon sails", false, 0.8f, -2f, 3f, 0.1f, 0, "Two moons of thin cloth. They pull it a very long way."),

            G("ship-kettles", PartSlot.Moves, "Four kettles", true, 1.6f, 6f, 0.4f, 0.1f, 0, "Four big kettles that boil all at once. They have never let anybody down."),
            G("ship-bells", PartSlot.Moves, "Two bells", false, 3.4f, 2f, -1f, -0.04f, 0, "They roar like nothing else. Very quick, but soon hungry."),
            G("ship-pipes", PartSlot.Moves, "Organ pipes", false, 1.8f, -2f, 2f, 0.06f, 0, "They hum while they push, and use little."),
            G("ship-wheels", PartSlot.Moves, "Fire wheels", false, 1f, 8f, 0.6f, 0.28f, 0, "Four turning wheels of fire. They push to every side."),

            G("ship-lookout", PartSlot.Deck, "Lookout", true, 0.3f, 2f, 0.8f, 0.12f, 1, "A wooden tower with a roof. From up there you steer it."),
            G("ship-dome", PartSlot.Deck, "Star dome", false, 0.4f, -4f, 2.2f, 0.06f, 1, "A round roof with a long glass. It finds the way to far places."),
            G("ship-light", PartSlot.Deck, "Lighthouse", false, 0.2f, 12f, 1.2f, 0.18f, 0, "It lights the way itself. Strong, and easy to steer from."),
            G("ship-tree", PartSlot.Deck, "Tree house", false, -0.3f, 4f, 0.8f, 0.04f, 3, "A whole tree with a house in it, and beds for three more."),

            G("ship-pennant", PartSlot.Charm, "Pennant", true, 0.3f, -2f, 0f, 0f, 0, "Everybody flies a little faster under a flag.", "pennant"),
            G("ship-horns", PartSlot.Charm, "Horns", true, -0.1f, 5f, 0f, 0f, 0, "Nobody up there has seen anything like them.", "horns"),
            G("ship-eyes", PartSlot.Charm, "Big eyes", true, 0f, -1f, 0.4f, 0f, 0, "So that it sees where it is going.", "eyes"),
            G("ship-lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 0.2f, 0.03f, 0, "One more star.", "lantern"),
            G("ship-shell", PartSlot.Charm, "Lucky shell", true, -0.05f, 4f, 0.1f, 0f, 0, "A piece of the beach comes along.", "shell"),
        };
        /// What the twelve peoples bring, one after the other.
        public static readonly string[] Brought = { "ship-leaves", "ship-bells", "ship-dome", "ship-pod", "ship-ring", "ship-pipes", "ship-light", "ship-conch", "ship-moons", "ship-wheels", "ship-tree", "ship-glass" };

        static readonly Dictionary<string, DesignPartDef> byId = Make();
        static Dictionary<string, DesignPartDef> Make() { var d = new Dictionary<string, DesignPartDef>(); foreach (var all in new[] { All, Boats, Planes, Ships }) foreach (var p in all) d[p.id] = p; return d; }
        public static DesignPartDef Of(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;
        /// The bodies, in order.
        public static readonly DesignPartDef[] Bodies = Array.FindAll(All, d => d.slot == PartSlot.Body);
        public static readonly DesignPartDef[] Hulls = Array.FindAll(Boats, d => d.slot == PartSlot.Body);
        public static readonly DesignPartDef[] Crafts = Array.FindAll(Planes, d => d.slot == PartSlot.Body);
        public static readonly DesignPartDef[] Arks = Array.FindAll(Ships, d => d.slot == PartSlot.Body);
        /// The same for each kind of design: 0 land vehicles, 1 boats, 2 aircraft, 3 the great ship.
        public const int Kinds = 4;
        public static DesignPartDef[] AllOf(int kind) => kind == 1 ? Boats : kind == 2 ? Planes : kind == 3 ? Ships : All;
        public static DesignPartDef[] BodiesOf(int kind) => kind == 1 ? Hulls : kind == 2 ? Crafts : kind == 3 ? Arks : Bodies;
        static readonly (PartSlot slot, string name)[] ShipSlots =
        {
            (PartSlot.Body, "Hull"), (PartSlot.Wings, "Sails"), (PartSlot.Moves, "Engine"), (PartSlot.Deck, "Tower"), (PartSlot.Charm, "Charms")
        };
        static readonly (PartSlot slot, string name)[] BoatSlots =
        {
            (PartSlot.Moves, "Moved by"), (PartSlot.Deck, "Middle"), (PartSlot.Weapon, "Weapon"), (PartSlot.Armour, "Armor"), (PartSlot.Charm, "Charms")
        };
        static readonly (PartSlot slot, string name)[] PlaneSlots =
        {
            (PartSlot.Body, "Body"), (PartSlot.Wings, "Wings"), (PartSlot.Moves, "Propellers"), (PartSlot.Tail, "Tail"), (PartSlot.Weapon, "Weapon"), (PartSlot.Charm, "Charms")
        };
        // (Land vehicles and boats have one body each, so there is nothing to choose.)
        static readonly (PartSlot slot, string name)[] LandSlots = Array.FindAll(Slots, s => s.slot != PartSlot.Body);
        public static (PartSlot slot, string name)[] SlotsOf(int kind) => kind == 1 ? BoatSlots : kind == 2 ? PlaneSlots : kind == 3 ? ShipSlots : LandSlots;
        /// Can you put it on? The other bodies of land vehicles and boats are only for those of the other peoples (and for what you made with them before).
        public static bool Offered(DesignPartDef d) => d.slot != PartSlot.Body || Array.IndexOf(Bodies, d) <= 0 && Array.IndexOf(Hulls, d) <= 0;
        /// What has to be won to have it: itself, or the part of land vehicles it is like.
        public static string WonBy(DesignPartDef d) => d.like ?? d.id;
        /// Those that are won, one after the other.
        public static readonly string[] Won = { "tracks", "net", "feathers", "iron", "dart", "sail", "gifts", "twirlers", "screws", "legs", "peacock", "nest", "puff", "smoke", "spring", "quills" };
        /// Can it be slid forward and back? Can it be turned round the body? Is there room for several?
        public static bool Slides(PartSlot s) => s == PartSlot.Weapon || s == PartSlot.Engine || s == PartSlot.Charm;
        public static bool Turns(PartSlot s) => s == PartSlot.Charm;
        public const int MostCharms = 4;
    }
}

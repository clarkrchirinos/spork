using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Where on a vehicle a part belongs.
    public enum PartSlot { Body, Moves, Armour, Weapon, Engine, Charm, Deck, Wings, Tail, Window }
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
        /// A plain block, that fits on everything. (Hulls can be blocks, too.)
        public bool block;
        /// Boats: how many land vehicles have room on it; and which part of land vehicles it is like. (Who has won that one has this one, too.)
        public int carries;
        public string like;
        public string Model => like ?? id;
    }

    /// All the parts, of land vehicles (All), of boats (Boats), of aircraft (Planes) and of the great ship (Ships). The bodies come first in each, in the order of Design.body (so new ones go behind the last of them).
    public static class DesignParts
    {
        /// For the checks: everything is there.
        public static bool AllOpen;

        public static readonly (PartSlot slot, string name)[] Slots =
        {
            (PartSlot.Body, "Body"), (PartSlot.Moves, "Wheels"), (PartSlot.Weapon, "Weapon"), (PartSlot.Armour, "Armor"), (PartSlot.Engine, "Engine"), (PartSlot.Window, "Windows"), (PartSlot.Charm, "Extras")
        };

        static DesignPartDef D(string id, PartSlot slot, string name, bool start, float speed, float strength, float reach, float climb, float work, string about, Arm arm = Arm.None, float hit = 0f, float every = 1f)
            => new DesignPartDef { id = id, slot = slot, name = name, start = start, speed = speed, strength = strength, reach = reach, climb = climb, work = work, about = about, arm = arm, hit = hit, every = every };

        static DesignPartDef W(string id, string name, string about) => D(id, PartSlot.Window, name, true, 0f, -1f, 0.1f, 0f, 0.5f, about);
        static DesignPartDef X(string id, string name, float speed, float strength, float reach, string about) => D(id, PartSlot.Charm, name, true, speed, strength, reach, 0f, 1f, about);
        /// What fits on everything: windows, and extras of plain shapes. (It makes hardly any difference to the numbers.)
        static readonly DesignPartDef[] Everywhere =
        {
            W("win-round", "Round window", "A ring of brass round it. At night there is light behind it."),
            W("win-square", "Square window", "Four panes and a wooden frame, like at home."),
            W("win-arch", "Arched window", "Tall, and round above."),
            W("win-long", "Long window", "It bends round the hull, whatever its shape."),
            W("win-star", "Star window", "Five points. In the evening it throws a star on the ground."),
            W("win-shutters", "Shutters", "Two boards to close it with when it rains."),
            W("win-bubble", "Bubble window", "A ball of glass that bulges out. Whoever sits in it sees to every side."),
            W("win-shield", "Windshield", "Bent glass that keeps the wind off whoever sits behind it."),

            X("x-fin", "Fin", 0.15f, -2f, 0f, "It cuts the air, or the water."),
            X("x-spike", "Spike", -0.05f, 4f, 0f, "A sharp cone. Nobody likes to bump into it."),
            X("x-dome", "Knob", -0.08f, 5f, 0f, "Half a ball of thick wood."),
            X("x-pipe", "Bent pipe", 0.12f, -1f, 0f, "Out of the hull and back along it. The steam has to go somewhere."),
            X("x-aerial", "Antenna", -0.05f, 0f, 0.2f, "Three crossbars and a lamp. It hears what is far away."),
            X("x-hoop", "Hoop", -0.04f, 3f, 0f, "Striped. Good for holding on, or for a rope."),
            X("x-barrel", "Barrel", -0.12f, 6f, 0f, "Water, or fruit, or whatever is needed."),
            X("x-star", "Star", 0.08f, -1f, 0f, "One for every long way it has come."),
        };
        static DesignPartDef[] With(DesignPartDef[] own) { var all = new DesignPartDef[own.Length + Everywhere.Length]; own.CopyTo(all, 0); Everywhere.CopyTo(all, own.Length); return all; }

        public static readonly DesignPartDef[] All = With(new[]
        {
            D("nut", PartSlot.Body, "Nutshell", true, 7.6f, 90f, 0f, 0.4f, 20f, "Round and light, like the shell of a nut. Good at everything, best at nothing."),
            D("wagon", PartSlot.Body, "Wagon", true, 6.2f, 135f, 0f, 0.28f, 26f, "A long box of planks. It takes a lot, but it is slow."),
            D("wedge", PartSlot.Body, "Wedge", true, 9.4f, 62f, 0f, 0.34f, 22f, "Low and sharp. The quickest one, but it breaks easily."),
            D("barrel", PartSlot.Body, "Barrel", true, 6.8f, 110f, 0f, 0.52f, 30f, "A big barrel on its side. It climbs well, and takes longer to build."),
            D("dome", PartSlot.Body, "Dome", true, 5.2f, 168f, 0f, 0.34f, 33f, "Half a ball. Hardly anything gets through it, but it takes its time."),
            D("diamond", PartSlot.Body, "Diamond", true, 8.4f, 78f, 0f, 0.46f, 25f, "Wide in the middle and narrow at both ends. It is quick, and it gets up hills."),
            D("steps", PartSlot.Body, "Steps", true, 6.5f, 122f, 0f, 0.42f, 27f, "Three steps down to the front. From the top one everybody sees well."),
            D("balls", PartSlot.Body, "Three balls", true, 5.9f, 98f, 0f, 0.7f, 29f, "Three balls in a row. It is slow, but it gets over nearly every hill."),

            D("wheels", PartSlot.Moves, "Quick wheels", true, 1.6f, 0f, 0f, -0.06f, 6f, "Six small wheels. Quick on streets, poor on hills."),
            D("bigwheels", PartSlot.Moves, "Big wheels", true, 0.4f, 8f, 0f, 0.12f, 8f, "Four big wheels that roll over stones."),
            D("tracks", PartSlot.Moves, "Tracks", false, -1.1f, 30f, 0f, 0.28f, 14f, "Wooden links on a chain. Slow and sturdy, and good on hills."),
            D("legs", PartSlot.Moves, "Legs", false, -1.9f, -4f, 0f, 0.55f, 13f, "Six legs that walk by themselves. They get up almost anything."),
            D("ballwheels", PartSlot.Moves, "Ball wheels", true, 0.9f, 4f, 0f, 0.05f, 9f, "Four striped balls. They roll over anything small."),
            D("starwheels", PartSlot.Moves, "Star wheels", true, -0.3f, 3f, 0f, 0.26f, 11f, "Seven spokes, each with a foot of its own. They get a grip on hills."),
            D("hover", PartSlot.Moves, "Hover pads", true, 2.2f, -12f, 0f, 0.08f, 16f, "They float on blue light and touch nothing. Quick, but they don't like to be hit."),

            D("thrower", PartSlot.Weapon, "Thrower", true, -0.5f, 0f, 27f, 0f, 14f, "Throws a heavy stone far. Slow, but good against towers.", Arm.Thrower, 24f, 3.1f),
            D("rattler", PartSlot.Weapon, "Rattler", true, -0.2f, 0f, 14f, 0f, 12f, "Many small shots, one after the other. Only good from close by, and poor against towers.", Arm.Rattler, 2.5f, 0.24f),
            D("ram", PartSlot.Weapon, "Ram", true, 0.2f, 22f, 2.6f, -0.05f, 8f, "A log with an iron head. It hits hardest, but it has to get there first.", Arm.Ram, 30f, 1.7f),
            D("net", PartSlot.Weapon, "Net thrower", false, -0.2f, 0f, 18f, 0f, 12f, "Whoever is caught in the net is slow for a while.", Arm.Net, 9f, 3f),
            D("smoke", PartSlot.Weapon, "Smoke pot", false, 0f, 6f, 9f, 0f, 9f, "Hides everybody near it in smoke, so that most shots miss.", Arm.Smoke, 0f, 9f),
            D("horn", PartSlot.Weapon, "Loudhorn", true, -0.1f, 0f, 15f, 0f, 10f, "It breaks nothing. Whoever hears enough of it turns round and goes home.", Arm.Horn, 9f, 1.4f),
            D("gifts", PartSlot.Weapon, "Gift basket", false, 0.1f, 0f, 8f, 0f, 7f, "It breaks nothing. Who gets enough presents doesn't want to fight any more.", Arm.Gifts, 16f, 1.8f),
            D("slinger", PartSlot.Weapon, "Slinger", true, -0.7f, 0f, 32f, -0.02f, 16f, "A long arm with a spoon. It throws the furthest and the heaviest, and takes its time.", Arm.Thrower, 31f, 4.6f),
            D("doublerattler", PartSlot.Weapon, "Double rattler", true, -0.5f, 4f, 11f, 0f, 18f, "Two rattlers side by side. They break more, but they have to get very near.", Arm.Rattler, 3.1f, 0.24f),
            D("pipes", PartSlot.Weapon, "Music pipes", true, -0.2f, 2f, 12f, 0f, 13f, "Five pipes at once. It breaks nothing, and sends others home sooner than a horn, but from closer by.", Arm.Horn, 11f, 1.4f),

            D("planks", PartSlot.Armour, "Planks", true, -0.4f, 26f, 0f, 0f, 5f, "Thick boards at the sides."),
            D("scales", PartSlot.Armour, "Shell scales", true, -0.7f, 42f, 0f, -0.03f, 10f, "Rows of big shells. They are light for how much they hold."),
            D("iron", PartSlot.Armour, "Iron plates", false, -1.6f, 74f, 0f, -0.1f, 15f, "The strongest, and the heaviest."),
            D("quills", PartSlot.Armour, "Quills", false, -0.4f, 14f, 1.5f, 0f, 8f, "Long quills that keep others away. Whoever rams it hurts itself."),
            D("shields", PartSlot.Armour, "Round shields", true, -0.55f, 34f, 0f, 0f, 8f, "Six round shields along each side."),
            D("ropes", PartSlot.Armour, "Thick ropes", true, -0.25f, 18f, 0f, 0.02f, 4f, "They are soft, light, and quickly tied on."),

            D("kettle", PartSlot.Engine, "Steam kettle", true, 1.7f, -6f, 0f, 0f, 9f, "Boils water and pushes hard. It doesn't like to be hit."),
            D("tread", PartSlot.Engine, "Treadwheel", true, 0.8f, 4f, 0f, -0.05f, 4f, "The crew runs in a wheel. Quickly built, but it gets tired on hills."),
            D("sail", PartSlot.Engine, "Sail", false, 2.4f, -10f, 0f, -0.14f, 6f, "The wind does the work. Quick on level ground."),
            D("spring", PartSlot.Engine, "Big spring", false, 1.1f, -4f, 0f, 0.18f, 10f, "Wound up in the yard. It pushes it up hills."),
            D("thruster", PartSlot.Engine, "Thruster", true, 2.6f, -4f, 0f, -0.1f, 12f, "It spits fire behind it and pushes hard. Quick on level ground."),
            D("twinjet", PartSlot.Engine, "Two thrusters", true, 3.2f, -12f, 0f, -0.08f, 16f, "One on each side. Twice the fire."),
            D("turbine", PartSlot.Engine, "Turbine", true, 1.9f, 3f, 0f, -0.03f, 14f, "Blades in front, fire behind. Strong and sturdy."),
            D("rocket", PartSlot.Engine, "Big rocket", true, 3.9f, -18f, 0f, -0.2f, 15f, "The quickest there is, as long as it goes straight ahead."),
            D("fan", PartSlot.Engine, "Big fan", true, 1.3f, -2f, 0f, 0.05f, 6f, "It blows itself along. Light, and quickly built."),
            D("core", PartSlot.Engine, "Glow core", true, 0.9f, 7f, 0f, 0.13f, 16f, "A ball of blue light that hums. It never gets tired."),

            D("pennant", PartSlot.Charm, "Pennant", true, 0.3f, -3f, 0f, 0f, 2f, "Everybody drives a little faster under a flag."),
            D("horns", PartSlot.Charm, "Horns", true, -0.1f, 8f, 0f, 0f, 3f, "They look fierce, and they are hard."),
            D("lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 1f, 0.02f, 2f, "Shines in the night."),
            D("shell", PartSlot.Charm, "Lucky shell", true, 0f, 5f, 0f, -0.01f, 2f, "Found on the beach. It has always helped."),
        });

        static DesignPartDef B(string id, PartSlot slot, string name, bool start, float speed, float strength, float reach, float work, string about, Arm arm = Arm.None, float hit = 0f, float every = 1f, string like = null, int carries = 0)
        {
            var d = D(id, slot, name, start, speed, strength, reach, 0f, work, about, arm, hit, every);
            (d.like, d.carries) = (like, carries);
            return d;
        }

        public static readonly DesignPartDef[] Boats = With(new[]
        {
            B("tub", PartSlot.Body, "Tub", true, 8.4f, 250f, 0f, 40f, "Broad and round, like a big bowl. Slow, but it takes a lot."),
            B("cutter", PartSlot.Body, "Cutter", true, 10.6f, 165f, 0f, 36f, "Narrow and sharp. It cuts through the waves."),
            B("longboat", PartSlot.Body, "Longboat", true, 12.2f, 130f, 0f, 38f, "Long and light, with both ends high out of the water. The quickest one."),
            B("barge", PartSlot.Body, "Barge", true, 7.2f, 310f, 0f, 44f, "A floating box. Nothing sinks it soon, but it is in no hurry."),
            B("rhomb", PartSlot.Body, "Diamond", true, 9.5f, 205f, 0f, 45f, "Wide in the middle, with a point at both ends. Good at everything, and it takes long to build."),
            B("twin", PartSlot.Body, "Two hulls", true, 11.4f, 148f, 0f, 40f, "Two slim floats with a deck across. Quick, with a lot of room on top."),
            B("drop", PartSlot.Body, "Teardrop", true, 8.9f, 228f, 0f, 42f, "Round in front and pointed behind. It is not very quick, but it takes a lot."),
            B("raft", PartSlot.Body, "Log raft", true, 7.9f, 160f, 0f, 24f, "Logs, rope and four barrels. It is finished before anybody else has begun."),

            B("oars", PartSlot.Moves, "Oars", true, 0.3f, 0f, 0f, 5f, "The crew rows. Quickly built, and it always works."),
            B("sails", PartSlot.Moves, "Sails", true, 2.8f, -25f, 0f, 11f, "The wind does the work. Quick, but easily torn."),
            B("paddles", PartSlot.Moves, "Paddle wheels", true, 1.5f, 25f, 0f, 16f, "Two big wheels, and a kettle that turns them. Sturdy, and it takes longer to build."),
            B("screws", PartSlot.Moves, "Screws", false, 3.6f, 0f, 0f, 23f, "Two brass screws at the back push it hard. They take the longest to build."),
            B("boat-jets", PartSlot.Moves, "Two thrusters", true, 3.3f, -15f, 0f, 20f, "They stand at the back and spit fire over the water."),
            B("boat-rocket", PartSlot.Moves, "Big thruster", true, 4.3f, -40f, 0f, 22f, "One big one. The quickest there is, and it doesn't like to be hit."),
            B("boat-fan", PartSlot.Moves, "Big fan", true, 2f, -8f, 0f, 9f, "It blows the boat along. Nothing of it is in the water."),
            B("sternwheel", PartSlot.Moves, "Stern wheel", true, 1.1f, 14f, 0f, 12f, "One wide wheel behind. Slow and steady."),

            B("ferry", PartSlot.Deck, "Ferry deck", true, -1.5f, -15f, 0f, 16f, "Room for three land vehicles. It fetches them by itself and brings them where you send them.", carries: 3),
            B("cart", PartSlot.Deck, "Small deck", true, -0.5f, -5f, 0f, 7f, "Room for one land vehicle.", carries: 1),
            B("cabin", PartSlot.Deck, "Cabin", true, -0.7f, 55f, 0f, 12f, "Dry beds for the crew, and thick walls."),
            B("nest", PartSlot.Deck, "Crow's nest", false, -0.2f, -10f, 6f, 9f, "From up there one sees far, and shoots further."),
            B("roundhouse", PartSlot.Deck, "Round house", true, -0.5f, 38f, 0.8f, 11f, "A round house with a dome. Room for the crew, and a good place to look out from."),
            B("tent", PartSlot.Deck, "Striped tent", true, -0.15f, 12f, 0f, 4f, "Shade for everybody. It weighs nearly nothing."),

            B("boat-thrower", PartSlot.Weapon, "Long thrower", true, -0.7f, 0f, 38f, 20f, "Throws heavy stones very far. Good against towers near the shore.", Arm.Thrower, 32f, 3.2f, "thrower"),
            B("boat-rattler", PartSlot.Weapon, "Rattler", true, -0.3f, 0f, 21f, 16f, "Many small shots. Good against other boats, poor against towers.", Arm.Rattler, 3.4f, 0.24f, "rattler"),
            B("boat-ram", PartSlot.Weapon, "Ram", true, 0.3f, 40f, 4.5f, 12f, "An iron nose. It hits other boats hardest, and can do nothing against the land.", Arm.Ram, 62f, 2.1f, "ram"),
            B("boat-net", PartSlot.Weapon, "Net thrower", false, -0.3f, 0f, 25f, 15f, "Whoever is caught in the net is slow for a while.", Arm.Net, 13f, 3f, "net"),
            B("boat-horn", PartSlot.Weapon, "Loudhorn", true, -0.2f, 0f, 24f, 14f, "It breaks nothing. Whoever hears enough of it turns round and goes home.", Arm.Horn, 13f, 1.4f, "horn"),
            B("boat-gifts", PartSlot.Weapon, "Gift basket", false, 0f, 0f, 14f, 10f, "It breaks nothing. Who gets enough presents doesn't want to fight any more.", Arm.Gifts, 22f, 1.8f, "gifts"),
            B("boat-slinger", PartSlot.Weapon, "Slinger", true, -0.9f, 0f, 44f, 23f, "A long arm with a spoon. It throws the furthest and the heaviest, and takes its time.", Arm.Thrower, 41f, 4.7f, "slinger"),
            B("boat-doublerattler", PartSlot.Weapon, "Double rattler", true, -0.6f, 6f, 17f, 23f, "Two rattlers side by side. They break more, but they have to get very near.", Arm.Rattler, 4.2f, 0.24f, "doublerattler"),
            B("boat-pipes", PartSlot.Weapon, "Music pipes", true, -0.3f, 3f, 19f, 18f, "Five pipes at once. It breaks nothing, and sends others home sooner than a horn, but from closer by.", Arm.Horn, 16f, 1.4f, "pipes"),

            B("boat-planks", PartSlot.Armour, "Planks", true, -0.5f, 50f, 0f, 9f, "Thick boards at the sides.", like: "planks"),
            B("boat-scales", PartSlot.Armour, "Shell scales", true, -0.9f, 80f, 0f, 16f, "Rows of big shells. They are light for how much they hold.", like: "scales"),
            B("boat-iron", PartSlot.Armour, "Iron plates", false, -2f, 140f, 0f, 24f, "The strongest, and the heaviest.", like: "iron"),
            B("boat-quills", PartSlot.Armour, "Quills", false, -0.5f, 28f, 2f, 13f, "Long quills that keep others away. Whoever rams it hurts itself.", like: "quills"),
            B("boat-shields", PartSlot.Armour, "Round shields", true, -0.7f, 64f, 0f, 13f, "Six round shields along each side.", like: "shields"),
            B("boat-ropes", PartSlot.Armour, "Thick ropes", true, -0.3f, 34f, 0f, 6f, "They are soft, light, and quickly tied on.", like: "ropes"),

            B("boat-pennant", PartSlot.Charm, "Pennant", true, 0.35f, -5f, 0f, 3f, "Everybody sails a little faster under a flag.", like: "pennant"),
            B("boat-horns", PartSlot.Charm, "Horns", true, -0.1f, 15f, 0f, 4f, "They look fierce, and they are hard.", like: "horns"),
            B("boat-lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 1.3f, 3f, "Shines in the night.", like: "lantern"),
            B("boat-shell", PartSlot.Charm, "Lucky shell", true, -0.05f, 10f, 0f, 3f, "Back on the sea at last. It has always helped.", like: "shell"),
        });

        /// (turn: how quickly it goes round a bend, 0..1.)
        static DesignPartDef F(string id, PartSlot slot, string name, bool start, float speed, float strength, float reach, float turn, float work, string about, Arm arm = Arm.None, float hit = 0f, float every = 1f, string like = null, bool balloon = false)
        {
            var d = D(id, slot, name, start, speed, strength, reach, turn, work, about, arm, hit, every);
            (d.like, d.balloon) = (like, balloon);
            return d;
        }

        public static readonly DesignPartDef[] Planes = With(new[]
        {
            F("bumble", PartSlot.Body, "Bumbler", true, 14.5f, 92f, 0f, 0.42f, 34f, "Plump, with bands like a bee. It does everything well enough. It needs wings."),
            F("whale", PartSlot.Body, "Sky whale", true, 9.6f, 172f, 0f, 0.22f, 42f, "A small ship under a long balloon. Slow, but it takes a lot, and it can hang still in the air.", balloon: true),
            F("dart", PartSlot.Body, "Dart", false, 18.6f, 60f, 0f, 0.5f, 38f, "Thin and pointed. The quickest one, but it breaks easily. It needs wings."),
            F("puff", PartSlot.Body, "Fire balloon", false, 8f, 128f, 0f, 0.4f, 25f, "A basket under a round balloon with a fire in it. The quickest to build, and in no hurry at all.", balloon: true),
            F("globe", PartSlot.Body, "Ball", true, 16.2f, 70f, 0f, 0.56f, 37f, "Round on every side, and light. It turns quickly. It needs wings."),
            F("crate", PartSlot.Body, "Box", true, 12.2f, 128f, 0f, 0.34f, 39f, "Six flat sides. It takes a lot, and it flies better than it looks. It needs wings."),
            F("bunch", PartSlot.Body, "Bunch of balloons", true, 8.8f, 106f, 0f, 0.48f, 28f, "Eighteen small balloons and one knot. If one bursts, there are seventeen more.", balloon: true),
            F("delta", PartSlot.Body, "Triangle", true, 11.4f, 140f, 0f, 0.28f, 44f, "A small ship under a big flat triangle. The quickest one that needs no wings.", balloon: true),

            F("broadwings", PartSlot.Wings, "Broad wings", true, 1f, 14f, 0f, 0.02f, 9f, "One big wing on each side. A good beginning."),
            F("twowings", PartSlot.Wings, "Double wings", true, -1f, 30f, 0f, 0.16f, 13f, "Two on each side, with sticks between them. Sturdy, and good in a bend, but slower."),
            F("finlets", PartSlot.Wings, "Swept fins", true, 2.8f, -6f, 0f, -0.08f, 7f, "Short and sharp. Quick, but they don't like bends."),
            F("feathers", PartSlot.Wings, "Feather wings", false, 0.2f, 4f, 0f, 0.3f, 14f, "They beat like those of a bird, and turn like one."),
            F("deltawings", PartSlot.Wings, "Pointed wings", true, 2f, 6f, 0f, -0.04f, 10f, "One big triangle on each side. Quick and sturdy."),
            F("threewings", PartSlot.Wings, "Triple wings", true, -1.8f, 44f, 0f, 0.2f, 18f, "Three on each side. The sturdiest, and the slowest."),
            F("ringwing", PartSlot.Wings, "Ring wing", true, 0.4f, 10f, 0f, 0.13f, 12f, "One wing that goes all the way round, and has no end."),

            F("puller", PartSlot.Moves, "Nose propeller", true, 1.6f, 0f, 0f, 0.02f, 7f, "One big propeller in front."),
            F("pushers", PartSlot.Moves, "Two pushers", true, 3.4f, -4f, 0f, -0.05f, 14f, "One on each side, at the back. They push hard."),
            F("twirlers", PartSlot.Moves, "Four twirlers", false, 1.2f, 10f, 0f, 0.18f, 16f, "Four little ones in a row. They pull it round any corner."),
            F("air-jets", PartSlot.Moves, "Two thrusters", true, 4.4f, -6f, 0f, -0.08f, 17f, "One on each side, with fire behind it."),
            F("air-rocket", PartSlot.Moves, "Big thruster", true, 5.4f, -14f, 0f, -0.14f, 20f, "A big one on its back. The quickest there is, and wide in a bend."),
            F("ringfans", PartSlot.Moves, "Ring fans", true, 2f, 6f, 0f, 0.09f, 14f, "Two fans, each in a tunnel of its own. Nothing gets caught in them."),
            F("turbines", PartSlot.Moves, "Four turbines", true, 3f, 9f, 0f, 0.02f, 21f, "Four small ones in a row. If one gets tired there are three more."),
            F("air-glow", PartSlot.Moves, "Glow rings", true, 0.8f, 4f, 0f, 0.26f, 18f, "Two rings of blue light. They push to any side, so it turns very quickly."),

            F("fishtail", PartSlot.Tail, "Fish tail", true, 0.5f, 0f, 0f, 0.08f, 4f, "It has always worked in the water."),
            F("kitetail", PartSlot.Tail, "Kite tail", true, -0.4f, 12f, 0f, 0.05f, 5f, "Two boxes of cloth and a string with bows. It holds a lot."),
            F("peacock", PartSlot.Tail, "Peacock tail", false, -0.5f, 2f, 0f, 0.24f, 10f, "Nine long feathers. It turns on the spot, and everybody looks."),
            F("twinfins", PartSlot.Tail, "Two fins", true, 0.9f, 2f, 0f, 0.02f, 5f, "Two upright fins. It keeps straight at any speed."),
            F("ringtail", PartSlot.Tail, "Ring tail", true, 0.1f, 6f, 0f, 0.12f, 7f, "A short striped tunnel. The wind goes through it and holds it steady."),

            F("air-thrower", PartSlot.Weapon, "Stone dropper", true, -0.9f, 0f, 17f, 0f, 17f, "Throws heavy stones down. Good against towers and slow vehicles, poor against other aircraft.", Arm.Thrower, 23f, 2.9f, "thrower"),
            F("air-rattler", PartSlot.Weapon, "Rattler", true, -0.3f, 0f, 15f, 0f, 15f, "Many small shots. The best against other aircraft, poor against towers.", Arm.Rattler, 2.5f, 0.24f, "rattler"),
            F("air-net", PartSlot.Weapon, "Net thrower", false, -0.3f, 0f, 15f, 0f, 13f, "Whoever is caught in the net is slow for a while.", Arm.Net, 9f, 3f, "net"),
            F("air-smoke", PartSlot.Weapon, "Smoke pot", false, 0f, 6f, 10f, 0f, 9f, "Hides everybody under it in smoke, so that most shots miss.", Arm.Smoke, 0f, 9f, "smoke"),
            F("air-horn", PartSlot.Weapon, "Loudhorn", true, -0.2f, 0f, 17f, 0f, 12f, "Music from above. It breaks nothing. Whoever hears enough of it turns round and goes home.", Arm.Horn, 9f, 1.4f, "horn"),
            F("air-gifts", PartSlot.Weapon, "Gift basket", false, 0.1f, 0f, 11f, 0f, 8f, "Presents fall out of the sky. Who gets enough of them doesn't want to fight any more.", Arm.Gifts, 16f, 1.8f, "gifts"),
            F("air-doublerattler", PartSlot.Weapon, "Double rattler", true, -0.6f, 4f, 12f, 0f, 21f, "Two rattlers side by side. They break more, but they have to get very near.", Arm.Rattler, 3.1f, 0.24f, "doublerattler"),
            F("air-pipes", PartSlot.Weapon, "Music pipes", true, -0.3f, 2f, 13f, 0f, 15f, "Five pipes at once. It breaks nothing, and sends others home sooner than a horn, but from closer by.", Arm.Horn, 11f, 1.4f, "pipes"),

            F("air-pennant", PartSlot.Charm, "Pennant", true, 0.5f, -3f, 0f, 0f, 2f, "Everybody flies a little faster with a flag.", like: "pennant"),
            F("air-horns", PartSlot.Charm, "Horns", true, -0.1f, 8f, 0f, 0f, 3f, "They look fierce, and they are hard.", like: "horns"),
            F("air-lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 0.8f, 0.02f, 2f, "A star that moves.", like: "lantern"),
            F("air-shell", PartSlot.Charm, "Lucky shell", true, -0.05f, 5f, 0f, 0f, 2f, "It has come a long way from the beach.", like: "shell"),
        });

        /// (far: how far it gets, 0..10; turn: how well it steers, 0..1; room: for how many.)
        static DesignPartDef G(string id, PartSlot slot, string name, bool start, float speed, float strength, float far, float turn, int room, string about, string like = null)
        {
            var d = D(id, slot, name, start, speed, strength, far, turn, 0f, about);
            (d.like, d.carries) = (like, room);
            return d;
        }

        /// The great ship. What isn't there from the start is brought by the peoples of the other cities (see Shipyard).
        public static readonly DesignPartDef[] Ships = With(new[]
        {
            G("ship-ark", PartSlot.Body, "Ark", true, 3.4f, 55f, 3f, 0.16f, 6, "A great wooden ship with a round belly. Sturdy, with room for many."),
            G("ship-pod", PartSlot.Body, "Seedpod", false, 5.4f, 34f, 4f, 0.3f, 4, "Smooth and pointed at both ends. The quickest one, but rather thin."),
            G("ship-conch", PartSlot.Body, "Conch", false, 3f, 74f, 3f, 0.24f, 4, "A huge shell. Nothing breaks it, and inside you hear the sea."),
            G("ship-glass", PartSlot.Body, "Glasshouse", false, 2.8f, 26f, 6f, 0.12f, 7, "A garden flies along, so there is always something to eat. It gets the furthest, but it is fragile."),
            G("ship-egg", PartSlot.Body, "Egg", true, 3.6f, 40f, 3.2f, 0.2f, 8, "Big and round. There is a lot of room in it, and no corner to bump into."),
            G("ship-drum", PartSlot.Body, "Drum", true, 4.4f, 22f, 4.6f, 0.34f, 5, "Round, with two flat ends. Its walls are thin, so it is light and easy to steer, and its rings shine at night."),
            G("ship-cone", PartSlot.Body, "Cone", true, 4.2f, 64f, 2.4f, 0.14f, 4, "Wide behind and pointed in front. Strong and quick, but it soon has to land again."),
            G("ship-disc", PartSlot.Body, "Disc", true, 2.4f, 48f, 4.4f, 0.08f, 10, "Flat, and very wide. There is room for nearly everybody, but it is slow, and hard to steer."),

            G("ship-fans", PartSlot.Wings, "Fan sails", true, 1.2f, 0f, 1f, 0.2f, 0, "Two big fans that open at the sides. Good for everything."),
            G("ship-leaves", PartSlot.Wings, "Leaf sails", false, 2.6f, -4f, 1.4f, 0.04f, 0, "Three tall leaves. They catch the most light, and are the quickest."),
            G("ship-ring", PartSlot.Wings, "Ring sail", false, 0.4f, 14f, 1f, 0.34f, 0, "A ring all round the ship. It turns on the spot."),
            G("ship-moons", PartSlot.Wings, "Moon sails", false, 0.8f, -2f, 3f, 0.1f, 0, "Two moons of thin cloth. They pull it a very long way."),
            G("ship-panels", PartSlot.Wings, "Sun panels", true, 0.6f, 6f, 2.2f, 0.08f, 0, "Four dark panels on each side. They drink light all day long."),
            G("ship-fins", PartSlot.Wings, "Swept fins", true, 2f, 9f, 0f, 0.02f, 0, "Five long fins round the back. They are strong, and they are quick."),

            G("ship-kettles", PartSlot.Moves, "Four kettles", true, 1.6f, 6f, 0.4f, 0.1f, 0, "Four big kettles that boil all at once. They have never let anybody down."),
            G("ship-pipes", PartSlot.Moves, "Organ pipes", false, 1.8f, -2f, 2f, 0.06f, 0, "They hum while they push, and use little."),
            G("ship-wheels", PartSlot.Moves, "Fire wheels", false, 1f, 8f, 0.6f, 0.28f, 0, "Four turning wheels of fire. They push to every side."),
            G("ship-thrusters", PartSlot.Moves, "Four thrusters", true, 2.7f, 3f, -0.3f, 0.04f, 0, "Smooth, with fire below. They push hard, and all at the same time."),
            G("ship-rockets", PartSlot.Moves, "Big rockets", false, 4.2f, 5f, -1.8f, -0.08f, 0, "Two rockets as high as a house. The quickest there is, and they swallow the most."),
            G("ship-ringjet", PartSlot.Moves, "Ring engines", true, 1.3f, 11f, 0.2f, 0.16f, 0, "Two thick rings that glow below. Nothing breaks them."),
            G("ship-turbines", PartSlot.Moves, "Turbines", true, 2.2f, 4f, 0.8f, 0f, 0, "Big blades above, fire below. Strong, and they don't need much."),
            G("ship-glow", PartSlot.Moves, "Glow engines", true, 0.7f, -3f, 3.2f, 0.08f, 0, "Balls of blue light with copper round them. They push softly, and nearly for ever."),
            G("ship-swivels", PartSlot.Moves, "Swivel thrusters", true, 1.5f, 0f, 0f, 0.36f, 0, "Six small ones that turn to every side. It steers like a fish."),

            G("ship-lookout", PartSlot.Deck, "Lookout", true, 0.3f, 2f, 0.8f, 0.12f, 1, "A wooden tower with a roof. From up there you steer it."),
            G("ship-dome", PartSlot.Deck, "Star dome", false, 0.4f, -4f, 2.2f, 0.06f, 1, "A round roof with a long glass. It finds the way to far places."),
            G("ship-light", PartSlot.Deck, "Lighthouse", false, 0.2f, 12f, 1.2f, 0.18f, 0, "It lights the way itself. Strong, and easy to steer from."),
            G("ship-tree", PartSlot.Deck, "Tree house", false, -0.3f, 4f, 0.8f, 0.04f, 3, "A whole tree with a house in it, and beds for three more."),
            G("ship-bridge", PartSlot.Deck, "Bridge", true, 0.4f, 9f, 0.3f, 0.09f, 2, "Low and round, with glass on every side and an arm to the left and right."),
            G("ship-needle", PartSlot.Deck, "Needle", true, 0.9f, -2f, 1f, 0.02f, 0, "Tall and thin, with three rings and a light on top. The wind hardly notices it."),

            G("ship-pennant", PartSlot.Charm, "Pennant", true, 0.3f, -2f, 0f, 0f, 0, "Everybody flies a little faster under a flag.", "pennant"),
            G("ship-horns", PartSlot.Charm, "Horns", true, -0.1f, 5f, 0f, 0f, 0, "Nobody up there has seen anything like them.", "horns"),
            G("ship-lantern", PartSlot.Charm, "Lantern", true, -0.1f, 0f, 0.2f, 0.03f, 0, "One more star.", "lantern"),
            G("ship-shell", PartSlot.Charm, "Lucky shell", true, -0.05f, 4f, 0.1f, 0f, 0, "A piece of the beach comes along.", "shell"),
        });
        /// What the twelve peoples bring, one after the other.
        public static readonly string[] Brought = { "ship-leaves", "ship-rockets", "ship-dome", "ship-pod", "ship-ring", "ship-pipes", "ship-light", "ship-conch", "ship-moons", "ship-wheels", "ship-tree", "ship-glass" };

        static DesignPartDef L(string id, string name, string about) => new DesignPartDef { id = "block-" + id, slot = PartSlot.Body, name = name, start = true, about = about, block = true };
        /// Plain shapes to put a vehicle together with. (How strong and how quick they make it depends on how much of them there is.)
        public static readonly DesignPartDef[] Blocks =
        {
            L("ball", "Ball", "Round on every side."),
            L("egg", "Egg", "A ball that is longer one way, and a little pointed."),
            L("box", "Box", "Six sides with soft edges."),
            L("long", "Long box", "Planks between two painted ends."),
            L("barrel", "Barrel", "Lying on its side. Stretch it, and it is a pipe."),
            L("cone", "Cone", "It points away from whatever it sits on."),
            L("wedge", "Wedge", "High behind and low in front."),
            L("dome", "Dome", "Half a ball. It sits on its flat side."),
            L("ring", "Ring", "Something can go through it."),
            L("plank", "Plank", "Flat and wide. A floor, a roof or a wing."),
        };

        static readonly Dictionary<string, DesignPartDef> byId = Make();
        static Dictionary<string, DesignPartDef> Make() { var d = new Dictionary<string, DesignPartDef>(); foreach (var all in new[] { All, Boats, Planes, Ships, Blocks }) foreach (var p in all) d[p.id] = p; return d; }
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
            (PartSlot.Body, "Hull"), (PartSlot.Wings, "Sails"), (PartSlot.Moves, "Engine"), (PartSlot.Deck, "Tower"), (PartSlot.Window, "Windows"), (PartSlot.Charm, "Extras")
        };
        static readonly (PartSlot slot, string name)[] BoatSlots =
        {
            (PartSlot.Body, "Hull"), (PartSlot.Moves, "Moved by"), (PartSlot.Deck, "Middle"), (PartSlot.Weapon, "Weapon"), (PartSlot.Armour, "Armor"), (PartSlot.Window, "Windows"), (PartSlot.Charm, "Extras")
        };
        static readonly (PartSlot slot, string name)[] PlaneSlots =
        {
            (PartSlot.Body, "Body"), (PartSlot.Wings, "Wings"), (PartSlot.Moves, "Engines"), (PartSlot.Tail, "Tail"), (PartSlot.Weapon, "Weapon"), (PartSlot.Window, "Windows"), (PartSlot.Charm, "Extras")
        };

        public static (PartSlot slot, string name)[] SlotsOf(int kind) => kind == 1 ? BoatSlots : kind == 2 ? PlaneSlots : kind == 3 ? ShipSlots : Slots;
        /// What has to be won to have it: itself, or the part of land vehicles it is like.
        public static string WonBy(DesignPartDef d) => d.like ?? d.id;
        /// Those that are won, one after the other.
        public static readonly string[] Won = { "tracks", "net", "feathers", "iron", "dart", "sail", "gifts", "twirlers", "screws", "legs", "peacock", "nest", "puff", "smoke", "spring", "quills" };
        /// Can it be slid forward and back? Can it be turned round the body? Is there room for several?
        public static bool Slides(PartSlot s) => s == PartSlot.Weapon || s == PartSlot.Engine || Several(s);
        public static bool Turns(PartSlot s) => Several(s);
        public static bool Several(PartSlot s) => s == PartSlot.Charm || s == PartSlot.Window;
        public const int MostCharms = 8, MostWindows = 12, MostEngines = 8;
        /// How many of them there is room for, if they are put on one by one.
        public static int MostOf(PartSlot s) => s switch { PartSlot.Window => MostWindows, PartSlot.Charm => MostCharms, PartSlot.Weapon => 1, PartSlot.Moves => MostEngines, PartSlot.Engine => MostEngines, PartSlot.Tail => 4, _ => 6 };
        /// Does a click put one more on, and not one in the place of the other? (All kinds of engines at once, if you like.)
        public static bool Joins(int kind, PartSlot s) => Several(s) || s == PartSlot.Engine || s == PartSlot.Moves && kind > 0;
        /// How many pieces a whole set has: both wings, four big wheels.
        public static int Pieces(DesignPartDef d)
        {
            if (d.slot == PartSlot.Armour) return 4;
            if (d.slot == PartSlot.Wings) return d.id switch { "ringwing" => 1, "ship-ring" => 1, "ship-leaves" => 3, "ship-fins" => 5, _ => 2 };
            if (d.slot != PartSlot.Moves) return 1;
            return d.id switch
            {
                "wheels" => 6, "legs" => 6, "tracks" => 2, "bigwheels" => 4, "ballwheels" => 4, "starwheels" => 4, "hover" => 4,
                "oars" => 8, "paddles" => 2, "screws" => 2, "boat-jets" => 2,
                "pushers" => 2, "air-jets" => 2, "ringfans" => 2, "air-glow" => 2, "twirlers" => 4, "turbines" => 4,
                "ship-rockets" => 2, "ship-ringjet" => 2, "ship-swivels" => 6, "ship-kettles" => 4, "ship-pipes" => 4, "ship-wheels" => 4, "ship-thrusters" => 4, "ship-turbines" => 4, "ship-glow" => 4,
                _ => 1
            };
        }
    }
}

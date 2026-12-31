using System.Linq;

namespace Spork.ModernWarStage
{
    public enum HouseSlot { Room, Roof, Door, Window, Extra, Lamp, Flag }

    /// A part that buildings are made of, and what it does for them.
    public class HousePartDef
    {
        public string id, name, about;
        public HouseSlot slot;
        /// There from the beginning; the others come with cities you win.
        public bool start;
        /// room: how much it holds. For rooms strength and beauty are how good they are (1: usual), for everything else what they add.
        /// work: how much longer it takes to build, as a share of the usual building.
        public float room, strength, beauty, work;
    }

    /// The rooms, roofs, doors, windows, extras, lamps and flags of the building maker.
    public static class HouseParts
    {
        static HousePartDef P(string id, HouseSlot slot, string name, bool start, float room, float strength, float beauty, float work, string about)
            => new HousePartDef { id = "h-" + id, slot = slot, name = name, start = start, room = room, strength = strength, beauty = beauty, work = work, about = about };

        public static readonly HousePartDef[] All =
        {
            P("round", HouseSlot.Room, "Round room", true, 1f, 1.1f, 1f, 0.29f, "Like the huts of old, only better built."),
            P("square", HouseSlot.Room, "Square room", true, 1.1f, 1f, 0.85f, 0.28f, "Four good walls. Everything fits on it."),
            P("long", HouseSlot.Room, "Long room", true, 1.65f, 0.85f, 0.8f, 0.38f, "A lot of room, quickly built, but long walls are weak. Click it to turn it."),
            P("stilts", HouseSlot.Room, "Room on stilts", true, 0.95f, 0.5f, 1.4f, 0.29f, "High and airy, with shade below. Its legs are easily broken."),
            P("tower", HouseSlot.Room, "Tower room", true, 0.75f, 1.8f, 1f, 0.38f, "Narrow, high, and very thick walls. There is little room inside."),
            P("eight", HouseSlot.Room, "Eight-cornered room", false, 1.35f, 1.3f, 1.2f, 0.45f, "Good at everything, and it takes that much longer to build."),
            P("bell", HouseSlot.Room, "Bell room", false, 1.2f, 1.5f, 1.05f, 0.44f, "Broad at the foot, so that nothing pushes it over."),

            P("point", HouseSlot.Roof, "Pointed roof", true, 0f, 0f, 0.13f, 0.05f, "Tiles up to a point, with a brass knob."),
            P("saddle", HouseSlot.Roof, "Saddle roof", true, 0.08f, 0f, 0.09f, 0.05f, "Two slopes, and a little room under them."),
            P("terrace", HouseSlot.Roof, "Terrace", true, 0f, 0.12f, 0.02f, 0.04f, "A flat top with a wall round it. Sturdy, but plain."),
            P("dome", HouseSlot.Roof, "Dome", false, 0f, 0.08f, 0.2f, 0.11f, "Round and strong, with brass ribs."),
            P("onion", HouseSlot.Roof, "Onion roof", false, 0f, -0.05f, 0.32f, 0.12f, "Everybody stops and looks up."),
            P("garden", HouseSlot.Roof, "Garden roof", false, 0f, -0.14f, 0.38f, 0.09f, "Bushes and flowers on top. The roof below gets damp and weak."),
            P("tent", HouseSlot.Roof, "Tent roof", false, 0f, -0.1f, 0.22f, 0.03f, "Striped cloth on a pole. Quick and cheerful."),

            P("door", HouseSlot.Door, "Plain door", true, 0f, 0f, 0.04f, 0.02f, "A door like any other."),
            P("shade", HouseSlot.Door, "Door with a cloth", true, 0f, -0.03f, 0.12f, 0.03f, "A striped cloth keeps the rain off whoever knocks."),
            P("arch", HouseSlot.Door, "Double door", false, 0f, -0.07f, 0.2f, 0.05f, "Wide, round at the top, and hard to close quickly."),
            P("iron", HouseSlot.Door, "Iron-bound door", false, 0f, 0.12f, 0f, 0.06f, "Nobody gets in who isn't let in."),

            P("window", HouseSlot.Window, "Window", true, 0f, -0.01f, 0.06f, 0.01f, "With shutters in a colour that stands out."),
            P("flowers", HouseSlot.Window, "Window with flowers", true, 0f, -0.02f, 0.09f, 0.02f, "Somebody waters them every morning."),
            P("eye", HouseSlot.Window, "Round window", false, 0f, 0f, 0.065f, 0.02f, "Small and round, like the eye of a fish."),
            P("tall", HouseSlot.Window, "Tall window", false, 0f, -0.04f, 0.12f, 0.02f, "Lets in a lot of light, and stones as well."),
            P("bay", HouseSlot.Window, "Bay window", false, 0.06f, -0.03f, 0.1f, 0.04f, "Sticks out, so that one can sit in it."),

            P("balcony", HouseSlot.Extra, "Balcony", true, 0f, -0.03f, 0.14f, 0.04f, "For evenings."),
            P("chimney", HouseSlot.Extra, "Chimney", true, 0f, 0f, 0.06f, 0.02f, "Where it smokes, somebody is cooking."),
            P("steps", HouseSlot.Extra, "Steps", true, 0f, 0.02f, 0.05f, 0.02f, "Broad stone steps. They belong in front of a door."),
            P("ivy", HouseSlot.Extra, "Ivy", false, 0f, -0.03f, 0.12f, 0.01f, "It climbs up by itself, and slowly eats the wall."),
            P("wheel", HouseSlot.Extra, "Big wheel", false, 0f, 0f, 0.13f, 0.05f, "It turns nothing, but it looks busy."),

            P("lamp", HouseSlot.Lamp, "Door lamp", true, 0f, 0f, 0.05f, 0.01f, "Shines in the night."),
            P("string", HouseSlot.Lamp, "String of lights", false, 0f, 0f, 0.13f, 0.03f, "All round the room, under the roof."),
            P("bowl", HouseSlot.Lamp, "Fire bowl", false, 0f, 0f, 0.1f, 0.02f, "Stands beside the house, as in the old village."),

            P("pennant", HouseSlot.Flag, "Pennant", true, 0f, 0f, 0.08f, 0.015f, "Waves on the very top."),
            P("banner", HouseSlot.Flag, "Banner", true, 0f, 0f, 0.07f, 0.01f, "Hangs down the wall in your colours."),
            P("vane", HouseSlot.Flag, "Weather fish", false, 0f, 0f, 0.09f, 0.02f, "A brass fish that swims against the wind."),
        };

        public static readonly (HouseSlot slot, string name)[] Slots =
        {
            (HouseSlot.Room, "Rooms"), (HouseSlot.Roof, "Roofs"), (HouseSlot.Door, "Doors"), (HouseSlot.Window, "Windows"), (HouseSlot.Extra, "Extras"), (HouseSlot.Lamp, "Lamps"), (HouseSlot.Flag, "Flags")
        };

        public static HousePartDef Of(string id) => All.FirstOrDefault(p => p.id == id);
        /// Those that come with cities you win.
        public static readonly HousePartDef[] Won = All.Where(p => !p.start).ToArray();
    }
}

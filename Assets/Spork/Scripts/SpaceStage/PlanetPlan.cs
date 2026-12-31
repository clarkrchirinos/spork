using System.Collections.Generic;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// What a planet is made of, and what its land is shaped like.
    public enum PlanetKind { Sea, Desert, Ice, Ash, Moss, Crystal, Salt, Storm, Hollow, Reef, Amber, Rock, Glow, Bloom, Marsh, Spring, Rust, Marble }
    public enum Landform { Islands, Canyons, Terraces, Craters, Arches, Dunes, Needles, Plateaus, Columns, Cones, Swirls, Pools }
    /// The one great thing to see where you come down (about every second planet has one).
    public enum Wonder { None, Floating, Bones, Ruins, Geysers, Great, Lights }

    static class Colours { public static Color With(this Color c, float a) { c.a = a; return c; } }

    /// One planet (or moon) as it is before anybody changes it. The same number always gives the same one.
    /// The worlds the Smother has made its own: the wasteland of the one with many heads, the black woods of the spider, and the plains round its heart.
    public enum Lair { None, Wastes, Woods, Plains }

    public class PlanetPlan
    {
        public const int Kinds = 18, Forms = 12, Wonders = 7;

        public int star, index;
        /// Who lives there (-1: nobody).
        public int people = -1;
        /// Its number in the saved game.
        public int Key => star * 8 + index;
        /// (first: its name before anybody gave it another.)
        public string name = "", first = "";
        public PlanetKind kind;
        public Landform form;
        /// Your own world, as it looks in the menu; and the planet a moon goes round (-1: it is no moon).
        public bool home;
        public int moonOf = -1;
        /// Where it is, seen from its sun, and how big (in meters).
        public Vector3 at;
        public float radius = 500f;
        /// How it is there, each 0 to 1: how hard it pulls, how warm it is, how much air, water and life it has.
        public float pull, warmth, air, water, life;
        /// The ground from low to high, the sea, the sky, the clouds, what glows in the cracks (alpha: how much of it).
        public Color low, mid, high, sea, sky, cloud, glow;
        public float caps;
        /// Seconds it takes to turn round once, and how far it leans.
        public float turns = 400f, lean = 12f;
        /// Its ring, from here to there (of the radius; 0: none).
        public float ringFrom, ringTo;
        public Color ringOne, ringTwo;
        public Vector3 seed;
        public Wonder wonder;
        /// How low the sun stands where you come down (0: a bright day, 1: just before night), and how much mist there is.
        public float dusk, mist;
        /// How it was before you changed anything (null: it is as it was), and how often it has been changed since.
        public PlanetPlan born;
        public int stamp;
        /// How green your seeds have made it (0..1), and how far your mirror or shade sail is up (0: there is none).
        public float green, sail;
        /// Animals that came along with you.
        public List<BeastKind> guests;
        /// Your town there: how many houses (0: none), and where.
        public int houses;
        /// The guns your town has.
        public int guns;
        public Vector2 townAt;
        /// Which piece of its land it is, and where your air tree stands (null: not settled yet, none).
        public Vector2? landing, treeAt;
        /// How much of it the Smother covers (0: nothing, to 5: all, see Smother.Grown), whether those who live there let it in, and whether its heart is there.
        public int felt;
        public bool worship, core;
        /// Who guards the heart there (0: nobody, see Smother.GuardName).
        public int guard;
        /// Whose home it is, and what it was before (null: it is as it always was).
        public Lair lair;
        PlanetPlan wild;
        /// Looks as the home of one of the three giants looks, or again as it did before.
        public void Nest(Lair to)
        {
            if (lair == to) return;
            if (wild != null) { Like(wild); wild = null; }
            lair = to;
            if (to == Lair.None) return;
            wild = Copy();
            wild.lair = Lair.None;
            (wonder, glow, caps, sea) = (Wonder.None, C(0f, 0f, 0f, 0f), 0f, C(0f, 0f, 0f, 0f));
            switch (to)
            {
                case Lair.Wastes:
                    // Bleached dunes under a dirty yellow sky; something enormous died there.
                    (kind, form, wonder) = (PlanetKind.Desert, Landform.Dunes, Wonder.Bones);
                    (low, mid, high) = (C(0.42f, 0.27f, 0.18f), C(0.72f, 0.54f, 0.36f), C(0.88f, 0.76f, 0.58f));
                    (sky, cloud) = (C(0.93f, 0.7f, 0.45f, 0.5f), C(0.72f, 0.56f, 0.42f, 0.3f));
                    (air, warmth, water, life, dusk, mist) = (0.5f, 0.85f, 0f, 0f, 0.3f, 0.45f);
                    break;
                case Lair.Woods:
                    // Pale mist, and before it the black trees.
                    (kind, form) = (PlanetKind.Rock, Landform.Islands);
                    (low, mid, high) = (C(0.1f, 0.1f, 0.12f), C(0.2f, 0.2f, 0.23f), C(0.34f, 0.34f, 0.38f));
                    (sky, cloud) = (C(0.56f, 0.6f, 0.7f, 0.8f), C(0.5f, 0.52f, 0.6f, 0.6f));
                    (air, warmth, water, life, dusk, mist) = (0.8f, 0.35f, 0.3f, 0f, 0f, 0.85f);
                    break;
                default:
                    // Wide plains of dry grass; only the wind.
                    (kind, form) = (PlanetKind.Sea, Landform.Islands);
                    (low, mid, high) = (C(0.42f, 0.4f, 0.2f), C(0.62f, 0.56f, 0.27f), C(0.78f, 0.7f, 0.4f));
                    (sky, cloud) = (C(0.55f, 0.68f, 0.86f, 0.9f), C(0.86f, 0.84f, 0.84f, 0.45f));
                    (air, warmth, water, life, dusk, mist) = (0.9f, 0.5f, 0.3f, 0.6f, 0.45f, 0.15f);
                    break;
            }
        }
        /// Takes on the ground, the sky and everything else of that one.
        public void Like(PlanetPlan b)
        {
            (kind, form, wonder, dusk, mist, lair) = (b.kind, b.form, b.wonder, b.dusk, b.mist, b.lair);
            (air, warmth, water, life, caps) = (b.air, b.warmth, b.water, b.life, b.caps);
            (low, mid, high, sea, sky, cloud, glow) = (b.low, b.mid, b.high, b.sea, b.sky, b.cloud, b.glow);
        }
        /// As it is right now, for good. (Other cores work with it, while the planet goes on changing.)
        public PlanetPlan Copy() => (PlanetPlan)MemberwiseClone();
        /// Looks and is again like that one.
        public void Take(PlanetPlan b)
        {
            (air, warmth, water, life, caps) = (b.air, b.warmth, b.water, b.life, b.caps);
            (low, mid, high, sea, sky, cloud, glow) = (b.low, b.mid, b.high, b.sea, b.sky, b.cloud, b.glow);
            (green, sail, guests, houses, guns, landing, treeAt) = (0f, 0f, null, 0, 0, null, null);
        }
        /// Is the town there yours?
        public bool Yours => people < 0 && houses > 0;
        /// What its ground is like from near (see SiteGround.shader): under your green it gets soft, and thawed ice is only ground.
        public int Ground => green > 0.5f && (kind == PlanetKind.Desert || kind == PlanetKind.Ice || kind == PlanetKind.Ash || kind == PlanetKind.Salt || kind == PlanetKind.Hollow || kind == PlanetKind.Rock || kind == PlanetKind.Rust) ? (int)PlanetKind.Moss
            : kind == PlanetKind.Ice && warmth > 0.3f ? (int)PlanetKind.Rock : (int)kind;

        /// Can anything live there?
        public bool Bears => life > 0.2f;

        /// How the shader draws the ground (see Globe.shader).
        public int Style => kind switch { PlanetKind.Crystal => 1, PlanetKind.Salt => 2, PlanetKind.Storm => 3, PlanetKind.Hollow => 4, PlanetKind.Reef => 5, PlanetKind.Moss => 6, PlanetKind.Amber => 7,
            PlanetKind.Glow => 8, PlanetKind.Bloom => 9, PlanetKind.Marsh => 10, PlanetKind.Spring => 11, PlanetKind.Rust => 12, PlanetKind.Marble => 13, _ => 0 };
        public bool Moon => moonOf >= 0;
        /// In a word or two.
        public string About => home ? "your world" : lair != Lair.None ? (Moon ? "moon, " : "") + (lair == Lair.Wastes ? "wasteland" : lair == Lair.Woods ? "black woods" : "plains") : (Moon ? "moon, " : "") + kind switch
        {
            PlanetKind.Sea => "sea", PlanetKind.Desert => "desert", PlanetKind.Ice => "ice", PlanetKind.Ash => "ash and fire", PlanetKind.Moss => "moss", PlanetKind.Crystal => "crystal",
            PlanetKind.Salt => "salt", PlanetKind.Storm => "storms", PlanetKind.Hollow => "hollow", PlanetKind.Reef => "reef", PlanetKind.Amber => "amber",
            PlanetKind.Glow => "glowing dusk", PlanetKind.Bloom => "blossoms", PlanetKind.Marsh => "marsh", PlanetKind.Spring => "hot springs", PlanetKind.Rust => "rust", PlanetKind.Marble => "marble", _ => "bare rock",
        };

        static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        /// A planet of this kind and shape, with colors a little of its own.
        public static PlanetPlan Of(PlanetKind kind, Landform form, int number)
        {
            var dice = new System.Random(number * 7919 + (int)kind * 131 + (int)form * 17);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            var p = new PlanetPlan { kind = kind, form = form, seed = new Vector3(R(0f, 90f), R(0f, 90f), R(0f, 90f)), turns = R(300f, 700f), lean = R(-28f, 28f), radius = R(380f, 620f) };
            p.pull = Mathf.InverseLerp(100f, 900f, p.radius);
            p.cloud = C(1f, 1f, 1f, 0f);
            // (Low, middle and high ground; the sky; how warm, how much air and water there is.)
            void Ground(Color low, Color mid, Color high, Color sky, float air, float warm, float wet) { (p.low, p.mid, p.high, p.sky) = (low, mid, high, sky); p.sky.a = air; (p.air, p.warmth, p.water) = (air, warm, wet); }
            switch (kind)
            {
                case PlanetKind.Sea:
                    Ground(C(0.86f, 0.76f, 0.5f), C(0.34f, 0.52f, 0.3f), C(0.62f, 0.56f, 0.5f), C(0.42f, 0.72f, 1f), 0.95f, 0.5f, 0.9f);
                    p.sea = C(0.02f, 0.2f, 0.46f, R(0.5f, 0.6f)); p.cloud.a = R(0.4f, 0.65f); p.caps = R(0f, 0.35f); break;
                case PlanetKind.Desert:
                    Ground(C(0.55f, 0.24f, 0.14f), C(0.86f, 0.5f, 0.24f), C(0.98f, 0.8f, 0.52f), C(1f, 0.68f, 0.45f), 0.5f, 0.85f, 0f);
                    p.cloud = C(1f, 0.86f, 0.68f, R(0f, 0.2f)); break;
                case PlanetKind.Ice:
                    Ground(C(0.18f, 0.42f, 0.66f), C(0.66f, 0.84f, 0.96f), C(0.98f, 1f, 1f), C(0.62f, 0.85f, 1f), 0.4f, 0.05f, 0.2f);
                    p.glow = C(0.1f, 0.5f, 0.75f, R(0.4f, 0.8f)); p.caps = R(0.3f, 0.7f); break;
                case PlanetKind.Ash:
                    Ground(C(0.07f, 0.06f, 0.07f), C(0.2f, 0.17f, 0.18f), C(0.42f, 0.36f, 0.35f), C(1f, 0.42f, 0.22f), 0.45f, 1f, 0f);
                    p.glow = C(2.6f, 0.62f, 0.1f, R(0.6f, 1f)); p.cloud = C(0.3f, 0.25f, 0.25f, R(0f, 0.35f)); break;
                case PlanetKind.Moss:
                    Ground(C(0.1f, 0.24f, 0.14f), C(0.3f, 0.52f, 0.2f), C(0.72f, 0.78f, 0.36f), C(0.6f, 1f, 0.72f), 0.85f, 0.55f, 0.4f);
                    p.sea = C(0.04f, 0.2f, 0.2f, R(0.24f, 0.36f)); p.cloud = C(0.95f, 1f, 0.92f, R(0.25f, 0.5f)); break;
                case PlanetKind.Crystal:
                    Ground(C(0.24f, 0.12f, 0.46f), C(0.56f, 0.34f, 0.86f), C(0.86f, 0.78f, 1f), C(0.75f, 0.55f, 1f), 0.35f, 0.3f, 0f); break;
                case PlanetKind.Salt:
                    Ground(C(0.88f, 0.62f, 0.6f), C(0.95f, 0.86f, 0.82f), C(1f, 0.98f, 0.95f), C(1f, 0.84f, 0.8f), 0.35f, 0.65f, 0.05f);
                    p.sea = C(0.78f, 0.3f, 0.42f, R(0.12f, 0.3f)); break;
                case PlanetKind.Storm:
                    Ground(C(0.55f, 0.36f, 0.42f), C(0.92f, 0.74f, 0.56f), C(1f, 0.93f, 0.82f), C(1f, 0.8f, 0.66f), 1f, 0.4f, 0.3f);
                    p.radius = R(950f, 1500f); p.pull = 1f; p.turns = R(160f, 260f); break;
                case PlanetKind.Hollow:
                    Ground(C(0.2f, 0.15f, 0.2f), C(0.52f, 0.42f, 0.4f), C(0.76f, 0.68f, 0.58f), C(0.7f, 0.6f, 0.75f), 0.2f, 0.35f, 0f); break;
                case PlanetKind.Reef:
                    Ground(C(1f, 0.56f, 0.5f), C(0.96f, 0.74f, 0.52f), C(0.92f, 0.44f, 0.6f), C(0.45f, 0.95f, 0.95f), 0.85f, 0.7f, 0.95f);
                    p.sea = C(0f, 0.36f, 0.48f, R(0.5f, 0.62f)); p.cloud.a = R(0.2f, 0.4f); break;
                case PlanetKind.Amber:
                    Ground(C(0.42f, 0.14f, 0.02f), C(0.86f, 0.42f, 0.05f), C(1f, 0.78f, 0.28f), C(1f, 0.75f, 0.3f), 0.55f, 0.6f, 0f);
                    p.glow = C(1.5f, 0.62f, 0.08f, R(0.15f, 0.4f)); break;
                case PlanetKind.Glow:
                    Ground(C(0.05f, 0.07f, 0.2f), C(0.12f, 0.16f, 0.36f), C(0.3f, 0.26f, 0.56f), C(0.42f, 0.36f, 0.9f), 0.8f, 0.5f, 0.4f);
                    p.sea = C(0.02f, 0.16f, 0.32f, R(0.2f, 0.34f)); p.glow = C(0.2f, 1.7f, 1.5f, R(0.5f, 0.9f)); p.cloud = C(0.5f, 0.5f, 0.85f, R(0.15f, 0.35f)); break;
                case PlanetKind.Bloom:
                    Ground(C(0.42f, 0.5f, 0.28f), C(0.92f, 0.5f, 0.66f), C(1f, 0.84f, 0.88f), C(0.62f, 0.84f, 1f), 0.92f, 0.6f, 0.5f);
                    p.sea = C(0.1f, 0.42f, 0.56f, R(0.2f, 0.34f)); p.cloud.a = R(0.25f, 0.5f); break;
                case PlanetKind.Marsh:
                    Ground(C(0.16f, 0.15f, 0.08f), C(0.4f, 0.42f, 0.16f), C(0.68f, 0.6f, 0.28f), C(0.82f, 0.88f, 0.66f), 0.95f, 0.5f, 0.8f);
                    p.sea = C(0.08f, 0.16f, 0.11f, R(0.4f, 0.52f)); p.cloud = C(0.92f, 0.95f, 0.85f, R(0.4f, 0.65f)); p.mist = R(0.5f, 0.9f); break;
                case PlanetKind.Spring:
                    Ground(C(0.8f, 0.42f, 0.16f), C(0.9f, 0.8f, 0.62f), C(0.98f, 0.95f, 0.88f), C(0.6f, 0.88f, 1f), 0.75f, 0.85f, 0.7f);
                    p.sea = C(0.02f, 0.44f, 0.62f, R(0.28f, 0.42f)); p.cloud.a = R(0.3f, 0.6f); p.mist = R(0f, 0.35f); break;
                case PlanetKind.Rust:
                    Ground(C(0.2f, 0.15f, 0.13f), C(0.56f, 0.33f, 0.17f), C(0.74f, 0.56f, 0.38f), C(0.86f, 0.74f, 0.56f), 0.3f, 0.45f, 0f);
                    p.cloud = C(0.9f, 0.66f, 0.5f, R(0f, 0.25f)); break;
                case PlanetKind.Marble:
                    Ground(C(0.4f, 0.44f, 0.5f), C(0.88f, 0.87f, 0.86f), C(1f, 0.99f, 0.97f), C(0.72f, 0.82f, 0.96f), 0.35f, 0.4f, 0.1f);
                    p.glow = C(0.16f, 0.4f, 0.42f, 0f); p.sea = C(0.12f, 0.3f, 0.36f, R(0.1f, 0.24f)); break;
                default:
                    Ground(C(0.2f, 0.19f, 0.22f), C(0.44f, 0.42f, 0.44f), C(0.68f, 0.66f, 0.64f), C(0.7f, 0.75f, 0.9f), 0f, 0.3f, 0f);
                    break;
            }
            // (Where a little can live there are creatures, but hardly a plant.)
            p.life = kind switch { PlanetKind.Moss => 0.8f, PlanetKind.Reef => 0.8f, PlanetKind.Sea => 0.6f, PlanetKind.Glow => 0.9f, PlanetKind.Bloom => 1f, PlanetKind.Marsh => 0.8f, PlanetKind.Spring => 0.5f, PlanetKind.Desert => 0.25f, PlanetKind.Ice => 0.25f, PlanetKind.Amber => 0.25f, _ => 0f };
            // Each its own shade: the whole of it a little further round the color wheel, and its high ground further still.
            float turn = R(-0.045f, 0.045f), more = R(-0.07f, 0.07f), rich = R(0.85f, 1.15f);
            // Crystal, storms and fire come in quite different colors.
            float[] families = kind switch
            {
                PlanetKind.Crystal => new[] { 0f, 0.14f, -0.24f, -0.38f },
                PlanetKind.Storm => new[] { 0f, -0.12f, 0.44f, 0.62f, 0.27f },
                PlanetKind.Ash => new[] { 0f, 0f, 0.53f, 0.7f, 0.32f },
                PlanetKind.Ice => new[] { 0f, 0f, 0.17f, -0.14f },
                PlanetKind.Glow => new[] { 0f, 0.08f, -0.1f, 0.2f },
                PlanetKind.Bloom => new[] { 0f, 0.1f, -0.13f, 0.72f },
                _ => null,
            };
            if (families != null) turn += families[dice.Next(families.Length)];
            Color Dye(Color c, float by) { Color.RGBToHSV(c, out float h, out float s, out float v); var o = Color.HSVToRGB(Mathf.Repeat(h + by, 1f), Mathf.Clamp01(s * rich), v, true); o.a = c.a; return o; }
            (p.low, p.mid, p.high, p.sea, p.sky) = (Dye(p.low, turn), Dye(p.mid, turn), Dye(p.high, turn + more), Dye(p.sea, turn * 0.6f), Dye(p.sky, turn));
            if (families != null) p.glow = Dye(p.glow, turn);
            // (Its own dice, so that the colors stay as they are.)
            var other = new System.Random(number * 6101 + (int)kind * 59 + (int)form * 7 + 1);
            float O(float a, float b) => Mathf.Lerp(a, b, (float)other.NextDouble());
            if (kind == PlanetKind.Marble) p.glow = Color.HSVToRGB(O(0f, 1f), O(0.25f, 0.6f), O(0.2f, 0.45f)).With(0f);
            p.wonder = other.Next(100) < 55 ? (Wonder)(1 + other.Next(Wonders - 1)) : Wonder.None;
            p.dusk = kind == PlanetKind.Glow ? O(0.75f, 1f) : other.Next(5) == 0 && p.air > 0.25f ? O(0.4f, 0.9f) : 0f;
            return p;
        }

        /// What the great thing there is called.
        public static string Called(Wonder w) => w switch { Wonder.Floating => "Floating rocks", Wonder.Bones => "A giant's bones", Wonder.Ruins => "Old ruins", Wonder.Geysers => "Geysers", Wonder.Great => "The great growth", Wonder.Lights => "Threads of light", _ => "" };

        public PlanetPlan Ring(float from, float to, Color one, Color two) { (ringFrom, ringTo, ringOne, ringTwo) = (from, to, one, two); return this; }
    }
}

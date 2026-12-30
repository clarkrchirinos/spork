using UnityEngine;

namespace Spork.SpaceStage
{
    /// What a planet is made of, and what its land is shaped like.
    public enum PlanetKind { Sea, Desert, Ice, Ash, Moss, Crystal, Salt, Storm, Hollow, Reef, Amber, Rock }
    public enum Landform { Islands, Canyons, Terraces, Craters, Arches, Dunes, Needles, Plateaus }

    /// One planet (or moon) as it is before anybody changes it. The same number always gives the same one.
    public class PlanetPlan
    {
        public const int Kinds = 12, Forms = 8;

        public int star, index;
        public string name = "";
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

        /// How the shader draws the ground (see Globe.shader).
        public int Style => kind switch { PlanetKind.Crystal => 1, PlanetKind.Salt => 2, PlanetKind.Storm => 3, PlanetKind.Hollow => 4, PlanetKind.Reef => 5, PlanetKind.Moss => 6, PlanetKind.Amber => 7, _ => 0 };
        public bool Moon => moonOf >= 0;
        /// In a word or two.
        public string About => home ? "your world" : (Moon ? "moon, " : "") + kind switch
        {
            PlanetKind.Sea => "sea", PlanetKind.Desert => "desert", PlanetKind.Ice => "ice", PlanetKind.Ash => "ash and fire", PlanetKind.Moss => "moss", PlanetKind.Crystal => "crystal",
            PlanetKind.Salt => "salt", PlanetKind.Storm => "storms", PlanetKind.Hollow => "hollow", PlanetKind.Reef => "reef", PlanetKind.Amber => "amber", _ => "bare rock",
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
                default:
                    Ground(C(0.2f, 0.19f, 0.22f), C(0.44f, 0.42f, 0.44f), C(0.68f, 0.66f, 0.64f), C(0.7f, 0.75f, 0.9f), 0f, 0.3f, 0f);
                    break;
            }
            p.life = kind == PlanetKind.Moss || kind == PlanetKind.Reef ? 0.8f : kind == PlanetKind.Sea ? 0.6f : 0f;
            // Each its own shade: the whole of it a little further round the color wheel, and its high ground further still.
            float turn = R(-0.045f, 0.045f), more = R(-0.07f, 0.07f), rich = R(0.85f, 1.15f);
            // Crystal, storms and fire come in quite different colors.
            float[] families = kind switch
            {
                PlanetKind.Crystal => new[] { 0f, 0.14f, -0.24f, -0.38f },
                PlanetKind.Storm => new[] { 0f, -0.12f, 0.44f, 0.62f, 0.27f },
                PlanetKind.Ash => new[] { 0f, 0f, 0.53f, 0.7f, 0.32f },
                PlanetKind.Ice => new[] { 0f, 0f, 0.17f, -0.14f },
                _ => null,
            };
            if (families != null) turn += families[dice.Next(families.Length)];
            Color Dye(Color c, float by) { Color.RGBToHSV(c, out float h, out float s, out float v); var o = Color.HSVToRGB(Mathf.Repeat(h + by, 1f), Mathf.Clamp01(s * rich), v, true); o.a = c.a; return o; }
            (p.low, p.mid, p.high, p.sea, p.sky) = (Dye(p.low, turn), Dye(p.mid, turn), Dye(p.high, turn + more), Dye(p.sea, turn * 0.6f), Dye(p.sky, turn));
            if (families != null) p.glow = Dye(p.glow, turn);
            return p;
        }

        public PlanetPlan Ring(float from, float to, Color one, Color two) { (ringFrom, ringTo, ringOne, ringTwo) = (from, to, one, two); return this; }
    }
}

using UnityEngine;

namespace Spork.Gameplay
{
    /// One layer of water the cell swims up through. Each has its own colours.
    public struct Zone
    {
        public string name;
        public Color water, sky, equator, ground;
        /// Big dark shapes far below, and soft patches of light.
        public Color dark, light;
        public Color mote;
    }

    /// The cell stage is split into zones along the progress bar. Reaching the next quarter makes the cell
    /// swim up into the next zone.
    public static class Zones
    {
        static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        public static readonly Zone[] All =
        {
            new Zone { name = "Tide pool", water = C(0.07f, 0.36f, 0.5f), sky = C(0.6f, 0.84f, 0.92f), equator = C(0.3f, 0.58f, 0.64f), ground = C(0.1f, 0.26f, 0.32f),
                dark = C(0.01f, 0.14f, 0.22f, 0.6f), light = C(0.45f, 0.82f, 0.88f, 0.22f), mote = C(0.7f, 1.05f, 1f) },
            new Zone { name = "Sunlit shallows", water = C(0.14f, 0.52f, 0.6f), sky = C(0.88f, 0.97f, 0.88f), equator = C(0.42f, 0.72f, 0.7f), ground = C(0.15f, 0.35f, 0.36f),
                dark = C(0.03f, 0.24f, 0.3f, 0.5f), light = C(0.95f, 0.98f, 0.75f, 0.24f), mote = C(1.15f, 1.12f, 0.85f) },
            new Zone { name = "Kelp drift", water = C(0.07f, 0.38f, 0.32f), sky = C(0.62f, 0.88f, 0.68f), equator = C(0.28f, 0.6f, 0.48f), ground = C(0.08f, 0.24f, 0.2f),
                dark = C(0.01f, 0.15f, 0.11f, 0.6f), light = C(0.55f, 0.9f, 0.55f, 0.2f), mote = C(0.85f, 1.15f, 0.7f) },
            new Zone { name = "Open blue", water = C(0.04f, 0.19f, 0.42f), sky = C(0.55f, 0.72f, 0.98f), equator = C(0.22f, 0.42f, 0.7f), ground = C(0.04f, 0.12f, 0.25f),
                dark = C(0.0f, 0.05f, 0.15f, 0.65f), light = C(0.4f, 0.62f, 1f, 0.2f), mote = C(0.7f, 0.85f, 1.35f) },
        };

        /// Which zone a point on the progress bar belongs to.
        public static int At(float progress) => Mathf.Clamp(Mathf.FloorToInt(progress * All.Length), 0, All.Length - 1);
    }
}

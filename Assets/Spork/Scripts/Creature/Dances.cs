using UnityEngine;

namespace Spork.Creature
{
    /// The dances round the fire: one for each member a tribe can have, so no two do the same. Real dance moves, and silly
    /// ones made up for Spork. Each goes by the beat of the song and starts over after 8 beats.
    public static class Dances
    {
        /// A moment of a dance. shift: how far it moves (up: as a share of its height). turn: degrees (nose down, round, tipping
        /// to its left). size: squashed or stretched. The arms: 0 hanging, 1 up. The feet of each side: lifted this much, and
        /// put forward (or back) this much, as a share of its height.
        public struct Pose
        {
            public Vector3 shift, turn, size;
            public float leftArm, rightArm, leftLift, rightLift, leftOut, rightOut;
        }

        public static readonly string[] Names =
        {
            "Twist", "Robot", "Worm", "Backslide", "Headbang", "High kicks", "Back spin", "Pirouette", "Disco point", "Running step", "Side step",
            "Corkscrew", "Jelly wobble", "Tail chase", "Popcorn", "Wind-up toy", "Big flop", "Backflip", "Mighty stomp", "Snake sway",
        };
        public static int Count => Names.Length;
        public const float Beats = 8f;
        /// The one that walks forward but slides backwards.
        public const int Backslide = 3;

        static float Sin(float beats) => Mathf.Sin(beats * Mathf.PI);
        /// 0 to 1 while x goes from a to b, softly.
        static float Ease(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
        /// A jump: up and down again between a and b.
        static float Hop(float a, float b, float x) => x <= a || x >= b ? 0f : Mathf.Sin((x - a) / (b - a) * Mathf.PI);

        public static Pose At(int dance, float beat)
        {
            float b = Mathf.Repeat(beat, Beats), one = b % 1f, two = b % 2f, four = b % 4f;
            float s = Sin(b), hop = Mathf.Abs(s);
            // On this beat it is the left side's turn, on the next the right one's.
            bool left = two < 1f;
            var p = new Pose { size = Vector3.one };
            void Arms(float l, float r) { p.leftArm = l; p.rightArm = r; }
            switch (((dance % Count) + Count) % Count)
            {
                case 0: // Twist: hips one way and back, sinking lower and coming up again.
                    p.turn = new Vector3(-34f, 42f * s, 12f * s);
                    float low = 1f - 0.2f * (0.5f - 0.5f * Mathf.Cos(b / 8f * 2f * Mathf.PI));
                    p.size = new Vector3(1f, low, 1f);
                    Arms(0.45f + 0.25f * s, 0.45f - 0.25f * s);
                    break;
                case 1: // Robot: from one stiff pose to the next, with a little jerk.
                    int k = Mathf.FloorToInt(b);
                    float jerk = Ease(0f, 0.16f, one);
                    float[] yaws = { 0f, 55f, 55f, -55f, -55f, 0f, 35f, -35f }, tips = { 0f, 0f, 22f, 22f, -22f, -22f, 0f, 0f }, ls = { 0f, 0.6f, 0.6f, 0f, 0f, 0.9f, 0.3f, 0.6f }, rs = { 0.6f, 0f, 0.9f, 0.6f, 0.3f, 0f, 0.9f, 0f };
                    int was = (k + 7) % 8;
                    p.turn = new Vector3(0f, Mathf.Lerp(yaws[was], yaws[k], jerk), Mathf.Lerp(tips[was], tips[k], jerk));
                    Arms(Mathf.Lerp(ls[was], ls[k], jerk), Mathf.Lerp(rs[was], rs[k], jerk));
                    break;
                case 2: // Worm: nose down, tail down, and so along the ground.
                    p.turn = new Vector3(34f * s, 0f, 0f);
                    p.shift = new Vector3(0f, 0.12f * Mathf.Abs(Mathf.Cos(b * Mathf.PI)), 0.35f * Mathf.Sin(b / 4f * Mathf.PI));
                    p.size = new Vector3(1.05f, 0.8f, 1.05f);
                    break;
                case Backslide: // Backslide: it walks forward but slides back, then hops to where it was.
                    float back = b < 6f ? b / 6f : 1f - Ease(6f, 7.4f, b);
                    p.shift = new Vector3(0f, 0.35f * Hop(6f, 7.4f, b), 0.3f - 0.75f * back);
                    p.turn = new Vector3(-6f, 0f, 0f);
                    p.leftOut = 0.28f * Sin(b); p.rightOut = -p.leftOut;
                    p.leftLift = 0.1f * Mathf.Max(0f, Mathf.Cos(b * Mathf.PI)); p.rightLift = 0.1f * Mathf.Max(0f, -Mathf.Cos(b * Mathf.PI));
                    Arms(0.25f + 0.2f * s, 0.25f - 0.2f * s);
                    break;
                case 4: // Headbang: the whole front goes, twice as wild at the end.
                    p.turn = new Vector3((b < 6f ? 24f : 32f) * Sin(b * (b < 6f ? 1f : 2f)), 0f, 0f);
                    Arms(0.7f, 0.7f);
                    break;
                case 5: // High kicks: left, right, with a hop each time.
                    p.shift.y = 0.16f * hop;
                    p.turn = new Vector3(-42f, left ? -10f * hop : 10f * hop, left ? -10f * hop : 10f * hop);
                    if (left) { p.leftLift = 0.6f * hop; p.leftOut = 0.7f * hop; } else { p.rightLift = 0.6f * hop; p.rightOut = 0.7f * hop; }
                    Arms(0.55f, 0.55f);
                    break;
                case 6: // Back spin: down on its back, round and round, and up again.
                    float over = Ease(1f, 2f, b) - Ease(6.5f, 7.5f, b);
                    p.turn = new Vector3(0f, 1080f * Ease(1f, 7.5f, b), 180f * over);
                    p.shift.y = 0.3f * (Hop(1f, 2f, b) + Hop(6.5f, 7.5f, b)) + 0.03f * over;
                    p.leftOut = 0.3f * over * Sin(b * 2f); p.rightOut = -p.leftOut;
                    Arms(0.5f * over, 0.5f * over);
                    break;
                case 7: // Pirouette: up on its hind legs, and round.
                    float up = Ease(0f, 1f, b) - Ease(6.8f, 7.8f, b);
                    p.turn = new Vector3(-62f * up, 720f * Ease(1f, 6.8f, b), 0f);
                    p.shift.y = 0.05f * hop * up;
                    Arms(up, up);
                    break;
                case 8: // Disco point: up to the right, down to the left, with a swing of the hips.
                    float side = Mathf.Lerp(-1f, 1f, two < 1f ? Ease(0f, 0.35f, two) : 1f - Ease(1f, 1.35f, two));
                    p.turn = new Vector3(-46f, 34f * side, 22f * side);
                    Arms(side > 0f ? side : 0f, side < 0f ? -side : 0f);
                    p.shift.y = 0.05f * hop;
                    break;
                case 9: // Running step: running as fast as it can without getting anywhere.
                    float run = Sin(b * 2f);
                    p.shift.y = 0.08f * Mathf.Abs(run);
                    p.turn = new Vector3(10f, 0f, 5f * run);
                    p.leftOut = 0.4f * run; p.rightOut = -0.4f * run;
                    p.leftLift = 0.3f * Mathf.Max(0f, Mathf.Cos(b * 2f * Mathf.PI)); p.rightLift = 0.3f * Mathf.Max(0f, -Mathf.Cos(b * 2f * Mathf.PI));
                    Arms(0.4f + 0.3f * run, 0.4f - 0.3f * run);
                    break;
                case 10: // Side step: two to the left, two to the right.
                    float wave = Mathf.Sin(b / 4f * 2f * Mathf.PI);
                    p.shift = new Vector3(0.28f * wave, 0.09f * hop, 0f);
                    p.turn = new Vector3(0f, 12f * wave, -13f * Mathf.Cos(b / 4f * 2f * Mathf.PI));
                    p.leftLift = left ? 0.18f * hop : 0f; p.rightLift = left ? 0f : 0.18f * hop;
                    Arms(0.35f + 0.35f * wave, 0.35f - 0.35f * wave);
                    break;
                case 11: // Corkscrew: a crouch, and up in the air like a screw.
                    float dip = Hop(0f, 1.6f, four);
                    p.size = new Vector3(1f + 0.12f * dip, 1f - 0.3f * dip, 1f + 0.12f * dip);
                    p.shift.y = 1.1f * Hop(1.5f, 3.5f, four);
                    p.turn = new Vector3(-30f * Hop(1.5f, 3.5f, four), 0f, 360f * Ease(1.5f, 3.4f, four));
                    Arms(Hop(1.5f, 3.5f, four), Hop(1.5f, 3.5f, four));
                    break;
                case 12: // Jelly wobble: tall and thin, flat and wide.
                    p.size = new Vector3(1f - 0.26f * s, 1f + 0.38f * s, 1f - 0.18f * s);
                    p.turn = new Vector3(0f, 0f, 9f * Sin(b * 2f));
                    Arms(0.5f + 0.5f * s, 0.5f + 0.5f * s);
                    break;
                case 13: // Tail chase: round after its own tail, then the other way.
                    float round = b < 4f ? Ease(0f, 3.7f, b) : 1f - Ease(4f, 7.7f, b), spin = 720f * round;
                    p.turn = new Vector3(6f, spin, 12f * (b < 4f ? 1f : -1f) * Hop(0f, 3.7f, four));
                    p.shift = new Vector3(Mathf.Sin(spin * Mathf.Deg2Rad), 0f, Mathf.Cos(spin * Mathf.Deg2Rad) - 1f) * 0.2f;
                    p.shift.y = 0.07f * Mathf.Abs(Sin(b * 2f));
                    p.leftOut = 0.3f * Sin(b * 2f); p.rightOut = -p.leftOut;
                    break;
                case 14: // Popcorn: small hops, and now and then a very big one, a quarter round each time.
                    bool big = b >= 3f && b < 4f || b >= 7f;
                    p.shift.y = (big ? 0.85f : 0.2f) * hop;
                    p.turn = new Vector3(0f, 90f * (Mathf.Floor(b) + Ease(0.1f, 0.9f, one)), big ? 14f * hop : 0f);
                    if (big) Arms(hop, hop);
                    p.size = Vector3.one + new Vector3(0.1f, -0.16f, 0.1f) * (1f - Mathf.Min(1f, hop * 2.5f));
                    break;
                case 15: // Wind-up toy: it runs down, slower and lower, and is wound up again.
                    float wound = 1f - Ease(0f, 6f, b) + Ease(6.8f, 7.4f, b);
                    p.turn = new Vector3(18f * (1f - wound), 22f * Mathf.Sin(20f * (b - b * b / 16f)) * wound, 0f);
                    p.size = new Vector3(1f, 0.74f + 0.26f * wound, 1f);
                    p.shift.y = 0.45f * Hop(6.9f, 7.9f, b);
                    Arms(0.8f * wound * (0.5f + 0.5f * Mathf.Sin(20f * (b - b * b / 16f))), 0.8f * wound * (0.5f - 0.5f * Mathf.Sin(20f * (b - b * b / 16f))));
                    break;
                case 16: // Big flop: it sways, falls over like a tree, lies there kicking, and jumps up.
                    float down = Ease(2f, 3f, b) - Ease(6f, 6.8f, b);
                    p.turn = new Vector3(0f, 0f, b < 2f ? 12f * Sin(b) : 88f * down);
                    p.shift.y = 0.12f * Hop(3f, 3.5f, b) + 0.6f * Hop(6f, 7.4f, b);
                    p.leftOut = b > 3f && b < 6f ? 0.3f * Sin(b * 2f) : 0f; p.rightOut = -p.leftOut;
                    Arms(down * 0.9f, down * 0.9f);
                    break;
                case 17: // Backflip: two bounces, and over.
                    p.shift.y = four < 2f ? 0.14f * hop : 1.15f * Hop(2.2f, 3.7f, four);
                    p.turn = new Vector3(-360f * Ease(2.3f, 3.6f, four), 0f, 0f);
                    p.size = new Vector3(1f, 1f - 0.22f * (Hop(1.7f, 2.3f, four) + Hop(3.6f, 4f, four)), 1f);
                    Arms(Hop(2f, 3.8f, four), Hop(2f, 3.8f, four));
                    break;
                case 18: // Mighty stomp: up on its hind legs, and down with a thump.
                    float rear = two < 1.5f ? Ease(0f, 1.2f, two) : 1f - Ease(1.5f, 1.8f, two);
                    p.turn = new Vector3(-48f * rear, 0f, (b % 4f < 2f ? 10f : -10f) * rear);
                    p.size = new Vector3(1f, 1f - 0.2f * Hop(1.75f, 2f, two) - 0.14f * (1f - Ease(0f, 0.25f, two)), 1f);
                    Arms(b % 4f < 2f ? rear : 0.3f * rear, b % 4f < 2f ? 0.3f * rear : rear);
                    break;
                default: // Snake sway: slow and smooth, in a figure of eight.
                    float slow = b / 8f * 2f * Mathf.PI;
                    p.turn = new Vector3(-48f + 14f * Mathf.Sin(slow * 2f), 34f * Mathf.Sin(slow), 20f * Mathf.Sin(slow + 0.8f));
                    p.shift = new Vector3(0.18f * Mathf.Sin(slow), 0f, 0.1f * Mathf.Sin(slow * 2f));
                    Arms(0.5f + 0.4f * Mathf.Sin(slow * 2f), 0.5f + 0.4f * Mathf.Sin(slow * 2f + 1.6f));
                    break;
            }
            return p;
        }
    }
}

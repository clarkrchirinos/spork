using Spork.Creature;
using UnityEngine;

namespace Spork.CreatureStage
{
    public enum SocialMove { None = 0, Sing = 1, Dance = 2, Pose = 3 }

    /// Making friends with one creature: it does a move (Sing, Dance or Pose) and the player copies it by pressing the
    /// same key (1, 2 or 3) before its ring closes. A right copy fills the friendship bar (more with good parts for that
    /// move), a wrong key or a miss lowers it. A full bar makes a friend; an empty bar, or walking away, and it loses
    /// interest for a while.
    public class Friendship
    {
        public WildCreature with;
        /// The friendship bar, 0..1.
        public float bar;
        /// The move it's doing now for the player to copy (None between moves), and how long the player has had.
        public SocialMove asked;
        public float askedFor;
        float gapLeft;
        int turn;
        public bool Active => with != null;

        public const float StartBar = 0.25f, Window = 2.2f, Gap = 1.1f;
        public const float BaseGain = 0.16f, SkillGain = 0.1f, PackGain = 0.04f, WrongLoss = 0.15f, MissLoss = 0.12f;
        /// Walking further than this from it ends it; then it won't try again for this long.
        public const float WalkAway = 12f, Cooldown = 30f;

        public enum Result { Going, Friend, LostInterest }

        public static string Name(SocialMove m) => m == SocialMove.Sing ? "Sing" : m == SocialMove.Dance ? "Dance" : m == SocialMove.Pose ? "Pose" : "";

        /// How good the creature is at a move: its parts' sing, dance or pose numbers.
        public static float Skill(CreatureStats s, SocialMove m) => m == SocialMove.Sing ? s.sing : m == SocialMove.Dance ? s.dance : m == SocialMove.Pose ? s.pose : 0f;

        /// How much a right copy fills the bar for this player (good parts for the move fill it faster).
        /// Each pack friend joining in adds PackGain.
        public static float Gain(CreatureStats s, SocialMove m, int pack = 0) => BaseGain + SkillGain * Mathf.Min(2f, Skill(s, m)) + PackGain * Mathf.Clamp(pack, 0, Wildlife.MaxPack);

        public void Begin(WildCreature w)
        {
            with = w;
            bar = StartBar;
            asked = SocialMove.None;
            gapLeft = Gap;
            turn = 0;
        }

        public void End()
        {
            if (with != null && with.state == WildCreature.State.Social) with.state = WildCreature.State.Wander;
            if (with != null) with.body.move = 0;
            with = null;
            asked = SocialMove.None;
        }

        /// One step: pressed is the move key the player pressed this step (None if none).
        public Result Step(float dt, SocialMove pressed, CreatureStats player, Vector3 playerAt, int pack = 0)
        {
            if (with == null) return Result.LostInterest;
            var d = playerAt - with.Position; d.y = 0f;
            if (d.magnitude > WalkAway || !with.Awake) return Result.LostInterest;

            if (asked == SocialMove.None)
            {
                gapLeft -= dt;
                with.body.move = 0;
                if (gapLeft <= 0f) Ask();
                // Pressing between moves does nothing.
                return Result.Going;
            }

            askedFor += dt;
            if (pressed != SocialMove.None)
            {
                if (pressed == asked) bar += Gain(player, asked, pack);
                else bar -= WrongLoss;
                Next();
            }
            else if (askedFor >= Window)
            {
                bar -= MissLoss;
                Next();
            }
            if (bar >= 1f) { bar = 1f; return Result.Friend; }
            if (bar <= 0f) { bar = 0f; return Result.LostInterest; }
            return Result.Going;
        }

        void Ask()
        {
            // Each creature has its own order of moves, so it isn't the same every time.
            asked = MoveAt(with.seed, turn);
            askedFor = 0f;
            turn++;
            with.body.move = (int)asked;
            with.body.moveTime = 0f;
        }

        /// The move a creature with this seed asks for on a turn: every three turns it does all three, in an order that
        /// keeps changing.
        public static SocialMove MoveAt(int seed, int turn)
        {
            var r = new System.Random(seed * 977 + turn / 3 * 131);
            int a = r.Next(3), b = (a + 1 + r.Next(2)) % 3;
            int pick = turn % 3 == 0 ? a : turn % 3 == 1 ? b : 3 - a - b;
            return (SocialMove)(pick + 1);
        }

        void Next()
        {
            asked = SocialMove.None;
            gapLeft = Gap;
        }

        /// How much of the ring is left (1 just asked, 0 closed).
        public float RingLeft => asked == SocialMove.None ? 0f : Mathf.Clamp01(1f - askedFor / Window);
    }
}

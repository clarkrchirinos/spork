using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// V: you punch out in front of you, gun or no gun. It hurts, shoves whoever it meets back, and knocks shields aside.
    public class Punch
    {
        /// From one punch to the next; when in it the fist lands; how far it gets (from you to their edge), and what it does.
        public const float Gap = 0.6f, Lands = 0.13f, Gets = 1.9f, Hurts = 40f, HalfWidth = 48f;

        readonly WarStageGame game;
        /// Since the last one began; how many there were, and how many met something.
        public float since = 9f;
        public int thrown, landed;
        bool done = true;
        /// Your hand is busy with it.
        public bool Busy => since < 0.45f;
        /// It is the fist that hits now, not a shot.
        public bool Striking { get; private set; }

        public Punch(WarStageGame g) { game = g; }

        /// How far the fist is out: a little back first, then quickly forward, and slower home.
        public float Out => since > 0.45f ? 0f : since < 0.06f ? -0.35f * since / 0.06f : since < Lands ? Mathf.Lerp(-0.35f, 1f, (since - 0.06f) / (Lands - 0.06f)) : 1f - Mathf.SmoothStep(0f, 1f, (since - Lands - 0.05f) / 0.27f);

        public void Step(float dt)
        {
            var p = game.player;
            since += dt;
            if (p.punchPressed && since >= Gap && p.Able) { since = 0f; done = false; thrown++; }
            p.punchPressed = false;
            if (done || since < Lands) return;
            done = true;
            Land();
        }

        void Land()
        {
            var p = game.player;
            Vector3 eye = p.Eye, ahead = p.Look * Vector3.forward;
            // Whoever is nearest in front of you; else what you look at: a target, a jar, a gate.
            Soldier who = null;
            float best = float.MaxValue;
            foreach (var s in game.camps.Hittable)
            {
                if (!s.Standing || s.limping) continue;
                var to = Vector3.ProjectOnPlane(s.at - p.transform.position, Vector3.up);
                float off = to.magnitude;
                if (off > Gets + s.wide || off >= best || Mathf.Abs(s.at.y - p.transform.position.y) > 1.7f) continue;
                if (off > 0.7f && Vector3.Angle(Quaternion.Euler(0f, p.yaw, 0f) * Vector3.forward, to) > HalfWidth || !Soldier.Clear(game, eye, s.Middle)) continue;
                (best, who) = (off, s);
            }
            Striking = true;
            try
            {
                IHittable met = who;
                Vector3 at = who != null ? who.Middle + Vector3.ProjectOnPlane(eye - who.Middle, Vector3.up).normalized * who.wide * 0.8f : eye;
                if (met == null) met = Shooting.Trace(game, eye, ahead, Gets, out at);
                if (met == null)
                {
                    // (A wall, a trunk: a little dust.)
                    if ((at - eye).magnitude < Gets - 0.1f) game.look.puffs.Burst(at, 0.06f, 5, 0.9f, 0.4f, 0.12f, LandLook.Dust(at, 0.4f), 3f);
                    return;
                }
                landed++;
                p.kick += 1.4f;
                game.look.puffs.Burst(at, 0.1f, 9, 2.2f, 0.35f, 0.16f, new Color(1f, 0.95f, 0.82f, 0.75f), 2f);
                bool counts = met.Hit(Hurts, p.transform.position, at);
                if (who != null) who.Shove(p.transform.position);
                if (counts) game.hud.Struck(Hurts);
            }
            finally { Striking = false; }
        }
    }
}

using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// V: you punch out in front of you, gun or no gun. It hurts, shoves whoever it meets back, and knocks shields aside. It
    /// goes straight out.
    public class Punch
    {
        /// From one punch to the next; when in it the fist lands; how far it gets (from you to their edge), and what it does.
        public const float Gap = 0.6f, Lands = 0.13f, Gets = 1.9f, Hurts = 40f, HalfWidth = 48f;
        /// How long the fist stays where it met something, and for how long somebody sees stars.
        public const float Sticks = 0.07f, Dizzy = 1.5f;
        const float Pull = 0.055f;

        readonly WarStageGame game;
        /// Since the last one began; how many there were, and how many met something.
        public float since = 9f;
        public int thrown, landed;
        bool done = true;
        float stuck, met = 9f, dizzy;
        int rushed;
        Transform stars;
        Soldier hit;
        /// Your hand is busy with it.
        public bool Busy => since < 0.45f;
        /// It is the fist that hits now, not a shot.
        public bool Striking { get; private set; }

        public Punch(WarStageGame g) { game = g; }

        /// How far the fist is out: a little back first, then quickly forward, and slower home.
        public float Out
        {
            get
            {
                if (since > 0.45f) return 0f;
                if (since < Pull) return -0.35f * Mathf.Sin(since / Pull * Mathf.PI * 0.5f);
                // (Quicker and quicker until it lands.)
                if (since < Lands) { float k = (since - Pull) / (Lands - Pull); return Mathf.Lerp(-0.35f, 1f, k * k * (2f - k)); }
                return 1f - Mathf.SmoothStep(0f, 1f, (since - Lands - 0.05f) / 0.27f);
            }
        }

        /// Where the fist is, seen from your eyes: it comes from right below them and goes straight ahead, never to the side.
        public Vector3 Place => new Vector3(0f, -0.17f, Mathf.Lerp(Near, Far, Mathf.Clamp01(Out)));
        /// How far before your eyes it begins (still out of view) and ends.
        public const float Near = 0.12f, Far = 0.92f;
        /// The fist is out. (Before that the hand lets go of the gun, and afterwards it takes hold of it again.)
        public bool FistOut => since >= Pull && Busy;
        /// How far that hand is from the gun: 0 on it, 1 off it.
        public float Off => since < Pull ? since / Pull : Busy ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (since - 0.45f) / 0.15f);

        /// The view goes along with it a little, and is shaken when it lands (degrees: down, round, tipping).
        public Vector3 Jolt => new Vector3(1.4f, 0f, -1.2f) * Out + Mathf.Exp(-13f * met) * new Vector3(-2.2f * Mathf.Cos(met * 46f), 0.9f * Mathf.Sin(met * 57f), 2f * Mathf.Sin(met * 40f + 0.6f));
        /// You see a little more while it flies, and a little less when it lands.
        public float Wide => 3.5f * Mathf.Clamp01(Out) - 6f * Mathf.Exp(-16f * met);
        /// The ball gets longer as it flies, and flat when it lands (to the sides, and ahead).
        public Vector2 Shape
        {
            get
            {
                float flat = Mathf.Exp(-15f * met) * Mathf.Cos(met * 34f), fast = since > Pull && since < Lands ? Mathf.Sin((since - Pull) / (Lands - Pull) * Mathf.PI) : 0f;
                return new Vector2(1f + 0.2f * flat - 0.07f * fast, 1f - 0.27f * flat + 0.2f * fast);
            }
        }

        public void Step(float dt)
        {
            var p = game.player;
            met += dt;
            Shown(dt);
            if (stuck > 0f) { stuck -= dt; p.punchPressed = false; return; }
            since += dt;
            if (p.punchPressed && since >= Gap && p.Able)
            {
                since = 0f;
                rushed = 0;
                done = false;
                thrown++;
            }
            p.punchPressed = false;
            if (rushed < 2 && since > Pull + 0.02f + 0.03f * rushed && game.hands.grip != GunHands.Grip.Shoulder)
            {
                rushed++;
                game.sparks.Rush(game.hands.transform.TransformPoint(Place), game.hands.transform.forward, Fist.Size);
            }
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
                var puffs = game.look.puffs;
                if (met == null)
                {
                    // (A wall, a trunk: a little dust.)
                    if ((at - eye).magnitude >= Gets - 0.1f) return;
                    game.noises.Play(Noise.Punch, null, 0.7f);
                    puffs.Burst(at, 0.06f, 7, 1.1f, 0.45f, 0.14f, LandLook.Dust(at, 0.4f), 3f);
                    return;
                }
                landed++;
                game.noises.Play(Noise.Punch);
                stuck = Sticks;
                this.met = 0f;
                p.kick += 1.4f;
                // Light bursts out from behind your fist, where it touches.
                var hands = game.hands.transform;
                var seen = hands.TransformPoint(new Vector3(0f, Place.y, Far + Fist.Size * 0.6f));
                game.sparks.Smack(seen, (seen - game.cam.transform.position).normalized, 1f);
                puffs.Add(seen, Vector3.zero, 0.11f, 0.3f, 0.62f, new Color(1f, 0.9f, 0.62f, 0.85f), 0f, 1f);
                for (int i = 0; i < 10; i++)
                {
                    var out_ = hands.right * Mathf.Cos(i * 0.628f) + hands.up * Mathf.Sin(i * 0.628f);
                    puffs.Add(seen + out_ * 0.12f, out_ * puffs.R(1.2f, 2.4f) - ahead * 0.3f, puffs.R(0.25f, 0.45f), 0.06f, puffs.R(0.16f, 0.26f), new Color(1f, 0.96f, 0.88f, 0.42f), 3f);
                }
                bool counts = met.Hit(Hurts, p.transform.position, at);
                if (who != null)
                {
                    who.Shove(p.transform.position);
                    hit = who;
                    dizzy = Dizzy;
                    // (Its feet drag through the sand.)
                    for (int i = 0; i < 7; i++) puffs.Add(who.at + Random.insideUnitSphere * 0.4f, Vector3.ProjectOnPlane(ahead, Vector3.up) * puffs.R(0.5f, 2.4f) + Vector3.up * puffs.R(0.2f, 0.9f), puffs.R(0.4f, 0.8f), 0.16f, 0.34f, LandLook.Dust(who.at, 0.4f));
                }
                if (counts) game.hud.Struck(Hurts);
            }
            finally { Striking = false; }
        }

        /// The stars.
        void Shown(float dt)
        {
            dizzy -= dt;
            bool on = dizzy > 0f && hit != null && hit.gameObject.activeInHierarchy;
            if (on && stars == null) stars = Fist.Stars(game.transform);
            if (stars == null) return;
            if (stars.gameObject.activeSelf != on) stars.gameObject.SetActive(on);
            if (!on) return;
            // (Round its head, also when it lies down.)
            var head = hit.body.MouthPoint;
            float size = Mathf.Clamp01(dizzy / 0.3f) * Mathf.Clamp01((Dizzy - dizzy) / 0.12f);
            for (int i = 0; i < stars.childCount; i++)
            {
                float a = (Dizzy - dizzy) * 5.5f + i * Mathf.PI * 0.5f;
                var s = stars.GetChild(i);
                s.position = head + new Vector3(Mathf.Cos(a) * 0.52f, 0.42f + 0.07f * Mathf.Sin(a * 2f), Mathf.Sin(a) * 0.52f);
                s.rotation = Quaternion.LookRotation(s.position - game.cam.transform.position) * Quaternion.Euler(0f, 0f, a * 40f);
                s.localScale = Vector3.one * (0.8f * size);
            }
        }
    }
}

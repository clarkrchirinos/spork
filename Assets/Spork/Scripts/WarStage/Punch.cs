using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// V: you punch out in front of you, gun or no gun. It hurts, shoves whoever it meets back, and knocks shields aside. Three
    /// swings in turn: straight, round from the side, and up from below.
    public class Punch
    {
        /// From one punch to the next; when in it the fist lands; how far it gets (from you to their edge), and what it does.
        public const float Gap = 0.6f, Lands = 0.13f, Gets = 1.9f, Hurts = 40f, HalfWidth = 48f;
        /// How long the fist stays where it met something, and for how long somebody sees stars.
        public const float Sticks = 0.07f, Dizzy = 1.5f;
        const float Pull = 0.055f;
        public enum Swing { Straight, Round, Up }

        readonly WarStageGame game;
        /// Since the last one began; how many there were, and how many met something.
        public float since = 9f;
        public int thrown, landed;
        public Swing swing;
        bool done = true;
        float stuck, flashed = 9f, dizzy;
        Transform flash, stars;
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

        /// Beside the straight way to where it lands (in your view): from the side, or from below.
        public Vector3 Aside
        {
            get
            {
                if (since > 0.45f) return Vector3.zero;
                float k = since < Lands ? 1f - Mathf.Clamp01(since / Lands) : 0f, home = since < Lands ? 0f : Mathf.Sin(Mathf.Clamp01((since - Lands) / 0.32f) * Mathf.PI);
                return swing switch
                {
                    Swing.Round => new Vector3(-0.62f * k + 0.2f * home, 0.05f * k, -0.05f * home),
                    Swing.Up => new Vector3(-0.1f * k, -0.55f * k + 0.2f * home, 0f),
                    _ => new Vector3(-0.1f * k, -0.06f * k - 0.05f * home, 0f),
                };
            }
        }

        /// How the fist is turned (in your view): it screws itself in.
        public Quaternion Turn
        {
            get
            {
                float k = Mathf.Clamp01(Out);
                return swing switch
                {
                    Swing.Round => Quaternion.Euler(14f, Mathf.Lerp(-10f, 26f, k), Mathf.Lerp(-10f, -16f, k)),
                    Swing.Up => Quaternion.Euler(Mathf.Lerp(10f, -34f, k), 6f, 172f),
                    _ => Quaternion.Euler(14f, 4f, Mathf.Lerp(80f, 6f, k)),
                };
            }
        }

        /// The view goes along with it (degrees: down, round, tipping).
        public Vector3 Jolt
        {
            get
            {
                float o = Out;
                return swing switch
                {
                    Swing.Round => new Vector3(0.6f, 3.2f, -3.4f) * o,
                    Swing.Up => new Vector3(-3.4f, 0.4f, 1.2f) * o,
                    _ => new Vector3(1.3f, 1.2f, -1.8f) * o,
                };
            }
        }

        public void Step(float dt)
        {
            var p = game.player;
            Shown(dt);
            if (stuck > 0f) { stuck -= dt; p.punchPressed = false; return; }
            since += dt;
            if (p.punchPressed && since >= Gap && p.Able)
            {
                // (One soon after another is the next swing.)
                swing = thrown > 0 && since < 1.6f ? (Swing)(((int)swing + 1) % 3) : Swing.Straight;
                since = 0f;
                done = false;
                thrown++;
            }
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
                p.kick += 1.4f;
                // What you see of it is where your fist is.
                var lens = game.cam.transform.position;
                var to = game.hands.grip == GunHands.Grip.Shoulder ? ahead : (game.hands.fist.position - lens).normalized;
                var seen = lens + to * 0.62f;
                Flash(seen);
                for (int i = 0; i < 12; i++) puffs.Add(seen, (Random.onUnitSphere - ahead * 0.35f) * puffs.R(2f, 5f), puffs.R(0.18f, 0.4f), 0.013f, 0.004f, new Color(1f, 0.8f, 0.36f, 1f), 5f, 1f);
                puffs.Burst(at, 0.12f, 9, 2.4f, 0.45f, 0.2f, new Color(1f, 0.95f, 0.84f, 0.6f), 2f);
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

        void Flash(Vector3 at)
        {
            flash ??= Fist.Flash(game.transform);
            flash.position = at;
            flash.rotation = Quaternion.LookRotation(at - game.cam.transform.position) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            flashed = 0f;
            Shown(0f);
        }

        /// The flash (over in a moment), and the stars.
        void Shown(float dt)
        {
            flashed += dt;
            dizzy -= dt;
            if (flash != null)
            {
                float k = flashed / 0.17f;
                if (flash.gameObject.activeSelf != k < 1f) flash.gameObject.SetActive(k < 1f);
                if (k < 1f)
                {
                    float grow = 1f - (1f - k) * (1f - k);
                    flash.GetChild(0).localScale = Vector3.one * (Mathf.Lerp(0.35f, 0.95f, grow) * (1f - k * k));
                    flash.GetChild(1).localScale = Vector3.one * (Mathf.Lerp(0.5f, 0.9f, grow) * (1f - k));
                    flash.GetChild(2).localScale = Vector3.one * Mathf.Lerp(0.25f, 1.25f, grow);
                }
            }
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

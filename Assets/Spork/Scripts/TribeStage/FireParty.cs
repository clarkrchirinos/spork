using System.Collections.Generic;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Menu;
using UnityEngine;

namespace Spork.TribeStage
{
    /// A dance round the fire: click the fire, and everybody who can comes, makes a ring round it and dances to the song, each
    /// with a dance of its own (see Dances).
    public class FireParty : MonoBehaviour
    {
        /// Beats a second, how long they dance once they are there, how long they wait for the slow ones, and how wide the ring is.
        public const float Tempo = 2f, Lasts = 32f, WaitFor = 8f, MinRing = 4.7f, MaxRing = 5.7f;
        /// The dance goes round in parts of this many beats: on the spot, circle to the left, on the spot, circle to the right.
        const int PartBeats = 8;
        const float CirclePace = 1.5f;

        TribeStageGame game;
        readonly List<Member> dancers = new List<Member>();
        float clock, turned;

        public bool On { get; private set; }
        /// How long the dance itself has been going (0 while they still gather).
        public float Danced { get; private set; }
        public float Beat => Danced * Tempo;
        int Part => Mathf.FloorToInt(Beat / PartBeats) % 4;
        /// Which way the ring goes round now (0: they dance on the spot).
        public int Circling => Danced <= 0f ? 0 : Part == 1 ? 1 : Part == 3 ? -1 : 0;
        /// Which of the Dances this one does: everybody has another one, and other ones the next time.
        public int DanceOf(Member m) => (first + dancers.IndexOf(m) * 7) % Dances.Count;
        /// (Which dance the first one in the ring does.)
        public int first;
        /// The song: "Dancing embers", the user's pick from the sound picker.
        public CreatorMusic music;
        public int Dancers => dancers.FindAll(Has).Count;
        public float Ring => Mathf.Clamp(dancers.Count * 0.3f, MinRing, MaxRing);

        public void Init(TribeStageGame g)
        {
            game = g;
            music = gameObject.AddComponent<CreatorMusic>();
            music.Build(MenuSounds.DanceTuneName, MenuSounds.DanceMusicBase);
            music.isOpen = () => (On && Danced > 0f || game.ending != null && game.ending.Dancing) && !game.Paused;
        }

        /// Is this one dancing? (Whoever is sent away or has to fight leaves the ring.)
        public bool Has(Member m) => On && m.state == Member.State.Working && dancers.Contains(m);

        /// Why nobody can dance now, or null.
        string Not()
        {
            if (game.strangers.tribes.Exists(t => t.Raiding) || game.home.members.Exists(m => m.state == Member.State.Fighting)) return "This is no time to dance!";
            return game.strangers.Feasting != null ? "The feast comes first." : null;
        }

        /// The fire was clicked: they start, or stop.
        public void Click()
        {
            if (On) { Stop(); return; }
            if (Not() is string why) { game.hud.Toast(why, 3f); return; }
            dancers.Clear();
            foreach (var m in game.home.members) if (m.JoinDance()) dancers.Add(m);
            if (dancers.Count == 0) { game.hud.Toast("Nobody can dance right now.", 3f); return; }
            game.orders.Drop();
            // Each takes the place nearest to where it comes from.
            var c = game.home.at;
            dancers.Sort((a, b) => Around(a.Position - c).CompareTo(Around(b.Position - c)));
            // (The ring is turned so that all have the shortest way together.)
            var sum = Vector2.zero;
            for (int i = 0; i < dancers.Count; i++)
            {
                float a = Around(dancers[i].Position - c) - i * Mathf.PI * 2f / dancers.Count;
                sum += new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            turned = Mathf.Atan2(sum.y, sum.x);
            On = true;
            clock = Danced = 0f;
            first = Random.Range(0, Dances.Count);
            game.hud.Toast("Everybody dance!", 3f);
        }

        static float Around(Vector3 d) => Mathf.Atan2(d.z, d.x);

        public void Stop()
        {
            if (!On) return;
            On = false;
            foreach (var m in dancers) m.LeaveDance();
            dancers.Clear();
        }

        /// A dancer's place in the ring at this moment.
        public Vector3 Place(Member m)
        {
            float a = turned + dancers.IndexOf(m) * Mathf.PI * 2f / Mathf.Max(1, dancers.Count);
            var p = game.home.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Ring;
            p.y = Island.Height(p.x, p.z);
            return p;
        }

        public void Step(float dt)
        {
            if (!On) return;
            if (Not() != null || Dancers == 0) { Stop(); return; }
            clock += dt;
            // They begin when all are there, or when the slow ones have had long enough.
            if (Danced <= 0f && clock < WaitFor && dancers.Exists(m => Has(m) && !m.InRing)) return;
            int bar = Mathf.FloorToInt(Beat / 4f);
            // (The song starts at full loudness: its first beat counts.)
            if (Danced <= 0f) music.level = 1f;
            Danced += dt;
            // They keep to the beat that is heard.
            if (music.source.isPlaying) Danced += (Mathf.Repeat(music.source.time - Danced + 0.5f / Tempo, 1f / Tempo) - 0.5f / Tempo) * Mathf.Min(1f, dt * 4f);
            turned += Circling * CirclePace / Ring * dt;
            if (Mathf.FloorToInt(Beat / 4f) != bar) game.look.puffs.Burst(game.home.at + Vector3.up * 1.2f, 0.4f, 14, 2.6f, 0.9f, 0.16f, new Color(1f, 0.72f, 0.25f, 0.9f));
            if (Danced >= Lasts) Stop();
        }
    }

    public partial class Member
    {
        /// It is at its place in the ring round the fire.
        public bool InRing { get; private set; }
        float slide;
        /// Near the fire already, on the last bit to its place: it slips in between the others.
        bool joining;
        public bool InDance => InRing || joining;

        /// Everything else can wait: it comes to dance. False if it can't.
        public bool JoinDance()
        {
            if (!Fit || lost || aboard || state != State.Working && state != State.Ordered) return false;
            if (becoming is Job now)
            {
                Leave();
                village.GiveJob(this, now);
            }
            Leave();
            Stop();
            state = State.Working;
            InRing = joining = false;
            nextLook = 0f;
            return true;
        }

        public void LeaveDance()
        {
            InRing = joining = false;
            body.armReach = 0f;
            if (state != State.Working) return;
            restUntil = clock + 0.3f + seed % 7 * 0.15f;
            // (A chief stays where it is until you send it somewhere.)
            if (chief) Order(Position);
        }

        void StepParty(float dt)
        {
            var party = Game.party;
            var to = party.Place(this);
            float off = Flat(Position, to);
            var was = Position;
            if (!InDance)
            {
                if (off < 1.2f || Flat(was, village.at) < party.Ring + 2.5f) { joining = true; Stop(); }
                else if (!Walking && clock >= nextLook) { nextLook = clock + 1f; GoTo(to); }
                return;
            }
            if (joining)
            {
                // Round the fire, never through it.
                Vector3 a = was - village.at, b = to - village.at;
                a.y = b.y = 0f;
                float pace = Mathf.Max(3f, Speed) * dt;
                if (a.sqrMagnitude < 0.01f) a = b * 0.1f;
                var d = Vector3.RotateTowards(a.normalized, b.normalized, pace / Mathf.Max(2f, a.magnitude), 0f) * Mathf.MoveTowards(a.magnitude, party.Ring, pace);
                transform.position = StepTo(was, new Vector3(village.at.x + d.x, was.y, village.at.z + d.z));
                slide = Flat(was, Position) / Mathf.Max(dt, 1e-4f);
                if (slide > 0.3f) Face(Position + (Position - was).normalized * 2f, dt);
                if (off < 0.4f) { InRing = true; joining = false; }
                return;
            }
            // In the ring it goes along with the others, step by step.
            if (off > 0.05f) transform.position = StepTo(was, Vector3.MoveTowards(was, new Vector3(to.x, was.y, to.z), 2.6f * dt));
            var fire = village.at - Position;
            fire.y = 0f;
            if (fire.sqrMagnitude < 0.01f) return;
            var look = Quaternion.LookRotation(fire);
            if (party.Circling != 0)
            {
                slide = Flat(was, Position) / Mathf.Max(dt, 1e-4f);
                // (The one that does the backslide goes round backwards.)
                float turn = party.Circling > 0 ? 80f : -80f;
                look *= Quaternion.Euler(0f, party.DanceOf(this) == Dances.Backslide ? -turn : turn, 0f);
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 420f * dt);
        }
    }
}

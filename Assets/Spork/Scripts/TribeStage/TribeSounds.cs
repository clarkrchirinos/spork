using System.Collections.Generic;
using Spork.Menu;
using UnityEngine;

namespace Spork.TribeStage
{
    /// The tribe stage's sounds, as picked on the sound picker page: the "Giant horn" when raiders set off for your village, the
    /// "Dark turn" when a tribe springs its trap at the feast, "Soft grass" footsteps, "Poles and planks" and then "Straw roof"
    /// while a building goes up, and four "Curious mumblers" when your members talk. At work: "Quick little saw" and "Wooden peg" in
    /// turn at the thinking stone, "Leafy rustle" for picking, "Spear" for fishing, and "Lapping water" under a raft at sea. What
    /// happens on the island gets fainter with the distance from the camera, and never piles up.
    public class TribeSounds : MonoBehaviour
    {
        public const string HornName = "Sounds/GiantHorn", BetrayName = "Sounds/DarkTurn";
        /// Loud enough to notice, never enough to hurt.
        public const float HornVolume = 0.45f, BetrayVolume = 0.45f, StepVolume = 0.3f, BuildVolume = 0.32f, VoiceVolume = 0.32f, ChatVolume = 0.2f;
        /// Up to this near the camera they are at full loudness, and from this far on they can't be heard.
        public const float FullWithin = 14f, SilentFrom = 75f;
        /// The least time between two steps, how long the builders pause between two rounds, and between two voices.
        public const float StepGap = 0.17f, BuildPause = 1.4f, VoiceGap = 1.2f;
        /// Somebody mumbles to itself about this often.
        public const float ChatLeast = 9f, ChatMost = 20f;

        public AudioSource flat, voice;
        public AudioClip horn, betray;
        public AudioClip[] grass, poles, straw, mumbles;
        /// A sound of some work: its takes one after the other, with a pause between them, however many are at it.
        public class Round
        {
            public AudioClip[] clips;
            public float volume, pause;
            /// How often it was heard (for checks).
            public int played;
            /// The nearest one at it this moment (0: nobody can be heard), and when the next take may start.
            internal float loud, next;
        }
        public Round tinkering, picking, fishing, rafting;
        Round[] rounds;
        /// How many times each has played (for checks).
        public int horns, betrayals, footsteps, polesPlayed, strawPlayed, spoken;
        /// The mumble heard last.
        public AudioClip said;

        TribeStageGame game;
        readonly Dictionary<Member, int> heard = new Dictionary<Member, int>();
        float clock, nextStep, nextBuild, nextVoice, nextChat = ChatLeast;

        public void Init(TribeStageGame g)
        {
            game = g;
            flat = Source();
            voice = Source();
            horn = Resources.Load<AudioClip>(HornName);
            betray = Resources.Load<AudioClip>(BetrayName);
            grass = Takes("GrassStep", 6);
            poles = Takes("PolesAndPlanks", 2);
            straw = Takes("StrawRoof", 2);
            mumbles = Takes("Mumble", 4);
            AudioClip[] saw = Takes("QuickSaw", 2), peg = Takes("WoodenPeg", 2);
            tinkering = new Round { clips = new[] { saw[0], peg[0], saw[1], peg[1] }, volume = 0.3f, pause = 0.9f };
            picking = new Round { clips = Takes("LeafyRustle", 3), volume = 0.3f, pause = 1f };
            fishing = new Round { clips = Takes("Spear", 2), volume = 0.3f, pause = 2.5f };
            rafting = new Round { clips = Takes("LappingWater", 2), volume = 0.3f };
            rounds = new[] { tinkering, picking, fishing, rafting };
        }

        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        static AudioClip[] Takes(string name, int count)
        {
            var clips = new AudioClip[count];
            for (int i = 0; i < count; i++) clips[i] = Resources.Load<AudioClip>("Sounds/" + name + (i + 1));
            return clips;
        }

        public void Raid() => Play(horn, HornVolume, ref horns);
        public void Betray() => Play(betray, BetrayVolume, ref betrayals);

        /// How well something there can be heard from where the camera is (0 to 1).
        public float Hear(Vector3 at) => Mathf.InverseLerp(SilentFrom, FullWithin, Vector3.Distance(game.view.Cam.transform.position, at));

        /// Somebody works on a building: poles and planks for the first half, the straw roof for the second.
        public void Building(Building b)
        {
            int half = b.progress < 0.5f ? 1 : 2;
            // (The start of each half is always heard; after that they go on in rounds, all buildings together.)
            if (b.halfHeard == half && clock < nextBuild) return;
            b.halfHeard = half;
            var clips = half == 1 ? poles : straw;
            var clip = clips[Random.Range(0, clips.Length)];
            if (clip == null) return;
            nextBuild = clock + clip.length + BuildPause;
            float loud = BuildVolume * Hear(b.at);
            if (half == 1) Play(clip, loud, ref polesPlayed);
            else Play(clip, loud, ref strawPlayed);
        }

        /// One of yours is busy at this just now.
        public void Working(Worksite site)
        {
            if (site.work == Work.Think) At(tinkering, site.At);
            else if (site.work == Work.Fruit || site.work == Work.Garden) At(picking, site.At);
            else if (site.work == Work.Fish) At(fishing, site.At);
        }

        /// A raft is on its way over the sea just now.
        public void Rafting(Vector3 at) => At(rafting, at);

        void At(Round r, Vector3 at) => r.loud = Mathf.Max(r.loud, Hear(at));

        /// A member of yours says something: another mumble than the last one, in a voice of its own.
        public void Speak(Member m, float volume = VoiceVolume)
        {
            if (m == null || clock < nextVoice) return;
            var clip = mumbles[Random.Range(0, mumbles.Length)];
            if (clip == said) clip = mumbles[(System.Array.IndexOf(mumbles, clip) + 1 + Random.Range(0, mumbles.Length - 1)) % mumbles.Length];
            float loud = volume * Hear(m.Position);
            if (clip == null || loud <= 0f) return;
            said = clip;
            voice.pitch = VoiceOf(m);
            nextVoice = clock + clip.length / voice.pitch + VoiceGap;
            Play(voice, clip, loud, ref spoken);
        }

        /// How high its voice is: a bit different for everybody, lower for a chief, higher for the young.
        public static float VoiceOf(Member m) => Mathf.Lerp(0.92f, 1.12f, Mathf.Repeat(m.seed * 0.618f, 1f)) * (m.chief ? 0.86f : 1f) * Mathf.Lerp(1.2f, 1f, m.grown);

        /// One moment: footsteps, and now and then somebody mumbles.
        public void Step(float dt)
        {
            clock += dt;
            // The nearest of those who put a foot down just now.
            float best = 0f;
            foreach (var m in game.home.members)
            {
                int now = m.body.steps;
                bool stepped = heard.TryGetValue(m, out int before) && now != before && !m.aboard;
                heard[m] = now;
                if (stepped) best = Mathf.Max(best, Hear(m.Position));
            }
            if (best > 0f && clock >= nextStep)
            {
                nextStep = clock + StepGap;
                Play(grass[Random.Range(0, grass.Length)], StepVolume * best, ref footsteps);
            }
            foreach (var r in rounds)
            {
                if (r.loud > 0f && clock >= r.next)
                {
                    var clip = r.clips[r.played % r.clips.Length];
                    if (clip != null) r.next = clock + clip.length + r.pause;
                    Play(clip, r.volume * r.loud, ref r.played);
                }
                r.loud = 0f;
            }
            if (clock < nextChat) return;
            nextChat = clock + Random.Range(ChatLeast, ChatMost);
            // (Not over the song, and nobody chats in a fight.)
            if (game.party.On) return;
            var near = game.home.members.FindAll(m => m.state == Member.State.Working && !m.aboard && Hear(m.Position) > 0f);
            if (near.Count > 0) Speak(near[Random.Range(0, near.Count)], ChatVolume);
        }

        void Play(AudioClip clip, float volume, ref int count) => Play(flat, clip, volume, ref count);

        static void Play(AudioSource from, AudioClip clip, float volume, ref int count)
        {
            if (clip == null || volume <= 0f) return;
            from.PlayOneShot(clip, volume * GameSettings.Effects);
            count++;
        }
    }
}

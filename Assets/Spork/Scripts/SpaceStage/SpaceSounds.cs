using System.Collections.Generic;
using Spork.Creature;
using Spork.Menu;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// All one hears in the space stage, every one of them picked by the user: music for flying and for fights, what goes on and on (the engine,
    /// a planet's air, rain, the sun lance), and what is heard once. They lie in Sounds/Space; what isn't there is silent. Where the user picked
    /// several of one kind (Find1, Find2, ...), they take turns.
    public class SpaceSounds : MonoBehaviour
    {
        public const string Folder = "Sounds/Space/";
        public static readonly string[] Tunes = { "Flying", "Fight", "Smother", "Ending" };
        public static readonly string[] Loops = { "Engine", "Lance", "WindBare1", "WindBare2", "WindBare3", "WindIce", "WindLife", "Rain", "Smother", "Heart" };
        /// How loud each is, before the settings.
        static readonly float[] TuneLoud = { 0.24f, 0.28f, 0.24f, 0.42f }, LoopLoud = { 0.07f, 0.12f, 0.1f, 0.1f, 0.1f, 0.1f, 0.1f, 0.14f, 0.12f, 0.45f };
        static readonly Dictionary<string, float> OnceLoud = new Dictionary<string, float>
        {
            ["Leap"] = 0.4f, ["Landing"] = 0.4f, ["Cannon"] = 0.16f, ["Burst"] = 0.25f, ["Seeker"] = 0.25f, ["Net"] = 0.25f, ["Hurt"] = 0.35f, ["Beaten"] = 0.35f, ["Horn"] = 0.4f,
            ["Bubbles"] = 0.25f, ["Drum"] = 0.35f, ["Stars"] = 0.2f, ["Scan"] = 0.25f, ["Find"] = 0.3f, ["Part"] = 0.3f, ["Tree"] = 0.35f, ["Mirror"] = 0.35f, ["IceRock"] = 0.45f,
            ["Felt"] = 0.3f, ["Warden"] = 0.4f, ["Smombie"] = 0.24f, ["SmombieDown"] = 0.32f,
            ["VoiceSmall"] = 0.3f, ["VoiceBig"] = 0.3f, ["VoiceFlute"] = 0.3f, ["VoiceClick"] = 0.3f, ["VoiceJelly"] = 0.3f, ["VoicePirate"] = 0.3f,
        };
        public static IEnumerable<string> Singles => OnceLoud.Keys;
        /// Where the sounds come from (the checks put others there).
        public static System.Func<string, AudioClip> find = name => Resources.Load<AudioClip>(Folder + name);

        /// It counts as a fight up to so long after the last of them (seconds).
        const float Linger = 6f;
        /// The heart is heard from so far (meters), and from here it is as loud as it gets.
        public const float HeartFar = 90f, HeartNear = 5f;

        public class Voice { public string name; public AudioSource source; public float loud, want, now; public bool music, on; }
        public readonly List<Voice> all = new List<Voice>();
        class Single { public readonly List<AudioClip> takes = new List<AudioClip>(); public int turn; public float next; }
        readonly Dictionary<string, Single> singles = new Dictionary<string, Single>();
        AudioSource[] mouths;
        AudioSource speech;
        /// The smombies have their own, so that many groans can lie over each other and nothing else is cut off.
        AudioSource[] crowd;
        int groaner, lastGroan;
        int turn;
        float clock, fighting;
        SpaceStageGame game;

        /// What was heard once, one after the other (for the checks: only while they want it).
        public List<string> heard;
        /// How far the Smother and its heart are from you (nowhere, as long as nobody sets them), and whether the ending goes on.
        public float smotherFar = float.PositiveInfinity, heartFar = float.PositiveInfinity;
        public bool ending;
        float endsIn;
        /// The heart of the Smother is out: the ending is played once, from its beginning to its end.
        public void Finish()
        {
            var v = Of("Ending", true);
            (ending, endsIn) = (v != null, v != null ? v.source.clip.length : 0f);
        }

        public Voice Of(string name, bool music = false) => all.Find(v => v.name == name && v.music == music);

        public static SpaceSounds Make(SpaceStageGame g)
        {
            var s = new GameObject("Sounds").AddComponent<SpaceSounds>();
            s.game = g;
            for (int i = 0; i < Tunes.Length; i++) s.Add(Tunes[i], TuneLoud[i], true);
            for (int i = 0; i < Loops.Length; i++) s.Add(Loops[i], LoopLoud[i], false);
            foreach (var name in Singles)
            {
                var one = new Single();
                void Take(string n) { var c = find(n); if (c != null) { c.LoadAudioData(); one.takes.Add(c); } }
                Take(name);
                for (int i = 1; i <= 4; i++) Take(name + i);
                s.singles[name] = one;
            }
            s.mouths = new AudioSource[12];
            for (int i = 0; i < s.mouths.Length; i++) s.mouths[i] = s.Source();
            s.speech = s.Source();
            s.crowd = new AudioSource[10];
            for (int i = 0; i < s.crowd.Length; i++) s.crowd[i] = s.Source();
            return s;
        }

        AudioSource Source() { var a = gameObject.AddComponent<AudioSource>(); (a.playOnAwake, a.spatialBlend) = (false, 0f); return a; }

        void Add(string name, float loud, bool music)
        {
            var clip = find(music ? "Music/" + name : name);
            if (clip == null) return;
            clip.LoadAudioData();
            var a = Source();
            (a.clip, a.loop, a.volume) = (clip, name != "Ending", 0f);
            // (The pause holds everything still but the music.)
            a.ignoreListenerPause = music;
            all.Add(new Voice { name = name, source = a, loud = loud, music = music });
        }

        // ---------- Heard once ----------

        /// near: 1 right here, 0 too far away. pause: the same one is not heard again before that.
        public void Once(string name, float near = 1f, float pause = 0.05f) => Play(name, near, pause, null);

        void Play(string name, float near, float pause, AudioSource from)
        {
            var s = singles[name];
            if (s.takes.Count == 0 || near <= 0f || clock < s.next) return;
            s.next = clock + pause;
            int take = s.turn++ % s.takes.Count;
            heard?.Add(s.takes.Count > 1 ? name + (take + 1) : name);
            var a = from != null ? from : mouths[turn++ % mouths.Length];
            (a.clip, a.volume, a.pitch) = (s.takes[take], OnceLoud[name] * near * GameSettings.Effects, Random.Range(0.96f, 1.04f));
            if (Application.isPlaying) a.Play();
            played?.Invoke(a.clip, a.volume, a.pitch);
        }
        /// (For films: what is heard, how loud and how high.)
        public System.Action<AudioClip, float, float> played;

        /// One smombie groans: any of the takes, but never the same one twice in a row, each a little higher or lower. side: -1 left, 1 right.
        public void Groan(float near, float side, float high)
        {
            var s = singles["Smombie"];
            if (s.takes.Count == 0 || near <= 0f) return;
            int take = Random.Range(0, s.takes.Count);
            if (take == lastGroan) take = (take + 1) % s.takes.Count;
            lastGroan = take;
            heard?.Add("Smombie" + (take + 1));
            var a = crowd[groaner++ % crowd.Length];
            (a.clip, a.volume, a.pitch, a.panStereo) = (s.takes[take], OnceLoud["Smombie"] * near * Random.Range(0.7f, 1f) * GameSettings.Effects, high * Random.Range(0.88f, 1.08f), side);
            if (Application.isPlaying) a.Play();
        }

        /// How much of a sound so far away is left.
        public static float Near(float far, float silent) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(silent, silent * 0.15f, far));

        /// They say something. (The next words cut the last ones off; and nobody babbles while you click through a page.)
        public void Say(People p) { if (p.number != Smother.SmombieNumber) Play(VoiceOf(p), 1f, 2.2f, speech); }

        /// Everybody sounds like what they are.
        public static string VoiceOf(People p)
        {
            if (p.temper == Temper.Pirates) return "VoicePirate";
            if (p.yours || p.number < 0) return Guess(p.body);
            switch (p.name)
            {
                case "Ollumbers": case "Tuskerels": case "Hoomalongs": case "Crundles": return "VoiceBig";
                case "Fennicks": case "Maravants": case "Zephandrils": case "Lissabells": case "Yarrowmins": return "VoiceFlute";
                case "Cranloes": case "Bristlewicks": case "Quillorans": case "Totterbys": return "VoiceClick";
                case "Siskaloos": case "Wobberlins": case "Gloamers": case "Obbotts": case "Umbriloos": return "VoiceJelly";
                default: return "VoiceSmall";
            }
        }

        /// One of the player's own creatures: by its mouth and its legs.
        static string Guess(CreatureDesign d)
        {
            var mouth = d.parts.Find(p => p.id.StartsWith("beak") || p.id.StartsWith("maw") || p.id.StartsWith("snout"));
            if (mouth != null && mouth.id.StartsWith("beak")) return "VoiceFlute";
            if (d.legs.Count >= 6) return "VoiceClick";
            if (d.legs.Count == 0) return "VoiceJelly";
            return mouth != null && (mouth.id.StartsWith("maw") || mouth.id == "snout_croon") ? "VoiceBig" : "VoiceSmall";
        }

        // ---------- What goes on and on ----------

        /// The air of this planet as it is now.
        public static string AirOf(PlanetPlan p) => p.Ground == (int)PlanetKind.Ice ? "WindIce" : p.Bears ? "WindLife" : "WindBare" + (1 + p.Key % 3);

        /// The heart gets louder with every step toward it.
        public static float HeartLoud(float far) { float k = Mathf.InverseLerp(HeartFar, HeartNear, far); return k * k; }

        void Want(string name, float much, bool music = false) { var v = Of(name, music); if (v != null) v.want = much; }

        /// (Also while the game stands still: the music goes on.)
        public void Step(float dt)
        {
            clock += dt;
            foreach (var v in all) v.want = 0f;
            var visit = game.visit;
            // (Site and creature stand there from the moment the ship breaks through the clouds.)
            bool down = visit != null && visit.part != Visit.Part.Dive && visit.part != Visit.Part.Away && visit.part != Visit.Part.Done;
            if (!game.Paused && !game.Busy) fighting = game.skies.fighting && !down || game.raids.OnFoot || down && visit.explore.smother is SmotherGround felt && felt.boss != null && felt.boss.Near ? Linger : Mathf.Max(0f, fighting - dt);
            if (ending && endsIn > 0f && (endsIn -= dt) <= 0f) ending = false;
            string tune = ending ? "Ending" : fighting > 0f ? "Fight" : !float.IsInfinity(smotherFar) ? "Smother" : visit == null ? "Flying" : null;
            // (Before a giant shows itself, the music stops; and then everything.)
            int hush = down && visit.explore.smother is SmotherGround near_ && near_.boss != null ? near_.boss.Hush : 0;
            if (tune != null && hush == 0) Want(tune, 1f, true);
            if (!game.Paused && hush < 2)
            {
                // Behind a map or a book everything is only half as loud; while somebody talks, too.
                float much = game.Busy || game.talk.On ? 0.5f : 1f;
                var f = game.flight;
                float pace = Mathf.Clamp01(f.speed / (ShipFlight.Cruise * f.quick)) * 0.6f + Mathf.Clamp01(f.boosting) * 0.4f;
                bool flies = visit == null || visit.part != Visit.Part.Walk && visit.part != Visit.Part.Board && visit.part != Visit.Part.Open;
                if (flies) Want("Engine", much * Mathf.Lerp(0.55f, 1f, pace));
                // (Faster sounds a little higher.)
                if (Of("Engine") is Voice e) e.source.pitch = Mathf.MoveTowards(e.source.pitch, Mathf.Lerp(0.92f, 1.12f, pace), 0.3f * dt);
                if (down)
                {
                    // (Thin air carries little.)
                    Want(AirOf(visit.plan), much * Mathf.Lerp(0.25f, 1f, visit.plan.air));
                    if (visit.explore.sights != null && visit.explore.sights.Raining) Want("Rain", much);
                    if (visit.explore.arms != null && visit.explore.arms.beam && !game.Busy) Want("Lance", 1f);
                }
                Want("Smother", much * Near(smotherFar, 60f));
                Want("Heart", much * HeartLoud(heartFar));
            }
            foreach (var v in all) Go(v, dt);
        }

        static void Go(Voice v, float dt)
        {
            float takes = v.music ? 2.2f : v.name == "Lance" ? 0.12f : v.name == "Heart" ? 0.5f : 1f;
            v.now = Mathf.MoveTowards(v.now, v.want, dt / takes);
            v.source.volume = v.now * v.loud * (v.music ? GameSettings.Music : GameSettings.Effects);
            if (v.now > 0f == v.on) return;
            v.on = !v.on;
            if (!Application.isPlaying) return;
            // (The tune of flying goes on where it was; everything else starts anew.)
            if (!v.on) { if (v.music && v.name == "Flying") v.source.Pause(); else v.source.Stop(); }
            else { v.source.UnPause(); if (!v.source.isPlaying) v.source.Play(); }
        }
    }
}

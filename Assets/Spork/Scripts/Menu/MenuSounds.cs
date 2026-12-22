using System.Collections.Generic;
using Spork.Gameplay;
using UnityEngine;

namespace Spork.Menu
{
    /// The menu's music and the asteroid cutscene's sounds, all made in code like CellSounds.
    /// Music goes through the music volume, everything else through the effects volume.
    /// The same tune is on the sound picker page (Tools/sounds, the "Music" kind), built the same way.
    public class MenuSounds : MonoBehaviour
    {
        public const int Rate = CellSounds.Rate;

        /// The menu music: "Deep space", the user's pick from the sound picker.
        public const string TuneName = "Deep space";
        /// Each tune is one seamless loop this long.
        public const float TuneLength = 16f;
        /// The music's own loudness before the music volume, and the effects' loudness before the effects volume.
        public const float MusicBase = 0.55f, HumBase = 0.35f, RumbleBase = 0.55f;

        public AudioClip music, hum, roar, splash, boom, rumble, crack;
        public AudioSource musicSource, humSource, rumbleSource, fx;
        /// How far each loop is faded in (0 to 1): the cutscene fades them in and out.
        public float musicFade = 1f, humFade = 0f, rumbleFade = 0f;
        /// How many times each effect has played (for checks).
        public int roars, splashes, booms, cracks, explosions;

        /// Builds the music, and the cutscene's effects too if asked.
        public void Build(bool effects)
        {
            music = CellSounds.Clip("Tune " + TuneName, Tune());
            musicSource = Loop("Music", music);
            fx = gameObject.AddComponent<AudioSource>();
            fx.playOnAwake = false;
            fx.spatialBlend = 0f;
            if (effects)
            {
                hum = CellSounds.Clip("Space hum", SpaceHum(8f));
                roar = CellSounds.Clip("Entry roar", EntryRoar());
                splash = CellSounds.Clip("Splash", Splash());
                boom = CellSounds.Clip("Boom", Boom());
                rumble = CellSounds.Clip("Underwater rumble", Rumble(6f));
                crack = CellSounds.Clip("Crack", RockCrack());
                humSource = Loop("Hum", hum);
                rumbleSource = Loop("Rumble", rumble);
            }
            // The menu needs the boom too, for the planets blowing up.
            if (boom == null) boom = CellSounds.Clip("Boom", Boom());
            StepVolumes();
            if (Application.isPlaying)
            {
                if (musicSource != null) musicSource.Play();
                if (humSource != null) humSource.Play();
                if (rumbleSource != null) rumbleSource.Play();
            }
            GameSettings.Changed += StepVolumes;
        }

        void OnDestroy() => GameSettings.Changed -= StepVolumes;

        AudioSource Loop(string name, AudioClip clip)
        {
            if (clip == null) return null;
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        /// Sets every loop's loudness from its fade and its group's volume.
        public void StepVolumes()
        {
            float m = GameSettings.Music, e = GameSettings.Effects;
            if (musicSource != null) musicSource.volume = MusicBase * Mathf.Clamp01(musicFade) * m;
            if (humSource != null) humSource.volume = HumBase * Mathf.Clamp01(humFade) * e;
            if (rumbleSource != null) rumbleSource.volume = RumbleBase * Mathf.Clamp01(rumbleFade) * e;
        }

        void Update() => StepVolumes();

        void Shot(AudioClip c, float v)
        {
            if (c == null || fx == null) return;
            fx.PlayOneShot(c, v * GameSettings.Effects);
        }

        public void Roar() { Shot(roar, 0.8f); roars++; }
        public void Impact() { Shot(splash, 0.75f); Shot(boom, 0.9f); splashes++; booms++; }
        public void Crack() { Shot(crack, 0.8f); cracks++; }
        /// A planet on the menu blowing up.
        public void Explode() { Shot(boom, 0.6f); explosions++; }

        // ---------------- Effects ----------------

        /// Makes a seamless loop: the extra bit after the end is blended into the start.
        static float[] Fold(float[] raw, int n)
        {
            int f = raw.Length - n;
            var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = raw[i];
            for (int i = 0; i < f && i < n; i++)
            {
                float k = i / (float)f;
                o[i] = raw[n + i] * Mathf.Cos(k * Mathf.PI * 0.5f) + raw[i] * Mathf.Sin(k * Mathf.PI * 0.5f);
            }
            return o;
        }

        static float[] Normalise(float[] o, float to = 0.85f)
        {
            float peak = 1e-6f;
            foreach (var x in o) peak = Mathf.Max(peak, Mathf.Abs(x));
            for (int i = 0; i < o.Length; i++) o[i] *= to / peak;
            return o;
        }

        static System.Random Noise() => new System.Random(Random.Range(0, int.MaxValue));
        static float N(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        /// "Space hum": a deep, slow drone of two low notes breathing in and out, with a faint airy hiss. Loops.
        public static float[] SpaceHum(float seconds)
        {
            int n = Mathf.CeilToInt(seconds * Rate), f = Rate;
            var raw = new float[n + f];
            var lp = new CellSounds.Biquad();
            lp.Lowpass(900f, 0.7f);
            var r = Noise();
            for (int i = 0; i < raw.Length; i++)
            {
                double t = i / (double)Rate;
                float breathe = 0.75f + 0.25f * Mathf.Sin((float)(t * 0.25 * Mathf.PI * 2.0));
                float drone = (float)(System.Math.Sin(t * 55.0 * System.Math.PI * 2.0) * 0.6 + System.Math.Sin(t * 82.5 * System.Math.PI * 2.0) * 0.35
                    + System.Math.Sin(t * 110.25 * System.Math.PI * 2.0) * 0.12);
                raw[i] = drone * breathe + lp.Run(N(r)) * 0.25f;
            }
            return Normalise(Fold(raw, n));
        }

        /// "Entry roar": a whoosh that grows into a deep, rough roar as the asteroid burns through the sky (2.2 s).
        public static float[] EntryRoar()
        {
            const float len = 2.2f;
            var o = new float[Mathf.CeilToInt(len * Rate)];
            var lp = new CellSounds.Biquad();
            var bp = new CellSounds.Biquad();
            var r = Noise();
            double phase = 0;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                float x = N(r);
                lp.Lowpass(CellSounds.Exp(t, (0f, 300f), (1.6f, 2600f), (len, 900f)), 0.8f);
                bp.Bandpass(CellSounds.Exp(t, (0f, 500f), (0.9f, 1900f), (len, 700f)), 1.4f);
                phase += CellSounds.Exp(t, (0f, 38f), (len, 52f)) / Rate;
                float saw = 2f * (float)(phase - System.Math.Floor(phase)) - 1f;
                float g = CellSounds.Lin(t, (0f, 0f), (0.4f, 0.25f), (1.7f, 1f), (len, 0.6f));
                o[i] = (lp.Run(x) * 0.9f + bp.Run(x) * 0.5f + saw * 0.25f * Mathf.Clamp01(t / len)) * g;
            }
            // Fade the very end so it doesn't click.
            for (int i = 0; i < 2000; i++) o[o.Length - 1 - i] *= i / 2000f;
            return Normalise(o);
        }

        /// "Splash": a burst of white water and a scatter of drops falling back (1.4 s).
        public static float[] Splash()
        {
            const float len = 1.4f;
            var o = new float[Mathf.CeilToInt(len * Rate)];
            var hp = new CellSounds.Biquad();
            hp.Bandpass(1800f, 0.6f);
            var r = Noise();
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                o[i] = hp.Run(N(r)) * CellSounds.Lin(t, (0f, 0f), (0.01f, 1f), (0.25f, 0.5f), (len, 0f));
            }
            // Drops: little rising plips.
            for (int k = 0; k < 22; k++)
            {
                float at = 0.15f + (float)r.NextDouble() * 1.1f, f0 = 700f + (float)r.NextDouble() * 900f;
                int s = Mathf.RoundToInt(at * Rate), e = Mathf.Min(o.Length, s + Rate / 20);
                double ph = 0;
                for (int i = s; i < e; i++)
                {
                    float t = (i - s) / (float)Rate;
                    ph += 2.0 * System.Math.PI * CellSounds.Exp(t, (0f, f0), (0.04f, f0 * 1.8f)) / Rate;
                    o[i] += (float)System.Math.Sin(ph) * CellSounds.Lin(t, (0f, 0f), (0.003f, 0.35f), (0.045f, 0f)) * (1f - at / len);
                }
            }
            return Normalise(o);
        }

        /// "Boom": a deep thump that drops away, with a rolling rumble after it (2.5 s).
        public static float[] Boom()
        {
            const float len = 2.5f;
            var o = new float[Mathf.CeilToInt(len * Rate)];
            var lp = new CellSounds.Biquad();
            lp.Lowpass(260f, 0.8f);
            var r = Noise();
            double phase = 0;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2.0 * System.Math.PI * CellSounds.Exp(t, (0f, 90f), (0.25f, 42f), (len, 28f)) / Rate;
                float thump = (float)System.Math.Sin(phase) * Mathf.Exp(-t * 2.2f);
                float roll = lp.Run(N(r)) * CellSounds.Lin(t, (0f, 0f), (0.02f, 1.6f), (0.5f, 1.1f), (len, 0f));
                float x = thump * 1.2f + roll;
                o[i] = x / (1f + Mathf.Abs(x));
            }
            return Normalise(o);
        }

        /// "Underwater rumble": a muffled, heavy rumble in slow swells, as if heard from under the sea. Loops.
        public static float[] Rumble(float seconds)
        {
            int n = Mathf.CeilToInt(seconds * Rate), f = Rate;
            var raw = new float[n + f];
            var lp = new CellSounds.Biquad();
            var r = Noise();
            float swell = Mathf.Max(1, Mathf.Round(seconds * 0.5f)) / seconds;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                float s = Mathf.Sin(t * swell * Mathf.PI * 2f);
                lp.Lowpass(150f + s * 60f, 1.1f);
                raw[i] = lp.Run(N(r)) * (0.75f + 0.25f * s);
            }
            return Normalise(Fold(raw, n));
        }

        /// "Crack": the rock splitting: sharp snaps, then a low crunch, a little deep in the water (0.9 s plus its echo).
        public static float[] RockCrack()
        {
            const float len = 0.9f;
            var o = new float[Mathf.CeilToInt(len * Rate)];
            var r = Noise();
            var bp = new CellSounds.Biquad();
            bp.Bandpass(2400f, 1.2f);
            foreach (var at in new[] { 0f, 0.07f, 0.11f, 0.19f, 0.3f })
            {
                int s = Mathf.RoundToInt(at * Rate), e = Mathf.Min(o.Length, s + Rate / 60);
                for (int i = s; i < e; i++) o[i] += bp.Run(N(r)) * (1f - (i - s) / (float)(e - s)) * (at == 0f ? 1.4f : 1f);
            }
            var lp = new CellSounds.Biquad();
            lp.Lowpass(420f, 0.9f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                o[i] += lp.Run(N(r)) * CellSounds.Lin(t, (0f, 0f), (0.05f, 2.4f), (0.35f, 1.2f), (len, 0f));
            }
            return CellSounds.Depth(o, 0.5f);
        }

        // ---------------- Music ----------------

        /// One note of a tune: when it starts and how long it is held (seconds), its MIDI note, its voice and loudness.
        public struct Note
        {
            public float at, len;
            public int midi, voice;
            public float vel;
            public Note(float at, float len, int midi, int voice, float vel) { this.at = at; this.len = len; this.midi = midi; this.voice = voice; this.vel = vel; }
        }

        public const int Pad = 0, Bell = 1, Bass = 2, Flute = 3;

        /// The tune's notes. The sound picker page has the same list.
        public static List<Note> TuneNotes()
        {
            var n = new List<Note>();
            void Chord(float at, float len, float vel, params int[] m) { foreach (var x in m) n.Add(new Note(at, len, x, Pad, vel)); }
            // "Deep space": a low drone and two long swelling chords, with a few far-off bells.
            foreach (var at in new[] { 0f, 8f })
            {
                n.Add(new Note(at, 7.6f, 38, Bass, 0.8f));
                n.Add(new Note(at, 7.6f, 45, Bass, 0.5f));
            }
            Chord(0f, 7f, 0.7f, 50, 57, 62, 65, 69);
            Chord(8f, 7f, 0.7f, 48, 55, 60, 64, 67);
            float[] at2 = { 1f, 3f, 4.5f, 7f, 9f, 11f, 12.5f, 14.5f };
            int[] bells = { 74, 69, 72, 67, 76, 74, 69, 72 };
            for (int i = 0; i < at2.Length; i++) n.Add(new Note(at2[i], 1f, bells[i], Bell, 0.5f));
            return n;
        }

        /// The creature creator's music: "Curious", the user's pick from the sound picker.
        public const string CreatorTuneName = "Curious";

        /// "Curious": A minor, a walking bass, and bells asking little questions with a few odd notes in them.
        /// The sound picker page has the same list.
        public static List<Note> CreatorNotes()
        {
            var n = new List<Note>();
            int[][] chords = { new[] { 57, 60, 64 }, new[] { 50, 54, 57 }, new[] { 57, 60, 64 }, new[] { 52, 56, 59, 62 } };
            int[][] bass = { new[] { 45, 47, 48, 50 }, new[] { 50, 52, 54, 52 }, new[] { 45, 43, 41, 40 }, new[] { 40, 44, 47, 50 } };
            for (int c = 0; c < 4; c++)
            {
                foreach (var m in chords[c]) n.Add(new Note(c * 4f, 3.7f, m, Pad, 0.4f));
                for (int k = 0; k < 4; k++) n.Add(new Note(c * 4f + k, 0.8f, bass[c][k], Bass, 0.65f));
            }
            float[] at = { 0.5f, 1f, 1.5f, 4.5f, 5f, 6f, 8.5f, 9f, 9.5f, 10.5f, 12.5f, 13f, 13.5f, 14.5f };
            int[] bells = { 72, 75, 76, 78, 76, 74, 72, 75, 76, 79, 80, 79, 76, 74 };
            for (int i = 0; i < at.Length; i++) n.Add(new Note(at[i], 0.5f, bells[i], Bell, 0.55f));
            return n;
        }

        /// The fish stage's background music: "Deep current, no bells", the user's pick from the sound picker.
        public const string FishTuneName = "Deep current, no bells";
        /// Its own loudness before the music volume: calm, so it sits behind the game.
        public const float FishMusicBase = 0.4f;

        /// "Deep current, no bells": E minor, a low hum, two dark chords and a slow pulse every two seconds.
        /// The sound picker page has the same list.
        public static List<Note> FishNotes()
        {
            var n = new List<Note>();
            foreach (var at in new[] { 0f, 8f })
            {
                n.Add(new Note(at, 7.6f, 40, Bass, 0.8f));
                n.Add(new Note(at, 7.6f, 47, Bass, 0.4f));
            }
            foreach (var m in new[] { 52, 55, 59, 62 }) n.Add(new Note(0f, 7f, m, Pad, 0.6f));
            foreach (var m in new[] { 48, 55, 59, 64 }) n.Add(new Note(8f, 7f, m, Pad, 0.6f));
            for (int k = 0; k < 8; k++) n.Add(new Note(k * 2f, 0.5f, 52, Bass, 0.45f));
            return n;
        }

        /// The creature stage's background music: "Meadow breeze", the user's pick from the sound picker.
        public const string LandTuneName = "Meadow breeze";
        /// Its own loudness before the music volume.
        public const float LandMusicBase = 0.2f;

        /// "Meadow breeze": D major, a walking bass, two high bells calling and three softer, lower ones answering.
        /// The sound picker page has the same list.
        public static List<Note> LandNotes()
        {
            var n = new List<Note>();
            int[][] chords = { new[] { 50, 54, 57 }, new[] { 47, 50, 54 }, new[] { 43, 47, 50 }, new[] { 45, 49, 52 } };
            int[] root = { 38, 35, 31, 33 }, fifth = { 45, 42, 38, 40 };
            float[] at = { 0f, 1f, 2f, 2.5f, 3f }, loud = { 0.5f, 0.45f, 0.3f, 0.3f, 0.3f };
            int[][] bells = { new[] { 78, 81, 69, 71, 74 }, new[] { 78, 74, 71, 69, 66 }, new[] { 74, 79, 71, 74, 71 }, new[] { 76, 73, 69, 71, 73 } };
            for (int c = 0; c < 4; c++)
            {
                foreach (var m in chords[c]) n.Add(new Note(c * 4f, 3.7f, m, Pad, 0.45f));
                for (int k = 0; k < 4; k++) n.Add(new Note(c * 4f + k, 0.8f, k % 2 == 1 ? fifth[c] : root[c], Bass, 0.6f));
                for (int k = 0; k < at.Length; k++) n.Add(new Note(c * 4f + at[k], 0.9f, bells[c][k], Bell, loud[k]));
            }
            return n;
        }

        /// The cell stage's background music: "Tiny explorer with bells", the user's pick from the sound picker.
        public const string CellTuneName = "Tiny explorer with bells";
        /// Its own loudness before the music volume.
        public const float CellMusicBase = 0.3f;

        /// "Tiny explorer with bells": F major, a gently hopping bass, a soft flute tune, and a bell between the beats.
        /// The sound picker page has the same list.
        public static List<Note> CellNotes()
        {
            var n = new List<Note>();
            int[][] chords = { new[] { 53, 57, 60 }, new[] { 55, 58, 62 }, new[] { 50, 53, 57 }, new[] { 48, 52, 58 } };
            int[] root = { 41, 43, 38, 36 };
            (float at, float len, int midi)[][] tune =
            {
                new[] { (0f, 1.2f, 72), (1.5f, 0.4f, 74), (2f, 1.6f, 77) },
                new[] { (0f, 0.9f, 79), (1f, 0.9f, 77), (2f, 1.6f, 74) },
                new[] { (0f, 1.2f, 77), (1.5f, 0.4f, 76), (2f, 0.8f, 74), (3f, 0.8f, 69) },
                new[] { (0f, 1.4f, 70), (1.5f, 0.4f, 72), (2f, 1.7f, 67) },
            };
            for (int c = 0; c < 4; c++)
            {
                foreach (var m in chords[c]) n.Add(new Note(c * 4f, 3.7f, m, Pad, 0.35f));
                for (int k = 0; k < 4; k++)
                {
                    n.Add(new Note(c * 4f + k, 0.35f, root[c] + (k % 2 == 1 ? 12 : 0), Bass, 0.6f));
                    n.Add(new Note(c * 4f + k + 0.5f, 0.2f, chords[c][k % 3] + 12, Bell, 0.26f));
                }
                foreach (var (at, len, midi) in tune[c]) n.Add(new Note(c * 4f + at, len, midi, Flute, 0.6f));
            }
            return n;
        }

        static double Hz(int midi) => 440.0 * System.Math.Pow(2.0, (midi - 69) / 12.0);
        const double Tau = System.Math.PI * 2.0;

        /// How long a note keeps sounding after it starts (its release or ring included).
        public static float Ring(Note note) => note.voice == Bell ? 6f : note.voice == Flute ? note.len + 0.8f : note.len + (note.voice == Pad ? 1.5f : 1f);

        /// One sample of a note, t seconds after it starts.
        public static double Voice(Note note, double t)
        {
            double f = Hz(note.midi), L = note.len;
            switch (note.voice)
            {
                case Pad:
                {
                    double env = System.Math.Min(1.0, t / 1.2) * (t < L ? 1.0 : System.Math.Max(0.0, 1.0 - (t - L) / 1.5));
                    double s = (System.Math.Sin(Tau * f * t) + System.Math.Sin(Tau * f * 1.004 * t) + System.Math.Sin(Tau * f * 0.996 * t)) / 3.0 * 0.8
                        + 0.25 * System.Math.Sin(Tau * 2.0 * f * t);
                    return s * env * note.vel * 0.22;
                }
                case Bell:
                {
                    double env = (1.0 - System.Math.Exp(-t / 0.004)) * System.Math.Exp(-t / 1.4);
                    double s = System.Math.Sin(Tau * f * t) + 0.3 * System.Math.Sin(Tau * 2.76 * f * t) * System.Math.Exp(-t / 0.4)
                        + 0.12 * System.Math.Sin(Tau * 5.4 * f * t) * System.Math.Exp(-t / 0.2);
                    return s * env * note.vel * 0.3;
                }
                case Flute:
                {
                    // A soft start, a little vibrato that grows as the note is held, and a quick fade at the end.
                    double env = (1.0 - System.Math.Exp(-t / 0.09)) * (t < L ? 1.0 : System.Math.Exp(-(t - L) / 0.18) * System.Math.Max(0.0, 1.0 - (t - L) / 0.8));
                    double ph = Tau * f * t + 0.05 * System.Math.Min(1.0, t / 0.6) * f / 60.0 * System.Math.Sin(Tau * 4.6 * t);
                    double s = System.Math.Sin(ph) + 0.22 * System.Math.Sin(2.0 * ph) + 0.06 * System.Math.Sin(3.0 * ph);
                    return s * env * note.vel * 0.24;
                }
                default:
                {
                    double env = System.Math.Min(1.0, t / 0.4) * (t < L ? 1.0 : System.Math.Max(0.0, 1.0 - (t - L) / 1.0));
                    double s = System.Math.Sin(Tau * f * t) + 0.15 * System.Math.Sin(Tau * 2.0 * f * t);
                    return s * env * note.vel * 0.3;
                }
            }
        }

        /// A whole tune: every note added up, softened, given a gentle echo, and folded into one seamless loop
        /// (whatever rings past the end carries on over the start).
        public static float[] Tune() => Tune(TuneNotes());

        /// Any list of notes, made into a seamless 16 s loop the same way.
        public static float[] Tune(List<Note> notes)
        {
            int n = Mathf.RoundToInt(TuneLength * Rate), tail = 7 * Rate;
            var raw = new float[n + tail];
            foreach (var note in notes)
            {
                int start = Mathf.RoundToInt(note.at * Rate), end = Mathf.Min(raw.Length, start + Mathf.CeilToInt(Ring(note) * Rate));
                for (int i = start; i < end; i++) raw[i] += (float)Voice(note, (i - start) / (double)Rate);
            }
            var lp = new CellSounds.Biquad();
            lp.Lowpass(3200f, 0.6f);
            var echo = new CellSounds.Echo();
            for (int i = 0; i < raw.Length; i++)
            {
                float x = lp.Run(raw[i]);
                raw[i] = x * 0.8f + echo.Run(x) * 0.45f;
            }
            var o = new float[n];
            for (int i = 0; i < raw.Length; i++) o[i % n] += raw[i];
            return Normalise(o, 0.8f);
        }
    }
}

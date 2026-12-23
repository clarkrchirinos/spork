using System.Collections.Generic;
using System.IO;
using Spork.Gameplay;
using Spork.Menu;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Makes the game's tunes from lists of notes and writes them as sound files (Resources/Sounds/Tunes), which the game plays.
    /// The sound picker page (Tools/sounds) has the same lists. After changing one here: Spork > Make Tunes.
    public static class TuneMaker
    {
        const int Rate = CellSounds.Rate;
        const string Folder = "Assets/Spork/Resources/Sounds/Tunes";

        public static (string name, List<Note> notes)[] All => new[]
        {
            (MenuSounds.TuneName, TuneNotes()), (MenuSounds.CreatorTuneName, CreatorNotes()), (MenuSounds.CellTuneName, CellNotes()),
            (MenuSounds.FishTuneName, FishNotes()), (MenuSounds.LandTuneName, LandNotes()),
        };

        [MenuItem("Spork/Make Tunes")]
        public static void Make()
        {
            Directory.CreateDirectory(Folder);
            foreach (var (name, notes) in All)
            {
                string path = Folder + "/Tune " + name + ".wav";
                File.WriteAllBytes(path, Wav(Tune(notes)));
                AssetDatabase.ImportAsset(path);
                // As it is, without squeezing it: the loop must not click where it starts again.
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                var s = importer.defaultSampleSettings;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }
            Debug.Log("[Spork] made the tunes");
        }

        /// 16 bit mono sound file.
        static byte[] Wav(float[] o)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            void Word(string s) { foreach (char c in s) w.Write((byte)c); }
            Word("RIFF"); w.Write(36 + o.Length * 2); Word("WAVE");
            Word("fmt "); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            Word("data"); w.Write(o.Length * 2);
            foreach (float x in o) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(x, -1f, 1f) * 32767f));
            w.Flush();
            return stream.ToArray();
        }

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

        /// A whole tune: every note added up, softened, given a gentle echo, and folded into one seamless loop (whatever rings past
        /// the end carries on over the start).
        public static float[] Tune(List<Note> notes)
        {
            int n = Mathf.RoundToInt(MenuSounds.TuneLength * Rate), tail = 7 * Rate;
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
            return MenuSounds.Normalise(o, 0.8f);
        }
    }
}

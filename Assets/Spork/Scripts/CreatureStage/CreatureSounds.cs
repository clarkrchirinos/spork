using System.Collections.Generic;
using Spork.Gameplay;
using Spork.Menu;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// The creature stage's sound effects, made in code like the fish stage's (FishSounds). They go through the effects
    /// volume. Only the sounds the user has picked on the sound picker page (Creature stage tab) are here, built the same way.
    public class CreatureSounds : MonoBehaviour
    {
        public const int Rate = CellSounds.Rate;
        /// How many slightly different versions of each sound are made (a random one plays each time).
        public const int Versions = 6;
        /// Pitch changes by up to this many octaves either way (as on the picker page).
        public const float PitchRange = 0.12f;
        /// The picks, by their names on the page.
        public const string StepName = "Soft pad", JumpName = "Hup!", FriendName = "Warm hum";
        /// Loudness before the effects volume. Steps are quiet: they play a lot.
        public const float StepVolume = 0.07f, JumpVolume = 0.35f, FriendVolume = 0.5f;
        /// Steps closer together than this don't each make a sound (many legs, or sprinting).
        public const float StepGap = 0.14f;

        public readonly List<AudioClip> step = new List<AudioClip>(), jump = new List<AudioClip>(), friend = new List<AudioClip>();
        public AudioSource flat;
        /// How many times each sound has played (for checks).
        public int steps, jumps, friends;

        public void Build()
        {
            flat = gameObject.AddComponent<AudioSource>();
            flat.playOnAwake = false;
            flat.spatialBlend = 0f;
            for (int i = 0; i < Versions; i++)
            {
                step.Add(CellSounds.Clip(StepName + " " + i, Level(SoftPad(RandomPitch()))));
                jump.Add(CellSounds.Clip(JumpName + " " + i, Level(Hup(RandomPitch()))));
            }
            // Always the same, like on the page.
            friend.Add(CellSounds.Clip(FriendName, Level(WarmHum())));
        }

        static float RandomPitch() => Mathf.Pow(2f, Random.Range(-1f, 1f) * PitchRange);

        /// The same loudness for every version; the volumes above set the real one. (No water echo: this is dry land.)
        static float[] Level(float[] o)
        {
            float peak = 1e-6f;
            foreach (var v in o) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < o.Length; i++) o[i] *= 0.85f / peak;
            return o;
        }

        void Play(List<AudioClip> clips, float volume, ref int count)
        {
            if (clips.Count == 0) return;
            flat.PlayOneShot(clips[Random.Range(0, clips.Count)], volume * GameSettings.Effects);
            count++;
        }

        public void Step() => Play(step, StepVolume, ref steps);
        public void Jump() => Play(jump, JumpVolume, ref jumps);
        /// A new friend, or a new part found.
        public void Friend() => Play(friend, FriendVolume, ref friends);

        /// "Soft pad": a low thump (110 Hz falling to 55) with a muffled puff of noise, 0.15 s.
        public static float[] SoftPad(float p)
        {
            var o = new float[Mathf.CeilToInt(0.15f * Rate)];
            var lp = new CellSounds.Biquad();
            lp.Lowpass(320f * p, 0.7f);
            var noise = new System.Random(Random.Range(0, int.MaxValue));
            double phase = 0;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2.0 * System.Math.PI * CellSounds.Exp(t, (0f, 110f * p), (0.14f, 55f * p)) / Rate;
                o[i] = (float)System.Math.Sin(phase) * CellSounds.Lin(t, (0f, 0f), (0.005f, 0.7f), (0.14f, 0f))
                    + lp.Run((float)(noise.NextDouble() * 2.0 - 1.0)) * CellSounds.Lin(t, (0f, 0f), (0.004f, 0.5f), (0.12f, 0f));
            }
            return o;
        }

        /// "Hup!": a short, rounded effort noise (300 Hz up to 430 and back to 360, softened).
        public static float[] Hup(float p) => CellSounds.Squeak(p, 300f, 430f, 360f, 0.18f, 12f, 8f, 1200f);

        /// "Warm hum": two soft pairs of notes, one after the other (E and G, then E and the C above), like "mm-hmm!".
        public static float[] WarmHum()
        {
            var o = new float[Mathf.CeilToInt(1.05f * Rate)];
            foreach (var (at, midi) in new[] { (0f, 64), (0f, 67), (0.32f, 64), (0.32f, 72) })
            {
                float f = 440f * Mathf.Pow(2f, (midi - 69) / 12f);
                var lp = new CellSounds.Biquad();
                lp.Lowpass(1400f, 1f);
                int start = Mathf.RoundToInt(at * Rate);
                for (int i = 0; start + i < o.Length && i < 0.72f * Rate; i++)
                {
                    float t = i / (float)Rate;
                    // A triangle wave.
                    float tri = 2f / Mathf.PI * Mathf.Asin(Mathf.Sin(2f * Mathf.PI * Mathf.Repeat(f * t, 1f)));
                    o[start + i] += lp.Run(tri) * CellSounds.Lin(t, (0f, 0f), (0.06f, 0.22f), (0.3f, 0.18f), (0.7f, 0f));
                }
            }
            return o;
        }
    }
}

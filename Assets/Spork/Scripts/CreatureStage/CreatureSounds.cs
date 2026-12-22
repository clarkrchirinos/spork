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
        public const string StepName = "Soft pad", JumpName = "Hup!", FriendName = "Warm hum", BiteName = "Jaw snap", DigName = "Scrape, longer and dampened", MateName = "Gentle howl";
        /// The hungry stomach: "Tummy rumble" stands in until the user picks one on the sound picker page.
        public const string GrowlName = "Tummy rumble";
        /// Loudness before the effects volume. Steps are quiet: they play a lot.
        public const float StepVolume = 0.07f, JumpVolume = 0.35f, FriendVolume = 0.5f, BiteVolume = 0.45f, DigVolume = 0.5f, MateVolume = 0.5f, GrowlVolume = 0.45f;
        /// Steps closer together than this don't each make a sound (many legs, or sprinting).
        public const float StepGap = 0.14f;

        public readonly List<AudioClip> step = new List<AudioClip>(), jump = new List<AudioClip>(), friend = new List<AudioClip>(),
            bite = new List<AudioClip>(), dig = new List<AudioClip>(), mate = new List<AudioClip>(), growl = new List<AudioClip>();
        public AudioSource flat;
        /// The digging has its own, so it can stop when the digging does.
        public AudioSource digging;
        /// How many times each sound has played (for checks).
        public int steps, jumps, friends, bites, digs, mateCalls, growls;

        public void Build()
        {
            flat = gameObject.AddComponent<AudioSource>();
            flat.playOnAwake = false;
            flat.spatialBlend = 0f;
            digging = gameObject.AddComponent<AudioSource>();
            digging.playOnAwake = false;
            digging.spatialBlend = 0f;
            for (int i = 0; i < Versions; i++)
            {
                bite.Add(CellSounds.Clip(BiteName + " " + i, Level(JawSnap(RandomPitch()))));
                step.Add(CellSounds.Clip(StepName + " " + i, Level(SoftPad(RandomPitch()))));
                jump.Add(CellSounds.Clip(JumpName + " " + i, Level(Hup(RandomPitch()))));
            }
            // Heard less often: three versions each.
            for (int i = 0; i < 3; i++)
            {
                dig.Add(CellSounds.Clip(DigName + " " + i, Level(LongSoftScrape(RandomPitch()))));
                growl.Add(CellSounds.Clip(GrowlName + " " + i, Level(TummyRumble(RandomPitch()))));
                mate.Add(CellSounds.Clip(MateName + " " + i, Level(GentleHowl(RandomPitch()))));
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

        /// Your creature bites another one.
        public void Bite() => Play(bite, BiteVolume, ref bites);
        /// Your creature calls a mate at its nest.
        public void MateCall() => Play(mate, MateVolume, ref mateCalls);

        /// Its stomach growls: it is hungry.
        public void Growl() => Play(growl, GrowlVolume, ref growls);

        /// "Tummy rumble": a low, fluttering grumble that rises, rolls over and sinks away, 1.5 s.
        public static float[] TummyRumble(float p)
        {
            const float len = 1.5f;
            var o = new float[Mathf.CeilToInt(len * Rate)];
            var hollow = new CellSounds.Biquad();
            var soft = new CellSounds.Biquad();
            soft.Lowpass(620f, 0.6f);
            var noise = new System.Random(Random.Range(0, int.MaxValue));
            double phase = 0, flutter = 0;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2.0 * System.Math.PI * CellSounds.Lin(t, (0f, 62f), (0.35f, 98f), (0.75f, 78f), (1f, 92f), (1.5f, 50f)) * p / Rate;
                flutter += 2.0 * System.Math.PI * CellSounds.Lin(t, (0f, 17f), (0.5f, 26f), (1.5f, 11f)) / Rate;
                float s = 0f;
                for (int k = 1; k <= 7; k++) s += (float)System.Math.Sin(phase * k + k) / k;
                s += (float)(noise.NextDouble() * 2.0 - 1.0) * 0.5f;
                float beat = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * (float)System.Math.Sin(flutter + 0.8 * System.Math.Sin(flutter * 0.37)), 1.5f);
                hollow.Bandpass(CellSounds.Lin(t, (0f, 170f), (0.4f, 330f), (0.8f, 210f), (1.05f, 290f), (1.5f, 140f)) * p, 1.6f);
                o[i] = soft.Run(hollow.Run(s) + s * 0.25f) * beat * CellSounds.Lin(t, (0f, 0f), (0.12f, 0.8f), (0.4f, 1f), (0.8f, 0.55f), (1.02f, 0.8f), (1.48f, 0f), (1.5f, 0f));
            }
            return o;
        }

        /// Digging starts (one sound lasts as long as one dig) ...
        public void Dig()
        {
            if (dig.Count == 0) return;
            digging.clip = dig[Random.Range(0, dig.Count)];
            digging.volume = DigVolume * GameSettings.Effects;
            digging.Play();
            digs++;
        }

        /// ... and stops early, when E is let go.
        public void StopDig() => digging.Stop();

        /// Adds a puff of noise through one band: loud says how it swells and fades, starting at a time in the sound.
        static void Noise(float[] o, float at, float f, float q, float len, params (float at, float v)[] loud)
        {
            var bp = new CellSounds.Biquad();
            bp.Bandpass(f, q);
            var noise = new System.Random(Random.Range(0, int.MaxValue));
            int start = Mathf.RoundToInt(at * Rate);
            for (int i = 0; i < len * Rate && start + i < o.Length; i++)
                o[start + i] += bp.Run((float)(noise.NextDouble() * 2.0 - 1.0)) * CellSounds.Lin(i / (float)Rate, loud);
        }

        /// "Jaw snap": a sharp click of noise with a duller one under it, and a tiny low knock, 0.08 s.
        public static float[] JawSnap(float p)
        {
            var o = new float[Mathf.CeilToInt(0.08f * Rate)];
            Noise(o, 0f, 2400f * p, 2.5f, 0.06f, (0f, 0f), (0.001f, 1f), (0.012f, 0.35f), (0.05f, 0f));
            Noise(o, 0f, 900f * p, 1f, 0.05f, (0f, 0f), (0.002f, 0.5f), (0.035f, 0f));
            double phase = 0;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2.0 * System.Math.PI * CellSounds.Exp(t, (0f, 220f * p), (0.06f, 120f * p)) / Rate;
                o[i] += (float)System.Math.Sin(phase) * CellSounds.Lin(t, (0f, 0f), (0.005f, 0.3f), (0.06f, 0f));
            }
            return o;
        }

        /// "Scrape, longer and dampened": three long, slow strokes of rising noise with a little grit in them, muffled, 1.95 s.
        public static float[] LongSoftScrape(float p)
        {
            var o = new float[Mathf.CeilToInt(1.95f * Rate)];
            var noise = new System.Random(Random.Range(0, int.MaxValue));
            for (int stroke = 0; stroke < 3; stroke++)
            {
                float at = stroke * 0.66f;
                var bp = new CellSounds.Biquad();
                int start = Mathf.RoundToInt(at * Rate);
                for (int i = 0; i < 0.6f * Rate && start + i < o.Length; i++)
                {
                    float t = i / (float)Rate;
                    bp.Bandpass(CellSounds.Exp(t, (0f, 900f * p), (0.44f, 1800f * p)), 1.2f);
                    o[start + i] += bp.Run((float)(noise.NextDouble() * 2.0 - 1.0)) * CellSounds.Lin(t, (0f, 0f), (0.08f, 0.95f - stroke * 0.08f), (0.54f, 0f));
                }
                FishStage.FishSounds.Grains(o, noise, at, p, 16, 0.4f, 2000f, 5000f, 1.5f, 0.25f, 0.006f);
            }
            var muffle = new CellSounds.Biquad();
            muffle.Lowpass(850f, 0.5f);
            for (int i = 0; i < o.Length; i++) o[i] = muffle.Run(o[i]);
            return o;
        }

        /// "Gentle howl": one long, soft note that rises (240 Hz to 400, then 420), holds, and sinks away (260), 2.1 s.
        public static float[] GentleHowl(float p) =>
            FishStage.FishSounds.SongVoice(p, 2.1f, 1100f, 0.9f, 4.5f, 3f, 0.3f, 0.08f, new[] { (0f, 240f), (0.5f, 400f), (1.3f, 420f), (2.05f, 260f) }, new[] { (0f, 0f), (0.3f, 0.36f), (1.4f, 0.34f), (2.05f, 0f) });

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

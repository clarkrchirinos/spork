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
        public const string StepName = "Soft pad", JumpName = "Hup!", FriendName = "Warm hum", BiteName = "Jaw snap", DigName = "Scrape, longer and dampened", MateName = "Gentle howl", GrowlName = "Single growl", FruitName = "Apple crunch", MeatName = "Juicy meat";
        /// Loudness before the effects volume. Steps are quiet: they play a lot.
        public const float StepVolume = 0.07f, JumpVolume = 0.35f, FriendVolume = 0.5f, BiteVolume = 0.45f, DigVolume = 0.5f, MateVolume = 0.5f, GrowlVolume = 0.45f, FruitVolume = 0.2f, MeatVolume = 0.25f;
        /// Steps closer together than this don't each make a sound (many legs, or sprinting).
        public const float StepGap = 0.14f;

        public readonly List<AudioClip> step = new List<AudioClip>(), jump = new List<AudioClip>(), friend = new List<AudioClip>(),
            bite = new List<AudioClip>(), dig = new List<AudioClip>(), mate = new List<AudioClip>(), growl = new List<AudioClip>(), fruit = new List<AudioClip>(), meat = new List<AudioClip>();
        public AudioSource flat;
        /// The digging has its own, so it can stop when the digging does.
        public AudioSource digging;
        /// So does the munching, so quick bites don't pile up on each other.
        public AudioSource munching;
        /// How many times each sound has played (for checks).
        public int steps, jumps, friends, bites, digs, mateCalls, growls, munches, meatMunches;

        public void Build()
        {
            flat = gameObject.AddComponent<AudioSource>();
            flat.playOnAwake = false;
            flat.spatialBlend = 0f;
            digging = gameObject.AddComponent<AudioSource>();
            digging.playOnAwake = false;
            digging.spatialBlend = 0f;
            munching = gameObject.AddComponent<AudioSource>();
            munching.playOnAwake = false;
            munching.spatialBlend = 0f;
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
                growl.Add(CellSounds.Clip(GrowlName + " " + i, Level(SingleGrowl(RandomPitch()))));
                mate.Add(CellSounds.Clip(MateName + " " + i, Level(GentleHowl(RandomPitch()))));
            }
            // A real recording of someone biting an apple (Joseph Sardin, BigSoundBank #1114, CC0), cut to 1.5 s.
            var apple = CellSounds.Samples(Resources.Load<AudioClip>("Sounds/AppleCrunch"));
            if (apple != null) fruit.Add(CellSounds.Clip(FruitName, Level(apple)));
            // Another: someone messily eating a chicken leg (ProductionNow, Freesound #234237, CC0), cut to 1.257 s.
            var juicy = CellSounds.Samples(Resources.Load<AudioClip>("Sounds/JuicyMeat"));
            if (juicy != null) meat.Add(CellSounds.Clip(MeatName, Level(juicy)));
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

        /// Your creature eats fruit or a berry. One munch covers the quick bites that come while it plays.
        public void EatFruit() => Munch(fruit, FruitVolume, Random.Range(0.95f, 1.05f), ref munches);
        /// ... or meat (always at its own pitch, so it is as long as the user asked for).
        public void EatMeat() => Munch(meat, MeatVolume, 1f, ref meatMunches);

        void Munch(List<AudioClip> clips, float volume, float pitch, ref int count)
        {
            // Changing from fruit to meat starts the new sound at once.
            if (clips.Count == 0 || (munching.isPlaying && clips.Contains(munching.clip))) return;
            munching.clip = clips[Random.Range(0, clips.Count)];
            munching.volume = volume * GameSettings.Effects;
            munching.pitch = pitch;
            munching.Play();
            count++;
        }

        /// "Single growl", the smooth one: soft, round, hollow thuds about 35 times a second that swell up, then slow and fade.
        /// Every thud eases in, and there is no noise in it, so it doesn't crackle. 1.3 s.
        public static float[] SingleGrowl(float p)
        {
            const float len = 1.1f;
            // The hollows each thud rings in: pitch, how long it rings, how loud.
            var hollows = new[] { (130f, 0.02f, 0.4f), (265f, 0.016f, 0.65f), (480f, 0.013f, 1f), (760f, 0.008f, 0.14f) };
            var o = new float[Mathf.CeilToInt((len + 0.2f) * Rate)];
            for (float at = 0f; at < len;)
            {
                float k = at / len;
                float loud = (k < 0.5f ? Mathf.Pow(k / 0.5f, 1.5f) : Mathf.Pow(1f - (k - 0.5f) / 0.5f, 1.4f)) * Random.Range(0.88f, 1.08f);
                float tone = (0.9f + 0.12f * Mathf.Sin(Mathf.PI * k)) * p * Random.Range(0.98f, 1.02f);
                int from = Mathf.FloorToInt(at * Rate);
                foreach (var (hz, ring, amount) in hollows)
                {
                    float w = 2f * Mathf.PI * hz * tone;
                    int n = Mathf.Min(o.Length - from, Mathf.CeilToInt(ring * 9f * Rate));
                    for (int i = 0; i < n; i++)
                    {
                        float x = i / (float)Rate, rise = x < 0.006f ? 0.5f - 0.5f * Mathf.Cos(Mathf.PI * x / 0.006f) : 1f;
                        o[from + i] += loud * amount * Mathf.Sin(w * x) * Mathf.Exp(-x / ring) * rise;
                    }
                }
                at += (0.027f + 0.03f * k * k) * Random.Range(0.93f, 1.07f);
            }
            // (The page's filter counts its sharpness in decibels: 0.6 there is 1.07 here.)
            var soft = new CellSounds.Biquad();
            var softer = new CellSounds.Biquad();
            soft.Lowpass(1000f, 1.07f);
            softer.Lowpass(1000f, 1.07f);
            for (int i = 0; i < o.Length; i++) o[i] = softer.Run(soft.Run(o[i]));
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

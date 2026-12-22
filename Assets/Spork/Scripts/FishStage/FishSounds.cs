using System.Collections.Generic;
using Spork.Gameplay;
using Spork.Menu;
using UnityEngine;

namespace Spork.FishStage
{
    /// The fish stage's sound effects, made in code like the cell stage's (CellSounds). They go through the effects volume.
    /// The sound picker page (Fish stage tab) has the same sounds, built the same way.
    public class FishSounds : MonoBehaviour
    {
        public const int Rate = CellSounds.Rate;
        /// How many slightly different versions of each sound are made (a random one plays each time).
        public const int Versions = 6;
        /// Pitch changes by up to this many octaves either way (as on the picker page).
        public const float PitchRange = 0.12f;
        /// The tail whoosh's loudness before the effects volume.
        public const float SwishVolume = 0.12f;
        /// The swimming sound: "Tail whoosh", the user's pick from the sound picker.
        public const string SwishName = "Tail whoosh";

        public readonly List<AudioClip> swish = new List<AudioClip>();
        public AudioSource flat;
        /// How many times each sound has played (for checks).
        public int swishes;

        public void Build()
        {
            flat = gameObject.AddComponent<AudioSource>();
            flat.playOnAwake = false;
            flat.spatialBlend = 0f;
            // Pitch and depth both vary, like on the picker page.
            for (int i = 0; i < Versions; i++)
                swish.Add(CellSounds.Clip(SwishName + " " + i, CellSounds.Depth(TailWhoosh(RandomPitch()), RandomDepth())));
            for (int i = 0; i < Versions; i++)
                crunch.Add(CellSounds.Clip(CrunchName + " " + i, CellSounds.Depth(PotatoChip(RandomPitch()), RandomDepth())));
            // The mating call: three versions (it is heard rarely).
            for (int i = 0; i < 3; i++)
                mate.Add(CellSounds.Clip(MateName + " " + i, CellSounds.Depth(LowSongSoft(RandomPitch()), RandomDepth())));
        }

        static float RandomPitch() => Mathf.Pow(2f, Random.Range(-1f, 1f) * PitchRange);
        static float RandomDepth() => 0.45f + Random.Range(-1f, 1f) * 0.25f;

        /// One whoosh, for one swish of the tail.
        public void Swish()
        {
            if (swish.Count == 0) return;
            flat.PlayOneShot(swish[Random.Range(0, swish.Count)], SwishVolume * GameSettings.Effects);
            swishes++;
        }

        /// The eating sound: "Potato chip", the user's pick from the sound picker.
        public const string CrunchName = "Potato chip";
        /// Its loudness before the effects volume.
        public const float CrunchVolume = 0.55f;
        public readonly List<AudioClip> crunch = new List<AudioClip>();
        public int crunches;

        /// One crunch (eating, and each nibble while munching seaweed).
        public void Crunch()
        {
            if (crunch.Count == 0) return;
            flat.PlayOneShot(crunch[Random.Range(0, crunch.Count)], CrunchVolume * GameSettings.Effects);
            crunches++;
        }

        /// Crunch grains: lots of tiny clicks of noise, each through its own band picked at random between lo and hi,
        /// spread over dur seconds and thinning out (as on the picker page).
        internal static void Grains(float[] o, System.Random r, float at, float p, int count, float dur, float lo, float hi, float q, float amp, float len)
        {
            for (int g = 0; g < count; g++)
            {
                float a = at + (float)r.NextDouble() * dur;
                var bp = new CellSounds.Biquad();
                bp.Bandpass((lo + (float)r.NextDouble() * (hi - lo)) * p, q);
                float v = amp * (0.4f + 0.6f * (float)r.NextDouble()) * (1f - (a - at) / dur * 0.6f);
                int start = Mathf.RoundToInt(a * Rate), n = Mathf.CeilToInt((len + 0.002f) * Rate);
                for (int i = 0; i < n && start + i < o.Length; i++)
                {
                    float t = i / (float)Rate;
                    float e = t < 0.0008f ? t / 0.0008f * v : Mathf.Max(0f, v * (1f - (t - 0.0008f) / (len - 0.0008f)));
                    o[start + i] += bp.Run((float)(r.NextDouble() * 2.0 - 1.0)) * e;
                }
            }
        }

        /// "Potato chip": a quick, airy, brittle crackle (bright grains, with a few lower ones under them), 0.25 s.
        public static float[] PotatoChip(float p)
        {
            var o = new float[Mathf.CeilToInt(0.25f * Rate)];
            var r = new System.Random(Random.Range(0, int.MaxValue));
            Grains(o, r, 0f, p, 40, 0.12f, 3000f, 8000f, 1.5f, 0.7f, 0.004f);
            Grains(o, r, 0f, p, 10, 0.08f, 1500f, 3000f, 1f, 0.4f, 0.008f);
            return o;
        }

        /// The mating call: "Low song, soft", the user's pick from the sound picker.
        public const string MateName = "Low song, soft";
        /// Its loudness before the effects volume.
        public const float MateVolume = 0.6f;
        public readonly List<AudioClip> mate = new List<AudioClip>();
        public int mateCalls;

        /// The fish calls for a mate.
        public void MateCall()
        {
            if (mate.Count == 0) return;
            flat.PlayOneShot(mate[Random.Range(0, mate.Count)], MateVolume * GameSettings.Effects);
            mateCalls++;
        }

        /// "Low song, soft": a low note that slides up (200 Hz to 300, then 340) and sinks back (240), sung by a soft,
        /// natural voice: three sine partials with an uneven wobble, plus breath that follows the pitch, all muffled.
        /// Swells in over 0.4 s and fades out by 1.6 s.
        public static float[] LowSongSoft(float p) =>
            SongVoice(p, 1.65f, 900f, 1.2f, 4.5f, 2.5f, 0.3f, 0.08f, new[] { (0f, 200f), (0.5f, 300f), (1.1f, 340f), (1.6f, 240f) }, new[] { (0f, 0f), (0.4f, 0.38f), (1.2f, 0.34f), (1.6f, 0f) });

        /// A soft, natural voice singing one gliding note (songVoice on the picker page): notes are the pitches it slides
        /// between (seconds, Hz), loud is how it swells and fades, vibA and vibDepth its wobble, second and third its overtones.
        internal static float[] SongVoice(float p, float len, float cut, float breathy, float vibA, float vibDepth, float second, float third, (float at, float v)[] notes, (float at, float v)[] loud)
        {
            var o = new float[Mathf.CeilToInt(len * Rate)];
            var lp = new CellSounds.Biquad();
            lp.Lowpass(cut, 0.6f);
            var breath = new CellSounds.Biquad();
            var noise = new System.Random(Random.Range(0, int.MaxValue));
            float[] mult = { 1f, 2f, 3f }, amp = { 1f, second, third };
            var phase = new double[3];
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                float f = CellSounds.Exp(t, notes) * p;
                // Two wobbles at different speeds, added together, so the wobble is uneven like a real voice.
                float wob = (Mathf.Sin(2f * Mathf.PI * vibA * t) + Mathf.Sin(2f * Mathf.PI * vibA * 1.37f * t)) * vibDepth * p;
                float s = 0f;
                for (int k = 0; k < 3; k++)
                {
                    phase[k] += 2.0 * System.Math.PI * (f * mult[k] + wob * mult[k]) / Rate;
                    s += (float)System.Math.Sin(phase[k]) * amp[k];
                }
                breath.Bandpass(f * 2f, 7f);
                s += breath.Run((float)(noise.NextDouble() * 2.0 - 1.0)) * breathy;
                o[i] = lp.Run(s) * CellSounds.Lin(t, loud);
            }
            return o;
        }

        /// "Tail whoosh": noise through a lowpass that opens then closes (250 Hz up to 950 and back down), swelling
        /// and fading over 0.75 s: a full, deep whoosh of water.
        public static float[] TailWhoosh(float p)
        {
            var o = new float[Mathf.CeilToInt(0.75f * Rate)];
            var lp = new CellSounds.Biquad();
            var noise = new System.Random(Random.Range(0, int.MaxValue));
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                lp.Lowpass(CellSounds.Exp(t, (0f, 250f * p), (0.28f, 950f * p), (0.72f, 280f * p)), 1.2f);
                float g = CellSounds.Lin(t, (0f, 0f), (0.22f, 1f), (0.72f, 0f));
                o[i] = lp.Run((float)(noise.NextDouble() * 2.0 - 1.0)) * g;
            }
            return o;
        }
    }
}

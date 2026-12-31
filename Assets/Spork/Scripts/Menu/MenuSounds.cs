using Spork.Gameplay;
using UnityEngine;

namespace Spork.Menu
{
    /// The menu's music and the asteroid cutscene's sounds, made in code like CellSounds, all but the menu's song.
    /// Music goes through the music volume, everything else through the effects volume.
    /// The same tune is on the sound picker page (Tools/sounds, the "Music" kind), built the same way.
    public class MenuSounds : MonoBehaviour
    {
        public const int Rate = CellSounds.Rate;

        /// The menu music: "Piano and strings", the user's pick for the trailer and then for the menu too (made with ElevenLabs).
        /// A whole song, not a short loop: it ends softly and starts again.
        public const string MenuTuneName = "Piano and strings";
        /// The asteroid cutscene's and the great ship's music: "Deep space", the user's pick from the sound picker.
        public const string TuneName = "Deep space";
        /// Each tune made from notes (see TuneMaker) is one seamless loop this long.
        public const float TuneLength = 16f;
        /// The music's own loudness before the music volume, and the effects' loudness before the effects volume.
        public const float MusicBase = 0.55f, HumBase = 0.35f, RumbleBase = 0.55f;
        /// The menu's song is recorded about half as loud as the tunes, so it is turned up to match.
        public const float MenuMusicBase = 0.95f;
        float musicBase = MusicBase;

        public AudioClip music, hum, roar, splash, boom, rumble, crack;
        public AudioSource musicSource, humSource, rumbleSource, fx;
        /// How far each loop is faded in (0 to 1): the cutscene fades them in and out.
        public float musicFade = 1f, humFade = 0f, rumbleFade = 0f;
        /// How many times each effect has played (for checks).
        public int roars, splashes, booms, cracks, explosions;

        /// Builds the menu's music, or for the cutscene its own music and effects.
        public void Build(bool effects)
        {
            music = Tune(effects ? TuneName : MenuTuneName);
            musicBase = effects ? MusicBase : MenuMusicBase;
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
            if (musicSource != null) musicSource.volume = musicBase * Mathf.Clamp01(musicFade) * m;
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

        public static float[] Normalise(float[] o, float to = 0.85f)
        {
            float peak = 1e-6f;
            foreach (var x in o) peak = Mathf.Max(peak, Mathf.Abs(x));
            for (int i = 0; i < o.Length; i++) o[i] *= to / peak;
            return o;
        }

        static System.Random Noise() => CellSounds.NewNoise();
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

        /// The creature creator's music: "Curious", the user's pick from the sound picker.
        public const string CreatorTuneName = "Curious";
        /// The fish stage's background music: "Deep current, no bells", the user's pick from the sound picker.
        public const string FishTuneName = "Deep current, no bells";
        /// Its own loudness before the music volume: calm, so it sits behind the game.
        public const float FishMusicBase = 0.4f;
        /// The creature stage's background music: "Meadow breeze", the user's pick from the sound picker.
        public const string LandTuneName = "Meadow breeze";
        /// Its own loudness before the music volume.
        public const float LandMusicBase = 0.2f;
        /// The cell stage's background music: "Tiny explorer with bells", the user's pick from the sound picker.
        public const string CellTuneName = "Tiny explorer with bells";
        /// Its own loudness before the music volume.
        public const float CellMusicBase = 0.3f;

        /// The song the tribe dances to round the fire: "Dancing embers", the user's pick from the sound picker.
        public const string DanceTuneName = "Dancing embers";
        public const float DanceMusicBase = 0.5f;

        /// One of the tunes. They are made once in the editor (Spork > Make Tunes, see TuneMaker) and kept as sound files: working
        /// them out takes seconds, which every start of a stage used to wait for.
        public static AudioClip Tune(string name) => Resources.Load<AudioClip>("Sounds/Tunes/Tune " + name);
    }
}

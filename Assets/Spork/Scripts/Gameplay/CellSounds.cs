using System.Collections.Generic;
using Spork.Menu;
using UnityEngine;

namespace Spork.Gameplay
{
    /// The cell stage's sounds, built in code from the same recipes as the sound picker page (Tools/sounds):
    /// "Soft stroke" for swimming, the real "Low falling call" orca recording for big cells, and
    /// "Bubble blub, dampened" for eating, and "Round pop" for bubbles that spikes pop. Each is baked into a few versions with small changes in pitch and depth,
    /// so repeats never sound quite the same. Swim strokes always keep the same length.
    public class CellSounds : MonoBehaviour
    {
        public const int Rate = 44100;
        /// Length of one swim stroke ("Soft stroke"). It plays once for every wag of the flagellum while swimming.
        public const float SwimStroke = 0.85f;
        /// Pitch changes stay within about a semitone and a half either way.
        public const float PitchRange = 0.12f;
        /// Orca calls sit in the background, well under the swim and eat sounds.
        public const float OrcaVolume = 0.3f;
        /// Orca calls across the whole pool are spaced this far apart (seconds): about 2 every 30 seconds.
        public static readonly Vector2 OrcaGap = new Vector2(13f, 17f);
        float orcaQuietUntil;
        const int Versions = 6;

        public readonly List<AudioClip> swish = new List<AudioClip>(), blub = new List<AudioClip>(), orca = new List<AudioClip>(), pop = new List<AudioClip>(), roar = new List<AudioClip>(),
            hurt = new List<AudioClip>(), bigHurt = new List<AudioClip>(), mate = new List<AudioClip>(), shock = new List<AudioClip>();
        /// How many times each sound has played (for checks).
        public int swims, blubs, calls, pops, smallPops, roars, hurts, bigHurts, mateCalls, shocks;
        /// The pitch the last orca call was given (for checks).
        public float lastPitch;
        AudioSource flat, tiny;

        /// The current's rushing water: one long loop, playing all the time, as loud as the nearest current is close.
        public AudioClip currentLoop;
        AudioSource rush;
        /// How loud the rush is right beside or inside a current, and how far away it can still be heard.
        public const float CurrentVolume = 0.45f, CurrentHearing = 26f;
        /// How loud the rush is playing right now (0 to CurrentVolume).
        public float RushVolume => rush != null ? rushLevel : 0f;
        float rushTarget, rushLevel;

        /// Every effect is scaled by the effects volume from the settings (the music has its own volume).
        public static float Fx => GameSettings.Effects;
        /// How loud the rush source really plays, once the effects volume is applied (for checks).
        public float RushSourceVolume => rush != null ? rush.volume : 0f;

        /// How loud the current sounds from this far away (0 inside it): full at the edge, fading out with distance.
        public static float CurrentLoudness(float distance)
        {
            float k = 1f - Mathf.Clamp01(distance / CurrentHearing);
            return CurrentVolume * k * k;
        }

        /// Sets how close the player is to the nearest current. The rush eases to its new loudness rather than jumping.
        public void NearCurrent(float distance) => rushTarget = CurrentLoudness(distance);

        /// Eases the rush toward its loudness. Called every frame (dt is the frame time).
        public void StepRush(float dt)
        {
            if (rush == null) return;
            rushLevel = Mathf.MoveTowards(rushLevel, rushTarget, dt * 0.5f);
            rush.volume = rushLevel * Fx;
        }

        void Update() => StepRush(Time.deltaTime);

        public void Build()
        {
            flat = gameObject.AddComponent<AudioSource>();
            flat.playOnAwake = false;
            flat.spatialBlend = 0f;
            // Small bubbles: the same round pop, played higher and quieter.
            tiny = gameObject.AddComponent<AudioSource>();
            tiny.playOnAwake = false;
            tiny.spatialBlend = 0f;
            tiny.pitch = 1.7f;
            // Currents: the Deep rush loop, on and on, quiet until the player nears a current.
            var loops = new List<AudioClip>();
            var batch = new Batch();
            batch.Add(loops, "Deep rush", () => DeepRush(8f));
            MakeEffects(batch);
            batch.Make();
            currentLoop = loops[0];
            rush = gameObject.AddComponent<AudioSource>();
            rush.clip = currentLoop;
            rush.loop = true;
            rush.playOnAwake = false;
            rush.spatialBlend = 0f;
            rush.volume = 0f;
            if (Application.isPlaying) rush.Play();
        }

        void MakeEffects(Batch batch)
        {
            // Swimming: pitch and depth both vary, length never does.
            Vary(batch, swish, "Swish", Versions, (p, d) => Depth(Stroke(p), d));
            Vary(batch, slowSwish, "Slow swish", Versions, (p, d) => Depth(Stroke(p, SlowStretch, SlowTone), SlowDepth));
            // Cell: pitch varies, depth stays put.
            Vary(batch, blub, "Blub", Versions, (p, d) => Depth(Blub(p * 0.9f), 0.45f));
            // Bubble pop: pitch and depth both vary.
            Vary(batch, pop, "Pop", Versions, (p, d) => Depth(Pop(p), d));
            // Roar: pitch varies a little, and it always sounds a bit deep in the water.
            Vary(batch, roar, "Roar", 4, (p, d) => Depth(Roar(p), 0.5f));
            // Hurt: pitch and depth both vary. Normal cells squeak; big cells grunt.
            Vary(batch, hurt, "Hurt", Versions, (p, d) => Depth(SoftSqueak(p), d));
            Vary(batch, bigHurt, "Big hurt", Versions, (p, d) => Depth(GruntSqueak(p), d));
            // Mating call: the longer Three-note song, a little deep in the water, pitch varying slightly.
            Vary(batch, mate, "Mating call", 3, (p, d) => Depth(MateSong(Mathf.Lerp(1f, p, 0.5f)), 0.4f));
            // Shocks: the "Underwater BZZT" the user picked.
            batch.Add(shock, "Shock bzzt", () => Depth(ShockBzzt(), 0.3f));
            // Orca: depth is baked into versions here; pitch changes at play time (as on the picker page).
            var source = Resources.Load<AudioClip>("Sounds/OrcaLow");
            var raw = Samples(source);
            if (raw != null)
                for (int i = 0; i < 4; i++) { float deep = Random.Range(0.6f, 0.9f); batch.Add(orca, "Orca " + i, () => Depth(raw, deep)); }
            else if (source != null) orca.Add(source);
        }

        /// Several versions of one sound, each with its own pitch and depth.
        static void Vary(Batch batch, List<AudioClip> into, string name, int count, System.Func<float, float, float[]> make)
        {
            for (int i = 0; i < count; i++) { float p = RandomPitch(), d = RandomDepth(); batch.Add(into, name + " " + i, () => make(p, d)); }
        }

        static float RandomPitch() => Mathf.Pow(2f, Random.Range(-1f, 1f) * PitchRange);
        static float RandomDepth() => 0.45f + Random.Range(-1f, 1f) * 0.25f;
        static T Pick<T>(List<T> list) => list[Random.Range(0, list.Count)];

        /// Sounds out in the pool (pops, hurts) are heard at full loudness this close to the player, fading to nothing this far away.
        public const float HearFull = 12f, HearMax = 40f;

        /// How loud a sound this far from the player is, from 1 (close) to 0 (too far to hear).
        public static float Nearness(float distance) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HearFull, HearMax, distance));

        /// How loud a sound at this spot is, judged by how far it is from the player.
        static float NearPlayer(Vector3 at)
        {
            var p = CellStageGame.Instance != null ? CellStageGame.Instance.player : null;
            if (p == null) return 1f;
            var d = at - p.transform.position;
            d.y = 0f;
            return Nearness(d.magnitude);
        }

        /// The stroke while the cell slows down or drifts: this much slower, this muffled, this much deeper in the water, and quieter.
        public const float SlowStretch = 1.8f, SlowTone = 0.5f, SlowDepth = 0.8f, SwimVolume = 0.4f, SlowVolume = 0.2f;
        public readonly List<AudioClip> slowSwish = new List<AudioClip>();
        public int slowSwims;

        /// One slow, dampened stroke, for a wag of the flagellum while the cell isn't swimming.
        public void SwimSlow()
        {
            if (slowSwish.Count == 0) return;
            flat.PlayOneShot(Pick(slowSwish), SlowVolume * Fx);
            slowSwims++;
        }

        public void Swim()
        {
            if (swish.Count == 0) return;
            flat.PlayOneShot(Pick(swish), SwimVolume * Fx);
            swims++;
        }

        public void Blub()
        {
            if (blub.Count == 0) return;
            flat.PlayOneShot(Pick(blub), 0.7f * Fx);
            blubs++;
        }

        public void Pop(Vector3 at)
        {
            float k = NearPlayer(at);
            if (pop.Count == 0 || k <= 0.01f) return;
            flat.PlayOneShot(Pick(pop), 0.6f * k * Fx);
            pops++;
        }

        /// The player's mating call, played when they press Call Mate.
        public void MateCall()
        {
            if (mate.Count == 0) return;
            flat.PlayOneShot(Pick(mate), 0.55f * Fx);
            mateCalls++;
        }

        /// A cell got hurt: a soft quick squeak, or a low grunt if it is a big cell.
        public void Hurt(bool big, Vector3 at)
        {
            var list = big ? bigHurt : hurt;
            float k = NearPlayer(at);
            if (list.Count == 0 || k <= 0.01f) return;
            flat.PlayOneShot(Pick(list), (big ? 0.6f : 0.5f) * k * Fx);
            if (big) bigHurts++; else hurts++;
        }

        /// A cell got shocked by a spark organ: the shock sound.
        public void Shock(Vector3 at)
        {
            float k = NearPlayer(at);
            if (shock.Count == 0 || k <= 0.01f) return;
            flat.PlayOneShot(Pick(shock), 0.55f * k * Fx);
            shocks++;
        }

        /// "Underwater BZZT" (the user's pick): a rough buzz made of tiny sparks snapping very fast at an uneven rate,
        /// with no clean electric tone under it, muffled by the water around the cell.
        public static float[] ShockBzzt()
        {
            const float d = 0.4f, f = 105f, jit = 1.2f, crackle = 0.004f;
            var o = new float[Mathf.CeilToInt(d * Rate)];
            var rnd = new System.Random(9);
            var band = new Biquad(); band.Bandpass(1700f, 0.6f);
            var body = new Biquad(); body.Bandpass(1700f * 0.45f, 1.2f);
            var muffle = new Biquad(); muffle.Lowpass(1500f, 0.7f);
            float ph = 0f, since = 1f, rate = f, amp = 1f, peak = 1e-6f;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                // The snapping rate wanders about, so the buzz is ragged rather than a steady hum.
                rate = Mathf.Clamp(rate + (f - rate) * 0.002f + (float)(rnd.NextDouble() * 2.0 - 1.0) * f * jit * 0.08f, f * 0.55f, f * 1.6f);
                ph += rate / Rate;
                if (ph >= 1f) { ph -= 1f; since = 0f; amp = 0.5f + (float)rnd.NextDouble() * 0.5f; }
                since += 1f / Rate;
                float snap = Mathf.Exp(-since * rate * 6f) * amp;
                float n = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float pop = rnd.NextDouble() < crackle ? (float)(rnd.NextDouble() * 2.0 - 1.0) * 2.5f : 0f;
                o[i] = muffle.Run(band.Run(n * snap * 2.2f + pop) + body.Run(n * snap) * 1.3f)
                     * Lin(t, (0f, 0f), (0.008f, 1f), (0.28f, 0.85f), (d, 0f));
                peak = Mathf.Max(peak, Mathf.Abs(o[i]));
            }
            for (int i = 0; i < o.Length; i++) o[i] *= 0.85f / peak;
            return o;
        }


        /// A little bubble popping after a big one burst.
        public void PopSmall(Vector3 at)
        {
            float k = NearPlayer(at);
            if (pop.Count == 0 || tiny == null || k <= 0.01f) return;
            tiny.PlayOneShot(Pick(pop), 0.18f * k * Fx);
            smallPops++;
        }

        /// An orca call from a big cell, heard from where it is and following it as it swims.
        /// True if an orca call may play now (none has played in the last OrcaGap seconds).
        public bool OrcaReady => Time.time >= orcaQuietUntil;

        /// Plays the call unless another big cell called recently. True if it played.
        /// How loud a big cell's roar is: well above the background orca calls, since it means trouble.
        public const float RoarVolume = 0.6f;

        /// A big cell roars as it starts to chase. The sound comes from the cell, and keeps the orca calls quiet a moment.
        public void Roar(Transform from)
        {
            if (roar.Count == 0 || from == null) return;
            orcaQuietUntil = Mathf.Max(orcaQuietUntil, Time.time + 6f);
            var go = new GameObject("Roar");
            go.transform.SetParent(from, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = Pick(roar);
            s.volume = RoarVolume * Fx;
            s.spatialBlend = 0.5f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 15f;
            s.maxDistance = 90f;
            s.dopplerLevel = 0f;
            s.Play();
            if (Application.isPlaying) Destroy(go, s.clip.length + 0.2f);
            roars++;
        }

        public bool Call(Transform from)
        {
            if (orca.Count == 0 || from == null || !OrcaReady) return false;
            orcaQuietUntil = Time.time + Random.Range(OrcaGap.x, OrcaGap.y);
            var go = new GameObject("Orca call");
            go.transform.SetParent(from, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = Pick(orca);
            s.pitch = lastPitch = RandomPitch();
            // In the background: quiet, deep, and only partly placed in space so it feels like it's out in the water.
            s.volume = OrcaVolume * Fx;
            s.spatialBlend = 0.6f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 18f;
            s.maxDistance = 80f;
            s.dopplerLevel = 0f;
            s.Play();
            if (Application.isPlaying) Destroy(go, s.clip.length / s.pitch + 0.2f);
            calls++;
            return true;
        }

        // ---------------- Recipes ----------------

        /// "Deep rush": low, heavy rushing water that rolls in slow swells. Built as a seamless loop of the given length:
        /// the end is faded into the start so it can play on and on without a seam.
        public static float[] DeepRush(float seconds)
        {
            const float fade = 1f;
            int n = Mathf.CeilToInt(seconds * Rate), f = Mathf.CeilToInt(fade * Rate);
            var raw = new float[n + f];
            var lp = new Biquad();
            var noise = CellSounds.NewNoise();
            // The swell repeats a whole number of times in the loop, so the loop point lands in the same place in it.
            float swell = Mathf.Max(1, Mathf.Round(seconds * 0.45f)) / seconds;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                lp.Lowpass(420f + Mathf.Sin(t * swell * Mathf.PI * 2f) * 160f, 0.9f);
                raw[i] = lp.Run((float)(noise.NextDouble() * 2.0 - 1.0));
            }
            var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = raw[i];
            // Equal-power crossfade: the extra second after the end blends into the first second.
            for (int i = 0; i < f; i++)
            {
                float k = i / (float)f;
                o[i] = raw[n + i] * Mathf.Cos(k * Mathf.PI * 0.5f) + raw[i] * Mathf.Sin(k * Mathf.PI * 0.5f);
            }
            float peak = 0f;
            foreach (var x in o) peak = Mathf.Max(peak, Mathf.Abs(x));
            if (peak > 0f) for (int i = 0; i < n; i++) o[i] *= 0.85f / peak;
            return o;
        }

        /// "Roar": a low, rough growl that rises then falls, with a breathy rush under it, over 1.3 s.
        public static float[] Roar(float p)
        {
            const float len = 1.3f;
            var o = new float[Mathf.CeilToInt(len * Rate)];
            var lp = new Biquad();
            lp.Lowpass(950f, 0.7f);
            var breath = new Biquad();
            breath.Bandpass(320f * p, 0.8f);
            var noise = CellSounds.NewNoise();
            double phase = 0;
            float jitter = 0f;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(noise.NextDouble() * 2.0 - 1.0);
                jitter = jitter * 0.995f + n * 0.005f;
                float f = Exp(t, (0f, 58f * p), (0.28f, 84f * p), (len, 46f * p)) * (1f + jitter * 2f);
                phase += f / Rate;
                float saw = 2f * (float)(phase - System.Math.Floor(phase)) - 1f;
                // The growl: the tone shudders about 26 times a second.
                float growl = 0.62f + 0.38f * Mathf.Sin(t * 26f * Mathf.PI * 2f);
                float g = Lin(t, (0f, 0f), (0.12f, 1f), (0.75f, 0.85f), (len, 0f));
                o[i] = lp.Run(saw * growl * 0.8f + breath.Run(n) * 0.9f) * g;
            }
            return o;
        }

        /// "Soft stroke": a muffled push of water. Noise through a lowpass that opens then closes, swelling and fading over 0.8 s.
        /// slow stretches it out, and tone below 1 muffles it.
        public static float[] Stroke(float p, float slow = 1f, float tone = 1f)
        {
            var o = new float[Mathf.CeilToInt(SwimStroke * slow * Rate)];
            var lp = new Biquad();
            var noise = CellSounds.NewNoise();
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate / slow;
                lp.Lowpass(Exp(t, (0f, 220f * p), (0.3f, 700f * p), (0.8f, 180f * p)) * tone, 0.8f);
                float g = Lin(t, (0f, 0f), (0.3f, 1f), (0.8f, 0f));
                o[i] = lp.Run((float)(noise.NextDouble() * 2.0 - 1.0)) * g;
            }
            return o;
        }

        /// "Swish, slower": noise through a band that sweeps up then down, swelling and fading over 0.9 s.
        public static float[] Swish(float p)
        {
            const float d = 1.5f;
            var o = new float[Mathf.CeilToInt(0.65f * d * Rate)];
            var bp = new Biquad();
            var noise = CellSounds.NewNoise();
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Exp(t, (0f, 380f * p), (0.25f * d, 1400f * p), (0.6f * d, 480f * p));
                bp.Bandpass(f, 1.1f);
                float g = Lin(t, (0f, 0f), (0.18f * d, 0.9f), (0.6f * d, 0f));
                o[i] = bp.Run((float)(noise.NextDouble() * 2.0 - 1.0)) * g;
            }
            return o;
        }

        /// "Bubble blub, dampened": two rising bubbles, blub blub, muffled.
        public static float[] Blub(float p)
        {
            var o = new float[Mathf.CeilToInt(0.34f * Rate)];
            foreach (var (at, f0, f1) in new[] { (0f, 230f, 540f), (0.17f, 190f, 450f) })
            {
                double phase = 0;
                int start = Mathf.RoundToInt(at * Rate), end = Mathf.Min(o.Length, start + Mathf.RoundToInt(0.15f * Rate));
                for (int i = start; i < end; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float f = Exp(t, (0f, f0 * p), (0.075f, f1 * p));
                    phase += 2.0 * System.Math.PI * f / Rate;
                    o[i] += (float)System.Math.Sin(phase) * Lin(t, (0f, 0f), (0.03f, 0.9f), (0.13f, 0f));
                }
            }
            var lp = new Biquad();
            lp.Lowpass(520f, 0.3f);
            for (int i = 0; i < o.Length; i++) o[i] = lp.Run(o[i]);
            return o;
        }

        /// How long each note of the mating song lasts (the picker's "Three-note song" used 0.28 s; this one is drawn out).
        public const float SongNote = 0.4f, SongTail = 0.3f;

        /// "Three-note song", longer: a sweet whistle that slides up, higher, then settles back, with a vibrato that grows as it goes.
        public static float[] MateSong(float p)
        {
            float total = SongNote * 3f + SongTail, n = SongNote;
            var o = new float[Mathf.CeilToInt(total * Rate)];
            double phase = 0;
            float f = 660f * p, dt = 1f / Rate;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i * dt;
                // Each note glides into the next.
                float target = (t < n ? 660f : t < 2f * n ? 880f : 740f) * p;
                f += (target - f) * (1f - Mathf.Exp(-dt / (t < 2f * n ? 0.03f : 0.04f)));
                float vibrato = Mathf.Sin(t * 6f * Mathf.PI * 2f) * 14f * p * Mathf.Clamp01(t / total);
                phase += 2.0 * System.Math.PI * (f + vibrato) / Rate;
                float env = Lin(t, (0f, 0f), (0.04f, 0.55f), (n - 0.02f, 0.5f), (n + 0.01f, 0.35f), (n + 0.05f, 0.55f),
                    (2f * n - 0.02f, 0.5f), (2f * n + 0.01f, 0.35f), (2f * n + 0.05f, 0.55f), (total - 0.25f, 0.45f), (total, 0f));
                o[i] = (float)System.Math.Sin(phase) * env;
            }
            return o;
        }

        /// The hurt squeak: a sine that jumps up then drops, with a fast wobble, then a muffling filter.
        /// a, b and c are the start, top and end pitches, d the length, vr and vd the wobble's speed and depth, lp the filter.
        public static float[] Squeak(float p, float a, float b, float c, float d, float vr, float vd, float lp)
        {
            var o = new float[Mathf.CeilToInt((d + 0.02f) * Rate)];
            var f = new Biquad();
            f.Lowpass(lp, 0.5f);
            double phase = 0;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                float hz = Exp(t, (0f, a * p), (d * 0.25f, b * p), (d, c * p)) + Mathf.Sin(t * vr * Mathf.PI * 2f) * vd * p;
                phase += 2.0 * System.Math.PI * hz / Rate;
                o[i] = f.Run((float)System.Math.Sin(phase) * Lin(t, (0f, 0f), (d * 0.12f, 0.75f), (d * 0.6f, 0.5f), (d, 0f)));
            }
            return o;
        }

        /// "Softer, quicker": a short, rounded little "ip" for normal-sized cells.
        public static float[] SoftSqueak(float p) => Squeak(p, 850f, 1300f, 700f, 0.15f, 30f, 30f, 1700f);

        /// "Squeak, grunt": lower and muffled, a squashed "uhk!" for big cells.
        public static float[] GruntSqueak(float p) => Squeak(p, 380f, 600f, 300f, 0.2f, 18f, 25f, 1200f);

        /// "Round pop": one low, full pop that snaps upward in pitch. Nothing after it.
        public static float[] Pop(float p)
        {
            var o = new float[Mathf.CeilToInt(0.055f * Rate)];
            double phase = 0;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2.0 * System.Math.PI * Exp(t, (0f, 300f * p), (0.025f, 1400f * p)) / Rate;
                o[i] = (float)System.Math.Sin(phase) * Lin(t, (0f, 0f), (0.002f, 1f), (0.05f, 0f));
            }
            return o;
        }

        /// Depth (0 shallow ... 1 deep): darker and more echo, like it's farther down in the water. Adds an echo tail.
        public static float[] Depth(float[] dry, float depth)
        {
            int tail = Mathf.RoundToInt(1.2f * Rate);
            var o = new float[dry.Length + tail];
            var lp = new Biquad();
            lp.Lowpass(9000f * Mathf.Pow(2f, -depth * 3.2f), 0.5f);
            var dark = new Biquad();
            dark.Lowpass(1800f, 0.7f);
            var verb = new Echo();
            float dryGain = 1f - depth * 0.35f, wetGain = 0.12f + depth * 0.55f;
            for (int i = 0; i < o.Length; i++)
            {
                float x = lp.Run(i < dry.Length ? dry[i] : 0f);
                o[i] = x * dryGain + dark.Run(verb.Run(x)) * wetGain;
            }
            // Same loudness for every version; the AudioSource sets the real volume.
            float peak = 1e-6f;
            foreach (var v in o) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < o.Length; i++) o[i] *= 0.85f / peak;
            return o;
        }

        // ---------------- Plumbing ----------------

        /// Sounds to make: added one by one, then all worked out side by side on the computer's cores, which is many times quicker.
        internal class Batch
        {
            readonly List<(List<AudioClip> into, string name, System.Func<float[]> make)> all = new List<(List<AudioClip>, string, System.Func<float[]>)>();
            public void Add(List<AudioClip> into, string name, System.Func<float[]> make) => all.Add((into, name, make));

            public void Make()
            {
                var made = new float[all.Count][];
                System.Threading.Tasks.Parallel.For(0, all.Count, i => made[i] = all[i].make());
                for (int i = 0; i < made.Length; i++) all[i].into.Add(Clip(all[i].name, made[i]));
                all.Clear();
            }
        }

        static int noises;
        /// Noise that is different every time. (Unity's own dice can't be thrown on other cores.)
        internal static System.Random NewNoise() => new System.Random(unchecked(System.Threading.Interlocked.Increment(ref noises) * 7919 + System.Environment.TickCount));

        internal static AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// A recorded clip's samples, mono, resampled to the game's rate. Null if they can't be read.
        public static float[] Samples(AudioClip c)
        {
            if (c == null) return null;
            if (c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData();
            var raw = new float[c.samples * c.channels];
            if (raw.Length == 0 || !c.GetData(raw, 0)) return null;
            int n = Mathf.RoundToInt(c.samples * (float)Rate / c.frequency);
            var o = new float[n];
            for (int i = 0; i < n; i++)
            {
                float src = i * (float)c.frequency / Rate;
                int a = Mathf.Min((int)src, c.samples - 1), b = Mathf.Min(a + 1, c.samples - 1);
                float k = src - a;
                o[i] = Mathf.Lerp(raw[a * c.channels], raw[b * c.channels], k);
            }
            return o;
        }

        /// Linear steps between (time, value) points.
        internal static float Lin(float t, params (float at, float v)[] pts)
        {
            if (t <= pts[0].at) return pts[0].v;
            for (int i = 1; i < pts.Length; i++)
                if (t <= pts[i].at) return Mathf.Lerp(pts[i - 1].v, pts[i].v, (t - pts[i - 1].at) / (pts[i].at - pts[i - 1].at));
            return pts[pts.Length - 1].v;
        }

        // (The same for a few points, without making a list each time: these are asked for every single sample.)
        internal static float Lin(float t, (float at, float v) a, (float at, float v) b) => t <= a.at ? a.v : t <= b.at ? Mathf.Lerp(a.v, b.v, (t - a.at) / (b.at - a.at)) : b.v;
        internal static float Lin(float t, (float at, float v) a, (float at, float v) b, (float at, float v) c) => t <= b.at ? Lin(t, a, b) : Lin(t, b, c);
        internal static float Lin(float t, (float at, float v) a, (float at, float v) b, (float at, float v) c, (float at, float v) d) => t <= b.at ? Lin(t, a, b) : Lin(t, b, c, d);
        internal static float Exp(float t, (float at, float v) a, (float at, float v) b) => t <= a.at ? a.v : t <= b.at ? a.v * Mathf.Pow(b.v / a.v, (t - a.at) / (b.at - a.at)) : b.v;
        internal static float Exp(float t, (float at, float v) a, (float at, float v) b, (float at, float v) c) => t <= b.at ? Exp(t, a, b) : Exp(t, b, c);
        internal static float Exp(float t, (float at, float v) a, (float at, float v) b, (float at, float v) c, (float at, float v) d) => t <= b.at ? Exp(t, a, b) : Exp(t, b, c, d);

        /// Exponential slides between (time, value) points, like a pitch glide.
        internal static float Exp(float t, params (float at, float v)[] pts)
        {
            if (t <= pts[0].at) return pts[0].v;
            for (int i = 1; i < pts.Length; i++)
                if (t <= pts[i].at)
                {
                    float k = (t - pts[i - 1].at) / (pts[i].at - pts[i - 1].at);
                    return pts[i - 1].v * Mathf.Pow(pts[i].v / pts[i - 1].v, k);
                }
            return pts[pts.Length - 1].v;
        }

        /// A standard two-pole filter (the same kind the browser uses).
        public class Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;

            void Set(float f, float q, bool band)
            {
                float w = 2f * Mathf.PI * Mathf.Clamp(f, 10f, Rate * 0.45f) / Rate, cos = Mathf.Cos(w), alpha = Mathf.Sin(w) / (2f * q);
                float a0 = 1f + alpha;
                if (band) { b0 = alpha / a0; b1 = 0f; b2 = -alpha / a0; }
                else { b0 = (1f - cos) * 0.5f / a0; b1 = (1f - cos) / a0; b2 = b0; }
                a1 = -2f * cos / a0;
                a2 = (1f - alpha) / a0;
            }

            public void Bandpass(float f, float q) => Set(f, q, true);
            public void Lowpass(float f, float q) => Set(f, q, false);

            public float Run(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        /// A small water echo: four feedback delays blended, then two smearing passes.
        public class Echo
        {
            readonly float[][] comb = { new float[1557], new float[1617], new float[1491], new float[1422] };
            readonly float[][] pass = { new float[556], new float[225] };
            readonly int[] ci = new int[4], pi = new int[2];

            public float Run(float x)
            {
                float sum = 0f;
                for (int k = 0; k < 4; k++)
                {
                    var b = comb[k];
                    float y = b[ci[k]];
                    b[ci[k]] = x + y * 0.84f;
                    ci[k] = (ci[k] + 1) % b.Length;
                    sum += y;
                }
                sum *= 0.25f;
                for (int k = 0; k < 2; k++)
                {
                    var b = pass[k];
                    float y = b[pi[k]];
                    b[pi[k]] = sum + y * 0.5f;
                    pi[k] = (pi[k] + 1) % b.Length;
                    sum = y - sum * 0.5f;
                }
                return sum;
            }
        }
    }
}

using System.Collections.Generic;
using Spork.CreatureStage;
using Spork.Menu;
using UnityEngine;

namespace Spork.WarStage
{
    /// Each sound of the war stage. They are called like their files in Resources/Sounds/War.
    public enum Noise
    {
        Pistol, Fast, Shotgun, Sniper, Biggun, Reload, Empty, Hitwood, Hitdirt, Jar, Shield, Punch, Enemyhit, Faint, Alarm, Youhit,
        Throw, Stick, Gate, Flag, Won, Cheer, Rocks, Fizz, Boom, Cough, Idea, Part, Sail, Air, Gulls, Volcano
    }

    /// The war stage's sounds, as picked on the sound picker page (War tab), cut and levelled the same way. All of them are quiet.
    /// What happens far from the camera is softer, comes from its side, and is not heard at all from too far away; they never pile
    /// up. The air, the sail and the volcano go on and on; the gulls cry now and then by the sea. The campfires and the water at the
    /// beach are the ones picked for the tribe stage. (Steps and jumps: see CreatureSounds.)
    public class WarSounds : MonoBehaviour
    {
        /// How loud each is from close by, before the effects volume; and from how far off it can't be heard.
        static readonly Dictionary<Noise, (float volume, float far)> how = new Dictionary<Noise, (float, float)>
        {
            [Noise.Pistol] = (0.4f, 90f), [Noise.Fast] = (0.3f, 90f), [Noise.Shotgun] = (0.45f, 100f), [Noise.Sniper] = (0.45f, 120f), [Noise.Biggun] = (0.5f, 130f),
            [Noise.Reload] = (0.4f, 12f), [Noise.Empty] = (0.35f, 12f), [Noise.Hitwood] = (0.32f, 45f), [Noise.Hitdirt] = (0.3f, 40f), [Noise.Jar] = (0.4f, 50f),
            [Noise.Shield] = (0.4f, 50f), [Noise.Punch] = (0.45f, 20f), [Noise.Enemyhit] = (0.35f, 55f), [Noise.Faint] = (0.35f, 55f), [Noise.Alarm] = (0.4f, 60f), [Noise.Youhit] = (0.4f, 20f),
            [Noise.Throw] = (0.32f, 35f), [Noise.Stick] = (0.35f, 30f), [Noise.Gate] = (0.5f, 80f), [Noise.Flag] = (0.45f, 40f), [Noise.Won] = (0.4f, 40f), [Noise.Cheer] = (0.4f, 70f),
            [Noise.Rocks] = (0.4f, 40f), [Noise.Fizz] = (0.35f, 40f), [Noise.Boom] = (0.5f, 90f), [Noise.Cough] = (0.4f, 40f), [Noise.Idea] = (0.4f, 40f), [Noise.Part] = (0.35f, 40f),
            [Noise.Sail] = (0.5f, 0f), [Noise.Air] = (0.25f, 0f), [Noise.Gulls] = (0.25f, 70f), [Noise.Volcano] = (0.5f, 170f)
        };
        public static float VolumeOf(Noise n) => how[n].volume;
        public static float FarOf(Noise n) => how[n].far;
        public const string Folder = "Sounds/War/", FireName = "Sounds/CampfireCrackle", WaterName = "Sounds/LappingWater";
        public const float FireVolume = 0.32f, FireFar = 18f, WaterVolume = 0.22f, WaterFar = 16f;
        /// Up to this near they are at full loudness; never more than so many at once; the least time between two of the same.
        public const float FullWithin = 6f, SameGap = 0.06f;
        public const int MostAtOnce = 12;
        /// The gulls cry about this often; the sea is looked for this far round you.
        public const float GullsLeast = 9f, GullsMost = 22f, SeaNear = 34f;
        /// One fizz runs into the next.
        const float FizzEvery = 1.35f;

        /// One that plays: where it comes from (none: it is heard from everywhere), how loud it is from close by, and until when.
        public class Voice { public AudioSource source; public Vector3? at; public float volume, far, until; public Noise? noise; }
        public readonly List<Voice> voices = new List<Voice>();
        public bool Plays(Voice v) => v.until > clock;

        /// One that goes on and on: how loud it should be now (it gets there slowly).
        public class Loop { public AudioSource source; public float want, now; public bool on; }
        public Loop air, sail, volcano, fire;
        Loop[] loops;

        public readonly Dictionary<Noise, AudioClip> clips = new Dictionary<Noise, AudioClip>();
        public readonly AudioClip[] water = new AudioClip[2];
        /// How many times each has played (for checks).
        public readonly Dictionary<Noise, int> played = new Dictionary<Noise, int>();
        public int waters;
        public int Played(Noise n) => played.TryGetValue(n, out int k) ? k : 0;

        WarStageGame game;
        readonly Dictionary<Noise, float> last = new Dictionary<Noise, float>();
        float clock, nextGulls = 4f, nextWater, nextFizz, lookIn;
        Vector3? sea;

        public void Init(WarStageGame g)
        {
            game = g;
            foreach (Noise n in System.Enum.GetValues(typeof(Noise))) clips[n] = Resources.Load<AudioClip>(Folder + n);
            for (int i = 0; i < water.Length; i++) water[i] = Resources.Load<AudioClip>(WaterName + (i + 1));
            Loop Of(AudioClip c) { var s = Source(); s.clip = c; s.loop = true; s.volume = 0f; return new Loop { source = s }; }
            loops = new[] { air = Of(clips[Noise.Air]), sail = Of(clips[Noise.Sail]), volcano = Of(clips[Noise.Volcano]), fire = Of(Resources.Load<AudioClip>(FireName)) };
        }

        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        /// How well something there can be heard from where the camera is (0 to 1).
        public float Hear(Vector3? at, float far) => at.HasValue ? Mathf.Pow(Mathf.InverseLerp(far, FullWithin, Vector3.Distance(game.cam.transform.position, at.Value)), 1.6f) : 1f;

        /// From the left or from the right (never only on one side).
        float Side(Vector3? at)
        {
            if (!at.HasValue) return 0f;
            var to = at.Value - game.cam.transform.position;
            return 0.6f * Vector3.Dot(to.normalized, game.cam.transform.right) * Mathf.Clamp01(to.magnitude / 3f);
        }

        /// Something happens there (nowhere: right here, or in the story).
        public void Play(Noise n, Vector3? at = null, float loud = 1f)
        {
            var (volume, far) = how[n];
            if (last.TryGetValue(n, out float was) && clock - was < SameGap) return;
            // (What you hear again and again is a little different every time.)
            float pitch = n is Noise.Won or Noise.Idea or Noise.Cheer or Noise.Gulls or Noise.Flag ? 1f : Random.Range(0.95f, 1.06f);
            if (!Voiced(clips[n], n, volume * loud, at, far, pitch)) return;
            last[n] = clock;
            played[n] = Played(n) + 1;
        }

        public static Noise Of(GunType t) => t switch { GunType.Sniper => Noise.Sniper, GunType.Shotgun => Noise.Shotgun, GunType.Fast => Noise.Fast, _ => Noise.Pistol };

        /// The powder burns just now.
        public void Fizzing(float loud = 1f)
        {
            if (clock < nextFizz) return;
            nextFizz = clock + FizzEvery;
            Play(Noise.Fizz, null, loud);
        }

        bool Voiced(AudioClip clip, Noise? n, float volume, Vector3? at, float far, float pitch)
        {
            if (clip == null || Hear(at, far) <= 0.01f) return false;
            var v = voices.Find(o => o.until <= clock);
            if (v == null)
            {
                if (voices.Count < MostAtOnce) voices.Add(v = new Voice { source = Source() });
                else
                {
                    // (Too many: this one takes the place of the softest, if that is softer.)
                    foreach (var o in voices) if (v == null || Loud(o) < Loud(v)) v = o;
                    if (Loud(v) >= volume * Hear(at, far)) return false;
                }
            }
            (v.noise, v.at, v.volume, v.far, v.until) = (n, at, volume, far, clock + clip.length / pitch);
            v.source.Stop();
            v.source.clip = clip;
            v.source.pitch = pitch;
            Set(v);
            v.source.Play();
            return true;
        }

        float Loud(Voice v) => v.volume * Hear(v.at, v.far);
        void Set(Voice v)
        {
            v.source.volume = Loud(v) * GameSettings.Effects;
            v.source.panStereo = Side(v.at);
        }

        /// Whatever plays stops (the story is skipped).
        public void Hush()
        {
            foreach (var v in voices) { v.source.Stop(); v.until = 0f; }
            nextFizz = 0f;
        }

        /// The sails of those who come to your village.
        float Rafts(bool outside)
        {
            if (!outside || game.camps?.landing == null || game.camps.landing.stage != Landing.Stage.Sailing) return 0f;
            float most = 0f;
            foreach (var r in game.camps.landing.Rafts) most = Mathf.Max(most, Hear(r.position, 70f));
            return VolumeOf(Noise.Sail) * most;
        }

        public void Step(float dt)
        {
            clock += dt;
            foreach (var v in voices) if (Plays(v)) Set(v);
            bool outside = game.Walking && !game.Making, story = game.story != null;
            bool sails = game.Sailing || story && game.story.OnSea;
            air.want = outside || story ? VolumeOf(Noise.Air) : 0f;
            sail.want = sails ? VolumeOf(Noise.Sail) * (game.Sailing ? 1f - game.boat.Dark : 1f) : Rafts(outside);
            volcano.want = outside && Island.Land.volcano > 0f ? VolumeOf(Noise.Volcano) * Hear(new Vector3(Island.VolcanoSpot.x, Island.LavaY, Island.VolcanoSpot.y), FarOf(Noise.Volcano)) : 0f;
            fire.want = outside && !game.Sailing ? FireVolume * Fire() : 0f;
            foreach (var l in loops)
            {
                l.now = Mathf.MoveTowards(l.now, l.want, dt * 0.5f);
                l.source.volume = l.now * GameSettings.Effects;
                if (l.now > 0f == l.on) continue;
                l.on = !l.on;
                if (l.on) l.source.Play(); else l.source.Stop();
            }
            if (outside && !game.Sailing) Shore(dt);
        }

        /// How well the nearest fire can be heard.
        float Fire()
        {
            float best = game.Overseas ? 0f : Hear(game.fireAt, FireFar);
            if (game.camps == null) return best;
            foreach (var c in game.camps.all) best = Mathf.Max(best, Hear(c.at, FireFar));
            if (game.camps.town != null) best = Mathf.Max(best, Hear(game.camps.town.at, FireFar));
            return best;
        }

        /// By the sea: the water on the beach, and a gull now and then.
        void Shore(float dt)
        {
            lookIn -= dt;
            if (lookIn <= 0f) { lookIn = 0.5f; sea = Sea(game.cam.transform.position); }
            nextGulls -= dt;
            if (sea == null) return;
            if (clock >= nextWater && Hear(sea, WaterFar) > 0.01f)
            {
                var clip = water[waters % water.Length];
                if (Voiced(clip, null, WaterVolume, sea, WaterFar, 1f)) { waters++; nextWater = clock + clip.length - 0.3f; }
            }
            if (nextGulls > 0f || game.gulls == null) return;
            nextGulls = Random.Range(GullsLeast, GullsMost);
            var cam = game.cam.transform.position;
            Gulls.Bird near = null;
            foreach (var b in game.gulls.birds) if (near == null || (b.root.position - cam).sqrMagnitude < (near.root.position - cam).sqrMagnitude) near = b;
            Play(Noise.Gulls, near.root.position);
        }

        /// The nearest bit of sea (none: it is too far away).
        static Vector3? Sea(Vector3 from)
        {
            foreach (float far in new[] { 0f, 3f, 6f, 10f, 15f, 21f, 27f, SeaNear })
                for (int i = 0; i < 16; i++)
                {
                    var p = from + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * far;
                    if (Island.Height(p.x, p.z) < Island.SeaY - 0.15f) return new Vector3(p.x, Island.SeaY, p.z);
                }
            return null;
        }
    }
}

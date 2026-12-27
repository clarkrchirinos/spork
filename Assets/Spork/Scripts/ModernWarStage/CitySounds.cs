using Spork.Menu;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The few sounds of building in a city, all quiet: poles and planks, wooden pegs, and straw for the roof. (The ones the
    /// tribe stage has.) And those of the war stage, for the vehicles.
    public class CitySounds : MonoBehaviour
    {
        const float Loud = 0.26f, Silent = 260f, Near = 45f;
        AudioClip[] poles, pegs, straw;
        AudioSource[] voices;
        int turn;
        float clock, next;
        Camera cam;
        /// How many were played (for the checks).
        public int played;

        public void Init(Camera c)
        {
            cam = c;
            AudioClip[] Takes(string name) => new[] { Resources.Load<AudioClip>("Sounds/" + name + 1), Resources.Load<AudioClip>("Sounds/" + name + 2) };
            (poles, pegs, straw) = (Takes("PolesAndPlanks"), Takes("WoodenPeg"), Takes("StrawRoof"));
            voices = new AudioSource[8];
            for (int i = 0; i < voices.Length; i++)
            {
                voices[i] = gameObject.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                voices[i].spatialBlend = 0f;
            }
        }

        public void Step(float dt) => clock += dt;

        void Play(AudioClip[] of, Vector3 at, float loud, float pause)
        {
            var clip = of[Random.Range(0, of.Length)];
            float hear = Mathf.InverseLerp(Silent, Near, (cam.transform.position - at).magnitude);
            if (clip == null || hear <= 0f || clock < next) return;
            next = clock + pause;
            var v = voices[turn++ % voices.Length];
            v.clip = clip;
            v.volume = Loud * loud * hear * GameSettings.Effects;
            v.pitch = Random.Range(0.95f, 1.05f);
            if (Application.isPlaying) v.Play();
            played++;
        }

        readonly System.Collections.Generic.Dictionary<string, (AudioClip clip, float next)> war = new System.Collections.Generic.Dictionary<string, (AudioClip, float)>();

        /// One of the war stage. pause: the same one is not heard again before that.
        /// better: a sound made for this stage, played instead as soon as the user has picked one (Sounds/Modern).
        public void War(string name, Vector3 at, float loud, float pause, string better = null)
        {
            if (better != null && New(better, at, loud, pause)) return;
            if (name == null) return;
            if (!war.TryGetValue(name, out var w)) w.clip = Resources.Load<AudioClip>(name == "Horn" ? "Sounds/GiantHorn" : "Sounds/War/" + name);
            float hear = Mathf.InverseLerp(Silent, Near, (cam.transform.position - at).magnitude);
            if (w.clip != null && hear > 0f && clock >= w.next)
            {
                w.next = clock + pause;
                var v = voices[turn++ % voices.Length];
                v.clip = w.clip;
                v.volume = loud * 0.6f * hear * GameSettings.Effects;
                v.pitch = Random.Range(0.93f, 1.07f);
                if (Application.isPlaying) v.Play();
                played++;
            }
            war[name] = w;
        }

        readonly System.Collections.Generic.Dictionary<string, (AudioClip clip, float next)> made = new System.Collections.Generic.Dictionary<string, (AudioClip, float)>();

        /// One made for this stage. false: there is none (yet).
        bool New(string name, Vector3 at, float loud, float pause)
        {
            if (!made.TryGetValue(name, out var w)) made[name] = w = (CityAir.find(name), 0f);
            if (w.clip == null) return false;
            float hear = Mathf.InverseLerp(Silent, Near, (cam.transform.position - at).magnitude);
            if (hear <= 0f || clock < w.next) return true;
            made[name] = (w.clip, clock + pause);
            var v = voices[turn++ % voices.Length];
            v.clip = w.clip;
            v.volume = loud * 0.6f * hear * GameSettings.Effects;
            v.pitch = Random.Range(0.95f, 1.05f);
            if (Application.isPlaying) v.Play();
            played++;
            return true;
        }

        public void Begin(Vector3 at) => Play(poles, at, 1f, 0.2f);
        public void Part(Vector3 at) => Play(pegs, at, 0.6f, 0.9f);
        public void Done(Vector3 at) => Play(straw, at, 0.9f, 0.2f);
    }
}

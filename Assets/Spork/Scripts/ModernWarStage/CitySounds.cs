using Spork.Menu;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The few sounds of building in a city, all quiet: poles and planks, wooden pegs, and straw for the roof. (The ones the
    /// tribe stage has; the others of this stage come later.)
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
            voices = new AudioSource[3];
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

        public void Begin(Vector3 at) => Play(poles, at, 1f, 0.2f);
        public void Part(Vector3 at) => Play(pegs, at, 0.6f, 0.9f);
        public void Done(Vector3 at) => Play(straw, at, 0.9f, 0.2f);
    }
}

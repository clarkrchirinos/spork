using Spork.Menu;
using UnityEngine;

namespace Spork.TribeStage
{
    /// The tribe stage's big moments, as picked on the sound picker page: the "Giant horn" when raiders set off for your village,
    /// and the "Dark turn" when a tribe springs its trap at the feast.
    public class TribeSounds : MonoBehaviour
    {
        public const string HornName = "Sounds/GiantHorn", BetrayName = "Sounds/DarkTurn";
        /// Loud enough to notice, never enough to hurt.
        public const float HornVolume = 0.45f, BetrayVolume = 0.45f;

        public AudioSource flat;
        public AudioClip horn, betray;
        /// How many times each has played (for checks).
        public int horns, betrayals;

        public void Build()
        {
            flat = gameObject.AddComponent<AudioSource>();
            flat.playOnAwake = false;
            flat.spatialBlend = 0f;
            horn = Resources.Load<AudioClip>(HornName);
            betray = Resources.Load<AudioClip>(BetrayName);
        }

        public void Raid() => Play(horn, HornVolume, ref horns);
        public void Betray() => Play(betray, BetrayVolume, ref betrayals);

        void Play(AudioClip clip, float volume, ref int count)
        {
            if (clip == null) return;
            flat.PlayOneShot(clip, volume * GameSettings.Effects);
            count++;
        }
    }
}

using UnityEngine;

namespace Spork.Menu
{
    /// The creature creator's music ("Curious"): it fades in while the creator is open (making a new cell, or
    /// changing yours) and fades out when you go back to swimming. It follows the music volume.
    public class CreatorMusic : MonoBehaviour
    {
        /// How long the fade in or out takes (seconds), and the tune's own loudness before the music volume.
        public const float FadeTime = 1f, Base = 0.5f;

        public AudioClip clip;
        public AudioSource source;
        /// How far it is faded in (0 to 1).
        public float level;
        /// Whether it should be playing: the game sets this from whether the creator is open.
        public bool wanted;
        /// Asked every frame: is the creator open? (When set, it decides wanted.)
        public System.Func<bool> isOpen;

        public void Build() => Build("Tune " + MenuSounds.CreatorTuneName, MenuSounds.Tune(MenuSounds.CreatorNotes()), Base);

        /// The tune's own loudness before the music volume.
        public float baseVolume = Base;

        /// Builds it with any tune (the fish stage uses this for its sea music).
        public void Build(string name, float[] samples, float loudness)
        {
            baseVolume = loudness;
            clip = Gameplay.CellSounds.Clip(name, samples);
            source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
        }

        void Update() => Step(Time.unscaledDeltaTime);

        /// One frame, dt seconds long: fades toward playing or silent, and starts or stops the loop at the ends.
        public void Step(float dt)
        {
            if (source == null) return;
            if (isOpen != null) wanted = isOpen();
            level = Mathf.MoveTowards(level, wanted ? 1f : 0f, dt / FadeTime);
            source.volume = baseVolume * level * GameSettings.Music;
            if (!Application.isPlaying) return;
            // Start from the top each time the creator opens; stop once it has faded right out.
            if (level > 0f && !source.isPlaying) source.Play();
            else if (level <= 0f && source.isPlaying) source.Stop();
        }
    }
}

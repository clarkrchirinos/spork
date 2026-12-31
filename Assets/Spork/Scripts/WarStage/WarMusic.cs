using System.Linq;
using Spork.Menu;
using UnityEngine;

namespace Spork.WarStage
{
    /// The war stage's music, both picked by the user: one tune while you walk about, another as soon as somebody near you fights.
    /// They fade into each other. The walking tune goes on where it was, the fighting tune always begins at its beginning. The stories
    /// have no music from here (the end has a song of its own).
    public class WarMusic : MonoBehaviour
    {
        public const string Folder = "Sounds/War/Music/";
        /// How loud they are before the music volume (they are quieter than what you need to hear: shots, shouts and steps).
        public const float WalkVolume = 0.32f, FightVolume = 0.36f;
        /// It counts as your fight up to so far away, and it takes so long after the last of them has given up.
        public const float Near = 80f, Linger = 5f;
        /// How soft the tune is at the workbench, and while a tune of its own says that a camp is yours.
        const float AtBench = 0.6f, BehindTune = 0.25f;
        /// How long the tunes take to come and to go (seconds).
        const float FightIn = 0.8f, FightOut = 3f, WalkIn = 4f, WalkOut = 1f;

        public class Tune { public AudioSource source; public float volume, want, now; public bool on, again; }
        public Tune walk, fight;
        /// Somebody fights near you, or did just now.
        public bool Fighting => calmIn > 0f;
        WarStageGame game;
        float calmIn;

        public void Init(WarStageGame g)
        {
            game = g;
            walk = Make("Walk", WalkVolume, false);
            fight = Make("Fight", FightVolume, true);
        }

        Tune Make(string name, float volume, bool again)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = Resources.Load<AudioClip>(Folder + name);
            // (Now, and not when a fight begins: that would be a hitch.)
            if (s.clip != null) s.clip.LoadAudioData();
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return new Tune { source = s, volume = volume, again = again };
        }

        /// Does somebody who is against you fight, not far from you?
        bool Danger()
        {
            var you = game.player.transform.position;
            return game.camps.Hittable.Any(s => s.Fighting && (s.at - you).sqrMagnitude < Near * Near);
        }

        public void Step(float dt)
        {
            bool outside = game.Walking && game.story == null, about = outside && !game.Making && !game.Sailing && game.fallen <= 0f && game.view == null;
            calmIn = about && game.camps != null && Danger() ? Linger : outside && game.fallen <= 0f && game.view == null ? Mathf.Max(0f, calmIn - dt) : 0f;
            walk.want = !outside || game.fallen > 0f || Fighting ? 0f : game.Making ? AtBench : game.view != null ? BehindTune : 1f;
            fight.want = Fighting ? 1f : 0f;
            Go(walk, dt, WalkIn, WalkOut);
            Go(fight, dt, FightIn, FightOut);
        }

        static void Go(Tune t, float dt, float comes, float goes)
        {
            t.now = Mathf.MoveTowards(t.now, t.want, dt / (t.want > t.now ? comes : goes));
            t.source.volume = t.now * t.volume * GameSettings.Music;
            if (t.now > 0f == t.on) return;
            t.on = !t.on;
            if (!t.on) { if (t.again) t.source.Stop(); else t.source.Pause(); }
            else if (t.again || t.source.time <= 0f) t.source.Play();
            else { t.source.UnPause(); if (!t.source.isPlaying) t.source.Play(); }
        }
    }
}

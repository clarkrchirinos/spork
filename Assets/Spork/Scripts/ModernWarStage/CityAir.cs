using System.Collections.Generic;
using Spork.Menu;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What goes on and on in the modern war stage, all of it quiet: engines on land, at sea and in the air, the water at the harbor, the people
    /// in the city; and the music for peace, for a fight and for the ending. Every sound has its place in Sounds/Modern, and as long as the user
    /// has not picked one there is no file, and it is silent.
    public class CityAir : MonoBehaviour
    {
        public const string Folder = "Sounds/Modern/";
        public static readonly string[] Loops = { "Engine", "Boat", "Plane", "Harbor", "Crowd" };
        public static readonly string[] Tunes = { "Music/Peace", "Music/Battle", "Music/Stars" };
        public static readonly string[] Single = { "Thrower", "Rattler", "Toot", "Bell", "FlagUp", "Splash", "Sinking", "Kettle", "Liftoff" };
        /// Where the sounds come from (the checks put others there).
        public static System.Func<string, AudioClip> find = name => Resources.Load<AudioClip>(Folder + name);

        /// How loud each may get, before the settings.
        static readonly float[] Loud = { 0.13f, 0.14f, 0.11f, 0.12f, 0.24f };
        const float PeaceLoud = 0.24f, BattleLoud = 0.28f, StarsLoud = 0.45f;
        /// Nothing is heard from further than Silent, and all of it from nearer than Near. It counts as a fight up to so long after the last hit.
        const float Silent = 150f, Near = 28f, Linger = 6f;
        /// The people of the city you look at are heard from further: from every height you would look at a city from.
        const float CrowdSilent = 200f, CrowdNear = 70f;

        public class Voice { public string name; public AudioSource source; public float loud, want, now; public bool music, on; }
        public readonly List<Voice> all = new List<Voice>();
        public bool Fight => fighting > 0f;
        public bool Has(string name) => all.Exists(v => v.name == name);
        public Voice Of(string name) => all.Find(v => v.name == name);
        ModernWarGame game;
        float fighting;

        public void Init(ModernWarGame g)
        {
            game = g;
            for (int i = 0; i < Loops.Length; i++) Make(Loops[i], Loud[i], false);
            for (int i = 0; i < Tunes.Length; i++) Make(Tunes[i], i == 0 ? PeaceLoud : i == 1 ? BattleLoud : StarsLoud, true);
        }

        void Make(string name, float loud, bool music)
        {
            var clip = find(name);
            if (clip == null) return;
            clip.LoadAudioData();
            var s = gameObject.AddComponent<AudioSource>();
            (s.clip, s.loop, s.playOnAwake, s.spatialBlend, s.volume) = (clip, name != "Music/Stars", false, 0f, 0f);
            all.Add(new Voice { name = name, source = s, loud = loud, music = music });
        }

        float Hear(Vector3 at, float silent = Silent, float near = Near) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(silent, near, (game.cam.transform.position - at).magnitude));

        /// The nearest engine of each kind counts, and every other one a little.
        void Engines()
        {
            float land = 0f, sea = 0f, air = 0f, most = 0f, pace = 0f;
            void Count(List<Vehicle> of)
            {
                foreach (var v in of)
                {
                    if (!v.Alive || v.aboard != null || (v.Air ? v.down : v.pace < 0.5f)) continue;
                    float h = Hear(v.at);
                    if (h <= 0f) continue;
                    if (v.Air) air = Mathf.Max(air, h) + 0.06f * h;
                    else if (v.Boat) sea = Mathf.Max(sea, h) + 0.06f * h;
                    else { land = Mathf.Max(land, h) + 0.06f * h; if (h > most) (most, pace) = (h, v.pace); }
                }
            }
            Count(game.fleet.yours);
            Count(game.fleet.others);
            Want("Engine", land);
            Want("Boat", sea);
            Want("Plane", air);
            var engine = Of("Engine");
            // (Faster sounds a little higher.)
            if (engine != null && most > 0f) engine.source.pitch = Mathf.MoveTowards(engine.source.pitch, Mathf.Lerp(0.88f, 1.12f, Mathf.InverseLerp(2f, 11f, pace)), 0.01f);
        }

        void Want(string name, float much) { var v = Of(name); if (v != null) v.want = Mathf.Min(1.2f, much); }

        /// Something of yours was hit just now, or somebody has come to take it.
        bool Danger()
        {
            foreach (var v in game.fleet.yours) if (v.sinceHit < 1f || v.target != null && v.order == Vehicle.Order.Attack && v.target.sinceHit < 1f) return true;
            foreach (var f in game.fleet.forts) if (f.side == 0 && f.Stands && f.sinceHit < 1f) return true;
            return false;
        }

        public void Step(float dt)
        {
            if (all.Count == 0) return;
            bool story = game.Telling || game.Flying, outside = !story && !game.Making, going = outside && !game.Paused;
            foreach (var v in all) v.want = 0f;
            if (going)
            {
                fighting = Danger() ? Linger : Mathf.Max(0f, fighting - dt);
                Engines();
                float water = 0f, night = game.day.Night;
                foreach (var c in game.cities) foreach (var b in c.buildings) if (b.kind == CityKind.Harbour && b.Done) water = Mathf.Max(water, Hear(b.at));
                Want("Harbor", water);
                Want("Crowd", Hear(game.HereAt, CrowdSilent, CrowdNear) * Mathf.Lerp(1f, 0.5f, night));
            }
            if (story) fighting = 0f;
            Want("Music/Battle", outside && Fight ? 1f : 0f);
            // The tune of peace goes on all the time, in the makers, the pause and the opening too. Only a fight and the great ship have their own.
            Want("Music/Peace", game.Flying || outside && Fight ? 0f : 1f);
            Want("Music/Stars", game.Flying ? 1f : 0f);
            foreach (var v in all) Go(v, dt);
        }

        static void Go(Voice v, float dt)
        {
            v.now = Mathf.MoveTowards(v.now, v.want, dt / (v.want > v.now ? v.music ? 2f : 0.6f : v.music ? 2.5f : 0.8f));
            v.source.volume = v.now * v.loud * (v.music ? GameSettings.Music : GameSettings.Effects);
            if (v.now > 0f == v.on) return;
            v.on = !v.on;
            if (!Application.isPlaying) return;
            // (The tune of peace goes on where it was; everything else starts anew.)
            if (!v.on) { if (v.name == "Music/Peace") v.source.Pause(); else v.source.Stop(); }
            else { v.source.UnPause(); if (!v.source.isPlaying) v.source.Play(); }
        }
    }
}

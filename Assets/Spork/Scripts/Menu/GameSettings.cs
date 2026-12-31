using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spork.Menu
{
    /// How hard the game is.
    public enum Difficulty { Easy, Regular, Hard }

    /// The player's settings: three volumes, how hard the game is, fullscreen or windowed, and the screen size.
    /// They are kept between runs in PlayerPrefs. The master volume is the listener's volume; music and
    /// effects are two groups of sounds, and every sound multiplies its own loudness by its group's level.
    public static class GameSettings
    {
        public enum Group { Music, Effects }

        const int VolumeReset = 1;
        public const float DefaultMaster = 1f, DefaultMusic = 1f, DefaultEffects = 1f;
        public const string MasterKey = "spork.volume.master", MusicKey = "spork.volume.music", EffectsKey = "spork.volume.effects",
            VolumeResetKey = "spork.volume.reset",
            DifficultyKey = "spork.difficulty",
            FullscreenKey = "spork.screen.fullscreen", WidthKey = "spork.screen.width", HeightKey = "spork.screen.height";

        static bool loaded;
        static float master, music, effects;
        static bool fullscreen;
        static Difficulty difficulty = Difficulty.Regular;
        /// Whoever plays without a screen is a check: it always plays on Regular, whatever is chosen on this computer. (The check of the settings turns this off.)
        public static bool plain = Application.isBatchMode;
        static int width, height;

        /// Called whenever a setting changes, so playing sounds can follow it.
        public static event Action Changed;

        static void Ensure()
        {
            if (!loaded) Load();
        }

        public static float Master { get { Ensure(); return master; } }
        public static float Music { get { Ensure(); return music; } }
        public static float Effects { get { Ensure(); return effects; } }
        public static bool Fullscreen { get { Ensure(); return fullscreen; } }
        /// The chosen screen size (0 x 0 until the player picks one: the game then keeps the screen as it is).
        public static Vector2Int Size { get { Ensure(); return new Vector2Int(width, height); } }

        public static Difficulty Difficulty { get { Ensure(); return difficulty; } }
        /// Everything that hits the player, or whoever is on the player's side, hurts so many times as much: half on Easy, twice on Hard.
        public static float Hurts => HurtsOn(Difficulty);
        public static float HurtsOn(Difficulty d) => d == Difficulty.Easy ? 0.5f : d == Difficulty.Hard ? 2f : 1f;

        /// How loud a group is (0 to 1).
        public static float Level(Group g) => g == Group.Music ? Music : Effects;

        public static void SetMaster(float v) { Ensure(); master = Mathf.Clamp01(v); Commit(); }
        public static void SetMusic(float v) { Ensure(); music = Mathf.Clamp01(v); Commit(); }
        public static void SetEffects(float v) { Ensure(); effects = Mathf.Clamp01(v); Commit(); }
        public static void SetDifficulty(Difficulty d) { Ensure(); difficulty = d; Commit(); }
        public static void SetFullscreen(bool on) { Ensure(); fullscreen = on; Commit(); }
        public static void SetSize(int w, int h) { Ensure(); width = Mathf.Max(0, w); height = Mathf.Max(0, h); Commit(); }

        static void Commit()
        {
            Save();
            Apply();
        }

        /// Reads the settings back from PlayerPrefs (the defaults for any that were never saved).
        public static void Load()
        {
            master = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, DefaultMaster));
            music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultMusic));
            effects = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, DefaultEffects));
            fullscreen = PlayerPrefs.GetInt(FullscreenKey, 1) == 1;
            difficulty = plain ? Difficulty.Regular : (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, (int)Difficulty.Regular), 0, 2);
            width = PlayerPrefs.GetInt(WidthKey, 0);
            height = PlayerPrefs.GetInt(HeightKey, 0);
            // Once: every volume back to full (100), whatever was saved before.
            if (PlayerPrefs.GetInt(VolumeResetKey, 0) < VolumeReset)
            {
                master = DefaultMaster;
                music = DefaultMusic;
                effects = DefaultEffects;
                PlayerPrefs.SetInt(VolumeResetKey, VolumeReset);
                PlayerPrefs.SetFloat(MasterKey, master);
                PlayerPrefs.SetFloat(MusicKey, music);
                PlayerPrefs.SetFloat(EffectsKey, effects);
                PlayerPrefs.Save();
            }
            loaded = true;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(MasterKey, master);
            PlayerPrefs.SetFloat(MusicKey, music);
            PlayerPrefs.SetFloat(EffectsKey, effects);
            if (!plain) PlayerPrefs.SetInt(DifficultyKey, (int)difficulty);
            PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(WidthKey, width);
            PlayerPrefs.SetInt(HeightKey, height);
            PlayerPrefs.Save();
        }

        /// Sets every setting back to its default, in memory only (nothing is saved). Used by the checks.
        public static void UseDefaults()
        {
            master = DefaultMaster;
            music = DefaultMusic;
            effects = DefaultEffects;
            difficulty = Difficulty.Regular;
            fullscreen = true;
            width = height = 0;
            loaded = true;
            Apply();
        }

        /// Sets how hard it is in memory only (nothing is saved). Used by the checks.
        public static void UseDifficulty(Difficulty d) { Ensure(); difficulty = d; }

        /// Sets the three volumes in memory only (nothing is saved). Used by the checks.
        public static void UseVolumes(float masterVolume, float musicVolume, float effectsVolume)
        {
            Ensure();
            master = Mathf.Clamp01(masterVolume);
            music = Mathf.Clamp01(musicVolume);
            effects = Mathf.Clamp01(effectsVolume);
            Apply();
        }

        /// Puts the settings into effect: the listener's volume, and the window (in a built game; the editor's
        /// Game view keeps its own size).
        public static void Apply()
        {
            Ensure();
            AudioListener.volume = master;
            if (Application.isPlaying && !Application.isEditor)
            {
                var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (width > 0 && height > 0) Screen.SetResolution(width, height, mode);
                else Screen.fullScreenMode = mode;
            }
            Changed?.Invoke();
        }

        static readonly Vector2Int[] Common =
        {
            new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3840, 2160),
        };

        /// The screen sizes to offer: the screen's own list (one entry per size), or a few common ones if it has none.
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var s = new Vector2Int(r.width, r.height);
                if (s.x >= 640 && !list.Contains(s)) list.Add(s);
            }
            if (list.Count == 0) list.AddRange(Common);
            var now = Size;
            if (now.x > 0 && !list.Contains(now)) list.Add(now);
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }
    }
}

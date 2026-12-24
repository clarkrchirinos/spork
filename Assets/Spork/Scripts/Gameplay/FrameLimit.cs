using UnityEngine;

namespace Spork.Gameplay
{
    /// The game draws as many pictures a second as the screen can show, and no more. Without a limit it keeps the whole
    /// computer busy for nothing, and stutters as soon as anything else wants to run.
    public static class FrameLimit
    {
        public const int Least = 60, Most = 240;

        /// For a screen that shows this many a second (0: not known).
        public static int For(double screen) => Mathf.Clamp(Mathf.RoundToInt((float)screen), Least, Most);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Set()
        {
#if UNITY_EDITOR
            // (The Game view has its own switch for waiting for the screen, so there it is a number.)
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = For(Screen.currentResolution.refreshRateRatio.value);
#else
            // In step with the screen.
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
#endif
        }
    }
}

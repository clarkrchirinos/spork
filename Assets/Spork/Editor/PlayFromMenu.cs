using UnityEditor;
using UnityEditor.SceneManagement;

namespace Spork.EditorTools
{
    /// Pressing Play in Unity always starts the game at the main menu, like the real game, whatever scene is open
    /// in the editor. Spork > Play From Main Menu turns this off (to test one scene on its own) and on again.
    [InitializeOnLoad]
    public static class PlayFromMenu
    {
        const string MenuPath = "Spork/Play From Main Menu", Pref = "spork.editor.playFromMenu";
        public const string MenuScene = "Assets/Spork/Scenes/MainMenu.unity";

        public static bool On
        {
            get => EditorPrefs.GetBool(Pref, true);
            set
            {
                EditorPrefs.SetBool(Pref, value);
                Apply();
            }
        }

        static PlayFromMenu()
        {
            // Wait until the editor has loaded its assets.
            EditorApplication.delayCall += Apply;
            EditorApplication.playModeStateChanged += UnmuteOnPlay;
        }

        /// Unity's own "Mute Audio" switch (in the Game view) silences the whole game, menu music included, and it
        /// stays on between runs. Pressing Play switches it off so the game is always heard (click it again to mute).
        static void UnmuteOnPlay(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !EditorUtility.audioMasterMute) return;
            EditorUtility.audioMasterMute = false;
            UnityEngine.Debug.Log("[Spork] Unity's Mute Audio was on, so the game had no sound. Switched it off.");
        }

        /// Sets (or clears) the scene Play starts from.
        public static void Apply()
        {
            EditorSceneManager.playModeStartScene = On ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScene) : null;
        }

        [MenuItem(MenuPath)]
        static void Toggle() => On = !On;

        [MenuItem(MenuPath, true)]
        static bool ToggleCheck()
        {
            UnityEditor.Menu.SetChecked(MenuPath, On);
            return true;
        }
    }
}

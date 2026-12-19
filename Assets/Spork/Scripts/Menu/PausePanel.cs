using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.Menu
{
    /// The pause panel in the cell stage (Esc while swimming): Resume, Settings and Main Menu.
    /// While it is open the game stands still and its sounds are paused.
    public class PausePanel : MonoBehaviour
    {
        public Canvas canvas;
        public Button resume, settingsButton, mainMenu;
        public SettingsPanel settings;
        RectTransform root;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build()
        {
            canvas = UiKit.MakeCanvas(gameObject, 40);
            root = UiKit.Rect("Pause", canvas.transform).Fill();
            root.gameObject.AddComponent<Image>().color = new Color(0f, 0.03f, 0.05f, 0.55f);
            var panel = UiKit.Box(root, "Panel", UiKit.Panel, UiKit.Round).rectTransform;
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200f, -210f), new Vector2(200f, 210f));
            UiKit.Label(panel, "Paused", 36, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -76f), new Vector2(0f, -22f));
            resume = Row(panel, "Resume", 0, true, Close);
            settingsButton = Row(panel, "Settings", 1, false, () => settings.Open());
            mainMenu = Row(panel, "Main Menu", 2, false, GoToMenu);
            settings = new GameObject("Settings panel").AddComponent<SettingsPanel>();
            settings.transform.SetParent(canvas.transform, false);
            settings.Build(canvas.transform, null);
            root.gameObject.SetActive(false);
        }

        static Button Row(RectTransform panel, string label, int row, bool main, UnityEngine.Events.UnityAction click)
        {
            var b = UiKit.Btn(panel, label, label, 26, main ? UiKit.Accent : UiKit.ButtonBg, main ? UiKit.AccentInk : UiKit.Ink, click);
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -170f - row * 88f), new Vector2(150f, -102f - row * 88f));
            return b;
        }

        public void Open()
        {
            if (root == null) return;
            root.gameObject.SetActive(true);
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        public void Close()
        {
            if (settings != null) settings.Close();
            if (root != null) root.gameObject.SetActive(false);
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        /// Esc: closes the settings if they are open, otherwise closes the pause panel.
        public void Escape()
        {
            if (settings != null && settings.IsOpen) settings.Close();
            else Close();
        }

        public void GoToMenu()
        {
            Close();
            MainMenu.Load(MainMenu.SceneName);
        }
    }
}

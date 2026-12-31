using System.Collections.Generic;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.Menu
{
    /// The pause panel in the cell and fish stages (Esc while swimming): Resume, Save, Settings and Main Menu.
    /// While it is open the game stands still and its sounds are paused.
    public class PausePanel : MonoBehaviour
    {
        public Canvas canvas;
        public Button resume, saveButton, settingsButton, mainMenu;
        /// What Save does (the stage fills this in): writes the game and returns true if it worked.
        public System.Func<bool> onSave;
        public Text savedText;
        public SettingsPanel settings;
        RectTransform root, panel;
        /// More buttons, for when there is something else to go to, and when each is there.
        public readonly List<Button> more = new List<Button>();
        readonly List<System.Func<bool>> moreWhen = new List<System.Func<bool>>();

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build()
        {
            canvas = UiKit.MakeCanvas(gameObject, 40);
            root = UiKit.Rect("Pause", canvas.transform).Fill();
            root.gameObject.AddComponent<Image>().color = new Color(0f, 0.03f, 0.05f, 0.55f);
            panel = UiKit.Box(root, "Panel", UiKit.Panel, UiKit.Round).rectTransform;
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200f, -270f), new Vector2(200f, 270f));
            UiKit.Label(panel, "Paused", 36, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -76f), new Vector2(0f, -22f));
            resume = Row(panel, "Resume", 0, true, Close);
            saveButton = Row(panel, "Save", 1, false, Save);
            settingsButton = Row(panel, "Settings", 2, false, () => settings.Open());
            mainMenu = Row(panel, "Main Menu", 3, false, GoToMenu);
            savedText = UiKit.Label(panel, "", 20, UiKit.Muted, TextAnchor.MiddleCenter, FontStyle.Italic);
            savedText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(10f, 14f), new Vector2(-10f, 54f));
            settings = new GameObject("Settings panel").AddComponent<SettingsPanel>();
            settings.transform.SetParent(canvas.transform, false);
            settings.Build(canvas.transform, null);
            root.gameObject.SetActive(false);
        }

        static Button Row(RectTransform panel, string label, int row, bool main, UnityEngine.Events.UnityAction click)
        {
            var b = UiKit.Btn(panel, label, label, 26, main ? UiKit.Accent : UiKit.ButtonBg, main ? UiKit.AccentInk : UiKit.Ink, click);
            Seat(b, row);
            return b;
        }

        static void Seat(Button b, int row) => b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -170f - row * 88f), new Vector2(150f, -102f - row * 88f));

        /// One more button under the others, shown when the panel opens and `when` says so.
        public void AddMore(string label, System.Func<bool> when, UnityEngine.Events.UnityAction click)
        {
            more.Add(Row(panel, label, 4 + more.Count, false, click));
            moreWhen.Add(when);
        }

        /// Save: writes the game, so Continue on the main menu carries on from here.
        public void Save()
        {
            bool ok = onSave != null && onSave();
            savedText.text = ok ? "Game saved!" : "Couldn't save the game.";
        }

        public void Open()
        {
            if (root == null) return;
            root.gameObject.SetActive(true);
            if (more.Count > 0)
            {
                int on = 0;
                for (int i = 0; i < more.Count; i++)
                {
                    bool here = moreWhen[i]();
                    more[i].gameObject.SetActive(here);
                    if (here) Seat(more[i], 4 + on++);
                }
                float half = 270f + on * 44f;
                panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200f, -half), new Vector2(200f, half));
            }
            if (savedText != null) savedText.text = "";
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
            // Leaving keeps what you did (for games that save themselves).
            if (Gameplay.AutoSave.On && onSave != null) onSave();
            Close();
            MainMenu.Load(MainMenu.SceneName);
        }
    }
}

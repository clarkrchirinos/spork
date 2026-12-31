using System.Collections.Generic;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.Menu
{
    /// The settings panel: master, music and effects volume, how hard the game is, fullscreen or windowed, and the screen size.
    /// Every change goes straight into GameSettings (and is saved). Used by the main menu and the pause panel.
    public class SettingsPanel : MonoBehaviour
    {
        public Slider master, music, effects;
        public Text masterPct, musicPct, effectsPct;
        /// Easy, Regular, Hard; and what the chosen one means.
        public readonly Button[] levels = new Button[3];
        public Text levelSays;
        public Toggle fullscreen;
        public Dropdown resolution;
        public Button back;
        public readonly List<Vector2Int> sizes = new List<Vector2Int>();

        RectTransform root;
        System.Action onBack;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        /// Builds the panel over everything else on the canvas. onBack runs when Back is pressed.
        public void Build(Transform canvas, System.Action backPressed)
        {
            onBack = backPressed;
            root = UiKit.Rect("Settings", canvas).Fill();
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0.02f, 0.04f, 0.6f);

            var panel = UiKit.Box(root, "Panel", UiKit.Panel, UiKit.Round).rectTransform;
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330f, -328f), new Vector2(330f, 328f));
            UiKit.Label(panel, "Settings", 34, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -66f), new Vector2(0f, -18f));

            float y = -104f;
            master = Row(panel, "Master volume", ref y, out masterPct, () => GameSettings.Master, GameSettings.SetMaster);
            music = Row(panel, "Music volume", ref y, out musicPct, () => GameSettings.Music, GameSettings.SetMusic);
            effects = Row(panel, "Effects volume", ref y, out effectsPct, () => GameSettings.Effects, GameSettings.SetEffects);

            y -= 8f;
            RowLabel(panel, "Difficulty", y);
            for (int i = 0; i < 3; i++)
            {
                var d = (Difficulty)i;
                levels[i] = UiKit.Btn(panel, d.ToString(), d.ToString(), 20, UiKit.ButtonBg, UiKit.Ink, () => { GameSettings.SetDifficulty(d); ShowLevel(); });
                levels[i].GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260f + i * 122f, y - 42f), new Vector2(376f + i * 122f, y + 2f));
            }
            levelSays = UiKit.Label(panel, "", 17, UiKit.Muted);
            levelSays.rectTransform.Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(262f, y - 72f), new Vector2(-20f, y - 46f));
            y -= 88f;
            RowLabel(panel, "Fullscreen", y);
            fullscreen = MakeToggle(panel, y);
            fullscreen.onValueChanged.AddListener(on => GameSettings.SetFullscreen(on));
            y -= 62f;
            RowLabel(panel, "Screen size", y);
            resolution = MakeDropdown(panel, y);
            resolution.onValueChanged.AddListener(i =>
            {
                if (i >= 0 && i < sizes.Count) GameSettings.SetSize(sizes[i].x, sizes[i].y);
            });

            back = UiKit.Btn(panel, "Back", "Back", 24, UiKit.Accent, UiKit.AccentInk, Back);
            back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-110f, 24f), new Vector2(110f, 80f));
            Refresh();
            root.gameObject.SetActive(false);
        }

        static void RowLabel(RectTransform panel, string text, float y)
        {
            UiKit.Label(panel, text, 22, UiKit.Ink).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y - 40f), new Vector2(260f, y));
        }

        Slider Row(RectTransform panel, string label, ref float y, out Text pct, System.Func<float> get, System.Action<float> set)
        {
            RowLabel(panel, label, y);
            var area = UiKit.Rect(label, panel).Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(260f, y - 40f), new Vector2(-110f, y));
            var bg = UiKit.Box(area, "Track", UiKit.Well, UiKit.Round).rectTransform;
            bg.Place(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -9f), new Vector2(0f, 9f));
            var fillArea = UiKit.Rect("Fill area", area).Place(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(4f, -6f), new Vector2(-4f, 6f));
            var fill = UiKit.Box(fillArea, "Fill", UiKit.FillColor, UiKit.Round).rectTransform;
            fill.Place(Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            // (The slider stretches the knob to the handle area's height, so the area is as tall as the knob: a round knob.)
            var handleArea = UiKit.Rect("Handle area", area).Place(Vector2.zero, Vector2.one, new Vector2(12f, 7f), new Vector2(-12f, -7f));
            var handle = UiKit.Box(handleArea, "Handle", UiKit.Ink, UiKit.Circle).rectTransform;
            handle.Place(new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-13f, 0f), new Vector2(13f, 0f));
            var s = area.gameObject.AddComponent<Slider>();
            s.fillRect = fill;
            s.handleRect = handle;
            s.targetGraphic = handle.GetComponent<Image>();
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f;
            s.maxValue = 1f;
            // Start at the saved volume. (Inside the Unity editor a slider repeats its value the first time it is drawn;
            // starting at 0 used to turn every volume off.)
            s.SetValueWithoutNotify(get());
            var p = UiKit.Label(panel, "100%", 20, UiKit.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
            p.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-100f, y - 40f), new Vector2(-40f, y));
            pct = p;
            s.onValueChanged.AddListener(v =>
            {
                if (!Mathf.Approximately(v, get())) set(v);
                p.text = Mathf.RoundToInt(v * 100f) + "%";
            });
            y -= 62f;
            return s;
        }

        static Toggle MakeToggle(RectTransform panel, float y)
        {
            var box = UiKit.Box(panel, "Fullscreen", UiKit.Well, UiKit.Round);
            box.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260f, y - 40f), new Vector2(300f, y));
            var check = UiKit.Box(box.transform, "Check", UiKit.FillColor, UiKit.Round);
            check.rectTransform.Fill(7f);
            var t = box.gameObject.AddComponent<Toggle>();
            t.targetGraphic = box;
            t.graphic = check;
            return t;
        }

        static Dropdown MakeDropdown(RectTransform panel, float y)
        {
            var box = UiKit.Box(panel, "Screen size", UiKit.ButtonBg, UiKit.Round);
            box.rectTransform.Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(260f, y - 42f), new Vector2(-40f, y + 2f));
            var caption = UiKit.Label(box.transform, "", 21, UiKit.Ink);
            caption.rectTransform.Fill().offsetMin = new Vector2(16f, 0f);
            var arrow = UiKit.Label(box.transform, "v", 20, UiKit.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
            arrow.rectTransform.offsetMax = new Vector2(-16f, 0f);

            // The list that drops down: a column of items, the first one used as the pattern for the rest.
            var template = UiKit.Box(box.transform, "Template", UiKit.Well, UiKit.Round).rectTransform;
            template.pivot = new Vector2(0.5f, 1f);
            template.Place(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, -240f), new Vector2(0f, -4f));
            var content = UiKit.Rect("Content", template);
            content.pivot = new Vector2(0.5f, 1f);
            content.Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -36f), Vector2.zero);
            var item = UiKit.Rect("Item", content);
            item.Place(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -18f), new Vector2(0f, 18f));
            var itemBg = UiKit.Box(item, "Item background", new Color(1f, 1f, 1f, 0f));
            itemBg.rectTransform.Fill();
            var itemMark = UiKit.Box(item, "Item mark", UiKit.FillColor, UiKit.Round);
            itemMark.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, -6f), new Vector2(22f, 6f));
            var itemLabel = UiKit.Label(item, "1920 x 1080", 19, UiKit.Ink);
            itemLabel.rectTransform.offsetMin = new Vector2(32f, 0f);
            var toggle = item.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = itemBg;
            toggle.graphic = itemMark;
            toggle.isOn = true;
            template.gameObject.SetActive(false);

            var d = box.gameObject.AddComponent<Dropdown>();
            d.targetGraphic = box;
            d.template = template;
            d.captionText = caption;
            d.itemText = itemLabel;
            return d;
        }

        public void Open()
        {
            if (root == null) return;
            Refresh();
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
        }

        public void Close()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        public void Back()
        {
            Close();
            onBack?.Invoke();
        }

        /// Shows the current settings, without changing them.
        public void Refresh()
        {
            Set(master, masterPct, GameSettings.Master);
            Set(music, musicPct, GameSettings.Music);
            Set(effects, effectsPct, GameSettings.Effects);
            ShowLevel();
            fullscreen.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            sizes.Clear();
            sizes.AddRange(GameSettings.Resolutions());
            resolution.ClearOptions();
            var names = new List<string>();
            foreach (var s in sizes) names.Add(s.x + " x " + s.y);
            resolution.AddOptions(names);
            var now = GameSettings.Size;
            if (now.x <= 0) now = new Vector2Int(Screen.width, Screen.height);
            int best = 0;
            for (int i = 0; i < sizes.Count; i++)
                if (Mathf.Abs(sizes[i].x - now.x) + Mathf.Abs(sizes[i].y - now.y) < Mathf.Abs(sizes[best].x - now.x) + Mathf.Abs(sizes[best].y - now.y)) best = i;
            resolution.SetValueWithoutNotify(best);
            resolution.RefreshShownValue();
        }

        void ShowLevel()
        {
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)GameSettings.Difficulty == i;
                levels[i].GetComponent<Image>().color = on ? UiKit.Accent : UiKit.ButtonBg;
                levels[i].GetComponentInChildren<Text>().color = on ? UiKit.AccentInk : UiKit.Ink;
            }
            levelSays.text = GameSettings.Difficulty == Difficulty.Easy ? "Everything hurts you half as much." : GameSettings.Difficulty == Difficulty.Hard ? "Everything hurts you twice as much." : "The game as it is meant to be.";
        }

        static void Set(Slider s, Text pct, float v)
        {
            s.SetValueWithoutNotify(v);
            pct.text = Mathf.RoundToInt(v * 100f) + "%";
        }
    }
}

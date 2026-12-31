using System.Collections.Generic;
using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The harbor (H): all the things in your ship that do something, how strong each is, and what the next one costs. And the way to the ship maker.
    public class HarborPanel : MonoBehaviour
    {
        public Canvas canvas;
        public Text shells, note;
        public Button looks, close;
        public class Row { public Fitting what; public Button buy; public Text name, now, next, price; public readonly Image[] dots = new Image[Harbor.Best]; }
        public readonly List<Row> rows = new List<Row>();
        SpaceStageGame game;
        float opened;
        static readonly Color Back = new Color(0.045f, 0.055f, 0.13f, 0.97f), Leaf = new Color(0.1f, 0.12f, 0.25f, 1f), Soft = new Color(0.74f, 0.8f, 0.93f), Off = new Color(0.2f, 0.25f, 0.42f);

        public bool IsOpen => canvas != null && canvas.enabled;

        public void Build(SpaceStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 22);
            var root = canvas.transform;
            UiKit.Box(root, "Harbor", Back).rectTransform.Fill();
            Text Words(Transform t, int size, Color c, TextAnchor to, FontStyle how = FontStyle.Normal) { var w = UiKit.Label(t, "", size, c, to, how); w.raycastTarget = false; w.supportRichText = true; return w; }
            var head = Words(root, 34, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            head.text = "Harbor";
            head.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(44f, -76f), new Vector2(500f, -24f));
            note = Words(root, 18, Soft, TextAnchor.UpperLeft);
            note.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(44f, -104f), new Vector2(900f, -74f));
            shells = Words(root, 24, UiKit.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            shells.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-520f, -68f), new Vector2(-160f, -24f));
            Button Push(string name, string label, int size, Color back, Color ink, System.Action does) { var b = UiKit.Btn(root, name, label, size, back, ink, () => does()); b.navigation = new Navigation { mode = Navigation.Mode.None }; b.GetComponentInChildren<Text>().supportRichText = true; return b; }
            close = Push("close", "Close", 19, new Color(0.14f, 0.18f, 0.34f, 1f), UiKit.Ink, Close);
            ((RectTransform)close.transform).Place(Vector2.one, Vector2.one, new Vector2(-136f, -68f), new Vector2(-30f, -24f));
            // Three groups side by side: getting about, defending yourself, weapons.
            var groups = new[] { ("Getting about", new[] { Fitting.Engine, Fitting.Hold, Fitting.Scanner }), ("Keeping whole", new[] { Fitting.Shield, Fitting.Hull }), ("Weapons, keys 1 to 4", new[] { Fitting.Cannon, Fitting.Burst, Fitting.Seeker, Fitting.Net }) };
            for (int n = 0; n < groups.Length; n++)
            {
                float a = n / 3f, z = (n + 1) / 3f, l = n == 0 ? 40f : 12f + (2 - n) * 8f, r = n == 2 ? -40f : -12f - n * 8f;
                var t = Words(root, 20, Soft, TextAnchor.LowerLeft, FontStyle.Bold);
                t.text = groups[n].Item1;
                t.rectTransform.Place(new Vector2(a, 1f), new Vector2(z, 1f), new Vector2(l + 6f, -156f), new Vector2(r, -124f));
                for (int i = 0; i < groups[n].Item2.Length; i++)
                {
                    var row = new Row { what = groups[n].Item2[i] };
                    var card = UiKit.Box(root, row.what.ToString(), Leaf, UiKit.Round).rectTransform;
                    float y = -166f - i * 158f;
                    card.Place(new Vector2(a, 1f), new Vector2(z, 1f), new Vector2(l, y - 148f), new Vector2(r, y));
                    row.name = Words(card, 22, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                    row.name.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(18f, -42f), new Vector2(-110f, -12f));
                    for (int k = 0; k < Harbor.Best; k++)
                    {
                        var d = row.dots[k] = UiKit.Box(card, "strength " + (k + 1), Off, UiKit.Circle);
                        d.type = Image.Type.Simple;
                        d.raycastTarget = false;
                        d.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-86f + k * 24f, -36f), new Vector2(-70f + k * 24f, -20f));
                    }
                    row.now = Words(card, 16, Soft, TextAnchor.UpperLeft);
                    row.now.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(18f, -68f), new Vector2(-14f, -44f));
                    row.next = Words(card, 16, UiKit.FillColor, TextAnchor.UpperLeft);
                    row.next.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(18f, -92f), new Vector2(-14f, -68f));
                    foreach (var w in new[] { row.now, row.next }) { w.resizeTextForBestFit = true; (w.resizeTextMinSize, w.resizeTextMaxSize) = (12, 16); }
                    var f = row.what;
                    row.buy = Push("buy " + f, "", 18, UiKit.Accent, UiKit.AccentInk, () => Buy(f));
                    row.buy.transform.SetParent(card, false);
                    ((RectTransform)row.buy.transform).Place(Vector2.zero, Vector2.right, new Vector2(18f, 12f), new Vector2(-18f, 48f));
                    row.price = row.buy.GetComponentInChildren<Text>();
                    rows.Add(row);
                }
            }
            looks = Push("looks", "Change how your ship looks", 21, new Color(0.2f, 0.27f, 0.5f, 1f), UiKit.Ink, Looks);
            ((RectTransform)looks.transform).Place(new Vector2(1f / 3f, 1f), new Vector2(2f / 3f, 1f), new Vector2(20f, -556f), new Vector2(-20f, -492f));
            canvas.enabled = false;
        }

        public void Open()
        {
            var p = game.HarborHere;
            if (p == null) return;
            canvas.enabled = true;
            opened = Time.unscaledTime;
            bool hurt = game.hull < 0.999f;
            (game.shield, game.hull) = (1f, 1f);
            note.text = (p.home ? "Above your own world." : $"Your town on {p.name}.") + (hurt ? "  Your ship is mended." : "  Your ship is whole.");
            Show();
        }
        public void Close() => canvas.enabled = false;

        public void Show()
        {
            var s = game.space;
            shells.text = $"{s.shells:#,0} shells";
            foreach (var r in rows)
            {
                int l = Harbor.Level(s, r.what), price = Harbor.Price(s, r.what);
                bool gun = r.what == Fitting.Burst || r.what == Fitting.Seeker || r.what == Fitting.Net;
                r.name.text = Harbor.Name(r.what);
                r.now.text = gun && l == 0 ? "You don't have one yet." : "Now: " + Harbor.About(r.what, l);
                r.next.text = l >= Harbor.Best ? "The best there is." : "Next: " + Harbor.About(r.what, l + 1);
                for (int k = 0; k < r.dots.Length; k++) r.dots[k].color = k < l ? UiKit.Accent : Off;
                r.buy.gameObject.SetActive(price > 0);
                r.price.text = $"{price:#,0} shells";
                r.buy.interactable = s.shells >= price;
            }
            looks.interactable = game.visit == null;
            looks.GetComponentInChildren<Text>().text = game.visit == null ? "Change how your ship looks" : "Change how it looks: from space only";
        }

        public void Buy(Fitting f)
        {
            if (!IsOpen || !Harbor.Buy(game.space, f)) return;
            game.sounds.Once("Part");
            if (f == Fitting.Engine) { game.Refit(); game.hud.Fitted(); }
            for (int i = 1; i < Harbor.Guns.Length; i++) if (Harbor.Guns[i] == f && Harbor.Level(game.space, f) == 1) game.hud.events.Add($"A new weapon for your ship: the <b>{Harbor.Name(f).ToLower()}</b>. Press <b>{i + 1}</b> while you fly.", 14f);
            Show();
            game.Keep();
        }

        /// To the ship maker, and back here.
        public void Looks()
        {
            if (!IsOpen || game.visit != null) return;
            Close();
            if (game.yard == null) game.yard = ShipYardStage.Make(game);
            game.yard.Open();
        }

        public void Step() { }
        public void ReadInput()
        {
            var kb = Keyboard.current;
            if (kb != null && Time.unscaledTime - opened > 0.1f && (kb.hKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)) Close();
        }
    }
}

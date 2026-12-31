using System.Collections.Generic;
using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// T on foot: what the world you stand on still needs to live, and one button for the next thing. The world goes on meanwhile.
    public class WakePanel : MonoBehaviour
    {
        const float Wide = 560f, High = 318f;
        public Canvas canvas;
        public Text title, about, shells, does;
        public Button act, close;
        class Row { public Text name, state; public RectTransform bar; public Image fill, tick; }
        readonly List<Row> rows = new List<Row>();
        RectTransform box;
        SpaceStageGame game;
        float up;
        static readonly Color Soft = new Color(0.74f, 0.8f, 0.93f);

        public bool IsOpen => canvas != null && canvas.enabled;
        PlanetPlan Plan => game.visit != null ? game.visit.plan : null;
        /// Can it be opened here? (Where nothing can be changed there is nothing to show.)
        public static bool May(SpaceStageGame g) => g.visit != null && g.visit.part == Visit.Part.Walk && g.visit.explore != null && g.visit.explore.faint <= 0f && !g.visit.Renewing && g.visit.plan.felt == 0 && Waking.Can(g.visit.plan);

        public void Build(SpaceStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 14);
            box = UiKit.Box(canvas.transform, "Waking", new Color(0.05f, 0.06f, 0.12f, 0.9f), UiKit.Round).rectTransform;
            Text Words(int size, Color c, TextAnchor to, Vector2 min, Vector2 max, FontStyle how = FontStyle.Normal)
            {
                var t = UiKit.Label(box, "", size, c, to, how);
                t.raycastTarget = false;
                t.supportRichText = true;
                t.rectTransform.Place(Vector2.up, Vector2.one, min, max);
                return t;
            }
            title = Words(24, UiKit.Accent, TextAnchor.UpperLeft, new Vector2(24f, -48f), new Vector2(-150f, -14f), FontStyle.Bold);
            about = Words(16, Soft, TextAnchor.UpperLeft, new Vector2(24f, -72f), new Vector2(-20f, -46f));
            for (int i = 0; i < 4; i++)
            {
                float y = -88f - i * 34f;
                var r = new Row { name = Words(19, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(54f, y - 28f), new Vector2(-300f, y), FontStyle.Bold), state = Words(16, Soft, TextAnchor.MiddleRight, new Vector2(300f, y - 28f), new Vector2(-24f, y)) };
                r.name.text = Waking.Name((Waking.Step)i);
                r.bar = UiKit.Meter(box, UiKit.FillColor, out r.fill);
                var well = (RectTransform)r.bar.parent;
                well.GetComponent<Image>().color = new Color(0.14f, 0.18f, 0.32f, 1f);
                well.Place(Vector2.up, Vector2.up, new Vector2(150f, y - 20f), new Vector2(390f, y - 8f));
                r.tick = UiKit.Box(box, "tick", UiKit.FillColor, Pictures.Tick);
                r.tick.type = Image.Type.Simple;
                r.tick.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(24f, y - 25f), new Vector2(46f, y - 3f));
                rows.Add(r);
            }
            foreach (var x in box.GetComponentsInChildren<Graphic>(true)) x.raycastTarget = false;
            act = UiKit.Btn(box, "do it", "", 20, UiKit.Accent, UiKit.AccentInk, Act);
            act.navigation = new Navigation { mode = Navigation.Mode.None };
            ((RectTransform)act.transform).Place(Vector2.zero, Vector2.right, new Vector2(24f, 44f), new Vector2(-24f, 92f));
            does = act.GetComponentInChildren<Text>();
            does.supportRichText = true;
            shells = UiKit.Label(box, "", 16, Soft, TextAnchor.MiddleCenter);
            shells.raycastTarget = false;
            shells.supportRichText = true;
            shells.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(24f, 12f), new Vector2(-24f, 40f));
            close = UiKit.Btn(box, "close", "<b>T</b>  Close", 16, new Color(0.14f, 0.18f, 0.34f, 1f), UiKit.Ink, Close);
            close.GetComponentInChildren<Text>().supportRichText = true;
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            ((RectTransform)close.transform).Place(Vector2.one, Vector2.one, new Vector2(-126f, -48f), new Vector2(-16f, -14f));
            canvas.enabled = false;
        }

        public void Open() { if (!May(game)) return; canvas.enabled = true; up = 0f; Show(); }
        public void Close() => canvas.enabled = false;

        /// The next thing for this world; or the town, when it is awake.
        public void Act()
        {
            var p = Plan;
            if (!IsOpen || p == null) return;
            if (game.worlds.Awake(p) ? p.houses > 0 ? game.worlds.Arm(p) : game.worlds.Build(p) : game.worlds.Begin(p)) Close();
        }

        void Show()
        {
            var p = Plan;
            var c = game.worlds.Of(p);
            var next = Waking.Next(p, c);
            bool busy = c != null && c.doing >= 0;
            title.text = next != null ? $"Wake {p.name}" : p.houses > 0 ? $"Your town on {p.name}" : $"{p.name} is awake";
            about.text = next != null ? "When it has all four, your people can live here." : p.houses > 0 ? $"{p.houses} houses and {(c.guns == 1 ? "one gun" : c.guns == 0 ? "no gun" : c.guns + " guns")}. It brings {p.houses * 60f / Worlds.PaysIn:0} shells a minute." : "Your people can live here. The town is built where you stand.";
            for (int i = 0; i < 4; i++)
            {
                var s = (Waking.Step)i;
                float k = Waking.Of(p, c, s);
                bool had = Waking.Had(p, s), on = busy && c.doing == i;
                UiKit.SetMeter(rows[i].bar, k, 2f);
                rows[i].fill.color = on ? UiKit.Accent : UiKit.FillColor;
                rows[i].tick.enabled = k >= 1f;
                rows[i].name.color = k >= 1f || on || next == s ? UiKit.Ink : Soft;
                string t = had ? "has always been there" : k >= 1f ? "done" : on ? $"{k * 100f:0}%" : s == Waking.Step.Warmth ? Waking.TooHot(p) ? "too hot" : "too cold" : "missing";
                if (rows[i].state.text != t) rows[i].state.text = t;
            }
            string label;
            int price = 0;
            if (busy) label = "It takes a while. You can go on with other things.";
            else if (next != null) { price = Waking.Prices[(int)next.Value]; label = $"<b>1</b>   {Waking.Do(p, next.Value)}   ·   {price} shells"; }
            else if (p.houses > 0 && c.guns < Raids.MostGuns) { price = Raids.PriceOf(c.guns); label = $"<b>1</b>   {(c.guns == 0 ? "A gun" : "Another gun")} against pirates   ·   {price} shells"; }
            else if (p.houses > 0) label = "Press <b>H</b> in the town for the harbor.";
            else { price = Worlds.TownPrice; label = $"<b>1</b>   Build a town here   ·   {price} shells"; }
            if (does.text != label) does.text = label;
            act.interactable = price > 0 && game.space.shells >= price;
            string have = price > 0 && game.space.shells < price ? $"You have {game.space.shells:#,0} shells. {Mathf.CeilToInt(price - game.space.shells):#,0} are missing: challenges, finds, trade and wishes bring some." : $"You have {game.space.shells:#,0} shells.";
            if (shells.text != have) shells.text = have;
        }

        public void Step(float dt)
        {
            if (!IsOpen) return;
            if (!May(game)) { Close(); return; }
            up = Mathf.MoveTowards(up, 1f, dt * 5f);
            float low = Mathf.Lerp(-High, 20f, 1f - (1f - up) * (1f - up));
            box.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-Wide * 0.5f, low), new Vector2(Wide * 0.5f, low + High));
            Show();
        }

        public void ReadInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (up > 0.2f && (kb.tKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)) Close();
            else if (kb.digit1Key.wasPressedThisFrame) Act();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The thinking stone close by: seven things to put on it two at a time (click them, or drag them onto the stone), and the 15
    /// ideas, dark until they are found. The game stands still while it is open.
    public class IdeasPage : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public bool IsOpen => Canvas != null && Canvas.gameObject.activeSelf;
        /// The two things put on the stone so far.
        public Thing? first, second;
        public readonly Dictionary<Thing, Button> thingButton = new Dictionary<Thing, Button>();
        public readonly Dictionary<Idea, Image> ideaPicture = new Dictionary<Idea, Image>();
        public readonly Button[] slot = new Button[2];
        public Button tryButton, backButton;
        public Text words, about, countText, noGood;

        TribeStageGame game;
        readonly Image[] slotPicture = new Image[2];
        readonly Dictionary<Thing, Text> thingNote = new Dictionary<Thing, Text>();
        readonly Dictionary<Idea, Text> ideaName = new Dictionary<Idea, Text>();
        RectTransform stoneArea;
        Image ghost;
        Idea shown;

        static readonly Color Hidden = new Color(0.08f, 0.045f, 0.03f, 1f);

        /// Tells when the pointer comes over something, and when it is dragged off.
        class Touch : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public Action over, off, drop;
            public Action<Vector2> drag;
            public void OnPointerEnter(PointerEventData e) => over?.Invoke();
            public void OnPointerExit(PointerEventData e) => off?.Invoke();
            public void OnBeginDrag(PointerEventData e) => drag?.Invoke(e.position);
            public void OnDrag(PointerEventData e) => drag?.Invoke(e.position);
            public void OnEndDrag(PointerEventData e) => drop?.Invoke();
        }

        static Image Picture(Transform parent, Sprite s, float inset)
        {
            var i = UiKit.Box(parent, "picture", Color.white, s);
            i.type = Image.Type.Simple;
            i.preserveAspect = true;
            i.raycastTarget = false;
            i.rectTransform.Fill(inset);
            return i;
        }

        static RectTransform Put(Component c, float x, float y, float w, float h) =>
            ((RectTransform)c.transform).Place(Vector2.up, Vector2.up, new Vector2(x, -y - h), new Vector2(x + w, -y));

        Button Press(Transform parent, string name, string label, int size, UnityEngine.Events.UnityAction click)
        {
            var b = UiKit.Btn(parent, name, label, size, UiKit.ButtonBg, UiKit.Ink, click);
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            return b;
        }

        public void Build(TribeStageGame g)
        {
            game = g;
            Canvas = UiKit.MakeCanvas(gameObject, 20);
            var shade = UiKit.Box(Canvas.transform, "Shade", new Color(0f, 0.03f, 0.05f, 0.6f));
            shade.rectTransform.Fill();
            var panel = UiKit.Box(Canvas.transform, "Page", UiKit.Panel, UiKit.Round);
            panel.color = new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 0.98f);
            panel.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-600f, -350f), new Vector2(600f, 350f));
            var root = panel.transform;

            Put(UiKit.Label(root, "The thinking stone", 32, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold), 32f, 18f, 480f, 48f);
            Put(UiKit.Label(root, "Click two things, or drag them onto the stone. Each costs " + Ideas.Cost + ", and fire is free.", 17, UiKit.Muted), 32f, 62f, 500f, 48f);
            backButton = Press(root, "Back", "Back", 20, Close);
            Put(backButton, 1064f, 22f, 108f, 44f);

            var things = ((Thing[])Enum.GetValues(typeof(Thing))).Where(TribeDiet.Has).ToArray();
            for (int i = 0; i < things.Length; i++)
            {
                var t = things[i];
                var b = Press(root, "thing " + t, "", 16, () => Pick(t));
                // Four, and the others below them in the middle.
                Put(b, 32f + i % 4 * 124f + i / 4 * (8 - things.Length) * 62f, 122f + i / 4 * 134f, 116f, 124f);
                Picture(b.transform, Pictures.Of(t), 0f).rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-38f, -80f), new Vector2(38f, -4f));
                var name = b.GetComponentInChildren<Text>();
                name.text = t.ToString();
                name.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(0f, 22f), new Vector2(0f, 44f));
                var note = UiKit.Label(b.transform, "", 14, UiKit.Muted, TextAnchor.MiddleCenter);
                note.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(0f, 4f), new Vector2(0f, 24f));
                thingButton[t] = b;
                thingNote[t] = note;
                var touch = b.gameObject.AddComponent<Touch>();
                touch.drag = at => Drag(t, at);
                touch.drop = () => { ghost.gameObject.SetActive(false); if (RectTransformUtility.RectangleContainsScreenPoint(stoneArea, ghostAt, Canvas.worldCamera)) Pick(t); };
            }

            var stone = UiKit.Box(root, "Stone", new Color(0.36f, 0.34f, 0.48f), UiKit.Round);
            stoneArea = Put(stone, 32f, 402f, 488f, 150f);
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                slot[i] = UiKit.Btn(stone.transform, "slot " + i, "", 16, new Color(0.2f, 0.18f, 0.3f), UiKit.Ink, () => Remove(k), UiKit.Circle);
                slot[i].navigation = new Navigation { mode = Navigation.Mode.None };
                Put(slot[i], 24f + i * 146f, 15f, 120f, 120f);
                slotPicture[i] = Picture(slot[i].transform, null, 18f);
            }
            Put(UiKit.Label(stone.transform, "+", 30, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold), 142f, 50f, 30f, 50f);
            tryButton = UiKit.Btn(stone.transform, "Try", "Try it!", 24, UiKit.Accent, UiKit.AccentInk, Try);
            tryButton.navigation = new Navigation { mode = Navigation.Mode.None };
            Put(tryButton, 318f, 43f, 150f, 64f);
            words = UiKit.Label(root, "", 18, UiKit.Ink, TextAnchor.MiddleLeft);
            Put(words, 36f, 560f, 484f, 48f);
            noGood = UiKit.Label(root, "", 15, UiKit.Muted, TextAnchor.UpperLeft);
            Put(noGood, 36f, 612f, 484f, 74f);

            countText = UiKit.Label(root, "", 24, UiKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(countText, 560f, 22f, 400f, 44f);
            for (int i = 0; i < Ideas.All.Length; i++)
            {
                var info = Ideas.All[i];
                var box = UiKit.Box(root, "idea " + info.idea, UiKit.Well, UiKit.Raised);
                Put(box, 560f + i % 5 * 124f, 82f + i / 5 * 158f, 116f, 148f);
                ideaPicture[info.idea] = Picture(box.transform, Pictures.Of(info.idea), 0f);
                ideaPicture[info.idea].rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-48f, -106f), new Vector2(48f, -10f));
                ideaName[info.idea] = UiKit.Label(box.transform, "", 16, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                ideaName[info.idea].rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(0f, 8f), new Vector2(0f, 36f));
                var touch = box.gameObject.AddComponent<Touch>();
                touch.over = () => Show(info.idea);
                touch.off = () => { if (shown == info.idea) Show(Idea.None); };
            }
            about = UiKit.Label(root, "", 19, UiKit.Ink, TextAnchor.UpperLeft);
            about.supportRichText = true;
            Put(about, 562f, 566f, 610f, 118f);

            ghost = UiKit.Box(Canvas.transform, "dragged", Color.white);
            ghost.raycastTarget = false;
            ghost.preserveAspect = true;
            ghost.gameObject.SetActive(false);
            Canvas.gameObject.SetActive(false);
        }

        Vector2 ghostAt;

        void Drag(Thing t, Vector2 at)
        {
            ghostAt = at;
            ghost.gameObject.SetActive(true);
            ghost.sprite = Pictures.Of(t);
            var p = new Vector2(at.x / Mathf.Max(1, Screen.width), at.y / Mathf.Max(1, Screen.height));
            ghost.rectTransform.Place(p, p, Vector2.one * -44f, Vector2.one * 44f);
        }

        public void Open()
        {
            first = second = null;
            ghost.gameObject.SetActive(false);
            Canvas.gameObject.SetActive(true);
            Show(Idea.None);
            Refresh();
        }

        public void Close() => Canvas.gameObject.SetActive(false);

        /// Puts a thing on the stone (with two there already, it takes the place of the second).
        public void Pick(Thing t)
        {
            if (first == null) first = t; else second = t;
            Refresh();
        }

        void Remove(int k)
        {
            if (k == 0) { first = second; second = null; } else second = null;
            Refresh();
        }

        void Try()
        {
            if (first == null || second == null || !game.home.stone.Begin(first.Value, second.Value)) { Refresh(); return; }
            Close();
        }

        /// An idea is pointed at: what it does, or a hint while it isn't found.
        public void Show(Idea idea)
        {
            shown = idea;
            var v = game.home;
            if (idea == Idea.None) { about.text = "Point at a dark shape for a hint."; return; }
            var info = Ideas.Of(idea);
            about.text = !v.Knows(idea) ? "<b>?</b>\n" + info.hint
                : "<b>" + Ideas.Name(idea) + "</b>  (" + Ideas.Name(info.a) + " + " + Ideas.Name(info.b) + ")\n" + info.how + "\n" + info.does + (Ideas.HutOf(idea) is BuildingKind hut ? v.Stands(hut) ? "\n<color=#99c7c2>It is kept in your " + Buildings.Of(hut).name.ToLowerInvariant() + ".</color>" : "\n<color=#ffb52e>It helps once you have a " + Buildings.Of(hut).name.ToLowerInvariant() + " to keep it in.</color>" : "") + (info.later ? "\n<color=#99c7c2>It has no use yet: that part of the game is still to come.</color>" : "");
        }

        void Refresh()
        {
            var v = game.home;
            var stone = v.stone;
            for (int i = 0; i < 2; i++)
            {
                var t = i == 0 ? first : second;
                slotPicture[i].enabled = t.HasValue;
                if (t.HasValue) slotPicture[i].sprite = Pictures.Of(t.Value);
            }
            foreach (var t in thingButton.Keys)
            {
                bool known = first.HasValue && second == null && stone.Known(first.Value, t);
                thingNote[t].text = known ? "tried already" : t == Thing.Fire ? "free" : "you have " + v.Count(Ideas.GoodOf(t));
                thingButton[t].image.color = known ? UiKit.Well : UiKit.ButtonBg;
            }
            string why = first.HasValue && second.HasValue ? stone.Why(first.Value, second.Value) : stone.lying.HasValue ? "Somebody is tinkering now. Come back when they are done." : null;
            tryButton.interactable = first.HasValue && second.HasValue && why == null;
            words.text = why ?? (second.HasValue ? "Costs: " + Ideas.Words(Ideas.Price(first.Value, second.Value)).ToLowerInvariant() + "." : first.HasValue ? "And what else?" : "");
            noGood.text = stone.tried.Count == 0 ? "" : "No good: " + string.Join(",  ", stone.tried.Select(p => Ideas.Name(p.Item1) + " + " + Ideas.Name(p.Item2)));
            countText.text = "Ideas: " + stone.found.Count + " of " + Ideas.Count;
            foreach (var info in Ideas.All)
            {
                bool has = stone.found.Contains(info.idea);
                ideaPicture[info.idea].color = has ? Color.white : Hidden;
                ideaPicture[info.idea].transform.parent.GetComponent<Image>().color = has ? UiKit.ButtonBg : new Color(0.24f, 0.15f, 0.1f);
                ideaName[info.idea].text = has ? Ideas.Name(info.idea) : "?";
            }
        }
    }
}

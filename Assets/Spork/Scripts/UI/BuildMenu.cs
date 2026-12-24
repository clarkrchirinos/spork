using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The build menu: a card for every building, in three columns, with its picture, what it is for, what it costs (red: there
    /// isn't enough) and, for the huts for work, the things that are kept there. What can't be built yet is dark, with a lock.
    public class BuildMenu
    {
        class Card
        {
            public BuildingKind kind;
            public Button button;
            public Image picture, padlock, well;
            public Text title, about, state;
            public readonly List<(Good good, int much, Text text)> costs = new List<(Good, int, Text)>();
            public GameObject price;
            public readonly List<(Idea idea, Image image)> things = new List<(Idea, Image)>();
        }

        static readonly (string title, BuildingKind[] kinds)[] Columns =
        {
            ("Village", new[] { BuildingKind.Thinking, BuildingKind.Hut, BuildingKind.Store, BuildingKind.Feast }),
            ("Huts for work", new[] { BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Fishing }),
            ("Big ideas", new[] { BuildingKind.Garden, BuildingKind.Bridge, BuildingKind.Wall }),
        };
        const float Wide = 300f, High = 118f, Gap = 10f, Top = 92f;
        static readonly Color Sky = new Color(0.35f, 0.62f, 0.68f), Dark = new Color(0.3f, 0.19f, 0.12f), Short = new Color(1f, 0.5f, 0.43f), Hidden = new Color(0f, 0.03f, 0.05f, 0.75f);

        readonly TribeStageGame game;
        readonly RectTransform root;
        readonly Dictionary<BuildingKind, Card> cards = new Dictionary<BuildingKind, Card>();
        bool pictured;
        float nextLook, clock;

        public bool IsOpen => root.gameObject.activeSelf;
        public bool Has(BuildingKind kind) => cards.ContainsKey(kind);
        public Button Of(BuildingKind kind) => cards[kind].button;
        public string Words(BuildingKind kind) => cards[kind].title.text + ": " + cards[kind].about.text + " " + cards[kind].state.text;
        public bool ShowsLock(BuildingKind kind) => cards[kind].padlock.enabled;
        public bool ShowsPrice(BuildingKind kind) => cards[kind].price.activeSelf;
        /// The things that are lit up on a hut's card.
        public int ThingsLit(BuildingKind kind) => cards[kind].things.Count(t => t.image.color == Color.white);

        static RectTransform Put(Component c, float x, float y, float w, float h) => ((RectTransform)c.transform).Place(Vector2.up, Vector2.up, new Vector2(x, -y - h), new Vector2(x + w, -y));

        static Image Picture(Transform parent, Sprite s)
        {
            var i = UiKit.Box(parent, "picture", Color.white, s);
            i.type = Image.Type.Simple;
            i.preserveAspect = true;
            i.raycastTarget = false;
            return i;
        }

        public BuildMenu(TribeStageGame g, Transform canvas)
        {
            game = g;
            float wide = 3 * Wide + 4 * Gap + 12f, high = Top + 4 * (High + Gap) + 8f;
            var panel = UiKit.Box(canvas, "Build menu", UiKit.Panel, UiKit.Round);
            panel.color = new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 1f);
            root = panel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-wide * 0.5f, 100f), new Vector2(wide * 0.5f, 100f + high));
            Put(UiKit.Label(root, "What shall we build?", 24, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold), 18f, 10f, 500f, 36f);
            var close = UiKit.Btn(root, "Close", "X", 20, UiKit.ButtonBg, UiKit.Ink, Close);
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            Put(close, wide - 54f, 10f, 40f, 36f);
            for (int c = 0; c < Columns.Length; c++)
            {
                float x = 16f + c * (Wide + Gap);
                Put(UiKit.Label(root, Columns[c].title, 17, UiKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold), x + 4f, 58f, Wide, 28f);
                var kinds = Columns[c].kinds.Where(TribeDiet.Has).ToArray();
                for (int r = 0; r < kinds.Length; r++) Make(kinds[r], x, Top + r * (High + Gap));
            }
            var tips = UiKit.Label(root, "<b>Give a job:</b> pick some members, then click a hut for work. They go there and get its job.\n<b>Turn a building:</b> press R while you place it (Shift and R: the other way).", 17, UiKit.Muted, TextAnchor.MiddleLeft);
            tips.supportRichText = true;
            tips.lineSpacing = 1.25f;
            Put(tips, 34f + Wide + Gap, Top + 3 * (High + Gap), 2 * Wide - 30f, High);
            root.gameObject.SetActive(false);
        }

        void Make(BuildingKind kind, float x, float y)
        {
            var info = Buildings.Of(kind);
            var card = new Card { kind = kind };
            var b = card.button = UiKit.Btn(root, info.name, "", 16, UiKit.ButtonBg, UiKit.Ink, () => game.PressBuild(kind));
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            Put(b, x, y, Wide, High);
            var well = card.well = UiKit.Box(b.transform, "well", Sky, UiKit.Round);
            well.raycastTarget = false;
            Put(well, 9f, 9f, 100f, 100f);
            // (The picture has the well's round corners.)
            well.gameObject.AddComponent<Mask>();
            card.picture = Picture(well.transform, null);
            card.picture.rectTransform.Fill();
            card.padlock = Picture(b.transform, UiKit.Padlock);
            Put(card.padlock, 37f, 37f, 44f, 44f);
            card.title = UiKit.Label(b.transform, info.name, 19, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(card.title, 119f, 6f, 176f, 28f);
            card.about = UiKit.Label(b.transform, "", 14, UiKit.Muted, TextAnchor.UpperLeft);
            Put(card.about, 119f, 33f, 174f, 42f);
            card.state = UiKit.Label(b.transform, "", 15, UiKit.FillColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(card.state, 119f, 82f, 100f, 28f);
            var price = UiKit.Rect("price", b.transform);
            Put(price, 119f, 82f, 176f, 28f);
            card.price = price.gameObject;
            float at = 0f;
            foreach (var (good, much) in info.Price)
            {
                Put(Picture(price, Pictures.Of(good)), at, 1f, 26f, 26f);
                var t = UiKit.Label(price, much.ToString(), 18, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                Put(t, at + 28f, 0f, 24f, 28f);
                card.costs.Add((good, much, t));
                at += 49f;
            }
            if (WorkHuts.Is(kind))
            {
                var ideas = Ideas.In(kind).ToList();
                for (int i = 0; i < ideas.Count; i++)
                {
                    var p = Picture(b.transform, Pictures.Of(ideas[i]));
                    Put(p, Wide - 8f - (ideas.Count - i) * 25f, 84f, 23f, 23f);
                    card.things.Add((ideas[i], p));
                }
            }
            cards[kind] = card;
        }

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Open()
        {
            if (game.Paused || game.mode != TribeStageGame.Mode.Playing || game.hud.fight.TricksShowing) return;
            game.buildings.Cancel();
            game.hud.strangers.Close();
            if (!pictured) foreach (var c in cards.Values) c.picture.sprite = Photo(c.kind);
            pictured = true;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Refresh();
        }

        public void Close() => root.gameObject.SetActive(false);

        public void Step(float dt)
        {
            clock += dt;
            if (!IsOpen || clock < nextLook) return;
            nextLook = clock + 0.15f;
            Refresh();
        }

        static void Set(Text t, string words) { if (t.text != words) t.text = words; }

        public void Refresh()
        {
            var v = game.home;
            foreach (var c in cards.Values)
            {
                var info = Buildings.Of(c.kind);
                string locked = game.buildings.Locked(c.kind);
                var have = v.buildings.FindAll(b => b.kind == c.kind);
                var going = have.Find(b => !b.Done);
                bool full = have.Count >= info.most;
                // (What it is stays a riddle until somebody thinks of it; a hut for work says what to think about.)
                bool riddle = locked != null && !WorkHuts.Is(c.kind) && !v.Knows(info.idea);
                Set(c.title, riddle ? "?" : info.name);
                Set(c.about, locked == null ? Upper(info.does) + "." : locked);
                Set(c.state, going != null ? "Being built: " + Mathf.FloorToInt(going.progress * 100f) + "%" : full && locked == null ? "Built" : "");
                c.price.SetActive(locked == null && !full && going == null);
                bool enough = v.Has(info.Price);
                foreach (var (good, much, text) in c.costs) text.color = v.Count(good) >= much ? UiKit.Ink : Short;
                c.padlock.enabled = locked != null;
                c.well.color = locked != null ? new Color(0.16f, 0.1f, 0.07f) : Sky;
                c.picture.color = locked != null ? new Color(0.27f, 0.18f, 0.13f) : Color.white;
                c.button.image.color = locked != null || full || !enough ? Dark : UiKit.ButtonBg;
                foreach (var (idea, image) in c.things) image.color = v.Knows(idea) ? Color.white : Hidden;
            }
        }

        static string Upper(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// What has just become useful and isn't built: a hut that an idea was found for, a big idea, the feast ground.
        public BuildingKind? New
        {
            get
            {
                if (game.strangers.tribes.Exists(t => t.Full && t.Standing == Standing.Stranger) && !game.home.buildings.Exists(b => b.kind == BuildingKind.Feast)) return BuildingKind.Feast;
                foreach (var column in Columns.Skip(1))
                    foreach (var kind in column.kinds)
                        if (game.buildings.Locked(kind) == null && !game.home.buildings.Exists(b => b.kind == kind) && (!WorkHuts.Is(kind) || Ideas.In(kind).Any(game.home.Knows))) return kind;
                return null;
            }
        }

        Sprite Photo(BuildingKind kind)
        {
            // (These two are far too big for a photo.)
            if (kind == BuildingKind.Bridge) return Pictures.Of(Idea.Bridge);
            if (kind == BuildingKind.Wall) return Pictures.Of(Idea.Wall);
            var stand = new GameObject("portrait");
            stand.transform.position = new Vector3(0f, -400f, 0f);
            var model = Buildings.Model(kind, stand.transform, game.home.Colour);
            model.localPosition = Vector3.zero;
            if (WorkHuts.Is(kind)) WorkHuts.Tools(kind, model, _ => true);
            if (kind == BuildingKind.Garden) game.buildings.Grow(new Building { kind = kind, model = model, crop = 9f }, 0f);
            float high = kind == BuildingKind.Garden ? 0.4f : kind == BuildingKind.Thinking ? 2f : 1.6f, from = kind == BuildingKind.Garden ? 9.5f : kind == BuildingKind.Feast ? 21f : 13f;
            var at = stand.transform.position + Vector3.up * high;
            return game.strangers.Photo(stand, at + new Vector3(0.62f, 0.55f, 1f).normalized * from, at);
        }
    }
}

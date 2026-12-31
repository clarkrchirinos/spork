using System.Collections.Generic;
using System.Linq;
using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The book of finds (B): every world where you have found something, with a picture of each find. What is still missing shows as an empty page.
    public class FindsBook : MonoBehaviour
    {
        const int Cards = 11, Worlds = 11;
        public Canvas canvas;
        public readonly Photos photos = new Photos();
        /// The world whose page is open.
        public PlanetPlan open;
        public int page;
        SpaceStageGame game;
        Text title, about, counts, pageText;
        Button back, on;
        class Card { public RectTransform box; public RawImage picture; public Text name, about, none; public int n = -1; }
        readonly List<Card> cards = new List<Card>();
        class Row { public Button button; public Text name, about; public PlanetPlan plan; }
        readonly List<Row> rows = new List<Row>();
        List<PlanetPlan> worlds = new List<PlanetPlan>();

        public bool IsOpen => canvas != null && canvas.enabled;
        public int Shown => cards.Count(c => c.box.gameObject.activeSelf && c.picture.enabled);
        public string Count => counts.text;
        static readonly Color Back = new Color(0.045f, 0.055f, 0.13f, 0.97f), Page = new Color(0.1f, 0.12f, 0.25f, 1f), Soft = new Color(0.74f, 0.8f, 0.93f);

        public void Build(SpaceStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 21);
            var root = canvas.transform;
            UiKit.Box(root, "Book", Back).rectTransform.Fill();
            Text Words(Transform t, int size, Color c, TextAnchor to = TextAnchor.UpperLeft, FontStyle how = FontStyle.Normal) { var w = UiKit.Label(t, "", size, c, to, how); w.raycastTarget = false; return w; }
            var head = Words(root, 34, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            head.text = "Book of finds";
            head.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(44f, -76f), new Vector2(500f, -24f));
            counts = Words(root, 18, Soft);
            counts.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(44f, -104f), new Vector2(900f, -74f));
            Button Push(string name, string label, System.Action does, Vector2 at, Vector2 min, Vector2 max)
            {
                var b = UiKit.Btn(root, name, label, 19, new Color(0.14f, 0.18f, 0.34f, 1f), UiKit.Ink, () => does());
                ((RectTransform)b.transform).Place(at, at, min, max);
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                return b;
            }
            Push("close", "Close", Close, Vector2.one, new Vector2(-136f, -68f), new Vector2(-30f, -24f));
            for (int i = 0; i < Worlds; i++)
            {
                var r = new Row();
                int k = i;
                r.button = Push("world " + i, "", () => { if (rows[k].plan != null) Look(rows[k].plan); }, Vector2.up, new Vector2(40f, -186f - i * 68f), new Vector2(350f, -126f - i * 68f));
                r.name = Words(r.button.transform, 19, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                r.name.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-10f, -8f));
                r.about = Words(r.button.transform, 15, Soft, TextAnchor.LowerLeft);
                r.about.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(18f, 9f), new Vector2(-10f, 0f));
                rows.Add(r);
            }
            back = Push("before", "Back", () => Turn(-1), Vector2.zero, new Vector2(40f, 40f), new Vector2(140f, 82f));
            on = Push("after", "More", () => Turn(1), Vector2.zero, new Vector2(250f, 40f), new Vector2(350f, 82f));
            pageText = Words(root, 16, Soft, TextAnchor.MiddleCenter);
            pageText.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(140f, 40f), new Vector2(250f, 82f));

            var leaf = UiKit.Rect("Page", root).Place(Vector2.zero, Vector2.one, new Vector2(400f, 40f), new Vector2(-44f, -120f));
            title = Words(leaf, 30, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            title.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(4f, -44f), new Vector2(0f, 0f));
            about = Words(leaf, 18, Soft);
            about.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(4f, -76f), new Vector2(0f, -44f));
            for (int i = 0; i < Cards; i++)
            {
                // Four beside each other, three rows.
                int col = i % 4, row = i / 4;
                var c = new Card { box = UiKit.Box(leaf, "find " + i, Page, UiKit.Round).rectTransform };
                float top = 1f - row / 3f, low = 1f - (row + 1) / 3f;
                const float headRoom = 92f;
                c.box.Place(new Vector2(col * 0.25f, low), new Vector2((col + 1) * 0.25f, top), new Vector2(4f, 6f - headRoom * low), new Vector2(-8f, -6f - headRoom * top));
                // The picture over the whole width, the words below it.
                var frame = UiKit.Rect("picture", c.box).Place(Vector2.zero, Vector2.one, new Vector2(10f, 70f), new Vector2(-10f, -10f));
                c.picture = frame.gameObject.AddComponent<RawImage>();
                c.none = Words(frame, 54, new Color(0.3f, 0.36f, 0.58f), TextAnchor.MiddleCenter, FontStyle.Bold);
                c.none.rectTransform.Fill();
                c.name = Words(c.box, 19, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                c.name.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(14f, 34f), new Vector2(-10f, 64f));
                c.about = Words(c.box, 15, Soft);
                c.about.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(14f, 8f), new Vector2(-10f, 34f));
                cards.Add(c);
            }
            foreach (var c in cards) foreach (var t in new[] { c.name, c.about }) { t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; }
            canvas.enabled = false;
        }

        public void Open()
        {
            canvas.enabled = true;
            photos.sun = game.system.sunlight;
            var finds = game.space.finds;
            // The world you are on first, then the others as you found them.
            var here = game.visit != null ? game.visit.plan : null;
            worlds = new List<PlanetPlan>();
            if (here != null) worlds.Add(here);
            foreach (int key in finds.Select(f => f / 16).Distinct().Reverse())
            {
                if (here != null && key == here.Key) continue;
                var p = Of(key);
                if (p != null) worlds.Add(p);
            }
            page = 0;
            int shells = Mathf.FloorToInt(game.space.shells);
            counts.text = $"{(finds.Count == 1 ? "1 find" : finds.Count + " finds")}  ·  {game.space.dared.Count} {(game.space.dared.Count == 1 ? "challenge" : "challenges")} won  ·  {shells:#,0} shells";
            Turn(0);
            Look(worlds.FirstOrDefault());
        }
        PlanetPlan Of(int key)
        {
            int star = key / 8;
            var s = star == game.system.star.id ? game.system.star : star < Stars.Many ? game.stars.Open(star) : null;
            var p = s?.planets.Find(q => q.Key == key);
            if (p != null) p.name = game.space.NameOf(p);
            return p;
        }

        public void Turn(int by)
        {
            int pages = Mathf.Max(1, (worlds.Count + Worlds - 1) / Worlds);
            page = Mathf.Clamp(page + by, 0, pages - 1);
            back.gameObject.SetActive(pages > 1);
            on.gameObject.SetActive(pages > 1);
            pageText.text = pages > 1 ? $"{page + 1} of {pages}" : "";
            Rows();
        }
        int Found(PlanetPlan p) => Finds.On(p).Count(n => game.space.finds.Contains(Finds.Key(p, n)));
        void Rows()
        {
            for (int i = 0; i < Worlds; i++)
            {
                var r = rows[i];
                int k = page * Worlds + i;
                r.plan = k < worlds.Count ? worlds[k] : null;
                r.button.gameObject.SetActive(r.plan != null);
                if (r.plan == null) continue;
                r.name.text = r.plan.name;
                r.about.text = $"{Found(r.plan)} of {Finds.On(r.plan).Count} found{(game.space.dared.Contains(r.plan.Key) ? "  ·  challenge won" : "")}";
                r.button.targetGraphic.color = r.plan == open ? new Color(0.3f, 0.4f, 0.72f, 1f) : new Color(0.12f, 0.15f, 0.3f, 1f);
            }
        }

        public void Look(PlanetPlan p)
        {
            open = p;
            Rows();
            title.text = p != null ? p.name : "Nothing yet";
            about.text = p != null ? char.ToUpper(p.About[0]) + p.About.Substring(1) + (Dares.Of(p) is Dares.Sort s ? $"   ·   Challenge: {Dares.Name(s).ToLower()}{(game.space.dared.Contains(p.Key) ? ", won" : "")}" : "") : "Land on a world and press F to scan what is around you.";
            var all = p != null ? Finds.On(p) : new List<int>();
            for (int i = 0; i < Cards; i++)
            {
                var c = cards[i];
                bool there = i < all.Count;
                c.box.gameObject.SetActive(there);
                c.n = there ? all[i] : -1;
                if (!there) continue;
                bool known = game.space.finds.Contains(Finds.Key(p, all[i]));
                c.name.text = known ? Finds.Name(p, all[i]) : "";
                c.about.text = known ? Finds.About(p, all[i]) : all[i] < 4 ? "A creature you haven't seen" : all[i] < 7 ? "Something that grows here" : all[i] == 8 ? "Something great stands here" : "A treasure lies somewhere";
                c.none.text = known ? "" : "?";
                c.picture.texture = null;
                c.picture.color = known ? new Color(0.13f, 0.16f, 0.32f) : new Color(0.07f, 0.085f, 0.18f);
            }
        }

        /// One picture after the other, so that the book opens at once.
        public void Step()
        {
            foreach (var c in cards)
            {
                // (As much of the picture as fits the frame, not stretched.)
                var r = c.picture.rectTransform.rect;
                float shape = r.height > 1f ? r.width / r.height / Photos.Wide : 1f, w = Mathf.Min(1f, shape), h = Mathf.Min(1f, 1f / shape);
                c.picture.uvRect = new Rect(0.5f - w / 2f, 0.5f - h / 2f, w, h);
            }
            var next = cards.Find(c => c.n >= 0 && c.none.text == "" && c.picture.texture == null);
            if (next == null || open == null) return;
            next.picture.texture = photos.Of(open, next.n);
            next.picture.color = Color.white;
        }

        public void Close() => canvas.enabled = false;
        void OnDestroy() => photos.Forget();
    }
}

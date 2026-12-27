using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// What is known about somebody else's city, at the right of the screen once it is clicked: who lives there, what they think of you and
    /// why, their friends and rivals, and the three ways to win it with how far each has got. And a small sign with the same three over
    /// the flag of the city in view.
    public class CityCard
    {
        const float Wide = 356f, High = 520f, Edge = 14f;
        static readonly Vector2 Corner = Vector2.one, Up = Vector2.up;
        static readonly Color Short = new Color(1f, 0.5f, 0.43f);
        static readonly Color[] Bars = { new Color(0.95f, 0.4f, 0.32f), new Color(1f, 0.78f, 0.36f), new Color(0.6f, 0.85f, 0.45f) };

        class Row { public Image fill; public Button button; public Text words, on; public PointerOver over; }

        readonly ModernWarGame game;
        readonly RectTransform panel, sign, friends, rivals;
        readonly Image flag, shape, portrait, face;
        readonly Text title, people, mood, why, hint, nobodyA, nobodyB;
        readonly Row[] rows = new Row[3];
        readonly List<(Image edge, Image face)> liked = new List<(Image, Image)>(), hated = new List<(Image, Image)>();
        readonly Image[] marks = new Image[3];
        readonly Dictionary<int, Sprite> photos = new Dictionary<int, Sprite>();
        float next;

        public Town town { get; private set; }
        public bool IsOpen => panel.gameObject.activeSelf;
        public Button WarButton => rows[0].button;
        public Button TradeButton => rows[1].button;
        public Button FriendButton => rows[2].button;
        public Button CloseButton { get; }
        public string Reasons => why.text;
        public string Words(int way) => rows[way].words.text;
        public bool SignShows => sign.gameObject.activeSelf;

        static RectTransform Put(Component c, float x, float y, float w, float h) => ((RectTransform)c.transform).Place(Up, Up, new Vector2(x, -y - h), new Vector2(x + w, -y));

        static Image Picture(Transform parent, Sprite s)
        {
            var i = UiKit.Box(parent, "picture", Color.white, s);
            i.type = Image.Type.Simple;
            i.preserveAspect = true;
            i.raycastTarget = false;
            return i;
        }

        public CityCard(ModernWarGame g, Transform canvas)
        {
            game = g;
            panel = UiKit.Box(canvas, "City card", UiKit.Panel, UiKit.Round).rectTransform.Place(Corner, Corner, new Vector2(-Wide - 16f, -High - Edge), new Vector2(-16f, -Edge));
            Text Say(string words, int size, Color ink, TextAnchor anchor, FontStyle style, float x, float y, float w, float h)
            {
                var t = UiKit.Label(panel, words, size, ink, anchor, style);
                t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                Put(t, x, y, w, h);
                return t;
            }
            flag = Picture(panel, UiKit.Circle);
            Put(flag, 14f, 14f, 40f, 40f);
            shape = Picture(flag.transform, null);
            shape.rectTransform.Fill(8f);
            title = Say("", 23, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold, 64f, 10f, 240f, 28f);
            people = Say("", 15, UiKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, 64f, 38f, 280f, 40f);
            CloseButton = UiKit.Btn(panel, "Close", "x", 18, UiKit.ButtonBg, UiKit.Ink, Close);
            Put(CloseButton, Wide - 44f, 12f, 30f, 30f);
            var well = UiKit.Box(panel, "well", new Color(0.35f, 0.62f, 0.68f), UiKit.Round);
            well.raycastTarget = false;
            Put(well, 14f, 84f, 112f, 112f);
            well.gameObject.AddComponent<Mask>();
            portrait = Picture(well.transform, null);
            portrait.preserveAspect = false;
            portrait.rectTransform.Fill(-2f);
            face = Picture(panel, null);
            Put(face, 138f, 84f, 36f, 36f);
            mood = Say("", 19, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold, 182f, 84f, 164f, 36f);
            why = Say("", 14, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, 138f, 125f, 208f, 80f);
            Say("Friends", 14, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, 14f, 208f, 60f, 34f);
            Say("Rivals", 14, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, 190f, 208f, 50f, 34f);
            friends = Put(UiKit.Rect("friends", panel), 70f, 206f, 116f, 38f);
            rivals = Put(UiKit.Rect("rivals", panel), 236f, 206f, 110f, 38f);
            nobodyA = Say("nobody", 14, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Normal, 72f, 208f, 80f, 34f);
            nobodyB = Say("nobody", 14, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Normal, 238f, 208f, 80f, 34f);
            var pictures = new[] { Pictures.Sword, Pictures.Of(Good.Shell), Pictures.Hand };
            for (int i = 0; i < 3; i++)
            {
                int way = i;
                float y = 254f + i * 70f;
                var box = UiKit.Box(panel, "way " + i, new Color(0f, 0f, 0f, 0.2f), UiKit.Round);
                Put(box, 12f, y, Wide - 24f, 64f);
                Put(Picture(box.transform, pictures[i]), 8f, 13f, 38f, 38f);
                var r = rows[i] = new Row();
                r.words = UiKit.Label(box.transform, "", 14, UiKit.Ink, TextAnchor.MiddleLeft);
                r.words.raycastTarget = false;
                r.words.horizontalOverflow = HorizontalWrapMode.Wrap;
                Put(r.words, 54f, 4f, 156f, 40f);
                UiKit.Meter(box.transform, Bars[i], out r.fill);
                Put(r.fill.transform.parent, 54f, 46f, 152f, 12f);
                r.button = UiKit.Btn(box.transform, "button " + i, "", 15, UiKit.ButtonBg, UiKit.Ink, () => Press(way));
                r.button.navigation = new Navigation { mode = Navigation.Mode.None };
                r.on = r.button.GetComponentInChildren<Text>();
                r.over = r.button.gameObject.AddComponent<PointerOver>();
                Put(r.button, 216f, 12f, 108f, 40f);
            }
            hint = Say("", 14, UiKit.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, 12f, 464f, Wide - 24f, 50f);
            panel.gameObject.SetActive(false);

            var s = UiKit.Box(canvas, "Three ways", new Color(0.1f, 0.05f, 0.08f, 0.72f), UiKit.Round);
            s.raycastTarget = false;
            sign = s.rectTransform;
            for (int i = 0; i < 3; i++)
            {
                Put(Picture(sign, pictures[i]), 8f + i * 36f, 5f, 26f, 26f);
                var well_ = UiKit.Box(sign, "track", new Color(1f, 1f, 1f, 0.18f));
                well_.raycastTarget = false;
                Put(well_, 8f + i * 36f, 34f, 26f, 5f);
                marks[i] = UiKit.Box(well_.transform, "far", Bars[i]);
                marks[i].raycastTarget = false;
            }
            sign.SetAsFirstSibling();
            sign.gameObject.SetActive(false);
        }

        public void Open(Town t)
        {
            town = t;
            next = 0f;
            panel.gameObject.SetActive(true);
            Step(0f);
        }

        public void Close() { town = null; panel.gameObject.SetActive(false); foreach (var r in rows) r.over.over = false; }

        Sprite Photo(int id)
        {
            if (!photos.TryGetValue(id, out var s) || s == null) photos[id] = s = game.hud.bar.Portrait(game.pretend.CreatureOf(id));
            return s;
        }

        void Press(int way)
        {
            var t = town;
            if (t == null) return;
            var c = game.civs.Of(t.Owner);
            if (way == 0) { if (c.war) game.civs.MakePeace(c); else if (sure > 0f) { sure = 0f; game.civs.Declare(c.id, true); } else sure = 5f; }
            else if (way == 1) game.civs.Buy(t);
            else if (game.civs.WouldJoin(c)) game.civs.Join(c);
            else game.civs.GiveFeast(t);
            next = 0f;
            Step(0f);
        }

        float sure;

        static void Set(Text t, string words) { if (t.text != words) t.text = words; }

        public void Step(float dt)
        {
            sure = Mathf.Max(0f, sure - dt);
            Sign();
            if (!IsOpen) return;
            // (It is yours now, or gone.)
            if (town == null || town.Owner <= 0) { Close(); return; }
            string help = null;
            foreach (var (r, i) in rows.Select((r, i) => (r, i))) if (r.over.over) help = Tells(i);
            Set(hint, help ?? "Click a boat or a vehicle of yours, then right click on this city to send it here.");
            if ((next -= dt) > 0f) return;
            next = 0.3f;
            var c = game.civs.Of(town.Owner);
            var colour = game.pretend.ColourOf(c.id);
            flag.color = colour;
            (shape.sprite, shape.color) = (SeaMap.Shape(c.id), CivFlags.SignOn(colour));
            Set(title, town.place.called);
            int has = game.civs.Cities(c.id);
            Set(people, $"City of the {c.Name}{(has > 1 ? $", who have {has}" : "")}.\nThey are {c.Kind}.");
            portrait.sprite = Photo(c.id);
            face.sprite = Pictures.Mood(c.Face);
            Set(mood, c.war ? "At war with you" : Civ.Moods[c.Face]);
            mood.color = c.war ? Short : UiKit.Ink;
            Set(why, string.Join("\n", c.Why()));
            Faces(friends, liked, game.civs.all.FindAll(o => c.Likes(o.id) && game.civs.Cities(o.id) > 0), nobodyA);
            Faces(rivals, hated, game.civs.all.FindAll(o => c.Hates(o.id) && game.civs.Cities(o.id) > 0), nobodyB);

            float[] far = { Winning.Fought(town), Winning.Traded(town, c), Winning.Befriended(c) };
            for (int i = 0; i < 3; i++) UiKit.SetMeter(rows[i].fill.rectTransform, far[i], 2f);
            int peace = Winning.Peace(c, has);
            Set(rows[0].words, c.war ? "Break the towers, then the gate of the hall." : "There is peace.");
            Button(0, c.war ? $"Peace  ({peace})" : sure > 0f ? "Really war?" : "Begin a war", !c.war || game.civs.WhyNoPeace(c) == null);
            int trips = Winning.Trips(c), done = Mathf.Min(trips, Mathf.FloorToInt(town.trips + 0.01f));
            Set(rows[1].words, c.war ? "Nobody trades in a war." : $"Your boats were here {(done == 1 ? "once" : done + " times")}, of {trips}.");
            Button(1, $"Buy  ({Winning.Price(town, c)})", game.civs.WhyNotSold(town) == null);
            bool join = game.civs.WouldJoin(c);
            Set(rows[2].words, c.war ? "First there has to be peace." : join ? "They want to join you, with all their cities!" : "Music, presents, feasts and help.");
            Button(2, join ? "Let them join" : $"Feast  ({Civs.FeastPrice})", join || game.civs.WhyNoFeast(town) == null);
            rows[2].button.image.color = join ? UiKit.Accent : UiKit.ButtonBg;
            rows[2].on.color = join ? UiKit.AccentInk : UiKit.Ink;
        }

        void Button(int i, string words, bool can)
        {
            Set(rows[i].on, words);
            rows[i].button.interactable = can;
        }

        /// What a button does, or why it can't be pressed.
        string Tells(int way)
        {
            var c = game.civs.Of(town.Owner);
            if (way == 0) return c.war ? game.civs.WhyNoPeace(c) ?? "They let you be, and you them. The more you have won, the cheaper it is." : "Then you can attack their cities, and they yours. Their friends won't like it.";
            if (way == 1) return game.civs.WhyNotSold(town) ?? "The city is yours at once, and its people stay content.";
            return game.civs.WouldJoin(c) ? "All their cities become yours, and both flags fly over them." : game.civs.WhyNoFeast(town) ?? "Everybody on their square eats and dances. They will talk about it for a long time.";
        }

        void Faces(RectTransform row, List<(Image edge, Image face)> all, List<Civ> who, Text nobody)
        {
            nobody.gameObject.SetActive(who.Count == 0);
            for (int i = 0; i < Mathf.Max(all.Count, Mathf.Min(3, who.Count)); i++)
            {
                if (i == all.Count)
                {
                    var edge = UiKit.Box(row, "somebody", Color.white, UiKit.Circle);
                    edge.type = Image.Type.Simple;
                    Put(edge, i * 38f, 0f, 36f, 36f);
                    var well = UiKit.Box(edge.transform, "well", Color.white, UiKit.Circle);
                    well.type = Image.Type.Simple;
                    well.rectTransform.Fill(3f);
                    well.gameObject.AddComponent<Mask>();
                    var pic = Picture(well.transform, null);
                    pic.rectTransform.Fill(-3f);
                    all.Add((edge, pic));
                }
                bool on = i < who.Count && i < 3;
                all[i].edge.gameObject.SetActive(on);
                if (!on) continue;
                all[i].edge.color = game.pretend.ColourOf(who[i].id);
                all[i].face.sprite = Photo(who[i].id);
            }
        }

        /// The three ways over the flag of the city you look at.
        void Sign()
        {
            Town near = null;
            if (game.view.distance < 170f && !game.map.IsOpen)
                foreach (var t in game.towns.all) if (t.Owner > 0 && !t.whole && (t.At - game.view.focus).sqrMagnitude < 45f * 45f) near = t;
            Vector3 at = near != null ? game.cam.WorldToViewportPoint(near.place.flag.position + Vector3.up * near.place.flag.localScale.y * 1.06f) : Vector3.zero;
            bool on = near != null && at.z > 0f && at.x > 0.05f && at.x < 0.95f && at.y > 0.1f && at.y < 0.95f;
            if (sign.gameObject.activeSelf != on) sign.gameObject.SetActive(on);
            if (!on) return;
            var c = game.civs.Of(near.Owner);
            var whole = (RectTransform)sign.parent;
            var spot = Vector2.Scale(at, whole.rect.size);
            sign.Place(Vector2.zero, Vector2.zero, spot + new Vector2(-57f, 4f), spot + new Vector2(57f, 48f));
            float[] far = { Winning.Fought(near), Winning.Traded(near, c), Winning.Befriended(c) };
            for (int i = 0; i < 3; i++) marks[i].rectTransform.Place(Vector2.zero, new Vector2(far[i], 1f), Vector2.zero, Vector2.zero);
        }
    }
}

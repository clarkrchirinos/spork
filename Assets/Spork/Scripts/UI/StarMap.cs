using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// All the stars on their cards, in one go (each corner carries the star's color, and its signs beside it).
    [RequireComponent(typeof(CanvasRenderer))]
    public class StarCards : MaskableGraphic
    {
        public StarMap map;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (map == null || map.stars == null) return;
            foreach (var s in map.stars.all)
            {
                var (at, half, sign, c) = map.CardOf(s);
                if (Mathf.Abs(at.x) > map.Size.x * 0.5f + half || Mathf.Abs(at.y) > map.Size.y * 0.5f + half) continue;
                int k = vh.currentVertCount;
                for (int i = 0; i < 4; i++)
                {
                    var uv = new Vector2(i == 1 || i == 2 ? 1f : 0f, i > 1 ? 1f : 0f);
                    vh.AddVert(new UIVertex { position = at + (uv * 2f - Vector2.one) * half, color = c, uv0 = uv, uv1 = sign });
                }
                vh.AddTriangle(k, k + 1, k + 2);
                vh.AddTriangle(k, k + 2, k + 3);
            }
        }
    }

    /// The map of all stars (M): the great wheel of light, what your engine reaches, and a card with the star you click.
    public class StarMap : MonoBehaviour
    {
        public const float Least = 45f, Most = 236f;
        const int Rows = 8, Labels = 26;

        public Canvas canvas;
        public Stars stars;
        public Star chosen;
        public Button go, close;
        public Text title, about, goText, note, folk;
        public readonly List<InputField> names = new List<InputField>();
        SpaceStageGame game;
        RectTransform root, card, hand;
        Material sky, dots;
        StarCards cards;
        readonly List<(RectTransform box, Material look, Text about, Image tick, Image won)> rows = new List<(RectTransform, Material, Text, Image, Image)>();
        readonly List<Text> labels = new List<Text>();
        /// The spot in the middle, and how many light years the picture is high; and what they are on their way to.
        public Vector2 middle, wantMiddle;
        public float high = 120f, wantHigh = 120f;
        Star over;
        Vector2 downAt, lastAt;
        bool down, dragged;
        static readonly Vector2 Mid = Vector2.one * 0.5f;
        static readonly Color Glass = new Color(0.04f, 0.05f, 0.13f, 0.86f);

        public bool IsOpen => canvas != null && canvas.enabled;
        public Vector2 Size => root.rect.size;
        bool Typing => names.Exists(n => n.isFocused);
        public static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        RectTransform alarm;
        /// The star with the town they are after (null: no raid).
        public Star Raided => game.raids.Star;
        /// Where a star is in the picture, from its middle.
        public Vector2 Spot(Star s) => (Flat(s.at) - middle) / high * Size.y;
        public float Far(Star s) => (s.at - game.system.star.at).magnitude;
        public bool InReach(Star s) => Far(s) <= game.space.Reach;

        public void Build(SpaceStageGame g)
        {
            (game, stars) = (g, g.stars);
            canvas = UiKit.MakeCanvas(gameObject, 20);
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
            root = (RectTransform)canvas.transform;
            sky = new Material(Sea.Look("MapSky")) { hideFlags = HideFlags.DontSave };
            dots = new Material(Sea.Look("MapStars")) { hideFlags = HideFlags.DontSave };
            var back = UiKit.Rect("Sky", root).Fill().gameObject.AddComponent<RawImage>();
            back.material = sky;
            back.raycastTarget = false;
            cards = UiKit.Rect("Stars", root).Fill().gameObject.AddComponent<StarCards>();
            cards.map = this;
            cards.material = dots;
            cards.raycastTarget = false;
            for (int i = 0; i < Labels; i++)
            {
                var t = UiKit.Label(root, "", 15, UiKit.Ink, TextAnchor.UpperCenter);
                t.raycastTarget = false;
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = Mid;
                t.rectTransform.sizeDelta = new Vector2(240f, 24f);
                var s = t.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0.05f, 0.9f);
                labels.Add(t);
            }
            var h = UiKit.Box(root, "chosen", UiKit.Accent, Pictures.Pointer);
            h.type = Image.Type.Simple;
            h.raycastTarget = false;
            hand = h.rectTransform;
            hand.anchorMin = hand.anchorMax = Mid;
            hand.sizeDelta = Vector2.one * 24f;
            hand.localRotation = Quaternion.Euler(0f, 0f, 180f);

            // A town that is raided: a red pointer that beats.
            var al = UiKit.Box(root, "raided", new Color(1f, 0.32f, 0.24f), Pictures.Pointer);
            al.type = Image.Type.Simple;
            al.raycastTarget = false;
            alarm = al.rectTransform;
            alarm.anchorMin = alarm.anchorMax = Mid;
            alarm.sizeDelta = Vector2.one * 34f;
            alarm.localRotation = Quaternion.Euler(0f, 0f, 180f);

            Text Words(Transform on, int size, TextAnchor to, FontStyle how = FontStyle.Normal) { var t = UiKit.Label(on, "", size, UiKit.Ink, to, how); t.raycastTarget = false; return t; }
            var head = Words(root, 34, TextAnchor.UpperLeft, FontStyle.Bold);
            head.text = "The stars";
            head.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(34f, -76f), new Vector2(500f, -24f));
            note = Words(root, 18, TextAnchor.UpperLeft);
            note.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(34f, -104f), new Vector2(700f, -74f));
            var foot = Words(root, 17, TextAnchor.LowerLeft);
            foot.text = "Click a star.     Drag to move, wheel to zoom.     <b>M</b>  close";
            foot.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(34f, 24f), new Vector2(800f, 54f));

            card = UiKit.Box(root, "Card", Glass, UiKit.Round).rectTransform;
            title = Words(card, 28, TextAnchor.UpperLeft, FontStyle.Bold);
            title.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(24f, -58f), new Vector2(-20f, -18f));
            about = Words(card, 17, TextAnchor.UpperLeft);
            about.color = new Color(0.78f, 0.84f, 0.95f);
            about.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(24f, -84f), new Vector2(-20f, -56f));
            folk = Words(card, 16, TextAnchor.UpperLeft);
            folk.supportRichText = true;
            for (int i = 0; i < Rows; i++)
            {
                var box = UiKit.Rect("Planet " + i, card).Place(Vector2.up, Vector2.one, new Vector2(12f, -162f - i * 66f), new Vector2(-12f, -96f - i * 66f));
                var ball = UiKit.Rect("ball", box).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, -30f), new Vector2(64f, 30f)).gameObject.AddComponent<RawImage>();
                ball.raycastTarget = false;
                var look = new Material(Sea.Look("MapGlobe")) { hideFlags = HideFlags.DontSave };
                ball.material = look;
                var hold = UiKit.Rect("name", box).Place(new Vector2(0f, 1f), Vector2.one, new Vector2(70f, -36f), new Vector2(-62f, -6f));
                var f = CellEditor.MakeInput(hold, 19);
                ((Image)f.targetGraphic).sprite = UiKit.Circle;
                f.targetGraphic.color = new Color(0.3f, 0.4f, 0.7f, 0.22f);
                f.textComponent.alignment = TextAnchor.MiddleLeft;
                f.textComponent.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));
                f.navigation = new Navigation { mode = Navigation.Mode.None };
                int n = i;
                f.onEndEdit.AddListener(s => Call(n, s));
                names.Add(f);
                var what = Words(box, 15, TextAnchor.UpperLeft);
                what.color = new Color(0.72f, 0.78f, 0.9f);
                what.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(78f, -62f), new Vector2(-10f, -38f));
                Image Mark(Sprite p, Color c, float right)
                {
                    var m = UiKit.Box(box, "mark", c, p);
                    m.type = Image.Type.Simple;
                    m.raycastTarget = false;
                    m.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(right - 22f, -32f), new Vector2(right, -10f));
                    return m;
                }
                rows.Add((box, look, what, Mark(Pictures.Tick, UiKit.FillColor, -34f), Mark(Pictures.Star, UiKit.Accent, -6f)));
            }
            go = UiKit.Btn(card, "set course", "Set course", 22, UiKit.Accent, UiKit.AccentInk, SetCourse);
            ((RectTransform)go.transform).Place(Vector2.zero, Vector2.right, new Vector2(24f, 20f), new Vector2(-24f, 74f));
            go.navigation = new Navigation { mode = Navigation.Mode.None };
            goText = go.GetComponentInChildren<Text>();
            close = UiKit.Btn(root, "close", "Close", 19, new Color(0.14f, 0.18f, 0.34f, 0.95f), UiKit.Ink, Close);
            ((RectTransform)close.transform).Place(Vector2.one, Vector2.one, new Vector2(-136f, -68f), new Vector2(-30f, -24f));
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            canvas.enabled = false;
        }

        /// How a star's card looks: where, how big, its signs (1 been there, 2 you are there; 1 something won there) and its color.
        public (Vector2 at, float half, Vector2 sign, Color color) CardOf(Star s)
        {
            bool here = s == game.system.star, been = game.space.stars.Contains(s.id), near = here || InReach(s);
            float zoom = Mathf.Pow(120f / high, 0.45f), own = 0.8f + (s.seed % 97) / 97f * 0.6f;
            bool won = game.space.dared.Exists(k => k / 8 == s.id);
            var c = Color.Lerp(s.warm, Color.white, 0.12f);
            c.a = near ? 1f : been ? 0.62f : 0.34f;
            return (Spot(s), (near ? 23f : 17f) * zoom * own * (s == over || s == chosen ? 1.3f : 1f), new Vector2(here ? 2f : been ? 1f : 0f, (won ? 1f : 0f) + 2f * Folk(s)), c);
        }
        /// Who lives there, as far as you know (0 nobody, 1 friendly, 2 careful, 3 proud, 4 pirates or angry with you, 5 somebody, nobody knows who).
        public int Folk(Star s)
        {
            var p = game.peoples.Of(s);
            // (Where you have a town, you are among friends.)
            if (game.worlds.Towns.Any(c => c.key / 8 == s.id)) return 6;
            if (p == null) return 0;
            if (!game.space.heard.Contains(s.id) && !game.space.stars.Contains(s.id)) return InReach(s) ? 5 : 0;
            return game.space.Foe(p) ? 4 : game.space.Mood(p) >= SpaceSave.Friend ? 1 : p.temper == Temper.Pirates ? 2 : (int)p.temper + 1;
        }

        public void Open()
        {
            var here = game.system.star;
            (middle, high) = (Vector2.zero, Most);
            (wantMiddle, wantHigh) = (Flat(here.at), 96f);
            (over, down) = (null, false);
            canvas.enabled = true;
            // (A raid comes first: that star, or the next one on the way to it.)
            var raid = Raided;
            Choose(game.Course ?? (raid != null && raid != here ? InReach(raid) ? raid : stars.NextOn(here, raid, game.space.Reach) : null) ?? here);
            note.text = $"Your engine reaches {game.space.Reach:0.#} light years.   You have been to {(game.space.stars.Count == 1 ? "one star" : game.space.stars.Count + " stars")}.";
            Step(0f);
        }

        public void Close()
        {
            foreach (var n in names) n.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            canvas.enabled = false;
        }

        /// Esc: first out of a name that is being written, then out of the map.
        public void Escape()
        {
            if (Typing) { foreach (var n in names) n.DeactivateInputField(); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }
            else Close();
        }

        // ---------- The card ----------

        public void Choose(Star s)
        {
            chosen = s;
            bool here = s == game.system.star, been = game.space.stars.Contains(s.id);
            title.text = s.id == 0 ? "Your own sun" : s.name;
            int n = stars.CountOf(s);
            about.text = $"{char.ToUpper(s.sort[0])}{s.sort.Substring(1)}  ·  {(here ? "you are here" : $"{Far(s):0.0} light years")}  ·  {(n == 1 ? "one world" : n + " worlds")}";
            var deal = stars.DealOf(s);
            var open = been ? stars.Open(s.id) : null;
            for (int i = 0; i < Rows; i++)
            {
                var r = rows[i];
                r.box.gameObject.SetActive(i < n);
                if (i >= n) continue;
                var p = open?.planets[i];
                names[i].gameObject.SetActive(p != null);
                r.look.SetFloat("_Dark", p != null ? 0f : 1f);
                r.look.SetVector("_Ring", p != null && p.ringTo > 0f ? new Vector4(p.ringFrom, p.ringTo * 0.92f) : Vector4.zero);
                r.about.rectTransform.anchoredPosition = new Vector2(r.about.rectTransform.anchoredPosition.x, p != null ? -50f : -34f);
                r.tick.gameObject.SetActive(p != null && (p.home || game.space.walked.Contains(p.Key)));
                r.won.gameObject.SetActive(p != null && game.space.dared.Contains(p.Key));
                if (p == null) { r.about.text = deal[i].moon ? "A moon nobody has seen" : "A world nobody has seen"; continue; }
                names[i].SetTextWithoutNotify(game.space.NameOf(p));
                names[i].interactable = !p.home;
                var change = game.worlds.Of(p);
                int left = Waking.Can(p) ? Waking.Missing(p, change) : 9;
                r.about.text = p.home ? "home" : p.houses > 0 ? $"your town, {p.houses} houses" : left == 0 ? "awake, room for a town" : change != null ? $"wakes: {4 - left} of 4" : p.About;
                r.look.SetColor("_A", p.low);
                r.look.SetColor("_B", p.mid);
                r.look.SetColor("_C", p.high);
                r.look.SetColor("_Sea", p.sea);
                r.look.SetColor("_Air", p.sky);
                r.look.SetColor("_Cloud", p.cloud);
                r.look.SetColor("_Glow", p.glow);
                r.look.SetVector("_Seed", p.seed);
            }
            var who = Folk(s) >= 5 ? null : Folk(s) == 0 ? null : game.peoples.Of(s);
            string w = Folk(s) == 5 ? "Somebody lives here. Nobody knows who." : who == null ? "" : $"<b>{who.Big}</b> live here: {(game.space.Foe(who) && who.temper != Temper.Pirates ? "angry with you" : game.space.Mood(who) >= SpaceSave.Friend ? "your friends" : who.temper == Temper.Pirates && !game.space.Foe(who) ? "no longer pirates" : People.Word(who.temper))}" + (game.space.With(who).met ? $"\nThey make {Trade.Name(who.makes)}, and want {Trade.Name(who.wants)}." : "");
            bool raided = s == Raided;
            if (raided) w = $"<b>{game.raids.Name}</b> is raided by {game.raids.Who.Those}: " + (game.raids.There ? "they are there." : $"there in {SpaceHud.Clock(game.raids.Now.left)}.");
            if (folk.text != w) folk.text = w;
            folk.color = Folk(s) == 5 || who == null ? new Color(0.78f, 0.84f, 0.95f) : Color.Lerp(People.Light(Folk(s) == 6 ? Temper.Friendly : Folk(s) == 4 ? Temper.Pirates : (Temper)(Folk(s) - 1)), Color.white, 0.45f);
            if (raided) folk.color = new Color(1f, 0.62f, 0.54f);
            float more = w == "" ? 0f : w.Contains("\n") ? 52f : 30f;
            float tall = 96f + n * 66f + 88f + more;
            folk.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(24f, 82f), new Vector2(-16f, 82f + more));
            card.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-410f, -tall * 0.5f), new Vector2(-30f, tall * 0.5f));
            bool set = game.Course == s;
            go.interactable = !here && InReach(s);
            goText.text = here ? "You are here" : !InReach(s) ? "Too far for your engine" : set ? "Fly there" : "Set course";
        }

        void Call(int row, string name)
        {
            if (chosen == null || row >= chosen.planets.Count) return;
            game.space.Call(chosen.planets[row], name);
            names[row].SetTextWithoutNotify(chosen.planets[row].name);
        }

        /// The arrow shows the way there from now on, and Shift leaps.
        public void SetCourse()
        {
            if (chosen == null || chosen == game.system.star || !InReach(chosen)) return;
            game.space.course = chosen.id + 1;
            Close();
        }

        // ---------- The picture ----------

        /// The star at this spot of the picture (from its middle), or none.
        public Star At(Vector2 spot)
        {
            Star best = null;
            float least = 26f;
            foreach (var s in stars.all) { float d = (Spot(s) - spot).magnitude - (InReach(s) ? 5f : 0f); if (d < least) (least, best) = (d, s); }
            return best;
        }

        /// The wheel: nearer to (or away from) this spot.
        public void Zoom(float by, Vector2 spot)
        {
            float to = Mathf.Clamp(wantHigh * Mathf.Pow(0.84f, by), Least, Most);
            wantMiddle += spot / Size.y * (wantHigh - to);
            wantHigh = to;
            Hold();
        }
        void Hold() => wantMiddle = Vector2.ClampMagnitude(wantMiddle, Stars.Wide);

        public void Step(float dt)
        {
            if (!IsOpen) return;
            float k = dt <= 0f ? 0f : 1f - Mathf.Exp(-9f * dt);
            (middle, high) = (Vector2.Lerp(middle, wantMiddle, k), Mathf.Lerp(high, wantHigh, k));
            sky.SetVector("_View", new Vector4(middle.x, middle.y, high, Size.x / Mathf.Max(1f, Size.y)));
            var here = Flat(game.system.star.at);
            sky.SetVector("_Here", new Vector4(here.x, here.y, game.space.Reach, 0f));
            var c = game.Course;
            sky.SetVector("_Course", c != null ? new Vector4(c.at.x, c.at.z, 1f, 0f) : Vector4.zero);
            cards.SetVerticesDirty();
            // The names: of the one you point at, and of all in reach once there is room for them.
            int n = 0;
            void Name(Star s, bool strong)
            {
                if (n >= labels.Count) return;
                var t = labels[n++];
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                string w = s.id == 0 ? "Home" : s.name;
                if (t.text != w) t.text = w;
                t.color = strong ? UiKit.Ink : new Color(0.75f, 0.82f, 0.95f, Mathf.InverseLerp(125f, 95f, high) * 0.9f);
                t.rectTransform.anchoredPosition = Spot(s) - Vector2.up * (CardOf(s).half * 0.45f + 14f);
            }
            if (over != null) Name(over, true);
            if (chosen != null && chosen != over) Name(chosen, true);
            var raid = Raided;
            if (alarm.gameObject.activeSelf != (raid != null)) alarm.gameObject.SetActive(raid != null);
            if (raid != null)
            {
                if (raid != over && raid != chosen) Name(raid, true);
                float beat = Mathf.Sin(Time.unscaledTime * 5f);
                // (Out of the picture, it points there from the edge.)
                var at = Spot(raid);
                var most = Size * 0.5f - new Vector2(60f, 90f);
                var edge = new Vector2(Mathf.Clamp(at.x, -most.x, most.x), Mathf.Clamp(at.y, -most.y, most.y));
                bool far = (at - edge).sqrMagnitude > 1f;
                alarm.localRotation = Quaternion.Euler(0f, 0f, far ? Vector2.SignedAngle(Vector2.up, at - edge) : 180f);
                alarm.anchoredPosition = far ? edge + (at - edge).normalized * 3f * beat : at + Vector2.up * ((raid == chosen ? 58f : 32f) + 3f * beat);
                alarm.localScale = Vector3.one * (1f + 0.12f * beat);
            }
            if (high < 125f) foreach (var s in stars.all) if (s != over && s != chosen && s != raid && (s == game.system.star || InReach(s))) Name(s, false);
            for (int i = n; i < labels.Count; i++) if (labels[i].gameObject.activeSelf) labels[i].gameObject.SetActive(false);
            if (chosen != null) hand.anchoredPosition = Spot(chosen) + Vector2.up * (28f + 3f * Mathf.Sin(Time.unscaledTime * 3.5f));
        }

        public void ReadInput()
        {
            var kb = Keyboard.current;
            if (kb != null && !Typing)
            {
                if (kb.mKey.wasPressedThisFrame) { Close(); return; }
                var go_ = new Vector2((kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f), (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f));
                if (go_ != Vector2.zero) { wantMiddle += go_ * (wantHigh * 0.7f * Time.unscaledDeltaTime); Hold(); }
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, mouse.position.ReadValue(), canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var spot);
            bool onCard = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            over = onCard || dragged ? null : At(spot);
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f && !onCard) Zoom(Mathf.Sign(wheel), spot);
            if (mouse.leftButton.wasPressedThisFrame && !onCard) (down, dragged, downAt, lastAt) = (true, false, spot, spot);
            if (down && mouse.leftButton.isPressed)
            {
                if ((spot - downAt).magnitude > 7f) dragged = true;
                if (dragged) { var by = (spot - lastAt) / Size.y * high; wantMiddle -= by; Hold(); middle = wantMiddle; }
                lastAt = spot;
            }
            if (down && !mouse.leftButton.isPressed)
            {
                if (!dragged && At(spot) is Star s) Choose(s);
                down = dragged = false;
            }
        }

        void OnDestroy()
        {
            foreach (var m in new[] { sky, dots }) if (m != null) CellAssets.Kill(m);
            foreach (var r in rows) if (r.look != null) CellAssets.Kill(r.look);
        }
    }
}

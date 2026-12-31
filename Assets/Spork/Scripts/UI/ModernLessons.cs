using System.Linq;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The first lessons of the modern war stage: one small thing at a time, on a card under your city's name, with an arrow at
    /// what to click. Each goes on by itself when it was done. Enter skips them all.
    public class ModernLessons
    {
        public enum Lesson { Look, Pick, Send, Home, Shop, Yard, Second, Ready }
        public const int Count = 8;
        /// How long "Well done!" stays, and the last card.
        public const float Cheer = 1.1f, ReadyFor = 18f;
        public const float Wide = 340f, High = 128f;

        readonly ModernWarGame game;
        readonly RectTransform root, card, arrow;
        readonly Text title, words;
        readonly Image[] dots = new Image[Count];
        float cheer, age, clock;

        // What it was like when the lesson began.
        Vector3 focus;
        float yaw, distance;
        int sent, homes, shops, had;

        public Lesson At { get; private set; }
        public bool On { get; private set; }
        public bool Showing => card.gameObject.activeSelf;
        public bool Cheering => cheer > 0f;
        public string Title => title.text;
        public string Words => words.text;
        public bool Pointing => arrow.gameObject.activeSelf;
        public Vector2 ArrowAt => arrow.anchoredPosition;
        public float LowestY => card.offsetMin.y;

        public ModernLessons(ModernWarGame g, Transform canvas)
        {
            game = g;
            root = (RectTransform)canvas;
            var box = UiKit.Box(canvas, "Lessons", new Color(0.1f, 0.05f, 0.08f, 0.86f), UiKit.Round);
            card = box.rectTransform;
            title = UiKit.Label(card, "", 20, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            title.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(16f, -38f), new Vector2(-12f, -10f));
            words = UiKit.Label(card, "", 17, UiKit.Ink, TextAnchor.UpperLeft);
            words.supportRichText = true;
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.verticalOverflow = VerticalWrapMode.Overflow;
            words.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(16f, -100f), new Vector2(-12f, -40f));
            for (int i = 0; i < Count; i++)
            {
                dots[i] = UiKit.Box(card, "step " + i, UiKit.Well, UiKit.Circle);
                dots[i].type = Image.Type.Simple;
                dots[i].rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(16f + i * 16f, 10f), new Vector2(26f + i * 16f, 20f));
            }
            var skip = UiKit.Label(card, "<b>Enter</b>  skip", 14, UiKit.Ink, TextAnchor.LowerRight);
            skip.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(150f, 7f), new Vector2(-12f, 27f));

            var a = UiKit.Box(canvas, "Lesson arrow", UiKit.Accent, Pictures.Pointer);
            a.type = Image.Type.Simple;
            var edge = a.gameObject.AddComponent<Outline>();
            edge.effectColor = UiKit.AccentInk;
            edge.effectDistance = new Vector2(2f, -2f);
            arrow = a.rectTransform;
            arrow.anchorMin = arrow.anchorMax = Vector2.one * 0.5f;
            arrow.sizeDelta = Vector2.one * 48f;
            foreach (var g_ in card.GetComponentsInChildren<Graphic>(true).Append(a)) g_.raycastTarget = false;
            arrow.gameObject.SetActive(false);
            card.gameObject.SetActive(false);
        }

        // ---------- Going on ----------

        public void Begin(int from = 0)
        {
            On = true;
            Go((Lesson)Mathf.Clamp(from, 0, Count - 1));
        }

        public void End()
        {
            if (!On) return;
            On = false;
            cheer = 0f;
            game.data.modern.lesson = 0;
            card.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
            game.autoSave.Soon();
        }

        void Go(Lesson to)
        {
            // (What can't be done now, or was done long ago, isn't asked for.)
            while (to < Lesson.Ready && Needless(to)) to++;
            At = to;
            game.data.modern.lesson = (int)to + 1;
            cheer = age = 0f;
            (focus, yaw, distance) = (game.view.wantFocus, game.view.wantYaw, game.view.wantDistance);
            sent = game.orders.sent;
            homes = game.city.Count(CityKind.Home);
            shops = game.city.Count(CityKind.Workshop);
            had = Vehicles;
            for (int i = 0; i < Count; i++) dots[i].color = i < (int)to ? UiKit.FillColor : i == (int)to ? UiKit.Accent : new Color(1f, 1f, 1f, 0.22f);
            Show();
        }

        int Vehicles => game.fleet.yours.Count(v => v.Alive && v.Land);
        City.Building Yard => game.city.buildings.Find(b => b.kind == CityKind.Yard);

        bool Needless(Lesson l) => l switch
        {
            Lesson.Pick or Lesson.Send => Vehicles == 0,
            Lesson.Yard => Yard != null,
            _ => false,
        };

        bool Done => At switch
        {
            Lesson.Look => (game.view.wantFocus - focus).magnitude > 6f || Mathf.Abs(game.view.wantDistance - distance) > 6f || Mathf.Abs(game.view.wantYaw - yaw) > 25f,
            Lesson.Pick => game.orders.picked.Count > 0,
            Lesson.Send => game.orders.sent > sent,
            Lesson.Home => game.city.Count(CityKind.Home) > homes,
            Lesson.Shop => game.city.Count(CityKind.Workshop) > shops,
            Lesson.Yard => Yard != null,
            Lesson.Second => Vehicles > had,
            _ => false,
        };

        /// What it says now, and the button that is to be pressed next. (Some lessons take a few clicks: it says which is next.)
        (string title, string words, Component press) Say()
        {
            var bar = game.hud.bar;
            (string, Component) Put(CityKind k, string why)
            {
                string name = CityBuildings.Of(k).name.ToLowerInvariant();
                int price = game.data.modern.House(k)?.Chosen?.Numbers().price ?? CityBuildings.Of(k).price;
                if (game.city.streets.all.Count == 0) return game.tools.tool == CityTools.Tool.Street ? ("First a street: hold the left button on the square, and pull it outwards.", null) : ("First a street. Press <b>Street</b> at the bottom.", bar.street);
                if (game.Shells < price) return ($"You need {price - Mathf.FloorToInt(game.Shells)} more shells for a {name}. Your city brings you some every second.", null);
                if (game.tools.tool == CityTools.Tool.Build && game.tools.kind == k) return ($"Click beside a street. The {name} is green where it can stand.", null);
                return bar.BuildingsOpen ? ($"Click on the {name}. {why}", bar.CardOf(k)) : ($"Press <b>Buildings</b> at the bottom. {why}", bar.buildings);
            }
            switch (At)
            {
                case Lesson.Look: return ("Look around", "Hold <b>W A S D</b> to move, and <b>Q</b> or <b>E</b> to turn. Roll the mouse wheel to go nearer or further off.", null);
                case Lesson.Pick: return ("Your vehicle", "There it stands, just as you drew it. <b>Click</b> on it to pick it.", null);
                case Lesson.Send: return ("Send it", game.orders.picked.Count == 0 ? "<b>Click</b> on your vehicle first." : "Now <b>right click</b> on the ground where it should go.", null);
                case Lesson.Home: { var (w, b) = Put(CityKind.Home, "People need a place to live."); return ("Put down a home", w, b); }
                case Lesson.Shop: { var (w, b) = Put(CityKind.Workshop, "It makes shells, but it is noisy."); return ("And a workshop", w, b); }
                case Lesson.Yard: { var (w, b) = Put(CityKind.Yard, "It builds vehicles."); return ("A vehicle yard", w, b); }
                case Lesson.Second:
                {
                    string t = "A second vehicle";
                    if (game.fleet.jobs.Exists(j => j.design.kind == 0)) return (t, "Your yard is building it. It drives out by itself.", null);
                    if (Yard == null || !Yard.Done) return (t, "The yard is still being built. Look around meanwhile!", null);
                    if (!bar.VehiclesOpen) return (t, "Press <b>Vehicles</b> at the bottom.", bar.vehicles);
                    var book = game.data.modern.book;
                    int best = book.FindIndex(d => game.fleet.Wrong(d) == null);
                    return best < 0 ? (t, game.fleet.Wrong(book[0]) ?? "", null) : (t, "Click on a design, and your yard builds it. <b>Change</b> lets you draw on it.", bar.PageOf(best));
                }
                default: return ("You're ready!", "The <b>golden line</b> at the top always says what comes next. Press <b>M</b> to see the whole sea.", null);
            }
        }

        Component press;

        void Show()
        {
            string t, w;
            (t, w, press) = Say();
            if (Cheering) t = "Well done!";
            if (title.text != t) title.text = t;
            if (words.text != w) words.text = w;
        }

        public bool Skips => UnityEngine.InputSystem.Keyboard.current != null && (UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame || UnityEngine.InputSystem.Keyboard.current.numpadEnterKey.wasPressedThisFrame);

        /// below: how far down what stands over it reaches.
        public void Step(float dt, float below)
        {
            // (Not over the map or the pause panel; and with the city lost there is no time for lessons.)
            bool shows = On && !game.Paused && !game.map.IsOpen && game.city.owner == 0;
            if (card.gameObject.activeSelf != shows) card.gameObject.SetActive(shows);
            if (!shows) { if (arrow.gameObject.activeSelf) arrow.gameObject.SetActive(false); return; }
            card.Place(Vector2.up, Vector2.up, new Vector2(16f, below - 8f - High), new Vector2(16f + Wide, below - 8f));
            if (Skips) { End(); return; }
            clock += dt;
            age += dt;
            if (Cheering) { if ((cheer -= dt) <= 0f) { cheer = 0f; Go(At + 1); } }
            else if (Done) cheer = Cheer;
            else if (At == Lesson.Ready && age > ReadyFor) { End(); return; }
            Show();
            Point();
        }

        // ---------- The arrow ----------

        void Point()
        {
            Vector2? at = null;
            var from = Vector2.up;
            var size = root.rect.size;
            if (!Cheering && press != null && press.gameObject.activeInHierarchy)
            {
                var rt = (RectTransform)press.transform;
                var top = root.InverseTransformPoint(rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.yMax)));
                at = (Vector2)top - root.rect.center;
            }
            else if (!Cheering && (At == Lesson.Pick || At == Lesson.Send && game.orders.picked.Count == 0) && game.fleet.yours.Find(v => v.Alive && v.Land) is Vehicle first)
            {
                var v = game.cam.WorldToViewportPoint(first.at + Vector3.up * 2.4f);
                var where = new Vector2((v.x - 0.5f) * size.x, (v.y - 0.5f) * size.y);
                var most = size * 0.5f - new Vector2(80f, 120f);
                // (Out of view: at the edge of the screen, on that side.)
                if (v.z < 0f || Mathf.Abs(where.x) > most.x || Mathf.Abs(where.y) > most.y)
                {
                    if (v.z < 0f) where = -where;
                    where *= Mathf.Min(most.x / Mathf.Max(1f, Mathf.Abs(where.x)), most.y / Mathf.Max(1f, Mathf.Abs(where.y)));
                    from = -where.normalized;
                }
                at = where;
            }
            if (arrow.gameObject.activeSelf != at.HasValue) arrow.gameObject.SetActive(at.HasValue);
            if (!at.HasValue) return;
            arrow.SetAsLastSibling();
            arrow.anchoredPosition = at.Value + from * (32f + 8f * Mathf.Abs(Mathf.Sin(clock * 4f)));
            // (The picture points up.)
            arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-from.y, -from.x) * Mathf.Rad2Deg - 90f);
        }
    }
}

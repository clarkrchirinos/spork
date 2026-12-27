using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The bar at the bottom of the modern war stage: Street, Buildings, Vehicles and Take away. Buildings and Vehicles open a row of cards above it; one
    /// line above that says what can be done just now. And at the top left the city's name, its face and its shells.
    public class CityBar
    {
        class Card { public CityKind kind; public Button button, design; public Image picture; public Text price, count; public PointerOver over, overDesign; public string shown; }
        /// A page of the book of designs.
        class Page { public Button button, change; public Image picture, shell; public Text name, price, plus; public PointerOver over, overChange; }
        /// Beside the designs: land vehicles or boats.
        readonly Button[] tabs = new Button[3];
        const float TabWide = 96f;
        int kind;
        readonly Dictionary<string, Sprite> photos = new Dictionary<string, Sprite>();

        const float Wide = 172f, High = 54f, Gap = 8f, CardWide = 138f, Narrow = 121f, CardHigh = 176f;
        static readonly Color Sky = new Color(0.35f, 0.62f, 0.68f), Dark = new Color(0.3f, 0.19f, 0.12f), Short = new Color(1f, 0.5f, 0.43f);

        readonly ModernWarGame game;
        public readonly Button street, buildings, vehicles, take, stop, mend;
        readonly RectTransform row, shelf, hintBox, panel, whyBox;
        readonly Text hint, title, shells, why;
        readonly Image face;
        readonly PointerOver overPanel;
        readonly List<Card> cards = new List<Card>();
        readonly List<Page> pages = new List<Page>();
        readonly RectTransform pulled;

        int shownFace = -1;

        /// How far down the panel at the top left reaches.
        public float LowestY => whyBox.gameObject.activeSelf ? whyBox.offsetMin.y : panel.offsetMin.y;
        public bool CardsOpen => BuildingsOpen || VehiclesOpen;
        public bool BuildingsOpen => row.gameObject.activeSelf;
        public bool VehiclesOpen => shelf.gameObject.activeSelf;
        public Button PageOf(int i) => pages[i].button;
        public Button TabOf(int of) => tabs[of];
        public Button ChangeOf(int i) => pages[i].change;
        public Button CardOf(CityKind k) => cards.Find(c => c.kind == k).button;
        public Button DesignOf(CityKind k) => cards.Find(c => c.kind == k).design;
        public string Hint => hintBox.gameObject.activeSelf ? hint.text : "";
        public string ShellWords => shells.text;
        public int Face => shownFace;

        static readonly Vector2 Low = new Vector2(0.5f, 0f);

        public CityBar(ModernWarGame g, Transform canvas)
        {
            game = g;
            Button Bar(int i, string words, UnityEngine.Events.UnityAction click)
            {
                var b = UiKit.Btn(canvas, words, words, 20, UiKit.ButtonBg, UiKit.Ink, click);
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                float x = (i - 1.5f) * (Wide + Gap) + Gap * 0.5f;
                ((RectTransform)b.transform).Place(Low, Low, new Vector2(x, 14f), new Vector2(x + Wide, 14f + High));
                return b;
            }
            street = Bar(0, "Street", () => Press(CityTools.Tool.Street));
            buildings = Bar(1, "Buildings", OpenCards);
            vehicles = Bar(2, "Vehicles", () => { if (VehiclesOpen) CloseCards(); else OpenVehicles(); });
            take = Bar(3, "Take away", () => Press(CityTools.Tool.Take));

            var kinds = CityBuildings.Shown.Append(CityKind.Hall).ToArray();
            float wide = kinds.Length * (Narrow + Gap) + Gap;
            row = UiKit.Box(canvas, "Cards", UiKit.Panel, UiKit.Round).rectTransform.Place(Low, Low, new Vector2(-wide * 0.5f, 78f), new Vector2(wide * 0.5f, 78f + CardHigh + Gap * 2f));
            for (int i = 0; i < kinds.Length; i++) Make(kinds[i], Gap + i * (Narrow + Gap));
            row.gameObject.SetActive(false);
            wide = Design.Book * (CardWide + Gap) + Gap;
            shelf = UiKit.Box(canvas, "Vehicle cards", UiKit.Panel, UiKit.Round).rectTransform.Place(Low, Low, new Vector2(-wide * 0.5f, 78f), new Vector2(wide * 0.5f, 78f + CardHigh + Gap * 2f));
            for (int i = 0; i < Design.Book; i++) MakePage(i, TabWide + Gap * 2f + i * (CardWide + Gap));
            for (int i = 0; i < tabs.Length; i++)
            {
                int of = i;
                tabs[i] = UiKit.Btn(shelf, "tab " + i, i == 0 ? "On land" : i == 1 ? "Boats" : "In the air", 18, UiKit.ButtonBg, UiKit.Ink, () => OpenVehicles(of));
                tabs[i].navigation = new Navigation { mode = Navigation.Mode.None };
                Put(tabs[i], Gap, Gap + i * (CardHigh + Gap) / tabs.Length, TabWide, (CardHigh + Gap) / tabs.Length - Gap);
            }
            shelf.gameObject.SetActive(false);
            Button Order(string words, float x0, float x1, UnityEngine.Events.UnityAction click)
            {
                var b = UiKit.Btn(canvas, words, words, 18, UiKit.ButtonBg, UiKit.Ink, click);
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                ((RectTransform)b.transform).Place(Low, Low, new Vector2(x0, 116f), new Vector2(x1, 156f));
                return b;
            }
            stop = Order("Stop", -160f, -56f, () => game.orders.Stop());
            mend = Order("Go home and mend", -48f, 160f, () => game.orders.Mend());
            // The box that is pulled round vehicles.
            var frame = UiKit.Box(canvas, "Pulled box", new Color(1f, 0.85f, 0.45f, 0.16f), UiKit.Round);
            frame.raycastTarget = false;
            var edge = frame.gameObject.AddComponent<Outline>();
            (edge.effectColor, edge.effectDistance) = (new Color(1f, 0.85f, 0.45f, 0.8f), new Vector2(1.5f, 1.5f));
            pulled = frame.rectTransform;
            pulled.gameObject.SetActive(false);

            var box = UiKit.Box(canvas, "Hint", new Color(0.1f, 0.05f, 0.08f, 0.8f), UiKit.Round);
            box.raycastTarget = false;
            hintBox = box.rectTransform;
            hint = UiKit.Label(hintBox, "", 18, UiKit.Ink, TextAnchor.MiddleCenter);
            hint.raycastTarget = false;
            hint.rectTransform.Fill();

            var p = UiKit.Box(canvas, "City", UiKit.Panel, UiKit.Round);
            panel = p.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(16f, -90f), new Vector2(356f, -14f));
            overPanel = p.gameObject.AddComponent<PointerOver>();
            face = Picture(panel, null);
            Put(face, 10f, 8f, 60f, 60f);
            title = UiKit.Label(panel, "", 21, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(title, 82f, 8f, 252f, 30f);
            var shell = Picture(panel, Pictures.Of(Good.Shell));
            Put(shell, 80f, 39f, 28f, 28f);
            shells = UiKit.Label(panel, "", 19, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            shells.supportRichText = true;
            Put(shells, 113f, 38f, 222f, 30f);
            foreach (var t in new Graphic[] { title, shells }) t.raycastTarget = false;
            var w = UiKit.Box(canvas, "Why", new Color(0.1f, 0.05f, 0.08f, 0.85f), UiKit.Round);
            w.raycastTarget = false;
            whyBox = w.rectTransform;
            why = UiKit.Label(whyBox, "", 16, UiKit.Ink, TextAnchor.UpperLeft);
            why.horizontalOverflow = HorizontalWrapMode.Wrap;
            why.verticalOverflow = VerticalWrapMode.Overflow;
            why.raycastTarget = false;
            whyBox.gameObject.SetActive(false);
        }

        static RectTransform Put(Component c, float x, float y, float w, float h) => ((RectTransform)c.transform).Place(Vector2.up, Vector2.up, new Vector2(x, -y - h), new Vector2(x + w, -y));

        static Image Picture(Transform parent, Sprite s)
        {
            var i = UiKit.Box(parent, "picture", Color.white, s);
            i.type = Image.Type.Simple;
            i.preserveAspect = true;
            i.raycastTarget = false;
            return i;
        }

        void Make(CityKind kind, float x)
        {
            var info = CityBuildings.Of(kind);
            var c = new Card { kind = kind };
            c.button = UiKit.Btn(row, info.name, "", 16, UiKit.ButtonBg, UiKit.Ink, () => { if (kind == CityKind.Hall) { if (game.NewHall() == null) CloseCards(); return; } CloseCards(); game.tools.Pick(CityTools.Tool.Build, kind); });
            c.button.navigation = new Navigation { mode = Navigation.Mode.None };
            c.over = c.button.gameObject.AddComponent<PointerOver>();
            Put(c.button, x, Gap, Narrow, CardHigh);
            var well = UiKit.Box(c.button.transform, "well", Sky, UiKit.Round);
            well.raycastTarget = false;
            Put(well, 9f, 9f, Narrow - 18f, 102f);
            well.gameObject.AddComponent<Mask>();
            c.picture = Picture(well.transform, null);
            c.picture.preserveAspect = false;
            c.picture.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-62f, -62f), new Vector2(62f, 62f));
            Text Say(string words, int size, Color ink, TextAnchor anchor, FontStyle style, float px, float py, float pw)
            {
                var t = UiKit.Label(c.button.transform, words, size, ink, anchor, style);
                t.raycastTarget = false;
                Put(t, px, py, pw, 26f);
                return t;
            }
            Say(info.name, 17, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, 2f, 113f, Narrow - 4f);
            Put(Picture(c.button.transform, Pictures.Of(Good.Shell)), 12f, 142f, 24f, 24f);
            c.price = Say(info.price.ToString(), 17, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold, 39f, 141f, 40f);
            c.count = Say("", 14, UiKit.Muted, TextAnchor.MiddleRight, FontStyle.Normal, 62f, 141f, Narrow - 72f);
            cards.Add(c);
            if (!HouseDesign.Can(kind)) return;
            c.design = UiKit.Btn(c.button.transform, "Design", "Design", 14, UiKit.Panel, UiKit.Ink, () => game.OpenHouseMaker(kind));
            c.design.navigation = new Navigation { mode = Navigation.Mode.None };
            c.overDesign = c.design.gameObject.AddComponent<PointerOver>();
            Put(c.design, Narrow - 71f, 11f, 60f, 28f);
        }

        void MakePage(int n, float x)
        {
            var c = new Page();
            c.button = UiKit.Btn(shelf, "page " + n, "", 16, UiKit.ButtonBg, UiKit.Ink, () => { if (n >= Book.Count || Book[n].Missing() != null) game.OpenMaker(n, kind); else game.fleet.Build(Book[n]); });
            c.button.navigation = new Navigation { mode = Navigation.Mode.None };
            c.over = c.button.gameObject.AddComponent<PointerOver>();
            Put(c.button, x, Gap, CardWide, CardHigh);
            var well = UiKit.Box(c.button.transform, "well", Sky, UiKit.Round);
            well.raycastTarget = false;
            Put(well, 9f, 9f, CardWide - 18f, 96f);
            well.gameObject.AddComponent<Mask>();
            c.picture = Picture(well.transform, null);
            c.picture.preserveAspect = false;
            c.picture.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-60f, -60f), new Vector2(60f, 60f));
            Text Say(int size, TextAnchor anchor, float px, float py, float pw)
            {
                var t = UiKit.Label(c.button.transform, "", size, UiKit.Ink, anchor, FontStyle.Bold);
                t.raycastTarget = false;
                Put(t, px, py, pw, 26f);
                return t;
            }
            c.plus = UiKit.Label(well.transform, "+", 64, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            c.plus.raycastTarget = false;
            c.plus.rectTransform.Fill();
            c.name = Say(17, TextAnchor.MiddleCenter, 2f, 107f, CardWide - 4f);
            c.shell = Picture(c.button.transform, Pictures.Of(Good.Shell));
            Put(c.shell, 6f, 142f, 22f, 22f);
            c.price = Say(16, TextAnchor.MiddleLeft, 30f, 140f, 38f);
            c.price.horizontalOverflow = HorizontalWrapMode.Overflow;
            c.change = UiKit.Btn(c.button.transform, "Change", "Change", 14, UiKit.Panel, UiKit.Ink, () => game.OpenMaker(n, kind));
            c.change.navigation = new Navigation { mode = Navigation.Mode.None };
            c.overChange = c.change.gameObject.AddComponent<PointerOver>();
            Put(c.change, CardWide - 70f, 137f, 62f, 32f);
            pages.Add(c);
        }

        List<Design> Book => game.data.modern.Book(kind);

        /// The row with your designs (of: 0 on land, 1 boats, 2 aircraft, -1 those that were open last).
        public void OpenVehicles(int of = -1)
        {
            CloseCards();
            if (of >= 0) kind = of;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].image.color = i == kind ? UiKit.Accent : UiKit.ButtonBg;
                tabs[i].GetComponentInChildren<Text>().color = i == kind ? UiKit.AccentInk : UiKit.Ink;
            }
            game.tools.Cancel();
            for (int i = 0; i < pages.Count; i++)
            {
                var p = pages[i];
                bool there = i < Book.Count;
                p.button.gameObject.SetActive(i <= Book.Count);
                p.picture.gameObject.SetActive(there);
                p.plus.gameObject.SetActive(!there);
                p.change.gameObject.SetActive(there);
                p.shell.gameObject.SetActive(there);
                Set(p.name, there ? Book[i].name : "Design a new one");
                p.name.fontSize = there ? 17 : 14;
                string key = there ? JsonUtility.ToJson(Book[i]) : null;
                if (!there) continue;
                if (!photos.TryGetValue(key, out var photo)) photos[key] = photo = Photo(Book[i]);
                p.picture.sprite = photo;
            }
            // (Pictures of what a design once looked like are thrown away.)
            if (photos.Count > tabs.Length * Design.Book + 6)
            {
                var keep = new HashSet<string>();
                for (int of_ = 0; of_ < tabs.Length; of_++) foreach (var d in game.data.modern.Book(of_)) keep.Add(JsonUtility.ToJson(d));
                foreach (var old in new List<string>(photos.Keys)) if (!keep.Contains(old)) { Forget(photos[old]); photos.Remove(old); }
            }
            float wide = TabWide + Gap + Mathf.Min(pages.Count, Book.Count + 1) * (CardWide + Gap) + Gap;
            shelf.Place(Low, Low, new Vector2(-wide * 0.5f, 78f), new Vector2(wide * 0.5f, 78f + CardHigh + Gap * 2f));
            shelf.gameObject.SetActive(true);
            Step();
        }

        static void Forget(Sprite s) { if (s == null) return; CellAssets.Kill(s.texture); CellAssets.Kill(s); }

        void Press(CityTools.Tool t)
        {
            CloseCards();
            if (game.tools.tool == t) game.tools.Cancel(); else game.tools.Pick(t);
        }

        void OpenCards() { if (BuildingsOpen) CloseCards(); else OpenBuildings(); }

        /// The row with what can be built, as it looks in your books now.
        public void OpenBuildings()
        {
            CloseCards();
            game.tools.Cancel();
            foreach (var c in cards)
            {
                var d = game.data.modern.House(c.kind)?.Chosen;
                string now = d == null ? "" : JsonUtility.ToJson(d);
                if (c.shown == now) continue;
                c.shown = now;
                Forget(c.picture.sprite);
                c.picture.sprite = Photo(c.kind, d);
            }
            row.gameObject.SetActive(true);
            Step();
        }

        public void CloseCards()
        {
            row.gameObject.SetActive(false);
            shelf.gameObject.SetActive(false);
            foreach (var c in cards) { c.over.over = false; if (c.overDesign != null) c.overDesign.over = false; }
            foreach (var p in pages) p.over.over = p.overChange.over = false;
        }

        /// 12,345, and from a million on 1.23 million: there is not much room.
        static string Many(int n) => n < 1000000 ? n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : (n / 10000 / 100f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "M";

        static void Set(Text t, string words) { if (t.text != words) t.text = words; }

        public void Step()
        {
            var city = game.Here;
            int feels = CityMoney.Feeling(city.content), now = Mathf.FloorToInt(game.Shells);
            if (feels != shownFace) { shownFace = feels; face.sprite = Pictures.Face(feels); }
            int held = game.towns.Held.Count();
            Set(title, city.name);
            Set(shells, $"{Many(now)}  <size=15><color=#{ColorUtility.ToHtmlStringRGB(UiKit.Muted)}>+{Many(game.ShellsASecond())} {(held > 1 || held > 0 && game.city.owner != 0 ? $"/ s  ·  {held} {(held == 1 ? "city" : "cities")}" : "a second")}</color></size>");
            string say = game.tools.tool == CityTools.Tool.None ? game.orders.Words() : game.tools.Words();
            // (Nothing can be built in a city that somebody else has.)
            bool mine = city.owner == 0;
            foreach (var b in new[] { street, buildings, take }) b.interactable = mine;
            if (!mine && say.Length == 0 && !CardsOpen) say = $"The {game.pretend.peoples[city.owner]} have your city. Break its gate, and stay until your flag is up.";
            Color ink = game.tools.wrong != null ? Short : UiKit.Ink;
            if (VehiclesOpen) say = Pages(now, ref ink);
            if (BuildingsOpen)
            {
                say = "What shall we build?";
                foreach (var c in cards)
                {
                    var info = CityBuildings.Of(c.kind);
                    int have = city.Count(c.kind);
                    var d = game.data.modern.House(c.kind)?.Chosen;
                    int price = d?.Numbers().price ?? (c.kind == CityKind.Hall ? HouseDesign.Price(c.kind) : info.price);
                    Set(c.price, price.ToString());
                    if (c.design != null && c.overDesign.over) say = c.kind == CityKind.Hall ? "Design a hall of your own. Then press its card, and it is built in the place of the old one." : $"Design how it looks. What stands already stays as it is.";
                    if (c.kind == CityKind.Hall)
                    {
                        string not = game.NewHall(true);
                        Set(c.count, "anew");
                        c.price.color = now >= price ? UiKit.Ink : Short;
                        c.button.image.color = not == null ? UiKit.ButtonBg : Dark;
                        if (c.over.over && !c.overDesign.over) say = not ?? $"{info.does} {price} shells.";
                        continue;
                    }
                    bool can = have < info.most && now >= price;
                    Set(c.count, have >= info.most ? info.most == 1 ? "built" : "all built" : info.most == 1 ? "" : $"{have} of {info.most}");
                    c.price.color = now >= price ? UiKit.Ink : Short;
                    c.button.image.color = can ? UiKit.ButtonBg : Dark;
                    c.button.interactable = have < info.most;
                    if (c.over.over && (c.overDesign == null || !c.overDesign.over)) say = d != null ? $"{d.name}. {info.does}" : info.does;
                }
            }
            street.image.color = game.tools.tool == CityTools.Tool.Street ? UiKit.Accent : UiKit.ButtonBg;
            buildings.image.color = BuildingsOpen || game.tools.tool == CityTools.Tool.Build ? UiKit.Accent : UiKit.ButtonBg;
            take.image.color = game.tools.tool == CityTools.Tool.Take ? UiKit.Accent : UiKit.ButtonBg;
            vehicles.image.color = VehiclesOpen ? UiKit.Accent : UiKit.ButtonBg;
            var jobs = game.fleet.jobs;
            Set(vehicles.GetComponentInChildren<Text>(), jobs.Count == 0 ? "Vehicles" : $"Vehicles  ({Mathf.CeilToInt(jobs[0].left)} s" + (jobs.Count > 1 ? $", {jobs.Count})" : ")"));
            bool some = game.orders.picked.Count > 0 && !CardsOpen;
            if (stop.gameObject.activeSelf != some) { stop.gameObject.SetActive(some); mend.gameObject.SetActive(some); }
            Pull();
            if (hintBox.gameObject.activeSelf != say.Length > 0) hintBox.gameObject.SetActive(say.Length > 0);
            if (say.Length > 0)
            {
                Set(hint, say);
                hint.color = ink;
                float half = hint.preferredWidth * 0.5f + 20f, low = CardsOpen ? 78f + CardHigh + Gap * 2f + 6f : 76f;
                hintBox.Place(Low, Low, new Vector2(-half, low), new Vector2(half, low + 34f));
            }
            bool ask = overPanel.over;
            if (whyBox.gameObject.activeSelf != ask) whyBox.gameObject.SetActive(ask);
            if (!ask) return;
            Set(why, city.owner != 0 ? $"The {game.pretend.peoples[city.owner]} have it now." : (city.old != null ? $"The {game.pretend.peoples[city.old.first]} built this city. They are {CityMoney.Feels[feels].ToLower()}. Homes and joy places make them happier." : CityMoney.Why(city)) + (held > 1 ? "\nYour cities: " + string.Join(", ", game.towns.Held.Select(t => $"{(t.First ? "the first" : t.place.called)} (+{Many(t.whole ? t.city.ShellsASecond() : t.ShellsASecond)}, {CityMoney.Feels[CityMoney.Feeling(t.whole ? t.city.content : t.content)].ToLower()})")) + "." : ""));
            why.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(12f, -200f), new Vector2(328f, -8f));
            whyBox.Place(Vector2.up, Vector2.up, new Vector2(16f, -96f - why.preferredHeight - 16f), new Vector2(356f, -96f));
        }

        /// What the cards of the designs say.
        string Pages(int now, ref Color ink)
        {
            var fleet = game.fleet;
            string say = kind == 2 ? $"Which one shall the airfield build?   You have {fleet.Have(2)} of {Fleet.MostAir} aircraft." : kind == 1 ? $"Which one shall the harbor build?   You have {fleet.Have(1)} of {Fleet.MostBoats} boats." : $"Which one shall the yard build?   {fleet.Have(0)} of {fleet.Crews} crews have one.";
            string trouble = fleet.Maker(kind) == null ? fleet.Wrong(Book[0]) : null;
            if (trouble != null) (say, ink) = (trouble, Short);
            for (int i = 0; i < pages.Count; i++)
            {
                var p = pages[i];
                if (i >= Book.Count) { Set(p.price, ""); if (p.over.over) (say, ink) = (kind == 2 ? "Design an aircraft of your own." : kind == 1 ? "Design a boat of your own." : "Design a vehicle of your own.", UiKit.Ink); continue; }
                string wrong = fleet.Wrong(Book[i]);
                int price = Book[i].Numbers().price;
                Set(p.price, price.ToString());
                p.price.color = now >= price ? UiKit.Ink : Short;
                p.button.image.color = wrong == null ? UiKit.ButtonBg : Dark;
                if (p.overChange.over) (say, ink) = ("Change how it looks and what it can do.", UiKit.Ink);
                else if (p.over.over && Book[i].Missing() is string need) (say, ink) = ($"It still needs {need}. Click to put it on.", UiKit.Ink);
                else if (p.over.over) (say, ink) = (wrong ?? Tells(Book[i]), wrong == null ? UiKit.Ink : Short);
            }
            return say;
        }

        /// What it can do, in a few words.
        static string Tells(Design d)
        {
            var n = d.Numbers();
            if (d.Air)
            {
                string fast = n.speed > 18.5f ? "quick" : n.speed > 13.5f ? "neither quick nor slow" : "slow", sturdy = n.strength > 170f ? "very sturdy" : n.strength > 110f ? "sturdy" : "light";
                return (d.In(PartSlot.Weapon)?.Def.name ?? "No weapon") + $". It is {fast} and {sturdy}, and " + (d.Hangs ? "hangs still in the air." : n.climb < 0.45f ? "goes round in wide bends." : "turns well.");
            }
            if (d.Boat)
            {
                string fast = n.speed > 11.5f ? "quick" : n.speed > 9f ? "neither quick nor slow" : "slow", sturdy = n.strength > 290f ? "very sturdy" : n.strength > 190f ? "sturdy" : "light";
                return (d.In(PartSlot.Weapon)?.Def.name ?? "No weapon") + $". It is {fast} and {sturdy}, and carries " + (n.carries == 0 ? "nobody." : n.carries == 1 ? "one land vehicle." : $"{n.carries} land vehicles.");
            }
            string pace = n.speed > 9f ? "quick" : n.speed > 6.2f ? "neither quick nor slow" : "slow", hard = n.strength > 165f ? "very sturdy" : n.strength > 105f ? "sturdy" : "light";
            return $"{d.In(PartSlot.Weapon).Def.name}. It is {pace} and {hard}" + (n.Grade == 0 ? ", for gentle slopes." : n.Grade == 1 ? ", and gets over hills." : ", and gets up almost anything.");
        }

        void Pull()
        {
            var b = game.orders.box;
            if (pulled.gameObject.activeSelf != b.HasValue) pulled.gameObject.SetActive(b.HasValue);
            if (!b.HasValue) return;
            var whole = (RectTransform)pulled.parent;
            var size = new Vector2(whole.rect.width / game.cam.pixelWidth, whole.rect.height / game.cam.pixelHeight);
            pulled.Place(Vector2.zero, Vector2.zero, Vector2.Scale(b.Value.min, size), Vector2.Scale(b.Value.max, size));
        }

        /// What somebody looks like, from the front.
        public Sprite Portrait(Spork.Creature.CreatureDesign d)
        {
            var b = new GameObject("portrait").AddComponent<Spork.Creature.CreatureBody>();
            b.transform.position = new Vector3(0f, -600f, 0f);
            b.Build(d);
            b.groundAt = p => -600f;
            b.Tick(0f, 0f);
            b.Animate(0f);
            var all = new Bounds(b.transform.position + Vector3.up * b.Height * 0.5f, Vector3.zero);
            foreach (var r in b.GetComponentsInChildren<Renderer>()) all.Encapsulate(r.bounds);
            var side = new Vector3(0.75f, 0.22f, 1f).normalized;
            // (As wide and as high as it is from there. A long neck or tail may stick out a little.)
            var across = Vector3.Cross(Vector3.up, side).normalized;
            float size = Mathf.Max(all.size.y, Mathf.Abs(across.x) * all.size.x + Mathf.Abs(across.z) * all.size.z);
            var s = Shoot(all.center, side, Mathf.Max(0.6f, size) * 1.75f);
            b.gameObject.SetActive(false);
            CellAssets.Kill(b.gameObject);
            return s;
        }

        Sprite Photo(Design d)
        {
            var v = new GameObject("portrait").AddComponent<VehicleBody>();
            v.transform.position = new Vector3(0f, -600f, 0f);
            v.Build(d, true);
            var at = v.transform.position + Vector3.up * v.Size.y * 0.43f;
            var s = Shoot(at, new Vector3(0.75f, 0.42f, 1f), Mathf.Max(d.Air ? v.Size.x * 1.75f : 0f, v.Size.z * 2.1f, v.Size.y * 1.9f, 4.4f) * 1.95f);
            v.gameObject.SetActive(false);
            CellAssets.Kill(v.gameObject);
            return s;
        }

        /// A picture of a building in your colours, in daylight.
        Sprite Photo(CityKind kind, HouseDesign d = null)
        {
            var info = CityBuildings.Of(kind);
            var stand = new GameObject("portrait").transform;
            stand.position = new Vector3(0f, -600f, 0f);
            var mesh = (d != null ? CityBuildings.Model(d) : CityBuildings.Model(kind, 0, game.city.colours)).Build("portrait");
            stand.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            stand.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            float high = kind == CityKind.Tower ? 3.8f : kind == CityKind.Hall ? 4.4f : 1.7f, far = Mathf.Max(info.radius * 4.6f, info.high * 2.35f);
            if (d != null) (high, far) = (d.High * HouseDesign.Unit(kind) * 0.46f, Mathf.Max(info.radius * 4.7f, d.High * HouseDesign.Unit(kind) * 2.9f));
            var s = Shoot(stand.position + Vector3.up * high, new Vector3(0.62f, 0.55f, 1f), far);
            CellAssets.Kill(stand.gameObject);
            CellAssets.Kill(mesh);
            return s;
        }

        /// Takes the picture, from this side and this far off.
        Sprite Shoot(Vector3 at, Vector3 side, float far)
        {
            var cam = new GameObject("portrait camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.fieldOfView = 26f;
            cam.farClipPlane = 90f;
            cam.transform.position = at + side.normalized * far;
            cam.transform.LookAt(at);
            game.day.Show(0.1f);
            Color fire = Shader.GetGlobalColor("_SporkFireColor");
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            Shader.SetGlobalColor("_SporkFireColor", Color.clear);
            var rt = new RenderTexture(200, 200, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
            RenderTexture.active = rt;
            var tex = new Texture2D(200, 200, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            tex.ReadPixels(new Rect(0, 0, 200, 200), 0, 0);
            tex.Apply();
            RenderTexture.active = was;
            rt.Release();
            CellAssets.Kill(rt);
            Shader.SetGlobalColor("_SporkFireColor", fire);
            RenderSettings.fog = fog;
            game.day.Apply();
            CellAssets.Kill(cam.gameObject);
            var s = Sprite.Create(tex, new Rect(0, 0, 200, 200), Vector2.one * 0.5f);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }
    }
}

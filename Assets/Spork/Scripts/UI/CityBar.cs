using System.Collections.Generic;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The bar at the bottom of the modern war stage: Street, Buildings and Take away. Buildings opens a row of cards above it; one
    /// line above that says what can be done just now. And at the top left the city's name, its face and its shells.
    public class CityBar
    {
        class Card { public CityKind kind; public Button button; public Image picture; public Text price, count; public PointerOver over; }

        const float Wide = 172f, High = 54f, Gap = 8f, CardWide = 138f, CardHigh = 176f;
        static readonly Color Sky = new Color(0.35f, 0.62f, 0.68f), Dark = new Color(0.3f, 0.19f, 0.12f), Short = new Color(1f, 0.5f, 0.43f);

        readonly ModernWarGame game;
        public readonly Button street, buildings, take;
        readonly RectTransform row, hintBox, panel, whyBox;
        readonly Text hint, title, shells, why;
        readonly Image face;
        readonly PointerOver overPanel;
        readonly List<Card> cards = new List<Card>();
        bool pictured;
        int shownFace = -1;

        /// How far down the panel at the top left reaches.
        public float LowestY => whyBox.gameObject.activeSelf ? whyBox.offsetMin.y : panel.offsetMin.y;
        public bool CardsOpen => row.gameObject.activeSelf;
        public Button CardOf(CityKind k) => cards.Find(c => c.kind == k).button;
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
            take = Bar(2, "Take away", () => Press(CityTools.Tool.Take));

            var kinds = CityBuildings.Shown;
            float wide = kinds.Length * (CardWide + Gap) + Gap;
            row = UiKit.Box(canvas, "Cards", UiKit.Panel, UiKit.Round).rectTransform.Place(Low, Low, new Vector2(-wide * 0.5f, 78f), new Vector2(wide * 0.5f, 78f + CardHigh + Gap * 2f));
            for (int i = 0; i < kinds.Length; i++) Make(kinds[i], Gap + i * (CardWide + Gap));
            row.gameObject.SetActive(false);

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
            c.button = UiKit.Btn(row, info.name, "", 16, UiKit.ButtonBg, UiKit.Ink, () => { CloseCards(); game.tools.Pick(CityTools.Tool.Build, kind); });
            c.button.navigation = new Navigation { mode = Navigation.Mode.None };
            c.over = c.button.gameObject.AddComponent<PointerOver>();
            Put(c.button, x, Gap, CardWide, CardHigh);
            var well = UiKit.Box(c.button.transform, "well", Sky, UiKit.Round);
            well.raycastTarget = false;
            Put(well, 9f, 9f, CardWide - 18f, 102f);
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
            Say(info.name, 17, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, 2f, 113f, CardWide - 4f);
            Put(Picture(c.button.transform, Pictures.Of(Good.Shell)), 12f, 142f, 24f, 24f);
            c.price = Say(info.price.ToString(), 17, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold, 39f, 141f, 40f);
            c.count = Say("", 14, UiKit.Muted, TextAnchor.MiddleRight, FontStyle.Normal, 70f, 141f, CardWide - 82f);
            cards.Add(c);
        }

        void Press(CityTools.Tool t)
        {
            CloseCards();
            if (game.tools.tool == t) game.tools.Cancel(); else game.tools.Pick(t);
        }

        void OpenCards()
        {
            if (CardsOpen) { CloseCards(); return; }
            game.tools.Cancel();
            if (!pictured) foreach (var c in cards) c.picture.sprite = Photo(c.kind);
            pictured = true;
            row.gameObject.SetActive(true);
            Step();
        }

        public void CloseCards()
        {
            row.gameObject.SetActive(false);
            foreach (var c in cards) c.over.over = false;
        }

        static void Set(Text t, string words) { if (t.text != words) t.text = words; }

        public void Step()
        {
            var city = game.city;
            int feels = CityMoney.Feeling(city.content), now = Mathf.FloorToInt(game.Shells);
            if (feels != shownFace) { shownFace = feels; face.sprite = Pictures.Face(feels); }
            Set(title, city.name);
            Set(shells, $"{now}  <size=15><color=#{ColorUtility.ToHtmlStringRGB(UiKit.Muted)}>+{city.ShellsADay()} a day</color></size>");
            string say = game.tools.Words();
            Color ink = game.tools.wrong != null ? Short : UiKit.Ink;
            if (CardsOpen)
            {
                say = "What shall we build?";
                foreach (var c in cards)
                {
                    var info = CityBuildings.Of(c.kind);
                    int have = city.Count(c.kind);
                    bool can = have < info.most && now >= info.price;
                    Set(c.count, have >= info.most ? info.most == 1 ? "built" : "all built" : info.most == 1 ? "" : $"{have} of {info.most}");
                    c.price.color = now >= info.price ? UiKit.Ink : Short;
                    c.button.image.color = can ? UiKit.ButtonBg : Dark;
                    c.button.interactable = have < info.most;
                    if (c.over.over) say = info.does;
                }
            }
            street.image.color = game.tools.tool == CityTools.Tool.Street ? UiKit.Accent : UiKit.ButtonBg;
            buildings.image.color = CardsOpen || game.tools.tool == CityTools.Tool.Build ? UiKit.Accent : UiKit.ButtonBg;
            take.image.color = game.tools.tool == CityTools.Tool.Take ? UiKit.Accent : UiKit.ButtonBg;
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
            Set(why, CityMoney.Why(city));
            why.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(12f, -200f), new Vector2(328f, -8f));
            whyBox.Place(Vector2.up, Vector2.up, new Vector2(16f, -96f - why.preferredHeight - 16f), new Vector2(356f, -96f));
        }

        /// A picture of a building in your colours, in daylight.
        Sprite Photo(CityKind kind)
        {
            var info = CityBuildings.Of(kind);
            var stand = new GameObject("portrait").transform;
            stand.position = new Vector3(0f, -600f, 0f);
            var mesh = CityBuildings.Model(kind, 0, game.city.colours).Build("portrait");
            stand.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            stand.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            var cam = new GameObject("portrait camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.fieldOfView = 26f;
            cam.farClipPlane = 90f;
            float high = kind == CityKind.Tower ? 3.8f : 1.7f, far = Mathf.Max(info.radius * 4.6f, info.high * 2.35f);
            var at = stand.position + Vector3.up * high;
            cam.transform.position = at + new Vector3(0.62f, 0.55f, 1f).normalized * far;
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
            CellAssets.Kill(stand.gameObject);
            CellAssets.Kill(mesh);
            var s = Sprite.Create(tex, new Rect(0, 0, 200, 200), Vector2.one * 0.5f);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }
    }
}

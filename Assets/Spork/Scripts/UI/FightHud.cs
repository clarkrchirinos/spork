using System.Collections.Generic;
using System.Linq;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// What the screen shows in a fight: the tricks (in place of the buildings), a bar over everybody who is hurt, an arrow to
    /// where raiders come from; the chief that begs for mercy and your choice; and the end of a tribe, and its dream.
    public class FightHud
    {
        public const string Fallen = "Your tribe has fallen.", Dream = "guess it was just a dream.";
        public const float DreamTime = 5f, WakeTime = 2.5f;

        readonly TribeStageGame game;
        readonly RectTransform tricks, arrow, beg;
        public readonly Button[] trick = new Button[3];
        readonly Image[] trickWait = new Image[3];
        readonly Text[] trickText = new Text[3];
        readonly Text arrowText, begTitle;
        readonly Image arrowPicture, begFace, begRim, dark;
        public readonly Text fallenText, dreamText;
        public readonly Button[] choice = new Button[3];
        class Meter { public RectTransform root, fill; public Image color; }
        readonly List<Meter> meters = new List<Meter>();
        readonly Transform over;
        float clock, dreamLeft;

        /// The tribe whose chief waits for your word (null: none).
        public StrangerTribe Begging { get; private set; }
        public bool Choosing => Begging != null;
        public bool TricksShowing => tricks.gameObject.activeSelf;
        public bool ArrowShowing => arrow.gameObject.activeSelf;
        public int MetersShowing => meters.Count(m => m.root.gameObject.activeSelf);
        public float Darkness => dark.gameObject.activeSelf ? dark.color.a : 0f;

        static readonly Color Good = new Color(0.45f, 0.92f, 0.5f), Low = new Color(1f, 0.4f, 0.34f), Danger = new Color(0.93f, 0.26f, 0.22f);

        static Image Picture(Transform parent, Sprite s, Color c)
        {
            var i = UiKit.Box(parent, "picture", c, s);
            i.type = Image.Type.Simple;
            i.preserveAspect = true;
            i.raycastTarget = false;
            return i;
        }

        static RectTransform Put(Component c, float x, float y, float w, float h) => ((RectTransform)c.transform).Place(Vector2.up, Vector2.up, new Vector2(x, -y - h), new Vector2(x + w, -y));

        public FightHud(TribeStageGame g, Transform root)
        {
            game = g;
            over = root;
            tricks = UiKit.Rect("Tricks", root).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-345f, 14f), new Vector2(345f, 90f));
            var pictures = new[] { Pictures.Of(Spork.Creature.Idea.Drums), Pictures.Of(Spork.Creature.Idea.Shields), Pictures.Charge };
            for (int i = 0; i < 3; i++)
            {
                var t = (Trick)i;
                var b = trick[i] = UiKit.Btn(tricks, Fights.Name(t), "", 17, UiKit.ButtonBg, UiKit.Ink, () => game.PressTrick(t));
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                Put(b, i * 232f, 0f, 226f, 76f);
                var w = trickWait[i] = UiKit.Box(b.transform, "wait", new Color(0f, 0.03f, 0.05f, 0.55f), UiKit.Round);
                w.raycastTarget = false;
                w.transform.SetAsFirstSibling();
                Put(Picture(b.transform, pictures[i], Color.white), 10f, 12f, 52f, 52f);
                trickText[i] = b.GetComponentInChildren<Text>();
                trickText[i].fontStyle = FontStyle.Normal;
                trickText[i].alignment = TextAnchor.MiddleLeft;
                trickText[i].supportRichText = true;
                Put(trickText[i], 70f, 4f, 152f, 68f);
            }
            tricks.gameObject.SetActive(false);

            var a = UiKit.Box(root, "Raiders", Danger, UiKit.Circle);
            a.type = Image.Type.Simple;
            a.raycastTarget = false;
            arrow = a.rectTransform;
            arrowPicture = Picture(arrow, Pictures.Arrow, Danger);
            Picture(arrow, Pictures.Fist, Color.white).rectTransform.Fill(9f);
            arrowText = UiKit.Label(arrow, "", 17, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            arrowText.gameObject.AddComponent<Outline>().effectColor = UiKit.Well;
            arrow.gameObject.SetActive(false);

            // The choice.
            var shade = UiKit.Box(root, "Mercy", new Color(0f, 0.03f, 0.05f, 0.45f));
            beg = shade.rectTransform.Fill();
            var card = UiKit.Box(beg, "Card", UiKit.Panel, UiKit.Round);
            card.color = new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 0.98f);
            card.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-440f, 40f), new Vector2(440f, 368f));
            begRim = Picture(card.transform, UiKit.Circle, UiKit.Accent);
            Put(begRim, 24f, 20f, 104f, 104f);
            var mask = UiKit.Box(begRim.transform, "round", Color.white, UiKit.Circle);
            mask.type = Image.Type.Simple;
            mask.rectTransform.Fill(5f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            begFace = Picture(mask.transform, null, Color.white);
            begFace.rectTransform.Fill();
            begTitle = UiKit.Label(card.transform, "", 28, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(begTitle, 148f, 22f, 700f, 44f);
            Put(UiKit.Label(card.transform, "\"Please, no more! We are beaten. What will you do with us?\"", 19, UiKit.Muted, TextAnchor.MiddleLeft), 148f, 68f, 700f, 44f);
            string[] names = { "Stay and pay", "Leave", "Join us" };
            string[] does =
            {
                "They live on here and bring you " + Strangers.Pays + " of something every " + Strangers.PayEvery / 60f + " minutes. They never raid again.",
                "They sail away for good. Everything in their stores is yours, right now.",
                "The chief moves in with you: a strong fighter who takes a job like the others.",
            };
            for (int i = 0; i < 3; i++)
            {
                var spoils = (Spoils)i;
                var b = choice[i] = UiKit.Btn(card.transform, names[i], "", 17, UiKit.ButtonBg, UiKit.Ink, () => Choose(spoils));
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                var words = b.GetComponentInChildren<Text>();
                words.supportRichText = true;
                words.fontStyle = FontStyle.Normal;
                words.text = "<size=23><b>" + names[i] + "</b></size>\n" + does[i];
                words.rectTransform.Fill(14f);
                Put(b, 20f + i * 283f, 142f, 274f, 166f);
            }
            beg.gameObject.SetActive(false);

            dark = UiKit.Box(root, "Dark", Color.clear);
            dark.rectTransform.Fill(-800f);
            fallenText = UiKit.Label(dark.transform, Fallen, 54, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            dark.gameObject.SetActive(false);
            dreamText = UiKit.Label(root, Dream, 21, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Italic);
            dreamText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-300f, 104f), new Vector2(300f, 140f));
            dreamText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0.03f, 0.05f, 0.8f);
            dreamText.gameObject.SetActive(false);
        }

        // ---------- Mercy ----------

        /// The game stands still, looking at the chief on its knees, until you decide.
        public void Beg(StrangerTribe t)
        {
            Begging = t;
            begFace.sprite = t.face;
            begRim.color = t.Colour;
            begTitle.text = "The chief of the " + t.Name + " begs for mercy";
            begTitle.color = Color.Lerp(t.Colour, Color.white, 0.5f);
            game.hud.strangers.Close();
            game.view.LookAt(t.village.Chief.Position - Quaternion.Euler(0f, game.view.yaw, 0f) * Vector3.forward * 2f, 13f);
            game.view.Snap();
            beg.gameObject.SetActive(true);
            beg.SetAsLastSibling();
        }

        public void Choose(Spoils what)
        {
            var t = Begging;
            if (t == null) return;
            Begging = null;
            beg.gameObject.SetActive(false);
            game.view.LookAt(t.at, TribeCamera.VillageDistance);
            game.strangers.Settle(t, what);
        }

        // ---------- The end of a tribe ----------

        /// k: how dark it has become (0..1); the words come last.
        public void ShowFallen(float k)
        {
            dark.gameObject.SetActive(true);
            dark.transform.SetAsLastSibling();
            dark.color = new Color(0f, 0.01f, 0.03f, Mathf.Clamp01(k * 1.4f) * 0.96f);
            fallenText.gameObject.SetActive(true);
            fallenText.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, Mathf.Clamp01(k * 2f - 0.8f));
        }

        /// The first morning again.
        public void Wake()
        {
            dreamLeft = DreamTime;
            dreamText.gameObject.SetActive(true);
            fallenText.gameObject.SetActive(false);
            dark.gameObject.SetActive(true);
            dark.raycastTarget = false;
            dark.color = Color.black;
            dark.transform.SetAsLastSibling();
            dreamText.transform.SetAsLastSibling();
        }

        void StepDream(float dt)
        {
            if (dreamLeft <= 0f) return;
            dreamLeft -= dt;
            float k = Mathf.Clamp01(1f - (DreamTime - dreamLeft) / WakeTime);
            dark.color = new Color(0f, 0f, 0f, k);
            dark.gameObject.SetActive(k > 0f);
            dreamText.gameObject.SetActive(dreamLeft > 0f);
        }

        // ---------- Every moment ----------

        public void Step(float dt, Camera cam)
        {
            clock += dt;
            StepDream(dt);
            StepTricks();
            StepArrow(cam);
            StepMeters(cam);
        }

        void StepTricks()
        {
            var fights = game.fights;
            bool on = !game.buildings.placing.HasValue && fights.Danger && game.orders.picked.Exists(m => m.CanFight);
            if (tricks.gameObject.activeSelf != on) tricks.gameObject.SetActive(on);
            if (!on) return;
            for (int i = 0; i < 3; i++)
            {
                var t = (Trick)i;
                bool known = fights.Known(t);
                float wait = fights.wait[i];
                string words = "<b>" + (i + 1) + "  " + Fights.Name(t) + "</b>\n<size=14>" + (!known ? "nobody has thought of shields yet" : wait > 0f ? "ready in " + Mathf.CeilToInt(wait) : Fights.Does(t)) + "</size>";
                if (trickText[i].text != words) trickText[i].text = words;
                trick[i].interactable = known && wait <= 0f;
                var w = trickWait[i].rectTransform;
                w.gameObject.SetActive(wait > 0f);
                if (wait > 0f) w.Place(Vector2.zero, new Vector2(wait / Fights.Again[i], 1f), Vector2.zero, Vector2.zero);
            }
        }

        /// At the edge of the screen on the side the raiders come from, or over the first of them when they are in view.
        void StepArrow(Camera cam)
        {
            Member first = null;
            int n = 0;
            float near = float.MaxValue;
            foreach (var m in game.strangers.Raiders)
            {
                n++;
                float d = (m.Position - game.home.StoreAt).sqrMagnitude;
                if (d < near) { near = d; first = m; }
            }
            bool big = first == null && game.wild.GiantAtYou;
            if (big) first = game.wild.giant;
            bool on = first != null;
            if (arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            if (!on) return;
            var p = cam.WorldToViewportPoint(first.Position + Vector3.up * (first.Height + 0.8f));
            if (p.z < 0f) p = new Vector3(1f - p.x, 1f - p.y, 0f);
            bool seen = p.z > 0f && p.x > 0.05f && p.x < 0.95f && p.y > 0.12f && p.y < 0.86f;
            var way = new Vector2(p.x - 0.5f, p.y - 0.5f);
            if (!seen)
            {
                // Out to an oval inside the edges (between the boxes at the sides).
                float aspect = cam.aspect;
                var flat = new Vector2(way.x * aspect, way.y).normalized;
                p = new Vector3(0.5f + flat.x * 0.2f, 0.52f + flat.y * 0.28f);
                way = flat;
            }
            else way = Vector2.down;
            float r = 25f + 2.5f * Mathf.Sin(clock * 7f);
            var up = seen ? new Vector2(0f, r + 22f) : Vector2.zero;
            arrow.Place(p, p, up - Vector2.one * r, up + Vector2.one * r);
            var at = way.normalized * (r + 14f);
            arrowPicture.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, at - Vector2.one * 15f, at + Vector2.one * 15f);
            arrowPicture.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg - 90f);
            string words = seen ? "" : big ? "a giant" : n + (n == 1 ? " raider" : " raiders");
            if (arrowText.text != words) arrowText.text = words;
            arrowText.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-60f, -r - 50f), new Vector2(60f, -r - (way.y < -0.5f ? 30f : 4f)));
        }

        void StepMeters(Camera cam)
        {
            int n = 0;
            foreach (var m in game.everyone)
            {
                bool mine = m.Mine || m.Ally;
                if (!mine && !m.Wild && m.village.tribe == null || m.Gone || m.aboard || m.health >= 0.995f && !m.Beaten || m.state == Member.State.Dead || n >= 48) continue;
                var p = cam.WorldToViewportPoint(m.Position + Vector3.up * (m.Height + 0.35f));
                if (p.z <= 0f || p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) continue;
                if (n >= meters.Count) meters.Add(NewMeter());
                var bar = meters[n++];
                float half = m.Giant ? 44f : m.chief ? 30f : 21f;
                bar.root.Place(p, p, new Vector2(-half, 0f), new Vector2(half, 8f));
                bar.fill.Place(Vector2.zero, new Vector2(Mathf.Max(0.02f, m.health), 1f), new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f));
                // (Yours are green, and red when it gets bad; theirs have their tribe's colour; a chief that is healing is white.)
                bar.color.color = m.Beaten ? UiKit.Ink : m.Wild ? Danger : !mine ? m.village.Colour : m.health < 0.35f ? Low : Good;
                bar.root.gameObject.SetActive(true);
            }
            for (int i = n; i < meters.Count; i++) if (meters[i].root.gameObject.activeSelf) meters[i].root.gameObject.SetActive(false);
        }

        Meter NewMeter()
        {
            var well = UiKit.Box(over, "health", new Color(0.02f, 0.06f, 0.07f, 0.85f));
            well.raycastTarget = false;
            well.transform.SetAsFirstSibling();
            var fill = UiKit.Box(well.transform, "fill", Good);
            fill.raycastTarget = false;
            return new Meter { root = well.rectTransform, fill = fill.rectTransform, color = fill };
        }
    }
}

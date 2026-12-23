using System.Collections.Generic;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// What the screen shows while walking in the war stage: a small cross in the middle, the shots left at the bottom right, and
    /// at the left the keys that haven't been used yet, one line each, and the news.
    public class WarHud : MonoBehaviour
    {
        public Canvas canvas;
        public Image fade;
        public EventList events;
        public Text shots, targets, prompt, damage;
        public RectTransform cross, strip, bar;
        /// The marks on the strip: home, then the camps.
        public readonly List<RectTransform> marks = new List<RectTransform>();
        public Text away;
        readonly List<Image> markImages = new List<Image>(), arcs = new List<Image>();
        CanvasGroup barGroup;
        Image edge;
        /// The keys still to try. Each goes when it has been used.
        public readonly List<(string id, Text text)> tips = new List<(string, Text)>();
        readonly RectTransform[] ticks = new RectTransform[4];
        RectTransform tipBox;
        CanvasGroup crossGroup, mark;
        WarStageGame game;
        float struck = 9f, dark;

        static readonly (string id, string words)[] Keys =
        {
            ("walk", "<b>W A S D</b>  walk"), ("shoot", "<b>Left click</b>  shoot"), ("aim", "<b>Hold right click</b>  aim"), ("reload", "<b>R</b>  reload"),
            ("run", "<b>Shift</b>  run"), ("jump", "<b>Space</b>  jump"), ("duck", "<b>Hold C</b>  duck"),
        };

        public void Build(WarStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 10);
            cross = UiKit.Rect("Cross", canvas.transform).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            crossGroup = cross.gameObject.AddComponent<CanvasGroup>();
            Image Bit(Transform parent, Vector2 half, float turn)
            {
                // (A dark edge, so it can be seen on any ground.)
                var edge = UiKit.Box(parent, "edge", new Color(0.05f, 0.03f, 0.05f, 0.55f));
                edge.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, -half - Vector2.one * 1.2f, half + Vector2.one * 1.2f);
                edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
                UiKit.Box(edge.transform, "bit", new Color(1f, 0.97f, 0.9f, 0.95f)).rectTransform.Fill(1.2f);
                foreach (var i in edge.GetComponentsInChildren<Image>()) i.raycastTarget = false;
                return edge;
            }
            Bit(cross, Vector2.one * 1.5f, 0f);
            for (int i = 0; i < 4; i++) ticks[i] = Bit(cross, new Vector2(5f, 1.1f), i * 90f).rectTransform;
            var markRoot = UiKit.Rect("Mark", cross).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            mark = markRoot.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < 4; i++)
            {
                var m = Bit(markRoot, new Vector2(6f, 1.4f), 45f + i * 90f).rectTransform;
                m.anchoredPosition = Quaternion.Euler(0f, 0f, 45f + i * 90f) * Vector3.right * 15f;
                m.GetChild(0).GetComponent<Image>().color = UiKit.Accent;
            }
            shots = UiKit.Label(canvas.transform, "", 30, UiKit.Ink, TextAnchor.LowerRight, FontStyle.Bold);
            shots.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-320f, 26f), new Vector2(-34f, 90f));
            shots.raycastTarget = false;
            targets = UiKit.Label(canvas.transform, "", 18, UiKit.Ink, TextAnchor.LowerRight);
            targets.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-320f, 72f), new Vector2(-34f, 104f));
            targets.raycastTarget = false;
            targets.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            shots.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);

            prompt = UiKit.Label(canvas.transform, "", 24, UiKit.Ink, TextAnchor.MiddleCenter);
            prompt.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-300f, 120f), new Vector2(300f, 170f));
            damage = UiKit.Label(cross, "", 22, UiKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            damage.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(30f, 10f), new Vector2(130f, 44f));
            foreach (var t in new[] { prompt, damage }) { t.raycastTarget = false; t.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f); }

            MakeStrip();
            MakeHealth();
            var box = UiKit.Box(canvas.transform, "Keys", new Color(0.1f, 0.05f, 0.08f, 0.6f), UiKit.Round);
            box.raycastTarget = false;
            tipBox = box.rectTransform;
            foreach (var (id, w) in Keys)
            {
                var t = UiKit.Label(tipBox, w, 18, UiKit.Ink);
                t.raycastTarget = false;
                tips.Add((id, t));
            }
            LayTips();
            events = new EventList(canvas.transform);
            fade = UiKit.Box(canvas.transform, "Fade", Color.black, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            dark = 1f;
        }

        // ---------- Which way ----------

        const float StripHalf = 230f, StripAngle = 75f;

        /// A thin line at the top: a mark for home and one for each camp, where they are as you look now.
        void MakeStrip()
        {
            strip = UiKit.Rect("Strip", canvas.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-StripHalf - 16f, -44f), new Vector2(StripHalf + 16f, -14f));
            var line = UiKit.Box(strip, "line", new Color(0.1f, 0.05f, 0.08f, 0.5f), UiKit.Round);
            line.rectTransform.Fill(0f);
            line.raycastTarget = false;
            Image Mark(Color c, bool flag)
            {
                var r = UiKit.Rect(flag ? "camp" : "home", strip).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-9f, -9f), new Vector2(9f, 9f));
                Image i;
                if (flag)
                {
                    // A little flag on a pole.
                    UiKit.Box(r, "pole", UiKit.Ink).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(3f, 0f), new Vector2(5f, 18f));
                    i = UiKit.Box(r, "cloth", c);
                    i.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(5f, 8f), new Vector2(17f, 18f));
                }
                else
                {
                    // A little house.
                    i = UiKit.Box(r, "roof", c);
                    i.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-5.5f, -3.5f), new Vector2(5.5f, 7.5f));
                    i.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    UiKit.Box(r, "walls", UiKit.Ink).rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-6f, -8f), new Vector2(6f, 1.5f));
                }
                foreach (var g in r.GetComponentsInChildren<Image>()) g.raycastTarget = false;
                r.localScale = Vector3.one * 1.25f;
                marks.Add(r);
                markImages.Add(i);
                return i;
            }
            Mark(game.Colour, false);
            foreach (var c in game.camps.all) Mark(game.RaiderColour, true);
            away = UiKit.Label(canvas.transform, "", 16, UiKit.Ink, TextAnchor.UpperCenter);
            away.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -72f), new Vector2(150f, -48f));
            away.raycastTarget = false;
            away.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
        }

        void ShowStrip()
        {
            var p = game.player;
            float nearest = 9f;
            away.text = "";
            for (int i = 0; i < marks.Count; i++)
            {
                var camp = i == 0 ? null : game.camps.all[i - 1];
                var to = Vector3.ProjectOnPlane((camp == null ? game.startAt : camp.at) - p.transform.position, Vector3.up);
                float off = to.sqrMagnitude < 1f ? 0f : Mathf.DeltaAngle(p.yaw, Quaternion.LookRotation(to).eulerAngles.y);
                bool on = Mathf.Abs(off) < StripAngle && to.magnitude > 12f;
                if (marks[i].gameObject.activeSelf != on) marks[i].gameObject.SetActive(on);
                if (!on) continue;
                marks[i].anchoredPosition = new Vector2(off / StripAngle * StripHalf, 0f);
                if (camp != null) markImages[i].color = camp.taken ? game.Colour : game.RaiderColour;
                if (Mathf.Abs(off) >= nearest) continue;
                nearest = Mathf.Abs(off);
                away.text = (camp == null ? "Home" : camp.taken ? "Your camp" : "Camp") + "  " + Mathf.RoundToInt(to.magnitude) + " m";
            }
        }

        // ---------- Your health ----------

        void MakeHealth()
        {
            // The edges of the view get dark when you are badly hurt.
            edge = UiKit.Box(canvas.transform, "Hurt", Color.clear, Edges());
            edge.rectTransform.Fill(0f);
            edge.type = Image.Type.Simple;
            edge.raycastTarget = false;
            edge.transform.SetAsFirstSibling();
            bar = UiKit.Rect("Health", canvas.transform).Place(Vector2.zero, Vector2.zero, new Vector2(34f, 34f), new Vector2(254f, 52f));
            barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            UiKit.Box(bar, "back", new Color(0.1f, 0.05f, 0.08f, 0.7f), UiKit.Round).rectTransform.Fill(0f);
            UiKit.Box(bar, "full", new Color(0.4f, 0.85f, 0.6f), UiKit.Round).rectTransform.Fill(3f);
            foreach (var i in bar.GetComponentsInChildren<Image>()) i.raycastTarget = false;
            for (int k = 0; k < 4; k++)
            {
                var a = UiKit.Box(cross, "arc", new Color(1f, 0.55f, 0.2f, 0f), Arc());
                a.type = Image.Type.Simple;
                a.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-150f, -150f), new Vector2(150f, 150f));
                a.raycastTarget = false;
                arcs.Add(a);
            }
        }

        static Sprite edges, arc;

        static Sprite Paint(int n, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f)));
            t.SetPixels32(px);
            t.Apply();
            var s = Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * 0.5f);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        static Sprite Edges() => edges != null ? edges : edges = Paint(128, (x, y) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.35f, new Vector2(x, y).magnitude)));
        /// A piece of a ring at the top.
        static Sprite Arc() => arc != null ? arc : arc = Paint(256, (x, y) =>
        {
            float r = new Vector2(x, y).magnitude, a = Mathf.Abs(Mathf.Atan2(x, y)) * Mathf.Rad2Deg;
            return Mathf.Clamp01((0.045f * Mathf.Clamp01(1.2f - a / 24f) - Mathf.Abs(r - 0.9f)) * 60f);
        });

        void ShowHealth()
        {
            var p = game.player;
            float full = p.health / FirstPerson.Most;
            barGroup.alpha = Mathf.MoveTowards(barGroup.alpha, full < 0.999f ? 1f : 0f, 0.05f);
            var f = (RectTransform)bar.Find("full");
            f.anchorMax = new Vector2(Mathf.Max(0.04f, full), 1f);
            f.GetComponent<Image>().color = full < 0.35f ? new Color(1f, 0.55f, 0.2f) : new Color(0.4f, 0.85f, 0.6f);
            float low = Mathf.Clamp01((0.5f - full) / 0.5f), jolt = Mathf.Exp(-p.sinceHurt * 4f);
            edge.color = new Color(0.16f, 0.04f, 0.14f, Mathf.Clamp01(0.75f * low + 0.35f * jolt));
            for (int k = 0; k < arcs.Count; k++)
            {
                int i = p.blows.Count - 1 - k;
                float a = i < 0 ? 0f : Mathf.Clamp01(1.6f - (p.Clock - p.blows[i].at));
                arcs[k].color = new Color(1f, 0.55f, 0.2f, a);
                if (a <= 0f) continue;
                var to = Vector3.ProjectOnPlane(p.blows[i].from - p.transform.position, Vector3.up);
                if (to.sqrMagnitude > 0.01f) arcs[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.DeltaAngle(p.yaw, Quaternion.LookRotation(to).eulerAngles.y));
            }
        }

        /// Dark, and slowly light again.
        public void Dark() => dark = 1f;

        public float TipsBottom => tips.Count == 0 ? -20f : -20f - Tall;
        float Tall => tips.Count * 27f + 16f;

        void LayTips()
        {
            tipBox.gameObject.SetActive(tips.Count > 0);
            tipBox.Place(Vector2.up, Vector2.up, new Vector2(16f, -16f - Tall), new Vector2(256f, -16f));
            for (int i = 0; i < tips.Count; i++) tips[i].text.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(14f, -8f - (i + 1) * 27f), new Vector2(-8f, -8f - i * 27f));
        }

        /// This key has been used: it need not be told any more.
        public void Used(string id)
        {
            int i = tips.FindIndex(t => t.id == id);
            if (i < 0) return;
            Spork.Cell.CellAssets.Kill(tips[i].text.gameObject);
            tips.RemoveAt(i);
            LayTips();
        }

        /// A hit, and how hard it was.
        public void Struck(float hard) { struck = 0f; damage.text = Mathf.RoundToInt(hard).ToString(); }

        public void Step(float dt)
        {
            var p = game.player;
            var s = game.shooting;
            struck += dt;
            dark = game.fallen > 0f ? Mathf.Clamp01(game.fallen / WarStageGame.DarkFor * 1.25f) : Mathf.MoveTowards(dark, 0f, dt / 1.2f);
            ShowStrip();
            ShowHealth();
            fade.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, dark));
            // The four lines stand as far apart as the shots can stray.
            float gap = 7f + 450f * Mathf.Tan(s.Spread * Mathf.Deg2Rad) / Mathf.Tan(game.cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < 4; i++) ticks[i].anchoredPosition = Quaternion.Euler(0f, 0f, i * 90f) * Vector3.right * gap;
            for (int i = 0; i < 4; i++) ticks[i].gameObject.SetActive(p.aimed < 0.5f);
            crossGroup.alpha = p.Running || s.Reloading ? 0.35f : 1f;
            damage.color = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, Mathf.Clamp01(2.2f - struck / 0.5f));
            prompt.text = game.camps.AtFlag != null ? "<b>E</b>  raise your flag" : game.AtBench ? "<b>E</b>  change your gun" : "";
            mark.alpha = Mathf.Clamp01(1.6f - struck / 0.18f);
            shots.text = s.Reloading ? "Reloading" : s.left + " / " + s.n.shots;
            // (The targets only matter at home.)
            bool home = Vector3.ProjectOnPlane(p.transform.position - game.startAt, Vector3.up).magnitude < 45f;
            targets.text = home ? $"Targets hit: {game.TargetsHit} of {game.Targets.Count}" : $"Camps taken: {game.camps.Taken} of {game.camps.all.Count}";
            shots.color = s.left <= s.n.shots / 4 && !s.Reloading ? UiKit.Accent : UiKit.Ink;

            if (p.Speed > 1f) Used("walk");
            if (p.Running && p.Speed > p.TopSpeed) Used("run");
            if (p.jumps > 0) Used("jump");
            if (p.ducked > 0.9f) Used("duck");
            if (p.aimed > 0.9f) Used("aim");
            if (s.fired > 0) Used("shoot");
            if (s.Reloading) Used("reload");
            events.Step(dt, TipsBottom - 6f);
        }
    }
}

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
        public RectTransform cross;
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
            dark = Mathf.MoveTowards(dark, 0f, dt / 1.2f);
            fade.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, dark));
            // The four lines stand as far apart as the shots can stray.
            float gap = 7f + 450f * Mathf.Tan(s.Spread * Mathf.Deg2Rad) / Mathf.Tan(game.cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < 4; i++) ticks[i].anchoredPosition = Quaternion.Euler(0f, 0f, i * 90f) * Vector3.right * gap;
            for (int i = 0; i < 4; i++) ticks[i].gameObject.SetActive(p.aimed < 0.5f);
            crossGroup.alpha = p.Running || s.Reloading ? 0.35f : 1f;
            damage.color = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, Mathf.Clamp01(2.2f - struck / 0.5f));
            prompt.text = game.AtBench ? "<b>E</b>  change your gun" : "";
            mark.alpha = Mathf.Clamp01(1.6f - struck / 0.18f);
            shots.text = s.Reloading ? "Reloading" : s.left + " / " + s.n.shots;
            targets.text = $"Targets hit: {game.TargetsHit} of {game.Targets.Count}";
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

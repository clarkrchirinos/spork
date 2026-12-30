using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// What just happened, in small words down the left side of the screen: the newest on top, each for a while, then it fades.
    public class EventList
    {
        /// How many there are at most, how wide they are, how long one stays (at least) and how long it takes to fade.
        public const int Most = 4;
        public const float Wide = 340f, Least = 9f, Fade = 1.5f;
        const float Left = 16f, Gap = 5f, Pad = 10f;
        static readonly Color Bad = new Color(1f, 0.72f, 0.64f);

        class Line { public Text text; public RectTransform box; public CanvasGroup group; public float until, high; }
        readonly List<Line> lines = new List<Line>();
        readonly RectTransform root;
        float clock, top;

        public int Showing => lines.Count;
        /// The newest one's words (also when it is gone already).
        public string Last { get; private set; } = "";
        public float LowestY => lines.Count == 0 ? top : lines[lines.Count - 1].box.offsetMin.y;

        public EventList(Transform parent) => all = (root = UiKit.Rect("Events", parent).Fill(0f)).gameObject.AddComponent<CanvasGroup>();
        readonly CanvasGroup all;
        /// 0: out of sight for a while. (They wait.)
        public float Seen { get => all.alpha; set => all.alpha = value; }

        /// Where the last thing was that has a place (Space goes there; null: nothing yet).
        public Vector3? Where { get; private set; }
        int placed;

        /// at: where it happened.
        public void Add(string words, float secs = 5f, bool bad = false, Vector3? at = null)
        {
            if (at.HasValue) { Where = at; if (placed++ < 3) words += "  <color=#ffd27a>(<b>Space</b>: go there)</color>"; }
            float until = clock + Mathf.Max(Least, secs + 4f);
            // (The same news twice running is only said once.)
            if (lines.Count > 0 && lines[0].text.text == words) { lines[0].until = until; return; }
            Last = words;
            var t = UiKit.Label(root, words, 16, bad ? Bad : UiKit.Ink, TextAnchor.MiddleLeft);
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            // (A faint dark patch behind it keeps it readable on any ground.)
            var patch = UiKit.Box(root, "news", new Color(0.1f, 0.05f, 0.08f, 0.74f), UiKit.Round);
            patch.raycastTarget = false;
            t.transform.SetParent(patch.transform, false);
            t.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(Pad, -100f), new Vector2(Wide - Pad, 0f));
            float high = t.preferredHeight + Pad * 1.2f;
            t.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(Pad, 0f), new Vector2(-Pad, 0f));
            lines.Insert(0, new Line { text = t, box = patch.rectTransform, group = patch.gameObject.AddComponent<CanvasGroup>(), until = until, high = high });
            while (lines.Count > Most) Drop(lines.Count - 1);
            Lay();
        }

        void Drop(int i)
        {
            CellAssets.Kill(lines[i].box.gameObject);
            lines.RemoveAt(i);
        }

        void Lay()
        {
            float y = top;
            foreach (var l in lines)
            {
                l.box.Place(Vector2.up, Vector2.up, new Vector2(Left, y - l.high), new Vector2(Left + Wide, y));
                y -= l.high + Gap;
            }
        }

        /// below: where the list starts (dots down from the top of the screen, so below 0).
        public void Step(float dt, float below)
        {
            clock += dt;
            if (!Mathf.Approximately(top, below)) { top = below; Lay(); }
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                float left = lines[i].until - clock;
                if (left <= 0f) { Drop(i); Lay(); }
                else lines[i].group.alpha = Mathf.Min(1f, left / Fade);
            }
        }
    }
}

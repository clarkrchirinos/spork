using System.Collections.Generic;
using System.Linq;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The tribe stage's screen: who is picked, the keys, messages, the box being dragged, and a dot over everyone picked
    /// (so they can be found under the trees too). Stores, jobs and buildings come with the village.
    public class TribeHud : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public Text pickedText, toastText, keysText;
        Image pickedBox, toastBox;
        RectTransform box;
        readonly List<RectTransform> dots = new List<RectTransform>();
        float toastUntil, clock;

        public bool ToastShowing => toastBox.gameObject.activeSelf;
        public bool BoxShowing => box.gameObject.activeSelf;
        public int DotsShowing => dots.Count(d => d.gameObject.activeSelf);

        const string Keys = "<b>Move</b>  W A S D, arrows or screen edge\n<b>Zoom</b>  scroll wheel\n<b>Turn</b>  Q, E or drag with the middle button\n"
            + "<b>Pick</b>  click, or drag a box\n<b>Same job</b>  double click\n<b>Send</b>  right click\n<b>Village, chief</b>  F, F again";

        public void Build()
        {
            Canvas = UiKit.MakeCanvas(gameObject, 10);
            var root = Canvas.transform;

            var keys = UiKit.Box(root, "Keys", new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 0.72f), UiKit.Round);
            keys.raycastTarget = false;
            keys.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(16f, 16f), new Vector2(386f, 206f));
            keysText = UiKit.Label(keys.transform, Keys, 16, UiKit.Ink);
            keysText.supportRichText = true;
            keysText.lineSpacing = 1.2f;
            keysText.rectTransform.Fill(14f);

            pickedBox = Bar(root, "Picked", new Vector2(0.5f, 0f), 20f, 260f, 24, out pickedText);
            toastBox = Bar(root, "Toast", new Vector2(0.5f, 1f), -84f, 370f, 22, out toastText);
            toastBox.gameObject.SetActive(false);

            var b = UiKit.Box(root, "Box", new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.2f));
            b.raycastTarget = false;
            b.gameObject.AddComponent<Outline>().effectColor = UiKit.Accent;
            box = b.rectTransform;
            box.gameObject.SetActive(false);
            SetPicked(new List<Member>());
        }

        static Image Bar(Transform root, string name, Vector2 anchor, float y, float half, int size, out Text text)
        {
            var bar = UiKit.Box(root, name, UiKit.Panel, UiKit.Round);
            bar.raycastTarget = false;
            bar.rectTransform.Place(anchor, anchor, new Vector2(-half, y), new Vector2(half, y + 60f));
            text = UiKit.Label(bar.transform, "", size, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            return bar;
        }

        public void Toast(string text, float secs = 4f)
        {
            toastText.text = text;
            toastBox.gameObject.SetActive(true);
            toastUntil = clock + secs;
        }

        /// Who is picked, in words: "Chief, 2 gatherers, 1 guard".
        public static string Words(List<Member> picked)
        {
            var bits = new List<string>();
            if (picked.Any(m => m.chief)) bits.Add("Chief");
            foreach (var g in picked.Where(m => !m.chief).GroupBy(m => m.job).OrderBy(g => g.Key))
            {
                string name = g.Key == Job.None ? "member" : g.Key.ToString().ToLowerInvariant();
                bits.Add(g.Count() + " " + name + (g.Count() == 1 ? "" : "s"));
            }
            return string.Join(", ", bits);
        }

        public void SetPicked(List<Member> picked)
        {
            pickedBox.gameObject.SetActive(picked.Count > 0);
            string words = Words(picked);
            if (pickedText.text != words) pickedText.text = words;
        }

        /// Puts something at a spot on the screen (in dots from the bottom left).
        void At(RectTransform rt, Vector2 min, Vector2 max)
        {
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            rt.Place(new Vector2(min.x / w, min.y / h), new Vector2(max.x / w, max.y / h), Vector2.zero, Vector2.zero);
        }

        public void Step(float dt, Orders orders, Camera cam)
        {
            clock += dt;
            if (ToastShowing && clock > toastUntil) toastBox.gameObject.SetActive(false);
            SetPicked(orders.picked);
            box.gameObject.SetActive(orders.box.HasValue);
            if (orders.box.HasValue) At(box, orders.box.Value.min, orders.box.Value.max);
            while (dots.Count < orders.picked.Count)
            {
                var d = UiKit.Box(Canvas.transform, "dot", UiKit.Accent, UiKit.Circle);
                d.raycastTarget = false;
                d.type = Image.Type.Simple;
                d.gameObject.AddComponent<Outline>().effectColor = UiKit.AccentInk;
                d.transform.SetAsFirstSibling();
                dots.Add(d.rectTransform);
            }
            for (int i = 0; i < dots.Count; i++)
            {
                var p = i < orders.picked.Count ? cam.WorldToViewportPoint(orders.picked[i].Position + Vector3.up * (orders.picked[i].Height + 0.5f)) : Vector3.back;
                bool on = p.z > 0f;
                if (dots[i].gameObject.activeSelf != on) dots[i].gameObject.SetActive(on);
                if (!on) continue;
                float r = orders.picked[i].chief ? 8f : 5.5f;
                dots[i].Place(p, p, new Vector2(-r, -r), new Vector2(r, r));
            }
        }
    }
}

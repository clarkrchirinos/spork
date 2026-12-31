using System;
using System.Collections.Generic;
using Spork.Menu;
using Spork.ModernWarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// "Your last city has fallen": the mornings one can go back to, each with a small picture, and the way to the main menu.
    public class FallenCard : MonoBehaviour
    {
        public Canvas canvas;
        public readonly List<Button> mornings = new List<Button>();
        public Button menu;
        CanvasGroup group;
        static readonly Vector2 Mid = Vector2.one * 0.5f;

        public void Build(List<Mornings.Morning> all, Action<Mornings.Morning> pick)
        {
            canvas = UiKit.MakeCanvas(gameObject, 30);
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            const float wide = 236f, gap = 18f;
            float whole = Mathf.Max(640f, all.Count * (wide + gap) + gap), half = whole * 0.5f, high = all.Count > 0 ? 420f : 230f;
            var card = UiKit.Box(canvas.transform, "Card", UiKit.Panel, UiKit.Round).rectTransform.Place(Mid, Mid, new Vector2(-half, -high * 0.5f), new Vector2(half, high * 0.5f));
            Text Say(string words, int size, Color ink, float down, FontStyle style)
            {
                var t = UiKit.Label(card, words, size, ink, TextAnchor.MiddleCenter, style);
                t.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(20f, -down - 40f), new Vector2(-20f, -down));
                return t;
            }
            Say("Your last city has fallen", 32, UiKit.Ink, 22f, FontStyle.Bold);
            Say(all.Count > 0 ? "But you know now how they come. Go back to a morning and try again." : "But you know now how they come. Begin again from the main menu.", 19, UiKit.Muted, 66f, FontStyle.Normal);
            float from = -(all.Count * (wide + gap) - gap) * 0.5f;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                var b = UiKit.Btn(card, "morning " + i, "", 18, UiKit.ButtonBg, UiKit.Ink, () => pick(m));
                float x = from + i * (wide + gap);
                ((RectTransform)b.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, -330f), new Vector2(x + wide, -122f));
                var well = UiKit.Box(b.transform, "well", new Color(0.35f, 0.62f, 0.68f), UiKit.Round);
                well.raycastTarget = false;
                well.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(10f, -140f), new Vector2(-10f, -10f));
                well.gameObject.AddComponent<Mask>();
                if (m.picture != null)
                {
                    var p = UiKit.Rect("picture", well.transform).Fill().gameObject.AddComponent<RawImage>();
                    (p.texture, p.raycastTarget) = (m.picture, false);
                }
                var name = UiKit.Label(b.transform, m.Day == 1 ? "The first morning" : "The morning of day " + m.Day, 18, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                name.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(4f, 32f), new Vector2(-4f, 60f));
                int cities = m.data.modern.towns.FindAll(t => t.owner == 0).Count;
                var more = UiKit.Label(b.transform, $"{(cities > 1 ? cities + " cities  ·  " : "")}kept {When(m.data.savedAt)}", 15, UiKit.Muted, TextAnchor.MiddleCenter);
                more.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(4f, 9f), new Vector2(-4f, 33f));
                mornings.Add(b);
            }
            menu = UiKit.Btn(card, "Main menu", "Main menu", 20, UiKit.ButtonBg, UiKit.Ink, () => MainMenu.Load(MainMenu.SceneName));
            ((RectTransform)menu.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-110f, 20f), new Vector2(110f, 68f));
        }

        /// The time of day it was kept, and the date too if that wasn't today.
        static string When(string saved) => DateTime.TryParse(saved, out var t) ? t.Date == DateTime.Now.Date ? "at " + t.ToString("HH:mm") : t.ToString("yyyy-MM-dd HH:mm") : saved;

        public void Step(float dt) => group.alpha = Mathf.MoveTowards(group.alpha, 1f, dt * 1.6f);
    }
}

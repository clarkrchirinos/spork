using System.Collections.Generic;
using System.Linq;
using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// What the screen shows on foot, and only when it matters: a small dot to aim with, how hot the lance is, your health when you are hurt, the names
    /// the scanner finds, and your weapons for a moment after you change them.
    public class WalkHud
    {
        const int Names = 14;
        readonly SpaceStageGame game;
        readonly RectTransform root;
        readonly Image dot, ring;
        readonly RectTransform health, heat, strip;
        readonly Image healthFill, heatFill;
        readonly CanvasGroup stripGroup, healthGroup;
        readonly Text keys;
        class Tag { public RectTransform box; public Text name, about; public CanvasGroup group; public Image point; }
        readonly List<Tag> tags = new List<Tag>();
        float told, hurtShown;

        public int TagsShown => tags.Count(t => t.box.gameObject.activeSelf);
        public bool Aims => dot.gameObject.activeSelf;
        public string Keys => keys.text;
        public bool HealthShows => healthGroup.alpha > 0.5f;

        public WalkHud(SpaceStageGame g, Transform on)
        {
            game = g;
            root = UiKit.Rect("On foot", on).Fill();
            var mid = Vector2.one * 0.5f;
            Image Round(string name, float size, Color c) { var i = UiKit.Box(root, name, c, UiKit.Circle); i.type = Image.Type.Simple; i.rectTransform.anchorMin = i.rectTransform.anchorMax = mid; i.rectTransform.sizeDelta = Vector2.one * size; return i; }
            ring = Round("aim edge", 13f, new Color(0f, 0f, 0.05f, 0.55f));
            dot = Round("aim", 8f, Color.white);
            (heat, heatFill) = Bar(new Vector2(-34f, -34f), new Vector2(34f, -28f), mid);
            (health, healthFill) = Bar(new Vector2(-130f, 24f), new Vector2(130f, 38f), new Vector2(0.5f, 0f));
            healthGroup = health.parent.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < Names; i++)
            {
                var t = new Tag { box = UiKit.Rect("name", root) };
                t.box.anchorMin = t.box.anchorMax = mid;
                t.box.sizeDelta = new Vector2(280f, 50f);
                t.group = t.box.gameObject.AddComponent<CanvasGroup>();
                t.name = UiKit.Label(t.box, "", 19, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
                t.about = UiKit.Label(t.box, "", 15, UiKit.Ink, TextAnchor.UpperCenter);
                t.about.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(0f, 0f), new Vector2(0f, -24f));
                t.point = UiKit.Box(t.box, "point", UiKit.Ink, Pictures.Pointer);
                t.point.type = Image.Type.Simple;
                t.point.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-7f, -10f), new Vector2(7f, 4f));
                t.point.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                foreach (var x in new[] { t.name, t.about }) { var s = x.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0f, 0f, 0.05f, 0.85f); s.effectDistance = new Vector2(1.5f, -1.5f); }
                t.box.gameObject.SetActive(false);
                tags.Add(t);
            }
            var b = UiKit.Box(root, "weapons", new Color(0.05f, 0.06f, 0.12f, 0.6f), UiKit.Round);
            strip = b.rectTransform;
            stripGroup = b.gameObject.AddComponent<CanvasGroup>();
            keys = UiKit.Label(b.transform, "", 18, UiKit.Ink, TextAnchor.MiddleCenter);
            keys.supportRichText = true;
            keys.rectTransform.Fill();
        }

        (RectTransform, Image) Bar(Vector2 min, Vector2 max, Vector2 at)
        {
            var fill = UiKit.Meter(root, UiKit.FillColor, out var image);
            var well = (RectTransform)fill.parent;
            well.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.12f, 0.7f);
            well.Place(at, at, min, max);
            return (fill, image);
        }

        /// Another weapon is in hand: shows for a moment which ones there are.
        public void Tell(Arms a)
        {
            told = 4.5f;
            var all = new List<string>();
            for (int i = 0; i < Arms.Many; i++) if (a.Has((Weapon)i)) all.Add($"<b>{i + 1}</b>  " + ((int)a.now == i ? $"<color=#FFB52E><b>{Arms.Name((Weapon)i)}</b></color>" : Arms.Name((Weapon)i)));
            keys.text = all.Count == 1 ? all[0] + ":  " + Arms.About(a.now) : string.Join("       ", all);
            float half = keys.preferredWidth * 0.5f + 22f;
            strip.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-half, 52f), new Vector2(half, 88f));
        }

        static void Show(Component c, bool on) { if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }

        public void Step(float dt, System.Func<Vector3, float, (Vector2 at, bool seen)> spot)
        {
            var v = game.visit;
            var x = v != null ? v.explore : null;
            bool on = x != null && x.arms != null && v.part == Visit.Part.Walk;
            Show(root, on);
            if (!on) { hurtShown = 0f; return; }
            var a = x.arms;
            bool aims = a.drawn && x.CanAct;
            Show(dot, aims || v.eyes);
            Show(ring, aims || v.eyes);
            dot.color = aims && a.at != null ? UiKit.Accent : new Color(1f, 1f, 1f, aims ? 0.95f : 0.45f);
            dot.rectTransform.sizeDelta = Vector2.one * (aims && a.at != null ? 11f : 7f);
            Show(heat.parent, aims && a.heat > 0.02f);
            if (a.heat > 0.02f) { UiKit.SetMeter(heat, a.heat, 1f); heatFill.color = a.tooHot ? new Color(1f, 0.3f, 0.2f) : Color.Lerp(UiKit.Accent, new Color(1f, 0.4f, 0.2f), a.heat * a.heat); }
            float well = v.player.health;
            hurtShown = Mathf.MoveTowards(hurtShown, well < 0.995f ? 1f : 0f, dt * (well < 0.995f ? 6f : 0.8f));
            healthGroup.alpha = hurtShown;
            UiKit.SetMeter(health, well, 2f);
            healthFill.color = Color.Lerp(new Color(1f, 0.36f, 0.28f), UiKit.FillColor, Mathf.InverseLerp(0.2f, 0.6f, well));
            told = Mathf.Max(0f, told - dt);
            stripGroup.alpha = Mathf.Clamp01(told * 2f);
            // The names. (None over another: the lower one goes down.)
            int n = 0;
            var taken = new List<Vector2>();
            foreach (var m in x.marks)
            {
                if (n >= Names) break;
                if (x.clock < m.from || !(m.at() is Vector3 w)) continue;
                var (at, seen) = spot(w, 20f);
                if (!seen) continue;
                at.y += 26f;
                for (int k = 0; k < 6 && taken.Exists(o => Mathf.Abs(o.x - at.x) < 170f && Mathf.Abs(o.y - at.y) < 44f); k++) at.y += 46f;
                taken.Add(at);
                var t = tags[n++];
                Show(t.box, true);
                t.box.anchoredPosition = at;
                t.group.alpha = Mathf.Clamp01((x.clock - m.from) * 5f) * Mathf.Clamp01((m.until - x.clock) * 1.2f);
                if (t.name.text != m.name) t.name.text = m.name;
                if (t.about.text != m.about) t.about.text = m.about;
                t.name.color = t.point.color = m.colour;
            }
            for (; n < Names; n++) Show(tags[n].box, false);
        }
    }
}

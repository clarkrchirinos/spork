using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The brush of the vehicle maker: a click fills the panel under it with the chosen color.
    public partial class DesignMaker
    {
        public const string BrushHelp = "Pick a color, then click a panel to fill it. Hold and drag to fill more.", EraserHelp = "Click a panel, and it has its first color again.";
        /// Is the brush what is open of the paint (or the colors of the whole vehicle)?
        public bool brushOpen { get; private set; } = true;
        /// What is on the brush. rubs: nothing, it takes the color off again.
        public Color brushColor { get; private set; } = CreatureEditor.Swatches[8];
        public bool rubs { get; private set; }
        bool Brushes => folder == Paint && brushOpen && Held == null && Grabbed == null && handling < 0;
        /// Is the button held on the vehicle? Has anything been filled since?
        bool stroking, stroked;
        Vector2 strokedAt;
        string previewed = "";
        RectTransform brush;
        Image brushTip;

        public void OpenBrush(bool yes) { brushOpen = yes; Say(yes ? BrushHelp : PaintHelp); Refresh(); }
        public void TakeColor(Color c) { (brushColor, rubs) = (c, false); previewed = ""; Say(BrushHelp); Refresh(); }
        public void TakeEraser() { rubs = true; previewed = ""; Say(EraserHelp); Refresh(); }

        /// The panels that a click there would fill: the one under it; with the mirror on, the one across from it, too.
        List<(DesignPart part, int number, int side)> PanelsAt(Vector2 screen)
        {
            var all = new List<(DesignPart, int, int)>();
            var ray = Local(game.cam.ScreenPointToRay(screen));
            if (!body.PanelAt(ray, out var part, out int number, out int side, out var at)) return all;
            all.Add((part, number, mirror ? 0 : side));
            if (!mirror || side != 0) return all;
            // (Seen in a mirror, from right before that place.)
            var way = Side(ray.direction, true);
            if (body.PanelAt(new Ray(Side(at, true) - way * 0.03f, way), out var other, out int across, out int on, out _) && on == 0 && other.id == part.id && (other != part || across != number)) all.Add((other, across, 0));
            return all;
        }

        void Brush(Vector2 at, bool overUi, bool pressed, bool down, float wheel, Vector2 moved)
        {
            if (Hover != null) { Hover = null; Refresh(); }
            if (!down) stroking = orbiting = false;
            var under = overUi && !stroking || orbiting ? new List<(DesignPart part, int number, int side)>() : PanelsAt(at);
            if (pressed && !overUi)
            {
                pages.gameObject.SetActive(false);
                if (under.Count > 0) (stroking, stroked, strokedAt) = (true, false, at); else (orbiting, orbited, pressedAt) = (true, false, at);
            }
            if (stroking)
            {
                // (A quick hand jumps over what lies between.)
                int steps = Mathf.Clamp(Mathf.CeilToInt((at - strokedAt).magnitude / 14f), 1, 8);
                for (int i = 1; i < steps; i++) Fill(PanelsAt(Vector2.Lerp(strokedAt, at, i / (float)steps)));
                Fill(under);
                strokedAt = at;
            }
            else if (orbiting) Orbit(at, moved);
            else if (Mathf.Abs(wheel) > 0.01f && !overUi) zoom = Mathf.Clamp(zoom * (wheel > 0f ? 0.93f : 1.075f), 0.4f, 1.8f);

            // How it would look.
            string now = stroking ? "" : string.Join(" ", under.Select(p => $"{p.part.key}/{p.number}/{p.side}"));
            if (now != previewed)
            {
                previewed = now;
                if (now == "") body.Unpreview(); else body.Preview(under, rubs ? Color.white : brushColor, rubs ? 0.35f : 0.75f);
            }
            brush.gameObject.SetActive(!overUi && !orbiting);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, at, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var spot);
            brush.localPosition = spot;
        }

        /// Fills these panels. All that is filled before the button is let go is one step to undo.
        void Fill(List<(DesignPart part, int number, int side)> which)
        {
            Color? c = rubs ? (Color?)null : brushColor;
            if (which.All(p => Has(p.part, p.number, p.side, c))) return;
            if (!stroked) { stroked = true; Begin(); blocky = null; }
            foreach (var (part, number, side) in which) part.Fill(number, side, c);
            previewed = "";
            Shape_();
            game.sounds.War("Part", game.cam.transform.position, 0.35f, 0.05f);
            Refresh();
        }
        static bool Has(DesignPart p, int number, int side, Color? c)
        {
            foreach (int on in side != 0 || !p.Both ? new[] { side } : new[] { 1, -1 })
            {
                var now = p.Filled(number, on);
                if (now.HasValue != c.HasValue || c.HasValue && !Same(now.Value, c.Value)) return false;
            }
            return true;
        }

        /// Nothing of it is seen while anything else is open.
        void RestBrush()
        {
            if (Brushes) return;
            stroking = false;
            brush.gameObject.SetActive(false);
            if (previewed == "") return;
            previewed = "";
            body.Unpreview();
        }

        // ---------- On the screen ----------

        Button brushTab, wholeTab, eraser;
        RectTransform brushBox, wholeBox;
        readonly List<(Color color, Image ring)> brushDots = new List<(Color, Image)>();

        void BuildBrush(Transform root)
        {
            brushTab = UiKit.Btn(paintBox, "Brush", "Brush", 19, UiKit.ButtonBg, UiKit.Ink, () => OpenBrush(true));
            At(brushTab, TopLeft, 0f, -42f, 151f, 0f);
            wholeTab = UiKit.Btn(paintBox, "Whole", "All of it", 19, UiKit.ButtonBg, UiKit.Ink, () => OpenBrush(false));
            At(wholeTab, TopLeft, 157f, -42f, 308f, 0f);
            brushBox = At(UiKit.Rect("brush", paintBox), TopLeft, 0f, -600f, 312f, -54f);
            wholeBox = At(UiKit.Rect("whole", paintBox), TopLeft, 0f, -600f, 312f, -50f);
            var colors = CreatureEditor.Swatches.Concat(new[] { new Color(1f, 0.98f, 0.94f), new Color(0.07f, 0.07f, 0.09f), new Color(0.92f, 0.68f, 0.28f), new Color(0.6f, 0.13f, 0.15f), Design.Wood }).ToArray();
            for (int i = 0; i < colors.Length; i++)
            {
                var c = colors[i];
                c.a = 1f;
                var ring = UiKit.Box(brushBox, "swatch", Color.clear, UiKit.Circle);
                ring.type = Image.Type.Simple;
                At(ring, TopLeft, i % 5 * 62f, -58f - i / 5 * 64f, i % 5 * 62f + 58f, -i / 5 * 64f);
                var dot = UiKit.Btn(ring.transform, "color", "", 12, c, c, () => TakeColor(c), UiKit.Circle);
                ((RectTransform)dot.transform).Fill(5f);
                brushDots.Add((c, ring));
            }
            eraser = UiKit.Btn(brushBox, "Eraser", "Eraser", 19, UiKit.ButtonBg, UiKit.Ink, TakeEraser);
            At(eraser, TopLeft, 0f, -310f, 308f, -264f);

            // The brush at the cursor: its tip is right where the click goes.
            brush = UiKit.Rect("the brush", root);
            brush.anchorMin = brush.anchorMax = brush.pivot = new Vector2(0.5f, 0.5f);
            brush.sizeDelta = Vector2.zero;
            foreach (var (icon, color) in new[] { (Icon.BrushEdge, new Color(0.13f, 0.07f, 0.05f)), (Icon.BrushStick, new Color(0.96f, 0.8f, 0.55f)), (Icon.BrushTip, Color.white) })
            {
                var pic = UiKit.Rect("part", brush).gameObject.AddComponent<Image>();
                pic.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
                (pic.sprite, pic.color, pic.raycastTarget) = (Drawn(icon), color, false);
                brushTip = pic;
            }
            brush.gameObject.SetActive(false);
        }

        void RefreshBrush()
        {
            brushBox.gameObject.SetActive(brushOpen);
            wholeBox.gameObject.SetActive(!brushOpen);
            foreach (var (b, on) in new[] { (brushTab, brushOpen), (wholeTab, !brushOpen), (eraser, rubs) })
            {
                b.image.color = on ? UiKit.Accent : UiKit.ButtonBg;
                b.GetComponentInChildren<Text>().color = on ? UiKit.AccentInk : UiKit.Ink;
            }
            foreach (var (c, ring) in brushDots) ring.color = !rubs && Same(c, brushColor) ? UiKit.Ink : Color.clear;
            brushTip.color = rubs ? new Color(1f, 0.72f, 0.74f) : brushColor;
        }
    }
}

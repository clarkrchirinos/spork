using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// Skips a scene when any key or the mouse is held for a second, with a ring that fills up meanwhile (as in the opening
    /// scene). Whatever is still held from before the scene began doesn't count until it has been let go.
    public class HoldToSkip
    {
        public const float Hold = 1f;
        public float held;
        readonly RectTransform box;
        readonly Image fill;
        bool ready;

        public HoldToSkip(Transform root)
        {
            box = UiKit.Rect("Hold to skip", root).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-330f, 34f), new Vector2(-36f, 118f));
            UiKit.Label(box, "Hold to skip", 24, UiKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold).rectTransform.offsetMax = new Vector2(-100f, 0f);
            var ring = UiKit.Box(box, "Ring", new Color(0f, 0f, 0f, 0.45f), UiKit.Circle);
            ring.type = Image.Type.Simple;
            ring.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, -42f), new Vector2(0f, 42f));
            fill = UiKit.Box(ring.transform, "Fill", UiKit.Accent, UiKit.Circle);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
            fill.rectTransform.Fill();
            var hole = UiKit.Box(ring.transform, "Hole", new Color(0.03f, 0.05f, 0.08f, 0.9f), UiKit.Circle);
            hole.type = Image.Type.Simple;
            hole.rectTransform.Fill(14f);
            Reset();
        }

        public void Reset()
        {
            held = 0f;
            ready = false;
            box.gameObject.SetActive(false);
        }

        /// Is any key or mouse button held now?
        public static bool Holding
        {
            get
            {
                var kb = Keyboard.current;
                var m = Mouse.current;
                return kb != null && kb.anyKey.isPressed || m != null && (m.leftButton.isPressed || m.rightButton.isPressed);
            }
        }

        /// One moment. True when it has been held for long enough.
        public bool Step(float dt, bool holding)
        {
            if (!holding) { ready = true; held = 0f; }
            else if (ready) held += dt;
            bool done = held >= Hold;
            if (done) held = 0f;
            if (box.gameObject.activeSelf != held > 0f) box.gameObject.SetActive(held > 0f);
            fill.fillAmount = Mathf.Clamp01(held / Hold);
            if (done) ready = false;
            return done;
        }
    }
}

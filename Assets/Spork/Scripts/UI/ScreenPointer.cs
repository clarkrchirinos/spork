using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The arrow that shows the way to a place: it glides round the middle of the screen (or bobs over the place when it is
    /// in view), with how far away it is under it. The fish and creature stages use it.
    public class ScreenPointer
    {
        readonly Canvas canvas;
        readonly RectTransform pointer, arrow, distanceRt;
        readonly CanvasGroup pointerGroup;
        public readonly Text distanceText;
        /// Where the arrow is now (screen pixels), which way it points, and whether it was showing last step.
        Vector2 pointerPos;
        float pointerAngle, pointerClock;
        bool pointerShown;
        /// A word or two shown with the distance ("new nest"), or empty.
        public string note = "";

        public bool Showing => pointer.gameObject.activeSelf && pointerGroup.alpha > 0f;
        public Vector2 ScreenPos => pointerPos;
        public float Angle => pointerAngle;

        public ScreenPointer(Canvas onCanvas)
        {
            canvas = onCanvas;
            pointer = UiKit.Rect("Pointer", canvas.transform);
            pointer.anchorMin = pointer.anchorMax = Vector2.zero;
            pointer.sizeDelta = new Vector2(80f, 80f);
            pointerGroup = pointer.gameObject.AddComponent<CanvasGroup>();
            pointerGroup.blocksRaycasts = false;
            pointerGroup.alpha = 0f;
            var arrowImg = UiKit.Box(pointer, "Arrow", UiKit.Accent, FishHud.ArrowSprite());
            arrowImg.raycastTarget = false;
            arrow = arrowImg.rectTransform;
            arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0.5f);
            arrow.sizeDelta = new Vector2(76f, 76f);
            arrow.anchoredPosition = Vector2.zero;
            distanceText = UiKit.Label(pointer, "", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            distanceText.raycastTarget = false;
            distanceText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            distanceRt = distanceText.rectTransform;
            distanceRt.anchorMin = distanceRt.anchorMax = new Vector2(0.5f, 0.5f);
            distanceRt.sizeDelta = new Vector2(200f, 48f);
            pointer.gameObject.SetActive(false);
        }

        /// How quickly the arrow glides to where it should be, how far it bobs over a place in view, and how close the
        /// player must be before the arrow goes away (it's there already).
        public const float PointerGlide = 9f, PointerBob = 9f, PointerHideWithin = 3f;
        /// How far from the middle of the screen the arrow circles when the place is out of view (canvas pixels).
        public const float RingWidth = 330f, RingHeight = 220f;

        /// Where the arrow should be and which way it should point, in screen pixels: over the place, pointing down, when
        /// it's in view; otherwise on an oval round the middle of the screen, pointing toward it.
        public Vector2 PointerGoal(Vector3 place, Camera cam, out float angle, out bool onScreen)
        {
            var sp = cam.WorldToScreenPoint(place);
            var size = new Vector2(cam.pixelWidth, cam.pixelHeight);
            float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            var c = size * 0.5f;
            onScreen = sp.z > 0f && sp.x > 70f * scale && sp.x < size.x - 70f * scale && sp.y > 70f * scale && sp.y < size.y - 190f * scale;
            if (onScreen)
            {
                angle = -90f;
                return new Vector2(sp.x, sp.y + 56f * scale);
            }
            var d = new Vector2(sp.x, sp.y) - c;
            if (sp.z < 0f) d = -d;
            var dir = d.sqrMagnitude > 1f ? d.normalized : Vector2.down;
            // A ring round the middle of the screen, close to the fish, where the eye already is (and clear of the meters
            // and the brain bar). It is wider than tall, like the screen.
            float a = Mathf.Min(RingWidth * scale, c.x - 90f * scale), b = Mathf.Min(RingHeight * scale, c.y - 120f * scale);
            float k = 1f / Mathf.Sqrt(dir.x * dir.x / (a * a) + dir.y * dir.y / (b * b));
            angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            return c + dir * k;
        }

        /// Points the arrow at a place in the world (null hides it), gliding there over dt seconds. `from` (the player)
        /// gives the distance shown under it.
        public void PointAt(Vector3? place, Camera cam, float dt = 1f / 60f, Vector3? from = null)
        {
            float dist = place.HasValue && from.HasValue ? (place.Value - from.Value).magnitude : float.MaxValue;
            bool show = place.HasValue && cam != null && dist > PointerHideWithin;
            // Fade in and out rather than popping.
            pointerGroup.alpha = Mathf.MoveTowards(pointerGroup.alpha, show ? 1f : 0f, dt * 4f);
            if (!show)
            {
                if (pointerGroup.alpha <= 0f) { pointer.gameObject.SetActive(false); pointerShown = false; }
                return;
            }
            pointer.gameObject.SetActive(true);
            pointerClock += dt;
            var goal = PointerGoal(place.Value, cam, out float angle, out bool onScreen);
            if (!pointerShown)
            {
                // Just appeared: start where it belongs.
                pointerPos = goal;
                pointerAngle = angle;
                pointerShown = true;
            }
            float k = 1f - Mathf.Exp(-PointerGlide * dt);
            pointerPos = Vector2.Lerp(pointerPos, goal, k);
            pointerAngle = Mathf.LerpAngle(pointerAngle, angle, k);
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            // A gentle bob along the way it points, and a soft pulse.
            var along = new Vector2(Mathf.Cos(pointerAngle * Mathf.Deg2Rad), Mathf.Sin(pointerAngle * Mathf.Deg2Rad));
            float bob = Mathf.Sin(pointerClock * 4f) * PointerBob * scale;
            pointer.anchoredPosition = (pointerPos + along * bob) / scale;
            arrow.localRotation = Quaternion.Euler(0f, 0f, pointerAngle);
            arrow.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(pointerClock * 4f + 1f));
            // The distance sits on the far side of the arrow from where it points.
            distanceRt.anchoredPosition = -along * 52f;
            distanceText.text = from.HasValue ? (note.Length > 0 ? note + "\n" : "") + Mathf.RoundToInt(dist) + " m" : "";
        }

    }
}

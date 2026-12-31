using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The handles round what is picked in the vehicle maker: three thin rings to turn it, and arrows to stretch it. They are drawn on the screen,
    /// over everything, and always as thick, however near it is.
    [RequireComponent(typeof(CanvasRenderer))]
    public class DesignHandles : MaskableGraphic
    {
        public const int None = -1, Rings = 0, Arrows = 3;
        static readonly Color[] paints = { new Color(0.98f, 0.45f, 0.36f), new Color(1f, 0.8f, 0.3f), new Color(0.36f, 0.86f, 0.84f) };
        const int Steps = 72;
        /// On the screen (0..1 each way): the rings, how much of each point is before it, and from where to where the arrows go.
        readonly Vector2[][] rings = { new Vector2[Steps + 1], new Vector2[Steps + 1], new Vector2[Steps + 1] };
        readonly bool[][] before = { new bool[Steps + 1], new bool[Steps + 1], new bool[Steps + 1] };
        readonly (Vector2 from, Vector2 to, bool on)[] arrows = new (Vector2, Vector2, bool)[3];
        public bool On { get; private set; }
        /// Which one the mouse is on.
        public int hot = None;
        /// Which way each arrow points: to the side that is turned to you.
        public readonly float[] side = { 1f, 1f, 1f };
        public Vector3 middle { get; private set; }
        public readonly Vector3[] axes = new Vector3[3];
        public float radius { get; private set; }

        public void Hide() { if (!On) return; On = false; SetVerticesDirty(); }

        /// Round this place, along these three ways. flat: it can't be made thicker. still: the arrows stay on their sides.
        /// away: this way it is away from what it sits on. An arrow that goes that way or the other way always points away from it.
        public void Show(Camera cam, Vector3 mid, Vector3 x, Vector3 y, Vector3 z, float wide, bool flat, bool still, Vector3 away = default)
        {
            On = true;
            middle = mid;
            (axes[0], axes[1], axes[2]) = (x, y, z);
            // (Never so small that nobody could grab it.)
            float far = Mathf.Max(0.05f, Vector3.Dot(mid - cam.transform.position, cam.transform.forward)), least = 0.075f * 2f * far * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            radius = Mathf.Max(wide, least);
            var eye = cam.transform.position;
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = axes[(i + 1) % 3], b = axes[(i + 2) % 3];
                for (int k = 0; k <= Steps; k++)
                {
                    float t = k * 2f * Mathf.PI / Steps;
                    var way = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                    rings[i][k] = cam.WorldToViewportPoint(mid + way * radius);
                    before[i][k] = Vector3.Dot(way, eye - mid) > -0.02f * radius;
                }
                if (!still) side[i] = Vector3.Dot(axes[i], Mathf.Abs(Vector3.Dot(axes[i], away)) > 0.5f ? away : eye - mid) >= 0f ? 1f : -1f;
                var to = axes[i] * side[i];
                Vector2 p = cam.WorldToViewportPoint(mid + to * radius * 1.12f), q = cam.WorldToViewportPoint(mid + to * radius * 1.42f);
                // (One that points right at you can't be pulled.)
                arrows[i] = (p, q, !(flat && i == 1) && Px(q - p, cam).magnitude > 0.012f * cam.pixelHeight);
            }
            SetVerticesDirty();
        }

        static Vector2 Px(Vector2 v, Camera cam) => new Vector2(v.x * cam.pixelWidth, v.y * cam.pixelHeight);
        static float Off(Vector2 p, Vector2 a, Vector2 b)
        {
            var d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-6f, d.sqrMagnitude));
            return (a + d * t - p).magnitude;
        }

        /// Which one is there: a ring (0 to 2), an arrow (3 to 5) or none. Each is at least 14 dots thick to the mouse.
        public int Under(Vector2 at, Camera cam)
        {
            if (!On) return None;
            float reach = Mathf.Max(8f, cam.pixelHeight * 0.0095f), least = reach;
            // (In the middle it is the thing itself that is grabbed, even if a ring goes across there.)
            Vector2 mid = cam.WorldToScreenPoint(middle), rim = cam.WorldToScreenPoint(middle + cam.transform.right * radius);
            if ((at - mid).magnitude < 0.42f * (rim - mid).magnitude) return None;
            int best = None;
            for (int i = 0; i < 3; i++)
                if (arrows[i].on && Off(at, Px(arrows[i].from, cam), Px(arrows[i].to, cam)) is float far && far < reach * 1.5f && far * 0.6f < least) (least, best) = (far * 0.6f, Arrows + i);
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < Steps; k++)
                {
                    float gone = Off(at, Px(rings[i][k], cam), Px(rings[i][k + 1], cam)) + (before[i][k] ? 0f : reach * 0.45f);
                    if (gone < least) (least, best) = (gone, Rings + i);
                }
            return best;
        }
        /// Where one can be grabbed, on the screen (for the checks).
        public Vector2 Grip(int which, Camera cam)
        {
            if (which >= Arrows) return Px(Vector2.Lerp(arrows[which - Arrows].from, arrows[which - Arrows].to, 0.6f), cam);
            for (int k = 0; k < Steps; k += 1) { var at = Px(rings[which][k], cam); if (before[which][k] && Under(at, cam) == which) return at; }
            return Px(rings[which][0], cam);
        }
        public bool Has(int which) => On && (which < Arrows || arrows[which - Arrows].on);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!On) return;
            var room = rectTransform.rect;
            Vector2 At(Vector2 v) => new Vector2(room.xMin + v.x * room.width, room.yMin + v.y * room.height);
            void Line(Vector2 a, Vector2 b, float wa, float wb, Color c)
            {
                var d = (b - a).normalized;
                var s = new Vector2(-d.y, d.x);
                // (With a soft edge.)
                for (int k = 0; k < 2; k++)
                {
                    float more = k == 0 ? 1.6f : 0f;
                    var col = k == 0 ? new Color(0.12f, 0.06f, 0.03f, c.a * 0.4f) : c;
                    int n = vh.currentVertCount;
                    vh.AddVert(a - s * (wa + more), col, Vector2.zero); vh.AddVert(a + s * (wa + more), col, Vector2.zero);
                    vh.AddVert(b + s * (wb + more), col, Vector2.zero); vh.AddVert(b - s * (wb + more), col, Vector2.zero);
                    vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n, n + 2, n + 3);
                }
            }
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < 3; i++)
                {
                    bool lit = hot == Rings + i, dim = hot != None && !lit;
                    var c = lit ? Color.Lerp(paints[i], Color.white, 0.45f) : paints[i];
                    for (int k = 0; k < Steps; k++)
                    {
                        if (before[i][k] != (pass == 1)) continue;
                        c.a = (before[i][k] ? 1f : 0.28f) * (dim ? 0.4f : 1f);
                        float w = lit ? 2.6f : 1.7f;
                        Line(At(rings[i][k]), At(rings[i][k + 1]), w, w, c);
                    }
                }
            for (int i = 0; i < 3; i++)
            {
                if (!arrows[i].on) continue;
                bool lit = hot == Arrows + i, dim = hot != None && !lit;
                var c = lit ? Color.Lerp(paints[i], Color.white, 0.45f) : paints[i];
                c.a = dim ? 0.4f : 1f;
                Vector2 a = At(arrows[i].from), b = At(arrows[i].to), d = (b - a).normalized;
                Line(a, b - d * 8f, lit ? 3.4f : 2.6f, lit ? 3.4f : 2.6f, c);
                Line(b - d * 12f, b + d * 5f, lit ? 11f : 9f, 0.4f, c);
            }
        }
    }
}

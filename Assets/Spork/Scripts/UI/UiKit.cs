using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Spork.UI
{
    /// Small helpers for building Spork's interface in code, with one shared look.
    public static class UiKit
    {
        /// Below this share of health the screen glows red, slowly, as a warning.
        public const float LowHealth = 0.3f;
        /// How strong that glow is at a moment (0 when there's plenty of health, or none).
        public static float LowHealthGlow(float health, float time) =>
            health > LowHealth || health <= 0f ? 0f : 0.07f + 0.05f * Mathf.Sin(time * 4f);

        /// While this is there (the tribe stage), everything is made of carved wood in warm colours.
        public static Object tribe;
        static bool Wooden => tribe != null;

        public static Color Panel => Wooden ? new Color(0.36f, 0.235f, 0.155f, 0.96f) : new Color(0.04f, 0.17f, 0.19f, 0.92f);
        public static Color Well => Wooden ? new Color(0.13f, 0.08f, 0.055f, 1f) : new Color(0.02f, 0.09f, 0.1f, 1f);
        public static Color Ink => Wooden ? new Color(1f, 0.96f, 0.87f) : new Color(0.93f, 0.99f, 0.97f);
        public static Color Muted => Wooden ? new Color(0.88f, 0.76f, 0.6f) : new Color(0.6f, 0.78f, 0.76f);
        public static readonly Color Accent = new Color(1f, 0.71f, 0.18f);
        public static readonly Color AccentInk = new Color(0.2f, 0.1f, 0.02f);
        public static readonly Color FillColor = new Color(0.42f, 0.92f, 0.62f);
        public static Color ButtonBg => Wooden ? new Color(0.56f, 0.32f, 0.165f, 1f) : new Color(0.12f, 0.34f, 0.36f, 1f);

        static Font font;
        static Sprite round, circle;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static Sprite Round => round != null ? round : (round = MakeRound(64, 18));
        public static Sprite Circle => circle != null ? circle : (circle = MakeRound(128, 64));

        static Sprite padlock;

        /// A padlock, drawn smooth: a round arch (the shackle) going into a rounded body, with a keyhole
        /// (a round hole over a slot that widens toward the bottom). Its colours are drawn in; use it untinted.
        public static Sprite Padlock => padlock != null ? padlock : (padlock = MakePadlock(128));

        static Sprite MakePadlock(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            float k = size / 128f;
            Color metal = new Color(0.86f, 0.93f, 0.92f), bodyLow = new Color(0.72f, 0.82f, 0.81f), arch = new Color(0.66f, 0.75f, 0.76f),
                hole = new Color(0.04f, 0.1f, 0.12f);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distances (in 128-pixel units, negative inside) to each shape.
                    var p = new Vector2((x + 0.5f) / k, (y + 0.5f) / k);
                    // The body: a rounded box.
                    var q = new Vector2(Mathf.Abs(p.x - 64f) - 40f + 14f, Mathf.Abs(p.y - 39f) - 33f + 14f);
                    float body = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - 14f;
                    // The shackle: a half ring on top, its two legs going down into the body.
                    const float archY = 80f, archR = 25f, thick = 6.5f;
                    float shackle = p.y >= archY
                        ? Mathf.Abs((p - new Vector2(64f, archY)).magnitude - archR) - thick
                        : Mathf.Max(Mathf.Abs(Mathf.Abs(p.x - 64f) - archR) - thick, 50f - p.y);
                    // The keyhole.
                    float round = (p - new Vector2(64f, 48f)).magnitude - 8.5f;
                    float t = Mathf.InverseLerp(46f, 22f, p.y);
                    float slot = Mathf.Max(Mathf.Abs(p.x - 64f) - Mathf.Lerp(3.2f, 6f, t), Mathf.Max(22f - p.y, p.y - 46f));
                    float key = Mathf.Min(round, slot);

                    float aArch = Mathf.Clamp01(0.5f - shackle * k), aBody = Mathf.Clamp01(0.5f - body * k), aKey = Mathf.Clamp01(0.5f - key * k);
                    // The body is a little darker toward the bottom, for a bit of shape.
                    var bodyCol = Color.Lerp(bodyLow, metal, Mathf.InverseLerp(10f, 60f, p.y));
                    var c = Color.Lerp(arch, bodyCol, aBody);
                    c = Color.Lerp(c, hole, aKey * aBody);
                    c.a = Mathf.Max(aArch, aBody);
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        /// shade: the colour at a point this many dots in from the edge, and this far up (0..1). None: plain white.
        /// wood: the same, but told how far across it is too. border: how much at the edge never stretches (none: the radius).
        static Sprite MakeRound(int size, int radius, System.Func<float, float, Color> shade = null, System.Func<float, float, float, Color> wood = null, float border = 0f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    var c = Color.white;
                    if (shade != null || wood != null)
                    {
                        float inside = Mathf.Min(radius - d, Mathf.Min(Mathf.Min(x + 0.5f, size - x - 0.5f), Mathf.Min(y + 0.5f, size - y - 0.5f)));
                        c = shade != null ? shade(inside, (y + 0.5f) / size) : wood(inside, (x + 0.5f) / size, (y + 0.5f) / size);
                    }
                    c.a *= a;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            if (border <= 0f) border = Mathf.Min(radius, size / 2f - 1f);
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        public static Canvas MakeCanvas(GameObject host, int order)
        {
            var c = host.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var scaler = host.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            host.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        /// Draws a canvas through a camera so it shows up in rendered screenshots.
        public static void CaptureWith(Canvas c, Camera cam)
        {
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = cam.nearClipPlane + 0.05f;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Fill(this RectTransform rt, float inset = 0f) =>
            rt.Place(Vector2.zero, Vector2.one, new Vector2(inset, inset), new Vector2(-inset, -inset));

        public static Image Box(Transform parent, string name, Color color, Sprite sprite = null)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            // Panels have a thin bright edge on top and a soft shadow, so they stand off from the picture behind.
            if (sprite != null && sprite == round && color == Panel)
            {
                if (Wooden) { img.sprite = Plank; img.type = Image.Type.Tiled; }
                Edge(img);
            }
            return img;
        }

        static Sprite plank, woodButton;

        /// Noise that comes round again after so many steps both ways.
        static float Loop(float x, float y, int nx, int ny)
        {
            float H(int a, int b) { float s = Mathf.Sin(((a % nx + nx) % nx) * 127.1f + ((b % ny + ny) % ny) * 311.7f) * 43758.55f; return s - Mathf.Floor(s); }
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float u = Mathf.SmoothStep(0f, 1f, x - i), v = Mathf.SmoothStep(0f, 1f, y - j);
            return Mathf.Lerp(Mathf.Lerp(H(i, j), H(i + 1, j), u), Mathf.Lerp(H(i, j + 1), H(i + 1, j + 1), u), v);
        }

        /// A board with a carved frame round it. The middle repeats, so its grain is as fine on a big panel as on a small one.
        static Sprite Plank => plank != null ? plank : (plank = MakeWood(256, 20, 24f));

        static Sprite MakeWood(int size, int radius, float border)
        {
            float inner = size - 2f * border;
            var s = MakeRound(size, radius, null, (d, x, y) =>
            {
                float px = (x * size - border) / inner, py = (y * size - border) / inner;
                float grain = Loop(px * 4f, py * 52f, 4, 52) * 0.6f + Loop(px * 7f, py * 104f, 7, 104) * 0.4f;
                float v = 0.52f + 0.12f * grain + 0.07f * Loop(px * 2f, py * 9f, 2, 9);
                // The frame: a dark rim, a round light edge, and a groove inside it.
                float frame = 0.86f + 0.12f * grain + 0.12f * (y - 0.5f);
                float k = Mathf.Clamp01(8.5f - d);
                v = Mathf.Lerp(v, frame, k);
                v *= 1f - 0.45f * Mathf.Clamp01(2.4f - d) - 0.42f * Mathf.Clamp01(1f - Mathf.Abs(d - 9.6f) / 1.7f);
                return new Color(v, v, v, 1f);
            }, border);
            return s;
        }

        static Sprite edge, raised;
        /// The light on a panel's edge: bright along the top, faint below, with a breath of light over its upper part.
        static Sprite EdgeSprite => edge != null ? edge : (edge = MakeRound(64, 18, (d, y) =>
            new Color(1f, 1f, 1f, Mathf.Clamp01(1.7f - Mathf.Abs(d - 1.3f)) * Mathf.Lerp(0.06f, 0.3f, y) + 0.035f * Mathf.SmoothStep(0f, 1f, y))));
        /// A button that stands up a little: lighter toward the top, with a dark lip along the bottom.
        public static Sprite Raised => Wooden ? WoodButton : raised != null ? raised : (raised = MakeRound(64, 18, (d, y) =>
        {
            float v = Mathf.Lerp(0.8f, 0.93f, y);
            if (y > 0.5f) v = Mathf.Lerp(v, 1f, Mathf.Clamp01(2.6f - d) * 0.9f);
            else v = Mathf.Lerp(v, 0.55f, Mathf.Clamp01(3.4f - d) * Mathf.InverseLerp(0.5f, 0.1f, y));
            return new Color(v, v, v, 1f);
        }));

        /// A thick wooden button: the light falls on its top edge, and it has a dark lip below.
        static Sprite WoodButton => woodButton != null ? woodButton : (woodButton = MakeRound(64, 16, null, (d, x, y) =>
        {
            float grain = Loop(x * 2f, y * 15f, 2, 15);
            float v = Mathf.Lerp(0.72f, 0.88f, y) + 0.09f * (grain - 0.5f);
            if (y > 0.5f) v = Mathf.Lerp(v, 1f, Mathf.Clamp01(1f - Mathf.Abs(d - 2.6f) / 1.8f) * 0.85f);
            else v = Mathf.Lerp(v, 0.42f, Mathf.Clamp01(5f - d) * Mathf.InverseLerp(0.5f, 0.12f, y));
            v = Mathf.Lerp(v, 0.3f, Mathf.Clamp01(1.5f - d));
            return new Color(v, v, v, 1f);
        }));

        static void Edge(Image panel)
        {
            if (!Wooden)
            {
                var e = Rect("edge", panel.transform).Fill().gameObject.AddComponent<Image>();
                e.sprite = EdgeSprite;
                e.type = Image.Type.Sliced;
                e.raycastTarget = false;
            }
            var s = panel.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0.02f, 0.05f, 0.28f);
            s.effectDistance = new Vector2(0f, -4f);
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Rect("text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            rt.Fill();
            return t;
        }

        public static Button Btn(Transform parent, string name, string label, int size, Color bg, Color fg, UnityAction onClick, Sprite sprite = null)
        {
            var img = Box(parent, name, bg, sprite != null ? sprite : Raised);
            img.gameObject.AddComponent<Springy>();
            var b = img.gameObject.AddComponent<Button>();
            var cols = b.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(0.86f, 0.96f, 0.95f);
            cols.selectedColor = Color.white;
            cols.pressedColor = new Color(0.72f, 0.82f, 0.8f);
            cols.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            b.colors = cols;
            if (onClick != null) b.onClick.AddListener(onClick);
            Label(img.transform, label, size, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            return b;
        }

        /// A horizontal meter: a dark well with a coloured fill. Returns the fill to resize with SetMeter.
        public static RectTransform Meter(Transform parent, Color fill, out Image fillImage)
        {
            var well = Box(parent, "meter", Well, Round);
            fillImage = Box(well.transform, "fill", fill, Round);
            return fillImage.rectTransform;
        }

        public static void SetMeter(RectTransform fill, float value, float inset = 3f)
        {
            value = Mathf.Clamp01(value);
            fill.gameObject.SetActive(value > 0.005f);
            fill.Place(Vector2.zero, new Vector2(value, 1f), new Vector2(inset, inset), new Vector2(-inset, -inset));
        }
    }
}

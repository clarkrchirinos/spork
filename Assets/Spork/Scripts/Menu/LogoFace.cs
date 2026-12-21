using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.Menu
{
    /// The title brought to life: the O is a cell whose eyes follow the mouse and blink, and the whole title sways a little.
    public class LogoFace : MonoBehaviour
    {
        /// The logo picture: its size in pixels, how many of them one letter's height is, and where things are in it.
        /// (The picture is painted from these same numbers.)
        public const int Width = 2048, Height = 1024;
        public const float Letter = 425f, EyeRadius = 0.115f, EyeSide = 0.132f, EyeUp = 0.045f;
        public static readonly Vector2 CellMiddle = new Vector2(1036f, 395f);

        public readonly RectTransform[] pupils = new RectTransform[2];
        public readonly Image[] lids = new Image[2];
        RectTransform rt;
        Vector2 home;
        float clock, nextBlink = 2.5f;

        static Vector2 Eye(int i) => CellMiddle + new Vector2(i == 0 ? -EyeSide : EyeSide, EyeUp) * Letter;

        public void Build()
        {
            rt = (RectTransform)transform;
            home = rt.anchoredPosition;
            for (int i = 0; i < 2; i++)
            {
                RectTransform Round(string name, Transform parent, Color c, float radius, Vector2 at)
                {
                    var img = UiKit.Box(parent, name, c, UiKit.Circle);
                    img.type = Image.Type.Simple;
                    img.raycastTarget = false;
                    // Anchored to its place in the picture, so it stays there at any size.
                    var half = new Vector2(radius * Letter / Width, radius * Letter / Height);
                    var mid = new Vector2(at.x / Width, at.y / Height);
                    return img.rectTransform.Place(mid - half, mid + half, Vector2.zero, Vector2.zero);
                }
                pupils[i] = Round("Pupil", transform, new Color(0.09f, 0.05f, 0.16f), EyeRadius * 0.6f, Eye(i));
                var shine = UiKit.Box(pupils[i], "Shine", Color.white, UiKit.Circle);
                shine.type = Image.Type.Simple;
                shine.raycastTarget = false;
                shine.rectTransform.Place(new Vector2(0.52f, 0.54f), new Vector2(0.86f, 0.88f), Vector2.zero, Vector2.zero);
                lids[i] = Round("Lid", transform, new Color(0.12f, 0.6f, 0.62f), EyeRadius * 1.1f, Eye(i)).GetComponent<Image>();
                lids[i].type = Image.Type.Filled;
                lids[i].fillMethod = Image.FillMethod.Vertical;
                lids[i].fillOrigin = (int)Image.OriginVertical.Top;
                lids[i].fillAmount = 0f;
            }
            Step(0f, new Vector2(Screen.width * 0.7f, Screen.height * 0.4f));
        }

        void Update()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            Step(Time.unscaledDeltaTime, mouse != null ? mouse.position.ReadValue() : new Vector2(Screen.width * 0.7f, Screen.height * 0.4f));
        }

        /// One frame: the eyes turn toward a point on the screen.
        public void Step(float dt, Vector2 lookAt)
        {
            if (rt == null) return;
            clock += dt;
            rt.anchoredPosition = home + new Vector2(0f, Mathf.Sin(clock * 0.9f) * 5f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(clock * 0.55f) * 0.8f);
            var canvas = GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float unit = rt.rect.width / Width * Letter;
            var look = Vector2.zero;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, lookAt, cam, out var at))
                look = at - (rt.rect.min + new Vector2(CellMiddle.x / Width * rt.rect.width, CellMiddle.y / Height * rt.rect.height));
            // Fully to one side once the mouse is a letter or so away.
            look = Vector2.ClampMagnitude(look / (unit * 1.6f), 1f) * EyeRadius * 0.36f * unit;
            foreach (var p in pupils) p.anchoredPosition = dt > 0f ? Vector2.Lerp(p.anchoredPosition, look, 1f - Mathf.Exp(-dt * 10f)) : look;
            // A quick blink every few seconds.
            float b = clock - nextBlink;
            if (b > 0.22f) nextBlink = clock + 2.2f + Mathf.PerlinNoise(clock * 3.7f, 1f) * 4f;
            float shut = b > 0f && b < 0.22f ? Mathf.Sin(b / 0.22f * Mathf.PI) : 0f;
            foreach (var l in lids) l.fillAmount = shut;
        }
    }

    /// A menu button that swells a little and slides out when the mouse is over it.
    public class MenuButton : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public bool over;
        public float grown;
        Button button;
        Vector2 home;

        void Awake() => Init();

        public void Init()
        {
            button = GetComponent<Button>();
            home = ((RectTransform)transform).anchoredPosition;
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData _) => over = true;
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData _) => over = false;
        void Update() => Step(Time.unscaledDeltaTime);

        public void Step(float dt)
        {
            grown = Mathf.MoveTowards(grown, over && button != null && button.interactable ? 1f : 0f, dt * 7f);
            float k = Mathf.SmoothStep(0f, 1f, grown);
            transform.localScale = Vector3.one * (1f + 0.05f * k);
            ((RectTransform)transform).anchoredPosition = home + new Vector2(10f * k, 0f);
        }
    }
}

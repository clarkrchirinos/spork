using UnityEngine;
using UnityEngine.UI;

namespace Spork.Menu
{
    /// The title: it floats and sways a little.
    public class Logo : MonoBehaviour
    {
        /// The logo picture: its size in pixels, how many of them one letter's height is, and where the middle of the O is.
        /// (The picture is painted from these same numbers.)
        public const int Width = 2048, Height = 1024;
        public const float Letter = 425f;
        public static readonly Vector2 Middle = new Vector2(1036f, 395f);

        RectTransform rt;
        Vector2 home;
        float clock;

        public void Build()
        {
            rt = (RectTransform)transform;
            home = rt.anchoredPosition;
        }

        void Update() => Step(Time.unscaledDeltaTime);

        public void Step(float dt)
        {
            if (rt == null) return;
            clock += dt;
            rt.anchoredPosition = home + new Vector2(0f, Mathf.Sin(clock * 0.9f) * 5f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(clock * 0.55f) * 0.8f);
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

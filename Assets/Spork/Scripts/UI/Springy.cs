using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Spork.UI
{
    /// Makes a button feel alive: it grows a little under the pointer, gives when it is pressed and springs back.
    public class Springy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public const float Hover = 1.045f, Pressed = 0.94f;
        const float Stiff = 420f, Damp = 22f;
        bool over, down;
        float size = 1f, speed;
        Selectable button;

        void Awake() => button = GetComponent<Selectable>();

        public float Want => button != null && !button.IsInteractable() ? 1f : down ? Pressed : over ? Hover : 1f;
        public float Size => size;

        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) => over = down = false;
        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;

        void OnDisable()
        {
            over = down = false;
            size = 1f;
            speed = 0f;
            transform.localScale = Vector3.one;
        }

        // (Also while the game is paused, so by the real time.)
        void Update() => Step(Mathf.Min(Time.unscaledDeltaTime, 0.03f));

        public void Step(float dt)
        {
            float want = Want;
            if (Mathf.Abs(size - want) < 1e-4f && Mathf.Abs(speed) < 1e-3f)
            {
                if (size == want) return;
                size = want;
                speed = 0f;
            }
            else
            {
                speed += ((want - size) * Stiff - speed * Damp) * dt;
                size += speed * dt;
            }
            transform.localScale = Vector3.one * size;
        }
    }

    /// Something that pops onto the screen: whenever it is shown it grows to its size, a little too far, and settles. It can hop
    /// again when something about it changes.
    public class PopIn : MonoBehaviour
    {
        const float Time_ = 0.28f;
        public float from = 0.82f;
        float age = 9f;

        // (In the editor nothing moves by itself, so there it stays as it is.)
        void OnEnable() { if (Application.isPlaying) Hop(); }
        void OnDisable() => Rest();

        public void Hop() { age = 0f; Step(0f); }
        void Rest() { age = 9f; transform.localScale = Vector3.one; }

        void Update() { if (age < Time_) Step(Time.unscaledDeltaTime); }

        public void Step(float dt)
        {
            age += dt;
            if (age >= Time_) { Rest(); return; }
            float k = age / Time_ - 1f;
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, 1f + k * k * (2.7f * k + 1.7f));
        }

        public static PopIn On(Component what, float from = 0.82f)
        {
            var p = what.gameObject.AddComponent<PopIn>();
            p.from = from;
            return p;
        }
    }
}

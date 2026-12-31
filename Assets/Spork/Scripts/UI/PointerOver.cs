using UnityEngine;
using UnityEngine.EventSystems;

namespace Spork.UI
{
    /// Knows whether the pointer is on a part of the screen.
    public class PointerOver : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool over;
        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) => over = false;
        void OnDisable() => over = false;
    }
}

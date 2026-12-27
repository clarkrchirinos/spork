using Spork.ModernWarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// What is written on the screen in the modern war stage: your city at the top left and news under it, the bar for building at
    /// the bottom, and buttons for the sea map and the way home.
    public class ModernHud : MonoBehaviour
    {
        public Canvas canvas;
        public EventList events;
        public CityBar bar;
        public Button mapButton, homeButton;
        /// About somebody else's city, once it is clicked.
        public CityCard card;

        public void Build(ModernWarGame g)
        {
            canvas = UiKit.MakeCanvas(gameObject, 10);
            events = new EventList(canvas.transform);
            bar = new CityBar(g, canvas.transform);
            Button Low(string name, string words, float up, UnityEngine.Events.UnityAction click)
            {
                var b = UiKit.Btn(canvas.transform, name, words, 18, UiKit.ButtonBg, UiKit.Ink, click);
                b.GetComponent<RectTransform>().Place(Vector2.right, Vector2.right, new Vector2(-166f, up), new Vector2(-16f, up + 44f));
                return b;
            }
            mapButton = Low("Map", "Sea map  (M)", 16f, () => { g.tools.Cancel(); bar.CloseCards(); g.map.Open(); });
            homeButton = Low("Home", "Your city  (H)", 68f, g.HomeKey);
            card = new CityCard(g, canvas.transform);
            // (Space goes to the last thing that happened, and doesn't press the button that was clicked last.)
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.sendNavigationEvents = false;
        }

        public void Step(float dt)
        {
            bar.Step();
            events.Step(dt, bar.LowestY - 8f);
            card.Step(dt);
        }
    }
}

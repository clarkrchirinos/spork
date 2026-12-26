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

        public void Build(ModernWarGame g)
        {
            canvas = UiKit.MakeCanvas(gameObject, 10);
            events = new EventList(canvas.transform);
            bar = new CityBar(g, canvas.transform);
            Button Low(string name, string words, float right, UnityEngine.Events.UnityAction click)
            {
                var b = UiKit.Btn(canvas.transform, name, words, 18, UiKit.ButtonBg, UiKit.Ink, click);
                b.GetComponent<RectTransform>().Place(Vector2.right, Vector2.right, new Vector2(-right - 150f, 16f), new Vector2(-right, 60f));
                return b;
            }
            mapButton = Low("Map", "Sea map  (M)", 16f, () => { g.tools.Cancel(); bar.CloseCards(); g.map.Open(); });
            homeButton = Low("Home", "Your city  (H)", 178f, g.HomeKey);
        }

        public void Step(float dt)
        {
            bar.Step();
            events.Step(dt, bar.LowestY - 8f);
        }
    }
}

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
        public ModernLessons lessons;
        /// What there is to do, in gold at the top.
        public ModernGoals goals;
        public Text goal, goalWay;
        public Image goalBox;
        /// Under it, for the great ship: put it together, or let it fly; and to change it once more.
        public Button shipButton, changeButton;
        static readonly Color Watch = new Color(1f, 0.62f, 0.4f);
        ModernWarGame game;

        public void Build(ModernWarGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 10);
            events = new EventList(canvas.transform);
            // (Dark behind it, so it can be read before a white cloud.)
            goalBox = UiKit.Box(canvas.transform, "Goal", new Color(0.1f, 0.05f, 0.08f, 0.66f), UiKit.Round);
            goal = UiKit.Label(goalBox.transform, "", 22, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            goal.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(0f, -38f), new Vector2(0f, -8f));
            goalWay = UiKit.Label(goalBox.transform, "", 17, UiKit.Ink, TextAnchor.MiddleCenter);
            goalWay.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(0f, -64f), new Vector2(0f, -38f));
            foreach (var t in new Graphic[] { goalBox, goal, goalWay }) t.raycastTarget = false;
            goals = new ModernGoals(g);
            shipButton = UiKit.Btn(canvas.transform, "Ship", "Build the ship", 20, UiKit.Accent, UiKit.AccentInk, () => g.yard?.Act());
            changeButton = UiKit.Btn(canvas.transform, "Change ship", "Change the ship", 18, UiKit.ButtonBg, UiKit.Ink, () => g.yard?.Design_());
            foreach (var b in new[] { shipButton, changeButton }) b.gameObject.SetActive(false);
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
            lessons = new ModernLessons(g, canvas.transform);
            // (Space goes to the last thing that happened, and doesn't press the button that was clicked last.)
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.sendNavigationEvents = false;
        }

        public void Step(float dt)
        {
            bar.Step();
            lessons.Step(dt, bar.LowestY);
            events.Step(dt, (lessons.Showing ? lessons.LowestY : bar.LowestY) - 8f);
            card.Step(dt);
            ShowGoal(dt);
        }

        /// (Not in the lessons, which say themselves what to do.)
        void ShowGoal(float dt)
        {
            goals.Step(dt, lessons.On || game.map.IsOpen);
            bool other = goal.text != goals.Text || goalWay.text != goals.Way;
            if (goal.text != goals.Text) goal.text = goals.Text;
            if (goalWay.text != goals.Way) goalWay.text = goals.Way;
            if (other)
            {
                float half = Mathf.Max(goal.preferredWidth, goalWay.preferredWidth) * 0.5f + 20f;
                goalBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-half, goals.Way == "" ? -60f : -84f), new Vector2(half, -14f));
            }
            if (goalBox.gameObject.activeSelf != (goals.Text != "")) goalBox.gameObject.SetActive(goals.Text != "");
            goal.color = goals.Danger ? Watch : UiKit.Accent;
            ShowShip();
        }

        /// (After the first flight only while you look at the ship.)
        void ShowShip()
        {
            var y = game.yard;
            bool wanted = y != null && !lessons.On && !game.map.IsOpen && !goals.Danger && !goals.Cheering && (goals.At == ModernGoals.Goal.Ship || y.InView);
            string words = wanted ? y.Button : null;
            bool change = wanted && y.Changes && y.InView;
            if (shipButton.gameObject.activeSelf != (words != null)) shipButton.gameObject.SetActive(words != null);
            if (changeButton.gameObject.activeSelf != change) changeButton.gameObject.SetActive(change);
            if (words == null) return;
            var label = shipButton.GetComponentInChildren<Text>();
            if (label.text != words) label.text = words;
            float top = goals.Text == "" ? -14f : goals.Way == "" ? -68f : -92f, left = change ? -190f : -95f;
            ((RectTransform)shipButton.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(left, top - 46f), new Vector2(left + 184f, top));
            ((RectTransform)changeButton.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(6f, top - 46f), new Vector2(190f, top));
        }
    }
}

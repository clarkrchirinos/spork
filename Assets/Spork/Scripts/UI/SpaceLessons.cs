using System.Linq;
using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The first lessons of the space stage: steer, speed, look, zoom in. One small card at the left; each goes on by itself when it was done.
    /// Enter skips them all.
    public class SpaceLessons
    {
        public enum Lesson { Steer, Speed, Look, Zoom, Out }
        public const int Count = 5;
        public const float Cheer = 1.1f, Wide = 340f, High = 128f;

        readonly SpaceStageGame game;
        readonly RectTransform card;
        readonly Text title, words;
        readonly Image[] dots = new Image[Count];
        float cheer, much;
        Quaternion was;

        public Lesson At { get; private set; }
        public bool On { get; private set; }
        public bool Cheering => cheer > 0f;
        public string Title => title.text;
        public string Words => words.text;
        public float LowestY => card.offsetMin.y;
        public bool Showing => card.gameObject.activeSelf;

        public SpaceLessons(SpaceStageGame g, Transform canvas)
        {
            game = g;
            card = UiKit.Box(canvas, "Lessons", new Color(0.05f, 0.06f, 0.12f, 0.82f), UiKit.Round).rectTransform;
            title = UiKit.Label(card, "", 20, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            title.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(16f, -38f), new Vector2(-12f, -10f));
            words = UiKit.Label(card, "", 17, UiKit.Ink, TextAnchor.UpperLeft);
            words.supportRichText = true;
            words.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(16f, -100f), new Vector2(-12f, -40f));
            for (int i = 0; i < Count; i++)
            {
                dots[i] = UiKit.Box(card, "step " + i, UiKit.Well, UiKit.Circle);
                dots[i].type = Image.Type.Simple;
                dots[i].rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(16f + i * 16f, 10f), new Vector2(26f + i * 16f, 20f));
            }
            UiKit.Label(card, "<b>Enter</b>  skip", 14, UiKit.Ink, TextAnchor.LowerRight).rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(150f, 7f), new Vector2(-12f, 27f));
            foreach (var a in card.GetComponentsInChildren<Graphic>(true)) a.raycastTarget = false;
            card.Place(Vector2.up, Vector2.up, new Vector2(16f, -14f - High), new Vector2(16f + Wide, -14f));
            card.gameObject.SetActive(false);
        }

        public void Begin(int from = 0)
        {
            On = true;
            Go((Lesson)Mathf.Clamp(from, 0, Count - 1));
        }

        public void End()
        {
            if (!On) return;
            On = false;
            cheer = 0f;
            game.space.lesson = 0;
            card.gameObject.SetActive(false);
        }

        void Go(Lesson to)
        {
            At = to;
            game.space.lesson = (int)to + 1;
            cheer = much = 0f;
            was = game.flight.turn;
            for (int i = 0; i < Count; i++) dots[i].color = i < (int)to ? UiKit.FillColor : i == (int)to ? UiKit.Accent : new Color(1f, 1f, 1f, 0.22f);
            Show();
        }

        /// How much of it was done, up to 1.
        float Done(float dt)
        {
            var f = game.flight;
            switch (At)
            {
                case Lesson.Steer: { much += Quaternion.Angle(was, f.turn) / 60f; was = f.turn; return much; }
                case Lesson.Speed: return much += f.boosting * dt / 1.2f;
                case Lesson.Look: return much = Mathf.Max(much, game.view.looking ? game.view.orbit.magnitude / 40f : 0f);
                case Lesson.Zoom: return game.view.inside >= 1f ? 1f : 0f;
                default: return game.view.inside <= 0f && !game.view.wantInside ? 1f : 0f;
            }
        }

        static (string title, string words) Say(Lesson l) => l switch
        {
            Lesson.Steer => ("Steer", "Move the <b>mouse</b>, or press <b>A</b> and <b>D</b>, to turn your ship. Let go, and it levels out by itself."),
            Lesson.Speed => ("Faster", "Hold <b>Shift</b> to race ahead. <b>W</b> and <b>S</b> change how fast you fly the rest of the time."),
            Lesson.Look => ("Look around", "Hold the <b>right mouse button</b> and move the mouse to look at your ship from all sides."),
            Lesson.Zoom => ("Go inside", "Roll the <b>mouse wheel</b> forward, nearer and nearer, until you sit in the cockpit."),
            _ => ("And out again", "Roll the <b>mouse wheel</b> back to see your ship from behind."),
        };

        void Show()
        {
            var (t, w) = Say(At);
            if (Cheering) t = "Well done!";
            if (title.text != t) title.text = t;
            if (words.text != w) words.text = w;
        }

        static bool Skips => Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame);

        public void Step(float dt)
        {
            if (card.gameObject.activeSelf != On) card.gameObject.SetActive(On);
            if (!On) return;
            if (Skips) { End(); return; }
            if (Cheering)
            {
                if ((cheer -= dt) > 0f) return;
                cheer = 0f;
                if (At == Lesson.Out) End(); else Go(At + 1);
            }
            else if (Done(dt) >= 1f) { cheer = Cheer; Show(); }
        }
    }
}

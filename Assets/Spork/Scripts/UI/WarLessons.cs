using System.Linq;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The first steps outside, after the story: one small thing to do at a time, on a little card at the left. It goes on by
    /// itself when that was done. In a fight it waits.
    public class WarLessons
    {
        public enum Lesson { Walk, Shoot, Reload, Punch, Hide, Map, Ready }
        public const int Count = 7;
        /// How long "Well done!" stays, and the last card.
        public const float Cheer = 1.1f, ReadyFor = 16f;
        public const float Wide = 340f, High = 122f;

        readonly WarStageGame game;
        readonly RectTransform root, card, arrow;
        readonly Text title, words;
        readonly Image[] dots = new Image[Count];
        bool on, mapped, wasAway;
        float cheer, age, clock, turned, walked, yaw;
        int punches;
        Vector3 at;

        public Lesson At { get; private set; }
        /// There are lessons going on; and the card can be seen now.
        public bool On => on;
        public bool Showing => card.gameObject.activeSelf;
        public bool Cheering => cheer > 0f;
        public string Title => title.text;
        public string Words => words.text;
        public bool Pointing => arrow.gameObject.activeSelf;
        public Vector2 ArrowAt => arrow.anchoredPosition;

        public WarLessons(WarStageGame g, Transform canvas)
        {
            game = g;
            root = (RectTransform)canvas;
            var box = UiKit.Box(canvas, "Lessons", new Color(0.1f, 0.05f, 0.08f, 0.8f), UiKit.Round);
            card = box.rectTransform;
            card.Place(Vector2.up, Vector2.up, new Vector2(16f, -16f - High), new Vector2(16f + Wide, -16f));
            title = UiKit.Label(card, "", 20, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            title.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(16f, -38f), new Vector2(-12f, -10f));
            words = UiKit.Label(card, "", 17, UiKit.Ink, TextAnchor.UpperLeft);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.verticalOverflow = VerticalWrapMode.Overflow;
            words.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(16f, -96f), new Vector2(-12f, -40f));
            for (int i = 0; i < Count; i++)
            {
                dots[i] = UiKit.Box(card, "step " + i, UiKit.Well, UiKit.Circle);
                dots[i].type = Image.Type.Simple;
                dots[i].rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(16f + i * 16f, 10f), new Vector2(26f + i * 16f, 20f));
            }
            var skip = UiKit.Label(card, "<b>Enter</b>  skip", 14, UiKit.Ink, TextAnchor.LowerRight);
            skip.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(140f, 7f), new Vector2(-12f, 27f));

            var a = UiKit.Box(canvas, "Lesson arrow", UiKit.Accent, Pictures.Pointer);
            a.type = Image.Type.Simple;
            var edge = a.gameObject.AddComponent<Outline>();
            edge.effectColor = UiKit.AccentInk;
            edge.effectDistance = new Vector2(2f, -2f);
            arrow = a.rectTransform;
            arrow.anchorMin = arrow.anchorMax = Vector2.one * 0.5f;
            arrow.sizeDelta = Vector2.one * 48f;
            foreach (var g_ in card.GetComponentsInChildren<Graphic>(true).Append(a)) g_.raycastTarget = false;
            arrow.gameObject.SetActive(false);
            card.gameObject.SetActive(false);
        }

        public void Begin(int from = 0)
        {
            on = true;
            Go((Lesson)Mathf.Clamp(from, 0, Count - 1));
        }

        public void End()
        {
            if (!on) return;
            on = false;
            cheer = 0f;
            game.data.war.lesson = 0;
            card.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
            game.Taught();
        }

        /// You have looked at the map.
        public void Mapped() => mapped = true;

        void Go(Lesson to)
        {
            // (A full gun can't be loaded.)
            if (to == Lesson.Reload && game.shooting.left >= game.shooting.n.shots) to++;
            At = to;
            game.data.war.lesson = (int)to + 1;
            cheer = age = turned = walked = 0f;
            punches = game.punch.thrown;
            mapped = wasAway = false;
            (at, yaw) = (game.player.transform.position, game.player.yaw);
            for (int i = 0; i < Count; i++) dots[i].color = i < (int)to ? UiKit.FillColor : i == (int)to ? UiKit.Accent : new Color(1f, 1f, 1f, 0.22f);
            Show();
        }

        bool Done => At switch
        {
            Lesson.Walk => walked > 4f && turned > 25f,
            Lesson.Shoot => game.Targets.Exists(t => !t.Up),
            Lesson.Reload => game.shooting.Reloading,
            Lesson.Punch => game.punch.thrown > punches,
            Lesson.Hide => wasAway && !game.player.gunAway,
            Lesson.Map => mapped,
            _ => false,
        };

        void Show()
        {
            var (t, w) = At switch
            {
                Lesson.Walk => ("Walk", "Hold <b>W A S D</b> to walk. Move the mouse to look around."),
                Lesson.Shoot => ("Try your gun", "Hold <b>right click</b> to aim, and <b>left click</b> to shoot. Hit a target!"),
                Lesson.Reload => ("Load it again", "Press <b>R</b> to fill your gun with new shots."),
                Lesson.Punch => ("Punch", "Press <b>V</b>. It pushes away whoever is close to you."),
                Lesson.Hide => ("Gun away", game.player.gunAway ? "Press <b>H</b> again to take it out." : "Press <b>H</b> to put your gun away. The people in the town only talk to you without it."),
                Lesson.Map => ("The sea map", "Press <b>M</b> to see all four islands. Press it again to close the map."),
                _ => ("You're ready!", "The little flags at the top show the camps. Beat everybody in a camp, then press <b>E</b> at its flag."),
            };
            if (Cheering) t = "Well done!";
            if (title.text != t) title.text = t;
            if (words.text != w) words.text = w;
        }

        public void Step(float dt, bool hidden)
        {
            bool skip = game.player.skipPressed;
            game.player.skipPressed = false;
            // (A fight is no time for lessons.)
            bool shows = on && !hidden && game.fallen <= 0f && !game.camps.Fighting && !game.hud.Talking;
            if (card.gameObject.activeSelf != shows) card.gameObject.SetActive(shows);
            if (!shows) { if (arrow.gameObject.activeSelf) arrow.gameObject.SetActive(false); return; }
            if (skip) { End(); return; }
            var p = game.player;
            clock += dt;
            age += dt;
            walked += Vector3.ProjectOnPlane(p.transform.position - at, Vector3.up).magnitude;
            turned += Mathf.Abs(Mathf.DeltaAngle(yaw, p.yaw));
            (at, yaw) = (p.transform.position, p.yaw);
            wasAway |= p.gunAway;
            if (Cheering) { if ((cheer -= dt) <= 0f) { cheer = 0f; Go(At + 1); } }
            else if (Done) cheer = Cheer;
            else if (At == Lesson.Ready && age > ReadyFor) { End(); return; }
            Show();
            Point();
        }

        /// Over the nearest target (a round one, if there is one up); at the edge of the screen when that is out of view.
        void Point()
        {
            var p = game.player;
            var t = At == Lesson.Shoot && !Cheering && p.aimed < 0.5f ? game.Targets.Where(x => x.Up).OrderBy(x => x.kind == RangeTarget.Kind.Disc ? 0 : 1).ThenBy(x => (x.Middle - p.Eye).sqrMagnitude).FirstOrDefault() : null;
            if (arrow.gameObject.activeSelf != (t != null)) arrow.gameObject.SetActive(t != null);
            if (t == null) return;
            var v = game.cam.WorldToViewportPoint(t.Middle + Vector3.up * (t.kind == RangeTarget.Kind.Jar ? 0.3f : 0.7f));
            var size = root.rect.size;
            var most = size * 0.5f - new Vector2(70f, 110f);
            var where = new Vector2((v.x - 0.5f) * size.x, (v.y - 0.5f) * size.y);
            var from = Vector2.up;
            if (v.z < 0f || Mathf.Abs(where.x) > most.x || Mathf.Abs(where.y) > most.y)
            {
                // (Behind you: whichever way round is shorter.)
                float side = Vector3.Dot(t.Middle - p.Eye, game.cam.transform.right) < 0f ? -1f : 1f;
                where = v.z < 0f || Mathf.Abs(where.x) > most.x ? new Vector2(side * most.x, 0f) : new Vector2(where.x, Mathf.Clamp(where.y, -most.y, most.y));
                from = -where.normalized;
            }
            arrow.anchoredPosition = where + from * (30f + 8f * Mathf.Abs(Mathf.Sin(clock * 4f)));
            // (The picture points up.)
            arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-from.y, -from.x) * Mathf.Rad2Deg - 90f);
        }
    }
}

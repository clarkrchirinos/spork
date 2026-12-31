using System.Linq;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// Shows a new player how the tribe stage works: one small thing to do at a time, with a picture and an arrow at what to
    /// click. It goes on by itself when that was done.
    public class Tutorial
    {
        public enum Lesson { Look, Turn, Pick, Send, Jobs, Hut, Egg, Stone, Map, Ready }
        public const int Count = 10;
        /// How long "Well done!" stays, and how long no strangers set sail because of the tutorial.
        public const float Cheer = 1.1f, HoldFor = 150f;
        const float Wide = 392f, High = 176f;

        readonly TribeStageGame game;
        readonly RectTransform root, card, arrow, keys, turnKeys;
        readonly Image picture;
        readonly Text title, words, next;
        readonly Image[] dots = new Image[Count];
        readonly Button skip;
        float clock, age, cheer;

        public bool On => card.gameObject.activeSelf;
        /// Which lesson it is at, for the save (-1: none).
        public int Saved => On ? (int)At : -1;
        public Lesson At { get; private set; }
        public bool Cheering => cheer > 0f;
        public string Title => title.text;
        public string Words => words.text;
        public bool Pointing => arrow.gameObject.activeSelf;
        public Vector2 ArrowAt => arrow.anchoredPosition;
        public Button Skip => skip;

        public bool HoldsStrangers => On && age < HoldFor && game.strangers.tribes.All(t => t.Standing == Standing.AtSea);

        // What it was like when the lesson began.
        Vector3 focus;
        float yaw, distance;
        int sent, eggs, wents;
        Vector3? spot;

        public Tutorial(TribeStageGame g, Transform canvas)
        {
            game = g;
            root = (RectTransform)canvas;
            var box = UiKit.Box(canvas, "Tutorial", UiKit.Panel, UiKit.Round);
            box.color = new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 1f);
            card = box.rectTransform;
            card.Place(Vector2.one, Vector2.one, new Vector2(-16f - Wide, -16f - High), new Vector2(-16f, -16f));
            PopIn.On(box);
            var well = UiKit.Box(card, "well", UiKit.Well, UiKit.Round);
            well.raycastTarget = false;
            Put(well.rectTransform, 16f, 16f, 92f, 92f);
            picture = UiKit.Box(well.transform, "picture", Color.white);
            picture.raycastTarget = false;
            picture.rectTransform.Fill(12f);
            RectTransform Keys(string name, float size, params (string key, float x, float y)[] all)
            {
                var box_ = UiKit.Rect(name, well.transform).Fill();
                foreach (var (c, x, y) in all)
                {
                    var k = UiKit.Box(box_, c, UiKit.Ink, UiKit.Raised);
                    k.raycastTarget = false;
                    k.pixelsPerUnitMultiplier = 2.6f;
                    Put(k.rectTransform, x, y, size, size);
                    UiKit.Label(k.transform, c, Mathf.RoundToInt(size * 0.62f), UiKit.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
                }
                return box_;
            }
            keys = Keys("keys", 26f, ("W", 33f, 18f), ("A", 6f, 46f), ("S", 33f, 46f), ("D", 60f, 46f));
            turnKeys = Keys("turn keys", 34f, ("Q", 9f, 29f), ("E", 49f, 29f));
            title = UiKit.Label(card, "", 23, UiKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(title.rectTransform, 122f, 12f, Wide - 136f, 30f);
            words = UiKit.Label(card, "", 19, UiKit.Ink, TextAnchor.UpperLeft);
            words.lineSpacing = 1.1f;
            words.supportRichText = true;
            Put(words.rectTransform, 122f, 44f, Wide - 136f, 74f);
            for (int i = 0; i < Count; i++)
            {
                dots[i] = UiKit.Box(card, "step " + i, UiKit.Well, UiKit.Circle);
                dots[i].type = Image.Type.Simple;
                dots[i].raycastTarget = false;
                Put(dots[i].rectTransform, 20f + i * 20f, High - 36f, 13f, 13f);
            }
            skip = UiKit.Btn(card, "Skip", "Skip", 16, UiKit.ButtonBg, UiKit.Ink, End);
            skip.navigation = new Navigation { mode = Navigation.Mode.None };
            next = skip.GetComponentInChildren<Text>();
            Put((RectTransform)skip.transform, Wide - 126f, High - 48f, 110f, 36f);

            var a = UiKit.Box(canvas, "Tutorial arrow", UiKit.Accent, Pictures.Pointer);
            a.type = Image.Type.Simple;
            a.raycastTarget = false;
            var edge = a.gameObject.AddComponent<Outline>();
            edge.effectColor = UiKit.AccentInk;
            edge.effectDistance = new Vector2(2f, -2f);
            arrow = a.rectTransform;
            arrow.anchorMin = arrow.anchorMax = Vector2.one * 0.5f;
            arrow.sizeDelta = Vector2.one * 62f;
            arrow.gameObject.SetActive(false);
            card.gameObject.SetActive(false);
        }

        static void Put(RectTransform rt, float x, float y, float w, float h) => rt.Place(Vector2.up, Vector2.up, new Vector2(x, -y - h), new Vector2(x + w, -y));

        // ---------- The lessons ----------

        public void Begin(int from = 0)
        {
            age = 0f;
            card.gameObject.SetActive(true);
            Go((Lesson)Mathf.Clamp(from, 0, Count - 1));
        }

        public void End()
        {
            card.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
            cheer = 0f;
        }

        void Go(Lesson to)
        {
            // (What can't be done now, or was done long ago, isn't asked for.)
            while (to < Lesson.Ready && Needless(to)) to++;
            At = to;
            cheer = 0f;
            focus = game.view.wantFocus;
            yaw = game.view.wantYaw;
            distance = game.view.wantDistance;
            sent = game.orders != null ? game.orders.sent : 0;
            eggs = game.home != null ? game.home.eggs.Count : 0;
            wents = game.hud.map.wents;
            spot = null;
            if (to == Lesson.Jobs) game.orders.Drop();
            if (to == Lesson.Map && !game.hud.map.Open) game.hud.map.Toggle();
            if (to == Lesson.Stone) game.view.LookAt(game.home.at, TribeCamera.VillageDistance);
            for (int i = 0; i < Count; i++) dots[i].color = i < (int)to ? UiKit.FillColor : i == (int)to ? UiKit.Accent : UiKit.Well;
            next.text = to == Lesson.Ready ? "Let's go!" : "Skip";
            Show();
        }

        bool Needless(Lesson l) => l switch
        {
            Lesson.Jobs => game.home != null && game.home.CountOf(Job.None) == 0,
            Lesson.Hut => Has(BuildingKind.Hut) || game.home != null && !game.home.Has(Buildings.Of(BuildingKind.Hut).Price),
            Lesson.Egg => game.home != null && game.home.NoEgg != null,
            Lesson.Stone => Has(BuildingKind.Thinking) || game.home != null && !game.home.Has(Buildings.Of(BuildingKind.Thinking).Price),
            _ => false,
        };

        bool Has(BuildingKind kind) => game.home != null && game.home.buildings.Exists(b => b.kind == kind);

        bool Done => At switch
        {
            Lesson.Look => (game.view.wantFocus - focus).magnitude > 5f || Mathf.Abs(game.view.wantDistance - distance) > 5f,
            Lesson.Turn => Mathf.Abs(game.view.wantYaw - yaw) > 25f,
            Lesson.Pick => game.orders.picked.Count > 0,
            Lesson.Send => game.orders.sent > sent,
            Lesson.Jobs => game.home.CountOf(Job.None) == 0,
            Lesson.Hut => Has(BuildingKind.Hut),
            Lesson.Egg => game.home.eggs.Count > eggs,
            Lesson.Stone => Has(BuildingKind.Thinking),
            Lesson.Map => game.hud.map.wents > wents,
            _ => false,
        };

        /// The first job nobody has yet.
        Job NextJob
        {
            get
            {
                // (Whoever brings the food first.)
                Job feeds = TribeDiet.Plants ? Job.Gatherer : Job.Hunter, other = TribeDiet.Plants ? Job.Hunter : Job.Gatherer;
                foreach (var j in new[] { feeds, Job.Builder, other, Job.Guard }) if (game.home.CountOf(j) == 0) return j;
                return feeds;
            }
        }

        /// Its words and picture. (Some lessons take a few clicks: it says which is next.)
        void Show()
        {
            var hud = game.hud;
            string t, w;
            Sprite p = null;
            switch (At)
            {
                case Lesson.Look:
                    t = "Look around";
                    w = "Hold <b>W A S D</b> to move. Roll the mouse wheel to zoom.";
                    break;
                case Lesson.Turn:
                    t = "Turn the camera";
                    w = "Hold <b>Q</b> or <b>E</b> to look at your village from another side.";
                    break;
                case Lesson.Pick:
                    t = "Pick somebody";
                    w = "Click one of your creatures.";
                    p = Pictures.Click;
                    break;
                case Lesson.Send:
                    bool any = game.orders.picked.Count > 0;
                    t = "Send them";
                    w = any ? "Now click the ground. They walk there!" : "Click one of your creatures first.";
                    p = Pictures.Click;
                    break;
                case Lesson.Jobs:
                    t = "Give everyone a job";
                    w = !hud.JobsOpen ? "Click the <b>Tribe</b> button." : "Click <b>+</b> next to " + NextJob + "s. " + game.home.CountOf(Job.None) + " still need a job.";
                    p = Pictures.Of(Thing.Wood);
                    break;
                case Lesson.Hut:
                    t = "Build a hut";
                    w = game.buildings.placing.HasValue ? "Click a free spot near the fire." : hud.menu.IsOpen ? "Now click <b>Hut</b>." : "Click the <b>Build</b> button.";
                    p = Pictures.Hut;
                    break;
                case Lesson.Egg:
                    t = "Lay an egg";
                    w = "Click <b>Egg</b>. It costs " + Village.EggFood + " food, and a baby hatches!";
                    p = Pictures.Egg;
                    break;
                case Lesson.Stone:
                    t = "Place a thinking stone";
                    w = game.buildings.placing.HasValue ? "Click a free spot in your village." : hud.menu.IsOpen ? "Now click <b>Thinking stone</b>." : "Your tribe finds new ideas at it. Click the <b>Build</b> button.";
                    p = Pictures.Of(Thing.Stone);
                    break;
                case Lesson.Map:
                    t = "The map";
                    w = "This is your island. Click your house on the map to go home.";
                    p = Pictures.Hut;
                    break;
                default:
                    t = "You're ready!";
                    w = "Other tribes will come by raft. Look up here to see what to do next.";
                    p = Pictures.Heart;
                    break;
            }
            if (Cheering) { t = "Well done!"; p = Pictures.Tick; }
            if (title.text != t) title.text = t;
            if (words.text != w) words.text = w;
            bool wasd = At == Lesson.Look && !Cheering;
            bool qe = At == Lesson.Turn && !Cheering;
            if (keys.gameObject.activeSelf != wasd) keys.gameObject.SetActive(wasd);
            if (turnKeys.gameObject.activeSelf != qe) turnKeys.gameObject.SetActive(qe);
            picture.enabled = !wasd && !qe;
            picture.sprite = p;
            picture.color = Cheering ? UiKit.FillColor : At == Lesson.Ready ? new Color(1f, 0.45f, 0.55f) : Color.white;
        }

        public void Step(float dt, Camera cam)
        {
            if (!On) return;
            clock += dt;
            age += dt;
            // A raid is no time for lessons.
            if (game.strangers.tribes.Exists(t => t.Raiding)) { End(); return; }
            if (Cheering)
            {
                if ((cheer -= dt) <= 0f) { cheer = 0f; Go(At + 1); }
            }
            else if (Done)
            {
                cheer = Cheer;
                if (At == Lesson.Jobs) game.hud.ShowJobs(false);
            }
            Show();
            Point(cam);
        }

        // ---------- The arrow ----------

        Vector2 Middle(Component c, out Vector2 half)
        {
            var rt = (RectTransform)c.transform;
            var r = rt.rect;
            Vector2 a = root.InverseTransformPoint(rt.TransformPoint(r.min)), b = root.InverseTransformPoint(rt.TransformPoint(r.max));
            half = (b - a) * 0.5f;
            return (a + b) * 0.5f;
        }

        void Point(Camera cam)
        {
            var hud = game.hud;
            var from = Vector2.up;
            Vector2 at = Vector2.zero, half = Vector2.zero;
            Vector3? world = null;
            bool on = !Cheering;
            switch (At)
            {
                case Lesson.Pick: world = Head(); break;
                case Lesson.Send: if (game.orders.picked.Count == 0) world = Head(); else on = false; break;
                case Lesson.Jobs:
                    at = hud.JobsOpen ? Middle(hud.jobButton[(NextJob, 1)], out half) : Middle(hud.tribeButton, out half);
                    from = Vector2.right;
                    break;
                case Lesson.Hut:
                case Lesson.Stone:
                    var kind = At == Lesson.Hut ? BuildingKind.Hut : BuildingKind.Thinking;
                    if (game.buildings.placing.HasValue) world = spot ??= game.buildings.Room(kind) ?? game.home.at;
                    else if (hud.menu.IsOpen) { at = Middle(hud.menu.Of(kind), out half); from = Vector2.left; half.x -= 20f; }
                    else at = Middle(hud.menuButton, out half);
                    break;
                case Lesson.Egg: at = Middle(hud.eggButton, out half); break;
                case Lesson.Map: at = Middle(hud.map.HomeSign, out half); from = Vector2.left; break;
                default: on = false; break;
            }
            if (world is Vector3 w)
            {
                var v = cam.WorldToViewportPoint(w);
                if (v.z < 0f) v = new Vector3(1f - v.x, 0f, 0f);
                var size = root.rect.size;
                at = new Vector2((v.x - 0.5f) * size.x, (v.y - 0.5f) * size.y);
                // Out of view: at the edge of the screen, pointing that way.
                var most = size * 0.5f - new Vector2(70f, 110f);
                if (Mathf.Abs(at.x) > most.x || Mathf.Abs(at.y) > most.y)
                {
                    from = -at.normalized;
                    at *= Mathf.Min(most.x / Mathf.Max(1f, Mathf.Abs(at.x)), most.y / Mathf.Max(1f, Mathf.Abs(at.y)));
                }
            }
            if (arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            if (!on) return;
            arrow.SetAsLastSibling();
            float away = Mathf.Abs(from.x) * half.x + Mathf.Abs(from.y) * half.y + 36f + 9f * Mathf.Abs(Mathf.Sin(clock * 4f));
            arrow.anchoredPosition = at + from * away;
            // (The picture points up.)
            arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-from.y, -from.x) * Mathf.Rad2Deg - 90f);
        }

        /// Over the head of the one nearest to the middle of the view.
        Vector3 Head()
        {
            var m = game.home.members.Where(o => o.Fit).OrderBy(o => (o.Position - game.view.focus).sqrMagnitude).FirstOrDefault();
            return m != null ? m.Position + Vector3.up * (m.Height + 0.4f) : game.home.at;
        }
    }
}

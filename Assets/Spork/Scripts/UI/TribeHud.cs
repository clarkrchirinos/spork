using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The tribe stage's screen: what the village has, who does what, what can be built and what to do next; who is picked, the
    /// keys, messages, the box being dragged, and a dot over everyone picked (so they can be found under the trees too).
    public class TribeHud : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public Text pickedText, toastText, keysText;
        Image pickedBox, toastBox;
        RectTransform box;
        readonly List<RectTransform> dots = new List<RectTransform>();
        float toastUntil, clock;

        public bool ToastShowing => toastBox.gameObject.activeSelf;
        public bool BoxShowing => box.gameObject.activeSelf;
        public int DotsShowing => dots.Count(d => d.gameObject.activeSelf);

        const string Keys = "<b>Move</b>  W A S D, arrows or screen edge\n<b>Zoom</b>  scroll wheel\n<b>Turn</b>  Q, E or drag with the right button\n"
            + "<b>Pick</b>  click, or drag a box (Shift adds)\n<b>Same job</b>  double click\n<b>Send, or work</b>  then click where\n<b>Let go</b>  right click, or Esc\n<b>Jobs</b>  J\n<b>Map</b>  click it to go there, M hides it\n<b>Build</b>  B, and R turns it\n<b>Give a job</b>  pick, then click a hut\n<b>Fight</b>  click an enemy, then 1 2 3\n<b>Village, chief</b>  F, F again";

        TribeStageGame game;
        public Text goalText, tribeText, tipText;
        public readonly Text[] goodText = new Text[Village.Kinds];
        /// The order they are shown in: what can be eaten first.
        static readonly Good[] Row = { Good.Fruit, Good.Meat, Good.Fish, Good.Wood, Good.Stone, Good.Shell, Good.Hide };
        /// The goods' pictures hop when there is more or less of them.
        readonly PopIn[] goodHop = new PopIn[Village.Kinds];
        /// The list of keys: H opens and closes it.
        public bool KeysOpen { get; private set; }
        RectTransform keysBox;

        public void ShowKeys(bool open)
        {
            KeysOpen = open;
            keysText.text = open ? Keys + "\n<b>This list</b>  H" : "<b>H</b>  keys";
            keysBox.Place(Vector2.zero, Vector2.zero, new Vector2(16f, 16f), open ? new Vector2(386f, 418f) : new Vector2(98f, 50f));
            if (teachButton != null) teachButton.gameObject.SetActive(open);
            keysText.rectTransform.Fill(open ? 14f : 6f);
            keysText.alignment = open ? TextAnchor.UpperLeft : TextAnchor.MiddleCenter;
        }

        /// Who does what, folded away behind the Tribe button. A click on that or J opens and closes it.
        public bool JobsOpen => jobsBox.gameObject.activeSelf;
        public void ShowJobs(bool open) => jobsBox.gameObject.SetActive(open);
        public Button tribeButton;
        public Text tribeWords;

        /// The goods that are shown: what every village has, and the others from when there first are some.
        readonly RectTransform[] goodSpot = new RectTransform[Village.Kinds];
        readonly GameObject[] goodName = new GameObject[Village.Kinds];
        RectTransform goodsBox;
        PointerOver goodsOver;
        const float GoodStep = 66f;
        public bool GoodShowing(Good g) => goodSpot[(int)g].gameObject.activeSelf;

        void StepGoods()
        {
            int shown = 0;
            bool names = goodsOver.over;
            foreach (var g in Row)
            {
                int i = (int)g;
                bool on = goodSpot[i].gameObject.activeSelf || game.home.Count(g) > 0;
                if (goodSpot[i].gameObject.activeSelf != on) goodSpot[i].gameObject.SetActive(on);
                if (goodName[i].activeSelf != names) goodName[i].SetActive(names);
                if (!on) continue;
                goodSpot[i].Place(Vector2.up, Vector2.up, new Vector2(8f + shown * GoodStep, -70f), new Vector2(8f + (shown + 1) * GoodStep, 0f));
                shown++;
            }
            // (With the pointer on it, it says what they are, over the button below it.)
            if (names) goodsBox.SetAsLastSibling();
            goodsBox.Place(Vector2.up, Vector2.up, new Vector2(16f, names ? -84f : -62f), new Vector2(30f + shown * GoodStep, -16f));
        }

        /// The Ideas button comes with the thinking stone.
        public bool IdeasShowing => ideasButton.gameObject.activeSelf;
        const float EggWide = 140f, MenuWide = 214f, IdeasWide = 170f, BarGap = 8f;
        void ShowIdeas(bool on)
        {
            ideasButton.gameObject.SetActive(on);
            float half = (EggWide + BarGap + MenuWide + (on ? BarGap + IdeasWide : 0f)) * 0.5f;
            bar.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-half, 16f), new Vector2(half, 76f));
        }

        RectTransform goalBox;
        /// What to do next, in a box as high as its words.
        void SetGoal(string words)
        {
            if (goalText.text == words) return;
            goalText.text = words;
            goalBox.Place(Vector2.one, Vector2.one, new Vector2(-346f, -16f - 26f - Mathf.Ceil(goalText.preferredHeight)), new Vector2(-16f, -16f));
        }
        public readonly Dictionary<Job, Text> jobText = new Dictionary<Job, Text>();
        public readonly Dictionary<(Job, int), Button> jobButton = new Dictionary<(Job, int), Button>();
        public Button eggButton, menuButton;
        public BuildMenu menu;
        public TribeMap map;
        public Tutorial tutorial;
        /// In the list of keys: the tutorial once more.
        public Button teachButton;
        Text menuText;
        public Button ideasButton;
        public StrangerHud strangers;
        public FightHud fight;
        Text ideasText;
        RectTransform bar;

        /// Over somebody's head for a while: a picture of what it thought of.
        RectTransform thought;
        Image thoughtPicture;
        Member thinker;
        float thoughtUntil;
        public Sprite Thought => thought.gameObject.activeSelf ? thoughtPicture.sprite : null;
        Text jobless;
        RectTransform tip;

        static readonly Job[] Jobs = { Job.Gatherer, Job.Hunter, Job.Builder, Job.Guard, Job.Fisher };
        static string[] Does => new[] { TribeDiet.Plants ? "fruit and shells" : "shells", TribeDiet.Meat ? "meat and hides" : "hides", "builds, wood, stone", "keeps watch", "fish from the sea" };
        /// The fishers' line, which is only there with a hut to fish from.
        readonly List<GameObject> fisherLine = new List<GameObject>();
        RectTransform jobsBox;
        public bool FishersShowing => fisherLine[0].activeSelf;
        void ShowFishers(bool on)
        {
            foreach (var o in fisherLine) if (o.activeSelf != on) o.SetActive(on);
            jobsBox.Place(Vector2.up, Vector2.up, new Vector2(16f, on ? -399f : -352f), new Vector2(386f, -116f));
        }

        static Image Box(Transform root, string name, Vector2 anchor, Vector2 min, Vector2 max)
        {
            var b = UiKit.Box(root, name, UiKit.Panel, UiKit.Round);
            b.rectTransform.Place(anchor, anchor, min, max);
            return b;
        }

        static Text Line(Transform box, string text, int size, Color c, float x, float y, float w, float h, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var t = UiKit.Label(box, text, size, c, anchor, style);
            t.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(x, -y - h), new Vector2(x + w, -y));
            return t;
        }

        /// A button that keys can't press by accident (WASD and the space bar move and press the buttons otherwise).
        static Button Press(Transform root, string name, string label, int size, UnityEngine.Events.UnityAction click)
        {
            var b = UiKit.Btn(root, name, label, size, UiKit.ButtonBg, UiKit.Ink, click);
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            return b;
        }

        void BuildVillage(Transform root)
        {
            var stores = Box(root, "Goods", Vector2.up, new Vector2(16f, -62f), new Vector2(386f, -16f));
            goodsBox = stores.rectTransform;
            goodsOver = stores.gameObject.AddComponent<PointerOver>();
            for (int n = 0; n < Row.Length; n++)
            {
                int i = (int)Row[n];
                var spot = goodSpot[i] = UiKit.Rect("good " + Row[n], stores.transform);
                spot.gameObject.SetActive(Row[n] == TribeDiet.Kind(Good.Food) || Row[n] == Good.Wood || Row[n] == Good.Stone);
                var dot = UiKit.Box(spot, "picture", Color.white, Pictures.Of(Row[n]));
                dot.type = Image.Type.Simple;
                dot.raycastTarget = false;
                dot.rectTransform.Place(Vector2.up, Vector2.up, new Vector2(0f, -38f), new Vector2(30f, -8f));
                goodHop[i] = PopIn.On(dot, 1.35f);
                goodText[i] = Line(spot, "", 20, UiKit.Ink, 33f, 9f, 34f, 28f, TextAnchor.MiddleLeft, FontStyle.Bold);
                goodText[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                goodName[i] = Line(spot, Row[n] == Good.Shell ? "Shells" : Row[n].ToString(), 14, UiKit.Muted, 0f, 41f, GoodStep, 20f).gameObject;
            }
            tribeButton = Press(root, "Tribe", "", 18, () => ShowJobs(!JobsOpen));
            ((RectTransform)tribeButton.transform).Place(Vector2.up, Vector2.up, new Vector2(16f, -108f), new Vector2(276f, -68f));
            tribeWords = tribeButton.GetComponentInChildren<Text>();
            tribeWords.fontStyle = FontStyle.Normal;
            tribeWords.supportRichText = true;

            var jobs = Box(root, "Jobs", Vector2.up, new Vector2(16f, -394f), new Vector2(386f, -158f));
            jobsBox = jobs.rectTransform;
            tribeText = Line(jobs.transform, "", 16, UiKit.Muted, 16f, 8f, 210f, 28f);
            tribeText.supportRichText = true;
            jobless = Line(jobs.transform, "", 16, UiKit.Accent, 170f, 8f, 184f, 28f, TextAnchor.MiddleRight);
            for (int i = 0; i < Jobs.Length; i++)
            {
                var job = Jobs[i];
                float y = 42f + i * 47f;
                var name = Line(jobs.transform, job + "s", 19, UiKit.Ink, 16f, y, 190f, 22f, TextAnchor.MiddleLeft, FontStyle.Bold);
                var does = Line(jobs.transform, Does[i], 14, UiKit.Muted, 16f, y + 21f, 200f, 18f);
                jobText[job] = Line(jobs.transform, "0", 22, UiKit.Ink, 262f, y, 44f, 40f, TextAnchor.MiddleCenter, FontStyle.Bold);
                foreach (int by in new[] { -1, 1 })
                {
                    var b = Press(jobs.transform, job + (by > 0 ? " more" : " fewer"), by > 0 ? "+" : "-", 24, () => game.PressJob(job, by));
                    float x = by > 0 ? 310f : 218f;
                    ((RectTransform)b.transform).Place(Vector2.up, Vector2.up, new Vector2(x, -y - 40f), new Vector2(x + 44f, -y));
                    jobButton[(job, by)] = b;
                }
                if (job == Job.Fisher) fisherLine.AddRange(new[] { name.gameObject, does.gameObject, jobText[job].gameObject, jobButton[(job, -1)].gameObject, jobButton[(job, 1)].gameObject });
            }
            ShowFishers(false);
            ShowJobs(false);

            var goal = Box(root, "Goal", Vector2.one, new Vector2(-346f, -80f), new Vector2(-16f, -16f));
            goalBox = goal.rectTransform;
            goalText = Line(goal.transform, "", 17, UiKit.Ink, 14f, 10f, 302f, 100f, TextAnchor.UpperLeft);

            bar = UiKit.Rect("Build", root);

            Button Big(string name, Sprite picture, float x, float wide, UnityEngine.Events.UnityAction click, out Text words)
            {
                var b = Press(bar, name, "", 16, click);
                ((RectTransform)b.transform).Place(Vector2.zero, Vector2.up, new Vector2(x, 0f), new Vector2(x + wide, 0f));
                var p = UiKit.Box(b.transform, "picture", Color.white, picture);
                p.type = Image.Type.Simple;
                p.raycastTarget = false;
                p.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(9f, -21f), new Vector2(51f, 21f));
                words = b.GetComponentInChildren<Text>();
                words.fontStyle = FontStyle.Normal;
                words.supportRichText = true;
                words.alignment = TextAnchor.MiddleLeft;
                words.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(59f, 0f), new Vector2(-4f, 0f));
                return b;
            }
            eggButton = Big("Egg", Pictures.Egg, 0f, EggWide, () => game.PressEgg(), out var eggText);
            eggText.text = "<size=20><b>Egg</b></size>\n" + Village.EggFood + " food";
            menuButton = Big("Build", Pictures.Hut, EggWide + BarGap, MenuWide, () => menu.Toggle(), out menuText);
            ideasButton = Big("Ideas", Pictures.Of(Thing.Stone), EggWide + MenuWide + BarGap * 2f, IdeasWide, () => game.OpenIdeas(), out ideasText);
            ShowIdeas(false);

            var bubble = UiKit.Box(root, "Thought", new Color(1f, 1f, 1f, 0.92f), UiKit.Circle);
            bubble.type = Image.Type.Simple;
            bubble.raycastTarget = false;
            thought = bubble.rectTransform;
            thoughtPicture = UiKit.Box(thought, "picture", Color.white);
            thoughtPicture.raycastTarget = false;
            thoughtPicture.rectTransform.Fill(15f);
            thought.gameObject.SetActive(false);

            var t = UiKit.Box(root, "Tip", UiKit.Panel, UiKit.Round);
            t.raycastTarget = false;
            tip = t.rectTransform;
            tipText = UiKit.Label(t.transform, "", 17, UiKit.Ink, TextAnchor.MiddleCenter);
            tip.gameObject.SetActive(false);
        }

        /// Shows a picture over somebody's head for a few seconds.
        public void Think(Member who, Sprite picture)
        {
            thinker = who;
            thoughtPicture.sprite = picture;
            thoughtUntil = clock + 7f;
        }

        void StepThought(Camera cam)
        {
            var p = thinker != null && clock < thoughtUntil ? cam.WorldToViewportPoint(thinker.Position + Vector3.up * (thinker.Height + 0.6f)) : Vector3.back;
            if (thought.gameObject.activeSelf != p.z > 0f) thought.gameObject.SetActive(p.z > 0f);
            if (p.z <= 0f) return;
            // (It pops up.)
            float r = 46f * Mathf.SmoothStep(0.2f, 1f, (clock - thoughtUntil + 7f) * 4f);
            thought.Place(p, p, new Vector2(-r, 10f), new Vector2(r, 10f + r * 2f));
        }

        static void Set(Text t, string words) { if (t.text != words) t.text = words; }
        static void Dim(Button b, bool ready)
        {
            var c = ready ? UiKit.ButtonBg : new Color(UiKit.ButtonBg.r, UiKit.ButtonBg.g, UiKit.ButtonBg.b, 0.55f) * 0.8f;
            if (b.image.color != c) b.image.color = c;
        }

        float nextLook;

        void StepVillage(Orders orders, Camera cam)
        {
            var v = game.home;
            if (v == null) return;
            // The words don't have to be worked out again every moment.
            if (clock >= nextLook)
            {
                nextLook = clock + 0.15f;
                int food = v.Count(Good.Food);
                for (int i = 0; i < Village.Kinds; i++)
                {
                    int n = v.Count((Good)i);
                    if (goodText[i].text != "" && goodText[i].text != n.ToString() && Application.isPlaying) goodHop[i].Hop();
                    Set(goodText[i], n.ToString());
                    goodText[i].color = n >= v.Limit ? UiKit.Accent : food < 5 && (System.Array.IndexOf(Village.Foods, (Good)i) >= 0) ? new Color(1f, 0.45f, 0.4f) : UiKit.Ink;
                }
                Set(tribeText, "Beds <b>" + v.Beds + "</b>    Room <b>" + v.Limit + "</b>    " + (v.Night ? "Night" : "Day"));
                foreach (var j in Jobs) Set(jobText[j], v.CountOf(j).ToString());
                int free = v.CountOf(Job.None), young = v.members.Count(m => m.grown < 1f);
                Set(jobless, young > 0 ? young + " growing up" : "");
                jobless.color = UiKit.Muted;
                SetGoal(game.Goal());
                StepGoods();
                Set(tribeWords, "<b>Tribe " + v.members.Count + "</b>    " + (free > 0 ? "<color=#ffb52e>" + free + " without a job</color>" : v.eggs.Count > 0 ? v.eggs.Count + (v.eggs.Count == 1 ? " egg" : " eggs") : JobsOpen ? "close (J)" : "jobs (J)"));
                int chosen = orders.picked.Count(m => !m.chief && m.grown >= 1f);
                if (chosen > 0) { Set(jobless, "+ is for the " + chosen + " you picked"); jobless.color = UiKit.Accent; }
                foreach (var j in Jobs) { Dim(jobButton[(j, 1)], free > 0 || chosen > 0); Dim(jobButton[(j, -1)], v.CountOf(j) > 0); }
                Dim(eggButton, v.NoEgg == null);
                if (FishersShowing != v.Stands(BuildingKind.Fishing)) ShowFishers(!FishersShowing);
                Set(menuText, "<size=20><b>Build</b></size>\n" + (menu.New is BuildingKind fresh ? "<color=#ffb52e>New: " + Buildings.Of(fresh).name.ToLowerInvariant() + "</color>" : "press B"));
                ShowIdeas(v.stone.Built);
                Set(ideasText, "<size=20><b>Ideas</b></size>\n" + (v.stone.lying.HasValue ? "Tinkering " + Mathf.FloorToInt(v.stone.progress * 100f) + "%" : v.stone.found.Count + " of " + Ideas.Count));
            }
            // By the pointer: what a click there does.
            string words = null;
            var at = Vector3.zero;
            if (game.buildings.placing.HasValue)
            {
                at = game.buildings.shadowAt + Vector3.up * 4.2f;
                words = game.buildings.fits ? "Click: build it here" + (game.buildings.CanTurn ? "    R: turn it" : "") : game.buildings.Fits(game.buildings.placing.Value, game.buildings.shadowAt, out string why) ? null : why;
            }
            else if (orders.hoverFoe != null)
            {
                at = orders.hoverFoe.Middle;
                words = orders.hoverFoe.Giant ? "Click: drive it off" : orders.hoverFoe.Wild ? "Click: fight it. Careful, it is fierce" : orders.hoverFoe.Raiding ? "Click: stop this raider" : "Click: attack them";
            }
            else if (orders.overStone)
            {
                at = v.stone.site.middle;
                words = v.stone.lying.HasValue ? "Somebody is tinkering: " + Mathf.FloorToInt(v.stone.progress * 100f) + "%" : "Click: try two things together";
            }
            else if (orders.overFire)
            {
                at = v.at + Vector3.up * 2f;
                words = game.party.On ? "Click: stop dancing" : "Click: dance round the fire";
            }
            else if (orders.overHut != null)
            {
                string job = WorkHuts.JobOf(orders.overHut.kind).ToString().ToLowerInvariant();
                at = orders.overHut.at + Vector3.up * 3.4f;
                words = orders.picked.Count > 0 ? "Click: become " + job + (orders.picked.Count > 1 ? "s" : "") : v.CountOf(WorkHuts.JobOf(orders.overHut.kind)) + " " + job + "s. Pick members to add more";
            }
            else if (orders.hover != null)
            {
                at = orders.hover.prey != null ? orders.hover.prey.Middle : orders.hover.middle;
                words = "Click: " + orders.hover.Words;
            }
            var p = words != null ? cam.WorldToViewportPoint(at) : Vector3.back;
            tip.gameObject.SetActive(p.z > 0f);
            if (p.z <= 0f) return;
            Set(tipText, words);
            tip.Place(p, p, new Vector2(-170f, 26f), new Vector2(170f, 58f));
        }

        public void Build(TribeStageGame g)
        {
            game = g;
            Canvas = UiKit.MakeCanvas(gameObject, 10);
            var root = Canvas.transform;

            var keys = UiKit.Box(root, "Keys", UiKit.Panel, UiKit.Round);
            keys.color = new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 0.85f);
            keys.raycastTarget = false;
            keys.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(16f, 16f), new Vector2(386f, 228f));
            keysText = UiKit.Label(keys.transform, Keys, 16, UiKit.Ink);
            keysText.supportRichText = true;
            keysText.lineSpacing = 1.2f;
            keysText.rectTransform.Fill(14f);
            keysBox = keys.rectTransform;
            teachButton = Press(keys.transform, "Teach", "Show me how to play", 17, () => { ShowKeys(false); tutorial.Begin(); });
            ((RectTransform)teachButton.transform).Place(Vector2.zero, Vector2.zero, new Vector2(14f, 12f), new Vector2(356f, 52f));
            ShowKeys(false);

            pickedBox = Bar(root, "Picked", new Vector2(0.5f, 0f), 84f, 200f, 38f, 18, out pickedText);
            toastBox = Bar(root, "Toast", new Vector2(0.5f, 1f), -176f, 320f, 52f, 20, out toastText);
            toastBox.gameObject.SetActive(false);
            PopIn.On(toastBox);

            events = new EventList(root);
            BuildVillage(root);
            map = TribeMap.Make(game, root);
            strangers = new StrangerHud(game, root);
            fight = new FightHud(game, root);
            menu = new BuildMenu(game, root);
            tutorial = new Tutorial(game, root);

            var b = UiKit.Box(root, "Box", new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.2f));
            b.raycastTarget = false;
            b.gameObject.AddComponent<Outline>().effectColor = UiKit.Accent;
            box = b.rectTransform;
            box.gameObject.SetActive(false);
            SetPicked(new List<Member>());
        }

        static Image Bar(Transform root, string name, Vector2 anchor, float y, float half, float high, int size, out Text text)
        {
            var bar = UiKit.Box(root, name, UiKit.Panel, UiKit.Round);
            bar.raycastTarget = false;
            bar.rectTransform.Place(anchor, anchor, new Vector2(-half, y), new Vector2(half, y + high));
            text = UiKit.Label(bar.transform, "", size, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            text.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f));
            // (Two long lines get a little smaller rather than touch the edge.)
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return bar;
        }

        /// Something happened: small words on the left. (Toast answers what you just did, in the middle.)
        public void Event(string text, float secs = 5f, bool bad = false) => events.Add(text, secs, bad);
        public EventList events;

        public void Toast(string text, float secs = 4f)
        {
            toastText.text = text;
            toastBox.gameObject.SetActive(true);
            // (In a narrow window it lies over the boxes at the sides.)
            toastBox.transform.SetAsLastSibling();
            toastUntil = clock + secs;
        }

        /// Who is picked, in words: "Chief, 2 gatherers, 1 guard".
        public static string Words(List<Member> picked)
        {
            var bits = new List<string>();
            if (picked.Any(m => m.chief)) bits.Add("Chief");
            foreach (var g in picked.Where(m => !m.chief).GroupBy(m => m.job).OrderBy(g => g.Key))
            {
                string name = g.Key == Job.None ? "member" : g.Key.ToString().ToLowerInvariant();
                bits.Add(g.Count() + " " + name + (g.Count() == 1 ? "" : "s"));
            }
            return string.Join(", ", bits);
        }

        public void SetPicked(List<Member> picked)
        {
            pickedBox.gameObject.SetActive(picked.Count > 0);
            string words = Words(picked);
            if (pickedText.text != words) pickedText.text = words;
        }

        /// Puts something at a spot on the screen (in dots from the bottom left).
        void At(RectTransform rt, Vector2 min, Vector2 max)
        {
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            rt.Place(new Vector2(min.x / w, min.y / h), new Vector2(max.x / w, max.y / h), Vector2.zero, Vector2.zero);
        }

        public void Step(float dt, Orders orders, Camera cam)
        {
            clock += dt;

            if (ToastShowing && clock > toastUntil) toastBox.gameObject.SetActive(false);
            SetPicked(orders.picked);
            StepVillage(orders, cam);
            // (Under the Tribe button, or under the jobs while those are open.)
            events.Step(dt, (JobsOpen ? jobsBox : (RectTransform)tribeButton.transform).offsetMin.y - 14f);
            StepThought(cam);
            map.Step(dt);
            strangers.Step(dt, cam);
            fight.Step(dt, cam);
            if (menu.IsOpen && fight.TricksShowing) menu.Close();
            menu.Step(dt);
            tutorial.Step(dt, cam);
            // (One thing to do next is enough.)
            if (goalBox.gameObject.activeSelf == tutorial.On) goalBox.gameObject.SetActive(!tutorial.On);
            // (In a fight the tricks lie where the buildings are.)
            if (bar.gameObject.activeSelf == fight.TricksShowing) bar.gameObject.SetActive(!fight.TricksShowing);
            box.gameObject.SetActive(orders.box.HasValue);
            if (orders.box.HasValue) At(box, orders.box.Value.min, orders.box.Value.max);
            while (dots.Count < orders.picked.Count)
            {
                var d = UiKit.Box(Canvas.transform, "dot", UiKit.Accent, UiKit.Circle);
                d.raycastTarget = false;
                d.type = Image.Type.Simple;
                d.gameObject.AddComponent<Outline>().effectColor = UiKit.AccentInk;
                d.transform.SetAsFirstSibling();
                dots.Add(d.rectTransform);
            }
            for (int i = 0; i < dots.Count; i++)
            {
                var p = i < orders.picked.Count ? cam.WorldToViewportPoint(orders.picked[i].Position + Vector3.up * (orders.picked[i].Height + 0.5f)) : Vector3.back;
                bool on = p.z > 0f;
                if (dots[i].gameObject.activeSelf != on) dots[i].gameObject.SetActive(on);
                if (!on) continue;
                float r = orders.picked[i].chief ? 8f : 5.5f;
                dots[i].Place(p, p, new Vector2(-r, -r), new Vector2(r, r));
            }
        }
    }
}

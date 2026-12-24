using System.Collections.Generic;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// What the screen shows while walking in the war stage: a small cross in the middle, the shots left at the bottom right, and
    /// at the left the keys that haven't been used yet, one line each, and the news.
    public class WarHud : MonoBehaviour
    {
        public Canvas canvas;
        public Image fade;
        public EventList events;
        public WarLessons lessons;
        public Text shots, targets, prompt, damage;
        public RectTransform cross, strip, bar;
        /// The marks on the strip: home, then the camps.
        public readonly List<RectTransform> marks = new List<RectTransform>();
        public Text away;
        readonly List<Image> markImages = new List<Image>(), arcs = new List<Image>();
        CanvasGroup barGroup;
        Image edge;
        /// The keys still to try. Each goes when it has been used.
        public readonly List<(string id, Text text)> tips = new List<(string, Text)>();
        readonly RectTransform[] ticks = new RectTransform[4];
        RectTransform tipBox;
        CanvasGroup crossGroup, mark;
        WarStageGame game;
        float struck = 9f, dark;

        static readonly (string id, string words)[] Keys =
        {
            ("walk", "<b>W A S D</b>  walk"), ("shoot", "<b>Left click</b>  shoot"), ("aim", "<b>Hold right click</b>  aim"), ("reload", "<b>R</b>  reload"),
            ("run", "<b>Shift</b>  run"), ("jump", "<b>Space</b>  jump"), ("duck", "<b>Hold C</b>  duck"),
            ("punch", "<b>V</b>  punch"), ("hide", "<b>H</b>  put your gun away"), ("squad", "<b>Tab</b>  squad: stay or follow"), ("map", "<b>M</b>  sea map"),
        };

        public void Build(WarStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 10);
            cross = UiKit.Rect("Cross", canvas.transform).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            crossGroup = cross.gameObject.AddComponent<CanvasGroup>();
            Image Bit(Transform parent, Vector2 half, float turn)
            {
                // (A dark edge, so it can be seen on any ground.)
                var edge = UiKit.Box(parent, "edge", new Color(0.05f, 0.03f, 0.05f, 0.55f));
                edge.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, -half - Vector2.one * 1.2f, half + Vector2.one * 1.2f);
                edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
                UiKit.Box(edge.transform, "bit", new Color(1f, 0.97f, 0.9f, 0.95f)).rectTransform.Fill(1.2f);
                foreach (var i in edge.GetComponentsInChildren<Image>()) i.raycastTarget = false;
                return edge;
            }
            Bit(cross, Vector2.one * 1.5f, 0f);
            for (int i = 0; i < 4; i++) ticks[i] = Bit(cross, new Vector2(5f, 1.1f), i * 90f).rectTransform;
            var markRoot = UiKit.Rect("Mark", cross).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            mark = markRoot.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < 4; i++)
            {
                var m = Bit(markRoot, new Vector2(6f, 1.4f), 45f + i * 90f).rectTransform;
                m.anchoredPosition = Quaternion.Euler(0f, 0f, 45f + i * 90f) * Vector3.right * 15f;
                m.GetChild(0).GetComponent<Image>().color = UiKit.Accent;
            }
            // (Dark behind it, so it can be read on sand and snow.)
            gunBox = UiKit.Box(canvas.transform, "Gun", new Color(0.1f, 0.05f, 0.08f, 0.42f), UiKit.Round);
            gunBox.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-250f, 6f), new Vector2(-18f, 108f));
            gunBox.raycastTarget = false;
            shots = UiKit.Label(canvas.transform, "", 30, UiKit.Ink, TextAnchor.LowerRight, FontStyle.Bold);
            shots.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-320f, 26f), new Vector2(-34f, 90f));
            shots.raycastTarget = false;
            targets = UiKit.Label(canvas.transform, "", 18, UiKit.Ink, TextAnchor.LowerRight);
            targets.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-320f, 72f), new Vector2(-34f, 104f));
            targets.raycastTarget = false;
            targets.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            shots.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);

            // Your shots, one by one: the ones left are light. (Under the number.)
            for (int i = 0; i < MostRounds; i++)
            {
                var r = UiKit.Box(canvas.transform, "round", UiKit.Ink, UiKit.Round);
                r.raycastTarget = false;
                r.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.5f);
                rounds.Add(r);
            }

            prompt = UiKit.Label(canvas.transform, "", 24, UiKit.Ink, TextAnchor.MiddleCenter);
            prompt.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-300f, 120f), new Vector2(300f, 170f));
            damage = UiKit.Label(cross, "", 22, UiKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            damage.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(30f, 10f), new Vector2(130f, 44f));
            foreach (var t in new[] { prompt, damage }) { t.raycastTarget = false; t.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f); }

            MakeShells();
            MakeStrip();
            MakeHealth();
            MakeSquad();
            MakeTalk();
            var box = UiKit.Box(canvas.transform, "Keys", new Color(0.1f, 0.05f, 0.08f, 0.6f), UiKit.Round);
            box.raycastTarget = false;
            tipBox = box.rectTransform;
            foreach (var (id, w) in Keys)
            {
                var t = UiKit.Label(tipBox, w, 18, UiKit.Ink);
                t.raycastTarget = false;
                tips.Add((id, t));
            }
            LayTips();
            lessons = new WarLessons(g, canvas.transform);
            events = new EventList(canvas.transform);
            fade = UiKit.Box(canvas.transform, "Fade", Color.black, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            dark = 1f;
        }

        // ---------- Which way ----------

        const float StripHalf = 230f, StripAngle = 75f;

        /// A thin line at the top: a mark for home and one for each camp, where they are as you look now.
        void MakeStrip()
        {
            strip = UiKit.Rect("Strip", canvas.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-StripHalf - 16f, -44f), new Vector2(StripHalf + 16f, -14f));
            var line = UiKit.Box(strip, "line", new Color(0.1f, 0.05f, 0.08f, 0.5f), UiKit.Round);
            line.rectTransform.Fill(0f);
            line.raycastTarget = false;
            Image Mark(Color c, bool flag)
            {
                var r = UiKit.Rect(flag ? "camp" : "home", strip).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-9f, -9f), new Vector2(9f, 9f));
                Image i;
                if (flag)
                {
                    // A little flag on a pole.
                    UiKit.Box(r, "pole", UiKit.Ink).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(3f, 0f), new Vector2(5f, 18f));
                    i = UiKit.Box(r, "cloth", c);
                    i.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(5f, 8f), new Vector2(17f, 18f));
                }
                else
                {
                    // A little house.
                    i = UiKit.Box(r, "roof", c);
                    i.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-5.5f, -3.5f), new Vector2(5.5f, 7.5f));
                    i.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    UiKit.Box(r, "walls", UiKit.Ink).rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-6f, -8f), new Vector2(6f, 1.5f));
                }
                foreach (var g in r.GetComponentsInChildren<Image>()) g.raycastTarget = false;
                r.localScale = Vector3.one * 1.25f;
                marks.Add(r);
                markImages.Add(i);
                return i;
            }
            Mark(game.Colour, false);
            foreach (var c in game.camps.all) Mark(game.RaiderColour, true);
            if (game.camps.town != null)
            {
                Mark(game.camps.town.post.colour, false).transform.parent.name = "town";
                // Where the raiders are, when they attack it.
                Mark(new Color(1f, 0.55f, 0.2f), true).transform.parent.name = "raid";
            }
            if (game.camps.landing != null)
            {
                // And those who come over the sea.
                landing = Mark(new Color(1f, 0.55f, 0.2f), true);
                landing.transform.parent.name = "landing";
            }
            BoatMark();
            away = UiKit.Label(canvas.transform, "", 16, UiKit.Ink, TextAnchor.UpperCenter);
            away.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -72f), new Vector2(150f, -48f));
            away.raycastTarget = false;
            away.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            // What there is to do, and which way (dark behind it, so it can be read before a white cloud).
            goalBox = UiKit.Box(canvas.transform, "Goal", new Color(0.1f, 0.05f, 0.08f, 0.6f), UiKit.Round);
            goalBox.raycastTarget = false;
            goal = UiKit.Label(canvas.transform, "", 21, UiKit.Accent, TextAnchor.UpperCenter, FontStyle.Bold);
            goal.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-420f, -106f), new Vector2(420f, -76f));
            goalWay = UiKit.Label(canvas.transform, "", 17, UiKit.Ink, TextAnchor.UpperCenter);
            goalWay.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-300f, -132f), new Vector2(300f, -106f));
            foreach (var g in new[] { goal, goalWay }) { g.raycastTarget = false; g.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.75f); }
            goals = new WarGoals(game);
        }

        Image landing;
        public WarGoals goals;
        public Text goal, goalWay;
        public Image goalBox;
        static readonly Color Watch = new Color(1f, 0.62f, 0.4f);

        /// (Not in the lessons, which say themselves what to do, nor while somebody talks.)
        void ShowGoal(float dt, bool only)
        {
            goals.Step(dt, only || lessons.On || Talking || game.fallen > 0f);
            bool other = goal.text != goals.Text || goalWay.text != goals.Way;
            if (goal.text != goals.Text) goal.text = goals.Text;
            if (goalWay.text != goals.Way) goalWay.text = goals.Way;
            if (other)
            {
                float half = Mathf.Max(goal.preferredWidth, goalWay.preferredWidth) * 0.5f + 16f;
                goalBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-half, goals.Way == "" ? -108f : -132f), new Vector2(half, -72f));
            }
            goalBox.enabled = goals.Text != "";
            goal.color = goals.Danger ? Watch : UiKit.Accent;
        }

        /// A little boat: a sail on a hull.
        void BoatMark()
        {
            var r = UiKit.Rect("boat", strip).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-9f, -9f), new Vector2(9f, 9f));
            UiKit.Box(r, "hull", new Color(0.72f, 0.48f, 0.3f)).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0f, 0f), new Vector2(18f, 5f));
            var sail = UiKit.Box(r, "sail", game.Colour);
            sail.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(4f, 6.5f), new Vector2(14f, 18f));
            foreach (var i in r.GetComponentsInChildren<Image>()) i.raycastTarget = false;
            r.localScale = Vector3.one * 1.25f;
            marks.Add(r);
            markImages.Add(sail);
        }

        void ShowStrip()
        {
            var p = game.player;
            float nearest = 9f;
            away.text = "";
            var town = game.camps.town;
            for (int i = 0; i < marks.Count; i++)
            {
                var camp = i == 0 || i > game.camps.all.Count ? null : game.camps.all[i - 1];
                bool isBoat = i == marks.Count - 1, isLanding = landing != null && i == marks.Count - 2, isTown = !isBoat && !isLanding && i == game.camps.all.Count + 1, isRaid = !isBoat && !isLanding && i > game.camps.all.Count + 1;
                // (On another island there is no home.)
                if (i == 0 && game.Overseas) { marks[i].gameObject.SetActive(false); continue; }
                if (isLanding && !game.camps.landing.On) { marks[i].gameObject.SetActive(false); continue; }
                bool isFriends = isRaid && town.raid == null && town.FriendsHere && !town.friends.Empty;
                if (isRaid && town.raid == null && !isFriends) { marks[i].gameObject.SetActive(false); continue; }
                var to = Vector3.ProjectOnPlane((isBoat ? game.boat.beach : isLanding ? game.camps.landing.At : isFriends ? town.FriendsAt : isRaid ? town.RaidAt : isTown ? town.at : camp == null ? game.startAt : camp.at) - p.transform.position, Vector3.up);
                float off = to.sqrMagnitude < 1f ? 0f : Mathf.DeltaAngle(p.yaw, Quaternion.LookRotation(to).eulerAngles.y);
                bool on = Mathf.Abs(off) < StripAngle && to.magnitude > 12f;
                if (marks[i].gameObject.activeSelf != on) marks[i].gameObject.SetActive(on);
                if (!on) continue;
                marks[i].anchoredPosition = new Vector2(off / StripAngle * StripHalf, 0f);
                if (isRaid) markImages[i].color = isFriends ? town.friends.colour : new Color(1f, 0.55f, 0.2f);
                if (isLanding) markImages[i].color = game.camps.landing.crew.colour;
                if (isTown) markImages[i].color = town.IsBeaten ? game.Colour : town.post.colour;
                if (camp != null) markImages[i].color = camp.taken ? game.Colour : game.RaiderColour;
                if (Mathf.Abs(off) >= nearest) continue;
                nearest = Mathf.Abs(off);
                away.text = (isBoat ? "Boat" : isLanding ? game.camps.landing.Name : isFriends ? "Their friends" : isRaid ? "Raiders" : isTown ? (town.IsBeaten ? "Your town" : "Town") : camp == null ? "Home" : camp.taken ? "Your camp" : "Camp") + "  " + Mathf.RoundToInt(to.magnitude) + " m";
            }
        }

        // ---------- Your health ----------

        void MakeHealth()
        {
            // The edges of the view get dark when you are badly hurt.
            edge = UiKit.Box(canvas.transform, "Hurt", Color.clear, Edges());
            edge.rectTransform.Fill(0f);
            edge.type = Image.Type.Simple;
            edge.raycastTarget = false;
            edge.transform.SetAsFirstSibling();
            bar = UiKit.Rect("Health", canvas.transform).Place(Vector2.zero, Vector2.zero, new Vector2(34f, 34f), new Vector2(254f, 52f));
            barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            UiKit.Box(bar, "back", new Color(0.1f, 0.05f, 0.08f, 0.7f), UiKit.Round).rectTransform.Fill(0f);
            UiKit.Box(bar, "full", new Color(0.4f, 0.85f, 0.6f), UiKit.Round).rectTransform.Fill(3f);
            foreach (var i in bar.GetComponentsInChildren<Image>()) i.raycastTarget = false;
            for (int k = 0; k < 4; k++)
            {
                var a = UiKit.Box(cross, "arc", new Color(1f, 0.55f, 0.2f, 0f), Arc());
                a.type = Image.Type.Simple;
                a.rectTransform.Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-150f, -150f), new Vector2(150f, 150f));
                a.raycastTarget = false;
                arcs.Add(a);
            }
        }

        static Sprite edges, arc;

        static Sprite Paint(int n, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f)));
            t.SetPixels32(px);
            t.Apply();
            var s = Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * 0.5f);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        static Sprite Edges() => edges != null ? edges : edges = Paint(128, (x, y) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.35f, new Vector2(x, y).magnitude)));
        /// A piece of a ring at the top.
        static Sprite Arc() => arc != null ? arc : arc = Paint(256, (x, y) =>
        {
            float r = new Vector2(x, y).magnitude, a = Mathf.Abs(Mathf.Atan2(x, y)) * Mathf.Rad2Deg;
            return Mathf.Clamp01((0.045f * Mathf.Clamp01(1.2f - a / 24f) - Mathf.Abs(r - 0.9f)) * 60f);
        });

        void ShowHealth()
        {
            var p = game.player;
            float full = p.health / FirstPerson.Most;
            barGroup.alpha = Mathf.MoveTowards(barGroup.alpha, full < 0.999f ? 1f : 0f, 0.05f);
            var f = (RectTransform)bar.Find("full");
            f.anchorMax = new Vector2(Mathf.Max(0.04f, full), 1f);
            f.GetComponent<Image>().color = full < 0.35f ? new Color(1f, 0.55f, 0.2f) : new Color(0.4f, 0.85f, 0.6f);
            float low = Mathf.Clamp01((0.5f - full) / 0.5f), jolt = Mathf.Exp(-p.sinceHurt * 4f);
            edge.color = new Color(0.16f, 0.04f, 0.14f, Mathf.Clamp01(0.75f * low + 0.35f * jolt));
            for (int k = 0; k < arcs.Count; k++)
            {
                int i = p.blows.Count - 1 - k;
                float a = i < 0 ? 0f : Mathf.Clamp01(1.6f - (p.Clock - p.blows[i].at));
                arcs[k].color = new Color(1f, 0.55f, 0.2f, a);
                if (a <= 0f) continue;
                var to = Vector3.ProjectOnPlane(p.blows[i].from - p.transform.position, Vector3.up);
                if (to.sqrMagnitude > 0.01f) arcs[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.DeltaAngle(p.yaw, Quaternion.LookRotation(to).eulerAngles.y));
            }
        }

        // ---------- Your squad ----------

        /// A dot for each of them at the bottom left: orange when it is hurt, empty when it is at home; and what they do now.
        public readonly List<Image> dots = new List<Image>();
        public Text doing;

        void MakeSquad()
        {
            for (int i = 0; i < Squad.Most; i++)
            {
                var d = UiKit.Box(canvas.transform, "mate", Color.white, UiKit.Round);
                d.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(36f + i * 22f, 64f), new Vector2(50f + i * 22f, 78f));
                d.raycastTarget = false;
                d.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
                dots.Add(d);
            }
            doing = UiKit.Label(canvas.transform, "", 16, UiKit.Ink, TextAnchor.MiddleLeft);
            doing.raycastTarget = false;
            doing.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
        }

        void ShowSquad()
        {
            var squad = game.camps.squad;
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i < squad.members.Count;
                if (dots[i].gameObject.activeSelf != on) dots[i].gameObject.SetActive(on);
                if (!on) continue;
                var m = squad.members[i];
                var c = m.mate.town ? game.TownColour : game.Colour;
                dots[i].color = m.home ? new Color(0.1f, 0.05f, 0.08f, 0.6f) : m.soldier.limping || m.soldier.health < m.soldier.most * 0.4f ? new Color(1f, 0.55f, 0.2f) : c;
            }
            doing.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(42f + squad.members.Count * 22f, 58f), new Vector2(260f + squad.members.Count * 22f, 84f));
            doing.text = squad.members.TrueForAll(m => m.home) ? "" : squad.order == Squad.Order.Stay ? "staying" : squad.order == Squad.Order.Attack ? "attacking" : "";
        }

        // ---------- Somebody talks to you ----------

        RectTransform talk;
        Text who, words;
        readonly List<string> lines = new List<string>();
        System.Action then;
        public bool Talking => lines.Count > 0;
        public string Saying => Talking ? lines[0] : "";

        void MakeTalk()
        {
            var box = UiKit.Box(canvas.transform, "Talk", new Color(0.1f, 0.05f, 0.08f, 0.86f), UiKit.Round);
            box.raycastTarget = false;
            talk = box.rectTransform;
            talk.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-330f, 110f), new Vector2(330f, 250f));
            who = UiKit.Label(talk, "", 17, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            who.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(22f, -40f), new Vector2(-22f, -12f));
            words = UiKit.Label(talk, "", 20, UiKit.Ink, TextAnchor.UpperLeft);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(22f, 28f), new Vector2(-22f, -40f));
            var on = UiKit.Label(talk, "<b>E</b>  go on", 16, UiKit.Ink, TextAnchor.LowerRight);
            on.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(22f, 8f), new Vector2(-18f, 32f));
            foreach (var t in talk.GetComponentsInChildren<Text>()) t.raycastTarget = false;
            talk.gameObject.SetActive(false);
        }

        /// These lines, one after the other (E goes on), and what happens after the last one.
        public void Talk(string name, List<string> say, System.Action after)
        {
            lines.Clear();
            lines.AddRange(say);
            then = after;
            who.text = name;
            Lines();
        }

        void Lines()
        {
            talk.gameObject.SetActive(Talking);
            words.text = Saying;
        }

        public void Next()
        {
            if (!Talking) return;
            lines.RemoveAt(0);
            Lines();
            if (Talking) return;
            var t = then;
            then = null;
            t?.Invoke();
        }

        /// The talk is broken off.
        public void Quiet()
        {
            lines.Clear();
            then = null;
            Lines();
        }

        /// Dark, and slowly light again.
        public void Dark() => dark = 1f;

        public float TipsBottom => lessons.Showing ? -16f - WarLessons.High : tips.Count == 0 ? -20f : -20f - Tall;
        /// (Never more than seven at once; the next one comes when one has been used.)
        const int MostTips = 3;
        float Tall => Mathf.Min(MostTips, tips.Count) * 27f + 16f;

        void LayTips()
        {
            tipBox.gameObject.SetActive(tips.Count > 0);
            tipBox.Place(Vector2.up, Vector2.up, new Vector2(16f, -16f - Tall), new Vector2(256f, -16f));
            for (int i = 0; i < tips.Count; i++) tips[i].text.gameObject.SetActive(i < MostTips);
            for (int i = 0; i < tips.Count; i++) tips[i].text.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(14f, -8f - (i + 1) * 27f), new Vector2(-8f, -8f - i * 27f));
        }

        /// This key has been used: it need not be told any more.
        public void Used(string id)
        {
            int i = tips.FindIndex(t => t.id == id);
            if (i < 0) return;
            Spork.Cell.CellAssets.Kill(tips[i].text.gameObject);
            tips.RemoveAt(i);
            LayTips();
        }

        /// What E does here.
        string Prompt()
        {
            var camps = game.camps;
            if (Talking || game.fallen > 0f || game.Sailing) return "";
            if (camps.AtFlag != null) return "<b>E</b>  raise your flag";
            if (camps.town != null && camps.town.CanTalk) return camps.town.TakesShells ? "<b>E</b>  talk        <b>G</b>  give shells" : "<b>E</b>  talk";
            if (camps.town != null && camps.town.AtDrum) return "<b>E</b>  take the " + camps.town.Thing;
            if (camps.hunt.AtBasket is Camp full) return $"<b>E</b>  take the shells ({full.shells})";
            if (game.AtBench) return "<b>E</b>  change your gun";
            if (game.boat != null && game.boat.Beside && !camps.Fighting) return "<b>E</b>  sail to another island";
            return camps.squad.AtHand is Squad.Member m ? $"<b>E</b>  give {m.mate.name} another gun" : "";
        }

        // ---------- Shells ----------

        /// How many you have, at the top right; and beside a chief how far they trust you.
        public RectTransform purse, trust;
        public Text shellCount, trustWords;
        Image trustBar;
        Transform shellPicture;
        int shown = -1;
        float shellPop = 9f;

        void MakeShells()
        {
            var box = UiKit.Box(canvas.transform, "Shells", new Color(0.1f, 0.05f, 0.08f, 0.42f), UiKit.Round);
            purse = box.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-126f, -58f), new Vector2(-18f, -14f));
            var i = UiKit.Box(purse, "shell", Color.white, Pictures.Of(TribeStage.Good.Shell));
            i.type = Image.Type.Simple;
            shellPicture = i.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, -15f), new Vector2(42f, 15f));
            shellCount = UiKit.Label(purse, "0", 24, UiKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
            shellCount.rectTransform.Fill(0f);
            shellCount.rectTransform.offsetMax = new Vector2(-14f, 0f);
            shellCount.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);

            var back = UiKit.Box(canvas.transform, "Trust", new Color(0.1f, 0.05f, 0.08f, 0.6f), UiKit.Round);
            trust = back.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 172f), new Vector2(190f, 232f));
            trustWords = UiKit.Label(trust, "", 18, UiKit.Ink, TextAnchor.MiddleCenter);
            trustWords.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(8f, -34f), new Vector2(-8f, -6f));
            var well = UiKit.Box(trust, "well", new Color(0f, 0f, 0f, 0.5f), UiKit.Round);
            well.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(20f, 11f), new Vector2(-20f, 23f));
            trustBar = UiKit.Box(well.transform, "full", new Color(1f, 0.72f, 0.68f), UiKit.Round);
            trustBar.rectTransform.Fill(2f);
            foreach (var g in purse.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            foreach (var g in trust.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            trust.gameObject.SetActive(false);
        }

        void ShowShells(float dt, bool only)
        {
            int have = game.data.war.shells;
            if (shown != have) { if (shown >= 0) shellPop = 0f; shown = have; shellCount.text = have.ToString(); }
            shellPop += dt;
            shellPicture.localScale = Vector3.one * (1f + 0.45f * Mathf.Exp(-shellPop * 7f));
            var town = game.camps.town;
            bool on = !only && !Talking && game.fallen <= 0f && town != null && town.TakesShells && game.camps.AtFlag == null;
            if (trust.gameObject.activeSelf != on) trust.gameObject.SetActive(on);
            if (!on) return;
            string w = town.Left == 1 ? "They trust you for one shell more" : town.Trust <= 0f ? $"They trust you for {town.Left} shells" : $"They trust you for {town.Left} shells more";
            if (trustWords.text != w) trustWords.text = w;
            trustBar.rectTransform.anchorMax = new Vector2(Mathf.Max(0.04f, town.Trust), 1f);
        }

        Image gunBox;
        const int MostRounds = 40;
        public readonly List<Image> rounds = new List<Image>();
        int roundsFor = -1;

        void ShowRounds(bool only)
        {
            var s = game.shooting;
            int n = Mathf.Min(s.n.shots, MostRounds);
            bool show = !only && !game.player.gunAway;
            // Thinner when there are many, so they take the same room.
            float step = Mathf.Min(13f, 190f / Mathf.Max(1, n)), wide = Mathf.Max(2.5f, step * 0.55f);
            if (roundsFor != n)
                for (int i = 0; i < n; i++) rounds[i].rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f - (n - 1 - i) * step - wide, 14f), new Vector2(-34f - (n - 1 - i) * step, 28f));
            roundsFor = n;
            float full = s.Reloading ? s.reload / s.n.reload * n : s.left;
            for (int i = 0; i < rounds.Count; i++)
            {
                bool on = show && i < n;
                if (rounds[i].gameObject.activeSelf != on) rounds[i].gameObject.SetActive(on);
                if (!on) continue;
                bool there = n - 1 - i < full;
                rounds[i].color = !there ? new Color(0.1f, 0.05f, 0.08f, 0.5f) : s.Reloading || s.left <= s.n.shots / 4 ? UiKit.Accent : new Color(1f, 0.93f, 0.76f, 0.95f);
            }
        }

        /// A hit, and how hard it was.
        public void Struck(float hard) { struck = 0f; damage.text = Mathf.RoundToInt(hard).ToString(); }

        public void Step(float dt)
        {
            var p = game.player;
            var s = game.shooting;
            struck += dt;
            float road = game.fallen - WarStageGame.DarkFor;
            dark = game.Sailing ? game.boat.Dark : game.Carried ? Mathf.Max(1f - road / 0.7f, (road - Squad.CarryFor + 0.8f) / 0.6f) : game.fallen > 0f ? Mathf.Clamp01(game.fallen / WarStageGame.DarkFor * 1.25f) : Mathf.MoveTowards(dark, 0f, dt / 1.2f);
            ShowStrip();
            // (Nothing but the sky while they carry you, and the sea while you sail.)
            bool only = game.Carried || game.Sailing || game.view != null;
            foreach (var c in new Component[] { strip, away, gunBox, shots, targets, doing, bar, purse }) if (c.gameObject.activeSelf == only) c.gameObject.SetActive(!only);
            lessons.Step(dt, only);
            tipBox.gameObject.SetActive(tips.Count > 0 && !only && !lessons.Showing);
            ShowHealth();
            ShowSquad();
            ShowRounds(only);
            ShowShells(dt, only);
            ShowGoal(dt, only);
            fade.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, dark));
            // The four lines stand as far apart as the shots can stray.
            float gap = 7f + 450f * Mathf.Tan(s.Spread * Mathf.Deg2Rad) / Mathf.Tan(game.cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < 4; i++) ticks[i].anchoredPosition = Quaternion.Euler(0f, 0f, i * 90f) * Vector3.right * gap;
            for (int i = 0; i < 4; i++) ticks[i].gameObject.SetActive(p.aimed < 0.5f);
            crossGroup.alpha = only || p.gunAway || game.fallen > 0f ? 0f : p.Running || s.Reloading ? 0.35f : 1f;
            damage.color = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, Mathf.Clamp01(2.2f - struck / 0.5f));
            prompt.text = game.view != null ? "" : Prompt();
            mark.alpha = Mathf.Clamp01(1.6f - struck / 0.18f);
            shots.text = p.gunAway ? "<b>H</b>  take out your gun" : s.Reloading ? "Reloading" : s.left + " / " + s.n.shots;
            // (The targets only matter at home.)
            bool home = !game.Overseas && Vector3.ProjectOnPlane(p.transform.position - game.startAt, Vector3.up).magnitude < 45f;
            targets.text = home ? $"Targets hit: {game.TargetsHit} of {game.Targets.Count}" : $"Camps taken: {game.camps.Taken} of {game.camps.all.Count}";
            shots.fontSize = p.gunAway ? 18 : 30;
            shots.color = p.gunAway ? UiKit.Ink : s.left <= s.n.shots / 4 && !s.Reloading ? UiKit.Accent : UiKit.Ink;

            if (p.Speed > 1f) Used("walk");
            if (p.Running && p.Speed > p.TopSpeed) Used("run");
            if (p.jumps > 0) Used("jump");
            if (p.ducked > 0.9f) Used("duck");
            if (p.aimed > 0.9f) Used("aim");
            if (s.fired > 0) Used("shoot");
            if (game.punch.thrown > 0) Used("punch");
            if (s.Reloading) Used("reload");
            if (p.gunAway && !only) Used("hide");
            if (game.camps.squad.order != Squad.Order.Follow || game.camps.squad.members.Count == 0) Used("squad");
            events.Step(dt, TipsBottom - 6f);
        }
    }
}

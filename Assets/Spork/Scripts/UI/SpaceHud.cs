using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The screen of the space stage, as empty as it can be: the golden line at the top with a small arrow to its place, news at the left, the
    /// name of the planet you fly at, and how fast you go at the bottom.
    public class SpaceHud : MonoBehaviour
    {
        public enum Goal { Moon, Walk, Scan, Another, Dare, Leap, Stars, Free }
        /// So many suns, and so many finds, the golden line asks for.
        public const int StarsWanted = 5, FindsWanted = 3;

        public Canvas canvas;
        public EventList events;
        public SpaceLessons lessons;
        public WalkHud walk;
        public Text goal, goalWay, tagName, tagFar;
        public Image goalBox;
        public RectTransform arrow;
        /// What E does here, at the bottom.
        public Text press;
        RectTransform root, tag_, gas, notch, pressBox;
        Image gasFill, dark;
        CanvasGroup low;
        Text pace;
        SpaceStageGame game;
        float cheer, tagShown, farIn;
        PlanetPlan tagged;

        public Goal At => (Goal)Mathf.Clamp(game.space.step, 0, (int)Goal.Free);
        public PlanetPlan Tagged => tagShown > 0.01f ? tagged : null;
        /// Where the arrow points: the place of the golden line (null: nowhere).
        public PlanetPlan Target => lessons.On || cheer > 0f || game.visit != null ? null : At switch { Goal.Moon => game.Moon ?? NextLand(), Goal.Scan => game.Landable == null ? NextLand(true) : null, Goal.Another => NextLand(), Goal.Dare => NextDare(), _ => null };
        /// The same on foot: the challenge, or where it sends you.
        public Vector3? Foot
        {
            get
            {
                var x = game.visit != null && game.visit.part == Visit.Part.Walk ? game.visit.explore : null;
                if (x == null || x.arms == null) return null;
                if (x.dare != null) return x.dare.Arrow;
                if (cheer > 0f) return null;
                return At == Goal.Dare && x.light != null && !game.space.dared.Contains(x.plan.Key) ? x.light + Vector3.up * 4f : null;
            }
        }

        public void Build(SpaceStageGame g)
        {
            game = g;
            canvas = UiKit.MakeCanvas(gameObject, 10);
            root = (RectTransform)canvas.transform;
            // (Darkness while the hull goes by, under all the rest.)
            dark = UiKit.Box(canvas.transform, "Hull goes by", Color.clear);
            dark.rectTransform.Fill();
            walk = new WalkHud(g, canvas.transform);
            events = new EventList(canvas.transform);
            goalBox = UiKit.Box(canvas.transform, "Goal", new Color(0.05f, 0.06f, 0.12f, 0.6f), UiKit.Round);
            goal = UiKit.Label(goalBox.transform, "", 22, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            goal.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(0f, -38f), new Vector2(0f, -8f));
            goalWay = UiKit.Label(goalBox.transform, "", 17, UiKit.Ink, TextAnchor.MiddleCenter);
            goalWay.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(0f, -64f), new Vector2(0f, -38f));

            var a = UiKit.Box(canvas.transform, "Arrow", UiKit.Accent, Pictures.Pointer);
            a.type = Image.Type.Simple;
            arrow = a.rectTransform;
            arrow.anchorMin = arrow.anchorMax = Vector2.one * 0.5f;
            arrow.sizeDelta = Vector2.one * 30f;

            tag_ = UiKit.Rect("Planet", canvas.transform);
            tag_.anchorMin = tag_.anchorMax = Vector2.one * 0.5f;
            tag_.sizeDelta = new Vector2(420f, 60f);
            low = tag_.gameObject.AddComponent<CanvasGroup>();
            tagName = UiKit.Label(tag_, "", 22, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            tagFar = UiKit.Label(tag_, "", 16, UiKit.Ink, TextAnchor.LowerCenter);
            tagFar.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(0f, 10f), Vector2.zero);
            foreach (var t in new[] { tagName, tagFar }) { var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0f, 0f, 0.05f, 0.8f); s.effectDistance = new Vector2(1.5f, -1.5f); }

            // The speed: a slim bar, and a notch where W and S have set it.
            gas = UiKit.Meter(canvas.transform, UiKit.FillColor, out gasFill);
            var well = (RectTransform)gas.parent;
            well.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.12f, 0.7f);
            well.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-110f, 22f), new Vector2(110f, 34f));
            notch = UiKit.Box(well, "wanted", UiKit.Ink).rectTransform;
            pace = UiKit.Label(canvas.transform, "", 15, UiKit.Ink, TextAnchor.MiddleCenter);
            pace.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-160f, 36f), new Vector2(160f, 60f));
            var b = UiKit.Box(canvas.transform, "What E does", new Color(0.05f, 0.06f, 0.12f, 0.6f), UiKit.Round);
            pressBox = b.rectTransform;
            press = UiKit.Label(b.transform, "", 18, UiKit.Ink, TextAnchor.MiddleCenter);
            press.supportRichText = true;
            press.rectTransform.Fill();
            pressBox.gameObject.SetActive(false);
            foreach (var x in GetComponentsInChildren<Graphic>(true)) x.raycastTarget = false;
            lessons = new SpaceLessons(g, canvas.transform);
            if (g.space.lesson > 0) lessons.Begin(g.space.lesson - 1);
        }

        // ---------- The golden line ----------


        /// The nearest planet you haven't walked on.
        PlanetPlan NextLand(bool any = false) => Nearest(p => any || !game.space.walked.Contains(p.Key));
        /// The nearest one with a challenge you haven't won.
        PlanetPlan NextDare() => Nearest(p => Dares.Of(p) != null && !game.space.dared.Contains(p.Key));
        PlanetPlan Nearest(System.Func<PlanetPlan, bool> fits)
        {
            PlanetPlan best = null;
            float least = float.MaxValue;
            foreach (var p in game.system.star.planets)
            {
                if (p.home || !fits(p)) continue;
                float far = (p.at - game.flight.at).magnitude;
                if (far < least) (least, best) = (far, p);
            }
            return best;
        }

        /// You have come near to a planet for the first time.
        public void Found(PlanetPlan p)
        {
            events.Add(p == game.Moon ? "This is your own moon." : $"<b>{p.name}</b>: {Sight(p)}", 10f);
        }
        /// Another star is there now.
        public void Changed() { tagged = null; tagShown = 0f; }
        /// You have come out at another star.
        public void Leapt()
        {
            var s = game.system.star;
            int n = s.planets.Count;
            events.Add(s.id == 0 ? "<b>Home</b>. Your own sun." : $"<b>{s.name}</b>, a {s.sort} with {(n == 1 ? "one world" : n + " worlds")}.", 9f);
            if (At == Goal.Leap) Next(Goal.Stars);
            if (At == Goal.Stars && game.space.stars.Count >= StarsWanted) Next(Goal.Free);
        }
        void Next(Goal to) { game.space.step = (int)to; cheer = 2.4f; }

        /// The ramp is down, and your creature walks out.
        public void Landed(Visit v)
        {
            bool first = !game.space.walked.Contains(v.plan.Key);
            if (first) game.space.walked.Add(v.plan.Key);
            string air = v.Helmeted ? v.plan.air < 0.05f ? "There is no air here." : "The air is too thin here." : "The air is good here.", pull = v.player.pull < 0.75f ? " Everything is light: jump!" : v.player.pull > 1.15f ? " Everything is heavy here." : "";
            events.Add($"<b>{v.plan.name}</b>. {air}{pull}", 9f);
            if (At == Goal.Moon) Next(Goal.Walk);
            if (At == Goal.Another && first && game.space.walked.Count > 1) Next(Goal.Dare);
        }
        /// Something new is in the book.
        public void Scanned() { if (At <= Goal.Scan && game.space.finds.Count >= FindsWanted) Next(Goal.Another); }
        /// A challenge is won.
        public void Dared() { if (At == Goal.Dare) Next(Goal.Leap); }
        /// The ship is in space again.
        void Left(PlanetPlan p) { if (At == Goal.Walk) Next(Goal.Scan); }

        float farSaid = -99f, homeSaid = -99f, now;
        /// Your creature walks against the end of the land.
        public void TooFar() { if (now - farSaid > 20f) { farSaid = now; events.Add("Your ship is far away now. Go back to it to see more.", 7f); } }
        public void HomeLater() { if (now - homeSaid > 12f) { homeSaid = now; events.Add("Your own world is waiting. Landing there comes in a later piece of this stage.", 7f); } }

        static string Sight(PlanetPlan p) => p.kind switch
        {
            PlanetKind.Ash => "black ground, and fire in its cracks.",
            PlanetKind.Moss => "all of it soft and green.",
            PlanetKind.Storm => "nothing but clouds and storms, and a ring of ice.",
            PlanetKind.Crystal => "its ground is made of crystals.",
            PlanetKind.Glow => "it is always evening there, and the woods shine.",
            PlanetKind.Bloom => "covered in flowers from one end to the other.",
            PlanetKind.Marsh => "mist, reeds and quiet water.",
            PlanetKind.Spring => "hot lakes in every color.",
            PlanetKind.Rust => "old iron plates, as far as one can see.",
            PlanetKind.Marble => "smooth, pale stone with colored veins.",
            _ => p.About + ".",
        };

        (string goal, string way) Say()
        {
            if (game.visit != null && game.visit.explore != null && game.visit.explore.dare is Dare d) return (d.Goal, d.Way);
            if (cheer > 0f) return ("Well done!", "");
            var to = game.Landable;
            var course = game.Course;
            var x = game.visit != null ? game.visit.explore : null;
            bool there = game.visit != null;
            return At switch
            {
                Goal.Moon => (game.Moon != null ? "Land on your own moon" : "Land on a planet", to != null && !to.home ? "Press <b>E</b>." : "Follow the small arrow. Hold <b>Shift</b> to race there."),
                Goal.Walk => ("Take a walk", "<b>W</b> to go, <b>Shift</b> to run, <b>Space</b> to jump."),
                Goal.Scan => ($"Scan the ground: {Mathf.Min(game.space.finds.Count, FindsWanted)} of {FindsWanted} finds", there ? "Press <b>F</b>. Walk on, and scan again." : to != null && !to.home ? "Press <b>E</b> to land." : "Land somewhere, then press <b>F</b>."),
                Goal.Dare => ("Win a challenge", there ? x != null && x.light != null && !game.space.dared.Contains(game.visit.plan.Key) ? "Walk into the tall light." : "There is none here. Fly to another world." : to != null && !to.home && Dares.Of(to) != null ? "Press <b>E</b>." : NextDare() != null ? "A tall light shows where one begins. Follow the arrow." : "Look for a tall light on another star's worlds."),
                Goal.Another => there ? ("Land on another planet", "Go back to your ship, and press <b>E</b> at the ramp.") : ("Land on another planet", to != null && !to.home && !game.space.walked.Contains(to.Key) ? "Press <b>E</b>." : "Follow the small arrow, or choose your own."),
                Goal.Leap => ("Leap to another star", course != null ? $"Hold <b>Shift</b> until you leap to {course.name}." : "Press <b>M</b> for the map, and choose a star."),
                Goal.Stars => ("See five suns", $"{game.space.stars.Count} of {StarsWanted}"),
                _ => ("Fly wherever you like", ""),
            };
        }

        void ShowGoal(float dt)
        {
            if (cheer > 0f) cheer = Mathf.Max(0f, cheer - dt);
            bool shows = !lessons.On;
            if (goalBox.gameObject.activeSelf != shows) goalBox.gameObject.SetActive(shows);
            if (!shows) return;
            var (g, w) = Say();
            if (goal.text == g && goalWay.text == w) return;
            (goal.text, goalWay.text) = (g, w);
            float half = Mathf.Max(goal.preferredWidth, goalWay.preferredWidth) * 0.5f + 20f;
            goalBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-half, w == "" ? -60f : -84f), new Vector2(half, -14f));
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            lessons.Step(dt);
            events.Step(dt, lessons.Showing ? lessons.LowestY - 8f : -14f);
            ShowGoal(dt);
            ShowArrow();
            ShowTag(dt);
            now += dt;
            var visit = game.visit;
            walk.Step(dt, OnScreen);
            // (A walk is a walk after a few steps.)
            if (At == Goal.Walk && visit != null && visit.part == Visit.Part.Walk && new Vector2(visit.player.transform.position.x, visit.player.transform.position.z).magnitude > 24f) Next(Goal.Scan);
            if (visit == null && was != null) Left(was);
            was = visit != null ? visit.plan : null;
            ShowPress();
            var f = game.flight;
            if (gas.parent.gameObject.activeSelf != (visit == null)) gas.parent.gameObject.SetActive(visit == null);
            if (visit != null)
            {
                if (pace.text != "") pace.text = "";
                float deep = visit.explore != null ? visit.explore.Dark : 0f;
                dark.color = new Color(0.02f, 0.02f, 0.05f, deep);
                if (dark.enabled != deep > 0f) dark.enabled = deep > 0f;
                return;
            }
            float cruise = ShipFlight.Cruise * f.quick;
            UiKit.SetMeter(gas, f.boosting > 0.02f ? Mathf.Lerp(f.throttle, 1f, f.boosting) : f.speed / cruise, 2f);
            gasFill.color = Color.Lerp(UiKit.FillColor, UiKit.Accent, f.boosting);
            notch.Place(new Vector2(f.throttle, 0f), new Vector2(f.throttle, 1f), new Vector2(-1.5f, -3f), new Vector2(1.5f, 3f));
            string p = f.atTheEnd ? "Nothing out here. Your ship turns back." : "";
            if (pace.text != p) pace.text = p;
            float k = game.view.Dark;
            dark.color = new Color(0.03f, 0.02f, 0.03f, k * k);
            if (dark.enabled != k > 0f) dark.enabled = k > 0f;
        }

        PlanetPlan was;
        void ShowPress()
        {
            var v = game.visit;
            var p = game.Landable;
            string s = v != null ? v.CanBoard ? "<b>E</b>  fly on" : "" : game.leap.On ? "" : game.leap.charge > 0f ? $"To {game.Course.name}..." : p != null && !p.home ? $"<b>E</b>  land on {(p == game.Moon ? "your moon" : p.name)}" : game.Course != null ? $"Hold <b>Shift</b>  leap to {game.Course.name}" : "";
            if (pressBox.gameObject.activeSelf != (s != "")) pressBox.gameObject.SetActive(s != "");
            if (s == "" || press.text == s) return;
            press.text = s;
            float half = press.preferredWidth * 0.5f + 18f;
            pressBox.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-half, 66f), new Vector2(half, 100f));
        }

        /// Where something is on the screen, from its middle; and whether it is in view.
        (Vector2 at, bool seen) OnScreen(Vector3 world, float edge)
        {
            var size = root.rect.size;
            var v = game.cam.WorldToViewportPoint(world);
            var at = new Vector2((v.x - 0.5f) * size.x, (v.y - 0.5f) * size.y);
            var most = size * 0.5f - Vector2.one * edge;
            bool seen = v.z > 0f && Mathf.Abs(at.x) < most.x && Mathf.Abs(at.y) < most.y;
            if (v.z < 0f) at = -at;
            return (at, seen);
        }

        /// How high something reaches on the screen, from its middle.
        float Tall(PlanetPlan p)
        {
            float far = Mathf.Max(1f, (p.at - game.flight.at - game.cam.transform.position).magnitude), sin = Mathf.Min(0.95f, p.radius / far);
            return Mathf.Tan(Mathf.Asin(sin)) / Mathf.Tan(game.cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * root.rect.height * 0.5f;
        }

        /// The small arrow: over the place in view, or on a wide ring round the middle, on that side.
        void ShowArrow()
        {
            var star = game.visit == null && !game.leap.On ? game.Course : null;
            var to = star != null ? null : Target;
            var foot = Foot;
            bool on = foot != null || (to != null || star != null) && !game.view.looking;
            if (arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            if (!on) return;
            var (at, seen) = OnScreen(foot != null ? foot.Value : star != null ? game.cam.transform.position + Leap.Way(game.system.star, star) * 1000f : to.at - game.flight.at, 60f);
            var size = root.rect.size;
            Vector2 way;
            if (seen)
            {
                way = Vector2.down;
                // (Over its name.)
                at += Vector2.up * ((to != null ? Tall(to) + 58f * (tagged == to ? tagShown : 0f) : 0f) + 26f + 4f * Mathf.Sin(Time.unscaledTime * 3f));
                // (Not on the words at the top.)
                at.y = Mathf.Min(at.y, size.y * 0.5f - 104f);
            }
            else
            {
                way = at.sqrMagnitude < 1f ? Vector2.up : at.normalized;
                at = new Vector2(way.x * size.x * 0.4f, way.y * size.y * 0.34f);
            }
            arrow.anchoredPosition = at;
            // (The picture points up.)
            arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg - 90f);
        }

        /// The name of the planet that lies ahead.
        void ShowTag(float dt)
        {
            PlanetPlan best = null;
            float least = 16f;
            var eye = game.cam.transform;
            if (game.visit == null && !game.leap.On) foreach (var p in game.system.star.planets)
            {
                var to = p.at - game.flight.at - eye.position;
                float off = Vector3.Angle(eye.forward, to) - Mathf.Asin(Mathf.Min(1f, p.radius / to.magnitude)) * Mathf.Rad2Deg * 0.75f;
                // (The one before the other.)
                if (off < least && (best == null || off < least - 3f || to.magnitude < (best.at - game.flight.at).magnitude)) (least, best) = (off, p);
            }
            // (Not when it fills the picture anyway.)
            if (best != null && (best.at - game.flight.at).magnitude < best.radius * 4.2f) best = null;
            if (best != null && best != tagged) { if (tagShown > 0f) best = null; else tagged = best; farIn = 0f; }
            tagShown = Mathf.MoveTowards(tagShown, best != null && best == tagged ? 1f : 0f, dt * 4f);
            low.alpha = tagShown;
            if (tagged == null || tagShown <= 0f) return;
            var (at, _) = OnScreen(tagged.at - game.flight.at, 0f);
            // (Over it: below it is your ship.)
            tag_.anchoredPosition = new Vector2(at.x, Mathf.Min(at.y + Tall(tagged) + 36f, root.rect.height * 0.5f - 154f));
            if (tagName.text != tagged.name) tagName.text = tagged.name;
            if ((farIn -= dt) > 0f) return;
            farIn = 0.2f;
            float far = Mathf.Max(0f, (tagged.at - game.flight.at).magnitude - tagged.radius) / 10f;
            // (A planet is far bigger than it is here: one meter stands for a hundred.)
            string s = (tagged.home || tagged == game.Moon ? "" : tagged.About + "  ·  ") + $"{far:#,0} km";
            if (tagFar.text != s) tagFar.text = s;
        }
    }
}

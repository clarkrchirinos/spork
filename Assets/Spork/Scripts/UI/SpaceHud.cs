using System.Collections.Generic;
using System.Linq;
using Spork.SpaceStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The screen of the space stage, as empty as it can be: the golden line at the top with a small arrow to its place, news at the left, the
    /// name of the planet you fly at, and how fast you go at the bottom.
    public class SpaceHud : MonoBehaviour
    {
        public enum Goal { Moon, Walk, Scan, Another, Dare, Leap, Meet, Wish, Ally, Wake, Town, Engine, Burn, Band, Towns, Heart, Free }
        /// So many finds, and so many towns, the golden line asks for.
        public const int FindsWanted = 3, TownsWanted = 3;

        public Canvas canvas;
        public EventList events;
        public SpaceLessons lessons;
        public WalkHud walk;
        public Text goal, goalWay, tagName, tagFar;
        /// What it is all about: how many worlds the Smother holds.
        public Text main;
        public Image goalBox;
        Image arrowColour;
        OtherShip ahead;
        public RectTransform arrow;
        /// What E does here, at the bottom.
        public Text press;
        RectTransform root, tag_, gas, notch, pressBox;
        Image gasFill, dark, shieldFill, hullFill, aim;
        RectTransform shield_, hull_;
        public CanvasGroup giant_, card_;
        public Text cardName, cardUnder;
        RectTransform giantBar, barTop, barFoot;
        /// Its name over the bar, and what the stage of the fight is called under it.
        public Text giantName, giantStage;
        float film;
        CanvasGroup hurt;
        CanvasGroup low;
        Text pace;
        SpaceStageGame game;
        float cheer, tagShown, farIn;
        PlanetPlan tagged;

        public Goal At => (Goal)Mathf.Clamp(game.space.step, 0, (int)Goal.Free);
        public PlanetPlan Tagged => tagShown > 0.01f ? tagged : null;
        /// Where the arrow points: the place of the golden line (null: nowhere).
        public PlanetPlan Target => lessons.On || cheer > 0f || game.visit != null ? null : game.raids.On && game.raids.Star == game.system.star ? game.raids.Town : At switch { Goal.Moon => game.Moon ?? NextLand(), Goal.Scan => game.Landable == null ? NextLand(true) : null, Goal.Another => NextLand(), Goal.Dare => NextDare(), Goal.Meet => Theirs(), Goal.Wake => ToWake(false), Goal.Town => ToWake(true), Goal.Towns => ToWake(true), Goal.Engine => game.HarborHere == null ? HarborWorld() : null, Goal.Burn => Held(), Goal.Heart => Held(), _ => null };
        /// The world of those who live here, as long as you haven't met them.
        PlanetPlan Theirs() => game.skies.here != null && !game.space.With(game.skies.here).met ? game.system.star.planets.Find(p => p.people >= 0) : null;
        /// The same on foot: the challenge, or where it sends you.
        public Vector3? Foot
        {
            get
            {
                var x = game.visit != null && game.visit.part == Visit.Part.Walk ? game.visit.explore : null;
                if (x == null || x.arms == null) return null;
                if (x.dare != null) return x.dare.Arrow;
                if (x.raid != null && x.raid.Near is Vector3 ship) return ship + Vector3.up * 5f;
                if (cheer > 0f) return null;
                if (x.smother != null) return x.smother.Next is SmotherGround.Part part ? part.head != null ? (Vector3?)null : part.at + Vector3.up * (part.high + 1.6f) : (Vector3?)null;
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
            main = UiKit.Label(goalBox.transform, "", 14, new Color(0.78f, 0.79f, 0.85f), TextAnchor.MiddleCenter);

            var a = UiKit.Box(canvas.transform, "Arrow", UiKit.Accent, Pictures.Pointer);
            a.type = Image.Type.Simple;
            arrow = a.rectTransform;
            arrowColour = a;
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
            // The shield and the hull: over the speed, only while it matters.
            var both = UiKit.Rect("Shield and hull", canvas.transform);
            both.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 104f), new Vector2(190f, 116f));
            hurt = both.gameObject.AddComponent<CanvasGroup>();
            RectTransform Bar(float from, float to, Color c, out Image fill)
            {
                var bar = UiKit.Meter(both, c, out fill);
                var around = (RectTransform)bar.parent;
                around.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.12f, 0.75f);
                around.Place(new Vector2(from, 0f), new Vector2(to, 1f), new Vector2(from > 0f ? 4f : 0f, 0f), new Vector2(from > 0f ? 0f : -4f, 0f));
                return bar;
            }
            shield_ = Bar(0f, 0.6f, new Color(0.4f, 0.8f, 1f), out shieldFill);
            hull_ = Bar(0.6f, 1f, UiKit.FillColor, out hullFill);
            // The giant of vines: how much of it is left, under what there is to do. Three parts, one for each round.
            var giant = UiKit.Rect("The giant of vines", canvas.transform);
            giant.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-300f, -66f), new Vector2(300f, -50f));
            giant_ = giant.gameObject.AddComponent<CanvasGroup>();
            giantBar = UiKit.Meter(giant, new Color(0.93f, 0.4f, 0.5f), out _);
            var hole = (RectTransform)giantBar.parent;
            hole.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.12f, 0.75f);
            hole.Fill();
            for (int i = 1; i < SmotherBoss.Rounds; i++) giantParts.Add(UiKit.Box(hole, "round", new Color(0.05f, 0.06f, 0.12f, 1f)).rectTransform);
            giantName = UiKit.Label(giant, "The Smother", 28, UiKit.Ink, TextAnchor.LowerCenter, FontStyle.Bold);
            giantName.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(0f, 2f), new Vector2(0f, 38f));
            giantName.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            giantStage = UiKit.Label(giant, "", 15, new Color(1f, 0.72f, 0.76f), TextAnchor.UpperCenter);
            giantStage.lineSpacing = 1.25f;
            giantStage.rectTransform.Place(Vector2.zero, Vector2.right, new Vector2(0f, -56f), new Vector2(0f, -6f));
            giantStage.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            giant_.alpha = 0f;
            // Its name, big, when it has shown itself.
            var card = UiKit.Rect("The name of a giant", canvas.transform);
            card.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-640f, 96f), new Vector2(640f, 260f));
            card_ = card.gameObject.AddComponent<CanvasGroup>();
            (card_.blocksRaycasts, card_.alpha) = (false, 0f);
            cardName = UiKit.Label(card, "", 96, new Color(1f, 0.95f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);
            cardName.rectTransform.Place(new Vector2(0f, 0f), Vector2.one, new Vector2(0f, 44f), Vector2.zero);
            cardUnder = UiKit.Label(card, "", 24, new Color(1f, 0.72f, 0.76f), TextAnchor.MiddleCenter);
            cardUnder.rectTransform.Place(Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0f, 40f));
            foreach (var one in new[] { cardName, cardUnder }) { one.horizontalOverflow = HorizontalWrapMode.Overflow; one.verticalOverflow = VerticalWrapMode.Overflow; var s = one.gameObject.AddComponent<Shadow>(); (s.effectColor, s.effectDistance) = (new Color(0f, 0f, 0f, 0.85f), new Vector2(3f, -3f)); }
            // (Black bars at the top and the foot, while something is only to be watched.)
            barTop = UiKit.Box(canvas.transform, "bar at the top", Color.black).rectTransform;
            barFoot = UiKit.Box(canvas.transform, "bar at the foot", Color.black).rectTransform;
            foreach (var one in new[] { barTop, barFoot }) { one.GetComponent<Image>().raycastTarget = false; one.SetAsFirstSibling(); }
            ShowFilm(0f);
            aim = UiKit.Box(canvas.transform, "where the ship points", new Color(0.6f, 0.9f, 1f, 0.85f), UiKit.Circle);
            aim.type = Image.Type.Simple;
            aim.rectTransform.anchorMin = aim.rectTransform.anchorMax = Vector2.one * 0.5f;
            aim.rectTransform.sizeDelta = Vector2.one * 9f;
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
        PlanetPlan NextDare() => Nearest(p => p.felt <= (int)Smother.Grown.Sprout && Dares.Of(p) != null && !game.space.dared.Contains(p.Key));
        PlanetPlan Nearest(System.Func<PlanetPlan, bool> fits)
        {
            PlanetPlan best = null;
            float least = float.MaxValue;
            foreach (var p in game.system.star.planets)
            {
                if (p.home || !game.MayLand(p) || !fits(p)) continue;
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
            if (At == Goal.Leap) Next(Goal.Meet);
        }
        void Next(Goal to)
        {
            game.space.step = (int)to;
            cheer = 2.4f;
            // (Whoever has done the next one already goes on.)
            if (to == Goal.Meet && game.space.bonds.Exists(b => b.met)) Next(Goal.Wish);
            else if (to == Goal.Wish && game.space.bonds.Exists(b => b.helped > 0)) Next(Goal.Ally);
            else if (to == Goal.Ally && game.smother.Allies > 0) Next(Goal.Wake);
            else if (to == Goal.Wake && game.space.woken.Count > 0) Next(Goal.Town);
            else if (to == Goal.Town && game.worlds.Towns.Any()) Next(Goal.Engine);
            else if (to == Goal.Engine && game.space.engine > 0) Next(Goal.Burn);
            else if (to == Goal.Burn && (game.space.smother.freed > 0 || game.smother.Beaten)) Next(Goal.Band);
            else if (to == Goal.Band && game.space.bands > 0) Next(Goal.Towns);
            else if (to == Goal.Towns && game.worlds.Towns.Count() >= TownsWanted) Next(Goal.Heart);
            else if (to == Goal.Heart && game.smother.Beaten) Next(Goal.Free);
        }
        /// Somebody has joined you against the Smother; a world is free of it; its heart is out.
        public void Allied() { if (At == Goal.Ally) Next(Goal.Wake); }
        public void Freed() { if (At == Goal.Burn) Next(Goal.Band); }
        public void Won() { Next(Goal.Free); }

        /// You have talked with a people; granted a wish; beaten a band.
        public void Met(People p) { if (At == Goal.Meet) Next(Goal.Wish); }
        public void Granted() { if (At == Goal.Wish) Next(Goal.Ally); }
        public void Banded() { if (At == Goal.Band) Next(Goal.Towns); }
        /// A world is awake; a town stands; the engine is a better one.
        public void Woke() { if (At == Goal.Wake) Next(Goal.Town); }
        public void Settled() { if (At == Goal.Town) Next(Goal.Engine); else if (At == Goal.Towns && game.worlds.Towns.Count() >= TownsWanted) Next(Goal.Heart); }
        public void Fitted() { if (At == Goal.Engine && game.space.engine > 0) Next(Goal.Burn); }

        // ---------- Waking planets, and towns ----------

        /// The best world here to wake (or to build on): one that is on its way, else the one that needs the fewest things.
        PlanetPlan ToWake(bool town)
        {
            PlanetPlan best = null;
            float least = float.MaxValue;
            foreach (var p in game.system.star.planets)
            {
                if (!Waking.Can(p) || p.houses > 0 || p.felt > 0) continue;
                var c = game.worlds.Of(p);
                int left = Waking.Missing(p, c);
                if (left == 0 && !town) continue;
                float v = left * 1000f + (p.at - game.flight.at).magnitude * 0.02f - (c != null ? 6000f : 0f);
                if (v < least) (least, best) = (v, p);
            }
            return best;
        }
        /// Where the nearest harbor is.
        Star HarborStar()
        {
            var here = game.system.star;
            var best = game.stars.all[0];
            foreach (var c in game.worlds.Towns) { var s = game.stars.all[c.key / 8]; if ((s.at - here.at).sqrMagnitude < (best.at - here.at).sqrMagnitude) best = s; }
            return best;
        }
        PlanetPlan HarborWorld() => game.system.star.planets.Find(p => p.houses > 0) ?? game.Home;

        static string Shells(float have, int price) => $"You need {Mathf.CeilToInt(price - have):#,0} more shells: win challenges, scan, trade, grant wishes.";
        (string, string) SayWake(bool town)
        {
            string goal = !town ? "Wake a planet" : At == Goal.Towns ? $"Build towns: {game.worlds.Towns.Count()} of {TownsWanted}" : "Build a town";
            var v = game.visit;
            var p = v != null ? v.plan : ToWake(town);
            float have = game.space.shells;
            if (p == null) return (goal, game.Course != null ? $"Hold <b>Shift</b> to leap to {game.Course.name}." : "None is left at this star. Press <b>M</b>, and choose another one.");
            if (v != null && (!Waking.Can(p) || p.houses > 0)) return (goal, p.houses > 0 ? "Here is one already. Fly to another world." : p.people >= 0 ? "Somebody lives here already. Fly to another world." : "Nothing can grow here. Fly to another world.");
            var c = game.worlds.Of(p);
            int left = Waking.Missing(p, c);
            if (!town || left > 0 && At != Goal.Towns) goal = $"Wake {p.name}: {4 - left} of 4";
            if (c != null && c.doing >= 0) return (goal, $"{Waking.Name((Waking.Step)c.doing)}: {c[(Waking.Step)c.doing] * 100f:0}%. It goes on wherever you are.");
            if (left > 0)
            {
                var s = Waking.Next(p, c).Value;
                int price = Waking.Prices[(int)s];
                if (have < price) return (goal, Shells(have, price));
                return (goal, v != null ? $"Press <b>T</b>. It needs {Waking.Name(s).ToLower()}." : game.Landable == p ? "Press <b>E</b> to land." : $"{(At == Goal.Towns ? p.name : "It")} needs {Waking.Name(s).ToLower()}. Follow the small arrow.");
            }
            if (have < Worlds.TownPrice) return (goal, Shells(have, Worlds.TownPrice));
            return (goal, v != null ? "Walk to a fine place, and press <b>T</b>." : game.Landable == p ? "Press <b>E</b> to land." : $"There is room on {p.name}. Follow the small arrow.");
        }
        (string, string) SayEngine()
        {
            const string goal = "Buy a better engine";
            int price = Harbor.Price(game.space, Fitting.Engine);
            if (game.space.shells < price) return (goal, Shells(game.space.shells, price) + (game.worlds.Towns.Any() ? " Your town earns some, too." : ""));
            if (game.HarborHere != null) return (goal, "Press <b>H</b> for the harbor.");
            var s = HarborStar();
            return (goal, s == game.system.star ? $"Fly to {HarborWorld().name}. There is a harbor." : $"The nearest harbor is at {(s.id == 0 ? "home" : s.name)}. {WayTo(s)}");
        }

        RectTransform gunBox;
        Text guns;
        CanvasGroup gunGroup;
        float gunTold;
        /// Another weapon of the ship is in use: shows for a moment which ones there are.
        public void TellGuns()
        {
            if (guns == null)
            {
                var b = UiKit.Box(canvas.transform, "Ship weapons", new Color(0.05f, 0.06f, 0.12f, 0.6f), UiKit.Round);
                b.raycastTarget = false;
                gunBox = b.rectTransform;
                gunGroup = b.gameObject.AddComponent<CanvasGroup>();
                guns = UiKit.Label(b.transform, "", 18, UiKit.Ink, TextAnchor.MiddleCenter);
                guns.supportRichText = true;
                guns.raycastTarget = false;
                guns.rectTransform.Fill();
            }
            gunTold = 4f;
            var all = new System.Collections.Generic.List<string>();
            for (int i = 0; i < Harbor.Guns.Length; i++)
                if (Harbor.Has(game.space, i)) { string n = Harbor.Name(Harbor.Guns[i]); all.Add($"<b>{i + 1}</b>  " + (game.skies.gun == i ? $"<color=#FFB52E><b>{n}</b></color>" : n)); }
            guns.text = string.Join("       ", all);
            float half = guns.preferredWidth * 0.5f + 22f;
            gunBox.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-half, 124f), new Vector2(half, 158f));
        }
        public string Guns => guns != null && gunGroup.alpha > 0.1f ? guns.text : "";
        void ShowGuns(float dt)
        {
            if (guns == null) return;
            gunTold = game.visit != null ? 0f : Mathf.Max(0f, gunTold - dt);
            gunGroup.alpha = Mathf.Clamp01(gunTold * 2f);
        }
        float notSaid = -99f;
        /// They don't want you to land there yet.
        public void NotYet(People p)
        {
            if (now - notSaid < 6f) return;
            notSaid = now;
            var s = game.space;
            events.Add(s.Foe(p) ? p.temper == Temper.Pirates ? $"{p.Big} live here. Beat their ships first." : $"{p.Big} are angry with you. Say sorry to one of their ships first." : !s.With(p).met ? $"{p.Big} live here. Talk to one of their ships first." : p.temper == Temper.Proud ? $"{p.Big} let only those land whom they respect. Win a duel, or grant them a wish." : $"{p.Big} don't know you well enough yet. A gift helps, or a wish.", 9f);
        }

        /// The nearest star with somebody to meet, or with pirates (from here, leap by leap).
        Star Somebody(bool pirates)
        {
            if (sought != null && soughtFrom == game.system.star && soughtBand == pirates && now - soughtAt < 5f) return sought;
            Star best = null;
            float least = float.MaxValue;
            var open = game.stars.Group(game.system.star.id, game.space.Reach);
            foreach (var s in game.stars.all)
            {
                var p = game.peoples.Of(s);
                if (p == null || s == game.system.star || !open.Contains(s.id)) continue;
                if (pirates ? p.temper != Temper.Pirates || !game.space.Foe(p) : p.temper == Temper.Pirates || p.temper == Temper.Proud || game.space.Foe(p)) continue;
                float far = (s.at - game.system.star.at).sqrMagnitude;
                if (far < least) (least, best) = (far, s);
            }
            (sought, soughtFrom, soughtBand, soughtAt) = (best, game.system.star, pirates, now);
            if (best != null) game.space.Hear(best.id);
            return best;
        }
        Star sought, soughtFrom;
        bool soughtBand;
        float soughtAt = -99f;

        /// How to get to that star, in words.
        string WayTo(Star to)
        {
            if (to == null || to == game.system.star) return "";
            if (game.Course != null) return $"Hold <b>Shift</b> to leap to {game.Course.name}.";
            if ((to.at - game.system.star.at).magnitude <= game.space.Reach) return $"Press <b>M</b>, and choose {to.name}.";
            var next = game.stars.NextOn(game.system.star, to, game.space.Reach);
            return next != null ? $"Press <b>M</b>. {next.name} lies on the way to {to.name}." : "It is too far for your engine.";
        }

        (string, string) SayMeet()
        {
            const string goal = "Meet another people";
            if (game.talk.On) return (goal, "Choose what you answer.");
            if (Theirs() != null) return (goal, game.Speaker != null ? "Press <b>E</b> to talk." : "They live here! One of their ships is on its way to you.");
            var s = Somebody(false);
            return (goal, s != null ? $"Somebody lives at {s.name}. {WayTo(s)}" : "Look for a star with a colored ring on the map.");
        }
        (string, string) SayWish()
        {
            var all = game.space.wishes;
            if (all.Count == 0) return ("Grant a wish", game.skies.here != null && !game.space.Foe(game.skies.here) ? "Talk to them, and ask what they wish for." : $"Ask a people what they wish for. {WayTo(Somebody(false))}");
            var (g, w, star) = Wishes.Say(game, all[0]);
            return (g, star >= 0 && star != game.system.star.id ? $"{w} {WayTo(game.stars.all[star])}" : star == game.system.star.id && Wishes.Done(game, all[0]) ? "They live here. Talk to them." : w);
        }
        // ---------- The Smother ----------

        /// The world here that it is best to free first (null: this star is free, or only the heart is here and can't be hurt yet).
        PlanetPlan Held()
        {
            var best = game.smother.At(game.system.star).Where(h => h.key != game.smother.Heart || !game.smother.Closed).OrderBy(h => h.Size).FirstOrDefault();
            return best != null ? game.worlds.Plan(best.key) : null;
        }
        /// So many worlds are under it.
        string Holds => game.smother.Count == 1 ? "The Smother holds one world" : $"The Smother holds {game.smother.Count} worlds";
        (string, string) SayAlly()
        {
            const string goal = "Find a friend against the Smother";
            if (game.talk.On) return (goal, game.space.Mood(game.talk.who) >= SpaceSave.Fine ? "Ask them to join you." : "They don't trust you enough yet. A gift helps, or a wish.");
            var here = game.skies.here;
            if (here != null && here.number != Smother.SmombieNumber && !game.space.Foe(here)) return (goal, game.visit != null || game.Speaker != null ? "Press <b>E</b> to talk." : "They live here. Fly to one of their ships.");
            var s = Somebody(false);
            return (goal, s != null ? $"Somebody who trusts you will help. {WayTo(s)}" : "Somebody who trusts you will help. Look for a colored ring on the map.");
        }
        (string, string) SayBurn()
        {
            bool last = At == Goal.Heart;
            var to = game.smother.Next();
            string goal = last ? "Wipe out the Smother" : "Free a world from the Smother";
            if (to == null)
            {
                if (game.space.engine >= Harbor.Best) return (goal, "No way leads there. Look at the map.");
                return (goal, "It is still too far for your engine. A harbor has a better one.");
            }
            if (last)
            {
                var m = game.smother;
                goal = to.key == m.Heart ? "Put out the heart of the Smother" : m.GuardOf(to.key) > 0 ? $"Beat {Smother.GuardName(m.GuardOf(to.key))}" : $"Wipe out the Smother: {m.Count} worlds left";
            }
            var star = game.stars.all[to.key / 8];
            var here = Held();
            if (game.visit != null) return (goal, "Go back to your ship. " + (star == game.system.star ? "" : $"It is at {star.name}."));
            if (here != null) return (goal, game.Landable == here ? "Press <b>E</b> to land." : $"It is on {here.name}. Follow the small arrow.");
            string feeds = last && to.key != game.smother.Heart && game.smother.Strands.Any(x => x.Has(to.key) && x.Has(game.smother.Heart)) ? $"{star.name} feeds its heart." : $"It is at {star.name}.";
            return (goal, $"{feeds} {WayTo(star)}");
        }

        (string, string) SayBand()
        {
            const string goal = "Beat a band of pirates";

            if (game.skies.here != null && game.skies.here.temper == Temper.Pirates && game.space.Foe(game.skies.here)) return (goal, "This is their star. Fly toward their world.");
            var s = Somebody(true);
            return (goal, s != null ? $"They live at {s.name}. {WayTo(s)}" : "Ask others where they are.");
        }

        /// A raid: which town, how long it is until then, how the town holds out, and how to get there.
        (string, string) SayRaid()
        {
            var r = game.raids;
            string goal = $"Defend your town on {r.Name}", how = r.There ? $"It holds out: {Mathf.CeilToInt((1f - r.Now.harm) * 100f)}%." : $"{(r.Who.temper == Temper.Pirates ? "The pirates" : r.Who.Big)} are there in {Clock(r.Now.left)}.";
            if (r.There && (r.OnFoot || game.visit == null && game.skies.raid != null)) return (goal, how + (r.OnFoot ? (game.visit.eyes ? " Shoot their ships down." : " <b>Scroll in</b> to look up, and shoot their ships down.") : " Hold the <b>left mouse button</b> to shoot."));
            if (game.visit != null) return (goal, how + (game.visit.plan.Key == r.Now.key ? "" : " Go back to your ship."));
            return (goal, how + " " + (r.Star == game.system.star ? "Follow the small arrow." : WayTo(r.Star)));
        }
        public static string Clock(float secs) { int s = Mathf.CeilToInt(secs); return $"{s / 60}:{s % 60:00}"; }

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
            if (game.visit != null && game.visit.explore != null && game.visit.explore.smother is SmotherGround felt && !felt.done && !(game.raids.On && game.raids.OnFoot)) return (felt.Goal, felt.Way);
            if (cheer > 0f) return ("Well done!", "");
            var to = game.Landable;
            var course = game.Course;
            var x = game.visit != null ? game.visit.explore : null;
            bool there = game.visit != null;
            if (game.raids.On && (there || !game.skies.fighting || game.skies.raid != null)) return SayRaid();
            if (!there && game.skies.fighting)
            {
                if (game.skies.against.number == Smother.SmombieNumber) return ("Fight off the smombies", "Hold the <b>left mouse button</b> to shoot.");
                bool duel = game.skies.ships.Exists(s => s.duel);
                return (duel ? "Win the duel" : game.skies.against.temper == Temper.Pirates ? "Beat the pirates" : "They are angry with you", duel || game.skies.against.temper == Temper.Pirates ? "Hold the <b>left mouse button</b> to shoot." : "Press <b>E</b> near them to say sorry, or fly away.");
            }
            // (What you have promised comes first.)
            if (At >= Goal.Wish && game.space.wishes.Count > 0) return SayWish();
            return At switch
            {
                Goal.Meet => SayMeet(),
                Goal.Wish => SayWish(),
                Goal.Band => SayBand(),
                Goal.Ally => SayAlly(),
                Goal.Burn => SayBurn(),
                Goal.Heart => SayBurn(),
                Goal.Moon => (game.Moon != null ? "Land on your own moon" : "Land on a planet", to != null && !to.home ? "Press <b>E</b>." : "Follow the small arrow. Hold <b>Shift</b> to race there."),
                Goal.Walk => ("Take a walk", "<b>W</b> to go, <b>Shift</b> to run, <b>Space</b> to jump."),
                Goal.Scan => ($"Scan the ground: {Mathf.Min(game.space.finds.Count, FindsWanted)} of {FindsWanted} finds", there ? "Press <b>F</b>. Walk on, and scan again." : to != null && !to.home ? "Press <b>E</b> to land." : "Land somewhere, then press <b>F</b>."),
                Goal.Dare => ("Win a challenge", there ? x != null && x.light != null && !game.space.dared.Contains(game.visit.plan.Key) ? "Walk into the tall light." : "There is none here. Fly to another world." : to != null && !to.home && Dares.Of(to) != null ? "Press <b>E</b>." : NextDare() != null ? "A tall light shows where one begins. Follow the arrow." : "Look for a tall light on another star's worlds."),
                Goal.Another => there ? ("Land on another planet", "Go back to your ship, and press <b>E</b> at the ramp.") : ("Land on another planet", to != null && !to.home && !game.space.walked.Contains(to.Key) ? "Press <b>E</b>." : "Follow the small arrow, or choose your own."),
                Goal.Leap => ("Leap to another star", course != null ? $"Hold <b>Shift</b> until you leap to {course.name}." : "Press <b>M</b> for the map, and choose a star."),
                Goal.Wake => SayWake(false),
                Goal.Town => SayWake(true),
                Goal.Towns => SayWake(true),
                Goal.Engine => SayEngine(),
                _ => ("Fly wherever you like", ""),
            };
        }

        void ShowFilm(float k)
        {
            film = k;
            barTop.gameObject.SetActive(k > 0f);
            barFoot.gameObject.SetActive(k > 0f);
            barTop.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -76f * k), Vector2.zero);
            barFoot.Place(Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 76f * k));
        }

        /// Where one stage of it ends and the next begins on its bar, and for how many stages they stand there.
        readonly List<RectTransform> giantParts = new List<RectTransform>();
        int partsFor;
        float cardAge;
        void ShowGiant(float dt)
        {
            var b = game.visit != null && game.visit.explore != null && game.visit.explore.smother is SmotherGround felt ? felt.boss : null;
            bool on = b != null && b.Shown && !lessons.On;
            float bars = Mathf.MoveTowards(film, b != null && b.Scene ? 1f : 0f, dt * 2f);
            if (bars != film) { ShowFilm(bars); events.Seen = 1f - bars; }
            giant_.alpha = Mathf.MoveTowards(giant_.alpha, on ? 1f : 0f, dt * 1.6f);
            bool named = b != null && b.Card && !lessons.On;
            if (named && card_.alpha <= 0f) (cardName.text, cardUnder.text, cardAge) = (b.Title.ToUpperInvariant(), b.Under, 0f);
            cardAge += dt;
            card_.alpha = Mathf.MoveTowards(card_.alpha, named ? 1f : 0f, dt * (named ? 7f : 3f));
            // (It hits like a stamp, and then it comes slowly nearer.)
            card_.transform.localScale = Vector3.one * (1f + 0.45f * Mathf.Exp(-14f * cardAge) + 0.012f * cardAge);
            if (!on) return;
            // (The first time it fills up.)
            int stages = b.StageNames.Count;
            if (giantName.text != b.Title || partsFor != stages)
            {
                (giantName.text, partsFor) = (b.Title, stages);
                for (int i = 1; i <= giantParts.Count; i++)
                {
                    giantParts[i - 1].gameObject.SetActive(i < stages);
                    giantParts[i - 1].Place(new Vector2(i / (float)stages, 0f), new Vector2(i / (float)stages, 1f), new Vector2(-1.5f, 0f), new Vector2(1.5f, 0f));
                }
            }
            UiKit.SetMeter(giantBar, b.Scene ? Mathf.Min(b.Health, Mathf.SmoothStep(0f, 1f, (b.clock - b.NameAt) / 1.3f)) : b.Health, 2f);
            string stage = $"{b.round + 1} of {stages}: {b.StageNames[b.round]}\n<size=17><color=#F4F0F2>{b.Way()}</color></size>";
            if (giantStage.text != stage) giantStage.text = stage;
        }

        void ShowGoal(float dt)
        {
            if (cheer > 0f) cheer = Mathf.Max(0f, cheer - dt);
            bool shows = !lessons.On && !(game.visit != null && game.visit.explore != null && game.visit.explore.Watching);
            // (In the last fight its bar is there instead, with what to do under it.)
            bool free = shows && giant_.alpha <= 0f;
            if (goalBox.gameObject.activeSelf != free) goalBox.gameObject.SetActive(free);
            if (!shows) return;
            var (g, w) = Say();
            // (Only in space, once you know of it, and never twice.)
            string m = game.visit == null && !game.leap.On && !game.skies.fighting && !game.raids.On && At >= Goal.Meet && !game.smother.Beaten && w != "" ? Holds : "";
            if (goal.text == g && goalWay.text == w && main.text == m) return;
            (goal.text, goalWay.text, main.text) = (g, w, m);
            float half = Mathf.Max(goal.preferredWidth, goalWay.preferredWidth) * 0.5f + 20f;
            goalBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-half, w == "" ? -60f : m == "" ? -84f : -104f), new Vector2(half, -14f));
            main.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(0f, -84f), new Vector2(0f, -64f));
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            lessons.Step(dt);
            events.Step(dt, lessons.Showing ? lessons.LowestY - 8f : -14f);
            ShowGoal(dt);
            ShowGiant(dt);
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
            ShowGuns(dt);
            var f = game.flight;
            ShowHurt(dt);
            bool flies = visit == null && !game.talk.On;
            if (gas.parent.gameObject.activeSelf != flies) gas.parent.gameObject.SetActive(flies);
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
            float k = Mathf.Max(game.view.Dark, game.skies.Dark);
            dark.color = new Color(0.03f, 0.02f, 0.03f, k * k);
            if (dark.enabled != k > 0f) dark.enabled = k > 0f;
        }

        /// The shield and the hull, and the dot where your shots go.
        void ShowHurt(float dt)
        {
            bool flies = game.visit == null && !game.leap.On && game.skies.tow <= 0f, fights = flies && (game.skies.fighting || game.skies.held);
            hurt.alpha = Mathf.MoveTowards(hurt.alpha, flies && (fights || game.shield < 0.995f || game.hull < 0.995f) ? 1f : 0f, dt * 3f);
            UiKit.SetMeter(shield_, game.shield, 2f);
            UiKit.SetMeter(hull_, game.hull, 2f);
            hullFill.color = Color.Lerp(new Color(1f, 0.36f, 0.28f), UiKit.FillColor, Mathf.InverseLerp(0.25f, 0.7f, game.hull));
            var (at, seen) = OnScreen(game.flight.Forward * 900f, 10f);
            bool on = fights && seen && !game.talk.On;
            if (aim.gameObject.activeSelf != on) aim.gameObject.SetActive(on);
            if (!on) return;
            aim.rectTransform.anchoredPosition = at;
            aim.color = game.skies.target != null ? UiKit.Accent : new Color(0.6f, 0.9f, 1f, 0.85f);
        }
        public bool HurtShows => hurt.alpha > 0.5f;

        PlanetPlan was;
        void ShowPress()
        {
            var v = game.visit;
            var p = game.Landable;
            string s = game.talk.On || game.skies.tow > 0f ? "" : v != null ? v.Someone != null ? v.explore.town.Yours ? game.raids.OnFoot ? "" : "<b>E</b>  harbor" : "<b>E</b>  talk" : v.CanBoard ? "<b>E</b>  fly on" : game.HarborHere != null ? "<b>H</b>  harbor     <b>T</b>  town" : "" : game.leap.On ? "" : game.leap.charge <= 0f && game.Speaker is OtherShip o ? $"<b>E</b>  talk to {o.who.Those}" : game.leap.charge > 0f ? $"To {game.Course.name}..." : p != null && p.home && game.HarborHere != null ? "<b>H</b>  harbor" : p != null && !p.home ? $"<b>E</b>  land on {(p == game.Moon ? "your moon" : p.name)}" + (p.houses > 0 ? "       <b>H</b>  harbor" : "") : game.Course != null ? $"Hold <b>Shift</b>  leap to {game.Course.name}" : "";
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
            // (In a fight it shows where the nearest of them is.)
            var foe = game.visit == null && !game.leap.On && game.skies.fighting ? game.skies.Next(s => s.foe) : null;
            // (Not over its name.)
            if (foe != null && ahead == foe && tagShown > 0.3f) { if (arrow.gameObject.activeSelf) arrow.gameObject.SetActive(false); return; }
            bool on = !game.talk.On && (foot != null || (to != null || star != null || foe != null) && !game.view.looking);
            if (arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            if (!on) return;
            arrowColour.color = foe != null ? new Color(1f, 0.4f, 0.3f) : UiKit.Accent;
            if (foe != null) to = null;
            var (at, seen) = OnScreen(foe != null ? foe.at - game.flight.at + game.cam.transform.up * foe.size * 1.5f : foot != null ? foot.Value : star != null ? game.cam.transform.position + Leap.Way(game.system.star, star) * 1000f : to.at - game.flight.at, 60f);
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
            // The nearest ship you look at, instead of the world behind it.
            OtherShip ship = null;
            float close = 1100f;
            if (game.visit == null && !game.leap.On && !game.talk.On) foreach (var s_ in game.skies.ships)
            {
                var to = s_.at - game.flight.at - eye.position;
                if (s_.There && to.magnitude < close && Vector3.Angle(eye.forward, to) < 13f) (close, ship) = (to.magnitude, s_);
            }
            if (ship != null) { ahead = ship; best = null; }
            else if (ahead != null && (tagShown <= 0f || !ahead.There)) { ahead = null; tagShown = 0f; }
            if (ahead != null)
            {
                bool there = ship == ahead;
                tagShown = Mathf.MoveTowards(tagShown, there ? 1f : 0f, dt * 4f);
                low.alpha = tagShown;
                tagged = null;
                var (spot, _) = OnScreen(ahead.at - game.flight.at + eye.up * ahead.size * 1.3f, 0f);
                tag_.anchoredPosition = new Vector2(spot.x, Mathf.Min(spot.y + 42f, root.rect.height * 0.5f - 154f));
                string name = ahead.who.yours ? ahead.who.name : ahead.who.Big, what = ahead.who.number == Smother.SmombieNumber ? "steered by the Smother" : ahead.helper ? "here to help you" : ahead.duel ? "in a duel with you" : ahead.foe ? ahead.who.temper == Temper.Pirates ? "pirates" : "angry with you" : !game.space.With(ahead.who).met ? "strangers" : game.space.Mood(ahead.who) >= SpaceSave.Friend ? "your friends" : People.Word(ahead.who.temper == Temper.Pirates ? Temper.Careful : ahead.who.temper);
                if (tagName.text != name) tagName.text = name;
                if (tagFar.text != what) tagFar.text = what;
                return;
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
            string s = (tagged.home || tagged == game.Moon ? "" : (tagged.core ? "the heart of the Smother" : tagged.guard > 0 ? "nest of " + Smother.GuardName(tagged.guard) : tagged.felt == 1 ? "a sprout of the Smother" : tagged.felt > 0 ? "covered by the Smother" : tagged.About) + "  ·  ") + $"{far:#,0} km";
            if (tagFar.text != s) tagFar.text = s;
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.SpaceStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Checks and pictures of those who live among the stars: who they are, talking and trading, their towns, and fights in space.
    public static partial class SporkBuilder
    {
        /// The game stands at the star of the nearest people like that (null: there is none).
        static People AtTheirs(SpaceStageGame g, System.Func<People, bool> like)
        {
            g.hud.lessons.End();
            var p = g.peoples.all.Where(like).OrderBy(q => (g.peoples.Nearest(q, g.stars.all[0]).at - g.stars.all[0].at).magnitude).FirstOrDefault();
            if (p == null) return null;
            g.ArriveAt(g.peoples.Nearest(p, g.stars.all[0]).id);
            return p;
        }
        static void Wait(SpaceStageGame g, float secs, System.Func<bool> until = null, System.Action<ShipFlight> hands = null)
        {
            for (float t = 0f; t < secs && !(until != null && until()); t += 0.025f) { g.flight.LetGo(); hands?.Invoke(g.flight); g.Step(0.025f); }
        }
        /// Turns the ship to the nearest foe, by the same keys as a player, and shoots.
        static void Chase(SpaceStageGame g, float skill = 1f)
        {
            var s = g.skies.Next(o => o.foe);
            g.skies.held = false;
            if (s == null) return;
            var f = g.flight;
            var to = Quaternion.Inverse(f.turn) * (s.at + s.Velocity * 0.4f - f.at);
            float far = to.magnitude;
            to.Normalize();
            f.steer = to.z < 0f ? new Vector2(Mathf.Sign(to.x), 0f) : Vector2.ClampMagnitude(new Vector2(to.x, to.y) * 3.2f * skill, 1f);
            f.gas = far > 500f ? 1f : far < 200f ? -1f : 0f;
            f.boost = far > 900f && to.z > 0.9f;
            g.skies.held = to.z > 0.95f && far < 850f;
        }
        static void Answer(SpaceStageGame g, string with)
        {
            int i = g.talk.choices.FindIndex(c => c.label.Contains(with));
            if (i < 0) throw new System.Exception("no answer \"" + with + "\" in: " + string.Join(" | ", g.talk.choices.Select(c => c.label)));
            if (!g.talk.choices[i].can) throw new System.Exception("one can't answer \"" + g.talk.choices[i].label + "\"");
            g.panel.answers[i].onClick.Invoke();
            g.Step(0.02f);
        }

        // ---------- Who there is ----------

        [MenuItem("Spork/Check Peoples")]
        public static void CheckPeoples()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] peoples: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                // The 24 as they were thought up.
                var all = PeopleDesigns.All;
                Say(all.Count == PeopleDesigns.Many && all.Select(p => p.name).Distinct().Count() == all.Count, "24 peoples, each with its own name");
                var bad = new List<string>();
                var bodies = new HashSet<string>();
                var ships = new HashSet<string>();
                foreach (var p in all)
                {
                    var b = new GameObject("p").AddComponent<CreatureBody>();
                    b.Build(p.body);
                    if (b.MouthVisual == null || b.eyes.Count == 0 || b.Height < 0.2f || b.Height > 6f) bad.Add(p.name + " (body)");
                    Object.DestroyImmediate(b.gameObject);
                    bodies.Add(string.Join(",", p.body.parts.Select(x => x.id)) + p.body.legs.Count + string.Join(",", p.body.sections.Select(s => $"{s.width:0.00}{s.height:0.00}")));
                    var d = new Design { kind = 3, name = p.name, main = Color.white, body = p.hull };
                    foreach (var part in p.parts) d.Put(part);
                    if (d.Missing() != null) bad.Add(p.name + " (ship: " + d.Missing() + ")");
                    ships.Add(p.hull + string.Join(",", p.parts));
                    if (string.IsNullOrEmpty(p.about) || string.IsNullOrEmpty(p.hello)) bad.Add(p.name + " (words)");
                }
                Say(bad.Count == 0, "each has a whole body, a ship that flies, and words" + (bad.Count > 0 ? ": " + string.Join(", ", bad) : ""));
                Say(bodies.Count == all.Count && ships.Count == all.Count, $"{bodies.Count} different bodies, {ships.Count} different ships");
                Say(all.Select(p => p.greet).Distinct().Count() == 8 && all.Select(p => p.style).Distinct().Count() == CivStyles.Count, "eight ways to say hello, twelve ways to build");

                // A hundred games.
                int none = 0, unkind = 0, noBand = 0, few = 0, storms = 0, same = 0, unmade = 0, twice = 0, least = 99, most = 0, moods = 0;
                float farthest = 0f;
                for (int n = 1; n <= 100; n++)
                {
                    var s = new Stars(n * 131);
                    var ps = new Peoples(s, null);
                    var near = s.Group(0, Stars.Engines[0]);
                    var here = ps.all.Where(p => ps.StarsOf(p).Any(x => near.Contains(x.id))).ToList();
                    (least, most) = (Mathf.Min(least, here.Count), Mathf.Max(most, here.Count));
                    if (here.Count < 5) few++;
                    var first = s.all.Where(x => x.people >= 0 && near.Contains(x.id)).OrderBy(x => (x.at - s.all[0].at).magnitude).FirstOrDefault();
                    if (first == null) { none++; continue; }
                    farthest = Mathf.Max(farthest, (first.at - s.all[0].at).magnitude);
                    if (ps.Of(first).temper != Temper.Friendly) unkind++;
                    if (!here.Exists(p => p.temper == Temper.Pirates)) noBand++;
                    if (ps.all.Exists(p => !ps.StarsOf(p).Any())) none++;
                    if (ps.all.Where(p => !p.yours).Select(p => p.name).Distinct().Count() != Peoples.Many) twice++;
                    foreach (var x in s.all.Where(x => x.people >= 0))
                    {
                        if (s.Within(x, 14f).Any(o => o.people == x.people)) same++;
                        if (n <= 12) { var w = s.WorldOf(x); if (w == null || w.kind == PlanetKind.Storm || w.people != x.people) storms++; }
                    }
                    for (int k = 0; k < Trade.Goods; k++) if (!ps.all.Exists(p => (int)p.makes == k && p.temper != Temper.Pirates)) unmade++;
                    int C(Temper t) => ps.all.Count(p => p.temper == t);
                    if (C(Temper.Friendly) < 8 || C(Temper.Careful) < 5 || C(Temper.Proud) < 4 || C(Temper.Pirates) != 2) moods++;
                }
                Say(none == 0 && few == 0, $"in every game all 24 have a star, and {least} to {most} of them can be reached with the first engine");
                Say(unkind == 0 && farthest < 45f, $"the nearest is always friendly, {farthest:0} light years off at most");
                Say(noBand == 0 && moods == 0, "friendly, careful and proud ones, and two bands of pirates, one of them not far off");
                Say(same <= 20, $"the same people at two neighboring stars: {same} times in all these games");
                Say(storms == 0, "each has a world with ground to live on");
                Say(unmade == 0 && twice == 0, "each good is made by somebody who isn't a pirate, and nobody is there twice");

                // The creatures of earlier games.
                var stars = new Stars(77);
                var mine = Enumerable.Range(0, 3).Select(i => { var c = Pilot(i == 0 ? "arms" : "plain").Clone(); c.name = "Mine" + i; return c; }).ToList();
                var with = new Peoples(stars, mine);
                Say(mine.All(c => with.all.Exists(p => p.yours && p.name == c.name && p.temper != Temper.Pirates && p.ship.Missing() == null)), "your own creatures live among them: " + string.Join(", ", with.all.Where(p => p.yours).Select(p => $"{p.Big} ({People.Word(p.temper)})")));
                string All(Peoples p) => string.Join(";", p.all.Select(x => x.name + x.temper + x.colour + x.makes + x.ship.body));
                Say(All(with) == All(new Peoples(new Stars(77), mine)) && All(with) != All(new Peoples(new Stars(78), mine)), "the same in the same game, others in another");

                // Their towns: on every kind and shape of world one gets there and through.
                int no = 0, inIt = 0, lost = 0, steep = 0, tried = 0;
                var why = new List<string>();
                foreach (int kind in Enumerable.Range(0, PlanetPlan.Kinds).Where(k => k != (int)PlanetKind.Storm))
                    for (int form = kind % 2; form < PlanetPlan.Forms; form += 2)
                    {
                        var p = Try(kind, form, 700 + kind * 13 + form);
                        p.people = 3;
                        var l = new Landforms(p);
                        l.Work(x => new Growths(x).Stand());
                        tried++;
                        Vector3 At(Vector2 v) => new Vector3(v.x, l.Height(v.x, v.y), v.y);
                        var gate = l.town + (-l.town).normalized * 22f;
                        bool there = l.reached[Landforms.CellOf(gate.x, gate.y)] && !l.easy[Landforms.CellOf(gate.x, gate.y)];
                        if (!there) { no++; why.Add($"{p.kind} {p.form}"); }
                        var spots = Village.Lay(p, l.town);
                        // Round the hall, too: from the gate in steps of half a meter, with room for whoever walks. (The squares of the ways are too big to tell.)
                        const int Fine = 112;
                        bool Free(Vector2 q) => !l.rocks.Exists(r => (r.at - q).magnitude < r.radius + 0.7f);
                        Vector2 Of(int c) => l.town + new Vector2(c % Fine - Fine / 2, c / Fine - Fine / 2) * 0.5f;
                        int To(Vector2 q) => Mathf.RoundToInt((q.y - l.town.y) * 2f + Fine / 2) * Fine + Mathf.RoundToInt((q.x - l.town.x) * 2f + Fine / 2);
                        var been = new bool[Fine * Fine];
                        var todo = new Stack<int>(new[] { To(gate) });
                        been[To(gate)] = true;
                        while (todo.Count > 0)
                        {
                            int c = todo.Pop();
                            foreach (int d in new[] { 1, -1, Fine, -Fine })
                            {
                                int to = c + d;
                                if (to < 0 || to >= been.Length || Mathf.Abs(to % Fine - c % Fine) > 1 || been[to] || !Free(Of(to))) continue;
                                been[to] = true;
                                todo.Push(to);
                            }
                        }
                        for (int i = 0; i < 24; i++)
                        {
                            float a = i * 0.2618f;
                            var q = l.town + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 14.4f;
                            if (Mathf.Abs(At(q).y - At(l.town).y) > 0.6f) steep++;
                            if (spots.Exists(s => (s.at + l.town - q).magnitude < s.room + 1.2f) || been[To(q)]) continue;
                            lost++;
                            why.Add($"{p.kind} {p.form} at {i * 15} degrees");
                        }
                        inIt += l.rocks.Skip(spots.Count).Count(r => (r.at - l.town).magnitude < 27f);
                        if (Mathf.Abs(At(gate).y - At(l.town).y) > 0.6f || l.Depth(l.town.x, l.town.y) > -0.4f) steep++;
                    }
                Say(no == 0 && lost == 0, $"{tried} towns on all kinds of worlds: one can walk there and all round the hall ({no} not, {lost} spots shut) {string.Join(", ", why)}");
                Say(inIt == 0 && steep == 0, $"they lie on dry, even ground ({steep} not), with no rock or tree in them ({inIt})");
                var plan = Try(4, 3, 9);
                plan.people = 1;
                var lay = Village.Lay(plan, new Vector2(20f, -65f));
                int over = 0;
                for (int i = 0; i < lay.Count; i++) for (int j = i + 1; j < lay.Count; j++) if ((lay[i].at - lay[j].at).magnitude < lay[i].room + lay[j].room + 0.5f) over++;
                Say(over == 0, $"{lay.Count(s => s.sort == Village.Sort.House)} houses and a hall, none in another");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] peoples check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Talking ----------

        [MenuItem("Spork/Check Talk")]
        public static void CheckTalk()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] talk: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenSpaceStage();
                var s = g.space;
                s.shells = 5000;
                s.step = (int)SpaceHud.Goal.Meet;
                var p = AtTheirs(g, x => x.temper == Temper.Friendly);
                Say(g.hud.Target != null && g.hud.Target.people == p.number, $"at the star of {p.Those} the arrow shows their world. {g.hud.goal.text}: {g.hud.goalWay.text}");
                Wait(g, 60f, () => g.Speaker != null && g.skies.ships.Exists(o => o.doing == OtherShip.Do.Stay));
                Say(g.Speaker != null, "a ship of theirs comes to meet you: " + g.hud.events.Last);
                Wait(g, 0.1f);
                Say(g.hud.press.text.Contains("talk to"), "and the screen says: " + g.hud.press.text);
                g.talk.Open(p, false);
                g.Step(0.02f);
                Say(g.panel.IsOpen && g.panel.Alive && g.talk.words == p.plan.hello, $"they say: \"{g.talk.words}\" ({g.talk.small})");
                var at = g.flight.at;
                for (int i = 0; i < 40; i++) g.Step(0.025f);
                Say((g.flight.at - at).magnitude < 80f, $"meanwhile the ships drift on slowly ({(g.flight.at - at).magnitude:0} m in a second)");
                Answer(g, "Greet them");
                Say(s.With(p).met && g.hud.At == SpaceHud.Goal.Wish, $"you greet them: \"{g.talk.words}\", and the golden line goes on: {g.hud.goal.text}");

                // Every page there is: nothing too long for its place.
                int tooLong = 0, pages = 0;
                string worst = "";
                void Fits()
                {
                    pages++;
                    g.panel.Step(0f);
                    Canvas.ForceUpdateCanvases();
                    void Look(UnityEngine.UI.Text t, float lines) { if (!t.gameObject.activeInHierarchy || t.text == "") return; bool long_ = lines == 1f ? t.preferredWidth > t.rectTransform.rect.width + 1f : t.preferredHeight > t.rectTransform.rect.height + 2f; if (long_) { tooLong++; worst = t.text; } }
                    Look(g.panel.words, 2f);
                    Look(g.panel.small, 1f);
                    foreach (var b in g.panel.answers) Look(b.GetComponentInChildren<UnityEngine.UI.Text>(), 1f);
                }
                Fits();
                // (Whoever likes you is asked for help against the Smother first; then there is room for gifts.)
                Answer(g, "Join us");
                Say(s.With(p).sworn, $"they join you against the Smother: \"{g.talk.words}\"");
                Fits();
                float mood = s.Mood(p), shells = s.shells;
                Answer(g, "gift");
                Say(s.Mood(p) > mood && s.shells == shells - 100, $"a gift of 100 shells: \"{g.talk.words}\" ({mood:0} to {s.Mood(p):0})");
                Fits();
                Answer(g, "What do you know");
                var told = new HashSet<string>();
                for (int i = 0; i < 5; i++) { told.Add(g.talk.words); Fits(); Answer(g, "Tell me more"); }
                Say(told.Count >= 3 && s.heard.Count >= 2, "what they know: " + string.Join(" | ", told));
                g.talk.Leave();
                g.Step(0.02f);

                // Buying and selling: nothing out of nothing.
                Answer(g, "trade");
                Fits();
                int buys = Trade.Buys(p, s);
                shells = s.shells;
                Answer(g, "five");
                Say(Trade.Has(s, p.makes) == 5 && s.shells == shells - buys * 5, $"five {Trade.Name(p.makes)} for {buys * 5} shells; {g.talk.small}");
                for (int i = 0; i < 3; i++) Answer(g, "five");
                Say(Trade.Load(s) == Trade.Room && !g.talk.choices[0].can && Trade.Buy(p, s, 5) == 0, "then the hold is full");
                Fits();
                Answer(g, "Sell the rest");
                Say(s.shells < shells && Trade.Load(s) == 0, "sold right back it brings less than it cost");
                int cheap = 0, dear = 0;
                foreach (var q in g.peoples.all) foreach (var o in g.peoples.all) { float buy = Trade.Buys(q, s), pay = Trade.Pays(o, q.makes, s); if (o.wants == q.makes && pay < buy * 1.3f) cheap++; if (o == q && pay >= buy) dear++; }
                Say(cheap == 0 && dear == 0, "whoever wants something always pays at least a third more than it costs");
                g.talk.Leave();
                g.Step(0.02f);

                // A wish of each kind, asked for and granted.
                var kinds = new Dictionary<Wish.Kind, int>();
                int unfit = 0;
                foreach (var q in g.peoples.all)
                    for (int n = 0; n < 8; n++) { s.With(q).helped = n; var w = Wishes.Next(g, q); kinds[w.kind] = kinds.TryGetValue(w.kind, out int c) ? c + 1 : 1; if (!w.Whole || Wishes.Ask(g, w) == "" || w.kind != Wish.Kind.Bring && (!g.stars.Group(g.system.star.id, s.Reach).Contains(w.star)) || n == 0 && w.kind == Wish.Kind.Band) unfit++; s.With(q).helped = 0; }
                Say(kinds.Count == 4 && unfit == 0, "wishes: " + string.Join(", ", kinds.Select(k => $"{k.Value} {k.Key}")) + ", all of them can be granted with your engine");
                g.talk.Leave();
                g.Step(0.02f);
                Say(!g.talk.On && !g.panel.IsOpen, "goodbye, and the screen is empty again");
                var home = g.system.star;
                foreach (Wish.Kind kind in System.Enum.GetValues(typeof(Wish.Kind)))
                {
                    if (g.system.star != home) g.ArriveAt(home.id);
                    int n = 0;
                    while (n < 40) { s.With(p).helped = n; if (Wishes.Next(g, p).kind == kind) break; n++; }
                    if (n == 40) { Say(false, "no wish: " + kind); continue; }
                    s.With(p).mood = 20f;
                    s.wishes.Clear();
                    s.course = 0;
                    g.talk.Open(p, false);
                    Answer(g, "wish for");
                    Fits();
                    string asked = g.talk.words;
                    Answer(g, "I will do it");
                    var w = s.wishes[0];
                    var (goal, way, star) = Wishes.Say(g, w);
                    Say(s.wishes.Count == 1 && star >= 0 && (star == g.system.star.id || g.Course != null), $"{kind}: \"{asked}\" {goal}. {way} {g.talk.words}");
                    Answer(g, "What was it");
                    Fits();
                    g.talk.Leave();
                    g.talk.Leave();
                    g.Step(0.02f);
                    shells = s.shells;
                    mood = s.Mood(p);
                    switch (kind)
                    {
                        case Wish.Kind.Bring: s.hold[w.good] = w.many; break;
                        case Wish.Kind.Look:
                        {
                            g.ArriveAt(w.star);
                            var world = g.system.star.planets[w.planet];
                            PutShip(g, world.at + Vector3.up * (world.radius * 1.4f + 30f), world.at + Vector3.up * world.radius * 1.4f + Vector3.forward * 1000f, Vector3.up);
                            Wait(g, 0.2f);
                            break;
                        }
                        case Wish.Kind.Letter:
                        {
                            g.ArriveAt(w.star);
                            var to = g.peoples.all[w.to];
                            s.With(to).met = true;
                            g.talk.Open(to, false);
                            Answer(g, "letter");
                            Fits();
                            Say(s.wishes.Count == 0 && s.shells > shells && s.Mood(p) > mood && s.Mood(to) > 0f, $"handed over: \"{g.talk.words}\" {g.hud.events.Last}");
                            g.talk.Close();
                            g.Step(0.02f);
                            continue;
                        }
                        default:
                            g.ArriveAt(w.star);
                            Wait(g, 8f, () => g.skies.fighting);
                            Say(g.skies.fighting, "they wait where they were said to: " + g.hud.events.Last);
                            for (int i = 0; i < 40 && !w.done; i++) { foreach (var o in g.skies.ships.ToList()) if (o.foe) o.Hurt(99f); Wait(g, 3f); }
                            break;
                    }
                    if (kind != Wish.Kind.Bring) Say(w.done, "done: " + g.hud.goal.text + ", " + g.hud.goalWay.text);
                    g.ArriveAt(home.id);
                    shells = s.shells;
                    g.talk.Open(p, false);
                    Answer(g, kind == Wish.Kind.Bring ? "Here are" : "It is done");
                    Fits();
                    Say(s.wishes.Count == 0 && s.shells > shells && s.Mood(p) > mood, $"\"{g.talk.words}\" {g.hud.events.Last}");
                    g.talk.Close();
                    g.Step(0.02f);
                }
                Say(s.Mood(p) >= SpaceSave.Friend, $"a wish or two, and they are your friends ({s.Mood(p):0}), who sell cheaper: {Trade.Buys(p, s)} instead of {buys}");

                // The careful ones, the proud ones and the pirates.
                g = OpenSpaceStage();
                s = g.space;
                s.shells = 3000;
                p = AtTheirs(g, x => x.temper == Temper.Careful);
                var theirs = g.system.star.planets.Find(x => x.people >= 0);
                void Over() => PutShip(g, theirs.at + Vector3.up * (theirs.radius + 80f), theirs.at + Vector3.up * (theirs.radius + 80f) + Vector3.forward * 1000f, Vector3.up);
                Over();
                Say(!g.Land() && g.visit == null, "careful ones don't let you land at once: " + g.hud.events.Last);
                g.talk.Open(p, false);
                Answer(g, "Greet them");
                Fits();
                Answer(g, "gift");
                g.talk.Close();
                Over();
                Say(s.Welcome(p) && g.MayLand(theirs), $"greeted, and given something, they do ({s.Mood(p):0})");
                p = AtTheirs(g, x => x.temper == Temper.Proud);
                g.talk.Open(p, false);
                Answer(g, "Greet them");
                Fits();
                Say(!s.Welcome(p) && g.talk.choices.Exists(c => c.label.Contains("duel")), $"proud ones want more: \"{g.talk.words}\"");
                Answer(g, "duel");
                Say(!g.talk.On && g.skies.ships.Exists(o => o.duel), "a duel begins: " + g.hud.events.Last);
                var duel = g.skies.ships.Find(o => o.duel);
                Wait(g, 300f, () => !duel.duel, _ => Chase(g));
                Say(s.Welcome(p) && duel.There, $"won, and nobody is hurt: {g.hud.events.Last} ({s.Mood(p):0})");
                p = AtTheirs(g, x => x.temper == Temper.Pirates);
                Wait(g, 90f, () => g.skies.fighting, h => { var w = g.stars.WorldOf(g.system.star); var to = Quaternion.Inverse(h.turn) * (w.at - h.at).normalized; h.steer = new Vector2(to.x, to.y) * 3f; h.boost = to.z > 0.9f; });
                Say(g.skies.fighting, "pirates come by themselves: " + g.hud.events.Last);
                g.talk.Open(p, false);
                Fits();
                shells = s.shells;
                Answer(g, "Pay");
                Say(s.shells < shells && g.skies.Foes == 0 && !g.skies.fighting, $"they can be paid to go: \"{g.talk.words}\"");
                g.talk.Close();
                g.Step(0.02f);
                Say(tooLong == 0, $"{pages} pages, and all words have room" + (tooLong > 0 ? ". Not: " + worst : ""));

                // In their town.
                g = OpenSpaceStage();
                p = AtTheirs(g, x => x.temper == Temper.Friendly);
                g.space.With(p).met = true;
                theirs = g.system.star.planets.Find(x => x.people >= 0);
                Over();
                Visit.atOnce = true;
                Beasts.tame = true;
                bool down = g.Land();
                Visit.atOnce = false;
                for (float t = 0f; down && t < 12f && !g.visit.CanBoard; t += 0.02f) g.Step(0.02f);
                var v = g.visit;
                Say(v != null && v.explore.town != null && v.explore.town.folk.Count == Village.Folk, "on their world a town stands");
                bool near = GoTo(v, v.explore.town.In(0f, 19.5f), 60f, () => v.Someone != null);
                Say(near && g.hud.press.text.Contains("talk"), "one walks there, and somebody is near: " + g.hud.press.text);
                for (int i = 0; i < 1200; i++) g.Step(0.05f);
                int stuck = v.explore.town.folk.Count(l => v.site.Blocked(l.at + Vector3.up * 0.8f, 0.3f)), off = v.explore.town.folk.Count(l => (new Vector2(l.at.x, l.at.z) - v.site.land.town).magnitude > 32f);
                Say(stuck == 0 && off == 0, "after a minute all are still in the town, and nobody in a wall");
                var one = v.explore.town.folk.OrderBy(l => (l.at - v.player.transform.position).sqrMagnitude).First();
                PutFeet(v, one.at + (v.player.transform.position - one.at).normalized * 2f);
                g.Step(0.02f);
                v.usePressed = true;
                g.Step(0.02f);
                g.Step(0.02f);
                Say(g.talk.On && g.talk.ground && g.panel.IsOpen, $"E, and they talk: \"{g.talk.words}\"");
                g.talk.Close();
                for (int i = 0; i < 5; i++) g.Step(0.02f);
                Say(!g.panel.IsOpen && v.part == Visit.Part.Walk, "and one walks on");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            (Visit.atOnce, Beasts.tame) = (false, false);
            Debug.Log("[Spork] talk check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Fights ----------

        [MenuItem("Spork/Check Space Fight")]
        public static void CheckSpaceFight()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] space fight: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenSpaceStage();
                g.hud.lessons.End();
                var band = g.peoples.all.Find(p => p.temper == Temper.Pirates);
                // An empty star, far from everything.
                void Free() => PutShip(g, new Vector3(3000f, 2600f, 9000f), new Vector3(3000f, 2600f, 9900f), Vector3.up);
                bool Won(int many, float skill, float secs, out float took)
                {
                    g.ArriveAt(g.stars.all.First(x => x.people < 0 && x.id > 0 && x != g.system.star).id);
                    Free();
                    (g.shield, g.hull, g.space.bands) = (1f, 1f, many);
                    int beaten = g.skies.beaten;
                    g.skies.Attack(band, many);
                    float t = 0f;
                    for (; t < secs && g.skies.fighting && g.skies.tow <= 0f; t += 0.025f) { g.flight.LetGo(); Chase(g, skill); g.Step(0.025f); }
                    took = t;
                    return g.skies.beaten - beaten == many;
                }
                bool one = Won(1, 1f, 180f, out float t1);
                Say(one && g.hull == 1f, $"one pirate is beaten in {t1:0} seconds; shield {g.shield:0%}. {g.hud.events.Last}");
                int wins = 0;
                float longest = 0f;
                for (int i = 0; i < 4; i++) { bool w = Won(1 + i, 0.8f, 300f, out float t); if (w) wins++; longest = Mathf.Max(longest, t); Debug.Log($"[Spork] space fight:       {1 + i} of them: {(w ? "won" : "lost")} in {t:0} s, shield {g.shield:0%}, hull {g.hull:0%}"); if (g.skies.tow > 0f) Wait(g, 4f); }
                Say(wins >= 3, $"up to four of them, flown not so well: {wins} of 4 won, {longest:0} seconds at most");

                // The shield mends itself; the hull doesn't; and without shield and hull one is towed.
                g.ArriveAt(g.stars.all.First(x => x.people < 0 && x.id > 0).id);
                Free();
                (g.shield, g.hull) = (1f, 1f);
                g.skies.Hurt(0.7f);
                Say(g.shield < 0.31f && g.hull == 1f, "a hit takes from the shield first");
                Wait(g, 0.3f);
                Say(g.hud.HurtShows, "then the bars for shield and hull show");
                Wait(g, 12f);
                Say(g.shield > 0.95f, $"after a while it is back ({g.shield:0%})");
                g.shield = 0f;
                g.skies.Hurt(0.3f);
                Wait(g, 14f);
                Say(Mathf.Abs(g.hull - 0.7f) < 0.01f, "the hull stays as it is");
                (g.space.shells, g.shield) = (400f, 0f);
                g.skies.Hurt(2f);
                Wait(g, 1f);
                Say(g.skies.Dark > 0.5f, "without either it goes dark");
                Wait(g, 4f);
                Say(g.skies.tow <= 0f && g.hull == 1f && g.shield == 1f && g.space.shells == 400f - Skies.Repair && g.system.star.id == 0, $"and one is home, whole again: {g.hud.events.Last}");
                Say(g.hud.goal.text != "" && !g.leap.On && (g.flight.at - g.Home.at).magnitude > g.Home.radius + 40f, "over one's own world");
                g.space.shells = 40f;
                (g.shield, g.hull) = (0f, 0.1f);
                g.skies.Hurt(1f);
                Wait(g, 5f);
                Say(g.space.shells == 0f && g.hull == 1f, "whoever has little pays little");

                // With the pirates at home: two waves, and then peace.
                g = OpenSpaceStage();
                g.space.step = (int)SpaceHud.Goal.Band;
                var p = AtTheirs(g, x => x.temper == Temper.Pirates);
                var world = g.system.star.planets.Find(x => x.people >= 0);
                int fought = 0;
                bool was = false;
                g.shield = 1f;
                Wait(g, 400f, () => !g.space.Foe(p), h =>
                {
                    if (g.skies.fighting && !was) fought++;
                    was = g.skies.fighting;
                    if (g.skies.fighting) { Chase(g); return; }
                    var to = Quaternion.Inverse(h.turn) * (world.at - h.at).normalized;
                    h.steer = to.z < 0f ? Vector2.right : new Vector2(to.x, to.y) * 3f;
                    h.boost = to.z > 0.9f && (world.at - h.at).magnitude > world.radius * 6f;
                });
                Say(!g.space.Foe(p) && g.space.bands == 1 && fought == 2 && g.hud.At > SpaceHud.Goal.Band, $"at their own star they come {fought} times, and then: {g.hud.events.Last}");
                Say(g.space.Welcome(p) && g.space.raidIn > Skies.Quiet - 60f, "one may land there now, and nobody attacks for ten minutes");
                int raids = 0;
                for (int i = 0; i < 30; i++) { g.space.raidIn = Skies.Quiet; g.ArriveAt(g.stars.all.Where(x => x.people < 0 && x.id > 0).ElementAt(i).id); Wait(g, 1f); if (g.skies.waves > 0 || g.skies.fighting) raids++; }
                Say(raids == 0, "thirty stars in these ten minutes: no pirates");
                for (int i = 0; i < 60; i++) { g.space.raidIn = 0f; g.space.bands = 1; g.ArriveAt(g.stars.all.Where(x => x.people < 0 && x.id > 0).ElementAt(i % 40).id); if (g.skies.waves > 0) raids++; }
                Say(raids >= 6 && raids <= 34, $"later, at {raids} of 60 stars they lie in wait");

                // Friends help.
                g.ArriveAt(0);
                foreach (var q in g.peoples.all) if (q.temper == Temper.Friendly) { g.space.With(q).met = true; g.space.With(q).mood = 80f; }
                var other = g.peoples.all.Find(q => q.temper == Temper.Pirates && g.space.Foe(q)) ?? p;
                var lonely = g.stars.all.First(x => x.people < 0 && x.id > 0 && g.peoples.all.Exists(q => q.temper == Temper.Friendly && (g.peoples.Nearest(q, x).at - x.at).magnitude < 15f));
                g.space.raidIn = 600f;
                g.ArriveAt(lonely.id);
                Free();
                g.skies.Attack(other, 3);
                Wait(g, 9f);
                Say(g.skies.ships.Count(s => s.helper) == 2, "a friend sends two ships: " + g.hud.events.Last);
                int foes = g.skies.Foes;
                float off = 0f;
                for (float t = 0f; t < 120f && g.skies.fighting; t += 0.025f) { g.flight.LetGo(); g.shield = 1f; g.Step(0.025f); foreach (var s in g.skies.ships) if (s.helper && s.doing == OtherShip.Do.Fight) off = Mathf.Max(off, (s.at - g.flight.at).magnitude); }
                Say(g.skies.Foes < foes, $"and they fight: {foes} pirates, then {g.skies.Foes}, without one shot of yours");
                Say(off < 1800f, $"and they stay near you ({off:0} m at most)");

                // Hitting somebody harmless.
                var kind = AtTheirs(g, x => x.temper == Temper.Friendly);
                g.space.With(kind).mood = 20f;
                var ship = g.skies.ships[0];
                void Hit(int n) { for (int i = 0; i < n; i++) { ship.doing = OtherShip.Do.Round; g.flight.turn = Quaternion.LookRotation(ship.at - g.flight.at); PutShip(g, ship.at - ship.Way * 90f + Vector3.up * 30f, ship.at, Vector3.up); int s0 = g.space.With(kind).struck; g.skies.held = true; for (int k = 0; k < 40 && g.space.With(kind).struck == s0; k++) { g.flight.turn = Quaternion.LookRotation(ship.at + ship.Velocity * 0.1f - g.flight.at); g.skies.Step(0.02f); } g.skies.held = false; for (int k = 0; k < 20; k++) g.skies.Step(0.02f); } }
                Hit(1);
                Say(!g.space.Foe(kind) && g.space.With(kind).struck > 0, "one shot at somebody harmless: " + g.hud.events.Last);
                for (int i = 0; i < 12 && !g.space.Foe(kind); i++) Hit(1);
                Say(g.space.Foe(kind) && g.skies.Foes > 0, "more of them: " + g.hud.events.Last);
                g.space.shells = 900f;
                g.talk.Open(kind, false);
                g.Step(0.02f);
                string said = g.talk.words;
                Answer(g, "sorry");
                Say(!g.space.Foe(kind) && g.skies.Foes == 0, $"\"{said}\" Say sorry: \"{g.talk.words}\"");
                g.talk.Close();

                // Nobody flies into a world or into you, and all goes away with the star.
                g = OpenSpaceStage();
                p = AtTheirs(g, x => x.temper == Temper.Friendly);
                float least = 999f, you = 999f;
                for (int i = 0; i < 4000; i++)
                {
                    g.flight.LetGo();
                    if (i % 500 == 0 && i > 0) PutShip(g, g.skies.world.at + Quaternion.Euler(0f, i, 20f) * Vector3.forward * g.skies.world.radius * 1.5f, g.skies.world.at, Vector3.up, 0.6f);
                    g.Step(0.03f);
                    foreach (var o in g.skies.ships) { you = Mathf.Min(you, (o.at - g.flight.at).magnitude - o.size); foreach (var b in g.system.bodies) least = Mathf.Min(least, (o.at - b.at).magnitude - b.radius); }
                }
                Say(least > 8f && you > 1f, $"in two minutes nobody flew into a world ({least:0} m) or into you ({you:0} m)");
                g.ArriveAt(0);
                Say(g.skies.ships.Count == 0 && g.skies.GetComponentsInChildren<VehicleBody>(true).Length == 0, "at another star none of them is left");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] space fight check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Pictures ----------

        /// The panel and the news lie in the picture, too.
        static void TalkShot(SpaceStageGame g, string name)
        {
            g.cam.aspect = 16f / 9f;
            UiKit.CaptureWith(g.panel.canvas, g.cam);
            for (int i = 0; i < 12; i++) g.panel.Step(0.05f);
            Canvas.ForceUpdateCanvases();
            Shot(g, name, true);
        }

        /// All 24, each before its own ship.
        public static void PeoplePictures()
        {
            var g = OpenSpaceStage();
            g.hud.lessons.End();
            g.skies.gameObject.SetActive(false);
            g.ship.gameObject.SetActive(false);
            var ps = g.peoples.all.OrderBy(p => p.name).ToList();
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i];
                PutShip(g, new Vector3(3000f, 2600f, 9000f), new Vector3(9000f, 4000f, 14000f), Vector3.up, 0f);
                g.StepLook(0f);
                g.ship.gameObject.SetActive(false);
                var c = g.cam.transform;
                Vector3 At(float x, float y, float z) => c.position + c.right * x + c.up * y + c.forward * z;
                var b = new GameObject("they").AddComponent<CreatureBody>();
                b.Build(p.body);
                b.transform.localScale = Vector3.one * (p.plan.tall / Mathf.Max(0.3f, b.Height));
                b.transform.SetPositionAndRotation(At(-1.7f, -1.15f, 6.2f), Quaternion.LookRotation(-c.forward + c.right * 0.55f, c.up));
                b.groundAt = q => b.transform.position.y;
                b.Tick(0f, 0f);
                b.lookAt = c.position;
                b.Animate(0.4f);
                var v = new GameObject("ship").AddComponent<VehicleBody>();
                v.Build(p.ship);
                float s = Mathf.Max(v.Size.x, v.Size.y * 0.6f, v.Size.z);
                v.transform.SetPositionAndRotation(At(s * 1.05f, -v.Size.y * 0.9f, s * 3.9f), Quaternion.LookRotation(-c.forward - c.right * 0.9f, c.up));
                v.Burn(0f, 0f, 0f, g.cam, 1f);
                g.hud.canvas.enabled = false;
                string outDir = Path.GetFullPath("Logs/previews");
                Directory.CreateDirectory(outDir);
                Render(g.cam, Path.Combine(outDir, $"people-{i:00}.png"), 1280, 720);
                Debug.Log($"[Spork] people {i:00}: {p.name}, {p.temper}, {p.plan.style}, makes {p.makes}, wants {p.wants}, {b.Height:0.0} m as made");
                Object.DestroyImmediate(b.gameObject);
                Object.DestroyImmediate(v.gameObject);
            }
            Debug.Log("[Spork] people pictures done");
        }

        /// The twelve ways to build, on twelve worlds: from the way in, and from above.
        public static void TownPictures()
        {
            Beasts.tame = true;
            int n = 0;
            foreach (CivStyles.Style style in System.Enum.GetValues(typeof(CivStyles.Style)))
            {
                var g = OpenSpaceStage(null, Pilot("arms"));
                var p = g.peoples.all.First(x => x.plan.style == style && !x.yours);
                g.space.With(p).tamed = true;
                g.space.With(p).mood = 60f;
                int kind = new[] { 4, 1, 9, 13, 0, 12, 14, 2, 3, 11, 5, 8 }[n % 12];
                if (kind == (int)PlanetKind.Storm) kind = 4;
                var plan = Try(kind, (n * 5 + 1) % PlanetPlan.Forms, 3100 + n);
                plan.people = p.number;
                var v = VisitTo(g, plan);
                var t = v.explore.town;
                Wait(v, 0.6f);
                if (n % 3 == 0) Shot(g, $"town-{n:00}-far");
                PutFeet(v, t.In(0.6f, 27f));
                v.cam.yaw = Quaternion.LookRotation(t.middle - v.player.transform.position).eulerAngles.y;
                (v.cam.pitch, v.cam.distance) = (9f, 2f);
                v.player.transform.rotation = Quaternion.Euler(0f, v.cam.yaw, 0f);
                v.cam.Snap();
                Wait(v, 1.4f);
                Shot(g, $"town-{n:00}-in", n == 0);
                var c = g.cam.transform;
                c.position = t.middle + (t.In(0f, 40f) - t.middle).normalized * 44f + Vector3.up * 24f + Vector3.Cross(Vector3.up, t.middle).normalized * 14f;
                c.LookAt(t.middle + Vector3.up * 1.5f);
                Shot(g, $"town-{n:00}-over");
                Debug.Log($"[Spork] town {n:00}: {style}, {p.name}, on {plan.kind} {plan.form}");
                n++;
            }
            Beasts.tame = false;
            Debug.Log("[Spork] town pictures done");
        }

        /// Ships that come to meet you, talking, trading, the map with its signs, and a fight.
        public static void SkyPictures()
        {
            var g = OpenSpaceStage();
            g.space.shells = 1800;
            g.space.step = (int)SpaceHud.Goal.Meet;
            var p = AtTheirs(g, x => x.temper == Temper.Friendly);
            Wait(g, 0.4f);
            Shot(g, "sky-0-arrive", true);
            Wait(g, 60f, () => g.skies.ships.Exists(o => o.doing == OtherShip.Do.Stay));
            for (int i = 0; i < 12; i++) { Wait(g, 0.5f); var o = g.skies.ships.Find(x => x.doing == OtherShip.Do.Stay); if (o != null) { var q = Quaternion.Inverse(g.flight.turn) * (o.at - g.flight.at); var s = g.cam.WorldToViewportPoint(o.at - g.flight.at); Debug.Log($"[Spork] beside: {q} size {o.size:0} speed {o.speed:0} of {g.flight.speed:0}, on the screen {s}, you {g.view.len:0} long"); } }
            Shot(g, "sky-1-beside", true);
            g.talk.Open(p, false);
            g.Step(0.02f);
            TalkShot(g, "sky-2-hello");
            Answer(g, "Greet them");
            for (int i = 0; i < 90; i++) g.Step(0.03f);
            TalkShot(g, "sky-3-talk");
            Answer(g, "trade");
            TalkShot(g, "sky-4-trade");
            g.talk.Close();
            g.Step(0.02f);
            var w = g.skies.world;
            PutShip(g, w.at - w.at.normalized * -(w.radius * 1.5f) + Vector3.up * w.radius * 0.8f, w.at, Vector3.up);
            Wait(g, 0.1f);
            Shot(g, "sky-5-night");
            foreach (var x in g.peoples.all) if (x.number % 2 == 0) foreach (var s in g.peoples.StarsOf(x)) g.space.Hear(s.id);
            g.map.Open();
            for (int i = 0; i < 60; i++) g.map.Step(0.05f);
            g.map.Choose(g.system.star);
            UiKit.CaptureWith(g.map.canvas, g.cam);
            Canvas.ForceUpdateCanvases();
            g.map.Step(0.02f);
            Shot(g, "sky-6-map");
            g.map.Close();
            g.space.course = 0;
            var band = g.peoples.all.Find(x => x.temper == Temper.Pirates);
            g.ArriveAt(g.stars.all.First(x => x.people < 0 && x.id > 0 && g.stars.CountOf(x) > 3).id);
            g.space.bands = 2;
            g.skies.Attack(band, 4);
            int shots = 0;
            foreach (var q in g.peoples.all) if (q.temper == Temper.Friendly) { g.space.With(q).mood = 80f; }
            for (float t = 0f; t < 90f && shots < 8; t += 0.025f)
            {
                g.flight.LetGo();
                Chase(g);
                g.shield = Mathf.Max(0.4f, g.shield);
                int had = g.skies.beaten;
                g.Step(0.025f);
                bool near = g.skies.target != null && (g.skies.target.at - g.flight.at).magnitude < 330f && g.skies.Bolts > 4;
                if (near && t > shots * 4f + 2f || g.skies.beaten > had && shots < 8) { if (g.skies.beaten > had) for (int i = 0; i < 76; i++) { g.flight.LetGo(); g.Step(0.025f); } Shot(g, $"sky-7-fight-{shots}", true); shots++; }
            }
            Debug.Log("[Spork] sky pictures done");
        }
    }
}

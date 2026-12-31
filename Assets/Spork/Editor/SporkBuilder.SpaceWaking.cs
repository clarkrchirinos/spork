using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.SpaceStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The space stage: the checks and pictures of waking planets, towns of your own, the harbor and what your ship can do.
    public static partial class SporkBuilder
    {
        /// Puts this planet in the place of another one, at a star where nobody lives, and lands there.
        static Visit SetDown(SpaceStageGame g, PlanetPlan p, bool land = true)
        {
            var star = g.stars.all.First(s => s.id > 0 && s.people < 0 && g.stars.Open(s.id).planets.Count > 1);
            var was = star.planets[0];
            (p.star, p.index, p.at) = (was.star, was.index, was.at);
            string name = p.name == "" ? was.name : p.name;
            star.planets[0] = p;
            g.hud.lessons.End();
            g.space.Call(p, name);
            g.ArriveAt(star.id);
            if (p.name == "") p.name = "Nameless";
            return land ? Down(g, p) : null;
        }
        static Visit Down(SpaceStageGame g, PlanetPlan p)
        {
            var light = -p.at.normalized;
            PutShip(g, p.at + (light + Vector3.up * 0.3f).normalized * (p.radius + 80f), p.at + Vector3.up * p.radius * 3f, light);
            Visit.atOnce = true;
            g.Land();
            for (float t = 0f; t < 12f && !g.visit.CanBoard; t += 0.02f) g.Step(0.02f);
            return g.visit;
        }
        /// The clock of what is on its way there goes on to a little before its end; then time runs as always until it is done, and the land is the new one.
        static bool Done(SpaceStageGame g, PlanetPlan p, float left = 1f)
        {
            var c = g.worlds.Of(p);
            if (c == null || c.doing < 0) return false;
            var s = (Waking.Step)c.doing;
            c[s] = Mathf.Max(c[s], 1f - left / Waking.Takes[(int)s]);
            for (int i = 0; i < 400 && c.doing >= 0; i++) g.Step(0.025f);
            return Settle(g) && c.doing < 0;
        }
        static bool Settle(SpaceStageGame g)
        {
            // (The land is worked out beside the game, and that takes its real time.)
            for (int i = 0; i < 2400 && g.visit != null && g.visit.Renewing; i++) { g.Step(0.025f); System.Threading.Thread.Sleep(4); }
            return g.visit == null || !g.visit.Renewing;
        }
        /// Back to the ramp on foot; the last two meters straight ahead, for the ways are only as fine as that.
        static bool ToShip(Visit v)
        {
            var ramp = new Vector3(0f, 0f, v.site.rampFoot.z - 2.2f);
            GoTo(v, ramp, 90f);
            var d = v.player.transform.position - ramp;
            d.y = 0f;
            if (d.magnitude > Landforms.Cell) return false;
            PutFeet(v, ramp);
            v.game.Step(Beat);
            return v.CanBoard;
        }
        /// Into the ship and away, from wherever one stands.
        static void Off(SpaceStageGame g)
        {
            var v = g.visit;
            PutFeet(v, new Vector3(0f, 0f, v.site.rampFoot.z - 2.2f));
            g.Step(0.02f);
            if (!v.CanBoard) throw new System.Exception("one can't board");
            v.usePressed = true;
            for (int i = 0; i < 3000 && g.visit != null; i++) g.Step(0.02f);
        }
        /// All it needs, one after the other, as with the panel.
        static void WakeUp(SpaceStageGame g, PlanetPlan p)
        {
            for (int i = 0; i < 4 && !g.worlds.Awake(p); i++)
            {
                if (!g.worlds.Begin(p)) throw new System.Exception("one can't begin with " + Waking.Next(p, g.worlds.Of(p)));
                Done(g, p);
            }
            if (!g.worlds.Awake(p)) throw new System.Exception(p.name + " is not awake");
        }

        // ---------- Waking ----------

        /// Check: every sort of world where nobody lives can be woken, and is then the same everywhere (from space, on foot, in the book); each step costs what it says,
        /// goes on wherever you are, and shows; the land stays the same piece of land; and another game doesn't know of it.
        [MenuItem("Spork/Check Waking")]
        public static void CheckWaking()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] waking: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                // Every sort.
                int never = 0, never2 = 0, dull = 0, back = 0, moved = 0;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                float took = 0f;
                int times = 0;
                for (int kind = 0; kind < PlanetPlan.Kinds; kind++)
                    for (int form = 0; form < PlanetPlan.Forms; form++)
                    {
                        var p = Try(kind, form, 900 + kind * 20 + form);
                        if (!Waking.Can(p)) { never++; if (kind != (int)PlanetKind.Storm) never2++; continue; }
                        var was = p.Copy();
                        var native = BeastKinds.Native(p);
                        var c = new Change { key = p.Key };
                        for (int s = 0; s < 4; s++)
                        {
                            if (Waking.Had(p, (Waking.Step)s)) continue;
                            for (int k = 1; k <= 4; k++) { c[(Waking.Step)s] = k * 0.25f; float at = (float)watch.Elapsed.TotalMilliseconds; Waking.Apply(p, c, null); took += (float)watch.Elapsed.TotalMilliseconds - at; times++; }
                        }
                        if (!Waking.Awake(p, c) || !p.Bears || p.air < 0.5f || p.life < 0.5f) dull++;
                        if (!native.SequenceEqual(BeastKinds.Native(p))) moved++;
                        Waking.Apply(p, null, null);
                        if (JsonUtility.ToJson(new Colours4(p)) != JsonUtility.ToJson(new Colours4(was)) || p.air != was.air || p.life != was.life || p.water != was.water || p.warmth != was.warmth) back++;
                    }
                Say(never2 == 0 && never == PlanetPlan.Forms, $"every sort of planet can be woken, but for the ones that are only clouds");
                Say(dull == 0, $"with all four they bear life ({dull} don't)");
                Say(moved == 0, "its own animals stay the same ones");
                Say(back == 0, $"and without them they are exactly as they were ({back} are not)");
                Say(took / times < 1f, $"a planet's new look is worked out in {took / times:0.00} ms");

                // One after the other, on a cold rock without anything.
                var g = OpenSpaceStage(null, Pilot("arms"));
                var rock = Enumerable.Range(0, 200).Select(i => Try((int)PlanetKind.Ice, i % PlanetPlan.Forms, 300 + i)).First(q => Enumerable.Range(0, 4).All(s => !Waking.Had(q, (Waking.Step)s)));
                rock.name = "Pebble";
                var v = SetDown(g, rock);
                g.space.shells = 100f;
                Say(v.Helmeted && WakePanel.May(g), $"on {rock.name} ({rock.About}) you wear a helmet, and T opens the panel");
                g.wake.Open();
                g.Step(0.02f);
                Say(g.wake.IsOpen && !g.wake.act.interactable && g.wake.does.text.Contains("Plant an air tree") && g.wake.shells.text.Contains("50 are missing"), $"too few shells: \"{g.wake.shells.text}\"");
                g.wake.Act();
                Say(g.wake.IsOpen && g.space.shells == 100f && (g.worlds.Of(rock) == null || g.worlds.Of(rock).doing < 0), "then nothing is begun, and nothing is paid");
                g.space.shells = 5000f;
                // (Two animals you know may come along.)
                var from = g.stars.Open(0).planets.Concat(g.stars.all.Take(60).SelectMany(s => g.stars.Open(s.id).planets)).Where(q => q.Key != rock.Key && BeastKinds.Native(q).Any(k => !k.Giant && !k.fierce)).GroupBy(q => BeastKinds.Native(q).First(k => !k.Giant && !k.fierce).name).Select(x => x.First()).Take(3).ToList();
                foreach (var q in from) g.space.finds.Add(Finds.Key(q, BeastKinds.Native(q).First(k => !k.Giant && !k.fierce).number));
                var shift = v.site.land.Shift;
                g.space.step = (int)SpaceHud.Goal.Wake;
                for (int i = 0; i < 4; i++)
                {
                    var s = (Waking.Step)i;
                    float had = g.space.shells;
                    if (!g.wake.IsOpen) g.wake.Open();
                    g.Step(0.02f);
                    string label = g.wake.does.text;
                    g.wake.act.onClick.Invoke();
                    var c = g.worlds.Of(rock);
                    Say(!g.wake.IsOpen && c.doing == i && Mathf.Abs(had - g.space.shells - Waking.Prices[i]) < 0.01f, $"\"{label}\" begins it and costs {Waking.Prices[i]}: {g.hud.events.Last}");
                    Wait(v, 4f);
                    Say(c[s] > 0.03f && g.hud.goalWay.text.Contains("%"), $"four seconds later {c[s]:0%}: {g.hud.goal.text}. {g.hud.goalWay.text}");
                    if (s == Waking.Step.Air) { var tree = c.tree; Say(!v.site.land.reached.Equals(null) && v.site.Blocked(new Vector3(tree.x, v.site.HeightAt(tree.x, tree.y) + 1f, tree.y), 0.4f), "the air tree stands there, and one can't walk through it"); }
                    if (s == Waking.Step.Water) { v.explore.sights.ToString(); Wait(v, 10f); }
                    g.wake.Open();
                    g.Step(0.02f);
                    Say(!g.wake.act.interactable, "while it goes on nothing else can be begun");
                    g.wake.Close();
                    var feet = v.player.transform.position;
                    Say(Done(g, rock), "done: " + g.hud.events.Last);
                    v = g.visit;
                    var now = v.player.transform.position;
                    Say(v.part == Visit.Part.Walk && v.site.land.Shift == shift && (now - feet).magnitude < 60f && v.site.land.Depth(now.x, now.z) < 0.35f, $"you stand on dry ground, {(now - feet).magnitude:0.0} m from where you were, on the same piece of land");
                    if (s == Waking.Step.Air) Say(!v.Helmeted && v.explore.sights != null, "without a helmet");
                    if (s == Waking.Step.Water) { int wet = 0, all = 0; for (int x = -100; x <= 100; x += 4) for (int z = -100; z <= 100; z += 4) { if (x * x + z * z > 10000) continue; all++; if (v.site.land.Depth(x, z) > 0.1f) wet++; } Say(wet > all / 30, $"and there are lakes ({100f * wet / all:0}% of the land)"); }
                }
                Say(g.worlds.Awake(rock) && g.space.woken.Contains(rock.Key) && g.hud.At > SpaceHud.Goal.Wake, $"then it is awake, and the golden line goes on: {g.hud.goal.text}");
                Say(rock.guests != null && rock.guests.Count == Mathf.Min(from.Count, 4 - BeastKinds.Native(rock).Count) && v.explore.beasts.all.Any(b => b.kind.number >= BeastKinds.Native(rock).Count), $"beside its own {BeastKinds.Native(rock).Count} sorts, {rock.guests?.Count} sorts of animals came along: {string.Join(", ", rock.guests?.Select(k => k.name) ?? new string[0])}");
                Say(v.site.land.rocks.Count > 3, "and things grow");
                // The way back to the ship is there still.
                Say(ToShip(v), "from there one gets back to the ship");
                Off(g);
                Say(g.visit == null, "and away");
                Color.RGBToHSV(rock.mid, out _, out float rich, out _);
                Say(rich > 0.25f && rock.sea.a > 0.3f && rock.caps < 0.2f, "from space it is green, with seas and small caps of ice");

                // Wherever you are meanwhile.
                g = OpenSpaceStage(null, Pilot("arms"));
                var other = Try((int)PlanetKind.Desert, 1, 77);
                other.name = "Sandy";
                v = SetDown(g, other);
                g.space.shells = 5000f;
                Say(g.worlds.Begin(other), "begun on " + other.name + ": " + g.hud.events.Last);
                int doing = g.worlds.Of(other).doing;
                int far = g.stars.all.First(s => s.id > 0 && s.people < 0 && s.id != other.star).id;
                Off(g);
                g.ArriveAt(far);
                float before = g.worlds.Of(other)[(Waking.Step)doing];
                Fly(g, 5f);
                Say(Mathf.Abs(g.worlds.Of(other)[(Waking.Step)doing] - before - 5f / Waking.Takes[doing]) < 0.01f, "at another star it goes on just as fast");
                Say(Done(g, other) && g.hud.events.Last != "", "and one hears when it is done: " + g.hud.events.Last);

                // Not everywhere.
                var theirs = g.stars.all.Where(s => s.people >= 0).Select(s => g.stars.WorldOf(s)).ToList();
                Say(theirs.All(q => q == null || !Waking.Can(q)) && !Waking.Can(g.stars.Open(0).planets.First(q => q.home)), "the worlds of others, and your own one, are left alone");
                int open = g.stars.all.Take(120).Count(s => g.stars.Open(s.id).planets.Any(Waking.Can));
                Say(open > 90, $"at {open} of 120 stars there is one that can be woken");

                // Another game.
                var known = other.mid;
                g = OpenSpaceStage();
                Say(other.born == null || other.mid == other.born.mid, "a new game finds every world as it was");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            finally { Visit.atOnce = false; }
            Debug.Log("[Spork] waking check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        [System.Serializable]
        class Colours4
        {
            public Color a, b, c, d, e, f, g;
            public float h;
            public Colours4(PlanetPlan p) => (a, b, c, d, e, f, g, h) = (p.low, p.mid, p.high, p.sea, p.sky, p.cloud, p.glow, p.caps);
        }

        // ---------- Towns ----------

        /// Check: a town can be built on a world that is awake, wherever you stand; it grows, pays, is where it was when you come again, and has a harbor.
        [MenuItem("Spork/Check Space Towns")]
        public static void CheckSpaceTowns()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] space towns: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                foreach (var (kind, form) in new[] { (PlanetKind.Desert, 2), (PlanetKind.Ice, 5), (PlanetKind.Ash, 7) })
                {
                    var g = OpenSpaceStage(null, Pilot("arms"));
                    var p = Try((int)kind, form, 61);
                    var v = SetDown(g, p);
                    g.space.shells = 9000f;
                    Say(!g.worlds.Build(p), $"{p.About}: while it sleeps no town can be built");
                    WakeUp(g, p);
                    v = g.visit;
                    g.space.step = (int)SpaceHud.Goal.Town;
                    // (Somewhere out there.)
                    var goal = Explore.Spot(v.site, new System.Random(4), 60f, 95f, 1f) ?? new Vector3(0f, 0f, -70f);
                    GoTo(v, goal, 60f);
                    float had = g.space.shells;
                    g.wake.Open();
                    g.Step(0.02f);
                    Say(g.wake.does.text.Contains("Build a town"), g.wake.title.text + ": " + g.wake.does.text);
                    var stood = v.player.transform.position;
                    g.wake.Act();
                    Say(p.houses == Worlds.First && had - g.space.shells >= Worlds.TownPrice - 1f && g.hud.At > SpaceHud.Goal.Town, $"it is built: {g.hud.events.Last}, and then: {g.hud.goal.text}");
                    Say(Settle(g), "the land makes room for it");
                    var t = v.explore.town;
                    Say(t != null && t.Yours && t.Houses == Worlds.First && t.folk.Count >= 6, $"{t?.Houses} houses stand, {t?.folk.Count} of your people are there");
                    var here = v.player.transform.position;
                    Say(!v.site.Blocked(here + Vector3.up, 0.5f) && (here - stood).magnitude < 45f, $"you stand free, {(here - stood).magnitude:0} m from where you were");
                    int sunk = Village.LayOwn(p).Count(s => { var a = p.townAt + s.spot.at; return v.site.land.Depth(a.x, a.y) > -0.2f || Mathf.Abs(v.site.land.Height(a.x, a.y) - t.middle.y) > 0.7f; });
                    Say(sunk == 0, $"all {Village.LayOwn(p).Count} places for houses are dry and even ({sunk} are not)");
                    // It pays and grows.
                    had = g.space.shells;
                    Wait(v, 10f);
                    float paid = g.space.shells - had;
                    Say(Mathf.Abs(paid - 10f * Worlds.First / Worlds.PaysIn) < 0.3f, $"it pays {paid * 6f:0} shells a minute with {Worlds.First} houses");
                    var c = g.worlds.Of(p);
                    c.grows = 0.5f;
                    Wait(v, 6f);
                    Say(c.houses == Worlds.First + 1 && t.Houses == c.houses, "another house goes up while you look on");
                    for (int i = 0; i < 40 && c.houses < Worlds.Full; i++) { c.grows = 0.01f; Wait(v, 0.3f); }
                    Wait(v, 12f);
                    Say(c.houses == Worlds.Full && t.Houses >= Worlds.Full - 1, $"and so on, until there are {t.Houses}");
                    // Into the middle, and to the harbor.
                    GoTo(v, t.middle + (v.player.transform.position - t.middle).normalized * 13f, 90f);
                    float off = Vector3.Distance(Vector3.Scale(v.player.transform.position, new Vector3(1f, 0f, 1f)), Vector3.Scale(t.middle, new Vector3(1f, 0f, 1f)));
                    Say(off < 20f, $"one gets into its middle between the houses ({off:0} m)");
                    Say(g.HarborHere == p, "there the harbor is open");
                    g.harbor.Open();
                    Say(g.harbor.IsOpen && !g.harbor.looks.interactable && g.Busy, "it opens: " + g.harbor.note.text);
                    g.Escape();
                    Say(!g.Busy && !g.Paused, "Esc closes it");
                    Off(g);
                    Say(g.visit == null && g.HarborHere == p, "over it there is the harbor as well");
                    v = Down(g, p);
                    t = v.explore.town;
                    Say(t != null && t.Houses == Worlds.Full && v.explore.town.middle.x == p.townAt.x, "landing again, it is all there");
                    Say(GoTo(v, t.middle + new Vector3(-p.townAt.x, 0f, -p.townAt.y).normalized * 13f, 90f) && ToShip(v), "one walks to its middle, and back to the ship");
                    Off(g);
                    // Beaten nearby: your own people help you.
                    g.shield = 0f;
                    g.hull = 0.001f;
                    g.skies.Hurt(1f);
                    Wait(g, 12f, () => g.skies.tow <= 0f && g.hull >= 0.99f);
                    Say(g.system.star.id == p.star && g.hud.events.Last.Contains(p.name), "beaten, you are towed to your own town: " + g.hud.events.Last);
                }
                // On the map.
                var m = OpenSpaceStage();
                var far = Try((int)PlanetKind.Moss, 3, 5);
                SetDown(m, far, false);
                m.space.changed.Add(new Change { key = far.Key, air = 1f, warmth = 1f, water = 1f, life = 1f, houses = 12, landed = true, town = new Vector2(0f, -90f) });
                m.worlds.Begin();
                m.map.Open();
                m.map.Choose(m.system.star);
                Say(m.map.Folk(m.system.star) == 6 && m.map.canvas.GetComponentsInChildren<UnityEngine.UI.Text>().Any(x => x.text.Contains("12 houses")), "the map knows your town");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            finally { Visit.atOnce = false; }
            Debug.Log("[Spork] space towns check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- The harbor ----------

        /// Check: everything in the harbor costs what it says and does what it says; the weapons work; the ship's looks can be changed, and what can't fly is not taken.
        [MenuItem("Spork/Check Harbor")]
        public static void CheckHarbor()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] harbor: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenSpaceStage();
                g.hud.lessons.End();
                var s = g.space;
                Fly(g, 0.5f);
                Say(g.HarborHere == g.Home, "over your own world there is a harbor");
                Say(g.hud.press.text.Contains("harbor"), "and the screen says: " + g.hud.press.text);
                g.hull = 0.4f;
                g.harbor.Open();
                g.Step(0.02f);
                Say(g.harbor.IsOpen && g.Busy && g.hull == 1f, g.harbor.note.text);
                s.shells = 100f;
                g.harbor.Show();
                Say(g.harbor.rows.All(r => !r.buy.interactable), "with 100 shells there is nothing to buy");
                foreach (var r in g.harbor.rows) g.harbor.Buy(r.what);
                Say(s.shells == 100f && Enumerable.Range(0, Harbor.Many).All(f => Harbor.Level(s, (Fitting)f) == 0), "and nothing is bought");
                foreach (char ch in SpaceStageGame.GoldCode) g.Typed(ch);
                Say(s.shells == 5100f, "typing the word for it brings shells to try things out");
                s.shells = 200000f;
                g.harbor.Show();
                var plain = (reach: s.Reach, quick: g.flight.quick, room: Harbor.Room(s), scan: Harbor.Scan(s), shield: Harbor.Shield(s), hull: Harbor.Hull(s));
                foreach (var r in g.harbor.rows)
                    for (int k = 1; k <= Harbor.Best; k++)
                    {
                        float had = s.shells;
                        int price = Harbor.Price(s, r.what);
                        string next = r.next.text;
                        r.buy.onClick.Invoke();
                        if (Harbor.Level(s, r.what) != k || had - s.shells != price || price < 100) Say(false, $"{r.what} {k}: {had - s.shells} instead of {price}");
                        else if (k == Harbor.Best) Say(!r.buy.gameObject.activeSelf, $"{Harbor.Name(r.what)}: {r.now.text}. {r.next.text}");
                    }
                Say(s.Reach > plain.reach * 1.8f && g.flight.quick > plain.quick * 1.2f && Harbor.Room(s) > plain.room && Harbor.Scan(s) > plain.scan && Harbor.Shield(s) > plain.shield && Harbor.Hull(s) > plain.hull, $"reach {plain.reach:0.#} to {s.Reach:0.#} light years, {(g.flight.quick / plain.quick - 1f) * 100f:0}% faster");
                g.Escape();
                Say(!g.Busy, "Esc closes it");

                // Does it hold more?
                float Struck(int level) { s.fittings[(int)Fitting.Shield] = level; g.shield = 1f; g.skies.Hurt(0.2f); return 1f - g.shield; }
                float weak = Struck(0), strong = Struck(3);
                Say(weak > strong * 2.3f, $"the same shot takes {weak:0%} of the plain shield, and {strong:0%} of the best one");
                g.shield = 1f;

                // Each weapon in a fight.
                for (int gun = 0; gun < 4; gun++)
                {
                    g = OpenSpaceStage();
                    g.space.shells = 0f;
                    Say(gun == 0 || !g.skies.Take(gun), gun == 0 ? "the cannon is always there" : $"without the {Harbor.Name(Harbor.Guns[gun]).ToLower()} its key does nothing");
                    g.space.fittings[(int)Harbor.Guns[gun]] = 2;
                    var p = AtTheirs(g, x => x.temper == Temper.Pirates);
                    Wait(g, 60f, () => g.skies.fighting);
                    Say(g.skies.Take(gun) && g.skies.gun == gun && g.hud.Guns.Contains(Harbor.Name(Harbor.Guns[gun])), "in hand: " + System.Text.RegularExpressions.Regex.Replace(g.hud.Guns, "<.*?>", ""));
                    float still = 0f, t = 0f;
                    bool caught = false;
                    for (; t < 150f && g.skies.Foes > 0 && g.skies.tow <= 0f; t += 0.025f)
                    {
                        g.flight.LetGo();
                        Chase(g);
                        // (The seeker needs no aim, the net only one hit.)
                        if (gun == 2) g.skies.held = g.skies.Foes > 0;
                        if (gun == 3 && !caught) caught = g.skies.ships.Any(o => o.caught > 0f);
                        if (gun == 3 && caught) { foreach (var o in g.skies.ships) if (o.caught > 0f) still = Mathf.Max(still, o.Velocity.magnitude < 5f ? 1f : 0f); if (still > 0f) break; }
                        (g.shield, g.hull) = (1f, 1f);
                        g.Step(0.025f);
                    }
                    if (gun == 3) Say(caught && still > 0f, $"the net catches one after {t:0} seconds, and it hangs there still");
                    else Say(g.skies.Foes == 0 && t < 150f, $"with the {Harbor.Name(Harbor.Guns[gun]).ToLower()} they are beaten in {t:0} seconds");
                }

                // Its looks.
                g = OpenSpaceStage();
                g.hud.lessons.End();
                Fly(g, 1f);
                var was = (g.cam.nearClipPlane, g.cam.farClipPlane, g.cam.clearFlags, RenderSettings.ambientSkyColor, g.system.sunlight.intensity, g.flight.at);
                int parts = g.space.ship.parts.Count;
                float fast = g.flight.quick;
                void Yard() { g.harbor.Open(); g.harbor.looks.onClick.Invoke(); g.Step(0.02f); }
                Yard();
                Say(g.yard.IsOpen && g.Busy && !g.harbor.IsOpen && !g.system.gameObject.activeSelf && !g.ship.gameObject.activeSelf, "the ship maker opens, and space is put away");
                g.yard.maker.Design.main = new Color(0.9f, 0.2f, 0.2f);
                g.yard.maker.Design.name = "Red One";
                g.Escape();
                Say(!g.Busy && g.space.ship.name == "Red One" && g.space.ship.parts.Count == parts && g.system.gameObject.activeSelf && g.ship.gameObject.activeSelf && g.hud.gameObject.activeSelf, "Esc closes it, and the ship is the new one: " + g.hud.events.Last);
                Say(was == (g.cam.nearClipPlane, g.cam.farClipPlane, g.cam.clearFlags, RenderSettings.ambientSkyColor, g.system.sunlight.intensity, g.flight.at), "space looks as before");
                Say(Mathf.Abs(g.flight.quick - fast) < 0.01f, "and it flies as before");
                Yard();
                g.yard.maker.Design.parts.Clear();
                g.Escape();
                Say(g.space.ship.parts.Count == parts && g.space.ship.Missing() == null, "a ship without anything is not taken: " + g.hud.events.Last);
                Fly(g, 2f);
                Say(g.flight.speed > 1f, "and one flies on");
                Say(!File.Exists(SaveGame.FilePath), "nothing of it was saved");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            finally { Visit.atOnce = false; }
            Debug.Log("[Spork] harbor check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Pictures ----------

        /// The same world from space and on foot, step by step; and a town, small and big.
        public static void WakePictures()
        {
            foreach (var (kind, form, name) in new[] { (PlanetKind.Ice, 5, "ice"), (PlanetKind.Desert, 2, "desert") })
            {
                var g = OpenSpaceStage(null, Pilot("arms"));
                var p = Try((int)kind, form, 61);
                SetDown(g, p, false);
                g.space.shells = 90000f;
                foreach (var q in g.stars.all.Take(60).SelectMany(s => g.stars.Open(s.id).planets).Where(q => q.Key != p.Key && BeastKinds.Native(q).Any(k => !k.Giant && !k.fierce)).Take(3)) g.space.finds.Add(Finds.Key(q, BeastKinds.Native(q).First(k => !k.Giant && !k.fierce).number));
                void Globe(string n)
                {
                    var light = -p.at.normalized;
                    var side = Vector3.Cross(light, Vector3.up).normalized;
                    PutShip(g, p.at + (light * 0.9f - side * 0.5f + Vector3.up * 0.35f).normalized * p.radius * 3.6f, p.at, Vector3.up, 0f);
                    for (int i = 0; i < 6; i++) g.Step(0.02f);
                    Shot(g, $"wake-{name}-{n}-globe");
                }
                void Foot(string n, bool hud = false)
                {
                    var v = g.visit;
                    PutFeet(v, new Vector3(4f, 0f, -26f));
                    v.Eyes(false);
                    (v.cam.yaw, v.cam.pitch, v.cam.distance) = (200f, 9f, 7f);
                    v.cam.Snap();
                    for (int i = 0; i < 12; i++) g.Step(0.025f);
                    Shot(g, $"wake-{name}-{n}", hud);
                }
                Globe("0");
                Down(g, p);
                Foot("0");
                for (int i = 1; i <= 4 && !g.worlds.Awake(p); i++)
                {
                    g.wake.Open();
                    for (int k = 0; k < 12; k++) g.Step(0.025f);
                    if (i == 1) { UiKit.CaptureWith(g.wake.canvas, g.cam); Shot(g, $"wake-{name}-panel", true); }
                    PutFeet(g.visit, new Vector3(4f, 0f, -26f));
                    var s = Waking.Next(p, g.worlds.Of(p)).Value;
                    g.wake.Act();
                    if (g.wake.IsOpen) throw new System.Exception("can't: " + s);
                    var c = g.worlds.Of(p);
                    if (s == Waking.Step.Air)
                    {
                        c.air = 0.75f;
                        for (int k = 0; k < 30; k++) g.Step(0.025f);
                        var v = g.visit;
                        var tree = new Vector3(c.tree.x, 0f, c.tree.y);
                        var d = tree - v.player.transform.position;
                        (v.cam.yaw, v.cam.pitch, v.cam.distance) = (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - 14f, 2f, 9f);
                        v.cam.Snap();
                        for (int k = 0; k < 4; k++) g.Step(0.025f);
                        Shot(g, $"wake-{name}-tree");
                    }
                    else if (s == Waking.Step.Water)
                    {
                        for (float t = 0f; t < Worlds.Falls * 0.75f; t += 0.025f) g.Step(0.025f);
                        Shot(g, $"wake-{name}-rock");
                        for (float t = 0f; t < 8f; t += 0.025f) g.Step(0.025f);
                        Shot(g, $"wake-{name}-rain");
                    }
                    else
                    {
                        c[s] = 0.6f;
                        Foot($"{i}-half");
                    }
                    Done(g, p);
                    Foot(i + "-" + s.ToString().ToLower());
                }
                // The town.
                var at = g.visit;
                PutFeet(at, new Vector3(0f, 0f, -84f));
                if (!g.worlds.Build(p)) throw new System.Exception("no town");
                Settle(g);
                void Town(string n)
                {
                    var v = g.visit;
                    var t = v.explore.town;
                    var way = -new Vector3(t.middle.x, 0f, t.middle.z).normalized;
                    PutFeet(v, t.middle + way * 47f);
                    (v.cam.yaw, v.cam.pitch, v.cam.distance) = (Mathf.Atan2(-way.x, -way.z) * Mathf.Rad2Deg, 14f, 11f);
                    v.cam.Snap();
                    for (int k = 0; k < 40; k++) g.Step(0.025f);
                    Shot(g, $"wake-{name}-town-{n}");
                    PutFeet(v, t.middle + Quaternion.Euler(0f, -20f, 0f) * way * 22f);
                    (v.cam.yaw, v.cam.pitch, v.cam.distance) = (Mathf.Atan2(-way.x, -way.z) * Mathf.Rad2Deg + 28f, 7f, 8f);
                    v.cam.Snap();
                    for (int k = 0; k < 20; k++) g.Step(0.025f);
                    Shot(g, $"wake-{name}-town-{n}-in", true);
                }
                Town("small");
                g.worlds.Of(p).houses = Worlds.Full;
                g.worlds.Apply(p);
                g.visit.Renew();
                Settle(g);
                Town("big");
                Off(g);
                Globe("9");
            }
            Visit.atOnce = false;
            Debug.Log("[Spork] wake pictures done");
        }

        /// The harbor, the ship maker out here, and the weapons.
        public static void HarborPictures()
        {
            var g = OpenSpaceStage();
            g.hud.lessons.End();
            g.space.shells = 2600f;
            g.space.engine = 1;
            g.space.fittings[(int)Fitting.Shield] = 2;
            g.space.fittings[(int)Fitting.Burst] = 1;
            Fly(g, 0.5f);
            Shot(g, "harbor-0-over", true);
            g.harbor.Open();
            g.Step(0.02f);
            g.cam.aspect = 16f / 9f;
            UiKit.CaptureWith(g.harbor.canvas, g.cam);
            Canvas.ForceUpdateCanvases();
            Shot(g, "harbor-1-panel");
            g.harbor.looks.onClick.Invoke();
            for (int i = 0; i < 10; i++) g.Step(0.02f);
            string dir = Path.GetFullPath("Logs/previews");
            g.cam.aspect = 16f / 9f;
            foreach (var c in g.yard.GetComponentsInChildren<Canvas>()) UiKit.CaptureWith(c, g.cam);
            Canvas.ForceUpdateCanvases();
            g.Step(0.02f);
            for (int i = 0; i < 2; i++) Render(g.cam, Path.Combine(dir, "harbor-2-maker.png"), 1920, 1080);
            g.Escape();
            Fly(g, 0.5f);
            Shot(g, "harbor-3-back", true);
            for (int gun = 1; gun < 4; gun++)
            {
                g = OpenSpaceStage();
                g.space.fittings[(int)Harbor.Guns[gun]] = 2;
                AtTheirs(g, x => x.temper == Temper.Pirates);
                Wait(g, 60f, () => g.skies.fighting);
                g.skies.Take(gun);
                bool shot = false;
                for (float t = 0f; t < 90f && !shot; t += 0.025f)
                {
                    g.flight.LetGo();
                    Chase(g);
                    (g.shield, g.hull) = (1f, 1f);
                    g.Step(0.025f);
                    shot = gun == 3 ? g.skies.ships.Any(o => o.caught > 0f && (o.at - g.flight.at).magnitude < 260f) : g.skies.Bolts > 0 && g.skies.Foes > 0 && (g.skies.Next(o => o.foe).at - g.flight.at).magnitude < 420f;
                }
                for (int i = 0; i < 6; i++) { g.skies.held = false; g.Step(0.025f); }
                Shot(g, "harbor-4-" + Harbor.Name(Harbor.Guns[gun]).ToLower(), true);
            }
            Debug.Log("[Spork] harbor pictures done");
        }
    }
}

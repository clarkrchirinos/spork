using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Gameplay;
using Spork.Menu;
using Spork.SpaceStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The space stage: checks and pictures of all the stars, the map, leaping and saving.
    public static partial class SporkBuilder
    {
        /// Check: a hundred games: 300 stars each, all of them reachable, the same number always gives the same ones, and no neighbors are alike.
        [MenuItem("Spork/Check Stars")]
        public static void CheckStars()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] stars: " + (ok ? "ok    " : "WRONG ") + what); }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int few = 0, lost = 0, doubles = 0, names = 0, alike = 0, bare = 0, least = 999, most = 0, twins = 0;
            float close = 99f;
            var kinds = new int[PlanetPlan.Kinds];
            var forms = new int[PlanetPlan.Forms];
            var suns = new Dictionary<string, int>();
            var counts = new int[9];
            int peoples = 0;
            for (int g = 1; g <= 100; g++)
            {
                var s = new Stars(g * 131);
                if (s.all.Count != Stars.Many) few++;
                int first = s.Reached(Stars.Engines[0]);
                (least, most) = (Mathf.Min(least, first), Mathf.Max(most, first));
                if (s.Reached(Stars.Engines[Stars.Engines.Length - 1]) != Stars.Many) lost++;
                if (s.all.Select(x => x.name).Distinct().Count() != Stars.Many) names++;
                foreach (var a in s.all)
                {
                    var mine = s.DealOf(a);
                    if (a.id > 0) { counts[mine.Count]++; foreach (var (k, f, _) in mine) { kinds[(int)k]++; forms[(int)f]++; } suns[a.sort] = suns.TryGetValue(a.sort, out int c) ? c + 1 : 1; if (a.people >= 0) peoples++; }
                    if (mine.Count == 0) bare++;
                    if (a.id > 0 && mine.Select(p => p.kind).Distinct().Count() != mine.Count) twins++;
                    foreach (var b in s.Within(a, 14f))
                    {
                        close = Mathf.Min(close, (a.at - b.at).magnitude);
                        if (b.id > a.id && s.DealOf(b).Any(q => mine.Any(p => p.kind == q.kind && p.form == q.form))) alike++;
                    }
                }
            }
            float ms = watch.ElapsedMilliseconds / 100f;
            Say(few == 0 && bare == 0, "100 games with 300 stars each, and a world at every one");
            Say(lost == 0, "with the best engine every star can be reached");
            Say(least >= 40, $"with the first one {least} to {most} of them");
            Say(names == 0, "no two have the same name");
            Say(close > 5f, $"none closer than {close:0.0} light years to another");
            Say(twins == 0, "round one star no two worlds of the same kind");
            Say(alike <= 100, $"{alike} times in 30,000 stars a neighbor has a world of the same kind and shape");
            Say(kinds.Min() > 0 && forms.Min() > 0, "every kind there is: " + string.Join(", ", kinds.Select((n, i) => $"{(PlanetKind)i} {n / 100}")) + "; shapes " + string.Join(", ", forms.Select((n, i) => $"{(Landform)i} {n / 100}")));
            Say(suns.Count == 7, "suns: " + string.Join(", ", suns.Select(x => $"{x.Value / 100} {x.Key}s")) + "; worlds: " + string.Join(", ", counts.Select((n, i) => (n, i)).Where(x => x.n > 0).Select(x => $"{x.n / 100} with {x.i}")) + $"; {peoples / 100} with a people");
            Say(ms < 120f, $"made in {ms:0} ms");

            // The same again, and no world inside another.
            string All(Stars s) { var t = new System.Text.StringBuilder(); for (int i = 0; i < Stars.Many; i++) { var x = s.Open(i); t.Append(x.name).Append(x.at).Append(x.people); foreach (var p in x.planets) t.Append(p.name).Append(p.kind).Append(p.form).Append(p.at).Append(p.radius).Append(p.low); } return t.ToString(); }
            var one = new Stars(77);
            Say(All(one) == All(new Stars(77)) && All(one) != All(new Stars(78)), "the same number gives the same stars and worlds, another number others");
            int inside = 0, near = 0, keys = 0;
            float widest = 0f;
            var known = new HashSet<int>();
            for (int g = 0; g < 5; g++)
            {
                var s = new Stars(900 + g);
                known.Clear();
                for (int i = 0; i < Stars.Many; i++)
                {
                    var x = s.Open(i);
                    widest = Mathf.Max(widest, x.reach);
                    foreach (var p in x.planets)
                    {
                        if (!known.Add(p.Key)) keys++;
                        if (p.at.magnitude < x.radius * 1.6f + p.radius) near++;
                        foreach (var q in x.planets) if (q.index > p.index && (p.at - q.at).magnitude < Mathf.Max(p.radius * Mathf.Max(1f, p.ringTo) + q.radius, q.radius * Mathf.Max(1f, q.ringTo) + p.radius) + 150f) inside++;
                    }
                }
            }
            Say(inside == 0 && near == 0 && keys == 0, $"no world touches another, a ring or its sun ({inside}, {near}), and each has its own number; the widest star system reaches {widest:0} m");
            Say(widest < 58000f, "and all of it can be seen");
            Debug.Log("[Spork] stars check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the map: opens with M and closes, zooms and moves, finds the star under the mouse, sets a course only within reach, and gives names.
        [MenuItem("Spork/Check Star Map")]
        public static void CheckStarMap()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] star map: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenSpaceStage();
                var m = g.map;
                Fly(g, 0.5f);
                var at = g.flight.at;
                m.Open();
                Fly(g, 1.5f, h => h.gas = 1f);
                Say(g.Busy && g.flight.at == at, "while it is open the ship waits");
                Say(m.chosen == g.system.star && m.Spot(g.system.star).magnitude < 30f, "it opens on your own star");
                int found = 0, tried = 0;
                foreach (var s in g.stars.all) { var p = m.Spot(s); if (Mathf.Abs(p.x) > 780f || Mathf.Abs(p.y) > 430f) continue; tried++; if (m.At(p) == s) found++; }
                Say(found == tried && tried > 15, $"each of the {tried} stars in the picture can be clicked");
                var spot = new Vector2(200f, 120f);
                Vector2 Under() => m.middle + spot / m.Size.y * m.high;
                var was = Under();
                for (int i = 0; i < 4; i++) m.Zoom(1f, spot);
                Fly(g, 2f);
                Say(m.high < 60f && (Under() - was).magnitude < 0.5f, $"the wheel goes in where the mouse is ({m.high:0} light years high)");
                for (int i = 0; i < 20; i++) m.Zoom(-1f, Vector2.zero);
                Fly(g, 2f);
                Say(Mathf.Abs(m.high - StarMap.Most) < 1f && g.stars.all.All(s => Mathf.Abs(m.Spot(s).x) < m.Size.x * 0.5f && (Mathf.Abs(m.Spot(s).y) < m.Size.y * 0.5f + 1f || m.middle.sqrMagnitude > 1f)), "and out until all of them are there");
                var far = g.stars.all.OrderByDescending(m.Far).First();
                m.Choose(far);
                Say(!m.go.interactable && m.goText.text == "Too far for your engine", $"{far.name}, {m.Far(far):0} light years: {m.goText.text}");
                m.SetCourse();
                Say(g.Course == null && m.IsOpen, "no course can be set there");
                var near = g.stars.all.Where(s => s != g.system.star && m.InReach(s)).OrderBy(m.Far).First();
                m.Choose(near);
                Say(m.go.interactable && m.names.All(n => !n.gameObject.activeInHierarchy), $"{near.name}: {m.about.text}; its worlds are unknown as yet");
                m.go.onClick.Invoke();
                Say(!m.IsOpen && g.Course == near, "Set course: the map closes, and the course is set");
                // Names.
                m.Open();
                m.Choose(g.system.star);
                Say(m.names.Count(n => n.gameObject.activeInHierarchy) == g.system.star.planets.Count, "your own star's worlds are all there, by name");
                var moon = g.Moon;
                string old = moon.name;
                m.names[moon.index].onEndEdit.Invoke("  Cheese ");
                Say(moon.name == "Cheese" && g.space.names.Count == 1, "your moon is called Cheese from now on");
                m.names[moon.index].onEndEdit.Invoke("");
                Say(moon.name == old && g.space.names.Count == 0, "and with no name it has its old one again");
                m.names[moon.index].onEndEdit.Invoke("A name that is far too long for anything at all");
                Say(moon.name.Length <= 24, "long names are cut: " + moon.name);
                m.Escape();
                Say(!m.IsOpen && !g.Paused, "Esc closes the map, not the game");
                g.Escape();
                Say(g.Paused, "the next one pauses");
                g.pause.Close();
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] star map check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: leaping: from anywhere, whichever way the ship looks; about four seconds, no frame long; nothing of the change is seen; and all of it saved.
        [MenuItem("Spork/Check Leap")]
        public static void CheckLeap()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] leap: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenSpaceStage();
                g.hud.lessons.End();
                var f = g.flight;
                Fly(g, 0.5f, h => h.boost = true);
                Say(!g.leap.On && f.boosting > 0f, "without a course Shift only races");
                float slowest = 0f, longest = 0f;
                int seen = 0, stuck = 0;
                var watch = new System.Diagnostics.Stopwatch();
                for (int i = 0; i < 12; i++)
                {
                    var to = g.stars.all.Where(s => s != g.system.star && g.map.InReach(s) && !g.space.stars.Contains(s.id)).OrderBy(s => (s.at - g.system.star.at).magnitude).FirstOrDefault();
                    if (to == null) break;
                    g.space.course = to.id + 1;
                    if (i % 3 == 1) f.turn = Quaternion.LookRotation(-Leap.Way(g.system.star, to));
                    var from = g.system;
                    float t = 0f, covered = 0f;
                    for (; t < 12f && (g.system.star != to || g.leap.On); t += 0.02f)
                    {
                        f.LetGo();
                        f.boost = true;
                        watch.Restart();
                        g.Step(0.02f);
                        slowest = Mathf.Max(slowest, (float)watch.Elapsed.TotalMilliseconds);
                        if (g.system != from) { from = g.system; covered = g.leap.Covered; if (covered < 0.999f) seen++; }
                    }
                    f.LetGo();
                    if (g.system.star != to) { stuck++; continue; }
                    longest = Mathf.Max(longest, t);
                    var (near, far) = g.system.Nearest(f.at);
                    if (far < near.gap + 50f) stuck++;
                    bool world = g.system.star.planets.Any(p => { var v = g.cam.WorldToViewportPoint(p.at - f.at); return v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f && p.radius / v.z > 0.08f; });
                    if (!world) { stuck++; Debug.Log("[Spork] leap: no world in view at " + to.name); }
                    Fly(g, 0.5f);
                }
                Say(stuck == 0, "a dozen stars, one after the other: each with a world before you, and nothing in the way");
                Say(seen == 0, "the change is never seen");
                Say(longest < 6f, $"with the turning it takes {longest:0.0} s at most ({g.leap.Takes:0.0} s of light)");
                Say(slowest < 160f, $"the longest moment is {slowest:0} ms");
                Say(Object.FindObjectsByType<StarSystem>().Length == 1, "only one star is there at a time");
                var home = g.stars.all[0];
                g.space.engine = Stars.Engines.Length - 1;
                g.space.course = 1;
                for (float t = 0f; t < 12f && (g.system.star != home || g.leap.On); t += 0.02f) { f.LetGo(); f.boost = true; g.Step(0.02f); }
                Say(g.system.star == home && g.Home != null && g.Moon != null, "and home again: " + g.hud.events.Last);
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] leap check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: saving at another star, on a planet, with names; a game that has been everywhere stays small; damaged and odd ones open too.
        [MenuItem("Spork/Check Space Saves")]
        public static void CheckSpaceSaves()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] space saves: " + (ok ? "ok    " : "WRONG ") + what); }
            SpaceStageGame Again() { PressContinue(); AutoSave.On = true; return StartStage<SpaceStageGame>(SpaceScenePath); }
            try
            {
                SaveGame.pathOverride = TestSavePath(true);
                AutoSave.On = true;
                var d = WarStageGame.OnItsOwn(1);
                StageHandoff.StoreSpace(d, false);
                var g = StartStage<SpaceStageGame>(SpaceScenePath);
                g.hud.lessons.End();
                var to = g.stars.all.First(s => s.id > 0 && g.map.InReach(s) && g.stars.DealOf(s).Any(p => p.kind != PlanetKind.Storm));
                g.space.course = to.id + 1;
                for (float t = 0f; t < 12f && (g.system.star != to || g.leap.On); t += 0.02f) { g.flight.LetGo(); g.flight.boost = true; g.Step(0.02f); }
                float own = g.space.shells;
                foreach (char ch in SpaceStageGame.GoldCode) g.Typed(ch);
                Say(!g.trial && g.space.shells == own, "in a real game no word brings shells");
                Say(SaveGame.Read()?.space.star == to.id, "arriving saves");
                var p0 = g.system.star.planets.First(p => p.kind != PlanetKind.Storm);
                g.space.Call(p0, "Marble Run");
                VisitTo(g, p0, true);
                int found = Finds.Key(p0, 4);
                g.space.finds.Add(found);
                g.space.dared.Add(p0.Key);
                var kin = g.peoples.all[2];
                g.space.With(kin).met = true;
                g.space.With(kin).mood = 33f;
                g.space.hold[(int)Good.Tea] = 4;
                g.space.wishes.Add(Wishes.Next(g, kin));
                // A world on its way, one with a town, and a ship that can do more.
                var half = g.stars.Open(to.id).planets.First(Waking.Can);
                g.space.shells = 900f;
                g.space.changed.Add(new Change { key = half.Key, air = 0.5f, doing = 0, landed = true, landing = new Vector2(3f, 4f), tree = new Vector2(20f, -20f) });
                var lived = g.stars.all.Skip(9).SelectMany(s => g.stars.Open(s.id).planets).First(q => Waking.Can(q) && q.star != to.id);
                g.space.changed.Add(new Change { key = lived.Key, air = 1f, warmth = 1f, water = 1f, life = 1f, houses = 9, grows = 30f, landed = true, town = new Vector2(0f, -90f) });
                g.space.woken.Add(lived.Key);
                (g.space.engine, g.space.fittings[(int)Fitting.Net], g.space.fittings[(int)Fitting.Hold]) = (2, 1, 3);
                string wished = JsonUtility.ToJson(g.space.wishes[0]);
                g.pause.Save();
                var before = (g.space.at, g.space.seen.Count, g.space.walked.Count, g.space.shells, g.space.step);
                g = Again();
                Say(g.system.star.id == to.id && g.system.star.name == to.name, "Continue: at the same star, " + to.name);
                Say(g.system.star.planets[p0.index].name == "Marble Run" && g.space.walked.Contains(p0.Key), "the name you gave is still there, and that you walked on it");
                Say(g.space.finds.Contains(found) && g.space.dared.Contains(p0.Key), "what you found is still in the book, and the challenge is won");
                Say(g.peoples.all[2].name == kin.name && g.space.With(kin).met && g.space.Mood(kin) == 33f && g.space.hold[(int)Good.Tea] == 4 && g.space.wishes.Count == 1 && JsonUtility.ToJson(g.space.wishes[0]) == wished, "whom you know, what is in your hold and what you promised");
                Say(g.worlds.Of(half)?.air == 0.5f && g.worlds.Of(half).doing == 0 && g.worlds.Plan(lived.Key).houses == 9 && g.worlds.Awake(g.worlds.Plan(lived.Key)) && g.space.woken.Contains(lived.Key), "the world that is on its way goes on from there, and the town stands");
                Say(g.space.engine == 2 && Harbor.Level(g.space, Fitting.Net) == 1 && Harbor.Room(g.space) > 20, "and the ship can still do what you bought");
                Say(before == (g.space.at, g.space.seen.Count, g.space.walked.Count, g.space.shells, g.space.step), "and all the rest");
                float over = (g.flight.at - g.system.star.planets[p0.index].at).magnitude - p0.radius;
                Say(over > 60f && over < 600f, $"saved on foot, you are over that world again ({over:0} m)");

                // Everything there is.
                for (int i = 0; i < Stars.Many; i++) { if (!g.space.stars.Contains(i)) g.space.stars.Add(i); foreach (var p in g.stars.Open(i).planets) { if (!g.space.seen.Contains(p.Key)) g.space.seen.Add(p.Key); if (!g.space.walked.Contains(p.Key)) g.space.walked.Add(p.Key); if (!g.space.dared.Contains(p.Key)) g.space.dared.Add(p.Key); g.space.Call(p, "A name as long as can be"); } }
                g.Save();
                long size = new FileInfo(SaveGame.FilePath).Length;
                Say(size < 1000000, $"a game that has been everywhere: {size / 1024} KB");
                var watch = System.Diagnostics.Stopwatch.StartNew();
                g.Save();
                Say(watch.ElapsedMilliseconds < 120, $"saved in {watch.ElapsedMilliseconds} ms");

                // Odd ones.
                var odd = JsonUtility.FromJson<SaveData>(File.ReadAllText(SaveGame.FilePath));
                (odd.space.star, odd.space.course, odd.space.engine, odd.space.step, odd.space.ship) = (9999, 5000, 40, 77, null);
                odd.space.at = Vector3.zero;
                SaveGame.Write(odd);
                g = Again();
                Fly(g, 1f);
                Say(g.system.star.planets.Count > 0 && g.space.ship.Missing() == null && g.Course == null && g.hud.At == SpaceHud.Goal.Free, "a game with nonsense in it still opens");
                // A game from before the scanner: it goes on at the same place of the golden line.
                var steps = new[] { SpaceHud.Goal.Moon, SpaceHud.Goal.Walk, SpaceHud.Goal.Another, SpaceHud.Goal.Leap, SpaceHud.Goal.Meet, SpaceHud.Goal.Meet };
                bool same = true;
                for (int i = 0; i < steps.Length; i++) same &= SpaceSave.Of(new SaveData { space = new SpaceSave { version = 1, step = i } }).step == (int)steps[i];
                Say(same, "older games go on where they were");
                // One from before the peoples: whoever had leapt already meets them next.
                var last = new[] { 0, 1, 2, 3, 4, 5, 6, 6, 6 };
                same = true;
                for (int i = 0; i < last.Length; i++) { var o = SpaceSave.Of(new SaveData { space = new SpaceSave { version = 2, step = i, stars = { 5 }, shells = 70f } }); same &= o.step == last[i] && o.version == SpaceSave.Version && o.shells == 70f && o.stars.Contains(5) && o.bonds.Count == 0 && o.wishes.Count == 0 && Trade.Load(o) == 0; }
                Say(same, "and those from before the peoples, with all they had");
                // One from before the waking planets: whoever looked for five suns goes on with them.
                last = new[] { 0, 1, 2, 3, 4, 5, 6, 7, (int)SpaceHud.Goal.Wake, (int)SpaceHud.Goal.Wake, (int)SpaceHud.Goal.Wake };
                same = true;
                for (int i = 0; i < last.Length; i++) { var o = SpaceSave.Of(new SaveData { space = new SpaceSave { version = 3, step = i, shells = 70f, engine = 1 } }); same &= o.step == last[i] && o.version == SpaceSave.Version && o.shells == 70f && o.engine == 1 && o.fittings.Count == Harbor.Many && o.changed.Count == 0; }
                Say(same, "and those from before the waking planets");
                odd.space.star = 0;
                odd.space.at = g.stars.Open(0).planets[0].at;
                SaveGame.Write(odd);
                g = Again();
                Fly(g, 0.5f);
                Say((g.flight.at - g.Home.at).magnitude > g.Home.radius + 10f, "one saved inside a planet begins over it");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            finally { AutoSave.On = false; SaveGame.pathOverride = TestSavePath(true); }
            Debug.Log("[Spork] space saves check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// The map, a leap from its beginning to its end, and other stars with their skies.
        public static void StarPictures()
        {
            var g = OpenSpaceStage();
            g.hud.lessons.End();
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            void Map(string name)
            {
                g.hud.canvas.enabled = false;
                g.cam.aspect = 16f / 9f;
                UiKit.CaptureWith(g.map.canvas, g.cam);
                for (int i = 0; i < 2; i++) { Canvas.ForceUpdateCanvases(); g.map.Step(0f); Canvas.ForceUpdateCanvases(); Render(g.cam, Path.Combine(outDir, name + ".png"), 1920, 1080); }
            }
            foreach (var s in g.stars.Within(g.system.star, 11f).Take(3)) g.space.stars.Add(s.id);
            g.space.dared.Add(g.space.stars[1] * 8);
            g.map.Open();
            Map("map-0-all");
            for (int i = 0; i < 90; i++) g.map.Step(0.03f);
            g.map.Choose(g.system.star);
            Map("map-1-home");
            var to = g.stars.Within(g.system.star, 12f).Last();
            g.map.Choose(to);
            Map("map-2-other");
            g.space.course = to.id + 1;
            for (int i = 0; i < 5; i++) g.map.Zoom(1f, Vector2.zero);
            for (int i = 0; i < 90; i++) g.map.Step(0.03f);
            Map("map-3-near");
            g.map.Close();
            int n = 0;
            float next = 0f;
            for (float t = 0f; t < 12f && (g.system.star != to || g.leap.On); t += 0.02f)
            {
                g.flight.LetGo();
                g.flight.boost = true;
                g.Step(0.02f);
                if (g.leap.On && (next -= 0.02f) <= 0f && n < 9) { next = 0.42f; Shot(g, "leap-" + n++); }
            }
            Fly(g, 0.3f);
            Shot(g, "star-0", true);
            var done = new HashSet<string> { to.sort };
            int k = 1;
            foreach (var s in g.stars.all.Skip(1).Where(s => g.stars.CountOf(s) > 1))
            {
                if (k > 11) break;
                if (k < 7 && !done.Add(s.sort)) continue;
                g.ArriveAt(s.id);
                g.view.Snap();
                Fly(g, 0.2f);
                Debug.Log($"[Spork] star picture {k}: {s.name}, {s.sort}, " + string.Join(", ", s.planets.Select(p => p.About)));
                Shot(g, "star-" + k++);
            }
            Debug.Log("[Spork] star pictures done");
        }
    }
}

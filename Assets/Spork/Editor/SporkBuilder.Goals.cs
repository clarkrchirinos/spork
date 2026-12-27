using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The checks and pictures of the modern war stage's opening, its lessons, the golden line, and how the last few cities give up.
    public static partial class SporkBuilder
    {
        const string GoalCheck = "[Spork] goals ";

        /// A new game, begun as a player begins it: with the opening and the lessons.
        static ModernWarGame Told(int map = 1, bool trial = true, WarSave war = null)
        {
            var d = WarStageGame.OnItsOwn(map);
            if (war != null) d.war = war;
            StageHandoff.StoreModern(d, trial);
            (ModernWarGame.tells, plainBooks) = (true, true);
            try { return StartStage<ModernWarGame>(ModernScenePath); }
            finally { (ModernWarGame.tells, plainBooks) = (null, false); }
        }

        /// Puts on what the vehicle, boat or aircraft in the maker still needs, as a player does.
        static void Ready(ModernWarGame g)
        {
            var m = g.maker;
            if (m.Design.Missing() == null) return;
            foreach (string id in m.Design.Air ? new[] { "broadwings", "puller", "air-thrower" } : m.Design.Boat ? new[] { "oars", "boat-thrower" } : new[] { "bigwheels", "thrower" }) m.Put(DesignParts.Of(id));
            if (m.Design.Missing() != null) throw new System.Exception("it still needs " + m.Design.Missing());
        }

        /// Skips the opening (a key is held), and gives back how long that takes.
        static float SkipOpening(ModernWarGame g)
        {
            float t = 0f;
            g.opening.Step(0.05f, false);
            for (; g.Telling && t < 5f; t += 0.05f) g.opening.Step(0.05f, true);
            return t;
        }

        static string WhatStands(ModernWarGame g) => string.Join(" ", g.city.buildings.Select(b => $"{b.kind}{b.at.x:0.0},{b.at.z:0.0}{(b.Done ? "" : "?")}")) + " | " + string.Join(" ", g.city.streets.all.Select(s => $"{s.way.Length}:{s.way[s.way.Length - 1].x:0.0},{s.way[s.way.Length - 1].z:0.0}"));

        /// Everything that is being built is finished.
        static void Finished(ModernWarGame g)
        {
            foreach (var c in g.cities) foreach (var b in c.buildings) if (!b.Done && b.growth != null) { b.grown = 1f; b.growth.Show(1f); c.changed = true; }
            Pass(g, 0.3f);
        }

        /// Check: the opening. Its six scenes one after the other, the twelve lights, what stands there afterwards (skipped or not), the
        /// first vehicle, and that older saves and games that were left in the middle go on as they should.
        [MenuItem("Spork/Check Modern Opening")]
        public static void CheckModernOpening()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(GoalCheck + "opening: " + (ok ? "ok    " : "WRONG ") + what); }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                float whole = ModernOpening.Whole;
                Say(whole > 26f && whole < 36f, $"it takes {whole:0} seconds");
                var g = Told();
                Say(g.Telling && !g.hud.canvas.enabled, "a new game begins with it, and nothing else is on the screen");
                Say(g.opening.colours.Distinct().Count() == 4 && g.opening.colours[0] == g.Colour, "hands of four colours, yours is one of them");
                var seen = new List<ModernOpening.Shot>();
                float t = 0f, slow = 0f;
                int dark = 0;
                string lights = null;
                float flew = 0f, sank = 0f, last = 0f, far = 0f, tipped = 0f;
                var watch = new System.Diagnostics.Stopwatch();
                for (; g.Telling && t < 60f; t += 0.05f)
                {
                    if (seen.Count == 0 || seen[seen.Count - 1] != g.opening.shot) seen.Add(g.opening.shot);
                    var o = g.opening;
                    if (o.shot == ModernOpening.Shot.Lights && o.clock > 5f && lights == null)
                    {
                        // Each in the picture, over water, with nothing in between.
                        int good = 0;
                        foreach (var l in o.lights)
                        {
                            var seenAt = g.cam.WorldToViewportPoint(l.position);
                            bool free = l.gameObject.activeSelf && seenAt.z > 0f && seenAt.x > 0.02f && seenAt.x < 0.98f && seenAt.y > 0.05f && seenAt.y < 0.98f && g.world.Height(l.position.x, l.position.z) < 0f;
                            for (float k = 0.05f; k < 0.97f && free; k += 0.02f) { var p = Vector3.Lerp(g.cam.transform.position, l.position, k); if (g.world.Height(p.x, p.z) > p.y) free = false; }
                            if (free) good++;
                        }
                        lights = $"{good} of {o.lights.Count} lights can be seen, {g.civs.all.Select(c => c.colour).Distinct().Count()} colours";
                        Say(good == 12 && o.lights.Count == 12, lights);
                    }
                    watch.Restart();
                    string at = o.shot + " " + o.clock.ToString("0.00");
                    g.opening.Step(0.05f, false);
                    float ms = (float)watch.Elapsed.TotalMilliseconds;
                    if (ms > 60f) Debug.Log(GoalCheck + $"opening:   {at}: {ms:0} ms");
                    if (t > 0.5f && g.Telling) slow = Mathf.Max(slow, ms);
                    if (float.IsNaN(g.cam.transform.position.x)) dark++;
                    if (g.Telling && o.shot == ModernOpening.Shot.Cart && o.clock > ModernOpening.LetGo)
                    {
                        // How far its lowest point is over whatever is under its middle.
                        float low = 99f;
                        foreach (var f in o.cart.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) foreach (var q in f.sharedMesh.vertices) low = Mathf.Min(low, o.room.root.InverseTransformPoint(f.transform.TransformPoint(q)).y);
                        far = o.room.root.InverseTransformPoint(o.cart.transform.position).x;
                        last = low - (far < OpeningProps.BenchWide * 0.5f - 0.12f ? OpeningProps.BenchHigh : 0.012f);
                        if (last > 0.05f) flew += 0.05f;
                        sank = Mathf.Min(sank, last);
                        tipped = Mathf.Max(tipped, Vector3.Angle(o.cart.transform.up, Vector3.up));
                    }
                }
                Say(seen.SequenceEqual(new[] { ModernOpening.Shot.Wheel, ModernOpening.Shot.Kettle, ModernOpening.Shot.Cart, ModernOpening.Shot.Years, ModernOpening.Shot.Lights, ModernOpening.Shot.Chief }) && dark == 0, "the scenes: " + string.Join(", ", seen));
                Say(far > OpeningProps.BenchWide * 0.5f + 0.3f && far < 2.4f && tipped > 30f && flew < 0.45f && Mathf.Abs(last) < 0.03f && sank > -0.05f, $"the little cart falls off the bench: {flew:0.00} s in the air, it tips by {tipped:0} degrees, and stands on the floor {far:0.0} m out ({last:0.000} over it, never deeper than {sank:0.000})");
                Say(Mathf.Abs(t - whole) < 1f, $"over by itself after {t:0.0} s");
                Say(slow < 160f, $"no moment of it takes longer than {slow:0} ms");
                string after = WhatStands(g);
                Say(g.city.streets.all.Count == 2 && g.city.Hall != null && g.city.Hall.Done && g.city.Count(CityKind.Hut) == 3, "the hall, two streets and three old huts stand: " + after);
                Say(g.maker != null && g.maker.IsOpen && g.maker.First && g.data.modern.opening == 2, "and you design your first vehicle");

                // The first vehicle.
                var m = g.maker;
                Say(m.Design.parts.Count == 0, "it begins with the plain body: " + m.Design.Body.name);
                m.Put(DesignParts.Of("thrower"));
                m.Put(DesignParts.Of("wheels"));
                m.PaintIt(Color.magenta, false);
                m.TakeOff(m.Design.In(PartSlot.Moves));
                g.Step(0.05f);
                m.Finish();
                g.Escape();
                g.Step(0.05f);
                Say(m.IsOpen && m.Tip.StartsWith("It still needs wheels"), "it has to work first: " + m.Tip);
                m.Put(DesignParts.Of("wheels"));
                m.Finish();
                Say(!m.IsOpen && g.fleet.yours.Count == 1 && g.fleet.yours[0].design.main == Color.magenta && g.data.modern.opening == 0, "then it drives out into your city, just as it was painted");
                Say(g.hud.canvas.enabled && g.hud.lessons.On && (g.view.focus - g.city.at).magnitude < 15f && Mathf.Abs(g.cam.fieldOfView - 50f) < 0.1f && g.cam.nearClipPlane >= 0.15f, "you look down on it, and the lessons begin");
                Pass(g, 6f);
                var v = g.fleet.yours[0];
                Say((v.at - g.city.at).magnitude > 6f && !v.Moving && g.world.Depth(v.at.x, v.at.z) < 0f, $"it stands beside the square, {(v.at - g.city.at).magnitude:0} m from the middle");
                m.Open(0, null);
                Say(!m.First, "later the maker is as always");
                m.Finish();

                // Skipped.
                g = Told();
                for (int i = 0; i < 20; i++) g.opening.Step(0.05f, true);
                g.opening.Step(0.05f, true);
                Say(g.Telling, "a key that was held before it began does not skip it");
                float took = SkipOpening(g);
                Say(!g.Telling && took < 1.3f && g.maker.IsOpen, $"a key held for {took:0.0} s skips it");
                Say(WhatStands(g) == after, "the same stands there: " + WhatStands(g));

                // Left in the middle, and Continue.
                AutoSave.On = true;
                g = Told(1, false);
                for (int i = 0; i < 380; i++) g.opening.Step(0.05f, false);
                Say(g.opening.shot == ModernOpening.Shot.Years, "left while the city grows");
                SaveData Read() => JsonUtility.FromJson<SaveData>(File.ReadAllText(SaveGame.FilePath));
                g = StartModern(Read());
                Say(g.Telling && g.data.modern.opening == 1, "it is told again");
                SkipOpening(g);
                Say(WhatStands(g) == after, "and the city is the same");
                g = StartModern(Read());
                Say(!g.Telling && g.maker != null && g.maker.IsOpen && g.maker.First && WhatStands(g) == after, "left at the first design, it goes on there");
                g.maker.Finish();
                g.Save();
                g = StartModern(Read());
                Say(!g.Telling && !g.Making && g.fleet.yours.Count == 1 && g.hud.lessons.On, "and later it is over for good");
                AutoSave.On = false;

                // Without all that.
                var old = Read();
                (old.modern.lesson, old.modern.opening, old.modern.step) = (0, 0, 0);
                ModernWarGame.tells = true;
                StageHandoff.StoreModern(old, true);
                g = StartStage<ModernWarGame>(ModernScenePath);
                ModernWarGame.tells = null;
                Say(!g.Telling && !g.hud.lessons.On && !g.Making, "a game from before there was an opening just goes on");

                // Other islands and creatures.
                foreach (int map in new[] { 2, 4, 78731, 233193, 555 })
                {
                    g = Told(map);
                    SkipOpening(g);
                    Say(g.city.streets.all.Count == 2 && g.city.streets.all.All(s => Streets.Long(s) >= 9f && s.way.All(p => g.world.Depth(p.x, p.z) < -0.2f)), $"island {map}: two streets, {string.Join(" and ", g.city.streets.all.Select(s => $"{Streets.Long(s):0} m"))}");
                    Say(!PutsNothing(g), $"island {map}: there is room beside them for a home, a workshop and a yard");
                }
            }
            catch (System.Exception) { fails++; throw; }
            finally { ModernWarGame.tells = null; Tidy(); Debug.Log(GoalCheck + "opening: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        static bool PutsNothing(ModernWarGame g)
        {
            g.maker.Finish();
            g.Shells = 36000;
            return !(PutSomewhere(g, CityKind.Home) && PutSomewhere(g, CityKind.Workshop) && PutSomewhere(g, CityKind.Yard));
        }

        /// Check: the lessons, done one after the other as a player does, with the shells a player has; each goes on by itself.
        [MenuItem("Spork/Check Modern Lessons")]
        public static void CheckModernLessons()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(GoalCheck + "lessons: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = Told();
                SkipOpening(g);
                Ready(g); g.maker.Finish();
                var l = g.hud.lessons;
                Canvas.ForceUpdateCanvases();
                Pass(g, 0.2f);
                Say(l.On && l.Showing && l.At == ModernLessons.Lesson.Look, l.Title + ": " + l.Words);
                Say(g.hud.goals.Text == "" && !g.hud.goalBox.gameObject.activeSelf && !g.hud.goals.Marked, "the golden line waits until they are over");
                Say(!g.hud.events.Last.Contains("Street"), "and the news don't say the same: " + g.hud.events.Last);
                float began = g.Shells;
                void Next(ModernLessons.Lesson want)
                {
                    Pass(g, 0.2f);
                    Say(l.Cheering && l.Title == "Well done!", "well done");
                    Pass(g, 1.3f);
                    Say(l.At == want && !l.Cheering, $"{l.Title}: {l.Words}");
                }
                void Points(Component to, string name)
                {
                    Pass(g, 0.1f);
                    var rt = (RectTransform)to.transform;
                    var root = (RectTransform)g.hud.canvas.transform;
                    var top = (Vector2)root.InverseTransformPoint(rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.yMax))) - root.rect.center;
                    Say(l.Pointing && (l.ArrowAt - top).magnitude < 46f && l.ArrowAt.y > top.y, $"the arrow points at {name}");
                }
                g.view.wantYaw += 40f;
                Next(ModernLessons.Lesson.Pick);
                Say(l.Pointing, "the arrow points at the vehicle");
                var v = g.fleet.yours[0];
                g.orders.Click(new Ray(v.at + Vector3.up * 30f, Vector3.down));
                Next(ModernLessons.Lesson.Send);
                g.orders.Right(Down(g.city.at + Vector3.right * 9f));
                Next(ModernLessons.Lesson.Home);
                foreach (var (kind, next) in new[] { (CityKind.Home, ModernLessons.Lesson.Shop), (CityKind.Workshop, ModernLessons.Lesson.Yard), (CityKind.Yard, ModernLessons.Lesson.Second) })
                {
                    Points(g.hud.bar.buildings, "Buildings");
                    g.hud.bar.buildings.onClick.Invoke();
                    Pass(g, 0.1f);
                    Say(l.Words.Contains("Click on the " + CityBuildings.Of(kind).name.ToLowerInvariant()), l.Words);
                    Points(g.hud.bar.CardOf(kind), "its card");
                    g.hud.bar.CardOf(kind).onClick.Invoke();
                    Pass(g, 0.1f);
                    Say(g.tools.tool == CityTools.Tool.Build && l.Words.StartsWith("Click beside") && !l.Pointing, l.Words);
                    Say(PutSomewhere(g, kind), $"it is put down, {g.Shells:0} shells are left");
                    Next(next);
                }
                Pass(g, 30f);
                Say(g.city.buildings.All(b => b.Done), "the yard is finished");
                int price = g.data.modern.book.Min(d => d.Numbers().price);
                Say(g.Shells >= price, $"there is enough left for a second vehicle: {g.Shells:0} of {began:0} shells, and it costs {price}");
                Points(g.hud.bar.vehicles, "Vehicles");
                g.hud.bar.vehicles.onClick.Invoke();
                Pass(g, 0.1f);
                int which = g.data.modern.book.FindIndex(d => g.fleet.Wrong(d) == null);
                Say(which >= 0, "one of the designs can be built: " + l.Words);
                Points(g.hud.bar.PageOf(which), "its page");
                g.hud.bar.PageOf(which).onClick.Invoke();
                Pass(g, 0.2f);
                Say(l.Words.Contains("building it"), l.Words);
                for (float t = 0f; t < 60f && g.fleet.yours.Count < 2; t += 0.1f) g.Step(0.1f);
                Next(ModernLessons.Lesson.Ready);
                Pass(g, ModernLessons.ReadyFor + 1f);
                Say(!l.On && g.data.modern.lesson == 0 && g.hud.goals.Text != "", $"over, and the golden line begins: {g.hud.goals.Text} / {g.hud.goals.Way}");

                // Skipped, and gone on with.
                g = Told();
                SkipOpening(g);
                Ready(g); g.maker.Finish();
                l = g.hud.lessons;
                g.view.wantYaw += 40f;
                Pass(g, 2f);
                g.Gather();
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data));
                StageHandoff.StoreModern(data, true);
                var again = StartStage<ModernWarGame>(ModernScenePath);
                Say(again.hud.lessons.On && again.hud.lessons.At == ModernLessons.Lesson.Pick, "a saved game goes on with the same lesson");
                again.hud.lessons.End();
                Pass(again, 1f);
                Say(!again.hud.lessons.Showing && again.hud.goals.Text != "", "Enter ends them, and the golden line shows");
            }
            catch (System.Exception) { fails++; throw; }
            finally { ModernWarGame.tells = null; Tidy(); Debug.Log(GoalCheck + "lessons: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Does what the golden line says just now, and nothing else; win: how the city under its mark is won. False: it can't be done.
        static bool Obey(ModernWarGame g, System.Action<bool, string> Say, System.Action<ModernWarStage.Town> win)
        {
            var line = g.hud.goals;
            // (Only what it says: nothing here looks at anything else of the goals.)
            string w = line.Way;
            int streets = g.city.streets.all.Count;
            bool Put(CityKind k)
            {
                if (PutSomewhere(g, k)) return true;
                PullAll(g, 3);
                if (PutSomewhere(g, k)) return true;
                // (Nothing left at the square: the streets go on at their ends.)
                foreach (var s in g.city.streets.all.ToList())
                {
                    Vector3 end = s.way[s.way.Length - 1], ahead = Flat2(end - s.way[s.way.Length - 3]).normalized;
                    foreach (float turn_ in new[] { 0f, 30f, -30f, 60f, -60f })
                        if (PullStreet(g, end, end + Quaternion.Euler(0f, turn_, 0f) * ahead * 24f)) { if (PutSomewhere(g, k)) return true; break; }
                }
                foreach (var s in g.city.streets.all.ToList())
                    foreach (var p in s.way)
                        for (int i = 0; i < 16; i++)
                            if (PutBuilding(g, k, p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (i < 8 ? 6f : 9f)) == null) return true;
                return false;
            }
            if (w.StartsWith("Put down homes")) { if (!Put(CityKind.Home)) { Say(false, "no room for a home"); return false; } }
            else if (w.StartsWith("Put down workshops")) { if (!Put(CityKind.Workshop)) { Say(false, "no room for a workshop"); return false; } }
            else if (w.StartsWith("Put down a vehicle yard")) { if (!Put(CityKind.Yard)) { Say(false, "no room for a yard"); return false; } }
            else if (w.StartsWith("Pull a street to the shore")) WithHarbour(g);
            else if (w.StartsWith("Go home with H")) g.HomeKey();
            else if (w.StartsWith("Put down an airfield")) { if (!Put(CityKind.Airfield)) { Say(false, "no room for an airfield"); return false; } }
            else if (w.StartsWith("Press Vehicles"))
            {
                int kind = w.Contains("Boats") ? 1 : w.Contains("In the air") ? 2 : 0;
                g.hud.bar.OpenVehicles(kind);
                g.hud.bar.PageOf(0).onClick.Invoke();
                // (A plain page opens the maker first.)
                if (g.Making) { Ready(g); g.maker.Finish(); g.hud.bar.OpenVehicles(kind); g.hud.bar.PageOf(0).onClick.Invoke(); }
                g.hud.bar.CloseCards();
            }
            else if (line.At == ModernGoals.Goal.Ship && g.hud.shipButton.gameObject.activeSelf)
            {
                g.hud.shipButton.onClick.Invoke();
                if (g.Making) g.maker.Finish();
                if (g.Flying) { g.ending.Step(0.05f, false); for (int i = 0; i < 30; i++) g.ending.Step(0.05f, true); g.ending.goOnButton.onClick.Invoke(); }
            }
            else if (w.StartsWith("Look at another island")) g.view.LookAt(line.Where.Value, SeaCamera.CityDistance);
            else if (line.At is ModernGoals.Goal.First or ModernGoals.Goal.Power or ModernGoals.Goal.Half or ModernGoals.Goal.Whole)
            {
                // The city under the mark is won, the way it is asked for.
                var t = g.towns.all.OrderBy(x => (x.At - line.Where.Value).sqrMagnitude).First();
                if (t.Owner == 0) { Say(false, "the mark is over a city of yours: " + t.Name); return false; }
                win(t);
            }
            return true;
        }

        /// Check: somebody who does nothing but what the golden line says gets from the first home to the whole sea; it says one thing at a
        /// time, never goes back, warns, and is saved.
        [MenuItem("Spork/Check Modern Goals")]
        public static void CheckModernGoals()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(GoalCheck + "line: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = Told();
                SkipOpening(g);
                Ready(g); g.maker.Finish();
                g.hud.lessons.End();
                g.data.modern.raidIn = 99999f;
                var line = g.hud.goals;
                Say(line.At == ModernGoals.Goal.City, "a new game begins with the first step");
                var said = new List<string>();
                int step = -1, longest = 0;
                Pass(g, 1f);
                for (int turn = 0; turn < 260 && line.At != ModernGoals.Goal.Over; turn++)
                {
                    g.Shells = 120000;
                    if (line.Cheering) { Pass(g, ModernGoals.Cheer + 0.5f); continue; }
                    string now = line.Text + " / " + line.Way;
                    if (said.Count == 0 || said[said.Count - 1] != now) { said.Add(now); Debug.Log(GoalCheck + "line:   " + now + (line.Where is Vector3 at ? $" (mark at {at.x:0}, {at.z:0})" : "")); }
                    longest = Mathf.Max(longest, now.Length);
                    if (g.data.modern.step < step) Say(false, "it went back");
                    step = g.data.modern.step;
                    string w = line.Way;
                    if (!Obey(g, Say, t => g.towns.Take(t, 0, (Way)(turn % 3)))) break;
                    Finished(g);
                    Pass(g, w.Contains("being built") ? 5f : 1f);
                }
                Say(line.At == ModernGoals.Goal.Over && g.towns.all.All(t => t.Owner == 0), $"whoever follows it gets to the whole sea: {g.towns.Held.Count()} of {g.towns.all.Count} cities");
                var steps = said.Select(s => s.Split('/')[0].Split(':')[0].Trim()).Distinct().ToList();
                Say(steps.SequenceEqual(new[] { "A working city", "Across the water", "Win your first city", "In the air", "Four cities", "Half the sea", "The whole sea", "The great ship" }), "one step after the other: " + string.Join(", ", steps));
                Say(longest < 110, $"and it is short: at most {longest} letters");
                Pass(g, 4f);
                Say(line.Text.StartsWith("The whole sea is yours"), line.Text + " " + line.Way);
                Pass(g, ModernGoals.LastFor + 1f);
                Say(line.Text == "" && !g.hud.goalBox.gameObject.activeSelf, "then it is quiet");
                g.Gather();
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data));
                StageHandoff.StoreModern(data, true);
                var again = StartStage<ModernWarGame>(ModernScenePath);
                Pass(again, 1f);
                Say(again.hud.goals.At == ModernGoals.Goal.Over && again.hud.goals.Text == "", "it is over in a saved game, too");

                // An older game: what is done already is passed over, without a word.
                var old = WithYard(4);
                for (int i = 0; i < 2; i++) PutSomewhere(old, CityKind.Workshop);
                foreach (int i in new[] { 0, 1 }) old.fleet.Add(old.data.modern.book[i], old.fleet.ways.On(old.city.isle).Snap(old.city.at + Vector3.back * (12f + 5f * i), 0), 0f, 0);
                Finished(old);
                old.Gather();
                data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(old.data));
                data.modern.step = 0;
                StageHandoff.StoreModern(data, true);
                g = StartStage<ModernWarGame>(ModernScenePath);
                Pass(g, 1f);
                Say(g.hud.goals.At == ModernGoals.Goal.Water && !g.hud.goals.Cheering && !g.hud.lessons.On, "an older game with a working city goes on from there: " + g.hud.goals.Text + " / " + g.hud.goals.Way);

                // Attacked.
                var foe = g.civs.all.Find(c => c.war);
                g.fleet.Add(Design.First(Color.red), g.fleet.ways.On(g.city.isle).Snap(g.city.at + Vector3.right * 40f, 0), 270f, foe.id);
                Pass(g, 1f);
                Say(g.hud.goals.Danger && g.hud.goals.Text.Contains("attacked"), "it warns: " + g.hud.goals.Text);
                foreach (var x in g.fleet.others.Where(x => !x.guard).ToList()) x.strength = 0f;
                Pass(g, 2f);
                Say(!g.hud.goals.Danger && g.hud.goals.Text == "Across the water", "and goes on afterwards");
                g.map.Open();
                Pass(g, 0.2f);
                Say(!g.hud.goalBox.gameObject.activeSelf, "over the map it is hidden");
                g.map.Close();
            }
            catch (System.Exception) { fails++; throw; }
            finally { ModernWarGame.tells = null; Tidy(); Debug.Log(GoalCheck + "line: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// All cities but the last few are yours (or already nobody's trouble).
        static ModernWarGame AlmostAll(int left)
        {
            var g = OpenModernStage(1, false);
            g.data.modern.raidIn = 99999f;
            g.data.modern.band = 2;
            foreach (var t in g.towns.all.Where(t => t.Owner != 0).OrderBy(t => t.rank).Take(g.towns.all.Count - 1 - left).ToList()) { g.towns.Take(t, 0, Way.Trade); }
            foreach (var c in g.civs.all) (c.war, c.truce) = (false, 0f);
            foreach (var c in g.civs.all) c.mind.Clear();
            Pass(g, 1f);
            return g;
        }

        /// Check: when only three cities are left, those who like you join, the others band together, and one more is enough.
        [MenuItem("Spork/Check Last Cities")]
        public static void CheckLastCities()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(GoalCheck + "last: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                int Theirs(ModernWarGame x) => x.towns.all.Count(t => t.Owner != 0);
                var g = AlmostAll(4);
                g.data.modern.band = 0;
                foreach (var c in g.civs.all) c.Remember(Deed.City, 2f);
                Pass(g, 2f);
                Say(Theirs(g) == 4 && g.data.modern.band == 0, "with four left nothing happens yet");
                var first = g.towns.all.First(t => t.Owner != 0);
                g.towns.Take(first, 0, Way.Force);
                Pass(g, 1.5f);
                Say(Theirs(g) == 3 && g.data.modern.band == 1 && g.civs.Band.Count == 3, $"with three left they band together: {string.Join(", ", g.civs.Band.Select(c => c.Name))}");
                Say(g.hud.events.Last.Contains("banded together"), g.hud.events.Last);
                Say(g.civs.Band.All(c => g.civs.Band.All(o => o == c || c.Likes(o.id))) && g.civs.minds.resting, "they are friends now, and stay where they are");
                Pass(g, 3f);
                Say(g.hud.goals.Way.Contains("all give up") || g.hud.goals.At < ModernGoals.Goal.First, g.hud.goals.Text + " / " + g.hud.goals.Way);
                // A long time: nobody founds or takes anything.
                foreach (var c in g.civs.all) c.shells = 900f;
                for (int i = 0; i < 1500; i++) g.civs.minds.Step(1f);
                Say(Theirs(g) == 3, "in 25 minutes nothing of theirs changes");
                g.Gather();
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data));
                foreach (Way way in new[] { Way.Force, Way.Trade })
                {
                    StageHandoff.StoreModern(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), true);
                    g = StartStage<ModernWarGame>(ModernScenePath);
                    Pass(g, 1f);
                    Say(Theirs(g) == 3 && g.data.modern.band == 1 && g.civs.minds.resting, "a saved game goes on with it");
                    g.towns.Take(g.towns.all.First(t => t.Owner != 0), 0, way);
                    Pass(g, 1.5f);
                    Say(Theirs(g) == 0 && g.data.modern.band == 2 && g.hud.events.Last != "", $"one is won by {way}, and all give up: the sea is yours");
                }

                // Those who like you don't wait.
                g = AlmostAll(3);
                g.data.modern.band = 0;
                var left = g.civs.all.Where(c => g.civs.Cities(c.id) > 0).ToList();
                foreach (var c in left) c.mind.Clear();
                left[0].Remember(Deed.City, 2f);
                foreach (var c in left.Skip(1)) c.Remember(Deed.Gifts, 40f);
                Pass(g, 1.5f);
                Say(g.civs.Cities(left[0].id) == 1 && left.Skip(1).All(c => g.civs.Cities(c.id) == 0) && g.data.modern.band == 1, $"two who like you join, the {left[0].Name} are the last ones");
                Say(Theirs(g) == 1, g.hud.events.Last);
                foreach (var c in left.Skip(1)) Say(g.towns.all.Any(t => t.place.with == c.id), $"the flag of the {c.Name} flies beside yours");

                // A beginner with few cities isn't meant.
                g = OpenModernStage(1, false);
                Pass(g, 2f);
                Say(g.data.modern.band == 0, "at the beginning nobody thinks of it");
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(GoalCheck + "last: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Pictures of the opening, a few of each scene.
        public static void RenderOpening()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = Told(1);
                UiKit.CaptureWith(g.opening.canvas, g.cam);
                var sky = Object.FindAnyObjectByType<SkyLight>();
                var marks = new Dictionary<ModernOpening.Shot, float[]>
                {
                    [ModernOpening.Shot.Wheel] = new[] { 0.95f, 2.3f, 4.6f }, [ModernOpening.Shot.Kettle] = new[] { 0.7f, 2f, 3.4f }, [ModernOpening.Shot.Cart] = new[] { 0.8f, 2.3f, 3.2f, 3.6f, 3.8f, 3.9f, 4f, 4.1f, 4.2f, 4.4f, 4.9f },
                    [ModernOpening.Shot.Years] = new[] { 0.5f, 2f, 3.6f, 5f, 7.2f }, [ModernOpening.Shot.Lights] = new[] { 0.9f, 2.6f, 5.6f }, [ModernOpening.Shot.Chief] = new[] { 0.8f, 2.4f, 3.9f }
                };
                var taken = new HashSet<string>();
                while (g.Telling)
                {
                    var o = g.opening;
                    foreach (float at in marks[o.shot])
                    {
                        string name = $"opening-{(int)o.shot}{o.shot}-{at:0.0}";
                        if (o.clock < at || !taken.Add(name)) continue;
                        if (sky != null) sky.Whole();
                        for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, name + ".png"));
                    }
                    o.Step(1f / 30f, false);
                }
                g.Step(0.05f);
                UiKit.CaptureWith(g.maker.canvas, g.cam);
                for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, "opening-7maker.png"));
                Debug.Log("[Spork] opening pictures done");
            }
            finally { ModernWarGame.tells = null; Tidy(); }
        }

        /// Pictures of the lessons, the golden line and the last few.
        public static void RenderGoals()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = Told(1);
                SkipOpening(g);
                Ready(g); g.maker.Finish();
                var sky = Object.FindAnyObjectByType<SkyLight>();
                UiKit.CaptureWith(g.hud.canvas, g.cam);
                void Shot(string name)
                {
                    Canvas.ForceUpdateCanvases();
                    Pass(g, 0.2f);
                    UiKit.CaptureWith(g.hud.canvas, g.cam);
                    if (sky != null) sky.Whole();
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, "goals-" + name + ".png"));
                }
                g.data.modern.raidIn = 99999f;
                Pass(g, 3f);
                Shot("lesson-look");
                g.view.wantYaw += 30f;
                Pass(g, 2f);
                Shot("lesson-pick");
                g.orders.picked.Add(g.fleet.yours[0]);
                Pass(g, 1.6f);
                g.orders.SendTo(g.city.at + Vector3.right * 9f);
                Pass(g, 2f);
                g.hud.bar.OpenBuildings();
                Shot("lesson-home");
                g.hud.bar.CloseCards();
                g.hud.lessons.End();
                Pass(g, 1f);
                Shot("line-city");
                g.Shells = 120000;
                PullAll(g, 4);
                for (int i = 0; i < 3; i++) PutSomewhere(g, CityKind.Home);
                for (int i = 0; i < 2; i++) PutSomewhere(g, CityKind.Workshop);
                PutSomewhere(g, CityKind.Yard);
                Finished(g);
                g.fleet.Add(g.data.modern.book[1], g.fleet.ways.On(g.city.isle).Snap(g.city.at + Vector3.back * 12f, 0), 0f, 0);
                Pass(g, 0.6f);
                Shot("line-done");
                Pass(g, 4f);
                g.view.LookAt(g.hud.goals.Where ?? g.city.at, 90f);
                Pass(g, 2f);
                Shot("line-water");
                WithHarbour(g);
                g.fleet.Add(g.data.modern.boats[0], g.fleet.ways.Afloat(g.city.at), 0f, 0);
                Pass(g, 1f);
                g.view.LookAt(g.city.at, 620f);
                Pass(g, 2f);
                Shot("line-island");
                g.view.LookAt(g.hud.goals.Where ?? g.city.at, 75f);
                Pass(g, 6f);
                g.view.LookAt(g.hud.goals.Where ?? g.city.at, 85f);
                Pass(g, 2f);
                Shot("line-first");
                Debug.Log("[Spork] goal pictures done");
            }
            finally { ModernWarGame.tells = null; Tidy(); }
        }

        public static void RenderGoalPreviews() { RenderOpening(); RenderGoals(); }
    }
}

using System.Collections.Generic;
using System.Linq;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The whole modern war stage in one go, played by somebody who does nothing but what the golden line at the top says; and the styles of the twelve peoples.
    public static partial class SporkBuilder
    {
        /// Check: the whole stage, every city taken by force, with vehicles and a great ship of one's own.
        [MenuItem("Spork/Check Modern Whole (Force)")]
        public static void CheckModernWholeForce() => PlayModern("by force", Way.Force, true);

        /// Check: the whole stage, every city bought or joined, with vehicles and a great ship of one's own.
        [MenuItem("Spork/Check Modern Whole (Peace)")]
        public static void CheckModernWholePeace() => PlayModern("by trade and friendship", Way.Trade, true);

        /// Check: the whole stage with nothing but the finished designs, now this way, now that.
        [MenuItem("Spork/Check Modern Whole (Ready-made)")]
        public static void CheckModernWholeReady() => PlayModern("with the finished designs", null, false);

        /// From the end of the first war to the last card. The game is closed after every step, and goes on with Continue on the main menu.
        static void PlayModern(string name, Way? how, bool own)
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(GoalCheck + "whole, " + name + ": " + (ok ? "ok    " : "WRONG ") + what); }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = true;
                var d = WarStageGame.OnItsOwn(1);
                d.war.ended = true;
                StageHandoff.StoreModern(d, false);
                ModernWarGame.tells = true;
                var g = StartStage<ModernWarGame>(ModernScenePath);
                Say(g.Telling, "after the first war comes the opening");
                SkipOpening(g);
                if (g.Making) { Ready(g); g.maker.Finish(); }
                g.hud.lessons.End();
                if (own)
                {
                    g.data.modern.book.Insert(0, Made("Wobbler", Color.magenta, 1, "tracks", "net"));
                    var boat = JsonUtility.FromJson<Design>(JsonUtility.ToJson(g.data.modern.boats[0]));
                    boat.name = "Paddler";
                    g.data.modern.boats.Insert(0, boat);
                }
                int step = g.data.modern.step, doors = 0, fought = 0;
                var won = new List<Way>();
                float played = 0f;

                // The city under the mark, really won: the first of each step with vehicles that land there and fight; or with what it costs.
                void Win(ModernWarStage.Town t)
                {
                    var way = how ?? (Way)(won.Count % 3);
                    var c = g.civs.Of(t.Owner);
                    if (way == Way.Force)
                    {
                        if (fought == 0 || g.data.modern.step == (int)ModernGoals.Goal.Half && fought == 1)
                        {
                            fought++;
                            var many = LandAt(g, t, 8 + t.rank);
                            float took = Storm(g, t, many);
                            played += took;
                            Say(t.Owner == 0, $"{t.Name} is taken in {took:0} s, {many.Count(v => v.Alive)} of {many.Count} vehicles are left");
                            foreach (var v in many.Where(v => v.Alive).ToList()) g.fleet.Remove(v);
                            if (t.Owner != 0) g.towns.Take(t, 0, Way.Force);
                        }
                        else { g.civs.Declare(t.Owner, true); g.towns.Take(t, 0, Way.Force); }
                    }
                    else
                    {
                        if (c.war) { g.Shells = 120000; if (!g.civs.MakePeace(c)) Say(false, "no peace with the " + c.Name + ": " + g.civs.WhyNoPeace(c)); }
                        t.trips = Winning.Trips(c);
                        bool bought = way == Way.Trade && g.civs.WhyNotSold(t) == null && g.civs.Buy(t);
                        if (!bought)
                        {
                            way = Way.Friendship;
                            for (int i = 0; i < 12 && !g.civs.WouldJoin(c); i++) { c.Remember(Deed.Gifts, 6f); c.Remember(Deed.Trade, 6f); c.Remember(Deed.Songs, 6f); if (i % 4 == 1) c.Remember(Deed.Feast); foreach (var m in c.mind) if (m.much < 0f) m.much *= 0.5f; }
                            if (!g.civs.Join(c)) Say(false, $"the {c.Name} don't join (mood {c.Mood:0.00})");
                        }
                    }
                    won.Add(way);
                }

                bool card = false;
                for (int turn = 0; turn < 320 && !card; turn++)
                {
                    var line = g.hud.goals;
                    g.Shells = 120000;
                    g.data.modern.raidIn = 99999f;
                    if (line.Cheering) { Pass(g, ModernGoals.Cheer + 0.5f); played += ModernGoals.Cheer; }
                    else
                    {
                        bool ending = line.At == ModernGoals.Goal.Ship && g.hud.shipButton.gameObject.activeSelf;
                        string w = line.Way;
                        if (ending && w.StartsWith("Your ship is ready")) card = Lifts(g, Say);
                        else if (!Obey(g, Say, Win)) break;
                        if (!card) Finished(g);
                        Pass(g, w.Contains("being built") ? 5f : 1f);
                        played += 1f;
                    }
                    if (g.data.modern.step < step) Say(false, "it went back");
                    if (g.data.modern.step == step && !card) continue;
                    step = g.data.modern.step;

                    // Close the game, and Continue.
                    if (!g.Save()) { Say(false, "it can't be saved at step " + step); break; }
                    int held = g.towns.Held.Count(), houses = g.city.buildings.Count;
                    float shells = g.Shells;
                    string says = g.hud.goals.Text;
                    var (scene, _) = PressContinue();
                    g = StartStage<ModernWarGame>(ModernScenePath);
                    doors++;
                    bool same = scene == StageHandoff.ModernScene && !g.Telling && !g.Making && g.towns.Held.Count() == held && g.city.buildings.Count == houses && Mathf.Abs(g.Shells - shells) < 1f && g.data.modern.step == step;
                    Pass(g, 0.5f);
                    Say(same, $"closed and continued at \"{says}\": {held} cities, {houses} buildings, {shells:0} shells");
                }
                Say(card, "the great ship lifts off, and the last card is there");
                Say(g.towns.all.All(t => t.Owner == 0) && doors >= 7, $"the whole sea is yours: {g.towns.all.Count} cities; the game was closed {doors} times");
                Pass(g, 3f);
                Say(!g.Flying && !g.Telling, "continued after the ending, it doesn't come again: one plays on");
                Say(how != Way.Trade || won.All(x => x != Way.Force) && g.towns.all.All(t => t.place.won != 1), "won: " + string.Join(", ", won.GroupBy(x => x).Select(x => $"{x.Count()} by {x.Key}")));
                if (!own) Say(g.data.modern.book.Count == 3 && g.data.modern.boats.Count == 3, "and nothing was ever designed");
            }
            catch (System.Exception) { fails++; throw; }
            finally { AutoSave.On = false; ModernWarGame.tells = null; Tidy(); Debug.Log(GoalCheck + "whole, " + name + ": " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Presses the button of the finished ship, and sees the ending through to its card (a held key skips the flight).
        static bool Lifts(ModernWarGame g, System.Action<bool, string> Say)
        {
            g.hud.shipButton.onClick.Invoke();
            if (!g.Flying) { Say(false, "it doesn't lift off"); return false; }
            g.ending.Step(0.05f, false);
            for (int i = 0; i < 60 && !g.ending.CardShowing; i++) g.ending.Step(0.05f, true);
            bool there = g.ending.CardShowing;
            g.ending.goOnButton.onClick.Invoke();
            return there;
        }

        /// Check: each of the twelve peoples builds in its own way. Every house stands on the ground, keeps to its place, and is no heavier than it may
        /// be; no two are alike; the lamps are as high as their light; and in the sea every city has its streets, its lamps and its statue.
        [MenuItem("Spork/Check Civ Styles")]
        public static void CheckCivStyles()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] styles: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var colours = new CityBuildings.Colours { main = Color.red, second = Color.blue, walls = Color.white, accent = Color.yellow };
                var seen = new HashSet<string>();
                const float s = 2f, deep = 1.4f;
                for (int k = 0; k < CivStyles.Count; k++)
                {
                    var style = (CivStyles.Style)k;
                    float far = 0f, low = 0f, high = 0f;
                    int most = 0;
                    bool grounded = true;
                    for (int look = 0; look < CivStyles.Looks; look++)
                    {
                        var w = new Works();
                        CivStyles.House(w, style, look, s, deep, colours);
                        var m = w.Build("check");
                        var v = m.vertices;
                        far = Mathf.Max(far, v.Max(p => new Vector2(p.x, p.z).magnitude) / s);
                        (low, high) = (m.bounds.min.y, Mathf.Max(high, m.bounds.max.y / s));
                        grounded &= low < -deep + 0.35f;
                        most = Mathf.Max(most, v.Length);
                        if (!seen.Add($"{v.Length} {m.bounds.size} {v.Aggregate(0f, (sum, p) => sum + p.x * p.y + p.z * p.z)}")) Debug.Log($"[Spork] styles: NOTE  {style} {look} is like another one");
                        Object.DestroyImmediate(m);
                    }
                    var h = new Works();
                    CivStyles.Hall(h, style, deep, colours);
                    var hall = h.Build("check");
                    float hallFar = hall.vertices.Max(p => new Vector2(p.x, p.z).magnitude);
                    int hallMost = hall.vertexCount;
                    float hallHigh = hall.bounds.max.y;
                    Object.DestroyImmediate(hall);
                    var l = new Works();
                    float light = CivStyles.Lamp(l, style, Vector3.zero, colours, 0f);
                    var lamp = l.Build("check");
                    float lampTop = lamp.bounds.max.y;
                    Object.DestroyImmediate(lamp);
                    Say(grounded && far < 1.75f && high > 1f && high < 4.5f && most < 5000, $"{style}: its houses stand on the ground, reach {far:0.00} times their size, are up to {high:0.0} times as high, and have at most {most} corners");
                    Say(hallFar < 6.2f && hallHigh > CivStyles.Top && hallMost < 24000, $"{style}: its hall reaches {hallFar:0.0} m, is {hallHigh:0.0} m high with the pole, and has {hallMost} corners");
                    Say(light > 1.5f && light < lampTop && lampTop < 3.2f, $"{style}: its lamp is {lampTop:0.0} m high, with the light at {light:0.0}");
                }
                Say(seen.Count == CivStyles.Count * CivStyles.Looks, $"{seen.Count} houses, no two alike");
                Say(Enumerable.Range(1, 12).Select(CivStyles.Of).Distinct().Count() == 12, "twelve peoples, twelve styles");

                foreach (int map in new[] { 1, 4 })
                {
                    var g = OpenModernStage(map, false);
                    var theirs = g.pretend.cities.Where(c => !c.real && !c.empty).ToList();
                    var isles = theirs.Select(c => g.world.islands[c.isle]).ToList();
                    Say(theirs.Count == 12 && theirs.All(c => c.houses.Count >= 6), $"map {map}: {theirs.Count} cities with {theirs.Min(c => c.houses.Count)} to {theirs.Max(c => c.houses.Count)} houses");
                    Say(theirs.All(c => c.lamps.Count >= 4 && c.things.Count >= 1), $"map {map}: each has lamps ({theirs.Min(c => c.lamps.Count)} or more) and something round its square ({theirs.Min(c => c.things.Count)} or more)");
                    int close = theirs.Sum(c => c.houses.Skip(1).Count(a => c.houses.Any(b => a != b && Flat(a, b) < 1.6f)));
                    Say(close == 0, $"map {map}: no house stands in another");
                    var one = theirs[0];
                    g.LookAt(one.at, 40f);
                    Pass(g, 3f);
                    Say(one.statue != null && one.statue.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount > 100, $"map {map}: their creature stands on the square of {one.called}");
                }
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log("[Spork] styles check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }
    }
}

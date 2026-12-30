using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.ModernWarStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The checks and pictures of the way into the modern war stage, of your city there, and of saving it.
    public static partial class SporkBuilder
    {
        const string DayCheck = "[Spork] modern ";

        /// The books are left as a player finds them, with plain pages.
        static bool plainBooks;

        /// Most checks need something to build: the plain first pages make way for the finished designs.
        static void Fill(ModernWarGame g)
        {
            var m = g.data.modern;
            for (int k = 0; k < 3; k++)
                if (m.Book(k).Count == 1 && JsonUtility.ToJson(m.Book(k)[0]) == JsonUtility.ToJson(Design.Plain(k, g.Colour))) { m.Book(k).Clear(); m.Book(k).AddRange(Design.StartersOf(k, g.Colour)); }
            foreach (var h in m.houses)
                if (h.pages.Count == 1 && h.pages[0].Missing() != null) h.pages[0] = HouseDesign.Starter((CityKind)h.kind, g.Colour);
        }

        /// Check: every page begins with a plain body, there are eight bodies to choose from for everything, what everything costs, and
        /// that an older game gets all this and keeps what its player has made.
        [MenuItem("Spork/Check Plain Designs")]
        public static void CheckPlainDesigns()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(DayCheck + "plain designs: " + (ok ? "ok    " : "WRONG ") + what); }
            plainBooks = true;
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                var m = g.data.modern;
                for (int k = 0; k < 3; k++) Say(m.Book(k).Count == 1 && m.Book(k)[0].parts.Count == 0 && m.Book(k)[0].body == 0, $"the {(k == 0 ? "vehicles" : k == 1 ? "boats" : "aircraft")} begin with one plain {m.Book(k)[0].Body.name}, which still needs {m.Book(k)[0].Missing()}");
                foreach (var k in HouseDesign.Kinds) Say(m.House(k).pages.Count == 1 && m.House(k).pages[0].parts.Count == 1 && m.House(k).pages[0].Missing() == "a door" && Holds(m.House(k).pages[0]) == null, $"the {k} begins with one plain room. {Holds(m.House(k).pages[0])}");
                // (Windows and the like are the same parts in all four makers.)
                var ids = Enumerable.Range(0, DesignParts.Kinds).SelectMany(k => DesignParts.AllOf(k)).Distinct().Select(p => p.id).ToList();
                Say(ids.Distinct().Count() == ids.Count, $"each of the {ids.Count} parts has a name of its own");
                Say(Enumerable.Range(0, DesignParts.Kinds).All(k => DesignParts.BodiesOf(k).Length == 8), "there are eight bodies of each kind");
                for (int k = 0; k < 3; k++)
                {
                    g.OpenMaker(0, k);
                    g.Step(0.05f);
                    var maker = g.maker;
                    var shelves = maker.folderButtons.Where(b => b.gameObject.activeSelf).Select(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text).ToList();
                    Say(maker.Design.parts.Count == 0 && maker.Design.body == 0 && shelves[0] == "Blocks" && shelves.Contains("Paint"), "the maker opens with the bodies: " + string.Join(", ", shelves));
                    var have = DesignParts.BodiesOf(k).Where(g.Has).ToList();
                    Say(have.Count == (k == 2 ? 6 : 8) && have.All(b => maker.Put(b) && maker.Design.Body == b) && DesignParts.BodiesOf(k).Except(have).All(b => !maker.Put(b)), $"{have.Count} can be put on: " + string.Join(", ", have.Select(b => b.name)));
                    maker.Put(DesignParts.BodiesOf(k)[0]);
                    var seen = new HashSet<int>();
                    bool whole = true;
                    for (int i = 0; i < 60; i++) { maker.Surprise(); seen.Add(maker.Design.body); whole &= maker.Design.Missing() == null; }
                    Say(whole && seen.Count > 3 && seen.All(b => g.Has(DesignParts.BodiesOf(k)[b])), $"60 surprises have {seen.Count} different bodies");
                    maker.Choose(1);
                    Say(m.Book(k).Count == 2 && maker.Design.parts.Count == 0, "a new page is plain, too");
                    g.Escape();
                    g.Step(0.05f);
                }
                g.OpenHouseMaker(CityKind.Home);
                g.houseMaker.Choose(2);
                g.Step(0.05f);
                Say(g.houseMaker.Design.parts.Count == 1, "a new page for homes is one plain room: " + g.houseMaker.Tip);
                Say(g.houseMaker.Put(HouseParts.Of("h-door")) && g.houseMaker.Design.Missing() == null, "with a door it can be built");
                g.Escape();
                var starters = new[] { 0, 1, 2 }.SelectMany(k => Design.StartersOf(k, Color.red)).ToList();
                Say(starters.All(d => d.Numbers().price == (d.kind == 0 ? 2000 : d.kind == 1 ? 2500 : 5000)), "vehicles cost 2000, boats 2500 and aircraft 5000, whatever is on them");
                Say(CityBuildings.Shown.Append(CityKind.Hall).All(k => HouseDesign.Price(k) is 250 or 500 or 1000), "buildings: " + string.Join(", ", CityBuildings.Shown.Append(CityKind.Hall).Select(k => $"{k} {HouseDesign.Price(k)}")));

                // An older game.
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data));
                m = data.modern;
                (m.version, m.shells) = (1, 200f);
                for (int k = 0; k < 3; k++) { m.Book(k).Clear(); m.Book(k).AddRange(Design.StartersOf(k, g.Colour)); }
                m.book[1].main = Color.magenta;
                m.book.Add(Made("Mine", Color.cyan, 1, "wheels", "ram"));
                // (From when there were eyes to put on.)
                foreach (var (k, id) in new[] { (0, "eyes"), (1, "boat-eyes"), (2, "air-eyes") }) m.Book(k)[0].parts.Add(new DesignPart { id = id, along = 0.86f, turn = 44f });
                m.book[m.book.Count - 1].parts.Add(new DesignPart { id = "eyes", along = 0.86f, turn = 44f });
                m.houses.Clear();
                foreach (var k in HouseDesign.Kinds) m.houses.Add(new HouseBook { kind = (int)k, chosen = k == CityKind.Tower ? 1 : 0, pages = { HouseDesign.Starter(k, g.Colour) } });
                StageHandoff.StoreModern(data, true);
                g = StartStage<ModernWarGame>(ModernScenePath);
                m = g.data.modern;
                Say(m.version == ModernSave.Now && Mathf.Abs(m.shells - 8000f) < 200f, $"an older game goes on: 200 shells are {m.shells:0} now");
                Say(m.book.Count == 2 && m.book[0].main == Color.magenta && m.book[1].name == "Mine" && m.book[1].body == 1 && m.boats.Count == 1 && m.boats[0].parts.Count == 0, "what its player made is still there, and only the untouched pages are gone: " + string.Join(", ", m.book.Concat(m.boats).Select(d => d.name)));
                Say(m.House(CityKind.Home).pages[0].parts.Count == 1 && m.House(CityKind.Tower).Chosen != null, "and what is being built from stays as it is");
                Say(m.book.Concat(m.boats).Concat(m.aircraft).All(d => d.parts.All(p => p.Def != null)) && m.book[1].parts.Count == 2, "the eyes that were on old designs are gone, and everything else is still on them");
                Say(!Enumerable.Range(0, DesignParts.Kinds).SelectMany(k => DesignParts.AllOf(k)).Any(p => p.Model == "eyes"), "there are no eyes on any shelf");
            }
            catch (System.Exception) { fails++; throw; }
            finally { plainBooks = false; Tidy(); Debug.Log(DayCheck + "plain designs check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Pictures of the makers and of the cards at the bottom as a new player finds them.
        public static void RenderPlainDesigns()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            plainBooks = true;
            try
            {
                var g = OpenModernStage(1, false);
                g.Shells = 12345;
                PullAll(g, 6);
                foreach (var k in new[] { CityKind.Workshop, CityKind.Yard, CityKind.Home }) PutSomewhere(g, k);
                Pass(g, 40f);
                void Shot(string name, Canvas canvas) { g.Step(0.2f); UiKit.CaptureWith(canvas, g.cam); for (int i = 0; i < 6; i++) Render(g.cam, Path.Combine(outDir, "plain-" + name + ".png")); }
                for (int k = 0; k < 3; k++) { g.OpenMaker(0, k); g.Step(1f); Shot("maker-" + k, g.maker.canvas); g.Escape(); g.Step(0.1f); }
                g.OpenHouseMaker(CityKind.Home); g.houseMaker.Choose(1); g.Step(1f); Shot("house", g.houseMaker.canvas); g.Escape(); g.Step(0.1f);
                g.hud.bar.OpenVehicles(0);
                Shot("cards-vehicles", g.hud.canvas);
                g.hud.bar.OpenBuildings();
                Shot("cards-buildings", g.hud.canvas);
            }
            finally { plainBooks = false; Tidy(); }
        }

        /// The stage with a real game in it, that is saved.
        static ModernWarGame StartModern(SaveData d)
        {
            StageHandoff.StoreModern(d, false);
            return StartStage<ModernWarGame>(ModernScenePath);
        }

        static Vector3 Round(ModernWarGame g, float turn, float far) => g.Here.streets.On(g.Here.at + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far);

        static Ray Down(Vector3 p) => new Ray(p + Vector3.up * 60f, Vector3.down);

        /// Pulls a street with the mouse, as a player does. Gives back whether it was laid.
        static bool PullStreet(ModernWarGame g, Vector3 from, Vector3 to)
        {
            int had = g.Here.streets.all.Count;
            g.tools.Pick(CityTools.Tool.Street);
            g.tools.Point(from, Down(from));
            g.tools.Press();
            for (int i = 1; i <= 4; i++) { var p = Vector3.Lerp(from, to, i / 4f); g.tools.Point(p, Down(p)); }
            g.tools.Release();
            return g.Here.streets.all.Count > had;
        }

        /// Puts a building near there with the mouse, or says why not.
        static string PutBuilding(ModernWarGame g, CityKind kind, Vector3 near)
        {
            int had = g.Here.buildings.Count;
            g.tools.Pick(CityTools.Tool.Build, kind);
            g.tools.Point(near, Down(near));
            string wrong = g.tools.wrong;
            g.tools.Press();
            g.tools.Cancel();
            return g.Here.buildings.Count > had ? null : wrong ?? "nothing happened";
        }

        /// The first place along the streets where it can stand (not near a home, if quiet).
        static bool PutSomewhere(ModernWarGame g, CityKind kind, float awayFromHomes = 0f)
        {
            foreach (var s in g.Here.streets.all)
                for (int i = 2; i < s.way.Length; i += 2)
                    foreach (float side in new[] { 1f, -1f })
                    {
                        var p = s.way[i] + Vector3.Cross(Vector3.up, s.way[i] - s.way[i - 1]).normalized * side * 5f;
                        var (at, _, wrong) = g.Here.Snap(kind, p);
                        if (wrong != null || g.Here.buildings.Any(b => b.kind == CityKind.Home && (b.at - at).magnitude < awayFromHomes)) continue;
                        if (PutBuilding(g, kind, p) == null) return true;
                    }
            return false;
        }

        /// Pulls straight streets out of the square wherever there is room.
        static int PullAll(ModernWarGame g, int most)
        {
            int n = 0;
            for (float turn = 0f; turn < 360f && n < most; turn += 12f)
                foreach (float far in new[] { 38f, 30f, 24f }) if (PullStreet(g, Round(g, turn, Streets.Square - 1f), Round(g, turn + 8f, far))) { n++; break; }
            return n;
        }

        static void Pass(ModernWarGame g, float secs, float dt = 0.1f) { for (float t = 0f; t < secs; t += dt) g.Step(dt); }

        /// Check: the way in. The war's last card and its pause panel lead here with the whole game, Continue does from then on, and
        /// games from before there was such a stage still open.
        [MenuItem("Spork/Check Modern Start")]
        public static void CheckModernStart()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(DayCheck + "start: " + (ok ? "ok    " : "WRONG ") + what); }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = true;
                StageHandoff.TakeModern();
                var war = OpenOutside(null, 0, AllWon(2));
                // (As if it had been played, not opened for a check.)
                war.trial = false;
                var later = war.pause.more[war.pause.more.Count - 1];
                war.pause.Open();
                Say(later.name == "Many years later" && !later.gameObject.activeSelf, "before the ending the pause panel says nothing of it");
                war.pause.Close();
                war.TellEnd();
                var s = war.story;
                s.Step(0.05f, false);
                for (float t = 0f; t < 1.6f && !s.CardShowing; t += 0.05f) s.Step(0.05f, true);
                Say(s.CardShowing && war.data.war.ended && s.laterButton.transform.GetSiblingIndex() < s.goOnButton.transform.GetSiblingIndex(), "the last card has the button first: " + s.about.text.Replace("\n", " / "));
                MainMenu.LastLoad = null;
                s.laterButton.onClick.Invoke();
                var (d, trial) = StageHandoff.TakeModern();
                Say(MainMenu.LastLoad == StageHandoff.ModernScene && d != null && !trial && d.stage == StageHandoff.ModernScene && d.map == war.data.map && d.creature.name == war.data.creature.name && d.war.ended, "it leads here, with the whole game");
                s.goOnButton.onClick.Invoke();
                war.Step(0.05f);
                war.pause.Open();
                Say(later.gameObject.activeInHierarchy, "after the ending the pause panel has the button, too");
                Say(war.pause.more.All(b => !b.gameObject.activeSelf || ((RectTransform)b.transform).offsetMin.y > -((RectTransform)b.transform.parent).rect.height + 50f), "and it is on the panel");
                MainMenu.LastLoad = null;
                later.onClick.Invoke();
                (d, trial) = StageHandoff.TakeModern();
                Say(MainMenu.LastLoad == StageHandoff.ModernScene && d != null && !trial && !war.Paused, "and it leads here");

                // Only shown with the test word: nothing is saved here, either.
                war = OpenOutside();
                foreach (char c in WarStageGame.EndCode) war.TypeForCheck(c);
                s = war.story;
                s.Step(0.05f, false);
                for (float t = 0f; t < 1.6f && !s.CardShowing; t += 0.05f) s.Step(0.05f, true);
                s.laterButton.onClick.Invoke();
                Say(StageHandoff.TakeModern().trial, "an ending that was only shown leads to a stage that is only shown");

                // Beginning, saving, and Continue.
                d.war.shells = 40;
                d.modern = null;
                File.Delete(SaveGame.FilePath);
                var g = StartModern(d);
                Say(!g.trial && g.data.modern.version == ModernSave.Now && g.city.Hall != null && g.city.Count(CityKind.Hut) == 3 && Mathf.Abs(g.Shells - ModernSave.Start - 40 * ModernSave.Worth) < 1f + g.ShellsASecond() * 2f, $"a city begins: a hall, {g.city.Count(CityKind.Hut)} old huts, {g.Shells:0} shells (40 from the war)");
                Say(g.pause.saveButton.interactable, "it can be saved");
                Pass(g, 6f);
                var read = SaveGame.Read();
                Say(read != null && read.stage == StageHandoff.ModernScene && read.modern.cities.Count == 1, "after a few seconds it is saved by itself");
                Say(SaveGame.Describe(read).Contains("Modern war stage") && SaveGame.Describe(read).StartsWith(d.creature.name), "the menu says: " + SaveGame.Describe(read).Replace("\n", " / "));
                var (scene, words) = PressContinue();
                Say(scene == StageHandoff.ModernScene, "Continue leads here: " + words.Replace("\n", " / "));
                g = StartStage<ModernWarGame>(ModernScenePath);
                Say(!g.trial && g.city.buildings.Count == 4, "and goes on");

                // A game from before there was a modern war stage.
                string old = JsonUtility.ToJson(war.data);
                int cut = old.IndexOf(",\"modern\":");
                Say(cut > 0, "(the test really cuts it out)");
                File.WriteAllText(SaveGame.FilePath, old.Substring(0, cut) + "}");
                read = SaveGame.Read();
                Say(read != null && read.war.version > 0 && (read.modern == null || read.modern.version == 0), "a game from before opens, and has never been here");
                read.war.ended = true;
                g = StartModern(read);
                Say(g.city.Hall != null && g.data.modern.version == ModernSave.Now, "and can go on to here");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log(DayCheck + "start check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: building a city. Streets, all kinds of buildings, what they cost, growing, shells, contentment and taking away.
        [MenuItem("Spork/Check City Work")]
        public static void CheckCityWork()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(DayCheck + "city: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenModernStage(1, false);
                var c = g.city;
                g.tools.Cancel();
                Say((c.Hall.at - c.at).magnitude < 20f && c.buildings.All(b => c.buildings.All(o => o == b || Flat(o.at - b.at).magnitude > o.Info.radius + b.Info.radius)), "the hall stands at the square, and nothing stands in anything else");
                Say(g.Shells >= CityBuildings.Of(CityKind.Workshop).price + CityBuildings.Of(CityKind.Home).price + 30, $"enough shells for a street, a home and a workshop ({g.Shells:0})");
                Say(PutBuilding(g, CityKind.Home, Round(g, 180f, 45f)) != null, "no home without a street: " + PutBuilding(g, CityKind.Home, Round(g, 180f, 45f)));

                // Streets.
                g.Shells = 200000;
                Say(!PullStreet(g, Round(g, 180f, 30f), Round(g, 180f, 45f)), "a street can't begin in the middle of nowhere");
                float before = g.Shells;
                int streets = PullAll(g, 9);
                Say(streets >= 4, $"{streets} streets out of the square, for {before - g.Shells:0} shells");
                bool lies = c.streets.all.All(s => s.way.All(p => Mathf.Abs(p.y - g.world.Height(p.x, p.z)) < 0.01f && g.world.Depth(p.x, p.z) < -0.3f && !g.world.Blocked(p, Streets.Half * 0.9f)));
                Say(lies, "all lie on dry, free land");
                Say(c.streets.all.All(s => c.buildings.All(b => s.way.All(p => Flat(p - b.at).magnitude > b.Info.radius + 1f))), "and go through no building");
                int more = 0;
                bool smooth = true;
                foreach (var s in c.streets.all.ToList())
                {
                    var end = s.way[s.way.Length - 1];
                    var on = Flat(end - s.way[s.way.Length - 3]).normalized;
                    var side = Vector3.Cross(Vector3.up, on);
                    if (PullStreet(g, end, c.streets.On(end + on * 14f + side * 8f)))
                    {
                        more++;
                        var w = c.streets.all[c.streets.all.Count - 1].way;
                        smooth &= Vector3.Dot(on, Flat(w[1] - w[0]).normalized) > 0.95f;
                        for (int i = 2; i < w.Length; i++) smooth &= Vector3.Angle(Flat(w[i] - w[i - 1]), Flat(w[i - 1] - w[i - 2])) < 20f;
                    }
                    var mid = s.way[s.way.Length * 2 / 3];
                    if (PullStreet(g, mid, c.streets.On(mid + side * 18f))) more++;
                }
                Say(more >= 3 && smooth, $"{more} more streets out of those, going on without a corner");
                foreach (var s in c.streets.all) if (s.from >= 0 && !(Flat(c.streets.all[s.from].way[s.at] - s.way[0]).magnitude < 1.4f)) Say(false, "a street begins off the one it comes from");
                g.tools.Pick(CityTools.Tool.Street);
                g.Shells = 1;
                Say(!PullStreet(g, Round(g, 100f, 10f), Round(g, 100f, 35f)) && c.streets.all.Count == streets + more, "none without shells");

                // Buildings.
                g.Shells = 200000;
                foreach (var kind in new[] { CityKind.Airfield, CityKind.Yard, CityKind.Workshop, CityKind.Joy, CityKind.Tower, CityKind.Home })
                {
                    before = g.Shells;
                    bool there = PutSomewhere(g, kind);
                    var b = c.buildings[c.buildings.Count - 1];
                    var near = c.streets.Nearest(b.at);
                    var front = b.at + Quaternion.Euler(0f, b.yaw, 0f) * Vector3.forward * (b.Info.radius + 0.7f + Streets.Half);
                    float looks = c.streets.Nearest(front).far;
                    Say(there && b.kind == kind && Mathf.Abs(before - g.Shells - b.Info.price) < 0.01f && looks < 0.6f && near.far < Streets.Half + b.Info.radius + 1.6f, $"{b.Info.name}: beside a street and turned to it ({looks:0.0} m off its middle), for {before - g.Shells:0} shells");
                    Say(b.body.position.y + 0.02f >= g.world.Height(b.at.x, b.at.z) && Enumerable.Range(0, 8).All(i => { var q = b.at + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * b.Info.radius; return b.body.position.y - CityBuildings.Foot < g.world.Height(q.x, q.z); }), $"{b.Info.name}: its footings reach the ground all round");
                    Say(!b.Done && c.Count(kind, true) == 0, $"{b.Info.name}: not there at once");
                    int shown = b.growth.Shown;
                    Pass(g, b.Time * 0.5f);
                    bool half = !b.Done && b.growth.Shown > shown && b.growth.Shown < b.growth.parts.Count;
                    Pass(g, b.Time * 0.6f);
                    Say(half && b.Done && b.growth.Shown == b.growth.parts.Count && b.growth.now.SequenceEqual(b.growth.full) && b.growth.mesh.GetSubMesh(0).indexCount == b.growth.upTo.Last(), $"{b.Info.name}: grows out of {b.growth.parts.Count} parts in {b.Time:0} seconds");
                }
                // The harbour, with a street to the shore if there is none yet.
                var coast = c.isle.coast.OrderBy(p => Flat(p - c.at).magnitude).ToList();
                bool harbour = false;
                string why = "";
                foreach (var p in coast.Where((_, i) => i % 3 == 0).Take(40))
                {
                    if ((why = PutBuilding(g, CityKind.Harbour, p)) == null) { harbour = true; break; }
                    var (spot, _, _) = c.Snap(CityKind.Harbour, p);
                    var near = c.streets.Nearest(spot);
                    if (near.far > 13f) PullStreet(g, near.on, c.streets.On(Vector3.MoveTowards(spot, near.on, 9f)));
                    if ((why = PutBuilding(g, CityKind.Harbour, p)) == null) { harbour = true; break; }
                }
                var h = c.buildings.Find(b => b.kind == CityKind.Harbour);
                Say(harbour, "a harbour on the shore: " + (why ?? "yes"));
                if (h != null)
                {
                    var tip = h.at - Quaternion.Euler(0f, h.yaw, 0f) * Vector3.forward * 13f;
                    Say(g.world.Depth(tip.x, tip.z) >= 1f && h.body.position.y > 0.9f, $"its landing stage ends over {g.world.Depth(tip.x, tip.z):0.0} m of water");
                }
                Say(PutBuilding(g, CityKind.Yard, Round(g, 90f, 20f)) != null, "only one vehicle yard: " + PutBuilding(g, CityKind.Yard, Round(g, 90f, 20f)));

                // Shells and moods.
                Pass(g, 30f, 0.25f);
                int day = c.ShellsASecond();
                before = g.Shells;
                Pass(g, 10f, 0.25f);
                Say(Mathf.Abs(g.Shells - before - day * 10f) < day * 0.6f, $"{day} shells a second: {g.Shells - before:0} in ten");
                var shop = c.buildings.Find(b => b.kind == CityKind.Workshop);
                c.buildings.Clear();
                City.Building Pretend(CityKind k, float x) { var b = new City.Building { kind = k, at = c.at + Vector3.right * x }; c.buildings.Add(b); return b; }
                c.content = CityMoney.Uneasy;
                int none = c.ShellsASecond();
                shop = Pretend(CityKind.Workshop, 0f);
                int one = c.ShellsASecond();
                Pretend(CityKind.Workshop, 60f);
                Say(one - none == 500 && c.ShellsASecond() - one == 500, $"a workshop makes {one - none} shells a second, and the next as many again");
                c.buildings.RemoveAt(1);
                var paces = new[] { 0f, 0.2f, 0.4f, 0.5f, 0.6f, 0.8f, 1f }.Select(x => { c.content = x; return c.ShellsASecond(); }).ToList();
                Say(Enumerable.Range(1, paces.Count - 1).All(i => paces[i] > paces[i - 1]), "the happier the people, the faster they work: " + string.Join(", ", paces));
                c.content = CityMoney.Uneasy;
                Pretend(CityKind.Home, 15f); Pretend(CityKind.Home, -15f); Pretend(CityKind.Home, 20f); Pretend(CityKind.Home, -20f);
                float quiet = CityMoney.Wanted(c);
                c.buildings[1].at = c.at + Vector3.right * 6f;
                float loud = CityMoney.Wanted(c);
                Pretend(CityKind.Joy, 40f);
                Say(loud < quiet && CityMoney.Wanted(c) > loud, $"a home next door to a workshop is unhappy ({quiet:0.00}, {loud:0.00}), a joy place helps ({CityMoney.Wanted(c):0.00}): {CityMoney.Why(c)}");
                int glad = c.ShellsASecond();
                c.content = 0.1f;
                Say(c.ShellsASecond() < glad * 0.6f, $"a gloomy city makes only {c.ShellsASecond()} instead of {glad}: {CityMoney.Why(c)}");
                for (int i = 0; i < 5; i++) Pretend(CityKind.Workshop, 60f + i * 12f);
                c.buildings.RemoveAll(b => b.kind == CityKind.Home || b.kind == CityKind.Joy);
                Say(CityMoney.Feeling(CityMoney.Wanted(c)) == 0, "only workshops: gloomy");
                c.buildings.Clear();
                for (int i = 0; i < 12; i++) Pretend(CityKind.Home, 200f + i * 12f);
                for (int i = 0; i < 6; i++) Pretend(CityKind.Workshop, i * 9f);
                for (int i = 0; i < 4; i++) Pretend(CityKind.Joy, -20f - i * 10f);
                Say(CityMoney.Feeling(CityMoney.Wanted(c)) == 3, $"everything, and well laid out: delighted ({CityMoney.Wanted(c):0.00})");

                // Taking away.
                g = OpenModernStage(1, false);
                c = g.city;
                g.Shells = 40000;
                PullAll(g, 3);
                // (A home at the end of a street, so that it has no other.)
                foreach (var s in c.streets.all) if (c.Count(CityKind.Home) == 0) PutBuilding(g, CityKind.Home, s.way.Last() + Flat(s.way.Last() - s.way[s.way.Length - 2]).normalized * 5f);
                var home = c.buildings.Last();
                Say(home.kind == CityKind.Home, "a home at the end of a street");
                int street = c.streets.Nearest(home.at).street;
                Say(c.Needed(street) != null, "a street that a home needs stays: " + c.Needed(street));
                void Take(Vector3 p) { g.tools.Pick(CityTools.Tool.Take); g.tools.Point(p, Down(p)); g.tools.Press(); g.tools.Cancel(); }
                Take(c.Hall.at);
                Say(c.Hall != null, "the hall stays");
                before = g.Shells;
                Take(home.at);
                Say(!c.buildings.Contains(home) && Mathf.Abs(g.Shells - before - 125f) < 0.01f, "taking a home away brings back half its shells");
                Take(c.Hall.at + Vector3.right * 200f);
                int had = c.streets.all.Count, back = CityMoney.Street(Streets.Long(c.streets.all[street])) / 2;
                before = g.Shells;
                Take(c.streets.all[street].way[8]);
                Say(c.streets.all.Count == had - 1 && Mathf.Abs(g.Shells - before - back) < 0.01f, $"then the street can go, for {g.Shells - before:0} shells");
                Say(c.streets.all.All(s => s.from < c.streets.all.Count), "the others still know where they come from");

                // The buttons, Esc, and that others can't be built on.
                g.hud.bar.street.onClick.Invoke();
                Say(g.tools.tool == CityTools.Tool.Street, "the Street button");
                g.Escape();
                Say(g.tools.tool == CityTools.Tool.None && !g.Paused, "Esc lets go of it");
                g.hud.bar.buildings.onClick.Invoke();
                Say(g.hud.bar.CardsOpen, "the Buildings button opens the cards");
                g.hud.bar.CardOf(CityKind.Joy).onClick.Invoke();
                Say(!g.hud.bar.CardsOpen && g.tools.tool == CityTools.Tool.Build && g.tools.kind == CityKind.Joy, "a card takes a building in the hand");
                var far_ = g.pretend.cities.Last(k => !k.empty).at;
                g.tools.Point(far_, Down(far_)); g.tools.Press();
                Say(c.Count(CityKind.Joy) == 0, "nothing can be built on another island");
                g.tools.Cancel();

                // Night: the real sun goes (not some fire), the lanterns come.
                float noon = g.day.sun.intensity, clock = g.day.time;
                bool dark = Shader.GetGlobalInteger("_SporkLampCount") == 0;
                g.day.time = 0.75f;
                Pass(g, 1f);
                Say(g.day.sun.type == LightType.Directional && g.day.sun.intensity < noon * 0.8f && dark && Shader.GetGlobalInteger("_SporkLampCount") > 0, $"at night the sun is gone ({noon:0.0}, {g.day.sun.intensity:0.0}) and {Shader.GetGlobalInteger("_SporkLampCount")} lanterns burn");
                g.day.time = clock;
                // Gardens: only where there is room, and they make way.
                Say(CityGardens.Plant(g.city).Corners > 500, "there are gardens and stalls");

                // People.
                Pass(g, 60f, 0.1f);
                bool feet = g.folk.all.All(o => Mathf.Abs(o.at.y - g.world.Height(o.at.x, o.at.z)) < 0.3f && g.world.Depth(o.at.x, o.at.z) < 0f);
                Say(g.folk.all.Count == 6 && feet, $"{g.folk.all.Count} people walk about");

                // Other islands, other hills: there is always a hall, a street and room.
                foreach (int own in new[] { 1000 + 77731, 1000 + 4 * 77731, 1000 + 7 * 77731 })
                {
                    g = OpenModernStage(own, false);
                    g.Shells = 360000;
                    int n = PullAll(g, 9);
                    int stood = 0;
                    foreach (var k in new[] { CityKind.Airfield, CityKind.Yard, CityKind.Workshop, CityKind.Workshop, CityKind.Joy, CityKind.Joy, CityKind.Home, CityKind.Home, CityKind.Home, CityKind.Home, CityKind.Tower, CityKind.Tower }) if (PutSomewhere(g, k)) stood++;
                    Say(g.city.Hall != null && g.city.Count(CityKind.Hut) == 3 && n >= 3 && stood >= 11, $"island {own}: {g.city.Count(CityKind.Hut)} huts, {n} streets, {stood} of 12 buildings");
                }
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log(DayCheck + "city check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: a city is saved with everything, half built or not, and comes back the same.
        [MenuItem("Spork/Check Modern Saves")]
        public static void CheckModernSaves()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(DayCheck + "saves: " + (ok ? "ok    " : "WRONG ") + what); }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = true;
                var g = StartModern(WarStageGame.OnItsOwn(1));
                g.Shells = 36000;
                PullAll(g, 4);
                PutSomewhere(g, CityKind.Home);
                Pass(g, 20f);
                PutSomewhere(g, CityKind.Workshop, 12f);
                PutSomewhere(g, CityKind.Joy);
                Pass(g, 6f);
                g.day.time = 0.7f;
                g.LookAt(Round(g, 50f, 30f), 41f, 25f);
                Say(g.city.buildings.Count(b => !b.Done) == 2, "two buildings are half built");
                // Vehicles, the yard at work, the book, the parts and the next raid.
                PutSomewhere(g, CityKind.Yard);
                var yard = g.city.buildings.Last();
                (yard.grown, yard.hurt) = (1f, 0f);
                yard.growth.Show(1f);
                g.data.modern.book.Add(Made("Wobbler", Color.magenta, 1, "tracks", "net", "sail"));
                g.data.modern.parts.AddRange(new[] { "tracks", "net" });
                (g.data.modern.raids, g.data.modern.raidIn, g.data.modern.lookout) = (4, 123f, 1);
                var mine = g.fleet.Add(g.data.modern.book[3], g.fleet.ways.On(g.world.Yours).Snap(Round(g, 80f, 50f), 0), 70f, 0);
                mine.strength = mine.most * 0.6f;
                mine.group = 2;
                g.fleet.jobs.Add(new Fleet.Job { design = g.data.modern.book[1], whole = 20f, left = 5f });
                Say(g.Save(), "it is saved");
                var was = g.city.ToSave();
                float shells = g.Shells;
                var focus = g.view.focus;
                SaveGame.Continue();
                g = StartStage<ModernWarGame>(ModernScenePath);
                var now = g.city.ToSave();
                bool Near(Vector3 a, Vector3 b) => (a - b).magnitude < 0.01f;
                Say(now.streets.Count == was.streets.Count && now.streets.Zip(was.streets, (a, b) => a.from == b.from && a.at == b.at && a.way.Length == b.way.Length && a.way.Zip(b.way, Near).All(x => x)).All(x => x), $"the {now.streets.Count} streets are the same");
                Say(now.buildings.Count == was.buildings.Count && now.buildings.Zip(was.buildings, (a, b) => a.kind == b.kind && a.look == b.look && Near(a.at, b.at) && Mathf.Abs(a.yaw - b.yaw) < 0.01f && Mathf.Abs(a.grown - b.grown) < 0.01f).All(x => x), $"the {now.buildings.Count} buildings are the same");
                Say(now.name == was.name && Mathf.Abs(now.content - was.content) < 0.01f && Mathf.Abs(g.Shells - shells) < 0.1f, $"so are {now.name}, its mood and its {g.Shells:0} shells");
                Say(Mathf.Abs(g.day.time - 0.7f) < 0.01f && Near(g.view.focus, focus) && Mathf.Abs(g.view.distance - 41f) < 0.1f && Mathf.Abs(g.view.yaw - 25f) < 0.1f, "so are the time of day and the view");
                var again = g.fleet.yours.FirstOrDefault();
                Say(g.fleet.yours.Count == 1 && Near(again.at, mine.at) && Mathf.Abs(again.strength / again.most - 0.6f) < 0.01f && again.group == 2 && JsonUtility.ToJson(again.design) == JsonUtility.ToJson(mine.design), "so is your vehicle, with its place, its strength and its group");
                Say(g.fleet.jobs.Count == 1 && Mathf.Abs(g.fleet.jobs[0].left / g.fleet.jobs[0].whole - 0.25f) < 0.02f, "the yard goes on where it was");
                Say(g.data.modern.book.Count == 4 && g.data.modern.book[3].name == "Wobbler" && g.data.modern.parts.Count == 2 && g.data.modern.raids == 4 && Mathf.Abs(g.data.modern.raidIn - 123f) < 1f && !g.raids.LookoutStands && g.fleet.others.Count == 0, "so are the book, the parts, the next raid, and the lookout stays taken");
                Pass(g, 30f);
                Say(g.city.buildings.All(b => b.Done), "what was half built gets finished");

                // Only to look at: nothing is saved, whatever happens.
                File.Delete(SaveGame.FilePath);
                StageHandoff.StoreModern(WarStageGame.OnItsOwn(1), true);
                g = StartStage<ModernWarGame>(ModernScenePath);
                g.Shells = 20000;
                PullAll(g, 2);
                Pass(g, 130f, 0.5f);
                Say(!g.Save() && !File.Exists(SaveGame.FilePath), "with the test word nothing is saved");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log(DayCheck + "saves check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Only the pictures by night.
        public static void RenderCityNight()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            try
            {
                var g = OpenModernStage(1, true);
                g.day.time = 0.75f;
                Pass(g, 6f);
                UiKit.CaptureWith(g.hud.canvas, g.cam);
                foreach (var (name, far, yaw) in new[] { ("night", 60f, 0f), ("night-low", 32f, 60f), ("night-far", 260f, 0f) })
                {
                    g.LookAt(g.Home, far, yaw);
                    Pass(g, 0.6f);
                    Object.FindAnyObjectByType<SkyLight>().Whole();
                    for (int i = 0; i < 6; i++) Render(g.cam, Path.Combine(outDir, "city-" + name + ".png"));
                }
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
        }

        /// Pictures of your city: at the start, while building, the cards, everything built, by night, and each building from near.
        [MenuItem("Spork/Render City Previews")]
        public static void RenderCityPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                void Take(string name, Vector3 at, float far, float yaw = 0f)
                {
                    g.LookAt(at, far, yaw);
                    UiKit.CaptureWith(g.hud.canvas, g.cam);
                    Canvas.ForceUpdateCanvases();
                    g.Step(0.02f);
                    Canvas.ForceUpdateCanvases();
                    // (The light from the sky, which in the running game comes by itself.)
                    Object.FindAnyObjectByType<SkyLight>().Whole();
                    for (int i = 0; i < 6; i++) Render(g.cam, Path.Combine(outDir, "city-" + name + ".png"));
                }
                Pass(g, 14f);
                Take("start", g.Home, 60f);
                g.hud.bar.buildings.onClick.Invoke();
                Take("cards", g.Home, 60f);
                g.hud.bar.CloseCards();
                g.Shells = 80000;
                PullAll(g, 5);
                Vector3 from = g.city.streets.all[0].way.Last(), on = Flat(from - g.city.at).normalized;
                g.tools.Pick(CityTools.Tool.Street);
                g.tools.Point(from, Down(from)); g.tools.Press();
                var to = g.city.streets.On(from + on * 12f + Vector3.Cross(Vector3.up, on) * 9f);
                g.tools.Point(to, Down(to));
                Take("pull", g.Home, 60f);
                g.tools.Cancel();
                foreach (var k in new[] { CityKind.Workshop, CityKind.Home, CityKind.Home, CityKind.Joy, CityKind.Yard }) { PutSomewhere(g, k, k == CityKind.Workshop ? 12f : 0f); Pass(g, 4f); }
                Take("growing", g.Home, 60f);
                g = OpenModernStage(1, true);
                Pass(g, 20f);
                Take("full", g.Home, 75f);
                Take("full-low", g.Home, 34f, 60f);
                foreach (var kind in CityBuildings.Shown)
                {
                    var b = g.city.buildings.Find(k => k.kind == kind);
                    if (b != null) Take("kind-" + kind, b.at, 24f, b.yaw + 180f + 25f);
                }
                foreach (var (b, i) in g.city.buildings.Where(k => k.kind == CityKind.Joy).Select((b, i) => (b, i))) Take("joy-" + i, b.at, 20f, b.yaw + 180f + 25f);
                g.day.time = 0.75f;
                Pass(g, 1f);
                Take("night", g.Home, 60f);
                Take("night-low", g.Home, 32f, 60f);
                Debug.Log("[Spork] city pictures done");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Checks and pictures of the great ship, its yard and the ending of the modern war stage.
    public static partial class SporkBuilder
    {
        const string ShipCheck = "[Spork] Check ship ";

        static Design ShipOf(int hull, Color main, params string[] parts) { var d = new Design { kind = 3, name = "try", body = hull, main = main }; foreach (var p in parts) d.Put(p); return d; }

        /// The bows from close by.
        public static void ShipBows()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            var g = OpenModernStage(1, false);
            Pass(g, 1f);
            g.hud.canvas.enabled = false;
            var sea = g.fleet.ways.Afloat(g.world.Yours.at + Vector3.right * 330f);
            for (int i = 0; i < 4; i++)
            {
                var v = new GameObject("ship").AddComponent<VehicleBody>();
                v.transform.SetPositionAndRotation(sea + Vector3.up * 3f, Quaternion.Euler(0f, 218f, 0f));
                v.Build(ShipOf(i, g.Colour, "ship-fans", "ship-kettles", "ship-lookout"));
                var at = v.transform.TransformPoint(v.shape.Core(0.95f));
                g.StepLook(0f);
                g.cam.transform.position = at + new Vector3(-13f, 1f, -6f);
                g.cam.transform.LookAt(at + new Vector3(2f, 0f, 2f));
                for (int k = 0; k < 4; k++) Render(g.cam, Path.Combine(outDir, $"ships-bow-{i}.png"));
                // From below, with every engine and tower.
                v.Build(ShipOf(i, g.Colour, "ship-fans", DesignParts.Ships.Where(p => p.slot == PartSlot.Moves).ElementAt(i).id, DesignParts.Ships.Where(p => p.slot == PartSlot.Deck).ElementAt(i).id));
                g.cam.transform.position = sea + new Vector3(-10f, 0.6f, -15f);
                g.cam.transform.LookAt(sea + Vector3.up * 6.5f);
                for (int k = 0; k < 2; k++) Render(g.cam, Path.Combine(outDir, $"ships-below-{i}.png"));
                Object.DestroyImmediate(v.gameObject);
            }
        }

        /// The ships and their parts, one beside the other, and the maker.
        public static void ShipShelf()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                DesignParts.AllOpen = true;
                var sea = g.fleet.ways.Afloat(g.world.Yours.at + Vector3.right * 330f);
                var colours = new[] { g.Colour, new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) };
                string[] sails = { "ship-fans", "ship-leaves", "ship-ring", "ship-moons" }, engines = { "ship-kettles", "ship-rockets", "ship-pipes", "ship-wheels" }, towers = { "ship-lookout", "ship-dome", "ship-light", "ship-tree" };
                for (int sheet = 0; sheet < 2; sheet++)
                {
                    var made = new List<VehicleBody>();
                    for (int i = 0; i < 4; i++)
                    {
                        var d = ShipOf(i, colours[(i + sheet) % 4], sails[(i + sheet) % 4], engines[(i + sheet) % 4], towers[(i + sheet) % 4]);
                        d.Put("ship-lantern", 0.88f, 62f);
                        var v = new GameObject("ship").AddComponent<VehicleBody>();
                        v.transform.SetPositionAndRotation(sea + new Vector3((i % 2 - 0.5f) * 30f, 2f, (i / 2 - 0.5f) * -34f), Quaternion.Euler(0f, 218f, 0f));
                        v.Build(d);
                        Debug.Log($"[Spork] ship {i}: size {v.Size}, {v.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.vertexCount)} corners");
                        made.Add(v);
                    }
                    g.LookAt(sea, 62f, 24f);
                    if (sheet == 1) foreach (var v in made) v.Burn(0.6f, 3f, 0f, g.cam);
                    for (int i = 0; i < 4; i++) Render(g.cam, Path.Combine(outDir, $"ships-{sheet}.png"));
                    for (int k = 0; k < 4; k++)
                    {
                        g.LookAt(made[k].transform.position + Vector3.up * 4f, 25f, 14f);
                        if (sheet == 1) foreach (var v in made) v.Burn(0.6f, 3f, 0f, g.cam);
                        for (int i = 0; i < 4; i++) Render(g.cam, Path.Combine(outDir, $"ships-{sheet}-{k}.png"));
                    }
                    foreach (var v in made) Object.DestroyImmediate(v.gameObject);
                }
                g.data.modern.ships.Clear();
                g.data.modern.ships.Add(Design.ShipStarter(g.Colour));
                foreach (int folder in new[] { 0, 1, 2, 3, DesignMaker.Paint })
                {
                    g.OpenMaker(0, 3);
                    g.maker.OpenFolder(folder);
                    g.Step(1f);
                    UiKit.CaptureWith(g.maker.canvas, g.cam);
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, $"ships-maker-{folder}.png"));
                    g.maker.Finish();
                    g.hud.bar.CloseCards();
                }
                Debug.Log("[Spork] ship shelf done");
            }
            finally { DesignParts.AllOpen = false; }
        }

        // ---------- The yard and the ending ----------

        /// The whole sea is yours, and there is a harbour. pieces: so many of the twelve have been brought.
        static ModernWarGame WholeSea(int map = 1, int pieces = 0, bool harbour = true)
        {
            var g = OpenModernStage(map, false);
            g.data.modern.raidIn = 99999f;
            g.data.modern.band = 2;
            g.data.modern.step = (int)ModernGoals.Goal.Ship;
            int n = 0;
            foreach (var t in g.towns.all.Where(t => t.Owner != 0).ToList()) g.towns.Take(t, 0, (Way)(n++ % 3));
            foreach (var c in g.civs.all) (c.war, c.truce) = (false, 0f);
            for (int i = 0; i < pieces; i++) g.data.modern.parts.Add(DesignParts.Brought[i]);
            if (harbour) WithHarbour(g);
            Pass(g, 0.5f);
            return g;
        }

        /// A city with streets and houses round the square, as a player has it by then.
        static void Grown(ModernWarGame g)
        {
            g.Shells = 360000;
            PullAll(g, 4);
            foreach (var k in new[] { CityKind.Home, CityKind.Home, CityKind.Home, CityKind.Workshop, CityKind.Joy, CityKind.Home, CityKind.Home, CityKind.Workshop, CityKind.Yard, CityKind.Home, CityKind.Joy, CityKind.Home }) PutSomewhere(g, k);
            Finished(g);
        }

        /// Everything is there: the yard, the pieces and the ship.
        static void WithShip(ModernWarGame g, Design ship = null)
        {
            foreach (var id in DesignParts.Brought) if (!g.data.modern.parts.Contains(id)) g.data.modern.parts.Add(id);
            g.data.modern.ships.Clear();
            g.data.modern.ships.Add(ship ?? Design.ShipStarter(g.Colour));
            (g.data.modern.designed, g.data.modern.built) = (true, 1f);
            Pass(g, 9f);
        }

        static void Picture(ModernWarGame g, Canvas canvas, string name)
        {
            Canvas.ForceUpdateCanvases();
            UiKit.CaptureWith(canvas, g.cam);
            Object.FindAnyObjectByType<SkyLight>()?.Whole();
            for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(Path.GetFullPath("Logs/previews"), name + ".png"));
        }

        /// Pictures of the yard: laid out, with the first pieces, all of them, half a ship, a whole one, and the maker.
        public static void RenderShipyard()
        {
            var g = WholeSea();
            Grown(g);
            Pass(g, 3f);
            var y = g.yard;
            Debug.Log(ShipCheck + (y == null ? "there is no yard" : $"yard at {y.transform.position}, harbour at {Shipyard.Harbour(g).harbour.at}, water {g.world.Depth(y.transform.position.x, y.transform.position.z):0.0} deep"));
            float yaw = Quaternion.LookRotation(-y.Sea).eulerAngles.y;
            void At(string name, float distance, float turn) { g.view.LookAt(y.transform.position, distance); g.view.wantYaw = yaw + turn; g.view.Snap(); g.StepLook(0.02f); Picture(g, g.hud.canvas, "yard-" + name); }
            Pass(g, 1.5f);
            At("begin", 60f, 20f);
            Pass(g, 14.5f);
            At("boats", 42f, 30f);
            Pass(g, 60f);
            At("pieces", 48f, 200f);
            WithShip(g);
            g.data.modern.built = 0.3f;
            Pass(g, 0.1f);
            At("half", 48f, 30f);
            g.data.modern.built = 1f;
            Pass(g, 0.1f);
            At("whole", 48f, 30f);
            At("shore", 40f, 190f);
        }

        /// Pictures of the ending, a few of each scene.
        static void EndingPictures(int from, int to, int map = 1, string name = "ending-", Design ship = null)
        {
            var g = WholeSea(map, 12);
            Grown(g);
            WithShip(g, ship);
            Debug.Log(ShipCheck + $"yard at {g.yard.transform.position}, city at {g.city.at}");
            g.LiftOff();
            Debug.Log(ShipCheck + $"{g.ending.Crowd} on the beach, of {g.ending.Peoples} peoples");
            int n = 0;
            string last = "";
            for (float t = 0f; t < 60f && !g.ending.CardShowing; t += 0.05f)
            {
                g.Step(0.05f);
                var e = g.ending;
                float k = e.clock / ModernEnding.Lasts[(int)e.shot];
                string now = $"{(int)e.shot}{e.shot}-{(k < 0.3f ? "a" : k < 0.6f ? "b" : "c")}";
                if (now == last || (int)e.shot < from || (int)e.shot > to || k is < 0.24f or > 0.3f and < 0.54f or > 0.6f and < 0.84f) continue;
                last = now;
                Picture(g, e.canvas, name + now);
                n++;
            }
            if (to < 5) return;
            for (int i = 0; i < 60; i++) g.Step(0.05f);
            Picture(g, g.ending.canvas, name + "card");
        }
        public static void EndingFirst() => EndingPictures(0, 2);
        public static void EndingLast() => EndingPictures(3, 5);
        /// Another island and quite another ship.
        public static void EndingOther() => EndingPictures(0, 5, 78731, "ending-other-", ShipOf(2, new Color(0.95f, 0.72f, 0.25f), "ship-moons", "ship-wheels", "ship-tree", "ship-lantern"));
        public static void RenderEnding() { EndingFirst(); EndingLast(); }

        // ---------- Checks ----------

        /// Check: the ship's parts (each on every hull, none only better, what is missing is said), and the maker with them.
        [MenuItem("Spork/Check Great Ship")]
        public static void CheckGreatShip()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(ShipCheck + "parts: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                foreach (var slot in new[] { PartSlot.Body, PartSlot.Wings, PartSlot.Moves, PartSlot.Deck })
                {
                    var all = DesignParts.Ships.Where(p => p.slot == slot).ToList();
                    DesignNumbers N(DesignPartDef p) => slot == PartSlot.Body ? ShipOf(System.Array.IndexOf(DesignParts.Arks, p), Color.cyan, "ship-fans", "ship-kettles", "ship-lookout").Numbers() : With(p.id).Numbers();
                    Design With(string id) { var d = ShipOf(0, Color.cyan, "ship-fans", "ship-kettles", "ship-lookout"); d.Put(id); return d; }
                    bool Worse(DesignNumbers a, DesignNumbers b) => Enumerable.Range(0, 5).All(i => a.Bar(i) <= b.Bar(i) + 0.0001f);
                    var poor = all.Where(a => all.Any(b => a != b && Worse(N(a), N(b)))).ToList();
                    int yours = slot == PartSlot.Body ? 5 : slot == PartSlot.Moves ? 6 : 3;
                    Say(all.Count == yours + 3 && all.Count(p => p.start) == yours && poor.Count == 0, $"{slot}: {all.Count}, {yours} of them yours from the start, and none is only worse than another {string.Join(", ", poor.Select(p => p.name))}");
                }
                Say(DesignParts.Brought.Length == 12 && DesignParts.Brought.Distinct().Count() == 12 && DesignParts.Brought.All(id => DesignParts.Of(id) is DesignPartDef d && !d.start) && DesignParts.Ships.Count(p => !p.start) == 12, "each of the twelve peoples brings one part, and those are all that you don't have");
                var starter = Design.ShipStarter(Color.red);
                Say(starter.Missing() == null && starter.Ship && starter.parts.All(p => p.Def.start), $"the {starter.name} flies with what you have yourself");
                Say(new Design { kind = 3 }.Missing() == "an engine", "an empty hull needs only " + new Design { kind = 3 }.Missing());

                var v = new GameObject("try").AddComponent<VehicleBody>();
                int built = 0, off = 0, most = 0;
                var times = new List<double>();
                for (int hull = 0; hull < DesignParts.Arks.Length; hull++)
                    foreach (var p in DesignParts.Ships.Where(p => p.slot != PartSlot.Body))
                    {
                        var d = ShipOf(hull, Color.cyan, "ship-fans", "ship-kettles", "ship-lookout");
                        d.Put(p.id);
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        v.Build(d, true);
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        built++;
                        most = Mathf.Max(most, v.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.vertexCount));
                        var body = v.hull.GetComponent<MeshRenderer>().bounds;
                        body.Expand(1.5f);
                        foreach (var (part, model) in v.models)
                        {
                            var f = model.GetComponent<MeshFilter>().sharedMesh;
                            bool good = f.vertexCount > 0 && f.vertices.All(q => !float.IsNaN(q.x + q.y + q.z)) && body.Intersects(model.GetComponent<MeshRenderer>().bounds);
                            if (!good) { off++; Debug.Log(ShipCheck + $"parts: {part.id} on hull {hull} is wrong"); }
                        }
                        if (v.GetComponentsInChildren<MeshRenderer>().Any(r => r.bounds.min.y < -0.35f)) { off++; Debug.Log(ShipCheck + $"parts: {p.id} on hull {hull} goes through the floor"); }
                    }
                Say(off == 0, $"{built} times a part on a hull: each sits on it, and it stands on the ground");
                times.Sort();
                Say(times[times.Count / 2] < 70, $"making one takes {times[times.Count / 2]:0} ms (at most 70), and it has at most {most} corners");
                Object.DestroyImmediate(v.gameObject);
                var dice = new System.Random(4);
                Say(Enumerable.Range(0, 60).Select(i => Design.SurpriseShip(dice, p => p.start, Color.red)).All(d => d.Missing() == null && d.Ship && d.parts.All(p => p.Def.start)), "60 surprises can all fly, from the parts you have");

                // In the maker.
                var g = WholeSea(1, 6);
                Pass(g, 2.2f);
                g.data.modern.ships.Add(Design.ShipStarter(g.Colour));
                bool back = false;
                g.OpenShipMaker(() => back = true);
                var m = g.maker;
                g.Step(0.05f);
                Say(m.IsOpen && m.Design.Ship && m.Design.name == "Far Wanderer", $"the maker opens with the {m.Design.name}");
                Say(m.Put(DesignParts.Of("ship-leaves")) && m.Design.In(PartSlot.Wings).id == "ship-leaves" && !m.Put(DesignParts.Of("ship-glass")) && m.Design.body == 0, "a part that was brought fits, one that wasn't stays on the shelf");
                m.TakeOff(m.Design.In(PartSlot.Moves));
                g.Step(0.05f);
                Say(m.Tip.StartsWith("It still needs"), m.Tip);
                m.Surprise();
                Say(m.Design.Ship && m.Design.Missing() == null, "a surprise is a ship, too");
                m.PaintIt(Color.magenta, false);
                Say(m.Design.main == Color.magenta, "and it is painted");
                g.Escape();
                Say(!m.IsOpen && back && g.hud.canvas.enabled, "Escape leaves it");
                m.Open(0, null);
                g.Step(0.05f);
                Say(!m.Design.Ship && m.Design == g.data.modern.book[0], "the next time it makes vehicles as always");
                m.Finish();
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(ShipCheck + "parts: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Check: the yard. A harbour, a place in the water, the twelve one after the other, the ship built and changed, and saved at every step.
        [MenuItem("Spork/Check Shipyard")]
        public static void CheckShipyard()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(ShipCheck + "yard: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                ModernWarGame Again(ModernWarGame was)
                {
                    was.Gather();
                    StageHandoff.StoreModern(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(was.data)), true);
                    var now = StartStage<ModernWarGame>(ModernScenePath);
                    now.data.modern.raidIn = 99999f;
                    Pass(now, 0.6f);
                    return now;
                }
                var g = WholeSea(1, 0, false);
                Pass(g, 3f);
                Say(g.hud.goals.At == ModernGoals.Goal.Ship && g.yard == null && g.hud.goals.Way.Contains("harbor") && !g.hud.shipButton.gameObject.activeSelf, $"without a harbour: {g.hud.goals.Text} / {g.hud.goals.Way}");
                WithHarbour(g);
                Pass(g, 3f);
                Say(g.yard != null && g.data.modern.yard && g.hud.events.Last.Contains("flies to the stars"), g.hud.events.Last);
                Say(Vector3.ProjectOnPlane(g.view.wantFocus - g.yard.transform.position, Vector3.up).magnitude < 3f, "you look at it");
                // Boats sail round it.
                var sea = g.fleet.ways.Sea;
                Say(!sea.Open(g.yard.transform.position, 2), "boats don't sail through it");
                var came = new List<int>();
                float t = 0f;
                g = Seen(g, came, 3, ref t);
                Say(came.SequenceEqual(new[] { 1, 2, 3 }) && g.hud.events.Last.Contains("bring a piece"), "one after the other they come: " + g.hud.events.Last);
                g.Step(0.5f);
                Say(g.hud.goals.Way.Contains("3 of 12"), g.hud.goals.Way);
                g = Again(g);
                Say(g.yard != null && g.yard.Here == 3 && !g.yard.Gathered, "in a saved game it goes on where it was");
                g = Seen(g, came, 12, ref t);
                Say(came.Count == 12 && t is > 50f and < 110f, $"all twelve have come after {t:0} seconds");
                Pass(g, 12f);
                Say(g.yard.Guests == 0, "and sailed home again");
                Say(g.hud.shipButton.gameObject.activeSelf && g.yard.Button == "Build the ship" && !g.hud.changeButton.gameObject.activeSelf, $"the button says: {g.yard.Button} ({g.hud.goals.Way})");
                g = Again(g);
                g.LiftOff();
                Say(!g.Flying, "nothing flies yet");
                // A click on the scaffold does the same as the button.
                g.orders.Click(Down(g.yard.transform.position));
                Say(g.Making && g.maker.Design.Ship, "a click on it opens the maker");
                g.maker.TakeOff(g.maker.Design.In(PartSlot.Moves));
                g.maker.Finish();
                Pass(g, 0.6f);
                Say(!g.data.modern.designed && g.yard.Button == "Build the ship" && g.hud.events.Last.Contains("still needs"), g.hud.events.Last);
                g.hud.shipButton.onClick.Invoke();
                g.maker.Put(DesignParts.Of("ship-pod"));
                g.maker.Put(DesignParts.Of("ship-rockets"));
                g.maker.Finish();
                Pass(g, 5f);
                Say(g.data.modern.designed && g.data.modern.built is > 0.05f and < 0.9f && g.yard.ship.gameObject.activeSelf && g.yard.Button == null, $"it is being built: {g.data.modern.built:P0}, {g.hud.goals.Way}");
                g = Again(g);
                Say(g.data.modern.built is > 0.05f and < 0.9f && g.yard.ship.design.body == 1, "saved in the middle of it");
                Pass(g, Shipyard.Building + 1f);
                Say(g.yard.Ready && g.yard.Button == "Lift off!" && g.hud.shipButton.gameObject.activeSelf && g.hud.events.Last.Contains("is finished"), g.hud.events.Last);
                Say(g.yard.ship.models.All(m => m.model.gameObject.activeSelf) && g.yard.ship.hull.localScale == Vector3.one, "all of it is there");
                g.view.LookAt(g.yard.transform.position, 60f);
                Pass(g, 1f);
                Say(g.hud.changeButton.gameObject.activeSelf, "and it can still be changed");
                g.hud.changeButton.onClick.Invoke();
                g.maker.Finish();
                Pass(g, 0.3f);
                Say(g.yard.Ready, "nothing changed, nothing is built again");
                g.hud.changeButton.onClick.Invoke();
                g.maker.Put(DesignParts.Of("ship-moons"));
                g.maker.Finish();
                Pass(g, 1f);
                Say(!g.yard.Ready && g.data.modern.built >= 0.4f && g.yard.ship.design.In(PartSlot.Wings).id == "ship-moons", "other sails: the hull stays, the rest is put on again");
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(ShipCheck + "yard: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Waits until so many have brought something, and writes down every new number.
        static ModernWarGame Seen(ModernWarGame g, List<int> came, int until, ref float t)
        {
            for (; g.yard.Here < until && t < 200f; t += 0.1f) { g.Step(0.1f); if (g.yard.Here > (came.Count == 0 ? 0 : came[came.Count - 1])) came.Add(g.yard.Here); }
            return g;
        }

        /// Check: on many different islands there is a place for the yard near the harbour, for the crowd on the beach, and for the camera.
        [MenuItem("Spork/Check Shipyard Places")]
        public static void CheckShipyardPlaces()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(ShipCheck + "places: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                foreach (int map in new[] { 2, 4, 555, 78731, 233193, 4711 })
                {
                    var g = WholeSea(map);
                    Pass(g, 2.5f);
                    if (g.yard == null) { Say(false, $"island {map}: no place for a yard"); continue; }
                    var y = g.yard;
                    var h = Shipyard.Harbour(g).harbour;
                    float far = Flat2(y.transform.position - h.at).magnitude, dry = 0f;
                    for (int a = -4; a <= 4; a++) for (int b = -2; b <= 2; b++) { var p = y.transform.TransformPoint(b / 2f * Shipyard.HalfWide, 0f, a / 4f * Shipyard.HalfLong); dry = Mathf.Max(dry, g.world.Height(p.x, p.z)); }
                    Say(dry < y.transform.position.y - 0.4f && far is > 18f and < 130f, $"island {map}: {far:0} m from the harbour, the ground under it at most {dry:0.0} m high");
                    WithShip(g);
                    g.LiftOff();
                    var e = g.ending;
                    Say(e.Crowd >= 13 && e.Peoples == 13, $"island {map}: {e.Crowd} on the beach, of {e.Peoples} peoples");
                    int hidden = 0, all = 0;
                    var seen = new Dictionary<string, int>();
                    for (float t = 0f; !e.CardShowing && t < 60f; t += 0.1f)
                    {
                        g.Step(0.1f);
                        if (e.shot == ModernEnding.Shot.Curve || e.clock < 0.5f) continue;
                        all++;
                        var at = g.cam.WorldToViewportPoint(y.ship.transform.position + Vector3.up * 2f);
                        if (at.z < 0f || at.x < -0.02f || at.x > 1.02f || at.y < -0.05f || at.y > 1.05f || g.world.Top(g.cam.transform.position.x, g.cam.transform.position.z) > g.cam.transform.position.y - 0.4f) { hidden++; seen[e.shot.ToString()] = seen.TryGetValue(e.shot.ToString(), out int k) ? k + 1 : 1; }
                    }
                    Say(hidden <= all / 40, $"island {map}: the ship is in the picture ({hidden} of {all} not: {string.Join(", ", seen.Select(s => s.Key + " " + s.Value))})");
                }
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(ShipCheck + "places: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Check: the ending. Its scenes, skipping, the card with both buttons, that you play on as before, that it is saved, and the word that only shows it.
        [MenuItem("Spork/Check Modern Ending")]
        public static void CheckModernEnding()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(ShipCheck + "ending: " + (ok ? "ok    " : "WRONG ") + what); }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Say(ModernEnding.Whole is > 30f and < 40f, $"it takes {ModernEnding.Whole:0} seconds");
                Say(ModernEnding.Won(new[] { 1, 1, 2, 3, 3, 3 }) == "3 joined you, you bought 1 and you won 2 in battle." && ModernEnding.Won(new[] { 0, 0 }) == "" && ModernEnding.Won(new[] { 2, 0 }) == "You bought 1.", "how the cities were won: " + ModernEnding.Won(new[] { 1, 1, 2, 3, 3, 3 }));
                var g = WholeSea(1, 12);
                WithShip(g);
                (g.data.modern.ships[0].name, g.data.modern.book[0].main) = ("Test Star", Color.magenta);
                Pass(g, 1f);
                AutoSave.On = true;
                g.trial = false;
                float was = g.day.time, sunWas = g.day.sun.transform.eulerAngles.y, wide = g.cam.fieldOfView;
                var (sky, fog) = (RenderSettings.skybox, RenderSettings.fog);
                g.hud.shipButton.onClick.Invoke();
                Say(g.Flying && !g.hud.canvas.enabled && g.ending.shot == ModernEnding.Shot.Dawn, "the button starts it, and nothing else is on the screen");
                Say(g.ending.Crowd >= 24 && g.ending.Peoples == 13, $"{g.ending.Crowd} on the beach, of {g.ending.Peoples} peoples");
                g.Escape();
                Say(!g.Paused, "Escape opens nothing meanwhile");
                var seen = new List<ModernEnding.Shot>();
                float t = 0f, slow = 0f, before = 0f;
                int jumps = 0;
                var watch = new System.Diagnostics.Stopwatch();
                for (; !g.ending.CardShowing && t < 60f; t += 0.05f)
                {
                    if (seen.Count == 0 || seen[seen.Count - 1] != g.ending.shot) { seen.Add(g.ending.shot); before = -99f; }
                    watch.Restart();
                    string at = g.ending.shot + " " + g.ending.clock.ToString("0.00");
                    g.Step(0.05f);
                    float ms = (float)watch.Elapsed.TotalMilliseconds;
                    if (ms > 60f) Debug.Log(ShipCheck + $"ending:   {at}: {ms:0} ms");
                    if (t > 0.5f) slow = Mathf.Max(slow, ms);
                    float high = g.yard.ship.transform.position.y;
                    if (g.ending.shot is ModernEnding.Shot.LetGo or ModernEnding.Shot.Streets or ModernEnding.Shot.Island or ModernEnding.Shot.Sea && before > -90f && high < before - 0.15f || float.IsNaN(high)) jumps++;
                    before = high;
                }
                Say(seen.SequenceEqual((ModernEnding.Shot[])System.Enum.GetValues(typeof(ModernEnding.Shot))), "the scenes: " + string.Join(", ", seen));
                Say(jumps == 0, "it only goes up");
                Say(Mathf.Abs(t - ModernEnding.Whole) < 1f && slow < 160f, $"the card comes by itself after {t:0.0} s, and no moment takes longer than {slow:0} ms");
                string card = g.ending.Summary;
                Debug.Log(ShipCheck + "ending: the card says: " + card.Replace("\n", " | "));
                Say(card.Contains("Test Star") && card.Contains("4 joined you") && card.Contains("You designed 1 vehicle") && card.Contains("Your ship waits up here: fly on to the stars."), "the card tells of the ship, the cities and what was designed");
                var saved = JsonUtility.FromJson<SaveData>(File.ReadAllText(SaveGame.FilePath));
                Say(saved.modern.ended && saved.modern.ships[0].name == "Test Star" && saved.stage == ModernWarGame.SceneName, "it is saved, and the space stage finds the ship there");
                Pass(g, 2f);
                g.ending.goOnButton.onClick.Invoke();
                Say(!g.Flying && g.hud.canvas.enabled, "Keep playing");
                Pass(g, 1.5f);
                Say(Mathf.Abs(g.day.time - was) < 0.02f && Mathf.Abs(Mathf.DeltaAngle(g.day.sun.transform.eulerAngles.y, sunWas)) < 0.1f && g.cam.fieldOfView == wide && RenderSettings.skybox == sky && RenderSettings.fog == fog, "the light, the sky and the view are as before");
                Say(g.yard.scaffold.All(s => s.gameObject.activeSelf && s.localRotation == Quaternion.identity) && g.yard.ship.transform.localPosition == Vector3.zero, "the ship lies in its yard again");
                Pass(g, ModernGoals.Cheer + 1f);
                Say(g.hud.goals.At == ModernGoals.Goal.Over && g.hud.goals.Text.StartsWith("The whole sea"), g.hud.goals.Text + " / " + g.hud.goals.Way);
                Say(g.yard.Button == "Lift off again" && g.hud.shipButton.gameObject.activeSelf, "and it can fly again");
                g.HomeKey();
                Pass(g, 3f);
                g.view.LookAt(g.towns.all.Last().At, 80f);
                Pass(g, 3f);
                Say(!g.hud.shipButton.gameObject.activeSelf, "elsewhere there is no button in the way");
                g = StartModern(saved);
                Pass(g, 1f);
                Say(g.yard != null && g.yard.Ready && !g.Flying && g.hud.goals.At == ModernGoals.Goal.Over, "a saved game goes on after it");

                // Skipped.
                g.LiftOff();
                for (int i = 0; i < 30; i++) g.ending.Step(0.05f, true);
                Say(!g.ending.CardShowing, "a key that was held before it began does not skip it");
                g.ending.Step(0.05f, false);
                float took = 0f;
                for (; !g.ending.CardShowing && took < 5f; took += 0.05f) g.ending.Step(0.05f, true);
                Say(took < 1.2f && g.ending.shot == ModernEnding.Shot.Curve, $"a key held for {took:0.0} s skips to the card");
                g.ending.goOnButton.onClick.Invoke();
                AutoSave.On = false;

                // Only to see it: the word, in the first minute of a new game.
                AutoSave.On = true;
                g = OpenModernStage(1, false);
                g.trial = false;
                g.Save();
                string file = File.ReadAllText(SaveGame.FilePath);
                foreach (char c in "xxliftoff") g.Typed(c);
                Say(g.Flying && g.yard == null, "liftoff, typed, shows it at once");
                for (int i = 0; i < 40; i++) g.Step(0.05f);
                g.ending.Step(0.05f, false);
                for (int i = 0; i < 30; i++) g.ending.Step(0.05f, true);
                Say(g.ending.CardShowing && !g.data.modern.ended && File.ReadAllText(SaveGame.FilePath) == file, "and saves nothing");
                Debug.Log(ShipCheck + "ending: the card says: " + g.ending.Summary.Replace("\n", " | "));
                g.ending.goOnButton.onClick.Invoke();
                Pass(g, 1f);
                Say(!g.Flying && g.yard == null && !g.data.modern.yard && g.data.modern.ships.Count == 0 && Object.FindObjectsByType<Shipyard>().Length == 0, "afterwards the game goes on as if nothing had been");
                ModernWarGame.lifts = true;
                g = OpenModernStage(2, false);
                Say(g.Flying && !ModernWarGame.lifts, "from the stages before it opens this one with the ending");
            }
            catch (System.Exception) { fails++; throw; }
            finally { ModernWarGame.lifts = false; Tidy(); Debug.Log(ShipCheck + "ending: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }
    }
}

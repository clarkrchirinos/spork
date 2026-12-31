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
    /// The checks and pictures of the boats: their designs, ways over the sea, ferries, cities that are won and lost, and the mornings.
    public static partial class SporkBuilder
    {
        const string BoatCheck = "[Spork] boats ";

        static void Tidy() { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }

        /// A harbour that is finished, with a street to it if it needs one.
        static City.Building WithHarbour(ModernWarGame g)
        {
            var c = g.city;
            foreach (var p in c.isle.coast.OrderBy(p => Flat(p, c.at)).Where((_, i) => i % 3 == 0).Take(40))
            {
                if (PutBuilding(g, CityKind.Harbour, p) == null) break;
                var (spot, _, _) = c.Snap(CityKind.Harbour, p);
                var near = c.streets.Nearest(spot);
                if (near.far > 13f) PullStreet(g, near.on, c.streets.On(Vector3.MoveTowards(spot, near.on, 9f)));
                if (PutBuilding(g, CityKind.Harbour, p) == null) break;
            }
            var h = c.buildings.Find(b => b.kind == CityKind.Harbour);
            if (h == null) throw new System.Exception("no room for a harbour");
            h.grown = 1f;
            h.growth?.Show(1f);
            c.changed = true;
            Pass(g, 0.2f);
            return h;
        }

        /// Is a boat where no boat can be?
        static string Aground(ModernWarGame g)
        {
            foreach (var v in g.fleet.yours.Concat(g.fleet.others))
                if (v.Boat && g.world.Depth(v.at.x, v.at.z) < 0.6f) return $"{v.design.name} is aground at {v.at} ({g.world.Depth(v.at.x, v.at.z):0.0} m deep). ";
            return null;
        }

        static float Wait(ModernWarGame g, float secs, System.Func<bool> until, ref string trouble, float dt = 0.1f)
        {
            float t = 0f;
            for (; t < secs && !until(); t += dt) { trouble ??= Aground(g); Follow(g, dt * 0.5f, () => false, ref trouble); }
            return t;
        }

        /// Check: the parts of boats, how they fit, and their maker.
        [MenuItem("Spork/Check Boat Designs")]
        public static void CheckBoatDesigns()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(BoatCheck + "designs: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                Design Boat(int hull, params string[] parts) { var d = new Design { kind = 1, name = "try", body = hull, main = Color.cyan }; foreach (var p in parts) d.Put(p); return d; }
                var plain = Boat(0, "oars", "boat-thrower");
                foreach (var p in DesignParts.Boats.Where(p => p.slot == PartSlot.Deck || p.slot == PartSlot.Armour || p.slot == PartSlot.Charm))
                {
                    var with = plain.Clone();
                    var a = with.Numbers();
                    with.Put(p.id);
                    var b = with.Numbers();
                    bool better = b.speed > a.speed || b.strength > a.strength || b.reach > a.reach || b.carries > a.carries, worse = b.speed < a.speed || b.strength < a.strength || b.work > a.work;
                    if (!better || !worse) Say(false, $"{p.name} makes something better and something worse");
                }
                foreach (var slot in new[] { PartSlot.Body, PartSlot.Moves, PartSlot.Weapon })
                {
                    var all = DesignParts.Boats.Where(p => p.slot == slot).ToList();
                    Say(all.Count >= 4 && !all.Any(a => all.All(b => a == b || a.speed >= b.speed && a.strength >= b.strength && a.reach >= b.reach && a.work <= b.work && a.hit / Mathf.Max(0.01f, a.every) >= b.hit / Mathf.Max(0.01f, b.every))), $"{all.Count} of {slot}, none is the best at everything");
                }
                int start = DesignParts.Boats.Count(p => p.start);
                Say(DesignParts.Boats.Length >= 20 && start * 2 >= DesignParts.Boats.Length - 2 && DesignParts.Boats.Where(p => !p.start).All(p => DesignParts.Won.Contains(DesignParts.WonBy(p))), $"{start} of {DesignParts.Boats.Length} parts are there from the start, all others can be won");
                var book = Design.BoatStarters(Color.red);
                Say(book.All(d => d.Missing() == null && d.Boat && d.parts.All(p => p.Def.start)) && book[0].Numbers().carries == 3, $"the {book.Count()} boats in the book can be built at once, and the {book[0].name} carries {book[0].Numbers().carries}");
                var v = new GameObject("try").AddComponent<VehicleBody>();
                int built = 0, off = 0;
                var times = new List<double>();
                v.Build(Boat(0, "oars", "boat-thrower"), true);
                for (int hull = 0; hull < DesignParts.Hulls.Length; hull++)
                    foreach (var p in DesignParts.Boats)
                    {
                        if (p.slot == PartSlot.Body) continue;
                        var d = Boat(hull, "oars", "boat-thrower");
                        d.Put(p.id);
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        v.Build(d, true);
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        built++;
                        foreach (var (part, model) in v.models)
                        {
                            var at = model.GetComponent<MeshFilter>().sharedMesh.vertices;
                            var b = new Bounds(model.TransformPoint(at[0]), Vector3.zero);
                            foreach (var q in at) b.Encapsulate(model.TransformPoint(q));
                            var body = v.hull.GetComponent<MeshRenderer>().bounds;
                            body.Expand(0.9f);
                            if (!body.Intersects(b) || b.size.magnitude > 24f) { off++; Debug.Log($"[Spork] {part.id} on hull {hull}: {b}, hull {body}"); }
                        }
                        // Whoever is on board stands on the deck.
                        if (d.Numbers().carries > 0)
                            for (int s = 0; s < d.Numbers().carries; s++) { var at = v.transform.InverseTransformPoint(v.SeatAt(s)); if (at.y < 0f || at.y > 1.2f || Mathf.Abs(at.z) > v.shape.len * 0.5f) { off++; Debug.Log($"[Spork] place {s} on hull {hull}: {at}"); } }
                    }
                Say(off == 0, $"{built} times a part on a hull: each sits on it");
                times.Sort();
                Say(times[times.Count / 2] < 35, $"building one takes {times[times.Count / 2]:0} ms (at most 35), the longest {times[times.Count - 1]:0} ms");
                var dice = new System.Random(4);
                Say(Enumerable.Range(0, 100).Select(i => Design.SurpriseBoat(dice, p => p.start, Color.red, i % 2 == 0, i % 3 == 0)).All(d => d.Missing() == null && d.parts.All(p => p.Def.start)), "100 surprises can all be built from the parts there are");
                Object.DestroyImmediate(v.gameObject);

                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                g.OpenMaker(0, 1);
                var m = g.maker;
                g.Step(0.05f);
                Say(m.IsOpen && m.Design.Boat && m.Design.name == book[0].name, $"the maker opens with the {m.Design.name}");
                Say(m.Put(DesignParts.Of("cutter")) && m.Design.body == 1, "another hull can be chosen");
                m.Undo();
                m.Put(DesignParts.Of("sails"));
                m.Put(DesignParts.Of("boat-rattler"));
                Say(m.Design.body == 0 && m.Design.parts.Any(p => p.id == "sails") && m.Design.In(PartSlot.Weapon).id == "boat-rattler", "sails and a rattler");
                Say(!m.Put(DesignParts.Of("screws")), "a part that isn't won yet stays on the shelf");
                m.Surprise();
                Say(m.Design.Boat && m.Design.Missing() == null, "a surprise is a boat, too");
                m.Choose(3);
                Say(g.data.modern.boats.Count == 4 && m.Design.Boat && g.data.modern.book.Count == 3, "a new page in the book of boats");
                g.Escape();
                Say(!m.IsOpen && g.hud.bar.VehiclesOpen && g.hud.bar.Hint.Contains("harbor"), "back at the row of boats: " + g.hud.bar.Hint);
            }
            finally { Tidy(); }
            Debug.Log(BoatCheck + "designs check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: on several seas one can drive from every city to a beach, and sail from every beach to every other.
        [MenuItem("Spork/Check Sea Ways")]
        public static void CheckSeaWays()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(BoatCheck + "ways: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                foreach (int map in new[] { 1, 2, 5, 9 })
                {
                    var g = OpenModernStage(map);
                    var ways = g.fleet.ways;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var sea = ways.Sea;
                    double sinceSea = watch.Elapsed.TotalMilliseconds;
                    var ports = new List<(PretendWorld.City city, SeaWays.Beach beach)>();
                    int lost = 0, wet = 0, few = 0;
                    double slowest = 0;
                    var way = new List<Vector3>();
                    foreach (var isle in g.world.islands) { watch.Restart(); int n = ways.Beaches(isle).Count; slowest = System.Math.Max(slowest, watch.Elapsed.TotalMilliseconds); if (n < 8) few++; }
                    foreach (var c in g.pretend.cities)
                    {
                        var isle = g.world.islands[c.isle];
                        var land = ways.On(isle);
                        var b = ways.BeachFor(isle, c.at, 0, null);
                        var from = land.Snap(c.at + Vector3.back * 9f, 0);
                        if (b == null || !land.Joined(from, b.land, 0) || !land.Find(from, b.land, 0, way) || Flat(way.Last(), b.land) > 1f) { lost++; Debug.Log($"[Spork] map {map}: {c.name} has no way to the sea"); continue; }

                        var at = from;
                        foreach (var p in way) { for (float k = 0f; k <= 1f; k += 0.1f) { var q = Vector3.Lerp(at, p, k); if (isle.Depth(q.x, q.z) > 0.75f) wet++; } at = p; }
                        ports.Add((c, b));
                    }
                    int sailed = 0, dry = 0;
                    float longest = 0f, next = 9999f;
                    double finding = 0;
                    foreach (var (a, from) in ports)
                        foreach (var (b, to) in ports)
                        {
                            if (a == b) continue;
                            watch.Restart();
                            bool found = sea.Find(from.water, to.water, 0, way);
                            finding = System.Math.Max(finding, watch.Elapsed.TotalMilliseconds);
                            if (!found || Flat(way.Last(), to.water) > 1f) { lost++; continue; }
                            sailed++;
                            var at = from.water;
                            float len = 0f;
                            foreach (var p in way) { float d = Flat(at, p); for (float k = 0f; k <= d; k += 2f) { var q = Vector3.Lerp(at, p, k / Mathf.Max(0.1f, d)); if (g.world.Depth(q.x, q.z) < 0.6f) dry++; } len += d; at = p; }
                            longest = Mathf.Max(longest, len);
                            if (from.isle != to.isle) next = Mathf.Min(next, len);
                        }
                    Say(lost == 0 && few == 0 && ports.Count == g.pretend.cities.Count, $"map {map}: {ports.Count} places all have a beach, {sailed} ways over the sea ({next:0} to {longest:0} m)");
                    Say(wet == 0 && dry == 0, $"map {map}: nobody drives through deep water ({wet}) or sails over land ({dry})");
                    Say(finding < 60 && slowest < 300, $"map {map}: the longest search took {finding:0} ms, the beaches of an island {slowest:0} ms, waiting for the sea {sinceSea:0} ms");
                }
            }
            finally { Tidy(); }
            Debug.Log(BoatCheck + "ways check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the harbour builds boats, they sail and fight, and fetch land vehicles after one click.
        [MenuItem("Spork/Check Ferries")]
        public static void CheckFerries()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(BoatCheck + "ferries: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = WithYard(7);
                var f = g.fleet;
                var boats = g.data.modern.boats;
                string trouble = null;
                g.hud.bar.OpenVehicles(1);
                g.Step(0.05f);
                Say(g.hud.bar.Hint.Contains("harbor"), "without a harbour the row says: " + g.hud.bar.Hint);
                g.hud.bar.CloseCards();
                var h = WithHarbour(g);
                g.hud.bar.OpenVehicles(1);
                float had = g.Shells;
                g.hud.bar.PageOf(0).onClick.Invoke();
                g.fleet.Build(g.data.modern.book[0]);
                g.Step(0.1f);
                Say(f.jobs.Count == 2 && g.Shells < had, $"the harbour and the yard build at the same time: " + g.hud.bar.Hint);
                g.hud.bar.CloseCards();
                Wait(g, 90f, () => f.jobs.Count == 0 && f.yours.All(v => !v.Moving), ref trouble);
                var ferry = f.yours.Find(v => v.Boat);
                Say(ferry != null && Flat(ferry.at, h.at) < 45f && trouble == null, $"the {ferry?.design.name} lies {Flat(ferry.at, h.at):0} m from the harbour, over {g.world.Depth(ferry.at.x, ferry.at.z):0.0} m of water. {trouble}");

                // One click.
                var land = f.ways.On(g.world.Yours);
                var mine = new List<Vehicle> { f.yours.Find(v => !v.Boat) };
                for (int i = 0; i < 2; i++) mine.Add(f.Add(g.data.modern.book[i], land.Snap(g.city.at + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 9f, 0), 0f, 0));
                var isle = g.world.islands.Where(i => i != g.world.Yours).OrderBy(i => Flat(i.at, g.city.at)).First();
                var other = f.ways.On(isle);
                var beach = f.ways.BeachFor(isle, isle.at, 0, ferry.at);
                var to = other.Snap(beach.land + Flat2(isle.at - beach.land).normalized * 25f, 0, beach.land);
                g.orders.picked.AddRange(mine);
                g.orders.SendTo(to);
                Say(mine.All(v => v.cross != null) && !f.Stranded, "one click on another island: " + g.hud.events.Last);
                float took = Wait(g, 260f, () => mine.All(v => v.aboard != null && v.hop >= 1f), ref trouble);
                Say(took < 200f && mine.Select(v => v.seat).Distinct().Count() == 3, $"after {took:0} s all three are on board");
                float sail = Wait(g, 200f, () => mine.All(v => v.aboard == null), ref trouble);
                Say(sail < 120f, $"they sail {sail:0} s");
                Wait(g, 120f, () => mine.All(v => !v.Moving && v.hop >= 1f) && !ferry.Moving, ref trouble);
                Say(mine.All(v => Flat(v.at, to) < 12f && v.body.transform.localScale == Vector3.one), $"and stand where they were sent ({mine.Max(v => Flat(v.at, to)):0.0} m from it at most). {trouble}");
                Say(Flat(ferry.at, h.at) < 60f && f.trips.Count == 0, $"the boat has gone back to where it was ({Flat(ferry.at, h.at):0} m from the harbour)");

                // Home again: by itself, too.
                f.Home(mine);
                Wait(g, 400f, () => mine.All(v => !v.Moving && v.cross == null && v.aboard == null && v.hop >= 1f), ref trouble);
                Say(mine.All(v => g.world.Nearest(v.at) == g.world.Yours && Flat(v.at, f.Yard.Door) < 25f), $"Go home fetches them back. {trouble}");
                Wait(g, 60f, () => !ferry.Moving, ref trouble);

                // Five go with one boat of three places.
                for (int i = 0; i < 2; i++) mine.Add(f.Add(g.data.modern.book[i], land.Snap(g.city.at + Quaternion.Euler(0f, 180f + i * 90f, 0f) * Vector3.forward * 9f, 0), 0f, 0));
                f.Send(mine, to);
                float all = Wait(g, 500f, () => mine.All(v => g.world.Nearest(v.at) == isle && v.aboard == null && !v.Moving), ref trouble, 0.2f);
                Say(all < 480f, $"five with one boat: it goes twice, {all:0} s. {trouble}");

                // Told something else on the way.
                f.Send(new List<Vehicle> { mine[0] }, g.city.at + Vector3.back * 12f);
                Wait(g, 200f, () => mine[0].aboard != null && mine[0].hop >= 1f, ref trouble);
                Wait(g, 4f, () => false, ref trouble);
                g.orders.picked.Clear();
                g.orders.picked.Add(ferry);
                g.orders.Stop();
                Wait(g, 5f, () => false, ref trouble);
                Say(!ferry.Moving && ferry.cargo.Count == 1, "Stop holds the boat, with its cargo");
                g.orders.SendTo(to);
                float back = Wait(g, 200f, () => mine[0].aboard == null && !mine[0].Moving, ref trouble);
                Say(Flat(mine[0].at, to) < 14f, $"a loaded boat that is sent to land brings them there ({back:0} s). {trouble}");

                // Saved with somebody on board.
                f.Send(new List<Vehicle> { mine[0] }, g.city.at + Vector3.back * 12f);
                Wait(g, 200f, () => mine[0].aboard != null, ref trouble);
                Wait(g, 8f, () => false, ref trouble);
                int count = f.yours.Count;
                g.Gather();
                var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data));
                g = StartModern(copy);
                f = g.fleet;
                Pass(g, 0.5f);
                Say(f.yours.Count == count && f.yours.Count(v => v.Boat) == 1 && f.yours.All(v => v.Boat || g.world.Depth(v.at.x, v.at.z) < 0.5f), $"saved and opened again: {f.yours.Count} are there, nobody in the water");
                ferry = f.yours.Find(v => v.Boat);

                // Without a boat they wait; and a boat that sinks takes them with it.
                f.Remove(ferry);
                var one = new List<Vehicle> { f.yours[0] };
                g.orders.picked.Clear();
                g.orders.picked.AddRange(one);
                var home = g.world.Nearest(one[0].at) == g.world.Yours ? to : g.city.at + Vector3.back * 12f;
                g.orders.SendTo(home);
                Say(f.Stranded && g.hud.events.Last.Contains("deck"), "without a boat it says: " + g.hud.events.Last);
                Wait(g, 150f, () => !one[0].Moving, ref trouble);
                Say(one[0].cross != null && Flat(one[0].at, one[0].cross.from.land) < 8f, "and it waits at the beach");
                var late = f.Add(boats[0], one[0].cross.from.water + Flat2(one[0].cross.from.water - one[0].cross.from.land).normalized * 30f, 0f, 0);
                Wait(g, 120f, () => one[0].aboard != null && one[0].hop >= 1f, ref trouble);
                Say(one[0].aboard == late, "the next boat with a deck fetches it");
                count = f.yours.Count;
                f.Hurt(late, 99999f, null);
                Say(f.yours.Count == count - 2 && f.Sinks == 1, "a boat that sinks takes them with it: " + g.hud.events.Last);
                Pass(g, 12f);
                Say(f.Sinks == 0, "and after a while it is gone");

                // Many boats, and how they fight.
                var sea = f.ways.Afloat(g.city.at + Vector3.right * 300f);
                foreach (var v in f.yours.ToList()) f.Remove(v);
                for (int i = 0; i < Fleet.MostBoats; i++) f.Add(boats[i % boats.Count], f.ways.Afloat(sea + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 14f), i * 50f, 0);
                g.orders.picked.Clear();
                g.orders.picked.AddRange(f.yours);
                var there = f.ways.Afloat(g.world.islands[3].at + (g.city.at - g.world.islands[3].at).normalized * 190f);
                g.orders.SendTo(there);
                float fleet = Wait(g, 260f, () => f.yours.All(v => !v.Moving), ref trouble);
                float closest = 99f;
                foreach (var a in f.yours) foreach (var b in f.yours) if (a != b) closest = Mathf.Min(closest, Flat(a.at, b.at));
                Say(fleet < 250f && closest > 6.5f && f.yours.All(v => Flat(v.at, there) < 45f) && trouble == null, $"{f.yours.Count} boats sail together: after {fleet:0} s they lie {closest:0.0} m apart at least. {trouble}");
                // All of it at once: how long a moment takes.
                var isleOf = f.ways.On(g.world.Yours);
                for (int i = 0; i < Fleet.Most; i++) f.Add(g.data.modern.book[i % 3], isleOf.Snap(g.city.at + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * 16f, 0), 0f, 0);
                g.data.modern.raids = 14;
                g.raids.Start();
                f.Send(f.yours.FindAll(v => v.Boat), g.city.at + Vector3.right * 260f);
                var clock = new List<double>();
                for (int i = 0; i < 900; i++) { var w = System.Diagnostics.Stopwatch.StartNew(); f.Step(0.1f, 0f); g.raids.Step(0.1f); g.towns.Step(0.1f); clock.Add(w.Elapsed.TotalMilliseconds); }
                clock.Sort();
                Say(g.raids.raiders.Count + g.raids.boats.Count >= 6 || g.data.modern.raids > 14, "a raid of eight on three boats");
                Say(clock[450] < 3 && clock[890] < 12, $"16 of yours and a raid at once take {clock[450]:0.0} ms a frame, one in a hundred more than {clock[890]:0.0}, at most {clock[899]:0.0}");
                foreach (var v in f.yours.Concat(f.others).ToList()) f.Remove(v);
                g.raids.boats.Clear();
                g.raids.raiders.Clear();
                f.trips.Clear();
                foreach (var arm in DesignParts.Boats.Where(p => p.slot == PartSlot.Weapon))
                {
                    var d = new Design { kind = 1, name = "mine", body = 1, main = Color.cyan }; d.Put("oars"); d.Put(arm.id);
                    var e = new Design { kind = 1, name = "foe", body = 1, main = Color.red }; e.Put("oars"); e.Put("ferry");
                    var me = f.Add(d, there, 0f, 0);
                    var foe = f.Add(e, f.ways.Afloat(there + Vector3.right * 16f), 0f, 1);
                    f.Attack(new List<Vehicle> { me }, foe);
                    float slow = 0f;
                    for (float t = 0f; t < 25f && foe.Stands; t += 0.05f) { g.Step(0.05f); slow = Mathf.Max(slow, foe.caught); }
                    float left = foe.strength / foe.most;
                    bool right = arm.arm switch { Arm.Horn or Arm.Gifts => left > 0.99f && foe.heart > 0f, Arm.Net => left < 1f && slow > 0f, _ => left < 0.8f };
                    Say(right, $"{arm.name}: after 25 s the other boat has {left:0.00} of its strength" + (foe.heart > 0f ? $", {foe.heart / foe.most:0.00} of its heart is moved" : ""));
                    f.Remove(me);
                    if (f.others.Contains(foe)) f.Remove(foe);
                }
            }
            finally { Tidy(); }
            Debug.Log(BoatCheck + "ferries check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
        static Vector3 Flat2(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// Lands so many vehicles of a page beside a city, as if a ferry had brought them.
        static List<Vehicle> LandAt(ModernWarGame g, ModernWarStage.Town t, int many, int page = 0, int side = 0)
        {
            // (Whoever comes with weapons means war.)
            if (side == 0 && t.Owner > 0) g.civs.Declare(t.Owner, true);
            var ways = g.fleet.ways.On(t.isle);
            var beach = g.fleet.ways.BeachFor(t.isle, t.At, 0, null);
            var all = new List<Vehicle>();
            for (int i = 0; i < many; i++) all.Add(g.fleet.Add(g.data.modern.book[page], ways.Snap(beach.land + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * 3.6f * Mathf.Sqrt(i), 0, beach.land), 0f, side));
            return all;
        }

        /// They break the towers, then the hall, and stay until the flag is up. Gives back how long it took. (Whoever flies or swims is left to those that can reach it.)
        static float Storm(ModernWarGame g, ModernWarStage.Town t, List<Vehicle> who, float most = 420f)
        {
            float time = 0f;
            string trouble = null;
            while (time < most && t.Owner != 0 && who.Any(v => v.Alive))
            {
                var us = who.FindAll(v => v.Alive);
                Target next = t.guards.Where(v => v.Stands && v.Land && Flat(v.at, t.At) < 60f).OrderBy(v => Flat(v.at, us[0].at)).FirstOrDefault<Target>() ?? t.towers.Where(x => x.Stands).OrderBy(x => Flat(x.at, us[0].at)).FirstOrDefault<Target>() ?? (g.towns.HallOf(t).Stands ? g.towns.HallOf(t) : null);
                if (next != null) { g.fleet.Attack(us, next); time += Follow(g, 60f, () => !next.Stands || !who.Any(v => v.Alive), ref trouble); }
                else { g.fleet.Send(us, t.At + Vector3.back * 14f); time += Follow(g, 12f, () => t.Owner == 0, ref trouble); }
            }
            return time;
        }

        /// Check: the other cities defend themselves, can be won, help you, and are remembered.
        [MenuItem("Spork/Check Sea Towns")]
        public static void CheckSeaTowns()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(BoatCheck + "towns: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                foreach (int map in new[] { 1, 4 })
                {
                    var s = OpenModernStage(map, false);
                    var ts = s.towns.all;
                    int towers = ts.Sum(t => t.towers.Count(x => x.Stands)), want = ts.Skip(1).Sum(t => t.towers.Count);
                    Say(ts.Count == 13 && ts.Skip(1).All(t => t.towers.Any(x => x.Stands) && t.hall.Stands && t.towers.Where(x => x.Stands).All(x => t.isle.Depth(x.at.x, x.at.z) < 0f && t.place.houses.All(h => Flat(h, x.at) > h.y + 1.8f))), $"map {map}: {ts.Count} cities, the others have {towers} towers of {want}, each on dry ground beside the houses");
                }
                var g = WithYard(7);
                var f = g.fleet;
                g.hud.canvas.enabled = true;
                var weak = g.towns.all.Skip(1).OrderBy(t => t.rank).First();
                var strong = g.towns.all.Skip(1).OrderBy(t => t.rank).Last();
                Say(weak.most < strong.most && weak.towers.Count < strong.towers.Count, $"the nearest is the weakest: {weak.towers.Count} towers and {weak.most} guards; the last has {strong.towers.Count} and {strong.most}");
                var alone = LandAt(g, weak, 1);
                Storm(g, weak, alone, 240f);
                Say(weak.Owner != 0 && !alone[0].Alive, "one alone can't take it");
                Pass(g, 60f);
                Say(weak.guards.Count == 0 && f.others.Count(v => !g.raids.guards.Contains(v)) == 0, "when it is quiet the guards go in again");
                float shells = g.Shells;
                int crews = f.Crews, parts = g.data.modern.parts.Count, day = g.ShellsASecond();
                var many = LandAt(g, weak, 5);
                many.AddRange(LandAt(g, weak, 1, 1));
                float took = Storm(g, weak, many);
                Say(weak.Owner == 0 && took < 400f, $"six take it in {took:0} s, {many.Count(v => v.Alive)} are left: " + g.hud.events.Last);
                Say(g.Shells > shells + 60f && g.data.modern.parts.Count == parts + 4 && g.data.modern.parts.Skip(parts).Count(p => HouseParts.Of(p) != null) == 2 && f.Crews == Mathf.Min(Fleet.Most, crews + 2) && g.ShellsASecond() > day, $"for that there are {g.Shells - shells:0} shells, 2 parts for vehicles and 2 for buildings, {f.Crews} crews instead of {crews}, and {g.ShellsASecond()} shells a day instead of {day}");
                Say(weak.place.owner == 0 && weak.place.flies == 0 && CityMoney.Feeling(weak.content) == 0 && weak.place.houses.Count > 0, "your flag is up, its houses stay, and its people are gloomy");
                g.Step(0.1f);
                float before = weak.content;
                foreach (var v in many) if (v.Alive) v.strength = v.most * 0.3f;
                f.Send(many.FindAll(v => v.Alive), weak.At + Vector3.back * 13f);
                Pass(g, 60f);
                Say(weak.content > before && many.Where(v => v.Alive).All(v => v.strength > v.most * 0.9f), $"they get used to you ({before:0.00} -> {weak.content:0.00}), and mend your vehicles");
                Say(weak.guards.Count == 0 && f.forts.Where(x => x.town == weak).All(x => x.side == 0), "its towers are yours");
                g.map.Open();
                g.Step(0.05f);
                g.map.Close();

                // Boats against the shore.
                var next = g.towns.all.Skip(1).Where(t => t.Owner != 0).OrderBy(t => f.ways.Beaches(t.isle).Min(b => Flat(b.water, t.At))).First();
                var tower = next.towers.Where(x => x.Stands).OrderBy(x => f.ways.Beaches(next.isle).Min(b => Flat(b.water, x.at))).First();
                var water = f.ways.Beaches(next.isle).OrderBy(b => Flat(b.water, tower.at)).First().water;
                var ship = f.Add(g.data.modern.boats[1], f.ways.Afloat(water + Flat2(water - tower.at).normalized * 16f), 0f, 0);
                f.Attack(new List<Vehicle> { ship }, tower);
                float whole = tower.strength;
                Pass(g, 30f);
                Say(true, $"note: a boat {Flat(water, tower.at):0} m from a tower (it reaches {ship.n.reach:0} m) leaves it {tower.strength / whole:0.00} of its strength in 30 s");
                if (ship.Alive) f.Remove(ship);

                // Saved.
                foreach (var x in strong.towers.Take(1)) f.Hurt(x, 99999f, null);
                Say(strong.towers.Count(x => x.Stands) == strong.towers.Count - 1, "a tower falls: " + g.hud.events.Last);
                g.Gather();
                g = StartModern(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data)));
                f = g.fleet;
                Pass(g, 0.3f);
                var again = g.towns.all.Find(t => t.place.at == weak.place.at);
                var hurt = g.towns.all.Find(t => t.place.at == strong.place.at);
                Say(again.Owner == 0 && again.place.flies == 0 && again.content > 0.05f && hurt.towers.Count(x => x.Stands) == hurt.towers.Count - 1, "saved and opened again: it is still yours, and the tower is still down");
                // An old save knows nothing of this.
                var old = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data));
                old.modern.towns.Clear();
                old.modern.boats.Clear();
                old.modern.game = 0;
                g = StartModern(old);
                Pass(g, 0.3f);
                Say(g.towns.all.Count(t => t.Owner == 0) == 1 && g.data.modern.boats.Count == 3 && g.data.modern.game != 0, "a save from before the boats opens, too");
                Say(g.towns.all.Skip(1).All(t => t.towers.Any(x => x.Stands)), "and every city has its towers");
            }
            finally { Tidy(); }
            Debug.Log(BoatCheck + "towns check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: your city can be lost and won back; when the last one is lost, three mornings lead back, and each of them is safe.
        [MenuItem("Spork/Check Losing")]
        public static void CheckLosing()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(BoatCheck + "losing: " + (ok ? "ok    " : "WRONG ") + what); }
            string dir = Path.GetFullPath("Logs/mornings");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            try
            {
                SaveGame.pathOverride = Path.Combine(dir, "save.json");
                var g = StartModern(WarStageGame.OnItsOwn(1));
                SaveGame.pathOverride = Path.Combine(dir, "save.json");
                AutoSave.On = true;
                g.Shells = 200000;
                Pass(g, 3f);
                Say(g.mornings.kept == 1 && g.mornings.All().Count == 1 && g.mornings.All()[0].picture != null && g.mornings.All()[0].picture.width == 360, "the very first morning is kept, with a picture");
                PullAll(g, 6);
                PutSomewhere(g, CityKind.Yard);
                for (int i = 0; i < 4; i++) PutSomewhere(g, CityKind.Home);
                foreach (var b in g.city.buildings) if (b.growth != null) { b.grown = 1f; b.growth.Show(1f); }
                g.city.changed = true;
                var m = g.data.modern;
                m.raidIn = 99999f;
                void Dawn() { g.day.time = DayCycle.DawnAt - 0.003f; Pass(g, 4f); g.day.time = 0.1f; Pass(g, 1f); }
                for (int i = 0; i < 4; i++) Dawn();
                var all = g.mornings.All();
                Say(m.days == 4 && all.Count == 4 && string.Join(",", all.Select(x => x.Day)) == "5,4,3,1", "after four more dawns there are the mornings of day " + string.Join(", ", all.Select(x => x.Day)));

                // An enemy at the gate: this dawn isn't kept, until he is gone.
                var foe = g.fleet.Add(g.data.modern.book[0], g.fleet.ways.On(g.city.isle).Snap(g.city.at + Vector3.back * 60f, 0), 0f, 1);
                int kept = g.mornings.kept;
                Dawn();
                Say(g.mornings.kept == kept && m.days == 5, "with an enemy near no morning is kept");
                g.fleet.Remove(foe);
                Pass(g, 1f);
                Say(g.mornings.kept == kept + 1, "as soon as he is gone it is");

                // Two towns. The first city falls to a real raid.
                var weak = g.towns.all.Skip(1).OrderBy(t => t.rank).First();
                g.towns.Take(weak, 0);
                m.raids = Raids.OnlyShells + 5;
                bool ours = false;
                for (int i = 0; i < 12 && !ours; i++) { g.raids.Start(); ours = g.hud.events.Last.Contains("to your city"); if (!ours) { foreach (var b in g.raids.boats.ToList()) g.fleet.Remove(b); g.raids.boats.Clear(); g.raids.raiders.Clear(); } }
                Say(ours, "a raid that wants the city: " + g.hud.events.Last);
                float t0 = Ashore(g), t1 = 0f;
                Say(t0 >= 40f, $"it lands after {t0:0} s");
                for (; t1 < 320f && g.city.owner == 0; t1 += 0.1f) g.Step(0.1f);
                Say(g.city.owner != 0 && !g.mornings.CardShowing, $"nobody defends it: after {t1:0} s it is lost: " + g.hud.events.Last);
                Say(g.pretend.cities[0].flies == g.city.owner && g.fleet.Yard == null && g.fleet.Maker(0) != null, "another flag flies there, and vehicles are built in the other city");
                Pass(g, 0.2f);
                g.tools.Pick(CityTools.Tool.Street);
                Say(g.tools.tool == CityTools.Tool.None && !g.hud.bar.street.interactable, "nothing can be built there: " + g.hud.bar.Hint);
                Pass(g, 5f);
                Say(t1 > 38f, $"there were {t0:0} s before they came, and {t1:0} s more to stop them");
                float shells = g.Shells;
                float due = 0f;
                for (int i = 0; i < 390; i++) { g.Step(0.2f); due += weak.ShellsASecond * 0.2f; }
                Say(Mathf.Abs(g.Shells - shells - due) < due * 0.01f, $"it brings nothing any more ({g.Shells - shells:0} shells in a tenth of a day, {due:0} of them from the other one)");
                g.fleet.Build(m.book[0]);
                Pass(g, 45f);
                Say(g.fleet.yours.Count == 1 && g.world.Nearest(g.fleet.yours[0].at) == weak.isle, "the city you have won builds a vehicle");

                // Saved while it is lost, and won back.
                g.Gather();
                g = StartModern(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data)));
                SaveGame.pathOverride = Path.Combine(dir, "save.json");
                m = g.data.modern;
                m.raidIn = 99999f;
                Pass(g, 0.3f);
                Say(g.city.owner != 0 && g.towns.Home.Owner != 0 && g.pretend.cities[0].flies != 0, "saved and opened again: it is still lost");
                foreach (var v in g.fleet.yours.ToList()) g.fleet.Remove(v);
                var us = LandAt(g, g.towns.Home, 8);
                float back = Storm(g, g.towns.Home, us);
                Say(g.city.owner == 0, $"won back in {back:0} s: " + g.hud.events.Last);
                Say(g.city.buildings.Exists(b => b.kind == CityKind.Yard) && g.fleet.Yard != null && g.city.Count(CityKind.Home) >= 2, "with everything that still stands there");
                Pass(g, 1f);
                g.tools.Pick(CityTools.Tool.Street);
                Say(g.tools.tool == CityTools.Tool.Street && g.hud.bar.street.interactable, "and one can build again");
                g.tools.Cancel();

                // The last one.
                int days = m.days;
                AutoSave.On = true;
                g.towns.Take(g.towns.all.Find(t => t.place.at == weak.place.at), 3);
                Say(!g.mornings.CardShowing, "one of two lost: it goes on");
                g.towns.Take(g.towns.Home, 2);
                Say(g.mornings.CardShowing && !g.Save(), "the last one is lost, and that isn't saved");
                g.Escape();
                Pass(g, 5f, 0.05f);
                var card = g.mornings.Card;
                Say(card != null && card.mornings.Count == 4 && g.view.distance > 400f && !g.Paused, $"the view rises, and the card offers {card?.mornings.Count} mornings");
                for (int i = 0; i < card.mornings.Count; i++)
                {
                    card.mornings[i].onClick.Invoke();
                    Say(MainMenu.LastLoad == ModernWarGame.SceneName, "a click opens the stage again");
                    var d = SaveGame.TakePending(ModernWarGame.SceneName);
                    var h = StartModern(d);
                    SaveGame.pathOverride = Path.Combine(dir, "save.json");
                    AutoSave.On = false;
                    float least = 99f;
                    bool held = true;
                    for (float t = 0f; t < 60f; t += 0.2f) { h.Step(0.2f); held &= h.city.owner == 0 && !h.mornings.CardShowing; foreach (var v in h.fleet.others) if (!h.raids.guards.Contains(v)) least = Mathf.Min(least, Flat(v.at, h.city.at)); }
                    Say(held && least > 60f, $"day {d.modern.days + 1}: yours, and for a minute nobody comes near");
                }
                card.menu.onClick.Invoke();
                Say(MainMenu.LastLoad == MainMenu.SceneName, "and there is the way to the main menu");
            }
            finally { Tidy(); }
            Debug.Log(BoatCheck + "losing check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures: hulls and parts, the maker, the harbour, a ferry, a fight at sea, a city that is taken, and the card at the end.
        [MenuItem("Spork/Render Boat Previews")]
        public static void RenderBoatPreviews() { BoatShelf(); BoatScenes(); }

        /// The boats and their parts, one beside the other.
        public static void BoatShelf()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                var sea = g.fleet.ways.Afloat(g.world.Yours.at + Vector3.right * 330f);
                var colours = new[] { g.Colour, new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) };
                string[] move = { "oars", "sails", "paddles", "screws" }, arm = { "boat-thrower", "boat-rattler", "boat-ram", "boat-net", "boat-horn", "boat-gifts" }, deck = { "ferry", "cart", "cabin", "nest" }, armour = { "boat-planks", "boat-scales", "boat-iron", "boat-quills" }, charm = { "boat-horns", "boat-lantern", "boat-shell", "boat-pennant" };
                for (int sheet = 0; sheet < 3; sheet++)
                {
                    var made = new List<Vehicle>();
                    for (int i = 0; i < 8; i++)
                    {
                        var d = new Design { kind = 1, name = "x", main = colours[(i + sheet) % 4], body = i % 4 };
                        d.Put(move[(i + i / 4 + sheet) % 4]);
                        d.Put(arm[(i + sheet * 2) % 6]);
                        d.Put(deck[sheet == 2 ? 0 : (i + sheet) % 4]);
                        if (i % 3 > 0) d.Put(armour[(i + sheet) % 4]);
                        d.Put(charm[(i + sheet) % charm.Length]);
                        var v = g.fleet.Add(d, sea + new Vector3((i % 4 - 1.5f) * 17f, 0f, (i / 4 - 0.5f) * -20f), 205f, 0);
                        v.pace = 0f;
                        made.Add(v);
                    }
                    if (sheet == 2) foreach (var b in made.ToList()) for (int s = 0; s < b.n.carries; s++) { var c = g.fleet.Add(g.data.modern.book[s % 3], g.city.at, 0f, 0); g.fleet.Board(c, b); c.hop = 1f; }
                    g.LookAt(sea, 56f);
                    foreach (var v in g.fleet.yours) if (v.aboard != null) v.Ride(0.1f);
                    for (int i = 0; i < 4; i++) Render(g.cam, Path.Combine(outDir, $"boats-{sheet}.png"));
                    g.LookAt(made[1].at, 20f, 30f);
                    for (int i = 0; i < 4; i++) Render(g.cam, Path.Combine(outDir, $"boats-{sheet}-near.png"));
                    foreach (var v in g.fleet.yours.ToList()) if (v.Boat) g.fleet.Remove(v);
                }
                foreach (var (page, folder) in new[] { (0, 0), (1, 1), (2, DesignMaker.Paint) })
                {
                    g.OpenMaker(page, 1);
                    g.maker.OpenFolder(folder);
                    g.Step(1f);
                    UiKit.CaptureWith(g.maker.canvas, g.cam);
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, $"boats-maker-{page}.png"));
                    g.maker.Finish();
                    g.hud.bar.CloseCards();
                }
                Debug.Log("[Spork] boat shelf done");
            }
            finally { Tidy(); }
        }

        public static void BoatScenes()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = WithYard(5, 1);
                var f = g.fleet;
                var h = WithHarbour(g);
                var sky = Object.FindAnyObjectByType<SkyLight>();
                void Shot(string name, Canvas canvas = null)
                {
                    if (canvas != null) UiKit.CaptureWith(canvas, g.cam);
                    if (sky != null) sky.Whole();
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, "boats-" + name + ".png"));
                }
                float Yaw(Vector3 v) => Quaternion.LookRotation(Flat2(v)).eulerAngles.y;
                var boats = g.data.modern.boats;
                f.Build(boats[0]);
                f.Build(boats[1]);
                Pass(g, 75f);
                g.hud.bar.OpenVehicles(1);
                g.LookAt(Vector3.Lerp(h.at, f.yours[0].at, 0.5f), 46f, h.yaw + 150f);
                Shot("harbour", g.hud.canvas);
                g.hud.bar.CloseCards();
                // A ferry.
                var land = f.ways.On(g.world.Yours);
                var near = g.towns.all.Skip(1).OrderBy(t => t.rank).First();
                var mine = new List<Vehicle>();
                for (int i = 0; i < 3; i++) mine.Add(f.Add(g.data.modern.book[i], land.Snap(g.city.at + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 9f, 0), 0f, 0));
                g.orders.picked.AddRange(mine);
                g.orders.SendTo(near.isle == g.world.Yours ? g.world.islands[1].at : near.At);
                string trouble = null;
                Wait(g, 200f, () => mine.Any(v => v.aboard != null), ref trouble);
                Pass(g, 0.7f, 0.05f);
                var ferry = mine.Find(v => v.aboard != null).aboard;
                g.LookAt(ferry.at, 30f, Yaw(mine[0].cross.from.water - mine[0].cross.from.land) + 125f);
                Shot("load", g.hud.canvas);
                Wait(g, 60f, () => mine.All(v => v.aboard != null && v.hop >= 1f), ref trouble);
                Pass(g, 12f);
                g.LookAt(ferry.at, 27f, ferry.yaw + 145f);
                Pass(g, 0.3f, 0.05f);
                Shot("sail", g.hud.canvas);
                // At sea.
                foreach (var v in f.yours.ToList()) if (!v.Boat) f.Remove(v);
                var there = f.ways.Afloat(ferry.at);
                var dice = new System.Random(3);
                for (int i = 0; i < 3; i++) f.Add(Design.SurpriseBoat(dice, p => true, new Color(0.93f, 0.4f, 0.32f), true), f.ways.Afloat(there + new Vector3(i * 13f - 13f, 0f, 24f)), 180f, 2);
                for (int i = 0; i < 2; i++) f.Add(boats[1 + i % 2], f.ways.Afloat(there + new Vector3(i * 14f - 7f, 0f, -6f)), 0f, 0);
                Pass(g, 6f, 0.05f);
                g.LookAt(there + Vector3.forward * 9f, 48f, 60f);
                Shot("fight", g.hud.canvas);
                f.Hurt(f.others.First(v => v.Boat), 99999f, null);
                Pass(g, 4f, 0.05f);
                Shot("sink");
                // A city that is stormed.
                foreach (var v in f.yours.Concat(f.others).ToList()) if (!g.raids.guards.Contains(v)) f.Remove(v);
                Pass(g, 1f);
                g.LookAt(near.At, 78f, 20f);
                Shot("town");
                var us = LandAt(g, near, 7);
                foreach (var v in us) v.at = f.ways.On(near.isle).Snap(near.At + Quaternion.Euler(0f, us.IndexOf(v) * 14f, 0f) * Vector3.forward * 58f, 0);
                f.Attack(us, near.towers.First(x => x.Stands));
                Pass(g, 9f, 0.05f);
                g.LookAt(us[3].at, 48f, 30f);
                Shot("storm", g.hud.canvas);
                foreach (var x in near.towers) if (x.Stands) f.Hurt(x, 99999f, null);
                foreach (var v in near.guards.ToList()) f.Remove(v);
                near.guards.Clear();
                near.ready = 0f;
                f.Hurt(near.hall, 99999f, null);
                f.Send(us.FindAll(v => v.Alive), near.At + Vector3.back * 14f);
                for (float t = 0f; t < 60f && near.progress < 0.75f; t += 0.05f) g.Step(0.05f);
                g.LookAt(near.At, 44f, 20f);
                Shot("flag", g.hud.canvas);
                Pass(g, 4f);
                g.map.Open();
                Shot("map", g.map.canvas);
                g.map.Close();
                // A raid.
                g.data.modern.raids = 9;
                g.raids.Start();
                Pass(g, 20f);
                g.LookAt(g.raids.BoatAt.Value, 46f, g.raids.boats[0].yaw + 140f);
                Shot("raid", g.hud.canvas);
                // The end.
                SaveGame.pathOverride = Path.GetFullPath("Logs/mornings-shown/save.json");
                AutoSave.On = true;
                foreach (var v in f.others.ToList()) f.Remove(v);
                g.raids.boats.Clear();
                g.raids.raiders.Clear();
                g.trial = false;
                Pass(g, 3f);
                for (int i = 0; i < 3; i++) { g.day.time = DayCycle.DawnAt - 0.002f; Pass(g, 3f + i * 3f); g.day.time = 0.15f + i * 0.15f; Pass(g, 1f); }
                foreach (var t in g.towns.Held.ToList()) g.towns.Take(t, 2);
                Pass(g, 6f, 0.05f);
                Shot("fallen", g.mornings.Card.canvas);
                Debug.Log("[Spork] boat scenes done");
            }
            finally { Tidy(); }
        }
    }
}

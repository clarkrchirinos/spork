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
    /// The checks and pictures of the aircraft: their designs and maker, the airfield, flying, and fights in the air.
    public static partial class SporkBuilder
    {
        const string AirCheck = "[Spork] aircraft ";

        static Design Plane(int body, params string[] parts) { var d = new Design { kind = 2, name = "try", body = body, main = Color.cyan }; foreach (var p in parts) d.Put(p); return d; }

        /// A city with an airfield that is finished, homes and towers.
        static ModernWarGame WithField(int homes, int towers = 0, bool yard = true)
        {
            StageHandoff.StoreModern(WarStageGame.OnItsOwn(1), true);
            var g = StartStage<ModernWarGame>(ModernScenePath);
            g.Shells = 360000;
            PullAll(g, 6);
            if (!PutSomewhere(g, CityKind.Airfield)) throw new System.Exception("no room for an airfield");
            if (yard) PutSomewhere(g, CityKind.Yard);
            for (int i = 0; i < homes; i++) PutSomewhere(g, CityKind.Home);
            for (int i = 0; i < towers; i++) PutSomewhere(g, CityKind.Tower);
            foreach (var b in g.city.buildings) if (b.growth != null) { b.grown = 1f; b.growth.Show(1f); }
            g.city.changed = true;
            g.data.modern.raidIn = 99999f;
            Pass(g, 0.3f);
            return g;
        }

        /// Check: the parts of aircraft, how they fit, and their maker.
        [MenuItem("Spork/Check Air Designs")]
        public static void CheckAirDesigns()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(AirCheck + "designs: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                foreach (var p in DesignParts.Planes.Where(p => p.slot == PartSlot.Charm))
                {
                    var with = Plane(0, "broadwings", "puller", "air-thrower");
                    var a = with.Numbers();
                    with.Put(p.id);
                    var b = with.Numbers();
                    bool better = b.speed > a.speed || b.strength > a.strength || b.reach > a.reach || b.climb > a.climb, worse = b.speed < a.speed || b.strength < a.strength || b.work > a.work;
                    if (!better || !worse) Say(false, $"{p.name} makes something better and something worse");
                }
                foreach (var slot in new[] { PartSlot.Body, PartSlot.Wings, PartSlot.Moves, PartSlot.Tail, PartSlot.Weapon })
                {
                    var all = DesignParts.Planes.Where(p => p.slot == slot).ToList();
                    var best = all.FirstOrDefault(a => all.All(b => a == b || a.speed >= b.speed && a.strength >= b.strength && a.reach >= b.reach && a.climb >= b.climb && a.work <= b.work && a.hit / a.every >= b.hit / b.every));
                    Say(all.Count >= 3 && best == null, $"{all.Count} of {slot}, none is the best at everything {best?.name}");
                }
                int start = DesignParts.Planes.Count(p => p.start), many = DesignParts.Planes.Length;
                Say(many >= 20 && start * 2 >= many && start < many && DesignParts.Planes.Where(p => !p.start).All(p => DesignParts.Won.Contains(DesignParts.WonBy(p))), $"{start} of {many} parts are there from the start, all others can be won");
                Say(DesignParts.Won.Distinct().Count() == DesignParts.Won.Length && DesignParts.Won.All(id => DesignParts.Of(id) != null && !DesignParts.Of(id).start), $"{DesignParts.Won.Length} parts are won one after the other");
                var book = Design.AirStarters(Color.red);
                Say(book.All(d => d.Missing() == null && d.Air && d.parts.All(p => p.Def.start)), "the three aircraft in the book can be built at once: " + string.Join("; ", book.Select(d => { var n = d.Numbers(); return $"{d.name} {n.speed:0.0} m/s, {n.strength:0} strong, {n.Damage:0.0} damage, turning {n.climb:0.00}, {n.price} shells"; })));
                Say(Plane(0, "puller", "air-thrower").Missing() == "wings" && Plane(1, "puller", "air-thrower").Missing() == null && Plane(0).Missing() == "wings, an engine and a weapon", "without a balloon it needs wings: " + Plane(0).Missing());
                var v = new GameObject("try").AddComponent<VehicleBody>();
                int built = 0, off = 0;
                var times = new List<double>();
                v.Build(Plane(0, "broadwings", "puller", "air-thrower"), true);
                for (int body = 0; body < DesignParts.Crafts.Length; body++)
                    foreach (var p in DesignParts.Planes)
                    {
                        if (p.slot == PartSlot.Body) continue;
                        var d = Plane(body, "broadwings", "puller", "fishtail", "air-thrower");
                        d.Put(p.id);
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        v.Build(d, true);
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        built++;
                        var boxes = new List<(DesignPart part, Bounds box)>();
                        foreach (var (part, model) in v.models)
                        {
                            var at = model.GetComponent<MeshFilter>().sharedMesh.vertices;
                            var b = new Bounds(model.TransformPoint(at[0]), Vector3.zero);
                            foreach (var q in at) b.Encapsulate(model.TransformPoint(q));
                            boxes.Add((part, b));
                        }
                        var hull = v.hull.GetComponent<MeshRenderer>().bounds;
                        hull.Expand(0.9f);
                        // (A propeller may sit out on a wing or on an arm.)
                        for (int i = 0; i < boxes.Count; i++)
                        {
                            var (part, b) = boxes[i];
                            bool held = hull.Intersects(b) || part.Def.slot == PartSlot.Moves && boxes.Where((_, k) => k != i).Any(x => hull.Intersects(x.box) && x.box.Intersects(b));
                            if (!held || b.min.y < -0.05f || b.size.magnitude > 10f) { off++; Debug.Log($"[Spork] {part.id} on body {body}: {b}, hull {hull}"); }
                        }
                    }
                Say(off == 0, $"{built} times a part on a body: each sits on it and over the ground");
                times.Sort();
                Say(times[times.Count / 2] < 35, $"building one takes {times[times.Count / 2]:0} ms (at most 35), the longest {times[times.Count - 1]:0} ms");
                var dice = new System.Random(4);
                Say(Enumerable.Range(0, 100).Select(i => Design.SurpriseAir(dice, p => p.start, Color.red, i % 2 == 0)).All(d => d.Missing() == null && d.parts.All(p => p.Def.start)), "100 surprises can all be built from the parts there are");
                Object.DestroyImmediate(v.gameObject);

                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                g.OpenMaker(0, 2);
                var m = g.maker;
                g.Step(0.05f);
                Say(m.IsOpen && m.Design.Air && m.Design.name == book[0].name, $"the maker opens with the {m.Design.name}");
                Say(m.folderButtons.Take(7).Select(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text).SequenceEqual(new[] { "Blocks", "Wings", "Engines", "Tail", "Weapon", "Windows", "Extras" }), "seven shelves of its own");
                m.Put(DesignParts.Of("whale")); m.Put(DesignParts.Of("twowings")); m.Put(DesignParts.Of("pushers")); m.Put(DesignParts.Of("air-horn"));
                Say(m.Design.body == 1 && m.Design.In(PartSlot.Wings).id == "twowings" && m.Design.parts.Any(p => p.id == "pushers") && m.Design.In(PartSlot.Weapon).id == "air-horn", "a balloon, double wings, two pushers and a horn");
                Say(!m.Put(DesignParts.Of("feathers")), "a part that isn't won yet stays on the shelf");
                // A wing is grabbed with the mouse and dragged away.
                void Mouse(Vector2 at, bool press, bool down) { m.Mouse(at, false, press, down, 0f, Vector2.zero, 0.05f); g.Step(0.05f); }
                m.Put(DesignParts.Of("bumble")); m.Put(DesignParts.Of("broadwings"));
                g.Step(0.05f);
                var wing = m.body.models.First(x => x.part.id == "broadwings").model;
                var mesh = wing.GetComponent<MeshFilter>().sharedMesh;
                var (vs, ts) = (mesh.vertices, mesh.triangles);
                // (In the middle of its biggest piece that is turned to us.)
                Vector3 grip = Vector3.zero;
                float size = 0f;
                for (int i = 0; i < ts.Length; i += 3)
                {
                    Vector3 a = wing.TransformPoint(vs[ts[i]]), b = wing.TransformPoint(vs[ts[i + 1]]), c = wing.TransformPoint(vs[ts[i + 2]]), mid = (a + b + c) / 3f;
                    float seen = Vector3.Dot(Vector3.Cross(b - a, c - a), (g.cam.transform.position - mid).normalized);
                    if (seen > size && Vector3.ProjectOnPlane(mid - m.body.transform.position, m.body.transform.forward).magnitude > 0.6f) (size, grip) = (seen, mid);
                }
                Vector2 grab = g.cam.WorldToScreenPoint(grip);
                Mouse(grab, false, false);
                bool found = m.Hover?.id == "broadwings";
                Mouse(grab, true, true);
                Mouse(new Vector2(g.cam.pixelWidth * 0.5f, 4f), false, true);
                Mouse(new Vector2(g.cam.pixelWidth * 0.5f, 4f), false, false);
                Say(found, $"the mouse finds the wing (it says {m.Hover?.id ?? "nothing"})");
                Say(m.Design.In(PartSlot.Wings) == null && m.Design.Missing() == "wings", "a wing is dragged off, and it says what is needed: " + m.Design.Missing());
                m.Surprise();
                Say(m.Design.Air && m.Design.Missing() == null, "a surprise is an aircraft, too");
                m.Choose(3);
                Say(g.data.modern.aircraft.Count == 4 && m.Design.Air && g.data.modern.book.Count == 3 && g.data.modern.boats.Count == 3, "a new page in the book of aircraft");
                g.Escape();
                Say(!m.IsOpen && g.hud.bar.VehiclesOpen && g.hud.bar.Hint.Contains("airfield"), "back at the row of aircraft: " + g.hud.bar.Hint);
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(AirCheck + "designs check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Lets time pass and looks whether somebody flies too low, or stands in the air.
        static float Aloft(ModernWarGame g, float secs, System.Func<bool> until, ref string trouble, float dt = 0.1f)
        {
            float t = 0f;
            for (; t < secs && !until(); t += dt)
            {
                g.Step(dt);
                foreach (var v in g.fleet.yours.Concat(g.fleet.others))
                {
                    if (!v.Air || v.down) continue;
                    if (float.IsNaN(v.at.x)) trouble ??= "nowhere at all";
                    float over = v.at.y - Mathf.Max(0f, g.world.Height(v.at.x, v.at.z));
                    // (Who has just started or lands may be low.)
                    if (over < 4f && v.order != Vehicle.Order.Home && !(v.Team == 0 && g.fleet.Airfield != null && Flat(v.at, g.fleet.Airfield.at) < 22f)) trouble ??= $"{v.design.name} is only {over:0.0} m over the ground at {v.at}";
                    if (over < -0.1f) trouble ??= $"{v.design.name} is in the ground at {v.at}";
                    if (!v.design.Hangs && v.pace < 1.4f && v.order != Vehicle.Order.Home && v.sinceHit > 1f && v.caught <= 0f && t > 6f) trouble ??= $"{v.design.name} stands still in the air";
                }
            }
            return t;
        }

        /// Check: the airfield builds what is ordered; they fly over everything, circle, come home, land, are mended and saved.
        [MenuItem("Spork/Check Flying")]
        public static void CheckFlying()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(AirCheck + "flying: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                string trouble = null;
                var bare = OpenModernStage(1, false);
                Say(bare.fleet.Wrong(bare.data.modern.aircraft[0]).Contains("airfield"), "without an airfield: " + bare.fleet.Wrong(bare.data.modern.aircraft[0]));
                var g = WithField(2);
                var f = g.fleet;
                var book = g.data.modern.aircraft;
                float shells = g.Shells;
                for (int i = 0; i < 3; i++) Say(f.Build(book[i]), $"the {book[i].name} is ordered");
                Say(Mathf.Abs(shells - g.Shells - book.Sum(d => d.Numbers().price)) < 1f && f.jobs.Count == 3, $"they cost {shells - g.Shells:0} shells");
                float t = Aloft(g, 200f, () => f.yours.Count == 3, ref trouble);
                Say(f.yours.Count == 3 && f.yours.All(v => v.Air && v.down), $"after {t:0} s three stand on the airfield");
                float gap = 99f;
                for (int i = 0; i < 3; i++) for (int k = i + 1; k < 3; k++) gap = Mathf.Min(gap, Flat(f.yours[i].at, f.yours[k].at));
                Say(gap > 4.5f && f.yours.All(v => Flat(v.at, f.Airfield.at) < 7f), $"beside each other, {gap:0.0} m apart");
                Say(g.hud.events.Last.Contains("aircraft") || g.data.modern.flown == 3, "the first one is welcomed");

                // With the mouse to the next island, over the sea.
                var next = g.pretend.cities.Where(c => c.isle != 0 && c.empty && !c.lookout).OrderBy(c => Flat(c.at, g.city.at)).First();
                var isle = g.world.islands.Where(i => i != g.world.Yours).OrderBy(i => Flat(i.at, g.city.at)).First();
                g.orders.picked.Clear();
                g.orders.picked.Add(f.yours[0]);
                var goal = isle.at + new Vector3(20f, 0f, 10f);
                float far = Flat(goal, f.yours[0].at);
                g.orders.Right(Down(goal));
                var one = f.yours[0];
                Say(one.Moving && one.order == Vehicle.Order.Go, "it is sent with the right button: " + g.orders.Words());
                t = Aloft(g, 90f, () => !one.Moving, ref trouble);
                Say(!one.Moving && Flat(one.at, goal) < 16f && t < 30f, $"it is on the next island, {far:0} m away, after {t:0} s ({far / t:0.0} m/s)");
                float most = 0f, turned = 0f, last = one.yaw;
                Aloft(g, 20f, () => { most = Mathf.Max(most, Flat(one.at, goal)); turned += Mathf.Abs(Mathf.DeltaAngle(last, one.yaw)); last = one.yaw; return false; }, ref trouble);
                Say(most < 24f && turned > 500f, $"it goes round there, never further than {most:0} m away, {turned / 360f:0.0} times in 20 s");

                // One under a balloon hangs still.
                var slow = f.yours[1];
                f.Send(new List<Vehicle> { slow }, g.city.at + Vector3.right * 60f);
                Aloft(g, 60f, () => !slow.Moving, ref trouble);
                Aloft(g, 4f, () => false, ref trouble);
                var was = slow.at;
                Aloft(g, 10f, () => false, ref trouble);
                Say(Flat(was, slow.at) < 3.5f, $"the {slow.design.name} hangs still ({Flat(was, slow.at):0.0} m in 10 s)");

                // Over the highest mountain of every island.
                float least = 99f, highest = 0f;
                foreach (var i in g.world.islands)
                {
                    Vector3 top = i.at;
                    for (float x = -160f; x <= 160f; x += 10f) for (float z = -160f; z <= 160f; z += 10f) if (i.Height(i.at.x + x, i.at.z + z) > i.Height(top.x, top.z)) top = new Vector3(i.at.x + x, 0f, i.at.z + z);
                    var way = Quaternion.Euler(0f, i.at.x, 0f) * Vector3.forward;
                    one.at = new Vector3(top.x, 0f, top.z) - way * 190f;
                    one.Begin(g.world, false);
                    one.yaw = Quaternion.LookRotation(way).eulerAngles.y;
                    f.Send(new List<Vehicle> { one }, new Vector3(top.x, 0f, top.z) + way * 150f);
                    Aloft(g, 40f, () => { least = Mathf.Min(least, one.at.y - Mathf.Max(0f, g.world.Height(one.at.x, one.at.z))); return !one.Moving; }, ref trouble);
                    highest = Mathf.Max(highest, i.Height(top.x, top.z));
                }
                Say(least > 4f, $"over the top of each island (up to {highest:0} m) it stays at least {least:0.0} m over the ground");

                // Six at most; home, three land and three wait above.
                for (int i = 0; i < 3; i++) f.Add(book[i % 2], g.city.at + new Vector3(60f + i * 12f, 0f, 60f), 0f, 0);
                Say(f.Wrong(book[0]) != null && f.Wrong(book[0]).Contains("6"), "with six it is full: " + f.Wrong(book[0]));
                foreach (var v in f.yours) v.strength = v.most * 0.5f;
                g.orders.picked.Clear();
                g.orders.picked.AddRange(f.yours);
                g.orders.Mend();
                t = Aloft(g, 120f, () => f.yours.Count(v => v.down) == 3 && f.yours.All(v => !v.Moving), ref trouble);
                Say(f.yours.Count(v => v.down) == 3 && f.yours.All(v => Flat(v.at, f.Airfield.at) < 26f), $"all come home in {t:0} s: {f.yours.Count(v => v.down)} land, the others wait over the airfield");
                foreach (var v in f.yours.Where(v => v.down)) if (Mathf.Abs(v.at.y - f.Airfield.at.y - 0.2f) > 0.3f) trouble ??= $"{v.design.name} stands {v.at.y - f.Airfield.at.y:0.0} m over the airfield";
                Aloft(g, 25f, () => false, ref trouble);
                Say(f.yours.All(v => v.strength > v.most * 0.95f), $"and are mended ({f.yours.Min(v => v.strength / v.most):0.00})");
                Say(trouble == null, "nobody flew too low or stood still in the air. " + trouble);

                // Saved and opened again.
                f.Send(new List<Vehicle> { f.yours[0] }, goal);
                Aloft(g, 5f, () => false, ref trouble);
                int stood = f.yours.Count(v => v.down);
                float[] left = f.yours.Select(v => v.strength / v.most).ToArray();
                var at = f.yours.Select(v => v.at).ToArray();
                g.Gather();
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data));
                StageHandoff.StoreModern(data, true);
                var g2 = StartStage<ModernWarGame>(ModernScenePath);
                Say(g2.fleet.yours.Count == 6 && g2.fleet.yours.Count(v => v.down) == stood && g2.fleet.yours.Select((v, i) => Flat(v.at, at[i])).All(d => d < 0.5f), $"saved and opened again: {g2.fleet.yours.Count(v => v.down)} stand on the airfield, the others fly where they were");
                Say(g2.data.modern.aircraft.Count == 3, "with their book");
                // A game from before there were aircraft.
                data.modern.aircraft.Clear();
                data.modern.vehicles.Clear();
                StageHandoff.StoreModern(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), true);
                var g3 = StartStage<ModernWarGame>(ModernScenePath);
                Say(g3.data.modern.aircraft.Count == 3, "an older game gets the book, too");
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(AirCheck + "flying check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Check: what aircraft are good and bad against, that they can't take a city alone, and what the flying peoples do with theirs.
        [MenuItem("Spork/Check Air Fights")]
        public static void CheckAirFights()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(AirCheck + "fight: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                string trouble = null;
                var g = WithField(4, 0);
                var f = g.fleet;
                var air = g.data.modern.aircraft;
                var land = f.ways.On(g.world.Yours);
                var field = land.Snap(g.city.at + Vector3.forward * 45f, 0);
                void Empty() { foreach (var v in f.yours.Concat(f.others).ToList()) if (!g.raids.guards.Contains(v)) f.Remove(v); }
                // A few against a few that take as long to build, many times; how often do the first ones win, and how much is left?
                (int won, int of) Duel(Design a, Design b, int many = 2, int times = 4)
                {
                    int won = 0;
                    for (int n = 0; n < times; n++)
                    {
                        Empty();
                        int enough = Mathf.Max(1, Mathf.RoundToInt(many * a.Numbers().work / b.Numbers().work));
                        for (int i = 0; i < many; i++) f.Add(a, field + new Vector3(i * 6f, 0f, -14f - n), 0f, 0);
                        for (int i = 0; i < enough; i++) f.Add(b, b.Air ? field + new Vector3(i * 7f, 0f, 14f) : land.Snap(field + new Vector3(i * 6f, 0f, 14f), b.Numbers().Grade), 180f, 1);
                        var foes = f.others.Where(v => !g.raids.guards.Contains(v)).ToList();
                        foreach (var v in foes) v.Send(Vehicle.Order.Attack, f.yours[0].at, f.yours[0]);
                        f.Attack(f.yours, foes[0]);
                        Aloft(g, 150f, () =>
                        {
                            foes.RemoveAll(v => !v.Stands);
                            foreach (var v in f.yours) if (foes.Count > 0 && (v.order != Vehicle.Order.Attack || v.target == null)) v.Send(Vehicle.Order.Attack, foes[0].at, foes[0]);
                            foreach (var v in foes) if (f.yours.Count > 0 && (v.order != Vehicle.Order.Attack || v.target == null)) v.Send(Vehicle.Order.Attack, f.yours[0].at, f.yours[0]);
                            return foes.Count == 0 || f.yours.Count == 0;
                        }, ref trouble);
                        if (f.yours.Count > 0 && foes.Count == 0) won++;
                    }
                    return (won, times);
                }
                var book = g.data.modern.book;
                var throwers = Duel(air[0], book[0]);
                Say(throwers.won >= 3, $"{air[0].name}s against {book[0].name}s (throwers) for the same work: they win {throwers.won} of {throwers.of}");
                var stones = Duel(air[1], book[0]);
                Say(stones.won >= 3, $"{air[1].name}s against {book[0].name}s: {stones.won} of {stones.of}");
                var rattlers = Duel(air[1], book[1]);
                Say(rattlers.won <= 2, $"{air[1].name}s against {book[1].name}s (rattlers): {rattlers.won} of {rattlers.of}");
                var each = Duel(air[0], air[1]);
                Say(each.won >= 3, $"in the air {air[0].name}s (rattlers) beat {air[1].name}s (stones): {each.won} of {each.of}");
                // A ram can't reach it.
                Empty();
                var up = f.Add(air[0], field, 0f, 0);
                var ram = f.Add(Made("ram", Color.red, 0, "wheels", "ram"), land.Snap(field + Vector3.right * 9f, 0), 0f, 1);
                Say(f.Wrong(air[0]) == null && !System.Linq.Enumerable.Any(new[] { 0 }, _ => { Aloft(g, 12f, () => false, ref trouble); return up.strength < up.most; }), "a ram can do nothing to it");

                // A town of the flying peoples: guards in the air, towers that shoot, and a flag that stays up.
                Empty();
                var flyers = g.civs.all.First(c => c.character == Character.Flying);
                var town = TownOf(g, flyers);
                g.civs.Declare(flyers.id, true);
                for (int i = 0; i < 4; i++) f.Add(air[1], town.At + new Vector3(i * 9f - 14f, 0f, -44f), 0f, 0);
                foreach (var v in f.yours) v.strength = v.most = 1e5f;
                Aloft(g, 45f, () => town.guards.Any(v => v.Air), ref trouble);
                Say(town.guards.Any(v => v.Air && v.at.y > 5f), $"{town.Name} of the {flyers.Name} is guarded by {town.guards.Count(v => v.Air)} aircraft and {town.guards.Count(v => !v.Air)} others");
                float before = f.yours.Sum(v => v.strength);
                Aloft(g, 20f, () => false, ref trouble);
                Say(f.yours.Sum(v => v.strength) < before - 40f, $"towers and guards hit those who fly over it ({before - f.yours.Sum(v => v.strength):0} in 20 s)");
                f.Hurt(town.hall, 1e6f, f.yours[0]);
                foreach (var v in town.guards.ToList()) f.Hurt(v, 1e6f, f.yours[0]);
                town.ready = 0f;
                foreach (var tower in town.towers) f.Hurt(tower, 1e6f, f.yours[0]);
                f.Send(f.yours, town.At);
                Aloft(g, 60f, () => false, ref trouble);
                Say(town.Owner == flyers.id && town.progress <= 0f, "with its gate broken and nobody left, aircraft alone don't take the city");
                var man = f.Add(book[0], f.ways.On(town.isle).Snap(town.At + Vector3.right * 9f, 0), 0f, 0);
                town.ready = 0f;
                f.Hurt(town.hall, 1e6f, man);
                Aloft(g, 90f, () => town.Owner == 0, ref trouble);
                Say(town.Owner == 0, "one vehicle on the ground does: " + g.hud.events.Last);

                // They bring aircraft along on a raid, and go home again.
                Empty();
                foreach (var c in g.civs.all) if (c.character != Character.Flying) c.war = false; else c.war = true;
                foreach (var c in g.civs.all) if (c.character != Character.Flying) { c.truce = 9999f; c.mind.Clear(); }
                g.data.modern.raids = 5;
                Pass(g, 0.5f);
                g.raids.Start();
                Say(g.raids.raiders.Any(v => v.Air) && g.raids.raiders.Any(v => v.Land), $"a raid of {g.raids.raiders.Count(v => v.Land)} on the ground and {g.raids.raiders.Count(v => v.Air)} in the air: " + g.hud.events.Last);
                float t = Aloft(g, 200f, () => g.raids.raiders.All(v => !v.Air || v.order != Vehicle.Order.Go), ref trouble);
                Say(t > 35f, $"they are there after {t:0} s");
                t = Aloft(g, 700f, () => !g.raids.Going, ref trouble);
                Say(!g.raids.Going && f.others.All(v => g.raids.guards.Contains(v) || !v.Air), $"and gone again after {t:0} s more");

                // Music and presents from the air, for people there is peace with.
                Empty();
                var friend = Peaceful(g);
                var place = TownOf(g, friend);
                var bird = f.Add(air[2], place.At + Vector3.right * 90f, 0f, 0);
                g.orders.picked.Clear();
                g.orders.picked.Add(bird);
                float mood = friend.Mood;
                g.orders.Right(Down(place.At + Vector3.right * 3f));
                Aloft(g, 70f, () => friend.Mood > mood + 0.01f, ref trouble);
                Say(friend.Mood > mood + 0.01f && !friend.war, $"the {bird.design.name} makes music over {place.Name}, and the {friend.Name} like it");
                Say(trouble == null, "nobody flew too low or stood still in the air. " + trouble);
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(AirCheck + "fight check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Pictures of the aircraft.
        [MenuItem("Spork/Render Air Previews")]
        public static void RenderAirPreviews() { AirShelf(); AirScenes(); }

        /// All bodies with all the parts, one beside the other, and the maker.
        public static void AirShelf()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                var stand = new Vector3(0f, 300f, 0f);
                var colours = new[] { g.Colour, new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) };
                string[] wings = { "broadwings", "twowings", "finlets", "feathers" }, move = { "puller", "pushers", "twirlers" }, tail = { "fishtail", "kitetail", "peacock" }, arm = { "air-rattler", "air-thrower", "air-horn", "air-net", "air-gifts", "air-smoke" }, charm = { "air-horns", "air-lantern", "air-shell", "air-pennant" };
                for (int sheet = 0; sheet < 2; sheet++)
                {
                    var root = new GameObject("shelf").transform;
                    root.position = stand;
                    var w = new Works();
                    w.Of(Works.Cobbles, new Color(0.7f, 0.62f, 0.52f)).Round(Vector3.down * 0.3f, 48, (0f, 26f), (0.3f, 26f));
                    var floor = new GameObject("floor");
                    floor.transform.SetParent(root, false);
                    floor.AddComponent<MeshFilter>().sharedMesh = w.Build("floor");
                    floor.AddComponent<MeshRenderer>().sharedMaterial = Spork.Cell.Sea.Look("Works");
                    for (int i = 0; i < 8; i++)
                    {
                        int k = i + sheet * 8;
                        var d = new Design { kind = 2, main = colours[(k + k / 4) % 4], body = i % 4 };
                        if (i % 4 % 2 == 0 || sheet == 1) d.Put(wings[(k / 2 + k / 8) % 4]);
                        d.Put(move[(k + k / 4) % 3]); d.Put(tail[(k + k / 3) % 3]); d.Put(arm[k % 6]);
                        d.Put(charm[k % charm.Length], 0.86f, 58f);
                        var v = new GameObject("aircraft").AddComponent<VehicleBody>();
                        v.transform.SetParent(root, false);
                        v.Build(d);
                        v.Step(0.01f * k, 0f, 0f, 0f);
                        v.transform.localPosition = new Vector3((i % 4 - 1.5f) * 9f, 0f, i < 4 ? 6f : -5f);
                        v.transform.localRotation = Quaternion.Euler(0f, 148f, 0f);
                    }
                    var cam = g.cam;
                    RenderSettings.fogStartDistance = 200f;
                    cam.transform.position = stand + new Vector3(0f, 13f, -27f);
                    cam.transform.LookAt(stand + Vector3.up * 1.6f);
                    cam.nearClipPlane = 0.2f;
                    cam.fieldOfView = 45f;
                    Object.FindAnyObjectByType<SkyLight>().Whole();
                    for (int i = 0; i < 6; i++) Render(cam, Path.Combine(outDir, "air-shelf-" + sheet + ".png"));
                    Object.DestroyImmediate(root.gameObject);
                }
                foreach (var (page, folder) in new[] { (0, 1), (1, 0), (2, 4) })
                {
                    g.OpenMaker(page, 2);
                    g.maker.OpenFolder(folder);
                    g.Step(1f);
                    UiKit.CaptureWith(g.maker.canvas, g.cam);
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, $"air-maker-{page}.png"));
                    g.maker.Finish();
                    g.hud.bar.CloseCards();
                }
                Debug.Log("[Spork] air shelf done");
            }
            finally { Tidy(); }
        }

        /// The airfield, a flight over the sea, a fight, and the row of designs.
        public static void AirScenes()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = WithField(5, 1);
                var f = g.fleet;
                var sky = Object.FindAnyObjectByType<SkyLight>();
                void Shot(string name, Canvas canvas = null)
                {
                    if (canvas != null) UiKit.CaptureWith(canvas, g.cam);
                    if (sky != null) sky.Whole();
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, "air-" + name + ".png"));
                }
                var book = g.data.modern.aircraft;
                var field = f.Airfield;
                for (int i = 0; i < 3; i++) f.Add(book[i], f.Maker(2).at, field.yaw + 180f, 0);
                g.LookAt(field.at, 30f, field.yaw + 200f);
                Pass(g, 1f);
                Shot("field");
                g.hud.bar.OpenVehicles(2);
                Pass(g, 0.2f);
                Shot("row", g.hud.canvas);
                g.hud.bar.CloseCards();
                var dice = new System.Random(8);
                for (int i = 0; i < 3; i++) f.Add(Design.SurpriseAir(dice, p => true, new[] { new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) }[i]), field.at + new Vector3(i * 11f - 40f, 0f, 24f), 0f, 0);
                var isle = g.world.islands.Where(i => i != g.world.Yours).OrderBy(i => Flat(i.at, g.city.at)).First();
                var way = (isle.at - g.city.at).normalized;
                foreach (var v in f.yours) { v.n.speed = 14f; v.at += way * (g.world.Yours.at - g.city.at).magnitude * 0f; }
                f.Send(f.yours, isle.at);
                float whole = Flat(isle.at, f.yours[0].at);
                Pass(g, whole * 0.5f / 14f);
                var mid = f.yours.Aggregate(Vector3.zero, (a, v) => a + v.at) / f.yours.Count;
                g.LookAt(mid, 46f, Quaternion.LookRotation(way).eulerAngles.y + 28f);
                g.Step(0.05f);
                Shot("over-sea");
                var foes = new List<Vehicle>();
                var land = f.ways.On(g.world.Yours);
                var place = land.Snap(g.city.at + Vector3.forward * 45f, 0);
                foreach (var v in f.yours.ToList()) { v.at = place + new Vector3(dice.Next(-20, 20), 0f, dice.Next(-20, 20)); v.Begin(g.world, false); v.most = v.strength = 900f; }
                for (int i = 0; i < 4; i++) { var v = f.Add(Design.Surprise(dice, p => p.start, new Color(0.93f, 0.4f, 0.32f), true), land.Snap(place + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 7f, 0), i * 90f, 1); v.most = v.strength = 900f; foes.Add(v); }
                f.Attack(f.yours, foes[0]);
                Pass(g, 5.5f, 0.05f);
                g.orders.picked.AddRange(f.yours.Take(2));
                g.LookAt(place, 42f, 30f);
                Pass(g, 0.3f, 0.05f);
                Shot("fight");
                Debug.Log("[Spork] air scenes done");
            }
            finally { Tidy(); }
        }
    }
}

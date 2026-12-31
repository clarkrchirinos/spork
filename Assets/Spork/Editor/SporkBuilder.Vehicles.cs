using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The checks and pictures of the land vehicles: designs, driving, fighting.
    public static partial class SporkBuilder
    {
        /// Pictures of every body, way of moving, weapon and engine, from near.
        public static void RenderDesigns()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                g.folk.gameObject.SetActive(false);
                var stand = g.Home + Vector3.up * 30f;
                var colours = new[] { g.Colour, new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) };
                string[] move = { "bigwheels", "wheels", "tracks", "legs" }, arm = { "thrower", "rattler", "ram", "net", "smoke", "horn", "gifts" }, engine = { "kettle", "tread", "sail", "spring" }, armour = { "planks", "scales", "iron", "quills" }, charm = { "horns", "lantern", "shell", "pennant" };
                for (int sheet = 0; sheet < 2; sheet++)
                {
                    var root = new GameObject("shelf").transform;
                    root.position = stand;
                    var w = new Works();
                    w.Of(Works.Cobbles, new Color(0.7f, 0.62f, 0.52f)).Round(Vector3.down * 0.3f, 40, (0f, 14f), (0.3f, 14f));
                    var floor = new GameObject("floor");
                    floor.transform.SetParent(root, false);
                    floor.AddComponent<MeshFilter>().sharedMesh = w.Build("floor");
                    floor.AddComponent<MeshRenderer>().sharedMaterial = Spork.Cell.Sea.Look("Works");
                    for (int i = 0; i < 8; i++)
                    {
                        int k = i + sheet * 8;
                        var d = new Design { main = colours[k % 4], body = k % 4 };
                        d.Put(move[(k + k / 4) % 4]); d.Put(arm[k % 7], 0.62f); d.Put(engine[(k + k / 8) % 4], 0.17f); d.Put(armour[(k / 2 + k) % 4]);
                        d.Put(charm[k % charm.Length], 0.86f, 42f); d.Put(charm[(k + 2) % charm.Length], 0.3f, k % 3 == 0 ? 0f : 55f);
                        var v = new GameObject("vehicle").AddComponent<VehicleBody>();
                        v.transform.SetParent(root, false);
                        v.Build(d);
                        v.Roll(1.1f);
                        v.transform.localPosition = new Vector3((i % 4 - 1.5f) * 5f, 0f, i < 4 ? 3.5f : -3.2f);
                        v.transform.localRotation = Quaternion.Euler(0f, 150f, 0f);
                    }
                    var cam = g.cam;
                    RenderSettings.fogStartDistance = 200f;
                    cam.transform.position = stand + new Vector3(0f, 9f, -17f);
                    cam.transform.LookAt(stand + Vector3.up * 0.3f);
                    cam.nearClipPlane = 0.2f;
                    cam.fieldOfView = 42f;
                    Object.FindAnyObjectByType<SkyLight>().Whole();
                    for (int i = 0; i < 6; i++) Render(cam, Path.Combine(outDir, "vehicle-shelf-" + sheet + ".png"));
                    Object.DestroyImmediate(root.gameObject);
                }
                Debug.Log("[Spork] design pictures done");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
        }

        const string VehicleCheck = "[Spork] vehicles ";

        static Design Made(string name, Color colour, int body, params string[] parts)
        {
            var d = new Design { name = name, main = colour, body = body };
            foreach (var p in parts) d.Put(p);
            return d;
        }

        /// Check: the designs and their maker. Every part fits on every body, each makes something better and something worse; and
        /// with the mouse parts are put on, moved, made bigger and taken off.
        [MenuItem("Spork/Check Designs")]
        public static void CheckDesigns()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(VehicleCheck + "designs: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                // On paper.
                var plain = Made("plain", Color.white, 0, "bigwheels", "thrower");
                foreach (var p in DesignParts.All)
                {
                    var with = plain.Clone();
                    with.parts.RemoveAll(q => q.Def.slot == p.slot && p.slot != PartSlot.Moves && p.slot != PartSlot.Weapon);
                    if (p.slot == PartSlot.Body || p.slot == PartSlot.Moves || p.slot == PartSlot.Weapon) continue;
                    DesignNumbers a = with.Numbers();
                    with.Put(p.id);
                    var b = with.Numbers();
                    bool better = b.speed > a.speed || b.strength > a.strength || b.reach > a.reach || b.climb > a.climb, worse = b.speed < a.speed || b.strength < a.strength || b.climb < a.climb || b.work > a.work;
                    if (!better || !worse) Say(false, $"{p.name} makes something better and something worse");
                }
                Say(true, "every part makes something better and something worse");
                foreach (var slot in new[] { PartSlot.Body, PartSlot.Moves, PartSlot.Weapon })
                {
                    var all = DesignParts.All.Where(p => p.slot == slot).ToList();
                    bool best = all.Any(a => all.All(b => a == b || a.speed >= b.speed && a.strength >= b.strength && a.reach >= b.reach && a.climb >= b.climb && a.work <= b.work && a.hit / a.every >= b.hit / b.every));
                    Say(!best, $"no {slot} is the best at everything");
                }
                Say(DesignParts.Won.All(id => !DesignParts.Of(id).start) && DesignParts.All.Where(p => !p.start).All(p => DesignParts.Won.Contains(p.id)), $"{DesignParts.All.Count(p => p.start)} of {DesignParts.All.Length} parts are there from the start, all others can be won");
                Say(Design.Starters(Color.red).All(d => d.Missing() == null && d.parts.All(p => p.Def.start)), "the three designs in the book can be built at once");
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var v = new GameObject("try").AddComponent<VehicleBody>();
                int built = 0, off = 0;
                var times = new List<double>();
                // (The first one of all is slow because everything is new.)
                v.Build(Made("try", Color.cyan, 0, "tracks", "thrower"), true);
                for (int body = 0; body < DesignParts.Bodies.Length; body++)
                    foreach (var p in DesignParts.All)
                    {
                        if (p.slot == PartSlot.Body) continue;
                        var d = Made("try", Color.cyan, body, "wheels", "thrower");
                        d.Put(p.id);
                        watch.Restart();
                        v.Build(d, true);
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        built++;
                        foreach (var (part, model) in v.models)
                        {
                            var at = model.GetComponent<MeshFilter>().sharedMesh.vertices;
                            var b = new Bounds(model.TransformPoint(at[0]), Vector3.zero);
                            foreach (var q in at) b.Encapsulate(model.TransformPoint(q));
                            // (It touches the hull, and nothing sticks far into the ground.)
                            var hull = v.hull.GetComponent<MeshRenderer>().bounds;
                            hull.Expand(0.5f);
                            if (!hull.Intersects(b) || b.min.y < -0.2f || b.size.magnitude > 9f) { off++; Debug.Log($"[Spork] {part.id} on body {body}: {b}"); }
                        }
                    }
                Say(off == 0, $"{built} times a part on a body: each sits on it and over the ground");
                times.Sort();
                Say(times[times.Count / 2] < 25, $"building one takes {times[times.Count / 2]:0} ms (at most 25), the longest {times[times.Count - 1]:0} ms");
                var dice = new System.Random(4);
                Say(Enumerable.Range(0, 100).Select(_ => Design.Surprise(dice, p => p.start, Color.red)).All(d => d.Missing() == null && d.parts.All(p => p.Def.start) && d.name.Length > 2), "100 surprises can all be built from the parts there are");
                Object.DestroyImmediate(v.gameObject);

                // In the maker.
                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                g.OpenMaker(0);
                var m = g.maker;
                Step(0.05f);
                void Step(float dt) => g.Step(dt);
                Say(m.IsOpen && !g.hud.canvas.enabled && m.Design.name == "Trundler", "the maker opens with the Trundler");
                float time = g.day.time, shells = g.Shells;
                Vector2 On(float t, float round) => g.cam.WorldToScreenPoint(m.body.transform.TransformPoint(m.body.shape.On(t, round)));
                void Mouse(Vector2 at, bool ui, bool press, bool down, float wheel = 0f) { m.Mouse(at, ui, press, down, wheel, Vector2.zero, 0.05f); Step(0.05f); }
                Say(m.Put(DesignParts.Of("wagon")) && m.Design.body == 1 && m.Design.In(PartSlot.Weapon) != null, "another body can be chosen, and everything else moves over to it");
                m.Undo();
                Say(!m.Put(DesignParts.Of("tracks")), "a part that isn't won yet stays on the shelf");
                m.Put(DesignParts.Of("rattler"));
                Say(m.Design.In(PartSlot.Weapon).id == "rattler" && m.Design.parts.Count(p => p.Def.slot == PartSlot.Weapon) == 1, "a new weapon takes the place of the old one");
                // Grab the weapon and slide it back.
                var arms = m.body.weapon.GetComponent<MeshRenderer>().bounds.center;
                Vector2 grab = g.cam.WorldToScreenPoint(arms);
                Mouse(grab, false, false, false);
                bool found = m.Hover?.Def.slot == PartSlot.Weapon;
                float was = m.Design.In(PartSlot.Weapon).along, sized = m.Design.In(PartSlot.Weapon).size;
                string before = null;
                Mouse(grab, false, false, false, 1f);
                Say(found && m.Design.In(PartSlot.Weapon).size > sized, "the part under the cursor is found, and the wheel makes it bigger");
                before = JsonUtility.ToJson(m.Design);
                float stood = m.Design.In(PartSlot.Weapon).foot.z;
                Mouse(grab, false, true, true);
                // (It is held where it was grabbed, so the mouse goes as far as the part.)
                var slid = grab + On(0.82f, 0f) - On(Mathf.Lerp(0.1f, 0.9f, was), 0f);
                Mouse(slid, false, false, true);
                Mouse(slid, false, false, false);
                float wanted = m.body.shape.On(0.82f, 0f).z;
                Say(m.Design.In(PartSlot.Weapon) is DesignPart there && Mathf.Abs(there.foot.z - wanted) < 0.2f && Mathf.Abs(there.foot.x) < 0.15f && there.n.y > 0.7f, $"it is slid forward: {stood:0.00} -> {m.Design.In(PartSlot.Weapon)?.foot}, wanted {wanted:0.00}");
                m.Undo();
                Say(JsonUtility.ToJson(m.Design) == before, "undo puts it back");
                Mouse(new Vector2(2f, 2f), false, false, false);
                arms = m.body.weapon.GetComponent<MeshRenderer>().bounds.center;
                grab = g.cam.WorldToScreenPoint(arms);
                Mouse(grab, false, false, false);
                Mouse(grab, false, true, true);
                Mouse(new Vector2(g.cam.pixelWidth * 0.5f, 4f), false, false, true);
                Say(m.Tip == DesignMaker.OffHelp, "dragged away it says: " + m.Tip);
                Mouse(new Vector2(g.cam.pixelWidth * 0.5f, 4f), false, false, false);
                Say(m.Design.In(PartSlot.Weapon) == null && m.Design.Missing() == "a weapon", "it is off, and it says what is needed: " + m.Design.Missing());
                m.Undo();
                int charms = m.Design.parts.Count(p => p.Def.slot == PartSlot.Charm);
                for (int i = 0; i < DesignParts.MostCharms + 2; i++) m.Put(DesignParts.Of(i % 2 == 0 ? "lantern" : "horns"));
                Say(m.Design.parts.Count(p => p.Def.slot == PartSlot.Charm) == DesignParts.MostCharms, $"there is room for {DesignParts.MostCharms} extras");
                m.PaintIt(Color.red, false);
                Say(m.Design.main == Color.red, "it can be painted");
                m.Surprise();
                Say(m.Design.name == "Trundler" && m.Design.Missing() == null, "a surprise keeps its name");
                for (int i = 0; i < 40; i++) m.Undo();
                Say(JsonUtility.ToJson(m.Design) == JsonUtility.ToJson(Design.First(g.Colour)), "undone all the way it is as it was");
                m.Choose(3);
                Say(g.data.modern.book.Count == 4 && m.Design.parts.Count == 0, $"a new page: {m.Design.name}");
                Say(g.day.time == time && Mathf.Abs(g.Shells - shells) < 0.01f, "the world stands still meanwhile");
                g.Escape();
                Say(!m.IsOpen && g.hud.canvas.enabled && g.hud.bar.VehiclesOpen, "Escape leads back, with the row of designs open");
                Step(0.05f);
                Say((g.cam.transform.position - g.view.focus).magnitude < 200f && Mathf.Abs(g.cam.fieldOfView - 50f) < 0.1f, "the view is back over the city");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log(VehicleCheck + "designs check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// A city with a yard, homes for the crews and towers, and nobody who comes by himself.
        static ModernWarGame WithYard(int homes, int towers = 0)
        {
            StageHandoff.StoreModern(WarStageGame.OnItsOwn(1), true);
            var g = StartStage<ModernWarGame>(ModernScenePath);
            g.Shells = 200000;
            PullAll(g, 6);
            if (!PutSomewhere(g, CityKind.Yard)) throw new System.Exception("no room for a yard");
            for (int i = 0; i < homes; i++) PutSomewhere(g, CityKind.Home);
            for (int i = 0; i < towers; i++) PutSomewhere(g, CityKind.Tower);
            foreach (var b in g.city.buildings) if (b.growth != null) { b.grown = 1f; b.growth.Show(1f); }
            g.city.changed = true;
            g.data.modern.raidIn = 99999f;
            Pass(g, 0.3f);
            return g;
        }

        /// Lets time pass while somebody drives, and looks whether they go where nobody can.
        static float Follow(ModernWarGame g, float secs, System.Func<bool> until, ref string trouble)
        {
            float t = 0f;
            for (; t < secs && !until(); t += 0.1f)
            {
                g.Step(0.1f);
                foreach (var v in g.fleet.yours)
                {
                    if (!v.Boat && v.aboard == null && g.world.Depth(v.at.x, v.at.z) > 0.75f) trouble ??= $"{v.design.name} is in the water";
                    if (float.IsNaN(v.at.x)) trouble ??= "nowhere at all";
                    foreach (var b in g.city.buildings) if (b.kind != CityKind.Yard && b.kind != CityKind.Airfield && Vector3.ProjectOnPlane(b.at - v.at, Vector3.up).magnitude < b.Info.radius * 0.8f) trouble ??= $"{v.design.name} is in a {b.Info.name}";
                }
            }
            return t;
        }

        /// Lets time pass until everybody of a raid has come over the sea and stands on the beach.
        static float Ashore(ModernWarGame g)
        {
            float t = 0f;
            for (; t < 240f && g.raids.raiders.Count > 0 && g.raids.raiders.Any(v => v.aboard != null || v.hop < 1f); t += 0.1f) g.Step(0.1f);
            return t;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// Check: the yard builds what is ordered, vehicles are chosen and sent, and get there by ways they can drive.
        [MenuItem("Spork/Check Vehicles")]
        public static void CheckVehicles()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(VehicleCheck + "drive: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                StageHandoff.StoreModern(WarStageGame.OnItsOwn(1), true);
                var g = StartStage<ModernWarGame>(ModernScenePath);
                g.Step(0.1f);
                g.hud.bar.vehicles.onClick.Invoke();
                g.Step(0.1f);
                Say(g.hud.bar.VehiclesOpen && g.hud.bar.Hint.Contains("yard"), "without a yard the row says: " + g.hud.bar.Hint);
                g = WithYard(7);
                var f = g.fleet;
                g.hud.bar.OpenVehicles();
                float had = g.Shells;
                g.hud.bar.PageOf(0).onClick.Invoke();
                g.Step(0.1f);
                Say(f.jobs.Count == 1 && g.Shells < had && g.hud.bar.VehiclesOpen, $"a click on the card orders one for {had - g.Shells:0} shells: " + g.hud.bar.Hint);
                string trouble = null;
                float took = Follow(g, 60f, () => f.yours.Count == 1 && !f.yours[0].Moving, ref trouble);
                Say(f.yours.Count == 1 && took < 40f && trouble == null, $"after {took:0} s it stands before the yard. {trouble}");
                g.hud.bar.CloseCards();
                var v = f.yours[0];
                g.LookAt(v.at, 40f);
                var o = g.orders;
                o.Click(g.cam.ScreenPointToRay(g.cam.WorldToScreenPoint(v.Middle)));
                Say(o.picked.Count == 1, "a click picks it: " + o.Words());
                g.Step(0.1f);
                Say(g.hud.bar.stop.gameObject.activeSelf && g.hud.bar.mend.gameObject.activeSelf, "Stop and Go home are there now");

                var land = f.ways.On(g.world.Yours);
                Vector3 Far(int grade, float least, float most, int not = -1)
                {
                    for (int i = 0; i < 4000; i++)
                    {
                        var p = g.city.at + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * Mathf.Lerp(least, most, i % 61 / 60f);
                        p = g.world.On(p);
                        if (land.Open(p, grade) && land.Joined(p, v.at, grade) && (not < 0 || !land.Joined(p, v.at, not) && !land.Open(p, not) && Flat(land.Snap(p, not, v.at), p) > 8f)) return p;
                    }
                    return Vector3.zero;
                }
                int far = 0, there = 0;
                float slowest = 99f;
                for (int i = 0; i < 6; i++)
                {
                    var to = Far(v.n.Grade, 40f + i * 22f, 60f + i * 24f);
                    if (to == Vector3.zero) continue;
                    far++;
                    var from = v.at;
                    o.SendTo(to);
                    float t = Follow(g, 90f, () => !v.Moving, ref trouble);
                    if (Flat(v.at, to) < 1.5f) there++; else Debug.Log($"[Spork] stopped {Flat(v.at, to):0.0} m from {to} after {t:0} s, order {v.order}");
                    slowest = Mathf.Min(slowest, Flat(from, to) / Mathf.Max(0.1f, t));
                }
                Say(far >= 5 && there == far && trouble == null, $"it gets to {there} of {far} places all over the island, {slowest:0.0} m a second or more as the crow flies. {trouble}");
                Say(Vector3.Angle(v.body.transform.up, Vector3.up) < 50f, "it lies on the ground");

                // The sea, and heights.
                o.SendTo(g.world.islands[2].at);
                Follow(g, 120f, () => !v.Moving, ref trouble);
                Say(g.world.Nearest(v.at) == g.world.Yours && g.world.Depth(v.at.x, v.at.z) < 0.4f && trouble == null && g.hud.events.Last.Contains("over the sea"), "sent over the sea it waits at the beach: " + g.hud.events.Last + trouble);
                int[] open = new int[3];
                for (int x = -80; x <= 80; x++) for (int z = -80; z <= 80; z++) for (int k = 0; k < 3; k++) if (land.Open(g.world.Yours.at + new Vector3(x * 3f, 0f, z * 3f), k)) open[k]++;
                Say(open[1] > open[0] * 1.05f && open[2] > open[1] * 1.05f, $"climbing pays: {open[0]}, {open[1]} and {open[2]} squares can be reached");
                var walker = f.Add(Made("Walker", Color.white, 3, "legs", "ram", "spring"), v.at + Vector3.right * 4f, 0f, 0);
                var up = Far(2, 30f, 170f, v.n.Grade);
                Say(up != Vector3.zero, "there are heights only a good climber gets to");
                f.Send(new List<Vehicle> { walker }, up);
                f.Send(new List<Vehicle> { v }, up);
                Follow(g, 170f, () => !v.Moving && !walker.Moving, ref trouble);
                Say(Flat(walker.at, up) < 2f && Flat(v.at, up) > 6f, $"the walker gets there ({Flat(walker.at, up):0.0} m), the other one stays below ({Flat(v.at, up):0.0} m)");

                // Many.
                for (int i = 0; i < 9; i++) f.Build(g.data.modern.book[i % 3]);
                Say(f.jobs.Count == Fleet.MostWaiting, $"the yard takes {f.jobs.Count} orders at once: " + f.Wrong(g.data.modern.book[0]));
                Follow(g, 160f, () => f.jobs.Count == 0 && f.yours.All(x => !x.Moving), ref trouble);
                for (int i = 0; i < 9; i++) f.Build(g.data.modern.book[i % 3]);
                Follow(g, 160f, () => f.jobs.Count == 0 && f.yours.All(x => !x.Moving), ref trouble);
                Say(f.yours.Count == Mathf.Min(f.Crews, Fleet.Most) && f.Wrong(g.data.modern.book[0]) != null, $"{f.yours.Count} vehicles for {f.Crews} crews: " + f.Wrong(g.data.modern.book[0]));
                Vector3 mid = Far(0, 70f, 90f);
                g.LookAt(g.city.at, 160f);
                o.Box(new Rect(-9999f, -9999f, 99999f, 99999f));
                Say(o.picked.Count >= f.yours.Count - 1, $"a box round all picks {o.picked.Count}");
                o.picked.Clear();
                o.picked.AddRange(f.yours);
                o.Keep(3);
                o.SendTo(mid);
                float all = Follow(g, 150f, () => f.yours.All(x => !x.Moving), ref trouble);
                float closest = 99f, widest = 0f;
                foreach (var a in f.yours) { if (a != walker) widest = Mathf.Max(widest, Flat(a.at, mid)); foreach (var b in f.yours) if (a != b) closest = Mathf.Min(closest, Flat(a.at, b.at)); }
                Say(all < 149f && closest > 2.5f && widest < 24f && trouble == null, $"all go together: after {all:0} s they stand within {widest:0} m, {closest:0.0} m apart at least. {trouble}");
                o.picked.Clear();
                o.Call(3);
                Say(o.picked.Count == f.yours.Count, "3 calls the group again");

                // Mending.
                foreach (var x in f.yours) x.strength = x.most * 0.4f;
                o.Mend();
                Follow(g, 150f, () => f.yours.All(x => !x.Moving), ref trouble);
                Follow(g, 25f, () => f.yours.All(x => x.strength > x.most * 0.99f), ref trouble);
                Say(f.yours.Count(x => x.strength > x.most * 0.95f) >= f.yours.Count - 1 && trouble == null, $"home at the yard {f.yours.Count(x => x.strength > x.most * 0.95f)} of {f.yours.Count} are mended. {trouble}");
                var search = System.Diagnostics.Stopwatch.StartNew();
                var way = new List<Vector3>();
                for (int i = 0; i < 20; i++) land.Find(v.at, Far(0, 100f, 200f), i % 3, way);
                Say(search.Elapsed.TotalMilliseconds / 20 < 25, $"finding a way takes {search.Elapsed.TotalMilliseconds / 20:0.0} ms");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log(VehicleCheck + "drive check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: fighting, the lookout, raids, towers, and going home in peace.
        [MenuItem("Spork/Check Vehicle Fights")]
        public static void CheckVehicleFights()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(VehicleCheck + "fight: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = WithYard(5);
                var f = g.fleet;
                var m = g.data.modern;
                var book = m.book;
                string trouble = null;
                var r = g.raids;
                Say(r.LookoutStands && r.towers.Count == 2 && r.guards.Count == 3, $"a lookout of the {g.pretend.peoples[r.owner]}: {r.towers.Count} towers, {r.guards.Count} guards, {Flat(r.lookout, g.city.at):0} m away");
                Pass(g, 20f);
                Say(r.guards.All(x => x.Stands && Flat(x.at, x.post) < 3f), "they stay where they are");

                // One alone doesn't take it, six do.
                var land = f.ways.On(g.world.Yours);
                void Six(int many, int page) { for (int i = 0; i < many; i++) { var d = book[page]; f.Add(d, land.Snap(g.city.at + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 9f, d.Numbers().Grade), 0f, 0); } }
                Six(1, 0);
                f.Attack(f.yours, r.towers[0]);
                Follow(g, 200f, () => f.yours.Count == 0 || !r.LookoutStands, ref trouble);
                Say(f.yours.Count == 0 && r.LookoutStands, "one alone can't take it");
                Say(f.Running > 0 || f.Bits > 0, "it falls apart, and its crew runs");
                Pass(g, 30f);
                Say(f.Running == 0 && f.Bits == 0, "after a while nothing is left lying about");
                Six(5, 0);
                Six(2, 1);
                float shells = g.Shells;
                float fight = 0f;
                for (int i = 0; i < 9 && r.LookoutStands && f.yours.Count > 0; i++)
                {
                    var t = f.Targets().Where(x => x.side != 0 && x.Stands).OrderBy(x => Flat(x.At, f.yours[0].at)).FirstOrDefault();
                    if (t == null) break;
                    f.Attack(f.yours, t);
                    fight += Follow(g, 120f, () => !t.Stands, ref trouble);
                }
                Pass(g, 0.5f);
                Say(!r.LookoutStands && f.yours.Count > 0, $"seven take it in {fight:0} s, {f.yours.Count} are left");
                Say(g.Shells > shells + Raids.LookoutShells && m.parts.Count == 3, $"for that there are {g.Shells - shells:0} shells and {string.Join(", ", m.parts)}: " + g.hud.events.Last);
                Say(g.pretend.cities.Any(c => c.isle == 0 && c.empty && !c.lookout), "the place is free now");

                // Raids. First with nobody at home but two towers.
                foreach (var v in f.yours.ToList()) f.Remove(v);
                m.raidIn = 0.05f;
                Pass(g, 0.3f);
                Say(r.Going && r.BoatAt.HasValue, "a boat comes: " + g.hud.events.Last);
                float sails = Ashore(g);
                Say(sails >= 40f && sails < 200f, $"there are {sails:0} s to get ready (at least 40)");
                Say(r.raiders.Count == 1 && g.world.Depth(r.raiders[0].at.x, r.raiders[0].at.z) < 0.4f, "somebody lands on the beach");
                shells = g.Shells;
                float taken = 0f;
                for (float t = 0f; t < 260f && r.raiders.Count > 0 && r.raiders[0].order != Vehicle.Order.Leave; t += 0.1f) { float had_ = g.Shells; g.Step(0.1f); taken = Mathf.Max(taken, had_ - g.Shells); }
                // (Meanwhile the city goes on making more.)
                Say(taken > Mathf.Min(4000f, shells * 0.25f) - 100f && taken < 4100f && g.city.hall >= 0.2f && g.city.Hall != null, $"nobody stops them: they take {taken:0} shells, the hall is at {g.city.hall:0.00}: " + g.hud.events.Last);
                for (float t = 0f; t < 260f && r.Going; t += 0.1f) g.Step(0.1f);
                Say(!r.Going && f.others.Count == 0 && m.raids == 1 && m.raidIn > Raids.Between - 20f, $"they go home, and the next ones come in {m.raidIn:0} s");
                Pass(g, 100f);
                Say(g.city.hall > 0.95f && g.city.calm, $"in peace the hall is mended ({g.city.hall:0.00})");

                // Then with towers and a few vehicles.
                for (int i = 0; i < 3; i++) PutSomewhere(g, CityKind.Tower);
                Pass(g, 20f);
                // (The other cities have towers, too.)
                bool Ours(Fort x) => x.tower && x.building != null;
                Say(g.city.Count(CityKind.Tower, true) == 3 && f.forts.Count(Ours) == 3, "three towers stand");
                var hit = f.forts.First(Ours);
                f.Hurt(hit, 9999f, null);
                Say(!hit.building.Done && f.forts.Count(Ours) == 2, "one falls: " + g.hud.events.Last);
                Pass(g, 20f);
                Say(hit.building.Done && f.forts.Count(Ours) == 3, "and is built again");
                Six(4, 0);
                m.raids = 5;
                int parts = m.parts.Count, before = f.beaten;
                r.Start();
                Say(r.raiders.Count == 3, $"the sixth time {r.raiders.Count} come");
                for (float t = 0f; t < 300f && r.Going; t += 0.1f) g.Step(0.1f);
                Say(!r.Going && f.beaten > before && m.parts.Count == parts + 1, $"{f.beaten - before} are beaten, {f.yours.Count} of 4 are left, and there is a new part: " + g.hud.events.Last);

                // In peace.
                foreach (var v in f.yours.ToList()) f.Remove(v);
                Six(4, 2);
                m.raids = 0;
                r.Start();
                Ashore(g);
                int swayed = f.swayed;
                before = f.beaten;
                foreach (var tower in f.forts.Where(x => x.tower)) tower.cool = 9999f;
                f.Attack(f.yours, r.raiders[0]);
                for (float t = 0f; t < 200f && f.swayed == swayed; t += 0.1f) g.Step(0.1f);
                Say(f.swayed == swayed + 1 && f.beaten == before, "four Tootlers send somebody home without breaking anything: " + g.hud.events.Last);
                for (float t = 0f; t < 200f && r.Going; t += 0.1f) g.Step(0.1f);
                Say(!r.Going, "and they go");

                // What the other weapons do.
                foreach (var v in f.yours.ToList()) f.Remove(v);
                var flat = land.Snap(g.city.at + Vector3.forward * 45f, 0);
                Vehicle Foe(params string[] parts_) => f.Add(Made("foe", Color.red, 1, parts_), land.Snap(flat + Vector3.right * 10f, 0), 0f, 1);
                Vehicle Mine(params string[] parts_) => f.Add(Made("mine", Color.cyan, 1, parts_), flat, 0f, 0);
                foreach (var arm in DesignParts.All.Where(p => p.slot == PartSlot.Weapon))
                {
                    var me = Mine("bigwheels", arm.id);
                    var foe = Foe("bigwheels", "gifts");
                    float left = 0f, slow = 99f;
                    for (float t = 0f; t < 14f && foe.Stands; t += 0.05f) { g.Step(0.05f); slow = Mathf.Min(slow, foe.caught > 0f ? 1f : 99f); }
                    left = foe.strength / foe.most;
                    bool right = arm.arm switch { Arm.Smoke => left > 0.99f, Arm.Horn or Arm.Gifts => left > 0.99f && foe.heart > 0f, Arm.Net => left < 1f && slow < 2f, _ => left < 0.8f };
                    Say(right, $"{arm.name}: after 14 s the other one has {left:0.00} of its strength" + (foe.heart > 0f ? $", and {foe.heart / foe.most:0.00} of its heart is moved" : ""));
                    f.Remove(me);
                    if (f.others.Contains(foe)) f.Remove(foe);
                }
                Say(trouble == null, "nobody drove where nobody can. " + trouble);
                Say(f.shots.Flying < 40, $"{f.shots.Flying} shots in the air");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log(VehicleCheck + "fight check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures: the maker, the row of designs, a drive, a fight at the lookout, and a raid by night.
        [MenuItem("Spork/Render Vehicle Previews")]
        public static void RenderVehiclePreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = WithYard(5, 2);
                var f = g.fleet;
                var sky = Object.FindAnyObjectByType<SkyLight>();
                void Shot(string name, Canvas canvas)
                {
                    if (canvas != null) UiKit.CaptureWith(canvas, g.cam);
                    if (sky != null) sky.Whole();
                    for (int i = 0; i < 6; i++) Render(g.cam, Path.Combine(outDir, "vehicle-" + name + ".png"));
                }
                g.data.modern.parts.AddRange(new[] { "tracks", "net", "wedge" });
                foreach (var (page, folder) in new[] { (0, 0), (1, 1), (2, 4), (0, DesignMaker.Paint) })
                {
                    g.OpenMaker(page);
                    g.maker.OpenFolder(folder);
                    if (folder == DesignMaker.Paint) { g.maker.Put(DesignParts.Of("tracks")); g.maker.Put(DesignParts.Of("net")); g.maker.yaw = 150f; }
                    g.Step(1f);
                    Shot("maker-" + page + "-" + folder, g.maker.canvas);
                    g.maker.Finish();
                }
                g.LookAt(g.fleet.Yard.at, 34f, 20f);
                g.fleet.Build(g.data.modern.book[0]);
                g.Step(0.1f);
                Shot("row", g.hud.canvas);
                g.hud.bar.CloseCards();
                var land = f.ways.On(g.world.Yours);
                for (int i = 0; i < 7; i++) f.Add(g.data.modern.book[i % 3], land.Snap(f.Yard.Door + Quaternion.Euler(0f, i * 50f, 0f) * Vector3.forward * (4f + i), 0), i * 50f, 0);
                g.orders.picked.AddRange(f.yours);
                f.Send(f.yours, land.Snap(g.raids.lookout, 0, f.yours[0].at));
                Pass(g, 5f);
                g.LookAt(f.yours[1].at, 24f, 30f);
                Pass(g, 0.4f);
                g.LookAt(f.yours[1].at, 24f, 30f);
                Shot("drive", g.hud.canvas);
                g.map.Open();
                Shot("map", g.map.canvas);
                g.map.Close();
                g.LookAt(g.raids.lookout, 46f, 200f);
                Shot("lookout", null);
                foreach (var v in f.yours) { v.at = land.Snap(g.raids.lookout + (g.city.at - g.raids.lookout).normalized * (34f + f.yours.IndexOf(v) % 2 * 4f) + Quaternion.Euler(0f, 90f, 0f) * (g.city.at - g.raids.lookout).normalized * (f.yours.IndexOf(v) - 3) * 5f, 0); v.Stop(); }
                f.Attack(f.yours, g.raids.towers[0]);
                Pass(g, 4.5f, 0.05f);
                g.LookAt(Vector3.Lerp(f.yours[0].at, g.raids.lookout, 0.4f), 38f, Quaternion.LookRotation(Vector3.ProjectOnPlane(g.raids.lookout - f.yours[0].at, Vector3.up)).eulerAngles.y + 35f);
                Pass(g, 0.2f, 0.05f);
                Shot("fight", g.hud.canvas);
                Pass(g, 5f, 0.05f);
                Shot("fight-later", null);
                g.data.modern.raids = 6;
                g.raids.Start();
                Pass(g, 26f);
                g.LookAt(g.raids.BoatAt.Value, 40f, 40f);
                Shot("boat", g.hud.canvas);
                g.day.time = DayCycle.MidnightAt;
                g.day.Apply();
                g.LookAt(f.Yard.Door, 26f, 160f);
                for (int i = 0; i < 4; i++) f.Add(g.data.modern.book[i % 3], land.Snap(f.Yard.Door + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 5f, 0), i * 70f, 0);
                Pass(g, 1f);
                Shot("night", null);
                Debug.Log("[Spork] vehicle pictures done");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; Time.timeScale = 1f; Island.Use(0); }
        }
    }
}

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
    /// The checks and pictures of the building maker.
    public static partial class SporkBuilder
    {
        const string HouseCheck = "[Spork] houses ";

        /// Check: the parts of buildings, what they do, and that every design holds together.
        [MenuItem("Spork/Check House Designs")]
        public static void CheckHouseDesigns()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(HouseCheck + "designs: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var all = HouseParts.All;
                Say(all.Length >= 30 && all.Count(p => p.start) * 2 >= all.Length && HouseParts.Won.Length > 8 && all.Select(p => p.id).Distinct().Count() == all.Length, $"{all.Count(p => p.start)} of {all.Length} parts are there from the start, {HouseParts.Won.Length} come with cities");
                Say(all.All(p => p.id.StartsWith("h-") && p.about.Length > 10 && DesignParts.Of(p.id) == null), "none is mixed up with a part of a vehicle");
                foreach (var slot in HouseParts.Slots.Select(s => s.slot))
                {
                    var of = all.Where(p => p.slot == slot).ToList();
                    var best = of.FirstOrDefault(a => of.All(b => a == b || a.room >= b.room && a.strength >= b.strength && a.beauty >= b.beauty && a.work <= b.work));
                    Say(of.Count >= 3 && of.Exists(p => p.start) && best == null, $"{of.Count} of {slot}, none is the best at everything {best?.name}");
                }
                foreach (var k in HouseDesign.Kinds)
                {
                    var d = HouseDesign.Starter(k, Color.cyan);
                    var n = d.Numbers();
                    Say(d.Missing() == null && d.parts.All(p => p.Def != null && p.Def.start) && Holds(d) == null, $"{k}: {d.name} has {d.parts.Count} parts, room {n.room:0.00}, strength {n.strength:0.00}, beauty {n.beauty:0.00}, {n.price} shells (the usual {HouseDesign.Price(k)}). {Holds(d)}");
                    Say(n.room > 0.7f && n.room < 1.6f && n.strength > 0.6f && n.strength < 1.6f && n.beauty > 0.7f && n.beauty < 2f && n.work > 0.7f && n.work < 1.9f && n.price == HouseDesign.Price(k), "  neither much better nor much worse than the usual one");
                }
                // Many surprises: each can be built, holds together, and is drawn quickly.
                var dice = new System.Random(5);
                string trouble = null;
                var times = new List<double>();
                float worst = 0f, most = 0f, biggest = 0f;
                foreach (var k in HouseDesign.Kinds)
                    for (int i = 0; i < 40; i++)
                    {
                        var d = HouseDesign.Surprise(k, dice, p => i % 2 == 0 || p.start, Color.red);
                        if (i % 2 == 1 && !d.parts.All(p => p.Def.start)) trouble ??= "a part that isn't there yet";
                        trouble ??= d.Missing() ?? Holds(d);
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        var mesh = CityBuildings.Model(d).Build("try");
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        most = Mathf.Max(most, mesh.triangles.Length / 3);
                        var b = mesh.bounds;
                        float r = CityBuildings.Of(k).radius;
                        worst = Mathf.Max(worst, Mathf.Max(Mathf.Max(b.max.x, -b.min.x), Mathf.Max(b.max.z, -b.min.z)) / r);
                        biggest = Mathf.Max(biggest, b.max.y);
                        if (mesh.vertices.Any(v => float.IsNaN(v.x + v.y + v.z))) trouble ??= $"{k} {i} is nowhere";
                        Object.DestroyImmediate(mesh);
                    }
                times.Sort();
                Say(trouble == null, "200 surprises can all be built. " + trouble);
                Say(worst < 1.45f, $"none reaches further than {worst:0.00} times the room it has (roofs and steps may stand out a little), the highest is {biggest:0.0} m");
                Say(times[100] < 12 && most < 30000, $"drawing one takes {times[100]:0.0} ms, the longest {times[199]:0.0} ms, at most {most:0} triangles");

                // Taking away: what hangs on a room goes with it, and what stands on it comes down.
                var h = HouseDesign.Starter(CityKind.Home, Color.cyan);
                int low = h.Rooms.First(r => h.Covered(r)), high = h.parts.FindIndex(p => p.on == low && p.Is(HouseSlot.Room));
                var upper = h.parts[high];
                int hung = h.parts.Count(p => p.on == low) - 1, had = h.parts.Count;
                h.Remove(low);
                Say(h.parts.Count == had - hung - 1 && upper.on == -1 && h.Base(h.parts.IndexOf(upper)) == 0f && Holds(h) == null, "without the room below, the one above stands on the ground");
                Say(h.Missing() == "a door", "and it needs " + h.Missing());
                // Saved and read again.
                var text = JsonUtility.ToJson(h);
                Say(JsonUtility.ToJson(JsonUtility.FromJson<HouseDesign>(text)) == text, "saved and read again it is the same");
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(HouseCheck + "designs check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Does it hold together? Null: yes.
        static string Holds(HouseDesign d)
        {
            for (int i = 0; i < d.parts.Count; i++)
            {
                var p = d.parts[i];
                if (p.Def == null) return $"no such part {p.id}";
                if (p.on >= d.parts.Count || p.on == i || p.on >= 0 && !d.parts[p.on].Is(HouseSlot.Room)) return $"{p.id} is on nothing";
                if (!p.Is(HouseSlot.Room)) { if (p.on < 0) return $"{p.id} hangs in the air"; continue; }
                if (d.Top(i) > HouseDesign.Highest(d.Kind) + 0.01f) return $"{p.id} is {d.Top(i):0.0} high";
                if (p.on < 0 && new Vector2(p.x, p.z).magnitude > HouseDesign.Limit(d.Kind)) return $"{p.id} is too far out";
                if (p.on >= 0 && new Vector2(p.x - d.parts[p.on].x, p.z - d.parts[p.on].z).magnitude > HouseDesign.FormOf(d.parts[p.on]).Reach) return $"{p.id} would fall down";
            }
            if (d.Rooms.Any(r => d.parts.Count(p => p.on == r && p.Is(HouseSlot.Roof)) > 1)) return "two roofs on one room";
            return d.parts.Exists(p => p.Is(HouseSlot.Door) && d.parts[p.on].on >= 0) ? "a door up in the air" : null;
        }

        /// Check: the maker with the mouse, building what was designed, what it does for the city, and saving it.
        [MenuItem("Spork/Check House Maker")]
        public static void CheckHouseMaker()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(HouseCheck + "maker: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenModernStage(1, false);
                g.Shells = 200000;
                Pass(g, 0.5f);
                PullAll(g, 6);
                Say(PutSomewhere(g, CityKind.Home) && g.city.buildings.Last().design == null, "at first everything looks as usual");
                var old = g.city.buildings.Last();
                g.hud.bar.OpenBuildings();
                g.hud.bar.DesignOf(CityKind.Home).onClick.Invoke();
                var m = g.houseMaker;
                g.Step(0.05f);
                Say(m.IsOpen && g.Making && m.slot == 0 && m.Design == null, "Design on the card of the home opens the maker, with the usual look");
                m.Mouse(new Vector2(g.cam.pixelWidth * 0.5f, g.cam.pixelHeight * 0.5f), false, true, true, 0f, Vector2.zero, 0.05f);
                g.Step(0.05f);
                Say(m.Tip == HouseMaker.UsualHelp && !m.Put(HouseParts.Of("h-round")), "that can't be changed, and it says so");
                m.Mouse(Vector2.zero, false, false, false, 0f, Vector2.zero, 0.05f);
                m.Choose(1);
                g.Step(1f);
                var d = m.Design;
                Say(d != null && d.name == "Snug" && m.folderButtons.Count == 8, $"the first page is the {d.name}");

                // The mouse: every kind of thing is taken from the shelf and dropped on the building.
                Vector3 Where(int room, float up, Vector3 to) { var p = m.Design.parts[room]; var f = HouseDesign.FormOf(p); return new Vector3(p.x, m.Design.Base(room) + f.Whole * up, p.z) + to; }
                Vector2 On(Vector3 rooms) { var t = GameObject.Find("Building maker stage").transform.Find("building"); return g.cam.WorldToScreenPoint(t.TransformPoint(rooms)); }
                void Mouse(Vector2 at, bool press, bool down, bool ui = false, float wheel = 0f) { m.Mouse(at, ui, press, down, wheel, Vector2.zero, 0.05f); g.Step(0.05f); }
                void Drop(string id, Vector2 at)
                {
                    m.OpenFolder(System.Array.FindIndex(HouseParts.Slots, s => s.slot == HouseParts.Of(id).slot));
                    var tile = m.canvas.GetComponentsInChildren<UnityEngine.EventSystems.EventTrigger>().First(t => t.name == id);
                    tile.triggers.First(t => t.eventID == UnityEngine.EventSystems.EventTriggerType.PointerDown).callback.Invoke(null);
                    Mouse(new Vector2(50f, 50f), true, true, true);
                    for (int i = 0; i < 9; i++) Mouse(at, false, true);
                    Mouse(at, false, false);
                }
                int peak = m.Design.Peak, parts = m.Design.parts.Count, rooms = m.Design.Rooms.Count();
                int side = m.Design.Rooms.First(r => m.Design.parts[r].on < 0 && !m.Design.Covered(r));
                Drop("h-square", On(Where(side, 0.98f, Vector3.zero)));
                Say(m.Design.Rooms.Count() == rooms + 1 && m.Design.parts.Last().on == side, $"a square room is dropped on top of the side room (it stands on {m.Design.parts.Last().on}, the side room is {side})");
                m.Undo();
                Say(m.Design.parts.Count == parts, "Undo takes it away again");
                Drop("h-square", On(new Vector3(0.6f, 0f, 1.9f)));
                Say(m.Design.Rooms.Count() == rooms + 1 && m.Design.parts.Last().on == -1 && Holds(m.Design) == null, $"and beside it, on the ground ({m.Design.parts.Last().x:0.0}, {m.Design.parts.Last().z:0.0}). {Holds(m.Design)}");
                m.Undo();
                Drop("h-window", On(Where(peak, 0.45f, -g.cam.transform.forward.normalized * 0.2f)));
                Say(m.Design.parts.Count == parts + 1 && m.Design.parts.Last().on == peak, "a window goes onto the wall it is dropped on");
                m.Undo();
                Drop("h-terrace", On(Where(peak, 0.5f, Vector3.zero)));
                Say(m.Design.parts.Count == parts && m.Design.parts[m.Design.RoofOf(peak)].id == "h-terrace", "another roof takes the place of the one that was there");
                m.Undo();
                Drop("h-shade", On(Where(peak, 0.5f, Vector3.zero)));
                Say(Holds(m.Design) == null && m.Design.parts.Last().id == "h-shade" && m.Design.parts[m.Design.parts.Last().on].on == -1, "a door goes down to the ground floor, wherever it is dropped");
                m.Undo();
                Drop("h-round", new Vector2(g.cam.pixelWidth * 0.5f, 3f));
                Say(m.Design.parts.Count == parts, "beside the table nothing happens");
                Say(!m.Put(HouseParts.Of("h-onion")) && m.Design.parts.Count == parts, "what isn't won yet stays on the shelf");

                // What is on it is moved, turned, made bigger and dragged off.
                // (The first bare piece of wall there is.)
                var at = Vector2.zero;
                for (int i = 0; i < 400 && (m.Hover == null || !m.Hover.Is(HouseSlot.Room)); i++)
                {
                    at = On(Where(m.Design.Lowest(peak), 0.2f + i % 20 * 0.09f, g.cam.transform.right * (i / 20 - 10f) * 0.12f));
                    Mouse(at, false, false);
                }
                bool found = m.Hover != null && m.Hover.Is(HouseSlot.Room);
                var room_ = m.Hover;
                float turn = room_?.turn ?? 0f, size = room_?.size ?? 0f;
                Mouse(at, true, true); Mouse(at, false, false);
                Say(found && m.Design.parts.Count == parts && m.Design.parts.Any(p => p.Is(HouseSlot.Room) && Mathf.Abs(p.turn - turn - 45f) < 0.1f), $"a click turns a room ({room_?.id})");
                m.Undo();
                Mouse(at, false, false);
                Mouse(at, false, false, false, 1f);
                Say(m.Design.Rooms.Any(r => m.Design.parts[r].size > size * 1.03f) && Holds(m.Design) == null, "the wheel makes it bigger");
                m.Undo();
                Mouse(at, false, false);
                int gone = m.Design.parts.IndexOf(m.Hover), with = m.Design.parts.Count(p => p.on == gone && !p.Is(HouseSlot.Room)) + 1;
                Mouse(at, true, true);
                for (int i = 1; i <= 5; i++) Mouse(Vector2.Lerp(at, new Vector2(g.cam.pixelWidth * 0.5f, 3f), i / 5f), false, true);
                string tip = m.Tip;
                Mouse(new Vector2(g.cam.pixelWidth * 0.5f, 3f), false, false);
                Say(tip == HouseMaker.OffHelp && m.Design.parts.Count == parts - with && Holds(m.Design) == null, $"dragged away, a room goes with the {with - 1} things on it: {tip}");
                m.Undo();
                Say(m.Design.parts.Count == parts, "and comes back with Undo");
                // Every part by a click.
                foreach (var def in HouseParts.All.Where(p => p.start)) if (def.slot != HouseSlot.Room) { if (!m.Put(def)) Say(false, $"{def.name} can be put on by a click: {m.Tip}"); if (Holds(m.Design) != null) Say(false, $"{def.name}: {Holds(m.Design)}"); }
                for (int i = 0; i < 8; i++) m.Put(HouseParts.Of("h-round"));
                Say(m.Design.Rooms.Count() <= HouseDesign.MostRooms && Holds(m.Design) == null, $"by clicking it has {m.Design.Rooms.Count()} rooms and {m.Design.parts.Count} parts. {Holds(m.Design)}");
                var slow = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 20; i++) Mouse(On(Where(m.Design.Rooms.First(), 0.3f + i * 0.02f, Vector3.zero)), false, false);
                Say(slow.Elapsed.TotalMilliseconds / 20 < 25, $"moving the mouse over it takes {slow.Elapsed.TotalMilliseconds / 20:0.0} ms a time");

                // Without a door it isn't built.
                m.Choose(2);
                Say(m.Design.parts.Count == 1, "a new page is one plain room");
                g.Step(0.05f);
                Say(m.Tip.Contains("a door"), m.Tip);
                g.Escape();
                Say(!g.Making && g.hud.bar.BuildingsOpen && g.data.modern.House(CityKind.Home).Chosen == null, "Escape leads back to the cards; what has no door isn't built");
                g.OpenHouseMaker(CityKind.Home);
                m.Choose(1);
                m.Finish();
                var mine = g.data.modern.House(CityKind.Home).Chosen;
                Say(mine != null, $"now homes are built like the {mine?.name}");
                float shells = g.Shells;
                Say(PutSomewhere(g, CityKind.Home) && g.city.buildings.Last().design != null && Mathf.Abs(shells - g.Shells - mine.Numbers().price) < 0.01f, $"the next home looks like it, and costs {shells - g.Shells:0} shells");
                Say(g.city.buildings.Contains(old) && old.design == null, "the old one stays as it was");
                var built = g.city.buildings.Last();
                string looks = JsonUtility.ToJson(built.design);
                g.OpenHouseMaker(CityKind.Home);
                m.Choose(1);
                m.PaintIt(Color.magenta, 0);
                m.Finish();
                Say(JsonUtility.ToJson(built.design) == looks, "changing the page doesn't change what stands");

                // What it is good for.
                foreach (var b in g.city.buildings) { b.grown = 1f; b.growth?.Show(1f); }
                float quiet = CityMoney.Wanted(g.city);
                int day = g.city.ShellsASecond();
                var hall = g.city.Hall;
                Say(g.NewHall(true) != null, "the hall: " + g.NewHall(true));
                g.data.modern.House(CityKind.Hall).chosen = 1;
                shells = g.Shells;
                Say(g.NewHall() == null && g.city.Hall != hall && g.city.Hall.design != null && !g.city.Hall.Done && g.Shells < shells, $"a new hall is begun for {shells - g.Shells:0} shells");
                Pass(g, g.city.Hall.Time + 6f);
                Say(g.city.Hall.Done && g.fleet.forts.Count(f => f.building == g.city.Hall) == 1 && !g.fleet.forts.Exists(f => f.building == hall), $"and stands, {g.city.Hall.High:0.0} m high; the city makes {g.city.ShellsASecond()} shells a second (before {day})");
                Say(g.city.FlagAt.y > g.city.Hall.at.y + 5f, "the flag is on top of it");
                g.data.modern.House(CityKind.Tower).chosen = 1;
                Say(PutSomewhere(g, CityKind.Tower), "a tower like the page is built");
                Pass(g, 18f);
                var fort = g.fleet.forts.Find(f => f.building != null && f.building.kind == CityKind.Tower);
                Say(fort != null && Mathf.Abs(fort.most - Fort.TowerStrength * HouseNumbers.Counts(fort.building.numbers.strength)) < 0.1f, $"it holds {fort?.most:0} (the usual {Fort.TowerStrength:0}) and shoots {fort?.quick:0.00} times as fast");
                var pretty = HouseDesign.Starter(CityKind.Joy, g.Colour);
                foreach (var part in new[] { "h-pennant", "h-flowers", "h-balcony", "h-garden", "h-string" }) pretty.parts.Add(new HousePart { id = part, on = 0, up = 0.4f });
                Say(HouseNumbers.Counts(pretty.Numbers().beauty) > 1.2f, $"a joy place with more on it is prettier ({pretty.Numbers().beauty:0.00})");
                var joy = g.city.Put(CityKind.Joy, g.city.at + Vector3.right * 300f, 0f, 0, 1f, pretty);
                float glad = CityMoney.Wanted(g.city);
                g.city.Again(joy, null, 1f);
                Say(glad > CityMoney.Wanted(g.city) + 0.01f, $"and makes the people more content ({glad:0.00}, with the usual one {CityMoney.Wanted(g.city):0.00})");
                g.city.Remove(g.city.buildings.Last());

                // Parts come with cities.
                int known = HouseParts.All.Count(g.Has);
                var names = g.raids.FindHouse(2, 4);
                Say(names.Count == 2 && HouseParts.All.Count(g.Has) == known + 2, "a city teaches two: " + string.Join(", ", names));
                for (int i = 0; i < 12; i++) g.raids.FindHouse(2, i);
                Say(HouseParts.All.All(g.Has), "after all of them there is nothing left to learn");

                // Saved.
                g.Gather();
                Say(g.data.modern.cities[0].designs.Count == 3, $"{g.data.modern.cities[0].designs.Count} designs are kept with the city");
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(g.data));
                StageHandoff.StoreModern(data, true);
                var was = g.city.buildings.Select(b => b.design == null ? "" : JsonUtility.ToJson(b.design)).ToList();
                var g2 = StartStage<ModernWarGame>(ModernScenePath);
                Say(g2.city.buildings.Select(b => b.design == null ? "" : JsonUtility.ToJson(b.design)).SequenceEqual(was) && was.Count(x => x != "") == 3, "saved and opened again every building looks the same");
                Say(g2.data.modern.House(CityKind.Home).chosen == 1 && g2.data.modern.House(CityKind.Home).pages.Count == 2, "and the books are as they were");
                data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
                data.modern.houses.Clear();
                foreach (var c in data.modern.cities) { c.designs.Clear(); foreach (var b in c.buildings) b.design = 0; }
                StageHandoff.StoreModern(data, true);
                var g3 = StartStage<ModernWarGame>(ModernScenePath);
                Say(g3.data.modern.houses.Count == 5 && g3.city.buildings.All(b => b.design == null), "a game from before looks as it did, and gets the books");
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(HouseCheck + "maker check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        [MenuItem("Spork/Render House Previews")]
        public static void RenderHousePreviews() { HouseShelf(); HouseScenes(); }

        /// The finished ones, surprises, and the maker.
        public static void HouseShelf()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                var stand = new Vector3(0f, 300f, 0f);
                var dice = new System.Random(21);
                var colours = new[] { g.Colour, new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f), new Color(0.45f, 0.75f, 0.4f) };
                for (int sheet = 0; sheet < 3; sheet++)
                {
                    var root = new GameObject("shelf").transform;
                    root.position = stand;
                    void Stand(Mesh mesh, Vector3 at, float yaw)
                    {
                        var t = new GameObject("house").transform;
                        t.SetParent(root, false);
                        t.localPosition = at;
                        t.localRotation = Quaternion.Euler(0f, yaw, 0f);
                        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Spork.Cell.Sea.Look("Works");
                    }
                    var w = new Works();
                    w.Of(Works.Cobbles, new Color(0.7f, 0.62f, 0.52f)).Round(Vector3.down * 0.3f, 48, (0f, 40f), (0.3f, 40f));
                    Stand(w.Build("floor"), Vector3.zero, 0f);
                    for (int i = 0; i < 10; i++)
                    {
                        var k = HouseDesign.Kinds[i % 5];
                        float x = new[] { -15f, -7.5f, 1.2f, 8f, 16.5f }[i % 5], z = i < 5 ? 7f : -6f;
                        if (sheet == 0 && i < 5) { Stand(CityBuildings.Model(k, 0, CityBuildings.Colours.Of(g.Colour)).Build("usual"), new Vector3(x, 0f, z), 160f); continue; }
                        var d = sheet == 0 ? HouseDesign.Starter(k, g.Colour) : HouseDesign.Surprise(k, dice, p => true, colours[(i + sheet) % 5]);
                        Stand(CityBuildings.Model(d).Build("design"), new Vector3(x, 0f, z), 160f);
                    }
                    var cam = g.cam;
                    RenderSettings.fogStartDistance = 300f;
                    cam.transform.position = stand + new Vector3(0f, 19f, -38f);
                    cam.transform.LookAt(stand + Vector3.up * 2f);
                    cam.nearClipPlane = 0.2f;
                    cam.fieldOfView = 45f;
                    Object.FindAnyObjectByType<SkyLight>().Whole();
                    for (int i = 0; i < 6; i++) Render(cam, Path.Combine(outDir, "house-shelf-" + sheet + ".png"));
                    Object.DestroyImmediate(root.gameObject);
                }
                foreach (var (kind, page, folder) in new[] { (CityKind.Home, 1, 0), (CityKind.Hall, 1, 1), (CityKind.Tower, 1, 4), (CityKind.Home, 0, 3), (CityKind.Joy, 1, 7) })
                {
                    g.OpenHouseMaker(kind);
                    g.houseMaker.Choose(page);
                    g.houseMaker.OpenFolder(folder);
                    g.Step(1f);
                    UiKit.CaptureWith(g.houseMaker.canvas, g.cam);
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, $"house-maker-{kind}-{page}.png"));
                    g.houseMaker.Finish();
                    g.hud.bar.CloseCards();
                }
                Debug.Log("[Spork] house shelf done");
            }
            finally { Tidy(); }
        }

        /// A city built out of designs, by day and by night, and the row of cards.
        public static void HouseScenes()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                StageHandoff.StoreModern(WarStageGame.OnItsOwn(1), true);
                var g = StartStage<ModernWarGame>(ModernScenePath);
                g.Shells = 360000;
                g.data.modern.raidIn = 99999f;
                PullAll(g, 7);
                var sky = Object.FindAnyObjectByType<SkyLight>();
                foreach (var b in g.data.modern.houses) b.chosen = 1;
                var dice = new System.Random(3);
                foreach (var k in new[] { CityKind.Joy, CityKind.Workshop, CityKind.Home, CityKind.Home, CityKind.Tower, CityKind.Home, CityKind.Home, CityKind.Workshop, CityKind.Home, CityKind.Joy, CityKind.Tower, CityKind.Home })
                {
                    var book = g.data.modern.House(k);
                    if (book.pages.Count < 4 && g.city.Count(k) > 0) { book.pages.Add(HouseDesign.Surprise(k, dice, p => true, g.Colour)); book.chosen = book.pages.Count; }
                    PutSomewhere(g, k);
                }
                g.city.Again(g.city.Hall, g.data.modern.House(CityKind.Hall).Chosen, 1f);
                foreach (var b in g.city.buildings) if (b.growth != null) { b.grown = 1f; b.growth.Show(1f); }
                g.city.changed = true;
                void Shot(string name, Canvas canvas = null)
                {
                    if (canvas != null) UiKit.CaptureWith(canvas, g.cam);
                    if (sky != null) sky.Whole();
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, "house-" + name + ".png"));
                }
                g.LookAt(g.city.at, 48f);
                Pass(g, 2f);
                Shot("city");
                g.hud.bar.OpenBuildings();
                Pass(g, 0.2f);
                Shot("cards", g.hud.canvas);
                g.hud.bar.CloseCards();
                g.day.time = 0.72f;
                g.day.Apply();
                g.LookAt(g.city.at, 34f, 40f);
                Pass(g, 1f);
                Shot("night");
                Debug.Log("[Spork] house scenes done");
            }
            finally { Tidy(); }
        }
    }
}

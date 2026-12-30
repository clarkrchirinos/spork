using System.Collections.Generic;
using System.Linq;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.WarStage;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Spork.EditorTools
{
    /// Not a check: how long the frames of the real, running game take in every stage, and its hitches. Run in batch mode
    /// without -quit: Spork.EditorTools.SporkPlaySpeed.Measure. Lines with [Spork] play.
    [InitializeOnLoad]
    public static class SporkPlaySpeed
    {
        const string Flag = "spork.playspeed";
        static string[] scenes = { "MainMenu", "CellStage", "FishStage", "CreatureStage", "TribeStage", "WarStage" };
        /// Seconds in each stage.
        static float Long = 7f;
        /// Your own game (a copy of the save), in the war stage, all over the island: -speedSave <file>.
        const string Own = "spork.playspeed.own";
        static bool own;
        /// The cell stage as it is played, swimming about in every zone, and on to the next stages: -speedCell.
        const string Cell = "spork.playspeed.cell";
        static bool cell;
        /// The modern war stage, with all its cities, from near to far and back: -speedModern.
        const string Modern = "spork.playspeed.modern";
        static bool modern;
        /// How it begins, with the first vehicle and what comes after: -speedOpening.
        const string Opening = "spork.playspeed.opening";
        static bool opening;
        /// How it ends, with the great ship: -speedEnding.
        const string Ending = "spork.playspeed.ending";
        static bool ending;
        /// The space stage: over the ground of every planet, racing between them, and in the cockpit: -speedSpace.
        const string Space = "Spork.PlaySpeed.Space";
        static bool space;
        static readonly bool watch = System.Environment.GetCommandLineArgs().Contains("-speedScripts");
        static int zone;
        static double loadBegan, slowest;
        static readonly List<(string name, ProfilerRecorder r)> markers = new List<(string, ProfilerRecorder)>();
        static readonly Dictionary<string, int> events = new Dictionary<string, int>();
        static int spot;
        static double moved;

        static int at = -1, frame, startFrame;
        static double last, began;
        static RenderTexture rt;
        static Texture2D tiny;
        static readonly List<(double all, double draw, double update, double late, double ui, double gc, double alloc)> frames = new List<(double, double, double, double, double, double, double)>();
        static ProfilerRecorder update, late, ui, gc, alloc;

        static SporkPlaySpeed()
        {
            if (!SessionState.GetBool(Flag, false)) return;
            SaveGame.pathOverride = System.IO.Path.GetFullPath("Logs/test-save/speed-" + SaveGame.FileName);
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode) return;
                Application.runInBackground = true;
                // (As fast as it can, to see what a frame costs; -speedLimited: as it is played.)
                Debug.Log($"[Spork] play: the limit is {Application.targetFrameRate} frames a second");
                if (!System.Environment.GetCommandLineArgs().Contains("-speedLimited")) Application.targetFrameRate = -1;
                rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                rt.Create();
                tiny = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                ProfilerRecorder On(ProfilerCategory c, string name) => ProfilerRecorder.StartNew(c, name, 1);
                update = On(ProfilerCategory.Scripts, "BehaviourUpdate");
                late = On(ProfilerCategory.Scripts, "LateBehaviourUpdate");
                ui = On(ProfilerCategory.Gui, "UGUI.Rendering.UpdateBatches");
                gc = On(ProfilerCategory.Memory, "GC.Collect");
                alloc = On(ProfilerCategory.Memory, "GC Allocated In Frame");
                own = SessionState.GetBool(Own, false);
                cell = SessionState.GetBool(Cell, false);
                opening = SessionState.GetBool(Opening, false);
                ending = SessionState.GetBool(Ending, false);
                modern = opening || ending || SessionState.GetBool(Modern, false);
                if (modern) scenes = new[] { "MainMenu", "ModernWarStage" };
                space = SessionState.GetBool(Space, false);
                if (space) scenes = new[] { "MainMenu", "SpaceStage" };
                if (cell) scenes = new[] { "MainMenu", "CellStage", "FishStage", "CreatureStage", "TribeStage" };
                if (own) scenes = new[] { "MainMenu", "CreatureStage", "FishStage", "WarStage" };
                if (own || cell || modern || space)
                {
                    var some = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
                    Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(some);
                    foreach (var h in some)
                    {
                        var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
                        if (d.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds) markers.Add((d.Name, ProfilerRecorder.StartNew(d.Category, d.Name, 1)));
                    }
                }
                Debug.Log("[Spork] play: devices: " + string.Join(", ", InputSystem.devices.Select(d => $"{d.name} [{d.description.interfaceName} {d.layout}]")));
                InputSystem.onDeviceChange += (d, c) => Debug.Log($"[Spork] play: DEVICE {d.name} {c} at frame {frames.Count}");
                InputSystem.onEvent += (e, d) => { string k = (d == null ? "?" : d.name) + " " + e.type; events.TryGetValue(k, out int n); events[k] = n + 1; };
                Next();
                EditorApplication.update += Tick;
            };
        }

        public static void Measure()
        {
            SessionState.SetBool(Flag, true);
            System.IO.Directory.CreateDirectory("Logs/test-save");
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-speedSave");
            SessionState.SetBool(Own, i >= 0);
            SessionState.SetBool(Cell, args.Contains("-speedCell") || args.Contains("-speedLoad"));
            SessionState.SetBool(Modern, args.Contains("-speedModern"));
            SessionState.SetBool(Opening, args.Contains("-speedOpening"));
            SessionState.SetBool(Ending, args.Contains("-speedEnding"));
            SessionState.SetBool(Space, args.Contains("-speedSpace"));
            if (i >= 0) System.IO.File.Copy(args[i + 1], "Logs/test-save/speed-" + SaveGame.FileName, true);
            EditorSceneManager.OpenScene(PlayFromMenu.MenuScene, OpenSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            EditorApplication.EnterPlaymode();
        }

        static double Now => EditorApplication.timeSinceStartup;

        static void Next()
        {
            if (at >= 0) Report();
            at++;
            frames.Clear();
            if (at >= scenes.Length)
            {
                Debug.Log("[Spork] play: DONE");
                EditorApplication.update -= Tick;
                SessionState.SetBool(Flag, false);
                EditorApplication.Exit(0);
                return;
            }
            Long = own ? new[] { 1f, 22f, 8f, 8f }[at] : cell ? new[] { 1f, ZoneTime * Zones.All.Length, 1f, 1f, 1f }[at] : modern ? new[] { 1f, opening ? 58f : ending ? 46f : 42f }[at] : space ? new[] { 1f, SpacePart * SpaceParts }[at] : 7f;
            if (own && scenes[at] is "CreatureStage" or "FishStage")
            {
                // (As Continue does it.)
                var d = SaveGame.Read();
                if (scenes[at] == "FishStage") { d.stage = scenes[at]; d.fish = Spork.Fish.FishDesign.Starter(); d.position = new Vector3(0f, -3f, 0f); d.goal = 1; }
                else { d.stage = scenes[at]; d.creature ??= Spork.Creature.CreatureDesign.Starter(); }
                // (Walking about, not the ending.)
                d.xp = Mathf.Min(d.xp, 1);
                SaveGame.Open(d);
            }
            // (The cell goes on to the fish stage, as it does when ! is pressed.)
            if (cell && scenes[at] == "CellStage") SaveGame.Open(Swimmer(0));
            if (cell && scenes[at] == "FishStage") StageHandoff.Store(Swimmer(0).cell, 50);
            if (scenes[at] == "WarStage")
            {
                var d = WarStageGame.OnItsOwn(0);
                d.war.discovered = true;
                d.war.GunOf(GunType.Pistol);
                d.war.guns[0] = GunDesign.Ready(GunType.Pistol, TribeColours.All[Mathf.Max(0, d.war.colour)]);
                StageHandoff.StoreWar(d, true);
            }
            if (scenes[at] == "ModernWarStage") { Spork.ModernWarStage.ModernWarGame.full = !opening && !ending; Spork.ModernWarStage.ModernWarGame.tells = ending ? false : (bool?)null; StageHandoff.StoreModern(WarStageGame.OnItsOwn(1), true); }
            if (scenes[at] == "SpaceStage") StageHandoff.StoreSpace(WarStageGame.OnItsOwn(1), true);
            slowest = 0;
            // (Out of the pool the way a player goes: that is prepared, and has a fade.)
            if (cell && scenes[at] == "FishStage") Object.FindAnyObjectByType<CellStageGame>().SkipToFish();
            else if (at > 0) SceneManager.LoadScene(scenes[at]);
            zone = -1;
            loadBegan = at > 0 ? Now : 0;
            began = Now;
            startFrame = Time.frameCount;
        }

        /// Seconds in each zone. (-speedLoad: only how long going from one stage to the next takes.)
        static readonly float ZoneTime = System.Environment.GetCommandLineArgs().Contains("-speedLoad") ? 0.7f : 9f;

        static SaveData Swimmer(int z) => new SaveData { stage = "CellStage", cell = Spork.Cell.CellDesign.Starter(), dna = 50, zone = z, progress = (z + 0.1f) / Zones.All.Length };

        const float SpacePart = 4.5f;
        const int WakesFrom = 21;
        /// (-speedWake: only the waking planets and your own town. They take long enough by themselves.)
        static readonly bool felts = System.Environment.GetCommandLineArgs().Contains("-speedFelt"), wakes = felts || System.Environment.GetCommandLineArgs().Contains("-speedWake");
        /// (-speedFelt: only a world that the Smother holds, from space and on foot, until it is free.)
        static void FeltSpace(Spork.SpaceStage.SpaceStageGame g, int z, bool first)
        {
            var p = g.system.star.planets.FindLast(Spork.SpaceStage.Waking.Can);
            if (first)
            {
                Debug.Log($"[Spork] play: zone {z}: {new[] { "over the strands of a smothered", "landing on a smothered", "its wardens on", "freeing", "walking on a free" }[z - WakesFrom]} {p.kind} {p.form}");
                var s = g.visit?.explore?.smother;
                if (z == WakesFrom)
                {
                    g.hud.lessons.End();
                    foreach (var q in g.system.star.planets.Where(q => !q.home && q.kind != Spork.SpaceStage.PlanetKind.Storm)) g.smother.Take(q, 5);
                    g.flight.at = p.at + (-p.at.normalized + Vector3.up * 0.6f).normalized * (p.radius * 2.2f);
                    g.view.Snap();
                }
                else if (z == WakesFrom + 1) { g.flight.at = p.at + (-p.at.normalized + Vector3.up * 0.6f).normalized * (p.radius + 60f); g.Land(); }
                else if (z == WakesFrom + 2 && s != null) { var at = s.knot.at + (Vector3.zero - s.knot.at).normalized * 16f; at.y = g.visit.site.HeightAt(at.x, at.z); g.visit.player.transform.position = at; }
                else if (z == WakesFrom + 3 && s != null) { foreach (var r in s.roots) r.Hit(999f, g.visit.explore.You, Spork.SpaceStage.Weapon.Lance); s.knot.Hit(999f, g.visit.explore.You, Spork.SpaceStage.Weapon.Lance); }
            }
            if (g.visit != null && z > WakesFrom + 1) g.visit.cam.yaw += Time.deltaTime * 30f;
        }
        static float SpaceParts => wakes ? 5f : WakesFrom;
        /// Landing on a planet that is about to wake, the long rain, the land that becomes another one, a big town that is built, and walking about in it.
        static void WakeSpace(Spork.SpaceStage.SpaceStageGame g, int z, bool first)
        {
            var p = g.system.star.planets.FindLast(Spork.SpaceStage.Waking.Can);
            var c = g.worlds.Of(p);
            if (first)
            {
                Debug.Log($"[Spork] play: zone {z}: {new[] { "landing to wake", "the long rain on", "new land on", "a town on", "walking in the town, with six pirates over it, on" }[z - WakesFrom]} {p.About}");
                g.space.shells = 9000f;
                if (z == WakesFrom)
                {
                    g.hud.lessons.End();
                    g.flight.at = p.at + (-p.at.normalized + Vector3.up * 0.6f).normalized * (p.radius + 60f);
                    g.Land();
                }
                else if (z == WakesFrom + 1)
                {
                    if (c == null) g.space.changed.Add(c = new Spork.SpaceStage.Change { key = p.Key });
                    (c.landed, c.landing, c.air, c.warmth, c.life, c.doing, c.water) = (true, g.visit.site.land.Shift, 1f, 1f, 0f, 2, 0.4f);
                    g.worlds.Apply(p);
                }
                else if (z == WakesFrom + 2) { c.doing = 3; (c.water, c.life) = (1f, 0.999f); }
                else if (z == WakesFrom + 3) { (c.houses, c.grows, c.town) = (30, 40f, new Vector2(0f, -90f)); g.worlds.Apply(p); g.visit.Renew(); }
                else { var at = new Vector3(0f, 0f, -70f); at.y = g.visit.site.HeightAt(at.x, at.z); g.visit.player.transform.position = at; g.raids.Begin(c, g.peoples.all.Find(q => q.temper == Spork.SpaceStage.Temper.Pirates), 6); (c.guns, g.space.raid.left) = (3, 0.1f); }
            }
            if (z != WakesFrom && z != WakesFrom + 3 && g.visit != null) g.visit.cam.yaw += Time.deltaTime * 30f;
        }
        /// A fight with twelve ships, landing at a town, and walking about in it.
        static void OthersSpace(Spork.SpaceStage.SpaceStageGame g, int z, bool first)
        {
            var p = g.system.star.planets[1];
            if (first)
            {
                Debug.Log($"[Spork] play: zone {z}: {(z == 18 ? "a fight with twelve ships" : z == 19 ? "landing at a town" : "walking in the town")}");
                if (z == 18)
                {
                    g.flight.at = new Vector3(3000f, 2600f, 9000f);
                    g.view.Snap();
                    var band = g.peoples.all.Find(q => q.temper == Spork.SpaceStage.Temper.Pirates);
                    for (int i = 0; i < 2; i++) g.skies.Attack(band, 6);
                }
                else if (z == 19)
                {
                    foreach (var s in g.skies.ships) s.foe = false;
                    p.people = 3;
                    g.flight.at = p.at + (-p.at.normalized + Vector3.up * 0.6f).normalized * (p.radius + 60f);
                    g.Land();
                }
                else if (g.visit != null)
                {
                    var t = g.visit.site.land.town;
                    var at = t - t.normalized * 17f;
                    g.visit.player.transform.position = new Vector3(at.x, g.visit.site.HeightAt(at.x, at.y), at.y);
                }
            }
            if (z == 18) { g.shield = 1f; g.skies.held = true; }
            if (z == 20 && g.visit != null) g.visit.cam.yaw += Time.deltaTime * 30f;
        }
        /// Landing on a planet, walking about on it, and leaving it again, one after the other.
        static void VisitSpace(Spork.SpaceStage.SpaceStageGame g, int z, bool first)
        {
            var p = g.system.star.planets[new[] { 3, 5, 1 }[(z - 9) / 3]];
            int part = (z - 9) % 3;
            var v = g.visit;
            if (first)
            {
                Debug.Log($"[Spork] play: zone {z}: {(part == 0 ? "landing on" : part == 1 ? "walking on" : "leaving")} {p.About}");
                g.view.wantInside = false;
                if (part == 0)
                {
                    g.flight.at = p.at + (-p.at.normalized + Vector3.up * 0.6f).normalized * (p.radius + 60f);
                    g.Land();
                }
                else if (part == 1 && v != null) v.player.walkTo = new Vector3(60f, 0f, -120f);
                else if (part == 2 && v != null) { v.player.walkTo = null; v.player.transform.position = v.site.rampFoot; v.usePressed = true; }
            }
            if (part == 1 && v != null) v.cam.yaw += Time.deltaTime * 30f;
        }
        /// Close over the ground of one planet after the other, then racing, then in the cockpit; each part is told by itself.
        static void FlySpace(double now)
        {
            var g = Object.FindAnyObjectByType<Spork.SpaceStage.SpaceStageGame>();
            if (g == null || g.view == null) return;
            var all = g.system.star.planets;
            int z = Mathf.Min((int)((now - began) / SpacePart), (int)SpaceParts - 1) + (wakes ? WakesFrom : 0);
            var f = g.flight;
            if (z > 8)
            {
                bool first = z != zone;
                if (first) { Report(); frames.Clear(); zone = z; }
                if (z >= WakesFrom && felts) FeltSpace(g, z, first); else if (z >= WakesFrom) WakeSpace(g, z, first); else if (z > 17) OthersSpace(g, z, first); else VisitSpace(g, z, first);
                return;
            }
            if (z != zone)
            {
                if (zone >= 0) Report();
                frames.Clear();
                zone = z;
                g.hud.lessons.End();
                Debug.Log($"[Spork] play: zone {z}: " + (z < all.Count ? all[z].name + ", " + all[z].About : z == all.Count ? "racing" : z == all.Count + 1 ? "in the cockpit" : "a planet that fills the window"));
                var p = all[z < all.Count ? z : 0];
                var up = (-p.at.normalized + Vector3.up * 0.6f).normalized;
                f.at = p.at + up * (p.radius * (z == 8 ? 2.1f : 1f) + 45f);
                f.turn = z < all.Count || z == 8 ? Quaternion.LookRotation(p.at - f.at + Vector3.Cross(up, Vector3.right).normalized * (z == 8 ? 0f : p.radius * 1.2f), up) : Quaternion.LookRotation(up);
                g.view.wantInside = z >= 7;
                g.view.Snap();
            }
            // (The keys are read every frame, so it is pushed instead.)
            if (z == 6) (f.boosting, f.speed) = (1f, Spork.SpaceStage.ShipFlight.Fastest);
            if (z == 8) f.throttle = 0f;
        }

        /// Swims round the pool, in one zone after the other, with a cell that has a bit of everything.
        static void Swim(double now)
        {
            var g = Object.FindAnyObjectByType<CellStageGame>();
            if (g == null || g.player == null) return;
            int z = Mathf.Min((int)((now - began) / ZoneTime), Zones.All.Length - 1);
            if (z != zone)
            {
                if (zone >= 0) Report();
                frames.Clear();
                zone = z;
                if (z > 0) g.LoadSave(Swimmer(z));
                Debug.Log($"[Spork] play: zone {z}: {g.mode}, {g.creatures.creatures.Count} creatures, {g.food.items.Count} food, {g.obstacles.obstacles.Count} obstacles, {Object.FindObjectsByType<Renderer>().Length} things to draw");
            }
            float t = (float)(now - began), a = t * 0.35f, r = 40f + 30f * Mathf.Sin(t * 0.5f);
            g.player.transform.position = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            g.player.Heal();
            g.safeUntil = Time.time + 5f;
            // Which scripts the time goes to: Unity's own profiler watches a few frames in the middle of each zone.
            // (Only when asked, -speedScripts: starting and stopping it holds the game up.)
            int f = watch ? frames.Count % 120 : -1;
            if (f == 90) UnityEditorInternal.ProfilerDriver.enabled = true;
            else if (f == 100)
            {
                UnityEditorInternal.ProfilerDriver.enabled = false;
                Scripts();
            }
            if (frames.Count % 300 == 299) Debug.Log("[Spork] play: a usual frame: " + string.Join(", ", markers.Where(m => m.r.Valid && m.r.LastValue > 200000).OrderByDescending(m => m.r.LastValue).Take(30).Select(m => $"{m.name} {m.r.LastValue * 1e-6:0.0}")));
        }

        /// Five seconds at each height, and then all the way out and back in again.
        static void Sail(double now)
        {
            var g = Object.FindAnyObjectByType<Spork.ModernWarStage.ModernWarGame>();
            if (g == null || g.view == null) return;
            if (opening) { Tell(g); return; }
            if (ending) { Fly(g); return; }
            var heights = new[] { 32f, 75f, 140f, 330f, 700f, Spork.ModernWarStage.SeaCamera.MaxDistance, 40f, 41f };
            int z = Mathf.Min((int)((now - began) / 5), heights.Length - 1);
            if (z != zone)
            {
                if (zone >= 0) Report();
                frames.Clear();
                zone = z;
                Debug.Log($"[Spork] play: from {heights[z]:0} m, {g.pretend.vehicles.Count} vehicles, {g.pretend.cities.Count(c => !c.empty)} cities");
                g.view.LookAt(g.pretend.cities[z * 3 % g.pretend.cities.Count].at, heights[z]);
                if (z < 6) g.view.Snap();
            }
            g.view.Pan(Vector2.right * 0.15f, Time.deltaTime);
        }

        /// Types the word for the ending, watches it, and plays on.
        static void Fly(Spork.ModernWarStage.ModernWarGame g)
        {
            int z = !g.Flying ? 7 : g.ending.CardShowing ? 6 : (int)g.ending.shot;
            if (z == 7 && zone < 0) { foreach (char c in Spork.ModernWarStage.ModernWarGame.LiftCode) g.Typed(c); return; }
            if (z == 6 && zone == 6 && Now - told > 4) g.ending.goOnButton.onClick.Invoke();
            if (z == zone) return;
            if (zone >= 0) Report();
            frames.Clear();
            zone = z;
            told = Now;
            Debug.Log("[Spork] play: zone " + (z < 6 ? g.ending.shot.ToString() : z == 6 ? "the card" : "back in the city"));
        }

        /// Watches the opening, takes the first vehicle as it is after five seconds, and looks on.
        static void Tell(Spork.ModernWarStage.ModernWarGame g)
        {
            int z = g.Telling ? (int)g.opening.shot : g.maker != null && g.maker.IsOpen ? 6 : 7;
            if (z != zone)
            {
                if (zone >= 0) Report();
                frames.Clear();
                zone = z;
                told = Now;
                Debug.Log("[Spork] play: zone " + (z < 6 ? g.opening.shot.ToString() : z == 6 ? "the first vehicle" : "the lessons"));
            }
            if (z == 6 && Now - told > 5) g.maker.Finish();
        }
        static double told;

        /// Says which scripts took the longest in the last frame the profiler saw.
        static void Scripts()
        {
            int last = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
            using var view = UnityEditorInternal.ProfilerDriver.GetHierarchyFrameDataView(last - 1, 0, UnityEditor.Profiling.HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime, false);
            if (view == null || !view.valid) { Debug.Log("[Spork] play: scripts: nothing seen"); return; }
            var found = new List<(string name, float ms, float calls)>();
            void Look(int id, int deep)
            {
                var kids = new List<int>();
                view.GetItemChildren(id, kids);
                foreach (int k in kids)
                {
                    string name = view.GetItemName(k);
                    float ms = view.GetItemColumnDataAsFloat(k, UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime);
                    if (ms < 0.1f) continue;
                    if (name.Contains("Update()")) found.Add((name, ms, view.GetItemColumnDataAsFloat(k, UnityEditor.Profiling.HierarchyFrameDataView.columnCalls)));
                    else if (deep < 14) Look(k, deep + 1);
                }
            }
            Look(view.GetRootItemID(), 0);
            Debug.Log("[Spork] play: scripts: " + string.Join(", ", found.OrderByDescending(m => m.ms).Take(12).Select(m => $"{m.name.Substring(m.name.LastIndexOf(':') + 1)} {m.ms:0.0} ({m.calls:0})")));
        }

        static void Report()
        {
            var f = frames.Skip(10).ToList();
            if (f.Count == 0) { Debug.Log($"[Spork] play: {scenes[at]}: no frames"); return; }
            var by = f.OrderBy(x => x.all).ToList();
            Debug.Log($"[Spork] play: {scenes[at]}: a frame {f.Average(x => x.all):0.0} ms (middle {by[by.Count / 2].all:0.0}, slowest one in 100 {by[by.Count * 99 / 100].all:0.0}, worst {by.Last().all:0.0}); drawing {f.Average(x => x.draw):0.0}, scripts {f.Average(x => x.update):0.0} + {f.Average(x => x.late):0.0}, screen {f.Average(x => x.ui):0.00}, memory {f.Average(x => x.alloc) / 1024:0} KB a frame; {f.Count} frames, {f.Count(x => x.all > 33)} over 33 ms, starting took {frames[0].all:0} ms");
            foreach (var (x, i) in f.Select((x, i) => (x, i)).OrderByDescending(p => p.x.all).Take(5)) Debug.Log($"[Spork] play:    frame {i}: {x.all:0.0} ms (drawing {x.draw:0.0}, scripts {x.update:0.0} + {x.late:0.0}, memory clean-up {x.gc:0.0}, {x.alloc / 1024:0} KB)");
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == frame) return;
            frame = Time.frameCount;
            AudioListener.volume = 0f;
            double now = Now;
            // (The first picture of a stage: this is how long the loading took.)
            if (loadBegan > 0) slowest = System.Math.Max(slowest, now - System.Math.Max(last, loadBegan));
            if (loadBegan > 0 && SceneManager.GetActiveScene().name == scenes[at])
            {
                Debug.Log($"[Spork] play: LOADING {scenes[at]} took {(now - loadBegan) * 1000:0} ms, standing still for {slowest * 1000:0} ms");
                loadBegan = 0;
            }
            if (cell && scenes[at] == "CellStage" && frame > startFrame + 5) Swim(now);
            if (space && scenes[at] == "SpaceStage" && frame > startFrame + 5) FlySpace(now);
            if (modern && scenes[at] == "ModernWarStage" && frame > startFrame + 5) Sail(now);
            var cam = Camera.main;
            double draw = 0;
            double Ms(ProfilerRecorder r) => r.Valid ? r.LastValue * 1e-6 : 0;
            if (cam != null)
            {
                RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
                RenderTexture.active = rt;
                tiny.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = null;
                draw = (Now - now) * 1000;
            }
            var land = own && scenes[at] == "CreatureStage" ? Object.FindAnyObjectByType<Spork.CreatureStage.CreatureStageGame>() : null;
            if (land != null && land.player != null && frame > startFrame + 5)
            {
                // Running round the island, past the nests.
                float t = (float)(Now - began), a = t * 0.2f, r = 60f + 50f * Mathf.Sin(t * 0.37f);
                var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                p.y = Spork.CreatureStage.Island.Height(p.x, p.z);
                land.player.transform.position = p;
                land.player.health = 1f;
                if (frame % 600 == 0) Debug.Log("[Spork] play: a usual frame: " + string.Join(", ", markers.Where(m => m.r.Valid && m.r.LastValue > 300000).OrderByDescending(m => m.r.LastValue).Take(26).Select(m => $"{m.name} {m.r.LastValue * 1e-6:0.0}")));
                if (frame == startFrame + 6) Debug.Log($"[Spork] play: creature stage is {land.mode}, {land.wild.all.Count} wild creatures");
            }
            if (own && scenes[at] == "FishStage" && frame == startFrame + 6) Debug.Log("[Spork] play: fish stage is " + Object.FindAnyObjectByType<Spork.FishStage.FishStageGame>()?.mode);
            if (own && scenes[at] == "WarStage" && frame > startFrame + 5 && Now - moved > 3)
            {
                moved = Now;
                var war = Object.FindAnyObjectByType<WarStageGame>();
                if (war != null && war.Walking)
                {
                    var places = war.camps.all.Concat(war.camps.roam).Select(c => c.at).ToList();
                    if (war.camps.town != null) places.Insert(1, war.camps.town.at);
                    var to = places[spot++ % places.Count];
                    var from = war.Ground(to + (war.startAt - to).normalized * 18f);
                    war.player.health = 100f;
                    war.player.Stand(from, Quaternion.LookRotation(to - from).eulerAngles.y);
                    Debug.Log($"[Spork] play: frame {frames.Count}: to place {spot}");
                }
            }
            if ((own || cell || modern) && frame > startFrame + 1 && (now - last) * 1000 > 25)
                Debug.Log($"[Spork] play: HITCH frame {frames.Count}, {(now - last) * 1000:0} ms: " + string.Join(", ", markers.Where(m => m.r.Valid && m.r.LastValue > 1500000).OrderByDescending(m => m.r.LastValue).Take(40).Select(m => $"{m.name} {m.r.LastValue * 1e-6:0}")) + " | events: " + string.Join(", ", events.Select(e => $"{e.Key} {e.Value}")));
            events.Clear();
            if (frame > startFrame + 1) frames.Add(((now - last) * 1000, draw, Ms(update), Ms(late), Ms(ui), Ms(gc), alloc.Valid ? alloc.LastValue : 0));
            last = now;
            if (Now - began > Long && frames.Count > 20) Next();
        }
    }
}

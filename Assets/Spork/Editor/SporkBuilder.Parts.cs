using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Gameplay;
using Spork.Menu;
using Spork.ModernWarStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The windows and the later parts of all four makers: their check, and pictures of them.
    public static partial class SporkBuilder
    {
        /// Something plain of each kind that can carry any part.
        static Design Bare(int kind, int body, Color c)
        {
            var d = new Design { kind = kind, body = body, main = c, name = "try" };
            foreach (var p in kind == 0 ? new[] { "bigwheels", "thrower" } : kind == 1 ? new[] { "oars", "boat-thrower" } : kind == 2 ? new[] { "broadwings", "puller", "air-thrower" } : new[] { "ship-fans", "ship-kettles", "ship-lookout" }) d.Put(p);
            return d;
        }

        /// Check: no hull has windows of its own; every window fits on every hull, up to twelve of them, and they can be dragged; the
        /// shelves have room for all parts; and the flames of the thrusters grow with the speed.
        [MenuItem("Spork/Check Windows")]
        public static void CheckWindows()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] windows: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var v = new GameObject("try").AddComponent<VehicleBody>();
                int lit = 0, off = 0, tried = 0;
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                    for (int body = 0; body < DesignParts.BodiesOf(kind).Length; body++)
                    {
                        string name = DesignParts.BodiesOf(kind)[body].id;
                        v.Build(new Design { kind = kind, body = body, main = Color.cyan }, true);
                        var mesh = v.hull.GetComponent<MeshFilter>().sharedMesh;
                        var (at, colours) = (mesh.vertices, mesh.colors);
                        // (What shines: the lamps in front of a land vehicle, the rings of the drum, and the lights of the round balloon.)
                        int shines = Enumerable.Range(0, at.Length).Count(i => colours[i].a < 0.5f && !(kind == 0 && at[i].z > v.shape.len * 0.3f));
                        if (shines > 0 && name != "ship-drum" && name != "puff") { lit++; Debug.Log($"[Spork] {name} still has {shines} corners that shine"); }
                        foreach (var p in DesignParts.AllOf(kind).Where(p => p.slot == PartSlot.Window))
                            foreach (var (along, turn) in new[] { (-1f, 34f), (0.2f, 60f), (0.85f, 0f), (0.4f, 110f) })
                            {
                                var d = Bare(kind, body, Color.cyan);
                                var put = d.Put(p.id, along, turn);
                                v.Build(d, true);
                                tried++;
                                var model = v.models.First(m => m.part == put).model;
                                var box = model.GetComponent<MeshFilter>().sharedMesh.bounds;
                                var hull = v.hull.GetComponent<MeshFilter>().sharedMesh.bounds;
                                bool two = put.turn > 9f, both = box.min.x < 0f && box.max.x > 0f && Mathf.Abs(box.center.x) < 0.08f;
                                // (A windshield stands up from the hull; everything else lies in it.)
                                hull.Expand(p.id == "win-shield" ? 1f : 0.7f);
                                if (!both || !hull.Contains(box.min) || !hull.Contains(box.max) || float.IsNaN(box.size.sqrMagnitude) || box.size.sqrMagnitude < 0.01f) { off++; Debug.Log($"[Spork] {p.id} on {name} at {along}, {turn} ({two}): {box}, hull {hull}"); }
                            }
                    }
                Say(lit == 0, "no hull has a window of its own");
                Say(off == 0, $"{tried} times a window on a hull: each sits on it, the same on both sides");

                // Many of them.
                var many = Bare(1, 0, Color.red);
                for (int i = 0; i < 15; i++) many.Put("win-round");
                var panes = many.parts.Where(p => p.Def.slot == PartSlot.Window).ToList();
                Say(panes.Count == DesignParts.MostWindows && panes.Select(p => (Mathf.Round(p.along * 100f), Mathf.Round(p.turn))).Distinct().Count() == panes.Count, $"clicked again and again there are {panes.Count}, each in its own place");
                var kept = many.Clone();
                Say(JsonUtility.ToJson(kept) == JsonUtility.ToJson(many), "they are kept in a saved game");

                // The flames.
                int burn = 0, still = 0;
                foreach (int kind in new[] { 0, 1, 2 })
                    foreach (var p in DesignParts.AllOf(kind).Where(p => p.slot == PartSlot.Moves || p.slot == PartSlot.Engine))
                    {
                        var d = Bare(kind, 0, Color.cyan);
                        d.Put(p.id);
                        v.Build(d);
                        if (v.Flames == 0) continue;
                        burn++;
                        v.whirls = 0f;
                        for (int i = 0; i < 40; i++) v.Step(0.1f, 0f, i * 0.1f, 1f);
                        float slow = v.FlameLong;
                        v.whirls = 1f;
                        for (int i = 0; i < 40; i++) { v.Roll(0.9f); v.Step(0.1f, 0f, i * 0.1f, 1f); }
                        if (v.FlameLong < slow * 2f) { still++; Debug.Log($"[Spork] {p.id}: {slow} -> {v.FlameLong}"); }
                    }
                Say(burn == 9 && still == 0, $"{burn} engines burn, and all their flames are longer the faster it goes");
                Object.DestroyImmediate(v.gameObject);

                // In the makers.
                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                g.data.modern.ships.Clear();
                g.data.modern.ships.Add(Design.ShipStarter(g.Colour));
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    g.OpenMaker(0, kind);
                    g.Step(0.05f);
                    var maker = g.maker;
                    var slots = DesignParts.SlotsOf(kind);
                    int folder = System.Array.FindIndex(slots, s => s.slot == PartSlot.Window);
                    maker.OpenFolder(folder);
                    g.Step(0.05f);
                    int seen = maker.canvas.GetComponentsInChildren<UnityEngine.UI.Image>().Count(i => i.name.StartsWith("win-"));
                    Say(folder > 0 && maker.folderButtons[folder].GetComponentInChildren<UnityEngine.UI.Text>().text == "Windows" && seen == 8 && maker.Tip == DesignMaker.WindowHelp, $"kind {kind}: a folder of {seen} windows: {maker.Tip}");
                    // All tiles of every shelf are above the words, and none lies on another.
                    int bad = 0;
                    string counts = "";
                    for (int n = 0; n < slots.Length; n++)
                    {
                        maker.OpenFolder(n);
                        var tiles = maker.canvas.GetComponentsInChildren<UnityEngine.UI.Image>().Where(i => DesignParts.Of(i.name) != null).Select(i => (RectTransform)i.transform).ToList();
                        counts += $" {slots[n].name} {tiles.Count},";
                        var all = tiles.Select(t => new Rect(t.offsetMin, t.offsetMax - t.offsetMin)).ToList();
                        for (int i = 0; i < all.Count; i++) if (all[i].yMin < -582f || all[i].xMax > 272f || all.Where((_, k) => k > i).Any(o => o.Overlaps(all[i]))) bad++;
                        if (tiles.Count != DesignParts.AllOf(kind).Count(p => p.slot == slots[n].slot) + (slots[n].slot == PartSlot.Body ? DesignParts.Blocks.Length : 0)) bad++;
                    }
                    Say(bad == 0, $"kind {kind}: there is room for all parts:{counts.TrimEnd(',')}");
                    // One is clicked on, grabbed, moved, and dragged away.
                    int before = maker.Design.parts.Count;
                    maker.Put(DesignParts.Of("win-square"));
                    maker.Put(DesignParts.Of("win-square"));
                    g.Step(0.05f);
                    var first = maker.Design.parts[before];
                    void Mouse(Vector2 at, bool press, bool down) { maker.Mouse(at, false, press, down, 0f, Vector2.zero, 0.05f); g.Step(0.05f); }
                    Vector2 On(float t, float round) => g.cam.WorldToScreenPoint(maker.body.transform.TransformPoint(maker.body.shape.On(t, round, 0.05f)));
                    // (Looked at from its side, with nothing before it.)
                    (maker.yaw, maker.pitch) = (270f, 6f);
                    foreach (var p in maker.Design.parts.Where(p => !DesignParts.Several(p.Def.slot)).ToList()) maker.TakeOff(p);
                    g.Step(1f);
                    float t0 = Mathf.Lerp(0.07f, 0.93f, first.along);
                    Mouse(On(t0, first.turn), false, false);
                    bool found = maker.Hover?.id == first.id;
                    Mouse(On(t0, first.turn), true, true);
                    Mouse(On(0.3f, 70f), false, true);
                    Mouse(On(0.3f, 70f), false, false);
                    // (It is a piece of its own now.)
                    first = maker.Picked;
                    var want = maker.body.shape.On(0.3f, 70f) - Vector3.up * maker.body.shape.ride;
                    Say(found && first?.id == "win-square" && maker.Design.parts.Contains(first) && (first.foot - want).magnitude < 0.25f, $"kind {kind}: a window is dragged from {t0:0.00} to {first?.foot}, wanted {want}");
                    g.Step(1f);
                    Vector2 there = g.cam.WorldToScreenPoint(maker.World(first.foot));
                    Mouse(there, false, false);
                    Mouse(there, true, true);
                    Mouse(new Vector2(g.cam.pixelWidth * 0.5f, 4f), false, true);
                    Mouse(new Vector2(g.cam.pixelWidth * 0.5f, 4f), false, false);
                    Say(!maker.Design.parts.Contains(first), $"kind {kind}: dragged away it is gone");
                    for (int i = 0; i < 30; i++) maker.Undo();
                    maker.Finish();
                    g.hud.bar.CloseCards();
                }
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log("[Spork] windows check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Pictures of every later part and window, on hulls of each kind, and of the shelves of the makers. (-kind 0 to 3: only one.)
        [MenuItem("Spork/Render Parts")]
        public static void RenderParts()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var args = System.Environment.GetCommandLineArgs();
            int only = System.Array.IndexOf(args, "-kind") is int i0 && i0 >= 0 ? int.Parse(args[i0 + 1]) : -1;
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                g.folk.gameObject.SetActive(false);
                RenderSettings.fogStartDistance = 600f;
                var stand = g.Home + Vector3.up * 60f;
                var colours = new[] { g.Colour, new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) };
                string[][] windows = { new[] { "win-round", "win-square", "win-arch", "win-long" }, new[] { "win-star", "win-shutters", "win-bubble", "win-shield" } };
                // Each line: a body, and what is on it.
                (int body, string parts)[][] shown =
                {
                    new[] { (1, "ballwheels thruster slinger shields x-fin x-star"), (0, "starwheels twinjet doublerattler ropes x-spike x-dome"), (2, "hover rocket pipes x-aerial x-pipe"), (3, "ballwheels turbine slinger ropes x-barrel x-hoop"), (5, "hover fan doublerattler shields x-fin"), (4, "starwheels core pipes shields x-aerial") },
                    new[] { (0, "boat-jets roundhouse boat-slinger boat-shields x-barrel"), (1, "boat-rocket tent boat-doublerattler boat-ropes x-fin"), (3, "boat-fan ferry boat-pipes boat-shields x-star"), (2, "sternwheel roundhouse boat-slinger boat-ropes x-hoop"), (5, "boat-fan tent boat-pipes x-aerial"), (6, "boat-jets cart boat-slinger x-dome") },
                    new[] { (0, "deltawings air-jets twinfins air-doublerattler x-fin"), (4, "threewings ringfans ringtail air-pipes x-spike"), (2, "ringwing air-rocket twinfins air-doublerattler x-star"), (5, "deltawings turbines ringtail air-rattler x-aerial"), (1, "air-glow twinfins air-pipes x-hoop"), (7, "air-jets ringtail air-doublerattler x-dome") },
                    new[] { (0, "ship-panels ship-thrusters ship-bridge x-fin"), (4, "ship-fins ship-rockets ship-needle x-aerial"), (5, "ship-panels ship-ringjet ship-bridge x-star"), (6, "ship-fins ship-turbines ship-needle x-spike"), (7, "ship-fans ship-glow ship-bridge x-dome"), (1, "ship-panels ship-swivels ship-needle x-hoop") }
                };
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    if (only >= 0 && kind != only) continue;
                    for (int sheet = 0; sheet < 3; sheet++)
                    {
                        var made = new List<VehicleBody>();
                        for (int i = 0; i < 6; i++)
                        {
                            var (body, parts) = shown[kind][i];
                            // (The last sheet: windows only, on every hull but the last two.)
                            var d = new Design { kind = kind, main = colours[i % 4], body = sheet == 2 ? i : body };
                            if (sheet < 2) foreach (var p in parts.Split(' ')) d.Put(p);
                            for (int n = 0; n < 3; n++) d.Put(windows[sheet == 2 ? 1 : i % 2][(sheet == 2 ? i : n + sheet) % 4]);
                            if (sheet == 2) d.Put(windows[0][i % 4], 0.5f, 100f);
                            var v = new GameObject("vehicle").AddComponent<VehicleBody>();
                            v.Build(d);
                            if (kind < 3) for (int k = 0; k < 30; k++) { v.Roll(0.6f); v.Step(0.1f, 0f, k * 0.1f, 0f); }
                            v.transform.rotation = Quaternion.Euler(0f, sheet == 1 ? 38f : 142f, 0f);
                            made.Add(v);
                        }
                        float big = made.Max(v => Mathf.Max(v.Size.x, v.Size.z, v.Size.y * 0.7f));
                        for (int i = 0; i < 6; i++) made[i].transform.position = stand + new Vector3((i % 3 - 1) * big * 1.95f, (i < 3 ? 0.95f : -0.95f) * big, 0f);
                        g.cam.fieldOfView = 24f;
                        g.cam.nearClipPlane = 0.3f;
                        g.cam.farClipPlane = 900f;
                        g.cam.transform.position = stand + new Vector3(0f, big * 3.4f, -big * 10.5f);
                        g.cam.transform.LookAt(stand + Vector3.up * big * 0.3f);
                        if (kind == 3 && sheet < 2) foreach (var v in made) v.Burn(0.35f, 3f, 0f, g.cam);
                        Object.FindAnyObjectByType<SkyLight>().Whole();
                        for (int k = 0; k < 4; k++) Render(g.cam, Path.Combine(outDir, $"parts-{kind}-{sheet}.png"));
                        foreach (var v in made) Object.DestroyImmediate(v.gameObject);
                    }
                    g.data.modern.ships.Clear();
                    g.data.modern.ships.Add(Design.ShipStarter(g.Colour));
                    for (int folder = 0; folder < DesignParts.SlotsOf(kind).Length; folder++)
                    {
                        g.OpenMaker(0, kind);
                        g.maker.OpenFolder(folder);
                        if (DesignParts.SlotsOf(kind)[folder].slot == PartSlot.Window) for (int i = 0; i < 4; i++) g.maker.Put(DesignParts.Of("win-round"));
                        g.Step(1f);
                        UiKit.CaptureWith(g.maker.canvas, g.cam);
                        for (int i = 0; i < 4; i++) Render(g.cam, Path.Combine(outDir, $"parts-maker-{kind}-{folder}.png"));
                        for (int i = 0; i < 6; i++) g.maker.Undo();
                        g.maker.Finish();
                        g.hud.bar.CloseCards();
                        g.hud.canvas.enabled = false;
                    }
                }
                Debug.Log("[Spork] pictures of parts done");
            }
            finally { Tidy(); }
        }
    }
}

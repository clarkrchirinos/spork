using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.ModernWarStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// How often a colour is in what is drawn of a vehicle.
        static int Corners(VehicleBody v, Color c)
        {
            c = Works.Seen(c);
            int n = 0;
            foreach (var f in v.GetComponentsInChildren<MeshFilter>()) foreach (var k in f.sharedMesh.colors) if (Mathf.Abs(k.r - c.r) + Mathf.Abs(k.g - c.g) + Mathf.Abs(k.b - c.b) < 0.002f) n++;
            return n;
        }

        /// Check: no hull has a bottom in another color; every panel of every part can be filled, in the maker and in the game; and the brush does it with the mouse.
        [MenuItem("Spork/Check Brush")]
        public static void CheckBrush()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] brush: " + (ok ? "ok    " : "WRONG ") + what); }
            var made = new List<Object>();
            try
            {
                // Seen from below, a hull has the color of its paint, not of its planks.
                Color main = new Color(0.1f, 0.8f, 0.8f), second = new Color(0.9f, 0.1f, 0.1f);
                var v = new GameObject("hulls").AddComponent<VehicleBody>();
                made.Add(v.gameObject);
                var wooden = new List<string>();
                int hulls = 0;
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                    foreach (var def in DesignParts.BodiesOf(kind).Concat(kind == 0 ? DesignParts.Blocks : new DesignPartDef[0]))
                    {
                        hulls++;
                        var d = new Design { kind = kind, main = main, second = second };
                        d.parts.Add(new DesignPart { id = def.id, key = 1, free = true, placed = true });
                        v.Build(d, true);
                        var room = VehicleBody.BlockRoom(def.id);
                        int seen = 0;
                        var hit = new List<(int number, Color color)>();
                        for (int i = 0; i < 24; i++)
                            for (int k = 0; k < 40; k++)
                            {
                                var at = new Vector3(Mathf.Lerp(room.min.x, room.max.x, (i + 0.5f) / 24f), room.min.y - 1f, Mathf.Lerp(room.min.z, room.max.z, (k + 0.5f) / 40f));
                                if (!v.PanelAt(new Ray(at, Vector3.up), out var part, out int number, out _, out _)) continue;
                                seen++;
                                hit.Add((number, v.ColorOf(part, number)));
                            }
                        // (Of the planks is what looks different when only their color is another one.)
                        d.second = new Color(0.1f, 0.2f, 0.9f);
                        v.Build(d, true);
                        int wood = hit.Count(h => { var c = v.ColorOf(d.parts[0], h.number); return Mathf.Abs(c.r - h.color.r) + Mathf.Abs(c.g - h.color.g) + Mathf.Abs(c.b - h.color.b) > 0.01f; });
                        if (seen == 0 || wood > seen * 0.12f) wooden.Add($"{def.id} ({wood} of {seen})");
                    }
                // (The pod has green leaves behind, with only a touch of the planks in them.)
                Say(wooden.All(w => new[] { "block-barrel ", "block-long ", "block-plank ", "raft ", "ship-pod " }.Any(w.StartsWith)), $"{hulls} hulls and blocks from below; of wood are only: {string.Join(", ", wooden)}");

                // Every panel of every part, each with a color of its own.
                int parts = 0, all = 0;
                var bad = new List<string>();
                var game = new GameObject("in the game").AddComponent<VehicleBody>();
                made.Add(game.gameObject);
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                    foreach (var def in DesignParts.AllOf(kind).Concat(kind == 0 ? DesignParts.Blocks : new DesignPartDef[0]))
                    {
                        parts++;
                        var d = new Design { kind = kind };
                        d.parts.Add(new DesignPart { id = DesignParts.BodiesOf(kind)[0].id, key = 1, free = true, placed = true });
                        var p = new DesignPart { id = def.id, key = 2, twin = true, free = true, placed = true, on = 1 };
                        VehicleBody.Seat(d, p, new Vector3(0.9f, 0.1f, 0.2f), Vector3.right);
                        d.parts.Add(p);
                        v.Build(d, true);
                        var numbers = v.Panels.Where(x => x.part == p).Select(x => (x.number, x.side)).Distinct().ToList();
                        if (numbers.Count == 0 || numbers.Any(x => x.number < 0)) { bad.Add(def.id + " has none"); continue; }
                        all += numbers.Count;
                        var colors = new List<Color>();
                        foreach (var (number, side) in numbers)
                        {
                            int i = colors.Count;
                            colors.Add(new Color(0.02f + 0.93f * (i % 11) / 10f, 0.02f + 0.93f * (i / 11 % 11) / 10f, 0.5f + 0.4f * (i / 121) / 6f));
                            p.Fill(number, side, colors[i]);
                        }
                        v.Build(d, true);
                        game.Build(JsonUtility.FromJson<Design>(JsonUtility.ToJson(d)));
                        int here = colors.Count(c => Corners(v, c) > 0), there = colors.Count(c => Corners(game, c) > 0);
                        if (here != colors.Count || there != colors.Count) bad.Add($"{def.id}: {colors.Count} panels, {here} filled in the maker, {there} in the game");
                    }
                VehicleBody.Forget();
                Say(bad.Count == 0, $"{all} panels of {parts} parts can be filled. {string.Join("; ", bad.Take(12))}");

                // With the mouse.
                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                Color red = new Color(0.92f, 0.36f, 0.33f), blue = new Color(0.36f, 0.5f, 0.86f);
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    var m = Builder(g, kind);
                    var hand = new Hand { g = g, m = m };
                    string K = new[] { "vehicle", "boat", "aircraft", "ship" }[kind] + ": ";
                    foreach (string id in kind switch { 0 => new[] { "bigwheels" }, 1 => new[] { "paddles" }, 2 => new[] { "broadwings", "puller" }, _ => new[] { "ship-kettles" } }) m.Put(DesignParts.Of(id));
                    hand.Look(125f, 18f);
                    m.OpenFolder(DesignMaker.Paint);
                    g.Step(0.02f);
                    Say(m.brushOpen && m.Tip == DesignMaker.BrushHelp, K + $"the brush is what the paint opens with: {m.Tip}");
                    string before = JsonUtility.ToJson(m.Design);
                    int steps = CountUndo(m);
                    int Dabs() => m.Design.parts.Sum(p => p.dabs.Count);
                    var root = m.Shown.parts[0];
                    Say(hand.Seen(root, out var at), K + "the hull is seen");
                    m.TakeColor(red);
                    hand.Mouse(at, false, false, false);
                    Say(JsonUtility.ToJson(m.Design) == before && Corners(m.body, red) == 0 && CountUndo(m) == steps, K + "nothing is filled before the click");
                    hand.Click(at);
                    hand.Mouse(new Vector2(2f, 2f), true, false, false);
                    int filled = Dabs(), corners = Corners(m.body, red);
                    Say(filled >= 1 && corners > 0 && CountUndo(m) == steps + 1, K + $"a click fills {filled} panels ({corners} corners)");
                    hand.Click(at);
                    Say(CountUndo(m) == steps + 1, K + "again with the same color: nothing more to undo");
                    // The other colors change, this one stays.
                    m.PaintIt(new Color(0.3f, 0.7f, 0.3f), false);
                    Say(Corners(m.body, red) == corners, K + "it stays when the whole vehicle gets another color");
                    m.Undo();
                    // A pair: with the mirror both, without it one.
                    var pair = m.Shown.parts.Find(p => p.Both);
                    Vector2 on = default;
                    bool found = false;
                    foreach (float yaw in new[] { 100f, 70f, 130f, 160f, 40f }) { hand.Look(yaw, 14f); if (found = pair != null && hand.Seen(pair, out on)) break; }
                    Say(found, K + $"one of a pair is seen ({pair?.id})");
                    if (found)
                    {
                        m.TakeColor(blue);
                        hand.Click(on);
                        hand.Mouse(new Vector2(2f, 2f), true, false, false);
                        int two = Corners(m.body, blue);
                        m.Undo();
                        m.SetMirror(false);
                        // (It gives a little after a step back: only then it stands still again.)
                        g.Step(3f);
                        hand.Click(on);
                        hand.Mouse(new Vector2(2f, 2f), true, false, false);
                        int one = Corners(m.body, blue);
                        Say(two > 0 && one * 2 == two, K + $"with the mirror on both sides are filled ({two} corners), without it one ({one})");
                        m.SetMirror(true);
                        m.Undo();
                    }
                    // Held and dragged across it: more of them, one step.
                    hand.Look(125f, 18f);
                    steps = CountUndo(m);
                    int had = Dabs();
                    m.TakeColor(blue);
                    float w = g.cam.pixelWidth, h = g.cam.pixelHeight;
                    hand.Drag(at, at + new Vector2(w * 0.08f, h * 0.12f));
                    hand.Mouse(new Vector2(2f, 2f), true, false, false);
                    Say(CountUndo(m) == steps + 1 && m.Design.parts.Sum(p => p.dabs.Count(x => x.color.b > 0.8f)) >= 2, K + $"dragged across it fills {m.Design.parts.Sum(p => p.dabs.Count(x => x.color.b > 0.8f))} panels, in one step");
                    m.Undo();
                    Say(Dabs() == had, K + "one step back takes all of them off");
                    // The eraser, and undoing.
                    m.TakeEraser();
                    hand.Click(at);
                    hand.Mouse(new Vector2(2f, 2f), true, false, false);
                    Say(Dabs() == 0 && Corners(m.body, red) == 0, K + "the eraser gives it its first color back");
                    while (CountUndo(m) > steps - 1) m.Undo();
                    Say(JsonUtility.ToJson(m.Design) == before, K + "undone, all is as before");
                    float turned = m.yaw;
                    var empty = new Vector2(w * 0.6f, h * 0.97f);
                    m.Mouse(empty, false, true, true, 0f, Vector2.zero, 0.02f);
                    m.Mouse(empty, false, false, true, 0f, new Vector2(40f, 0f), 0.02f);
                    m.Mouse(empty, false, false, false, 0f, Vector2.zero, 0.02f);
                    Say(Mathf.Abs(m.yaw - turned) > 5f && JsonUtility.ToJson(m.Design) == before, K + "beside it, the mouse still turns the table");
                    m.OpenFolder(0);
                    m.Finish();
                    g.hud.bar.CloseCards();
                }
            }
            catch (System.Exception) { fails++; throw; }
            finally { foreach (var o in made) if (o != null) Object.DestroyImmediate(o); Tidy(); Debug.Log("[Spork] brush check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Pictures: the paint page with the brush, and all hulls and blocks from below.
        public static void RenderBrush()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    var m = Builder(g, kind);
                    var hand = new Hand { g = g, m = m };
                    foreach (string id in kind switch { 0 => new[] { "bigwheels", "thrower", "win-square" }, 1 => new[] { "paddles", "cabin" }, 2 => new[] { "broadwings", "puller", "fishtail" }, _ => new[] { "ship-rockets", "win-square" } }) m.Put(DesignParts.Of(id));
                    m.OpenFolder(DesignMaker.Paint);
                    Look(m, g, 1600, 900);
                    hand.Look(140f, 14f);
                    float w = g.cam.pixelWidth, h = g.cam.pixelHeight;
                    var colors = new[] { new Color(1f, 0.85f, 0.42f), new Color(0.92f, 0.36f, 0.33f), new Color(0.72f, 0.6f, 0.98f), new Color(1f, 0.98f, 0.94f) };
                    int n = 0;
                    foreach (var p in m.Shown.parts.Select(p => p.key).ToList())
                        if (hand.Seen(m.Shown.parts.Find(x => x.key == p), out var at)) { m.TakeColor(colors[n++ % 4]); hand.Click(at); if (n == 4) break; }
                    m.TakeColor(colors[1]);
                    var last = new Vector2(w * 0.62f, h * 0.45f);
                    UiKit.CaptureWith(m.canvas, g.cam);
                    Canvas.ForceUpdateCanvases();
                    if (hand.Seen(m.Shown.parts[0], out var on)) last = on + new Vector2(w * 0.05f, 0f);
                    hand.Mouse(last, false, false, false);
                    Shot(m, g, Path.Combine(outDir, $"brush-{kind}.png"), 1600, 900);
                    if (kind == 0) { m.OpenBrush(false); Shot(m, g, Path.Combine(outDir, "brush-whole.png"), 1600, 900); m.OpenBrush(true); }
                    m.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    m.OpenFolder(0);
                    m.Finish();
                    g.hud.bar.CloseCards();
                    g.hud.canvas.enabled = false;
                }
                // All hulls, from below.
                var spot = new Vector3(0f, 300f, 0f);
                var list = Enumerable.Range(0, DesignParts.Kinds).SelectMany(k => DesignParts.BodiesOf(k).Select(d => (k, d))).Concat(DesignParts.Blocks.Select(d => (0, d))).ToList();
                var stand = new List<GameObject>();
                for (int i = 0; i < list.Count; i++)
                {
                    var (k, def) = list[i];
                    var d = new Design { kind = k, main = new[] { new Color(0.2f, 0.7f, 0.7f), new Color(0.95f, 0.6f, 0.3f), new Color(0.62f, 0.45f, 0.85f), new Color(0.9f, 0.4f, 0.4f) }[k] };
                    d.parts.Add(new DesignPart { id = def.id, key = 1, free = true, placed = true });
                    var v = new GameObject(def.id).AddComponent<VehicleBody>();
                    v.Build(d);
                    var room = VehicleBody.BlockRoom(def.id);
                    float size = 4f / Mathf.Max(room.size.x, room.size.y, room.size.z) / v.Scale;
                    v.transform.localScale *= size;
                    v.transform.SetPositionAndRotation(spot + new Vector3(i % 8 * 5f, -(i / 8) * 4.2f, 0f), Quaternion.Euler(-28f, 55f, 0f));
                    stand.Add(v.gameObject);
                }
                g.cam.transform.SetPositionAndRotation(spot + new Vector3(17.5f, -6.3f, -46f), Quaternion.identity);
                g.cam.fieldOfView = 30f;
                g.cam.aspect = 16f / 9f;
                for (int i = 0; i < 2; i++) Render(g.cam, Path.Combine(outDir, "brush-below.png"), 1600, 900);
                foreach (var o in stand) Object.DestroyImmediate(o);
                Debug.Log("[Spork] pictures of the brush done");
            }
            finally { Tidy(); }
        }
    }
}

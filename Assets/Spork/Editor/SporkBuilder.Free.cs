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
    /// Parts that go anywhere (FreeParts.cs): their check, and pictures of them.
    public static partial class SporkBuilder
    {
        static DesignPart Loose(string id, int face, float along, float turn, bool twin, float size = 1f) => new DesignPart { id = id, free = true, face = face, along = along, turn = turn, twin = twin, size = size };

        /// The room that everything of a part takes, seen from the vehicle.
        static Bounds RoomOf(VehicleBody v, DesignPart p)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var (part, model) in v.models)
            {
                if (part != p) continue;
                var mesh = model.GetComponent<MeshFilter>().sharedMesh;
                foreach (var q in mesh.vertices)
                {
                    var at = v.transform.InverseTransformPoint(model.TransformPoint(q));
                    if (any) b.Encapsulate(at); else (b, any) = (new Bounds(at, Vector3.zero), true);
                }
            }
            return b;
        }

        /// Check: every part can be anywhere on every hull, on one side or on both; sets fall apart into pieces that count the same; several
        /// engines work at once; the ship flies with a hull and an engine; and all of it with the mouse in the maker.
        [MenuItem("Spork/Check Free Parts")]
        public static void CheckFreeParts()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] free parts: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var v = new GameObject("try").AddComponent<VehicleBody>();
                var spots = new[] { (0, 0.5f, 90f), (1, 0.55f, 60f), (0, 0.3f, 0f), (2, 0.5f, 90f), (0, 0.62f, 135f), (1, 0f, 0f), (0, 0.8f, 40f), (0, 0.4f, 180f) };
                int tried = 0, off = 0, one = 0, turn = 0, backs = 0, fronts = 0, ends = 0;
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                    for (int body = 0; body < DesignParts.BodiesOf(kind).Length; body++)
                    {
                        string name = DesignParts.BodiesOf(kind)[body].id;
                        v.Build(new Design { kind = kind, body = body, main = Color.cyan }, true);
                        ends++;
                        if (v.shape.HasFace(1)) backs++;
                        if (v.shape.HasFace(2)) fronts++;
                        Debug.Log($"[Spork] {name}: back {v.shape.HasFace(1)}, front {v.shape.HasFace(2)}");
                        foreach (var def in DesignParts.AllOf(kind).Where(p => p.slot != PartSlot.Body))
                            for (int n = 0; n < 3; n++)
                            {
                                var (face, along, round) = spots[turn++ % spots.Length];
                                if (face != 0 && !v.shape.HasFace(face)) face = 0;
                                Bounds Try(float r, bool twin, out bool central)
                                {
                                    var p = Loose(def.id, face, along, r, twin);
                                    var d = new Design { kind = kind, body = body, main = Color.cyan };
                                    d.parts.Add(p);
                                    v.Build(d, true);
                                    tried++;
                                    central = p.Central;
                                    var room = RoomOf(v, p);
                                    var hull = v.hull.GetComponent<MeshFilter>().sharedMesh.bounds;
                                    hull = new Bounds(v.transform.InverseTransformPoint(v.hull.TransformPoint(hull.center)), hull.size);
                                    float low = Mathf.Min(room.min.y, hull.min.y);
                                    hull.Expand(0.1f);
                                    // (Boats are in the water, and ropes and rods end inside of the hull.)
                                    if (float.IsNaN(room.size.sqrMagnitude) || room.size.sqrMagnitude < 0.004f || room.size.magnitude > 16f || !hull.Intersects(room) || kind != 1 && low < -0.2f) { off++; if (off < 40) Debug.Log($"[Spork] {def.id} on {name}, face {face} at {along}, {r}, twin {twin}: {room}, hull {hull}"); }
                                    return room;
                                }
                                var right = Try(round, false, out bool middle);
                                var left = Try(-round, false, out _);
                                var both = Try(round, true, out _);
                                float wide = right.size.x * 0.03f + 0.02f;
                                bool mirrored = middle || Mathf.Abs(right.min.x + left.max.x) < wide && Mathf.Abs(right.max.x + left.min.x) < wide && Mathf.Abs(right.center.y - left.center.y) < 0.02f;
                                bool twins = middle || Mathf.Abs(both.center.x) < wide && Mathf.Abs(both.max.x - Mathf.Max(right.max.x, -right.min.x)) < wide;
                                if (!mirrored || !twins) { one++; if (one < 40) Debug.Log($"[Spork] {def.id} on {name}, face {face} at {along}, {round}: right {right}, left {left}, both {both}"); }
                            }
                    }
                Say(off == 0, $"{tried} times a part somewhere on a hull: each holds on to it, {off} don't");
                Say(one == 0, $"left is right in a mirror, and both is both: {one} aren't");
                Say(backs > 0 && fronts > 0, $"{backs} of {ends} hulls have a flat back, {fronts} a flat front");
                // The others are round there, or pointed: something can be behind them all the same.
                int none = 0;
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                    for (int body = 0; body < DesignParts.BodiesOf(kind).Length; body++)
                    {
                        var d = new Design { kind = kind, body = body, main = Color.cyan };
                        v.Build(d, true);
                        bool flat = v.shape.HasFace(1);
                        var p = Loose(kind == 0 ? "rocket" : kind == 1 ? "boat-rocket" : kind == 2 ? "air-rocket" : "ship-rockets", flat ? 1 : 0, 0f, 90f, true);
                        d.parts.Add(p);
                        v.Build(d, true);
                        var room = RoomOf(v, p);
                        float end = v.shape.Core(0f).z;
                        if (room.center.z > end + 0.3f) { none++; Debug.Log($"[Spork] behind {d.Body.id} ({(flat ? "flat" : "round")}, {end:0.0}): {room}"); }
                    }
                Say(none == 0, $"a rocket can be behind every hull ({none} not)");

                // Pieces.
                int sets = 0, less = 0;
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                    foreach (var def in DesignParts.AllOf(kind).Where(p => p.slot != PartSlot.Body && !DesignParts.Several(p.slot)))
                    {
                        var d = Bare(kind, 0, Color.cyan);
                        d.Put(def.id);
                        var p = d.In(def.slot);
                        var whole = d.Numbers();
                        var pieces = VehicleBody.Unfold(d, p);
                        d.parts.Remove(p);
                        d.parts.AddRange(pieces);
                        var loose = d.Numbers();
                        sets++;
                        int n = pieces.Sum(q => q.Both ? 2 : 1);
                        if (def.slot != PartSlot.Weapon && n != DesignParts.Pieces(def) || Enumerable.Range(0, 5).Any(i => Mathf.Abs(whole.Bar(i) - loose.Bar(i)) > 0.002f) || whole.carries != loose.carries || d.Missing() != null) { less++; Debug.Log($"[Spork] {def.id}: {n} pieces, not {DesignParts.Pieces(def)}, needs {d.Missing()}; {string.Join(" ", Enumerable.Range(0, 5).Select(i => $"{whole.Bar(i):0.00}/{loose.Bar(i):0.00}"))}"); }
                    }
                Say(less == 0, $"{sets} sets fall apart into pieces that do the same together");

                // Several engines.
                foreach (var (kind, ids) in new[] { (0, new[] { "kettle", "rocket", "fan" }), (1, new[] { "oars", "boat-jets", "boat-fan" }), (2, new[] { "puller", "air-jets", "ringfans" }), (3, new[] { "ship-kettles", "ship-rockets", "ship-glow" }) })
                {
                    var d = new Design { kind = kind, main = Color.cyan };
                    foreach (var id in ids) d.Join(id);
                    var slow = new Design { kind = kind, main = Color.cyan };
                    slow.Join(ids[0]);
                    v.Build(d, true);
                    bool all = ids.All(id => d.parts.Count(p => p.id == id) == 1 && RoomOf(v, d.parts.First(p => p.id == id)).size.sqrMagnitude > 0.05f);
                    int fires = kind == 3 ? v.Mouths().Count() : v.Flames;
                    Say(all && fires >= (kind == 3 ? 10 : 1) && d.Numbers().speed > slow.Numbers().speed, $"kind {kind}: {string.Join(", ", ids)} all at once, {fires} fires, speed {slow.Numbers().speed:0.0} -> {d.Numbers().speed:0.0}");
                    for (int i = 0; i < 12; i++) d.Join(ids[i % 3]);
                    int most = d.parts.Count(p => p.Def.slot == (kind == 0 ? PartSlot.Engine : PartSlot.Moves));
                    v.Build(d, true);
                    Say(most == DesignParts.MostEngines, $"kind {kind}: clicked on and on there are {most}");
                }

                // The ship.
                var ship = new Design { kind = 3, main = Color.cyan };
                Say(ship.Missing() == "an engine", "a bare hull needs " + ship.Missing());
                ship.parts.Add(Loose("ship-glow", 1, 0f, 0f, true));
                v.Build(ship);
                Say(ship.Missing() == null && v.Mouths().Count() == 1, $"with one engine behind it can fly ({ship.Numbers().speed:0.0})");
                var old = JsonUtility.FromJson<ModernSave>("{\"parts\":[\"ship-leaves\",\"ship-bells\"],\"ships\":[{\"kind\":3,\"parts\":[{\"id\":\"ship-bells\"}]}]}");
                Say(DesignParts.Of("ship-bells") == null && old.parts.SequenceEqual(new[] { "ship-leaves", "ship-rockets" }) && old.ships[0].parts[0].id == "ship-rockets" && !old.ships[0].parts[0].free, "the two bells are gone, and an older game has rockets instead");
                Object.DestroyImmediate(v.gameObject);

                // With the mouse.
                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                g.data.modern.ships.Clear();
                g.data.modern.ships.Add(Design.ShipStarter(g.Colour));
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    g.OpenMaker(0, kind);
                    var m = g.maker;
                    foreach (var p in m.Design.parts.ToList()) m.TakeOff(p);
                    // (The first whose back is flat.)
                    foreach (var hull in DesignParts.BodiesOf(kind)) { if (m.body.shape.HasFace(1)) break; m.Put(hull); }
                    g.Step(1f);
                    Vector2 On(float t, float round) => g.cam.WorldToScreenPoint(m.body.transform.TransformPoint(m.body.shape.On(t, round)));
                    Vector2 Behind(float far, float round) => g.cam.WorldToScreenPoint(m.body.transform.TransformPoint(Vector3.Lerp(m.body.shape.Middle(0f), m.body.shape.On(0f, round), far)));
                    void Mouse(Vector2 at, bool ui, bool press, bool down) { m.Mouse(at, ui, press, down, 0f, Vector2.zero, 0.2f); g.Step(0.05f); }
                    void Look(float yaw) { (m.yaw, m.pitch) = (yaw, 8f); g.Step(2f); }
                    // Is it where this place on the hull is? (On either side.)
                    bool Near(DesignPart p, Vector3 want) => Mathf.Min((p.foot - want).magnitude, (p.foot - new Vector3(-want.x, want.y, want.z)).magnitude) < 0.3f;
                    Vector3 OnIt(float t, float round) => m.body.shape.On(t, round) - Vector3.up * m.body.shape.ride;
                    var engine = DesignParts.AllOf(kind).First(p => p.start && p.slot == (kind == 0 ? PartSlot.Engine : PartSlot.Moves));
                    var one0 = (RectTransform)m.mirrorButton.transform;
                    var done = (RectTransform)m.doneButton.transform;
                    Say(m.mirror && one0.offsetMax.x < done.offsetMin.x && done.offsetMin.x - one0.offsetMax.x < 20f && one0.offsetMin.y == done.offsetMin.y && m.mirrorButton.GetComponentInChildren<UnityEngine.UI.Text>().text == "Mirror on", $"kind {kind}: the mirror is next to Done, and on");
                    // From the shelf onto its side, on both.
                    foreach (float yaw in new[] { 270f, 90f })
                    {
                        Look(yaw);
                        if (Vector3.Dot(m.body.transform.right, g.cam.transform.position - m.body.transform.position) > 0f) break;
                    }
                    float right = m.yaw;
                    m.Pick(engine);
                    Mouse(new Vector2(3f, 3f), true, false, true);
                    Mouse(On(0.5f, 85f), false, false, true);
                    var it = m.Grabbed;
                    Mouse(On(0.35f, 85f), false, false, true);
                    Mouse(On(0.35f, 85f), false, false, false);
                    Say(it != null && m.Design.parts.Contains(it) && it.free && it.Both && Near(it, OnIt(0.35f, 85f)) && it.n.x > 0.5f, $"kind {kind}: {engine.name} from the shelf to the side, there twice: {it?.foot}, wanted {OnIt(0.35f, 85f)}");
                    // Without the mirror only the one that is grabbed moves.
                    m.mirrorButton.onClick.Invoke();
                    Mouse(new Vector2(3f, 3f), true, false, false);
                    Say(!m.mirror && m.Tip == DesignMaker.NoMirrorHelp, m.Tip);
                    var model = m.body.models.Where(x => x.part == it).Select(x => x.model).Last();
                    Vector2 grab = default;
                    bool found = false;
                    // (Somewhere on it.)
                    for (int i = 0; i < 2500 && !found; i++)
                    {
                        var c = On(0.35f, 85f);
                        grab = c + new Vector2(i % 50 - 25, i / 50 - 25) * (g.cam.pixelHeight / 400f);
                        Mouse(grab, false, false, false);
                        found = m.Hover == it;
                    }
                    Mouse(grab, false, true, true);
                    var to = grab + On(0.7f, 85f) - On(0.35f, 85f);
                    Mouse(to, false, false, true);
                    Mouse(to, false, false, false);
                    var two = m.Design.parts.Where(p => p.id == engine.id).ToList();
                    Say(found && two.Count == 2 && two.All(p => !p.twin) && two.Count(p => p.Left) == 1 && Mathf.Abs(two[0].foot.z - two[1].foot.z) > 0.15f * m.body.shape.len, $"kind {kind}: without it, two of their own: {found}, {string.Join(", ", two.Select(p => $"{p.foot} {(p.Left ? "left" : "right")}"))}");
                    // Its back.
                    if (m.body.shape.HasFace(1))
                    {
                        Look(0f);
                        if (Vector3.Dot(m.body.transform.forward, g.cam.transform.position - m.body.transform.position) > 0f) Look(180f);
                        m.Pick(DesignParts.AllOf(kind).First(p => p.start && p.slot == PartSlot.Window));
                        Mouse(new Vector2(3f, 3f), true, false, true);
                        Mouse(Behind(0.5f, -90f), false, false, true);
                        it = m.Grabbed;
                        Mouse(Behind(0.5f, -90f), false, false, false);
                        var there = Vector3.Lerp(m.body.shape.Middle(0f), m.body.shape.On(0f, -90f), 0.5f) - Vector3.up * m.body.shape.ride;
                        Say(it != null && it.n.z < -0.9f && !it.twin && it.Left && Near(it, there), $"kind {kind}: a window on its back: {it?.foot}, wanted {there}, looking {it?.n}");
                        // Dragged from the shelf over it and away again: as if nothing had been.
                        string was = JsonUtility.ToJson(m.Design);
                        m.Pick(engine);
                        Mouse(new Vector2(3f, 3f), true, false, true);
                        Mouse(Behind(0f, 0f), false, false, true);
                        bool on = m.Grabbed != null && m.Grabbed.n.z < -0.9f;
                        var away = new Vector2(g.cam.pixelWidth * 0.5f, 4f);
                        Mouse(away, false, false, true);
                        Mouse(away, false, false, false);
                        Say(on && JsonUtility.ToJson(m.Design) == was, $"kind {kind}: an engine over its back, and away again");
                    }
                    else Say(false, $"kind {kind}: no hull has a flat back");
                    m.SetMirror(true);
                    for (int i = 0; i < 40; i++) m.Undo();
                    m.Finish();
                    g.hud.bar.CloseCards();
                }
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log("[Spork] free parts check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Pictures of vehicles with parts wherever they please, from before and from behind; and of the maker with the mirror.
        [MenuItem("Spork/Render Free Parts")]
        public static void RenderFree()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 1f);
                g.hud.canvas.enabled = false;
                g.folk.gameObject.SetActive(false);
                RenderSettings.fogStartDistance = 600f;
                var stand = g.Home + Vector3.up * 60f;
                var colours = new[] { g.Colour, new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) };
                // Each part: id, face, along, turn (~: only there).
                (int body, string parts)[][] shown =
                {
                    new[] { (0, "bigwheels,0,.15,120 wheels,0,.85,120 rocket,1,.4,90 thrower,0,.5,0 planks,0,.5,90 win-round,1,0,0"), (1, "tracks,0,.5,120 kettle,0,.2,70 kettle,0,.6,-70~ rattler,0,.8,90 iron,1,0,0 x-fin,0,.3,0"), (2, "legs,0,.2,95 legs,0,.8,95 fan,1,0,0 ram,1,0,0 win-star,0,.6,60 scales,0,.3,40"),
                        (3, "ballwheels,0,.2,110 ballwheels,0,.8,110 starwheels,0,.5,90 twinjet,0,.4,85 slinger,2,0,0"), (4, "hover,0,.1,150 hover,0,.9,150 turbine,0,.5,50 rocket,1,0,0 pipes,0,.3,0 quills,0,.7,60"), (5, "bigwheels,0,.5,90 wheels,0,.95,180 sail,0,.4,0 sail,0,.7,0 net,0,.2,0") },
                    new[] { (0, "oars,0,.3,70 oars,0,.7,70 boat-jets,1,.5,90 cabin,0,.4,0 boat-thrower,0,.85,0"), (1, "sails,0,.3,0 sails,0,.7,0 paddles,0,.5,85 boat-planks,0,.5,95 boat-rattler,0,.9,0"), (2, "boat-fan,1,0,0 boat-rocket,0,.3,60 ferry,0,.5,0 boat-horn,2,0,0"),
                        (3, "screws,1,.6,120 boat-rocket,0,.2,0 tent,0,.6,0 boat-iron,1,0,0"), (4, "sternwheel,0,.6,90 roundhouse,0,.3,0 boat-ram,1,0,0"), (5, "paddles,0,.15,85 paddles,0,.8,85 boat-fan,0,.5,0 nest,0,.75,0 boat-slinger,0,.2,0") },
                    new[] { (0, "broadwings,0,.3,85 broadwings,0,.75,85 air-jets,0,.5,130 puller,2,0,0 fishtail,1,0,0 air-rattler,0,.8,180"), (4, "feathers,0,.5,60 pushers,0,.3,100 peacock,0,.1,0 air-horn,0,.7,0"), (1, "ringfans,0,.5,90 air-rocket,1,0,0 kitetail,0,.15,60 air-thrower,0,.6,180"),
                        (5, "deltawings,0,.4,90 turbines,0,.7,45 twinfins,0,.1,0 twinfins,0,.5,0 air-net,2,0,0"), (2, "twowings,0,.5,90 air-glow,1,.5,90 puller,2,0,0 ringtail,1,0,0 air-pipes,0,.4,0"), (6, "threewings,0,.6,90 ringwing,0,.2,0 puller,0,.5,0 air-rattler,0,.3,90") },
                    new[] { (0, "ship-rockets,1,.5,90"), (1, "ship-kettles,0,.2,90 ship-glow,0,.5,90 ship-pipes,0,.8,90 ship-fans,0,.4,40 ship-lookout,0,.7,0"), (3, "ship-ringjet,1,0,0 ship-moons,0,.5,70 ship-light,0,.8,40 ship-light,0,.8,-40~"),
                        (4, "ship-thrusters,0,.3,130 ship-turbines,0,.7,130 ship-leaves,1,0,0 ship-leaves,0,.4,30 ship-dome,0,.6,0"), (5, "ship-swivels,0,.15,90 ship-swivels,0,.85,90 ship-panels,0,.5,90 ship-tree,0,.3,0 ship-tree,0,.7,0"), (6, "ship-wheels,1,.5,90 ship-ring,0,.5,0 ship-fins,0,.8,60 ship-needle,2,0,0") }
                };
                var plain = System.Globalization.CultureInfo.InvariantCulture;
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        var made = new List<VehicleBody>();
                        for (int i = 0; i < 6; i++)
                        {
                            var (body, parts) = shown[kind][i];
                            var d = new Design { kind = kind, main = colours[i % 4], body = body };
                            foreach (var p in parts.Split(' ')) { var s = p.TrimEnd('~').Split(','); d.Fit(Loose(s[0], int.Parse(s[1]), float.Parse(s[2], plain), float.Parse(s[3], plain), !p.EndsWith("~"))); }
                            var v = new GameObject("vehicle").AddComponent<VehicleBody>();
                            v.Build(d);
                            if (kind < 3) for (int k = 0; k < 30; k++) { v.Roll(0.6f); v.Step(0.1f, 0f, k * 0.1f, 0f); }
                            v.transform.rotation = Quaternion.Euler(0f, side == 1 ? 38f : 142f, 0f);
                            made.Add(v);
                        }
                        float big = made.Max(v => Mathf.Max(v.Size.x, v.Size.z, v.Size.y * 0.7f));
                        for (int i = 0; i < 6; i++) made[i].transform.position = stand + new Vector3((i % 3 - 1) * big * 1.95f, (i < 3 ? 0.95f : -0.95f) * big, 0f);
                        g.cam.fieldOfView = 24f;
                        g.cam.nearClipPlane = 0.3f;
                        g.cam.farClipPlane = 900f;
                        g.cam.transform.position = stand + new Vector3(0f, big * 3.4f, -big * 10.5f);
                        g.cam.transform.LookAt(stand + Vector3.up * big * 0.3f);
                        if (kind == 3) foreach (var v in made) v.Burn(0.35f, 3f, 0f, g.cam);
                        Object.FindAnyObjectByType<SkyLight>().Whole();
                        for (int k = 0; k < 4; k++) Render(g.cam, Path.Combine(outDir, $"free-{kind}-{side}.png"));
                        foreach (var v in made) Object.DestroyImmediate(v.gameObject);
                    }
                    g.data.modern.ships.Clear();
                    g.data.modern.ships.Add(Design.ShipStarter(g.Colour));
                    g.OpenMaker(0, kind);
                    var m = g.maker;
                    foreach (var s in shown[kind][1].parts.Split(' ').Take(2)) { var p = s.TrimEnd('~').Split(','); m.Design.Fit(Loose(p[0], 1, 0.4f, 90f, true)); }
                    m.PaintIt(m.Design.main, false);
                    m.SetMirror(kind % 2 == 0);
                    m.OpenFolder(2);
                    (m.yaw, m.pitch) = (kind == 3 ? 150f : 330f, 14f);
                    g.Step(1f);
                    UiKit.CaptureWith(m.canvas, g.cam);
                    for (int i = 0; i < 4; i++) Render(g.cam, Path.Combine(outDir, $"free-maker-{kind}.png"));
                    m.Finish();
                    g.hud.bar.CloseCards();
                    g.hud.canvas.enabled = false;
                }
                Debug.Log("[Spork] pictures of free parts done");
            }
            finally { Tidy(); }
        }
    }
}

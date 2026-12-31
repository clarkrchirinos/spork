using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.ModernWarStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Spork.EditorTools
{
    /// Vehicles made of blocks (Blocks.cs, DesignHandles.cs): their checks, and pictures of the builder.
    public static partial class SporkBuilder
    {
        /// How designs looked and counted before there were blocks (written by NoteOldDesigns then).
        const string OldDesigns = "Assets/Spork/Editor/OldDesigns.txt";

        static List<string> OldLines()
        {
            var plain = System.Globalization.CultureInfo.InvariantCulture;
            var all = new List<Design>();
            for (int kind = 0; kind < DesignParts.Kinds; kind++)
            {
                all.AddRange(Design.StartersOf(kind, new Color(0.2f, 0.6f, 0.7f)));
                for (int i = 0; i < 24; i++)
                {
                    var d = Design.SurpriseOf(kind, new System.Random(100 + i), _ => true, new Color(0.8f, 0.4f, 0.3f));
                    // (Every third one has loose parts.)
                    if (i % 3 == 2) foreach (var p in d.parts.ToList()) { var pieces = VehicleBody.Unfold(d, p); d.parts.Remove(p); d.parts.AddRange(pieces); }
                    all.Add(d);
                }
            }
            var v = new GameObject("old").AddComponent<VehicleBody>();
            var lines = new List<string>();
            foreach (var d in all)
            {
                v.Build(d, true);
                v.Roll(1.3f);
                v.Step(0.1f, 20f, 1f, 0f);
                int corners = 0;
                double sum = 0;
                foreach (var f in v.GetComponentsInChildren<MeshFilter>())
                {
                    var to = v.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                    var at = f.sharedMesh.vertices;
                    corners += at.Length;
                    foreach (var q in at) { var p = to.MultiplyPoint3x4(q); sum += p.x * 1.7 + p.y * 3.1 + p.z * 0.9 + p.x * p.y * 0.6 + p.y * p.z * 1.3; }
                }
                var n = d.Numbers();
                lines.Add(string.Format(plain, "{0} {1} {2} {3:0.0} | {4:0.000} {5:0.00} {6:0.00} {7:0.000} {8:0.00} {9} {10} | {11:0.00} {12:0.00} {13:0.00} | {14}", d.kind, d.body, corners, sum, n.speed, n.strength, n.reach, n.climb, n.work, n.carries, n.price, v.Size.x, v.Size.y, v.Size.z, d.Missing()));
            }
            Object.DestroyImmediate(v.gameObject);
            return lines;
        }

        /// One that sits on something, put there as the builder does it: a ray from there toward the middle, and where it meets the vehicle.
        static DesignPart SetOn(VehicleBody v, Design d, string id, DesignPart host, Vector3 from, bool twin, float size = 1f)
        {
            v.Build(d, true);
            var mid = VehicleBody.Frame(host).MultiplyPoint3x4(VehicleBody.BlockRoom(host.id).center);
            var p = new DesignPart { id = id, twin = twin, size = size, key = d.NextKey };
            // (Some are hollow in the middle: a little aside, then.)
            Vector3 at = default, n = default;
            DesignPart what = null;
            for (int i = 0; i < 40 && what == null; i++) v.Touch(new Ray(mid + from * 9f, (mid + Quaternion.Euler(i * 53f, i * 137f, 0f) * Vector3.forward * i * 0.06f - mid - from * 9f).normalized), null, out at, out n, out what);
            if (what == null) return null;
            p.on = what.key;
            VehicleBody.Seat(d, p, at, n);
            d.parts.Add(p);
            if (VehicleBody.Lies(p)) { v.Build(d, true); v.Drape(p); }
            v.Build(d, true);
            return p;
        }

        /// Everything there is on a design, as numbers: where each corner is. (Two are the same if these are.)
        static Vector3[] CornersOf(VehicleBody v, DesignPart p) => v.models.Where(m => m.part == p).SelectMany(m => { var to = v.transform.worldToLocalMatrix * m.model.localToWorldMatrix; return m.model.GetComponent<MeshFilter>().sharedMesh.vertices.Select(q => to.MultiplyPoint3x4(q)); }).ToArray();

        /// Check: older designs are as they were; every block and every part sits on every block, on both sides; what sits on something goes
        /// with it when it is moved, turned and stretched; numbers; saved and read again; and how quickly all of it is made.
        [MenuItem("Spork/Check Blocks")]
        public static void CheckBlocks()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] blocks: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                // As before.
                string[] was = File.ReadAllLines(OldDesigns), now = OldLines().ToArray();
                int other = 0;
                for (int i = 0; i < was.Length; i++) if (i >= now.Length || was[i] != now[i]) { if (other++ < 6) Debug.Log($"[Spork] was {was[i]}\n[Spork] now {(i < now.Length ? now[i] : "nothing")}"); }
                Say(other == 0 && was.Length == now.Length && was.Length > 100, $"{was.Length} older designs look and count as they did ({other} don't)");

                var v = new GameObject("try").AddComponent<VehicleBody>();
                // Out of an older one: the same parts, numbers and size.
                int odd = 0, moved = 0;
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                    for (int i = 0; i < 24; i++)
                    {
                        var d = Design.SurpriseOf(kind, new System.Random(300 + i), _ => true, Color.cyan);
                        if (i % 2 == 0) foreach (var p in d.parts.ToList()) { var pieces = VehicleBody.Unfold(d, p); d.parts.Remove(p); d.parts.AddRange(pieces); }
                        v.Build(d, true);
                        var size = v.Size;
                        var made = VehicleBody.Blocky(d);
                        v.Build(made, true);
                        DesignNumbers a = d.Numbers(), b = made.Numbers();
                        if (Enumerable.Range(0, 6).Any(k => Mathf.Abs(a.Bar(k) - b.Bar(k)) > 0.003f) || a.carries != b.carries || a.price != b.price || d.Missing() != made.Missing()) { odd++; Debug.Log($"[Spork] {kind} {i} {d.Body.id}: {string.Join(" ", Enumerable.Range(0, 6).Select(k => $"{a.Bar(k):0.00}/{b.Bar(k):0.00}"))}, {d.Missing()} / {made.Missing()}"); }
                        // (Sets of an older one may move a little as they fall apart; pieces don't.)
                        if (i % 2 == 0 && (size - v.Size).magnitude > 0.12f * size.magnitude) { moved++; Debug.Log($"[Spork] {kind} {i} {d.Body.id} ({string.Join(" ", d.parts.Select(p => p.id).Distinct())}): size {size} -> {v.Size}"); }
                    }
                Say(odd == 0, $"made of blocks they count the same ({odd} don't)");
                Say(moved == 0, $"and are as big ({moved} aren't)");

                Rest(v, Say);
                Object.DestroyImmediate(v.gameObject);
            }
            catch (System.Exception) { fails++; throw; }
            finally { Debug.Log("[Spork] blocks check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Check: every block and every part of all four builders sits on every block and hull, from above, the side, the front and behind, on both sides.
        [MenuItem("Spork/Check Block Pairs")]
        public static void CheckBlockPairs() { for (int kind = 0; kind < DesignParts.Kinds; kind++) BlockPairs(kind); }
        /// (The same in four parts, to be run side by side.)
        public static void CheckBlockPairs0() => BlockPairs(0);
        public static void CheckBlockPairs1() => BlockPairs(1);
        public static void CheckBlockPairs2() => BlockPairs(2);
        public static void CheckBlockPairs3() => BlockPairs(3);
        static void BlockPairs(int kind)
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] pairs: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var v = new GameObject("try").AddComponent<VehicleBody>();
                int tried = 0, off = 0, one = 0;
                var ways = new[] { Vector3.up, new Vector3(1f, 0.15f, 0.1f), new Vector3(0.2f, 0.1f, 1f), new Vector3(0.1f, 0.2f, -1f), new Vector3(0.8f, 0.8f, 0.3f), new Vector3(0.9f, -0.5f, 0f) };
                // (Each kind goes on with the ways where the one before it ended.)
                int turn = Enumerable.Range(0, kind).Sum(k => (DesignParts.Blocks.Length + DesignParts.BodiesOf(k).Length) * DesignParts.Blocks.Concat(DesignParts.AllOf(k)).Count());
                {
                    foreach (var below in DesignParts.Blocks.Concat(DesignParts.BodiesOf(kind)))
                        foreach (var def in DesignParts.Blocks.Concat(DesignParts.AllOf(kind)))
                        {
                            // (Each pair once, another way each time.)
                            var way = ways[turn++ % ways.Length].normalized;

                            var d = new Design { kind = kind, main = Color.cyan };
                            var host = new DesignPart { id = below.id, free = true, placed = true, twin = true, key = 1 };
                            d.parts.Add(host);
                            var p = SetOn(v, d, def.id, host, way, true);
                            if (p == null) { off++; Debug.Log($"[Spork] {def.id} finds nothing on {below.id} from {way}"); continue; }
                            tried++;
                            Bounds both = RoomOf(v, p), ground = RoomOf(v, host);
                            ground.Expand(0.12f);
                            if (float.IsNaN(both.size.sqrMagnitude) || both.size.sqrMagnitude < 0.003f || both.size.magnitude > 17f || !ground.Intersects(both) || kind != 1 && Mathf.Min(both.min.y, ground.min.y) < -0.25f) { off++; if (off < 30) Debug.Log($"[Spork] {def.id} on {below.id} (kind {kind}) from {way}: {both}, {ground}"); }
                            p.twin = p.left = false;
                            v.Build(d, true);
                            var right = RoomOf(v, p);
                            p.left = true;
                            v.Build(d, true);
                            var left = RoomOf(v, p);
                            bool same = p.Central || Mathf.Abs(right.min.x + left.max.x) < 0.02f && Mathf.Abs(right.max.x + left.min.x) < 0.02f && Mathf.Abs(both.max.x - Mathf.Max(right.max.x, left.max.x)) < 0.02f;
                            if (!same) { one++; if (one < 20) Debug.Log($"[Spork] {def.id} on {below.id}: {right}, {left}, {both}"); }
                        }
                }
                Say(off == 0, $"kind {kind}: {tried} times something on a block: each holds on to it, {off} don't");
                Say(one == 0, $"left is right in a mirror, and both is both: {one} aren't");
                Object.DestroyImmediate(v.gameObject);
            }
            catch (System.Exception) { fails++; throw; }
            finally { Debug.Log("[Spork] block pairs check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        /// Check: whatever is stretched along any of its three ways, or made longer and shorter again, never goes further into what it sits on, and
        /// still touches it.
        [MenuItem("Spork/Check Stretching")]
        public static void CheckStretching() { for (int kind = 0; kind < DesignParts.Kinds; kind++) Stretching(kind); }
        public static void CheckStretching0() => Stretching(0);
        public static void CheckStretching1() => Stretching(1);
        public static void CheckStretching2() => Stretching(2);
        public static void CheckStretching3() => Stretching(3);
        static void Stretching(int kind)
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] stretching: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var v = new GameObject("try").AddComponent<VehicleBody>();
                var ways = new[] { Vector3.up, new Vector3(1f, 0.15f, 0.1f), new Vector3(0.2f, 0.1f, 1f), new Vector3(0.1f, 0.2f, -1f), new Vector3(0.8f, 0.8f, 0.3f), new Vector3(0.9f, -0.5f, 0f) };
                // How deep it is in the other one, felt with rays (and not reckoned as the maker does it).
                float? Deep(Design d, DesignPart p, DesignPart host, bool closely = false)
                {
                    int dots = closely ? 33 : 13;
                    VehicleBody.Bare = true;
                    try { v.Build(d, true); } finally { VehicleBody.Bare = false; }
                    var room = RoomOf(v, p);
                    // (What is kept is always the right one of two; this may be the left one.)
                    Vector3 n = new Vector3(p.Central ? 0f : p.Left ? -p.n.x : p.n.x, p.n.y, p.n.z).normalized, a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(n, a);
                    var mid = room.center - Vector3.up * v.shape.ride;
                    float ra = 0f, rb = 0f;
                    for (int i = 0; i < 3; i++) { ra += Mathf.Abs(a[i]) * room.extents[i]; rb += Mathf.Abs(b[i]) * room.extents[i]; }
                    float? most = null;
                    float half = (dots - 1) * 0.5f;
                    for (int y = 0; y < dots; y++)
                        for (int x = 0; x < dots; x++)
                        {
                            var q = mid + a * ra * (x / half - 1f) * 0.98f + b * rb * (y / half - 1f) * 0.98f;
                            if (!v.Touch(new Ray(q - n * 12f, n), null, out var under, out _, out _, o => o == p) || !v.Touch(new Ray(q + n * 12f, -n), null, out var over, out _, out _, o => o == host)) continue;
                            most = Mathf.Max(most ?? float.MinValue, Vector3.Dot(over - under, n));
                        }
                    if (!closely) return most;
                    // (And at each of its corners: points are thinner than any ray.)
                    foreach (var (part, model) in v.models)
                    {
                        if (part != p) continue;
                        foreach (var c in model.GetComponent<MeshFilter>().sharedMesh.vertices.Distinct())
                        {
                            var q = v.transform.InverseTransformPoint(model.TransformPoint(c)) - Vector3.up * v.shape.ride;
                            if (v.Touch(new Ray(q + n * 12f, -n), null, out var over, out _, out _, o => o == host)) most = Mathf.Max(most ?? float.MinValue, Vector3.Dot(over - q, n));
                        }
                    }
                    return most;
                }
                int turn = kind * 5, tried = 0, into = 0, loose = 0, before = 0;
                    foreach (var below in DesignParts.Blocks.Concat(DesignParts.BodiesOf(kind)))
                    {
                        var parts = DesignParts.AllOf(kind).Where(x => x.slot != PartSlot.Body && x.slot != PartSlot.Armour && x.slot != PartSlot.Window).ToList();
                        foreach (var def in DesignParts.Blocks.Concat(Enumerable.Range(0, 5).Select(_ => parts[turn++ * 7 % parts.Count])))
                        {
                            var d = new Design { kind = kind, main = Color.cyan };
                            var host = new DesignPart { id = below.id, free = true, placed = true, twin = true, key = 1 };
                            d.parts.Add(host);
                            var p = SetOn(v, d, def.id, host, ways[turn++ % ways.Length].normalized, false, 0.6f);
                            if (p == null) continue;
                            int i = turn % 3;
                            var was = Deep(d, p, host);
                            if (was == null || p.Central && new Vector2(p.n.y, p.n.z).magnitude < 0.4f) continue;
                            string all = JsonUtility.ToJson(p);
                            var far = p.stretch;
                            far[i] = 2.2f;
                            var grasp = VehicleBody.Grasp.Of(v, d, p);
                            if (turn % 4 == 0)
                            {
                                VehicleBody.Resize(d, p, far, p.size);
                                if (Deep(d, p, host) - was > 0.09f) before++;
                                JsonUtility.FromJsonOverwrite(all, p);
                            }
                            // (Longer, much longer, shorter; and all of it bigger, and smaller again.)
                            foreach (var (to, size) in new[] { (1.5f, 0.6f), (2.2f, 0.6f), (0.6f, 0.6f), (1f, 1f), (1f, 0.45f) })
                            {
                                tried++;
                                far[i] = to;
                                grasp.Resize(d, p, far, size);
                                var now = Deep(d, p, host);
                                // (Thin things slip through between the rays: when something seems wrong, it is felt much more closely, before and after.)
                                if (now == null || Mathf.Abs(now.Value - was.Value) > 0.09f)
                                {
                                    string stands = JsonUtility.ToJson(p);
                                    now = Deep(d, p, host, true);
                                    JsonUtility.FromJsonOverwrite(all, p);
                                    was = Deep(d, p, host, true);
                                    JsonUtility.FromJsonOverwrite(stands, p);
                                }
                                // (Less deep than before, but still in it: it touches.)
                                if (now == null || now < 0f && now - was < -0.09f) { loose++; if (loose < 20) Debug.Log($"[Spork] {def.id} on {below.id} (kind {kind}) from {p.n}, way {i} to {to}, size {size}: loose, {was:0.00} -> {now:0.00}"); }
                                else if (now - was > 0.09f && now > 0.03f) { into++; if (into < 20) Debug.Log($"[Spork] {def.id} on {below.id} (kind {kind}) from {p.n}, way {i} to {to}, size {size}: into it, {was:0.00} -> {now:0.00}"); }
                            }
                        }
                    }
                Say(tried > 500, $"kind {kind}: {tried} times something is stretched on something else");
                Say(before > 5, $"(without looking where it goes, {before} of every fourth would go into it)");
                Say(into == 0, $"nothing goes further into it: {into} do");
                Say(loose == 0, $"and all still touch it: {loose} don't");
                Object.DestroyImmediate(v.gameObject);
            }
            catch (System.Exception) { fails++; throw; }
            finally { Debug.Log("[Spork] stretching check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }

        static void Rest(VehicleBody v, System.Action<bool, string> Say)
        {
                // What sits on it goes with it.
                {
                    var d = new Design { main = Color.cyan };
                    var root = new DesignPart { id = "block-long", free = true, placed = true, twin = true, key = 1 };
                    d.parts.Add(root);
                    var arm = SetOn(v, d, "block-box", root, new Vector3(1f, 0f, 0.2f).normalized, true);
                    var knob = SetOn(v, d, "x-spike", arm, new Vector3(0f, 1f, 0.05f).normalized, true);
                    var star = SetOn(v, d, "x-star", arm, Vector3.right, true);
                    Say(arm.on == 1 && knob.on == arm.key && star.on == arm.key && VehicleBody.On(d, root).Count == 3 && VehicleBody.On(d, arm).Count == 2, "each knows what it sits on");
                    Vector3 Rel(DesignPart p) => VehicleBody.Frame(arm).inverse.MultiplyPoint3x4(p.foot);
                    var (r0, r1) = (Rel(knob), Rel(star));
                    var stood = Quaternion.Inverse(Quaternion.Euler(arm.lean)) * Quaternion.Euler(knob.lean);
                    VehicleBody.Turn(d, arm, Quaternion.Euler(20f, 45f, 30f));
                    Say((Rel(knob) - r0).magnitude < 0.01f && (Rel(star) - r1).magnitude < 0.01f && Quaternion.Angle(stood, Quaternion.Inverse(Quaternion.Euler(arm.lean)) * Quaternion.Euler(knob.lean)) < 0.5f, $"a box is turned, and what is on it turns along ({(Rel(knob) - r0).magnitude:0.000}, {Quaternion.Angle(stood, Quaternion.Inverse(Quaternion.Euler(arm.lean)) * Quaternion.Euler(knob.lean)):0.0} degrees)");
                    float high = VehicleBody.Frame(arm).MultiplyVector(Vector3.up).magnitude;
                    VehicleBody.Resize(d, arm, new Vector3(1f, 2f, 1f), 1f);
                    Say(Mathf.Abs(VehicleBody.Frame(arm).MultiplyVector(Vector3.up).magnitude / high - 2f) < 0.01f && (Rel(knob) - r0).magnitude < 0.01f && knob.stretch == Vector3.one, "it is stretched, and they stay on its sides, as big as they were");
                    VehicleBody.Resize(d, arm, new Vector3(9f, 0.01f, 1f), 1f);
                    Say(arm.stretch.x == Design.Most && arm.stretch.y == Design.Least, "but only so far");
                    VehicleBody.Resize(d, arm, Vector3.one, 1f);
                    var at = arm.at;
                    VehicleBody.Change(d, arm, () => VehicleBody.Seat(d, arm, new Vector3(-0.5f, 0.1f, -0.6f), Vector3.left));
                    Say(arm.Both && (Rel(knob) - r0).magnitude < 0.01f && (arm.at - at).magnitude > 0.3f, "it is moved to somewhere else, and they come along");
                    arm.twin = knob.twin = star.twin = false;
                    arm.left = knob.left = star.left = false;
                    VehicleBody.Change(d, arm, () => VehicleBody.Seat(d, arm, new Vector3(-0.5f, 0.1f, 0.3f), Vector3.left));
                    Say(arm.Left && knob.left && star.left && (Rel(star) - r1).magnitude < 0.01f, "over to the other side as well");
                    var again = JsonUtility.FromJson<Design>(JsonUtility.ToJson(d));
                    v.Build(d, true);
                    var before = CornersOf(v, d.parts[2]);
                    v.Build(again, true);
                    var after = CornersOf(v, again.parts[2]);
                    Say(JsonUtility.ToJson(again) == JsonUtility.ToJson(d) && before.Length == after.Length && before.Zip(after, (a, b) => (a - b).magnitude).Max() < 0.001f, "saved and read again it is the same");
                }

                // Numbers.
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    var all = DesignParts.BodiesOf(kind);
                    Design Of(params (string id, float size)[] blocks) { var d = new Design { kind = kind }; int k = 0; foreach (var (id, size) in blocks) d.parts.Add(new DesignPart { id = id, size = size, free = true, placed = true, key = ++k }); return d; }
                    DesignNumbers small = Of(("block-ball", 0.5f)).Numbers(), big = Of(Enumerable.Repeat(("block-box", 1.8f), 5).ToArray()).Numbers(), tiny = Of(Enumerable.Repeat(("block-ball", 0.35f), 16).ToArray()).Numbers();
                    Say(big.strength > small.strength && small.speed > big.speed && tiny.strength < big.strength && big.strength <= all.Max(b => b.strength) + 0.01f && small.speed <= all.Max(b => b.speed) + 0.01f, $"kind {kind}: more of it is stronger and slower: {small.strength:0} at {small.speed:0.0}, {big.strength:0} at {big.speed:0.0}; sixteen tiny ones {tiny.strength:0}");
                }
                Say(new Design { parts = { new DesignPart { id = "wheels", placed = true, free = true } } }.Missing() == "a block to begin with", "without any block it can't be built");

                // Quick to make.
                {
                    var d = new Design { main = Color.cyan };
                    var root = new DesignPart { id = "block-long", free = true, placed = true, twin = true, key = 1, size = 1.4f };
                    d.parts.Add(root);
                    var dice = new System.Random(5);
                    var parts = DesignParts.All.Where(p => p.slot != PartSlot.Body && p.slot != PartSlot.Weapon).ToList();
                    while (d.parts.Count < Design.MostBlocks + Design.MostParts)
                    {
                        var way = new Vector3((float)dice.NextDouble() - 0.3f, (float)dice.NextDouble() - 0.2f, (float)dice.NextDouble() * 2f - 1f).normalized;
                        SetOn(v, d, d.Blocks < Design.MostBlocks ? DesignParts.Blocks[d.Blocks % 10].id : parts[d.parts.Count % parts.Count].id, d.parts[dice.Next(d.Blocks)], way, true, 0.8f);
                    }
                    v.Build(d, true);
                    var last = d.parts[d.parts.Count - 1];
                    var first = new List<double>();
                    var again = new List<double>();
                    for (int i = 0; i < 9; i++)
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        d.main = Color.Lerp(Color.cyan, Color.red, i / 9f);
                        v.Build(d, true);
                        first.Add(watch.Elapsed.TotalMilliseconds);
                        last.at += Vector3.up * 0.01f;
                        watch.Restart();
                        v.Build(d, true);
                        again.Add(watch.Elapsed.TotalMilliseconds);
                    }
                    first.Sort(); again.Sort();
                    var ray = new Ray(new Vector3(6f, 4f, 7f), new Vector3(-6f, -4f, -7f).normalized);
                    var look = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 50; i++) v.Touch(ray, null, out _, out _, out _);
                    double feel = look.Elapsed.TotalMilliseconds / 50;
                    int corners = v.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.vertexCount);
                    Say(d.Blocks == 16 && d.parts.Count == 56 && first[4] < 60 && again[4] < 14 && feel < 6, $"16 blocks and 40 parts ({corners} corners) are made in {first[4]:0} ms (at most 60), with one moved in {again[4]:0.0} ms (at most 14), and felt with the mouse in {feel:0.0} ms (at most 6)");
                }
        }

        /// The builder with a new page of this kind, looked at from the right.
        static DesignMaker Builder(ModernWarGame g, int kind)
        {
            g.data.modern.ships.Clear();
            g.data.modern.ships.Add(Design.ShipStarter(g.Colour));
            if (kind < 3) g.OpenMaker(g.data.modern.Book(kind).Count, kind); else g.OpenMaker(0, 3);
            g.Step(0.05f);
            return g.maker;
        }

        /// Does with the mouse what a player does.
        class Hand
        {
            public ModernWarGame g;
            public DesignMaker m;
            public void Mouse(Vector2 at, bool ui, bool press, bool down, float wheel = 0f) { m.Mouse(at, ui, press, down, wheel, Vector2.zero, 0.2f); g.Step(0.02f); }
            public void Look(float yaw, float pitch = 12f) { (m.yaw, m.pitch) = (yaw, pitch); g.Step(3f); }
            /// Where a place on a part is on the screen, if nothing is before it: the middle of what is seen of it. (Or of the part's side that this way looks to.)
            public bool Seen(DesignPart p, out Vector2 at, bool left = false, bool right = false)
            {
                var sum = new List<Vector2>();
                float w = g.cam.pixelWidth, h = g.cam.pixelHeight;
                for (int y = 1; y < 60; y++)
                    for (int x = 1; x < 100; x++)
                    {
                        var q = new Vector2(x * w / 100f, y * h / 60f);
                        if (Touches(q, out var spot, out var what) && what == p && (!left || spot.x < -0.02f) && (!right || spot.x > 0.02f)) sum.Add(q);
                    }
                at = default;
                if (sum.Count == 0) return false;
                var mid = new Vector2(sum.Average(q => q.x), sum.Average(q => q.y));
                at = sum.OrderBy(q => (q - mid).sqrMagnitude).First();
                return true;
            }
            public bool Touches(Vector2 at, out Vector3 spot, out DesignPart what)
            {
                var r = g.cam.ScreenPointToRay(at);
                var t = m.body.transform;
                return m.body.Touch(new Ray(t.InverseTransformPoint(r.origin) - Vector3.up * m.body.shape.ride, t.InverseTransformVector(r.direction).normalized), null, out spot, out _, out what);
            }
            /// Drags something from the shelf to there.
            public DesignPart Bring(string id, Vector2 to)
            {
                m.Pick(DesignParts.Of(id));
                Mouse(new Vector2(3f, 3f), true, false, true);
                Mouse(to, false, false, true);
                var it = m.Grabbed;
                Mouse(to, false, false, true);
                Mouse(to, false, false, false);
                g.Step(3f);
                return it;
            }
            public void Drag(Vector2 from, Vector2 to)
            {
                Mouse(from, false, false, false);
                Mouse(from, false, true, true);
                for (int i = 1; i <= 6; i++) Mouse(Vector2.Lerp(from, to, i / 6f), false, false, true);
                Mouse(to, false, false, false);
                g.Step(3f);
            }
            public void Click(Vector2 at) { Mouse(at, false, false, false); Mouse(at, false, true, true); Mouse(at, false, false, false); }
        }

        /// Check: all four builders with nothing but the mouse, from an empty page to Done: blocks and parts dragged onto each other, turned,
        /// stretched, with the mirror and without, off again, undone to the start and done again; and what was built then works.
        [MenuItem("Spork/Check Builder")]
        public static void CheckBuilder()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] builder: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                g.data.modern.parts.Clear();
                var built = new List<Design>();
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    var m = Builder(g, kind);
                    var hand = new Hand { g = g, m = m };
                    string K = new[] { "vehicle", "boat", "aircraft", "ship" }[kind] + ": ";
                    if (kind == 3) foreach (var p in m.Design.parts.ToList()) m.TakeOff(p);
                    string plain = JsonUtility.ToJson(m.Design);
                    Say(m.Design.parts.Count == 0 && m.Shown.Blocks == 1 && m.folder == 0, K + "a page begins with one block, and the blocks are open");
                    Say(m.FoldersStand, K + "all its folders stand on the shelf");
                    hand.Look(125f, 20f);
                    var root = m.Shown.parts[0];
                    int steps = 0, first = CountUndo(m);
                    // Blocks.
                    Say(hand.Seen(root, out var at), K + "the block is seen");
                    var box = hand.Bring("block-box", at);
                    steps++;
                    Say(box != null && m.Design.Built && m.Design.parts.Contains(box) && box.on == m.Design.parts[0].key && m.Picked == box, K + $"a box is dragged onto it ({m.Design.Blocks} blocks), and is picked");
                    // (Smaller, so that there is room to stretch it.)
                    if (hand.Seen(box, out at)) for (int i = 0; i < 8; i++) hand.Mouse(at, false, false, false, -1f);
                    steps++;
                    g.Step(3f);
                    Say(Mathf.Abs(box.size - 0.675f) < 0.02f, K + $"the wheel makes it smaller: {box.size:0.00}");
                    Say(hand.Seen(box, out at), K + "it is seen, too");
                    var knob = hand.Bring("block-dome", at);
                    steps++;
                    Say(knob?.on == box.key, K + "a dome sits on the box");
                    // A ring turns it, and what is on it.
                    Say(hand.Seen(box, out at), K + "there is still some of the box to click on");
                    hand.Click(at);
                    g.Step(0.02f);
                    Say(m.Picked == box && m.handles.On, K + "a click picks the box, and it has handles");
                    var gap = VehicleBody.Frame(box).inverse.MultiplyPoint3x4(knob.foot);
                    var lean = Quaternion.Euler(box.lean);
                    int pulls = 0, turns = 0;
                    for (int h = 0; h < 6; h++)
                    {
                        if (!m.handles.Has(h)) continue;
                        var grip = m.handles.Grip(h, g.cam);
                        if (m.handles.Under(grip, g.cam) != h) continue;
                        Vector2 mid = g.cam.WorldToScreenPoint(m.handles.middle);
                        var way = h < 3 ? new Vector2(-(grip - mid).y, (grip - mid).x) : grip - mid;
                        var (was, size) = (Quaternion.Euler(m.Picked.lean), m.Picked.stretch);
                        int before = CountUndo(m);
                        hand.Drag(grip, grip + way.normalized * g.cam.pixelHeight * (h < 3 ? 0.09f : 0.03f));
                        var p = m.Picked;
                        float turn = Quaternion.Angle(was, Quaternion.Euler(p.lean));
                        if (h < 3 ? turn > 14f && Mathf.Abs(turn / 15f - Mathf.Round(turn / 15f)) < 0.02f : p.stretch[h - 3] > size[h - 3] + 0.05f) { if (h < 3) turns++; else pulls++; }
                        else Debug.Log($"[Spork] {K}handle {h}: turned {turn:0.0}, stretched {size} -> {p.stretch}");
                        if (CountUndo(m) != before + 1) Debug.Log($"[Spork] {K}handle {h}: {CountUndo(m) - before} steps");
                        steps += CountUndo(m) - before;
                    }
                    var now = VehicleBody.Frame(box).inverse.MultiplyPoint3x4(knob.foot);
                    Say(turns >= 2 && pulls >= 2, K + $"{turns} rings turn it in steps of 15 degrees, {pulls} arrows stretch it");
                    Say((gap - now).magnitude < 0.02f, K + $"the dome stays where it was on the box ({(gap - now).magnitude:0.000})");
                    // Beside everything: it lets go; and the empty place still turns the table.
                    var empty = new Vector2(g.cam.pixelWidth * 0.6f, g.cam.pixelHeight * 0.97f);
                    hand.Click(empty);
                    g.Step(0.02f);
                    Say(m.Picked == null && !m.handles.On, K + "a click beside it lets go of it");
                    // What it needs, all dragged onto it.
                    string[] needs = kind switch { 0 => new[] { "bigwheels", "bigwheels", "thrower", "kettle" }, 1 => new[] { "oars", "boat-thrower" }, 2 => new[] { "broadwings", "puller", "air-thrower" }, _ => new[] { "ship-kettles", "ship-lookout" } };
                    int parts = m.Design.parts.Count - m.Design.Blocks;
                    for (int i = 0; i < needs.Length; i++)
                    {
                        hand.Look(needs[i] == "puller" ? 160f : 90f + i * 12f, 16f);
                        root = m.Shown.parts[0];
                        var spot = Vector2.zero;
                        bool there = false;
                        // (Somewhere on the first block: forward, behind, in the middle.)
                        var on = new List<Vector2>();
                        for (int y = 1; y < 60; y++) for (int x = 1; x < 100; x++) { var q = new Vector2(x * g.cam.pixelWidth / 100f, y * g.cam.pixelHeight / 60f); if (hand.Touches(q, out _, out var what) && what == root) { on.Add(q); there = true; } }
                        if (there) spot = on.OrderBy(q => q.x).ElementAt(i == 0 ? on.Count / 5 : i == 1 ? on.Count * 4 / 5 : on.Count / 2);
                        var it = there ? hand.Bring(needs[i], spot) : null;
                        steps++;
                        if (it == null || !m.Design.parts.Contains(it)) Say(false, K + needs[i] + " doesn't go on");
                    }
                    Say(m.Design.Missing() == null && m.Design.parts.Count - m.Design.Blocks == parts + needs.Length, K + $"with {needs.Length} parts it is whole: {m.Design.Missing() ?? "nothing is missing"}");
                    // Without the mirror a pair is two.
                    var pair = m.Design.parts.FirstOrDefault(p => p.Both && !p.Block && p.Def.slot != PartSlot.Weapon) ?? m.Design.parts.First(p => p.Both);
                    foreach (float yaw in new[] { 90f, 60f, 130f, 270f }) { hand.Look(yaw, 10f); if (hand.Seen(pair, out at)) break; }
                    m.SetMirror(false);
                    // (What was put on last is let go of, so that none of its rings is before it.)
                    hand.Click(empty);
                    int count = m.Design.parts.Count;
                    var was0 = pair.foot;
                    // (To the nearest place, not right beside it, where something else is seen.)
                    var other = at;
                    float nearest = float.MaxValue;
                    for (int y = 1; y < 60; y++)
                        for (int x = 1; x < 100; x++)
                        {
                            var q = new Vector2(x * g.cam.pixelWidth / 100f, y * g.cam.pixelHeight / 60f);
                            float away = (q - at).magnitude;
                            if (away > g.cam.pixelHeight * 0.04f && away < nearest && hand.Touches(q, out _, out var what) && what != pair && what.on != pair.key) (nearest, other) = (away, q);
                        }
                    hand.Drag(at, other);
                    steps++;
                    Say(m.Design.parts.Count > count && m.Picked == pair && !pair.twin && (pair.foot - was0).magnitude > 0.02f && m.Design.parts.Any(p => p != pair && p.id == pair.id && !p.twin && p.foot == was0), K + $"without the mirror a pair becomes two ({pair.Def.name}, {count} -> {m.Design.parts.Count})");
                    m.SetMirror(true);

                    // One is dragged away.
                    count = m.Design.parts.Count;
                    var gone = m.Picked;
                    bool seen = false;
                    foreach (float yaw in new[] { m.yaw, 90f, 270f, 45f, 315f }) { hand.Look(yaw, 12f); if (seen = hand.Seen(gone, out at)) break; }
                    // (It is let go of first, so that no ring is before it.)
                    hand.Click(empty);
                    if (seen) { hand.Drag(at, empty); steps++; }
                    Say(!m.Design.parts.Contains(gone) && m.Design.parts.Count < count, K + $"dragged away it is gone ({gone.Def.name}, seen: {seen})");
                    m.Undo();
                    steps--;
                    // The box takes off what is on it.
                    count = m.Design.parts.Count;
                    var again = m.Design.parts.First(p => p.key == box.key);
                    int with = VehicleBody.On(m.Design, again, true).Count;
                    m.TakeOff(again);
                    Say(with >= 2 && m.Design.parts.Count == count - with, K + $"a box taken off takes {with - 1} with it");
                    m.Undo();
                    Say(m.Design.parts.Count == count, K + "and one Undo brings all of it back");
                    // There and back again.
                    string end = JsonUtility.ToJson(m.Design);
                    int back = 0;
                    while (CountUndo(m) > first && back < 99) { m.Undo(); back++; }
                    Say(JsonUtility.ToJson(m.Design) == plain && back == steps, K + $"{back} times Undo, and it is the plain one again ({steps} things were done)");
                    for (int i = 0; i < back; i++) m.Redo();
                    Say(JsonUtility.ToJson(m.Design) == end, K + $"{back} times Redo, and all of it is there");
                    // No more than there is room for.
                    for (int i = 0; i < 20; i++) m.Put(DesignParts.Of("block-plank"));
                    bool full = m.Design.Blocks <= Design.MostBlocks && !m.Put(DesignParts.Of("block-plank"));
                    g.Step(0.02f);
                    Say(full && (m.Tip == DesignMaker.FullBlocks || m.Tip == DesignMaker.TooBig), K + $"{m.Design.Blocks} blocks, then it says: {m.Tip}");
                    while (JsonUtility.ToJson(m.Design) != end && CountUndo(m) > 0) m.Undo();
                    var whole = VehicleBody.RoomOfBlocks(m.Design).size;
                    Say(JsonUtility.ToJson(m.Design) == end && whole.x > 0.5f, K + $"it is {whole.x:0.0} wide, {whole.y:0.0} high and {whole.z:0.0} long");
                    built.Add(m.Design.Clone());
                    m.Finish();
                    g.hud.bar.CloseCards();
                    Say(!m.IsOpen, K + "Done");
                }
                // And then it is used: built in the yard, the harbor and on the airfield, and sent off; and the vehicles fight.
                string trouble = null;
                g = WithYard(7);
                var f = g.fleet;
                g.data.modern.book[0] = built[0];
                Say(f.Build(built[0]), "the vehicle is ordered");
                Follow(g, 90f, () => f.yours.Count == 1 && !f.yours[0].Moving, ref trouble);
                var land = f.ways.On(g.world.Yours);
                Say(f.yours.Count == 1 && trouble == null, $"it stands before the yard. {trouble}");
                var car = f.yours[0];
                var goal = land.Snap(g.city.at + Vector3.forward * 45f, car.n.Grade, car.at);
                float far = Flat(goal, car.at), took;
                f.Send(new List<Vehicle> { car }, goal);
                took = Follow(g, 90f, () => !car.Moving, ref trouble);
                Say(far > 10f && Flat(goal, car.at) < 8f && trouble == null, $"it drives {far:0} m in {took:0} s. {trouble}");
                for (int i = 0; i < 8; i++) f.Add(built[0], land.Snap(g.city.at + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 10f, car.n.Grade), 0f, 0);
                var tower = g.raids.towers[0];
                f.Attack(f.yours, tower);
                took = Follow(g, 250f, () => f.yours.Count == 0 || !tower.Stands, ref trouble);
                Say(!tower.Stands, $"nine of them shoot down a tower in {took:0} s, {f.yours.Count} are left");

                g = WithYard(7);
                var harbour = WithHarbour(g);
                f = g.fleet;
                trouble = null;
                g.data.modern.boats[0] = built[1];
                Say(f.Build(built[1]), "the boat is ordered");
                Wait(g, 150f, () => f.yours.Count == 1 && !f.yours[0].Moving, ref trouble);
                Say(f.yours.Count == 1, $"it lies in the harbor. {trouble}");
                var boat = f.yours[0];
                var start = boat.at;
                var out_ = f.ways.Sea.Snap(boat.at + (boat.at - g.city.at).normalized * 50f, 2, boat.at);
                f.Send(new List<Vehicle> { boat }, out_);
                took = Wait(g, 90f, () => !boat.Moving, ref trouble);
                Say(Flat(start, boat.at) > 15f && trouble == null, $"it sails {Flat(start, boat.at):0} m in {took:0} s. {trouble}");

                g = WithField(2);
                f = g.fleet;
                trouble = null;
                g.data.modern.aircraft[0] = built[2];
                Say(f.Build(built[2]), "the aircraft is ordered");
                Aloft(g, 150f, () => f.yours.Count == 1, ref trouble);
                var plane = f.yours[0];
                start = plane.at;
                f.Send(new List<Vehicle> { plane }, start + Vector3.right * 90f);
                took = Aloft(g, 40f, () => Flat(start, plane.at) > 60f, ref trouble);
                Say(Flat(start, plane.at) > 60f && trouble == null, $"it flies {Flat(start, plane.at):0} m in {took:0} s. {trouble}");
                foreach (var d in built)
                {
                    var v = new GameObject("built").AddComponent<VehicleBody>();
                    v.Build(d);
                    if (d.kind < 3) for (int i = 0; i < 20; i++) { v.Roll(0.5f); v.Step(0.05f, 30f, i * 0.05f, 6f); }
                    var muzzle = v.MuzzleAt;
                    Say(v.Size.magnitude > 0.8f && !float.IsNaN(muzzle.x + muzzle.y) && d.Numbers().strength > 0f && d.Missing() == null, $"the {(d.Ship ? "ship" : d.Air ? "aircraft" : d.Boat ? "boat" : "vehicle")} moves and aims: {v.Size.x:0.0} x {v.Size.y:0.0} x {v.Size.z:0.0}, {d.Numbers().price} shells");
                    Object.DestroyImmediate(v.gameObject);
                }
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log("[Spork] builder check " + (fails == 0 ? "PASSED" : "FAILED x" + fails)); }
        }
        static int CountUndo(DesignMaker m) => m.Steps;

        /// Pictures of all four builders at two sizes: with something picked, a new page, the paint, and what can be built.
        public static void RenderBuilder()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = OpenModernStage(1, false);
                Pass(g, 0.5f);
                var looks = new[] { new Color(1f, 0.94f, 0.82f), new Color(0.1f, 0.1f, 0.12f), new Color(0.15f, 0.62f, 0.62f), new Color(0.8f, 0.2f, 0.16f) };
                for (int kind = 0; kind < DesignParts.Kinds; kind++)
                {
                    var m = Builder(g, kind);
                    var hand = new Hand { g = g, m = m };
                    m.PaintIt(looks[kind], false);
                    foreach (string id in kind switch { 0 => new[] { "bigwheels", "thrower", "kettle", "planks", "win-square", "win-square" }, 1 => new[] { "paddles", "boat-thrower", "cabin", "boat-planks" }, 2 => new[] { "broadwings", "puller", "fishtail", "air-rattler", "win-square" }, _ => new[] { "ship-rockets", "win-square" } }) m.Put(DesignParts.Of(id));
                    hand.Look(140f, 16f);
                    var root = m.Shown.parts[0];
                    if (kind < 3 && hand.Seen(root, out var at)) hand.Bring(kind == 0 ? "block-dome" : kind == 1 ? "block-barrel" : "block-cone", at + new Vector2(0f, g.cam.pixelHeight * 0.02f));
                    g.Step(0.02f);
                    m.OpenFolder(kind == 0 ? 0 : kind);
                    foreach (var (w, h) in new[] { (1600, 900), (1280, 720) }) { Look(m, g, w, h); Shot(m, g, Path.Combine(outDir, $"builder-{kind}-{h}.png"), w, h); }
                    if (kind == 0)
                    {
                        m.OpenFolder(DesignMaker.Paint);
                        Shot(m, g, Path.Combine(outDir, "builder-paint.png"), 1600, 900);
                        m.OpenFolder(0);
                        m.Choose(g.data.modern.book.Count);
                        Shot(m, g, Path.Combine(outDir, "builder-new.png"), 1600, 900);
                    }
                    m.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    m.Finish();
                    g.hud.bar.CloseCards();
                    g.hud.canvas.enabled = false;
                }
                Debug.Log("[Spork] pictures of the builder done");
            }
            finally { Tidy(); }
        }
        static void Look(DesignMaker m, ModernWarGame g, int w, int h) { g.cam.aspect = w / (float)h; g.Step(0.02f); }
        static void Shot(DesignMaker m, ModernWarGame g, string file, int w, int h)
        {
            UiKit.CaptureWith(m.canvas, g.cam);
            Canvas.ForceUpdateCanvases();
            g.Step(3f);
            for (int i = 0; i < 3; i++) Render(g.cam, file, w, h);
        }

        /// Check: twenty of the fullest that can be built are no slower to look at than twenty of the biggest without blocks.
        [MenuItem("Spork/Check Full Vehicles")]
        public static void CheckFullVehicles()
        {
            bool fine = false;
            try
            {
                var g = WithYard(1);
                var v = new GameObject("try").AddComponent<VehicleBody>();
                var full = new Design { main = Color.cyan };
                full.parts.Add(new DesignPart { id = "block-long", free = true, placed = true, twin = true, key = 1, size = 1.4f });
                var dice = new System.Random(5);
                var parts = DesignParts.All.Where(p => p.slot != PartSlot.Body && p.slot != PartSlot.Weapon).ToList();
                while (full.parts.Count < Design.MostBlocks + Design.MostParts)
                    SetOn(v, full, full.Blocks < Design.MostBlocks ? DesignParts.Blocks[full.Blocks % 10].id : parts[full.parts.Count % parts.Count].id, full.parts[dice.Next(full.Blocks)], new Vector3((float)dice.NextDouble() - 0.3f, (float)dice.NextDouble() - 0.2f, (float)dice.NextDouble() * 2f - 1f).normalized, true, 0.8f);
                int Corners(Design d) { v.Build(d); return v.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.vertexCount); }
                var big = Enumerable.Range(0, 40).Select(i => { var d = Design.SurpriseOf(0, new System.Random(i), _ => true, Color.red); foreach (string id in new[] { "win-shutters", "win-arch", "x-star", "lantern", "horns", "shell" }) for (int k = 0; k < 2; k++) d.Put(id); return d; }).OrderByDescending(Corners).First();
                Debug.Log($"[Spork] full: {Corners(full)} corners in {v.GetComponentsInChildren<MeshFilter>().Length} meshes, the biggest without blocks {Corners(big)} in {v.GetComponentsInChildren<MeshFilter>().Length}");
                Object.DestroyImmediate(v.gameObject);
                double Time(Design d)
                {
                    var land = g.fleet.ways.On(g.world.Yours);
                    var all = Enumerable.Range(0, 20).Select(i => g.fleet.Add(d, land.Snap(g.city.at + new Vector3((i % 5 - 2) * 6f, 0f, 14f + i / 5 * 6f), 0), 0f, 0)).ToList();
                    g.view.LookAt(g.city.at + Vector3.forward * 22f, 45f);
                    Pass(g, 1f);
                    string file = Path.GetFullPath("Logs/full.png");
                    for (int i = 0; i < 3; i++) Render(g.cam, file);
                    var each = new List<double>();
                    for (int i = 0; i < 9; i++) { var watch = System.Diagnostics.Stopwatch.StartNew(); g.Step(0.02f); Render(g.cam, file); each.Add(watch.Elapsed.TotalMilliseconds); }
                    foreach (var x in all) g.fleet.Remove(x);
                    Pass(g, 0.2f);
                    each.Sort();
                    return each[4];
                }
                double none = Time(big), usual = Time(big), most = Time(full), again = Time(big);
                usual = System.Math.Max(usual, again);
                fine = most < usual * 1.15;
                Debug.Log($"[Spork] full: {(fine ? "ok    " : "WRONG ")}a picture with twenty of them takes {most:0.0} ms, with twenty of the others {usual:0.0} ms (first {none:0.0})");
            }
            finally { Tidy(); Debug.Log("[Spork] full vehicles check " + (fine ? "PASSED" : "FAILED")); }
        }

        /// Only once, before there were blocks.

        public static void NoteOldDesigns() { File.WriteAllLines(OldDesigns, OldLines()); Debug.Log("[Spork] old designs noted"); }
    }
}

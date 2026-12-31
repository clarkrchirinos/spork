using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.SpaceStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The space stage: the checks and pictures of landing and walking.
    public static partial class SporkBuilder
    {
        /// The space stage with this planet (and your own world and a moon beside it), and a visit to it, down to the walk.
        static Visit VisitTo(SpaceStageGame g, PlanetPlan p, bool walk = true)
        {
            var star = new Star { name = "try", reach = 90000f };
            var home = Star.Home(3, "Your world").planets[0];
            var moon = PlanetPlan.Of(PlanetKind.Salt, Landform.Craters, 9);
            (p.index, home.index, moon.index, p.name) = (0, 1, 2, p.name == "" ? "p" : p.name);
            p.at = new Vector3(0f, 0f, 9000f);
            home.at = p.at + new Vector3(2600f, 1500f, 1900f);
            moon.at = p.at + new Vector3(-1500f, 900f, 700f);
            star.planets.AddRange(new[] { p, home, moon });
            var sun = GameObject.Find("Sun").GetComponent<Light>();
            Object.DestroyImmediate(g.system.gameObject);
            g.system = StarSystem.Make(star, sun);
            g.hud.lessons.End();
            PutShip(g, p.at + new Vector3(0.75f, 0.3f, -0.6f).normalized * (p.radius + 80f), p.at + new Vector3(0f, p.radius * 2f, 0f), Vector3.up);
            Visit.atOnce = true;
            g.Land();
            Visit.atOnce = false;
            for (float t = 0f; walk && t < 12f && !g.visit.CanBoard; t += 0.02f) g.Step(0.02f);
            return g.visit;
        }

        static PlanetPlan Try(int kind, int form, int number) { var p = PlanetPlan.Of((PlanetKind)kind, (Landform)form, number); if (kind == 7) p.Ring(1.45f, 2.5f, new Color(0.95f, 0.84f, 0.72f), new Color(0.74f, 0.8f, 0.95f)); return p; }

        /// Check: the island answers whoever asks through the new way just as before, and a creature walks there exactly as it always did.
        [MenuItem("Spork/Check Old Ground")]
        public static void CheckOldGround()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] old ground: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                foreach (int map in new[] { 1, 5 })
                {
                    var g = StartStage<CreatureStageGame>(CreatureScenePath);
                    Say(g.player.ground == null && g.player.pull == 1f && g.cam.ground == null, "the creature stage knows nothing of other grounds");
                    g.BuildWorld(map);
                    // (Two walkers just alike on the same island: only whom they ask is different.)
                    Vector3 Run(bool through)
                    {
                        var go = new GameObject("walker");
                        var eye = new GameObject("eye").AddComponent<Camera>();
                        var c = eye.gameObject.AddComponent<LandCamera>();
                        var body = go.AddComponent<CreatureBody>();
                        var p = go.AddComponent<LandPlayer>();
                        (p.scripted, p.body, p.cam, p.island) = (true, body, c, g.island);
                        p.Apply(CreatureDesign.Starter());
                        go.transform.position = g.player.transform.position;
                        c.Init(eye, go.transform, g.island);
                        if (through) { p.ground = g.island; c.ground = g.island; }
                        var all = Vector3.zero;
                        var dice = new System.Random(map);
                        for (int i = 0; i < 2400; i++)
                        {
                            if (i % 60 == 0) { p.move = new Vector2((float)dice.NextDouble() * 2f - 1f, (float)dice.NextDouble() * 2f - 0.6f); p.sprintHeld = dice.Next(2) == 0; c.Turn(new Vector2(dice.Next(-400, 400), dice.Next(-60, 60))); }
                            if (i % 90 == 0) p.jumpPressed = true;
                            p.Step(0.02f);
                            c.Step(0.02f);
                            all += p.transform.position + eye.transform.position;
                        }
                        Object.DestroyImmediate(go);
                        Object.DestroyImmediate(eye.gameObject);
                        return all;
                    }
                    Vector3 a = Run(false), b = Run(true);
                    Say(a == b && a.sqrMagnitude > 1f, $"2400 steps, jumps and runs: the same to the last digit ({a})");
                }
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] old ground check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: 200 planets of every kind and landform: a flat place to land, enough land to walk on, and nobody is ever stuck: from wherever one
        /// gets to, there is a way back to the ship.
        [MenuItem("Spork/Check Sites")]
        public static void CheckSites() => Sites(0, 200);
        public static void CheckSitesA() => Sites(0, 100);
        public static void CheckSitesB() => Sites(100, 200);

        static void Sites(int from, int to)
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] sites: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                float longest = 0f, least = 1f, total = 0f;
                int stuck = 0, deepest = 0, steep = 0, small = 0;
                var said = new List<string>();
                for (int n = from; n < to; n++)
                {
                    var p = Try(n % PlanetPlan.Kinds, (n / PlanetPlan.Kinds + n) % PlanetPlan.Forms, 1000 + n);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var go = new GameObject("site");
                    var s = go.AddComponent<Site>();
                    var l = new Landforms(p);
                    s.land = l;
                    s.plan = p;
                    l.Work(x => new Growths(x).Stand());
                    float took = watch.ElapsedMilliseconds / 1000f;
                    longest = Mathf.Max(longest, took);
                    total += took;
                    string name = $"{p.kind}, {p.form} (number {1000 + n})";
                    // Flat under the ship, and dry.
                    float low = float.MaxValue, high = float.MinValue;
                    for (int a = 0; a < 24; a++) for (float r = 0f; r <= 13f; r += 3.2f) { float h = l.Height(Mathf.Cos(a * 0.2618f) * r, Mathf.Sin(a * 0.2618f) * r); low = Mathf.Min(low, h); high = Mathf.Max(high, h); }
                    if (high - low > 0.3f || (l.water || l.clouds) && low < 0.5f) { steep++; said.Add($"{name}: under the ship {low:0.0} to {high:0.0}"); }
                    if (l.rocks.Any(o => o.at.magnitude - o.radius < 14f)) { steep++; said.Add($"{name}: something stands where the ship comes down"); }
                    least = Mathf.Min(least, l.share);
                    if (l.share < 0.35f) { small++; said.Add($"{name}: only {l.share:P0} of the dry land can be walked to"); }
                    // Somebody walks about blindly, and then wants to go home the shortest way that there is, step by step.
                    var dice = new System.Random(n);
                    float D() => (float)dice.NextDouble();
                    Vector3 at = new Vector3(0f, l.Height(0f, -20f), -20f);
                    float way = D() * 6.28f;
                    bool Go(Vector3 d, float secs)
                    {
                        float before = 0f;
                        for (float t = 0f; t < secs; t += 0.05f)
                        {
                            var was = at;
                            at = s.Move(at, at + d * 0.25f, 0.4f, false);
                            at.y = s.HeightAt(at.x, at.z);
                            before += (at - was).magnitude;
                        }
                        return before > 0.3f;
                    }
                    for (int i = 0; i < 40; i++)
                    {
                        if (!Go(new Vector3(Mathf.Cos(way), 0f, Mathf.Sin(way)), 2.5f)) way = D() * 6.28f; else way += (D() - 0.5f) * 1.2f;
                        // (In a corner some way always leads on.)
                        if (i % 8 != 7) continue;
                        var here = at;
                        bool any = false;
                        for (int k = 0; k < 16 && !any; k++) { at = here; Go(new Vector3(Mathf.Cos(k * 0.3927f), 0f, Mathf.Sin(k * 0.3927f)), 1f); any = (at - here).magnitude > 2f; }
                        if (!any) { stuck++; said.Add($"{name}: stuck at {here}"); break; }
                        at = here;
                    }
                    if (l.Depth(at.x, at.z) > Landforms.Wade + 0.05f) { deepest++; said.Add($"{name}: it stands in deep water"); }
                    // Every place one can get to has a way back, or one can climb there.
                    int none = 0;
                    for (int c = 0; c < l.reached.Length; c++) if (l.reached[c] && !l.easy[c]) none++;
                    if (none < 400) { small++; said.Add($"{name}: hardly anywhere to go"); }
                    Object.DestroyImmediate(go);
                }
                foreach (var x in said.Take(14)) Debug.Log("[Spork] sites:   " + x);
                int many = to - from;
                Say(steep == 0, $"{many} planets: a flat, dry, free place to land on each");
                Say(small == 0, $"enough to walk on (at least {least:P0} of the dry land)");
                Say(stuck == 0 && deepest == 0, "nobody gets stuck or into deep water");
                Say(longest < 6f, $"worked out in {total / many:0.00} seconds, at most {longest:0.00} (while the clouds go by, on this slow run)");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] sites check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: from E over a planet to the walk and back to space, with every sort of creature and on every kind of planet.
        [MenuItem("Spork/Check Visit")]
        public static void CheckVisit()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] visit: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                // All kinds once: down, out, back.
                var sorts = new List<(string name, CreatureDesign d)> { ("arms", Pilot("arms")), ("no legs", Pilot("none")) };
                foreach (var e in TribeLibrary.StandIns()) sorts.Add((e.name, e.design));
                float lowest = float.MaxValue, highest = 0f;
                for (int kind = 0; kind < PlanetPlan.Kinds; kind++)
                {
                    var (name, who) = sorts[kind % sorts.Count];
                    var g = OpenSpaceStage(null, who);
                    var p = Try(kind, (kind * 5 + 3) % PlanetPlan.Forms, 40 + kind);
                    if (kind == 11) (p.radius, p.pull) = (210f, 0.12f);
                    var v = VisitTo(g, p, false);
                    bool started = v != null;
                    float down = 0f, moved = float.MaxValue;
                    float landing = 0f;
                    string order = "";
                    var last = Visit.Part.Done;
                    for (; down < 12f && !v.CanBoard; down += 0.02f)
                    {
                        var (was, turn) = (g.cam.transform.position, g.cam.transform.rotation);
                        g.Step(0.02f);
                        if (v.part != last) { last = v.part; order += last + " "; if (last == Visit.Part.Walk) landing = down; }
                    }
                    var at = v.player.transform.position;
                    Say(started && order == "Dive Down Open Walk " && v.CanBoard && !g.system.gameObject.activeSelf, $"{p.kind} with {name}: down and out of the ship in {down:0.0} s");
                    Say(landing < 4f && down < 7.5f, $"landed after {landing:0.0} s");
                    Say(v.Helmeted == (v.helmet != null) && v.Helmeted == p.air < Visit.Breathes, v.helmet != null ? "with a helmet" : "without a helmet");
                    if (v.helmet != null)
                    {
                        // All of the head is in it.
                        var b = v.player.body;
                        float r = v.helmet.lossyScale.x, far = 0f;
                        for (int a = 0; a < 360; a += 30) for (float x = 0.86f; x <= 1f; x += 0.07f) far = Mathf.Max(far, (b.Torso.TransformPoint(b.Surface(x, a, out _)) - v.helmet.position).magnitude);
                        Say(far < r * 1.02f, $"it fits the head ({far:0.00} of {r:0.00})");
                    }
                    // How high it jumps here.
                    v.player.move = Vector2.zero;
                    for (int i = 0; i < 40; i++) g.Step(0.02f);
                    float ground = v.player.transform.position.y, top = ground;
                    v.player.jumpPressed = true;
                    for (int i = 0; i < 220; i++) { g.Step(0.02f); top = Mathf.Max(top, v.player.transform.position.y); if (v.player.grounded && i > 5) break; }
                    // (Who has no legs only hops a few centimeters: the steps of the clock and the ground count more there.)
                    float home = v.player.JumpSpeed * v.player.JumpSpeed / (2f * LandPlayer.Gravity), should = home / Visit.Pull(p), high = (top - ground) / home;
                    Say(Mathf.Abs(top - ground - should) < Mathf.Max(0.18f * should, 0.07f) && top > ground, $"it jumps {high:0.0} times as high as at home ({top - ground:0.00} m, {should:0.00} by the numbers)");
                    (lowest, highest) = (Mathf.Min(lowest, high), Mathf.Max(highest, high));
                    // Away from the ship, with the view through its own eyes, and back.
                    v.cam.yaw = 180f;
                    for (int i = 0; i < 260; i++) { v.player.move = Vector2.up; g.Step(0.02f); }
                    v.player.move = Vector2.zero;
                    Say((v.player.transform.position - at).magnitude > 4f, $"it walks ({(v.player.transform.position - at).magnitude:0} m)");
                    int clicks = 0;
                    for (; clicks < 40 && !v.eyes; clicks++) { v.Zoom(1f); g.Step(0.02f); }
                    g.Step(0.02f);
                    Say(v.eyes && (g.cam.transform.position - v.Eye).magnitude < 0.05f && v.player.GetComponentsInChildren<Renderer>().All(r => !r.enabled || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly), $"{clicks} clicks nearer: through its own eyes");
                    v.Zoom(-1f);
                    // (Where a rock stands right behind it the view comes close: then from another side.)
                    for (int side = 0; side < 4 && (side == 0 || (g.cam.transform.position - v.Eye).magnitude < 1f); side++) { if (side > 0) v.cam.yaw += 90f; for (int i = 0; i < 40; i++) g.Step(0.02f); }
                    Say(!v.eyes && (g.cam.transform.position - v.Eye).magnitude > 1f && v.player.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On), $"and out again ({(g.cam.transform.position - v.Eye).magnitude:0.0} m)");
                    // (Straight back, whatever stands in between: that it can be walked is what the check of the sites is for.)
                    v.player.transform.position = v.site.rampFoot + Vector3.back * 3f;
                    g.Step(0.02f);
                    Say(v.CanBoard && g.hud.press.text.Contains("fly on"), "at the ramp it says: " + g.hud.press.text);
                    v.usePressed = true;
                    float upTime = 0f;
                    for (; upTime < 14f && g.visit != null; upTime += 0.02f) g.Step(0.02f);
                    float over = (g.flight.at - p.at).magnitude - p.radius;
                    Say(g.visit == null && over > 60f && g.system.gameObject.activeSelf && g.cam.GetComponent<LandCamera>() == null && Object.FindObjectsByType<Finish>().Length == 1 && Object.FindAnyObjectByType<Site>() == null, $"in space again after {upTime:0.0} s, {over:0} m over the ground, and nothing is left behind");
                    Fly(g, 1f);
                }
                Say(highest > lowest * 1.6f, $"on small ones one jumps higher ({lowest:0.0} to {highest:0.0} times)");

                // Every ship stands on its legs, and one gets out of it and in again.
                foreach (var (name, d) in OddShips().ToList())
                {
                    var g = OpenSpaceStage(d);
                    var v = VisitTo(g, Try(1, 5, 3));
                    var room = g.ship.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    float gap = room.min.y - v.site.land.Height(0f, 0f);
                    Say(v.CanBoard && gap > 2f && gap < 4.5f, $"{name}: it stands {gap:0.0} m over the ground, and one gets out");
                    v.usePressed = true;
                    for (float t = 0f; t < 14f && g.visit != null; t += 0.02f) g.Step(0.02f);
                    Say(g.visit == null, name + ": and in again");
                }

                // Your own world: not yet, and it says so.
                {
                    var g = OpenSpaceStage();
                    Say(!g.Land() && g.visit == null && g.hud.events.Last.Contains("later"), "over your own world: " + g.hud.events.Last);
                    PutShip(g, new Vector3(3000f, 2600f, 9000f), Vector3.zero, Vector3.up);
                    Say(!g.Land() && g.Landable == null, "far from everything E lands nowhere");
                }
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] visit check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Pictures ----------

        /// Your creature stands so far from the ship, on that side, and looks away from it.
        static void PutWalker(SpaceStageGame g, float x, float z, float yaw, float pitch = 12f, float zoom = 2.2f)
        {
            var v = g.visit;
            var p = v.player;
            // (The nearest free spot.)
            var at = new Vector3(x, 0f, z);
            for (int i = 0; i < 300 && !(v.site.land.reached[Landforms.CellOf(at.x, at.z)] && v.site.land.Depth(at.x, at.z) < 0.2f && v.site.land.Normal(at.x, at.z).y > 0.86f); i++) at = new Vector3(x + Mathf.Cos(i * 2.4f) * i * 0.3f, 0f, z + Mathf.Sin(i * 2.4f) * i * 0.3f);
            at.y = v.site.HeightAt(at.x, at.z);
            (p.transform.position, p.transform.rotation, p.velocity, p.vy) = (at, Quaternion.Euler(0f, yaw + 20f, 0f), Vector3.zero, 0f);
            (v.cam.yaw, v.cam.pitch, v.cam.distance) = (yaw, pitch, zoom);
            v.cam.Snap();
            for (int i = 0; i < 12; i++) g.Step(0.03f);
            v.cam.Snap();
        }

        /// Every kind of planet: coming down, standing by the ship, far out, and through its own eyes.
        public static void VisitPictures()
        {
            for (int kind = 0; kind < PlanetPlan.Kinds; kind++)
            {
                var g = OpenSpaceStage(null, Pilot("arms"));
                var v = VisitTo(g, Try(kind, (kind * 5 + 3) % PlanetPlan.Forms, 40 + kind), false);
                if (kind < 2) for (int i = 0; i < 5; i++) { for (int k = 0; k < 11; k++) g.Step(0.025f); Shot(g, $"visit-dive-{kind}-{i}"); }
                while (v.part == Visit.Part.Dive) g.Step(0.02f);
                for (int i = 0; i < 38; i++) g.Step(0.02f);
                if (kind < 4) Shot(g, "visit-down-" + kind);
                for (float t = 0f; t < 12f && !v.CanBoard; t += 0.02f) { g.Step(0.02f); if (v.part == Visit.Part.Walk && t < 90f && v.clock > 0.7f) { Shot(g, "visit-out-" + kind, kind == 0); t = 100f; } }
                for (int i = 0; i < 80; i++) g.Step(0.02f);
                Shot(g, "visit-by-" + kind, true);
                PutWalker(g, 45f, -70f, 150f);
                Shot(g, "visit-far-" + kind);
                v.Eyes(true);
                g.Step(0.02f);
                v.cam.yaw = 20f;
                v.pitch = 2f;
                for (int i = 0; i < 30; i++) g.Step(0.02f);
                Shot(g, "visit-eyes-" + kind);
            }
            Debug.Log("[Spork] visit pictures done");
        }

        /// Sixty random planets, from space and from the ground: do any two look alike?
        public static void SheetSpaceA() => SheetSpace(0);
        public static void SheetSpaceB() => SheetSpace(30);
        static void SheetSpace(int from)
        {
            var g = OpenSpaceStage();
            var star = new Star { name = "sheet", reach = 90000f };
            for (int i = from; i < from + 30; i++)
            {
                var p = Random60(i);
                (p.radius, p.lean) = (400f, p.lean * 0.4f);
                if (p.ringTo > 0f) (p.ringFrom, p.ringTo) = (1.15f, 1.6f);
                (p.star, p.index, p.name) = (0, i - from, "p" + i);
                p.at = new Vector3((i % 6 - 2.5f) * 1200f, (1.1f - (i - from) / 6) * 950f, 12000f);
                star.planets.Add(p);
            }
            Object.DestroyImmediate(g.system.gameObject);
            g.system = StarSystem.Make(star, GameObject.Find("Sun").GetComponent<Light>());
            foreach (var p in star.planets) foreach (var r in g.system.Of(p).GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetVector("_Light", new Vector3(-0.6f, 0.5f, -0.75f).normalized);
            g.ship.transform.localScale = Vector3.zero;
            PutShip(g, new Vector3(0f, 0f, 12000f - 5600f), Vector3.forward * 12000f, Vector3.up);
            g.hud.lessons.End();
            g.view.wantInside = false;
            Shot(g, "sheet-space-" + from);
            Debug.Log("[Spork] sheet done");
        }
        static PlanetPlan Random60(int i) { var dice = new System.Random(i * 7717 + 11); return Try(dice.Next(PlanetPlan.Kinds), dice.Next(PlanetPlan.Forms), 5000 + i); }

        /// The new kinds, landforms and great things to see, each from the ground.
        public static void NewWorldsA() => NewWorlds(0, 9);
        public static void NewWorldsB() => NewWorlds(9, 18);
        static void NewWorlds(int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                var g = OpenSpaceStage(null, Pilot("arms"));
                var p = Try(12 + i % 6, i < 6 ? 6 + i : i * 5 % 12, 300 + i);
                p.wonder = (Wonder)(i % 7);
                var v = VisitTo(g, p);
                PutWalker(g, 30f, -52f, 165f, 9f, 2.6f);
                Shot(g, $"new-{i:00}-a");
                var w = v.site.growths.wonderAt;
                if (p.wonder != Wonder.None && w.sqrMagnitude > 1f)
                {
                    var from_ = w * (1f - (v.site.growths.wonderSize * 1.5f + 8f) / w.magnitude);
                    PutWalker(g, from_.x, from_.z, Quaternion.LookRotation(new Vector3(w.x - from_.x, 0f, w.z - from_.z)).eulerAngles.y, 3f, 3f);
                    Shot(g, $"new-{i:00}-b");
                }
                Debug.Log($"[Spork] new world {i}: {p.kind}, {p.form}, {p.wonder} at {w}, dusk {p.dusk:0.0}, {v.site.land.share:P0} to walk on");
            }
        }
        public static void SheetGroundA() => SheetGround(0, 30);
        public static void SheetGroundB() => SheetGround(30, 60);
        static void SheetGround(int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                var g = OpenSpaceStage();
                var p = Random60(i);
                var v = VisitTo(g, p);
                PutWalker(g, 30f, -52f, 165f, 9f, 2.6f);
                Shot(g, $"sheet-{i:00}");
                Debug.Log($"[Spork] sheet {i}: {p.kind}, {p.form}, {v.site.land.share:P0} to walk on");
            }
            Debug.Log("[Spork] sheet done");
        }
    }
}

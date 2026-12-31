using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using Spork.SpaceStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Checks and pictures of what there is to do on a planet: its animals, the scanner and the book of finds, the weapons, and the challenges.
    public static partial class SporkBuilder
    {
        const float Beat = 0.03f;

        static Visit Outside(PlanetPlan p, CreatureDesign who = null)
        {
            var g = OpenSpaceStage(null, who ?? Pilot("arms"));
            var v = VisitTo(g, p);
            for (int i = 0; i < 20; i++) g.Step(Beat);
            return v;
        }
        /// Your creature stands there at once.
        static void PutFeet(Visit v, Vector3 at)
        {
            at.y = v.site.HeightAt(at.x, at.z);
            (v.player.transform.position, v.player.velocity, v.player.vy, v.player.grounded) = (at, Vector3.zero, 0f, true);
        }
        /// It goes there by the way there is, as fast as it walks, while everything goes on. False: not within that time.
        static bool GoTo(Visit v, Vector3 to, float secs, System.Func<bool> until = null, float pace = 1f, bool stay = true)
        {
            var way = new Paths(v.site.land, v.player.transform.position).Way(to);
            int i = 0;
            for (float t = 0f; t < secs; t += Beat)
            {
                if (until != null && until()) return true;
                var at = v.player.transform.position;
                float go = v.player.MaxSpeed * pace * Beat;
                while (go > 0f && i < way.Count) { var d = way[i] - at; d.y = 0f; if (d.magnitude <= go) { go -= d.magnitude; at += d; i++; } else { at += d.normalized * go; go = 0f; } }
                PutFeet(v, at);
                v.game.Step(Beat);
                if (i >= way.Count && (until == null || !stay)) return true;
            }
            return until != null && until();
        }
        /// Through its own eyes, straight at that.
        static void LookAt(Visit v, Vector3 at)
        {
            v.Eyes(true);
            var d = Quaternion.LookRotation(at - v.Eye).eulerAngles;
            (v.cam.yaw, v.pitch) = (d.y, Mathf.DeltaAngle(0f, d.x));
        }
        static void Wait(Visit v, float secs) { for (float t = 0f; t < secs && v.game.visit != null; t += Beat) v.game.Step(Beat); }

        // ---------- The animals ----------

        /// Check: every world that can bear life has animals, small ones and big ones, all on ground they can stand on; they live, flee, bite and give up.
        [MenuItem("Spork/Check Beasts")]
        public static void CheckBeasts()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] beasts: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                int worlds = 0, bare = 0, few = 0, noSmall = 0, noBig = 0, same = 0, fierce = 0, odd = 0;
                var ways = new HashSet<BeastKind.Way>();
                var looks = new HashSet<string>();
                int kinds = 0;
                var stalks = new int[7];
                var each = new int[7];
                for (int i = 0; i < 360; i++)
                {
                    var p = Try(i % PlanetPlan.Kinds, i / PlanetPlan.Kinds % PlanetPlan.Forms, 2000 + i);
                    var all = BeastKinds.Of(p);
                    if (!p.Bears) { bare++; if (all.Count > 0) odd++; continue; }
                    worlds++;
                    if (all.Count < 2 || all.Count > 4) few++;
                    if (!all.Exists(k => k.size < 0.8f)) noSmall++;
                    if (!all.Exists(k => k.size > 2.3f)) noBig++;
                    if (all.Select(k => k.name).Distinct().Count() < all.Count) same++;
                    if (all.Exists(k => k.fierce)) fierce++;
                    foreach (var k in all) { each[(int)k.way]++; if (k.Stalks) stalks[(int)k.way]++; ways.Add(k.way); kinds++; looks.Add(JsonUtility.ToJson(k.design)); if (k.design.parts.Exists(q => CreaturePartCatalog.Get(q.id) == null)) odd++; }
                }
                Say(worlds > 100 && few == 0 && same == 0 && odd == 0, $"{worlds} worlds with life have two to four kinds each, {bare} without life have none");
                Say(noSmall == 0 && noBig == 0, "each has a small kind and a big one");
                Say(ways.Count == 7 && looks.Count == kinds, $"all seven ways to get about, and {kinds} kinds of which no two are alike");
                Say(Enumerable.Range(0, 7).All(w => stalks[w] > each[w] / 5 && (w == (int)BeastKind.Way.Crawls || stalks[w] < each[w] * 7 / 10)), "some of every sort have their eyes on stalks: " + string.Join(", ", Enumerable.Range(0, 7).Select(w => $"{(BeastKind.Way)w} {stalks[w]} of {each[w]}")));
                Say(fierce > worlds / 5 && fierce < worlds * 3 / 5, $"on {fierce} of them one kind is fierce");

                float longest = 0f;
                int visits = 0;
                for (int n = 0; visits < 5 && n < 60; n++)
                {
                    var p = Try(new[] { 4, 1, 13, 9, 14, 2, 0, 12 }[n % 8], n * 5 % 12, 2300 + n);
                    if (!p.Bears) continue;
                    visits++;
                    var v = Outside(p);
                    var b = v.explore.beasts;
                    Say(b.all.Count >= 6 && b.kinds.All(k => b.all.Exists(o => o.kind == k)), $"{p.kind}, {p.form}: {b.all.Count} animals: " + string.Join(", ", b.kinds.Select(k => $"{k.name} ({k.About})")));
                    var from = b.all.Select(o => o.At).ToList();
                    int wet = 0, lost = 0, sunk = 0;
                    PutFeet(v, v.site.rampFoot + Vector3.back * 3f);
                    for (float t = 0f; t < 40f; t += Beat)
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        b.Step(Beat, v.game.cam.transform.position, null);
                        longest = Mathf.Max(longest, (float)watch.Elapsed.TotalMilliseconds);
                        foreach (var o in b.all)
                        {
                            if (new Vector2(o.At.x, o.At.z).magnitude > Landforms.Walk + 1f || float.IsNaN(o.At.x)) lost++;
                            if (!o.Flies && v.site.land.Depth(o.At.x, o.At.z) > Landforms.Wade + 0.3f) wet++;
                            if (o.At.y < v.site.HeightAt(o.At.x, o.At.z) - 0.8f - (o.Flies ? 99f : 0f) && !v.site.land.water && !v.site.land.clouds) sunk++;
                        }
                    }
                    int moved = b.all.Where((o, i) => (o.At - from[i]).magnitude > 1.5f).Count();
                    int inside = 0;
                    foreach (var o in b.all) foreach (var q in b.all) if (o != q && o.kind == q.kind && !o.Flies && new Vector2(o.At.x - q.At.x, o.At.z - q.At.z).magnitude < (o.radius + q.radius) * 0.4f) inside++;
                    Say(inside == 0, "none of them stands in another");
                    Say(wet == 0 && lost == 0 && sunk == 0, "after 40 seconds nobody is in deep water, in the ground or gone");
                    Say(moved >= b.all.Count / 2, $"{moved} of {b.all.Count} have gone somewhere");
                    // A peaceful one that is shot at runs.
                    var calm = b.all.First(o => !o.kind.fierce && !o.Flies);
                    var at = calm.At;
                    PutFeet(v, at + (at.magnitude > 60f ? -at.normalized : at.normalized) * 6f);
                    calm.Hit(9f, v.player.transform.position, Weapon.Stars);
                    for (int i = 0; i < 110; i++) b.Step(Beat, v.game.cam.transform.position, null);
                    Say(calm.There && (calm.At - at).magnitude > 1.8f, $"a {calm.kind.name} that is hit runs away ({(calm.At - at).magnitude:0} m) and is not harmed");
                }
                Say(longest < 60f, $"the longest moment of all animals together: {longest:0.0} ms (on this slow run)");

                // A fierce one: comes, bites, loses you, and is beaten.
                for (int n = 0; n < 400; n++)
                {
                    var p = Try(new[] { 4, 1, 13, 9, 2, 12 }[n % 6], n * 5 % 12, 2600 + n);
                    if (!p.Bears || !BeastKinds.Of(p).Exists(k => k.fierce)) continue;
                    var v = Outside(p);
                    var b = v.explore.beasts;
                    var wild = b.all.First(o => o.kind.fierce);
                    foreach (var o in b.all.Where(o => o.kind.fierce && o != wild).ToList()) { b.all.Remove(o); Object.DestroyImmediate(o.T.gameObject); }
                    var near = Explore.Spot(v.site, new System.Random(4), 5f, 9f, 0.5f, wild.At) ?? wild.At + Vector3.right * 6f;
                    PutFeet(v, near);
                    float t = 0f;
                    for (; t < 25f && v.player.health >= 1f; t += Beat) v.game.Step(Beat);
                    Say(v.player.health < 1f, $"a {wild.kind.name} comes and bites after {t:0.0} seconds ({v.player.health:P0} health left)");
                    for (t = 0f; t < 90f && v.explore.faint <= 0f; t += Beat) v.game.Step(Beat);
                    Say(v.explore.faint > 0f, $"whoever just stands there sinks down after {t:0} seconds");
                    int finds = v.game.space.finds.Count;
                    Wait(v, 2.6f);
                    Say(v.explore.faint <= 0f && v.player.health > 0.9f && v.CanBoard && v.game.space.finds.Count == finds, "and wakes up at the ship: " + v.game.hud.events.Last);
                    PutFeet(v, near);
                    wild.Hit(0.1f, near, Weapon.Lance);
                    Wait(v, 0.5f);
                    Say(wild.state == Beast.State.Chase || wild.state == Beast.State.Rear, "shot at, it comes for you");
                    PutFeet(v, v.site.rampFoot + Vector3.back * 3f);
                    if ((wild.At - v.player.transform.position).magnitude < 45f) PutFeet(v, -wild.At.normalized * 60f);
                    Wait(v, 1.5f);
                    Say(wild.state != Beast.State.Chase, "far enough away it gives up");
                    for (int i = 0; i < 20 && wild.There; i++) wild.Hit(1f, near, Weapon.Stars);
                    Wait(v, 2.5f);
                    Say(wild.state == Beast.State.Gone && !wild.T.gameObject.activeSelf && b.beaten == 1, "beaten, it falls down and is gone");
                    break;
                }
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] beasts check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Scanner and book ----------

        [MenuItem("Spork/Check Scanner")]
        public static void CheckScanner()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] scanner: " + (ok ? "ok    " : "WRONG ") + what); }
            Beasts.tame = true;
            try
            {
                var p = Try(4, 1, 2300);
                p.wonder = Wonder.Ruins;
                var v = Outside(p);
                var g = v.game;
                var x = v.explore;
                float shells = g.space.shells;
                x.scanPressed = true;
                g.Step(Beat);
                Say(x.Scanning && x.marks.Count > 2, $"F: the ring runs, and {x.marks.Count} things are near: " + string.Join(", ", x.marks.Select(m => m.name)));
                Wait(v, 2f);
                int first = g.space.finds.Count;
                Say(!x.Scanning && first >= 3 && g.space.shells > shells, $"{first} finds, {g.space.shells - shells:0} shells: " + g.hud.events.Last);
                v.cam.yaw += 90f;
                Wait(v, 0.3f);
                bool any = false;
                for (int i = 0; i < 8 && !any; i++) { v.cam.yaw += 45f; Wait(v, 0.35f); any = g.hud.walk.TagsShown > 0; }
                Say(any, "their names stand over them");
                Wait(v, Explore.NamesStay);
                Say(x.marks.Count == 0 && g.hud.walk.TagsShown == 0, "and are gone after a while");
                shells = g.space.shells;
                x.scanPressed = true;
                Wait(v, 2f);
                Say(g.space.finds.Count == first && g.space.shells == shells, "the same things again pay nothing");
                // All of it, wherever it is.
                foreach (var spot in x.beasts.all.Select(b => b.At).Concat(new[] { v.site.growths.wonderAt }).Concat(Enumerable.Range(0, 3).Select(s => v.site.growths.plants.First(q => q.sort == s).at)).ToList())
                {
                    PutFeet(v, spot);
                    x.scanPressed = true;
                    Wait(v, 1.6f);
                }
                Say(x.treasures.Count == 3, "three treasures lie there");
                foreach (var t in x.treasures.ToList()) { int before = g.space.finds.Count; PutFeet(v, t.at + Vector3.right * 4f); Wait(v, 0.1f); GoTo(v, t.at, 9f); PutFeet(v, t.at); Wait(v, 0.1f); Say(!x.treasures.Contains(t) && g.space.finds.Count == before + 1, "walked to: " + g.hud.events.Last); }
                var all = Finds.On(p);
                Say(all.All(n => g.space.finds.Contains(Finds.Key(p, n))) && g.space.finds.Distinct().Count() == g.space.finds.Count, $"now all {all.Count} finds of this world are in the book, each once");
                // The book.
                g.book.Open();
                for (int i = 0; i < 14; i++) g.Step(Beat);
                Say(g.Busy && g.book.Shown == all.Count && g.book.photos.Taken == all.Count, $"the book shows {g.book.Shown} pictures; it says: {g.book.Count}");
                int plain = 0;
                foreach (int n in all)
                {
                    var px = g.book.photos.Of(p, n).GetPixels32();
                    var corner = px[0];
                    int other = px.Count(c => Mathf.Abs(c.r - corner.r) + Mathf.Abs(c.g - corner.g) + Mathf.Abs(c.b - corner.b) > 30);
                    if (other < px.Length * 0.03f) { plain++; Debug.Log($"[Spork] scanner:   {Finds.Name(p, n)}: only {other} dots"); }
                }
                Say(plain == 0, "on every picture there is something to see");
                var was = v.player.transform.position;
                for (int i = 0; i < 30; i++) g.Step(Beat);
                Say(v.player.transform.position == was, "everything waits while it is open");
                g.Escape();
                Say(!g.Busy && !g.Paused, "Esc closes it");
                // Not found again after another landing.
                var again = Explore.Begin(v, v.site);
                Say(again.treasures.Count == 0, "taken treasures don't come back");
                Object.DestroyImmediate(again.gameObject);
                // Every world has something for everybody.
                int none = 0;
                for (int i = 0; i < 200; i++) { var q = Try(i % PlanetPlan.Kinds, i % PlanetPlan.Forms, 3000 + i); if (Finds.On(q).Count < 6 || Finds.On(q).Any(n => Finds.Name(q, n) == "")) none++; }
                Say(none == 0, "at least six things to find on every world, and each has a name");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Beasts.tame = false;
            Debug.Log("[Spork] scanner check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Weapons ----------

        [MenuItem("Spork/Check Space Weapons")]
        public static void CheckWeapons()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] space weapons: " + (ok ? "ok    " : "WRONG ") + what); }
            Beasts.tame = true;
            try
            {
                foreach (var (who, d) in new[] { ("arms", Pilot("arms")), ("no arms", Pilot("bare")), ("no legs", Pilot("none")) })
                {
                    var p = Try(1, 5, 2301);
                    var v = Outside(p, d);
                    var g = v.game;
                    var a = v.explore.arms;
                    var kind = BeastKinds.Of(p).First();
                    foreach (var b in v.explore.beasts.all.ToList()) Object.DestroyImmediate(b.T.gameObject);
                    v.explore.beasts.all.Clear();
                    var wild = new BeastKind { design = kind.design, name = "Target", way = BeastKind.Way.Grazes, size = 1.2f, fierce = true };
                    Say(!a.drawn && !g.hud.walk.Aims, who + ": nothing in hand, and nothing in the middle of the picture");
                    a.pressed = true;
                    Wait(v, 0.6f);
                    Say(a.drawn && a.now == Weapon.Lance && a.Model_.gameObject.activeSelf && g.hud.walk.Aims, "the mouse button takes the sun lance: " + g.hud.walk.Keys);
                    float off = who == "arms" ? (a.Model_.position - v.player.body.HandPoint).magnitude : (a.Model_.position - v.player.body.Torso.position).magnitude;
                    Say(off < (who == "arms" ? 0.45f : 2f), $"held {(who == "arms" ? "in the hand" : "on the back")} ({off:0.00} m)");
                    Say(!a.Take(Weapon.Bubbles) && a.now == Weapon.Lance, "the others not yet: " + g.hud.events.Last);
                    for (int i = 0; i < 5; i++) g.space.dared.Add(9000 + i);
                    var spot = Explore.Spot(v.site, new System.Random(9), 40f, 90f, 6f).Value;
                    foreach (Weapon w in System.Enum.GetValues(typeof(Weapon)))
                    {
                        PutFeet(v, spot);
                        if (!a.drawn || a.now != w) a.Take(w);
                        var way = Vector3.Cross(spot.normalized, Vector3.up);
                        // (Somewhere nothing stands between.)
                        for (int i = 0; i < 12; i++) { way = Quaternion.Euler(0f, 30f, 0f) * way; bool free = true; for (float t = 1f; t < 9f; t += 0.5f) { var q = v.Eye + way * t; free &= !v.site.Blocked(q, 0.4f) && Mathf.Abs(v.site.HeightAt(q.x, q.z) - spot.y) < 1.1f; } if (free) break; }
                        var b = v.explore.beasts.Add(wild, 1.2f, spot + way * 7.5f);
                        b.At = new Vector3(b.At.x, v.site.HeightAt(b.At.x, b.At.z), b.At.z);
                        float full = b.health, t0 = 0f, highest = 0f, farthest = 0f;
                        bool caught = false;
                        var began = b.At;
                        for (; t0 < 25f && b.There; t0 += Beat)
                        {
                            LookAt(v, b.Middle);
                            v.Eyes(who != "arms" || w != Weapon.Lance);
                            a.held = true;
                            g.Step(Beat);
                            PutFeet(v, spot);
                            caught |= b.state == Beast.State.Held;
                            highest = Mathf.Max(highest, b.At.y - v.site.HeightAt(b.At.x, b.At.z));
                            farthest = Mathf.Max(farthest, (b.At - spot).magnitude);
                        }
                        a.held = false;
                        Say(!b.There, $"{Arms.Name(w)}: {t0:0.0} seconds to beat it" + (w == Weapon.Bubbles ? $", it floated {highest:0.0} m up" : w == Weapon.Drum ? $", it was thrown back to {farthest:0.0} m" : ""));
                        if (w == Weapon.Bubbles) Say(caught && highest > 1.5f, "caught in a bubble");
                        if (w == Weapon.Drum) Say(farthest > 9.5f, "thrown back");
                        Wait(v, 2.4f);
                    }
                    // The lance gets hot, and cools down.
                    a.Take(Weapon.Lance);
                    if (!a.drawn) a.Take(Weapon.Lance);
                    LookAt(v, spot + Vector3.forward * 20f);
                    float hot = 0f;
                    for (; hot < 9f && !a.tooHot; hot += Beat) { a.held = true; g.Step(Beat); }
                    a.held = false;
                    Say(a.tooHot && hot > 3f && hot < 4.5f, $"held for {hot:0.0} seconds the lance is too hot");
                    Wait(v, 2f);
                    Say(!a.tooHot, "and soon cool again");
                    Wait(v, Arms.PutAway + 1f);
                    Say(!a.drawn && !a.Model_.gameObject.activeSelf, "not used, it is put away");
                    // The view goes back to where it was.
                    v.Eyes(false);
                    Wait(v, 2f);
                    a.Take(Weapon.Stars);
                    Wait(v, 1.5f);
                    var beside = Vector3.Cross(g.cam.transform.forward, v.cam.Focus - g.cam.transform.position).magnitude;
                    a.Take(Weapon.Stars);
                    Wait(v, 2.5f);
                    var after = Vector3.Cross(g.cam.transform.forward, v.cam.Focus - g.cam.transform.position).magnitude;
                    Say(beside > 0.25f && after < 0.08f, $"over the shoulder with a weapon ({beside:0.00} m beside it), straight behind without ({after:0.00})");
                    v.usePressed = false;
                    PutFeet(v, v.site.rampFoot + Vector3.back * 2f);
                    g.Step(Beat);
                    v.usePressed = true;
                    for (float t = 0f; t < 14f && g.visit != null; t += 0.03f) g.Step(0.03f);
                    Say(g.visit == null && Object.FindAnyObjectByType<Explore>() == null && Object.FindObjectsByType<Glow>().All(x => x == g.skies.glow), "away again, and nothing is left behind");
                }
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Beasts.tame = false;
            Debug.Log("[Spork] space weapons check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Challenges ----------

        /// Where the last one stood when time was up.
        static string last;
        /// Somebody plays a challenge as well as they can: walks where the arrow points, shoots what there is to shoot.
        static bool Play(Visit v, float secs = 400f)
        {
            var x = v.explore;
            var g = v.game;
            float behind = 0f;
            last = null;
            for (float t = 0f; t < secs && x.dare != null; )
            {
                float was = x.clock;
                switch (x.dare)
                {
                    case Race r: { int n = r.next; GoTo(v, r.rings[n].at, 60f, () => x.dare == null || r.next > n); break; }
                    case Shards s:
                    {
                        var from = new Paths(v.site.land, v.player.transform.position);
                        var to = s.left.OrderBy(q => from.To(q.at)).First().at;
                        int n = s.left.Count;
                        GoTo(v, to, 60f, () => x.dare == null || s.left.Count < n);
                        break;
                    }
                    case Little l:
                        last = $"little {l.little.At} {l.little.state} {l.little.kind.name}, mother {l.mother.At} {l.mother.state}, you {v.player.transform.position}, found {l.found}";
                        if (!l.found) GoTo(v, l.little.At, 120f, () => x.dare == null || l.found);
                        else if ((l.little.At - v.player.transform.position).magnitude > 9f) Wait(v, 0.3f);
                        // (On and on, until it is left behind.)
                        else GoTo(v, l.mother.At, 60f, () => x.dare == null || (l.little.At - v.player.transform.position).magnitude > 9f, 0.9f);
                        break;
                    case Echo e:
                        if (e.showing) { Wait(v, 0.2f); break; }
                        { int n = e.step, r = e.round; var to = e.at[e.tune[n]]; PutFeet(v, x.light.Value); g.Step(Beat); PutFeet(v, to); g.Step(Beat); if (x.dare != null && e.step == n && e.round == r) Wait(v, 0.1f); }
                        break;
                    case Falling f: { int n = f.fallen; GoTo(v, f.at, 30f, () => x.dare == null || f.fallen > n); break; }
                    default:
                    {
                        var to = x.Targets().Where(o => o.There && !(o is Beast)).OrderBy(o => o is Sleepers.Stone s && !s.Awake ? 1 : 0).ThenBy(o => (o.Middle - v.player.transform.position).sqrMagnitude).FirstOrDefault();
                        if (to == null) { Wait(v, 0.1f); break; }
                        if (x.dare is Locked && (to.Middle - v.player.transform.position).magnitude > 7f) { x.arms.held = false; GoTo(v, to.Middle, 40f, () => x.dare == null || (to.Middle - v.player.transform.position).magnitude < 6.5f); break; }
                        LookAt(v, to.Middle);
                        last = $"{v.player.transform.position}, eye {v.Eye}, to {to.Middle}, round {to.Round}, aims at {x.arms.at}, heat {x.arms.heat:0.0}, pace {v.player.MaxSpeed:0.0}, camera {g.cam.transform.position} {g.cam.transform.forward}, aim {x.arms.aim}, drawn {x.arms.drawn}, blocked {string.Join(" ", Enumerable.Range(1, 8).Select(q => { var a = Vector3.Lerp(v.Eye, to.Middle, q / 8f); return $"{(v.site.Blocked(a, 0.02f) ? "x" : "-")}{a.y - v.site.HeightAt(a.x, a.z):0.0}"; }))}";
                        x.arms.held = !x.arms.tooHot;
                        // (Put away while it walked: a click takes it again.)
                        x.arms.pressed = !x.arms.drawn;
                        g.Step(Beat);
                        x.arms.held = false;
                        // (Something stands between: round it, right up to them.)
                        behind = x.arms.at == to || x.arms.at is Sleepers.Stone ? 0f : behind + Beat;
                        if (behind > 1.5f) { behind = 0f; float near = to.Round + 1.6f; GoTo(v, to.Middle, 6f, () => x.dare == null || !to.There || Vector3.ProjectOnPlane(to.Middle - v.player.transform.position, Vector3.up).magnitude < near, 1f, false); }
                        break;
                    }
                }
                t += Mathf.Max(0.01f, x.clock - was);
            }
            v.Eyes(false);
            if (x.dare == null && !g.space.dared.Contains(x.plan.Key) && last != null) Debug.Log("[Spork] dares:   " + last);
            return x.dare == null && g.space.dared.Contains(x.plan.Key);
        }

        [MenuItem("Spork/Check Dares")]
        public static void CheckDares() => DaresBetween(0, Dares.Many);
        public static void CheckDaresA() => DaresBetween(0, 3);
        public static void CheckDaresB() => DaresBetween(3, Dares.Many);
        static void DaresBetween(int from, int to)
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] dares: " + (ok ? "ok    " : "WRONG ") + what); }
            Beasts.tame = true;
            try
            {
                if (from == 0)
                {
                    // Who has one.
                    int worlds = 0, with = 0, wrong = 0;
                    var sorts = new int[Dares.Many];
                    foreach (var s in Stars.Of(3).all) foreach (var p in Stars.Of(3).Open(s.id).planets)
                    {
                        if (p.home) continue;
                        worlds++;
                        var d = Dares.Of(p);
                        if (d == null) continue;
                        with++;
                        sorts[(int)d]++;
                        if (d == Dares.Sort.Little && !p.Bears) wrong++;
                    }
                    Say(with > worlds * 0.65f && with < worlds * 0.85f && wrong == 0 && sorts.All(n => n > with / 20), $"{with} of {worlds} worlds have a challenge ({string.Join(", ", sorts.Select((n, i) => $"{n} {(Dares.Sort)i}"))})");
                }
                for (int k = from; k < to; k++)
                {
                    Dares.only = (Dares.Sort)k;
                    int won = 0, tries = 0, missing = 0;
                    var times = new List<string>();
                    for (int n = 0; n < 4; n++)
                    {
                        // (Kinds that bear life, and any landform.)
                        var p = Try(new[] { 4, 1, 13, 9, 2, 12, 14 }[(n + k) % 7], (n * 5 + k * 3) % 12, 2700 + n * 7 + k);
                        p.pull = Mathf.Max(p.pull, 0.3f);
                        if (!p.Bears) p.life = 0.5f;
                        var v = Outside(p, Pilot(n == 3 ? "none" : "arms"));
                        var x = v.explore;
                        if (x.light == null) { missing++; continue; }
                        tries++;
                        PutFeet(v, x.light.Value + Vector3.right * 6f);
                        Wait(v, 0.2f);
                        PutFeet(v, x.light.Value);
                        Wait(v, 0.1f);
                        if (x.dare == null) { Say(false, $"{Dares.Name(Dares.only.Value)}: stepping into the light does nothing"); continue; }
                        if (n == 0)
                        {
                            Say(v.game.hud.goal.text == x.dare.Goal && v.game.hud.Foot != null || x.dare is Echo, $"{Dares.Name(x.dare.sort)}: \"{x.dare.Goal}\", \"{x.dare.Way}\"");
                            // Lost first: by doing nothing, or the wrong thing.
                            float t = 0f;
                            Beasts.tame = false;
                            for (; t < 500f && x.dare != null; t += Beat)
                            {
                                if (x.dare is Echo e && !e.showing) PutFeet(v, e.at[(e.tune[e.step] + 1) % Echo.Stones]);
                                v.game.Step(Beat);
                            }
                            Beasts.tame = true;
                            Say(x.dare == null && !v.game.space.dared.Contains(p.Key), $"lost after {t:0} seconds: " + v.game.hud.events.Last);
                            Wait(v, 3f);
                            PutFeet(v, x.light.Value + Vector3.right * 8f);
                            Wait(v, 0.2f);
                            PutFeet(v, x.light.Value);
                            Wait(v, 0.1f);
                            Say(x.dare != null, "and it can be tried again");
                            if (x.dare == null) continue;
                        }
                        var d = x.dare;
                        float shells = v.game.space.shells;
                        // (A treasure on the way pays, too.)
                        int Treasures() => v.game.space.finds.Count(f => f % 16 >= 10);
                        int had = Treasures();
                        bool did = Play(v);
                        if (did) won++;
                        times.Add($"{d.clock:0} s{(d.time > 0f ? $" of {d.time:0}" : "")}{(did ? "" : $" LOST on {p.kind}, {p.form}: {d.lost} {d.Goal}")}");
                        if (n == 0) Say(did && v.game.space.shells == shells + Dares.Pays(d.sort) + (Treasures() - had) * Explore.TreasureShells, $"won: {v.game.hud.events.Last}");
                        Wait(v, 1f);
                        PutFeet(v, x.light.Value + Vector3.right * 8f);
                        Wait(v, 0.2f);
                        PutFeet(v, x.light.Value);
                        Wait(v, 0.2f);
                        if (n == 0) Say(x.dare == null && x.transform.Find(Dares.Name(d.sort)) == null, "it is won once and for all, and nothing of it is left");
                    }
                    Say(won == tries && tries >= 3 && missing <= 1, $"{Dares.Name(Dares.only.Value)} can be won on {won} of {tries} worlds: {string.Join(", ", times)}");
                }
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Dares.only = null;
            Beasts.tame = false;
            Debug.Log("[Spork] dares check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Pictures ----------

        /// Every world with life: its animals from near, each kind.
        public static void BeastPictures() => BeastPictures("beast", p => true, k => true);
        /// Those with their eyes on stalks, one of each sort.
        public static void StalkPictures()
        {
            var had = new HashSet<BeastKind.Way> { BeastKind.Way.Crawls };
            BeastPictures("stalk", p => BeastKinds.Of(p).Exists(k => k.Stalks && !had.Contains(k.way)), k => k.Stalks && had.Add(k.way));
        }
        static void BeastPictures(string name, System.Func<PlanetPlan, bool> wanted, System.Func<BeastKind, bool> shown)
        {
            Beasts.tame = true;
            int k = 0;
            foreach (int kind in new[] { 4, 1, 13, 9, 0, 12, 14, 2 })
            {
                PlanetPlan p = null;
                for (int n = 0; n < 40 && (p == null || !p.Bears || !wanted(p)); n++) p = Try(kind, (kind * 5 + n) % 12, 2300 + kind * 11 + n);
                if (!p.Bears || !wanted(p)) continue;
                var v = Outside(p);
                foreach (var one in v.explore.beasts.kinds)
                {
                    if (!shown(one)) continue;
                    var b = v.explore.beasts.all.First(o => o.kind == one);
                    // Before it, a little to its side, with the light.
                    var c = v.game.cam;
                    v.player.gameObject.SetActive(false);
                    float far = Mathf.Max(b.high, b.body.Length * b.size) * 1.9f + 1f;
                    float best = -1f; Vector3 spot = default;
                    for (int a = 0; a < 360; a += 20) { var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward; var at = b.At + d * far; at.y = Mathf.Max(v.site.HeightAt(at.x, at.z) + 0.6f, b.Middle.y + far * 0.06f); float free = 0f; for (float t = 0.1f; t < 1f; t += 0.1f) if (!v.site.Blocked(Vector3.Lerp(at, b.Middle, t), 0.1f)) free += 1f; free += Vector3.Dot(d, b.way) + Vector3.Dot(d, -v.game.system.sunlight.transform.forward) * 0.8f; if (free > best) (best, spot) = (free, at); }
                    c.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(b.Middle - spot));
                    for (int i = 0; i < 4; i++) v.explore.beasts.Step(Beat, spot, null);
                    c.transform.rotation = Quaternion.LookRotation(b.Middle - spot);
                    Shot(v.game, $"{name}-{k:00}");
                    Debug.Log($"[Spork] beast {k}: {one.name}, {one.About}, {one.size:0.0} on {p.kind}, {b.high:0.0} m high");
                    k++;
                }
            }
            Beasts.tame = false;
        }

        /// The challenges, the scanner, the weapons and the book.
        public static void DarePictures()
        {
            Beasts.tame = true;
            for (int k = 0; k < Dares.Many; k++)
            {
                Dares.only = (Dares.Sort)k;
                var p = Try(new[] { 4, 1, 13, 9, 2, 12, 11 }[k], new[] { 5, 11, 6, 5, 11, 4, 5 }[k], 2700 + k);
                if (!p.Bears && k == 2) p.life = 0.5f;
                var v = Outside(p);
                var x = v.explore;
                var g = v.game;
                var l = x.light.Value;
                var side = Vector3.Cross(Vector3.up, l.normalized);
                void See(Vector3 from, Vector3 to, string name, bool hud = true)
                {
                    PutFeet(v, from);
                    var d = Quaternion.LookRotation(to - from).eulerAngles;
                    (v.cam.yaw, v.cam.pitch, v.cam.distance) = (d.y, 9f, 2.4f);
                    v.player.transform.rotation = Quaternion.Euler(0f, d.y, 0f);
                    for (int i = 0; i < 14; i++) { v.cam.Snap(); g.Step(Beat); }
                    Shot(g, name, hud);
                }
                if (k < 2) See(l - l.normalized * 15f, l, $"dare-{k}-light");
                PutFeet(v, l);
                Wait(v, 0.2f);
                switch (x.dare)
                {
                    case Race r: See(l, r.rings[1].at, "dare-0"); break;
                    case Shards s: See(l, s.left[0].at, "dare-1"); break;
                    case Little t: See(t.little.At + (t.little.At - t.mother.At).normalized * 0.1f + side * 3f, t.little.At, "dare-2"); Wait(v, 1f); See(t.mother.At - (t.mother.At - v.player.transform.position).normalized * (t.mother.radius + 14f), t.mother.At, "dare-2b"); break;
                    case Echo e: PutFeet(v, l - l.normalized * 10f); while (!e.showing || x.dare.clock < 1.7f) g.Step(Beat); See(l - l.normalized * 11f, l, "dare-3"); break;
                    case Falling f: Wait(v, 1.2f); See(v.player.transform.position, f.at, "dare-4"); break;
                    case Locked o: { var u = o.lumps[0]; var from = u.at - (u.at - l).normalized * 7f; See(from, u.at, "dare-5"); LookAt(v, u.Middle); x.arms.held = true; for (int i = 0; i < 24; i++) { x.arms.held = true; g.Step(Beat); } Shot(g, "dare-5b", true); v.Eyes(false); break; }
                    case Sleepers s: { Wait(v, 6f); var u = s.stones.Where(q => !q.gone).OrderBy(q => (q.at - v.player.transform.position).sqrMagnitude).First(); See(l, u.at, "dare-6"); break; }
                }
            }
            Dares.only = null;
        }

        /// The scanner, the weapons and the book.
        public static void WeaponPictures()
        {
            Beasts.tame = true;
            {
                var p = Try(13, 5, 2300);
                p.wonder = Wonder.Ruins;
                var v = Outside(p);
                var g = v.game;
                var b = v.explore.beasts.all.First(o => o.kind.size > 2f);
                PutFeet(v, b.At + (Vector3.zero - b.At).normalized * 22f);
                v.cam.yaw = Quaternion.LookRotation(b.At - v.player.transform.position).eulerAngles.y;
                (v.cam.pitch, v.cam.distance) = (10f, 2.2f);
                v.cam.Snap();
                Wait(v, 0.4f);
                v.explore.scanPressed = true;
                Wait(v, 0.33f);
                Shot(g, "scan-0", true);
                Wait(v, 1.4f);
                Shot(g, "scan-1", true);
                foreach (int n in Finds.On(p)) if (!g.space.finds.Contains(Finds.Key(p, n)) && n != 11) g.space.finds.Add(Finds.Key(p, n));
                for (int i = 0; i < 5; i++) g.space.dared.Add(9000 + i);
                for (int i = 0; i < 4; i++)
                {
                    v.explore.arms.Take((Weapon)i);
                    var near = v.explore.beasts.all.Where(o => !o.Flies && !o.kind.Giant).OrderBy(o => (o.At - v.player.transform.position).sqrMagnitude).First();
                    PutFeet(v, near.At + (Vector3.zero - near.At).normalized * 8f);
                    v.cam.yaw = Quaternion.LookRotation(near.At - v.player.transform.position).eulerAngles.y;
                    v.cam.Snap();
                    for (int t = 0; t < (i == 1 ? 26 : 16); t++) { v.explore.arms.held = i != 2 || t > 11; g.Step(Beat); }
                    Shot(g, "weapon-" + i, true);
                }
                v.explore.arms.held = false;
                v.Eyes(true);
                v.explore.arms.Take(Weapon.Drum);
                Wait(v, 0.7f);
                Shot(g, "weapon-eyes", true);
                g.book.Open();
                for (int i = 0; i < 16; i++) g.Step(Beat);
                g.hud.canvas.enabled = false;
                g.cam.aspect = 16f / 9f;
                UiKit.CaptureWith(g.book.canvas, g.cam);
                Canvas.ForceUpdateCanvases();
                g.book.Step();
                Canvas.ForceUpdateCanvases();
                for (int i = 0; i < 2; i++) Render(g.cam, System.IO.Path.GetFullPath("Logs/previews/book.png"), 1920, 1080);
            }
            Beasts.tame = false;
        }
    }
}

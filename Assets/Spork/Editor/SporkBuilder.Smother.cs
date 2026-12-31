using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.Gameplay;
using Spork.SpaceStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The space stage: the checks and pictures of the Smother.
    public static partial class SporkBuilder
    {
        /// The same screen, but with the stars, the peoples and the Smother of another game.
        static void OtherGame(SpaceStageGame g, int seed)
        {
            g.space.seed = seed;
            (g.space.smother, g.space.bonds, g.space.changed, g.space.engine, g.space.shells) = (new SmotherSave(), new List<SpaceSave.Bond>(), new List<Change>(), 0, 0f);
            g.stars = Stars.Of(seed);
            g.peoples = new Peoples(g.stars, new List<CreatureDesign>());
            g.worlds = new Worlds(g);
            g.worlds.Begin();
            g.smother = new Smother(g);
            g.smother.Begin();
        }
        static void Pass(SpaceStageGame g, float secs) { for (float t = 0f; t < secs; t += 2f) g.smother.Step(2f); }

        /// Check: in a hundred games it begins across from your home, spreads along its strands and never too fast; cut off it withers; it can always be
        /// wiped out; and it is saved.
        [MenuItem("Spork/Check Smother")]
        public static void CheckSmother()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] smother: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenSpaceStage();
                g.hud.lessons.End();
                g.space.step = (int)SpaceHud.Goal.Free;
                int across = 0, alone = 0, tied = 0, pray = 0, home = 0, storms = 0, small = 999, big = 0, grew = 0, won = 0, most = 0, fewest = 999, longest = 0, near = 0, stuck = 0, posted = 0, kept = 0, late = 0;
                float far = 0f;
                const int games = 100;
                var spare = new List<int>();
                for (int n = 0; n < games; n++)
                {
                    OtherGame(g, 11 + n * 97);
                    var s = g.smother;
                    var h = g.stars.all[0].at;
                    // (On the other side of the middle, and farther off than nine of ten others.)
                    if (Vector3.Dot(s.HeartStar.at, h) < 0f && g.stars.all.Count(x => (x.at - h).sqrMagnitude > (s.HeartStar.at - h).sqrMagnitude) < Stars.Many / 6) across++; else Debug.Log($"[Spork] smother:       game {n}: {(s.HeartStar.at - h).magnitude:0} light years off, {g.stars.all.Count(x => (x.at - h).sqrMagnitude > (s.HeartStar.at - h).sqrMagnitude)} of {Stars.Many} are farther");
                    if (s.HeartStar.people < 0) alone++;
                    if (s.Holds.Count(x => x.worship) >= Smother.Worshippers) pray++;
                    (small, big) = (Mathf.Min(small, s.Count), Mathf.Max(big, s.Count));
                    int first = s.Count;
                    // Its two guards: each on a world of its own where nobody lives, and both feed the heart.
                    var guards = s.Guarding.ToList();
                    if (guards.Count == 2 && guards[0].kind != guards[1].kind && guards.All(o => o.key / 8 != 0 && o.key / 8 != s.Heart / 8 && s.Of(o.key).Size == Smother.Sizes && s.Strands.Any(q => q.Has(o.key) && q.Has(s.Heart)) && g.worlds.Plan(o.key) is PlanetPlan w && w.guard == o.kind && w.people < 0 && w.kind != PlanetKind.Storm) && guards[0].key / 8 != guards[1].key / 8) posted++;
                    foreach (var o in guards) far = Mathf.Max(far, (g.stars.all[o.key / 8].at - s.HeartStar.at).magnitude);
                    if (!(s.Next() is Hold first_) || s.GuardOf(first_.key) == 0) late++;
                    // Two hours in which nobody does anything.
                    Pass(g, 7200f);
                    if (s.Count > first + 20 && s.Count <= Smother.Most) grew++;
                    if (s.Holds.All(x => x.linked && s.TiesOf(x.key) > 0) && s.Holds.All(x => s.TiesOf(x.key) <= (x.key == s.Heart ? Smother.HeartTies : Smother.Ties))) tied++;
                    if (!s.Holds.Any(x => x.key < 8)) home++;
                    if (!s.Holds.Any(x => g.worlds.Plan(x.key).kind == PlanetKind.Storm)) storms++;
                    // Then somebody with the best engine, who frees one every four minutes.
                    g.space.engine = Harbor.Best;
                    int freed = 0;
                    while (!s.Beaten && freed < 150) { Pass(g, 240f); var next = s.Next(); if (next == null || next.key == s.Heart && s.Guarding.Any()) { stuck++; break; } s.Free(g.worlds.Plan(next.key)); freed++; }
                    if (s.Beaten) won++;
                    if (guards.All(o => s.GuardOf(o.key) == 0)) kept++;
                    (fewest, longest) = (Mathf.Min(fewest, freed), Mathf.Max(longest, freed));
                    spare.Add(freed);
                    Pass(g, 160f);
                    if (s.Count == 0 && s.Strands.Count == 0 && g.stars.all.SelectMany(x => x.planets).All(p => p.felt == 0)) near++;
                    most = Mathf.Max(most, s.Count);
                }
                Say(across == games, $"in {across} of {games} games it begins on the far side of the stars");
                Say(alone == games, $"where nobody lives ({alone})");
                Say(pray == games, $"three peoples and more pray to it from the beginning ({pray}); {small} to {big} worlds are under it");
                Say(posted == games, $"two guards near it, on worlds where nobody lives, at most {far:0} light years away, and both feed it ({posted})");
                Say(late == games && kept == games, $"neither is ever the first world to go to, and both are beaten before the heart ({late}, {kept})");
                Say(grew == games, $"left alone it takes more and more, and never more than {Smother.Most} ({grew})");
                Say(tied == games, $"each of them hangs on a strand, all on the heart, none has more than {Smother.Ties}, and the heart {Smother.HeartTies} ({tied})");
                Say(home == games && storms == games, $"your home it never takes, nor worlds without ground ({home}, {storms})");
                Say(won == games && stuck == 0, $"it can always be wiped out: after {fewest} to {longest} worlds, {spare.Average():0} on the average ({won})");
                Say(near == games, $"then all of it dies ({near})");
                float farthest = Stars.Engines[Harbor.Best];
                Say(g.stars.Group(0, farthest).Count == Stars.Many, $"the best engine takes you to every star, leap by leap ({g.stars.Group(0, farthest).Count} of {Stars.Many})");

                // One strand, cut: whatever hangs on it withers.
                OtherGame(g, 4711);
                var m = g.smother;
                g.space.engine = Harbor.Best;
                Pass(g, 3000f);
                Hold Cut() => m.Holds.Where(x => x.key != m.Heart).OrderByDescending(x => m.TiesOf(x.key)).First();
                int before = m.Count;
                var worlds = Cut();
                float shells = g.space.shells;
                int pays = Smother.Pays[worlds.Size] + (m.GuardOf(worlds.key) > 0 ? Smother.GuardPays : 0), ties = m.TiesOf(worlds.key);
                m.Free(g.worlds.Plan(worlds.key));
                Say(m.Of(worlds.key) == null && m.TiesOf(worlds.key) == 0 && g.space.shells == shells + pays && g.worlds.Plan(worlds.key).felt == 0, $"a world with {ties} strands is free, they are gone, and it brings {pays} shells");
                for (int i = 0; i < 12 && m.Holds.All(x => x.linked); i++) m.Free(g.worlds.Plan(Cut().key));
                var off = m.Holds.FirstOrDefault(x => !x.linked);
                int size = off?.Size ?? 0;
                Say(off != null, $"what no longer hangs on its heart is cut off ({m.Holds.Count(x => !x.linked)})");
                if (off != null)
                {
                    g.space.smother.next = 99999f;
                    Pass(g, Smother.After[Smother.Sizes - 1] / 1.3f + 30f);
                    Say(m.Of(off.key) == null, $"it withers by itself, from size {size} to nothing in {Smother.After[size - 1] / 1.3f / 60f:0} minutes");
                }
                // The heart: only when no strand feeds it.
                Say(m.Closed == (m.TiesOf(m.Heart) > 0), $"strands that feed its heart: {m.TiesOf(m.Heart)}");

                // Its guards: as long as one of them is there, the heart is shut.
                OtherGame(g, 815);
                m = g.smother;
                var two = m.Guarding.ToList();
                bool shut = m.Closed;
                shells = g.space.shells;
                m.Free(g.worlds.Plan(two[0].key));
                Say(shut && m.Closed && m.Guarding.Count() == 1 && g.space.shells - shells >= Smother.GuardPays && g.worlds.Plan(two[0].key).guard == 0, $"one guard is beaten: the heart is still shut, and it brings {g.space.shells - shells} shells");
                // A game that was saved before there were guards gets them; and beaten ones never come back.
                m.Begin();
                Say(m.Guarding.Count() == 1 && m.Guarding.First().key == two[1].key, "loaded again, the beaten one stays beaten");
                g.space.smother.guards.Clear();
                m.Begin();
                Say(m.Guarding.Count() == 2 && m.Closed && m.Guarding.All(o => m.Of(o.key).linked), "an older game gets both guards");

                // Its worlds in the saved game.
                g = OpenSpaceStage();
                g.hud.lessons.End();
                var made = JsonUtility.FromJson<SpaceSave>(JsonUtility.ToJson(g.space));
                var again = SpaceSave.Of(new SaveData { space = made });
                Say(again.smother.holds.Count == g.smother.Count && again.smother.strands.Count == g.smother.Strands.Count && again.smother.heart == g.smother.Heart, "it is saved, with its strands");
                // Odd ones.
                g.space.smother = new SmotherSave { heart = 77777, holds = { null, new Hold { key = -4 }, new Hold { key = 99999 } }, strands = { null, new Strand { a = 3, b = 3 } }, guards = { null, new Guard { kind = 7, key = 12 }, new Guard { kind = 1, key = -3 } } };
                g.smother.Begin();
                Say(g.smother.Count >= Smother.AtFirst && g.smother.Holds.All(x => x.linked), "a game with nonsense in it begins it anew");

                // What one hears and reads.
                var trial = g.smother.Try(3);
                Say(trial != null && g.worlds.Plan(trial.key).felt == 3 && g.system.star.planets.Any(p => p.felt == 3), "typing \"felt\" in a trial game: " + g.worlds.Plan(trial.key).name + " is taken");
                g.space.step = (int)SpaceHud.Goal.Burn;
                Fly(g, 0.2f);
                Say(g.hud.Target != null && g.hud.Target.felt == 3, $"{g.hud.goal.text}: {g.hud.goalWay.text} ({g.hud.main.text})");
                g.map.Open();
                Say(g.map.note.text.Contains("Main goal"), g.map.note.text);
                g.map.Choose(g.smother.HeartStar);
                Say(g.map.folk.text.Contains("heart"), g.map.folk.text);
                foreach (var o in g.smother.Guarding.ToList()) { g.map.Choose(g.stars.all[o.key / 8]); Say(g.map.folk.text.Contains(Smother.GuardName(o.kind)), g.map.folk.text); }
                g.map.Close();
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] smother check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Its network on the map, and its strands in space.
        public static void SmotherPictures()
        {
            var g = OpenSpaceStage();
            g.hud.lessons.End();
            g.space.engine = 2;
            g.space.step = (int)SpaceHud.Goal.Burn;
            void Map(string name, Star on, float high)
            {
                g.map.Open();
                if (on != null) g.map.Choose(on);
                (g.map.wantMiddle, g.map.wantHigh) = (on == null ? Vector2.zero : StarMap.Flat(on.at), high);
                (g.map.middle, g.map.high) = (g.map.wantMiddle, high);
                g.map.Step(0f);
                g.map.canvas.enabled = true;
                UiKit.CaptureWith(g.map.canvas, g.cam);
                Canvas.ForceUpdateCanvases();
                g.map.Step(0f);
                bool hud = g.hud.canvas.enabled;
                g.hud.canvas.enabled = false;
                string dir = Path.GetFullPath("Logs/previews");
                Directory.CreateDirectory(dir);
                for (int i = 0; i < 2; i++) Render(g.cam, Path.Combine(dir, name + ".png"), 1920, 1080);
                g.hud.canvas.enabled = hud;
                g.map.Close();
            }
            Map("smother-map-0-begin", null, StarMap.Most);
            for (int i = 0; i < 4200; i++) g.smother.Step(1f);
            Map("smother-map-1-later", null, StarMap.Most);
            Map("smother-map-2-heart", g.smother.HeartStar, 70f);
            // A star with two worlds and more under it.
            void Look(string name, PlanetPlan p, Vector3 side, float far, bool hud = false)
            {
                var at = p.at + side.normalized * p.radius * far;
                PutShip(g, at, p.at + Vector3.Cross(side, Vector3.up).normalized * p.radius * 0.6f, Vector3.up);
                Fly(g, 0.1f);
                Shot(g, name, hud);
            }
            Vector3 Lit(PlanetPlan p, float side) => -p.at.normalized + Vector3.Cross(p.at.normalized, Vector3.up) * side + Vector3.up * 0.25f;
            g.ArriveAt(g.stars.all.Where(s => s.people < 0 && s.id > 0 && g.stars.Open(s.id).planets.Count(p => p.kind != PlanetKind.Storm) >= 3).OrderBy(s => (s.at - g.stars.all[0].at).sqrMagnitude).First().id);
            var all = g.system.star.planets.Where(p => p.kind != PlanetKind.Storm).ToList();
            foreach (var h in g.smother.At(g.system.star).ToList()) g.smother.Free(g.worlds.Plan(h.key));
            for (int size = 1; size <= Smother.Sizes; size++) { g.smother.Take(all[0], size); Fly(g, 0.05f); Look("smother-world-" + size, all[0], Lit(all[0], 0.7f), 3.1f); }
            Look("smother-world-night", all[0], Lit(all[0], 1f) + all[0].at.normalized * 1.5f, 3f);
            g.space.smother.strands.Add(new Strand { a = all[0].Key, b = all[1].Key });
            g.smother.Take(all[1], 4);
            Look("smother-strand-0", all[0], (all[0].at - all[1].at).normalized + Vector3.up * 0.5f + Vector3.Cross(all[0].at - all[1].at, Vector3.up).normalized * 0.8f, 5f, true);
            var d = all[1].at - all[0].at;
            var side_ = Vector3.Cross(d, Vector3.up).normalized;
            PutShip(g, (all[0].at + all[1].at) * 0.5f + side_ * d.magnitude * 0.8f + Vector3.up * d.magnitude * 0.25f, (all[0].at + all[1].at) * 0.5f, Vector3.up);
            Fly(g, 0.1f);
            Shot(g, "smother-strand-1", false);
            g.ArriveAt(g.smother.HeartStar.id);
            var core = g.worlds.Plan(g.smother.Heart);
            Look("smother-heart", core, Lit(core, 0.8f), 3.4f, true);
            Look("smother-heart-far", core, Lit(core, 0.9f) + Vector3.up * 0.3f, 8f);
        }

        // ---------- On foot ----------

        /// The game stands on a world that the Smother holds, and that has grown so far there.
        static Visit Taken(PlanetPlan p, int size, bool heart = false, CreatureDesign who = null, int guard = 0)
        {
            var g = OpenSpaceStage(null, who ?? Pilot("arms"));
            g.space.step = (int)SpaceHud.Goal.Heart;
            SetDown(g, p, false);
            if (heart) g.space.smother = new SmotherSave { heart = p.Key, freed = 5, holds = { new Hold { key = p.Key, grown = 9999f } }, guards = { new Guard { kind = 1, key = p.Key, beaten = true }, new Guard { kind = 2, key = p.Key, beaten = true } } };
            if (heart) g.smother.Begin(); else { var h = g.smother.Take(p, size); if (guard > 0) g.smother.Post(h, guard); }
            g.strands.Look();
            var v = Down(g, p);
            Visit.atOnce = false;
            for (int i = 0; i < 20; i++) g.Step(Beat);
            return v;
        }
        /// Goes near that part, and holds the lance on it until it is out (or you sink down). So many seconds.
        static float Burn(Visit v, SmotherGround.Part p, float most = 120f)
        {
            var g = v.game;
            var x = v.explore;
            float t = 0f;
            GoTo(v, p.at, 90f, () => x.faint > 0f || (p.at - v.player.transform.position).magnitude < p.r + 8f, 0.9f);
            if (!x.arms.drawn) x.arms.Take(Weapon.Lance);
            for (; t < most && p.health > 0f && x.faint <= 0f && g.visit != null; t += Beat)
            {
                // (Whoever bites comes first.)
                var near = x.beasts.all.Where(b => b.There && b.kind.fierce && (b.At - v.player.transform.position).magnitude < 9f).OrderBy(b => (b.At - v.player.transform.position).sqrMagnitude).FirstOrDefault();
                LookAt(v, near != null ? near.Middle : p.Middle);
                x.arms.held = true;
                var from = near != null ? near.At : (Vector3?)null;
                if (from is Vector3 f)
                {
                    // It walks backward from them.
                    var away = v.player.transform.position - f;
                    away.y = 0f;
                    var to = v.site.Move(v.player.transform.position, v.player.transform.position + away.normalized * v.player.MaxSpeed * 0.6f * Beat, 0.4f, false);
                    if ((to - p.at).magnitude < p.r + 13f) PutFeet(v, to);
                }
                else if ((p.at - v.player.transform.position).magnitude > p.r + 9f) { x.arms.held = false; GoTo(v, p.at, 1f, () => (p.at - v.player.transform.position).magnitude < p.r + 8f, 0.9f); }
                g.Step(Beat);
            }
            x.arms.held = false;
            return t;
        }

        /// Check: every world it holds has its knot and roots where one can walk to them; animals are its own there from the third size on; the knot is shut until
        /// its roots are burnt; the wardens stand up; freed, all is itself again; and the heart can be put out only when no strand feeds it.
        [MenuItem("Spork/Check Smother Ground")]
        public static void CheckSmotherGround()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] smother ground: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                // Every size, on ground of every sort.
                Beasts.tame = true;
                int good = 0, reached = 0, tall = 0, free = 0, all = 0, lives = 0, taken = 0;
                float worst = 0f;
                for (int i = 0; i < 18; i++)
                {
                    int size = 1 + i % 5;
                    if (i % PlanetPlan.Kinds == (int)PlanetKind.Storm) continue;
                    var p = Try(i, (i * 5 + 2) % 12, 6100 + i);
                    var v = Taken(p, size);
                    var s = v.explore.smother;
                    all++;
                    if (s != null && s.knot != null && s.roots.Count == new[] { 0, 0, 1, 2, 3, 3 }[size]) good++; else Debug.Log($"[Spork] smother ground:       {p.kind} {p.form}, size {size}: {(s == null ? "nothing" : s.roots.Count + " roots")}");
                    if (s == null) continue;
                    var ways = new Paths(v.site.land, v.player.transform.position);
                    if (s.roots.Append(s.knot).All(o => ways.Way(o.at).Count > 0)) reached++;
                    float far = (s.knot.at - v.player.transform.position).magnitude;
                    worst = Mathf.Max(worst, far);
                    if ((s.knot.at - Vector3.zero).magnitude > 21f && s.roots.All(o => o.at.magnitude > 20f)) free++;
                    if (s.wardens.Count == 0) tall++;
                    if (!p.Bears) continue;
                    lives++;
                    if (v.explore.beasts.all.Count > 0 && v.explore.beasts.all.All(b => b.kind.felt == size >= 3 && (size < 3 || b.kind.fierce && b.kind.number < 0))) taken++;
                }
                Say(good == all, $"on {good} of {all} worlds the knot stands, with as many roots as it should have");
                Say(reached == all && free == all, $"one can walk to all of them ({reached}), and none stands at your ship ({free}); the farthest knot is {worst:0} m away");
                Say(tall == all, "nobody of its own shows until one comes near");
                Say(taken == lives && lives > 4, $"from the third size on the animals are its own, and only then ({taken} of {lives})");

                // Free one, with everything that bites.
                Beasts.tame = false;
                PlanetPlan w = null;
                for (int n = 0; n < 40 && (w == null || !w.Bears); n++) w = Try(4, 5, 6200 + n);
                {
                    var v = Taken(w, 3);
                    var g = v.game;
                    var x = v.explore;
                    var s = x.smother;
                    Say(g.hud.goal.text.StartsWith("Free ") && g.hud.goalWay.text.Contains("0 of 2") && g.hud.Foot != null, $"{g.hud.goal.text}: {g.hud.goalWay.text}");
                    float had = s.knot.health;
                    s.knot.Hit(5f, x.You, Weapon.Lance);
                    Say(s.knot.health == had, "the knot is shut: " + g.hud.events.Last);
                    int fell = 0;
                    float secs = 0f, shells = g.space.shells;
                    for (int i = 0; i < 9 && s.Next != null && g.visit != null; i++)
                    {
                        var next = s.Next;
                        secs += Burn(v, next);
                        if (x.faint > 0f) { fell++; Wait(v, 2.5f); }
                        if (next.health > 0f && i > 6) break;
                        Debug.Log($"[Spork] smother ground:       {(next.root ? "root" : "knot")}: {Mathf.Max(0f, next.health):0.0} left after {secs:0} seconds of shooting, health {v.player.health:0%}, wardens {s.wardens.Count}, fallen {fell}. {g.hud.goalWay.text}");
                    }
                    Say(s.done, $"roots and knot are burnt in {secs:0} seconds, with {s.wardens.Count} wardens, and one sank down {fell} times");
                    Say(s.wardens.Count >= 3, "wardens stood up");
                    Say(w.felt == 0 && g.smother.Of(w) == null && g.space.shells >= shells + Smother.Pays[3], "the world is free: " + g.hud.events.Last);
                    Wait(v, 7f);
                    Say(Settle(g) && v.explore != x && v.explore.smother == null, "the felt draws back, mist comes, and it is gone");
                    Say(v.explore.beasts.all.Count > 0 && v.explore.beasts.all.All(b => !b.kind.felt), "the animals are themselves again");
                    Say(!g.hud.goal.text.StartsWith("Free "), "and then: " + g.hud.goal.text + ". " + g.hud.goalWay.text);
                }

                // Its heart.
                {
                    Beasts.tame = true;
                    var v = Taken(Try(1, 5, 6301), 5, true);
                    var g = v.game;
                    var x = v.explore;
                    var s = x.smother;
                    Say(s.heart && !s.Closed, $"{g.hud.goal.text}: {g.hud.goalWay.text}");
                    // (With one more world and a strand it is shut.)
                    int other = 8 * 40;
                    g.space.smother.holds.Add(new Hold { key = other, grown = 9999f });
                    g.space.smother.strands.Add(new Strand { a = x.plan.Key, b = other });
                    g.Step(0.02f);
                    foreach (var r in s.roots) r.Hit(99f, x.You, Weapon.Lance);
                    s.knot.Hit(99f, x.You, Weapon.Lance);
                    Say(s.Closed && s.knot.health > 0f && g.hud.goalWay.text.Contains("strand"), "a strand feeds it: " + g.hud.goalWay.text);
                    g.space.smother.strands.Clear();
                    g.Step(0.02f);
                    foreach (var r in s.roots) if (r.health > 0f) r.Hit(99f, x.You, Weapon.Lance);
                    float t = 0f, near = 0f;
                    GoTo(v, s.knot.at, 90f, () => (s.knot.at - v.player.transform.position).magnitude < s.knot.r + 8f);
                    near = SpaceSounds.HeartLoud(g.sounds.heartFar);
                    x.arms.Take(Weapon.Lance);
                    for (int i = 0; i < 4 && !s.done; i++) t += Duel(v, 200f);
                    x.arms.held = false;
                    Say(s.done && g.smother.Beaten, $"its heart is out after {t:0} seconds ({Mathf.Max(0f, s.knot.health):0} of {s.knot.most:0} left); {s.wardens.Count} wardens came");
                    Say(near > 0.5f, $"near it, its beat is loud ({near:0%})");
                    bool plays = g.sounds.ending;
                    for (int i = 0; i < 1000; i++) g.sounds.Step(1f);
                    Say(plays && !g.sounds.ending, "the ending is played, once");
                    Wait(v, 12f);
                    Say(Settle(g) && g.smother.Count == 0 && g.hud.At == SpaceHud.Goal.Free, $"all of it dies, and then: {g.hud.goal.text} (it holds {g.smother.Count}, {g.hud.At}, visit {g.visit?.part}, renewing {g.visit?.Renewing}, faint {g.visit?.explore.faint})");
                }
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Beasts.tame = false;
            Debug.Log("[Spork] smother ground check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Those who live there ----------

        /// Check: whoever prays to it is a smombie, in space and on foot; the others are afraid, ask for help, join you, and come along; freed, they are your friends.
        [MenuItem("Spork/Check Smother Peoples")]
        public static void CheckSmotherPeoples()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] smother peoples: " + (ok ? "ok    " : "WRONG ") + what); }
            void Talk(SpaceStageGame g, string with) => Answer(g, with);
            Visit Land(SpaceStageGame g, PlanetPlan p) { var v = Down(g, p); Visit.atOnce = false; for (int i = 0; i < 20 && g.visit != null; i++) g.Step(Beat); return v; }
            Beasts.tame = true;
            try
            {
                // Those who are afraid.
                var g = OpenSpaceStage(null, Pilot("arms"));
                g.space.step = (int)SpaceHud.Goal.Ally;
                var p = AtTheirs(g, q => q.temper == Temper.Friendly);
                g.space.shells = 5000f;
                Fly(g, 0.2f);
                Say(g.hud.goal.text.Contains("against the Smother"), $"{g.hud.goal.text}: {g.hud.goalWay.text}");
                g.talk.Open(p, false);
                g.Step(0.02f);
                Talk(g, "Greet them");
                if (!g.talk.choices.Exists(c => c.label.Contains("Join us"))) Talk(g, "gift");
                Say(g.talk.choices.Count <= 4 && g.talk.choices.Exists(c => c.label.Contains("Join us")), $"\"{g.talk.words}\": " + string.Join(" | ", g.talk.choices.Select(c => c.label)));
                Talk(g, "Join us");
                Say(g.smother.Allies == 1 && g.hud.At > SpaceHud.Goal.Ally, $"\"{g.talk.words}\" {g.hud.events.Last}");
                Say(!g.talk.choices.Exists(c => c.label.Contains("Join us")), "and one asks them only once");
                g.talk.Close();
                Say(SpaceSave.Of(new SaveData { space = JsonUtility.FromJson<SpaceSave>(JsonUtility.ToJson(g.space)) }).Sworn(p), "it is saved");

                // Its world is taken: they ask for help, one may land, nobody walks in the town, and their fighter comes along.
                var other = g.peoples.all.First(q => q != p && q.temper == Temper.Careful);
                g.ArriveAt(g.peoples.Nearest(other, g.stars.all[0]).id);
                var world = g.stars.WorldOf(g.system.star);
                g.space.With(other).met = true;
                g.smother.Take(world, 4);
                g.skies.Again();
                g.talk.Open(other, false);
                Say(g.talk.words.Contains("Smother"), $"\"{g.talk.words}\"");
                g.talk.Close();
                Say(g.skies.here == other && !g.skies.fighting && g.MayLand(world), "they are still themselves, and let one land");
                var v = Land(g, world);
                Say(v.explore.town != null && v.explore.town.folk.Count == 0 && v.explore.smother.smombies.Count == 0, "nobody walks in their town");
                Say(v.explore.smother.Allies == 1, "a fighter comes along: " + g.hud.events.Last);
                {
                    var s = v.explore.smother;
                    var root = s.roots[0];
                    float had = root.health;
                    GoTo(v, root.at, 90f, () => (root.at - v.player.transform.position).magnitude < 9f);
                    Wait(v, 8f);
                    Say(root.health < had - 1f, $"and burns the root by themselves ({had:0} to {Mathf.Max(0f, root.health):0} in 8 seconds)");
                    foreach (var r in s.roots) r.Hit(99f, v.explore.You, Weapon.Lance);
                    s.knot.Hit(99f, v.explore.You, Weapon.Lance);
                    Wait(v, 7f);
                    bool settled = Settle(g);
                    Say(settled && v.explore.town.folk.Count == Village.Folk && g.space.Mood(other) >= SpaceSave.Friend, $"free: they are home again ({v.explore.town.folk.Count}), and your friends ({g.space.Mood(other):0}; {world.felt}, settled {settled}, visit {g.visit?.part}, faint {g.visit?.explore.faint}, talk {g.talk.On}, empty {SmotherGround.Empty(v.site.plan)})");
                }

                // Those who pray.
                g = OpenSpaceStage(null, Pilot("arms"));
                g.hud.lessons.End();
                g.space.step = (int)SpaceHud.Goal.Heart;
                var pray = g.smother.Holds.First(h => h.worship);
                var home = g.worlds.Plan(pray.key);
                var who = g.peoples.Of(home);
                g.ArriveAt(home.star);
                Say(g.skies.here != null && g.skies.here.number == Smother.SmombieNumber && home.felt == Smother.Sizes, $"{who.Those} pray to it");
                PutShip(g, home.at - home.at.normalized * (home.radius + 1500f), home.at, Vector3.up);
                Wait(g, 30f, () => g.skies.fighting);
                Say(g.skies.fighting, "their ships come: " + g.hud.events.Last);
                Say(g.Speaker == null, "and nobody can talk to them");
                { float t = 0f; for (; t < 240f && g.skies.fighting && g.skies.tow <= 0f; t += 0.025f) { g.flight.LetGo(); Chase(g); g.Step(0.025f); }
                Say(!g.skies.fighting && g.skies.tow <= 0f && g.space.bands == 0, $"beaten in {t:0} seconds: {g.hud.events.Last}"); }
                v = Land(g, home);
                var z = v.explore.smother;
                Say(z.smombies.Count >= 7 && z.smombies.All(b => b.kind.fierce && b.body.design.felted) && v.explore.town.folk.Count == 0, $"on their world {z.smombies.Count} smombies walk about");
                Say(z.smombies.All(b => b.speed < v.player.MaxSpeed * 0.8f), $"they are slow ({z.smombies.Max(b => b.speed):0.0} m a second; you: {v.player.MaxSpeed:0.0})");
                Say(z.smombies.All(b => Mathf.Abs(b.high / who.plan.tall - 0.85f) < 0.45f), $"as tall as {who.Those} are ({z.smombies.Min(b => b.high):0.0} to {z.smombies.Max(b => b.high):0.0} m)");
                foreach (var r in z.roots) r.Hit(99f, v.explore.You, Weapon.Lance);
                z.knot.Hit(99f, v.explore.You, Weapon.Lance);
                Say(z.smombies.All(b => !b.There), "with the knot out they lie down");
                Wait(v, 7f);
                Say(Settle(g) && v.explore.town.folk.Count == Village.Folk && !home.worship, $"and wake up as {who.Those}: {g.hud.events.Last}");
                g.visit.explore.arms.Drop();
                Say(g.space.Mood(who) >= SpaceSave.Friend, "they are your friends now");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            (Visit.atOnce, Beasts.tame) = (false, false);
            Debug.Log("[Spork] smother peoples check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// What it looks like on foot.
        public static void SmotherGroundPictures()
        {
            Beasts.tame = true;
            void See(Visit v, Vector3 from, Vector3 to, string name, bool hud = false, float far = 3f, float pitch = 8f)
            {
                PutFeet(v, from);
                var d = Quaternion.LookRotation(to - from).eulerAngles;
                (v.cam.yaw, v.cam.pitch, v.cam.distance) = (d.y + 14f, pitch, far);
                v.player.transform.rotation = Quaternion.Euler(0f, d.y, 0f);
                for (int i = 0; i < 14; i++) { v.cam.Snap(); v.game.Step(Beat); }
                Shot(v.game, name, hud);
            }
            // So far before it, on the side where nothing stands between and the ground is as high as there.
            Vector3 Before(Visit v, Vector3 at, float far, float round = 0f)
            {
                var best = at;
                float least = float.MaxValue;
                for (int i = 0; i < 24; i++)
                {
                    var way = Quaternion.Euler(0f, round + i * 15f, 0f) * -new Vector3(at.x, 0f, at.z).normalized;
                    var from = at + way * far;
                    float ground = v.site.HeightAt(at.x, at.z), eye = v.site.HeightAt(from.x, from.z), bad = Mathf.Abs(eye - ground) * 0.6f + Mathf.Min(i, 24 - i) * 0.05f + (v.site.land.water && eye < 0.2f ? 20f : 0f);
                    for (float k = 0.15f; k < 1.3f; k += 0.08f)
                    {
                        var q = at + way * far * k;
                        float high = v.site.HeightAt(q.x, q.z);
                        bad += Mathf.Max(0f, high - Mathf.Lerp(ground, eye, k) - 0.5f) * 3f;
                        if (k > 0.35f && v.site.Blocked(new Vector3(q.x, high + 1f, q.z), 1f)) bad += 4f;
                    }
                    if (bad < least) (least, best) = (bad, from);
                }
                return best;
            }
            // One of each sort of vine.
            void Vines(Visit v, string own)
            {
                int n = 0;
                foreach (var m in v.explore.smother.GetComponentsInChildren<MeshFilter>().Where(m => m.name == "vines").Take(5))
                {
                    var b = m.sharedMesh.vertices;
                    var at = b[b.Length / 2];
                    at.y = v.site.HeightAt(at.x, at.z);
                    See(v, Before(v, at, 5.5f), at, $"smother-vines-{own}-{n++}", false, 2.6f, 6f);
                }
            }
            PlanetPlan Living(int kind, int form, int n) { PlanetPlan p = null; for (int i = 0; i < 40 && (p == null || !p.Bears); i++) p = Try(kind, form, n + i); return p; }
            {
                var v = Taken(Living(0, 5, 6400), 1);
                var k = v.explore.smother.knot;
                See(v, Before(v, k.at, 6f), k.at, "smother-ground-1-sprout", true);
            }
            {
                var v = Taken(Living(4, 7, 6400), 3);
                var s = v.explore.smother;
                See(v, Before(v, s.knot.at, 24f), s.knot.at, "smother-ground-3-knot", true);
                See(v, Before(v, s.roots[0].at, 8f), s.roots[0].at, "smother-ground-3-root");
                See(v, v.site.rampFoot + Vector3.back * 6f, s.knot.at, "smother-ground-3-ship");
                Vines(v, "a");
                Beasts.tame = false;
                PutFeet(v, Before(v, s.roots[0].at, 9f));
                Wait(v, 1.2f);
                Beasts.tame = true;
                if (s.wardens.Count > 0) See(v, Before(v, s.wardens[0].At, 6f), s.wardens[0].At, "smother-ground-warden", false, 2.2f);
                int n = 0;
                foreach (var b in v.explore.beasts.kinds.Select(o => v.explore.beasts.all.First(q => q.kind == o))) See(v, Before(v, b.At, 3.5f + b.high * 1.6f), b.At, "smother-beast-" + n++, false, 2f, 5f);
            }
            {
                var v = Taken(Living(13, 1, 6400), 5);
                var s = v.explore.smother;
                See(v, Before(v, s.knot.at, 34f), s.knot.at, "smother-ground-5-knot", true);
                See(v, Before(v, s.knot.at, 15f, 40f), s.knot.at, "smother-ground-5-near");
                Vines(v, "b");
                foreach (var r in s.roots) r.Hit(99f, v.explore.You, Weapon.Lance);
                s.knot.Hit(99f, v.explore.You, Weapon.Lance);
                Wait(v, 1.6f);
                See(v, Before(v, s.knot.at, 34f), s.knot.at, "smother-ground-5-free");
            }
            {
                var v = Taken(Try(1, 11, 6301), 5, true);
                var s = v.explore.smother;
                See(v, Before(v, s.knot.at, 32f), s.knot.at, "smother-ground-heart", true);
            }
            {
                var g = OpenSpaceStage(null, Pilot("arms"));
                g.hud.lessons.End();
                foreach (var q in g.peoples.all.Where(q => q.temper == Temper.Friendly).Take(2)) g.space.With(q).sworn = true;
                int n = 0;
                foreach (var h in g.smother.Holds.Where(h => h.worship).Take(2).ToList())
                {
                    var home = g.worlds.Plan(h.key);
                    g.ArriveAt(home.star);
                    PutShip(g, home.at - home.at.normalized * (home.radius + 1500f), home.at, Vector3.up);
                    if (n == 0) { Wait(g, 30f, () => g.skies.fighting); Wait(g, 3f); var foe = g.skies.Next(o => o.foe); if (foe != null) { PutShip(g, foe.at - foe.Way * 60f + Vector3.up * 14f, foe.at, Vector3.up); Shot(g, "smother-smombie-ships", true); } }
                    g.skies.Truce();
                    foreach (var o in g.skies.ships) o.foe = false;
                    Wait(g, 0.1f);
                    var v = Down(g, home);
                    Visit.atOnce = false;
                    if (v == null) continue;
                    for (int i = 0; i < 20; i++) g.Step(Beat);
                    var s = v.explore.smother;
                    See(v, v.site.rampFoot + Vector3.back * 7f, v.explore.town.middle, $"smother-smombies-{n}-far", true);
                    var b = s.smombies.OrderBy(o => o.At.magnitude).First();
                    See(v, Before(v, b.At, 6f), b.At, $"smother-smombies-{n}-near", false, 2.2f);
                    n++;
                }
            }
            Beasts.tame = false;
        }
    }
}

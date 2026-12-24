using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The boats that attack your village, and the one thing to do at a time: their checks and their pictures.
    public static partial class SporkBuilder
    {
        /// At home, with so many camps taken from the tribe of this island (2: the big guns, 3: the best ones).
        static SaveData Robbed(int island, int camps = 1, int map = 0)
        {
            var d = WarStageGame.OnItsOwn(map);
            d.war = OpenOutside(null, map).data.war;
            var isle = d.war.isles[island - 1];
            isle.landed = true;
            for (int i = 0; i < camps; i++) isle.camps.Add(i);
            return d;
        }

        /// Beats one of them, whatever it does.
        static void Knock(WarStageGame war, Soldier s) { for (int i = 0; i < 20 && s.Standing && !s.limping; i++) { s.lowered = 9f; s.Hit(60f, war.player.transform.position, s.Middle); } }

        /// Check: boats attack your village. Who comes, and when; they can be shot on the way; your flag stays up while you stand by
        /// it; winning, being beaten; saving; what it costs.
        [MenuItem("Spork/Check Landing")]
        public static void CheckLanding() => LandingCheck(false);

        /// Check: on every island, and for both tribes: where they land; that they reach your flag; your people hide; losing.
        [MenuItem("Spork/Check Landing Isles")]
        public static void CheckLandingIsles() => LandingCheck(true);

        static void LandingCheck(bool isles)
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                WarStageGame war = null;
                Landing land = null;
                FirstPerson p = null;
                double worst = 0;
                var watch = new System.Diagnostics.Stopwatch();
                void Step() { watch.Restart(); war.Step(dt); worst = System.Math.Max(worst, watch.Elapsed.TotalMilliseconds); }
                void Run(float secs, bool safe = true) { for (float t = 0f; t < secs; t += dt) { if (safe) p.health = 100f; Step(); } }
                void Open(SaveData d, int map = 0, bool alone = true)
                {
                    Random.InitState(6);
                    war = OpenOutside(null, map, d);
                    if (alone) war.camps.squad.StayHome();
                    (land, p) = (war.camps.landing, war.player);
                }
                bool Wait(Landing.Stage for_, float most) { for (float t = 0f; t < most && land.stage != for_; t += dt) { p.health = 100f; Step(); } return land.stage == for_; }

                if (isles)
                {
                    foreach (int map in new[] { 783555717, 12345, 0 })
                        foreach (int k in new[] { 2, 3 })
                        {
                            if (map != 0 && k == 3) continue;
                            Open(Robbed(k, 1, map), map);
                            var beaches = land.Beaches;
                            string at = $"game {map}, the {land.Name}";
                            var way = new List<Vector3>();
                            Expect($"{at}: they would land at {string.Join(" and ", beaches.Select(b => Flat(b - land.flag.at).magnitude.ToString("0")))} m from your flag, apart, away from your boat, and can walk there",
                                beaches.Count == 2 && Flat(beaches[0] - beaches[1]).magnitude > 10f && beaches.All(b => Flat(b - land.flag.at).magnitude < 95f && Flat(b - war.boat.beach).magnitude > 12f && war.finder.Find(b, land.flag.at, way)));
                            Expect($"{at}: {land.crew.soldiers.Count} of them, out of sight", land.crew.soldiers.Count >= 4 && !land.crew.root.gameObject.activeSelf && !war.camps.Hittable.Any(s => s.camp == land.crew));
                            // Nobody stands in their way: do they get there, and does your flag come down?
                            war.player.Stand(war.startAt, 0f);
                            worst = 0;
                            bool came = Wait(Landing.Stage.Sailing, Landing.CalmFor + 2f);
                            double hitch = worst;
                            Expect($"{at}: they come after {Landing.CalmFor:0} s at home, without a hitch ({hitch:0} ms)", came && hitch < 60);
                            if (!came) continue;
                            Expect($"{at}: the news says so", war.hud.events.Last.Contains("change your gun") && war.camps.Fighting == false);
                            float far = land.Rafts.Min(r => Flat(r.position - land.flag.at).magnitude);
                            bool dry = true, high = false;
                            for (float t = 0f; t < Landing.SailFor - 0.2f; t += dt)
                            {
                                p.health = 100f;
                                Step();
                                dry &= land.crew.soldiers.All(s => s.deck.HasValue && s.at.y > 0.1f && land.Rafts.Any(r => Flat(r.position - s.at).magnitude < 4f));
                                high |= land.Rafts.Any(r => Island.Depth(r.position.x, r.position.z) < 0.2f);
                            }
                            Expect($"{at}: the rafts come from {far:0} m away, over water, and they stand on them", far > 60f && dry && !high);
                            // (Far from the village, you only watch.)
                            var hide = war.Ground(Vector3.Lerp(land.flag.at, new Vector3(0f, 0f, 0f), 0.9f));
                            war.finder.Snap(hide, 30f, out hide);
                            p.Stand(hide, 0f);
                            Expect($"{at}: they land", Wait(Landing.Stage.Ashore, 8f) && land.crew.soldiers.All(s => !s.deck.HasValue && war.finder.Stands(s.at)) && war.camps.Fighting);
                            Expect($"{at}: your people are in their huts", war.Folk.All(f => f.hidden && !f.body.gameObject.activeSelf));
                            float walk = 0f;
                            for (; walk < 60f && !land.Pulled; walk += dt) { p.health = 100f; Step(); }
                            Expect($"{at}: {walk:0} s later they stand by your flag and pull", land.Pulled);
                            // (What comes after that is the same on every island.)
                            if (map != 0) continue;
                            float pull = 0f;
                            for (; pull < 60f && land.stage == Landing.Stage.Ashore; pull += dt) { p.health = 100f; Step(); }
                            Expect($"{at}: after {pull:0} s it is down and theirs is up: they won back a camp", land.stage == Landing.Stage.Leaving && pull > 20f && pull < 40f && land.flag.raised <= 0f && war.data.war.isles[k - 1].camps.Count == 0 && war.data.war.isles[k - 1].came == 1 && !war.data.war.isles[k - 1].repelled);
                            Run(26f);
                            Expect($"{at}: then they sail off, your flag is up again, and your people come out", land.stage == Landing.Stage.Over && !land.crew.root.gameObject.activeSelf && land.flag.raised == 1f && war.Folk.All(f => !f.hidden) && !war.camps.landing.Ashore);
                            Run(8f);
                            Expect($"{at}: each to its own place", war.Folk.All(f => Flat(f.at - f.home).magnitude < 0.5f));
                        }
                }
                else
                {
                    // ---------- Who comes ----------
                    Open(null);
                    Expect($"your flag stands in the village, {Flat(land.flag.at - war.fireAt).magnitude:0} m from the fire, in your colour", land.flag.raised == 1f && Flat(land.flag.at - war.fireAt).magnitude < 13f && Flat(land.flag.at - war.startAt).magnitude > 3f);
                    Expect("before you take a camp from the tribes that love guns nobody comes", land.crew == null);
                    Run(Landing.CalmFor + 3f);
                    Expect("not even after a while", land.stage == Landing.Stage.Waiting);
                    foreach (var (what, with) in new (string, System.Action<WarSave>)[]
                    {
                        ("the thick walls never come", w => { w.isles[1].camps.Clear(); w.isles[0].camps.Add(0); }),
                        ("nor does a tribe whose town is settled", w => w.isles[1].town.state = 2),
                        ("nor one you have beaten here", w => w.isles[1].repelled = true),
                        ("nor one that has come twice", w => w.isles[1].came = Landing.MostTimes),
                    })
                    {
                        var d = Robbed(2);
                        with(d.war);
                        Open(d);
                        Expect(what, land.crew == null);
                    }

                    // ---------- Winning ----------
                    Open(Robbed(2, 2));
                    Wait(Landing.Stage.Sailing, 30f);
                    Run(6f);
                    Expect("while they sail you can change your gun, but not sail away yourself", !war.camps.Fighting);
                    p.Stand(war.boat.beach, 0f);
                    Expect("(at the boat)", !war.boat.Beside);
                    p.Stand(war.startAt, 0f);
                    Run(9f);
                    var first = land.crew.soldiers[1];
                    Expect("they can be hit on their raft", war.camps.Hittable.Contains(first) && first.Hit(30f, p.transform.position, first.Middle) && first.health < first.most);
                    Knock(war, first);
                    Run(3f);
                    Expect("and fall over there", first.mood == Soldier.Mood.Gone && !first.gameObject.activeSelf);
                    Wait(Landing.Stage.Ashore, 12f);
                    Expect("the others land", land.crew.soldiers.Count(s => s.Able) == land.crew.soldiers.Count - 1);
                    float before = 0f;
                    for (float t = 0f; t < 60f && !land.Pulled; t += dt) { p.health = 100f; p.Stand(war.Ground(land.flag.at + Vector3.right * 30f), 0f); foreach (var s in land.crew.soldiers) s.unseen = 9f; Step(); }
                    Run(3f);
                    before = land.Down;
                    p.Stand(war.Ground(land.flag.at + Vector3.right * 1.5f), 0f);
                    Run(2f);
                    Expect($"beside your flag you keep it up ({before * 100f:0}% down, then {land.Down * 100f:0}%)", before > 0.02f && land.Down < before && !land.Pulled);
                    foreach (var s in land.crew.soldiers) Knock(war, s);
                    Run(2.5f);
                    var isle = war.data.war.isles[1];
                    Expect("all beaten: your village is safe, and they never come again", land.stage == Landing.Stage.Leaving && isle.repelled && isle.camps.Count == 2 && land.Cheering);
                    Run(2.5f);
                    Expect("your people are glad", war.Folk.All(f => !f.hidden));
                    Run(24f);
                    Expect("their rafts are gone", land.stage == Landing.Stage.Over && !land.crew.root.gameObject.activeSelf);
                    war.data.war.at = 2;
                    var weaker = OpenOutside(null, 0, war.data).camps.town;
                    Expect($"their town has a guard fewer ({weaker.GuardsNow})", weaker.GuardsNow == 3 && weaker.post.soldiers.Count - 1 == 3);

                    // ---------- Being beaten ----------
                    Open(Robbed(3, 1), 0, false);
                    Wait(Landing.Stage.Ashore, 60f);
                    p.Hurt(500f, land.At);
                    for (float t = 0f; t < 20f && war.fallen > 0f; t += dt) Step();
                    Expect("beaten yourself, you wake up at home, they have gone, and a camp is theirs again", war.fallen <= 0f && land.stage == Landing.Stage.Over && war.data.war.isles[2].camps.Count == 0 && land.flag.raised == 1f && !war.camps.Fighting && war.Folk.Count > 0);

                    // ---------- Only to look at ----------
                    Open(null);
                    foreach (char c in WarStageGame.BoatsCode) war.TypeForCheck(c);
                    Expect($"typing {WarStageGame.BoatsCode} shows it at once", land.stage == Landing.Stage.Sailing);
                    Wait(Landing.Stage.Ashore, 40f);
                    foreach (var s in land.crew.soldiers) Knock(war, s);
                    Run(3f);
                    Expect("and changes nothing", land.stage == Landing.Stage.Leaving && war.data.war.isles.All(i => i.came == 0 && !i.repelled));

                    // ---------- Saving ----------
                    AutoSave.On = true;
                    var saved = Robbed(2, 3);
                    saved.war.discovered = true;
                    saved.stage = WarStageGame.SceneName;
                    StageHandoff.StoreWar(saved, false);
                    war = StartStage<WarStageGame>(WarScenePath);
                    war.camps.squad.StayHome();
                    (land, p) = (war.camps.landing, war.player);
                    Wait(Landing.Stage.Ashore, 60f);
                    war.Save();
                    var half = SaveGame.Read();
                    Expect("closed half way, it begins again", half.war.isles[1].came == 0 && half.war.isles[1].camps.Count == 3);
                    foreach (var s in land.crew.soldiers) Knock(war, s);
                    Run(3f);
                    Expect("won, it is saved", SaveGame.Read().war.isles[1].repelled);
                    AutoSave.On = false;

                    // ---------- What it costs ----------
                    Open(Robbed(3, 1), 0, false);
                    Wait(Landing.Stage.Ashore, 60f);
                    p.Stand(war.Ground(land.flag.at + Vector3.right * 6f), 0f);
                    double all = 0, most = 0;
                    int steps = 0;
                    for (float t = 0f; t < 20f; t += 1f / 60f)
                    {
                        p.health = 100f;
                        foreach (var s in land.crew.soldiers) s.health = s.most;
                        watch.Restart();
                        war.Step(1f / 60f);
                        double ms = watch.Elapsed.TotalMilliseconds;
                        all += ms;
                        most = System.Math.Max(most, ms);
                        steps++;
                    }
                    Expect($"the fight in the village costs {all / steps:0.0} ms a step ({most:0} at most)", all / steps < 6);
                }
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = true; Island.Use(0); }
            string name = isles ? "landing isles" : "landing";
            Debug.Log(fails == 0 ? $"[Spork] {name} check PASSED" : $"[Spork] {name} check FAILED x{fails}");
        }

        /// Check: the one thing to do at a time. The right words and place for how things stand, at home and over the sea; the marker
        /// over it; hidden while something else tells you what to do; every line fits. (That one gets through the whole stage by
        /// them: Check War Whole.)
        [MenuItem("Spork/Check War Goals")]
        public static void CheckWarGoals()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                WarStageGame war = null;
                float widest = 0f;
                string longest = "";
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { war.player.health = 100f; war.Step(dt); } }
                /// What it says now, and whether that is where it should be.
                void Says(string when, string words, Vector3? at, bool danger = false)
                {
                    Run(WarGoals.Look + 0.1f);
                    var g = war.hud.goals;
                    var p = war.player.transform.position;
                    bool there = at.HasValue ? g.Where.HasValue && Flat(g.Where.Value - at.Value).magnitude < 0.5f : !g.Where.HasValue;
                    bool far = at.HasValue && Flat(at.Value - p).magnitude > WarGoals.MarkerNear;
                    bool marked = g.marker.gameObject.activeSelf == far && (!far || Flat(g.marker.position - at.Value).magnitude < 0.5f && g.marker.position.y > at.Value.y + 1f);
                    bool shown = war.hud.goal.text == g.Text && war.hud.goalWay.text == g.Way && war.hud.goalBox.enabled == (g.Text != "") && (g.Way != "") == at.HasValue;
                    Expect($"{when}: \"{g.Text}\" {g.Way}", (words == "" ? g.Text == "" : g.Text.StartsWith(words)) && there && marked && shown && g.Danger == danger);
                    if (war.hud.goal.preferredWidth > widest) (widest, longest) = (war.hud.goal.preferredWidth, g.Text);
                }
                void Open(SaveData d) { Random.InitState(6); war = OpenOutside(null, 0, d); war.camps.squad.StayHome(); }
                Camp Near(Vector3 p) => war.camps.all.Where(c => !c.taken).OrderBy(c => Flat(c.at - p).magnitude).First();
                void Empty(Camp c) { c.reserve?.Off(); foreach (var s in c.soldiers) if (s.Standing) { s.mood = Soldier.Mood.Gone; s.gameObject.SetActive(false); } }

                // ---------- At home ----------
                Open(null);
                var town = war.camps.town;
                var first = Near(war.player.transform.position);
                string who = town.Name;
                Says("at the beginning", "Take a camp  (0 of 3)", first.at);
                war.player.Stand(war.Ground(first.flagAt + Vector3.right * 4f), 0f);
                foreach (var c in war.camps.all) Empty(c);
                Says("nobody is left in the camp", "Raise your flag in the camp", first.flagAt);
                war.camps.Take(first);
                PassView(war);
                foreach (var c in war.camps.all.Where(c => !c.taken)) Win(war, c);
                Says("the first ones are yours", $"Meet the {who}: put your gun away (H)", town.at);
                war.player.hidePressed = true;
                Says("your gun is away", $"Meet the {who}: put your gun away (done)", town.at);
                town.save.step = 1;
                Says("the chief has asked for the camp, and it is taken", $"Tell the chief of the {who}", town.at);
                town.save.step = 2;
                town.save.drum = false;
                Says("then for its drum", "Find the drum", town.drumAt);
                town.save.drum = true;
                Says("you have it", $"Bring the {who} their drum", town.at);
                town.save.step = 3;
                Says("last", "Tell the chief when you are ready", town.at);
                town.StartRaid();
                Says("the raiders come", $"Beat the raiders, and save the {who}", town.RaidAt, true);
                town.raid = null;
                town.save.state = 1;
                Says("peace", $"Sail to the island of the {war.data.war.isles[0].tribe.name}", war.boat.beach);
                war.data.war.isles[0].town.state = 2;
                Says("that one is settled too", $"Sail to the island of the {war.data.war.isles[1].tribe.name}", war.boat.beach);

                // ---------- Without words while something else speaks ----------
                war.fallen = 1f;
                war.hud.goals.Step(dt, true);
                Expect("while you lie there it says nothing, and has no marker", war.hud.goals.Text == "" && war.hud.goals.Way == "" && !war.hud.goals.marker.gameObject.activeSelf);
                war.fallen = 0f;
                Open(null);
                war.hud.lessons.Begin();
                Says("in the lessons", "", null);
                Open(null);
                war.camps.town.save.step = 1;
                war.player.gunAway = true;
                StandByChief(war);
                Run(0.5f);
                war.player.usePressed = true;
                Run(0.5f);
                Expect("while the chief talks it says nothing", war.hud.Talking && war.hud.goal.text == "" && !war.hud.goalBox.enabled && !war.hud.goals.marker.gameObject.activeSelf);

                // ---------- Against the town ----------
                Open(null);
                town = war.camps.town;
                town.Wronged();
                Says("you have just attacked the town, and it fights", $"Beat the town of the {who}", town.at);
                var bad = WarStageGame.OnItsOwn(0);
                bad.war = war.data.war;
                (bad.war.town.wrongs, bad.war.town.sorry) = (2, false);
                Open(bad);
                town = war.camps.town;
                first = Near(war.player.transform.position);
                Says("the town is against you", "Take their camps: that makes the town weaker  (0 of 3)", first.at);
                // (Half way between two camps it doesn't change its mind all the time.)
                var other = war.camps.all.Where(c => !c.taken && c != first).OrderBy(c => Flat(c.at - first.at).magnitude).First();
                var between = Vector3.Lerp(first.at, other.at, 0.5f);
                var said = new List<Vector3>();
                for (int i = 0; i < 12; i++)
                {
                    war.player.transform.position = between + Flat(other.at - first.at).normalized * (i % 2 == 0 ? 3f : -3f);
                    said.Add(war.hud.goals.Now().at.Value);
                }
                Expect("between two camps it stays with one", said.Skip(1).All(s => Flat(s - said[1]).magnitude < 0.1f));
                foreach (var c in war.camps.all) Win(war, c);
                town.Wronged();
                Says("all their camps are yours", $"Beat the town of the {who}", town.at);
                Empty(town.post);
                Says("it gives up", "Raise your flag in their town", town.post.flagAt);

                // ---------- Over the sea, and back ----------
                war = OpenAbroad(2, 0, w => w.town.state = 1);
                war.camps.squad.StayHome();
                Says("on an island that loves guns", "Take their camps: that makes the town weaker  (0 of 3)", Near(war.player.transform.position).at);
                string them = war.camps.town.Name;
                for (int i = 0; i < Landing.CalledAfter; i++) Win(war, Near(war.player.transform.position));
                Says("word from home", $"Sail home: the {them} are on their way", war.boat.beach, true);
                Expect("the news says so", war.hud.events.Last.Contains("Word from home"));
                war = SailOver(war, 0);
                while (war.Sailing) war.Step(dt);
                war.camps.squad.StayHome();
                var land = war.camps.landing;
                Says("at home", $"Wait in your village: the {them}", land.flag.at, true);
                for (float t = 0f; t < 30f && land.stage == Landing.Stage.Waiting; t += dt) war.Step(dt);
                Run(0.5f);
                Says("sails", $"Get ready: the {them} are coming by sea", war.hud.goals.Where, true);
                Expect("the marker is where they will land", land.Beaches.Any(b => Flat(b - war.hud.goals.Where.Value).magnitude < 8f));
                for (float t = 0f; t < 40f && land.stage != Landing.Stage.Ashore; t += dt) { war.player.health = 100f; war.Step(dt); }
                Says("they have landed", "Defend your village", war.hud.goals.Now().at, true);
                foreach (var s in land.crew.soldiers) Knock(war, s);
                Run(3f);
                Says("beaten", $"Sail to the island of the {war.data.war.isles[0].tribe.name}", war.boat.beach);
                war = OpenAbroad(3, 0, w => { w.town.state = 1; foreach (var i in w.isles) i.town.state = 2; });
                Says("the last town is beaten", "Sail home: the war is over", war.boat.beach);

                // ---------- It fits, and costs nothing ----------
                Expect($"every line fits ({widest:0} of {war.hud.goal.rectTransform.rect.width:0}: \"{longest}\")", widest < war.hud.goal.rectTransform.rect.width && widest > 100f);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 300; i++) war.hud.goals.Now();
                Expect($"looking what there is to do takes {watch.Elapsed.TotalMilliseconds / 300:0.000} ms, {1f / WarGoals.Look:0} times a second", watch.Elapsed.TotalMilliseconds / 300 < 0.5);
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = true; Island.Use(0); }
            Debug.Log(fails == 0 ? "[Spork] war goals check PASSED" : $"[Spork] war goals check FAILED x{fails}");
        }

        /// Pictures: the golden line at home, the boats, the landing, the flag coming down, and afterwards.
        [MenuItem("Spork/Render Landing Previews")]
        public static void RenderLandingPreviews()
        {
            SaveGame.pathOverride = TestSavePath(true);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            int n = 0;
            const float dt = 1f / 30f;
            try
            {
                AutoSave.On = false;
                WarStageGame war = null;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { war.player.health = 100f; war.Step(dt); } }
                void Shoot(string what)
                {
                    war.Step(0f);
                    UiKit.CaptureWith(war.hud.canvas, war.cam);
                    Canvas.ForceUpdateCanvases();
                    war.hud.Step(0f);
                    string file = Path.Combine(outDir, $"118{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    war.hud.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                Random.InitState(6);
                war = OpenOutside(null);
                Run(16f);
                Shoot("goal-at-home");
                LookAt(war, war.camps.landing.flag.at + Vector3.up * 1.6f);
                Run(0.5f);
                Shoot("your-flag");
                foreach (int k in new[] { 2, 3 })
                {
                    war = OpenOutside(null, 0, Robbed(k, 2));
                    var land = war.camps.landing;
                    var p = war.player;
                    var beach = land.Beaches[0];
                    p.Stand(war.Ground(beach - Flat(beach).normalized * 9f), 0f);
                    for (float t = 0f; t < 40f && land.stage != Landing.Stage.Sailing; t += dt) war.Step(dt);
                    LookAt(war, land.Rafts[0].position + Vector3.up);
                    Run(1f);
                    Shoot("boats-far-" + k);
                    Run(Landing.SailFor * 0.62f);
                    LookAt(war, land.Rafts[0].position + Vector3.up * 1.5f);
                    Run(0.1f);
                    Shoot("boats-near-" + k);
                    while (land.t < Landing.SailFor + 1.1f) Run(dt);
                    LookAt(war, land.crew.soldiers[0].at + Vector3.up);
                    war.camps.squad.StayHome();
                    Shoot("wading-" + k);
                    p.Stand(war.startAt, 0f);
                    for (float t = 0f; t < 90f && !land.Pulled; t += dt) { p.Stand(war.Ground(war.startAt + Vector3.right * 40f), 0f); Run(dt); }
                    Run(8f);
                    // (From where nothing stands in between.)
                    float best = -1f;
                    var from = war.startAt;
                    for (int i = 0; i < 36; i++)
                    {
                        var q = war.Ground(land.flag.at + Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward * 11f);
                        if (!war.finder.Stands(q) || !Soldier.Clear(war, q + Vector3.up * 1.6f, land.flag.at + Vector3.up * 1.6f)) continue;
                        float room = land.crew.soldiers.Min(s => Flat(s.at - q).magnitude) + Mathf.Min(6f, Flat(q - war.fireAt).magnitude);
                        if (room > best) (best, from) = (room, q);
                    }
                    p.Stand(from, 0f);
                    LookAt(war, land.flag.at + Vector3.up * 1.6f);
                    Run(0.3f);
                    Shoot("flag-" + k);
                    foreach (var s in land.crew.soldiers) Knock(war, s);
                    Run(6f);
                    LookAt(war, war.fireAt + Vector3.up);
                    Shoot("saved-" + k);
                }
                // Word from home.
                war = OpenAbroad(2, 0, w => { w.isles[1].camps.Add(0); w.isles[1].landed = true; });
                Run(14f);
                Win(war, war.camps.all.First(c => !c.taken));
                Run(1f);
                LookAt(war, war.boat.dock + Vector3.up);
                Run(0.3f);
                Shoot("word-from-home");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = true; Island.Use(0); }
        }
    }
}

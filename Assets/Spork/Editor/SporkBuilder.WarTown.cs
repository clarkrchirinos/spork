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
    /// The weak town and your squad: their checks and their pictures.
    public static partial class SporkBuilder
    {
        /// Before the chief of the town, looking at it.
        static void StandByChief(WarStageGame war)
        {
            var c = war.camps.town.chief;
            for (int i = 0; i < 24; i++)
            {
                var p = war.Ground(c.at + Quaternion.Euler(0f, c.yaw + i * 15f, 0f) * Vector3.forward * 3.4f);
                if (!war.finder.Stands(p)) continue;
                war.player.Stand(p, 0f);
                LookAt(war, c.Middle);
                return;
            }
        }

        /// Everything the chief says, to the end.
        static string Listen(WarStageGame war)
        {
            war.player.usePressed = true;
            war.Step(1f / 60f);
            string all = "";
            for (int i = 0; i < 12 && war.hud.Talking; i++)
            {
                all += war.hud.Saying + " ";
                war.player.usePressed = true;
                war.Step(1f / 60f);
            }
            return all;
        }

        /// Takes a camp without a fight.
        static void Win(WarStageGame war, Camp c)
        {
            foreach (var s in c.soldiers) if (s.Standing) { s.mood = Soldier.Mood.Gone; s.gameObject.SetActive(false); }
            c.reserve?.Off();
            war.camps.Take(c);
        }

        /// Check: the weak town. Its place on several islands; your gun frightens it; the three things it asks for, also when they
        /// are done already; the attack; peace; shooting ends the talks, sorry once, then war; beating it; saving.
        [MenuItem("Spork/Check Town")]
        public static void CheckTown()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                WarStageGame war = null;
                var way = new List<Vector3>();
                foreach (int map in new[] { 783555717, 12345, 99887766, 521552365, 0 })
                {
                    Random.InitState(4);
                    war = OpenOutside(null, map);
                    var t = war.camps.town;
                    Expect($"island {map}: there is a town", t != null);
                    if (t == null) continue;
                    float home = Flat(t.at - war.startAt).magnitude, near = war.camps.all.Min(c => Flat(c.at - t.at).magnitude);
                    int huts = war.island.obstacles.Count(o => o.radius == StrangerHuts.Radius && (o.at - new Vector2(t.at.x, t.at.z)).magnitude < 16f);
                    Expect($"island {map}: {home:0} m from home, {near:0} m from the nearest camp, {huts} huts, {t.post.covers.Count} low walls, {t.folk.Count} people, and one can walk there and back", home > 55f && near > 40f && huts >= 4 && t.folk.Count >= 4 && war.finder.Find(war.startAt, t.chief.at, way) && war.finder.Find(t.post.benchAt + Flat(t.at - t.post.benchAt).normalized * 1.6f, war.startAt, way));
                    Expect($"island {map}: it stands across the island from your village", Vector3.Angle(Flat(t.at), Flat(war.startAt)) > 100f);
                    Expect($"island {map}: a chief and five guards on their feet", t.post.soldiers.Count == 6 && t.chief.leader && t.post.soldiers.All(s => war.finder.Stands(s.at)));
                }
                var town = war.camps.town;
                var p = war.player;
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Open(System.Action<WarSave> with = null)
                {
                    Random.InitState(6);
                    var d = WarStageGame.OnItsOwn(0);
                    with?.Invoke(d.war);
                    war = OpenOutside(null, 0, d);
                    war.camps.squad.StayHome();
                    town = war.camps.town;
                    p = war.player;
                }
                var w = war.data.war;
                Expect("it has a name, a colour of its own, and isn't the raiders' tribe", w.town.tribe.name != "" && w.town.tribe.name != w.raiders.name && w.town.colour != w.colour && w.town.colour != w.raiderColour);

                // ---------- Your gun frightens them ----------
                Open();
                StandByChief(war);
                Run(2f);
                Expect("with your gun out they are afraid, and the news says what to do", town.fear > 1f && !town.hostile && war.hud.events.Last.Contains("Press H") && town.post.soldiers.Any(s => s.mood == Soldier.Mood.Look));
                Expect("the chief doesn't want to talk like that", Listen(war).Contains("Put it away") && town.save.step == 0);
                p.hidePressed = true;
                Run(3f);
                Expect("with it away they calm down", town.fear == 0f && !town.hostile && town.post.soldiers.All(s => s.mood == Soldier.Mood.Calm));
                Run(12f);
                Expect("and stay calm", !town.hostile && town.fear == 0f);
                p.hidePressed = true;
                Run(Town.FearFor + 1.5f);
                Expect("out again for too long, they shoot; that isn't held against you", town.hostile && town.save.wrongs == 0);
                p.Stand(war.startAt, 0f);
                Run(22f);
                Expect("when you are gone they calm down", !town.hostile && town.post.soldiers.All(s => s.mood == Soldier.Mood.Calm));

                // ---------- Three things ----------
                p.gunAway = true;
                StandByChief(war);
                Run(0.1f);
                Expect("the chief will talk now", town.CanTalk && war.hud.prompt.text.Contains("talk"));
                string said = Listen(war);
                Expect($"first: the camp near them ({said.Length} letters)", town.save.step == 1 && said.Contains("camp near us") && town.ToDo.Contains("Take the camp"));
                Expect("nothing changes while it isn't done", Listen(war).Contains("still") && town.save.step == 1);
                Win(war, town.nearest);
                Expect("the camp taken: one guard fewer", town.post.soldiers.Count == 5 && town.nearest.taken);
                Expect("second: their drum", Listen(war).Contains("big drum") && town.save.step == 2 && town.drumThere.gameObject.activeSelf);
                p.Stand(war.Ground(town.drumAt + Vector3.right * 1.2f), 0f);
                Expect("it lies in another camp, where one can get at it", town.holder != town.nearest && Flat(town.drumAt - town.holder.at).magnitude < 12f && war.finder.Snap(town.drumAt, 1.6f, out _) && town.AtDrum);
                p.usePressed = true;
                war.Step(dt);
                Expect("E takes it", town.save.drum && !town.drumThere.gameObject.activeSelf && town.ToDo.Contains("Bring"));
                war.camps.Again();
                StandByChief(war);
                p.gunAway = true;
                Expect("third: stand by them, when you are ready", Listen(war).Contains("stand by us") && town.save.step == 3 && town.raid == null && town.drumHere.gameObject.activeSelf);
                Listen(war);
                Expect("five raiders come from afar", town.raid != null && town.raid.soldiers.Count == 5 && town.raid.soldiers.All(s => Flat(s.at - town.at).magnitude > 30f && war.finder.Stands(s.at)) && war.hud.marks.Exists(m => m.name == "raid"));
                p.gunAway = false;
                float start = town.raid.soldiers.Average(s => Flat(s.at - town.at).magnitude);
                Run(9f, () => p.health = 100f);
                float then = town.raid.soldiers.Where(s => s.Standing).Select(s => Flat(s.at - town.at).magnitude).DefaultIfEmpty(0f).Average();
                Expect($"they come nearer ({start:0} m, then {then:0} m), your gun frightens nobody now, and people hide", then < start - 8f && town.fear == 0f && !town.hostile && town.folk.Count(f => f.hidden) >= town.folk.Count - 1);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                int frames = 0;
                float until = 0f;
                for (; until < 20f && (town.raid == null || town.post.soldiers.Sum(s => s.fired) <= 3 || town.raid.soldiers.Sum(s => s.fired) <= 3); until += dt) { p.health = 100f; frames++; war.Step(dt); }
                // Everyone who is still up has come into the town (those who ran away don't count).
                float into = until;
                var nearest = town.raid == null ? new float[0] : town.raid.soldiers.Select(s => 99f).ToArray();
                for (; into < 32f && town.raid != null; into += dt)
                {
                    p.health = 100f;
                    war.Step(dt);
                    if (town.raid == null) break;
                    for (int i = 0; i < nearest.Length; i++) { var s = town.raid.soldiers[i]; nearest[i] = !s.Able ? 0f : Mathf.Min(nearest[i], Flat(s.at - town.at).magnitude); }
                    if (nearest.All(d => d < 24f)) break;
                }
                Expect($"none of the raiders gets stuck on the way ({string.Join(", ", nearest.Select(d => d.ToString("0")))} m, after {into:0} s)", nearest.All(d => d < 24f));
                Debug.Log("[Spork] the raiders: " + (town.raid == null ? "none" : string.Join("; ", town.raid.soldiers.Select(s => $"{s.mood} {Flat(s.at - town.at).magnitude:0} m, sees {s.sees}, unseen {s.unseen:0.0}, {s.fired} shots, {s.Doing}"))) + "; the guards: " + string.Join("; ", town.post.soldiers.Select(s => $"{s.mood} {Flat(s.at - town.at).magnitude:0} m, {s.fired} shots")));
                int guards = town.post.soldiers.Sum(s => s.fired), raiders = town.raid != null ? town.raid.soldiers.Sum(s => s.fired) : 99;
                Expect($"guards and raiders shoot at each other ({guards} and {raiders} shots) {until:0} s later; a step costs {watch.Elapsed.TotalMilliseconds / frames:0.0} ms", guards > 3 && raiders > 3 && watch.Elapsed.TotalMilliseconds / frames < 10f);
                if (town.raid != null) foreach (var s in town.raid.soldiers) s.Hit(9999f, p.transform.position, s.Middle);
                Run(3f, () => p.health = 100f);
                Expect("the raiders beaten, all of the town are well again", town.raid == null && town.save.step == 4 && town.post.soldiers.All(s => s.health == s.most && s.Standing));
                p.gunAway = true;
                Run(8f);
                Expect("and people come out again", town.folk.All(f => !f.hidden));
                StandByChief(war);
                int mates = war.camps.squad.members.Count;
                Expect("then there is peace", Listen(war).Contains("peace") && town.Peace);
                Expect("two of them join you, two parts are yours, and their workbench too", war.camps.squad.members.Count == mates + 2 && Town.Peaceful[0].All(w2 => war.data.war.gunParts.Contains(w2)) && war.data.war.squad.Count(m => m.town) == 2 && Near(town.post.benchAt));
                bool Near(Vector3 b) { var was = p.transform.position; p.Stand(war.Ground(b + Flat(town.at - b).normalized * 1.5f), 0f); bool ok = war.AtBench; p.Stand(was, 0f); return ok; }
                p.gunAway = false;
                Run(9f);
                var chief = town.chief;
                Expect("in peace your gun frightens nobody, and shots go past them", !town.hostile && town.fear == 0f && !war.camps.Hittable.Contains(chief));

                // ---------- Done already ----------
                Open();
                Win(war, town.nearest);
                p.Stand(war.Ground(town.drumAt + Vector3.right * 1.2f), 0f);
                town.TakeDrum();
                p.gunAway = true;
                StandByChief(war);
                Expect("both done before you ever talked: straight to the third", Listen(war).Contains("that is our drum") && town.save.step == 3);

                // ---------- Lost attack ----------
                Listen(war);
                p.Hurt(999f, town.at);
                Run(WarStageGame.DarkFor + 0.3f);
                Expect("beaten in the attack: it is over, and can be tried again", town.raid == null && war.fallen == 0f && town.save.step == 3 && !town.IsBeaten);
                p.gunAway = true;
                StandByChief(war);
                Listen(war);
                Expect("again", town.raid != null);

                // ---------- Shooting at them ----------
                Open(s => { s.town.step = 2; });
                p.Stand(war.Ground(town.at + Flat(war.startAt - town.at).normalized * 14f), 0f);
                var guard = town.post.soldiers[1];
                guard.Hit(5f, p.transform.position, guard.Middle);
                Expect("shooting one of them ends the talks", town.hostile && town.save.wrongs == 1 && town.save.sorry && !town.CanTalk);
                guard.Hit(5f, p.transform.position, guard.Middle);
                Expect("(one fight counts once)", town.save.wrongs == 1);
                p.Stand(war.startAt, 0f);
                Run(22f);
                p.gunAway = true;
                StandByChief(war);
                Expect("calm again, you can say sorry: one more attack", !town.hostile && Listen(war).Contains("You shot at us") && town.raid != null);
                foreach (var s in town.raid.soldiers) s.Hit(9999f, p.transform.position, s.Middle);
                Run(5f);
                Expect("after that they have forgiven you, and it goes on where it was", !town.save.sorry && town.save.step == 2 && town.CanTalk);
                guard.Hit(5f, p.transform.position, guard.Middle);
                p.Stand(war.startAt, 0f);
                Run(22f);
                p.gunAway = true;
                StandByChief(war);
                Expect("shoot again, and they will never talk", town.save.wrongs == 2 && !town.save.sorry && !town.CanTalk && !town.hostile);

                // ---------- Beating it ----------
                Open();
                foreach (var c in war.camps.all) Win(war, c);
                Expect("every camp taken: two guards are left", town.post.soldiers.Count == 3);
                town.Heard(town.at, 1f);
                Run(0.6f);
                Expect("people without guns can't be hit", town.folk.Count > 0 && war.camps.Hittable.All(s => s.gun != null));
                foreach (var s in town.post.soldiers.Where(s => !s.leader)) s.Hit(9999f, p.transform.position, s.Middle);
                Expect("the guards beaten, the chief still stands", !town.GivesUp && town.chief.Able && !town.chief.gunAway);
                // (From near by: whoever goes far away finds them all well again.)
                StandOff(war, town.at, 24f);
                int came = 0;
                for (int i = 0; i < 9 && (town.post.reserve.left > 0 || town.post.reserve.Busy); i++)
                {
                    Run(6f, () => p.health = 100f);
                    foreach (var s in town.post.soldiers.Where(s => !s.leader && s.Able).ToList()) { came++; s.Hit(9999f, p.transform.position, s.Middle); }
                }
                Expect($"but {came} more come out of the huts, one after the other", came == Tough.InTown(0) && town.post.reserve.left == 0);
                Expect("those beaten too, the chief still stands", !town.GivesUp);
                town.chief.Hit(9999f, p.transform.position, town.chief.Middle);
                Expect("then it gives up, and doesn't fall over", town.GivesUp && town.chief.Standing && town.chief.gunAway);
                p.Stand(war.Ground(town.post.flagAt + Vector3.forward * 1.2f), 0f);
                Run(0.1f);
                Expect("your flag can go up", war.camps.AtFlag == town.post && war.hud.prompt.text.Contains("raise your flag"));
                p.usePressed = true;
                war.Step(dt);
                PassView(war);
                Expect("the town is yours, with two other parts", town.IsBeaten && town.post.raised == 1f && Town.Spoils[0].All(war.data.war.gunParts.Contains) && !town.hostile && !war.camps.Fighting);
                var gifts = Camps.Gifts.SelectMany(g => g).Concat(Town.Peaceful[0]).Concat(Town.Spoils[0]).ToList();
                Expect("all parts to be found are different, and locked at first", gifts.Distinct().Count() == 10 && gifts.All(id => GunParts.Get(id) != null && !GunParts.Get(id).start));

                // ---------- Saved ----------
                AutoSave.On = true;
                foreach (int state in new[] { 0, 1, 2 })
                {
                    var data = WarStageGame.OnItsOwn(0);
                    data.war.discovered = true;
                    data.war.GunOf(GunType.Pistol);
                    data.war.guns[0] = GunDesign.Ready(GunType.Pistol, Color.white);
                    StageHandoff.StoreWar(data, false);
                    war = StartStage<WarStageGame>(WarScenePath);
                    town = war.camps.town;
                    string name = town.Name;
                    Vector3 at = town.at;
                    (town.save.state, town.save.step, town.save.drum, town.save.wrongs) = (state, state == 1 ? 4 : 2, true, 1);
                    war.Save();
                    PressContinue();
                    war = StartStage<WarStageGame>(WarScenePath);
                    town = war.camps.town;
                    p = war.player;
                    Run(0.5f);
                    Expect($"Continue ({(state == 0 ? "in the middle of it" : state == 1 ? "peace" : "beaten")}): the same town as it was", town.Name == name && (town.at - at).magnitude < 0.01f && town.save.state == state && town.save.drum && town.save.wrongs == 1 && !town.drumThere.gameObject.activeSelf && town.post.soldiers.Count == (state == 2 ? 1 : 6) && (state != 2 || town.post.raised == 1f));
                }
                AutoSave.On = false;

                // The best friend of the tribe stage.
                var friendly = WarStageGame.OnItsOwn(0);
                friendly.tribe = new TribeSave();
                var picks = Spork.Creature.TribeLibrary.Pick(4, new System.Random(3));
                for (int i = 0; i < 4; i++) friendly.tribe.strangers.Add(new StrangerTribe { entry = picks[i], friends = new[] { 20f, 90f, 5f, 50f }[i], colour = i + 1 });
                war = OpenOutside(null, 0, friendly);
                // (But the Rumblers always live on the island with the mountain of fire.)
                var order = friendly.tribe.strangers.Where(s => s.entry.name != TribeColours.Fiery).OrderByDescending(s => s.friends).Select(s => s.entry.name).ToList();
                Expect($"it belongs to your best friends (the {order[0]}), and so do the camps; the hardest island to those who liked you least (the {order[order.Count - 1]})", war.camps.town.Name == order[0] && war.camps.all.All(c => c.looks == war.data.war.town.tribe.design) && war.data.war.raiders.name == order[order.Count - 1]);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] town check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: your squad. It follows over the island, stays, attacks, holds its fire; guns; limping home and coming back; carrying
        /// you home, with 1 in 4 lost and never all; new ones; saving; and what the biggest fight costs.
        [MenuItem("Spork/Check Squad")]
        public static void CheckSquad()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                // ---------- The odds ----------
                var dice = new System.Random(5);
                int gone = 0, all4 = 0, few = 0, one = 0;
                for (int i = 0; i < 4000; i++)
                {
                    var l = Squad.Losses(4, dice);
                    gone += l.Count;
                    if (l.Count >= 4) all4++;
                    if (l.Distinct().Count() != l.Count || l.Any(k => k < 0 || k > 3)) few++;
                    if (Squad.Losses(1, dice).Count > 0) one++;
                }
                Expect($"carried home 4,000 times: {gone / 160f:0.0}% are lost, never all four, never the only one", Mathf.Abs(gone / 16000f - 0.25f) < 0.02f && all4 == 0 && few == 0 && one == 0 && Squad.Losses(0, dice).Count == 0);

                Random.InitState(4);
                var war = OpenOutside();
                var p = war.player;
                var squad = war.camps.squad;
                // (Those with spears have a check of their own.)
                war.camps.Disband();
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                // (And nobody comes out of the huts: that has a check of its own, too.)
                void Out() { foreach (var c in war.camps.all) c.reserve?.Off(); }
                void Close() { p.LetGo(); p.gunAway = false; p.health = 100f; p.sinceHurt = 99f; war.camps.Again(); Out(); squad.order = Squad.Order.Follow; squad.target = null; squad.loose = 0f; foreach (var m in squad.members) { m.home = false; m.soldier.Again(); } }
                void Bring() { for (int i = 0; i < squad.members.Count; i++) { war.finder.Snap(war.Ground(p.transform.position + Quaternion.Euler(0f, p.yaw + 180f + (i - 1.5f) * 25f, 0f) * Vector3.forward * 3f), 6f, out var at); squad.members[i].soldier.PutAt(at, p.yaw); } }
                Run(1f);
                Expect($"four with names: {string.Join(", ", squad.members.Select(m => $"{m.mate.name} {m.soldier.Away:0.0} m {war.finder.Stands(m.soldier.at)}"))}", squad.members.Count == 4 && squad.members.Select(m => m.mate.name).Distinct().Count() == 4 && squad.members.All(m => m.mate.name != "" && m.soldier.Away < 10f && war.finder.Stands(m.soldier.at)));

                // ---------- Following ----------
                var camp = war.camps.all[0];
                Out();
                foreach (var c in war.camps.all) foreach (var s in c.soldiers) { s.mood = Soldier.Mood.Gone; s.gameObject.SetActive(false); }
                var way = new List<Vector3>();
                war.finder.Find(war.startAt, camp.at + Flat(war.startAt - camp.at).normalized * 6f, way);
                float farthest = 0f, sum = 0f, long_ = 0f;
                int n = 0, bad = 0;
                var was = p.transform.position;
                for (float t = 0f; t < 90f && way.Count > 0; t += dt)
                {
                    LookAt(war, way[0] + Vector3.up * p.tall);
                    p.pitch = 0f;
                    p.move = Vector2.up;
                    p.runHeld = t % 20f > 10f;
                    war.Step(dt);
                    if (Flat(way[0] - p.transform.position).magnitude < 1f) way.RemoveAt(0);
                    float d = squad.members.Max(m => m.soldier.Away);
                    farthest = Mathf.Max(farthest, d);
                    sum += d;
                    n++;
                    bad += squad.members.Count(m => !war.finder.Stands(m.soldier.at));
                }
                long_ = Flat(p.transform.position - was).magnitude;
                p.LetGo();
                Expect($"they follow you {long_:0} m to a camp, walking and running: the last one is {sum / n:0} m behind, {farthest:0} m at most ({way.Count} corners left, {bad} of {n * 4} steps in a bad place)", way.Count == 0 && long_ > 40f && sum / n < 14f && farthest < 48f && bad < n / 50);
                Run(4f);
                Expect("standing, they stand round you, apart from each other", squad.members.All(m => m.soldier.Away < 9f && m.soldier.Away > 0.6f) && squad.members.All(a => squad.members.All(b => a == b || Flat(a.soldier.at - b.soldier.at).magnitude > 0.6f)));
                p.duckHeld = true;
                Run(1.5f);
                Expect("they duck when you duck", squad.members.All(m => m.soldier.Low > 0.8f));
                p.duckHeld = false;
                p.hidePressed = true;
                Run(1f);
                Expect("and put their guns away with yours", squad.members.All(m => m.soldier.gunAway && !m.soldier.gun.gameObject.activeSelf));

                // ---------- Staying ----------
                Close();
                foreach (var c in war.camps.all) foreach (var s in c.soldiers) { s.mood = Soldier.Mood.Gone; s.gameObject.SetActive(false); }
                p.squadPressed = true;
                p.pitch = -40f;
                war.Step(dt);
                var stood = squad.members.Select(m => m.soldier.at).ToList();
                war.finder.Snap(war.Ground(p.transform.position + Flat(war.startAt - p.transform.position).normalized * 30f), 8f, out var off);
                p.Stand(off, 0f);
                Run(6f);
                Expect("Tab: they stay, and the screen says so", squad.order == Squad.Order.Stay && war.hud.doing.text == "staying" && squad.members.Select((m, i) => Flat(m.soldier.at - stood[i]).magnitude).Max() < 2.5f);
                p.squadPressed = true;
                p.pitch = -40f;
                Run(14f);
                Expect("Tab: they come", squad.order == Squad.Order.Follow && squad.members.All(m => m.soldier.Away < 9f));

                // ---------- Holding fire, attacking ----------
                Close();
                var foe = camp.soldiers[1];
                foreach (var s in camp.soldiers) if (s != foe) { s.mood = Soldier.Mood.Gone; s.gameObject.SetActive(false); }
                for (float y = 0f; y < 360f; y += 15f) { foe.yaw = y; if (StandBy(war, foe, 26f, 180f)) break; }
                Bring();
                Run(1f, () => { foe.mood = Soldier.Mood.Calm; foe.notice = 0f; });
                Expect("near an enemy that hasn't noticed you they hold their fire", squad.members.All(m => m.soldier.fired == 0 && m.soldier.mood == Soldier.Mood.Calm));
                LookAt(war, foe.Middle);
                p.squadPressed = true;
                war.Step(dt);
                Expect("Tab at an enemy: attack that one", squad.order == Squad.Order.Attack && squad.target == foe && war.hud.events.Last.Contains("attack"));
                float took = 0f;
                while (took < 40f && foe.Able) { p.health = 100f; war.Step(dt); took += dt; }
                Expect($"they do ({took:0} s, {squad.members.Sum(m => m.soldier.fired)} shots, {squad.members.Sum(m => m.soldier.struck)} hit)", !foe.Able && squad.members.Sum(m => m.soldier.struck) > 0);
                Run(9f);
                Expect("then they come back to you by themselves", squad.order == Squad.Order.Follow && squad.members.Where(m => !m.home && !m.soldier.limping).All(m => m.soldier.Away < 12f));

                // ---------- Guns ----------
                Close();
                p.Stand(war.startAt, war.startFacing);
                Bring();
                Run(0.5f);
                var first = squad.members[0];
                LookAt(war, first.soldier.Middle);
                war.hud.Step(dt);
                Expect("near your workbench, looking at one, E gives it another gun", squad.AtHand == first && war.hud.prompt.text.Contains("give " + first.mate.name));
                squad.Change(first);
                Expect("only one that you have built", first.mate.gun == (int)GunType.Pistol && war.hud.events.Last.Contains("Build other"));
                war.data.war.GunOf(GunType.Sniper);
                war.data.war.guns[(int)GunType.Sniper] = GunDesign.Ready(GunType.Sniper, Color.white);
                squad.Change(first);
                Expect("the sniper then", first.mate.gun == (int)GunType.Sniper && first.soldier.gun.design.type == GunType.Sniper);

                // ---------- Hurt ----------
                var second = squad.members[1];
                p.Stand(war.Ground(camp.at + Flat(war.startAt - camp.at).normalized * 40f), 0f);
                Bring();
                second.soldier.Hurt(999f, camp.at);
                Expect("one that is beaten limps, and doesn't fall", second.soldier.limping && second.soldier.Standing && !second.soldier.Able && war.hud.events.Last.Contains("limps home"));
                Run(42f);
                Expect("and is at home then", second.home && !second.soldier.gameObject.activeSelf);
                p.Stand(war.startAt, war.startFacing);
                Run(22f);
                Expect("there it is well again", !second.home && second.soldier.gameObject.activeSelf && second.soldier.Able && second.soldier.health == second.soldier.most);

                // ---------- Carrying you ----------
                Close();
                Random.InitState(3);
                p.Stand(war.Ground(camp.at + Flat(war.startAt - camp.at).normalized * 34f), 0f);
                Bring();
                Run(0.2f);
                p.Hurt(999f, camp.at);
                Expect("you fall: four pick you up", squad.carriers.Count == 4);
                Run(WarStageGame.DarkFor + 1.2f);
                Expect("on the way home you see the sky, and them beside you", war.Carried && war.cam.transform.forward.y > 0.3f && Flat(war.cam.transform.position - war.startAt).magnitude < 10f && squad.members.All(m => Flat(m.soldier.at - war.cam.transform.position).magnitude < 2.6f));
                var names = squad.members.Select(m => m.mate.name).ToList();
                Run(Squad.CarryFor);
                var left = squad.members.Select(m => m.mate.name).ToList();
                Expect($"at home: {left.Count} of 4 got there ({string.Join(", ", names.Except(left))} didn't)", war.fallen == 0f && left.Count >= 1 && war.data.war.squad.Count == left.Count && war.data.war.lost.Count == 4 - left.Count && squad.members.All(m => m.soldier.Able && m.soldier.Away < 9f) && Flat(p.transform.position - war.startAt).magnitude < 0.5f);
                // (How many got home is up to the dice.)
                while (squad.members.Count < 2) squad.New();
                while (squad.members.Count > 2) { war.data.war.squad.RemoveAt(2); squad.members.RemoveAt(2); }
                Win(war, war.camps.all[1]);
                Expect("a camp taken brings somebody new", squad.members.Count == 3 && war.data.war.squad.Count == 3 && squad.members.Select(m => m.mate.name).Distinct().Count() == 3);
                squad.StayHome();
                p.Hurt(999f, camp.at);
                Run(WarStageGame.DarkFor + 0.3f);
                Expect("alone, nobody carries you and nobody is lost", war.fallen == 0f && squad.members.Count == 3 && war.hud.events.Last.Contains("You were beaten"));

                // ---------- Saved ----------
                AutoSave.On = true;
                var data = WarStageGame.OnItsOwn(0);
                data.war.discovered = true;
                data.war.GunOf(GunType.Pistol);
                data.war.guns[0] = GunDesign.Ready(GunType.Pistol, Color.white);
                StageHandoff.StoreWar(data, false);
                war = StartStage<WarStageGame>(WarScenePath);
                war.data.war.squad.RemoveAt(3);
                war.data.war.squad[1].gun = 2;
                war.data.war.squad[2].town = true;
                war.Save();
                var kept = war.data.war.squad.Select(m => m.name).ToList();
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                squad = war.camps.squad;
                p = war.player;
                Expect("Continue: the same ones, with their guns; a lost one stays lost", squad.members.Select(m => m.mate.name).SequenceEqual(kept) && squad.members[1].soldier.gun.design.type == (GunType)2 && squad.members[2].mate.town);
                AutoSave.On = false;

                // ---------- The biggest fight ----------
                war = OpenOutside();
                p = war.player;
                squad = war.camps.squad;
                squad.Joined();
                var big = war.camps.all[2];
                war.finder.Snap(big.at + Flat(war.startAt - big.at).normalized * 18f, 8f, out var spot);
                p.Stand(spot, 0f);
                LookAt(war, big.at + Vector3.up);
                Bring();
                foreach (var s in big.soldiers) s.Alarm(p.transform.position);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                int frames = 0, most = 0;
                Run(10f, () => { p.health = 100f; frames++; most = Mathf.Max(most, big.soldiers.Count(s => s.Shooting && ReferenceEquals(s.foe, p))); });
                Expect($"six of yours and you against five: a step costs {watch.Elapsed.TotalMilliseconds / frames:0.0} ms, at most {most} shoot at you at once", squad.members.Count == 6 && watch.Elapsed.TotalMilliseconds / frames < 12f && most <= war.camps.MostAtOnce);
                Run(25f, () => p.health = 100f);
                Debug.Log($"[Spork]   after 35 s: {big.Up} of 5 left, {squad.members.Count(m => m.soldier.Able && !m.home)} of 6 of yours");
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] squad check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the town and the squad (104a and on).
        public static void RenderTownPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "104*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(5);
                var war = OpenOutside();
                var p = war.player;
                var town = war.camps.town;
                var squad = war.camps.squad;
                int n = 0;
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Shoot(string what, bool hud = true)
                {
                    var c = war.hud.canvas;
                    if (hud) { UiKit.CaptureWith(c, war.cam); Canvas.ForceUpdateCanvases(); } else { c.enabled = false; war.hands.gameObject.SetActive(false); }
                    string file = Path.Combine(outDir, $"104{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    c.renderMode = RenderMode.ScreenSpaceOverlay;
                    c.enabled = true;
                    war.hands.gameObject.SetActive(true);
                }
                void Stand(Vector3 at, float far, float turn)
                {
                    war.finder.Snap(war.Ground(at + Quaternion.Euler(0f, turn, 0f) * Flat(war.startAt - at).normalized * far), 8f, out var q);
                    p.Stand(q, 0f);
                    LookAt(war, at + Vector3.up * 1.2f);
                }
                void Bring() { for (int i = 0; i < squad.members.Count; i++) { war.finder.Snap(war.Ground(p.transform.position + Quaternion.Euler(0f, p.yaw + 180f + (i - 1.5f) * 25f, 0f) * Vector3.forward * 3f), 6f, out var at); squad.members[i].soldier.PutAt(at, p.yaw); } }
                Run(1.5f);
                p.yaw += 180f;
                Run(0.5f);
                Shoot("squad-home");
                p.gunAway = true;
                Stand(town.at, 15f, 0f);
                Bring();
                Run(0.5f);
                war.cam.transform.position = town.at + Flat(war.startAt - town.at).normalized * 19f + Vector3.up * 13f;
                war.cam.transform.LookAt(town.at);
                Shoot("town-above", false);
                Stand(town.at, 14f, 0f);
                Run(0.4f);
                Shoot("town");
                p.gunAway = false;
                Run(1.6f);
                Shoot("afraid");
                p.gunAway = true;
                Run(3f);
                StandByChief(war);
                Run(0.4f);
                Shoot("chief");
                p.usePressed = true;
                Run(0.1f);
                Shoot("talk");
                war.hud.Quiet();
                town.save.step = 2;
                p.Stand(war.Ground(town.drumAt + Flat(town.holder.at - town.drumAt).normalized * 2f), 0f);
                LookAt(war, town.drumAt + Vector3.up * 0.4f);
                town.holder.reserve?.Off();
                foreach (var s in town.holder.soldiers) { s.mood = Soldier.Mood.Gone; s.gameObject.SetActive(false); }
                Run(0.1f);
                Shoot("drum");
                town.TakeDrum();
                town.save.step = 3;
                Stand(town.at, 9f, 60f);
                Bring();
                town.StartRaid();
                p.gunAway = false;
                Run(12f, () => p.health = 100f);
                if (town.raid != null) LookAt(war, town.RaidAt + Vector3.up);
                Run(0.1f);
                Shoot("raid");
                if (town.raid != null) foreach (var s in town.raid.soldiers) s.Hit(9999f, p.transform.position, s.Middle);
                Run(4f);
                p.gunAway = true;
                Run(6f);
                StandByChief(war);
                Listen(war);
                Stand(town.at, 13f, 0f);
                LookAt(war, town.post.flagAt + Vector3.up * 2f);
                Run(0.5f);
                Shoot("peace");
                p.gunAway = false;
                var camp = war.camps.all.Last(c => c != town.holder);
                Stand(camp.at, 20f, 0f);
                Bring();
                var foe = camp.soldiers.First(s => s.Able);
                LookAt(war, foe.Middle);
                p.squadPressed = true;
                Run(4f, () => p.health = 100f);
                Shoot("attack");
                Run(3f, () => p.health = 100f);
                Shoot("attack-later");
                foreach (var m in squad.members) if (m.home || m.soldier.limping) { m.home = false; m.soldier.Again(); }
                Bring();
                p.sinceHurt = 99f;
                p.Hurt(999f, camp.at);
                Run(0.6f);
                Shoot("fallen");
                Run(WarStageGame.DarkFor + 0.6f);
                Shoot("carried");
                Run(1f);
                Shoot("carried-later");
                Run(3f);
                Shoot("awake");
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

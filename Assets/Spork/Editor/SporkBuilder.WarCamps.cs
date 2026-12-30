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
    /// The camps of the war stage: their check and their pictures.
    public static partial class SporkBuilder
    {
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// Puts you on foot near a soldier: this far off, on this side of it (0: before it), where the two can see each other.
        static bool StandBy(WarStageGame war, Soldier s, float far, float side, bool clear = true)
        {
            for (int i = 0; i < 24; i++)
            {
                float turn = side + (i + 1) / 2 * (i % 2 == 0 ? 3f : -3f);
                var p = war.Ground(s.at + Quaternion.Euler(0f, s.yaw + turn, 0f) * Vector3.forward * far);
                if (!war.finder.Stands(p)) continue;
                war.player.Stand(p, 0f);
                LookAt(war, s.Middle);
                war.player.ducked = 0f;
                if (!clear || Soldier.Clear(war, s.Eye, war.player.Eye) && Soldier.Clear(war, war.player.Eye, s.Middle)) return true;
            }
            return false;
        }

        /// Check: the camps. Where they stand on several islands; seeing, sneaking and hearing; shouting before shooting, the first
        /// shot misses, never more than three at once, low walls stop shots; your health, waking up at home; beaten and fleeing
        /// ones; taking a camp, its parts and workbench; saving; and what a fight costs.
        [MenuItem("Spork/Check Camps")]
        public static void CheckCamps()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                // ---------- Places ----------
                WarStageGame war = null;
                foreach (int map in new[] { 783555717, 12345, 99887766, 0 })
                {
                    Random.InitState(4);
                    war = OpenOutside(null, map);
                    var way = new List<Vector3>();
                    var all = war.camps.all;
                    float home = all.Min(c => Flat(c.at - war.startAt).magnitude), apart = all.SelectMany(a => all.Where(b => b != a).Select(b => Flat(a.at - b.at).magnitude)).DefaultIfEmpty(0f).Min();
                    Expect($"island {map}: three camps, {home:0} m or more from home and {apart:0} m apart, and one can walk there and back", all.Count == 3 && home > 55f && apart > 40f && all.All(c => war.finder.Find(war.startAt, c.at + Vector3.forward * 1.6f, way) && war.finder.Find(c.benchAt + Flat(c.at - c.benchAt).normalized * 1.6f, war.startAt, way)));
                    Expect($"island {map}: {string.Join(", ", all.Select(c => c.soldiers.Count))} in them, all on their feet, with {string.Join(", ", all.Select(c => c.covers.Count))} low walls", all.Select(c => c.soldiers.Count).SequenceEqual(new[] { 3, 4, 5 }) && all.All(c => c.covers.Count >= 4 && c.soldiers.All(s => war.finder.Stands(s.at))));
                }
                // (What you can do alone; the squad has its own check.)
                war.camps.squad.StayHome();
                // (Those with spears have a check of their own.)
                war.camps.Disband();
                var p = war.player;
                var camps = war.camps;
                var camp = camps.all[0];
                Expect("the raiders have a colour of their own", war.data.war.raiderColour >= 0 && war.data.war.raiderColour != war.data.war.colour && war.data.war.raiders.name != "");
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Fresh(Camp c, Soldier only = null)
                {
                    // (Those in the huts have a check of their own.)
                    foreach (var o in camps.all) { o.Again(); o.reserve.Off(); }
                    if (only != null) foreach (var s in c.soldiers) if (s != only) { s.mood = Soldier.Mood.Gone; s.gameObject.SetActive(false); }
                    p.LetGo();
                    p.health = FirstPerson.Most;
                    p.sinceHurt = 99f;
                    p.blows.Clear();
                }
                Run(1f);
                Expect("at home nobody minds you", camps.Soldiers.All(s => s.mood == Soldier.Mood.Calm) && !camps.Fighting);

                // ---------- Seeing ----------
                var one = camp.soldiers[1];
                float Range(float duck, float time) { p.ducked = duck; war.day.time = time; float r = one.SightRange; p.ducked = 0f; war.day.time = WarStageGame.Morning; return r; }
                Fresh(camp, one);
                // (A side of it where nothing is in between.)
                for (float y = 0f; y < 360f; y += 15f) { one.yaw = y; if (StandBy(war, one, 13f, 0f)) break; }
                Expect($"standing by day it sees you {Range(0f, 0.2f):0} m off, ducking {Range(1f, 0.2f):0}, by night {Range(0f, 0.77f):0}, ducking by night {Range(1f, 0.77f):0}", Range(0f, 0.2f) > 30f && Range(1f, 0.2f) < 20f && Range(0f, 0.77f) < 25f && Range(1f, 0.77f) < 12f);
                Expect("it sees you when you stand before it", one.CanSee());
                one.yaw += 180f;
                Expect("but not behind its back", !one.CanSee());
                one.yaw += 180f;
                float seen = 0f;
                Vector3 there = p.transform.position;
                while (seen < 8f && one.mood != Soldier.Mood.Fight) { one.Step(dt); seen += dt; }
                Expect($"13 m off it takes {seen:0.0} s until it is sure", seen > 0.4f && seen < 4f);
                float quiet = 0f;
                while (quiet < 6f && one.fired == 0) { one.Step(dt); quiet += dt; }
                Expect($"it shouts first, and shoots {quiet:0.0} s after that", quiet >= Soldier.ShoutFor && quiet < 5f);
                Expect("the first shot missed", p.health == FirstPerson.Most && one.struck == 0);
                var hut = war.island.obstacles.Where(o => o.radius == StrangerHuts.Radius && (o.at - new Vector2(camp.at.x, camp.at.z)).magnitude < 12f).First();
                var hutAt = new Vector3(hut.at.x, hut.foot, hut.at.y);
                var side = Flat(hutAt - camp.at).normalized;
                Vector3 a = war.Ground(hutAt - side * 3.6f) + Vector3.up * 1.4f, b = war.Ground(hutAt + side * 3.6f) + Vector3.up * 1.4f;
                Expect("nobody sees or shoots through a hut", !Soldier.Clear(war, a, b));

                // ---------- Hearing ----------
                Soldier.Mood After(float loud)
                {
                    Fresh(camp, one);
                    p.Stand(war.Ground(one.at + Quaternion.Euler(0f, one.yaw + 180f, 0f) * Vector3.forward * 30f), 0f);
                    war.Bang(p.Eye, p.Eye + Vector3.up * 30f, loud);
                    return one.mood;
                }
                float pistol = GunDesign.Ready(GunType.Pistol, Color.white).Numbers().loud, sniper = GunDesign.Ready(GunType.Sniper, Color.white).Numbers().loud;
                var mossy = GunDesign.Ready(GunType.Pistol, Color.white);
                mossy.Put("moss");
                Expect($"a shot is heard {Camps.HearFar * mossy.Numbers().loud:0} m off with moss, {Camps.HearFar * pistol:0} with a pistol, {Camps.HearFar * sniper:0} with a sniper", mossy.Numbers().loud < pistol && pistol < sniper && After(mossy.Numbers().loud) == Soldier.Mood.Calm && After(sniper) == Soldier.Mood.Look);
                Vector3 was = one.at, to = one.where;
                float nearer = 99f;
                for (float t = 0f; t < 25f; t += dt) { p.transform.position = war.startAt; one.Step(dt); nearer = Mathf.Min(nearer, Flat(one.at - to).magnitude); }
                Expect($"it goes to look ({Flat(was - to).magnitude:0} m, up to {nearer:0} m from it), finds nobody and goes back", nearer < Flat(was - to).magnitude - 6f && one.mood == Soldier.Mood.Calm);

                // ---------- A fight ----------
                var big = camps.all[2];
                Fresh(big);
                foreach (var s in big.soldiers) s.Alarm(big.at);
                p.Stand(war.finder.Snap(big.at + Flat(war.startAt - big.at).normalized * 17f, 8f, out var spot) ? spot : big.at, 0f);
                foreach (var s in big.soldiers) s.where = p.transform.position;
                int most = 0, early = 0;
                var before = big.soldiers.ToDictionary(s => s, s => s.fired);
                var watch = new System.Diagnostics.Stopwatch();
                double worst = 0;
                int frames = 0;
                Run(12f, () =>
                {
                    most = Mathf.Max(most, big.soldiers.Count(s => s.Shooting));
                    early += big.soldiers.Count(s => s.shout > 0f && s.fired > before[s]);
                    p.health = Mathf.Max(p.health, 60f);
                    frames++;
                    watch.Start();
                });
                watch.Stop();
                worst = watch.Elapsed.TotalMilliseconds / frames;
                int fired = big.soldiers.Sum(s => s.fired - before[s]), struck = big.soldiers.Sum(s => s.struck);
                Expect($"five against you, standing in the open for 12 s: {fired} shots, {struck} hit, at most {most} at once, none before it had shouted", fired > 8 && struck > 0 && struck < fired * 0.6f && most <= war.camps.MostAtOnce && early == 0);
                Expect($"a step of the whole fight costs {worst:0.0} ms", worst < 8f);
                Expect("nobody stands in a trunk, a wall or the sea", big.soldiers.All(s => war.finder.Stands(s.at)));
                Expect("no workbench in a fight", camps.Fighting && !war.AtBench);

                // ---------- Behind a low wall ----------
                Fresh(camp, one);
                var wall = camp.covers[0];
                Vector3 off = Flat(wall - camp.at).normalized;
                p.Stand(war.Ground(wall + off * 0.95f), 0f);
                p.ducked = 1f;
                bool hidden = !Soldier.Clear(war, war.Ground(wall - off * 6f) + Vector3.up * 1.2f, p.Middle);
                p.ducked = 0f;
                bool over = Soldier.Clear(war, p.Eye, war.Ground(wall - off * 6f) + Vector3.up * 1.2f);
                Expect("behind a low wall you are hidden when you duck, and see over it when you stand", hidden && over);

                // ---------- Your health ----------
                Fresh(camp);
                p.Stand(war.startAt, war.startFacing);
                Run(0.1f);
                p.Hurt(30f, p.transform.position + p.Look * Vector3.right * 9f);
                Run(0.2f);
                Expect("a hit takes some health and shows where it came from", Mathf.Abs(p.health - 70f) < 0.1f && p.blows.Count == 1);
                Run(5f);
                Expect("for a while it stays", Mathf.Abs(p.health - 70f) < 0.1f);
                Run(4f);
                Expect("then it comes back", p.health == FirstPerson.Most);

                // ---------- Beaten yourself ----------
                Fresh(camp);
                camp.soldiers[0].Hit(9999f, p.transform.position, camp.soldiers[0].Middle);
                Run(0.1f);
                p.Stand(war.Ground(camp.at + Vector3.forward * 20f), 0f);
                p.Hurt(500f, camp.at);
                Expect("at nothing left it gets dark", war.fallen > 0f && p.health == 0f);
                Run(WarStageGame.DarkFor + 0.2f);
                Expect("and you wake up at home, well, and the camp is full again", war.fallen == 0f && p.health == FirstPerson.Most && Flat(p.transform.position - war.startAt).magnitude < 0.5f && camp.Up == camp.soldiers.Count + camp.reserve.most && camp.reserve.most > 0 && camp.soldiers.All(s => s.health == s.most && s.mood == Soldier.Mood.Calm) && war.hud.events.Last.Contains("wake up at home"));

                // ---------- Beating them ----------
                Fresh(camp, one);
                for (float y = 0f; y < 360f; y += 15f) { one.yaw = y; if (StandBy(war, one, 9f, 180f)) break; }
                war.shooting.SetGun(war.data.war.Gun);
                int shots = 0;
                float full = one.health;
                p.aimHeld = true;
                for (float t = 0f; t < 25f && one.Standing && one.mood != Soldier.Mood.Flee; t += dt)
                {
                    p.health = FirstPerson.Most;
                    LookAt(war, one.Middle);
                    if (war.shooting.since > 0.7f) p.shootPressed = true;
                    war.Step(dt);
                    if (shots == 0 && war.shooting.hits > 0) { shots = 1; Expect($"a hit takes {full - one.health:0} of its {full:0}, and now it knows", one.health < full && one.mood == Soldier.Mood.Fight && ReferenceEquals(war.shooting.lastHit, one)); }
                }
                p.LetGo();
                Expect("badly hurt it runs away", one.mood == Soldier.Mood.Flee);
                float gap = one.Away;
                Run(14f);
                Expect($"and is gone", one.mood == Soldier.Mood.Gone && !one.gameObject.activeSelf);
                Expect("so the camp is empty, and the news says so", camp.Empty && war.hud.events.Last.Contains("Raise your flag"));
                Fresh(camp);
                var boss = camp.soldiers[0];
                Expect("the one with the crown is stronger", boss.leader && boss.most > one.most);
                boss.Hit(boss.most * 0.8f, p.transform.position, boss.Middle);
                Expect("and doesn't run", boss.mood == Soldier.Mood.Fight);
                boss.Hit(boss.most, p.transform.position, boss.Middle);
                Run(0.6f);
                Expect("beaten, it lies there", boss.mood == Soldier.Mood.Down && boss.gameObject.activeSelf);
                Expect("the others have heard it shout", camp.soldiers.Skip(1).Any(s => s.Fighting));
                Run(Soldier.DownFor);
                Expect("and is gone", boss.mood == Soldier.Mood.Gone && !boss.gameObject.activeSelf);

                // Shotgun pellets that hit two.
                war = OpenOutside(null, 0, null, GunType.Shotgun);
                war.camps.squad.StayHome();
                // (Those with spears have a check of their own.)
                war.camps.Disband();
                p = war.player; camps = war.camps; camp = camps.all[0];
                Soldier s0 = camp.soldiers[1], s1 = camp.soldiers[2];
                for (float y = 0f; y < 360f; y += 15f) { s0.yaw = y; if (StandBy(war, s0, 5f, 180f)) break; }
                s1.at = s0.at + p.Look * Vector3.right * (s0.wide + s1.wide);
                p.aimHeld = true;
                p.aimed = 1f;
                LookAt(war, (s0.Middle + s1.Middle) * 0.5f);
                p.Step(0f);
                p.shootPressed = true;
                war.shooting.Step(dt);
                Expect($"one shotgun shot between two hurts both ({s0.most - s0.health:0} and {s1.most - s1.health:0}, together {war.shooting.lastDamage:0})", s0.health < s0.most && s1.health < s1.most && Mathf.Abs(s0.most - s0.health + s1.most - s1.health - war.shooting.lastDamage) < 0.5f);

                // ---------- Taking it ----------
                AutoSave.On = true;
                var data = WarStageGame.OnItsOwn(0);
                data.war.discovered = true;
                data.war.guns = new List<GunDesign>();
                data.war.GunOf(GunType.Pistol);
                data.war.guns[0] = GunDesign.Ready(GunType.Pistol, Color.white);
                StageHandoff.StoreWar(data, false);
                war = StartStage<WarStageGame>(WarScenePath);
                war.camps.squad.StayHome();
                // (Those with spears have a check of their own.)
                war.camps.Disband();
                p = war.player; camps = war.camps; camp = camps.all[0];
                p.Stand(war.Ground(camp.flagAt + Vector3.forward * 1.2f), 0f);
                Expect("while they are there the flag can't be raised", camps.AtFlag == null);
                Expect("parts of the camp have a padlock before", !war.data.war.gunParts.Contains(camp.gifts[0]) && !GunParts.Get(camp.gifts[0]).start && !GunParts.AllOpen);
                foreach (var s in camp.soldiers) s.Hit(9999f, p.transform.position, s.Middle);
                camp.reserve.Off();
                Run(Soldier.DownFor + 0.3f);
                Expect("when they are gone it can", camps.AtFlag == camp && war.hud.prompt.text.Contains("raise your flag"));
                p.usePressed = true;
                war.Step(dt);
                PassView(war);
                Expect("the camp is yours, with your flag and two new parts", camp.taken && camp.raised == 1f && camp.gifts.All(war.data.war.gunParts.Contains) && camps.Taken == 1);
                p.Stand(war.Ground(camp.benchAt + Flat(camp.at - camp.benchAt).normalized * 1.5f), 0f);
                Expect("and so is its workbench", war.AtBench);
                war.OpenMaker();
                Expect("the new part can be put on", war.maker.Put(GunParts.Get(camp.gifts[0])) && !war.maker.Put(GunParts.Get(camps.all[1].gifts[0])));
                war.maker.Finish();
                Expect("every part that is given exists, is locked at first, and is given once", Camps.Gifts.SelectMany(g => g).All(id => GunParts.Get(id) != null && !GunParts.Get(id).start) && Camps.Gifts.SelectMany(g => g).Distinct().Count() == 6);
                Vector3 campAt = camp.at;
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                Run(0.2f);
                Expect("Continue: still yours, in the same place, with nobody in it; the others are as they were", war.camps.all[0].taken && war.camps.all[0].soldiers.Count == 0 && (war.camps.all[0].at - campAt).magnitude < 0.01f && war.camps.all[1].soldiers.Count == 4 && !war.camps.all[1].taken && war.data.war.gunParts.Count == 2);
                watch.Restart();
                war = OpenOutside();
                Expect($"the whole stage with its camps is there in {watch.Elapsed.TotalSeconds:0.0} s", watch.Elapsed.TotalSeconds < 8.0);
                Expect("the strip has a mark for home, each camp, the town, its raiders, the boats that come for your village and yours", war.hud.marks.Count == 8 && war.hud.marks.Count(m => m.name == "landing") == 1);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] camps check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the camps (103a and on).
        public static void RenderCampPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "103*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(5);
                var war = OpenOutside();
                war.camps.squad.StayHome();
                // (Those with spears have a check of their own.)
                war.camps.Disband();
                int n = 0;
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Shoot(string what, bool hud = true)
                {
                    var c = war.hud.canvas;
                    if (hud) { UiKit.CaptureWith(c, war.cam); Canvas.ForceUpdateCanvases(); } else { c.enabled = false; war.hands.gameObject.SetActive(false); }
                    string file = Path.Combine(outDir, $"103{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    c.renderMode = RenderMode.ScreenSpaceOverlay;
                    c.enabled = true;
                    war.hands.gameObject.SetActive(true);
                }
                void Stand(Camp c, float far, float turn)
                {
                    war.finder.Snap(war.Ground(c.at + Quaternion.Euler(0f, turn, 0f) * Flat(war.startAt - c.at).normalized * far), 8f, out var p);
                    war.player.Stand(p, 0f);
                    LookAt(war, c.at + Vector3.up * 1.2f);
                }
                Run(1.5f);
                for (int i = 0; i < 3; i++)
                {
                    var c = war.camps.all[i];
                    foreach (var s in c.soldiers) s.Again();
                    Stand(c, 13f, 0f);
                    war.fallen = 0f;
                    war.Step(dt);
                    // From above, over everything.
                    war.cam.transform.position = war.player.transform.position + Vector3.up * 8f;
                    war.cam.transform.LookAt(c.at);
                    Shoot("camp-" + i, false);
                }
                var camp = war.camps.all[1];
                Stand(camp, 30f, 0f);
                Run(0.3f);
                Shoot("from-afar");
                Stand(camp, 14f, 20f);
                foreach (var s in camp.soldiers) { s.Again(); s.Wonder(war.player.transform.position); }
                Run(0.3f);
                Shoot("ask");
                foreach (var s in camp.soldiers) s.Alarm(war.player.transform.position);
                Run(0.5f);
                Shoot("call");
                Run(4f, () => { war.player.health = Mathf.Max(war.player.health, 45f); });
                for (int i = 0; i < 400 && !camp.soldiers.Exists(s => s.Shooting); i++) war.Step(dt);
                Shoot("fight");
                var near = camp.soldiers.Where(s => s.Standing).OrderBy(s => s.Away).First();
                StandBy(war, near, 3.5f, 20f, false);
                war.Step(dt);
                Shoot("close");
                war.player.Hurt(30f, war.player.transform.position + war.player.Look * Vector3.right * 9f);
                war.Step(dt);
                Shoot("hurt");
                near.Hit(9999f, war.player.transform.position, near.Middle);
                war.player.health = 100f;
                Run(0.9f, () => LookAt(war, near.at + Vector3.up * 0.4f));
                Shoot("beaten");
                foreach (var s in camp.soldiers.Where(s => s.Standing)) s.Hit(9999f, war.player.transform.position, s.Middle);
                camp.reserve.Off();
                Run(Soldier.DownFor + 0.3f);
                war.player.health = 100f;
                war.player.Stand(war.Ground(camp.flagAt + Flat(camp.flagAt - camp.at).normalized * 2.2f), 0f);
                LookAt(war, camp.flagAt + Vector3.up * 2.6f);
                Run(0.2f);
                Shoot("flag");
                war.player.usePressed = true;
                war.Step(1f / 60f);
                PassView(war);
                Shoot("taken");
                var wall = camp.covers[0];
                war.player.Stand(war.Ground(wall + Flat(wall - camp.at).normalized * 1.3f), 0f);
                LookAt(war, camp.at + Vector3.up);
                Run(0.3f);
                Shoot("wall");
                war.player.Stand(war.startAt, war.startFacing);
                Run(0.5f);
                Shoot("home");
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

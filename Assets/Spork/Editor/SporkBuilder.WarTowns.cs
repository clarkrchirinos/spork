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
    /// The three towns over the sea: their check and their pictures.
    public static partial class SporkBuilder
    {
        /// A game that begins on this island.
        static WarStageGame OpenAbroad(int island, int map = 0, System.Action<WarSave> with = null)
        {
            var d = WarStageGame.OnItsOwn(map);
            d.war = OpenOutside(null, map).data.war;
            d.war.at = island;
            with?.Invoke(d.war);
            return OpenOutside(null, map, d);
        }

        /// Before the gate, this far out, looking at it.
        static void StandBeforeGate(WarStageGame war, float far)
        {
            var w = war.camps.town.wall;
            war.player.Stand(war.Ground(w.gate + w.outwards * far), 0f);
            LookAt(war, w.gate + Vector3.up * 1.2f);
        }

        /// Check: the towns over the sea. They stand and can be walked to; the gate (shut, open without your gun, broken by a
        /// shotgun); shields; peace behind the wall; the big guns; the best ones; what they give; the map; what a fight costs.
        [MenuItem("Spork/Check Towns")]
        public static void CheckTowns()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                WarStageGame war = null;
                Town town = null;
                TownWall wall = null;
                FirstPerson p = null;
                var way = new List<Vector3>();
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Open(int k, int map = 0, bool alone = true, System.Action<WarSave> with = null)
                {
                    Random.InitState(6);
                    war = OpenAbroad(k, map, with);
                    if (alone) war.camps.squad.StayHome();
                    town = war.camps.town;
                    p = war.player;
                    wall = town?.wall;
                }
                void Carry(GunType t) { war.data.war.carried = (int)t; war.data.war.guns[(int)t] = GunDesign.Ready(t, Color.white); war.shooting.SetGun(war.data.war.Gun); p.gunAway = false; }

                // ---------- They stand ----------
                foreach (int map in new[] { 783555717, 12345, 0 })
                    for (int k = 1; k < Isles.Many; k++)
                    {
                        Open(k, map);
                        Expect($"game {map}, island {k}: a town of the {war.data.war.isles[k - 1].tribe.name}, {(town == null ? 0 : Flat(town.at - war.startAt).magnitude):0} m from the beach", town != null && town.kind == k && town.Name == war.data.war.isles[k - 1].tribe.name && Flat(town.at - war.startAt).magnitude > 60f);
                        if (town == null) continue;
                        int perched = town.post.soldiers.Count(s => s.perch), flanks = town.post.soldiers.Count(s => s.flank != 0);
                        Expect($"game {map}, island {k}: a chief and {town.post.soldiers.Count - 1} guards, {perched} on towers, {town.post.covers.Count} low walls, {town.folk.Count} people; one can walk to the chief and back", town.post.soldiers.Count == town.GuardsNow + 1 && perched == (k == 1 ? 2 : k == 3 ? 1 : 0) && flanks == (k == 3 ? 2 : 0) && (k != 2 || town.post.covers.Count == 0) && (k != 3 || town.post.covers.Count >= 5) && town.folk.Count >= 4
                            && town.post.soldiers.All(s => s.perch ? s.at.y > war.Ground(s.at).y + 3f : war.finder.Stands(s.at)) && war.finder.Find(war.startAt, town.chief.at, way) && war.finder.Find(town.chief.at, war.startAt, way));
                        if (k != 1) continue;
                        var w = town.wall;
                        int outs = 0, stops = 0, shots_ = 0;
                        for (int i = 0; i < 72; i++)
                        {
                            var o = Quaternion.Euler(0f, w.turn + i * 5f, 0f) * Vector3.forward;
                            bool gate = Mathf.Abs(Mathf.DeltaAngle(0f, i * 5f)) < 12f;
                            if (gate) continue;
                            outs++;
                            Vector3 a = war.Ground(w.at + o * (TownWall.Radius + 2.5f)), b = war.Ground(w.at + o * (TownWall.Radius - 2.5f));
                            if (war.finder.InWall(Vector3.Lerp(a, b, 0.5f).x, Vector3.Lerp(a, b, 0.5f).z)) stops++;
                            // (Where the land outside is high, one can look over it.)
                            if (!Soldier.Clear(war, a + Vector3.up * 1.2f, b + Vector3.up * 1.2f) || a.y > war.Ground(w.at + o * TownWall.Radius).y + 1.4f) shots_++; else Debug.Log($"[Spork] a shot gets through at {i * 5} degrees: outside {a.y:0.0} m, wall {war.Ground(w.at + o * TownWall.Radius).y:0.0} m, inside {b.y:0.0} m");
                        }
                        Expect($"game {map}: the wall goes all round and stops feet and shots ({stops} and {shots_} of {outs} places)", stops == outs && shots_ == outs);
                    }

                // ---------- The gate ----------
                Open(1);
                StandBeforeGate(war, 14f);
                p.gunAway = false;
                Run(1.5f);
                Expect("with your gun out the gate is shut, and the news says what to do", wall.open == 0f && war.hud.events.Last.Contains("gun"));
                p.gunAway = true;
                Run(2f);
                Expect("with it away the gate opens", wall.Free && !town.hostile);
                p.move = Vector2.up;
                float walk = 0f;
                for (; walk < 14f && Flat(p.transform.position - town.at).magnitude > 11f; walk += dt) { LookAt(war, town.at + Vector3.up); p.move = Vector2.up; war.Step(dt); }
                p.LetGo();
                Expect($"and you can walk in ({walk:0.0} s)", wall.Inside(p.transform.position) && walk < 13f);
                Run(4f);
                Expect("inside it stays open", wall.Free);
                StandBeforeGate(war, 30f);
                Run(3f);
                Expect("behind you it closes", wall.open == 0f);
                StandBeforeGate(war, 2f);
                p.gunAway = false;
                for (float t = 0f; t < 2f; t += dt) { p.move = Vector2.up; war.Step(dt); }
                p.LetGo();
                Expect("shut, nobody walks through it", !wall.Inside(p.transform.position));

                // ---------- Peace behind the wall ----------
                Open(1);
                p.gunAway = true;
                StandByChief(war);
                Run(0.1f);
                Expect("inside, the chief talks", town.CanTalk);
                string said = Listen(war);
                Expect("first: the camp near them", town.save.step == 1 && said.Contains("camp near us") && town.ToDo.Contains("Take the camp"));
                Win(war, town.nearest);
                Expect("second: their horn", Listen(war).Contains("shell horn") && town.save.step == 2 && town.ToDo.Contains("horn"));
                p.Stand(war.Ground(town.drumAt + Vector3.right * 1.2f), 0f);
                war.Step(dt);
                Expect("the horn lies in another camp", town.AtDrum && war.hud.prompt.text.Contains("horn"));
                p.usePressed = true;
                war.Step(dt);
                StandByChief(war);
                p.gunAway = true;
                Expect("third: stand by them", Listen(war).Contains("stand by us") && town.save.step == 3);
                Listen(war);
                Expect("raiders of the big guns' tribe come, and the gate opens", town.raid != null && town.raid.looks == war.camps.all[0].looks);
                float fight = 0f;
                for (; fight < 60f && town.raid != null && town.raid.soldiers.All(s => !wall.Inside(s.at)); fight += dt) { p.health = 100f; war.Step(dt); }
                Expect($"they fight, and get in or fall ({fight:0} s)", town.raid == null || town.raid.soldiers.Exists(s => wall.Inside(s.at)) || town.post.soldiers.Sum(s => s.fired) > 6);
                if (town.raid != null) foreach (var s in town.raid.soldiers) if (s.Standing) s.Hit(999f, s.at + Vector3.forward, s.Middle);
                Run(6f);
                p.gunAway = true;
                StandByChief(war);
                int mates = war.data.war.squad.Count;
                Expect("and then there is peace, with a gun part and two more for your squad", Listen(war).Contains("peace") && town.Peace && war.data.war.gunParts.Contains("cushion") && war.data.war.squad.Count == Mathf.Min(Squad.Most, mates + 2) && war.data.war.squad.Last().isle == 1);
                Expect("those two look like them", war.camps.squad.members.Last().soldier.body.Height > 0f && war.camps.squad.members.Last().mate.town);
                StandBeforeGate(war, 30f);
                Run(3f);
                Expect("the gate stays open for good", wall.Free);

                // ---------- Shotgun and shields ----------
                Open(1);
                Carry(GunType.Pistol);
                StandBeforeGate(war, 5f);
                Run(0.3f);
                float whole = wall.health;
                void Fire() { p.health = 100f; war.shooting.since = 9f; if (war.shooting.left == 0) war.shooting.SetGun(war.data.war.Gun); p.shootPressed = true; war.Step(dt); }
                Fire();
                Expect($"a pistol hardly scratches the gate ({whole - wall.health:0} of {TownWall.Strong:0}), and they are angry", wall.health < whole && wall.health > whole - 12f && town.hostile && town.save.wrongs == 1);
                Carry(GunType.Shotgun);
                int shots = 0;
                for (; shots < 30 && !wall.Broken; shots++) { LookAt(war, wall.gate + Vector3.up * 1.2f); Fire(); Run(0.3f, () => p.health = 100f); }
                Expect($"a shotgun breaks it in {shots} shots", shots >= 2 && shots <= 8);
                Run(1f, () => p.health = 100f);
                Expect("then one can walk through", wall.Free && !wall.Blocks(wall.gate + wall.outwards, wall.gate));
                var shielded = town.post.soldiers.First(s => !s.perch && !s.leader);
                foreach (var s in town.post.soldiers) s.Again();
                shielded.gunAway = false;
                shielded.PutAt(shielded.at, 0f);
                var front = shielded.at + Vector3.forward * 8f;
                Expect("a shield stops a shot from the front", !shielded.Hit(25f, front, shielded.Middle) && shielded.health == shielded.most);
                shielded.PutAt(shielded.at, 0f);
                Expect("not from behind", shielded.Hit(25f, shielded.at - Vector3.forward * 8f, shielded.Middle) && shielded.health < shielded.most);
                shielded.PutAt(shielded.at, 0f);
                float before = shielded.health;
                shielded.Hit(60f, front, shielded.Middle);
                Expect("a heavy shot knocks it down, and the next one hits", shielded.health == before && shielded.Hit(25f, front, shielded.Middle) && shielded.health < before);
                // (Those in the huts have a check of their own.)
                town.post.reserve.Off();
                foreach (var s in town.post.soldiers) for (int i = 0; i < 12 && s.Able; i++) { s.lowered = 9f; s.Hit(60f, s.at + Vector3.forward, s.Middle); }
                Run(1f, () => p.health = 100f);
                Expect("all beaten, the chief gives up", town.GivesUp);
                p.Stand(town.post.flagAt + Vector3.right * 1.2f, 0f);
                p.usePressed = true;
                war.Step(dt);
                PassView(war);
                Expect("your flag, and a gun part", town.IsBeaten && war.data.war.isles[0].town.state == 2 && war.data.war.gunParts.Contains("cushion"));

                // ---------- Big guns ----------
                Open(2);
                Expect("they never talk", !town.CanTalk && town.Foes && !town.Fights && !war.camps.Fighting);
                var one = town.post.soldiers.First(s => !s.leader && s.gun.design.type == GunType.Shotgun);
                StandOff(war, one.at, 10f);
                one.Alarm(p.transform.position);
                float glows = 0f, worst = 0f;
                int most = 0;
                for (float t = 0f; t < 30f; t += dt)
                {
                    float had = p.health = 100f;
                    war.Step(dt);
                    worst = Mathf.Max(worst, had - p.health);
                    if (one.charge > 0f) glows += dt;
                    most = Mathf.Max(most, town.post.soldiers.Count(s => s.charge > 0f));
                }
                Expect($"a hit takes half your health ({worst:0}), only one of them shoots at a time ({most}), and it loads first ({glows:0.0} s of glowing)", Mathf.Abs(worst - Soldier.BigHurts) < 1f && most == 1 && glows > 0.9f);
                Expect("nobody ducks or runs away", town.post.soldiers.All(s => s.mood != Soldier.Mood.Flee && s.Low == 0f));
                town.post.reserve.Off();
                foreach (var s in town.post.soldiers) for (int i = 0; i < 12 && s.Able; i++) s.Hit(60f, p.transform.position, s.Middle);
                Run(1f, () => p.health = 100f);
                p.Stand(town.post.flagAt + Vector3.right * 1.2f, 0f);
                p.usePressed = true;
                war.Step(dt);
                PassView(war);
                Expect("beaten: the town is yours, and a new gun part", town.IsBeaten && war.data.war.gunParts.Contains("twin"));
                war.OpenMap();
                Expect("the map says so", war.map.camps[2].text.Contains("Yours") && !war.map.camps[1].text.Contains("Yours"));
                war.map.Close();

                // ---------- Good at everything ----------
                Open(3);
                StandOff(war, town.at, 22f);
                town.post.soldiers.First(s => !s.perch).Alarm(p.transform.position);
                Run(0.5f, () => p.health = 100f);
                var helpers = war.camps.all.Find(c => c.helping);
                Expect("they call help from a camp", helpers != null && helpers.soldiers.Any(s => s.Fighting) && war.hud.events.Last != "");
                float was = helpers == null ? 0f : helpers.soldiers.Min(s => s.Away), came = was;
                float round = 0f;
                bool ducks = false;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                int frames = 0;
                double slow = 0;
                for (float t = 0f; t < 25f; t += dt)
                {
                    p.health = 100f;
                    double at = watch.Elapsed.TotalMilliseconds;
                    war.Step(dt);
                    slow = System.Math.Max(slow, watch.Elapsed.TotalMilliseconds - at);
                    frames++;
                    var you = p.transform.position;
                    foreach (var s in town.post.soldiers) { if (s.flank != 0 && s.Able) round = Mathf.Max(round, Vector3.Angle(Flat(s.at - you), Flat(town.at - you))); ducks |= s.Low > 0.8f; }
                    if (helpers != null) came = Mathf.Min(came, helpers.soldiers.Where(s => s.Able).Select(s => s.Away).DefaultIfEmpty(99f).Min());
                }
                Expect($"the help comes nearer ({was:0} m, then {came:0} m)", came < was - 25f || came < 25f);
                Expect($"some go round you ({round:0} degrees), others duck behind the low walls", round > 60f && ducks);
                Expect($"the biggest fight costs {watch.Elapsed.TotalMilliseconds / frames:0.0} ms for a step, {slow:0} ms at worst", watch.Elapsed.TotalMilliseconds / frames < 4.0);
                war.camps.Again();
                Expect("beaten, all of that is as before", war.camps.all.All(c => !c.helping) && town.hostile && !town.Fights);
                Open(3, 0, true, w => w.isles[2].camps.AddRange(new[] { 0, 1, 2 }));
                Expect($"with all camps taken there are fewer ({town.post.soldiers.Count - 1} guards)", town.post.soldiers.Count == 5);
                foreach (var i in war.data.war.isles) if (i != war.data.war.isles[2]) i.town.state = 1;
                war.data.war.town.state = 1;
                town.post.reserve.Off();
                foreach (var s in town.post.soldiers) for (int i = 0; i < 12 && s.Able; i++) s.Hit(60f, p.transform.position, s.Middle);
                Run(0.5f, () => p.health = 100f);
                war.camps.Take(town.post);
                Expect("the last town: the news says that all are settled; two gun parts", war.data.war.AllSettled && war.data.war.gunParts.Contains("horn") && war.data.war.gunParts.Contains("stalks") && town.IsBeaten);
            }
            finally { AutoSave.On = true; SaveGame.pathOverride = null; Island.Use(0); }
            Debug.Log(fails == 0 ? "[Spork] towns check PASSED" : $"[Spork] towns check FAILED x{fails}");
        }

        /// Pictures of the three towns (107a and on).
        public static void RenderTownsPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "107*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                int n = 0;
                WarStageGame war = null;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { war.player.health = 100f; war.Step(dt); } }
                void Save(string what)
                {
                    string file = Path.Combine(outDir, $"107{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                }
                void Shoot(string what)
                {
                    UiKit.CaptureWith(war.hud.canvas, war.cam);
                    Canvas.ForceUpdateCanvases();
                    Save(what);
                    war.hud.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                void Above(string what, float far, float high)
                {
                    var t = war.camps.town;
                    var from = t.wall != null ? t.wall.outwards : Flat(war.startAt - t.at).normalized;
                    var eye = war.Ground(t.at + Quaternion.Euler(0f, 24f, 0f) * from * far);
                    eye.y = t.at.y + high;
                    war.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(t.at + Vector3.up - eye));
                    war.cam.fieldOfView = 55f;
                    foreach (var s in t.post.soldiers) s.far.Show(true);
                    war.hud.canvas.enabled = false;
                    war.hands.gameObject.SetActive(false);
                    Save(what);
                    war.hud.canvas.enabled = true;
                    war.hands.gameObject.SetActive(true);
                }
                for (int k = 1; k < Isles.Many; k++)
                {
                    Random.InitState(5);
                    war = OpenAbroad(k);
                    war.camps.squad.StayHome();
                    var t = war.camps.town;
                    war.player.gunAway = k == 1;
                    if (k == 1) { war.player.gunAway = false; StandBeforeGate(war, 15f); } else StandOff(war, t.at, 24f);
                    Run(1.2f);
                    Above("above-" + k, 34f, 17f);
                    war.Step(dt);
                    Shoot("near-" + k);
                    if (k == 1)
                    {
                        war.player.gunAway = true;
                        Run(1.6f);
                        Shoot("gate-opens");
                        war.player.Stand(war.Ground(t.wall.at + t.wall.outwards * 9f), 0f);
                        LookAt(war, t.at + Vector3.up);
                        Run(0.3f);
                        Shoot("inside");
                        war.player.gunAway = false;
                        t.Wronged();
                        Run(1.3f);
                        Shoot("shields");
                        continue;
                    }
                    if (k == 2) StandOff(war, t.post.soldiers.First(s => !s.leader).at, 11f);
                    t.post.soldiers.First(s => !s.perch && !s.leader).Alarm(war.player.transform.position);
                    if (k == 2) for (int i = 0; i < 900 && !t.post.soldiers.Exists(s => s.charge > 0.8f); i++) { war.player.health = 100f; war.Step(dt); }
                    else Run(4f);
                    LookAt(war, (t.post.soldiers.Find(s => s.charge > 0f) ?? t.post.soldiers.OrderBy(s => s.Away).First()).Middle);
                    war.Step(dt);
                    Shoot("fight-" + k);
                }
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

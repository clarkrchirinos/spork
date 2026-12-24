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
    /// Those of the weak town's tribe who roam your island with spears: their check and their pictures.
    public static partial class SporkBuilder
    {
        /// So far from a place, where one can stand and see it, looking at it.
        static bool StandOff(WarStageGame war, Vector3 at, float far)
        {
            for (int i = 0; i < 36; i++)
            {
                var p = war.Ground(at + Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward * far);
                if (!war.finder.Stands(p) || !war.Free(p, 0.6f) || !Soldier.Clear(war, p + Vector3.up * 1.2f, at + Vector3.up * 1.2f)) continue;
                war.player.Stand(p, 0f);
                LookAt(war, at + Vector3.up);
                return true;
            }
            return false;
        }

        /// Check: the town across the island, camps of the same tribe, and those with spears: where they are; calm from afar; close
        /// by they shout, run at you and stab; you can outrun and beat them; peace, and the town beaten; what they cost.
        [MenuItem("Spork/Check Spears")]
        public static void CheckSpears()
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
                foreach (int map in new[] { 783555717, 12345, 99887766, 521552365, 31337, 0 })
                {
                    Random.InitState(4);
                    war = OpenOutside(null, map);
                    var t = war.camps.town;
                    var r = war.camps.roam;
                    float across = Vector3.Angle(Flat(t.at), Flat(war.startAt));
                    Expect($"island {map}: the town is across the island ({across:0} degrees round, {Flat(t.at - war.startAt).magnitude:0} m away)", across > 100f && Flat(t.at - war.startAt).magnitude > 170f);
                    Expect($"island {map}: three camps, all of the {t.Name}", war.camps.all.Count == 3 && war.camps.all.All(c => c.looks == war.data.war.town.tribe.design && c.colour == t.post.colour));
                    var all = r.SelectMany(c => c.soldiers).ToList();
                    Expect($"island {map}: {all.Count} with spears in {r.Count} places; from your village {r.Min(c => Flat(c.at - war.startAt).magnitude):0} m, from a camp {r.Min(c => war.camps.all.Min(k => Flat(k.at - c.at).magnitude)):0} m, from the town {r.Min(c => Flat(c.at - t.at).magnitude):0} m or more",
                        r.Count >= 7 && all.Count >= 9 && all.All(s => war.finder.Stands(s.at)) && r.All(c => Flat(c.at - war.startAt).magnitude >= 50f && Flat(c.at - t.at).magnitude >= 42f && war.camps.all.All(k => Flat(k.at - c.at).magnitude >= 38f) && war.finder.Find(war.startAt, c.at, way)));
                    var places = r.Select(c => c.at).ToList();
                    var spread = places.Select(p2 => ((p2.x > 0f ? 1 : 0) + (p2.z > 0f ? 2 : 0))).Distinct().Count();
                    Expect($"island {map}: in {spread} of the island's four quarters", spread >= 3);
                    if (map != 12345) continue;
                    war = OpenOutside(null, map);
                    Expect("in the same places every time", war.camps.roam.Select(c => c.at).SequenceEqual(places));
                }

                var p = war.player;
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                Camp one = null, two = null;
                void Open(System.Action<WarSave> with = null)
                {
                    Random.InitState(6);
                    var d = WarStageGame.OnItsOwn(0);
                    with?.Invoke(d.war);
                    war = OpenOutside(null, 0, d);
                    war.camps.squad.StayHome();
                    p = war.player;
                    one = war.camps.roam.FirstOrDefault(c => c.soldiers.Count == 1 && StandOff(war, c.at, 9f) && StandOff(war, c.at, 28f));
                    two = war.camps.roam.FirstOrDefault(c => c.soldiers.Count == 2 && StandOff(war, c.at, 9f));
                }
                Open();
                Expect("they have no guns", one != null && two != null && war.camps.roam.All(c => c.soldiers.All(s => s.gun.design == null)));
                var a = one.soldiers[0];
                p.Stand(war.startAt, 0f);
                Run(4f);
                Expect("at home nobody minds you", !war.camps.Fighting);

                // ---------- From afar, and close by ----------
                a.Again();
                StandOff(war, a.at, 28f);
                p.gunAway = true;
                Run(5f, () => { if (a.Away < 24f) StandOff(war, a.at, 28f); });
                Expect("from 28 m away they don't mind you", a.mood == Soldier.Mood.Calm);
                a.Again();
                StandOff(war, a.at, 9f);
                float seen = 0f;
                for (; seen < 8f && !a.Fighting; seen += dt) { if (seen > 1f) a.PutAt(a.at, Quaternion.LookRotation(Flat(p.transform.position - a.at)).eulerAngles.y); war.Step(dt); }
                Expect($"9 m away it sees you after {seen:0.0} s and shouts, with your gun away too", a.Fighting && p.health == FirstPerson.Most);
                float hit = 0f;
                for (; hit < 12f && p.health >= FirstPerson.Most; hit += dt) war.Step(dt);
                Expect($"it throws its spear or stabs you {hit:0.0} s later: {FirstPerson.Most - p.health:0} of your health", hit > 1.5f && hit < 8f && a.struck == 1 && FirstPerson.Most - p.health <= (a.tosses > 0 ? ThrownSpear.Hurts : Soldier.SpearHurts) + 0.1f);
                Run(6f, () => p.health = 100f);
                int stabs = a.fired;
                Expect($"and goes on ({stabs} stabs in 6 s), {a.Away:0.0} m off: close by but not inside you", stabs >= 3 && stabs <= 6 && a.Away < Soldier.SpearGets + a.wide + ((IFoe)p).Wide + 0.2f && a.Away > 0.7f);
                Expect("no sailing and no new gun while it does", war.camps.Fighting);

                // ---------- Running away ----------
                war.finder.Find(p.transform.position, war.startAt, way);
                Expect("you run faster than they do", p.TopSpeed * FirstPerson.RunBoost > Mathf.Min(Soldier.SpearPace, p.TopSpeed * FirstPerson.RunBoost * 0.9f) + 0.2f);
                for (float t = 0f; t < 40f && way.Count > 0 && a.mood == Soldier.Mood.Fight; t += dt)
                {
                    LookAt(war, way[0] + Vector3.up * p.tall);
                    p.pitch = 0f;
                    p.move = Vector2.up;
                    p.runHeld = true;
                    p.health = Mathf.Max(p.health, 50f);
                    war.Step(dt);
                    if (Flat(way[0] - p.transform.position).magnitude < 1f) way.RemoveAt(0);
                }
                p.LetGo();
                Expect($"run home, and it gives up ({Flat(a.at - one.at).magnitude:0} m from its place)", !a.Fighting && Flat(a.at - one.at).magnitude < 55f);
                Run(20f);
                Expect("then all is calm", !war.camps.Fighting);

                // ---------- Beating them; your squad ----------
                Open();
                StandOff(war, two.at, 9f);
                foreach (var s in two.soldiers) s.Hit(s.most * 0.6f, p.transform.position, s.Middle);
                Expect("two of them, hit: both fight, neither runs", two.soldiers.All(s => s.Fighting));
                foreach (var s in two.soldiers) s.Hit(s.most * 0.6f, p.transform.position, s.Middle);
                Run(3f);
                Expect($"two hits of {two.soldiers[0].most * 0.6f:0} are enough for one, and there is no flag to raise", two.soldiers.All(s => s.mood == Soldier.Mood.Gone) && !war.hud.events.Last.Contains("Raise your flag") && war.camps.AtFlag == null && war.data.war.town.wrongs == 0);
                war.camps.Again();
                Expect("beaten yourself, you find them where they were", two.soldiers.All(s => s.mood == Soldier.Mood.Calm));

                war = OpenOutside();
                p = war.player;
                var squad = war.camps.squad;
                two = war.camps.roam.First(c => c.soldiers.Count == 2 && StandOff(war, c.at, 9f));
                for (int i = 0; i < squad.members.Count; i++) if (war.finder.Snap(war.Ground(p.transform.position + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 2.5f), 5f, out var at)) squad.members[i].soldier.PutAt(at, p.yaw);
                foreach (var s in two.soldiers) s.Alarm(p.transform.position);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                int frames = 0;
                Run(9f, () => { p.health = 100f; frames++; });
                Expect($"your squad shoots at them ({squad.members.Sum(m => m.soldier.fired)} shots); a step costs {watch.Elapsed.TotalMilliseconds / frames:0.0} ms", squad.members.Sum(m => m.soldier.fired) > 3 && two.soldiers.Any(s => s.health < s.most) && watch.Elapsed.TotalMilliseconds / frames < 10f);

                // ---------- Peace, and the town beaten ----------
                Open(s => { s.town.state = 1; s.town.step = 4; });
                a = one.soldiers[0];
                StandOff(war, a.at, 6f);
                Run(6f);
                Expect("peace with their town: they leave you alone, and can't be shot", a.mood == Soldier.Mood.Calm && p.health == FirstPerson.Most && !war.camps.Hittable.Contains(a));
                Expect("but the camps are still there", war.camps.all.All(c => c.Up > 0));
                Open(s => { s.town.step = 4; });
                foreach (var s in two.soldiers) s.Alarm(two.at);
                p.gunAway = true;
                StandByChief(war);
                Listen(war);
                Run(0.5f);
                Expect("when peace is made, those who were after you stop", war.camps.town.Peace && two.soldiers.All(s => !s.Fighting));
                Open(s => { s.town.state = 2; });
                Expect("the town beaten: they are gone", war.camps.roam.Count == 0 && war.camps.town.IsBeaten);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] spears check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the town across the island and of those with spears (106a and on).
        public static void RenderSpearPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "106*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(5);
                var war = OpenOutside();
                war.camps.squad.StayHome();
                int n = 0;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { war.player.health = 100f; war.Step(dt); } }
                void Shoot(string what, Canvas c)
                {
                    UiKit.CaptureWith(c, war.cam);
                    Canvas.ForceUpdateCanvases();
                    string file = Path.Combine(outDir, $"106{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    c.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                Run(1.5f);
                Shoot("start", war.hud.canvas);
                war.OpenMap();
                Shoot("map", war.map.canvas);
                war.map.Close();
                StandOff(war, war.camps.town.at, 26f);
                war.player.gunAway = true;
                Run(0.4f);
                Shoot("town", war.hud.canvas);
                war.player.gunAway = false;
                var two = war.camps.roam.First(c => c.soldiers.Count == 2 && StandOff(war, c.at, 13f));
                war.Step(dt);
                Shoot("two", war.hud.canvas);
                foreach (var s in two.soldiers) s.Alarm(war.player.transform.position);
                Run(0.7f);
                Shoot("shout", war.hud.canvas);
                Run(1.6f);
                LookAt(war, two.soldiers[0].Middle);
                war.Step(dt);
                Shoot("run", war.hud.canvas);
                for (int i = 0; i < 600 && !two.soldiers.Exists(s => s.fired > 0); i++) { LookAt(war, two.soldiers.OrderBy(s => s.Away).First().Middle); war.player.health = 100f; war.Step(dt); }
                Shoot("stab", war.hud.canvas);
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

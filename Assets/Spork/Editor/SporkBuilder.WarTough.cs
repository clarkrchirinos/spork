using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// How hard the fights in the war stage are, and those who come out of the huts.
    public static partial class SporkBuilder
    {
        /// Check: harder from island to island; half of a camp beaten, the rest comes out of the huts; only then is it empty.
        [MenuItem("Spork/Check Tough")]
        public static void CheckTough()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            const float dt = 1f / 30f;
            try
            {
                AutoSave.On = false;
                float strong = 0f;
                int many = 0;
                for (int k = 0; k < Isles.Many; k++)
                {
                    Random.InitState(6);
                    var war = k == 0 ? OpenOutside() : OpenAbroad(k);
                    war.camps.squad.StayHome();
                    if (k == 0) war.camps.Disband();
                    var p = war.player;
                    void Run(float time, System.Action each = null) { for (float t = 0f; t < time; t += dt) { each?.Invoke(); war.Step(dt); } }
                    var all = war.camps.all;
                    float health = all.Average(c => c.soldiers.Where(s => !s.leader).Average(s => s.most));
                    int sum = all.Sum(c => c.Up);
                    Expect($"island {k}: {string.Join(", ", all.Select(c => $"{c.soldiers.Count} and {c.reserve.left} more"))}; the town {war.camps.town.post.soldiers.Count} and {war.camps.town.post.reserve.left}; health {health:0}: more than on the one before", health > strong && sum > many && all.All(c => c.reserve.left > 0) && war.camps.town.post.reserve.left > 0);
                    (strong, many) = (health, sum);

                    foreach (var camp in all)
                    {
                        war.camps.Again();
                        p.health = 100f;
                        StandOff(war, camp.at, 22f);
                        // (Not inside anything. Way corners go within half a metre of the campfire, and that is fine.)
                        bool Free(Vector3 at) => war.island.Walkable(at, 0.2f);
                        void Well() { p.health = 100f; p.sinceHurt = 0f; }
                        int inside = camp.reserve.left, half = camp.soldiers.Count / 2, beaten = 0;
                        foreach (var s in camp.soldiers.Where(s => !s.leader).ToList())
                        {
                            if (camp.soldiers.Count(x => x.Able) <= half + 1) break;
                            s.Hit(9999f, p.transform.position, s.Middle);
                            beaten++;
                        }
                        Run(1f, Well);
                        bool waits = !camp.reserve.called && camp.reserve.left == inside;
                        var one = camp.soldiers.First(s => s.Able && !s.leader);
                        one.Hit(9999f, p.transform.position, one.Middle);
                        beaten++;
                        Run(0.2f, Well);
                        bool news = camp.reserve.called && war.hud.events.Last.Contains("out of the huts");
                        bool ground = true, seen = false;
                        float took = 0f;
                        for (; took < 25f && (camp.reserve.left > 0 || camp.reserve.Busy); took += dt)
                        {
                            Well();
                            war.Step(dt);
                            foreach (var s in camp.soldiers.Where(s => s.indoors)) { seen = true; ground &= Mathf.Abs(s.at.y - Island.Height(s.at.x, s.at.z)) < 0.4f; }
                            // (There is only room for one when another one is gone.)
                            if (took > 4f && took % 2f < dt) camp.soldiers.FirstOrDefault(s => s.Able && !s.indoors && !s.leader && camp.reserve.left > 0)?.Hit(9999f, p.transform.position, p.Eye);
                        }
                        Run(3f, Well);
                        var up = camp.soldiers.Where(s => s.Able).ToList();
                        if (!(waits && news && seen && ground)) Debug.Log($"[Spork]   waits {waits}, news {news} (\"{war.hud.events.Last}\"), seen {seen}, ground {ground}");
                        foreach (var s in up.Where(s => !Free(s.at))) Debug.Log($"[Spork]   one can't stand at {s.at}, {s.mood}, {Flat(s.at - camp.at).magnitude:0.0} m from the middle, leader {s.leader}");
                        Expect($"  camp {camp.index}: they wait until half are beaten; then all {inside} come out in {took:0} s, walk on the ground, and fight ({up.Count(s => s.Fighting)} of {up.Count})", waits && news && seen && ground && took < 20f && camp.reserve.left == 0 && up.All(s => s.Fighting) && up.All(s => Free(s.at)));
                        foreach (var s in up) for (int i = 0; i < 20 && s.Able; i++) { s.lowered = 9f; s.Hit(9999f, p.transform.position, s.Middle); }
                        Run(0.2f, Well);
                        Expect("  only when those are beaten, too, it is empty", camp.Empty);
                    }
                    if (k > 0) continue;

                    // The words under the goal, and after you were beaten.
                    war.camps.Again();
                    var c = all[1];
                    Expect("beaten yourself, all are there again, and inside", c.Up == c.soldiers.Count + c.reserve.most && !c.reserve.called && c.reserve.left == Tough.InHuts(0, 1));
                    StandOff(war, c.at, 20f);
                    foreach (var s in c.soldiers) s.Alarm(p.transform.position);
                    Run(0.6f, () => p.health = 100f);
                    string way = war.hud.goals.Way;
                    foreach (var s in c.soldiers.Take(2).ToList()) s.Hit(9999f, p.transform.position, s.Middle);
                    Run(0.6f, () => p.health = 100f);
                    Expect($"in the middle of a fight the goal says how many are left: \"{way}\", then \"{war.hud.goals.Way}\"", way == $"{c.soldiers.Count} of them left" && war.hud.goals.Way == $"{c.soldiers.Count - 2 + c.reserve.most} of them left");

                    // The town: nobody comes out in peace.
                    war.camps.Again();
                    var post = war.camps.town.post;
                    foreach (var s in post.soldiers.Where(s => !s.leader)) { s.mood = Soldier.Mood.Gone; s.gameObject.SetActive(false); }
                    StandOff(war, post.at, 40f);
                    Run(3f);
                    Expect("the town: in peace nobody comes out", !post.reserve.called && post.reserve.left == post.reserve.most);
                    war.camps.town.Wronged();
                    Run(1f, () => p.health = 100f);
                    Expect("in war they do", post.reserve.called);
                }
            }
            finally { SaveGame.pathOverride = null; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log("[Spork] tough check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: somebody who plays fights for every camp and town (two islands each, so both can run side by side): it takes long
        /// enough, it is dangerous, and it can be won.
        [MenuItem("Spork/Check Tough Fights (Near)")]
        public static void CheckToughFights() => ToughFights(0, 1);
        [MenuItem("Spork/Check Tough Fights (Far)")]
        public static void CheckToughFightsFar() => ToughFights(2, 3);

        static void ToughFights(params int[] islands)
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                foreach (int k in islands)
                {
                    Random.InitState(6);
                    var me = new Follower { war = k == 0 ? OpenOutside() : OpenAbroad(k) };
                    var war = me.war;
                    var times = new System.Collections.Generic.List<float>();
                    int lost = 0;
                    float least = 100f;
                    for (int i = 0; i < 4; i++)
                    {
                        bool town = i == 3;
                        for (int go = 0; go < 4; go++)
                        {
                            // (After you were beaten: the island as it was, with the camps you had.)
                            if (go > 0)
                            {
                                me.war = war = k == 0 ? OpenOutside() : OpenAbroad(k);
                                foreach (var c in war.camps.all.Take(i)) Win(war, c);
                            }
                            var camp = town ? war.camps.town.post : war.camps.all[i];
                            war.camps.Again();
                            war.player.health = 100f;
                            me.Carry(town && war.camps.town.wall != null ? GunType.Shotgun : k == 0 && camp.index == 0 ? GunType.Pistol : GunType.Fast);
                            if (war.player.gunAway) war.player.hidePressed = true;
                            if (town && war.camps.town.wall != null) StandBeforeGate(war, 11f); else if (!StandOff(war, camp.at, 32f)) me.Beside(camp.at, 32f);
                            me.Step();
                            if (town) war.camps.town.Wronged();
                            float began = me.played;
                            bool won = me.Fight(() => camp.Empty && !war.camps.Fighting || town && war.camps.town.GivesUp, 200f, camp.at);
                            Debug.Log($"[Spork]   island {k}, squad {war.camps.squad.members.Count(m => m.soldier.Able)} of {war.camps.squad.members.Count} left; {(town ? "the town" : "camp " + camp.index)}, try {go + 1}: {(won ? "won" : me.Awake ? "too long" : "beaten")} after {me.played - began:0} s, at least {me.least:0} health");
                            least = Mathf.Min(least, me.least);
                            if (won) { times.Add(me.played - began); if (town) break; Win(war, camp); break; }
                            lost++;
                        }
                    }
                    Expect($"island {k}: {times.Count} of 4 fights won, after {string.Join(", ", times.Select(t => t.ToString("0")))} s, beaten {lost} times, at least {least:0} health", times.Count == 4 && times.Average() > 25f && times.Max() < 150f && least < 60f);
                }
            }
            finally { SaveGame.pathOverride = null; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log("[Spork] tough fights check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

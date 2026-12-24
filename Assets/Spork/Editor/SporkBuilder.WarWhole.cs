using System.Collections.Generic;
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
    /// The whole war stage in one go, played by somebody who does nothing but what the golden line at the top says.
    public static partial class SporkBuilder
    {
        /// Check: the whole stage, with peace wherever there can be peace.
        [MenuItem("Spork/Check War Whole (Peace)")]
        public static void CheckWarWhole() => PlayWar(true);

        /// Check: the whole stage, without any peace.
        [MenuItem("Spork/Check War Whole (Fight)")]
        public static void CheckWarWholeFight() => PlayWar(false);

        /// Somebody who plays: goes where the goal is, shoots with a fairly steady hand, and steps back when it is hurt. (The long
        /// ways are left out: that one can walk them is checked elsewhere.)
        class Follower
        {
            public const float dt = 1f / 30f;
            public WarStageGame war;
            public float played;
            public int beaten;
            public double worst;
            /// What was going on in its slowest moment; and its least health since the last fight began.
            public string slow = "", doing = "";
            public float least = 100f;
            readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
            readonly List<Vector3> way = new List<Vector3>();
            float side = 1f, turnIn, missIn, findIn, press;
            Vector2 miss;

            public FirstPerson P => war.player;
            Town Town => war.camps.town;
            public bool Awake => war.fallen <= 0f && !Moved;
            /// It was carried home over the sea: the scene is to be loaded again.
            public bool Moved => war.Overseas != war.data.war.at > 0;

            public void Step()
            {
                watch.Restart();
                war.Step(dt);
                if (watch.Elapsed.TotalMilliseconds > worst) (worst, slow) = (watch.Elapsed.TotalMilliseconds, doing);
                least = Mathf.Min(least, P.health);
                played += dt;
            }

            public void Press() { P.usePressed = true; Step(); }

            /// The gun it takes along.
            public void Carry(GunType type)
            {
                var d = war.data.war;
                d.GunOf(type);
                if (!d.guns[(int)type].Finished) d.guns[(int)type] = GunDesign.Ready(type, war.Colour);
                d.carried = (int)type;
                war.shooting.SetGun(d.Gun);
            }

            /// Beside a place, on ground where one can stand.
            public void Beside(Vector3 at, float off = 1.2f)
            {
                for (int i = 0; i < 24; i++)
                {
                    var p = war.Ground(at + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * off);
                    if (!war.finder.Stands(p)) continue;
                    P.Stand(p, 0f);
                    LookAt(war, at + Vector3.up);
                    return;
                }
                P.Stand(at, 0f);
            }

            /// Fights whoever is against it, until this is so, it is beaten, or it takes too long.
            public bool Fight(System.Func<bool> done, float most, Vector3 to)
            {
                least = P.health;
                float began = played;
                int Shots() => war.camps.Hittable.Sum(s => s.fired);
                int Hits() => war.camps.Hittable.Sum(s => s.struck);
                int shots = 0, hits = 0, shot = Shots(), hit = Hits();
                for (float t = 0f; t < most && Awake; t += dt)
                {
                    if (done()) break;
                    Move(to);
                    Step();
                    // (Whoever is gone doesn't count any more.)
                    shots += Mathf.Max(0, Shots() - shot); hits += Mathf.Max(0, Hits() - hit);
                    (shot, hit) = (Shots(), Hits());
                }
                P.LetGo();
                Debug.Log($"[Spork]     {played - began:0} s, at least {least:0} health; they shot {shots} times and hit you or your squad {hits} times");
                return Awake && done();
            }

            void Move(Vector3 to)
            {
                var p = P;
                var at = p.transform.position;
                bool Against(Soldier s) => s.Standing && !s.limping && s.mood != Soldier.Mood.Flee && (s.Side == Side.Raiders || Town != null && Town.hostile);
                Soldier best = null;
                float near = 48f;
                foreach (var s in war.camps.Hittable)
                {
                    if (!Against(s)) continue;
                    float d = Flat(s.at - at).magnitude;
                    if (d < near && (Soldier.Clear(war, p.Eye, s.Middle) || Soldier.Clear(war, p.Eye, s.Eye))) (near, best) = (d, s);
                }
                turnIn -= dt; missIn -= dt; findIn -= dt; press -= dt;
                if (turnIn <= 0f) { turnIn = Random.Range(0.7f, 1.6f); side = -side; }
                // (Its hand isn't steady.)
                if (missIn <= 0f) { missIn = 0.35f; miss = Random.insideUnitCircle * 1.6f; }
                p.aimHeld = p.shootHeld = p.runHeld = false;
                var gate = Town != null && Town.wall != null && Town.hostile && !Town.wall.Broken && !Town.wall.Inside(at) ? Town.wall : null;
                Vector3 aim = best != null ? best.Middle : gate != null ? gate.gate + Vector3.up * 1.2f : to + Vector3.up;
                bool shoots = best != null || gate != null && Flat(gate.gate - at).magnitude < 14f;
                if (shoots)
                {
                    var a = Quaternion.LookRotation(aim - p.Eye).eulerAngles;
                    float yaw = a.y + miss.x, pitch = Mathf.DeltaAngle(0f, a.x) + miss.y;
                    p.yaw = Mathf.MoveTowardsAngle(p.yaw, yaw, 240f * dt);
                    p.pitch = Mathf.MoveTowards(p.pitch, pitch, 180f * dt);
                    p.aimHeld = near > 16f && best != null;
                    if (Mathf.Abs(Mathf.DeltaAngle(p.yaw, yaw)) < 3f && Mathf.Abs(p.pitch - pitch) < 3f)
                    {
                        p.shootHeld = true;
                        if (press <= 0f) { press = 0.3f; p.shootPressed = true; }
                    }
                    bool hurt = p.health < 40f;
                    p.move = new Vector2(side, hurt ? -1f : best != null && near < 7f ? -0.6f : near > (war.data.war.Gun.type == GunType.Shotgun ? 9f : 24f) ? 0.7f : 0f);
                    return;
                }
                // Hurt, it waits where nobody sees it. Otherwise on to the nearest of them, or to the place.
                if (p.health < 70f) { p.move = Vector2.zero; p.duckHeld = true; return; }
                p.duckHeld = false;
                if (findIn <= 0f)
                {
                    findIn = 0.6f;
                    var next = war.camps.Hittable.Where(s => Against(s) && Flat(s.at - to).magnitude < 60f).OrderBy(s => Flat(s.at - at).sqrMagnitude).FirstOrDefault();
                    if (!war.finder.Find(at, next != null ? next.at : to, way)) way.Clear();
                }
                while (way.Count > 0 && Flat(way[0] - at).magnitude < 0.8f) way.RemoveAt(0);
                if (way.Count == 0) { p.move = Vector2.zero; return; }
                p.yaw = Mathf.MoveTowardsAngle(p.yaw, Quaternion.LookRotation(Flat(way[0] - at) + Vector3.forward * 1e-4f).eulerAngles.y, 300f * dt);
                p.pitch = Mathf.MoveTowards(p.pitch, 0f, 90f * dt);
                p.move = Vector2.up;
                p.runHeld = Flat(way[0] - at).magnitude > 6f;
            }
        }

        static void PlayWar(bool peace)
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            string name = peace ? "war whole (peace)" : "war whole (fight)";
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = true;
                Random.InitState(peace ? 11 : 12);
                var me = new Follower();
                void Open()
                {
                    me.war = StartStage<WarStageGame>(WarScenePath);
                    if (me.war.Walking) me.war.Step(Follower.dt);
                }
                /// As it is after closing the game: from the file, by Continue.
                void Continue()
                {
                    me.war.Save();
                    SaveGame.Open(SaveGame.Read());
                    Open();
                }

                // ---------- From the tribe stage to the first steps outside ----------
                StageHandoff.StoreWar(WarStageGame.OnItsOwn(0), false);
                Open();
                for (float t = 0f; t < 60f && !me.war.discovery.CardShowing; t += Follower.dt) me.war.Step(Follower.dt);
                Expect("the discovery is told", me.war.discovery.CardShowing);
                me.war.discovery.makeButton.onClick.Invoke();
                me.war.Step(Follower.dt);
                me.war.maker.Choose(GunType.Pistol);
                me.war.maker.Surprise();
                me.war.maker.Finish();
                Expect("the first gun is made, and the story begins", me.war.story != null && me.war.data.war.Gun.Finished);
                for (float t = 0f; t < 90f && me.war.story != null; t += Follower.dt) me.war.Step(Follower.dt);
                Expect("the story ends, and the lessons say what to do, not the golden line", me.war.story == null && me.war.Walking && me.war.hud.lessons.On && me.war.hud.goal.text == "" && !me.war.hud.goals.marker.gameObject.activeSelf);
                for (int i = 0; i < 40 && me.war.hud.lessons.On; i++) { me.war.player.skipPressed = true; for (int k = 0; k < 60; k++) me.war.Step(Follower.dt); }
                Expect("after the lessons there is a goal", !me.war.hud.lessons.On && me.war.hud.goal.text.StartsWith("Take a camp") && me.war.hud.goals.marker.gameObject.activeSelf);

                // ---------- Nothing but what it says ----------
                var seen = new List<string>();
                var tries = new Dictionary<string, int>();
                string stuck = null, last = "";
                int same = 0, sails = 0, landings = 0;
                bool ended = false;
                while (stuck == null && !ended)
                {
                    var war = me.war;
                    var d = war.data.war;
                    // Beaten: awake again, at home.
                    if (war.fallen > 0f || me.Moved)
                    {
                        for (float t = 0f; t < 25f && !me.Moved && war.fallen > 0f; t += Follower.dt) me.Step();
                        me.beaten++;
                        if (me.Moved) Open();
                        else if (war.fallen > 0f) stuck = "never wakes up";
                        continue;
                    }
                    if (war.story != null)
                    {
                        for (float t = 0f; t < 90f && !war.story.CardShowing; t += Follower.dt) war.Step(Follower.dt);
                        ended = war.story.ending && war.story.CardShowing;
                        if (!ended) stuck = "the end has no card";
                        break;
                    }
                    var (words, where, danger) = war.hud.goals.Now();
                    me.doing = words;
                    string plain = words.Split('(')[0].Trim(), key = d.at + " " + plain;
                    if (key != last) { Debug.Log($"[Spork]   {me.played / 60f:0.0} min, island {d.at}: {words}"); (last, same) = (key, 0); if (!seen.Contains(plain)) seen.Add(plain); }
                    if (++same > 25) { stuck = $"island {d.at}: \"{words}\" can't be done"; break; }
                    if (words == "")
                    {
                        if (!d.AllSettled || war.Overseas) { stuck = $"island {d.at}: there is no goal"; break; }
                        for (float t = 0f; t < WarStageGame.EndPause + 20f && war.story == null; t += Follower.dt) me.Step();
                        continue;
                    }
                    if (where == null) { stuck = $"\"{words}\" has no place"; break; }
                    var at = where.Value;
                    var town = war.camps.town;
                    // Whoever loses the same fight again and again gets help here, so the rest can be checked too.
                    tries.TryGetValue(key, out int lost);
                    if (lost >= 3) foreach (var s in war.camps.Hittable) if (s.Side == Side.Raiders || town != null && town.hostile) s.health = Mathf.Min(s.health, 25f);
                    void Lost() { if (!me.Awake) tries[key] = lost + 1; }

                    if (words.StartsWith("Raise your flag"))
                    {
                        me.Beside(at);
                        me.Press();
                        PassView(war);
                        // (Closing the game loses nothing.)
                        for (int i = 0; i < Isles.Many; i++) d.TownOf(i);
                        string was = JsonUtility.ToJson(war.data.war);
                        if (d.CampsOf(d.at).Count == 1)
                        {
                            Continue();
                            for (int i = 0; i < Isles.Many; i++) me.war.data.war.TownOf(i);
                            string now = JsonUtility.ToJson(me.war.data.war);
                            int k = Enumerable.Range(0, Mathf.Min(was.Length, now.Length)).FirstOrDefault(i => was[i] != now[i]);
                            if (now != was) { stuck = $"Continue brings back something else: {was.Substring(Mathf.Max(0, k - 60), Mathf.Min(120, was.Length - Mathf.Max(0, k - 60)))} >>> {now.Substring(Mathf.Max(0, k - 60), Mathf.Min(120, now.Length - Mathf.Max(0, k - 60)))}"; break; }
                        }
                    }
                    else if (words.StartsWith("Wait in your village"))
                    {
                        if (Flat(war.player.transform.position - at).magnitude > 20f) me.Beside(at, 5f);
                        for (float t = 0f; t < Landing.CalmFor + 5f && war.camps.landing.Soon; t += Follower.dt) me.Step();
                    }
                    else if (words.StartsWith("Get ready"))
                    {
                        landings++;
                        for (float t = 0f; t < 30f && war.camps.landing.stage == Landing.Stage.Sailing; t += Follower.dt) me.Step();
                    }
                    else if (words.StartsWith("Defend") || words.StartsWith("They pull"))
                    {
                        me.Carry(GunType.Fast);
                        me.Beside(war.camps.landing.flag.at, 5f);
                        me.Fight(() => !war.camps.landing.On, 150f, war.camps.landing.flag.at);
                        Lost();
                    }
                    else if (words.StartsWith("Beat the raiders"))
                    {
                        me.Beside(town.at, 6f);
                        if (war.player.gunAway) war.player.hidePressed = true;
                        me.Fight(() => town.raid == null, 150f, town.at);
                        Lost();
                    }
                    else if (words.StartsWith("Take"))
                    {
                        var camp = war.camps.all.Where(c => !c.taken).OrderBy(c => Flat(c.at - at).magnitude).First();
                        me.Carry(d.camps.Count == 0 && d.at == 0 ? GunType.Pistol : GunType.Fast);
                        if (war.player.gunAway) war.player.hidePressed = true;
                        if (!StandOff(war, camp.at, 32f)) me.Beside(camp.at, 32f);
                        me.Fight(() => camp.Empty && !war.camps.Fighting, 150f, camp.at);
                        Lost();
                    }
                    else if (words.StartsWith("Meet") || words.StartsWith("Tell") || words.StartsWith("Bring") || words.StartsWith("Talk") || words.StartsWith("Say sorry") || words.StartsWith("Give the chief"))
                    {
                        if (!peace)
                        {
                            // No talking: a shot at one of them.
                            me.Carry(town.wall != null ? GunType.Shotgun : GunType.Fast);
                            if (war.player.gunAway) war.player.hidePressed = true;
                            if (town.wall != null) StandBeforeGate(war, 11f); else StandOff(war, town.at, 24f);
                            me.Step();
                            town.Wronged();
                            continue;
                        }
                        if (!war.player.gunAway) { war.player.hidePressed = true; me.Step(); }
                        if (town.wall != null) { StandBeforeGate(war, 5f); for (float t = 0f; t < 6f; t += Follower.dt) me.Step(); }
                        StandByChief(war);
                        for (float t = 0f; t < 8f && !town.CanTalk; t += Follower.dt) me.Step();
                        StandByChief(war);
                        if ((words.StartsWith("Give") ? GiveAll(war) : Listen(war)) == "") for (float t = 0f; t < 5f; t += Follower.dt) me.Step();
                    }
                    else if (words.StartsWith("Find"))
                    {
                        me.Beside(at);
                        me.Step();
                        me.Press();
                    }
                    else if (words.StartsWith("Beat the town"))
                    {
                        me.Carry(town.wall != null && !town.wall.Broken ? GunType.Shotgun : GunType.Fast);
                        if (war.player.gunAway) war.player.hidePressed = true;
                        if (town.wall != null) StandBeforeGate(war, 11f); else if (!StandOff(war, town.at, 34f)) me.Beside(town.at, 34f);
                        me.Step();
                        me.Fight(() => town.GivesUp || town.save.state != 0, 200f, town.at);
                        Lost();
                    }
                    else if (words.StartsWith("Sail"))
                    {
                        // To the island whose name it says.
                        int to = words.StartsWith("Sail home") ? 0 : 1 + d.isles.FindIndex(i => words.Contains(i.tribe.name));
                        if (to == 0 && !war.Overseas || to == d.at) { stuck = $"\"{words}\" is no other island"; break; }
                        // At home the boats may come first.
                        if (!war.Overseas && war.camps.landing.crew != null && war.camps.landing.stage == Landing.Stage.Waiting)
                        {
                            me.Beside(war.startAt, 1f);
                            for (float t = 0f; t < Landing.CalmFor + 5f && war.camps.landing.stage == Landing.Stage.Waiting; t += Follower.dt) me.Step();
                            if (war.camps.landing.On) continue;
                        }
                        if (war.camps.Fighting) me.Fight(() => !war.camps.Fighting, 60f, war.boat.beach);
                        if (!me.Awake) continue;
                        me.war = SailOver(war, to);
                        sails++;
                        if (me.war.data.war.at != to) { stuck = "the boat doesn't get there"; break; }
                        for (float t = 0f; t < 10f && me.war.Sailing; t += Follower.dt) me.Step();
                    }
                    else stuck = $"nobody knows how to do \"{words}\"";
                }
                var end = me.war.data.war;
                Expect($"following only the goals, it gets to the end{(stuck != null ? ": " + stuck : "")}", ended && stuck == null);
                Expect($"with {(peace ? "two" : "no")} peaces ({string.Join(", ", Enumerable.Range(0, 4).Select(i => end.TownOf(i).state == 1 ? "peace" : end.TownOf(i).state == 2 ? "beaten" : "open"))})", Enumerable.Range(0, 4).Count(i => end.TownOf(i).state == 1) == (peace ? 2 : 0) && end.AllSettled);
                // (Each of the two tribes comes once, and once more if you couldn't keep your flag up.)
                int flags = tries.Where(k => k.Key.StartsWith("0 Defend") || k.Key.StartsWith("0 They pull")).Sum(k => k.Value);
                Expect($"and it is saved ({sails} times over the sea, {landings} times boats came, {flags} times you couldn't stop them)", landings >= 2 && landings <= 2 + Mathf.Min(2, flags) && end.ended && SaveGame.Read().war.ended && SaveGame.Read().war.AllSettled);
                Expect($"it asked for {seen.Count} different things", seen.Count > 6);
                string hard = string.Join("; ", tries.Select(k => $"{k.Key} x{k.Value}"));
                Debug.Log($"[Spork] it takes {me.played / 60f:0} minutes without the ways and the talks, and was beaten {me.beaten} times{(hard != "" ? $" ({hard})" : "")}; the slowest step took {me.worst:0} ms ({me.slow})");
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = true; Island.Use(0); }
            Debug.Log(fails == 0 ? $"[Spork] {name} check PASSED" : $"[Spork] {name} check FAILED x{fails}");
        }
    }
}

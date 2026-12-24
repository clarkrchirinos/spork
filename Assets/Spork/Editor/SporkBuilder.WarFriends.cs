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
    /// The tribe that comes to help its friends: its check and its pictures.
    public static partial class SporkBuilder
    {
        /// Close to the town, and one of its guards has seen you. Gives back how long it takes until their friends are there.
        static double worstAttack;
        static float Attack(WarStageGame war)
        {
            const float dt = 1f / 60f;
            var town = war.camps.town;
            StandOff(war, town.at, 22f);
            float t = 0f;
            for (; t < 25f && !town.FriendsHere; t += dt)
            {
                war.player.health = 100f;
                if (!town.post.Fighting) town.post.soldiers.First(s => !s.perch && s.Able).Alarm(war.player.transform.position);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                war.Step(dt);
                worstAttack = watch.Elapsed.TotalMilliseconds;
            }
            return t;
        }

        [MenuItem("Spork/Check Friends")]
        public static void CheckFriends()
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
                FirstPerson p = null;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { p.health = 100f; war.Step(dt); } }
                void Open(int k, int map = 0, System.Action<WarSave> with = null)
                {
                    Random.InitState(6);
                    war = OpenAbroad(k, map, with);
                    war.camps.squad.StayHome();
                    (town, p) = (war.camps.town, war.player);
                }
                void Beat(Soldier s) { for (int i = 0; i < 20 && s.Able; i++) { s.lowered = 9f; s.Hit(60f, p.transform.position, s.Middle); } }

                foreach (int map in new[] { 0, 12345 })
                    foreach (int k in new[] { Kin.Guns, Kin.Best })
                    {
                        Open(k, map);
                        int other = k == Kin.Guns ? Kin.Best : Kin.Guns;
                        var them = war.data.war.isles[other - 1];
                        string at = $"game {map}, the {town.Name}";
                        Expect($"{at}: before you attack nobody else is there", town.friends != null && !town.FriendsHere && !town.friends.root.gameObject.activeSelf && !war.camps.Hittable.Any(s => s.camp == town.friends));
                        float after = Attack(war);
                        Expect($"{at}: {after:0} s into the fight {town.friends.soldiers.Count} of the {them.tribe.name} come, in their own colour", town.FriendsHere && after < 15f && town.friends.soldiers.Count == Town.FriendsMost && town.friends.looks == them.tribe.design && town.friends.colour == TribeColours.All[them.colour] && town.friends.colour != town.post.colour);
                        if (!town.FriendsHere) continue;
                        Expect($"{at}: that costs no hitch ({worstAttack:0} ms)", worstAttack < 40);
                        float off = town.friends.soldiers.Min(s => s.Away);
                        Expect($"{at}: the news says so, and they begin {off:0} m away on good ground", war.hud.events.Last.Contains(them.tribe.name) && war.hud.events.Last.Contains(town.Name) && off > 20f && town.friends.soldiers.All(s => war.finder.Stands(s.at)));
                        float near = off;
                        int shots = 0;
                        bool stuck = false;
                        for (float t = 0f; t < 40f; t += dt)
                        {
                            p.health = 100f;
                            war.Step(dt);
                            near = Mathf.Min(near, town.friends.soldiers.Min(s => s.Away));
                            shots = town.friends.soldiers.Sum(s => s.fired);
                            stuck |= town.friends.soldiers.Any(s => s.Able && ReferenceEquals(s.foe, null) == false && !ReferenceEquals(s.foe, p));
                        }
                        Expect($"{at}: they come nearer ({near:0} m) and shoot at you ({shots} shots), and at nobody else", (near < off - 8f || near < 20f) && shots > 0 && !stuck);
                        Expect($"{at}: you can hit them", town.friends.soldiers.All(s => war.camps.Hittable.Contains(s)));
                        var one = town.friends.soldiers[0];
                        Beat(one);
                        Expect($"{at}: and beat them", !one.Able);
                        // The town lost: the others run, and don't stand in the way of your flag.
                        foreach (var s in town.post.soldiers) Beat(s);
                        town.post.reserve.Off();
                        Run(0.3f);
                        Expect($"{at}: the town gives up, though some of them are left, and they run", town.GivesUp && town.friends.Up == 0 && town.friends.soldiers.Any(s => s.mood == Soldier.Mood.Flee));
                        p.Stand(town.post.flagAt + Vector3.right * 1.2f, 0f);
                        p.usePressed = true;
                        war.Step(dt);
                        PassView(war);
                        Expect($"{at}: your flag goes up", town.IsBeaten);
                        Run(18f);
                        Expect($"{at}: then they are gone", !town.FriendsHere && !war.camps.Fighting);
                    }

                // ---------- Not always ----------
                Open(Kin.Best);
                Attack(war);
                bool here = town.FriendsHere;
                war.camps.Again();
                Expect("beaten yourself, they go too", here && !town.FriendsHere);
                float again = Attack(war);
                Expect($"and they come again the next time ({again:0} s)", town.FriendsHere);
                foreach (int state in new[] { 1, 2 })
                {
                    Open(Kin.Best, 0, w => w.isles[Kin.Guns - 1].town.state = state);
                    Attack(war);
                    Expect($"once their own town is {(state == 1 ? "your friend" : "yours")}, nobody comes", !town.FriendsHere);
                }
                Open(Kin.Walls);
                Expect("those with the thick walls have no such friends", town.friends == null);
                war = OpenOutside();
                Expect("nor has the town at home", war.camps.town.friends == null);
            }
            finally { AutoSave.On = true; SaveGame.pathOverride = null; Island.Use(0); }
            Debug.Log("[Spork] friends check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures: the friends that come (113a and on).
        public static void RenderFriendsPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "113*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                int n = 0;
                WarStageGame war = null;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { war.player.health = 100f; war.Step(dt); } }
                void Shoot(string what)
                {
                    UiKit.CaptureWith(war.hud.canvas, war.cam);
                    Canvas.ForceUpdateCanvases();
                    war.hud.Step(0f);
                    string file = Path.Combine(outDir, $"113{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    war.hud.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                foreach (int k in new[] { Kin.Guns, Kin.Best })
                {
                    Random.InitState(6);
                    war = OpenAbroad(k);
                    war.camps.squad.StayHome();
                    Attack(war);
                    var t = war.camps.town;
                    LookAt(war, t.FriendsAt + Vector3.up);
                    war.Step(dt);
                    Shoot("friends-news-" + k);
                    for (float s = 0f; s < 30f && t.friends.soldiers.Min(x => x.Away) > 11f; s += dt) { war.player.health = 100f; war.Step(dt); }
                    LookAt(war, t.friends.soldiers.OrderBy(x => x.Away).First().Middle);
                    war.Step(dt);
                    Shoot("friends-near-" + k);
                }
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

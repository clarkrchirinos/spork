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
    /// The boat, the sea map and the other islands: their check and their pictures.
    public static partial class SporkBuilder
    {
        /// Beside your boat, looking out to sea.
        static void StandByBoat(WarStageGame war)
        {
            war.player.Stand(war.boat.beach, 0f);
            LookAt(war, war.boat.dock + Vector3.up);
        }

        /// Sails there the way a player does, and starts on the other side.
        static WarStageGame SailOver(WarStageGame war, int island)
        {
            StandByBoat(war);
            war.player.usePressed = true;
            war.Step(1f / 60f);
            war.map.sail[island].onClick.Invoke();
            for (int i = 0; i < 600 && war.Sailing; i++) war.Step(1f / 60f);
            return StartStage<WarStageGame>(WarScenePath);
        }

        /// Check: the other islands. Different ones and tribes, always the same in one game; three camps and a beach on each; the
        /// map; sailing there and back keeps everything; not in a fight; beaten away; Continue; old saves.
        [MenuItem("Spork/Check Isles")]
        public static void CheckIsles()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                WarStageGame war = null;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) war.Step(dt); }
                var way = new List<Vector3>();
                // ---------- The islands of four games ----------
                double slowest = 0;
                foreach (int map in new[] { 0, 783555717, 12345, 521552365 })
                {
                    war = OpenOutside(null, map);
                    var w = war.data.war;
                    var names = w.isles.Select(i => i.tribe.name).Append(w.town.tribe.name).ToList();
                    var colours = w.isles.Select(i => i.colour).Append(w.town.colour).Append(w.colour).ToList();
                    Expect($"game {map}: three more islands ({string.Join(", ", w.isles.Select(i => i.tribe.name))}), all tribes, colours and islands different; the last one is the raiders'", w.isles.Count == 3 && names.Distinct().Count() == 4 && colours.Distinct().Count() == 5 && w.isles.Select(i => i.map).Append(map).Distinct().Count() == 4 && w.isles[2].tribe.name == w.raiders.name);
                    var beach = war.boat.beach;
                    Expect($"game {map}: your boat lies {Flat(beach - war.startAt).magnitude:0} m from home, in the water, and one can walk there", war.finder.Find(war.startAt, beach, way) && Island.Depth(war.boat.dock.x, war.boat.dock.z) > 0.3f && Flat(beach - war.startAt).magnitude < 120f);
                    var again = WarStageGame.OnItsOwn(map);
                    war = OpenOutside(null, map, again);
                    Expect($"game {map}: the same islands every time", war.data.war.isles.Select(i => i.map).SequenceEqual(w.isles.Select(i => i.map)));
                    for (int k = 1; k < Isles.Many; k++)
                    {
                        var d = WarStageGame.OnItsOwn(map);
                        d.war.isles = w.isles;
                        d.war.raiders = w.raiders; d.war.raiderColour = w.raiderColour; d.war.town = w.town;
                        d.war.at = k;
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        war = OpenOutside(null, map, d);
                        slowest = System.Math.Max(slowest, watch.Elapsed.TotalSeconds);
                        var all = war.camps.all;
                        Expect($"game {map}, island {k}: {all.Count} camps with {string.Join(", ", all.Select(c => c.soldiers.Count))} in them, {all.Min(c => Flat(c.at - war.startAt).magnitude):0} m or more from the beach, and one can walk to each and back",
                            Island.Map == w.isles[k - 1].map && all.Count == 3 && all.All(c => c.soldiers.Count >= 4 && c.soldiers.All(s => war.finder.Stands(s.at)) && war.finder.Find(war.startAt, c.at + Vector3.forward * 1.6f, way) && war.finder.Find(c.benchAt + Flat(c.at - c.benchAt).normalized * 1.6f, war.boat.beach, way)));
                        Expect($"game {map}, island {k}: a town, but no village or targets here; a workbench and the boat near where you stand", war.camps.town != null && war.camps.town.kind == k && war.Targets.Count == 0 && war.discovery == null && war.finder.Stands(war.startAt) && Flat(war.boat.beach - war.startAt).magnitude < 14f && Flat(war.bench.position - war.startAt).magnitude < 12f && war.squadThere());
                    }
                }
                Expect($"an island is there in {slowest:0.0} s at most", slowest < 6.0);

                // ---------- Sailing ----------
                AutoSave.On = true;
                var data = WarStageGame.OnItsOwn(0);
                data.war.discovered = true;
                data.war.GunOf(GunType.Pistol);
                data.war.guns[0] = GunDesign.Ready(GunType.Pistol, Color.white);
                StageHandoff.StoreWar(data, false);
                war = StartStage<WarStageGame>(WarScenePath);
                Win(war, war.camps.all[0]);
                war.data.war.squad[1].gun = (int)GunType.Fast;
                var mates = war.data.war.squad.Select(m => m.name).ToList();
                StandByBoat(war);
                war.Step(dt);
                Expect("beside the boat the screen says what E does", war.hud.prompt.text.Contains("sail"));
                war.camps.all[1].soldiers[0].Alarm(war.player.transform.position);
                war.player.usePressed = true;
                war.Step(dt);
                Expect("not in a fight", !war.map.IsOpen);
                war.camps.Again();
                war.player.usePressed = true;
                war.Step(dt);
                Expect("then the map opens: three islands to sail to, and you are here", war.map.IsOpen && war.map.sail.Select(b => b.gameObject.activeSelf).SequenceEqual(new[] { false, true, true, true }) && war.map.here[0].gameObject.activeSelf && war.map.camps[0].text.Contains("1 of 3") && war.map.camps[2].text.Contains("haven't"));
                int loads = Spork.Menu.MainMenu.Loads;
                war.map.sail[2].onClick.Invoke();
                Expect("you go on board", war.Sailing && !war.map.IsOpen);
                Run(2.6f);
                Expect("your squad stands on the boat with you", war.camps.squad.members.All(m => m.soldier.gameObject.activeSelf && Flat(m.soldier.at - war.boat.raft.position).magnitude < 4.5f && m.soldier.at.y > 0.2f) && Flat(war.cam.transform.position - war.boat.raft.position).magnitude < 4.5f && !war.hands.gameObject.activeSelf);
                Run(Boat.LeaveFor);
                Expect("and off you are", Spork.Menu.MainMenu.Loads == loads + 1 && war.data.war.at == 2);
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("on the other side you come in from the sea", war.Sailing && war.data.war.at == 2 && Island.Map == war.data.war.isles[1].map);
                Run(Boat.ArriveFor + 0.2f);
                Expect("and stand on the beach with your gun and your squad", !war.Sailing && Flat(war.player.transform.position - war.startAt).magnitude < 0.5f && war.hands.gameObject.activeSelf && !war.player.gunAway && war.camps.squad.members.Select(m => m.mate.name).SequenceEqual(mates) && war.camps.squad.members[1].soldier.gun.design.type == GunType.Fast && war.camps.squad.members.All(m => m.soldier.Away < 10f && m.soldier.deck == null));
                Run(1f);
                Expect("the news says whose island it is", war.hud.events.Last.Contains(war.data.war.isles[1].tribe.name));
                Expect("the workbench there works", war.NearBench(12f));
                Win(war, war.camps.all[1]);
                Expect("a camp taken there counts there", war.data.war.isles[1].camps.SequenceEqual(new[] { 1 }) && war.data.war.camps.SequenceEqual(new[] { 0 }));

                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("Continue: still on that island, and the camp is yours", war.data.war.at == 2 && !war.Sailing && war.camps.all[1].taken && !war.camps.all[0].taken);
                war = SailOver(war, 0);
                Run(Boat.ArriveFor + 0.3f);
                Expect("home again: your village, and everything as you left it", war.data.war.at == 0 && war.discovery != null && war.camps.town != null && war.camps.all[0].taken && !war.camps.all[1].taken && Flat(war.player.transform.position - war.startAt).magnitude < 0.5f && Island.Map == 0);

                // ---------- Beaten far away ----------
                war = SailOver(war, 3);
                Run(Boat.ArriveFor + 0.3f);
                Expect("the hardest island has the most enemies", war.camps.all.Sum(c => c.soldiers.Count) == 15);
                Random.InitState(3);
                war.player.Hurt(999f, war.player.transform.position + Vector3.forward * 5f);
                Run(WarStageGame.DarkFor + Squad.CarryFor + 0.1f);
                int left = war.data.war.squad.Count, lost = war.data.war.lost.Count;
                Expect("beaten there, it is home you go", war.data.war.at == 0);
                war = StartStage<WarStageGame>(WarScenePath);
                Run(0.2f);
                Expect($"and you wake up in your village, with those who got there ({left} of 4)", !war.Sailing && !war.Overseas && war.camps.squad.members.Count == left && left + lost == 4 && war.player.health == FirstPerson.Most && war.data.war.tell.Count == 0 && war.hud.events.Last.Contains("wake up at home"));

                // ---------- A save from before there were islands ----------
                var old = WarStageGame.OnItsOwn(12345);
                old.war.discovered = true;
                old.war.GunOf(GunType.Pistol);
                old.war.guns[0] = GunDesign.Ready(GunType.Pistol, Color.white);
                old.war.camps.Add(0);
                old.war.isles = null;
                StageHandoff.StoreWar(old, false);
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("an older save gets its islands, and keeps its camps", war.data.war.isles.Count == 3 && war.data.war.at == 0 && war.camps.all[0].taken);

                // The tribes of the tribe stage.
                AutoSave.On = false;
                var friendly = WarStageGame.OnItsOwn(0);
                friendly.tribe = new TribeSave();
                var picks = Spork.Creature.TribeLibrary.Pick(4, new System.Random(3));
                for (int i = 0; i < 4; i++) friendly.tribe.strangers.Add(new StrangerTribe { entry = picks[i], friends = new[] { 20f, 90f, 5f, 50f }[i], colour = i + 1 });
                war = OpenOutside(null, 0, friendly);
                // (But the Rumblers live by the mountain of fire, whoever likes you how much.)
                var ranks = Enumerable.Range(0, 4).OrderByDescending(i => friendly.tribe.strangers[i].friends).Select(i => picks[i].name).ToList();
                bool fiery = ranks.Remove(TribeColours.Fiery);
                var homes = war.data.war.isles.Select(i => i.tribe.name).ToList();
                Debug.Log($"[Spork]   who likes you most: {string.Join(", ", ranks)}; at home {war.data.war.town.tribe.name}, then {string.Join(", ", homes)}; the camps are of the {war.data.war.raiders.name}");
                Expect("your best friends live nearest, your second best have the thick walls, then the Rumblers or the next ones with the big guns, then the ones who like you least",
                    war.data.war.town.tribe.name == ranks[0] && homes.SequenceEqual(new[] { ranks[1], fiery ? TribeColours.Fiery : ranks[2], ranks.Last() }));
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] isles check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        static bool squadThere(this WarStageGame war) => war.camps.squad.members.Count == 4 && war.camps.squad.members.All(m => Flat(m.soldier.at - war.startAt).magnitude < 12f);

        /// Pictures of the boat, the map and the islands (105a and on).
        public static void RenderIslePreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "105*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(5);
                var war = OpenOutside();
                int n = 0;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) war.Step(dt); }
                void Shoot(string what, Canvas c)
                {
                    UiKit.CaptureWith(c, war.cam);
                    Canvas.ForceUpdateCanvases();
                    string file = Path.Combine(outDir, $"105{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    c.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                Run(1.5f);
                war.player.Stand(war.Ground(war.boat.beach - war.boat.away * 6f), 0f);
                LookAt(war, war.boat.dock + Vector3.up * 1.5f);
                Run(0.6f);
                Shoot("boat", war.hud.canvas);
                StandByBoat(war);
                war.player.usePressed = true;
                war.Step(dt);
                Shoot("map", war.map.canvas);
                war.map.sail[1].onClick.Invoke();
                Run(0.9f);
                Shoot("leaving", war.hud.canvas);
                Run(2.6f);
                Shoot("leaving-later", war.hud.canvas);
                Run(3f);
                for (int k = 1; k < Isles.Many; k++)
                {
                    war = StartStage<WarStageGame>(WarScenePath);
                    Run(1.6f);
                    Shoot("arriving-" + k, war.hud.canvas);
                    Run(3.6f);
                    Shoot("landed-" + k, war.hud.canvas);
                    var c = war.camps.all[k - 1];
                    war.finder.Snap(war.Ground(c.at + Flat(war.startAt - c.at).normalized * 24f), 8f, out var p);
                    war.player.Stand(p, 0f);
                    LookAt(war, c.at + Vector3.up * 1.2f);
                    war.Step(dt);
                    Shoot("camp-" + k, war.hud.canvas);
                    if (k == 3) break;
                    war.camps.Again();
                    StandByBoat(war);
                    war.boat.Leave(k + 1);
                    Run(Boat.LeaveFor + 0.2f);
                }
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

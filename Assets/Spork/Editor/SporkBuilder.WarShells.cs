using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Shells in the war stage, and what they buy: their check and their pictures.
    public static partial class SporkBuilder
    {
        /// G beside the chief, and everything that is said to it.
        static string GiveAll(WarStageGame war)
        {
            war.player.givePressed = true;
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

        /// Check: shells on the beaches of twelve islands, and a basket in every camp.
        [MenuItem("Spork/Check Shell Isles")]
        public static void CheckShellIsles()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                var way = new List<Vector3>();
                foreach (int map in new[] { 783555717, 12345, 0 })
                    for (int k = 0; k < Isles.Many; k++)
                    {
                        Random.InitState(6);
                        var war = k == 0 ? OpenOutside(null, map) : OpenAbroad(k, map);
                        var hunt = war.camps.hunt;
                        var wrong = hunt.all.Where(s => Island.Depth(s.at.x, s.at.z) > -0.1f || !war.finder.Stands(s.at) || s.at.y > 1.6f).ToList();
                        int near = hunt.all.Count(s => Flat(s.at - war.boat.beach).magnitude < 14f);
                        float apart = 0f;
                        var round = hunt.all.Select(s => Mathf.Atan2(s.at.z, s.at.x) * Mathf.Rad2Deg).OrderBy(a => a).ToList();
                        for (int i = 0; i < round.Count; i++) apart = Mathf.Max(apart, Mathf.Repeat(round[(i + 1) % round.Count] - round[i], 360f));
                        var full = war.camps.all.Where(c => c.shells > 0 && c.basket != null && c.heap.gameObject.activeSelf).ToList();
                        // (Room for you to stand beside it, on several sides, and a way there.)
                        var free = full.Where(c => Enumerable.Range(0, 24).Select(i => war.Ground(c.basketAt + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * 1.4f)).Where(q => war.Free(q, FirstPerson.Radius) && war.finder.Stands(q)).ToList() is var sides && sides.Count >= 6 && sides.Exists(q => war.finder.Find(war.startAt, q, way))).ToList();
                        Expect($"game {map}, island {k}: {hunt.all.Count} shells on dry sand, {near} near the boat, never more than {apart:0} degrees without one; {full.Count} baskets with {string.Join(", ", full.Select(c => c.shells))}, {free.Count} of them within reach", hunt.all.Count >= 35 && wrong.Count == 0 && near >= 1 && apart < 75f && full.Count == war.camps.all.Count && free.Count == full.Count);
                    }
            }
            finally { SaveGame.pathOverride = null; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log("[Spork] shell isles check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: whoever lives on the island with the mountain of fire is orange, or yellow if you are, in new games and old ones, and
        /// everybody still has a colour of their own; in the tribe stage the Rumblers wear it already.
        [MenuItem("Spork/Check Rumblers")]
        public static void CheckRumblers()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            string[] colour = { "red", "orange", "yellow", "green", "teal", "blue", "purple", "pink" };
            bool Like(CreatureDesign d, int c)
            {
                // (A version of your creature takes on the hue of its tribe.)
                Color.RGBToHSV(d.bodyColor, out float h, out _, out _);
                Color.RGBToHSV(TribeColours.All[c], out float w, out _, out _);
                float off = Mathf.Abs(h - w);
                return Mathf.Min(off, 1f - off) < 0.03f;
            }
            void All(string what, WarStageGame war, int you)
            {
                var w = war.data.war;
                int want = you == 1 ? 2 : 1;
                var all = w.isles.Select(i => i.colour).Append(w.town.colour).Append(w.colour).ToList();
                Expect($"{what}: you are {colour[you]}, the {w.isles[1].tribe.name} on the mountain of fire are {colour[w.isles[1].colour]}, the others {colour[w.town.colour]}, {colour[w.isles[0].colour]} and {colour[w.isles[2].colour]}", w.colour == you && w.isles[1].colour == want && all.Distinct().Count() == 5 && w.raiderColour == w.isles[2].colour);
                Expect("  and each looks like its colour", Like(w.town.tribe.design, w.town.colour) && w.isles.All(i => Like(i.tribe.design, i.colour)) && Like(w.raiders.design, w.raiderColour) && (w.at == 0 ? war.camps.town.post.colour == TribeColours.All[w.town.colour] : war.camps.town.post.colour == TribeColours.All[w.isles[w.at - 1].colour]));
            }
            try
            {
                AutoSave.On = false;
                foreach (int you in new[] { 0, 1, 2, 4 })
                {
                    var d = WarStageGame.OnItsOwn(0);
                    d.war.colour = you;
                    All("a new game", OpenOutside(null, 0, d), you);
                }
                // An older game, where everything had other colours: like the one of whoever asked for this.
                foreach (int you in new[] { 0, 1 })
                {
                    var d = WarStageGame.OnItsOwn(0);
                    d.war.colour = you;
                    d = OpenOutside(null, 0, d).data;
                    var w = d.war;
                    int other = you == 1 ? 2 : 1;
                    (w.town.colour, w.isles[0].colour, w.isles[1].colour, w.isles[2].colour, w.raiderColour) = (5, other, 3, 7, 7);
                    foreach (var i in w.isles) i.tribe.design = Kin.Of(w.chief, w.isles.IndexOf(i) + 1, TribeColours.All[i.colour]);
                    w.town.tribe.design = Kin.Of(w.chief, Kin.Village, TribeColours.All[5]);
                    w.raiders.design = Kin.Of(w.chief, Kin.Best, TribeColours.All[7]);
                    var maps = w.isles.Select(i => i.map).ToList();
                    w.at = 2;
                    var war = OpenOutside(null, 0, d);
                    All("an older game", war, you);
                    w = war.data.war;
                    Expect("  the tribe that had it wears theirs now, the rest is as it was", w.isles[0].colour == 3 && w.town.colour == 5 && w.raiderColour == 7 && w.isles.Select(i => i.map).SequenceEqual(maps));
                }
                // The Rumblers go there if they are among those you met, however much they like you.
                for (int best = 0; best < 4; best++)
                {
                    var d = WarStageGame.OnItsOwn(0);
                    d.tribe = new TribeSave();
                    var four = TribeLibrary.StandIns();
                    for (int i = 0; i < 4; i++) d.tribe.strangers.Add(new StrangerTribe { entry = four[(i + best) % 4].Clone(), friends = 90f - i * 25f, colour = i + 4 });
                    var war = OpenOutside(null, 0, d);
                    var w = war.data.war;
                    Expect($"met all four, best friends the {four[best].name}: the {w.isles[1].tribe.name} have the mountain of fire", w.isles[1].tribe.name == "Rumblers" && w.isles.Select(i => i.tribe.name).Append(w.town.tribe.name).Distinct().Count() == 4);
                }
                // In the tribe stage.
                foreach (int you in new[] { 0, 1 })
                {
                    TribeLibrary.UseForNow(new List<TribeEntry>());
                    var tribe = OpenTribeStage();
                    tribe.home.colour = you;
                    tribe.strangers.Begin(3);
                    var r = tribe.strangers.tribes.First(t => t.entry.name == "Rumblers");
                    Expect($"tribe stage, you are {colour[you]}: the Rumblers are {colour[r.colour]}, and all colours are different", r.colour == (you == 1 ? 2 : 1) && tribe.strangers.tribes.Select(t => t.colour).Append(you).Distinct().Count() == 5);
                }
            }
            finally { TribeLibrary.Load(); AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] rumblers check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: picking shells up, new ones; the baskets of the camps; paying for the trust of
        /// both towns, at once, bit by bit, after some of the three things, and to be forgiven; the words, the goal, saving.
        [MenuItem("Spork/Check Shells")]
        public static void CheckShells()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                WarStageGame war = null;
                FirstPerson p = null;
                Town town = null;
                ShellHunt hunt = null;
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Use(WarStageGame w) { war = w; p = war.player; town = war.camps.town; hunt = war.camps.hunt; war.camps.squad.StayHome(); }

                // ---------- Picking them up ----------
                Random.InitState(6);
                Use(OpenOutside());
                war.camps.Disband();
                Expect("you begin with none when there was no village before", war.data.war.shells == 0 && war.hud.shellCount.text == "0" && war.hud.purse.gameObject.activeInHierarchy);
                var one = hunt.all[0];
                p.Stand(war.Ground(one.at - Flat(one.at).normalized * 5f), 0f);
                Run(0.5f);
                Expect("from 5 m it stays where it is, to be seen", one.Lies && one.thing.gameObject.activeSelf);
                int steps = 0;
                int before = war.data.war.shells;
                for (; steps < 240 && one.Lies; steps++) { LookAt(war, one.at); p.move = Vector2.up; war.Step(dt); }
                p.LetGo();
                Run(0.5f);
                Expect($"walk over it, and it is yours ({steps * dt:0.0} s)", !one.Lies && war.data.war.shells > before && !one.thing.gameObject.activeSelf && war.hud.shellCount.text == war.data.war.shells.ToString());
                Expect("the first one is explained in the news", war.hud.events.Last.Contains("Shells!"));
                Run(ShellHunt.BackAfter * 0.3f);
                Expect("no other one comes at once", !one.Lies);
                float wait = 0f;
                p.Stand(war.Ground(one.at - Flat(one.at).normalized * 9f), 0f);
                for (; wait < 200f; wait += 0.25f) hunt.Step(0.25f);
                Expect("nor while you stand there", !one.Lies);
                p.Stand(war.startAt, 0f);
                for (wait = 0f; wait < 200f && !one.Lies; wait += 0.25f) hunt.Step(0.25f);
                Expect("but when you are away the sea brings another", one.Lies && Flat(one.at - war.startAt).magnitude > ShellHunt.BackFrom);

                // ---------- Baskets ----------
                var camp = war.camps.all[0];
                int inside = camp.shells, had = war.data.war.shells;
                p.Stand(war.Ground(camp.basketAt + Flat(camp.at - camp.basketAt).normalized * 1.2f), 0f);
                war.Step(0f);
                Expect($"at the basket of a camp that isn't yours: \"{war.hud.prompt.text}\"", hunt.AtBasket == camp && !camp.taken && war.hud.prompt.text.Contains("take the shells"));
                p.usePressed = true;
                war.Step(dt);
                Expect($"E takes all {inside}, and it is empty", inside >= 5 && war.data.war.shells == had + inside && camp.shells == 0 && !camp.heap.gameObject.activeSelf && camp.basket.gameObject.activeSelf && hunt.AtBasket == null && war.data.war.baskets.SequenceEqual(new[] { 0 }));
                war.camps.Again();
                Expect("being beaten doesn't fill it again", camp.shells == 0 && war.data.war.shells == had + inside);

                // ---------- Paying the town at home ----------
                void Home(int shells, System.Action<WarSave> with = null)
                {
                    Random.InitState(6);
                    var d = WarStageGame.OnItsOwn(0);
                    d.war.shells = shells;
                    with?.Invoke(d.war);
                    Use(OpenOutside(null, 0, d));
                    p.gunAway = true;
                    StandByChief(war);
                    Run(0.1f);
                }
                Home(0);
                int price = Town.Prices[0];
                Expect($"beside the chief it says how many they ask for: \"{war.hud.trustWords.text}\", \"{war.hud.prompt.text}\"", war.hud.trust.gameObject.activeSelf && war.hud.trustWords.text.Contains(price.ToString()) && war.hud.prompt.text.Contains("G") && town.Left == price && town.Trust == 0f);
                Expect("without any shells: where they are to be found", GiveAll(war).Contains("beaches") && town.save.given == 0);
                Expect("the chief tells you of shells, too", Listen(war).Contains($"Whoever gives us {price}") && town.save.step == 1);
                Home(15);
                p.gunAway = false;
                war.Step(dt);
                Expect("with your gun out nobody takes them", !town.TakesShells && !war.hud.trust.gameObject.activeSelf && GiveAll(war) == "" && war.data.war.shells == 15);
                p.gunAway = true;
                war.Step(dt);
                string said = GiveAll(war);
                war.Step(dt);
                Expect($"15 of {price}: \"{said.Trim()}\"; they trust you {town.Trust * 100f:0}%", war.data.war.shells == 0 && town.save.given == 15 && town.Left == price - 15 && said.Contains((price - 15).ToString()) && !town.Peace && town.Trust > 0.3f && town.Trust < 0.45f && war.hud.trustWords.text.Contains($"{price - 15} shells more"));
                war.data.war.shells = 60;
                for (float t = 0f; t < 0.5f; t += dt) war.Step(dt);
                Expect($"enough of them: the goal says so (\"{war.hud.goals.Text}\")", war.hud.goals.Text.Contains("your shells") && town.Affordable);
                int mates = war.camps.squad.members.Count;
                said = GiveAll(war);
                Expect($"the rest, and there is peace: \"{said.Trim()}\"", said.Contains("peace") && town.Peace && war.data.war.shells == 60 - (price - 15) && town.save.step == 4 && Town.Peaceful[0].All(war.data.war.gunParts.Contains) && war.camps.squad.members.Count == mates + 2 && !war.camps.Hunting);
                Run(0.5f);
                Expect("then they want no more", !town.TakesShells && !war.hud.trust.gameObject.activeSelf && GiveAll(war) == "" && !war.hud.goals.Text.Contains("shells"));

                // What you did for them counts.
                foreach (int step in new[] { 1, 2, 3 })
                {
                    Home(0, w => { w.town.step = step; w.town.drum = step > 2; });
                    int want = Mathf.CeilToInt(price * (4 - step) / 3f);
                    Expect($"with {step - 1} of the three things done they ask for {town.Left}", town.Left == want);
                }
                // Forgiven.
                Home(200, w => { w.town.wrongs = 1; w.town.sorry = true; });
                Expect($"after you shot at them they ask for {town.Left}", town.Left == Mathf.CeilToInt(price * 1.5f) && town.CanTalk);
                said = GiveAll(war);
                Expect("that is forgiven, too", said.Contains("forget it") && town.Peace && !town.save.sorry && war.data.war.shells == 200 - Mathf.CeilToInt(price * 1.5f));
                Home(200, w => w.town.wrongs = 2);
                Expect("twice is too much for any price", !town.TakesShells && !town.Affordable && GiveAll(war) == "" && war.data.war.shells == 200 && !war.hud.goals.Text.Contains("shells"));

                // ---------- The town behind the wall ----------
                foreach (int have in new[] { 20, 300 })
                {
                    Random.InitState(6);
                    Use(OpenAbroad(1, 0, w => w.shells = have));
                    p.gunAway = true;
                    StandByChief(war);
                    Run(0.1f);
                    int left = town.Left;
                    said = GiveAll(war);
                    if (have < 100) Expect($"thick walls: 20 of {left}: \"{said.Trim()}\"", left == Town.Prices[1] && town.Left == left - 20 && !town.Peace);
                    else Expect($"and all of them: \"{said.Trim()}\"", town.Peace && war.data.war.shells == 300 - left && war.data.war.gunParts.Contains("cushion"));
                }
                foreach (int k in new[] { 2, 3 })
                {
                    Use(OpenAbroad(k, 0, w => w.shells = 300));
                    p.gunAway = true;
                    StandByChief(war);
                    war.Step(dt);
                    Expect($"island {k}: the gun lovers take no shells", !town.TakesShells && !town.Affordable && town.Left == 0 && !war.hud.trust.gameObject.activeSelf);
                }

                // ---------- From the village, and saved ----------
                var rich = WarStageGame.OnItsOwn(0);
                rich.tribe = new TribeSave();
                rich.tribe.goods[(int)Good.Shell] = 33;
                Use(OpenOutside(null, 0, rich));
                Expect($"from your village you bring {war.data.war.shells} shells", war.data.war.shells == ShellHunt.MostFromHome);
                AutoSave.On = true;
                var data = WarStageGame.OnItsOwn(0);
                data.war.discovered = true;
                data.war.GunOf(GunType.Pistol);
                data.war.guns[0] = GunDesign.Ready(GunType.Pistol, Color.white);
                data.tribe = rich.tribe;
                StageHandoff.StoreWar(data, false);
                Use(StartStage<WarStageGame>(WarScenePath));
                hunt.Take(war.camps.all[1]);
                p.gunAway = true;
                StandByChief(war);
                war.data.war.shells -= 5;
                int now = war.data.war.shells;
                GiveAll(war);
                Expect($"({now} given)", town.save.given == now && war.data.war.shells == 0);
                war.data.war.shells = 7;
                war.Save();
                PressContinue();
                Use(StartStage<WarStageGame>(WarScenePath));
                Expect("Continue: your shells, what you gave, and the empty basket are as they were", war.data.war.shells == 7 && town.save.given == now && war.camps.all[1].shells == 0 && !war.camps.all[1].heap.gameObject.activeSelf && war.camps.all[0].shells > 0);
                AutoSave.On = false;

                // What it costs.
                p.Stand(war.boat.beach, 0f);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 2000; i++) hunt.Step(0.001f);
                Expect($"a step of all the shells costs {watch.Elapsed.TotalMilliseconds / 2000:0.000} ms", watch.Elapsed.TotalMilliseconds / 2000 < 0.15f);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] shells check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the shells, a basket, and paying a chief (119a and on).
        public static void RenderShellPreviews()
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
                    string file = Path.Combine(outDir, $"119{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    war.hud.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                foreach (int k in new[] { 0, 2 })
                {
                    Random.InitState(6);
                    war = k == 0 ? OpenOutside() : OpenAbroad(k);
                    war.camps.Disband();
                    var p = war.player;
                    war.data.war.shells = 12;
                    var s = war.camps.hunt.all.OrderBy(o => Flat(o.at - war.boat.beach).magnitude).First();
                    p.Stand(war.Ground(s.at - Flat(s.at).normalized * 3.6f), 0f);
                    LookAt(war, s.at + Vector3.up * 0.3f);
                    Run(2f);
                    Shoot("beach-" + k);
                    foreach (var c in war.camps.all) foreach (var x in c.soldiers) { x.mood = Soldier.Mood.Gone; x.gameObject.SetActive(false); }
                    var camp = war.camps.all[1];
                    p.Stand(war.Ground(camp.basketAt + Flat(camp.at - camp.basketAt).normalized * 1.9f), 0f);
                    LookAt(war, camp.basketAt + Vector3.up * 0.4f);
                    Run(0.3f);
                    Shoot("basket-" + k);
                }
                Random.InitState(6);
                war = OpenOutside();
                war.camps.squad.StayHome();
                war.data.war.shells = 26;
                war.player.gunAway = true;
                StandByChief(war);
                Run(1f);
                Shoot("chief");
                war.player.givePressed = true;
                war.Step(dt);
                Run(0.3f);
                Shoot("given");
                war.player.usePressed = true;
                Run(1f);
                Shoot("some-trust");
            }
            finally { SaveGame.pathOverride = null; Time.timeScale = 1f; Island.Use(0); }
            Debug.Log($"[Spork] {n} shell pictures");
        }
    }
}

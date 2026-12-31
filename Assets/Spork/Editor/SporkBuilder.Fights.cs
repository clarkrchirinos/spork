using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The checks and pictures of the tribe stage's fights, raids, wall, and the dream after a tribe has fallen.
    public static partial class SporkBuilder
    {
        /// A tribe stage with the stand-in tribes, the first of them settled, by day.
        static (TribeStageGame game, StrangerTribe tribe) OpenWithStrangers(int map = 0)
        {
            var game = OpenTribeStage(map);
            game.strangers.peaceful = true;
            NextStrangers(game);
            return (game, game.strangers.tribes[0]);
        }

        static StrangerTribe NextStrangers(TribeStageGame game)
        {
            if (game.strangers.Newest is StrangerTribe last && last.Here) last.hearts = Strangers.Hearts;
            game.strangers.LevelUp();
            var t = game.strangers.Newest;
            for (float s = 0f; s < 70f && !t.Here; s += 0.1f) game.strangers.Step(0.1f);
            t.hearts = 0;
            for (int i = 0; i < t.village.members.Count; i++) { var m = t.village.members[i]; if (t.village.Seat(m, out var seat)) m.transform.position = m.goal = seat; }
            game.day.time = 0.05f;
            return t;
        }

        static void Muster(TribeStageGame game, Vector3 at, params Member[] who)
        {
            game.finder.Snap(at, 12f, out var spot);
            for (int i = 0; i < who.Length; i++)
                who[i].transform.position = game.finder.Snap(spot + new Vector3(i % 4 * 1.4f, 0f, i / 4 * 1.4f), 6f, out var p) ? p : spot;
        }

        /// Check: ideas, jobs, parts and tricks change how hard somebody hits and is hit; the Attack button asks twice; they walk
        /// there and fight by themselves; whoever is beaten dies, for good; a chief limps home, can't be sent and gets well; a
        /// beaten tribe's chief begs, and each of the three choices does what it says; it is all saved.
        [MenuItem("Spork/Check Tribe Fights")]
        public static void CheckTribeFights()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            var made = TribeLibrary.All.Select(t => t.Clone()).ToList();
            TribeLibrary.UseForNow(TribeLibrary.StandIns());
            try
            {
                var (game, a) = OpenWithStrangers();
                var v = game.home;
                var hud = game.hud;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.Step(dt); t += dt; } return t; }
                bool Near(float x, float y) => Mathf.Abs(x - y) < 0.001f;
                Vector2 On(Vector3 p) => game.view.Cam.WorldToScreenPoint(p);
                Run(0.1f);

                // How hard they hit.
                var guard = v.members.Find(m => m.job == Job.Guard);
                var worker = v.members.Find(m => m.job == Job.Gatherer);
                float plain = worker.Hit;
                Expect("a guard hits harder than a gatherer, the chief harder still", Near(guard.Hit, plain * Member.GuardHit) && Near(v.Chief.Hit, plain * Member.ChiefHit) && v.Chief.MaxHealth > worker.MaxHealth * 1.5f);
                var clawed = CreatureDesign.Starter();
                clawed.Add("horn", 0.93f, 0f, 1.2f);
                Expect("parts to fight with make a member stronger", CreatureStats.From(clawed).Attack > worker.stats.Attack);
                RaiseHuts(game, BuildingKind.Hunting);
                v.stone.found.Add(Idea.Spears);
                Expect("spears: half as hard again", Near(worker.Hit, plain * 1.5f));
                v.stone.found.Remove(Idea.Spears);
                int fruit = v.Count(Good.Fruit), meat = v.Count(Good.Meat);
                v.Pay((Good.Fruit, fruit), (Good.Meat, meat), (Good.Fish, v.Count(Good.Fish)));
                Expect("without food: half as hard", Near(worker.Hit, plain * 0.5f));
                v.Put(Good.Fruit, 40);

                // How much they are hurt.
                float Hurt(Member m, float hard) { m.health = 1f; m.TakeHit(hard, null, Vector3.zero); float lost = (1f - m.health) * m.MaxHealth; m.health = 1f; return lost; }
                Expect("a hit takes that much", Near(Hurt(worker, 2f), 2f) && Near(Hurt(guard, 2f), 2f));
                v.stone.found.Add(Idea.Shields);
                Expect("shields: a guard takes a third less, the others the same", Near(Hurt(guard, 3f), 2f) && Near(Hurt(worker, 3f), 3f));
                v.stone.found.Remove(Idea.Shields);

                // The card.
                Expect("their hearts are there to lose", (a.hearts = 2) == 2);
                hud.strangers.Show(a);
                hud.strangers.attackButton.onClick.Invoke();
                Expect("the first press only asks", hud.strangers.Open == a && a.hearts == 2 && !a.Angry && v.members.All(m => m.state != Member.State.Fighting) && hud.strangers.attackButton.GetComponentInChildren<UnityEngine.UI.Text>().text.Contains("Really"));
                game.orders.picked.Clear();
                game.orders.picked.AddRange(v.members);
                hud.strangers.attackButton.onClick.Invoke();
                Expect("the second sends everyone picked, and all their hearts are gone", v.members.All(m => m.state == Member.State.Fighting) && a.hearts == 0 && a.Angry && hud.strangers.Open == null);
                Expect("they ask for nothing while they are angry", a.favour.Ask == Ask.None && !game.strangers.Send(a, true, out _));
                float far = FlatGap(guard.Position, a.at);
                Run(4f);
                Expect("they are on their way", FlatGap(guard.Position, a.at) < far - 6f);
                Expect("the tricks show instead of the buildings", hud.fight.TricksShowing && !hud.eggButton.gameObject.activeInHierarchy);
                Expect("no shields up before that has been thought of", !hud.fight.trick[1].interactable && !game.fights.Use(Trick.ShieldsUp));
                game.orders.SendTo(v.at);
                Run(0.2f);
                Expect("a click on the ground calls them back", v.members.All(m => m.state == Member.State.Ordered && m.foe == null));

                // Tricks.
                game.fights.wait[0] = 0f;
                float before = worker.Hit;
                hud.fight.trick[0].onClick.Invoke();
                Expect("war cry: half as hard again, for 8 seconds", Near(worker.Hit, before * 1.5f) && !game.fights.Use(Trick.WarCry));
                Run(7.5f);
                bool still = Near(worker.Hit, before * 1.5f);
                Run(0.8f);
                Expect("then it wears off", still && Near(worker.Hit, before) && game.fights.wait[0] > 30f && game.fights.wait[0] < 32.5f);
                v.stone.found.Add(Idea.Drums);
                game.fights.wait[0] = 0f;
                game.fights.Use(Trick.WarCry);
                Expect("drums: twice as long", Near(worker.cry, 16f));
                v.stone.found.Add(Idea.Shields);
                Expect("shields up: half the hurt", game.fights.Use(Trick.ShieldsUp) && Near(Hurt(worker, 2f), 1f) && worker.wear.Shown == Job.Guard);
                Run(8.2f);
                Expect("and after 8 seconds each has its own things again", worker.shield <= 0f && worker.wear.Shown == Job.Gatherer);
                Expect("charge needs somebody near", !game.fights.Use(Trick.Charge) && game.fights.wait[2] == 0f);
                foreach (var m in v.members) { m.cry = 0f; }

                // One against one: the charge, and dying.
                var foe = a.village.members[1];
                foreach (var m in v.members) m.Order(m.Position);
                Muster(game, a.at + (v.at - a.at).normalized * 14f, guard);
                var lone = game.finder.Snap(guard.Position + (a.at - guard.Position).normalized * 7f, 6f, out var by) ? by : a.at;
                foe.transform.position = lone;
                game.orders.picked.Clear();
                game.orders.picked.Add(guard);
                game.view.LookAt(foe.Position, 20f);
                game.view.Snap();
                game.orders.Click(On(foe.Middle));
                Expect("a click on an angry one attacks it", guard.state == Member.State.Fighting && guard.foe != null && guard.foe.village == a.village);
                guard.Fight(foe);
                guard.foe = foe;
                Expect("charge: off they go", game.fights.Use(Trick.Charge) && guard.charge > 0f);
                float full = foe.health, hit = guard.Hit;
                Until(6f, () => foe.health < full);
                Expect("the first hit counts three times", foe.health < 1f - hit * 2.9f / foe.MaxHealth && guard.charge <= 0f);
                Expect("it hits back, and its whole village comes", Until(5f, () => guard.health < 1f && a.village.members.Count(m => m.state == Member.State.Fighting) >= 4) < 5f);
                Run(0.1f);
                Expect("bars show who is hurt", hud.fight.MetersShowing >= 2);
                guard.health = 0.001f;
                int had = v.members.Count;
                var spot = guard.Position;
                Until(8f, () => !v.members.Contains(guard));
                Expect("a beaten member dies: it is one fewer", v.members.Count == had - 1 && !game.everyone.Contains(guard) && !game.orders.picked.Contains(guard) && hud.events.Last.Contains("fallen"));
                Run(Fights.FallTime + 0.2f);
                Expect("a stone with a flower marks the place", game.fights.graves.Count == 1 && FlatGap(game.fights.graves[0].at, spot) < 6f && guard == null);
                Run(20f);
                Expect("the others go back to their life", a.village.members.All(m => m.state == Member.State.Working) && a.village.members.Count == a.people);
                a.angry = 0.5f;
                Run(1f);
                Expect("in the end they calm down", !a.Angry);

                // Healing. (With nothing to do, so it stays there.)
                v.GiveJob(worker, Job.None);
                worker.Order(v.at + Vector3.right * 5f);
                worker.transform.position = v.at + Vector3.right * 5f;
                worker.health = 0.5f;
                worker.TakeHit(0.01f, null, Vector3.zero);
                float hurt = worker.health;
                Run(3f);
                Expect("somebody just hit doesn't heal at once", worker.health <= hurt);
                Run(12f);
                Expect("by the fire it heals", worker.health > hurt + 0.15f);

                // The chief.
                var chief = v.Chief;
                chief.transform.position = v.at + Vector3.right * 12f;
                game.orders.picked.Clear();
                game.orders.picked.Add(chief);
                chief.TakeHit(999f, null, Vector3.zero);
                Run(0.1f);
                Expect("a beaten chief doesn't die: it limps home", chief.state == Member.State.Limping && v.members.Contains(chief) && !game.orders.picked.Contains(chief));
                Expect("the tribe goes on while others live", game.mode == TribeStageGame.Mode.Playing);
                game.view.LookAt(chief.Position, 20f);
                game.view.Snap();
                Expect("it can't be picked, sent or hit", game.orders.At(On(chief.Middle)) != chief && Near(Hurt(chief, 5f), 0f));
                chief.health = 0f;
                float limp = Until(50f, () => chief.state == Member.State.Healing);
                Expect($"it rests by the fire ({limp:0} s)", chief.state == Member.State.Healing && FlatGap(chief.Position, v.at) < 11f);
                float rest = Until(120f, () => chief.Fit);
                Expect($"and is well again after a minute and a half ({rest:0} s)", rest > 88f && rest < 92f && chief.health == 1f && hud.events.Last.Contains("well again"));

                // A real battle: ten against the first tribe.
                while (v.members.Count < 11) game.Join(v, chief.body.design, v.members.Count % 2 == 0 ? Job.Guard : Job.Hunter);
                foreach (var m in v.members) m.health = 1f;
                Muster(game, a.at + (v.at - a.at).normalized * 20f, v.members.ToArray());
                game.orders.picked.Clear();
                game.orders.picked.AddRange(v.members);
                Expect("all go", game.fights.Attack(a) == 11);
                float took = Until(150f, () => hud.fight.Choosing);
                Expect($"ten and a chief beat a tribe of five in {took:0} s, and lose {11 - v.members.Count}", hud.fight.Choosing && took > 5f && v.members.Count >= 6);
                Expect("their chief is alive and begs, everyone else is dead", hud.fight.Begging == a && a.begging && a.village.members.Count == 1 && a.village.Chief.Beaten);
                Expect("the fight has stopped", v.members.All(m => m.state != Member.State.Fighting));
                float at = game.day.time;
                game.Step(1f);
                game.Escape();
                Expect("the game waits for your word, and Esc is no answer", game.Paused && game.day.time == at && hud.fight.Choosing && !game.pause.IsOpen);
                AutoSave.On = false;
                Expect("saved like this", game.Save());

                // Stay and pay.
                hud.fight.choice[0].onClick.Invoke();
                Expect("stay and pay: the chief is well, and stays", a.Standing == Standing.PaysYou && a.village.Chief.Fit && !game.Paused && !a.Angry && !hud.fight.Choosing);
                Expect("they can't be attacked any more, and never raid", game.fights.Attack(a) == 0 && !game.strangers.StartRaid(a));
                foreach (var m in v.members) m.Order(v.at);
                foreach (Good g in System.Enum.GetValues(typeof(Good))) if (g != Good.Food) v.Pay((g, v.Count(g)));
                v.Put(Good.Fruit, 20);
                a.payIn = 1f;
                foreach (var m in v.members.Where(m => !m.chief)) v.GiveJob(m, Job.None);
                Until(3f, () => a.village.members.Exists(m => m.trip == Member.Trip.Pay));
                var payer = a.village.members.Find(m => m.trip == Member.Trip.Pay);
                Expect("after three minutes somebody sets off with something", payer != null && payer.load == Strangers.Pays && payer.wear.Carried == payer.carrying);
                var gives = payer.carrying;
                int whole = v.Count(gives);
                took = Until(200f, () => payer.returning);
                Expect($"and brings you 15 of it ({took:0} s)", payer.returning && v.Count(gives) >= whole + 13);
                Until(200f, () => payer.trip == Member.Trip.None);
                Expect("then it goes home", FlatGap(payer.Position, a.at) < 18f);
                a.eggIn = 0.5f;
                Run(1f);
                Expect("their tribe slowly grows again", a.village.members.Count == 2 && a.village.members[1].grown < 0.1f);
                game.strangers.Step(0f);
                Expect("the sign has a fist", hud.strangers.FistShowing(0) && !hud.strangers.WishShowing(0));

                // Back to the moment before the choice: leave.
                (TribeStageGame, StrangerTribe) Again()
                {
                    PressContinue();
                    AutoSave.On = false;
                    var g = StartStage<TribeStageGame>(TribeScenePath);
                    g.strangers.peaceful = true;
                    return (g, g.strangers.tribes[0]);
                }
                int left = v.members.Count, stones = game.fights.graves.Count;
                (game, a) = Again();
                v = game.home; hud = game.hud;
                Expect("whoever is dead stays dead after loading, and the stones are there", v.members.Count == left && a.village.members.Count == 1 && game.fights.graves.Count > 0 && game.fights.graves.All(g => g.model != null));
                Until(1f, () => hud.fight.Choosing);
                Expect("the chief still begs", hud.fight.Begging == a);
                foreach (Good g in System.Enum.GetValues(typeof(Good))) if (g != Good.Food) v.Pay((g, v.Count(g)));
                var huts = a.huts.ToList();
                a.stores[(int)Good.Shell] = 7;
                hud.fight.choice[1].onClick.Invoke();
                Expect("leave: everything in their stores is yours", a.Standing == Standing.Left && v.Count(Good.Wood) == Strangers.Stores[1] && v.Count(Good.Shell) == Strangers.Stores[3] + 7 && v.Count(Good.Hide) == Strangers.Stores[5]);
                Expect("their huts are gone, and one can walk there", a.huts.Count == 0 && huts.All(h => game.finder.Stands(h)));
                var raft = a.raft;
                Run(5f);
                Expect("the chief sails away", a.village.Chief.aboard && FlatGap(raft.position, a.landing) > 15f);
                Run(Strangers.SailTime);
                Expect("and is gone", a.village == null && raft == null && game.everyone.All(m => m.village.title != a.Name) && hud.strangers.FistShowing(0));
                hud.strangers.SignOf(0).onClick.Invoke();
                Expect("their sign says so", hud.toastText.text.Contains("left the island") && hud.strangers.Open == null);

                // Join.
                (game, a) = Again();
                v = game.home; hud = game.hud;
                Until(1f, () => hud.fight.Choosing);
                var joins = a.village.Chief;
                hud.fight.choice[2].onClick.Invoke();
                Run(0.2f);
                Expect("join: the chief is one of yours now", a.Standing == Standing.JoinedYou && v.members.Contains(joins) && !joins.chief && joins.strong && joins.headdress == null && joins.Mine && a.village == null && v.members.Count == left + 1);
                Expect("it takes a job, and is stronger than the others", Near(joins.MaxHealth, Member.BaseHealth * Member.ChiefSize * Member.ChiefHealth));
                v.GiveJob(joins, Job.Guard);
                Until(120f, () => FlatGap(joins.Position, v.at) < 20f);
                Expect("it lives with you", FlatGap(joins.Position, v.at) < 20f);
                Expect("saved", game.Save());
                string looks = JsonUtility.ToJson(joins.body.design);
                (game, a) = Again();
                joins = game.home.members.Find(m => m.strong);
                Expect("it still looks like itself after loading", joins != null && JsonUtility.ToJson(joins.body.design) == looks && joins.job == Job.Guard && a.Standing == Standing.JoinedYou && a.face != null);
                joins.TakeHit(999f, null, Vector3.zero);
                game.Step(dt);
                Expect("but now it can die like anybody", !game.home.members.Contains(joins));

                // The next tribe comes all the same.
                a.landed = 100f; a.full = 0f;
                for (float t = 0f; t < Strangers.AfterFull - 3f; t += 0.1f) game.strangers.Step(0.1f);
                bool early = game.strangers.tribes[1].Standing != Standing.AtSea;
                for (float t = 0f; t < 5f; t += 0.1f) game.strangers.Step(0.1f);
                Expect($"{Strangers.AfterFull:0} seconds after one is settled the next raft comes", !early && game.strangers.tribes[1].Standing == Standing.Sailing);
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] tribe fights check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: when tribes raid and when they don't; two to five come (never the chief), take food and run; guards go for them
        /// by themselves; a beaten raider drops what it took and it is brought home; the arrow; a save in the middle of a raid.
        [MenuItem("Spork/Check Raids")]
        public static void CheckRaids()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            var made = TribeLibrary.All.Select(t => t.Clone()).ToList();
            TribeLibrary.UseForNow(TribeLibrary.StandIns());
            try
            {
                var (game, a) = OpenWithStrangers();
                var v = game.home;
                var all = game.strangers;
                var hud = game.hud;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.Step(dt); t += dt; } return t; }
                void Food(int n) { v.Pay((Good.Fruit, v.Count(Good.Fruit)), (Good.Meat, v.Count(Good.Meat))); v.Put(Good.Fruit, n); }

                // When. (The clock runs for the strangers only; each raid is called off at once.)
                void CallOff() { foreach (var t in all.tribes) { if (t.village != null) foreach (var m in t.village.members) { m.trip = Member.Trip.None; m.state = Member.State.Working; } t.raid = 0; } }
                all.tribes[1].standing = (int)Standing.AtSea;
                // (Only this one is on the island: the others would raid you, too, and their raids nobody calls off here.)
                var others = all.tribes.Skip(1).ToList();
                all.tribes.RemoveRange(1, others.Count);
                // (They have settled in: only the strangers' clock runs here, so nobody would come off the order to go ashore.)
                foreach (var m in a.village.members) { m.lost = false; m.state = Member.State.Working; }
                all.peaceful = false;
                all.clock = 0f;
                var when = new List<float>();
                a.landed = 0f;
                for (float t = 0f; t < 4000f; t += 0.5f)
                {
                    a.full = 0f;
                    a.landed = Mathf.Min(a.landed, 700f);
                    all.Step(0.5f);
                    if (a.Raiding) { when.Add(t); CallOff(); }
                }
                var gaps = when.Skip(1).Zip(when, (x, y) => x - y).ToList();
                Expect($"raids come now and then: the first after {(when.Count > 0 ? when[0] : 0f):0} s, then every {(gaps.Count > 0 ? gaps.Min() : 0f):0} to {(gaps.Count > 0 ? gaps.Max() : 0f):0} s", when.Count >= 4 && when[0] >= Strangers.RaidAfter && when[0] < Strangers.RaidAfter + 200f && gaps.Min() >= Strangers.RaidEvery);
                a.hearts = Strangers.Hearts;
                a.raidIn = 1f;
                for (float t = 0f; t < 100f; t += 0.5f) { a.full = 0f; all.Step(0.5f); }
                Expect("a tribe that loves you doesn't raid", !a.Raiding);
                a.hearts = 0;
                all.sinceRaid = 100f;
                a.raidIn = 1f;
                for (float t = 0f; t < 100f; t += 0.5f) all.Step(0.5f);
                bool soon = a.Raiding;
                for (float t = 0f; t < 45f; t += 0.5f) all.Step(0.5f);
                Expect("never two raids within 4 minutes, but one soon after", !soon && a.Raiding);
                all.tribes.AddRange(others);
                CallOff();
                all.peaceful = true;

                // A raid nobody stops.
                foreach (var m in v.members) { m.Leave(); v.GiveJob(m, Job.None); m.Order(v.at + new Vector3(m.seed % 5 - 2f, 0f, 5f)); }
                foreach (var m in a.village.members) if (a.village.Seat(m, out var seat)) { m.Order(seat); m.transform.position = seat; m.state = Member.State.Working; }
                Food(40);
                foreach (char c in TribeStageGame.RaidCode) game.TypeForCheck(c);
                int n = a.raid;
                Expect("the test code starts one: 2 to 5 of them, without the chief", n >= 2 && n <= 5 && all.Raiders.Count() == n && !a.village.Chief.Raiding && hud.toastText.text.Contains("Raiders!"));
                Run(1f);
                Expect("an arrow shows where they come from, and the goal says it", hud.fight.ArrowShowing && hud.goalText.text.Contains("raiding"));
                game.day.time = 0.05f;
                float took = Until(150f, () => all.Raiders.Any(m => m.load > 0));
                Expect($"they get to your store in {took:0} s and take food", all.Raiders.Any(m => m.load > 0) && all.Raiders.All(m => m.load <= Strangers.RaidTakes));
                Until(20f, () => all.Raiders.All(m => m.returning));
                int gone = all.Raiders.Sum(m => m.load);
                Expect($"each takes 6: {gone} fewer in your store", gone == n * 6 && v.Count(Good.Food) <= 40 - gone && v.Count(Good.Food) >= 38 - gone);
                took = Until(200f, () => !a.Raiding);
                Expect($"they run home with it ({took:0} s)", !a.Raiding && a.stores.Sum() == gone && hud.events.Last.Contains("got away with " + gone) && !hud.fight.ArrowShowing);
                Expect("and live on as before", a.village.members.All(m => m.trip == Member.Trip.None && m.load == 0) && a.village.members.Count == a.people);

                // A raid that is stopped.
                while (v.members.Count < 10) game.Join(v, v.Chief.body.design, Job.Guard);
                foreach (var m in v.members) { v.GiveJob(m, Job.Guard); m.Order(m.Position); m.state = Member.State.Working; m.health = 1f; }
                RaiseHuts(game, BuildingKind.Hunting);
                v.stone.found.Add(Idea.Spears);
                Food(40);
                game.day.time = 0.05f;
                // (It is heard from anywhere: from the other end of the island, high up.)
                game.view.LookAt(-v.at, TribeCamera.MaxDistance);
                game.view.Snap();
                int horns = game.sounds.horns;
                Expect("they come again", all.StartRaid(a));
                Expect("the giant horn sounds, once", game.sounds.horn != null && game.sounds.horns == horns + 1);
                game.Step(0.05f);
                Expect("at full loudness, however far away you look", game.sounds.Hear(v.at) == 0f && game.sounds.speakers.Any(s => game.sounds.Plays(s) && s.source.clip == game.sounds.horn && Mathf.Abs(s.source.volume - TribeSounds.HornVolume * Spork.Menu.GameSettings.Effects) < 1e-4f));
                Expect("and small words on the left say so", hud.events.Last.Contains("Raiders") && hud.events.Showing > 0);
                for (int i = 0; i < 6; i++) hud.Event("News " + i + ", with so many words that they need more than one line on the left side of the screen.");
                hud.Event("News 5, with so many words that they need more than one line on the left side of the screen.");
                hud.events.Step(0.05f, -120f);
                float folded = hud.events.LowestY;
                Expect($"at most {EventList.Most} of them, the same one only once, and not down over the keys ({folded:0})", hud.events.Showing == EventList.Most && hud.events.Last.StartsWith("News 5") && folded > -420f && folded < -240f);
                hud.events.Step(EventList.Least + 1f, -120f);
                Expect("they go away by themselves", hud.events.Showing == 0);
                a.begging = true;
                Expect("no horn when they can't raid", !all.StartRaid(a) && game.sounds.horns == horns + 1);
                a.begging = false;
                n = a.raid;
                int people = a.village.members.Count;
                Until(150f, () => v.members.Any(m => m.state == Member.State.Fighting));
                Expect("your guards go for them by themselves", v.members.Any(m => m.state == Member.State.Fighting && m.foe != null && m.foe.Raiding));
                Expect("that is no war with the whole tribe", !a.Angry);
                // (One is made to have its arms full already.)
                var full = all.Raiders.First();
                if (full.load == 0) all.Grab(full);
                int took2 = full.load;
                full.health = 0.01f;
                Until(60f, () => !a.village.members.Contains(full));
                Expect("a beaten raider drops what it took", took2 > 0 && !a.village.members.Contains(full) && game.sites.all.Exists(s => s.work == Work.Dropped && s.much == took2));
                Until(150f, () => !a.Raiding);
                int lost = people - a.village.members.Count;
                Expect($"the raid is over: {lost} of {n} raiders fell", !a.Raiding && lost >= 1);
                foreach (var m in v.members.Skip(1).Take(4)) v.GiveJob(m, Job.Gatherer);
                Run(1f);
                Until(100f, () => !game.sites.all.Exists(s => s.work == Work.Dropped));
                Until(60f, () => v.members.All(m => m.load == 0 || m.carrying != Good.Fruit || m.task != Member.Task.Carrying));
                Expect("somebody brings it back to the store", !game.sites.all.Exists(s => s.work == Work.Dropped));

                // Too few to rob.
                while (v.members.Count > 2) { game.everyone.Remove(v.members[2]); Object.DestroyImmediate(v.members[2].gameObject); v.members.RemoveAt(2); }
                all.peaceful = false;
                all.sinceRaid = 999f;
                a.landed = 700f; a.full = 0f; a.raidIn = 0.5f;
                for (float t = 0f; t < 20f; t += 0.5f) { a.landed = 700f; all.Step(0.5f); }
                Expect("a tribe of two is left alone", !a.Raiding);
                all.peaceful = true;

                // Saving in the middle.
                game.Join(v, v.Chief.body.design, Job.Gatherer);
                while (a.village.members.Count < 4) game.Join(a.village, a.entry.design, Job.Hunter);
                foreach (var m in a.village.members) if (m.state != Member.State.Working) m.EndFight();
                Food(30);
                Expect("one more raid", all.StartRaid(a));
                var one = all.Raiders.First();
                one.transform.position = v.StoreSpot(one);
                all.Grab(one);
                AutoSave.On = false;
                Expect("the game can be saved in the middle of it", game.Save());
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                a = game.strangers.tribes[0];
                // (Hunters stroll about twice as far off as guards; one may be lost.)
                Expect($"then everybody is at home, and nothing was taken yet ({a.village.members.Where(m => !m.lost).Max(m => FlatGap(m.Position, a.at)):0} m, {game.home.Count(Good.Food)} food)", !a.Raiding && a.village.members.All(m => m.lost || FlatGap(m.Position, a.at) < Village.GuardRing * 2f + 8f) && game.home.Count(Good.Food) == 30);
                Expect("but they come again soon", a.raidIn > 0f && a.raidIn <= 45f);
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] raids check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the wall needs its idea and 20 stone, goes round everything with gates, can be built and saved; nobody walks
        /// through it, but everybody can go in and out.
        [MenuItem("Spork/Check Tribe Wall")]
        public static void CheckTribeWall()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                var game = OpenTribeStage();
                var v = game.home;
                game.strangers.peaceful = true;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.Step(dt); t += dt; } return t; }
                var hud = game.hud;
                var press = game.hud.menu.Of(BuildingKind.Wall);
                foreach (var kind in new[] { BuildingKind.Hut, BuildingKind.Store }) { var at = RoomFor(game, kind).Value; v.Finished(game.buildings.Put(kind, at, at, 1f), false); }
                Run(0.3f);
                hud.menu.Refresh();
                Expect("no wall before that has been thought of", hud.menu.ShowsLock(BuildingKind.Wall));
                v.stone.found.Add(Idea.Wall);
                v.Put(Good.Stone, 45);
                Run(0.3f);
                hud.menu.Refresh();
                Expect("then its card opens up", !hud.menu.ShowsLock(BuildingKind.Wall));
                press.onClick.Invoke();
                game.buildings.Point(new Vector2(300f, 300f));
                Expect("wherever one points, it goes round the village", game.buildings.placing == BuildingKind.Wall && game.buildings.fits && game.buildings.shadowAt == v.at);
                int stone = v.Count(Good.Stone);
                Expect("a click pays 20 stone and starts it", game.buildings.Drop() && v.Count(Good.Stone) == stone - 20 && v.buildings.Exists(b => b.kind == BuildingKind.Wall && !b.Done));
                var wall = v.buildings.Find(b => b.kind == BuildingKind.Wall);
                var ring = Buildings.WallOf(wall);
                Expect($"it is {ring.radius:0} m out with {ring.gates.Count} gates, and everything is inside", ring.gates.Count == 2 && v.buildings.All(b => b == wall || FlatGap(b.at, v.at) + Buildings.Of(b.kind).radius < ring.radius - 1f));
                foreach (var m in v.members) v.GiveJob(m, Job.Builder);
                game.day.time = 0.05f;
                float took = Until(200f, () => wall.Done);
                Expect($"four builders raise it in {took:0} s", wall.Done && game.finder.walls.Count > 15);
                Expect("nobody stands in it", v.members.All(m => game.finder.Stands(m.Position)));
                Expect("one is enough", !game.buildings.Fits(BuildingKind.Wall, v.at, out string why) && why.Contains("enough"));
                Expect("nothing can be built on it", !game.buildings.Fits(BuildingKind.Hut, OnGround(v.at + new Vector3(Mathf.Cos(ring.gates[0]), 0f, Mathf.Sin(ring.gates[0])) * ring.radius), out _));

                void Ways(string when)
                {
                    int found = 0, looked = 0, through = 0;
                    float longest = 0f, slow = 0f;
                    var way = new List<Vector3>();
                    for (int i = 0; i < 40; i++)
                    {
                        float a = i * Mathf.PI / 20f;
                        if (!game.finder.Snap(v.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (ring.radius + 14f), 5f, out var from) || !game.finder.Snap(v.at + new Vector3(3f, 0f, 3f), 5f, out var to)) continue;
                        looked++;
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        bool ok = game.finder.Find(from, to, way);
                        slow = Mathf.Max(slow, (float)watch.Elapsed.TotalMilliseconds);
                        if (!ok) continue;
                        found++;
                        longest = Mathf.Max(longest, Length(from, way));
                        var was = from;
                        foreach (var p in way) { if (game.finder.CrossesWall(was, p)) through++; was = p; }
                    }
                    Expect($"{when}: from {found} of {looked} places all round one gets in, never through the wall ({longest:0} m at most, {slow:0.0} ms)", looked > 25 && found == looked && through == 0);
                }
                Ways("built");
                // Somebody really walks out and in.
                var who = v.members.Find(m => !m.chief);
                float across = ring.gates[0] + 1.4f;
                game.finder.Snap(v.at + new Vector3(Mathf.Cos(across), 0f, Mathf.Sin(across)) * (ring.radius + 8f), 6f, out var there);
                who.Order(there);
                bool crossed = false;
                var last = who.Position;
                Until(60f, () => { crossed |= game.finder.CrossesWall(last, who.Position); last = who.Position; return FlatGap(who.Position, there) < 1.5f; });
                Expect("somebody sent outside goes round by a gate", FlatGap(who.Position, there) < 1.5f && !crossed);
                Expect("saved", game.Save());
                PressContinue();
                AutoSave.On = false;
                int walls = game.finder.walls.Count;
                game = StartStage<TribeStageGame>(TribeScenePath);
                v = game.home;
                wall = v.buildings.Find(b => b.kind == BuildingKind.Wall);
                Expect("the same wall is there after loading", wall != null && wall.Done && Mathf.Abs(Buildings.WallOf(wall).radius - ring.radius) < 0.01f && wall.gates.SequenceEqual(ring.gates) && game.finder.walls.Count == walls);
                Ways("loaded");
            }
            finally
            {
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] tribe wall check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: on ten more islands a wall fits round the village, and every beach can still be reached.
        public static void CheckTribeWallIslands()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            int looked = 0;
            for (int n = 1; looked < 10; n++)
            {
                Island.Use(n * 7717);
                if (!Island.Whole(out _)) continue;
                looked++;
                var game = OpenTribeStage(n * 7717);
                var v = game.home;
                foreach (var kind in new[] { BuildingKind.Hut, BuildingKind.Hut, BuildingKind.Store }) if (RoomFor(game, kind) is Vector3 at) v.Finished(game.buildings.Put(kind, at, at, 1f), false);
                var lands = game.strangers.tribes.Select(t => t.at).ToList();
                v.stone.found.Add(Idea.Wall);
                v.Put(Good.Stone, 40);
                var wall = game.buildings.Place(BuildingKind.Wall, v.at);
                if (wall != null) { wall.progress = 1f; v.Finished(wall, false); }
                var way = new List<Vector3>();
                game.finder.Snap(v.at + Vector3.forward * 3f, 5f, out var from);
                int reached = lands.Count(l => game.finder.Snap(l, 4f, out var to) && game.finder.Find(from, to, way) && game.finder.Find(to, from, way));
                Expect($"island {n * 7717}: a wall {(wall != null ? Buildings.WallOf(wall).radius : 0f):0} m out with {wall?.gates.Count} gates; {reached} of 4 beaches can be reached", wall != null && reached == 4);
            }
            Island.Use(0);
            Debug.Log("[Spork] tribe wall on ten islands check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: with the chief beaten and nobody else alive the tribe has fallen (but not before); the card, the first morning
        /// again with the same creature, island and tribes, the words; and the save is that morning at once.
        [MenuItem("Spork/Check Dream")]
        public static void CheckDream()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            var made = TribeLibrary.All.Select(t => t.Clone()).ToList();
            TribeLibrary.UseForNow(TribeLibrary.StandIns());
            try
            {
                var (game, a) = OpenWithStrangers();
                var v = game.home;
                var hud = game.hud;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                var at = RoomFor(game, BuildingKind.Hut).Value;
                v.Finished(game.buildings.Put(BuildingKind.Hut, at, at, 1f), false);
                v.stone.found.Add(Idea.Spears);
                game.dna = 77;
                var names = game.strangers.tribes.Select(t => t.Name).ToList();
                var lands = game.strangers.tribes.Select(t => t.landing).ToList();
                AutoSave.On = true;
                Expect("saved before it goes wrong", game.Save());
                foreach (var m in v.members.Skip(1).Take(3)) m.TakeHit(999f, null, Vector3.zero);
                v.Chief.TakeHit(999f, null, Vector3.zero);
                Run(1f);
                Expect("the chief beaten and one alive: the tribe goes on", game.mode == TribeStageGame.Mode.Playing && v.members.Count == 2);
                v.Chief.Well();
                v.members[1].TakeHit(999f, null, Vector3.zero);
                Run(1f);
                Expect("a chief alone, but well: it goes on too", game.mode == TribeStageGame.Mode.Playing && v.members.Count == 1);
                Expect("and could lay an egg", v.NoEgg == null || v.NoEgg.Contains("food"));
                v.Chief.TakeHit(999f, null, Vector3.zero);
                Run(0.1f);
                Expect("beaten as well: the tribe has fallen", game.mode == TribeStageGame.Mode.Fallen);
                var kept = SaveGame.Read();
                Expect("the save is the new start at once", kept.tribe.members.Count == 5 && kept.tribe.buildings.Count == 0 && kept.tribe.ideas.Count == 0 && kept.tribe.strangers.All(t => t.Standing == Standing.AtSea));
                Expect("nothing else can be saved over it", !game.Save());
                int loads = Spork.Menu.MainMenu.Loads;
                Run(3f);
                Expect("it gets dark, and the card says so", hud.fight.Darkness > 0.9f && hud.fight.fallenText.gameObject.activeInHierarchy && hud.fight.fallenText.text == "Your tribe has fallen." && hud.fight.fallenText.color.a > 0.9f && Spork.Menu.MainMenu.Loads == loads);
                Run(3f);
                Expect("a few seconds later the stage opens again", Spork.Menu.MainMenu.Loads == loads + 1 && Spork.Menu.MainMenu.LastLoad == StageHandoff.TribeScene);
                string design = JsonUtility.ToJson(v.Chief.body.design);
                int map = Island.Map;
                game = StartStage<TribeStageGame>(TribeScenePath);
                v = game.home;
                hud = game.hud;
                Expect("the same creature, on the same island", JsonUtility.ToJson(v.Chief.body.design) == design && Island.Map == map && game.dna == 77);
                Expect("the chief and four others by the fire, all well, without a job", v.members.Count == 5 && v.Chief.Fit && v.members.All(m => m.health == 1f && m.job == Job.None && FlatGap(m.Position, v.at) < 8f));
                Expect("no huts, no ideas, no strangers, no stones", v.buildings.Count == 0 && v.stone.found.Count == 0 && game.strangers.Newest == null && game.fights.graves.Count == 0 && v.HasFire);
                Expect("wood for a hut, as at the start", v.Count(Good.Wood) == 12 && v.Count(Good.Food) == 20);
                Expect("the same four tribes will come, in the same order", game.strangers.tribes.Select(t => t.Name).SequenceEqual(names) && game.strangers.tribes.Select(t => t.landing).SequenceEqual(lands));
                Expect("it is dawn", game.day.time > 0.9f && game.day.time < 0.96f);
                Expect("the words are at the bottom", hud.fight.dreamText.gameObject.activeSelf && hud.fight.dreamText.text == "guess it was just a dream." && hud.fight.dreamText.rectTransform.anchorMin.y == 0f && hud.fight.dreamText.rectTransform.anchorMin.x == 0.5f);
                Run(4.7f);
                bool still = hud.fight.dreamText.gameObject.activeSelf && hud.fight.Darkness == 0f;
                Run(0.5f);
                Expect("for 5 seconds, while it gets light", still && !hud.fight.dreamText.gameObject.activeSelf);
                Expect("the game goes on", game.mode == TribeStageGame.Mode.Playing && !game.Paused && game.Save());
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                Expect("the words don't come back when it is opened again", !game.hud.fight.dreamText.gameObject.activeSelf && game.home.members.Count == 5);
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] dream check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures 88 and 90: a raid, a fight, the wall, the chief that begs, the card, the fallen tribe and the dream.
        [MenuItem("Spork/Render Fight Previews")]
        public static void RenderFightPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var made = TribeLibrary.All.ToList();
            TribeLibrary.UseForNow(TribeLibrary.StandIns());
            float shadows = -1f;
            try
            {
                var (game, a) = OpenWithStrangers();
                var cam = game.view.Cam;
                var v = game.home;
                shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
                void Run(float secs) { for (float t = 0f; t < secs; t += 1f / 30f) game.Step(1f / 30f); }
                void Until(float most, System.Func<bool> done) { for (float t = 0f; t < most && !done(); t += 1f / 30f) game.Step(1f / 30f); }
                void Shot(string file)
                {
                    UiKit.CaptureWith(game.hud.Canvas, cam);
                    Render(cam, Path.Combine(outDir, file));
                    Render(cam, Path.Combine(outDir, file));
                    game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                void Look(Vector3 at, float from) { game.view.LookAt(at, from); game.view.Snap(); game.Step(0.02f); }
                var hut = RoomFor(game, BuildingKind.Hut).Value;
                v.Finished(game.buildings.Put(BuildingKind.Hut, hut, hut, 1f), false);
                RaiseStone(game);
                RaiseHuts(game);
                v.stone.found.UnionWith(new[] { Idea.Spears, Idea.Shields, Idea.Drums, Idea.Wall });
                v.Put(Good.Stone, 40);
                for (int i = 0; i < 6; i++) game.Join(v, v.Chief.body.design, i % 2 == 0 ? Job.Guard : Job.Hunter);

                // The card, and then a fight at their village.
                a.hearts = 2;
                Look(a.at, 34f);
                game.hud.strangers.Show(a);
                game.hud.strangers.attackButton.onClick.Invoke();
                Run(0.3f);
                Shot("88-attack-card.png");
                game.hud.strangers.Close();
                Muster(game, a.at + (v.at - a.at).normalized * 13f, v.members.ToArray());
                game.orders.picked.AddRange(v.members);
                game.fights.Attack(a);
                Run(3.5f);
                game.fights.Use(Trick.WarCry);
                Run(0.5f);
                Look(a.at + (v.at - a.at).normalized * 4f, 19f);
                Shot("88b-fight.png");
                Until(90f, () => game.hud.fight.Choosing);
                Shot("88c-mercy.png");
                game.hud.fight.choice[0].onClick.Invoke();
                Run(Fights.FallTime + 0.5f);
                if (game.fights.graves.Count > 0) { Look(game.fights.graves[0].at, 8f); Shot("88d-stone-and-flower.png"); }

                // The wall, with a raid on the way.
                game.orders.Drop();
                game.day.time = 0.05f;
                var wall = game.buildings.Place(BuildingKind.Wall, v.at);
                wall.progress = 1f;
                v.Finished(wall, false);
                game.buildings.Raise(wall, 0f);
                wall.model.localScale = Vector3.one;
                foreach (var m in v.members) { m.Order(v.at + new Vector3(m.seed % 9 - 4f, 0f, m.seed % 7 - 9f)); m.health = Mathf.Min(m.health, 0.8f); }
                var b = NextStrangers(game);
                // (They have only just come ashore.)
                Until(20f, () => game.strangers.StartRaid(b));
                game.orders.picked.AddRange(v.members.Where(m => m.Fit));
                Run(8f);
                Look(v.at, 58f);
                Shot("88e-wall-and-raid.png");
                var ring = Buildings.WallOf(wall);
                Look(v.at + new Vector3(Mathf.Cos(ring.gates[0]), 0f, Mathf.Sin(ring.gates[0])) * ring.radius, 16f);
                Shot("88f-gate.png");
                Until(80f, () => game.strangers.Raiders.Any(m => FlatGap(m.Position, v.at) < 14f));
                var raider = game.strangers.Raiders.OrderBy(m => FlatGap(m.Position, v.at)).FirstOrDefault();
                if (raider != null) { Look(raider.Position, 17f); Shot("88g-raiders.png"); }

                // The end, and the dream.
                foreach (var m in v.members.ToList()) m.TakeHit(999f, null, Vector3.zero);
                Run(3f);
                Shot("90-fallen.png");
                Run(3f);
                game = StartStage<TribeStageGame>(TribeScenePath);
                cam = game.view.Cam;
                Run(2.2f);
                Shot("90b-dream.png");
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                if (shadows > 0f) TribeStageGame.SetShadows(shadows);
                Island.Use(0);
            }
        }
    }
}

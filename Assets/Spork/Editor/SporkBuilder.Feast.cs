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
    /// The checks and pictures of the feast, and of giving jobs by clicking a hut and turning buildings.
    public static partial class SporkBuilder
    {
        /// Check: members picked and a click on a hut give them its job; + is for whoever is picked; fishing without rods takes
        /// four times as long; buildings can be turned while placing, and stay turned after loading.
        [MenuItem("Spork/Check Hut Jobs")]
        public static void CheckHutJobs()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                var game = OpenTribeStage();
                game.strangers.peaceful = true;
                var v = game.home;
                var orders = game.orders;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.Step(dt); t += dt; } return t; }
                RaiseHuts(game);
                game.day.time = 0.05f;
                Run(0.3f);
                foreach (var m in v.members) { m.Leave(); v.GiveJob(m, Job.None); }
                Building Of(BuildingKind k) => v.buildings.Find(b => b.kind == k);
                // A real click in the middle of a hut, with nobody of yours before it.
                void ClickHut(BuildingKind k)
                {
                    var b = Of(k);
                    game.view.LookAt(b.at, 26f);
                    game.view.Snap();
                    orders.Click(game.view.Cam.WorldToScreenPoint(b.at + Vector3.up * 1.5f));
                }
                var others = v.members.Where(m => !m.chief).ToList();
                foreach (var m in v.members) m.transform.position = m.goal = OnGround(v.at + Quaternion.Euler(0f, 60f * v.members.IndexOf(m), 0f) * Vector3.forward * 3f);
                orders.picked.Clear();
                ClickHut(BuildingKind.Fishing);
                Expect("with nobody picked a click on a hut only says what to do", others.All(m => m.job == Job.None && !m.becoming.HasValue) && game.hud.toastText.text.Contains("Pick some members"));
                orders.picked.AddRange(others.Take(2));
                ClickHut(BuildingKind.Fishing);
                Expect("two picked and a click on the fishing hut: both go there", others.Take(2).All(m => m.becoming == Job.Fisher && m.state == Member.State.Ordered) && others.Skip(2).All(m => !m.becoming.HasValue));
                float took = Until(40f, () => others.Take(2).All(m => m.job == Job.Fisher));
                Expect($"and come away as fishers ({took:0.0} s), the others stay as they were", took < 40f && v.CountOf(Job.Fisher) == 2 && others.Skip(2).All(m => m.job == Job.None) && others.Take(2).All(m => FlatGap(m.Position, Of(BuildingKind.Fishing).at) < 9f));
                Expect("without the idea they have a net, not a rod", others[0].body.Torso.Find("hand net") != null && others[0].body.Torso.Find("rod") == null);
                ClickHut(BuildingKind.Fishing);
                Expect("fishers have that job already", game.hud.toastText.text.Contains("already"));
                ClickHut(BuildingKind.Hunting);
                orders.SendTo(v.at + Vector3.right * 6f);
                Run(6f);
                Expect("whoever is sent elsewhere on the way keeps its old job", others.Take(2).All(m => m.job == Job.Fisher && !m.becoming.HasValue));
                orders.picked.Clear();
                orders.picked.Add(v.Chief);
                ClickHut(BuildingKind.Hunting);
                Expect("a chief gets no job", v.Chief.job == Job.None && !v.Chief.becoming.HasValue && game.hud.toastText.text.Contains("chief"));
                orders.picked.AddRange(others.Skip(2).Take(1));
                ClickHut(BuildingKind.Gathering);
                Until(40f, () => others[2].job == Job.Gatherer);
                Expect("with the chief along, only the others get it", others[2].job == Job.Gatherer && v.Chief.job == Job.None);
                orders.picked.Clear();
                orders.picked.AddRange(others.Take(2));
                Run(0.1f);
                game.hud.jobButton[(Job.Guard, 1)].onClick.Invoke();
                Expect("+ is for those who are picked", others.Take(2).All(m => m.job == Job.Guard) && v.CountOf(Job.Guard) == 2);
                orders.picked.Clear();

                // How long a catch takes.
                var fisher = others[0];
                foreach (var m in others) v.GiveJob(m, Job.None);
                float Catch()
                {
                    fisher.Leave(); fisher.load = 0; fisher.wear.Carry(null);
                    v.GiveJob(fisher, Job.None);
                    v.Pay((Good.Fruit, v.Count(Good.Fruit))); v.Put(Good.Fruit, 30);
                    v.GiveJob(fisher, Job.Fisher);
                    Until(120f, () => fisher.site?.work == Work.Fish && fisher.task == Member.Task.Doing);
                    return Until(60f, () => fisher.load > 0);
                }
                float net = Catch();
                v.stone.found.Add(Idea.Fishing);
                v.Learned(Idea.Fishing);
                Expect("with the idea they carry rods at once", fisher.body.Torso.Find("rod") != null && fisher.body.Torso.Find("hand net") == null);
                float rod = Catch();
                Expect($"a catch takes {net:0.0} s with a net and {rod:0.0} s with a rod", Mathf.Abs(rod - 5f) < 0.6f && Mathf.Abs(net - 20f) < 1f);

                // Turning.
                v.Put(Good.Wood, 60); v.Put(Good.Stone, 40);
                var at = RoomFor(game, BuildingKind.Hut).Value;
                game.view.LookAt(at, 26f);
                game.view.Snap();
                game.buildings.Begin(BuildingKind.Hut);
                game.buildings.Point(game.view.Cam.WorldToScreenPoint(at));
                Quaternion Shadow() => game.buildings.ShadowModel.rotation;
                float first = Shadow().eulerAngles.y;
                game.TurnKey(true, false, dt);
                game.TurnKey(false, false, dt);
                Expect("one press of R turns it 15 degrees", Mathf.Abs(Mathf.DeltaAngle(first, Shadow().eulerAngles.y) - 15f) < 0.1f);
                game.TurnKey(true, true, dt);
                game.TurnKey(false, true, dt);
                Expect("Shift and R turn it back", Mathf.Abs(Mathf.DeltaAngle(first, Shadow().eulerAngles.y)) < 0.1f);
                for (float t = 0f; t < 1f; t += dt) game.TurnKey(true, false, dt);
                game.TurnKey(false, false, dt);
                float set = Shadow().eulerAngles.y;
                Expect($"held down it keeps turning ({Mathf.DeltaAngle(first, set):0} degrees in a second)", Mathf.DeltaAngle(first, set) > 60f);
                game.buildings.Point(game.view.Cam.WorldToScreenPoint(at));
                Expect("it stays turned while the pointer moves", Mathf.Abs(Mathf.DeltaAngle(set, Shadow().eulerAngles.y)) < 0.1f);
                Expect("and is built that way", game.buildings.Drop() && Mathf.Abs(Mathf.DeltaAngle(set, v.buildings.Last().model.eulerAngles.y)) < 0.1f);
                game.buildings.Begin(BuildingKind.Store);
                Expect("the next one looks at the fire again", game.buildings.turned == null && game.buildings.CanTurn);
                game.Escape();
                Expect("a wall can't be turned", !game.buildings.CanTurn);
                orders.picked.Clear();
                orders.picked.Add(others[1]);
                orders.SendForJob(Of(BuildingKind.Hunting));
                AutoSave.On = false;
                Expect("saved", others[1].becoming == Job.Hunter && game.Save());
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                Expect("after loading it is still turned, and whoever was on its way to a job has it", Mathf.Abs(Mathf.DeltaAngle(set, game.home.buildings.Last().model.eulerAngles.y)) < 0.1f && game.home.CountOf(Job.Hunter) == 1 && game.home.buildings.Count(b => b.yaw.HasValue) == 1);

                // A save from before buildings could be turned and there were feasts: those words aren't in it at all.
                string file = SaveGame.pathOverride, text = File.ReadAllText(file);
                string older = System.Text.RegularExpressions.Regex.Replace(text, "\"yaw\"\\s*:\\s*[-0-9.eE+]+\\s*,?", "");
                older = System.Text.RegularExpressions.Regex.Replace(older, "\"signs\"\\s*:\\s*\\[[^\\]]*\\]\\s*,?", "");
                older = System.Text.RegularExpressions.Regex.Replace(older, ",(\\s*[}\\]])", "$1");
                File.WriteAllText(file, older);
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                Expect("in an older save every building looks at the fire, as it did", text != older && !older.Contains("\"yaw\"") && game.home.buildings.Count == 4 && game.home.buildings.All(b => !b.yaw.HasValue
                    && Vector3.Dot(b.model.forward, (game.home.at - b.at).normalized) > 0.95f) && game.strangers.tribes.All(t => t.signs != null && t.feast == 0));
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = false; }
            Debug.Log("[Spork] hut jobs check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// A tribe with all its hearts, a feast ground and food: ready to be asked.
        static (TribeStageGame game, StrangerTribe tribe) OpenForFeast(bool trap)
        {
            var (game, t) = OpenWithStrangers();
            var at = RoomFor(game, BuildingKind.Feast).Value;
            game.home.Finished(game.buildings.Put(BuildingKind.Feast, at, at, 1f), false);
            t.hearts = Strangers.Hearts;
            game.home.Put(Good.Fruit, 60);
            game.strangers.nextTrap = trap;
            return (game, t);
        }

        /// Check: what a feast needs; the walk there, the signs, eating and dancing; friends for good; a trap won and a trap lost;
        /// hitting the guests; how often it is a trap; a feast goes on after loading.
        [MenuItem("Spork/Check Feast")]
        public static void CheckFeast()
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
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.Step(dt); t += dt; } return t; }
                // The guests are nearly there.
                void Bring() { Run(0.2f); Muster(game, all.FeastAt + (a.at - all.FeastAt).normalized * 14f, all.Guests.ToArray()); foreach (var m in all.Guests.ToList()) m.ToFeast(0f); }

                // What it takes.
                Expect("no feast without all their hearts", all.NoFeast(a).Contains("four hearts") && !all.Invite(a));
                a.hearts = Strangers.Hearts;
                Expect("nor without a feast ground, and it says what that costs", all.NoFeast(a).Contains("feast ground") && all.NoFeast(a).Contains("10"));
                var at = RoomFor(game, BuildingKind.Feast).Value;
                game.home.Finished(game.buildings.Put(BuildingKind.Feast, at, at, 1f), false);
                foreach (var g in new[] { Good.Fruit, Good.Meat, Good.Fish }) v.Pay((g, v.Count(g)));
                v.Put(Good.Fruit, 29);
                Expect("nor with 29 food", all.NoFeast(a).Contains("30 food") && !all.Invite(a));
                v.Put(Good.Fruit, 21);
                Expect("then they can be asked", all.NoFeast(a) == null);

                // How often it is a trap, and what can be seen.
                int traps = 0, odd = 0; bool right = true;
                for (int i = 0; i < 4000; i++)
                {
                    all.Draw(a);
                    if (a.betrays) traps++; else if (a.signs.Count > 0) odd++;
                    right &= a.betrays ? a.signs.Count == 2 && a.signs[0] != a.signs[1] : a.signs.Count <= 1;
                }
                Expect($"of 4000 feasts {traps / 40f:0.0}% are traps, and {100f * odd / (4000 - traps):0}% of the honest guests look odd", traps > 920 && traps < 1080 && odd > (4000 - traps) * 0.17f && odd < (4000 - traps) * 0.23f);
                Expect("a trap shows two signs, honest guests at most one", right);

                // Honest guests, by the button on their card.
                all.nextTrap = false;
                game.hud.strangers.Show(a);
                Run(0.1f);
                Expect("their card has the button", game.hud.strangers.askButton.gameObject.activeInHierarchy && game.hud.strangers.askButton.GetComponentInChildren<UnityEngine.UI.Text>().text.Contains("Invite"));
                game.hud.strangers.askButton.onClick.Invoke();
                Expect("asking costs 30 food, and they all set off", v.Count(Good.Food) == 20 && a.feast == (int)FeastPart.Coming && !a.betrays && all.Guests.Count() == a.village.members.Count && all.Guests.All(m => m.wear.Shown == Job.None));
                Expect("the sign says to watch them, whatever else there is to do", game.Goal().Contains("on their way to your feast"));
                Expect("nobody's place by the fire is on the feast ground", v.members.All(m => v.Seat(m, out var mat) && FlatGap(mat, all.FeastAt) > FeastGround.Radius));
                a.signs.Clear();
                var one = v.members.Find(m => m.job == Job.Guard) ?? v.members[1];
                v.GiveJob(one, Job.Guard);
                float walk = Until(200f, () => all.Part == FeastPart.Eating);
                // (Whoever is fetching something from far away needs longer than this looks at them: they start from the village.)
                foreach (var m in v.members) if (FlatGap(m.Position, v.at) > 20f) { m.Leave(); m.Stand(); Muster(game, v.at, m); }
                Expect($"they walk there ({walk:0} s) and sit in a ring", walk < 200f && all.Guests.All(m => FlatGap(m.Position, all.FeastAt) < FeastGround.HostRing + 1.5f));
                Run(0.1f);
                Expect("the fire burns and every guest has a bowl", all.FeastFire.HasValue && all.BowlsShown == all.Guests.Count());
                Until(12f, () => v.members.Where(m => m.job != Job.Guard).All(m => FlatGap(m.Position, all.FeastAt) < FeastGround.HostRing + 2f));
                Expect("yours sit down with them, but the guards don't", v.members.Where(m => m.job != Job.Guard && !m.lost).All(m => FlatGap(m.Position, all.FeastAt) < FeastGround.HostRing + 2f) && FlatGap(one.Position, all.HostSeat(one)) > 1f);
                var guest = all.Guests.First();
                float full = all.BowlOf(guest);
                Run(5f);
                Expect("the bowls get emptier", all.BowlOf(guest) < full - 0.1f && all.Eats(guest));
                Expect("no raid meanwhile, and nobody else can be asked", !all.StartRaid(a) && all.NoFeast(a) != null);
                Until(30f, () => all.DancingTime);
                Run(2f);
                Expect($"then they dance ({all.Guests.Count(m => m.Dancing)} guests, {v.members.Count(m => m.Dancing)} of yours)", all.Guests.Count(m => m.Dancing) >= all.Guests.Count() - 1 && v.members.Count(m => m.Dancing) >= 2);
                Until(30f, () => a.feast == 0);
                Expect("friends for good, with hearts over them", a.Standing == Standing.Friend && a.Settled && game.hud.strangers.LoveShowing > 3 && game.hud.strangers.FriendShowing(0));
                Expect("friends can't be attacked and don't raid", !a.CanBeAttacked && !all.StartRaid(a));
                game.fights.Attack(a);
                Expect("and nobody goes for them", v.members.All(m => m.state != Member.State.Fighting));
                Run(0.2f);
                Expect("the fire is out and the bowls are gone", !all.FeastFire.HasValue && all.BowlsShown == 0);
                Until(120f, () => a.village.members.All(m => m.trip == Member.Trip.None));
                Expect("they go home", a.village.members.All(m => m.trip == Member.Trip.None && FlatGap(m.Position, a.at) < 20f && m.wear.Shown == m.job));
                a.payIn = 0.1f;
                foreach (var g in new[] { Good.Wood, Good.Stone, Good.Shell, Good.Fruit }) v.Pay((g, v.Count(g)));
                v.Put(Good.Fruit, 40);
                int had = Enumerable.Range(0, Village.Kinds).Where(i => i != (int)Good.Fruit).Sum(i => v.Count((Good)i));
                foreach (var m in v.members) v.GiveJob(m, Job.None);
                Until(150f, () => game.hud.events.Last.Contains("Your friends"));
                Expect("friends bring you something", game.hud.events.Last.Contains("Your friends") && game.hud.events.Last.Contains("10"));

                // A trap, saved and loaded on the way.
                (game, a) = OpenForFeast(true); v = game.home; all = game.strangers;
                Expect("asked", all.Invite(a) && a.betrays && a.signs.Count == 2);
                a.signs.Clear();
                a.signs.AddRange(new[] { (int)FeastSign.Whisper, (int)FeastSign.Spear });
                foreach (var m in a.village.members) m.LeaveFeast();
                foreach (var m in a.village.members) { m.trip = Member.Trip.None; m.returning = false; m.ToFeast(0.7f * a.village.members.IndexOf(m)); }
                Expect("one hides a spear, the others nothing", all.Guests.Count(m => m.wear.Shown == Job.Hunter) == 1 && all.Guests.Count(m => m.wear.Shown == Job.None) == all.Guests.Count() - 1);
                float when = Until(40f, () => all.Whispering.HasValue);
                if (all.Whispering is (Member, Member) pair) { game.view.LookAt(pair.Item1.Position, 20f); game.view.Snap(); }
                game.Step(dt);
                game.hud.Step(dt, game.orders, game.view.Cam);
                Expect($"two of them whisper on the way, standing close, and it can be seen ({when:0} s)", when < 40f && all.Whispering.HasValue && game.hud.strangers.PsstShowing && FlatGap(all.Whispering.Value.a.Position, all.Whispering.Value.b.Position) < 8f);
                AutoSave.On = false;
                var where = all.Guests.Select(m => m.Position).ToList();
                Expect("saved", game.Save());
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                v = game.home; all = game.strangers; all.peaceful = true; a = all.tribes[0];
                Expect("after loading they are still coming, from where they were, and still mean it", a.feast == (int)FeastPart.Coming && a.betrays && a.signs.SequenceEqual(new[] { (int)FeastSign.Whisper, (int)FeastSign.Spear }) && all.Guests.Count() == where.Count && all.Guests.Zip(where, (m, p) => FlatGap(m.Position, p)).All(d => d < 3f));
                a.signs[0] = (int)FeastSign.FullBowls;
                a.signs[1] = (int)FeastSign.Stare;
                Bring();
                Until(60f, () => all.Part == FeastPart.Eating);
                guest = all.Guests.First();
                Run(9f);
                var starer = all.Guests.FirstOrDefault(all.Stares);
                Expect("their bowls stay full, and one goes to look at your store", all.BowlOf(guest) == 1f && !all.Eats(guest) && starer != null && FlatGap(starer.Position, all.GuestSeat(starer)) > 1.5f);
                v.Chief.health = 1f;
                for (int i = 0; i < 4; i++) game.Join(v, v.Chief.body.design, Job.Guard);
                game.view.LookAt(all.FeastAt, 14f);
                game.view.Snap();
                Until(60f, () => all.Trap);
                Expect("the dark turn plays, once", game.sounds.betray != null && game.sounds.betrayals == 1);
                Expect("the dancing stops: a trap! All their hearts are gone", all.Trap && a.Angry && a.hearts == 0 && game.hud.toastText.text.Contains("trap") && all.DancingTime == false);
                Run(3f);
                Expect("they fight, and so do yours", all.Guests.Count(m => m.state == Member.State.Fighting) >= 2 && v.members.Count(m => m.state == Member.State.Fighting) >= 3);
                foreach (var m in all.Guests.ToList()) if (!m.chief) m.TakeHit(9999f, v.members[0], Vector3.zero);
                a.village.Chief.TakeHit(9999f, v.members[0], Vector3.zero);
                Until(8f, () => a.begging);
                Expect("every guest beaten: their chief begs, and the feast is over", a.begging && a.feast == 0);
                game.strangers.Settle(a, Spoils.StayAndPay);
                Expect("and you choose, as after any fight", a.Standing == Standing.PaysYou);

                // A trap that is lost.
                (game, a) = OpenForFeast(true); v = game.home; all = game.strangers;
                all.Invite(a);
                foreach (var g in new[] { Good.Wood, Good.Stone }) { v.Pay((g, v.Count(g))); v.Put(g, 21); }
                Bring();
                Until(60f, () => all.Part == FeastPart.Eating);
                a.feastClock = Strangers.FeastTime;
                Until(2f, () => all.Trap);
                Run(1f);
                // (One is away at work, far off, and lives.)
                var saved = v.members.First(m => !m.chief);
                Muster(game, a.at + (all.FeastAt - a.at).normalized * 12f, saved);
                foreach (var m in v.members.ToList()) if (m != saved) m.TakeHit(9999f, null, Vector3.zero);
                int wood = v.Count(Good.Wood), food = v.Count(Good.Food);
                Until(6f, () => a.feast == 0);
                Expect($"nobody left standing: they take half of everything (wood {wood} to {v.Count(Good.Wood)})", a.feast == 0 && v.Count(Good.Wood) == wood - wood / 2 && a.stores[(int)Good.Wood] >= wood / 2 && v.Count(Good.Food) < food);
                Expect("and go home as enemies, carrying it", a.Standing == Standing.Stranger && a.hearts == 0 && a.Angry && a.village.members.Count(m => m.wear.Carried.HasValue) >= 2 && a.village.members.Where(m => m.Fit).All(m => m.trip == Member.Trip.Feast && m.returning));
                Expect("the game goes on with whoever is left", game.mode == TribeStageGame.Mode.Playing && v.members.Contains(saved));

                // Hitting honest guests.
                (game, a) = OpenForFeast(false); v = game.home; all = game.strangers;
                all.Invite(a);
                Bring();
                Until(60f, () => all.Part == FeastPart.Eating);
                Run(3f);
                game.orders.picked.Clear();
                game.orders.picked.AddRange(v.members);
                game.fights.Attack(a);
                Run(1f);
                Expect("attacking honest guests: no hearts, no feast, and they run home", a.hearts == 0 && a.Angry && a.feast == 0 && !all.Trap && a.village.members.Where(m => m.Fit).All(m => m.returning || m.state == Member.State.Fighting));
                // Those who meant to betray you only waited for it.
                (game, a) = OpenForFeast(true); v = game.home; all = game.strangers;
                all.Invite(a);
                Bring();
                Until(60f, () => all.Part == FeastPart.Eating);
                game.orders.picked.Clear();
                game.orders.picked.AddRange(v.members);
                game.fights.Attack(a);
                Expect("attacking false guests starts the fight early", all.Trap && a.Angry);

                // Test words.
                (game, a) = OpenWithStrangers(); all = game.strangers;
                foreach (char c in TribeStageGame.TrapCode) game.TypeForCheck(c);
                Expect("typing trick brings false guests at once", all.Part == FeastPart.Coming && a.betrays && all.FeastPlace != null);
                (game, a) = OpenWithStrangers(); all = game.strangers;
                foreach (char c in TribeStageGame.FeastCode) game.TypeForCheck(c);
                Expect("typing feast honest ones", all.Part == FeastPart.Coming && !a.betrays);
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                SaveGame.pathOverride = null;
                AutoSave.On = false;
            }
            Debug.Log("[Spork] feast check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures 93: the raft, the hut tip and turning, the build menu, the feast ground, and a feast from start to end.
        public static void RenderFeastPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var made = TribeLibrary.All.ToList();
            TribeLibrary.UseForNow(TribeLibrary.StandIns());
            float shadows = -1f;
            try
            {
                var (game, a) = OpenForFeast(true);
                var cam = game.view.Cam;
                var v = game.home;
                var all = game.strangers;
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
                RaiseStone(game);
                RaiseHuts(game);
                v.Put(Good.Wood, 40); v.Put(Good.Stone, 30);
                for (int i = 0; i < 4; i++) game.Join(v, v.Chief.body.design, i % 2 == 0 ? Job.Guard : Job.None);
                Run(1f);
                cam.transform.position = a.raft.position + new Vector3(5f, 4.5f, 8f);
                cam.transform.LookAt(a.raft.position + Vector3.up * 2f);
                game.hud.Canvas.enabled = false;
                Render(cam, Path.Combine(outDir, "93-raft.png"));
                game.hud.Canvas.enabled = true;

                // The screen with the jobs open, the goods' names and the keys.
                Look(v.at, 32f);
                Run(6f);
                game.hud.Event("An egg hatched! The young one can work when it has grown up.");
                game.hud.Event("One of your tribe has fallen. A stone and a flower mark the place.", 6f, true);
                Run(0.2f);
                Shot("94-screen.png");
                game.hud.ShowJobs(true);
                game.hud.ShowKeys(true);
                game.hud.Canvas.GetComponentInChildren<PointerOver>().over = true;
                Run(0.4f);
                Shot("94b-screen-open.png");
                game.hud.Canvas.GetComponentInChildren<PointerOver>().over = false;
                game.hud.ShowJobs(false);
                game.hud.ShowKeys(false);

                // A job by a hut.
                var hut = v.buildings.Find(b => b.kind == BuildingKind.Fishing);
                game.orders.picked.AddRange(v.members.Where(m => !m.chief).Take(2));
                Look(hut.at, 24f);
                game.orders.overHut = hut;
                game.hud.Step(0.02f, game.orders, cam);
                Shot("93b-hut-tip.png");
                game.orders.picked.Clear();
                game.orders.overHut = null;
                var room = RoomFor(game, BuildingKind.Hut).Value;
                Look(room, 24f);
                game.buildings.Begin(BuildingKind.Hut);
                game.buildings.Point(cam.WorldToScreenPoint(room));
                game.buildings.Turn(75f);
                game.hud.Step(0.02f, game.orders, cam);
                Shot("93c-turning.png");
                game.Escape();
                game.hud.menu.Open();
                Run(0.1f);
                Shot("93d-build-menu.png");
                game.hud.menu.Close();

                // The ground, the card, and the feast.
                Look(all.FeastAt, 20f);
                Shot("93e-feast-ground.png");
                game.hud.strangers.Show(a);
                Run(0.1f);
                Shot("93f-invite-card.png");
                game.hud.strangers.askButton.onClick.Invoke();
                a.signs.Clear();
                a.signs.AddRange(new[] { (int)FeastSign.Whisper, (int)FeastSign.Spear });
                foreach (var m in all.Guests.ToList()) m.ToFeast(0.7f * a.village.members.IndexOf(m));
                Until(40f, () => all.Whispering.HasValue);
                Run(1f);
                if (all.Whispering is (Member, Member) two) Look(two.Item1.Position, 17f);
                Shot("93g-whisper.png");
                Until(160f, () => all.Part == FeastPart.Eating);
                a.betrays = false;
                Run(8f);
                Look(all.FeastAt, 19f);
                Shot("93h-eating.png");
                Look(all.FeastAt, 34f);
                Shot("93i-feast-usual.png");
                game.day.time = DayCycle.MidnightAt;
                Until(30f, () => all.DancingTime);
                Run(2f);
                Look(all.FeastAt, 22f);
                Shot("93j-dancing-night.png");
                game.day.time = 0.1f;
                Until(30f, () => a.feast == 0);
                Run(0.5f);
                Look(all.FeastAt, 22f);
                Shot("93k-friends.png");

                (game, a) = OpenForFeast(true); v = game.home; all = game.strangers; cam = game.view.Cam;
                for (int i = 0; i < 4; i++) game.Join(v, v.Chief.body.design, Job.Guard);
                all.Invite(a);
                Run(0.2f);
                Muster(game, all.FeastAt + (a.at - all.FeastAt).normalized * 14f, all.Guests.ToArray());
                foreach (var m in all.Guests.ToList()) m.ToFeast(0f);
                Until(60f, () => all.Part == FeastPart.Eating);
                Run(3f);
                a.feastClock = Strangers.FeastTime;
                Until(2f, () => all.Trap);
                Run(1.6f);
                Look(all.FeastAt, 24f);
                Shot("93l-trap.png");
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                if (shadows >= 0f) TribeStageGame.SetShadows(shadows);
            }
        }
    }
}

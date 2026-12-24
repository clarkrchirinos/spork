using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The checks and pictures of the strangers from the sea, and the pictures to draw over on the drawing page.
    public static partial class SporkBuilder
    {
        static float FlatGap(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// Check: the first raft comes after 4 minutes, the next ones by both rules; they sail in, come ashore, light a fire and
        /// put up huts; a click opens their card; each kind of favour gives a heart, and so do liked ideas and a gift, once each;
        /// goods come back when the carrier is sent elsewhere; unanswered favours go away; it is all saved, and a change in the
        /// tribe maker leaves a saved game alone.
        [MenuItem("Spork/Check Strangers")]
        public static void CheckStrangers()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            var made = TribeLibrary.All.Select(t => t.Clone()).ToList();
            TribeLibrary.UseForNow(TribeLibrary.StandIns());
            try
            {
                var game = OpenTribeStage();
                var v = game.home;
                var all = game.strangers;
                all.peaceful = true;
                var hud = game.hud;
                // (All that is tried out with the first tribe takes long: until then no other one is due.)
                bool alone = true;
                void Keep() { if (alone && all.tribes[0].landed > 60f) all.tribes[0].landed = 60f; }
                void One() { Keep(); game.Step(dt); }
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) One(); }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { One(); t += dt; } return t; }
                void Set(Good g, int n) { v.Pay((g, v.Count(g))); v.Put(g, n); }
                // Time goes by for the strangers only.
                void Wait(float secs) { for (float t = 0f; t < secs; t += 0.1f) { Keep(); all.Step(0.1f); } }
                Vector2 On(Vector3 p) => game.view.Cam.WorldToScreenPoint(p);

                Expect("four tribes are chosen, all different, with 5, 6, 7 and 8 members", all.tribes.Count == 4 && all.tribes.Select(t => t.Name).Distinct().Count() == 4 && all.tribes.Select(t => t.people).SequenceEqual(new[] { 5, 6, 7, 8 }));
                Expect("each has a beach of its own, the nearest first, none near your village", all.tribes.All(t => FlatGap(t.at, v.at) > 60f && all.tribes.All(o => o == t || FlatGap(o.at, t.at) > 50f)) && FlatGap(all.tribes[0].landing, v.at) <= FlatGap(all.tribes[3].landing, v.at));
                game.Step(dt);
                Expect("nobody is there at first", all.Newest == null && game.everyone.Count(m => m.village.title == all.tribes[0].Name) == 0 && !hud.strangers.WishShowing(0));

                // The first raft.
                Wait(Strangers.FirstRaft - 2f);
                Expect($"nothing comes in the first {Strangers.FirstRaft:0} seconds", all.Newest == null);
                Wait(3f);
                var a = all.tribes[0];
                Expect("then there is a sail on the sea", a.Standing == Standing.Sailing && hud.events.Last.Contains("sail") && a.raft != null && Island.Out(a.raft.position.x, a.raft.position.z) > 1.1f);
                Expect("they all stand on the raft, the chief in front with a headdress", a.village.members.Count == 5 && a.village.members.All(m => m.aboard && FlatGap(m.Position, a.raft.position) < 4.5f && m.Position.y > a.raft.position.y) && a.village.Chief.headdress != null);
                Expect("their chief's face is on the sign", a.face != null && a.face.texture.GetPixels32().Select(c => (c.r >> 4, c.g >> 4, c.b >> 4)).Distinct().Count() > 12);
                float far = FlatGap(a.raft.position, a.landing);
                Run(6f);
                Expect("the raft comes nearer", FlatGap(a.raft.position, a.landing) < far - 30f && a.village.members.All(m => FlatGap(m.Position, a.raft.position) < 4.5f));
                Until(20f, () => a.Standing == Standing.Settling);
                Expect("it lands, and they step ashore on dry ground", a.village.members.All(m => !m.aboard && Island.Depth(m.Position.x, m.Position.z) < Island.WadeDepth && Mathf.Abs(m.Position.y - Island.Height(m.Position.x, m.Position.z)) < 0.1f));
                Expect("no fire burns yet", !a.village.HasFire);
                Until(40f, () => a.Here);
                Expect("they light a fire and put up huts of their own shape", a.Here && a.village.HasFire && a.village.burning == 1f && a.huts.Count == 2 && a.models.All(m => m.localScale.y > 0.99f && m.name == TribeLibrary.Huts[a.entry.hut].ToLowerInvariant()));
                Debug.Log("[Spork] from their fire: " + string.Join(", ", a.village.members.Select(m => m.name + " " + FlatGap(m.Position, a.at).ToString("0"))));
                Expect("they live by it", a.village.members.All(m => FlatGap(m.Position, a.at) < Village.TreeReach + 5f) && FlatGap(a.village.Chief.Position, a.at) < 14f);
                Expect("nobody can walk through the huts", a.huts.All(h => !game.finder.Stands(h)));
                Expect("your own village is as it was", v.members.Count == 5 && v.buildings.Count == 0);
                var reach = new List<Vector3>();
                Expect("one can walk there from your village", game.finder.Snap(a.at, 4f, out var there) && game.finder.Find(v.Chief.Position, there, reach));

                // The card.
                game.view.LookAt(a.at, 30f);
                game.view.Snap();
                game.orders.picked.Clear();
                game.orders.Click(On(a.huts[0] + Vector3.up * 1.4f));
                Expect("a click on a hut opens the tribe's card", hud.strangers.Open == a && hud.strangers.title.text.Contains(a.Name) && hud.strangers.likes.text.Contains(Ideas.Of((Idea)a.entry.likes[0]).hint));
                game.Escape();
                Expect("Esc closes it", hud.strangers.Open == null && !game.pause.IsOpen);
                game.orders.picked.Add(v.Chief);
                game.orders.Click(On(a.village.members[2].Middle));
                Expect("so does one on a member of theirs, and nobody is sent", hud.strangers.Open == a && v.Chief.task == Member.Task.None);
                hud.strangers.closeButton.onClick.Invoke();
                hud.strangers.SignOf(0).onClick.Invoke();
                Expect("or on their sign at the top, which looks there too", hud.strangers.Open == a && FlatGap(game.view.wantFocus, a.at) < 1f);
                hud.strangers.SignOf(1).onClick.Invoke();
                Expect("the others' signs say that nobody came yet", hud.toastText.text.Contains("Nobody has come"));
                game.orders.Drop();

                // A favour: goods.
                game.day.time = 0.05f;
                Expect("after a while they ask for something", Until(40f, () => a.favour.Ask != Ask.None) < 40f && hud.strangers.WishShowing(0));
                all.AskFrom(a, Ask.Bring, Good.Wood);
                int much = a.favour.much;
                Run(0.3f);
                Expect("they ask for 10 to 20 wood", much >= 10 && much <= 20 && hud.strangers.ask.text.Contains(much + " wood") && hud.strangers.askButton.gameObject.activeSelf);
                Set(Good.Wood, much - 1);
                hud.strangers.askButton.onClick.Invoke();
                Expect("with too little nobody goes, and the card says why", hud.strangers.answer.text.Contains("You have " + (much - 1)) && v.Count(Good.Wood) == much - 1);
                Set(Good.Wood, 40);
                foreach (var m in v.members) { m.Leave(); m.load = 0; m.wear.Carry(null); v.GiveJob(m, Job.None); m.state = Member.State.Working; }
                hud.strangers.askButton.onClick.Invoke();
                var carrier = v.members.Find(m => m.task != Member.Task.None && m.site.work == Work.Bring);
                Expect("with enough somebody sets off with it", carrier != null && !carrier.chief && carrier.wear.Carried == Good.Wood && v.Count(Good.Wood) == 40 - much && all.OnTheWay(Good.Wood) == much);
                Run(2f);
                carrier.Order(v.at + Vector3.forward * 6f);
                Expect("sent elsewhere, the wood is back", v.Count(Good.Wood) == 40 && all.OnTheWay(Good.Wood) == 0 && carrier.wear.Carried == null && a.hearts == 0);
                Run(0.3f);
                hud.strangers.askButton.onClick.Invoke();
                carrier = v.members.Find(m => m.task != Member.Task.None && m.site.work == Work.Bring);
                float took = Until(200f, () => a.hearts == 1);
                Expect($"brought there ({took:0} s), it gives a heart", a.hearts == 1 && a.favour.Ask == Ask.None && carrier.wear.Carried == null && v.Count(Good.Wood) == 40 - much && hud.events.Last.Contains("1 of 4"));
                Run(0.1f);
                Expect("the sign shows it", hud.strangers.HeartsShowing(0) == 1);
                Until(200f, () => carrier.state == Member.State.Working && FlatGap(carrier.Position, v.at) < 20f);
                Expect("and the carrier comes home", FlatGap(carrier.Position, v.at) < 20f);

                // Left undone.
                all.AskFrom(a, Ask.Bring, Good.Stone);
                Wait(Strangers.AskFor + 1f);
                Expect("a favour left for 5 minutes goes away, without a heart", a.favour.Ask == Ask.None && a.hearts == 1 && hud.events.Last.Contains("gave up"));

                // Somebody lost.
                game.day.time = 0.05f;
                all.AskFrom(a, Ask.Lost);
                Run(0.3f);
                var lost = a.Lost;
                Expect("one of them is lost, well away from both villages, and the card says where", a.favour.Ask == Ask.Lost && !lost.chief && FlatGap(lost.Position, a.at) > 30f && FlatGap(lost.Position, v.at) > 25f && hud.strangers.ask.text.Contains("lost"));
                var was = lost.Position;
                Run(15f);
                Expect("it stays where it is", FlatGap(lost.Position, was) < 1f);
                game.view.LookAt(lost.Position, 20f);
                game.view.Snap();
                game.Step(dt);
                Expect("with a ? over it", hud.strangers.LostShowing(0));
                game.finder.Snap(lost.Position + Vector3.right * 9f, 12f, out var beside);
                var guide = v.members[1];
                guide.transform.position = beside;
                game.orders.picked.Clear();
                game.orders.picked.Add(guide);
                game.orders.Click(On(lost.Middle));
                Expect("a click on it sends the one picked to lead it home", guide.site != null && guide.site.work == Work.Lead);
                Until(20f, () => all.Leader(a) == guide);
                Run(6f);
                Expect("it follows", all.Leader(a) == guide && FlatGap(lost.Position, was) > 3f && FlatGap(lost.Position, guide.Position) < 14f);
                guide.Order(guide.Position);
                Run(3f);
                var stood = lost.Position;
                Run(6f);
                Expect("called off, it waits there", all.Leader(a) == null && FlatGap(lost.Position, stood) < 1.5f && a.favour.Ask == Ask.Lost);
                game.orders.SendToWork(a.site);
                took = Until(150f, () => a.hearts == 2);
                Expect($"home again ({took:0} s), that gives a heart", a.hearts == 2 && !lost.lost && FlatGap(lost.Position, a.at) < 17f && !game.sites.all.Exists(s => s.work == Work.Lead));
                game.orders.Drop();

                // Help with a hut.
                game.day.time = 0.05f;
                foreach (var m in v.members) { m.Leave(); m.state = Member.State.Working; m.transform.position = game.finder.Snap(a.at + new Vector3(m.seed % 7 - 3f, 0f, -9f), 12f, out var p) ? p : a.at; }
                all.AskFrom(a, Ask.Help);
                Run(0.3f);
                Expect("they start a third hut", a.favour.Ask == Ask.Help && a.newHut != null && a.huts.Count == 2 && hud.strangers.ask.text.Contains("hut"));
                hud.strangers.Show(a);
                hud.strangers.askButton.onClick.Invoke();
                Expect("the button sends three", v.members.Count(m => m.site == a.site) == 3);
                took = Until(90f, () => a.hearts == 3);
                Expect($"together they finish it in {took:0} s, for a heart", a.hearts == 3 && took < 60f && a.huts.Count == 3 && a.models.Count == 3 && a.newHut == null && a.models[2].localScale.y > 0.99f);

                // Ideas they like, and a gift.
                a.hearts = 0;
                v.stone.found.Add((Idea)a.entry.likes[0]);
                Run(1.5f);
                Expect("an idea they like gives a heart", a.hearts == 1);
                Run(5f);
                Expect("only once", a.hearts == 1 && a.liked.Count == 1);
                hud.strangers.Show(a);
                Expect("the card shows which", hud.strangers.likes.text.Contains("you have it"));
                Expect("no gift before that has been thought of", !hud.strangers.giftButton.interactable);
                v.stone.found.Add(Idea.Gifts);
                Set(Good.Shell, 25);
                Run(0.3f);
                hud.strangers.giftButton.onClick.Invoke();
                Expect("then somebody brings them 10 shells", v.Count(Good.Shell) == 15 && all.OnTheWay(Good.Shell) == 10);
                Until(200f, () => a.gifted);
                Run(0.3f);
                Expect("for one heart, once", a.hearts == 2 && a.gifted && !hud.strangers.giftButton.gameObject.activeSelf && !all.Send(a, true, out _));

                // The next ones.
                alone = false;
                foreach (char c in TribeStageGame.LevelCode) game.TypeForCheck(c);
                Expect("the test code fills the hearts", a.Full && a.hearts == 4);
                a.landed = 100f;
                a.full = 0f;
                Wait(Strangers.AfterFull - 3f);
                bool early = all.tribes[1].Standing != Standing.AtSea;
                Wait(5f);
                Expect($"{Strangers.AfterFull:0} seconds after that the next raft comes", !early && all.tribes[1].Standing == Standing.Sailing && all.tribes[1].village.members.Count == 6);
                Expect("a tribe with four hearts asks for nothing more", a.favour.Ask == Ask.None);
                Wait(60f);
                var b = all.tribes[1];
                Expect("they settle too", b.Here && b.huts.Count == 2);
                b.landed = Strangers.NextRaft - 5f;
                early = all.tribes[2].Standing != Standing.AtSea;
                Wait(7f);
                Expect($"without full hearts it takes {Strangers.NextRaft / 60f:0} minutes", !early && all.tribes[2].Standing == Standing.Sailing);

                // Saving, with somebody lost, one on the way with goods, and one tribe still on the water.
                all.AskFrom(b, Ask.Lost);
                all.tribes[1].hearts = 2;
                var c1 = a;
                c1.hearts = 3;
                all.AskFrom(c1, Ask.Bring, Good.Shell);
                Set(Good.Shell, 50);
                foreach (var m in v.members) { m.Leave(); m.state = Member.State.Working; }
                Expect("somebody is on the way", all.Send(c1, false, out _) && v.Count(Good.Shell) == 50 - c1.favour.much);
                AutoSave.On = false;
                Expect("the game can be saved now", game.Save());
                string design = JsonUtility.ToJson(a.entry.design);
                var (lostAt, bAt, aHuts, name) = (b.Lost.Position, b.at, a.huts.ToList(), a.Name);
                // Meanwhile the maker's list changes completely.
                TribeLibrary.UseForNow(new List<TribeEntry> { new TribeEntry { name = "Somebody else" } });
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                all = game.strangers;
                a = all.tribes[0]; b = all.tribes[1];
                Expect("the same tribes come back, whatever the tribe maker says now", a.Name == name && JsonUtility.ToJson(a.entry.design) == design && all.tribes.All(t => t.Name != "Somebody else"));
                Expect("with their hearts, huts and members", a.hearts == 3 && b.hearts == 2 && a.huts.SequenceEqual(aHuts) && a.models.Count == 3 && a.village.members.Count == 5 && b.village.members.Count == 6 && a.village.HasFire && a.gifted && a.liked.Count == 1);
                Expect("the lost one is still lost, in the same place", b.favour.Ask == Ask.Lost && b.Lost.lost && FlatGap(b.Lost.Position, lostAt) < 1f && game.sites.all.Exists(s => s.work == Work.Lead));
                Expect("what was on the way is in the store again", game.home.Count(Good.Shell) == 50);
                Expect("the raft that was at sea sets sail again", all.tribes[2].Standing == Standing.AtSea);
                for (float t = 0f; t < 70f; t += dt) game.Step(dt);
                Expect("and it lands", all.tribes[2].Here && all.tribes[2].village.members.Count == 7);
                Expect("nobody fell in the sea or got stuck in a hut", game.everyone.Where(m => !m.aboard && !m.Gone).All(m => Island.Depth(m.Position.x, m.Position.z) <= Island.WadeDepth + 0.1f));

                // A tribe save from before there were strangers.
                var old = SaveGame.Read();
                var json = File.ReadAllText(SaveGame.FilePath);
                old.tribe.version = 0;
                old.tribe.strangers.Clear();
                old.tribe.buildings.Clear();
                SaveGame.Write(old);
                TribeLibrary.UseForNow(TribeLibrary.StandIns());
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                Expect("an older tribe save still opens: it has its thinking stone, and strangers will come", game.home.stone.Built && game.strangers.tribes.Count == 4 && game.strangers.Newest == null && json.Contains("\"strangers\""));
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] strangers check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: on ten more islands all four tribes can land, settle and be reached.
        public static void CheckStrangersIslands()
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
                var all = game.strangers;
                var way = new List<Vector3>();
                int huts = 0, reached = 0;
                for (int i = 0; i < 4; i++)
                {
                    all.LevelUp();
                    for (float t = 0f; t < 52f; t += 0.1f) all.Step(0.1f);
                    var s = all.tribes[i];
                    if (!s.Here) continue;
                    huts += s.huts.Count;
                    if (game.finder.Snap(s.at, 4f, out var to) && game.finder.Find(game.home.Chief.Position, to, way) && s.huts.All(h => Island.Depth(h.x, h.z) < 0f)) reached++;
                    all.LevelUp();
                }
                float home = all.tribes.Min(t => FlatGap(t.at, game.home.at)), gap = all.tribes.Min(t => all.tribes.Min(o => o == t ? 999f : FlatGap(o.at, t.at)));
                Expect($"island {n * 7717}: {reached} tribes can be reached, with {huts} huts; {home:0} m or more from yours, {gap:0} m from each other", reached == 4 && huts == 10 && home > 60f && gap > 50f);
            }
            Island.Use(0);
            Debug.Log("[Spork] strangers on ten islands check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        static Color Tint(Transform root, string piece)
        {
            var block = new MaterialPropertyBlock();
            root.GetComponentsInChildren<MeshRenderer>().First(r => r.name == piece).GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }
        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f;

        /// Check: no two tribes ever share a colour, you included, whatever the creatures look like and also in older saves;
        /// houses, rafts and headdresses wear it; doors glow at night only; dangles blow about; your own raft is the strangers'
        /// in your colour.
        public static void CheckTribeColours()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            var made = TribeLibrary.All.ToList();
            string[] coloured = { "panels", "bands", "ridge", "trim" }, crowns = { "leaves", "painted horns", "painted band", "coral" };
            try
            {
                float least = 99f;
                foreach (var a in TribeColours.All) foreach (var b in TribeColours.All) if (a != b) least = Mathf.Min(least, Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b));
                Expect($"the {TribeColours.All.Length} colours are easy to tell apart (at least {least:0.00} between two)", least > 0.35f);
                TribeLibrary.UseForNow(TribeLibrary.StandIns());
                var game = OpenTribeStage();
                bool AllDiffer() => game.home.colour >= 0 && game.strangers.tribes.Count == 4 && game.strangers.tribes.Select(t => t.colour).Append(game.home.colour).Distinct().Count() == 5 && game.strangers.tribes.All(t => t.colour >= 0);
                bool good = true;
                for (int seed = 0; seed < 40; seed++) { game.strangers.Begin(seed); good &= AllDiffer(); }
                Expect("forty new games: never two tribes with one colour", good);
                var alike = TribeLibrary.StandIns();
                foreach (var t in alike) t.design.bodyColor = CreatureDesign.Starter().bodyColor;
                TribeLibrary.UseForNow(alike);
                game.strangers.Begin(3);
                Expect("not even when every creature looks like yours", AllDiffer());
                TribeLibrary.UseForNow(TribeLibrary.StandIns());
                game.strangers.Begin(5);

                // Everything they own wears it.
                var all = game.strangers;
                for (int i = 0; i < 4; i++)
                {
                    all.LevelUp();
                    for (float t = 0f; t < 52f; t += 0.1f) all.Step(0.1f);
                    all.LevelUp();
                }
                Expect("every house of the strangers wears its tribe's colour", all.tribes.All(t => t.Here && t.models.Count >= 2 && t.models.All(m => Same(Tint(m, coloured[t.entry.hut]), t.Colour))));
                Expect("so do the rafts and the chiefs", all.tribes.All(t => Same(Tint(t.raft, "sail"), t.Colour) && Same(Tint(t.village.Chief.headdress, crowns[t.entry.hut]), t.Colour)));
                var at = RoomFor(game, BuildingKind.Hut).Value;
                var hut = game.buildings.Put(BuildingKind.Hut, at, at, 1f);
                game.home.Finished(hut, false);
                Expect("yours too: the hut and the chief", Same(Tint(hut.model, "dyed"), game.home.Colour) && Same(Tint(game.home.Chief.headdress, "fronds"), game.home.Colour));

                // Night and wind.
                var stilts = all.tribes.Find(t => t.entry.hut == 3).models[0];
                var life = stilts.GetComponent<HutLife>();
                game.day.Noon();
                game.Step(0.02f);
                var doors = all.tribes.SelectMany(t => t.models).Append(hut.model).Select(m => m.GetComponent<HutLife>()).ToList();
                Expect("by day the doors are dark", doors.All(d => d.DoorNow.r < 0.1f));
                game.day.time = DayCycle.MidnightAt;
                game.Step(0.02f);
                Expect("at night every door glows orange", doors.All(d => d.DoorNow.r > 1.1f && d.DoorNow.r > d.DoorNow.g * 1.6f && Same(Tint(d.transform, "door"), d.DoorNow)));
                var was = life.dangles.Select(d => d.rotation).ToList();
                for (int i = 0; i < 20; i++) game.Step(0.03f);
                Expect("what hangs from the stilt house blows in the wind", life.dangles.Count == 10 && life.dangles.Where((d, i) => Quaternion.Angle(d.rotation, was[i]) > 1f).Count() >= 8);

                // Your raft.
                Expect("you have no raft before it is thought of", all.homeRaft == null);
                game.home.stone.found.Add(Idea.Rafts);
                game.Step(0.05f);
                Expect("then it lies at a beach of your own, made like theirs, with its whole sail in your colour and no dot", all.homeRaft != null && Same(Tint(all.homeRaft, "sail"), game.home.Colour)
                    && all.homeRaft.GetComponentsInChildren<MeshRenderer>().All(r => r.name != "dot") && all.tribes.Where(t => t.raft != null).All(t => Same(Tint(t.raft, "sail"), t.Colour))
                    && all.homeRaft.GetComponentsInChildren<MeshFilter>().Select(m => m.sharedMesh).SequenceEqual(all.tribes[0].raft.GetComponentsInChildren<MeshFilter>().Select(m => m.sharedMesh))
                    && Island.Depth(all.homeRaft.position.x, all.homeRaft.position.z) > 0.2f && all.tribes.All(t => FlatGap(t.raft.position, all.homeRaft.position) > 12f));

                // Saved, and from before there were colours.
                var had = all.tribes.Select(t => t.colour).ToList();
                AutoSave.On = false;
                Expect("saving works", game.Save());
                var saved = SaveGame.Read();
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                game.Step(0.05f);
                Expect("the colours and your raft come back", game.strangers.tribes.Select(t => t.colour).SequenceEqual(had) && AllDiffer() && game.strangers.homeRaft != null);
                foreach (var t in saved.tribe.strangers) t.colour = -1;
                SaveGame.Write(saved);
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                Expect("an older save gets different colours too", AllDiffer());
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                SaveGame.pathOverride = null;
                AutoSave.On = false;
                Island.Use(0);
            }
            Debug.Log("[Spork] tribe colours check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures: a chief close by, the thinking stone, a raft coming in, the four villages, and a tribe's card.
        public static void RenderStrangersPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var made = TribeLibrary.All.ToList();
            TribeLibrary.UseForNow(TribeLibrary.StandIns());
            var game = OpenTribeStage();
            var all = game.strangers;
            var cam = game.view.Cam;
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            void Run(float secs) { for (float t = 0f; t < secs; t += 1f / 30f) game.Step(1f / 30f); }
            void Shot(string file)
            {
                UI.UiKit.CaptureWith(game.hud.Canvas, cam);
                Render(cam, Path.Combine(outDir, file));
                Render(cam, Path.Combine(outDir, file));
                game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            void Look(Vector3 at, float from) { game.view.LookAt(at, from); game.view.Snap(); game.Step(0.02f); }
            void Close(Member m, string file)
            {
                var head = m.Position + Vector3.up * m.Height * 0.95f;
                cam.transform.position = head + (m.transform.forward + m.transform.right * 0.6f).normalized * (m.Height * 1.9f) + Vector3.up * m.Height * 0.35f;
                cam.transform.LookAt(head);
                Render(cam, Path.Combine(outDir, file));
                Render(cam, Path.Combine(outDir, file));
            }
            // Four of a village next to each other, in the sun.
            void Row(Village v, string file)
            {
                var sun = -Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l => l.type == LightType.Directional).transform.forward;
                sun.y = 0f;
                sun = Quaternion.Euler(0f, 35f, 0f) * sun.normalized;
                // (The strangers stand on the way up from the shore, where no huts are.)
                if (v.tribe != null) sun = Vector3.ProjectOnPlane(v.tribe.landing - v.at, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up, sun);
                float wide = v.members[1].Radius * 2.3f + 0.4f;
                for (int i = 0; i < 4; i++)
                {
                    var p = v.at + sun * 7f + side * (i - 1.5f) * wide;
                    v.members[i].transform.SetPositionAndRotation(OnGround(p), Quaternion.LookRotation(Quaternion.Euler(0f, 40f, 0f) * sun));
                    v.members[i].body.Animate(0.01f);
                }
                var mid = OnGround(v.at + sun * 7f) + Vector3.up * v.members[1].Height * 0.6f;
                cam.transform.position = mid + sun * wide * 2.9f + Vector3.up * wide * 1.3f;
                cam.transform.LookAt(mid);
                foreach (var m in v.members) m.far.Show(true);
                Render(cam, Path.Combine(outDir, file));
                Render(cam, Path.Combine(outDir, file));
            }
            void Low(Transform model, string file)
            {
                cam.transform.position = model.TransformPoint(new Vector3(4.2f, 4.2f, 10.5f));
                cam.transform.LookAt(model.TransformPoint(new Vector3(0f, 2f, 0f)));
                Render(cam, Path.Combine(outDir, file));
                Render(cam, Path.Combine(outDir, file));
            }
            try
            {
                Run(1f);
                Look(game.home.at, 12f);
                Close(game.home.Chief, "84-headdress.png");
                Row(game.home, "96a-members-yours.png");
                var stone = RaiseStone(game);
                Run(1f);
                Look(stone.at, 11f);
                Shot("84b-thinking-stone.png");
                for (int i = 0; i < 4; i++)
                {
                    game.day.time = 0.05f;
                    all.LevelUp();
                    var t = all.tribes[i];
                    if (i == 3)
                    {
                        Run(13f);
                        Look(t.raft.position, 24f);
                        Shot("85-raft.png");
                    }
                    while (!t.Here) game.Step(1f / 15f);
                    Run(4f);
                    if (i == 1) { all.AskFrom(t, Ask.Bring, Good.Stone); all.tribes[0].hearts = 2; game.hud.strangers.Show(t); }
                    Look(t.at, 34f);
                    Run(0.5f);
                    Shot($"85{(char)('b' + i)}-{t.Name.ToLowerInvariant()}.png");
                    game.hud.strangers.Close();
                    Look(t.at, 12f);
                    Close(t.village.Chief, $"86{(char)('a' + i)}-chief-{t.Name.ToLowerInvariant()}.png");
                    Row(t.village, $"96{(char)('b' + i)}-members-{t.Name.ToLowerInvariant()}.png");
                    Low(t.models[0], $"96{(char)('f' + i)}-hut-{t.Name.ToLowerInvariant()}.png");
                    all.LevelUp();
                }
                var at = RoomFor(game, BuildingKind.Hut).Value;
                game.home.Finished(game.buildings.Put(BuildingKind.Hut, at, at, 1f), false);
                game.home.stone.found.Add(Idea.Rafts);
                game.day.time = 0.05f;
                Run(0.5f);
                Look(at, 20f);
                Shot("87-your-hut.png");
                Low(game.home.buildings.Last().model, "96j-hut-yours.png");
                Look(all.homeRaft.position, 24f);
                Shot("87b-your-raft.png");
                game.day.time = DayCycle.MidnightAt;
                Run(30f);
                Look(all.tribes[2].at, 34f);
                Shot("85f-strangers-night.png");
                Look(at, 20f);
                Shot("87c-your-hut-night.png");
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                if (shadows > 0f) TribeStageGame.SetShadows(shadows);
            }
        }

        /// The huts and the raft as they are now, each alone on white, for the drawing page (to trace, or to do quite differently).
        public static void RenderDrawingGuides()
        {
            string outDir = Path.GetFullPath("Logs/previews/draw");
            Directory.CreateDirectory(outDir);
            var game = OpenTribeStage();
            var cam = game.view.Cam;
            var teal = new Color(0.3f, 0.62f, 0.66f);
            var things = new List<(string, System.Func<Transform>)> { ("yourhut", () => Buildings.Model(BuildingKind.Hut, null, teal)) };
            for (int i = 0; i < 4; i++) { int k = i; things.Add((new[] { "dome", "tent", "longhouse", "stilthouse" }[i], () => StrangerHuts.Hut(k, null, teal))); }
            things.Add(("raft", () => StrangerHuts.Raft(null, teal)));
            game.day.Noon();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.white;
            RenderSettings.fog = false;
            var rt = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32);
            foreach (var (name, make) in things)
            {
                var t = make();
                t.position = new Vector3(0f, 300f, 0f);
                var box = new Bounds(t.position + Vector3.up * 2f, Vector3.zero);
                foreach (var r in t.GetComponentsInChildren<Renderer>()) box.Encapsulate(r.bounds);
                box.min = new Vector3(box.min.x, Mathf.Max(box.min.y, 299.6f), box.min.z);
                // Something to stand on (or to float in).
                if (name != "raft") Village.Piece(t, "ground", MeshKit.Cached("guideGround", b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, -2.4f, 0f), new Vector3(-90f, 0f, 0f), Vector3.one), 40, 3.6f, 2.4f, 3.6f)), CellAssets.part, new Color(0.8f, 0.86f, 0.84f));
                cam.fieldOfView = 25f;
                cam.transform.position = box.center + new Vector3(0.55f, 0.22f, 1f).normalized * box.extents.magnitude * 4.9f;
                cam.transform.LookAt(box.center);
                for (int k = 0; k < 2; k++) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt });
                RenderTexture.active = rt;
                var tex = new Texture2D(640, 640, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 640, 640), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, name + ".jpg"), tex.EncodeToJPG(82));
                Object.DestroyImmediate(t.gameObject);
            }
            rt.Release();
        }
    }
}

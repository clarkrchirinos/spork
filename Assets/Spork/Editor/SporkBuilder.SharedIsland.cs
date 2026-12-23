using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The checks and pictures of friends whose villages grow together, and of the wild creatures, the pack and the giant.
    public static partial class SporkBuilder
    {
        /// The strangers' next tribe is here and settled, and a friend if asked for.
        static StrangerTribe Ashore(TribeStageGame game, bool friend)
        {
            game.strangers.LevelUp();
            for (float t = 0f; t < 52f; t += 0.1f) game.strangers.Step(0.1f);
            var tribe = game.strangers.Newest;
            if (friend) { tribe.standing = (int)Standing.Friend; tribe.hearts = Strangers.Hearts; tribe.payIn = 999f; }
            return tribe;
        }

        /// Check: a friend gets a path (grown in two minutes, from both ends), and so do two friends of yours; it is quicker to
        /// walk on; they visit each other; both villages show both colours; a tribe that only pays gets nothing; it is saved.
        [MenuItem("Spork/Check Shared Island")]
        public static void CheckSharedIsland()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 20f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                var game = OpenTribeStage();
                game.strangers.peaceful = true;
                game.wild.next = 1e6f;
                var v = game.home;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { game.day.time = 0.2f; game.Step(dt); } }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.day.time = 0.2f; game.Step(dt); t += dt; } return t; }
                var spot = RoomFor(game, BuildingKind.Hut).Value;
                v.Finished(game.buildings.Put(BuildingKind.Hut, spot, spot, 1f), false);
                var a = Ashore(game, false);
                Run(2f);
                Expect("no path to strangers", game.shared.roads.Count == 0 && game.shared.BannersIn(v) == 0);
                a.standing = (int)Standing.PaysYou;
                a.payIn = 999f;
                Run(2f);
                Expect("nor to a tribe that only pays", game.shared.roads.Count == 0 && a.village.members.All(m => !m.wear.Bonded));
                a.standing = (int)Standing.Friend;
                Run(1.5f);
                var road = game.shared.roads.FirstOrDefault();
                Expect($"a friend gets one ({road?.points.Count} m)", road != null && road.points.Count > 40 && FlatGap(road.points[0], v.at) < 2f && FlatGap(road.points.Last(), a.at) < 2f);
                Expect("it goes over ground one can walk on", road.points.Skip(8).Take(road.points.Count - 16).Count(p => !game.finder.Snap(p, 2.5f, out _)) <= road.points.Count / 50);
                Run(SharedIsland.GrowTime * 0.5f);
                Vector3 Along(float k) => road.points[(int)(k * (road.points.Count - 1))];
                Expect($"after a minute it lies there from both ends ({road.grown:0.00}), but not in the middle", road.grown > 0.4f && road.grown < 0.6f && game.shared.On(Along(0.12f)) && game.shared.On(Along(0.88f)) && !game.shared.On(Along(0.5f)));
                Until(80f, () => road.grown >= 1f);
                Run(0.2f);
                Expect("after two all of it, and the grass is worn away", road.points.All(p => game.shared.On(p)) && Enumerable.Range(1, 19).All(i => game.look.WornAt(Along(i / 20f)) > 0.4f));
                Expect("and the news on the left says so", game.hud.events.Last.Contains("path to the " + a.Name));
                Expect("everybody walks a third faster on it", v.PathPace(Along(0.5f)) == Village.PathSpeed && a.village.PathPace(Along(0.5f)) == Village.PathSpeed && v.PathPace(Along(0.5f) + new Vector3(12f, 0f, 12f)) == 1f);

                // Both colours.
                Expect("a banner stands at every hut of both", game.shared.BannersIn(v) == 1 && game.shared.BannersIn(a.village) == a.huts.Count);
                Expect("and everybody wears both colours", v.members.Concat(a.village.members).All(m => m.wear.Bonded));

                // Visits.
                foreach (var m in v.members) v.GiveJob(m, Job.None);
                Member Guest(Village of) => of.members.Find(m => m.trip == Member.Trip.Visit);
                float took = Until(120f, () => Guest(a.village) != null);
                var guest = Guest(a.village);
                Expect($"one of them sets off for a visit ({took:0} s)", guest != null && !guest.chief);
                took = Until(200f, () => FlatGap(guest.Position, v.at) < 11f && !guest.Walking);
                Expect($"and gets to your fire ({took:0} s)", took < 200f);
                took = Until(200f, () => guest.trip == Member.Trip.None);
                Expect($"and home again ({took:0} s)", took < 200f && FlatGap(guest.Position, a.at) < 18f && guest.state == Member.State.Working);
                took = Until(150f, () => Guest(v) != null);
                var mine = Guest(v);
                Expect("one of yours goes to see them too", mine != null);
                mine.Order(v.at + Vector3.right * 4f);
                Run(0.5f);
                Expect("but your word goes first", mine.trip == Member.Trip.None && mine.state == Member.State.Ordered);
                mine.Found();
                mine.Visit(a.village);
                Run(1f);
                mine.Leave();
                Run(1f);
                Expect("nobody gets stuck in between", mine.state == Member.State.Working);

                // Another friend: a web.
                var b = Ashore(game, true);
                b.friends = SharedIsland.GrowTime;
                Run(3f);
                Expect("a second friend gets a path to you and one to the first", game.shared.roads.Count == 3 && game.shared.roads.Count(r => r.a == a.village && r.b == b.village) == 1);

                // Saved.
                float since = a.friends;
                a.friends = since = 60f;
                AutoSave.On = false;
                Expect("saved", game.Save());
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                v = game.home;
                Run(3f);
                var one = game.strangers.tribes.Find(t => t.Name == a.Name);
                var again = game.shared.roads.Find(r => r.b == one.village && r.a == v);
                Expect("after loading the path is as far grown as it was", again != null && Mathf.Abs(one.friends - since - 3f) < 0.3f && Mathf.Abs(again.grown - 63f / SharedIsland.GrowTime) < 0.02f && game.shared.roads.Count == 3);
                Expect("and both colours are there", game.shared.BannersIn(v) == 1 && one.village.members.All(m => m.wear.Bonded));
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = true; }
            Debug.Log("[Spork] shared island check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the nests are where the creature stage has them; shy ones run, calm ones hit back, fierce ones guard their
        /// nest and leave meat; the pack fights and never dies; the giant comes, breaks a hut that can be mended, and can be
        /// driven off, for a heart if it was at a tribe's.
        [MenuItem("Spork/Check Tribe Wild")]
        public static void CheckTribeWild()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                // The same places in both stages.
                var before = OpenCreatureStage();
                var nests = before.wild.nests.Select(n => (n.entry.design.name, n.at)).ToList();
                var grounds = before.wild.giants.Select(g => g.home).ToList();
                int map = Island.Map;
                var game = OpenTribeStage(map);
                bool Same(TribeWild.Nest n) => nests.Any(o => o.name == n.entry.design.name && FlatGap(o.at, n.village.at) < 0.1f);
                Expect($"{game.wild.nests.Count} nests, each where the creature stage has it", game.wild.nests.Count >= 8 && game.wild.nests.Count <= TribeWild.MostNests && game.wild.nests.All(Same));
                Expect($"and {game.wild.giants.Count} giants on their grounds", game.wild.giants.Count == grounds.Count && game.wild.giants.All(g => grounds.Any(o => FlatGap(o, g.village.at) < 16f)));
                Expect("shy and calm ones can be hunted, fierce ones and giants can't", game.prey.Count > 0 && game.prey.All(p => p.village.wild.kind == CreatureKind.Shy || p.village.wild.kind == CreatureKind.Calm) && game.sites.all.Where(s => s.work == Work.Hunt).All(s => game.prey.Contains(s.prey)));
                int far = 0;
                for (int i = 1; i <= 6; i++)
                {
                    var g = OpenTribeStage(i * 7717);
                    if (!g.prey.Any(p => FlatGap(p.village.at, g.home.at) < Worksites.Reach - 15f)) far++;
                    if (g.wild.nests.Exists(n => g.strangers.tribes.Exists(t => FlatGap(t.at, n.village.at) < TribeWild.FromStrangers))) far++;
                }
                Expect("on six other islands there is something to hunt near enough, and no nest where strangers land", far == 0);

                game = OpenTribeStage(map);
                var v = game.home;
                game.strangers.peaceful = true;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { game.day.time = 0.2f; game.Step(dt); } }
                float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.day.time = 0.2f; game.Step(dt); t += dt; } return t; }
                foreach (var m in v.members) v.GiveJob(m, Job.None);
                Village NestOf(CreatureKind k) => game.wild.nests.Find(n => n.entry.kind == k)?.village;
                void Put(Member m, Vector3 at) { game.finder.Snap(at, 9f, out var p); m.transform.position = m.goal = p; }

                // Hunting.
                var hunter = v.members[1];
                (float took, float ran, float hurt) Hunt(CreatureKind kind, float health = 1f, int which = 0)
                {
                    var prey = NestOf(kind).members[which];
                    hunter.health = health;
                    hunter.Leave(); hunter.load = hunter.hides = 0;
                    Put(hunter, prey.Position + Vector3.right * 11f);
                    game.sites.Spot(game.sites.all.First(s => s.prey == prey), hunter, out var spot);
                    hunter.OrderWork(game.sites.all.First(s => s.prey == prey), spot);
                    var from = prey.Position;
                    float ran = 0f, hurt = 0f;
                    float took = Until(60f, () => { if (!prey.Gone) ran = Mathf.Max(ran, FlatGap(prey.Position, from)); hurt = Mathf.Max(hurt, 1f - hunter.health); return prey.Gone; });
                    return (took, ran, hurt);
                }
                var shy = Hunt(CreatureKind.Shy);
                Expect($"a shy one runs from a hunter ({shy.ran:0.0} m), and is caught all the same ({shy.took:0} s)", shy.ran > 4f && shy.took < 45f && shy.hurt == 0f);
                var calm = Hunt(CreatureKind.Calm);
                Expect($"a calm one hits back ({calm.hurt * 100f:0}% of its health)", calm.took < 45f && calm.hurt > 0.02f && calm.hurt < 0.6f);
                var weak = Hunt(CreatureKind.Calm, 0.26f, 1);
                Expect($"but never kills a hunter ({hunter.health * 100f:0}% left)", weak.took < 45f && hunter.Fit && hunter.health >= 0.24f);
                hunter.Leave(); hunter.load = hunter.hides = 0; hunter.health = 1f;

                // Fierce ones.
                var lair = NestOf(CreatureKind.Fierce);
                Run(1f);
                Expect("fierce ones mind their own business", lair != null && lair.members.All(m => m.state != Member.State.Fighting));
                Put(hunter, lair.at + Vector3.right * 9f);
                hunter.Order(hunter.Position);
                float quick = Until(5f, () => lair.members.Any(m => m.foe == hunter));
                Expect($"but go for whoever comes near ({quick:0.0} s), two at most", quick < 5f && lair.members.Count(m => m.foe == hunter) <= TribeWild.Guards);
                Until(6f, () => hunter.health < 1f);
                Expect("it gets hurt, and fights back", hunter.health < 1f && hunter.state == Member.State.Fighting && hunter.foe.village == lair);
                hunter.health = 1f;
                hunter.Order(v.at);
                float free = Until(40f, () => { hunter.health = 1f; return lair.members.All(m => m.state != Member.State.Fighting); });
                Expect($"they let go when it is far enough away ({free:0} s)", free < 40f);
                Run(20f);
                var beast = lair.members[0];
                foreach (var m in v.members) Put(m, beast.Position + Vector3.right * 7f);
                game.orders.picked.Clear();
                game.orders.picked.AddRange(v.members);
                game.view.LookAt(beast.Position, 22f); game.view.Snap();
                Expect("a click on one is an attack", game.fights.Under(game.view.Cam.ScreenPointToRay(game.view.Cam.WorldToScreenPoint(beast.Middle))) is Member under && under.village == lair && game.fights.Attack(beast) == v.members.Count);
                int heaps = game.sites.all.Count(s => s.work == Work.Dropped), were = game.fights.graves.Count;
                Until(40f, () => { foreach (var m in v.members) m.health = 1f; return beast.Gone; });
                Expect("a beaten one is gone for a while and leaves its meat, and no grave", beast.Gone && game.sites.all.Any(s => s.work == Work.Dropped && s.good == Good.Meat) && game.fights.graves.Count == were && lair.members.Count == TribeWild.PerNest);
                foreach (var m in v.members) { m.EndFight(); m.health = 1f; Put(m, v.at + Vector3.right * (3f + v.members.IndexOf(m))); m.Found(); }
                game.orders.picked.Clear();
                Run(Worksites.PreyBack + 2f);
                Expect("another one comes in its place", !beast.Gone && beast.health == 1f);

                // The giant breaks a hut.
                var room = RoomFor(game, BuildingKind.Hut).Value;
                v.Finished(game.buildings.Put(BuildingKind.Hut, room, room, 1f), false);
                var hut = v.buildings.Last();
                int beds = v.Beds;
                v.Pay((Good.Wood, v.Count(Good.Wood)));
                foreach (char c in TribeStageGame.GiantCode) game.TypeForCheck(c);
                var giant = game.wild.giant;
                Expect("typing " + TribeStageGame.GiantCode + " sends a giant, and both sides of the screen say so", game.wild.GiantAtYou && game.Goal().Contains("giant") && game.hud.events.Last.Contains("giant"));
                game.hud.Step(0.02f, game.orders, game.view.Cam);
                float came = Until(TribeWild.WalkAtMost + 5f, () => game.wild.doing != TribeWild.Doing.Coming);
                Expect($"it gets to your hut ({came:0} s)", game.wild.doing == TribeWild.Doing.Stamping && FlatGap(giant.Position, hut.at) < 9f + giant.Radius);
                Expect("nobody raids you meanwhile, and it leaves alone whoever leaves it alone", v.members.All(m => m.health == 1f));
                float broke = Until(40f, () => !hut.Done);
                Expect($"left alone it breaks the hut ({broke:0} s)", !hut.Done && v.Beds == beds - Village.HutBeds && hut.owed == 6 && game.hud.events.Last.Contains("broke"));
                Expect("and goes home", game.wild.doing == TribeWild.Doing.Leaving && !game.wild.GiantHere);
                v.GiveJob(v.members[2], Job.Builder);
                Run(3f);
                Expect("without wood nobody can mend it", hut.owed == 6 && v.members[2].site?.building != hut);
                AutoSave.On = false;
                Expect("saved", game.Save());
                Expect("it leans over", Vector3.Angle(hut.model.up, Vector3.up) > 10f);
                v.Put(Good.Wood, 8);
                Run(0.2f);
                Expect("with 6 wood they start", hut.owed == 0 && v.Count(Good.Wood) == 2);
                float mended = Until(90f, () => hut.Done);
                Expect($"and mend it ({mended:0} s): it stands straight", hut.Done && v.Beds == beds && Vector3.Angle(hut.model.up, Vector3.up) < 0.1f);
                PressContinue();
                AutoSave.On = false;
                game = StartStage<TribeStageGame>(TribeScenePath);
                v = game.home;
                game.strangers.peaceful = true;
                hut = v.buildings.Find(b => b.kind == BuildingKind.Hut);
                Expect("a broken hut is still broken after loading, and the nests are the same", !hut.Done && hut.owed == 6 && game.wild.nests.All(Same) && game.wild.next > 1f);

                // Driven off, with the pack along.
                AutoSave.On = true;
                var kinds = SpeciesLibrary.All.FindAll(e => e.kind == CreatureKind.Calm).Take(2).ToList();
                game = OpenTribeStage(map);
                typeof(TribeStageGame).GetMethod("BringPack", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(game, new object[] { kinds });
                v = game.home;
                game.strangers.peaceful = true;
                foreach (var m in v.members) v.GiveJob(m, Job.Guard);
                Expect("the pack can't be hunted", game.pack.members.All(m => !game.prey.Contains(m) && m.Ally && !m.Wild));
                // One guard alone.
                foreach (var m in v.members.Skip(2)) v.GiveJob(m, Job.None);
                foreach (var m in game.pack.members) m.Rest(30f);
                Expect("a giant can come", game.wild.SendGiant());
                Put(game.wild.giant, v.at + (game.wild.giant.Position - v.at).normalized * 30f);
                var lone = v.members[1];
                Until(60f, () => lone.health < Member.BackOff);
                Run(2f);
                Expect($"a guard alone backs off before it dies ({lone.health * 100f:0}% left)", v.members.Contains(lone) && lone.Fit && lone.state != Member.State.Fighting && lone.health > 0.05f);
                Run(5f);
                Expect("and stays away while it is hurt", lone.Fit && lone.state != Member.State.Fighting);
                foreach (var m in v.members) { m.health = 1f; v.GiveJob(m, Job.Guard); }
                foreach (var m in game.pack.members) m.Well();
                game.wild.giant.health = 1f;
                game.wild.doing = TribeWild.Doing.Coming;
                giant = game.wild.giant;
                Put(giant, v.at + (giant.Position - v.at).normalized * 40f);
                float fight = Until(60f, () => giant.state == Member.State.Fighting);
                Expect("guards and pack go for it by themselves", fight < 60f && v.members.Any(m => m.foe == giant) && game.pack.members.Any(m => m.foe == giant));
                game.orders.picked.AddRange(v.members);
                Expect("everybody picked can help", game.fights.Attack(giant) == v.members.Count);
                game.orders.picked.Clear();
                float off = Until(90f, () => !game.wild.GiantHere);
                Expect($"together they drive it off ({off:0} s; {5 - v.members.Count} fell)", off < 90f && giant.Fit && game.wild.doing == TribeWild.Doing.Leaving && v.members.Count >= 3);
                Run(1f);
                Expect("then the fight is over", v.members.Concat(game.pack.members).All(m => m.state != Member.State.Fighting) && giant.state != Member.State.Fighting);
                Until(TribeWild.WalkAtMost + 5f, () => game.wild.doing == TribeWild.Doing.None);
                Expect("it is home again, well, and may come back", giant.health == 1f && FlatGap(giant.Position, v.at) > 40f && game.wild.giant == null);
                var pal = game.pack.members[0];
                pal.TakeHit(999f, null, Vector3.zero);
                Run(1f);
                Expect("a beaten pack friend doesn't die: it goes to rest by the fire", game.pack.members.Contains(pal) && pal.Beaten);
                pal.resting = 0.1f; pal.Rest(0.1f);
                Run(0.5f);
                Expect("and is well again", pal.Fit && pal.health == 1f);

                // At a tribe's.
                var tribe = Ashore(game, false);
                tribe.hearts = 1;
                Expect("one goes to a tribe", game.wild.SendGiant(tribe) && !game.wild.GiantAtYou);
                Expect("driving it off there wins a heart", Hearts(tribe) == 2);
                int Hearts(StrangerTribe t) { game.wild.giant.TakeHit(9999f, v.members[0], Vector3.zero); return t.hearts; }
                Until(TribeWild.WalkAtMost + 5f, () => game.wild.doing == TribeWild.Doing.None);
                game.wild.next = 0.5f;
                Run(1f);
                Expect("one comes by itself when it is time, and the next one about ten minutes later", game.wild.GiantHere && game.wild.next > 480f && game.wild.next < 720f);
            }
            finally { SaveGame.pathOverride = null; AutoSave.On = true; }
            Debug.Log("[Spork] tribe wild check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: everybody of a tribe wears its colour in its tribe's own way, the pack and the wild ones nothing; each kind of
        /// chief has another crown; clothes are changed when somebody joins another tribe; each village has a landmark, and flags
        /// that never hang across the fire; the lanterns glow at night only; a village that goes takes it all along.
        [MenuItem("Spork/Check Tribe Dress")]
        public static void CheckTribeDress()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var made = TribeLibrary.All.ToList();
            var block = new MaterialPropertyBlock();
            Color ColourOf(Renderer r) { r.GetPropertyBlock(block); return block.GetColor("_BaseColor"); }
            bool Wears(Transform on, Color c) => on != null && on.GetComponentsInChildren<MeshRenderer>(true).Any(r => ColourOf(r) is var k && Mathf.Abs(k.r - c.r) + Mathf.Abs(k.g - c.g) + Mathf.Abs(k.b - c.b) < 0.01f);
            string Kind(Transform t) => string.Join(",", t.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.name).Distinct().OrderBy(n => n));
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                TribeLibrary.UseForNow(TribeLibrary.StandIns());
                var game = OpenTribeStage();
                game.strangers.peaceful = true;
                game.wild.next = 1e6f;
                var v = game.home;
                void Run(float secs) { for (float t = 0f; t < secs; t += 0.05f) game.Step(0.05f); }
                var kinds = SpeciesLibrary.All.FindAll(e => e.kind == CreatureKind.Calm).Take(1).ToList();
                typeof(TribeStageGame).GetMethod("BringPack", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(game, new object[] { kinds });
                Expect("your tribe wears your colour", v.members.All(m => Wears(m.dress, v.Colour)));
                Expect("the pack and the wild ones wear nothing", game.pack.members.All(m => m.dress == null) && game.wild.nests.All(n => n.village.members.All(m => m.dress == null)) && game.wild.giants.All(m => m.dress == null));
                // (The next tribe comes once the one before it has all its hearts.)
                var tribes = Enumerable.Range(0, 4).Select(i => { var t = Ashore(game, false); game.strangers.LevelUp(); return t; }).ToList();
                Run(1.5f);
                Expect("every stranger wears its tribe's colour", tribes.Distinct().Count() == 4 && tribes.All(t => t.village.members.All(m => Wears(m.dress, t.Colour))));
                Expect("each of the five tribes has clothes of its own", tribes.Select(t => Kind(t.village.Chief.dress)).Append(Kind(v.Chief.dress)).Distinct().Count() == 5);
                Expect("and a crown of its own", tribes.Select(t => Kind(t.village.Chief.headdress)).Append(Kind(v.Chief.headdress)).Distinct().Count() == 5);
                Expect("those who look the same share the same shapes", tribes.All(t => t.village.members[1].dress.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).SequenceEqual(t.village.members[2].dress.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh))));

                // The clothes lie on the body, for any body.
                bool fits = true;
                foreach (var m in tribes.Select(t => t.village.members[1]).Append(v.members[1]))
                    foreach (var f in m.dress.GetComponentsInChildren<MeshFilter>())
                    {
                        var skin = m.body.Skin;
                        fits &= f.sharedMesh.vertexCount > 0 && f.sharedMesh.vertices.All(p => !float.IsNaN(p.x + p.y + p.z) && p.magnitude < skin.Length * 1.2f);
                    }
                Expect("they fit every body", fits);
                Expect("and no crown has a broken shape", tribes.Select(t => t.village.Chief).Append(v.Chief).All(m => m.headdress.GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh.vertices.All(p => !float.IsNaN(p.x + p.y + p.z)))));

                // Villages.
                Expect("no landmark of yours without a hut", game.trim.MarksOf(v) == 0 && game.trim.LinesOf(v) == 0);
                for (int i = 0; i < 3; i++) { var at = RoomFor(game, BuildingKind.Hut).Value; v.Finished(game.buildings.Put(BuildingKind.Hut, at, at, 1f), false); }
                Run(1.5f);
                Expect("every village has one landmark", tribes.All(t => game.trim.MarksOf(t.village) == 1) && game.trim.MarksOf(v) == 1);
                Expect($"and flags between its huts ({string.Join(", ", tribes.Select(t => game.trim.LinesOf(t.village)))}; yours {game.trim.LinesOf(v)})", tribes.Count(t => game.trim.LinesOf(t.village) > 0) >= 2 && game.trim.LinesOf(v) > 0);
                Expect("no string hangs over a fire", game.trim.transform.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "cord").All(r =>
                {
                    var ends = r.GetComponent<MeshFilter>().sharedMesh.vertices.Select(p => r.transform.TransformPoint(p)).ToList();
                    return ends.All(p => tribes.Select(t => t.at).Append(v.at).All(fire => FlatGap(p, fire) > 2.5f));
                }));
                Expect("nothing in the villages has a broken shape", game.trim.GetComponentsInChildren<MeshFilter>(true).Concat(tribes.SelectMany(t => t.models).SelectMany(m => m.GetComponentsInChildren<MeshFilter>(true))).Select(f => f.sharedMesh).Where(m => m != null && m.isReadable).Distinct().All(m => m.vertices.All(p => !float.IsNaN(p.x + p.y + p.z))));
                var lamp = game.trim.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "lanterns");
                game.day.time = 0.1f; game.Step(0.05f);
                float day = ColourOf(lamp).r;
                game.day.time = DayCycle.MidnightAt; game.Step(0.05f);
                Expect($"the lanterns glow at night ({day:0.0}, {ColourOf(lamp).r:0.0})", day < 1.01f && ColourOf(lamp).r > 1.7f);

                // A broken hut has no strings; and a chief that joins you puts on your clothes.
                int strings = game.trim.LinesOf(v);
                game.buildings.Break(v.buildings.Last(b => b.kind == BuildingKind.Hut));
                Run(1.5f);
                Expect("strings come down when a hut breaks", game.trim.LinesOf(v) < strings);
                var gone = tribes[1].village;
                var joins = gone.Chief;
                joins.MoveTo(v);
                Expect("whoever joins you wears your clothes", Wears(joins.dress, v.Colour) && Kind(joins.dress) == Kind(v.members[1].dress) && joins.headdress == null);
                int left = game.trim.transform.childCount, had = game.trim.LinesOf(gone);
                game.RemoveVillage(gone);
                tribes[1].village = null;
                Run(1.5f);
                Expect("a village that goes takes its flags along", game.trim.transform.childCount == left - had);
            }
            finally { SaveGame.pathOverride = null; TribeLibrary.UseForNow(made); }
            Debug.Log("[Spork] tribe dress check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures: a path between friends, banners and collars, a fierce nest, and the giant.
        [MenuItem("Spork/Render Shared Island Previews")]
        public static void RenderSharedPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            const float dt = 1f / 20f;
            var game = OpenTribeStage();
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            try
            {
                var v = game.home;
                game.strangers.peaceful = true;
                game.wild.next = 1e6f;
                var cam = game.view.Cam;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { game.day.time = 0.12f; game.Step(dt); } }
                void Shot(string file, Vector3 at, float far)
                {
                    game.view.LookAt(at, far);
                    game.view.Snap();
                    game.Step(0.02f);
                    Canvas.ForceUpdateCanvases();
                    UiKit_Capture(game.hud.Canvas, cam);
                    Render(cam, Path.Combine(outDir, file));
                    game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                for (int i = 0; i < 2; i++)
                {
                    var spot = RoomFor(game, BuildingKind.Hut).Value;
                    v.Finished(game.buildings.Put(BuildingKind.Hut, spot, spot, 1f), false);
                }
                var a = Ashore(game, true);
                var b = Ashore(game, true);
                a.friends = b.friends = SharedIsland.GrowTime;
                Run(5f);
                Shot("89-home-friends.png", v.at, 40f);
                Shot("89-home-friends.png", v.at, 40f);
                Shot("89b-friend-village.png", a.at, 32f);
                var road = game.shared.roads[0];
                Shot("89c-path.png", road.points[road.points.Count / 2], 60f);
                Shot("89d-from-high.png", Vector3.Lerp(v.at, a.at, 0.5f), TribeCamera.MaxDistance);
                Shot("89e-collar.png", v.members[1].Position, 12f);
                var lair = game.wild.nests.Find(n => n.entry.kind == CreatureKind.Fierce).village;
                Shot("89f-fierce-nest.png", lair.at, 22f);
                game.wild.SendGiant();
                for (float t = 0f; t < 170f && game.wild.doing != TribeWild.Doing.Stamping; t += dt) { game.day.time = 0.12f; game.Step(dt); }
                Run(2f);
                Shot("89g-giant.png", game.wild.giant.Position, 30f);
                foreach (var m in v.members) { game.finder.Snap(game.wild.giant.Position + Quaternion.Euler(0f, 60f * v.members.IndexOf(m), 0f) * Vector3.right * 5f, 5f, out var p); m.transform.position = p; m.Fight(game.wild.giant); }
                Run(2f);
                Shot("89h-giant-fight.png", game.wild.giant.Position, 26f);
                foreach (var m in v.members) m.EndFight();
                var hut = v.buildings.Find(o => o.kind == BuildingKind.Hut);
                game.buildings.Break(hut);
                v.Pay((Good.Wood, v.Count(Good.Wood)));
                Shot("89i-broken-hut.png", hut.at, 24f);
            }
            finally { if (shadows > 0f) TribeStageGame.SetShadows(shadows); }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The check and pictures of the thinking stone and the ideas.
    public static partial class SporkBuilder
    {
        /// Check: all 21 pairs give what the spec's table says, either way round; they cost what they should; the nearest free
        /// member tinkers for 20 seconds and somebody else goes on if it is sent away; a silly pair is crossed off; the page's
        /// real buttons do all this; each idea that has a use by now really does its thing; and the lake of every island can
        /// have a bridge.
        [MenuItem("Spork/Check Ideas")]
        public static void CheckIdeas()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenTribeStage();
            var v = game.home;
            var hud = game.hud;
            var stone = v.stone;
            var page = game.ideas;
            const float dt = 1f / 30f;
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.Step(dt); t += dt; } return t; }
            void Set(Good g, int n) { v.Pay((g, v.Count(g))); v.Put(g, n); }
            void Fill() { foreach (Good g in System.Enum.GetValues(typeof(Good))) if (g != Good.Food) Set(g, 50); }
            void Noon() => game.day.time = 0.05f;
            float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
            void AllGet(Job job) { foreach (var m in v.members) { m.Leave(); m.load = 0; m.wear.Carry(null); v.GiveJob(m, job); } }
            void Learn(Idea idea) { stone.found.Add(idea); v.Learned(idea); }

            // The table, written out again from the spec.
            var table = new Dictionary<(Thing, Thing), Idea>
            {
                [(Thing.Meat, Thing.Fire)] = Idea.Cooking, [(Thing.Fruit, Thing.Wood)] = Idea.Baskets, [(Thing.Wood, Thing.Shell)] = Idea.Fishing, [(Thing.Fruit, Thing.Fruit)] = Idea.Garden,
                [(Thing.Wood, Thing.Stone)] = Idea.Spears, [(Thing.Hide, Thing.Stone)] = Idea.Slings, [(Thing.Hide, Thing.Hide)] = Idea.Shields, [(Thing.Stone, Thing.Stone)] = Idea.Wall,
                [(Thing.Hide, Thing.Shell)] = Idea.Drums, [(Thing.Fruit, Thing.Shell)] = Idea.FacePaint, [(Thing.Wood, Thing.Fire)] = Idea.FireDance, [(Thing.Shell, Thing.Shell)] = Idea.Gifts,
                [(Thing.Stone, Thing.Shell)] = Idea.Paths, [(Thing.Wood, Thing.Wood)] = Idea.Bridge, [(Thing.Wood, Thing.Hide)] = Idea.Rafts,
            };
            int good = 0, silly = 0;
            bool right = true, told = true;
            foreach (Thing a in System.Enum.GetValues(typeof(Thing)))
                foreach (Thing b in System.Enum.GetValues(typeof(Thing)))
                {
                    var want = table.TryGetValue((a, b), out var i) || table.TryGetValue((b, a), out i) ? i : Idea.None;
                    right &= Ideas.From(a, b) == want;
                    if (a > b) continue;
                    if (want != Idea.None) { good++; told &= Ideas.Of(want).how.Length > 5 && Ideas.Of(want).does.Length > 5 && Ideas.Of(want).hint.Length > 5; }
                    else { silly++; told &= Ideas.Joke(a, b).Length > 5 && Ideas.Joke(b, a) == Ideas.Joke(a, b); }
                }
            Expect($"all pairs give what the table says, either way round ({good} ideas, {silly} silly)", right && good == 15 && silly == 13 && Ideas.All.Length == 15);
            Expect("each idea has a hint and says how it is made and what it does, and each silly pair has its joke", told);
            string Cost(Thing a, Thing b) => Ideas.Words(Ideas.Price(a, b));
            Expect("each thing costs 2, and fire is free", Cost(Thing.Wood, Thing.Stone) == "2 wood, 2 stone" && Cost(Thing.Fruit, Thing.Meat) == "2 fruit, 2 meat" && Cost(Thing.Hide, Thing.Hide) == "4 hide" && Cost(Thing.Shell, Thing.Shell) == "4 shells" && Cost(Thing.Wood, Thing.Fire) == "2 wood" && Cost(Thing.Fire, Thing.Fire) == "Free");
            var pictures = Ideas.All.Select(x => Pictures.Of(x.idea)).Concat(System.Enum.GetValues(typeof(Thing)).Cast<Thing>().Select(Pictures.Of)).ToList();
            Expect("every thing and idea has its own picture", pictures.Distinct().Count() == 22 && pictures.All(s => s.texture.GetPixels32().Count(c => c.a > 200) > 1200));

            // The stone is a building.
            Expect("there is no thinking stone at first, and nothing can be tried", !stone.Built && !stone.Begin(Thing.Wood, Thing.Fruit) && v.GetComponentsInChildren<MeshRenderer>().All(r => r.name != "hollows"));
            game.OpenIdeas();
            Expect("the page doesn't open, and the screen says what to build", !page.IsOpen && hud.toastText.text.Contains("Build a thinking stone first"));
            game.Step(dt);
            var press = hud.menu.Of(BuildingKind.Thinking);
            hud.menu.Refresh();
            Expect("there is a card for it, which costs 5 stone", !hud.menu.ShowsLock(BuildingKind.Thinking) && hud.menu.ShowsPrice(BuildingKind.Thinking) && Buildings.Of(BuildingKind.Thinking).Costs == "5 stone" && game.Goal().Contains("thinking stone"));
            press.onClick.Invoke();
            var stoneAt = game.buildings.Room(BuildingKind.Thinking).Value;
            game.view.LookAt(stoneAt, 25f);
            game.view.Snap();
            game.buildings.Point(game.view.Cam.WorldToScreenPoint(stoneAt));
            Expect("a click puts it down and it is paid for", game.buildings.fits && game.buildings.Drop() && v.Count(Good.Stone) == 0);
            game.OpenIdeas();
            Expect("half built it can't be used", !page.IsOpen && hud.toastText.text.Contains("isn't finished"));
            v.GiveJob(v.members[1], Job.Builder);
            Until(90f, () => stone.Built);
            Expect("the builders finish it", stone.Built && game.home.buildings.Count == 1);
            hud.menu.Refresh();
            Expect("one is enough", hud.menu.Words(BuildingKind.Thinking).EndsWith("Built") && !hud.menu.ShowsPrice(BuildingKind.Thinking) && !game.buildings.Fits(BuildingKind.Thinking, RoomFor(game, BuildingKind.Hut).Value, out string enough) && enough == "One thinking stone is enough.");
            Set(Good.Stone, 5);

            // Opening the page.
            Expect("it stands near the fire, and nobody can walk through it", Flat(stone.at, v.at) >= Buildings.Nearest && Flat(stone.at, v.at) < 20f && !game.finder.Stands(stone.at));
            game.view.LookAt(v.at, 25f);
            game.view.Snap();
            foreach (var m in v.members) { m.Leave(); m.state = Member.State.Working; m.transform.position = OnGround(v.at + new Vector3(-6f - m.seed % 3, 0f, 4f)); }
            game.orders.picked.Add(v.members[1]);
            game.orders.Click(game.view.Cam.WorldToScreenPoint(stone.site.middle));
            Expect("a click on it opens the ideas page, and whoever was picked stays picked", page.IsOpen && game.orders.picked.Count == 1);
            game.orders.Drop();
            var frozen = v.members[1].Position;
            game.Step(0.5f);
            Expect("the game stands still meanwhile", game.Paused && v.members[1].Position == frozen);
            game.Escape();
            Expect("Esc closes it, without the pause panel", !page.IsOpen && !game.Paused);
            hud.ideasButton.onClick.Invoke();
            Expect("the Ideas button opens it too", page.IsOpen && page.countText.text == "Ideas: 0 of 15");
            page.Show(Idea.Baskets);
            Expect("an idea that isn't found shows only its hint", page.about.text.Contains(Ideas.Of(Idea.Baskets).hint) && !page.about.text.Contains("Baskets") && page.ideaPicture[Idea.Baskets].color != Color.white);

            // Baskets, with the real buttons.
            Set(Good.Food, 20); Set(Good.Wood, 1); Set(Good.Shell, 5); Set(Good.Stone, 5);
            Expect("nothing can be tried with an empty stone", !page.tryButton.interactable);
            page.thingButton[Thing.Fruit].onClick.Invoke();
            Expect("nor with one thing", !page.tryButton.interactable);
            page.thingButton[Thing.Wood].onClick.Invoke();
            Expect("nor without enough of it, and the page says why", !page.tryButton.interactable && page.words.text.Contains("enough"));
            page.slot[1].onClick.Invoke();
            Expect("a click on the stone takes a thing off again", page.first == Thing.Fruit && page.second == null);
            Set(Good.Wood, 10);
            page.thingButton[Thing.Wood].onClick.Invoke();
            Expect("with enough it can be tried", page.tryButton.interactable);
            AllGet(Job.Builder);
            v.GiveJob(v.members[3], Job.None);
            v.Chief.Order(OnGround(v.at + Vector3.forward * 25f));
            page.tryButton.onClick.Invoke();
            Expect("it costs 2 fruit and 2 wood, and the page closes", !page.IsOpen && v.Count(Good.Fruit) == 18 && v.Count(Good.Wood) == 8 && stone.lying.HasValue);
            game.Step(dt);
            Expect("the one without a job goes to tinker (the chief is on its way somewhere)", stone.site.taken == v.members[3]);
            Expect("nothing else can be tried meanwhile", !stone.Begin(Thing.Stone, Thing.Stone) && v.Count(Good.Stone) == 5);
            float there = Until(30f, () => stone.progress > 0f);
            Run(8f);
            float far = stone.progress;
            Expect($"after 8 seconds it is {far * 100f:0}% done", there < 30f && Mathf.Abs(far - 0.4f) < 0.03f && !v.Knows(Idea.Baskets));
            v.members[3].Order(v.at + Vector3.left * 9f);
            Run(1f);
            Expect("sent away, somebody else goes on", stone.site.taken != null && stone.site.taken != v.members[3] && stone.progress >= far);
            var tinkerer = stone.site.taken;
            Until(40f, () => !stone.lying.HasValue);
            Expect("then the idea is found, and the screen says so", v.Knows(Idea.Baskets) && hud.toastText.text.Contains("Idea: baskets") && stone.Puffing);
            Run(0.5f);
            Expect("with its picture over the finder's head", hud.Thought == Pictures.Of(Idea.Baskets) && tinkerer.site != stone.site);
            Run(8f);
            Expect("which goes away again", hud.Thought == null && !stone.Puffing);
            game.OpenIdeas();
            page.Show(Idea.Baskets);
            Expect("now the page shows it", page.countText.text == "Ideas: 1 of 15" && page.about.text.Contains("carries twice") && page.ideaPicture[Idea.Baskets].color == Color.white);
            page.Pick(Thing.Wood);
            page.Pick(Thing.Fruit);
            Expect("the same pair the other way round isn't tried again", !page.tryButton.interactable && page.words.text.Contains("already know"));
            page.Close();

            // A silly pair.
            AllGet(Job.None);
            Set(Good.Fruit, 10); Set(Good.Meat, 10);
            v.members[1].transform.position = OnGround(stone.at + new Vector3(2.5f, 0f, 0f));
            Expect("a silly pair can be tried once", stone.Begin(Thing.Meat, Thing.Fruit) && v.Count(Good.Fruit) == 8 && v.Count(Good.Meat) == 8);
            Until(40f, () => !stone.lying.HasValue);
            Expect("it goes wrong in a funny way", hud.toastText.text == Ideas.Joke(Thing.Fruit, Thing.Meat) && stone.found.Count == 1);
            Expect("and is crossed off, either way round", stone.Tried(Thing.Fruit, Thing.Meat) && !stone.Begin(Thing.Fruit, Thing.Meat) && !stone.Begin(Thing.Meat, Thing.Fruit));
            game.OpenIdeas();
            Expect("the page lists it", page.noGood.text.Contains("fruit + meat"));
            page.Close();

            // Everything there is to find can be found, by trying.
            foreach (Thing a in System.Enum.GetValues(typeof(Thing)))
                foreach (Thing b in System.Enum.GetValues(typeof(Thing)))
                {
                    Fill();
                    if (stone.Begin(a, b)) stone.Tinker(999f, v.Chief);
                }
            Expect("trying everything finds all 15 and crosses off 13", stone.found.Count == 15 && stone.tried.Count == 13);
            game.OpenIdeas();
            page.Show(Idea.Rafts);
            Expect("the ones that have no use yet say so", page.about.text.Contains("no use yet") && Ideas.All.Where(x => x.later).Select(x => x.idea).SequenceEqual(new[] { Idea.Rafts }));
            page.Close();

            // What each does, one at a time from here on.
            game = OpenTribeStage();
            RaiseStone(game);
            // (The huts for work stand already: what each of them is for is in CheckWorkHuts.)
            RaiseHuts(game);
            v = game.home; hud = game.hud; stone = v.stone; page = game.ideas;
            Run(0.5f);
            bool Locked(BuildingKind kind) { hud.menu.Refresh(); return hud.menu.ShowsLock(kind); }
            Expect("nobody can build a garden or a bridge before thinking of it", Locked(BuildingKind.Garden) && Locked(BuildingKind.Bridge) && !game.buildings.Fits(BuildingKind.Garden, RoomFor(game, BuildingKind.Hut).Value, out _));
            Worksite First(Work w) => game.sites.Nearest(w, v.members[1], out _);
            int meat = v.Carries(First(Work.Hunt)), wood = v.Carries(First(Work.Wood));
            Learn(Idea.Cooking);
            Expect("cooking: meat counts double, and nothing else does", meat == 6 && wood == 3 && v.Carries(First(Work.Hunt)) == 12 && v.Carries(First(Work.Wood)) == 3);
            stone.found.Clear();
            Learn(Idea.Baskets);
            Expect("baskets: twice as much of everything", v.Carries(First(Work.Hunt)) == 12 && v.Carries(First(Work.Wood)) == 6 && v.Carries(First(Work.Shell)) == 4 && v.Hides(First(Work.Hunt)) == 4 && v.Hides(First(Work.Wood)) == 0);
            int Trip(Job job, Good g)
            {
                Noon();
                AllGet(Job.None);
                Fill();
                Set(g, g == Good.Fruit ? 10 : 0);
                var m = v.members[1];
                v.GiveJob(m, job);
                int most = 0;
                Until(150f, () => { most = Mathf.Max(most, m.load); return most > 0 && m.load == 0; });
                return most;
            }
            int picked = Trip(Job.Gatherer, Good.Fruit), again = Trip(Job.Gatherer, Good.Fruit);
            Expect($"a gatherer fills its basket, from more than one tree if it has to ({picked} fruit, and {again} the next time)", picked == 6 && again == 6);
            Expect("and a builder brings 6 wood", Trip(Job.Builder, Good.Wood) == 6);
            stone.found.Clear();

            // Hunting: count the hits.
            float Hunt(out int hits, out float from, out bool meatLay)
            {
                Noon();
                AllGet(Job.None);
                Set(Good.Food, 10);
                foreach (var p in game.prey) if (p.Gone) p.Return();
                foreach (var p in game.prey) p.Return();
                var m = v.members[1];
                var aim = game.prey[0];
                game.finder.Snap(aim.Position + Vector3.right * 12f, 9f, out var spot);
                m.transform.position = spot;
                var site = game.sites.all.First(s => s.prey == aim);
                m.OrderWork(site, spot);
                int thrown = 0, n = 0;
                float off = 0f, strikes = 0f;
                bool lay = false;
                Until(60f, () =>
                {
                    int now = v.GetComponentsInChildren<Transform>().Count(t => t.name == "slung stone");
                    if (now > thrown) n++;
                    thrown = now;
                    if (m.task == Member.Task.Doing) { strikes += dt; off = Mathf.Max(off, Flat(m.Position, aim.Position)); }
                    lay |= v.transform.Find("meat") != null;
                    return m.load > 0;
                });
                hits = n; from = off; meatLay = lay;
                return m.load > 0 ? strikes : 999f;
            }
            float bare = Hunt(out int none, out float near, out _);
            Learn(Idea.Spears);
            float spears = Hunt(out _, out _, out _);
            Expect($"spears: a hunter needs fewer hits ({bare:0.0} s of hitting, now {spears:0.0} s)", bare < 9f && spears < bare - 0.5f);
            stone.found.Clear();
            Learn(Idea.Slings);
            float slings = Hunt(out int stones, out float away, out bool lay);
            Expect($"slings: they hit from further off ({near:0.0} m, now {away:0.0} m) with stones that can be seen, then fetch the meat", slings < 30f && none == 0 && stones >= 2 && away > near + 3f && away <= Member.SlingReach + 0.5f && lay && v.transform.Find("meat") == null);
            stone.found.Clear();

            // Fishing.
            Run(1f);
            int Swimming() => game.sites.all.Count(s => s.work == Work.Fish && s.fish.gameObject.activeSelf);
            Expect($"with a fishing hut fish swim off the shore ({Swimming()} places), and catching one takes four times as long without rods", Swimming() >= 6 && First(Work.Fish) != null && v.Slow(First(Work.Fish)) == Village.NetSlow);
            Learn(Idea.Fishing);
            Run(0.5f);
            Expect("fishing rods: no longer", v.Slow(First(Work.Fish)) == 1f && v.Slow(First(Work.Hunt)) == 1f);
            Noon();
            AllGet(Job.Fisher);
            Set(Good.Food, 10);
            bool dry = true, fished = false;
            Until(120f, () => { foreach (var m in v.members) { fished |= m.site?.work == Work.Fish && m.task == Member.Task.Doing; dry &= Island.Depth(m.Position.x, m.Position.z) <= Island.WadeDepth + 0.05f; } return v.Count(Good.Fish) > 5; });
            Expect("fishers catch them from the shore and bring them home", fished && dry && v.Count(Good.Fish) > 5);
            stone.found.Clear();

            // A garden.
            Learn(Idea.Garden);
            AllGet(Job.None);
            Run(0.5f);
            Expect("garden: now it can be built, and the bridge still can't", !Locked(BuildingKind.Garden) && Locked(BuildingKind.Bridge));
            Fill();
            var room = RoomFor(game, BuildingKind.Garden);
            var garden = game.buildings.Place(BuildingKind.Garden, room.Value);
            Expect("it costs 5 wood and 10 food", garden != null && v.Count(Good.Wood) == 45 && v.Count(Good.Food) == 140);
            game.buildings.Raise(garden, 999f);
            v.Finished(garden);
            Run(13f);
            Expect("nothing to pick yet", garden.crop > 1f && garden.crop < 2f && !garden.site.Ready(0f));
            Run(150f);
            Expect("food grows in it by itself, up to 12", garden.crop == Buildings.GardenFull && garden.plants.Find("fruit") != null);
            Set(Good.Food, 10);
            Set(Good.Shell, 50);
            Noon();
            v.GiveJob(v.members[1], Job.Gatherer);
            Until(5f, () => v.members[1].site == garden.site);
            bool went = v.members[1].site == garden.site;
            Until(40f, () => garden.crop < 10f);
            Until(40f, () => v.members[1].load == 0);
            Expect("a gatherer goes there first and brings it home", went && v.Count(Good.Food) > 11);
            var second = game.buildings.Place(BuildingKind.Garden, RoomFor(game, BuildingKind.Garden) ?? Vector3.zero);
            Expect("two gardens are enough", second == null || !game.buildings.Fits(BuildingKind.Garden, v.at + Vector3.right * 20f, out string why) && why.Contains("Two gardens"));

            // Paths: the same walk twice.
            AllGet(Job.None);
            float Walk()
            {
                Fill();
                var m = v.Chief;
                m.transform.position = OnGround(v.at + Vector3.forward * 4f);
                game.finder.Snap(v.at + Vector3.forward * 30f, 8f, out var to);
                m.Order(to);
                Run(1f);
                var p = m.Position;
                Run(2f);
                return (m.Position - p).magnitude;
            }
            float slow = Walk();
            Learn(Idea.Paths);
            float quick = Walk();
            Expect($"paths: walking near the village is a third faster ({slow:0.0} m, now {quick:0.0} m)", Mathf.Abs(quick / slow - 4f / 3f) < 0.08f && v.PathPace(v.at + Vector3.forward * 60f) == 1f);
            Expect("and flat stones lead to the buildings", v.transform.Find("paths") != null);

            // Face paint, on everybody, also those who come later.
            Learn(Idea.FacePaint);
            var late = game.Join(v, v.members[0].body.design, Job.None);
            Expect("face paint: everyone wears it, also those who come later", v.members.All(m => m.wear.Painted) && late.wear.Painted && game.prey.All(p => !p.wear.Painted));
            bool stands = true;
            foreach (var c in SpeciesLibrary.All.Select(e => e.design.bodyColor).Append(CreatureDesign.Starter().bodyColor))
            {
                var p = JobWear.PaintColor(c);
                stands &= Mathf.Abs(p.r - c.r) + Mathf.Abs(p.g - c.g) + Mathf.Abs(p.b - c.b) > 0.5f;
            }
            Expect("in a colour that stands out on any creature", stands);

            // The fire dance.
            v.GiveJob(v.members[2], Job.Guard);
            v.Chief.OrderWork(stone.site, v.at);
            game.day.time = 0.7f;
            Run(60f);
            Expect("before the fire dance they just sit there at night", v.Night && v.members.All(m => !m.Dancing));
            Learn(Idea.FireDance);
            Run(20f);
            Expect($"fire dance: now they dance ({v.members.Count(m => m.Dancing)} of {v.members.Count}), but the guard doesn't", v.members.Count(m => m.Dancing) >= v.members.Count - 2 && !v.members[2].Dancing);
            Noon();
            Run(20f);
            Expect("and by day they stop", v.members.All(m => !m.Dancing));

            // The bridge, with the real buttons.
            Learn(Idea.Bridge);
            Fill();
            Run(0.5f);
            hud.menu.Of((BuildingKind)3).onClick.Invoke();
            Run(2f);
            var lake = new Vector3(Island.LakeSpot.x, Island.LakeY, Island.LakeSpot.y);
            Expect("bridge: its button takes you to the lake", game.buildings.placing == BuildingKind.Bridge && Flat(game.view.focus, lake) < 2f);

            var over = BridgeSpot(game);
            Expect("there is room for one", over.HasValue);
            game.buildings.Point(game.view.Cam.WorldToScreenPoint(over.Value));
            Expect("a click builds it for 25 wood", game.buildings.fits && game.buildings.Drop() && v.Count(Good.Wood) == 25);
            var bridge = v.buildings.Last();
            Expect("not on dry land, and one is enough", !game.buildings.Fits(BuildingKind.Bridge, v.at, out _) && !game.buildings.Fits(BuildingKind.Bridge, over.Value, out _));
            AllGet(Job.Builder);
            game.finder.Snap(bridge.at, 4f, out var a0);
            game.finder.Snap(bridge.far, 4f, out var b0);
            var way = new List<Vector3>();
            game.finder.Find(a0, b0, way);
            float before = Length(a0, way);
            float took = Until(400f, () => { if (game.day.Night > 0.3f) Noon(); return bridge.Done; });
            game.finder.Find(a0, b0, way);
            Expect($"the builders go there by themselves and build it ({took:0} s)", bridge.Done);
            Expect($"now it's a shorter way ({before:0} m round, {Length(a0, way):0} m over it)", Length(a0, way) < before * 0.8f && Trouble(game.island, game.finder, a0, way) == null);
            AllGet(Job.None);
            var walker = v.members[1];
            walker.transform.position = a0;
            walker.Order(b0);
            float high = 99f, crossed = Until(90f, () => { if (Flat(walker.Position, lake) < 12f) high = Mathf.Min(high, walker.Position.y); return Flat(walker.Position, b0) < 3f; });
            Expect($"and one really walks over it ({crossed:0} s, {high - Island.LakeY:0.0} m above the water)", crossed < 90f && high < 50f && high > Island.LakeY + 0.4f);

            Debug.Log("[Spork] ideas check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// The huts for work, all three or only these, without anybody having thought of anything.
        static void RaiseHuts(TribeStageGame game, params BuildingKind[] kinds)
        {
            var found = game.home.stone.found;
            foreach (var kind in kinds.Length > 0 ? kinds : new[] { BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Fishing })
            {
                var had = found.ToList();
                found.UnionWith(Ideas.In(kind));
                var at = RoomFor(game, kind).Value;
                found.Clear();
                found.UnionWith(had);
                game.home.Finished(game.buildings.Put(kind, at, at, 1f), false);
            }
        }

        static Vector3? BridgeSpot(TribeStageGame g)
        {
            var l = new Vector3(Island.LakeSpot.x, 0f, Island.LakeSpot.y);
            for (int i = 0; i < 36; i++)
            {
                var p = OnGround(l + Quaternion.Euler(0f, i * 5f, 0f) * Vector3.right * 28f);
                if (g.buildings.Fits(BuildingKind.Bridge, p, out _)) return p;
            }
            return null;
        }

        /// Check: on ten more islands the thinking stone can be reached, there are places to fish, and a bridge fits.
        public static void CheckIdeasIslands()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var way = new List<Vector3>();
            int looked = 0;
            for (int n = 1; looked < 10; n++)
            {
                Island.Use(n * 7717);
                if (!Island.Whole(out _)) continue;
                looked++;
                var game = OpenTribeStage(n * 7717);
                var v = game.home;
                foreach (var x in Ideas.All) { v.stone.found.Add(x.idea); v.Learned(x.idea); }
                game.Step(1f / 30f);
                var p = BridgeSpot(game);
                v.Put(Good.Wood, 50);
                var b = p.HasValue ? game.buildings.Place(BuildingKind.Bridge, p.Value) : null;
                bool walk = false;
                if (b != null)
                {
                    game.buildings.Raise(b, 999f);
                    v.Finished(b);
                    game.finder.Snap(b.at, 4f, out var a0);
                    game.finder.Snap(b.far, 4f, out var b0);
                    walk = game.finder.Find(a0, b0, way) && Length(a0, way) < (b.far - b.at).magnitude * 1.35f + 6f && Trouble(game.island, game.finder, a0, way) == null;
                }
                RaiseStone(game);
                bool reach = game.sites.Spot(v.stone.site, v.members[1], out var by) && game.finder.Find(v.members[1].Position, by, way);
                int fish = game.sites.all.Count(s => s.work == Work.Fish);
                Expect($"island {n * 7717}: the thinking stone can be reached, {fish} places to fish, and a bridge {(b == null ? "does NOT fit" : walk ? "goes over the lake" : "can't be walked over")}", reach && Length(v.at, new List<Vector3> { v.stone.at }) < 20f && fish >= 4 && walk);
            }
            Debug.Log("[Spork] ideas on ten islands check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures: the stone and the page, near the start and with everything found; the village with all its ideas by day and
        /// by night; and the bridge.
        public static void RenderIdeasPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenTribeStage();
            var v = game.home;
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            var cam = game.view.Cam;
            void Run(float secs) { for (float t = 0f; t < secs; t += 1f / 30f) game.Step(1f / 30f); }
            void Shot(string file, Canvas canvas)
            {
                UiKit.CaptureWith(canvas, cam);
                Render(cam, Path.Combine(outDir, file));
                Render(cam, Path.Combine(outDir, file));
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            void Look(Vector3 at, float from) { game.view.LookAt(at, from); game.view.Snap(); }
            void Learn(params Idea[] ideas) { foreach (var i in ideas) { v.stone.found.Add(i); v.Learned(i); } }
            try
            {
                RaiseStone(game);
                RaiseHuts(game);
                Run(5f);
                v.stone.Begin(Thing.Fruit, Thing.Wood);
                Run(14f);
                Look(v.stone.at, 13f);
                game.Step(0.05f);
                Shot("83-thinking-stone.png", game.hud.Canvas);
                v.stone.Tinker(99f, v.stone.site.taken ?? v.Chief);
                Run(0.5f);
                Shot("83b-idea.png", game.hud.Canvas);
                Learn(Idea.Paths, Idea.FacePaint, Idea.Bridge);
                v.stone.tried.Add((Thing.Fruit, Thing.Fire));
                game.OpenIdeas();
                game.ideas.Pick(Thing.Wood);
                game.ideas.Pick(Thing.Shell);
                game.ideas.Show(Idea.Fishing);
                Shot("83c-ideas-page.png", game.ideas.Canvas);
                Learn(Ideas.All.Select(i => i.idea).ToArray());
                game.ideas.Open();
                game.ideas.Show(Idea.Rafts);
                foreach (Thing a in System.Enum.GetValues(typeof(Thing))) foreach (Thing b in System.Enum.GetValues(typeof(Thing))) if (a <= b && Ideas.From(a, b) == Idea.None) v.stone.tried.Add((a, b));
                game.ideas.Pick(Thing.Hide);
                Shot("83d-ideas-all.png", game.ideas.Canvas);
                game.ideas.Close();
                foreach (var kind in new[] { BuildingKind.Garden, BuildingKind.Hut, BuildingKind.Store })
                {
                    foreach (Good g in System.Enum.GetValues(typeof(Good))) v.Put(g, 50);
                    var b = game.buildings.Place(kind, RoomFor(game, kind).Value);
                    game.buildings.Raise(b, 999f);
                    v.Finished(b);
                    b.crop = 9f;
                }
                foreach (var job in new[] { Job.None, Job.Gatherer, Job.None }) game.Join(v, v.members[0].body.design, job);
                Run(12f);
                Look(v.at, 27f);
                game.Step(0.05f);
                Shot("83e-village-ideas.png", game.hud.Canvas);
                Look(v.buildings[0].at, 11f);
                game.Step(0.05f);
                Shot("83f-garden.png", game.hud.Canvas);
                var spot = game.sites.all.First(s => s.work == Work.Fish);
                var who = v.members.First(m => m.job == Job.Gatherer);
                v.GiveJob(who, Job.Fisher);
                who.transform.position = spot.stand.Value;
                who.OrderWork(spot, spot.stand.Value);
                Look(spot.at, 11f);
                Run(1.5f);
                Shot("83g-fishing.png", game.hud.Canvas);
                game.day.time = 0.7f;
                Run(50f);
                Look(v.at, 17f);
                game.Step(0.05f);
                Shot("83h-fire-dance.png", game.hud.Canvas);
                game.day.time = 0.05f;
                var lake = new Vector3(Island.LakeSpot.x, 0f, Island.LakeSpot.y);
                foreach (Good g in System.Enum.GetValues(typeof(Good))) v.Put(g, 50);
                for (int i = 0; i < 36; i++)
                {
                    var p = OnGround(lake + Quaternion.Euler(0f, i * 5f, 0f) * Vector3.right * 28f);
                    var b = game.buildings.Place(BuildingKind.Bridge, p);
                    if (b == null) continue;
                    game.buildings.Raise(b, 999f);
                    v.Finished(b);
                    for (int k = 0; k < 4; k++)
                    {
                        v.members[k].transform.position = Vector3.Lerp(b.at, b.far, 0.25f + k * 0.14f);
                        v.members[k].Order(b.far);
                    }
                    break;
                }
                Run(1f);
                Look(lake, 48f);
                game.Step(0.05f);
                Shot("83i-bridge.png", game.hud.Canvas);
            }
            finally { if (shadows > 0f) TribeStageGame.SetShadows(shadows); }
            Debug.Log("[Spork] Ideas previews saved to " + outDir);
        }
    }
}

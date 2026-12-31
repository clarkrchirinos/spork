using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The check and pictures of the tribe stage's living village.
    public static partial class SporkBuilder
    {
        /// The nearest place to the fire where a building of this kind fits.
        static Vector3? RoomFor(TribeStageGame game, BuildingKind kind)
        {
            for (float r = Buildings.Nearest + 0.5f; r < Buildings.Farthest; r += 1.5f)
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI / 12f;
                    var p = OnGround(game.home.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                    if (game.buildings.Fits(kind, p, out _)) return p;
                }
            return null;
        }

        /// A thinking stone stands near the fire, all built.
        static Building RaiseStone(TribeStageGame game)
        {
            var at = game.buildings.Room(BuildingKind.Thinking).Value;
            var b = game.buildings.Put(BuildingKind.Thinking, at, at, 1f);
            game.home.Finished(b, false);
            return b;
        }

        /// Check: each job brings its goods; stores and beds have limits; huts, eggs and eating work and cost what they should;
        /// no food halves speed; job things are worn and change with the job, on any body; at night all but the guards are by the
        /// fire; the screen's real buttons do these things.
        [MenuItem("Spork/Check Village")]
        public static void CheckVillage()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenTribeStage();
            // (Raids have their own check.)
            game.strangers.peaceful = true;
            // (Giants have a check of their own.)
            game.wild.next = 1e6f;
            var v = game.home;
            var hud = game.hud;
            const float dt = 1f / 30f;
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            float Until(float most, System.Func<bool> done) { float t = 0f; while (t < most && !done()) { game.Step(dt); t += dt; } return t; }
            void Set(Good g, int n) { v.Pay((g, v.Count(g))); v.Put(g, n); }
            void Noon() => game.day.time = 0.05f;
            float From(Vector3 p) => new Vector2(p.x - v.at.x, p.z - v.at.z).magnitude;
            void AllGet(Job job) { foreach (var m in v.members) { m.Leave(); m.load = 0; m.wear.Carry(null); v.GiveJob(m, job); } }

            Expect("it starts with 20 food (some of it meat), 5 stone, 5 shells, 5 beds, room for 50, and wood for a hut", v.Count(Good.Food) == 20 && v.Count(Good.Meat) == 6 && v.Has(Buildings.Of(BuildingKind.Hut).Price) && v.Count(Good.Stone) == 5 && v.Count(Good.Shell) == 5 && v.Beds == 5 && v.Limit == 50);
            foreach (Work w in System.Enum.GetValues(typeof(Work)))
                // (The fish have their own check, with a hut to fish from.)
                if (w < Work.Build) Expect($"there is something for {w} within reach of the village", game.sites.Nearest(w, v.members[1], out _) != null);

            // Every job, one after the other: everyone does it until something has come in.
            foreach (var (job, good) in new[] { (Job.Gatherer, Good.Fruit), (Job.Gatherer, Good.Shell), (Job.Hunter, Good.Meat), (Job.Builder, Good.Wood), (Job.Builder, Good.Stone) })
            {
                Noon();
                AllGet(job);
                Set(Good.Food, good == Good.Shell ? 50 : 10);
                Set(Good.Hide, 0);
                Set(Good.Shell, good == Good.Fruit ? 50 : 0);
                Set(Good.Wood, good == Good.Stone ? 50 : 0);
                Set(Good.Stone, good == Good.Wood ? 50 : 0);
                int had = v.Count(good);
                bool carried = false;
                float took = Until(150f, () => { carried |= v.members.Any(m => m.wear.Carried == good); return v.Count(good) >= had + 2; });
                Expect($"{job}s bring {good} ({took:0} s for the first), and are seen carrying it", took < 150f && carried);
                if (good == Good.Meat) Expect("and the hides come with it", v.Count(Good.Hide) >= 2);
            }
            AllGet(Job.Hunter);
            Set(Good.Food, 10);
            Until(150f, () => game.prey.Any(p => p.Gone));
            Expect("something was hunted", game.prey.Any(p => p.Gone));
            AllGet(Job.None);
            Run(Worksites.PreyBack + 5f);
            Expect("and other wild ones come in its place", game.prey.All(p => !p.Gone));

            // What they wear, on some very different bodies.
            var names = new Dictionary<Job, string> { [Job.Gatherer] = "basket", [Job.Hunter] = "stick", [Job.Builder] = "hammer", [Job.Guard] = "shield", [Job.Fisher] = "hand net" };
            foreach (var design in new[] { CreatureDesign.Starter(), SpeciesLibrary.All[0].design, SpeciesLibrary.All[SpeciesLibrary.All.Count - 1].design })
            {
                var m = game.Join(v, design, Job.None);
                List<Transform> Worn() => m.body.Torso.Cast<Transform>().Where(t => names.ContainsValue(t.name) || t.name == "rod").ToList();
                float OffSkin(CreatureBody b, Vector3 p)
                {
                    float best = 99f;
                    for (int i = 0; i <= 100; i++) for (int k = 0; k < 90; k++) best = Mathf.Min(best, (b.Surface(i / 100f, k * 4f, out _) - p).magnitude);
                    return best;
                }
                bool on = true;
                void Wears(string name)
                {
                    var things = Worn();
                    on &= things.Count == 1 && things[0].name == name && OffSkin(m.body, things[0].localPosition) < 0.08f * m.body.PartSize;
                }
                foreach (var job in names.Keys)
                {
                    v.GiveJob(m, job);
                    Wears(names[job]);
                }
                // (Fishers have a rod once that has been thought of.)
                v.stone.found.Add(Idea.Fishing);
                v.GiveJob(m, Job.None);
                v.GiveJob(m, Job.Fisher);
                Wears("rod");
                v.stone.found.Remove(Idea.Fishing);
                v.GiveJob(m, Job.None);
                Expect($"the {design.name} wears the thing of its job on its skin, only that one, and none without a job", on && Worn().Count == 0);
                v.members.Remove(m);
                game.everyone.Remove(m);
                Object.DestroyImmediate(m.gameObject);
            }

            // Jobs, with the real buttons.
            Expect("nobody has a job now", v.CountOf(Job.None) == 4);
            hud.jobButton[(Job.Builder, 1)].onClick.Invoke();
            hud.jobButton[(Job.Gatherer, 1)].onClick.Invoke();
            hud.jobButton[(Job.Gatherer, 1)].onClick.Invoke();
            hud.jobButton[(Job.Guard, 1)].onClick.Invoke();
            Expect("+ gives somebody the job", v.CountOf(Job.Builder) == 1 && v.CountOf(Job.Gatherer) == 2 && v.CountOf(Job.Guard) == 1 && v.CountOf(Job.None) == 0);
            hud.jobButton[(Job.Hunter, 1)].onClick.Invoke();
            Expect("with nobody left it says so", v.CountOf(Job.Hunter) == 0 && hud.toastText.text.Contains("has a job already"));
            hud.jobButton[(Job.Guard, -1)].onClick.Invoke();
            hud.jobButton[(Job.Hunter, 1)].onClick.Invoke();
            Expect("- takes a job away, and + gives that one another", v.CountOf(Job.Guard) == 0 && v.CountOf(Job.Hunter) == 1 && v.Chief.job == Job.None);

            // An egg needs 10 food and no bed; a hut gives four, and eggs hatch faster then.
            Noon();
            Set(Good.Food, 9);
            hud.eggButton.onClick.Invoke();
            Expect("no egg for 9 food", v.eggs.Count == 0 && v.Count(Good.Food) == 9 && hud.toastText.text.Contains("10 food"));
            Set(Good.Food, 10);
            hud.eggButton.onClick.Invoke();
            Expect("with 10 food an egg can be laid, though every bed is taken", !v.FreeBed && v.eggs.Count == 1 && v.Count(Good.Food) == 0 && v.eggs[0].left == Village.EggTime);
            Object.DestroyImmediate(v.eggs[0].model.gameObject);
            v.eggs.Clear();
            Set(Good.Food, 30);
            Set(Good.Wood, 11);
            hud.menu.Of((BuildingKind)0).onClick.Invoke();
            Expect("no hut without enough wood", !game.buildings.placing.HasValue && hud.toastText.text.Contains("12 wood"));
            Set(Good.Wood, 12);
            hud.menu.Of((BuildingKind)0).onClick.Invoke();
            Expect("with enough, its shadow follows the pointer", game.buildings.placing == BuildingKind.Hut);
            game.Escape();
            Expect("Esc puts it away and costs nothing", !game.buildings.placing.HasValue && !game.Paused && v.Count(Good.Wood) == 12);
            hud.menu.Of((BuildingKind)0).onClick.Invoke();
            void PointAt(Vector3 p)
            {
                game.view.LookAt(p, 25f);
                game.view.Snap();
                game.buildings.Point(game.view.Cam.WorldToScreenPoint(p));
            }
            PointAt(OnGround(v.at + Vector3.right * 3f));
            Expect("not on top of the fire", !game.buildings.fits && !game.buildings.Drop() && v.buildings.Count == 0 && hud.toastText.text.Contains("fire"));
            Expect("not in the water", Enumerable.Range(0, 72).Select(i => v.at + Quaternion.Euler(0f, i * 5f, 0f) * Vector3.forward * 36f).Where(p => Island.Depth(p.x, p.z) > 0f).All(p => !game.buildings.Fits(BuildingKind.Hut, p, out _)));
            var room = RoomFor(game, BuildingKind.Hut);
            Expect("there is room for a hut near the fire", room.HasValue);
            PointAt(room.Value);
            Expect("a click puts it there, for 12 wood", game.buildings.fits && game.buildings.Drop() && v.buildings.Count == 1 && v.Count(Good.Wood) == 0 && !game.buildings.placing.HasValue && v.Beds == 5);
            var hut = v.buildings[0];
            Expect("nobody can walk through it", !game.finder.Stands(hut.at));
            Expect("a second one doesn't fit on top of it", !game.buildings.Fits(BuildingKind.Hut, hut.at + Vector3.right, out _));
            float built = Until(120f, () => hut.Done);
            Expect($"the builder builds it by itself ({built:0} s), and then there are 9 beds", hut.Done && v.Beds == 9 && !game.sites.all.Contains(hut.site));
            Set(Good.Food, 30);
            hud.eggButton.onClick.Invoke();
            Expect("another egg, for 10 food", v.eggs.Count == 1 && v.Count(Good.Food) == 20);
            Run(Village.EggTime * 0.5f - 1f);
            Expect("with a free bed it takes 20 seconds, half as long", v.members.Count == 5);
            Run(2f);
            var young = v.members[v.members.Count - 1];
            Expect("then a small one hatches, too young to work", v.members.Count == 6 && v.eggs.Count == 0 && young.grown < 0.1f && young.size < 0.6f && v.CountOf(Job.None) == 0 && !v.Change(Job.Guard, 1));
            Run(Member.GrowTime);
            Expect("a minute later it is grown up and can have a job", young.grown >= 1f && Mathf.Abs(young.size - 1f) < 0.01f && v.Change(Job.Guard, 1) && young.job == Job.Guard);

            // The store.
            Noon();
            Set(Good.Wood, 80);
            Expect("without a store there is room for 50", v.Count(Good.Wood) == 50);
            Set(Good.Stone, 5);
            hud.menu.Of((BuildingKind)1).onClick.Invoke();
            PointAt(RoomFor(game, BuildingKind.Store).Value);
            Expect("a store costs 10 wood and 5 stone", game.buildings.Drop() && v.Count(Good.Wood) == 40 && v.Count(Good.Stone) == 0);
            var store = v.buildings[1];
            // Everyone helps when sent: with a real right click on it.
            game.view.LookAt(store.at, 25f);
            game.view.Snap();
            game.orders.picked.Clear();
            game.orders.picked.AddRange(v.members);
            Expect("a right click on it sends everyone picked to help", game.orders.Send(game.view.Cam.WorldToScreenPoint(store.site.middle)) && v.members.All(m => m.site == store.site && m.state == Member.State.Ordered));
            float all = Until(60f, () => store.Done);
            Expect($"together they are quicker ({all:0} s)", store.Done && all < Buildings.Of(BuildingKind.Store).time * 0.8f);
            Run(3f);
            Expect("then they go back to their jobs", v.members.All(m => m.chief || m.state == Member.State.Working));
            Set(Good.Wood, 130);
            Expect("now there is room for 100", v.Limit == 100 && v.Count(Good.Wood) == 100);
            Expect("one store is enough", !game.buildings.Fits(BuildingKind.Store, OnGround(v.at + Vector3.forward * 20f), out string why) && why.Contains("One store"));
            Set(Good.Stone, 0);
            float home = Until(150f, () => v.Count(Good.Stone) > 0);
            Expect($"goods are brought to the store ({home:0} s)", home < 150f);

            // Send one to a tree, a real right click again.
            Noon();
            var one = v.members.First(m => m.job == Job.Guard);
            var tree = game.sites.all.First(s => s.work == Work.Wood && s.taken == null && From(s.at) < 70f && game.sites.Spot(s, one, out _));
            game.view.LookAt(tree.at, 20f);
            game.view.Snap();
            game.orders.picked.Clear();
            game.orders.picked.Add(one);
            Expect("pointing at a tree finds it", game.orders.WorkAt(game.view.Cam.WorldToScreenPoint(tree.middle)) == tree);
            Set(Good.Wood, 0);
            Expect("a right click on a tree sends the guard to chop it", game.orders.Send(game.view.Cam.WorldToScreenPoint(tree.middle)) && one.site == tree && tree.taken == one);
            float chop = Until(120f, () => one.state == Member.State.Working);
            Expect($"it brings the wood home and keeps watch again ({chop:0} s)", chop < 120f && v.Count(Good.Wood) >= 3 && one.load == 0 && one.job == Job.Guard && tree.taken != one);

            // Shift.
            game.view.LookAt(v.at + Vector3.forward * 3f, 30f);
            for (int i = 0; i < v.members.Count; i++) v.members[i].transform.position = OnGround(v.at + new Vector3(i * 3.5f - 9f, 0f, 5f));
            game.view.Snap();
            game.orders.picked.Clear();
            Vector2 On(int i) => game.view.Cam.WorldToScreenPoint(v.members[i].Middle);
            game.orders.Click(On(0));
            game.orders.Click(On(2), true);
            bool two = game.orders.picked.Count == 2;
            game.orders.Click(On(0), true);
            Expect("Shift and a click adds one, or lets it go", two && game.orders.picked.Count == 1 && game.orders.picked[0] == v.members[2]);
            game.orders.Drop();

            // Night.
            game.day.time = 0.72f;
            Run(75f);
            var still = v.members.Where(m => m.job != Job.Guard && From(m.Position) > 9f).ToList();
            foreach (var m in still) Debug.Log($"[Spork] still out: {m.name}, {From(m.Position):0} m off, {m.task}, {m.state}");
            Expect("at night everyone but the guard is by the fire", v.Night && still.Count == 0);
            Expect("and the guard walks its round", From(one.Position) > 9f);
            game.day.time = 0.95f;
            Run(20f);
            Expect("in the morning they go to work", v.members.Count(m => m.task != Member.Task.None) >= 3);

            // Food is fruit, meat and fish together, taken from whichever there is most of.
            Set(Good.Fruit, 9); Set(Good.Meat, 4); Set(Good.Fish, 0);
            Expect("fruit and meat both count as food", v.Count(Good.Food) == 13 && v.Pay((Good.Food, 9)) && v.Count(Good.Fruit) == 2 && v.Count(Good.Meat) == 2 && !v.Pay((Good.Food, 5)) && v.Count(Good.Food) == 4);
            Set(Good.Fish, 5);
            Expect("and so does fish", v.Count(Good.Food) == 9 && v.Pay((Good.Food, 3)) && v.Count(Good.Fish) == 2 && v.Count(Good.Food) == 6);
            Expect("each kind has its own picture and number on the screen", Enumerable.Range(0, Village.Kinds).Select(i => UI.Pictures.Of((Good)i)).Distinct().Count() == 7 && hud.goodText.All(t => t != null));

            // Eating.
            AllGet(Job.None);
            Noon();
            Set(Good.Food, 30);
            Run(Village.EatTime);
            Expect($"six of them eat 6 food in two minutes ({30 - v.Count(Good.Food)})", Mathf.Abs(30 - v.Count(Good.Food) - 6) <= 1);
            float Walk()
            {
                var m = v.Chief;
                m.transform.position = OnGround(v.at + Vector3.forward * 3f);
                game.finder.Snap(v.at + Vector3.forward * 30f, 8f, out var to);
                m.Order(to);
                Run(1f);
                var p = m.Position;
                Run(2f);
                return (m.Position - p).magnitude;
            }
            float fed = Walk();
            Set(Good.Food, 0);
            float hungry = Walk();
            Expect($"with no food they are half as fast ({fed:0.0} m, {hungry:0.0} m)", Mathf.Abs(hungry / fed - 0.5f) < 0.12f);
            Expect("and the screen says so", hud.events.Last.Contains("food is gone") && game.Goal().Contains("Food"));

            // Left alone for a whole day, a village lives on.
            var jobs = new[] { Job.Gatherer, Job.Gatherer, Job.Builder, Job.Guard, Job.Hunter };
            var workers = v.members.Where(m => !m.chief).ToList();
            for (int i = 0; i < workers.Count; i++) v.GiveJob(workers[i], jobs[i]);
            v.Chief.Order(v.at + Vector3.right * 4f);
            Set(Good.Food, 20); Set(Good.Wood, 10); Set(Good.Stone, 5); Set(Good.Shell, 5);
            Noon();
            int least = 99;
            for (float t = 0f; t < DayCycle.DayLength; t += dt) { game.Step(dt); least = Mathf.Min(least, v.Count(Good.Food)); }
            Debug.Log($"[Spork] after a day: {v.Count(Good.Food)} food (at least {least}), {v.Count(Good.Wood)} wood, {v.Count(Good.Stone)} stone, {v.Count(Good.Shell)} shells");
            Expect("in a whole day nobody goes hungry, and wood and stone pile up", least > 0 && v.Count(Good.Wood) >= 25 && v.Count(Good.Stone) >= 12);

            // Every game has another island: there has to be work for every job, and room for a store and the four huts that 20 need.
            int looked = 0;
            for (int n = 1; looked < 10; n++)
            {
                Island.Use(n * 7717);
                if (!Island.Whole(out _)) continue;
                looked++;
                game = OpenTribeStage(n * 7717);
                var worker = game.home.members[1];
                var missing = new[] { Work.Fruit, Work.Shell, Work.Wood, Work.Stone, Work.Hunt }.Where(w => game.sites.Nearest(w, worker, out _) == null).Select(w => w.ToString()).ToList();
                int fit = 0;
                foreach (var kind in new[] { BuildingKind.Store, BuildingKind.Hut, BuildingKind.Hut, BuildingKind.Hut, BuildingKind.Hut })
                {
                    game.home.Put(Good.Wood, 50); game.home.Put(Good.Stone, 50);
                    var p = RoomFor(game, kind);
                    if (p.HasValue && game.buildings.Place(kind, p.Value) != null) fit++;
                }
                bool open = game.finder.Landings(1).Count > 0 && game.finder.Find(game.home.members[0].Position, game.finder.Landings(1)[0], new List<Vector3>());
                Expect($"island {n * 7717}: work for every job (none for: {(missing.Count == 0 ? "-" : string.Join(", ", missing))}), room for {fit} of 5 buildings, and the way out stays open", missing.Count == 0 && fit == 5 && open);
            }
            Debug.Log("[Spork] village check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the village at work, by day and by night, and of a building being placed.
        public static void RenderVillagePreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenTribeStage();
            var v = game.home;
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            var cam = game.view.Cam;
            void Run(float secs) { for (float t = 0f; t < secs; t += 1f / 30f) game.Step(1f / 30f); }
            void Shot(string file)
            {
                Spork.UI.UiKit.CaptureWith(game.hud.Canvas, cam);
                Render(cam, Path.Combine(outDir, file));
                Render(cam, Path.Combine(outDir, file));
                game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            void Look(Vector3 at, float from) { game.view.LookAt(at, from); game.view.Snap(); }
            try
            {
                Run(12f);
                Look(v.at, 34f);
                game.Step(0.2f);
                Shot("82-village-start.png");
                foreach (var kind in new[] { BuildingKind.Hut, BuildingKind.Hut, BuildingKind.Store })
                {
                    v.Put(Good.Wood, 50); v.Put(Good.Stone, 50);
                    var b = game.buildings.Place(kind, RoomFor(game, kind).Value);
                    game.buildings.Raise(b, 999f);
                    v.Finished(b);
                }
                v.Put(Good.Food, 60); v.Put(Good.Shell, 30); v.Put(Good.Wood, 40);
                foreach (var job in new[] { Job.Hunter, Job.Gatherer, Job.Builder }) game.Join(v, v.members[0].body.design, job);
                v.LayEgg();
                Run(25f);
                Look(v.at, 30f);
                game.Step(0.2f);
                Shot("82b-village-day.png");
                game.buildings.Begin(BuildingKind.Hut);
                var spot = RoomFor(game, BuildingKind.Hut).Value;
                Look(Vector3.Lerp(v.at, spot, 0.6f), 26f);
                game.buildings.Point(cam.WorldToScreenPoint(spot));
                game.Step(0f);
                Shot("82c-placing.png");
                game.buildings.Cancel();
                game.day.time = 0.7f;
                Run(60f);
                Look(v.at, 26f);
                game.Step(0.2f);
                Shot("82d-night.png");
                Look(v.at, 9f);
                game.Step(0.2f);
                Shot("82e-fire-night.png");
                game.day.time = 0.05f;
                Run(1f);
                Look(v.at, 9f);
                game.Step(0.2f);
                Shot("82f-fire-day.png");
                // One of each job, close by.
                game.day.time = 0.05f;
                var row = new[] { Job.Gatherer, Job.Hunter, Job.Builder, Job.Guard }.Select(j => v.members.First(m => !m.chief && m.job == j)).ToList();
                var open = v.at + new Vector3(0f, 0f, 7f);
                for (int i = 0; i < 4; i++)
                {
                    row[i].Order(row[i].Position);
                    row[i].transform.SetPositionAndRotation(OnGround(open + new Vector3((i - 1.5f) * 2.4f, 0f, 0f)), Quaternion.Euler(0f, 240f, 0f));
                }
                row[0].wear.Carry(Good.Food);
                row[2].wear.Carry(Good.Wood);
                Look(open, 9f);
                game.day.Noon();
                foreach (var m in row) { m.far.Show(true); m.body.walk = 0f; m.body.Animate(1.5f); }
                game.hud.gameObject.SetActive(false);
                Render(cam, Path.Combine(outDir, "82e-jobs.png"));
            }
            finally { if (shadows > 0f) TribeStageGame.SetShadows(shadows); }
            Debug.Log("[Spork] Village previews saved to " + outDir);
        }
    }
}

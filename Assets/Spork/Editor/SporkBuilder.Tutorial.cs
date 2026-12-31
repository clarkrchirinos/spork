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
    /// The checks and pictures of the tribe stage's tutorial and of the dance round the fire.
    public static partial class SporkBuilder
    {
        static void TribeShot(TribeStageGame game, string file)
        {
            string dir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(dir);
            UiKit.CaptureWith(game.hud.Canvas, game.view.Cam);
            Render(game.view.Cam, Path.Combine(dir, file));
            Render(game.view.Cam, Path.Combine(dir, file));
            game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        /// Check: every lesson is done for real, with the clicks a player would make; it goes on only then; the arrow is on the
        /// screen; no strangers come meanwhile; skipping, the save, and starting it again. Pictures 96.
        [MenuItem("Spork/Check Tutorial")]
        public static void CheckTutorial()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                var game = OpenTribeStage();
                var t = game.hud.tutorial;
                var cam = game.view.Cam;
                void Run(float secs) { for (float s = 0f; s < secs; s += 0.05f) game.Step(0.05f); }
                Vector2 On(Vector3 p) => cam.WorldToScreenPoint(p);
                bool At(Tutorial.Lesson l) => t.On && t.At == l && !t.Cheering;
                // The lesson stays until it is done, then cheers, then goes on.
                void Done(Tutorial.Lesson was, Tutorial.Lesson now)
                {
                    Run(0.1f);
                    bool well = t.Cheering && t.Title == "Well done!" && !t.Pointing;
                    Run(Tutorial.Cheer + 0.1f);
                    Expect($"{was} is done: well done, and on to {now}", well && At(now));
                }
                bool ArrowSeen()
                {
                    var half = ((RectTransform)game.hud.Canvas.transform).rect.size * 0.5f;
                    return t.Pointing && Mathf.Abs(t.ArrowAt.x) < half.x && Mathf.Abs(t.ArrowAt.y) < half.y;
                }
                Run(0.2f);
                Expect("a game that is only looked at has no tutorial", !t.On && !t.Pointing);
                foreach (var m in game.home.members) if (!m.chief) game.home.GiveJob(m, Job.None);
                t.Begin();
                Run(0.5f);
                Expect("it begins with looking round, and the other box is away", At(Tutorial.Lesson.Look) && !t.Pointing && !game.hud.goalText.gameObject.activeInHierarchy);
                TribeShot(game, "96a-tutorial-look.png");
                Run(3f);
                Expect("it waits for you", At(Tutorial.Lesson.Look));
                for (int i = 0; i < 10; i++) game.view.Pan(Vector2.up, 0.05f);
                Done(Tutorial.Lesson.Look, Tutorial.Lesson.Turn);
                Expect("then it says which keys turn the camera", t.Words.Contains("<b>Q</b>") && t.Words.Contains("<b>E</b>") && !t.Pointing);
                TribeShot(game, "96a-tutorial-turn.png");
                for (int i = 0; i < 10; i++) game.view.Pan(Vector2.up, 0.05f);
                Run(0.2f);
                Expect("walking the view on isn't turning it", At(Tutorial.Lesson.Turn));
                for (int i = 0; i < 12; i++) game.view.Turn(TribeCamera.TurnRate * 0.05f);
                Done(Tutorial.Lesson.Turn, Tutorial.Lesson.Pick);
                Expect("an arrow shows somebody to click", ArrowSeen());
                TribeShot(game, "96b-tutorial-pick.png");
                game.view.LookAt(game.home.at, 32f);
                Run(1.5f);
                var one = game.home.members.First(m => !m.chief && game.orders.At(On(m.Middle)) == m && !game.orders.OnFire(On(m.Middle)));
                game.orders.Click(On(one.Middle));
                Done(Tutorial.Lesson.Pick, Tutorial.Lesson.Send);
                Expect("the one you clicked is still picked", game.orders.picked.Contains(one) && t.Words.Contains("ground"));
                game.orders.Click(On(OnGround(game.home.at + new Vector3(6f, 0f, -7f))));
                Done(Tutorial.Lesson.Send, Tutorial.Lesson.Jobs);
                Expect("first the Tribe button", ArrowSeen() && t.Words.Contains("Tribe") && game.orders.picked.Count == 0);
                game.hud.tribeButton.onClick.Invoke();
                Run(0.1f);
                Expect("then the + buttons", ArrowSeen() && t.Words.Contains("Gatherers") && t.Words.Contains("4 still"));
                TribeShot(game, "96c-tutorial-jobs.png");
                foreach (var j in new[] { Job.Gatherer, Job.Builder, Job.Hunter, Job.Guard })
                {
                    Run(0.1f);
                    Expect($"it asks for {j}s", t.Words.Contains(j + "s"));
                    game.hud.jobButton[(j, 1)].onClick.Invoke();
                }
                Done(Tutorial.Lesson.Jobs, Tutorial.Lesson.Hut);
                Expect("the list of jobs is put away, and the arrow is at Build", !game.hud.JobsOpen && ArrowSeen() && t.Words.Contains("Build"));
                game.hud.menuButton.onClick.Invoke();
                Run(0.3f);
                Expect("then at the hut in the menu", ArrowSeen() && t.Words.Contains("Hut"));
                TribeShot(game, "96d-tutorial-hut.png");
                game.hud.menu.Of(BuildingKind.Hut).onClick.Invoke();
                Run(0.1f);
                Expect("then at a free spot", game.buildings.placing == BuildingKind.Hut && ArrowSeen() && t.Words.Contains("spot"));
                game.buildings.Point(On(game.buildings.Room(BuildingKind.Hut).Value));
                TribeShot(game, "96e-tutorial-spot.png");
                game.buildings.Drop();
                Done(Tutorial.Lesson.Hut, Tutorial.Lesson.Egg);
                Expect("the arrow is at Egg", ArrowSeen());
                game.hud.eggButton.onClick.Invoke();
                Done(Tutorial.Lesson.Egg, Tutorial.Lesson.Stone);
                Run(1f);
                Expect("next the thinking stone: the arrow is at Build", ArrowSeen() && t.Title.Contains("thinking stone") && t.Words.Contains("Build"));
                Expect("in the save it is at the same lesson", game.Save() && SaveGame.Read().tribe.lesson == (int)Tutorial.Lesson.Stone);
                game.hud.menuButton.onClick.Invoke();
                Run(0.3f);
                Expect("then at the stone in the menu", ArrowSeen() && t.Words.Contains("Now click <b>Thinking stone</b>"));
                TribeShot(game, "96f-tutorial-stone.png");
                game.hud.menu.Of(BuildingKind.Thinking).onClick.Invoke();
                Run(0.1f);
                Expect("then at a free spot for it", game.buildings.placing == BuildingKind.Thinking && ArrowSeen() && t.Words.Contains("spot"));
                game.buildings.Point(On(game.buildings.Room(BuildingKind.Thinking).Value));
                TribeShot(game, "96f-tutorial-stone-spot.png");
                game.buildings.Drop();
                Expect("you placed it", game.home.buildings.Exists(b => b.kind == BuildingKind.Thinking));
                Done(Tutorial.Lesson.Stone, Tutorial.Lesson.Map);
                Expect("the arrow is at your house on the map", ArrowSeen());
                TribeShot(game, "96g-tutorial-map.png");
                game.hud.map.Go(game.hud.map.HomeSpot);
                Done(Tutorial.Lesson.Map, Tutorial.Lesson.Ready);
                TribeShot(game, "96h-tutorial-ready.png");
                for (float s = 0f; s < Strangers.FirstRaft; s += 0.5f) game.Step(0.5f);
                Expect("no strangers set sail while it is on", t.HoldsStrangers && game.strangers.tribes.All(o => o.Standing == Standing.AtSea));
                t.Skip.onClick.Invoke();
                Run(0.1f);
                Expect("then it is over, and the box with what to do next is back", !t.On && !t.Pointing && game.hud.goalText.gameObject.activeInHierarchy && t.Saved == -1 && !t.HoldsStrangers);
                game.hud.ShowKeys(true);
                Expect("the list of keys has a button for it", game.hud.teachButton.gameObject.activeInHierarchy);
                TribeShot(game, "96i-keys.png");
                game.hud.teachButton.onClick.Invoke();
                Run(0.1f);
                Expect("which starts it again", At(Tutorial.Lesson.Look) && !game.hud.KeysOpen);
                // (The baby that hatched meanwhile has none yet.)
                foreach (var m in game.home.members) if (!m.chief && m.job == Job.None) game.home.GiveJob(m, Job.Gatherer);
                t.Begin((int)Tutorial.Lesson.Jobs);
                Expect("what was done long ago isn't asked for again", t.At > Tutorial.Lesson.Hut);
                t.Skip.onClick.Invoke();
                Run(0.1f);
                Expect("Skip ends it at any time", !t.On);
                var old = JsonUtility.FromJson<TribeSave>("{\"version\":2}");
                Expect("a game saved before there was a tutorial has none", old.lesson == -1);
                // (Then there was no lesson about turning, and one about the fire, where the stone is now.)
                foreach (var (was, now) in new[] { (0, Tutorial.Lesson.Look), (1, Tutorial.Lesson.Pick), (7, Tutorial.Lesson.Map) })
                {
                    var data = SaveGame.Read();
                    data.tribe.version = 2;
                    data.tribe.lesson = was;
                    game = OpenTribeStage();
                    game.LoadSave(data);
                    Expect($"a game saved at its old lesson {was} goes on at {now}", game.hud.tutorial.On && game.hud.tutorial.At == now);
                }
            }
            finally { SaveGame.pathOverride = null; }
            Debug.Log("[Spork] tutorial check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: there is a dance for everybody a tribe can have, no two alike; each starts over smoothly, stays at its place and
        /// neither sinks into the ground nor (but for the jumps) flies. Pictures 98: every dance at four moments.
        [MenuItem("Spork/Check Dances")]
        public static void CheckDances()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenTribeStage();
            Expect($"there are enough dances ({Dances.Count})", Dances.Count >= Village.MaxMembers && Dances.Names.Distinct().Count() == Dances.Count);
            string Trace(int d) => string.Join(" ", Enumerable.Range(0, 32).Select(i => { var p = Dances.At(d, i * 0.25f + 0.1f); return p.shift.ToString("0.0") + p.turn.ToString("0"); }));
            Expect("no two are alike", Enumerable.Range(0, Dances.Count).Select(Trace).Distinct().Count() == Dances.Count);
            var b = game.home.members[1].body;
            b.groundAt = null;
            b.walk = 0f;
            b.move = CreatureBody.Together;
            var ground = b.transform.position.y;
            for (int d = 0; d < Dances.Count; d++)
            {
                b.dance = d;
                float lowest = 9f, far = 0f, leap = 0f;
                var was = b.transform.position;
                for (float beat = 0f; beat <= 16f; beat += 0.05f)
                {
                    b.moveTime = beat;
                    b.Animate(0f);
                    float low = b.Skin.GetComponentsInChildren<MeshFilter>().Take(1).SelectMany(f => { var to = f.transform.localToWorldMatrix; return f.sharedMesh.vertices.Where((_, i) => i % 9 == 0).Select(v => to.MultiplyPoint3x4(v).y); }).Min() - ground;
                    lowest = Mathf.Min(lowest, low);
                    var at = b.Torso.position;
                    far = Mathf.Max(far, new Vector2(at.x - b.transform.position.x, at.z - b.transform.position.z).magnitude);
                    if (beat > 0f) leap = Mathf.Max(leap, (at - was).magnitude);
                    was = at;
                }
                Expect($"{Dances.Names[d]}: lowest {lowest:0.00} m, {far:0.0} m from its place, {leap:0.00} m at most in one moment", lowest > -0.12f && far < 0.7f && leap < 0.35f);
            }
            // Every dance at four moments, in rows.
            var cam = game.view.Cam;
            var shots = new[] { 0.5f, 2.9f, 4.7f, 6.6f };
            while (game.home.members.Count < 20) game.Join(game.home, game.home.Chief.body.design, Job.None);
            game.hud.Canvas.enabled = false;
            for (int k = 0; k < shots.Length; k++)
            {
                for (int i = 0; i < 20; i++)
                {
                    var m = game.home.members[i];
                    var p = game.home.at + new Vector3((i % 5 - 2) * 3.4f, 0f, -11f - i / 5 * 3.4f);
                    m.transform.SetPositionAndRotation(OnGround(p), Quaternion.Euler(0f, 215f, 0f));
                    m.body.groundAt = null;
                    m.body.move = CreatureBody.Together;
                    m.body.dance = i;
                    m.body.moveTime = shots[k];
                    m.body.walk = 0f;
                    m.far.Show(true);
                    m.body.Animate(0f);
                }
                var c = game.home.at + new Vector3(0f, 0.3f, -16f);
                cam.transform.position = c + new Vector3(0f, 9f, -14f);
                cam.transform.LookAt(c);
                if (k == 0) Render(cam, Path.Combine(Path.GetFullPath("Logs/previews"), "98a-dances.png"));
                Render(cam, Path.Combine(Path.GetFullPath("Logs/previews"), $"98{(char)('a' + k)}-dances.png"));
            }
            Debug.Log("[Spork] dances check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: footsteps while they walk, a mumble when they are picked or sent and now and then by themselves, poles and planks
        /// for the first half of a building and the straw roof for the second; fainter far off, and never on top of each other.
        [MenuItem("Spork/Check Tribe Sounds")]
        public static void CheckTribeSounds()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenTribeStage();
            game.strangers.peaceful = true;
            // (Nobody comes by sea before it is about their raft.)
            game.strangers.off = true;
            var v = game.home;
            var s = game.sounds;
            const float dt = 0.05f;
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            foreach (var c in s.grass.Concat(s.poles).Concat(s.straw).Concat(s.mumbles).Concat(s.tinkering.clips).Concat(s.picking.clips).Concat(s.fishing.clips).Concat(s.rafting.clips))
                Expect($"{(c != null ? c.name : "a sound")} is there, with real sound in it", c != null && Loudness(c) > 0.005f);

            // Steps.
            game.view.LookAt(v.at, 14f);
            game.view.Snap();
            foreach (var m in v.members) m.Order(m.Position);
            // (They wait where they were sent only for a while, see Member.StayTime.)
            Run(2f);
            int before = s.footsteps;
            Run(3f);
            Expect("no footsteps when everybody stands still", s.footsteps == before);
            game.orders.picked.AddRange(v.members);
            int words = s.spoken;
            Expect("they can be sent", game.orders.SendTo(v.at + new Vector3(0f, 0f, -12f)));
            Expect("somebody answers when they are sent", s.spoken == words + 1);
            before = s.footsteps;
            Run(3f);
            int steps = s.footsteps - before;
            Expect($"footsteps while they walk, and not too many ({steps} in 3 s)", steps >= 4 && steps <= 3f / TribeSounds.StepGap + 1);

            // Only from close by.

            Expect("the fire crackles, a loop with real sound in it", s.fire.clip != null && s.fire.loop && Loudness(s.fire.clip) > 0.005f && s.fire.volume > 0f && s.fire.volume <= TribeSounds.FireVolume);
            // (A long one, so that it still plays when the camera is gone.)
            s.Betray(v.at);
            var playing = s.speakers.Where(s.Plays).ToList();
            bool heardNear = playing.Count > 0 && playing.All(o => o.source.volume > 0f);
            game.view.LookAt(v.at, TribeCamera.StartDistance);
            game.view.Snap();
            game.Step(dt);
            Expect("what still plays fades as the camera goes away, and so does the fire", heardNear && s.speakers.Any(s.Plays) && s.speakers.Where(s.Plays).All(o => o.source.volume == 0f) && s.fire.volume == 0f);
            // (Far enough that nobody is under the camera either.)
            game.view.LookAt(v.at, 50f);
            game.view.Snap();
            foreach (var m in v.members) m.Order(v.at + (m.Position - v.at).normalized * 5f);
            before = s.footsteps;
            Run(2f);
            Expect("no footsteps from further off", s.footsteps == before);
            var wild = game.prey[0];
            game.view.LookAt(wild.Position, 10f);
            game.view.Snap();
            before = s.footsteps;
            wild.Order(wild.Position + new Vector3(3f, 0f, 3f));
            Run(2f);
            Expect("other creatures can be heard walking too", s.footsteps > before);

            // Voices.
            Run(4f);
            words = s.spoken;
            var one = v.members.First(m => !m.chief);
            game.view.LookAt(one.Position, 14f);
            game.view.Snap();
            game.Step(dt);
            words = s.spoken;
            game.orders.Click(game.view.Cam.WorldToScreenPoint(one.Middle));
            Expect("somebody speaks when you click it", game.orders.picked.Count == 1 && s.spoken == words + 1);
            game.orders.SendTo(one.Position + Vector3.right * 3f);
            Expect("but two never talk at once", s.spoken == words + 1);
            var used = new System.Collections.Generic.HashSet<AudioClip>();
            bool twice = false;
            AudioClip last = null;
            for (int i = 0; i < 60; i++)
            {
                for (float t = 0f; t < 4f; t += 0.5f) s.Step(0.5f);
                words = s.spoken;
                last = s.said;
                s.Speak(one);
                if (s.spoken == words) continue;
                used.Add(s.said);
                twice |= s.said == last;
            }
            Expect($"all four mumbles are used ({used.Count})", used.Count == 4);
            Expect("never the same one twice running", !twice);
            Expect("everybody's voice is a bit different, and the chief's is the lowest", v.members.Select(TribeSounds.VoiceOf).Distinct().Count() == v.members.Count && v.members.Where(m => !m.chief).All(m => TribeSounds.VoiceOf(m) > TribeSounds.VoiceOf(v.Chief)));
            game.orders.Drop();
            foreach (var m in v.members) if (!m.chief) m.Return();
            foreach (var m in v.members) m.state = Member.State.Working;
            game.view.LookAt(v.at, 12f);
            game.view.Snap();
            words = s.spoken;
            Run(60f);
            int chats = s.spoken - words;
            Expect($"they mumble to themselves now and then ({chats} times in a minute)", chats >= 2 && chats <= 7);

            // Building.
            v.Put(Good.Wood, 40);
            var at = RoomFor(game, BuildingKind.Hut).Value;
            var hut = game.buildings.Put(BuildingKind.Hut, at, at, 0f);
            game.view.LookAt(at, 14f);
            game.view.Snap();
            game.Step(dt);
            int p0 = s.polesPlayed, r0 = s.strawPlayed;
            game.buildings.Raise(hut, dt);
            Expect("poles and planks as soon as the building starts", s.polesPlayed == p0 + 1 && s.strawPlayed == r0);
            float first = 0f;
            while (hut.progress < 0.499f) { s.Step(dt); game.buildings.Raise(hut, dt); first += dt; }
            int p1 = s.polesPlayed;
            Expect($"only those in the first half, in rounds ({p1 - p0} in {first:0} s)", s.strawPlayed == r0 && p1 - p0 >= 2 && p1 - p0 <= 4);
            while (!hut.Done) { s.Step(dt); game.buildings.Raise(hut, dt); }
            Expect($"only the straw roof in the second half ({s.strawPlayed - r0} times)", s.polesPlayed == p1 && s.strawPlayed - r0 >= 2 && s.strawPlayed - r0 <= 4);
            int all = s.polesPlayed + s.strawPlayed;
            for (int i = 0; i < 200; i++) s.Step(dt);
            Expect("then it is quiet", s.polesPlayed + s.strawPlayed == all);

            // At work: each has its own sound, from the start of the work, and only while somebody is at it.
            var works = new[] { s.tinkering, s.picking, s.fishing, s.rafting };
            int Others(TribeSounds.Round r) => works.Where(o => o != r).Sum(o => o.played);
            RaiseHuts(game, BuildingKind.Fishing);
            v.Put(Good.Wood, 20);
            v.Put(Good.Fruit, 20);
            RaiseStone(game);
            Expect("two things are laid on the thinking stone", v.stone.Begin(Thing.Wood, Thing.Fruit));
            game.Step(dt);
            // (Only this one works, so that nobody else is heard.)
            foreach (var m in v.members) if (m != one) m.Order(m.Position);
            foreach (var (work, r, name) in new[] { (Work.Think, s.tinkering, "sawing and hammering at the thinking stone"), (Work.Fruit, s.picking, "rustling when somebody picks"), (Work.Fish, s.fishing, "the spear when somebody fishes") })
            {
                var site = game.sites.Nearest(work, one, out var spot);
                Expect($"there is a place to {site?.work}", site != null);
                if (site == null) continue;
                one.OrderWork(site, spot);
                game.view.LookAt(site.At, 14f);
                game.view.Snap();
                int was = r.played;
                float on = 0f;
                for (float t = 0f; t < 60f && one.site == site && one.task != Member.Task.Doing; t += dt) { HoldOthers(); game.Step(dt); }
                Expect($"{name}: not on the way there", r.played == was);
                int others = Others(r);
                while (one.site == site && on < 60f) { HoldOthers(); game.Step(dt); on += dt; if (on < dt * 2.5f) Expect($"{name}: as soon as it starts", r.played == was + 1); }
                float round = r.clips.Average(c => c.length) + r.pause;
                Expect($"{name}: in rounds ({r.played - was} in {on:0.0} s), and nothing else", r.played - was >= Mathf.FloorToInt(on / round) && r.played - was <= Mathf.CeilToInt(on / round) + 1 && Others(r) == others);
                was = r.played;
                one.Order(one.Position);
                for (float t = 0f; t < 4f; t += dt) { HoldOthers(); game.Step(dt); }
                Expect($"{name}: quiet afterwards", r.played == was);
            }
            void HoldOthers() { foreach (var m in v.members) if (m != one && m.site != null) m.Order(m.Position); }

            // A raft on the sea.
            game.strangers.off = false;
            game.strangers.clock = Strangers.FirstRaft;
            HoldOthers();
            game.Step(dt);
            var sailing = game.strangers.tribes.First(t => t.Standing == Standing.Sailing);
            game.view.LookAt(sailing.landing, 10f);
            game.view.Snap();
            int laps = s.rafting.played;
            for (float t = 0f; t < Strangers.SailTime && sailing.Standing == Standing.Sailing; t += dt) game.Step(dt);
            Expect($"water laps under a raft that comes to the island ({s.rafting.played - laps} times)", s.rafting.played - laps >= 1 && s.rafting.played - laps <= 5);
            Run(1f);
            laps = s.rafting.played;
            Run(6f);
            Expect("and no more once it has landed", s.rafting.played == laps);

            // Far off.
            game.view.LookAt(at, 10f);
            game.view.Snap();
            game.Step(dt);
            float near = s.Hear(at);
            game.view.LookAt(at, TribeCamera.MaxDistance);
            game.view.Snap();
            game.Step(dt);
            Expect($"fainter the farther you are ({near:0.00} near, {s.Hear(at):0.00} from high up)", near > 0.7f && s.Hear(at) == 0f);
            Debug.Log("[Spork] tribe sounds check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: a click on the fire brings everybody who can into a ring, they dance in step and go round; it ends by itself, by
        /// a second click and when there is trouble; whoever is sent away leaves; afterwards they work again. Pictures 97.
        [MenuItem("Spork/Check Fire Party")]
        public static void CheckFireParty()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            foreach (int island in new[] { 0, 7717 })
            {
                var game = OpenTribeStage(island);
                game.strangers.peaceful = true;
                var v = game.home;
                var party = game.party;
                void Run(float secs) { for (float s = 0f; s < secs; s += 0.05f) game.Step(0.05f); }
                while (v.members.Count < 12) game.Join(v, v.Chief.body.design, Job.Gatherer);
                // Out and about first, some of them carrying things.
                Run(20f);
                game.view.LookAt(v.at, 24f);
                game.view.Snap();
                game.Step(0.05f);
                var fire = (Vector2)game.view.Cam.WorldToScreenPoint(v.at + Vector3.up * 0.8f);
                Expect($"island {island}: the fire can be clicked, the grass beside it can't", game.orders.OnFire(fire) && !game.orders.OnFire(fire + new Vector2(game.view.Cam.pixelHeight * 0.2f, 0f)));
                game.orders.PickBox(new Rect(0f, 0f, 9999f, 9999f));
                game.orders.Click(fire);
                party.first = Dances.Backslide;
                Expect("a click starts the dance, for all of them, and nobody is picked any more", party.On && party.Dancers == v.members.Count && game.orders.picked.Count == 0);
                Run(FireParty.WaitFor + 0.3f);
                Expect("they don't wait for ever", party.Danced > 0f);
                Run(8f);
                foreach (var m in v.members.Where(m => !m.InRing)) Debug.Log($"[Spork] late: {m.job} {FlatGap(m.Position, v.at):0.0} from the fire, {FlatGap(m.Position, party.Place(m)):0.0} from its place, {m.state}, walking {m.Walking}");
                int there = v.members.Count(m => m.InRing);
                Expect($"then all are in the ring ({there} of {v.members.Count})", there == v.members.Count);
                Expect("and all dance on the same beat", v.members.All(m => m.Dancing && Mathf.Abs(m.body.moveTime - party.Beat) < 0.2f));
                Expect("each a dance of its own", v.members.Select(m => m.body.dance).Distinct().Count() == v.members.Count);
                Expect("the song is Dancing embers, a loop of 16 s with real sound in it", party.music.clip != null && party.music.clip.name == "Tune Dancing embers" && Mathf.Abs(party.music.clip.length - 16f) < 0.01f && party.music.source.loop && Loudness(party.music.clip) > 0.02f);
                party.music.Step(0.1f);
                Expect("it plays while they dance", party.music.wanted && party.music.source.volume > 0f);
                float gap = v.members.Min(a => v.members.Where(b => b != a).Min(b => FlatGap(a.Position, b.Position)));
                Expect($"nobody stands in the fire or in somebody else ({gap:0.0} m apart)", gap > 0.9f && v.members.All(m => FlatGap(m.Position, v.at) > 3.4f && FlatGap(m.Position, v.at) < 7.5f));
                while (party.Circling != 0 && party.On) game.Step(0.05f);
                Run(1f);
                Expect("on the spot they look at the fire", v.members.Count(m => Vector3.Angle(m.transform.forward, new Vector3(v.at.x - m.Position.x, 0f, v.at.z - m.Position.z)) < 25f) >= v.members.Count - 1);
                if (island == 0) TribeShot(game, "97a-dance.png");
                while (party.Circling == 0 && party.On) game.Step(0.05f);
                var before = v.members.Select(m => m.Position).ToList();
                Run(3f);
                Expect("then the ring goes round", party.On && v.members.Select((m, i) => FlatGap(m.Position, before[i])).Min() > 1.5f);
                if (island == 0) TribeShot(game, "97b-dance-round.png");
                var slider = v.members.First(m => party.DanceOf(m) == Dances.Backslide);
                float Ahead(Member m, Vector3 from) { var d = m.Position - from; d.y = 0f; return Vector3.Dot(d.normalized, m.transform.forward); }
                foreach (var (way, circling) in new[] { ("round to the right", -1), ("round to the left", 1) })
                {
                    while (party.Circling != circling && party.On) game.Step(0.05f);
                    // (They need a moment to turn.)
                    if (way == "round to the left") Run(1f);
                    before = v.members.Select(m => m.Position).ToList();
                    game.Step(0.05f);
                    Expect($"{way}: the backslider goes backwards ({Ahead(slider, before[v.members.IndexOf(slider)]):0.00}), all others forwards", party.On && v.members.Select((m, i) => m == slider ? Ahead(m, before[i]) < -0.8f : Ahead(m, before[i]) > 0.8f).All(ok => ok) && slider.body.carried);
                }

                var away = v.members.First(m => !m.chief);
                game.orders.picked.Add(away);
                game.orders.SendTo(v.at + new Vector3(0f, 0f, -14f));
                Run(2f);
                Expect("whoever is sent away leaves the ring", party.On && !party.Has(away) && !away.Dancing && party.Dancers == v.members.Count - 1);
                game.orders.Click(fire);
                Run(0.2f);
                party.music.Step(2f);
                Expect("and the song goes with them", !party.music.wanted && party.music.source.volume == 0f);
                Expect("nobody is left tipped over or squashed", v.members.All(m => m.body.Torso.localScale == Vector3.one && Quaternion.Angle(m.body.Torso.localRotation, Quaternion.identity) < 1f));
                Expect("another click stops it", !party.On && !v.members.Any(m => m.Dancing || m.InRing));
                Run(8f);
                Expect("they go back to work, and the chief stays", v.members.Count(m => m.task != Member.Task.None || m.Walking) >= 4 && v.Chief.state == Member.State.Ordered);

                party.Click();
                Run(FireParty.WaitFor + FireParty.Lasts + 1f);
                Expect("it ends by itself", !party.On);
                party.Click();
                Run(1f);
                game.strangers.peaceful = false;
                game.strangers.LevelUp();
                for (float s = 0f; s < 120f && !game.strangers.tribes.Exists(t => t.Here); s += 0.1f) game.strangers.Step(0.1f);
                // (Until they are off their raft and have settled in.)
                bool Able(StrangerTribe t) => t.CanBeAttacked && t.village.members.Count(m => !m.chief && m.CanFight && m.state == Member.State.Working) >= 2;
                for (float s = 0f; s < 90f && !game.strangers.tribes.Exists(Able); s += 0.1f) game.Step(0.1f);
                party.Stop();
                party.Click();
                Expect("they can dance again", party.On);
                bool raid = game.strangers.tribes.Exists(game.strangers.StartRaid);
                if (!raid) Debug.Log("[Spork] late: " + string.Join(", ", game.strangers.tribes.Select(t => t.Name + " " + t.Standing + " " + (t.village != null ? string.Join(" ", t.village.members.Select(m => m.state + (m.CanFight ? "" : "-"))) : ""))));
                Run(0.1f);
                Expect("a raid ends it, and there is none until it is over", raid && !party.On);
                party.Click();
                Expect("(it says why)", !party.On && game.hud.toastText.text.Contains("no time"));
            }
            Island.Use(0);
            Debug.Log("[Spork] fire party check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

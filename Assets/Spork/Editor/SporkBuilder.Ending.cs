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
    /// The check and the pictures of the tribe stage's three endings.
    public static partial class SporkBuilder
    {
        /// A village of a good size, with some of every job.
        static void BigVillage(TribeStageGame game, int people = 14)
        {
            var v = game.home;
            for (int i = 0; i < 3; i++) if (RoomFor(game, BuildingKind.Hut) is Vector3 at) v.Finished(game.buildings.Put(BuildingKind.Hut, at, at, 1f), false);
            var jobs = new[] { Job.Guard, Job.Gatherer, Job.Hunter, Job.Guard, Job.Builder };
            while (v.members.Count < people) game.Join(v, v.members[0].body.design, jobs[v.members.Count % jobs.Length]);
        }

        /// Check: no ending while a tribe isn't settled or something is going on; each way of settling them gives its own ending,
        /// by itself, after a pause; who dances, marches and watches, that they stand on dry free ground and move; the fires that
        /// are out; the camera ends up over the whole island; the card, Main menu and Keep playing; everybody is back where they
        /// were; saving, loading and skipping; and it comes only once.
        [MenuItem("Spork/Check Tribe Ending")]
        public static void CheckTribeEnding()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 15f;
            var made = TribeLibrary.All.ToList();
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                TribeLibrary.UseForNow(TribeLibrary.StandIns());
                foreach (TribeEnding.Kind kind in System.Enum.GetValues(typeof(TribeEnding.Kind)))
                {
                    var game = OpenTribeStage();
                    var end = game.ending;
                    var v = game.home;
                    var cam = game.view.Cam;
                    string name = TribeEnding.TitleOf(kind);
                    BigVillage(game);
                    game.strangers.peaceful = true;
                    game.wild.next = 1e6f;
                    void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
                    void Until(System.Func<bool> done, float most) { for (float t = 0f; t < most && !done(); t += dt) game.Step(dt); }
                    game.strangers.SettleAll(kind);
                    var tribes = game.strangers.tribes;
                    Expect($"{name}: all four are settled, and that is the ending for it", tribes.Count == 4 && tribes.All(t => t.Settled && t.village.HasFire && t.huts.Count > 0) && TribeEnding.KindOf(tribes) == kind);

                    // Not yet.
                    int was = tribes[3].standing;
                    tribes[3].standing = (int)Standing.Stranger;
                    Run(TribeEnding.Pause + 3f);
                    Expect($"{name}: nothing happens while one tribe isn't settled", game.mode == TribeStageGame.Mode.Playing && !end.Active);
                    tribes[3].standing = was;
                    Run(TribeEnding.Pause * 0.6f);
                    Expect($"{name}: it doesn't come at once", !end.Active);
                    var places = new Dictionary<Member, Vector3>();
                    AutoSave.On = true;
                    Until(() => { foreach (var m in game.everyone) places[m] = m.Position; return end.Active; }, TribeEnding.Pause);
                    AutoSave.On = false;
                    Expect($"{name}: then it comes by itself, and the game was saved just before", end.Active && end.kind == kind && game.mode == TribeStageGame.Mode.Ending && File.Exists(SaveGame.FilePath) && !SaveGame.Read().tribe.ended);
                    Until(() => end.phase == TribeEnding.Phase.Scene, 3f);
                    Expect($"{name}: only the scene is on the screen, and the clock can't be saved now", !game.hud.Canvas.enabled && end.canvas.enabled && !end.card.gameObject.activeSelf && !game.Save());

                    // Who is there.
                    bool Has(Member m) => end.actors.Exists(a => a.m == m);
                    var friends = tribes.Where(t => t.Standing == Standing.Friend).ToList();
                    var others = tribes.Except(friends).ToList();
                    Expect($"{name}: your whole tribe is in it, and all of every friend's", v.members.All(Has) && friends.All(t => t.village.members.All(Has)) && !others.Any(t => t.village.members.Any(Has)) && end.actors.Select(a => a.m).Distinct().Count() == end.actors.Count);
                    Expect($"{name}: the fires of those who aren't friends are out, the others burn", others.All(t => t.village.burning == 0f && end.Dark(t.village)) && friends.All(t => t.village.burning == 1f && !end.Dark(t.village)));
                    var ringed = end.actors.Where(a => a.ring >= 0).ToList();
                    var hill = end.actors.Where(a => a.onHill).ToList();
                    var march = end.actors.Where(a => a.marches).ToList();
                    bool Dry(Vector3 p) => Island.Depth(p.x, p.z) < 0.1f;
                    bool Free(Vector3 p) => !game.island.InObstacle(p + Vector3.up * 0.1f, 0.2f, out _);
                    if (kind == TribeEnding.Kind.March)
                    {
                        Expect($"{name}: everybody marches, the chief in front, with torches and drums", march.Count == end.actors.Count && march[0].m == v.Chief && end.Count(a => a.name == "drum") >= 2 && end.Count(a => a.name == "burning branch") >= 3);
                        var from = march.ToDictionary(a => a, a => a.m.Position);
                        Run(4f);
                        Expect($"{name}: they get on", march.All(a => Vector3.Distance(from[a], a.m.Position) > TribeEnding.MarchPace * 2.5f));
                        int bad = 0;
                        for (int i = 0; i < 12; i++) { Run(0.5f); bad += march.Count(a => !Dry(a.m.Position) && !game.finder.OnBridge(a.m.Position.x, a.m.Position.z, out _)); }
                        Expect($"{name}: with dry feet ({bad} wet)", bad <= 6);
                        int within = 0;
                        for (int i = 5; i < end.way.Count; i++) if (!Free(end.way[i])) within++;
                        Expect($"{name}: and not through trees, rocks and huts ({within} of {end.way.Count} m)", within == 0);
                        Until(() => end.phase == TribeEnding.Phase.Rise, 40f);
                        Expect($"{name}: and are up on the hilltop at the end, dancing ({march.Count(a => a.m.body.move == CreatureBody.Together)} of {march.Count})", march.All(a => Vector3.Distance(a.m.Position, end.top) < 12f && Mathf.Abs(a.m.Position.y - end.top.y) < 3.5f) && march.Count(a => a.m.body.move == CreatureBody.Together) >= march.Count * 0.8f && end.Dancing);
                    }
                    else
                    {
                        Expect($"{name}: they dance in rings, chiefs in the middle", ringed.Count == end.actors.Count - hill.Count && ringed.Where(a => a.m.chief).All(a => a.ring == 0) && end.Dancing && ringed.All(a => a.m.body.move == CreatureBody.Together));
                        Expect($"{name}: on dry, free and level ground, clear of the huts", ringed.All(a => Dry(a.m.Position) && Free(a.m.Position)) && ringed.Max(a => a.m.Position.y) - ringed.Min(a => a.m.Position.y) < 5f && ringed.All(a => v.buildings.All(b => Vector3.Distance(b.at, a.m.Position) > Buildings.Of(b.kind).radius)));
                        Expect($"{name}: in your own village, round its fire", Vector3.Distance(end.fire, v.at) < 0.5f && v.burning == 0f);
                        bool apart = true;
                        for (int i = 0; i < ringed.Count; i++) for (int k = i + 1; k < ringed.Count; k++) apart &= Vector3.Distance(ringed[i].m.Position, ringed[k].m.Position) > 1.2f;
                        Expect($"{name}: nobody dances on somebody else's toes", apart);
                        Expect($"{name}: no torches along the paths", end.Torches == 0);
                        var from = ringed.ToDictionary(a => a, a => a.m.Position);
                        int bumps = 0;
                        for (int i = 0; i < 12; i++) { Run(0.5f); bumps += ringed.Count(a => !Free(a.m.Position)); }
                        Expect($"{name}: the ring nearest the fire goes round, the others where there is room ({ringed.Count(a => a.goes)} of {ringed.Count} go), and nobody through a hut", ringed.All(a => (Vector3.Distance(from[a], a.m.Position) > 1f) == a.goes) && ringed.Where(a => a.ring == 0).All(a => a.goes) && bumps == 0);
                        if (kind == TribeEnding.Kind.LongNight) Expect($"{name}: guards of yours stand on the hilltop, looking at a dark village", hill.Count >= 2 && hill.All(a => a.m.village == v && !a.m.chief && a.m.job == Job.Guard && Vector3.Distance(a.m.Position, end.top) < 8f && Dry(a.m.Position)
                            && others.Exists(t => Vector3.Angle(a.m.transform.forward, Vector3.ProjectOnPlane(t.at - a.m.Position, Vector3.up)) < 10f)) && game.day.Night == 1f);
                        if (kind == TribeEnding.Kind.LongNight)
                        {
                            Until(() => end.shot == 1 && end.clock > 3f, 20f);
                            var on = cam.WorldToViewportPoint(end.watched);
                            bool clear = on.z > 0f && Mathf.Abs(on.x - 0.5f) < 0.2f && on.y > 0.1f && on.y < 0.9f;
                            for (float k = 0f; k < 0.95f; k += 0.02f)
                            {
                                var p = Vector3.Lerp(cam.transform.position, end.watched + Vector3.up * 2f, k);
                                clear &= Island.Height(p.x, p.z) < p.y;
                            }
                            Expect($"{name}: the guards stand side by side on level ground", hill.Max(a => a.m.Position.y) - hill.Min(a => a.m.Position.y) < 1.5f && hill.All(a => Island.Normal(a.m.Position.x, a.m.Position.z).y > 0.85f));
                            Expect($"{name}: and that village is in the picture, not behind a hill", clear);
                        }
                        else Expect($"{name}: nobody watches from the hill, and it is sunset", hill.Count == 0 && game.day.time > 0.55f && game.day.time < 0.64f);
                        Until(() => end.phase == TribeEnding.Phase.Rise, 40f);
                    }

                    // The whole island, and the card.
                    var before = cam.transform.position;
                    game.Step(dt);
                    Expect($"{name}: the camera rises from where it was, without a jump", (cam.transform.position - before).magnitude < 3f);
                    AutoSave.On = true;
                    Until(() => end.CardShowing, 20f);
                    AutoSave.On = false;
                    // (On a wide screen and on an old square one. The card is over the left third.)
                    bool whole = true;
                    foreach (float aspect in new[] { 16f / 9f, 4f / 3f })
                    {
                    cam.aspect = aspect;
                    game.Step(dt);
                    for (int i = 0; i < 24; i++)
                    {
                        var d = new Vector3(Mathf.Cos(i * 0.2618f), 0f, Mathf.Sin(i * 0.2618f));
                        var p = cam.WorldToViewportPoint(d * Island.CoastAt(d.x, d.z));
                        whole &= p.z > 0f && p.x > 0.34f && p.x < 1f && p.y > 0f && p.y < 1f;
                    }
                    }
                    cam.ResetAspect();
                    Expect($"{name}: until the whole island is in view, beside the card", whole);
                    Expect($"{name}: the card says what it was and what comes next", end.card.gameObject.activeInHierarchy && end.title.text == name && end.words.text == "Your tribe fills the whole island.\nThe war stage comes next." && end.fade.color.a < 0.01f);
                    Expect($"{name}: everybody is back where they were", places.All(p => p.Key.Position == p.Value) && end.actors.Count == 0);
                    var saved = SaveGame.Read();
                    Expect($"{name}: it was saved that it has been seen, with everybody at home", saved.tribe.ended && saved.tribe.members.Count == v.members.Count && Enumerable.Range(0, v.members.Count).All(i => Vector3.Distance(saved.tribe.members[i].at, places[v.members[i]]) < 0.01f));

                    if (kind == TribeEnding.Kind.March)
                    {
                        Spork.Menu.MainMenu.LastLoad = null;
                        end.menuButton.onClick.Invoke();
                        Expect($"{name}: Main menu goes there", Spork.Menu.MainMenu.LastLoad == Spork.Menu.MainMenu.SceneName);
                    }
                    end.goOnButton.onClick.Invoke();
                    Run(2f);
                    Expect($"{name}: Keep playing goes back to the village, in the morning", game.mode == TribeStageGame.Mode.Playing && !end.Active && game.hud.Canvas.enabled && !end.canvas.enabled && game.day.Night == 0f && Vector3.Distance(game.view.focus, v.at) < 2f && cam.farClipPlane < 500f);
                    Expect($"{name}: all the fires burn again and nothing of it is left", v.burning == 1f && tribes.All(t => t.village.burning == 1f && !end.Dark(t.village)) && end.Torches == 0 && !end.Dancing && end.transform.childCount == 1 && game.everyone.All(m => m.Gone || m.gameObject.activeSelf));
                    Run(TribeEnding.Pause + 6f);
                    Expect($"{name}: it comes only once, and they are at work", !end.Active && v.members.Count(m => m.Walking || m.task != Member.Task.None) > 3);

                    // Continued from the save, it isn't there again; and an older one from just before starts it.
                    if (kind != TribeEnding.Kind.LongNight) continue;
                    foreach (bool ended in new[] { true, false })
                    {
                        saved.tribe.ended = ended;
                        SaveGame.Write(saved);
                        var again = Object.FindAnyObjectByType<TribeStageGame>();
                        ReleaseUiInput();
                        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(TribeScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
                        again = Object.FindAnyObjectByType<TribeStageGame>();
                        again.BuildWorld(saved.map);
                        again.LoadSave(SaveGame.Read());
                        again.strangers.peaceful = true;
                        for (float t = 0f; t < TribeEnding.Pause + 3f; t += dt) again.Step(dt);
                        Expect(ended ? "continued after it, the ending doesn't come again" : "continued from just before it, the ending comes", again.ending.Active == !ended);
                        if (ended) continue;
                        for (float t = 0f; t < 2f; t += dt) again.Step(dt);
                        for (float t = 0f; t < Spork.UI.HoldToSkip.Hold + 0.2f; t += dt) again.ending.Step(dt, true);
                        Expect("holding a key skips to the card", again.ending.CardShowing && again.ending.card.gameObject.activeSelf && again.view.Cam.transform.position.y > 400f);
                    }
                }

                // The test words, with no strangers there yet.
                var test = OpenTribeStage();
                foreach (char c in TribeStageGame.EndingCodes[0]) test.TypeForCheck(c);
                for (float t = 0f; t < 3f; t += dt) test.Step(dt);
                Expect("the test word starts it from nothing", test.ending.Active && test.ending.kind == TribeEnding.Kind.Gathering && test.ending.actors.Count >= 5 + 20);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; TribeLibrary.UseForNow(made); Island.Use(0); }
            Debug.Log("[Spork] tribe ending check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of every part of the three endings (99a to 99m).
        public static void RenderEndingPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            const float dt = 1f / 15f;
            float shadows = -1f;
            var made = TribeLibrary.All.ToList();
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                TribeLibrary.UseForNow(TribeLibrary.StandIns());
                char letter = 'a';
                foreach (TribeEnding.Kind kind in System.Enum.GetValues(typeof(TribeEnding.Kind)))
                {
                    var game = OpenTribeStage();
                    if (shadows < 0f) shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
                    BigVillage(game);
                    game.strangers.peaceful = true;
                    var cam = game.view.Cam;
                    game.strangers.SettleAll(kind);
                    game.ending.Begin(kind, true);
                    void Shot(string what)
                    {
                        Spork.UI.UiKit.CaptureWith(game.ending.canvas, cam);
                        Canvas.ForceUpdateCanvases();
                        string file = Path.Combine(outDir, $"99{letter++}-{kind.ToString().ToLowerInvariant()}-{what}.png");
                        Render(cam, file);
                        Render(cam, file);
                        game.ending.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    }
                    int shot = -1;
                    float next = 0f;
                    for (float t = 0f; t < 60f && !game.ending.CardShowing; t += dt)
                    {
                        game.Step(dt);
                        var e = game.ending;
                        if (e.phase == TribeEnding.Phase.Scene && e.shot != shot) { shot = e.shot; next = 3f; }
                        if (e.phase == TribeEnding.Phase.Scene && next > 0f && e.clock >= next) { Shot("shot" + shot); next = e.kind == TribeEnding.Kind.March && shot == 2 && next < 5f ? 11f : 0f; }
                        if (e.phase == TribeEnding.Phase.Rise && shot != 99) { shot = 99; next = 4f; }
                        if (e.phase == TribeEnding.Phase.Rise && next > 0f && e.clock >= next) { Shot("rise"); next = 0f; }
                    }
                    game.Step(dt);
                    Shot("card");
                }
            }
            finally { if (shadows > 0f) TribeStageGame.SetShadows(shadows); SaveGame.pathOverride = null; TribeLibrary.UseForNow(made); Island.Use(0); }
        }
    }
}

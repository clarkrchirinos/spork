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
    /// The first lessons outside: their check and their pictures.
    public static partial class SporkBuilder
    {
        [MenuItem("Spork/Check War Lessons")]
        public static void CheckWarLessons()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = true;
                Random.InitState(4);
                StageHandoff.StoreWar(WithFirstGun(0), false);
                var war = StartStage<WarStageGame>(WarScenePath);
                PassStory(war);
                var p = war.player;
                var l = war.hud.lessons;
                bool Tips() => war.hud.tips.Any(t => t.text.gameObject.activeInHierarchy);
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Next(string what, WarLessons.Lesson to)
                {
                    war.Step(dt);
                    bool cheers = l.Cheering && l.Title == "Well done!";
                    p.LetGo();
                    Run(WarLessons.Cheer + 0.1f);
                    Expect($"{what}: well done, then \"{l.Title}\"", cheers && l.At == to);
                }
                war.Step(dt);
                Expect($"after the story the lessons begin: {l.Words}", l.On && l.Showing && l.At == WarLessons.Lesson.Walk && l.Words.Contains("W A S D"));
                Expect("one card and nothing else: no other keys, no news", !Tips() && war.hud.events.Showing == 0);
                Run(2f);
                Expect("it waits for you", l.At == WarLessons.Lesson.Walk && !l.Cheering);
                for (float t = 0f; t < 6f && !l.Cheering; t += dt) { p.move = Vector2.up; p.yaw += 30f * dt; war.Step(dt); }
                Next("you walk", WarLessons.Lesson.Shoot);
                Expect("an arrow points at a target", l.Pointing);
                Run(1f);
                var target = war.Targets.Where(x => x.Up && Soldier.Clear(war, p.Eye, x.Middle)).OrderBy(x => (x.Middle - p.Eye).sqrMagnitude).FirstOrDefault() ?? war.Targets[0];
                target.Hit(10f, p.Eye, target.Middle);
                war.shooting.left--;
                Next("you hit one", WarLessons.Lesson.Reload);
                Expect("the arrow is gone", !l.Pointing);
                p.reloadPressed = true;
                Next("you load", WarLessons.Lesson.Punch);
                p.punchPressed = true;
                Next("you punch", WarLessons.Lesson.Hide);
                p.hidePressed = true;
                Run(0.5f);
                Expect("gun away: it says how to get it back", p.gunAway && l.At == WarLessons.Lesson.Hide && l.Words.Contains("again") && !l.Cheering);
                war.Save();
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                (p, l) = (war.player, war.hud.lessons);
                war.Step(dt);
                Expect("Continue: it goes on where you were", l.On && l.At == WarLessons.Lesson.Hide);
                p.gunAway = true;
                war.Step(dt);
                p.gunAway = false;
                Next("gun back", WarLessons.Lesson.Map);
                war.OpenMap();
                war.map.Close();
                Next("you looked at the map", WarLessons.Lesson.Ready);
                Run(WarLessons.ReadyFor + 0.3f);
                Expect("then it is over, and the news about your island comes", !l.On && !l.Showing && war.data.war.lesson == 0 && war.hud.events.Last.Contains(war.data.war.town.tribe.name));
                war.Save();
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                war.Step(dt);
                Expect("Continue: it is told only once", !war.hud.lessons.On);

                // ---------- In a fight, and skipped ----------
                (p, l) = (war.player, war.hud.lessons);
                l.Begin();
                war.Step(dt);
                Expect("it can be told again", l.On && l.Showing);
                var camp = war.camps.all[0];
                camp.soldiers[0].Alarm(p.transform.position);
                Run(0.2f);
                Expect("in a fight the card is away", war.camps.Fighting && l.On && !l.Showing);
                war.camps.Again();
                Run(0.2f);
                Expect("and afterwards it is back", l.Showing);
                p.skipPressed = true;
                war.Step(dt);
                war.Step(dt);
                Expect("Enter skips it all", !l.On && !l.Showing && Tips());
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] war lessons check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the lessons (114a and on).
        public static void RenderLessonsPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "114*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                int n = 0;
                WarStageGame war = null;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { war.player.health = 100f; war.Step(dt); } }
                void Shoot(string what)
                {
                    UiKit.CaptureWith(war.hud.canvas, war.cam);
                    Canvas.ForceUpdateCanvases();
                    war.hud.Step(0f);
                    string file = Path.Combine(outDir, $"114{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    war.hud.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                Random.InitState(5);
                StageHandoff.StoreWar(WithFirstGun(0), true);
                war = StartStage<WarStageGame>(WarScenePath);
                PassStory(war);
                for (int i = 0; i < WarLessons.Count; i++)
                {
                    if (i == 2) war.shooting.left--;
                    war.hud.lessons.Begin(i);
                    Run(0.7f);
                    Shoot("lesson-" + war.hud.lessons.At);
                }
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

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
    /// The sailing story after the first gun, the islands on the horizon and the birds: their check and their pictures.
    public static partial class SporkBuilder
    {
        /// The story after the first gun is not what this is about.
        static void PassStory(WarStageGame war) { if (war.story != null) war.story.Finish(); }

        static SaveData WithFirstGun(int map)
        {
            var d = WarStageGame.OnItsOwn(map);
            d.war.discovered = true;
            d.war.story = true;
            d.war.GunOf(GunType.Pistol);
            d.war.guns[0] = GunDesign.Ready(GunType.Pistol, TribeColours.All[d.war.colour]);
            return d;
        }

        [MenuItem("Spork/Check Story")]
        public static void CheckStory()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(4);
                // From the maker into the story.
                AutoSave.On = true;
                var data = WarStageGame.OnItsOwn(0);
                data.war.discovered = true;
                StageHandoff.StoreWar(data, false);
                var war = StartStage<WarStageGame>(WarScenePath);
                war.data.war.guns[0] = GunDesign.Ready(GunType.Pistol, war.Colour);
                war.maker.Choose(GunType.Pistol);
                war.maker.Finish();
                Expect("after the first gun the story is told", war.story != null && !war.Walking && !war.Making && war.story.figures.Count == 5);
                for (float t = 0f; t < 3f; t += dt) war.story.Step(dt, false);
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("closed in the middle of it, it begins again", war.story != null && !war.Walking && war.story.clock < 0.1f);

                var s = war.story;
                Vector3 On(Vector3 p) => war.cam.WorldToViewportPoint(p);
                bool Seen(Vector3 p) { var v = On(p); return v.z > 0f && v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 0.98f; }
                Vector3 Head(int i) => s.figures[i].root.position + Vector3.up * 1.4f;
                void Until(float at) { while (war.story != null && s.clock < at) { s.Step(dt, false); war.Tidy(dt); } }
                Until(3f);
                Expect("it begins with you on your island, and boats that leave: " + s.words.text, Seen(Head(0)) && s.boats.All(b => b.gameObject.activeSelf) && s.words.text.Contains("Long ago"));
                Until(8.6f);
                Expect("they reach the three islands, and all of them can be seen", Enumerable.Range(0, 5).All(i => Seen(Head(i))));
                float a = war.day.time, turns = 0f;
                while (s.clock < SailingStory.News) { s.Step(dt, false); turns += Mathf.Repeat(war.day.time - a, 1f); a = war.day.time; }
                Expect($"the days go by ({turns:0.0}), and the boats and their lines are gone", turns > 2.3f && s.boats.All(b => !b.gameObject.activeSelf));
                Until(17f);
                Expect("your gun goes out to all three", s.news.All(b => b.gameObject.activeSelf) && s.words.text.Contains("picture of your gun"));
                float up2 = 0f, up3 = 0f;
                Until(22f);
                while (s.clock < 24f) { s.Step(dt, false); up2 = Mathf.Max(up2, s.figures[2].hop); up3 = Mathf.Max(up3, s.figures[3].hop); }
                Expect("two of them jump for joy, in view: " + s.words.text, up2 > 0.4f && up3 > 0.4f && s.figures[1].hop == 0f && Seen(Head(2)) && Seen(Head(3)));
                float turn1 = 0f, turn4 = 0f;
                Until(28f);
                while (s.clock < 30f) { s.Step(dt, false); turn1 = Mathf.Max(turn1, Mathf.Abs(s.figures[1].turn)); turn4 = Mathf.Max(turn4, Mathf.Abs(s.figures[4].turn)); }
                Expect("two shake their heads, in view: " + s.words.text, turn1 > 20f && turn4 > 20f && Seen(Head(1)) && Seen(Head(4)));
                Until(99f);
                Expect("then you are outside, in the morning", war.story == null && war.Walking && war.day.time < 0.1f && Vector3.Distance(war.cam.transform.position, war.player.Eye) < 0.1f);
                war.Step(dt);
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("it is told only once", war.story == null && war.Walking);
                StageHandoff.StoreWar(WithFirstGun(0), true);
                war = StartStage<WarStageGame>(WarScenePath);
                s = war.story;
                s.Step(dt, false);
                for (float t = 0f; t < 1.3f && war.story != null; t += dt) s.Step(dt, true);
                Expect("holding a key skips it", war.story == null && war.Walking);

                // ---------- The horizon and the birds ----------
                foreach (int map in new[] { 0, 12345, 777 })
                {
                    war = OpenOutside(null, map);
                    var far = war.transform.Find("far lands");
                    var ways = Enumerable.Range(0, far.childCount).Select(i => far.GetChild(i).position).ToList();
                    float least = 999f;
                    for (int i = 0; i < 3; i++) for (int k = 0; k < i; k++) least = Mathf.Min(least, Vector3.Angle(ways[i], ways[k]));
                    Expect($"island {map}: three islands on the horizon, {least:0} degrees apart or more, and this one is still in use", far.childCount == 3 && least > 28f && Island.Map == map);
                }
                var p = war.player;
                for (float t = 0f; t < 4f; t += dt) war.Step(dt);
                float low = 99f;
                for (float t = 0f; t < 10f; t += dt) { war.Step(dt); foreach (var b in war.gulls.birds) low = Mathf.Min(low, b.root.position.y - Mathf.Max(0f, Island.Height(b.root.position.x, b.root.position.z))); }
                Expect($"the birds stay high above the ground ({low:0.0} m)", low > 6f);
                float Mid() => war.gulls.birds.Where(b => (b.root.position - p.transform.position).magnitude < 60f).Select(b => b.scared).DefaultIfEmpty(0f).Max();
                bool calm = Mid() == 0f;
                p.shootPressed = true;
                war.Step(dt);
                war.Step(dt);
                Expect("a shot frightens those near you", calm && Mid() > 0.5f);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 600; i++) war.gulls.Step(dt);
                Expect($"they cost little ({watch.Elapsed.TotalMilliseconds / 600:0.000} ms)", watch.Elapsed.TotalMilliseconds / 600 < 0.5);

                // ---------- Your shots on the screen ----------
                int Light() => war.hud.rounds.Count(r => r.gameObject.activeSelf && r.color.a > 0.8f);
                for (float t = 0f; t < 1f; t += dt) war.Step(dt);
                Expect($"one mark for each shot left ({Light()} of {war.shooting.n.shots})", Light() == war.shooting.left && war.hud.rounds.Count(r => r.gameObject.activeSelf) == war.shooting.n.shots);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] story check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the story, then of the horizon, the birds and the gun (109a and on).
        public static void RenderStoryPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "109*.png")) File.Delete(f);
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(5);
                StageHandoff.StoreWar(WithFirstGun(0), true);
                var war = StartStage<WarStageGame>(WarScenePath);
                int n = 0;
                void Shoot(string what, Canvas c)
                {
                    UiKit.CaptureWith(c, war.cam);
                    Canvas.ForceUpdateCanvases();
                    string file = Path.Combine(outDir, $"109{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    c.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                var s = war.story;
                foreach (float at in new[] { 2.8f, 6.4f, 9.6f, 17f, 22.6f, 28.8f, 33.2f })
                {
                    while (s.clock < at) { s.Step(dt, false); war.Tidy(dt); }
                    Shoot("story-" + Mathf.RoundToInt(at), s.canvas);
                }
                war = OpenOutside();
                var p = war.player;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { p.health = 100f; war.Step(dt); } }
                Run(3f);
                var sight = war.transform.Find("far lands").GetChild(1).position;
                var shore = Boat.Beaches(war).OrderBy(q => Vector3.Angle(q, sight)).First();
                p.Stand(shore, Quaternion.LookRotation(Vector3.ProjectOnPlane(sight - shore, Vector3.up)).eulerAngles.y);
                p.pitch = -4f;
                Run(0.6f);
                Shoot("horizon", war.hud.canvas);
                var b = war.gulls.birds[0].root.position;
                LookAt(war, b);
                war.Step(0.001f);
                Shoot("birds", war.hud.canvas);
                p.Stand(war.startAt, war.startFacing);
                p.shootPressed = true;
                Run(1.2f);
                Shoot("gun", war.hud.canvas);
                war.day.time = 0.76f;
                p.Stand(shore, Quaternion.LookRotation(Vector3.ProjectOnPlane(sight - shore, Vector3.up)).eulerAngles.y);
                p.pitch = -4f;
                Run(0.3f);
                Shoot("night", war.hud.canvas);
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

using System.Collections.Generic;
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
    public static partial class SporkBuilder
    {
        /// A game in which all the towns are settled, but the end hasn't been seen: this many of the two that can be friends are.
        static SaveData AllWon(int friends, int map = 0)
        {
            var d = WarStageGame.OnItsOwn(map);
            d.war = OpenOutside(null, map).data.war;
            d.war.town.state = friends > 0 ? 1 : 2;
            for (int i = 1; i < Isles.Many; i++) d.war.TownOf(i).state = i == Kin.Walls && friends > 1 ? 1 : 2;
            return d;
        }

        /// Check: how the war stage ends. Only at home, when all four are settled and it is calm; the rafts come, guns are laid
        /// down, flags go up or they are glad, the dance, the map and its card; skipping; and you can go on from there.
        [MenuItem("Spork/Check Homecoming")]
        public static void CheckHomecoming()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                Random.InitState(2);
                var d = AllWon(2);
                d.war.isles[2].town.state = 0;
                var war = OpenOutside(null, 0, d);
                void Run(float secs) { for (float t = 0f; t < secs && war.story == null; t += dt) { war.player.health = 100f; war.Step(dt); } }
                Run(12f);
                Expect("it doesn't end while one town isn't settled", war.story == null);
                d = AllWon(2);
                d.war.at = 1;
                war = OpenOutside(null, 0, d);
                Run(12f);
                Expect("nor on another island", war.story == null && war.Overseas);

                foreach (var (friends, map) in new[] { (2, 0), (1, 12345), (0, 777) })
                {
                    AutoSave.On = true;
                    d = AllWon(friends, map);
                    d.war.discovered = true;
                    StageHandoff.StoreWar(d, false);
                    war = StartStage<WarStageGame>(WarScenePath);
                    string what = $"{friends} friends";
                    Run(4f);
                    bool early = war.story != null;
                    Vector3 stood = war.player.transform.position;
                    Run(8f);
                    var s = war.story;
                    Expect($"{what}: home and calm, it begins after a while", !early && s != null && s.ending && !war.hud.canvas.enabled && !war.data.war.ended);
                    if (s == null) continue;
                    bool Seen(Vector3 p) { var v = war.cam.WorldToViewportPoint(p); return v.z > 0f && v.x > 0.02f && v.x < 0.98f && v.y > 0.1f && v.y < 0.92f; }
                    bool There(SailingStory.Figure f) => f.root.gameObject.activeInHierarchy && Seen(f.root.position + Vector3.up * 1.1f);
                    void To(SailingStory.Shot shot, float after) { while (s.clock < SailingStory.At(shot) + after && !s.CardShowing) { war.Step(dt); } }
                    var names = war.data.war.isles.Select(i => i.tribe.name).Append(war.data.war.town.tribe.name).ToList();
                    To(SailingStory.Shot.Return, 0.5f);
                    float Far() => s.homeRafts.Average(r => Flat(r.position - s.sets[0].shore).magnitude);
                    float was = Far();
                    To(SailingStory.Shot.Return, 4.6f);
                    Expect($"{what}: rafts come in ({was:0} m, then {Far():0} m off), you wait for them: {s.words.text}", Far() < was - 14f && s.homeRafts.All(r => Island.Depth(r.position.x, r.position.z) > 0f) && s.homeRafts.Count(r => Seen(r.position + Vector3.up * 2f)) >= 3 && There(s.you) && s.guests.Count(There) >= 6);
                    foreach (var (shot, i) in new[] { (SailingStory.Shot.GunsEnd, 2), (SailingStory.Shot.BestEnd, 3), (SailingStory.Shot.WallsEnd, 1), (SailingStory.Shot.VillageEnd, 4) })
                    {
                        To(shot, 0.35f);
                        var all = s.years[i].Concat(s.crowd[i]).ToList();
                        bool held = all.All(f => f.gun == null || f.gun.IsChildOf(f.root));
                        To(shot, 3.1f);
                        bool lies = all.All(f => f.gun == null || !f.gun.IsChildOf(f.root) && f.gun.position.y - Mathf.Max(0f, Island.Height(f.gun.position.x, f.gun.position.z)) < 0.2f);
                        bool peace = s.Friends(i);
                        var flag = s.sets[i].root.Find("your flag");
                        Expect($"{what}: {s.words.text}", s.words.text.Contains(names[i - 1]) && all.Count(There) >= 4 && held && lies && all.Exists(f => f.gun != null) == SailingStory.Loves(i) && (flag == null) == peace && (peace || Seen(flag.position + Vector3.up * 3f)));
                    }
                    Expect($"{what}: {s.Summary}", new[] { 1, 2, 3, 4 }.Count(s.Friends) == friends);
                    To(SailingStory.Shot.Feast, 1f);
                    int most = 0;
                    float least = 99f;
                    for (int k = 0; k < 150; k++)
                    {
                        war.Step(dt);
                        var them = s.Dancers.ToList();
                        most = Mathf.Max(most, them.Count(There));
                        for (int i = 0; i < them.Count; i++) for (int j = 0; j < i; j++) least = Mathf.Min(least, Flat(them[i].root.position - them[j].root.position).magnitude);
                    }
                    Expect($"{what}: {s.Dancers.Count()} dance round the fire, {most} in the picture, never nearer than {least:0.0} m, at night: {s.words.text}", s.shot == SailingStory.Shot.Feast && s.Dancers.Count() == 16 && most >= 12 && least > 1.8f && war.day.Night > 0.4f);
                    Expect($"{what}: everybody sings", s.Dancers.All(f => f.sings && s.clock - f.sung < 1f));
                    Expect($"{what}: with the song of the fire dance", s.music.isOpen());
                    To(SailingStory.Shot.Together, 2f);
                    Expect($"{what}: the four islands: {s.words.text}", war.cam.transform.position.y > 200f && !s.card.gameObject.activeSelf && !war.data.war.ended);
                    To(SailingStory.Shot.Together, 9f);
                    for (int k = 0; k < 60; k++) war.Step(dt);
                    Expect($"{what}: the card, after {SailingStory.EndsAfter:0} seconds, and it is saved", s.CardShowing && s.card.gameObject.activeInHierarchy && s.about.text.Contains("become of you all") && s.laterButton.gameObject.activeInHierarchy && war.data.war.ended && SaveGame.Read()?.war.ended == true);
                    // (As it is on a screen: without one, the card has no size.)
                    UiKit.CaptureWith(s.canvas, war.cam);
                    Canvas.ForceUpdateCanvases();
                    war.Step(dt);
                    float cardEnds = s.card.offsetMax.x / ((RectTransform)s.canvas.transform).rect.width;
                    var huts = s.toyHuts.Select(h => war.cam.WorldToViewportPoint(h.position)).ToList();
                    Expect($"{what}: the card covers none of the four islands (it ends at {cardEnds:0.00}, they are at {string.Join(", ", huts.Select(v => v.x.ToString("0.00")))})", huts.Count == 4 && huts.All(v => v.x > cardEnds + 0.06f && v.x < 0.95f && v.y > 0.08f && v.y < 0.95f));
                    s.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    s.goOnButton.onClick.Invoke();
                    war.Step(dt);
                    Expect($"{what}: you go on where you stood", war.story == null && war.Walking && war.hud.canvas.enabled && war.hands.gameObject.activeSelf && Flat(war.player.transform.position - stood).magnitude < 0.1f && Vector3.Distance(war.cam.transform.position, war.player.Eye) < 0.2f);
                    Expect($"{what}: every tree is back, and no song any more", war.island.obstacles.All(o => o.model == null || o.model.gameObject.activeSelf) && !s.music.isOpen());
                    Run(12f);
                    Expect($"{what}: it ends only once", war.story == null);
                }

                // Only to look at.
                AutoSave.On = true;
                war = OpenOutside();
                foreach (char c in WarStageGame.EndCode) war.TypeForCheck(c);
                Expect("typed, it is only shown", war.story != null && war.story.ending);
                var show = war.story;
                show.Step(dt, false);
                for (float t = 0f; t < 1.4f && !show.CardShowing; t += dt) show.Step(dt, true);
                Expect("holding a key skips to the card, and nothing is saved", show.CardShowing && !war.data.war.ended);
                show.goOnButton.onClick.Invoke();
                war.Step(dt);
                Expect("then you go on", war.story == null && war.hud.canvas.enabled);
            }
            finally { AutoSave.On = true; SaveGame.pathOverride = null; Island.Use(0); }
            Debug.Log(fails == 0 ? "[Spork] homecoming check PASSED" : $"[Spork] homecoming check FAILED x{fails}");
        }

        /// Pictures of the end (112a and on).
        public static void RenderHomecomingPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "112*.png")) File.Delete(f);
            const float dt = 1f / 30f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                Random.InitState(5);
                var war = OpenOutside(null, 0, AllWon(2));
                war.TellEnd(true);
                var s = war.story;
                int n = 0;
                void Shoot(string what)
                {
                    UiKit.CaptureWith(s.canvas, war.cam);
                    Canvas.ForceUpdateCanvases();
                    string file = Path.Combine(outDir, $"112{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    s.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                foreach (var (shot, after) in new[] { (SailingStory.Shot.Return, 1f), (SailingStory.Shot.Return, 4.8f), (SailingStory.Shot.GunsEnd, 0.8f), (SailingStory.Shot.GunsEnd, 3.2f), (SailingStory.Shot.BestEnd, 3f), (SailingStory.Shot.WallsEnd, 2f), (SailingStory.Shot.VillageEnd, 2f), (SailingStory.Shot.Feast, 1f), (SailingStory.Shot.Feast, 6.5f), (SailingStory.Shot.Together, 2f) })
                {
                    while (s.clock < SailingStory.At(shot) + after) war.Step(dt);
                    Shoot($"{shot}-{after:0}");
                }
                for (int i = 0; i < 240; i++) war.Step(dt);
                Shoot("card");
            }
            finally { AutoSave.On = true; SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

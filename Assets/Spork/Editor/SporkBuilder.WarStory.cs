using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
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
        /// Nor is the view over a camp that was just taken.
        static void PassView(WarStageGame war) { while (war.view != null) war.Step(1f / 30f); }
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

        static IEnumerable<CreatureDesign> KinChiefs()
        {
            yield return CreatureDesign.Starter();
            var all = SpeciesLibrary.All;
            for (int i = 0; i < 5 && i < all.Count; i++) yield return all[i * all.Count / 5].design.Clone();
        }

        /// The other tribes are versions of your creature: the same parts, another build, never the same as each other; only once.
        [MenuItem("Spork/Check Kin")]
        public static void CheckKin()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                int n = 0;
                foreach (var you in KinChiefs())
                {
                    var before = JsonUtility.ToJson(you);
                    var kin = Enumerable.Range(0, 4).Select(k => Kin.Of(you, k, TribeColours.All[(k * 2 + 1) % 8])).ToList();
                    bool parts = kin.All(d => you.parts.All(p => d.Find(p.uid) is CreaturePart q && q.id == p.id && q.along == p.along && q.around == p.around) && d.legs.Count == you.legs.Count && d.sections.Count == you.sections.Count);
                    bool unlike = kin.All(d => d.bodyColor != you.bodyColor && JsonUtility.ToJson(d) != before) && kin.Select(d => JsonUtility.ToJson(d)).Distinct().Count() == 4;
                    var go = new GameObject("kin");
                    var heights = new System.Collections.Generic.List<float>();
                    bool stands = true;
                    foreach (var d in kin)
                    {
                        var b = new GameObject("k").AddComponent<CreatureBody>();
                        b.transform.SetParent(go.transform, false);
                        b.Build(d);
                        heights.Add(b.Height);
                        float low = b.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y);
                        stands &= b.Height > 0.2f && low > -0.35f && low < 0.25f;
                    }
                    CellAssets.Kill(go);
                    Expect($"creature {++n} ({you.parts.Count} parts, {you.legs.Count} legs): all its parts are still there, four tribes that differ, and they stand on the ground ({string.Join(", ", heights.Select(h => h.ToString("0.0")))} m)", parts && unlike && stands && JsonUtility.ToJson(you) == before && JsonUtility.ToJson(Kin.Of(you, 1, Color.red, 0f)).Length > 0);
                }
                var war = OpenOutside(SpeciesLibrary.All[0].design.Clone(), 12345);
                var w = war.data.war;
                bool Like(CreatureDesign d) => w.chief.parts.All(p => d.Find(p.uid)?.id == p.id);
                Expect("in the game the town, the camps and the three islands are all versions of your chief", w.kin && Like(w.town.tribe.design) && w.isles.All(i => Like(i.tribe.design)) && Like(w.raiders.design) && war.camps.all[0].looks == w.town.tribe.design);
                var old = JsonUtility.ToJson(w.isles[1].tribe);
                Kin.Make(w);
                Expect("only once", JsonUtility.ToJson(w.isles[1].tribe) == old);
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
            Debug.Log("[Spork] kin check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures: each creature and its four tribes (110a and on).
        public static void RenderKinPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "110*.png")) File.Delete(f);
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                var war = OpenOutside();
                war.hud.canvas.enabled = false;
                war.hands.gameObject.SetActive(false);
                int n = 0;
                var at = Boat.Beaches(war).OrderByDescending(p => p.sqrMagnitude).First();
                foreach (var you in KinChiefs())
                {
                    var row = new GameObject("row").transform;
                    var side = Vector3.Cross(Vector3.up, at.normalized);
                    int home = TribeColours.For(you);
                    for (int k = -1; k < 4; k++)
                    {
                        int colour = k < 0 ? home : (home + 1 + k * 2) % 8;
                        var d = k < 0 ? you : Kin.Of(you, k, TribeColours.All[colour]);
                        var b = new GameObject("k").AddComponent<CreatureBody>();
                        b.transform.SetParent(row, false);
                        b.Build(d);
                        if (k >= 0) TribeDress.Put(b, k, TribeColours.All[colour]);
                        b.transform.localScale = Vector3.one * Mathf.Min(1.6f / b.Height, 2.6f / b.Length);
                        b.transform.position = war.Ground(at + side * ((k - 1.5f) * 2.9f - 0f));
                        b.transform.rotation = Quaternion.LookRotation(at.normalized) * Quaternion.Euler(0f, 38f, 0f);
                        b.Animate(0f);
                    }
                    war.cam.transform.position = at - side * 0.4f + at.normalized * 11f + Vector3.up * 2.4f;
                    war.cam.transform.LookAt(at - side * 0.4f + Vector3.up * 0.9f);
                    war.cam.fieldOfView = 44f;
                    war.Tidy(0f);
                    Render(war.cam, Path.Combine(outDir, $"110{(char)('a' + n++)}-kin.png"));
                    CellAssets.Kill(row.gameObject);
                }
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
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
                Expect("after the first gun the story is told", war.story != null && !war.Walking && !war.Making && war.story.sets.Count == 5);
                for (float t = 0f; t < 3f; t += dt) war.story.Step(dt, false);
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                Expect("closed in the middle of it, it begins again", war.story != null && !war.Walking && war.story.clock < 0.1f);

                var s = war.story;
                Vector3 On(Vector3 p) => war.cam.WorldToViewportPoint(p);
                bool Seen(Vector3 p) { var v = On(p); return v.z > 0f && v.x > 0.02f && v.x < 0.98f && v.y > 0.1f && v.y < 0.92f; }
                bool There(SailingStory.Figure f) => f.root.gameObject.activeInHierarchy && Seen(f.root.position + Vector3.up * 1.1f);
                void Until(float at) { while (war.story != null && s.clock < at) { s.Step(dt, false); war.Tidy(dt); } }
                void To(SailingStory.Shot shot, float after) => Until(SailingStory.At(shot) + after);
                var names = war.data.war.isles.Select(i => i.tribe.name).Append(war.data.war.town.tribe.name).ToList();
                float near = 999f;
                for (int i = 0; i < 5; i++) for (int k = 0; k < i; k++) near = Mathf.Min(near, (s.sets[i].shore - s.sets[k].shore).magnitude);
                Expect($"five beaches, {near:0} m apart or more", near > 14f);
                To(SailingStory.Shot.Farewell, 2f);
                Expect("it begins with your people on the shore, and rafts that sail away: " + s.words.text, There(s.ancestor) && s.wavers.Count(There) >= 2 && s.settlers.Count(There) >= 4 && s.rafts.All(r => Island.Depth(r.position.x, r.position.z) > 0f));
                var was = s.rafts.Select(r => (r.position - s.sets[0].shore).magnitude).ToList();
                To(SailingStory.Shot.Sea, 2f);
                Expect("then they are far out at sea", s.settlers.Count(There) >= 2 && s.rafts.Select((r, i) => (r.position - s.sets[0].shore).magnitude - was[i]).All(m => m > 20f));
                To(SailingStory.Shot.Map, 3.9f);
                Expect("the map: " + s.words.text, war.cam.transform.position.y > 200f);
                foreach (var (shot, i) in new[] { (SailingStory.Shot.Walls, 1), (SailingStory.Shot.Guns, 2), (SailingStory.Shot.Best, 3), (SailingStory.Shot.Village, 4) })
                {
                    To(shot, 0.4f);
                    bool like = There(s.years[i][0]) && !s.years[i][3].root.gameObject.activeSelf && s.years[i][0].body.design.bodyColor == war.data.war.chief.bodyColor;
                    To(shot, 3f);
                    Expect($"first they look like you, then they are the {names[i - 1]}: " + s.words.text, like && There(s.years[i][3]) && s.words.text.Contains(names[i - 1]) && s.sets[i].hutNow.gameObject.activeSelf);
                }
                To(SailingStory.Shot.News, 0.6f);
                bool pic = Seen(s.picture.position);
                To(SailingStory.Shot.News, 3f);
                Expect("the picture of your gun, then you before it: " + s.words.text, pic && There(s.you));
                foreach (var (shot, i) in new[] { (SailingStory.Shot.GunsJoy, 2), (SailingStory.Shot.BestJoy, 3) })
                {
                    To(shot, 1f);
                    float up = 0f, ground = s.sets[i].On(0f, -2.6f).y;
                    while (s.clock < SailingStory.At(shot) + 2.4f) { s.Step(dt, false); up = Mathf.Max(up, s.years[i][3].root.position.y - ground); }
                    Expect("they jump for joy, with guns: " + s.words.text, up > 0.4f && There(s.years[i][3]) && s.crowd[i].Count(There) >= 3 && s.crowd[i].All(f => f.gun != null) && s.words.text.Contains(names[i - 1]));
                }
                foreach (var (shot, i) in new[] { (SailingStory.Shot.WallsNo, 1), (SailingStory.Shot.VillageNo, 4) })
                {
                    To(shot, 0.8f);
                    float a0 = 999f, a1 = -999f;
                    while (s.clock < SailingStory.At(shot) + 2.4f) { s.Step(dt, false); float y = Mathf.DeltaAngle(s.sets[i].Facing(0f).eulerAngles.y, s.years[i][3].root.eulerAngles.y); a0 = Mathf.Min(a0, y); a1 = Mathf.Max(a1, y); }
                    Expect($"they shake their heads ({a1 - a0:0} degrees), without guns: " + s.words.text, a1 - a0 > 40f && There(s.years[i][3]) && s.crowd[i].Count(There) >= 3 && s.crowd[i].All(f => f.gun == null) && s.words.text.Contains(names[i - 1]));
                }
                Expect("every fire on a beach burns on logs, on the ground", s.sets.Skip(1).All(x => x.flames.parent.GetComponentsInChildren<Renderer>(true).Any(r => r.name == "logs") && Mathf.Abs(x.flames.position.y - Mathf.Max(Island.SeaY, Island.Height(x.flames.position.x, x.flames.position.z))) < 0.1f));
                To(SailingStory.Shot.Fleet, 2f);
                bool Stands(Transform torch, Transform flames)
                {
                    var cane = torch.GetComponentsInChildren<Renderer>(true).First(r => r.name == "torch cane");
                    var cup = torch.GetComponentsInChildren<Renderer>(true).First(r => r.name == "torch cup");
                    float deck = torch.parent.TransformPoint(new Vector3(torch.localPosition.x, StrangerHuts.Deck, torch.localPosition.z)).y;
                    return cane.bounds.min.y <= deck && cane.bounds.max.y >= cup.bounds.min.y && cup.bounds.Contains(flames.position);
                }
                Expect($"{s.torches.Count} torches, each on a cane that stands on the deck", s.torches.Count == 12 && s.torches.All(x => Stands(x.torch, x.flames)));
                Expect("their boats come: " + s.words.text, s.fleet.Count(r => Seen(r.position + Vector3.up * 2f)) >= 4);
                To(SailingStory.Shot.Shore, 3f);
                Expect("and you wait for them on your shore", There(s.you) && s.fleet.Count(r => Seen(r.position + Vector3.up * 2f)) >= 3);
                Until(99f);
                Expect("every tree is back", war.island.obstacles.All(o => o.model == null || o.model.gameObject.activeSelf));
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
                foreach (var (shot, after) in new[] { (SailingStory.Shot.Farewell, 0.9f), (SailingStory.Shot.Farewell, 4.2f), (SailingStory.Shot.Sea, 0.8f), (SailingStory.Shot.Sea, 3.4f), (SailingStory.Shot.Map, 2.9f), (SailingStory.Shot.Walls, 0.7f), (SailingStory.Shot.Walls, 2.2f), (SailingStory.Shot.Walls, 3.2f), (SailingStory.Shot.Guns, 2.8f), (SailingStory.Shot.Best, 2.8f), (SailingStory.Shot.Village, 2.8f), (SailingStory.Shot.News, 0.7f), (SailingStory.Shot.News, 3.6f), (SailingStory.Shot.GunsJoy, 1.6f), (SailingStory.Shot.BestJoy, 2.4f), (SailingStory.Shot.WallsNo, 1.6f), (SailingStory.Shot.VillageNo, 2.2f), (SailingStory.Shot.Fleet, 1.8f), (SailingStory.Shot.Shore, 0.9f), (SailingStory.Shot.Shore, 3.2f) })
                {
                    while (s.clock < SailingStory.At(shot) + after) { s.Step(dt, false); war.Tidy(dt); }
                    Shoot($"story-{shot}-{after:0}", s.canvas);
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

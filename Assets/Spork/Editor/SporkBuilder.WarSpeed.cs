using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// Draws at full size and waits until the graphics card is done; the middle one of many times, in ms.
        static double DrawTime(Camera cam, RenderTexture rt, Texture2D tiny, int times = 40)
        {
            void Draw()
            {
                RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
                RenderTexture.active = rt;
                tiny.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = null;
            }
            for (int i = 0; i < 6; i++) Draw();
            var watch = new System.Diagnostics.Stopwatch();
            var all = new List<double>();
            for (int i = 0; i < times; i++) { watch.Restart(); Draw(); all.Add(watch.Elapsed.TotalMilliseconds); }
            all.Sort();
            return all[all.Count / 2];
        }

        /// Not a check: where the time of a frame goes in the war stage, in a few places. Lines with [Speed].
        public static void MeasureWarSpeed()
        {
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            rt.Create();
            var tiny = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            void Say(string s) => Debug.Log("[Spork] speed: " + s);
            try
            {
                void Place(WarStageGame war, string name, System.Action look, bool parts)
                {
                    for (int i = 0; i < 60; i++) { war.player.health = 100f; war.Step(dt); }
                    look();
                    for (int i = 0; i < 5; i++) { war.player.health = 100f; war.Step(dt); }
                    var watch = new System.Diagnostics.Stopwatch();
                    var steps = new List<double>();
                    long before = System.GC.GetTotalMemory(false), most = 0;
                    for (int i = 0; i < 200; i++)
                    {
                        war.player.health = 100f;
                        watch.Restart(); war.Step(dt); steps.Add(watch.Elapsed.TotalMilliseconds);
                        long now = System.GC.GetTotalMemory(false);
                        if (now > before) most += now - before;
                        before = now;
                    }
                    steps.Sort();
                    look();
                    war.Step(dt);
                    watch.Restart();
                    for (int i = 0; i < 20; i++) { war.hud.Step(dt); Canvas.ForceUpdateCanvases(); }
                    double ui = watch.Elapsed.TotalMilliseconds / 20;
                    var cam = war.cam;
                    var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                    var on = Object.FindObjectsByType<Renderer>().Where(r => r.enabled).ToList();
                    var seen = on.Where(r => GeometryUtility.TestPlanesAABB(planes, r.bounds)).ToList();
                    long Tris(Renderer r) { var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; long n = 0; if (m != null) for (int k = 0; k < m.subMeshCount; k++) n += m.GetIndexCount(k) / 3; return n; }
                    Say($"== {name}: step {steps.Average():0.00} ms (middle {steps[100]:0.00}, worst {steps.Last():0.0}), memory {most / 200 / 1024f:0.0} KB a step, screen words {ui:0.00} ms, draw {DrawTime(cam, rt, tiny):0.0} ms; renderers {on.Count} on, {seen.Count} in view, {seen.Sum(Tris) / 1000} k triangles in view, {on.Where(r => r.shadowCastingMode != ShadowCastingMode.Off && (r.bounds.center - cam.transform.position).magnitude < 50f + r.bounds.extents.magnitude).Sum(Tris) / 1000} k casting shadows near");
                    if (!parts) return;
                    string Group(Renderer r) { var t = r.transform; string last = t.name; while (t.parent != null) { if (t.GetComponent<Spork.Creature.CreatureBody>() != null) return "bodies"; last = t.name; t = t.parent; if (t.parent == null || t.GetComponent<WarStageGame>() != null) break; } return t.name + "/" + last; }
                    foreach (var g in seen.GroupBy(Group).OrderByDescending(g => g.Sum(Tris)).Take(9)) Say($"   {g.Key}: {g.Count()} things, {g.Sum(Tris) / 1000} k triangles");
                    // Each part of the step.
                    foreach (var f in typeof(WarStageGame).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        var o = f.GetValue(war);
                        var m = o?.GetType().GetMethod("Step", new[] { typeof(float) });
                        if (m == null || o is Object u && u == null || f.Name is "maker" or "map" or "discovery" or "story" or "view") continue;
                        var go = (System.Action<float>)System.Delegate.CreateDelegate(typeof(System.Action<float>), o, m, false);
                        if (go == null) continue;
                        watch.Restart();
                        for (int i = 0; i < 60; i++) go(dt);
                        Say($"   step of {f.Name}: {watch.Elapsed.TotalMilliseconds / 60:0.00} ms");
                    }
                    // Drawing, without one thing at a time.
                    double full = DrawTime(cam, rt, tiny);
                    void Without(string what, System.Action off, System.Action back) { off(); double d = DrawTime(cam, rt, tiny); back(); Say($"   without {what}: {d:0.0} of {full:0.0} ms"); }
                    void Hide(string what, System.Func<Renderer, bool> which) { var some = on.Where(r => r != null && r.enabled && which(r)).ToList(); Without($"{what} ({some.Count})", () => some.ForEach(r => r.enabled = false), () => some.ForEach(r => r.enabled = true)); }
                    Hide("grass", r => r.name == "thick grass");
                    Hide("flowers", r => r.name == "flowers");
                    Hide("bodies", r => r.GetComponentInParent<Spork.Creature.CreatureBody>() != null);
                    Hide("the island", r => r.GetComponentInParent<Island>() != null);
                    Hide("the camps and town", r => r.GetComponentInParent<Spork.Creature.CreatureBody>() == null && r.transform.IsChildOf(war.transform));
                    Hide("anything", r => true);
                    var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
                    float sd = urp.shadowDistance, rs = urp.renderScale; int sc = urp.shadowCascadeCount;
                    Without("shadows", () => urp.shadowDistance = 0.01f, () => urp.shadowDistance = sd);
                    Without("two of the four shadow steps", () => urp.shadowCascadeCount = 2, () => urp.shadowCascadeCount = sc);
                    Without("half of the size each way", () => urp.renderScale = 0.5f, () => urp.renderScale = rs);
                    var extra = cam.GetUniversalAdditionalCameraData();
                    Without("finishing touches", () => extra.renderPostProcessing = false, () => extra.renderPostProcessing = true);
                    var ssao = AssetDatabase.LoadAllAssetsAtPath("Assets/Settings/PC_Renderer.asset").OfType<ScriptableRendererFeature>().FirstOrDefault();
                    if (ssao != null) Without("soft shade in corners", () => ssao.SetActive(false), () => ssao.SetActive(true));
                }
                var war = OpenOutside();
                Say($"screen edges: {war.cam.GetUniversalAdditionalCameraData().antialiasing}, shadows as far as {((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).shadowDistance} m, target {Application.targetFrameRate}, vsync {QualitySettings.vSyncCount}");
                var mid = war.Ground(war.fireAt) + Vector3.up;
                Place(war, "at home, looking at the village", () => LookAt(war, mid), true);
                Place(war, "at home, looking away", () => war.player.yaw += 180f, false);
                var camp = war.camps.all[0];
                Place(war, "before a camp", () => { war.player.Stand(war.Ground(camp.at + (war.startAt - camp.at).normalized * 22f), 0f); LookAt(war, camp.at + Vector3.up); }, true);
                war = OpenAbroad(3);
                var town = war.camps.town;
                Place(war, "before the best tribe's town", () => { war.player.Stand(war.Ground(town.at + (war.startAt - town.at).normalized * 24f), 0f); LookAt(war, town.at + Vector3.up); }, true);
                // The other two islands: on the beach looking inland, and before the town. The volcano smokes for ten seconds first.
                foreach (int k in new[] { 1, 2 })
                {
                    war = OpenAbroad(k);
                    var there = war.camps.town;
                    for (int i = 0; i < 600; i++) war.Step(1f / 60f);
                    Place(war, $"on the beach of island {k}", () => LookAt(war, k == 2 ? new Vector3(Island.VolcanoSpot.x, Island.LavaY, Island.VolcanoSpot.y) : there.at + Vector3.up), false);
                    Place(war, $"before the town of island {k}", () => { war.player.Stand(war.Ground(BeforeTown(war, 26f)), 0f); LookAt(war, there.at + Vector3.up); }, false);
                }
            }
            finally
            {
                Object.DestroyImmediate(rt); Object.DestroyImmediate(tiny);
                AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0);
            }
        }
    }
}

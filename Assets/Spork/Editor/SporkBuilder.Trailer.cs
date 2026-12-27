using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Spork.Cell;
using Spork.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Spork.EditorTools
{
    /// The film camera for the trailer: steps the real game a picture at a time and saves every picture (see plans/trailer.md).
    /// Nothing of the game itself is changed. Start Unity with -film <folder>, and -scout for a few small pictures of each shot
    /// (to look for good ones), and -only a,b for some shots.
    public static partial class SporkBuilder
    {
        const int FilmRate = 60;
        const float FilmStep = 1f / FilmRate;

        static string Asked(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static bool Scouting => Environment.GetCommandLineArgs().Contains("-scout");
        static string FilmDir => Path.GetFullPath(Asked("-film") ?? "Logs/trailer/shots");

        /// Water, leaves and fire move by the shaders' clock. Outside play mode that is the real clock, but a filmed picture takes longer
        /// than it shows: so the film has a clock of its own.
        class FilmClock : ScriptableRenderPass
        {
            public static float now;
            class Data { public float t; }
            public FilmClock(RenderPassEvent when) => renderPassEvent = when;
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                using var b = graph.AddUnsafePass<Data>("Film clock", out var d);
                d.t = now;
                b.AllowPassCulling(false);
                b.AllowGlobalStateModification(true);
                b.SetRenderFunc((Data x, UnsafeGraphContext c) =>
                {
                    float t = x.t;
                    c.cmd.SetGlobalVector("_Time", new Vector4(t / 20f, t, t * 2f, t * 3f));
                    c.cmd.SetGlobalVector("_SinTime", new Vector4(Mathf.Sin(t / 8f), Mathf.Sin(t / 4f), Mathf.Sin(t / 2f), Mathf.Sin(t)));
                    c.cmd.SetGlobalVector("_CosTime", new Vector4(Mathf.Cos(t / 8f), Mathf.Cos(t / 4f), Mathf.Cos(t / 2f), Mathf.Cos(t)));
                    c.cmd.SetGlobalVector("_TimeParameters", new Vector4(t, Mathf.Sin(t), Mathf.Cos(t), 0f));
                });
            }
        }

        static readonly FilmClock[] clocks = { new FilmClock(RenderPassEvent.BeforeRenderingShadows), new FilmClock(RenderPassEvent.BeforeRenderingPrePasses), new FilmClock(RenderPassEvent.BeforeRenderingOpaques), new FilmClock(RenderPassEvent.BeforeRenderingTransparents) };
        static void Wind(ScriptableRenderContext _, Camera c)
        {
            var r = c.GetUniversalAdditionalCameraData()?.scriptableRenderer;
            if (r != null) foreach (var k in clocks) r.EnqueuePass(k);
        }

        static RenderTexture filmed;
        static Texture2D copied;
        static readonly List<Task> writing = new List<Task>();
        static string onlyThese;

        static bool Wanted(string shot) => (onlyThese ??= Asked("-only") ?? "") == "" || onlyThese.Split(',').Any(o => shot.StartsWith(o));

        /// Films one shot: each picture the game moves on (step), then the camera is put (look), then it is taken.
        static void Roll(string shot, Camera cam, float secs, Action<float, float> step, int scouts = 5, Canvas canvas = null)
        {
            if (!Wanted(shot)) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool scout = Scouting;
            string dir = Path.Combine(FilmDir, shot);
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.jpg")) File.Delete(f);
            Directory.CreateDirectory(dir);
            int w = scout ? 960 : 1920, h = scout ? 540 : 1080, all = Mathf.RoundToInt(secs * FilmRate), taken = 0;
            if (filmed == null || filmed.width != w) { filmed = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32); filmed.Create(); copied = new Texture2D(w, h, TextureFormat.RGB24, false); }
            ShaderUtil.allowAsyncCompilation = false;
            float aspect = cam.aspect;
            cam.aspect = 16f / 9f;
            RenderPipelineManager.beginCameraRendering -= Wind;
            RenderPipelineManager.beginCameraRendering += Wind;
            var sky = UnityEngine.Object.FindAnyObjectByType<SkyLight>();
            for (int i = 0; i < all; i++)
            {
                step(i * FilmStep, i == 0 ? 0.0001f : FilmStep);
                FilmClock.now += FilmStep;
                if (scout && i != Mathf.RoundToInt((all - 1) * (taken + 0.5f) / scouts)) continue;
                if (!Used(shot, i * FilmStep)) continue;
                if (sky != null) sky.Whole();
                if (canvas != null) { UI.UiKit.CaptureWith(canvas, cam); Canvas.ForceUpdateCanvases(); }
                for (int k = taken == 0 ? 2 : 1; k > 0; k--) Expose(cam);
                var was = RenderTexture.active;
                RenderTexture.active = filmed;
                copied.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = was;
                var raw = copied.GetRawTextureData();
                string file = Path.Combine(dir, $"{(scout ? taken : i):0000}.jpg");
                taken++;
                writing.Add(Task.Run(() => File.WriteAllBytes(file, ImageConversion.EncodeArrayToJPG(raw, copied_, (uint)w, (uint)h, 0, 96))));
                if (writing.Count > 10) { writing[0].Wait(); writing.RemoveAt(0); }
            }
            Task.WaitAll(writing.ToArray());
            writing.Clear();
            cam.aspect = aspect;
            Debug.Log($"[Film] {shot}: {taken} pictures of {secs:0.0} s in {watch.Elapsed.TotalSeconds:0.0} s");
        }
        const UnityEngine.Experimental.Rendering.GraphicsFormat copied_ = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB;

        /// How many pictures of the same moment each filmed picture is made of.
        static int Blend => Scouting ? 6 : 12;
        static RenderTexture average;
        static Material adding;
        static int exposed;

        static float Halton(int i, int b) { float f = 1f, r = 0f; for (; i > 0; i /= b) { f /= b; r += f * (i % b); } return r; }

        /// Takes one picture. The game smooths its edges and fine shadows by leaning on the pictures before, but outside play mode Unity's
        /// frame count stands still, and that leaves ghosts of old pictures behind. So here every picture is the average of several of
        /// the same moment, each moved by a part of a pixel, and none of an earlier one.
        static void Expose(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            var was = data.antialiasing;
            data.antialiasing = AntialiasingMode.None;
            if (adding == null) adding = new Material(Shader.Find("Hidden/Spork/FilmAverage"));
            if (average == null || average.width != filmed.width) { average = new RenderTexture(filmed.width, filmed.height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); average.Create(); }
            var plain = cam.projectionMatrix;
            var sky = UnityEngine.Object.FindAnyObjectByType<SkyLight>();
            for (int i = 0; i < Blend; i++)
            {
                var p = plain;
                float x = (Halton(i + 1, 2) - 0.5f) * 2f / filmed.width, y = (Halton(i + 1, 3) - 0.5f) * 2f / filmed.height;
                if (cam.orthographic) { p.m03 += x; p.m13 += y; } else { p.m02 += x; p.m12 += y; }
                cam.projectionMatrix = p;
                if (sky != null) Shader.SetGlobalVector("_SporkSkyOn", new Vector4(1f, sky.strength, exposed++ % 64, 0f));
                RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = filmed });
                adding.SetFloat("_Share", 1f / (i + 1));
                Graphics.Blit(filmed, average, adding);
            }
            cam.ResetProjectionMatrix();
            data.antialiasing = was;
            Graphics.Blit(average, filmed);
        }

        /// The pictures of a shot that the cut list uses (-cut), with a few to spare: the others needn't be taken.
        static bool Used(string shot, float t)
        {
            string list = Asked("-cut");
            if (list == null || Scouting) return true;
            used ??= ReadCut(list);
            return used.Any(u => u.shot == shot && t >= u.from - 0.1f && t <= u.till + 0.1f);
        }
        static List<(string shot, float from, float till)> used;


        /// Goes on with whatever is left when one scene goes wrong, and says so.
        static void Scenes(params (string name, Action film)[] all)
        {
            var pipe = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            float scale = pipe.renderScale;
            int map = pipe.mainLightShadowmapResolution;
            pipe.renderScale = 1f;
            pipe.mainLightShadowmapResolution = 8192;
            foreach (var (name, film) in all)
            {
                string only = Asked("-scene");
                if (only != null && !only.Split(',').Contains(name)) continue;
                try { film(); }
                catch (Exception e) { Debug.LogError($"[Film] {name} WRONG: {e}"); }
                finally { Tidy(); TribeStage_Back(); }
            }
            pipe.renderScale = scale;
            pipe.mainLightShadowmapResolution = map;
            RenderPipelineManager.beginCameraRendering -= Wind;
            Debug.Log("[Film] done");
        }
        static void TribeStage_Back() { SaveGame.pathOverride = null; AudioListener.pause = false; }

        static float Ease(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        static void Aim(Camera c, Vector3 from, Vector3 at) => c.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
    }
}

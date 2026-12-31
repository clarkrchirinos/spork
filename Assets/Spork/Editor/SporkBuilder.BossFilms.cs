using System.Collections.Generic;
using System.IO;
using Spork.SpaceStage;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.EditorTools
{
    /// Films of the opening scenes of the three giants of the Smother, with their sounds: Logs/films/*.mp4. (Run them in a copy of the project: they bring sounds in once more to mix them.)
    public static partial class SporkBuilder
    {
        public static void FilmFlower() => FilmScene(0, "the-smother");
        public static void FilmHeads() => FilmScene(Smother.ManyHeads, "the-many-heads");
        public static void FilmSpider() => FilmScene(Smother.Spider, "the-spider");

        static void FilmScene(int kind, string name)
        {
            const int wide = 1280, high = 720, rate = 30, per = SoundRate / rate;
            const float walks = 12f, after = 5f;
            var pipe = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            float scale = pipe.renderScale;
            try
            {
                pipe.renderScale = 1f;
                ShaderUtil.allowAsyncCompilation = false;
                Beasts.tame = true;
                var v = kind == 0 ? Taken(Try(1, 11, 6301), 5, true) : Guarded(kind);
                var g = v.game;
                var s = v.explore.smother;
                var b = s.boss;
                g.hud.lessons.End();
                foreach (var r in s.roots) { r.guards = 0; r.Hit(99f, v.explore.You, Weapon.Lance); }
                s.knot.guards = 0;
                b.still = true;
                var o = Vector3.Scale(v.site.rampFoot - s.knot.at, Level).normalized;
                PutFeet(v, s.knot.at + o * (kind == 0 ? SmotherBoss.Wakes + 34f : MiniBoss.Wakes + 34f));
                // (Until the news of the landing are gone.)
                Wait(v, 16f);
                var d = Quaternion.LookRotation(-o).eulerAngles.y;
                (v.cam.yaw, v.cam.pitch) = (d, -5f);
                v.player.transform.rotation = Quaternion.Euler(0f, d, 0f);
                v.cam.Snap();

                float secs = walks + b.NameAt + after;
                int all = Mathf.RoundToInt(secs * rate);
                Beasts.tame = false;
                var mix = new float[(all + 1) * per * 2];
                var heard = new List<(AudioClip clip, float at, float loud, float pitch)>();
                float now = 0f, woke = -1f;
                g.sounds.played = (c, loud, pitch) => { if (c != null) heard.Add((c, now, loud, pitch)); };
                var loops = new Dictionary<SpaceSounds.Voice, float[]>();
                foreach (var u in g.sounds.all) loops[u] = new float[all + 1];

                filmed = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32);
                filmed.Create();
                var got = new Texture2D(wide, high, TextureFormat.RGBA32, false);
                g.cam.aspect = 16f / 9f;
                g.hud.canvas.enabled = true;
                RenderPipelineManager.beginCameraRendering -= Wind;
                RenderPipelineManager.beginCameraRendering += Wind;
                string dir = Path.GetFullPath("Logs/films"), to = Path.Combine(dir, name + ".mp4");
                Directory.CreateDirectory(dir);
                var sky = Object.FindAnyObjectByType<Spork.Gameplay.Finish>().sky;
                var video = new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = 30, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High })
                { frameRate = new MediaRational(rate), width = wide, height = high, includeAlpha = false, targetBitRate = 9000000 };
                var audio = new AudioTrackAttributes { sampleRate = new MediaRational(SoundRate), channelCount = 2, language = "en" };
                // (The pictures wait in the memory until the sounds are mixed.)
                var pictures = new List<byte[]>();
                for (int i = 0; i < all; i++)
                {
                    now = i / (float)rate;
                    // (It walks toward it, until it wakes.)
                    if (b.state == Giant.State.Sleeps)
                    {
                        if (now > walks) b.Wake();
                        v.cam.yaw = Quaternion.LookRotation(Vector3.Scale(s.knot.at - v.player.transform.position, Level)).eulerAngles.y;
                    }
                    else if (woke < 0f) { woke = now; heard.Add((null, now, 0f, 0f)); }
                    if (woke >= 0f && now > woke + b.NameAt + after) { all = i; break; }
                    for (int k = 0; k < 2; k++) { if (b.state == Giant.State.Sleeps) v.player.move = Vector2.up; g.Step(0.5f / rate); }
                    FilmClock.now += 1f / rate;
                    foreach (var u in loops) u.Value[i] = u.Key.source.volume;
                    UI.UiKit.CaptureWith(g.hud.canvas, g.cam);
                    Canvas.ForceUpdateCanvases();
                    g.hud.Step(0f);
                    sky.Whole();
                    for (int k = i == 0 ? 2 : 1; k > 0; k--) Expose(g.cam);
                    RenderTexture.active = filmed;
                    got.ReadPixels(new Rect(0, 0, wide, high), 0, 0);
                    RenderTexture.active = null;
                    pictures.Add(got.EncodeToJPG(97));
                }

                // The sounds: what was heard once, and what goes on all the time.
                var clips = new Dictionary<AudioClip, float[]>();
                float[] Take(AudioClip c) { if (!clips.TryGetValue(c, out var raw)) clips[c] = raw = Hear(AssetDatabase.GetAssetPath(c), "one" + clips.Count); return raw; }
                foreach (var (clip, at, loud, pitch) in heard)
                {
                    if (clip == null) continue;
                    var raw = Take(clip);
                    int from = Mathf.RoundToInt(at * SoundRate);
                    for (int i = 0; from + i < all * per; i++)
                    {
                        float p = i * pitch;
                        int a = (int)p;
                        if (a * 2 + 3 >= raw.Length) break;
                        for (int c = 0; c < 2; c++) mix[(from + i) * 2 + c] += Mathf.Lerp(raw[a * 2 + c], raw[a * 2 + 2 + c], p - a) * loud;
                    }
                }
                foreach (var u in loops)
                {
                    if (u.Key.source.clip == null || Mathf.Max(u.Value) < 0.001f) continue;
                    var raw = Take(u.Key.source.clip);
                    int at = 0;
                    for (int i = 0; i < all * per; i++)
                    {
                        int f = i / per;
                        float loud = Mathf.Lerp(u.Value[Mathf.Max(0, f - 1)], u.Value[f], i % per / (float)per);
                        if (loud <= 0f && at == 0) continue;
                        for (int c = 0; c < 2; c++) mix[i * 2 + c] += raw[at * 2 + c] * loud;
                        at = (at + 1) % (raw.Length / 2);
                    }
                }
                float most = 0f;
                for (int i = 0; i < mix.Length; i++) { float till = Mathf.Clamp01((all * per - i / 2) / (0.5f * SoundRate)); mix[i] = (float)System.Math.Tanh(mix[i] * till); most = Mathf.Max(most, Mathf.Abs(mix[i])); }

                using (var file = new MediaEncoder(to, video, audio))
                using (var part = new NativeArray<float>(per * 2, Allocator.Persistent))
                    for (int i = 0; i < all; i++)
                    {
                        var jpg = new Texture2D(2, 2, TextureFormat.RGB24, false);
                        jpg.LoadImage(pictures[i]);
                        got.SetPixels32(jpg.GetPixels32());
                        got.Apply();
                        Object.DestroyImmediate(jpg);
                        file.AddFrame(got);
                        NativeArray<float>.Copy(mix, i * per * 2, part, 0, per * 2);
                        file.AddSamples(part);
                    }
                Debug.Log($"[Spork] film: NOTE {to}, {all / (float)rate:0.0} s, it wakes at {woke:0.0} s, {new FileInfo(to).Length / 1048576f:0.0} MB, {heard.Count} sounds, loudest {most:0.00}: " + string.Join(", ", clips.Keys));
            }
            catch (System.Exception e) { Debug.LogException(e); }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= Wind;
                pipe.renderScale = scale;
                Beasts.tame = false;
                AssetDatabase.DeleteAsset("Assets/TrailerTemp");
            }
        }
    }
}

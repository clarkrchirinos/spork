using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Spork.UI;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.EditorTools
{
    /// Joins the filmed shots into the trailer: the cut list, the few words, the music and sounds, and the finished video file.
    public static partial class SporkBuilder
    {
        const int SoundRate = 48000;

        /// Any sound file as stereo at 48 kHz. (Unity reads it, so mp3 and wav are all the same.)
        static float[] Hear(string file, string key)
        {
            string at = "Assets/TrailerTemp/" + key + Path.GetExtension(file);
            Directory.CreateDirectory("Assets/TrailerTemp");
            File.Copy(file, at, true);
            AssetDatabase.ImportAsset(at, ImportAssetOptions.ForceSynchronousImport);
            var imp = (AudioImporter)AssetImporter.GetAtPath(at);
            var s = imp.defaultSampleSettings;
            (s.loadType, s.compressionFormat, s.sampleRateSetting) = (AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.PCM, AudioSampleRateSetting.PreserveSampleRate);
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(at);
            clip.LoadAudioData();
            var raw = new float[clip.samples * clip.channels];
            clip.GetData(raw, 0);
            int n = (int)((long)clip.samples * SoundRate / clip.frequency), ch = clip.channels;
            var o = new float[n * 2];
            for (int i = 0; i < n; i++)
            {
                double p = (double)i * clip.frequency / SoundRate;
                int a = (int)p, b = Mathf.Min(a + 1, clip.samples - 1);
                float k = (float)(p - a);
                for (int c = 0; c < 2; c++) o[i * 2 + c] = Mathf.Lerp(raw[a * ch + c % ch], raw[b * ch + c % ch], k);
            }
            return o;
        }

        /// How loud the music is all along, and where its beats and big hits are.
        public static void ListenToMusic()
        {
            var m = Hear(Asked("-music"), "score");
            int n = m.Length / 2;
            var t = new StringBuilder($"length {n / (float)SoundRate:0.00} s\n");
            // Low drums and everything, in steps of 10 ms.
            int hop = SoundRate / 100, all = n / hop;
            float[] low = new float[all], full = new float[all], high = new float[all];
            float lp = 0f;
            for (int i = 0; i < all; i++)
            {
                double a = 0, b = 0, c = 0;
                for (int k = 0; k < hop; k++)
                {
                    int j = (i * hop + k) * 2;
                    float x = (m[j] + m[j + 1]) * 0.5f;
                    lp += (x - lp) * 0.016f;
                    a += lp * lp; b += x * x; c += (x - lp) * (x - lp);
                }
                (low[i], full[i], high[i]) = (Mathf.Sqrt((float)a / hop), Mathf.Sqrt((float)b / hop), Mathf.Sqrt((float)c / hop));
            }
            t.AppendLine("loudness by half second (dB): full / low");
            for (int i = 0; i + 50 <= all; i += 50)
            {
                float f = Mathf.Sqrt(full.Skip(i).Take(50).Average(x => x * x)), l = Mathf.Sqrt(low.Skip(i).Take(50).Average(x => x * x));
                t.AppendLine($"{i / 100f,6:0.0}  {20f * Mathf.Log10(f + 1e-6f),6:0.0} {20f * Mathf.Log10(l + 1e-6f),6:0.0}  {new string('#', Mathf.Clamp((int)(40 + 20f * Mathf.Log10(f + 1e-6f)), 0, 40))}");
            }
            // Onsets: how much louder than a moment before.
            var on = new float[all];
            for (int i = 4; i < all; i++) on[i] = Mathf.Max(0f, Mathf.Log(1e-3f + full[i]) - Mathf.Log(1e-3f + Mathf.Min(full[i - 2], full[i - 4]))) * Mathf.Sqrt(full[i]) + Mathf.Max(0f, low[i] - low[i - 4]) * 2f;
            // The beat: the tempo and offset whose grid has the most onsets on it, by stretches of 12 s.
            for (int from = 0; from + 1200 <= all; from += 600)
            {
                (float score, float bpm, float off) best = default;
                for (float bpm = 100f; bpm <= 140f; bpm += 0.25f)
                {
                    float gap = 6000f / bpm;
                    for (float off = 0f; off < gap; off += 2f)
                    {
                        float s = 0f; int c = 0;
                        for (float p = from + off; p < from + 1200; p += gap) { int q = (int)p; s += Mathf.Max(on[q], on[Mathf.Min(all - 1, q + 1)], on[Mathf.Max(0, q - 1)]); c++; }
                        s /= c;
                        if (s > best.score) best = (s, bpm, (from + off) / 100f);
                    }
                }
                t.AppendLine($"from {from / 100} s: {best.bpm} bpm, first beat at {best.off:0.00} ({best.score:0.000})");
            }
            t.AppendLine("strongest onsets:");
            var peaks = Enumerable.Range(6, all - 12).Where(i => on[i] > 0.02f && on[i] >= on.Skip(i - 6).Take(13).Max()).OrderByDescending(i => on[i]).Take(110).OrderBy(i => i);
            foreach (int i in peaks) t.Append($"{i / 100f:0.00}({on[i]:0.00}) ");
            File.WriteAllText(Asked("-out"), t.ToString());
            Debug.Log("[Film] music listened to");
        }
    
        // ---------- The cut ----------

        class TrailerCut { public float at, from, speed = 1f, mix; public string shot; public int count; }
        class TrailerWords { public float at, till; public string text; public int size = 150; public float x = 0.5f, y = 0.5f; }
        class TrailerSound { public float at, gain, skip, len, fadeIn, fadeOut; public string file; }

        /// Which part of which shot a cut list uses.
        static List<(string shot, float from, float till)> ReadCut(string list)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            float bpm = 120f, first = 0f, end = 0f;
            float N(string s) => float.Parse(s, inv);
            float T(string s) => s[0] == 'b' ? first + N(s.Substring(1)) * 60f / bpm : N(s);
            var cuts = new List<(float at, string shot, float from, float speed)>();
            foreach (var line in File.ReadAllLines(list))
            {
                var p = line.Split('#')[0].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                if (p[0] == "beat") (bpm, first) = (N(p[1]), N(p[2]));
                if (p[0] == "end") end = T(p[1]);
                if (p[0] == "cut") cuts.Add((T(p[1]), p[2], p.Length > 3 ? N(p[3]) : 0f, p.Length > 4 ? N(p[4]) : 1f));
            }
            cuts = cuts.OrderBy(c => c.at).ToList();
            return cuts.Select((c, i) => (c.shot, c.from, c.from + ((i + 1 < cuts.Count ? cuts[i + 1].at : end) - c.at) * c.speed)).ToList();
        }

        /// A cut list is a text file, one thing a line; times are seconds, or b12.5 for a beat of the music:
        ///   beat 120 0.05 | music 0.9 skip | end b150
        ///   cut b0 shot from speed mix | say b4 b8 size x y The words | sound b3 file gain skip length fadeIn fadeOut
        ///   dark b140 b148 from to | flash b16 0.3 | logo b132 x y | duck b16 b18 0.5
        public static void JoinTrailer()
        {
            string shots = FilmDir, list = Asked("-cut"), to = Path.GetFullPath(Asked("-out"));
            float bpm = 120f, first = 0f, end = 0f, musicGain = 1f, musicSkip = 0f, logoAt = -1f, logoX = 960f, logoY = 690f;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            float N(string s) => float.Parse(s, inv);
            float T(string s) => s[0] == 'b' ? first + N(s.Substring(1)) * 60f / bpm : N(s);
            var cuts = new List<TrailerCut>(); var says = new List<TrailerWords>(); var noises = new List<TrailerSound>();
            var darks = new List<Vector4>(); var flashes = new List<Vector2>(); var ducks = new List<Vector3>();
            foreach (var line in File.ReadAllLines(list))
            {
                var p = line.Split('#')[0].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                float O(int i, float other) => p.Length > i ? N(p[i]) : other;
                switch (p[0])
                {
                    case "beat": bpm = N(p[1]); first = N(p[2]); break;
                    case "music": musicGain = N(p[1]); musicSkip = O(2, 0f); break;
                    case "end": end = T(p[1]); break;
                    case "cut": cuts.Add(new TrailerCut { at = T(p[1]), shot = p[2], from = O(3, 0f), speed = O(4, 1f), mix = O(5, 0f) }); break;
                    case "say": says.Add(new TrailerWords { at = T(p[1]), till = T(p[2]), size = (int)N(p[3]), x = N(p[4]), y = N(p[5]), text = string.Join(" ", p.Skip(6)) }); break;
                    case "sound": noises.Add(new TrailerSound { at = T(p[1]), file = p[2], gain = O(3, 1f), skip = O(4, 0f), len = O(5, 99f), fadeIn = O(6, 0f), fadeOut = O(7, 0.05f) }); break;
                    case "dark": darks.Add(new Vector4(T(p[1]), T(p[2]), N(p[3]), N(p[4]))); break;
                    case "flash": flashes.Add(new Vector2(T(p[1]), N(p[2]))); break;
                    case "logo": logoAt = T(p[1]); logoX = O(2, logoX); logoY = O(3, logoY); break;
                    case "duck": ducks.Add(new Vector3(T(p[1]), T(p[2]), N(p[3]))); break;
                    default: throw new Exception("[Film] WRONG line in the cut list: " + line);
                }
            }
            cuts = cuts.OrderBy(c => c.at).ToList();
            bool fine = true;
            for (int i = 0; i < cuts.Count; i++)
            {
                var c = cuts[i];
                string dir = Path.Combine(shots, c.shot);
                c.count = Directory.Exists(dir) ? 1 + Directory.GetFiles(dir, "*.jpg").Select(f => int.Parse(Path.GetFileNameWithoutExtension(f))).DefaultIfEmpty(-1).Max() : 0;
                float till = i + 1 < cuts.Count ? cuts[i + 1].at + cuts[i + 1].mix : end, need = (c.from + (till - c.at) * c.speed) * FilmRate;
                bool gap = false;
                for (float t = c.at; t < till - 0.001f && c.count > 0; t += FilmStep) gap |= !File.Exists(Path.Combine(dir, $"{Mathf.Min(c.count - 1, Mathf.FloorToInt((c.from + (t - c.at) * c.speed) * FilmRate + 0.01f)):0000}.jpg"));
                if (c.count == 0 || gap || need > c.count + 1) { fine = false; Debug.LogError($"[Film] WRONG: {c.shot} at {c.at:0.00} needs {need:0} pictures and has {c.count}"); }
            }
            if (!fine) return;

            // The sound.
            int frames = Mathf.RoundToInt(end * FilmRate), per = SoundRate / FilmRate;
            var mix = new float[frames * per * 2];
            var music = Hear(Asked("-music"), "score");
            float Duck(float t) { float g = 1f; foreach (var d in ducks) g = Mathf.Min(g, Mathf.Lerp(d.z, 1f, Mathf.Max((d.x - t) / 0.15f, (t - d.y) / 0.6f))); return g; }
            int skipped = (int)(musicSkip * SoundRate);
            for (int i = 0; i < frames * per; i++)
            {
                int j = (i + skipped) * 2;
                if (j + 1 >= music.Length) break;
                float g = musicGain * (i % 64 == 0 || i == 0 ? lastDuck = Duck(i / (float)SoundRate) : lastDuck);
                mix[i * 2] += music[j] * g; mix[i * 2 + 1] += music[j + 1] * g;
            }
            var heard = new Dictionary<string, float[]>();
            foreach (var s in noises)
            {
                if (!heard.TryGetValue(s.file, out var x)) heard[s.file] = x = Hear("Assets/Spork/Resources/Sounds/" + s.file + ".wav", s.file.Replace('/', '_'));
                int at = (int)(s.at * SoundRate), skip = (int)(s.skip * SoundRate), n = Mathf.Min(x.Length / 2 - skip, (int)(s.len * SoundRate));
                for (int i = 0; i < n; i++)
                {
                    int o = (at + i) * 2;
                    if (o < 0 || o + 1 >= mix.Length) continue;
                    float t = i / (float)SoundRate, left = (n - i) / (float)SoundRate;
                    float g = s.gain * (s.fadeIn > 0f ? Mathf.Clamp01(t / s.fadeIn) : 1f) * (s.fadeOut > 0f ? Mathf.Clamp01(left / s.fadeOut) : 1f);
                    mix[o] += x[(i + skip) * 2] * g; mix[o + 1] += x[(i + skip) * 2 + 1] * g;
                }
            }
            // Never too loud: turned down quickly just before a peak, and slowly back.
            const float Top = 0.89f;
            float gain = 1f, quietest = 1f, peak = 0f; double sum = 0;
            int look = SoundRate / 200, whole = mix.Length / 2;
            var hot = new float[whole / look + 3];
            for (int i = 0; i < whole; i++) hot[i / look] = Mathf.Max(hot[i / look], Mathf.Abs(mix[i * 2]), Mathf.Abs(mix[i * 2 + 1]));
            for (int i = 0; i < whole; i++)
            {
                float h = Mathf.Max(hot[i / look], hot[i / look + 1]), want = h > Top ? Top / h : 1f;
                gain = want < gain ? Mathf.Lerp(gain, want, 0.03f) : Mathf.Min(want, gain + 0.7f / SoundRate);
                quietest = Mathf.Min(quietest, gain);
                float last = Mathf.Clamp01((whole - i) / (SoundRate * 0.8f));
                for (int c = 0; c < 2; c++) { ref float v = ref mix[i * 2 + c]; v = Mathf.Clamp(v * gain, -Top, Top) * last; peak = Mathf.Max(peak, Mathf.Abs(v)); sum += v * v; }
            }
            Debug.Log($"[Film] sound: peak {20f * Mathf.Log10(peak):0.0} dB, average {10f * Mathf.Log10((float)(sum / mix.Length)):0.0} dB, turned down at most {20f * Mathf.Log10(quietest):0.0} dB");

            // The pictures.
            Directory.CreateDirectory("Assets/TrailerTemp");
            File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguibl.ttf"), "Assets/TrailerTemp/Words.ttf", true);
            AssetDatabase.ImportAsset("Assets/TrailerTemp/Words.ttf", ImportAssetOptions.ForceSynchronousImport);
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/TrailerTemp/Words.ttf");
            foreach (var s in says) font.RequestCharactersInTexture(s.text, s.size, FontStyle.Normal);
            var logo = new Texture2D(2, 2);
            logo.LoadImage(File.ReadAllBytes("Assets/Spork/Art/Menu/Logo.png"));
            var rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D a = new Texture2D(2, 2, TextureFormat.RGB24, false), b = new Texture2D(2, 2, TextureFormat.RGB24, false), got = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
            var plain = new Material(Shader.Find("Sprites/Default"));
            void Box(Texture tex, Rect r, Color c)
            {
                plain.mainTexture = tex; plain.SetPass(0);
                GL.Begin(GL.QUADS); GL.Color(c);
                GL.TexCoord2(0, 1); GL.Vertex3(r.xMin, r.yMin, 0); GL.TexCoord2(1, 1); GL.Vertex3(r.xMax, r.yMin, 0);
                GL.TexCoord2(1, 0); GL.Vertex3(r.xMax, r.yMax, 0); GL.TexCoord2(0, 0); GL.Vertex3(r.xMin, r.yMax, 0);
                GL.End();
            }
            void Write(string text, int size, float apart, float midX, float y, Color c)
            {
                float wide = -apart;
                foreach (char ch in text) { font.GetCharacterInfo(ch, out var q, size); wide += q.advance + apart; }
                font.material.SetPass(0);
                GL.Begin(GL.QUADS); GL.Color(c);
                float x = midX - wide * 0.5f;
                foreach (char ch in text)
                {
                    font.GetCharacterInfo(ch, out var q, size);
                    GL.TexCoord(q.uvTopLeft); GL.Vertex3(x + q.minX, y - q.maxY, 0); GL.TexCoord(q.uvTopRight); GL.Vertex3(x + q.maxX, y - q.maxY, 0);
                    GL.TexCoord(q.uvBottomRight); GL.Vertex3(x + q.maxX, y - q.minY, 0); GL.TexCoord(q.uvBottomLeft); GL.Vertex3(x + q.minX, y - q.minY, 0);
                    x += q.advance + apart;
                }
                GL.End();
            }
            string Picture(TrailerCut c, float t) => Path.Combine(shots, c.shot, $"{Mathf.Clamp(Mathf.FloorToInt((c.from + (t - c.at) * c.speed) * FilmRate + 0.01f), 0, c.count - 1):0000}.jpg");
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            var video = new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = 60, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High })
            { frameRate = new MediaRational(FilmRate), width = 1920, height = 1080, includeAlpha = false, targetBitRate = 16000000 };
            var audio = new AudioTrackAttributes { sampleRate = new MediaRational(SoundRate), channelCount = 2, language = "en" };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var ahead = new Dictionary<int, System.Threading.Tasks.Task<byte[]>>();
            int now = 0;
            using (var file = new MediaEncoder(to, video, audio))
            using (var part = new NativeArray<float>(per * 2, Allocator.Persistent))
                for (int i = 0; i < frames; i++)
                {
                    float t = i * FilmStep;
                    for (int k = i; k < Mathf.Min(frames, i + 12); k++) if (!ahead.ContainsKey(k)) { float at = k * FilmStep; string f = Picture(cuts.Last(c => c.at <= at + 0.001f || c == cuts[0]), at); ahead[k] = System.Threading.Tasks.Task.Run(() => File.ReadAllBytes(f)); }
                    while (now + 1 < cuts.Count && cuts[now + 1].at <= t + 0.001f) now++;
                    var cut = cuts[now];
                    a.LoadImage(ahead[i].Result); ahead.Remove(i);
                    RenderTexture.active = rt;
                    GL.sRGBWrite = true;
                    GL.PushMatrix(); GL.LoadPixelMatrix(0, 1920, 1080, 0);
                    GL.Clear(false, true, Color.black);
                    var all = new Rect(0, 0, 1920, 1080);
                    Box(a, all, Color.white);
                    if (now > 0 && t < cut.at + cut.mix) { b.LoadImage(File.ReadAllBytes(Picture(cuts[now - 1], t))); Box(b, all, new Color(1f, 1f, 1f, 1f - (t - cut.at) / cut.mix)); }
                    float dark = 0f;
                    foreach (var d in darks) if (t >= d.x && t < d.y) dark = Mathf.Lerp(d.z, d.w, (t - d.x) / (d.y - d.x));
                    if (dark > 0f) Box(Texture2D.whiteTexture, all, new Color(0f, 0f, 0f, dark));
                    foreach (var f in flashes) if (t >= f.x && t < f.x + f.y) { float k = 1f - (t - f.x) / f.y; Box(Texture2D.whiteTexture, all, new Color(1f, 0.96f, 0.9f, k * k * 0.85f)); }
                    foreach (var s in says) if (t >= s.at && t < s.till)
                    {
                        float k = Mathf.Min(Ease((t - s.at) / 0.18f), Ease((s.till - t) / 0.18f)), apart = 4f + (t - s.at) * 3f, y = 1080f * s.y + s.size * 0.35f;
                        for (int r = 1; r <= 4; r++) for (int q = 0; q < 8; q++) { float g = q * Mathf.PI / 4f; Write(s.text, s.size, apart, 1920f * s.x + Mathf.Cos(g) * r * 4f, y + 5f + Mathf.Sin(g) * r * 4f, new Color(0f, 0f, 0f, 0.075f * k)); }
                        Write(s.text, s.size, apart, 1920f * s.x, y, new Color(1f, 1f, 1f, k));
                    }
                    if (logoAt >= 0f && t >= logoAt)
                    {
                        float age = t - logoAt, k = Ease(age / 0.35f), w = 1150f * (1f + 0.22f * Mathf.Pow(1f - Mathf.Clamp01(age / 0.4f), 3f) + 0.008f * age);
                        Box(logo, new Rect(logoX - w * 0.5f, logoY - w * 0.25f, w, w * 0.5f), new Color(1f, 1f, 1f, k));
                    }
                    GL.PopMatrix();
                    got.ReadPixels(all, 0, 0);
                    RenderTexture.active = null;
                    file.AddFrame(got);
                    NativeArray<float>.Copy(mix, i * per * 2, part, 0, per * 2);
                    file.AddSamples(part);
                }
            Debug.Log($"[Film] joined: {to}, {end:0.00} s, {cuts.Count} shots, {new FileInfo(to).Length / 1048576f:0.0} MB in {watch.Elapsed.TotalSeconds:0} s");
            AssetDatabase.DeleteAsset("Assets/TrailerTemp");
            Debug.Log("[Film] done");
        }
        static float lastDuck = 1f;
    }
}

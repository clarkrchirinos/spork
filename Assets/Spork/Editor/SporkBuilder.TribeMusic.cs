using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Menu;
using Spork.TribeStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// What is in a sound file (WAV, 16 bits): from -1 to 1, the channels in turn.
        static float[] Heard16(string path, out int channels)
        {
            var b = File.ReadAllBytes(path);
            channels = System.BitConverter.ToInt16(b, 22);
            int at = 12;
            while (System.Text.Encoding.ASCII.GetString(b, at, 4) != "data") at += 8 + System.BitConverter.ToInt32(b, at + 4);
            var d = new float[System.BitConverter.ToInt32(b, at + 4) / 2];
            for (int i = 0; i < d.Length; i++) d[i] = System.BitConverter.ToInt16(b, at + 8 + i * 2) / 32768f;
            return d;
        }

        /// Check: the tribe stage's music. What was picked goes round without a click; tunes and birds take turns and fade into each
        /// other; none in the fire dance and the stories, softer while raiders are about; the music volume counts, also when paused.
        [MenuItem("Spork/Check Tribe Music")]
        public static void CheckTribeMusic()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 0.05f;
            float volume = GameSettings.Music;
            var made = new List<AudioClip>();
            try
            {
                GameSettings.SetMusic(1f);
                var game = OpenTribeStage();
                game.strangers.peaceful = true;
                var m = game.music;
                var folder = Resources.LoadAll<AudioClip>(TribeMusic.Folder);
                Expect($"all that is in the music folder plays ({m.pieces.Count(p => !p.birds)} tunes, {m.pieces.Count(p => p.birds)} bird pieces)", m.pieces.Count == folder.Length);
                if (folder.Length == 0) Debug.Log("[Spork] No tribe music is picked yet: the stage is quiet.");
                foreach (var p in m.pieces)
                {
                    var c = p.source.clip;
                    // (They load in the background, so that the game never waits for them, and that takes frames. So the file is read.)
                    Expect($"{c.name} doesn't hold up the stage", c.loadInBackground && !c.preloadAudioData);
                    var d = Heard16(AssetDatabase.GetAssetPath(c), out int two);
                    float step = 0f, first = 0f;
                    for (int i = two; i < d.Length; i++) step = Mathf.Max(step, Mathf.Abs(d[i] - d[i - two]));
                    for (int i = 0; i < two; i++) first = Mathf.Max(first, Mathf.Abs(d[i] - d[d.Length - two + i]));
                    Expect($"{c.name} ({c.length:0.0} s) goes round without a click", c.length > 30f && two == 2 && p.source.loop && Mathf.Abs(d.Length / two / (float)c.frequency - c.length) < 0.1f && Mathf.Sqrt(d.Average(x => x * x)) > 0.02f && d.Max(x => Mathf.Abs(x)) < 0.95f && first <= step * 0.5f);
                }

                // (The turns are checked with stand-ins, so that it doesn't matter how many are picked.)
                AudioClip Stand(string name) { var c = AudioClip.Create(name, 4410, 2, 44100, false); made.Add(c); return c; }
                AudioClip t1 = Stand("Tune 1"), t2 = Stand("Tune 2"), b1 = Stand("Birds 1");
                float loudest = 0f;
                int most = 0;
                void Run(float secs)
                {
                    for (float t = 0f; t < secs - dt * 0.5f; t += dt)
                    {
                        m.Step(dt);
                        most = Mathf.Max(most, m.pieces.Count(p => p.now > 0f));
                        loudest = Mathf.Max(loudest, m.pieces.Sum(p => p.source.volume));
                    }
                }
                string Heard() => string.Join("+", m.pieces.Where(p => p.now >= 1f).Select(p => p.source.clip.name));
                m.Use(new[] { t1, t2 }, new[] { b1 });
                Run(TribeMusic.Wait - 0.5f);
                bool still = m.pieces.All(p => p.now == 0f);
                Run(TribeMusic.In + 1f);
                Expect("a moment of quiet, then the first tune comes", still && Heard() == "Tune 1");
                var order = new List<string>();
                for (int i = 0; i < 5; i++)
                {
                    order.Add(Heard());
                    var was = m.Current;
                    while (m.Current == was) m.Step(dt);
                    Run(TribeMusic.In + 1f);
                }
                Expect("tunes and birds take turns: " + string.Join(", ", order), order.SequenceEqual(new[] { "Tune 1", "Birds 1", "Tune 2", "Birds 1", "Tune 1" }));
                Expect($"never more than two at once ({most}), and always quiet ({loudest:0.00})", most == 2 && loudest <= 0.35f);

                // The volume, also behind the pause menu.
                while (m.Current.birds) m.Step(dt);
                Run(6f);
                game.pause.Open();
                GameSettings.SetMusic(0.5f);
                game.Step(dt);
                Expect($"the music volume counts at once, also when paused ({m.Current.source.volume:0.00})", game.Paused && Mathf.Abs(m.Current.source.volume - TribeMusic.TuneVolume * 0.5f) < 0.005f);
                game.pause.Close();
                GameSettings.SetMusic(1f);

                // The fire dance has its own song.
                var before = m.Current;
                float left = m.left;
                game.party.Click();
                bool dance = game.party.On;
                Run(1.5f);
                bool hushed = m.pieces.All(p => p.now == 0f);
                Run(20f);
                game.party.Stop();
                game.party.music.level = 0f;
                Run(TribeMusic.In + 0.5f);
                Expect("the fire dance has its own song; after it the tune goes on", dance && hushed && m.Current == before && before.now == 1f && left - m.left < 6f);

                // Raiders: softer, so that you hear them.
                game.strangers.tribes[0].raid = 1;
                Run(3f);
                float soft = before.now;
                game.strangers.tribes[0].raid = 0;
                Run(3f);
                Expect($"softer while raiders are about ({soft:0.00})", Mathf.Abs(soft - TribeMusic.InDanger) < 0.01f && before.now == 1f);

                foreach (var mode in new[] { TribeStageGame.Mode.Ending, TribeStageGame.Mode.FirstFire, TribeStageGame.Mode.Fallen })
                {
                    game.mode = mode;
                    Run(1.5f);
                    bool quiet = m.pieces.All(p => p.now == 0f);
                    game.mode = TribeStageGame.Mode.Playing;
                    Run(5f);
                    Expect($"none while {mode}, and it comes back", quiet && m.Current.now == 1f);
                }

                // With only one of the two there are pauses.
                m.Use(new AudioClip[0], new[] { b1 });
                int on = 0, all = 0;
                for (float t = 0f; t < 400f; t += dt) { m.Step(dt); all++; if (m.pieces[0].now > 0f) on++; }
                Expect($"birds alone: they come and go ({100f * on / all:0}% of the time)", on > all * 0.5f && on < all * 0.85f);
                m.Use(new AudioClip[0], new AudioClip[0]);
                m.Step(dt);
                Expect("with nothing picked it is quiet", m.pieces.Count == 0 && m.Current == null);
            }
            finally { GameSettings.SetMusic(volume); foreach (var c in made) Object.DestroyImmediate(c); }
            Debug.Log(fails == 0 ? "[Spork] tribe music check PASSED" : $"[Spork] tribe music check FAILED x{fails}");
        }
    }
}

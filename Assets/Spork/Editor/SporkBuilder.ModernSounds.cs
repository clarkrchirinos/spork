using System.IO;
using System.Linq;
using Spork.Menu;
using Spork.ModernWarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// The places for this stage's own sounds: silent as long as there is none, and each heard where and when it should be once there is.
        public static void CheckModernSounds()
        {
            int wrong = 0;
            void Ok(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[Spork] modern sounds: {(ok ? "ok   " : "WRONG")} {what}"); }
            var before = CityAir.find;
            try
            {
                var there = CityAir.Loops.Concat(CityAir.Tunes).Concat(CityAir.Single).ToList();
                var have = there.Where(n => before(n) != null).ToList();
                Ok(have.Count == there.Count, $"all the user has picked are there ({have.Count} of {there.Count}{(have.Count < there.Count ? ", missing: " + string.Join(", ", there.Except(have)) : "")})");

                CityAir.find = n => null;
                var g = OpenModernStage();
                Pass(g, 2f);
                Ok(g.air.all.Count == 0, "with no files nothing plays by itself");
                int played = g.sounds.played;
                g.sounds.War(null, g.cam.transform.position, 1f, 0f, "Splash");
                Ok(g.sounds.played == played, "a sound that is not there yet is silent");
                g.sounds.War("Cheer", g.cam.transform.position, 1f, 0f, "Splash");
                Ok(g.sounds.played == played + 1, "and the one from the war stage is heard instead, where there is one");
                Tidy();

                var any = Resources.Load<AudioClip>("Sounds/War/Sail");
                CityAir.find = n => any;
                g = OpenModernStage();
                Pass(g, 4f);
                float Now(string n) => g.air.Of(n).source.volume;
                Ok(g.air.all.Count == CityAir.Loops.Length + CityAir.Tunes.Length, $"each has its voice ({g.air.all.Count})");
                Ok(Now("Music/Peace") > 0.02f && Now("Music/Battle") == 0f && Now("Music/Stars") == 0f, $"in peace the tune of peace plays ({Now("Music/Peace"):0.00})");
                Ok(Now("Engine") == 0f || g.fleet.others.Any(v => v.pace > 0.5f), "nothing drives: no engine");
                Ok(Now("Crowd") > 0.005f, $"the people of the city are heard ({Now("Crowd"):0.000})");
                played = g.sounds.played;
                g.sounds.War("Cheer", g.cam.transform.position, 1f, 0f, "Splash");
                Ok(g.sounds.played == played + 1, "one made for this stage is played instead of the old one");

                var car = g.fleet.Add(g.data.modern.book[0], g.city.at + new Vector3(9f, 0f, 9f), 0f, 0);
                g.LookAt(car.at, 30f);
                car.Send(Vehicle.Order.Go, g.city.at + new Vector3(-24f, 0f, 20f));
                float most = 0f;
                for (int i = 0; i < 90; i++) { g.Step(1f / 30f); most = Mathf.Max(most, Now("Engine")); }
                Ok(most > 0.01f, $"it drives: its engine is heard ({most:0.000})");
                Pass(g, 25f);
                Ok(car.pace > 0.5f || Now("Engine") == 0f || g.fleet.others.Any(v => v.pace > 0.5f), "it stands: no engine");
                car.sinceHit = 0f;
                Pass(g, 3f);
                Ok(g.air.Fight && Now("Music/Battle") > 0.02f, "somebody hits it: the tune of the fight");
                Pass(g, 14f);
                Ok(!g.air.Fight && Now("Music/Battle") == 0f && Now("Music/Peace") > 0.02f, "and a while later it is peace again");
                g.LookAt(g.city.at, 400f);
                Pass(g, 3f);
                Ok(Now("Crowd") == 0f, "from high up the city is not heard");
                float peace = Now("Music/Peace");
                var other = g.towns.all.First(t => !t.First);
                g.LookAt(other.At, 60f);
                Pass(g, 3f);
                Ok(Now("Crowd") > 0.02f, $"you look at a city of others: its people are heard ({Now("Crowd"):0.000})");
                g.LookAt(g.city.at, 60f);
                Pass(g, 2f);
                g.pause.Open();
                Pass(g, 3f);
                Ok(g.Paused && Mathf.Approximately(Now("Music/Peace"), peace), $"the tune of peace goes on in the pause ({Now("Music/Peace"):0.00})");
                g.pause.Close();
                float music = GameSettings.Music, effects = GameSettings.Effects;
                try
                {
                    GameSettings.SetMusic(0f); GameSettings.SetEffects(0f);
                    g.LookAt(g.city.at, 60f);
                    Pass(g, 2f);
                    Ok(g.air.all.All(v => v.source.volume == 0f), "music and sounds turned off in the settings: silence");
                }
                finally { GameSettings.SetMusic(music); GameSettings.SetEffects(effects); }
            }
            finally { CityAir.find = before; Tidy(); }
            Debug.Log(wrong == 0 ? "[Spork] modern sounds check PASSED" : $"[Spork] modern sounds check FAILED x{wrong}");
            if (Application.isBatchMode && wrong > 0) EditorApplication.Exit(1);
        }

        /// Measures the takes in Assets/Takes (only in the scratch copies): how long, how loud, where the sound begins and ends, how bright, and
        /// how well its end goes over into its beginning.
        public static void MeasureTakes()
        {
            AssetDatabase.Refresh();
            foreach (var path in Directory.GetFiles("Assets/Takes", "*.mp3").OrderBy(p => p))
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path.Replace('\\', '/'));
                c.LoadAudioData();
                var d = new float[c.samples * c.channels];
                c.GetData(d, 0);
                float top = d.Max(x => Mathf.Abs(x));
                int w = c.frequency * c.channels / 20, first = 0, last = d.Length - 1;
                while (first < last && Mathf.Abs(d[first]) < top * 0.06f) first++;
                while (last > first && Mathf.Abs(d[last]) < top * 0.03f) last--;
                var loud = Enumerable.Range(0, d.Length / w).Select(i => Mathf.Sqrt(d.Skip(i * w).Take(w).Sum(x => x * x) / w)).ToArray();
                float mean = Mathf.Sqrt(d.Sum(x => x * x) / d.Length), turns = 0f;
                for (int i = c.channels; i < d.Length; i += c.channels) if (d[i] > 0f != d[i - c.channels] > 0f) turns++;
                float each = c.frequency * c.channels;
                Debug.Log($"[Spork] take {Path.GetFileNameWithoutExtension(path)}: {c.length:0.00} s, from {first / each:0.00} to {last / each:0.00}, top {top:0.000}, mean {mean:0.0000}, bright {turns / c.length / 2f:0} Hz, uneven {loud.Max() / Mathf.Max(1e-5f, loud.OrderBy(x => x).ElementAt(loud.Length / 5)):0.0}, seam {loud[loud.Length - 2] / Mathf.Max(1e-5f, loud[1]):0.0}, course {string.Join("", Enumerable.Range(0, 24).Select(i => (int)(9.9f * loud[i * loud.Length / 24] / loud.Max())))}");
            }
        }
    }
}

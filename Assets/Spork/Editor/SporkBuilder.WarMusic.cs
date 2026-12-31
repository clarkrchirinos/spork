using System.Linq;
using Spork.Gameplay;
using Spork.Menu;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// Check: the war stage's music. Both tunes are there and go round without a click; one plays while you walk about, the other
        /// while somebody near you fights, and they take turns; none in the stories; the music volume counts.
        [MenuItem("Spork/Check War Music")]
        public static void CheckWarMusic()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            float volume = GameSettings.Music;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                Random.InitState(4);
                GameSettings.SetMusic(1f);
                var war = OpenWarStage();
                foreach (var t in new[] { war.music.walk, war.music.fight })
                {
                    var c = t.source.clip;
                    Expect("a tune is loaded before it is needed", c != null && c.loadState == AudioDataLoadState.Loaded);
                    var d = new float[c == null ? 1 : c.samples * c.channels];
                    if (c != null) c.GetData(d, 0);
                    int two = c == null ? 1 : c.channels;
                    float step = 0f, first = 0f;
                    for (int i = two; i < d.Length; i++) step = Mathf.Max(step, Mathf.Abs(d[i] - d[i - two]));
                    for (int i = 0; i < two && d.Length > two; i++) first = Mathf.Max(first, Mathf.Abs(d[i] - d[d.Length - two + i]));
                    Expect($"{(c == null ? "a tune" : c.name)} is there ({(c == null ? 0f : c.length):0.0} s), and goes round without a click", c != null && c.length > 30f && two == 2 && t.source.loop && Loudness(c) > 0.05f && d.Max(x => Mathf.Abs(x)) < 0.95f && first <= step * 0.5f);
                }
                for (float t = 0f; t < 6f; t += dt) war.Step(dt);
                Expect("no music in the hut", war.music.walk.now == 0f && war.music.fight.now == 0f);

                war = OpenOutside();
                war.camps.squad.StayHome();
                var m = war.music;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { war.player.health = 100f; war.Step(dt); } }
                Run(5f);
                Expect($"outside, the walking tune ({m.walk.source.volume:0.00})", m.walk.now == 1f && m.walk.on && !m.fight.on && m.walk.source.volume <= 0.4f);
                GameSettings.SetMusic(0.5f);
                Run(0.1f);
                Expect("the music volume counts", Mathf.Abs(m.walk.source.volume - WarMusic.WalkVolume * 0.5f) < 0.01f);
                GameSettings.SetMusic(1f);
                war.OpenMaker();
                Run(3f);
                Expect("softer at the workbench", m.walk.on && m.walk.now < 0.7f && m.walk.now > 0.4f);
                war.maker.Finish();

                // Somebody far away, then somebody near.
                var camp = war.camps.all[0];
                var one = camp.soldiers.First(s => !s.leader);
                var by = war.player.transform.position;
                StandOff(war, one.at, 12f);
                war.Step(dt);
                one.Alarm(war.player.transform.position);
                Run(1.2f);
                Expect($"somebody fights you: the fighting tune ({m.fight.source.volume:0.00}), and the other goes", m.Fighting && m.fight.now == 1f && m.fight.on && !m.walk.on && m.fight.source.volume <= 0.4f);
                foreach (var s in camp.soldiers) s.Hit(9999f, war.player.transform.position, s.Middle);
                camp.reserve.Off();
                foreach (var c in war.camps.roam) foreach (var s in c.soldiers) s.Hit(9999f, war.player.transform.position, s.Middle);
                war.Step(dt);
                bool alone = !war.camps.Hittable.Any(s => s.Fighting);
                Run(WarMusic.Linger - 1f);
                bool still = m.fight.now == 1f;
                Run(6f);
                Expect("all beaten: it goes on a little, then you walk to the other one again", alone && still && !m.fight.on && m.walk.on && m.walk.now == 1f);

                // Your flag goes up.
                war.player.Stand(war.Ground(camp.flagAt + Vector3.forward * 1.2f), 0f);
                war.player.usePressed = true;
                Run(1.5f);
                Expect("behind the little tune of a camp that turns yours it is soft", war.view != null && m.walk.now < 0.3f);
                PassView(war);

                var far = war.camps.all[1].soldiers.First(s => !s.leader);
                war.player.Stand(by, 0f);
                Run(1f);
                float away = (far.at - by).magnitude;
                far.Alarm(far.at + Vector3.forward * 5f);
                war.Step(dt);
                Expect($"somebody who fights {away:0} m away is not your fight", away > WarMusic.Near && far.Fighting && !m.Fighting);
                war.camps.Disband();
                Run(1f);
                war.Fallen();
                Run(1.5f);
                Expect("beaten: it is quiet", !m.walk.on && !m.fight.on);

                war = OpenOutside();
                m = war.music;
                Run(5f);
                war.TellEnd(true);
                for (float t = 0f; t < 2f; t += dt) war.Step(dt);
                Expect("the end has its own song", war.story != null && !m.walk.on && !m.fight.on);
                war = OpenAbroad(1);
                m = war.music;
                Run(0.5f);
                Expect("over the sea there is music too", m.walk.want + m.fight.want > 0f);
            }
            finally { GameSettings.SetMusic(volume); AutoSave.On = true; SaveGame.pathOverride = null; Spork.CreatureStage.Island.Use(0); }
            Debug.Log(fails == 0 ? "[Spork] war music check PASSED" : $"[Spork] war music check FAILED x{fails}");
        }
    }
}

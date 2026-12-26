using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Spork.Gameplay;
using Spork.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// Check: every stage starts quickly (they used to take up to 4 seconds, most of it working out the music each time), and
        /// the tunes' sound files are there and are still the notes in TuneMaker.
        [MenuItem("Spork/Check Loading")]
        public static void CheckLoading()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Expect("as many pictures a second as the screen shows, but at least 60 and at most 240", FrameLimit.For(0) == 60 && FrameLimit.For(59.94) == 60 && FrameLimit.For(144) == 144 && FrameLimit.For(500) == 240);
                foreach (var (name, notes) in TuneMaker.All)
                {
                    var clip = MenuSounds.Tune(name);
                    var heard = new float[clip != null ? clip.samples : 0];
                    if (clip != null) clip.GetData(heard, 0);
                    var made = TuneMaker.Tune(notes);
                    float off = heard.Length == made.Length ? heard.Zip(made, (a, b) => Mathf.Abs(a - b)).Max() : 9f;
                    Expect($"the tune {name} is its notes (at most {off:0.0000} off)", off < 0.001f);
                }
                foreach (var (scene, type) in new (string, System.Type)[]
                {
                    ("MainMenu", typeof(MainMenu)), ("CellStage", typeof(CellStageGame)), ("FishStage", typeof(Spork.FishStage.FishStageGame)),
                    ("CreatureStage", typeof(Spork.CreatureStage.CreatureStageGame)), ("TribeStage", typeof(Spork.TribeStage.TribeStageGame)), ("WarStage", typeof(Spork.WarStage.WarStageGame)),
                    ("ModernWarStage", typeof(Spork.ModernWarStage.ModernWarGame)),
                })
                {
                    ReleaseUiInput();
                    EditorSceneManager.OpenScene(Root + "/Scenes/" + scene + ".unity", OpenSceneMode.Single);
                    var clock = Stopwatch.StartNew();
                    type.GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Object.FindAnyObjectByType(type), null);
                    double ms = clock.Elapsed.TotalMilliseconds;
                    // (The sea of seven islands may take longer.)
                    int most = scene == "ModernWarStage" ? 6000 : 2000;
                    Expect($"{scene} starts in {ms:0} ms (at most {most})", ms < most);
                }
            }
            finally { SaveGame.pathOverride = null; }
            Debug.Log("[Spork] loading check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

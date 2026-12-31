using System;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Spork.EditorTools
{
    /// Spork > Remake the Trailer Ship: opens the game's own ship maker on the ship of the trailer, with every part there is. Done keeps
    /// it in plans/trailer-ship.json, which the trailer is filmed with (see FilmShip), and it can be seen flying at once.
    /// No saved game is touched: the stage is only looked at.
    [InitializeOnLoad]
    public static class SporkTrailerShip
    {
        const string Menu = "Spork/Remake the Trailer Ship", Flag = "spork.trailership", Title = "The trailer's ship", Check = "[Spork] Check trailer ship ";
        const int Map = 1;
        static readonly string[] Args = Environment.GetCommandLineArgs();
        /// The check has a file of its own, so that it never changes your ship.
        static bool Checking => Args.Contains("-trailerShipCheck");
        public static string At => Path.GetFullPath(Checking ? "Logs/test-save/trailer-ship.json" : "plans/trailer-ship.json");

        enum Now { Waiting, Making, Asking, Flying, Flown, Again }
        static Now now;
        static ModernWarGame game;

        static SporkTrailerShip()
        {
            EditorApplication.playModeStateChanged += Changed;
            if (SessionState.GetBool(Flag, false)) EditorApplication.update += Tick;
        }

        /// The ship you have made for the trailer; null: none yet, so it is the one every game begins with.
        public static Design Read()
        {
            if (!File.Exists(At)) return null;
            var d = JsonUtility.FromJson<Design>(File.ReadAllText(At));
            if (d == null || d.kind != 3 || d.Missing() != null) throw new Exception($"[Film] WRONG ship in {At}");
            return d;
        }

        static void Keep(Design d)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(At));
            File.WriteAllText(At, JsonUtility.ToJson(d, true) + "\n");
            Debug.Log("[Spork] The trailer's ship is kept in " + At);
        }

        [MenuItem(Menu, true)]
        static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu, false, -100)]
        public static void Open()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetBool(Flag, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Spork/Scenes/" + StageHandoff.ModernScene + ".unity");
            EditorApplication.EnterPlaymode();
        }

        /// The stage begins with a game that is never saved, and without its story.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Before()
        {
            if (!SessionState.GetBool(Flag, false)) return;
            Island.Use(Map);
            StageHandoff.StoreModern(WarStageGame.OnItsOwn(Map), true);
            ModernWarGame.tells = false;
        }

        static void Changed(PlayModeStateChange s)
        {
            if (!SessionState.GetBool(Flag, false)) return;
            // (Stopped with Unity's own button, in the middle of it: what is there is kept, if it can fly.)
            if (s == PlayModeStateChange.ExitingPlayMode && now == Now.Making && Ship.Missing() == null) Keep(Ship);
            if (s != PlayModeStateChange.EnteredEditMode) return;
            SessionState.SetBool(Flag, false);
            EditorApplication.update -= Tick;
            DesignParts.AllOpen = false;
            ModernWarGame.tells = null;
            PlayFromMenu.Apply();
            if (Checking) Ended();
        }

        static Design Ship => game.data.modern.ships[0];

        static void Make()
        {
            now = Now.Making;
            game.OpenShipMaker(() => now = Now.Asking);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (Checking) Try();
            switch (now)
            {
                case Now.Waiting:
                    game = Object.FindAnyObjectByType<ModernWarGame>();
                    if (game == null || game.hud == null || game.pause == null) return;
                    DesignParts.AllOpen = true;
                    game.data.modern.ships.Clear();
                    game.data.modern.ships.Add(Read() ?? Design.ShipStarter(game.Colour));
                    Make();
                    break;
                case Now.Asking:
                    if (Ship.Missing() is string need)
                    {
                        if (!Application.isBatchMode) EditorUtility.DisplayDialog(Title, $"It can't fly yet. It still needs {need}.", "Go back to it");
                        Make();
                        return;
                    }
                    Keep(Ship);
                    int said = Ask("Your ship is saved for the trailer.\n\nDo you want to see it fly? (Hold any key to skip to the end.)", "See it fly", "I'm done", "Change it more");
                    if (said == 0) { now = Now.Flying; game.LiftOff(true); } else if (said == 1) Stop(); else Make();
                    break;
                case Now.Flying:
                    if (!game.ending.CardShowing) return;
                    game.ending.canvas.enabled = false;
                    if (Ask("This is the ship the trailer gets.\n\nThe trailer itself is not filmed again yet: tell Claude that your ship is ready.", "I'm done", "Change it more", null) == 0) { Stop(); return; }
                    game.ending.goOnButton.onClick.Invoke();
                    now = Now.Again;
                    break;
                case Now.Again:
                    if (!game.Flying) Make();
                    break;
            }
        }

        static int Ask(string what, string a, string b, string c)
        {
            if (Checking) return answers[asked++];
            return c != null ? EditorUtility.DisplayDialogComplex(Title, what, a, b, c) : EditorUtility.DisplayDialog(Title, what, a, b) ? 0 : 1;
        }

        static void Stop()
        {
            now = Now.Flown;
            EditorApplication.ExitPlaymode();
        }

        // ---------- The check ----------

        /// Goes through all of it in the real, running game: -executeMethod Spork.EditorTools.SporkTrailerShip.CheckIt -trailerShipCheck
        /// (without -quit).
        public static void CheckIt()
        {
            if (File.Exists(At)) File.Delete(At);
            Open();
        }

        // (Made, "See it fly", seen, "Change it more", made again, "I'm done".)
        static readonly int[] answers = { 0, 1, 1 };
        static int asked, step, fails, frames;
        static void Expect(string what, bool ok) { if (!ok) fails++; Debug.Log(Check + (ok ? "ok    " : "WRONG ") + what); }

        static void Try()
        {
            if (++frames > 60000) { Expect($"it comes to an end ({now}, step {step})", false); EditorApplication.Exit(1); return; }
            if (now == Now.Waiting) return;
            var m = game.maker;
            if (step == 0 && now == Now.Making)
            {
                Expect("the maker of the ship is open at once, without the story", m.IsOpen && m.kind == 3 && !game.Telling);
                Expect("it begins with the ship of the trailer", JsonUtility.ToJson(m.Design) == JsonUtility.ToJson(Design.ShipStarter(game.Colour)));
                Expect("every part can be used", DesignParts.Ships.All(m.Open_));
                Expect("all folders stand on the shelf", m.FoldersStand);
                SporkBuilder.Shoot(m.canvas, game.cam, "trailer-ship-begins");
                Expect("nothing is saved of the game", game.trial && !game.Save());
                m.TakeOff(m.Design.In(PartSlot.Moves));
                m.Finish();
                step = 1;
            }
            else if (step == 1 && now == Now.Making)
            {
                Expect("without an engine it isn't kept, and the maker is open again", !File.Exists(At) && m.IsOpen);
                foreach (var id in new[] { "ship-moons", "ship-wheels", "ship-light" }) m.Put(DesignParts.Of(id));
                m.Put(DesignParts.Arks[2]);
                m.PaintIt(new Color(0.93f, 0.4f, 0.32f), false);
                SporkBuilder.Shoot(m.canvas, game.cam, "trailer-ship-maker");
                m.Finish();
                step = 2;
            }
            else if (step == 2 && now == Now.Flying)
            {
                var kept = Read();
                Expect("it is kept with its hull, parts and paint", kept.body == 2 && kept.In(PartSlot.Wings).id == "ship-moons" && kept.In(PartSlot.Moves).id == "ship-wheels" && kept.In(PartSlot.Deck).id == "ship-light" && Mathf.Abs(kept.main.r - 0.93f) < 0.01f);
                Expect("it flies", game.Flying);
                for (int i = 0; i < 260; i++) game.ending.Step(0.05f, false);
                SporkBuilder.Shoot(game.ending.canvas, game.cam, "trailer-ship-flies");
                for (int i = 0; i < 1200 && !game.ending.CardShowing; i++) game.ending.Step(0.05f, false);
                step = 3;
            }
            else if (step == 3 && now == Now.Making)
            {
                Expect("after the flight it can be changed again", m.IsOpen && !game.Flying && m.Design.body == 2);
                m.Put(DesignParts.Of("ship-dome"));
                m.Finish();
                step = 4;
            }
        }

        static void Ended()
        {
            Expect("all of it was gone through", step == 4 && asked == answers.Length);
            Expect("the last change is kept", Read()?.In(PartSlot.Deck)?.id == "ship-dome");
            Expect("Play begins at the main menu again", !PlayFromMenu.On || AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == PlayFromMenu.MenuScene);
            Expect("no game was saved", File.GetLastWriteTime(SaveGame.FilePath) < System.Diagnostics.Process.GetCurrentProcess().StartTime);
            Debug.Log(Check + (fails == 0 ? "PASSED" : $"FAILED ({fails})"));
            EditorApplication.Exit(fails == 0 ? 0 : 1);
        }
    }

    public static partial class SporkBuilder
    {
        /// A picture of what is on the screen, for checks outside this class.
        internal static void Shoot(Canvas canvas, Camera cam, string name)
        {
            Directory.CreateDirectory("Logs/previews");
            UiKit.CaptureWith(canvas, cam);
            for (int i = 0; i < 4; i++) Render(cam, Path.GetFullPath("Logs/previews/" + name + ".png"));
        }
    }
}

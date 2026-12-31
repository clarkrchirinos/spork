using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The check and pictures of the tribe stage's small map.
    public static partial class SporkBuilder
    {
        /// Check: your village is on the map from the start, tribes from when they come (first the raft, then the village) until
        /// they are gone; everything is at its right place; a click takes the view there; other islands. Pictures 95.
        [MenuItem("Spork/Check Tribe Map")]
        public static void CheckTribeMap()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var made = TribeLibrary.All.ToList();
            TribeLibrary.UseForNow(TribeLibrary.StandIns());
            try
            {
                foreach (int island in new[] { 0, 7717 })
                {
                    var game = OpenTribeStage(island);
                    game.strangers.peaceful = true;
                    var map = game.hud.map;
                    var cam = game.view.Cam;
                    void Run(float secs) { for (float t = 0f; t < secs; t += 0.05f) game.Step(0.05f); }
                    void Shot(string file)
                    {
                        UiKit.CaptureWith(game.hud.Canvas, cam);
                        Render(cam, Path.Combine(outDir, file));
                        Render(cam, Path.Combine(outDir, file));
                        game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    }
                    // What the map says is the place of a spot.
                    bool At(Vector2 spot, Vector3 p) => FlatGap(map.PlaceAt(spot), p) < 1f;
                    Run(0.3f);
                    var all = game.strangers.tribes;
                    Expect($"island {island}: at first only your own village is on the map, at its right place", map.HomeShowing && At(map.HomeSpot, game.home.at) && !Enumerable.Range(0, 4).Any(map.Showing));
                    game.strangers.LevelUp();
                    Run(1f);
                    var a = all.First(t => t.Standing == Standing.Sailing);
                    int first = all.IndexOf(a);
                    var early = map.SpotOf(first);
                    Expect("a raft that comes is on it", map.Showing(first));
                    Run(6f);
                    Expect("and moves over the sea", a.Standing != Standing.Sailing || (map.SpotOf(first) - early).magnitude > 0.2f);
                    for (float s = 0f; s < 90f && !a.Here; s += 0.1f) game.strangers.Step(0.1f);
                    Run(0.1f);
                    Expect("then their village is, at its right place", a.Here && map.Showing(first) && At(map.SpotOf(first), a.at));
                    for (int i = 1; i < 4; i++) NextStrangers(game);
                    Run(0.1f);
                    Expect("all four are, each at its own place", all.Count == 4 && Enumerable.Range(0, 4).All(i => map.Showing(i) && At(map.SpotOf(i), all[i].at)));
                    game.view.LookAt(game.home.at, 34f);
                    game.view.Snap();
                    Run(0.1f);
                    Shot(island == 0 ? "95-map.png" : "95b-map-other-island.png");

                    // With the mouse, at the very edge of each sign.
                    void Press(Vector2 spot, bool drag = false)
                    {
                        var e = new UnityEngine.EventSystems.PointerEventData(null) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, position = map.transform.TransformPoint(spot) };
                        if (drag) map.OnDrag(e); else map.OnPointerDown(e);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        game.view.LookAt(Vector3.zero, 90f);
                        Press(map.SpotOf(i) + new Vector2(9f, -8f));
                        Press(map.SpotOf(i) + new Vector2(16f, -12f), true);
                        Expect($"a click on the sign of {all[i].Name} goes there, close up, and a shaky hand changes nothing", FlatGap(game.view.wantFocus, all[i].at) < 6f && game.view.wantDistance == TribeCamera.VillageDistance);
                    }
                    map.PointAt(1, true);
                    Run(0.3f);
                    Expect("the sign under the pointer says whose it is", map.NameShown == all[1].Name);
                    if (island == 0) Shot("95c-map-name.png");
                    map.PointAt(1, false);
                    Run(0.1f);
                    Expect("and only then", map.NameShown == "");
                    var middle = game.home.at * 0.5f;
                    map.Go(map.Spot(middle), false);
                    Expect("a click elsewhere goes just there", FlatGap(game.view.wantFocus, middle) < 1f);
                    map.Go(map.HomeSpot);
                    Expect("and one on your hut goes home", FlatGap(game.view.wantFocus, game.home.at) < 1f);
                    all[1].standing = (int)Standing.Left;
                    Run(0.1f);
                    Expect("whoever has left is off the map", !map.Showing(1) && map.Showing(0));
                    map.Toggle();
                    Run(0.1f);
                    Expect("M hides it", !map.Open);
                    map.Toggle();
                    Run(0.1f);
                    Expect("and brings it back", map.Open && map.HomeShowing);
                }
            }
            finally
            {
                TribeLibrary.UseForNow(made);
                Island.Use(0);
            }
            Debug.Log("[Spork] tribe map check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Spork.CreatureStage;
using Spork.FishStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.SpaceStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Easy, Regular and Hard.
    public static partial class SporkBuilder
    {
        /// Check: in every stage whatever hits you, or whoever is on your side, hurts half as much on Easy and twice as much on Hard; and what you hit is as strong as ever.
        [MenuItem("Spork/Check Difficulty")]
        public static void CheckDifficulty()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] difficulty: " + (ok ? "ok    " : "WRONG ") + what); }
            // hit: does it once, and tells how much is gone.
            void Three(string what, System.Func<float> hit, bool changes = true)
            {
                var gone = new float[3];
                for (int i = 0; i < 3; i++) { GameSettings.UseDifficulty((Difficulty)i); gone[i] = hit(); }
                GameSettings.UseDifficulty(Difficulty.Regular);
                bool ok = gone[1] > 0f && (changes ? Mathf.Abs(gone[0] / gone[1] - 0.5f) < 0.01f && Mathf.Abs(gone[2] / gone[1] - 2f) < 0.01f : Mathf.Abs(gone[0] - gone[1]) < 1e-4f && Mathf.Abs(gone[2] - gone[1]) < 1e-4f);
                Say(ok, $"{what}: easy {gone[0]:0.000}, regular {gone[1]:0.000}, hard {gone[2]:0.000}");
            }
            try
            {
                Say(GameSettings.Difficulty == Difficulty.Regular && GameSettings.Hurts == 1f, "whoever chooses nothing plays on Regular");
                AutoSave.On = false;
                SaveGame.pathOverride = TestSavePath(true);

                ReleaseUiInput();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var cell = Object.FindAnyObjectByType<CellStageGame>();
                if (CellStageGame.Instance != cell) cell.BuildWorld();
                cell.mode = CellStageGame.Mode.Swimming;
                float Cell(System.Action hit) { var p = cell.player; p.health = p.maxHealth; hit(); float gone = 1f - p.health / p.maxHealth; p.health = p.maxHealth; return gone; }
                Three("a cell is bitten", () => Cell(() => cell.player.Hurt(1f, Vector3.one)));
                Three("a cell is poisoned", () => Cell(() => cell.player.Poisoned(Vector3.one)));

                var fish = OpenFishStage();
                Three("a fish is bitten", () => { fish.player.health = 1f; fish.PlayerHurt(0.2f); return 1f - fish.player.health; });

                var tribe = OpenTribeStage();
                var yours = tribe.home.members[1];
                var other = tribe.villages.Where(v => v != tribe.home && v != tribe.pack).SelectMany(v => v.members).First();
                Three("one of your tribe is hit", () => { yours.health = 1f; yours.TakeHit(0.2f, other, Vector3.zero); return 1f - yours.health; });
                Three("one of another tribe is hit by yours", () => { other.health = 1f; other.TakeHit(0.2f, yours, Vector3.zero); return 1f - other.health; }, false);

                var war = OpenOutside();
                Three("you are shot in the war", () => { float full = war.player.health; war.player.Hurt(10f, Vector3.one * 9f); float gone = full - war.player.health; war.player.health = full; return gone; });
                var mate = war.camps.squad.members[0].soldier;
                Three("one of your squad is shot", () => { float full = mate.health; mate.Hurt(5f, mate.Feet + Vector3.forward * 5f); float gone = full - mate.health; mate.health = full; return gone; });

                var modern = OpenModernStage();
                var design = modern.data.modern.book[0];
                var at = modern.city.at + Vector3.back * 30f;
                var tank = modern.fleet.Add(design, at, 0f, 0);
                var foe = modern.fleet.Add(design, at + Vector3.right * 8f, 0f, 1);
                Three("a vehicle of yours is hit", () => { float full = tank.strength; modern.fleet.Hurt(tank, 1f, foe); float gone = full - tank.strength; tank.strength = full; return gone; });
                Three("a vehicle of theirs is hit", () => { float full = foe.strength; modern.fleet.Hurt(foe, 1f, tank); float gone = full - foe.strength; foe.strength = full; return gone; }, false);

                var g = OpenSpaceStage(null, Pilot("arms"));
                g.hud.lessons.End();
                Three("your ship's shield is hit", () => { g.shield = 1f; g.skies.Hurt(0.1f); return 1f - g.shield; });
                Three("your ship's hull is hit", () => { (g.shield, g.hull) = (0f, 1f); g.skies.Hurt(0.1f); return 1f - g.hull; });
                var v = Taken(Try(1, 11, 6301), 5);
                Three("you are hit on foot", () => { v.player.health = 1f; v.explore.Struck(0.2f, v.player.transform.position + Vector3.right); return 1f - v.player.health; });
                var part = v.explore.smother.roots[0];
                Three("you burn a root of the Smother", () => { float full = part.health; part.Hit(0.5f, v.explore.You, Weapon.Lance); float gone = full - part.health; part.health = full; return gone; }, false);
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            GameSettings.UseDefaults();
            SaveGame.pathOverride = null;
            Beasts.tame = false;
            Debug.Log("[Spork] difficulty check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the last fight on Easy, and on Hard, by a pretend player.
        public static void CheckBossEasy() => BossOn(Difficulty.Easy);
        public static void CheckBossHard() => BossOn(Difficulty.Hard);
        static void BossOn(Difficulty d)
        {
            int fails = 0;
            try
            {
                GameSettings.UseDifficulty(d);
                var v = Taken(Try(1, 11, 6301), 5, true);
                var x = v.explore;
                var s = x.smother;
                v.game.hud.lessons.End();
                foreach (var r in s.roots) { r.guards = 0; r.Hit(99f, x.You, Weapon.Lance); }
                s.knot.guards = 0;
                float took = 0f, low = 1f;
                int sank = 0;
                for (int i = 0; i < 12 && !s.done; i++)
                {
                    took += Duel(v, 600f, () => low = Mathf.Min(low, v.player.health));
                    if (s.done) break;
                    sank++;
                    Wait(v, 3f);
                }
                // (It can be won on every level, and nobody who dodges well sinks down on Easy.)
                bool ok = s.done && (d != Difficulty.Easy || sank == 0);
                if (!ok) fails++;
                Debug.Log($"[Spork] boss on {d}: {(ok ? "ok    " : "WRONG ")}{(s.done ? "beaten" : "not beaten")} in {took:0} seconds, sank down {sank} times, health at least {low:0%}");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            GameSettings.UseDefaults();
            Debug.Log($"[Spork] boss on {d} check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

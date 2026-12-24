using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.FishStage;
using Spork.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The finer look of the fish stage: pictures from all over the bay, and a check of what lives there.
    public static partial class SporkBuilder
    {
        /// Pictures 116-*: the start, along the sand, a reef, a rock, kelp, the cave, a shoal, a jellyfish, up at the light, the
        /// deep, the shallows and the fallen rock.
        public static void RenderSeaLook()
        {
            ShaderUtil.allowAsyncCompilation = false;
            string dir = Path.GetFullPath("Logs/previews");
            foreach (var f in Directory.GetFiles(dir, "116-*.png")) File.Delete(f);
            var game = OpenFishStage();
            var bay = game.bay;
            var cam = game.cam.Cam;
            game.hud.Show(false);
            for (int i = 0; i < 20; i++) game.Step(1f / 30f);
            void Shot(string name, Vector3 at, Vector3 look)
            {
                at.y = Mathf.Max(at.y, Bay.SeabedY(at.x, at.z) + 0.35f);
                cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
                game.view.Follow();
                foreach (var s in game.life.shoals) s.drawn.enabled = true;
                Render(cam, Path.Combine(dir, "116-" + name + ".png"));
            }
            game.cam.Snap();
            Shot("start", cam.transform.position, cam.transform.position + cam.transform.forward);
            Vector3 On(float x, float z, float up) => new Vector3(x, Bay.SeabedY(x, z) + up, z);
            var s0 = Bay.StartSpot;
            Shot("sand", On(s0.x + 1f, s0.z + 2f, 0.7f), On(s0.x - 2f, s0.z + 14f, 1.4f));
            Shot("reef", On(s0.x - 3f, s0.z + 3f, 1.5f), On(s0.x - 7.5f, s0.z + 9f, 0.5f));
            Shot("reef close", On(s0.x + 6f, s0.z + 7.5f, 0.9f), On(s0.x + 8.5f, s0.z + 11.5f, 0.45f));
            var rock = bay.rocks.OrderBy(r => (r.centre - s0).magnitude).First();
            var side = new Vector3(s0.x - rock.centre.x, 0f, s0.z - rock.centre.z).normalized;
            float wide = Mathf.Max(rock.radii.x, rock.radii.z);
            Shot("rock", rock.centre + side * (wide * 1.9f + 2f) + Vector3.up * 2f, rock.centre + Vector3.up * 0.4f);
            var top = bay.rocks.OrderByDescending(r => r.radii.y).First();
            Shot("big rock", top.centre + new Vector3(0.6f, 0.35f, -1f).normalized * (Mathf.Max(top.radii.x, top.radii.z) * 1.7f + 1f), top.centre);
            var kelp = bay.garden.kelp.Where(k => k.y < -13f).OrderByDescending(k => bay.garden.kelp.Count(o => (o - k).magnitude < 7f)).First();
            Shot("kelp", On(kelp.x + 6f, kelp.z - 9f, 2f), kelp + Vector3.up * 4.5f);
            Shot("kelp up", On(kelp.x + 1.5f, kelp.z - 3f, 1f), kelp + Vector3.up * 9f);
            Shot("cave", bay.caveCentre + bay.caveOpening * 20f + new Vector3(5f, 1f, 0f), bay.caveCentre);
            Shot("cave side", bay.caveCentre + Quaternion.Euler(0f, 100f, 0f) * new Vector3(bay.caveOpening.x, 0.15f, bay.caveOpening.z) * 16f, bay.caveCentre);
            var shoal = game.life.shoals[0].at.position;
            Shot("shoal", shoal + new Vector3(4.5f, -0.3f, -3.5f), shoal);
            var jelly = game.life.jellies.OrderBy(j => (j.position - s0).magnitude).First().position;
            Shot("jellyfish", jelly + new Vector3(3f, -0.8f, -5f), jelly);
            Shot("light", On(s0.x, s0.z, 3f), On(s0.x + 9f, s0.z + 30f, 17f));
            Shot("deep", On(10f, -88f, 2.2f), On(-10f, -60f, 2f));
            Shot("shallows", On(14f, 72f, 1.2f), On(4f, 96f, 1.2f));
            Shot("bay wall", On(62f, 10f, 3f), On(84f, 26f, 1f));
            Shot("beach", new Vector3(8f, 2.6f, 92f), new Vector3(-22f, 2f, 126f));
            Shot("beach ahead", new Vector3(0f, 2.2f, 100f), new Vector3(3f, 3.4f, 140f));
            Debug.Log("[Spork] sea look pictures saved");
        }

        /// Check: the bay is worked out on the other cores while the cell still swims, it comes out the same every time, and
        /// putting it up is then quick.
        [MenuItem("Spork/Check Bay Ahead")]
        public static void CheckBayAhead()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }

            // Which way the corners face is worked out here, not by Unity: it has to come to the same.
            foreach (var (what, shape) in new[] { ("a rock", Bay.RockShape(9)), ("the cave", Bay.CaveShape(Bay.CaveWay, out _).Smooth()), ("a tree", Tree()) })
            {
                var mesh = shape.Make();
                mesh.RecalculateNormals();
                var own = mesh.normals;
                float worst = 0f;
                for (int i = 0; i < own.Length; i++) if (own[i].sqrMagnitude > 0.5f) worst = Mathf.Max(worst, Vector3.Angle(own[i], shape.normals[i]));
                Expect($"{what} is lit as Unity would light it ({worst:0.00} degrees off at most)", worst < 2f);
                Object.DestroyImmediate(mesh);
            }
            Spork.Cell.Shape Tree()
            {
                var s = new Spork.Creature.Sculpt();
                s.Tube(new[] { Vector3.zero, Vector3.up, new Vector3(0.3f, 2f, 0f) }, new[] { 0.3f, 0.2f, 0.1f }, (k, o) => Spork.Creature.Sculpt.Ink.Skin());
                s.Ball(new Vector3(0.3f, 2.4f, 0f), new Vector3(1f, 0.7f, 0.9f), Spork.Creature.Sculpt.Ink.Skin());
                return s.Shape("tree").Smooth();
            }

            // In the last pool it starts by itself.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (BayShapes.Begun) BayShapes.Take();
            var cell = Object.FindAnyObjectByType<CellStageGame>();
            cell.BuildWorld();
            cell.LoadSave(new SaveData { cell = Spork.Cell.CellDesign.Starter(), dna = 50, zone = Zones.All.Length - 2, progress = 0.6f });
            bool early = BayShapes.Begun;
            cell.LoadSave(new SaveData { cell = Spork.Cell.CellDesign.Starter(), dna = 50, zone = Zones.All.Length - 1, progress = 0.9f });
            Expect("the bay is worked out from when the cell is in its last pool, not before", !early && BayShapes.Begun);
            var w = System.Diagnostics.Stopwatch.StartNew();
            var a = BayShapes.Take();
            Debug.Log($"[Spork] waited {w.ElapsedMilliseconds} ms for the rest of it");
            w.Restart();
            var b = BayShapes.Take();
            Debug.Log($"[Spork] all of it takes {w.ElapsedMilliseconds} ms on {BayShapes.Cores.MaxDegreeOfParallelism} cores: {a.Corners / 1000} thousand corners");
            Expect("it is the same bay every time", a.garden.spots.Count > 800 && a.garden.spots.SequenceEqual(b.garden.spots) && a.garden.kelp.SequenceEqual(b.garden.kelp) && a.garden.onCave.SequenceEqual(b.garden.onCave)
                && a.wood.at.SequenceEqual(b.wood.at) && a.rocks.Select(r => r.centre).SequenceEqual(b.rocks.Select(r => r.centre)) && a.Corners == b.Corners);

            // Going there: all of that is done, so there is little left to do.
            BayShapes.Prepare();
            while (!BayShapes.Ready) System.Threading.Thread.Sleep(5);
            var fish = OpenFishStage();
            Object.DestroyImmediate(fish.bay.gameObject);
            BayShapes.Prepare();
            while (!BayShapes.Ready) System.Threading.Thread.Sleep(5);
            var bay = new GameObject("Bay").AddComponent<Bay>();
            w.Restart();
            bay.Build(fish.sandMaterial, fish.rockMaterial, fish.caveMaterial, fish.waterMaterial, fish.stoneMaterial, fish.shellMaterial, fish.seaweedMaterial);
            // (Here everything goes up at once; in the game most of the garden comes later, a little in each picture.)
            Expect($"putting the whole bay up takes {w.ElapsedMilliseconds} ms", w.ElapsedMilliseconds < 350);
            Expect("it is given away, so it isn't kept for the rest of the game", !BayShapes.Begun);
            Debug.Log("[Spork] bay ahead check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the shoals, jellyfish, kelp and trees of the bay are where they should be and never in the way.
        [MenuItem("Spork/Check Sea Life")]
        public static void CheckSeaLife()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            foreach (var name in new[] { "SeaCoral", "SeaKelp", "SeaShoal", "SeaJelly" })
            {
                var m = Spork.Cell.Sea.Look(name);
                Expect($"the {name} look is there and its shader works", m != null && m.shader != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader));
            }
            var game = OpenFishStage();
            var bay = game.bay;
            var life = game.life;
            Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

            Expect($"{life.shoals.Count} shoals and {life.jellies.Count} jellyfish", life.shoals.Count == SeaLife.ShoalCount && life.jellies.Count == SeaLife.JellyCount);
            Expect("there is nothing about them to bump into or eat", life.GetComponentsInChildren<Collider>().Length == 0 && life.GetComponentsInChildren<FishFoodItem>().Length == 0);
            Expect("no jellyfish is in the sand, in a rock, or by the start or the cave", life.jellies.All(j => j.position.y > Bay.SeabedY(j.position.x, j.position.z) + 1.5f && j.position.y < Bay.WaterY - 1f && !bay.Blocked(j.position, 1f)
                && (Flat(j.position) - Flat(Bay.StartSpot)).magnitude > SeaLife.Clear - 0.1f && (Flat(j.position) - Bay.CaveSpot).magnitude > SeaLife.Clear - 0.1f));

            // Two minutes of swimming: always in the water, hardly ever through a rock.
            var far = new Vector3(0f, -5f, 500f);
            int steps = 0, inRock = 0, out_ = 0;
            float gone = 0f;
            var from = life.shoals.Select(s => s.at.position).ToList();
            var w = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 120 * 20; i++) life.Step(1f / 20f, far, far);
            double each = w.Elapsed.TotalMilliseconds / (120 * 20);
            for (int i = 0; i < 60 * 10; i++)
            {
                life.Step(1f / 10f, far, far);
                foreach (var s in life.shoals)
                {
                    var p = s.at.position;
                    steps++;
                    if (bay.Blocked(p, 0f)) inRock++;
                    if (p.y > Bay.WaterY - 1.5f || p.y < Bay.SeabedY(p.x, p.z) + 1.5f || Mathf.Abs(p.x) > Bay.HalfWidth || p.z < Bay.DeepZ || p.z > Bay.ShoreZ) out_++;
                }
            }
            for (int i = 0; i < from.Count; i++) gone += (life.shoals[i].at.position - from[i]).magnitude / from.Count;
            Debug.Log($"[Spork] shoals: {gone:0} m from where they began, in a rock {inRock} times of {steps}, {each:0.000} ms a step");
            Expect("the shoals swim about", gone > 8f);
            Expect("always in the water, inside the bay", out_ == 0);
            Expect("and round the rocks, not through them", inRock < steps * 0.02f);
            Expect("it takes hardly any time", each < 0.3);

            // A fish comes at a shoal: it scatters and gets away, and calms down again.
            var shy = life.shoals[2];
            var hunter = shy.at.position + new Vector3(3f, 0f, 0f);
            float calm = shy.look.GetFloat("_Spread");
            for (int i = 0; i < 40; i++) { hunter += (shy.at.position - hunter).normalized * 0.1f; life.Step(0.05f, hunter, hunter); }
            float gap = (shy.at.position - hunter).magnitude;
            Expect($"a shoal scatters and flees from a fish that comes close ({gap:0.0} m)", shy.look.GetFloat("_Spread") > calm + 0.2f && gap > 4.5f);
            for (int i = 0; i < 100; i++) life.Step(0.05f, far, hunter);
            Expect("and comes together again", shy.look.GetFloat("_Spread") < calm + 0.05f);
            life.Step(0.05f, far, new Vector3(0f, 0f, 900f));
            Expect("far off they aren't drawn", life.shoals.All(s => !s.drawn.enabled));

            // Kelp: tall, under water, not over the way into the cave.
            var g = bay.garden;
            Expect($"{g.kelp.Count} kelp plants grow in the bay", g.kelp.Count > 60);
            Expect("and none in front of the cave's mouth, or where the fish starts", g.kelp.All(k => (Flat(k) - Flat(Bay.StartSpot)).magnitude > 7f && (Flat(k) - Bay.CaveSpot).magnitude > 13f
                && ((Flat(k) - Bay.CaveSpot).magnitude > 30f || Vector2.Angle(Flat(k) - Bay.CaveSpot, Flat(bay.caveOpening)) > 50f)));
            var tops = g.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("kelp")).ToList();
            Expect("it stays under the water", tops.Count > 0 && tops.All(r => r.bounds.max.y < Bay.WaterY + 0.4f));
            Expect($"{g.onCave.Count} things grow on the cave, clear of its mouth", g.onCave.Count > 15 && g.onCave.All(p => Vector3.Angle(p - bay.caveCentre, bay.caveOpening) > SeaGarden.MouthClear - 1f && (p - bay.caveCentre).magnitude > Bay.CaveOuter - 0.6f));

            // The trees: on the grass, and the way up the beach is open.
            Expect($"{bay.trees.Count} trees stand on the shore", bay.trees.Count > 35 && bay.trees.All(t => Bay.IsGrass(t.x, t.z)));
            Expect("none in the way up the beach", bay.trees.All(t => t.z < Bay.ShoreZ + 19f || Mathf.Abs(t.x) > BeachTrees.Way));
            Debug.Log("[Spork] sea life check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Spork.Cell;
using Spork.Gameplay;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Spork.EditorTools
{
    /// The cell stage as it is played: how long the thinking of one frame takes, part by part, in every zone.
    public static partial class SporkBuilder
    {
        /// Runs what Unity runs in every frame for everything of this kind; returns the milliseconds.
        static double FrameOf(Type kind, string method)
        {
            var m = kind.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
            if (m == null) return 0;
            var all = Object.FindObjectsByType(kind, FindObjectsSortMode.None).OfType<Behaviour>().Where(b => b.isActiveAndEnabled)
                .Select(b => (Action)Delegate.CreateDelegate(typeof(Action), b, m)).ToArray();
            var sw = Stopwatch.StartNew();
            foreach (var a in all) a();
            return sw.Elapsed.TotalMilliseconds;
        }

        static readonly Type[] CellFrame = { typeof(CreatureCell), typeof(CreatureSpawner), typeof(CellBody), typeof(ObstacleField), typeof(Obstacle), typeof(FoodSpawner), typeof(FoodItem),
            typeof(CurrentField), typeof(Decor), typeof(PoisonTrail), typeof(SparkShocks), typeof(PartDrops), typeof(AsteroidChunks), typeof(RenderDistance), typeof(PlayerCell), typeof(Courtship), typeof(CellSounds), typeof(Spork.UI.Hud) };

        /// Not a check: says what each part of a frame in the cell stage costs.
        public static void MeasureCellSpeed()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            try
            {
            for (int z = 0; z < Zones.All.Length; z++)
            {
                game.LoadSave(new SaveData { cell = CellDesign.Starter(), dna = 50, zone = z, progress = (z + 0.1f) / Zones.All.Length });
                game.safeUntil = float.MaxValue;
                game.renderDistance.Check();
                var times = new Dictionary<string, double>();
                const int Frames = 12;
                long bytes = 0;
                for (int i = 0; i < Frames; i++)
                {
                    PoolFrame.held = z * 100 + i;
                    long was = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                    foreach (var method in new[] { "Update", "LateUpdate" })
                        foreach (var t in CellFrame)
                        {
                            double ms = FrameOf(t, method);
                            if (i < 2) continue;
                            times.TryGetValue(t.Name, out double old);
                            times[t.Name] = old + ms / (Frames - 2);
                        }
                    bytes = Math.Max(bytes, UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - was);
                }
                var shown = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled).ToList();
                Debug.Log($"[Spork] cell speed, zone {z}: {times.Values.Sum():0.0} ms a frame: " + string.Join(", ", times.OrderByDescending(p => p.Value).Where(p => p.Value > 0.02).Select(p => $"{p.Key} {p.Value:0.00}")));
                Debug.Log($"[Spork] cell speed, zone {z}: {shown.Count} things drawn of {Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length}; creatures {shown.Count(r => r.GetComponentInParent<CreatureCell>() != null)}, food {shown.Count(r => r.GetComponentInParent<FoodItem>() != null)}, obstacles {shown.Count(r => r.GetComponentInParent<Obstacle>() != null)}, water {shown.Count(r => r.GetComponentInParent<Decor>() != null)}, currents {shown.Count(r => r.GetComponentInParent<CurrentField>() != null)}; "
                    + "most in one creature: " + game.creatures.creatures.Max(c => c.GetComponentsInChildren<Renderer>().Length));
            }
            }
            finally { PoolFrame.held = null; }
        }

        /// Check: a frame of the cell stage is thought out quickly, even with the water full of poison, and nothing is overlooked
        /// by looking only at what is near.
        [UnityEditor.MenuItem("Spork/Check Cell Speed")]
        public static void CheckCellSpeed()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            var rnd = new System.Random(4);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            try
            {
                for (int z = 0; z < Zones.All.Length; z++)
                {
                    game.LoadSave(new SaveData { cell = CellDesign.Starter(), dna = 50, zone = z, progress = (z + 0.1f) / Zones.All.Length });
                    game.safeUntil = float.MaxValue;
                    game.renderDistance.Check();

                    // Food: what the squares give is all there is within reach.
                    PoolFrame.held = z * 1000;
                    var near = new List<FoodItem>();
                    int missed = 0, looked = 0, there = 0;
                    for (int i = 0; i < 150; i++)
                    {
                        var at = new Vector3(R(-110f, 110f), 0f, R(-110f, 110f));
                        float reach = R(0.5f, 9f);
                        game.food.Near(at, reach, near);
                        looked += near.Count;
                        foreach (var f in game.food.items)
                            if (f.gameObject.activeSelf && Vector3.Distance(f.transform.position, at) < reach + f.Radius) { there++; if (!near.Contains(f)) missed++; }
                    }
                    Expect($"pool {z}: all food within reach is found ({there}), without looking at everything ({looked / 150} of {game.food.items.Count})", missed == 0 && there > 0 && looked / 150 < game.food.items.Count / 4);

                    // The water full of poison: whoever sits in a puff is stung, whoever is clear of them all isn't.
                    var cells = game.creatures.creatures.Where(c => c != null && c.Alive).ToList();
                    game.poison.Clear();
                    PoolFrame.held = z * 1000 + 1;
                    foreach (var c in cells.Take(cells.Count / 2)) game.poison.clouds.Add(new PoisonTrail.Cloud { at = c.transform.position, radius = 0.4f, age = 1f, owner = game.player });
                    int half = game.poison.clouds.Count;
                    for (int tries = 0; game.poison.clouds.Count < 1200 && tries < 20000; tries++)
                    {
                        var at = new Vector3(R(-120f, 120f), 0f, R(-120f, 120f));
                        if (cells.All(c => Vector3.Distance(c.transform.position, at) > 8f)) game.poison.clouds.Add(new PoisonTrail.Cloud { at = at, radius = 0.5f, age = 1f, owner = game.player });
                    }
                    bool Clear(Vector3 at) => cells.Take(half).All(o => Vector3.Distance(o.transform.position, at) > 8f);
                    int stung = 0, wrong = 0, clear = 0;
                    var sw = Stopwatch.StartNew();
                    for (int i = 0; i < cells.Count; i++)
                    {
                        bool now = game.poison.InPoison(cells[i], cells[i].body, false, out _);
                        if (i < half) { if (now) stung++; }
                        else if (Clear(cells[i].transform.position)) { clear++; if (now) wrong++; }
                    }
                    double ms = sw.Elapsed.TotalMilliseconds;
                    Expect($"pool {z}: with {game.poison.clouds.Count} puffs of poison, {stung} of {half} cells in one are stung, and {wrong} of {clear} others ({ms:0.0} ms)", stung == half && wrong == 0 && ms < 5);
                    // (Those were put there without a picture.)
                    game.poison.clouds.Clear();
                    game.poison.Clear();

                    double all = 0;
                    const int Warm = 4, Frames = 16;
                    for (int i = 0; i < Frames; i++)
                    {
                        PoolFrame.held = z * 1000 + 2 + i;
                        double ms1 = 0;
                        foreach (var method in new[] { "Update", "LateUpdate" }) foreach (var t in CellFrame) ms1 += FrameOf(t, method);
                        if (i >= Warm) all += ms1 / (Frames - Warm);
                    }
                    Expect($"pool {z}: {cells.Count} cells and all the rest are thought out in {all:0.0} ms a frame", all < 8);
                }
            }
            finally { PoolFrame.held = null; }
            Debug.Log("[Spork] cell speed check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

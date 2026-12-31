using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.FishStage
{
    /// Everything in the bay that takes a while to work out: where its rocks and plants go, and their shapes. It is worked out on
    /// the computer's other cores, before the fish gets there (see Prepare), so nobody has to wait for it.
    public class BayShapes
    {
        const int Seed = 11;

        public struct RockSpot { public Vector3 centre, radii; public Quaternion turn; public int seed; }
        public struct Laid { public bool shell; public Vector3 at; public Quaternion turn; public float size; }

        /// The big rocks and where they stand, what lies in the sand, and where the kelp grows.
        public readonly List<RockSpot> rocks = new List<RockSpot>();
        public readonly List<Laid> laid = new List<Laid>();
        public readonly List<Vector2> kelpBeds = new List<Vector2>();
        /// The shapes of the rocks and of the rubble round them, by their seeds.
        public readonly Dictionary<int, Shape> rockShapes = new Dictionary<int, Shape>();
        public Shape cave, ground, hills;
        public Vector2[] caveUv;
        public Joined[] blades;
        public BeachTrees.Wood wood;
        public SeaGarden.Bed garden;

        static Task<BayShapes> task;

        /// Starts working it all out, unless that has been done or is going on. The game goes on meanwhile.
        public static void Prepare()
        {
            if (task != null) return;
            // (What these know from the start is made here, as some of that can't be done on another core.)
            foreach (var type in new[] { typeof(Bay), typeof(SeaGarden), typeof(BeachTrees), typeof(Island), typeof(Joined) }) RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            task = Task.Run(() => new BayShapes());
        }

        public static bool Begun => task != null;
        public static bool Ready => task != null && task.IsCompleted;
        /// How many corners it has, all joined meshes together (for the checks).
        public int Corners => garden.Corners + wood.parts.Values.Sum(p => p.Corners) + blades.Sum(b => b.Corners);

        /// All of it, as soon as it is ready. It is given away: the next time it is worked out again.
        public static BayShapes Take()
        {
            Prepare();
            var made = task;
            task = null;
            return made.GetAwaiter().GetResult();
        }

        /// (A few cores stay free for the game that is going on.)
        public static readonly ParallelOptions Cores = new ParallelOptions { MaxDegreeOfParallelism = Mathf.Clamp(System.Environment.ProcessorCount / 2, 1, 6) };

        BayShapes()
        {
            Place();
            // Those that need nothing of each other at the same time, the long ones first.
            var seeds = new List<(int seed, bool rubble)>();
            foreach (var r in rocks)
            {
                seeds.Add((r.seed, false));
                for (int i = 0; i < Bay.RubblePerRock; i++) seeds.Add((Bay.RubbleSeed(r.seed, i), true));
            }
            var stones = new Shape[seeds.Count];
            var jobs = new List<System.Action>
            {
                () => wood = BeachTrees.Grow(),
                () => blades = Bay.GrassBladeShapes(),
                () => ground = Bay.GrassGroundShape(false),
                () => hills = Bay.GrassGroundShape(true),
                () => cave = Bay.CaveShape(Bay.CaveWay, out caveUv)
            };
            foreach (var one in SeaGarden.Models()) jobs.Add(one);
            for (int i = 0; i < seeds.Count; i++)
            {
                int k = i;
                jobs.Add(() => stones[k] = seeds[k].rubble ? Bay.RubbleShape(seeds[k].seed) : Bay.RockShape(seeds[k].seed));
            }
            Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(jobs, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering), Cores, job => job());
            for (int i = 0; i < seeds.Count; i++) rockShapes[seeds[i].seed] = stones[i];
            garden = SeaGarden.PlantBay(this);
        }

        void Place()
        {
            var rnd = new System.Random(Seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var start = new Vector2(Bay.StartSpot.x, Bay.StartSpot.z);

            // Big rocks, kept clear of the cave, the start spot and the beach.
            int tries = 0;
            while (rocks.Count < 34 && tries++ < 500)
            {
                var x = R(-Bay.HalfWidth + 6f, Bay.HalfWidth - 6f);
                var z = R(Bay.DeepZ + 8f, Bay.ShoreZ - 10f);
                var p = new Vector2(x, z);
                if ((p - Bay.CaveSpot).magnitude < 18f || (p - start).magnitude < 14f) continue;
                if (rocks.Exists(r => (new Vector2(r.centre.x, r.centre.z) - p).magnitude < 12f)) continue;
                float s = R(2.2f, 6.5f);
                var radii = new Vector3(s * R(0.9f, 1.5f), s * R(0.55f, 1.1f), s * R(0.9f, 1.5f));
                rocks.Add(new RockSpot { centre = new Vector3(x, Bay.SeabedY(x, z) + radii.y * 0.25f, z), radii = radii, turn = Quaternion.Euler(0f, R(0f, 360f), 0f), seed = rocks.Count + 5 });
            }

            // Stones and shells set into the sand, lying flat, at a random turn.
            for (int i = 0; i < 90; i++)
            {
                var x = R(-Bay.HalfWidth + 4f, Bay.HalfWidth - 4f);
                var z = R(Bay.DeepZ + 4f, Bay.ShoreZ + 2f);
                laid.Add(new Laid { shell = i % 3 == 0, at = new Vector3(x, Bay.SeabedY(x, z) + 0.04f, z), turn = Quaternion.LookRotation(-Bay.SeabedNormal(x, z), Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward), size = R(0.7f, 1.6f) });
            }

            // Tall kelp in clumps (just for looks, and nothing like the seaweed that can be eaten).
            for (int c = 0; c < 30; c++) kelpBeds.Add(new Vector2(R(-Bay.HalfWidth + 10f, Bay.HalfWidth - 10f), R(Bay.DeepZ + 10f, Bay.ShoreZ - 14f)));
        }
    }
}

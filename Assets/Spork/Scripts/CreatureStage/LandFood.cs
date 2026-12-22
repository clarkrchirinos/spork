using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.CreatureStage
{
    public enum LandFoodKind { Fruit, Meat }

    /// A bit of food lying on the ground: fruit shaken off a tree, or meat from a beaten creature.
    public class LandFoodItem
    {
        public LandFoodKind kind;
        public Transform model;
        public Vector3 at;
        /// Falling from the tree: where it started and how far through the fall it is (1 = on the ground).
        public Vector3 from;
        public float fall = 1f;
        /// When it goes off (rots away) if nobody eats it.
        public float until;
        public bool Active => model != null && model.gameObject.activeSelf;
        public bool Landed => fall >= 1f;
    }

    /// The food of the creature stage. Plant-eaters shake fruit off trees (left click next to the trunk) and eat it off
    /// the ground, or eat berries straight off the low bushes. Meat-eaters eat the meat that beaten creatures drop.
    /// Each area has its own fruit: plums on the purple beach, pods in the blue forest, gourds in the orange hills.
    public class LandFood : MonoBehaviour
    {
        public class FruitTree
        {
            public Island.Obstacle o;
            public Transform hanging;
            public bool ripe = true;
            public float regrowAt;
            /// How many fruit hang in it (arms pick them one at a time; shaking drops them).
            public int left = DropMax;
        }

        public class Bush
        {
            public Vector3 at;
            public int area;
            public Transform model;
            public readonly List<Transform> berries = new List<Transform>();
            public int left;
            public float regrowAt;
        }

        public readonly List<FruitTree> trees = new List<FruitTree>();
        public readonly List<Bush> bushes = new List<Bush>();
        public readonly List<LandFoodItem> items = new List<LandFoodItem>();
        Island island;
        float clock;

        /// How long a tree takes to grow its fruit again, how long fruit and meat lie before going off, and how long a
        /// bush takes to grow a berry back.
        public const float TreeRegrow = 60f, FruitLasts = 60f, MeatLasts = 90f, BushRegrow = 30f, FallTime = 0.55f;
        public const int BushCount = 90, BerriesPerBush = 4;
        /// How close to a trunk the creature has to be to shake it (added to the trunk's and the creature's size).
        public const float ShakeReach = 1.4f;
        /// Fruit drop from a shaken tree: how many, and how far from the trunk they land.
        public const int DropMin = 2, DropMax = 4;
        public const float DropNear = 1.1f, DropFar = 2.6f;
        /// Things further than this from the camera aren't drawn.
        public const float ShowDistance = 140f;

        /// All fruit is red (the user's choice); each area still has its own fruit shape.
        public static readonly Color[] FruitColor = { new Color(0.85f, 0.1f, 0.12f), new Color(0.85f, 0.1f, 0.12f), new Color(0.85f, 0.1f, 0.12f) };
        public static readonly string[] FruitName = { "plum", "pod", "gourd" };

        public void Init(Island i, int seed = 21)
        {
            island = i;
            trees.Clear();
            bushes.Clear();
            items.Clear();
            for (int c = transform.childCount - 1; c >= 0; c--) CellAssets.Kill(transform.GetChild(c).gameObject);
            CellAssets.shareTints = true;
            try
            {
                foreach (var o in island.obstacles)
                {
                    if (!o.tree || !o.fruit) continue;
                    var t = new FruitTree { o = o, hanging = Hanging(o) };
                    trees.Add(t);
                }
                PlantBushes(new System.Random(unchecked(seed + Island.Map)));
            }
            finally { CellAssets.shareTints = false; }
        }

        static Mesh FruitMesh(int kind) => MeshKit.Cached("landFruit" + kind, b =>
        {
            switch (kind)
            {
                case 0: MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.16f, 0.18f, 0.16f)), 8, 5); break;
                case 1: MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.11f, 0.26f, 0.11f)), 7, 6); break;
                default:
                    // A gourd: a flattened, ridged ball.
                    MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.22f, 0.16f, 0.22f)), 10, 5, 0.08f, 4);
                    break;
            }
            // A little stalk.
            MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, kind == 1 ? 0.24f : 0.14f, 0f), new Vector3(-90f, 0f, 0f), Vector3.one), 4, 0.02f, 0.08f, 0.012f);
        });

        Transform Model(string name, Mesh mesh, Color c, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = CellAssets.part;
            CellAssets.Tint(r, c);
            return go.transform;
        }

        /// The fruit hanging in a tree's leaves: one model per tree, hidden when it's been shaken bare.
        Transform Hanging(Island.Obstacle o)
        {
            int kind = o.kind;
            var mesh = MeshKit.Cached("hangingFruit" + kind, b =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + 0.4f;
                    var at = new Vector3(Mathf.Cos(a) * 0.9f, -0.15f * (i % 2), Mathf.Sin(a) * 0.9f);
                    float s = kind == 2 ? 0.8f : 1f;
                    MeshKit.Sphere(b, MeshKit.TRS(at, Vector3.zero, kind == 1 ? new Vector3(0.11f, 0.26f, 0.11f) * 1.3f : new Vector3(0.16f, 0.18f, 0.16f) * 1.3f * s), 7, 5);
                }
            });
            var t = Model("fruit in " + o.model.name, mesh, FruitColor[kind]);
            t.position = new Vector3(o.at.x, o.crown - 0.2f, o.at.y);
            t.localScale = new Vector3(o.spread, 1f, o.spread);
            return t;
        }

        /// A bush: a short woody stem under a cluster of small leafy balls, with little pointed leaves sticking out all
        /// round, so it reads as a plant and not a rock.
        static Mesh BushMesh(int variant) => MeshKit.Cached("bushLeaves" + variant, b =>
        {
            var r = new System.Random(31 + variant);
            float F() => (float)r.NextDouble();
            // The leafy balls: one in the middle and a ring round it.
            MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(0.46f, 0.4f, 0.46f)), 9, 6, 0.06f, 9 + variant);
            int ring = 6;
            for (int i = 0; i < ring; i++)
            {
                float a = i * Mathf.PI * 2f / ring + F() * 0.5f;
                float s = 0.26f + F() * 0.1f;
                var at = new Vector3(Mathf.Cos(a) * 0.48f, 0.38f + F() * 0.28f, Mathf.Sin(a) * 0.48f);
                MeshKit.Sphere(b, MeshKit.TRS(at, Vector3.zero, new Vector3(s, s * 0.85f, s)), 7, 5, 0.05f, 12 + i + variant);
            }
            // Pointed leaves poking out of the balls.
            for (int i = 0; i < 22; i++)
            {
                float a = F() * Mathf.PI * 2f, up = Mathf.Lerp(-10f, 70f, F());
                var dir = Quaternion.Euler(-up, a * Mathf.Rad2Deg, 0f) * Vector3.forward;
                var at = new Vector3(0f, 0.5f, 0f) + dir * (0.55f + F() * 0.15f);
                MeshKit.Cone(b, Matrix4x4.TRS(at, Quaternion.LookRotation(dir), Vector3.one), 3, 0.07f, 0.24f);
            }
        });

        static Mesh BushStem => MeshKit.Cached("bushStem", b =>
        {
            MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(-90f, 0f, 0f), Vector3.one), 5, 0.08f, 0.45f, 0.05f);
            MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.15f, 0f), new Vector3(-50f, 40f, 0f), Vector3.one), 4, 0.04f, 0.35f, 0.02f);
            MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.12f, 0f), new Vector3(-55f, 200f, 0f), Vector3.one), 4, 0.04f, 0.32f, 0.02f);
        });

        /// The leaf colour of the bushes in each area: fresh greens, unlike the grey rocks.
        /// Not green: pink on the purple beach, violet in the blue forest, golden in the orange hills.
        public static readonly Color[] BushColor = { new Color(0.93f, 0.45f, 0.68f), new Color(0.6f, 0.42f, 0.9f), new Color(0.95f, 0.78f, 0.28f) };

        void PlantBushes(System.Random rnd)
        {
            int made = 0;
            for (int tries = 0; made < BushCount && tries < BushCount * 40; tries++)
            {
                float x = ((float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius, z = ((float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius;
                if (Island.Out(x, z) > 0.88f) continue;
                float y = Island.Height(x, z);
                if (y < Island.WaterY(x, z) + 1.2f || Island.Normal(x, z).y < 0.85f) continue;
                var p = new Vector3(x, y, z);
                if (island.InObstacle(p, 2f, out _)) continue;
                bool near = false;
                foreach (var other in bushes) if ((other.at - p).sqrMagnitude < 36f) { near = true; break; }
                if (near) continue;
                int area = (int)Island.AreaAt(x, z);
                var bush = new Bush { at = p, area = area, left = BerriesPerBush };
                bush.model = Model("bush", BushMesh(made % 3), Color.Lerp(BushColor[area], Color.white, (float)rnd.NextDouble() * 0.12f));
                Model("stem", BushStem, Island.Bark, bush.model);
                bush.model.position = p;
                bush.model.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                for (int i = 0; i < BerriesPerBush; i++)
                {
                    float a = i * Mathf.PI * 2f / BerriesPerBush + 0.3f;
                    var berry = Model("berry", FruitMesh(area), FruitColor[area], bush.model);
                    berry.localPosition = new Vector3(Mathf.Cos(a) * 0.74f, 0.48f + (i % 2) * 0.2f, Mathf.Sin(a) * 0.74f);
                    berry.localScale = Vector3.one * 0.8f;
                    bush.berries.Add(berry);
                }
                bushes.Add(bush);
                made++;
            }
        }

        // ---------- Shaking trees ----------

        /// The ripe tree whose trunk is within reach of a creature at `at` (or null).
        public FruitTree TreeInReach(Vector3 at, float radius)
        {
            FruitTree best = null;
            float bestGap = float.MaxValue;
            var q = new Vector2(at.x, at.z);
            foreach (var t in trees)
            {
                float gap = (t.o.at - q).magnitude - t.o.radius - radius;
                if (gap < ShakeReach && gap < bestGap) { best = t; bestGap = gap; }
            }
            return best;
        }

        /// Shakes a tree: if it has fruit, 2 to 4 fall from its leaves and land round the trunk. Returns how many fell.
        public int Shake(FruitTree t, System.Random rnd = null)
        {
            if (t == null || !t.ripe) return 0;
            rnd = rnd ?? new System.Random((int)(clock * 1000f) + trees.IndexOf(t) * 7919);
            int n = Mathf.Min(t.left, rnd.Next(DropMin, DropMax + 1));
            for (int i = 0; i < n; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = t.o.radius + DropNear + (float)rnd.NextDouble() * (DropFar - DropNear);
                float x = t.o.at.x + Mathf.Cos(a) * r, z = t.o.at.y + Mathf.Sin(a) * r;
                var land = new Vector3(x, Island.Height(x, z), z);
                var from = new Vector3(t.o.at.x + Mathf.Cos(a) * t.o.spread * 0.8f, t.o.crown, t.o.at.y + Mathf.Sin(a) * t.o.spread * 0.8f);
                Add(LandFoodKind.Fruit, t.o.kind, land, from);
            }
            Bare(t);
            return n;
        }

        void Bare(FruitTree t)
        {
            t.left = 0;
            t.ripe = false;
            t.regrowAt = clock + TreeRegrow;
            t.hanging.gameObject.SetActive(false);
        }

        /// Picks one fruit off a tree (with arms). Returns false if it had none. The last one leaves the tree bare.
        public bool Pick(FruitTree t)
        {
            if (t == null || !t.ripe || t.left <= 0) return false;
            t.left--;
            if (t.left == 0) Bare(t);
            return true;
        }

        /// Where a tree's fruit hangs (for the arms to reach to).
        public Vector3 FruitSpot(FruitTree t, Vector3 from)
        {
            var dir = new Vector2(from.x - t.o.at.x, from.z - t.o.at.y).normalized;
            return new Vector3(t.o.at.x + dir.x * t.o.spread * 0.8f, t.o.crown - 0.2f, t.o.at.y + dir.y * t.o.spread * 0.8f);
        }

        LandFoodItem Add(LandFoodKind kind, int area, Vector3 land, Vector3 from)
        {
            Transform model;
            if (kind == LandFoodKind.Meat)
            {
                model = new GameObject("meat").transform;
                model.SetParent(transform, false);
                Spork.FishStage.FishFood.MakeMeatChunk(model, items.Count);
                model.localScale = Vector3.one * 0.85f;
            }
            else model = Model(FruitName[area], FruitMesh(area), FruitColor[area]);
            model.position = from;
            var item = new LandFoodItem
            {
                kind = kind, model = model, at = land, from = from, fall = (from - land).sqrMagnitude > 0.01f ? 0f : 1f,
                until = clock + (kind == LandFoodKind.Meat ? MeatLasts : FruitLasts),
            };
            items.Add(item);
            return item;
        }

        /// A fruit of an area (0 plum, 1 pod, 2 gourd) lying on the ground at `at`.
        public LandFoodItem DropFruit(Vector3 at, int area)
        {
            var land = new Vector3(at.x, Island.Height(at.x, at.z), at.z);
            var f = Add(LandFoodKind.Fruit, Mathf.Clamp(area, 0, 2), land, land);
            f.model.position = land + Vector3.up * 0.14f;
            return f;
        }

        /// A beaten creature drops a chunk of meat where it fell.
        public LandFoodItem DropMeat(Vector3 at) => Add(LandFoodKind.Meat, 0, new Vector3(at.x, Island.Height(at.x, at.z) + 0.25f, at.z), new Vector3(at.x, Island.Height(at.x, at.z) + 0.25f, at.z));

        // ---------- Eating ----------

        /// Food on the ground the mouth can reach (only kinds this mouth eats), or null.
        public LandFoodItem Reachable(Vector3 mouth, float reach, bool plants, bool meat)
        {
            LandFoodItem best = null;
            float bestD = float.MaxValue;
            foreach (var f in items)
            {
                if (!f.Active || !f.Landed) continue;
                if (f.kind == LandFoodKind.Fruit ? !plants : !meat) continue;
                // Close on the ground (the mouth can be above it: the creature bends down to eat).
                var d = new Vector2(f.at.x - mouth.x, f.at.z - mouth.z).magnitude;
                if (d < reach + 0.25f && mouth.y - f.at.y < 2.5f && d < bestD) { best = f; bestD = d; }
            }
            return best;
        }

        public void Eat(LandFoodItem f)
        {
            if (f == null || f.model == null) return;
            CellAssets.Kill(f.model.gameObject);
            f.model = null;
            items.Remove(f);
        }

        /// A bush with berries left that the mouth can reach (or null).
        public Bush BushInReach(Vector3 mouth, float reach)
        {
            foreach (var b in bushes)
                if (b.left > 0 && new Vector2(b.at.x - mouth.x, b.at.z - mouth.z).magnitude < reach + 0.9f) return b;
            return null;
        }

        /// Takes one berry off a bush. Returns false if it was bare.
        public bool EatBerry(Bush b)
        {
            if (b == null || b.left <= 0) return false;
            b.left--;
            b.berries[b.left].gameObject.SetActive(false);
            if (b.regrowAt <= clock) b.regrowAt = clock + BushRegrow;
            return true;
        }

        public void Step(float dt, Camera cam)
        {
            clock += dt;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var f = items[i];
                if (f.model == null) { items.RemoveAt(i); continue; }
                if (f.fall < 1f)
                {
                    f.fall = Mathf.Min(1f, f.fall + dt / FallTime);
                    float k = f.fall * f.fall;
                    f.model.position = Vector3.Lerp(f.from, f.at, k) + Vector3.up * Mathf.Sin(f.fall * Mathf.PI) * 0.4f * (1f - f.fall);
                    if (f.fall >= 1f) f.model.position = f.at + Vector3.up * (f.kind == LandFoodKind.Fruit ? 0.14f : 0f);
                }
                if (clock > f.until) Eat(f);
            }
            foreach (var t in trees)
                if (!t.ripe && clock >= t.regrowAt) { t.ripe = true; t.left = DropMax; t.hanging.gameObject.SetActive(true); }
            foreach (var b in bushes)
                if (b.left < BerriesPerBush && clock >= b.regrowAt)
                {
                    b.berries[b.left].gameObject.SetActive(true);
                    b.left++;
                    b.regrowAt = clock + BushRegrow;
                }
            if (cam == null) return;
            // Far fruit and bushes aren't drawn.
            var c = cam.transform.position;
            float far = ShowDistance * ShowDistance;
            foreach (var t in trees)
                if (t.ripe) t.hanging.gameObject.SetActive((t.hanging.position - c).sqrMagnitude < far);
            foreach (var b in bushes) b.model.gameObject.SetActive((b.at - c).sqrMagnitude < far);
        }

        public int RipeTrees { get { int n = 0; foreach (var t in trees) if (t.ripe) n++; return n; } }
    }
}

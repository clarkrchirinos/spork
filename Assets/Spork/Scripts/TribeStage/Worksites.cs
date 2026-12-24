using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What lies in a village's stores. (Food, the last, is not a heap of its own: it is fruit, meat or fish, whichever there is
    /// most of.)
    public enum Good { Fruit, Wood, Stone, Shell, Meat, Hide, Fish, Food }
    public enum Work { Fruit, Shell, Wood, Stone, Hunt, Build, Fish, Garden, Think, Bring, Lead, Help, Dropped }

    /// One thing a member can work at: a tree, a rock, a bush, a shell, a wild creature, or a building going up.
    public class Worksite
    {
        public Work work;
        /// Where it is, and how far from its middle one stands to work at it.
        public Vector3 at;
        public float radius;
        /// For the pointer: the ball round it that counts as pointing at it.
        public Vector3 middle;
        public float size;
        public LandFood.FruitTree tree;
        public LandFood.Bush bush;
        public Transform shell;
        public Member prey;
        public Building building;
        public ThinkingStone stone;
        /// For a tribe of strangers: what is brought to them (as a gift, or what they asked for), and whether it got there.
        public StrangerTribe tribe;
        public Good good;
        public int much;
        public bool gift, done;
        /// The place to stand, if there is only one (on the shore, to fish); and the fish swimming there.
        public Vector3? stand;
        public Transform fish;
        /// Who is on the way to it or at it (nobody else goes there by itself; many can build and hunt together).
        public Member taken;
        /// Bare until then (a shell that was picked up).
        public float bareUntil;
        /// Somebody couldn't get there: nobody goes there by itself until then.
        public float skipUntil;

        public Vector3 At => prey != null ? prey.Position : at;

        public bool Ready(float clock) => work switch
        {
            Work.Fruit => tree != null ? tree.ripe && tree.left > 0 : bush.left > 0,
            Work.Shell => clock >= bareUntil,
            Work.Hunt => prey != null && !prey.Gone,
            Work.Build => building != null && !building.Done && building.owed <= 0,
            Work.Fish => fish.gameObject.activeSelf,
            Work.Garden => building.crop >= Brings,
            Work.Think => stone.lying.HasValue,
            Work.Lead => tribe.favour.Ask == Ask.Lost,
            Work.Help => tribe.favour.Ask == Ask.Help,
            _ => true,
        };

        public bool Free(Member m) => work == Work.Build || work == Work.Hunt || work == Work.Help || taken == null || taken == m;

        public Good Gives => work switch { Work.Wood => Good.Wood, Work.Stone => Good.Stone, Work.Shell => Good.Shell, Work.Hunt => TribeDiet.Meat ? Good.Meat : Good.Hide, Work.Fish => Good.Fish, Work.Dropped => good, _ => Good.Fruit };
        /// How long the work takes (seconds; buildings have their own), and how much it brings.
        public float Time => work switch { Work.Fruit => 2.5f, Work.Shell => 1.5f, Work.Wood => 5f, Work.Stone => 6f, Work.Fish => 5f, Work.Garden => 2f, Work.Dropped => 0.6f, _ => 1f };
        public int Brings => work switch { Work.Shell => 2, Work.Hunt => TribeDiet.Meat ? 6 : 2, Work.Build => 0, Work.Think => 0, Work.Dropped => much, _ => 3 };

        public string Words => work switch
        {
            Work.Fruit => tree != null ? "pick the fruit" : "pick the berries",
            Work.Shell => "pick up the shell",
            Work.Wood => "chop wood",
            Work.Stone => "break off stone",
            Work.Hunt => "hunt it",
            Work.Fish => "catch fish",
            Work.Garden => "pick what grew",
            Work.Think => "tinker with it",
            Work.Lead => "lead it home",
            Work.Help => "help them build",
            Work.Dropped => "bring it home",
            _ => "help build",
        };
    }

    /// Everything on the island a member can work at, the nearest to your village first.
    public class Worksites : MonoBehaviour
    {
        public const int Shells = 40, FishSpots = 12;
        public const float ShellBack = 45f, ShellReach = 100f, PreyBack = 90f, FishBack = 25f;
        /// Is there a hut to fish from? (Before that nobody sees the fish.)
        public bool fishing;
        /// How far from the fire they go by themselves.
        public const float Reach = 130f;
        public static readonly Color[] ShellColors = { new Color(1f, 0.9f, 0.78f), new Color(1f, 0.72f, 0.68f), new Color(0.86f, 0.78f, 0.95f) };

        public readonly List<Worksite> all = new List<Worksite>();
        public LandFood food;
        WayFinder finder;
        Vector3 home;
        public float clock;

        public void Init(Island island, WayFinder f, Vector3 homeAt)
        {
            finder = f;
            home = homeAt;
            food = new GameObject("Food").AddComponent<LandFood>();
            food.transform.SetParent(transform, false);
            // (For meat eaters there is no fruit in the trees, and there are no berry bushes. Those trees are only good for wood.)
            if (TribeDiet.Plants) food.Init(island);
            foreach (var t in food.trees)
            {
                var o = t.o;
                all.Add(new Worksite { work = Work.Fruit, tree = t, at = new Vector3(o.at.x, o.foot, o.at.y), radius = o.radius, middle = new Vector3(o.at.x, o.crown + o.spread * 0.35f, o.at.y), size = o.spread * 1.1f });
            }
            foreach (var b in food.bushes) all.Add(new Worksite { work = Work.Fruit, bush = b, at = b.at, radius = 0.6f, middle = b.at + Vector3.up * 0.5f, size = 0.9f });
            foreach (var o in island.obstacles)
            {
                if (o.tree && o.fruit && TribeDiet.Plants) continue;
                var at = new Vector3(o.at.x, o.foot, o.at.y);
                all.Add(o.tree ? new Worksite { work = Work.Wood, at = at, radius = o.radius, middle = new Vector3(o.at.x, o.crown + o.spread * 0.35f, o.at.y), size = o.spread * 1.1f }
                    : new Worksite { work = Work.Stone, at = at, radius = o.radius, middle = at + Vector3.up * (o.top - o.foot) * 0.4f, size = o.radius * 1.15f });
            }
            ScatterShells(new System.Random(unchecked(Island.Map + 77)));
            ScatterFish(new System.Random(unchecked(Island.Map + 78)));
            Sort();
        }

        public void Sort() => all.Sort((a, b) => Flat(a.at - home).CompareTo(Flat(b.at - home)));
        static float Flat(Vector3 d) => d.x * d.x + d.z * d.z;

        public static Mesh ShellMesh => MeshKit.Cached("tribeShell", b =>
        {
            // A fan of ribs from one corner.
            for (int i = -3; i <= 3; i++)
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.05f, -0.18f), new Vector3(-16f, i * 17f, 0f), new Vector3(1f, 0.6f, 1f)), 5, 0.02f, 0.42f - Mathf.Abs(i) * 0.035f, 0.075f);
            MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.05f, -0.18f), Vector3.zero, new Vector3(0.09f, 0.05f, 0.06f)), 6, 4);
        });

        void ScatterShells(System.Random rnd)
        {
            int made = 0;
            for (int tries = 0; made < Shells && tries < 20000; tries++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = 8f + (float)rnd.NextDouble() * (ShellReach - 8f);
                float x = home.x + Mathf.Cos(a) * r, z = home.z + Mathf.Sin(a) * r;
                float dry = -Island.Depth(x, z);
                // On the sand, just above the water.
                if (Island.Out(x, z) > 1.05f || Island.WaterY(x, z) != Island.SeaY || dry < 0.1f || dry > 1.2f) continue;
                if (!finder.Snap(new Vector3(x, 0f, z), 1.5f, out var p)) continue;
                var go = new GameObject("shell");
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, Island.Normal(p.x, p.z)) * Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f));
                go.transform.localScale = Vector3.one * (1.1f + (float)rnd.NextDouble() * 0.5f);
                Village.Piece(go.transform, "fan", ShellMesh, CellAssets.part, ShellColors[made % ShellColors.Length]);
                all.Add(new Worksite { work = Work.Shell, shell = go.transform, at = p, radius = 0.1f, middle = p + Vector3.up * 0.2f, size = 0.6f });
                made++;
            }
        }

        /// Three little fish going round and round.
        static Mesh FishMesh => MeshKit.Cached("tribeFish", b =>
        {
            for (int i = 0; i < 3; i++)
            {
                var to = Matrix4x4.Rotate(Quaternion.Euler(0f, i * 125f, 0f)) * MeshKit.TRS(new Vector3(0.55f + i * 0.17f, 0f, 0f), Vector3.zero, Vector3.one);
                MeshKit.Sphere(b, to * MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.12f, 0.11f, 0.3f)), 7, 5);
                MeshKit.Cone(b, to * MeshKit.TRS(new Vector3(0f, 0f, -0.24f), new Vector3(0f, 180f, 0f), new Vector3(1f, 0.35f, 1f)), 5, 0.03f, 0.22f, 0.16f);
                MeshKit.Cone(b, to * MeshKit.TRS(new Vector3(0f, 0.08f, 0.04f), new Vector3(-120f, 0f, 0f), new Vector3(0.35f, 1f, 1f)), 4, 0.08f, 0.16f);
            }
        });

        /// Places where fish swim in the sea, just off the beach, a little apart from each other.
        void ScatterFish(System.Random rnd)
        {
            var spots = new List<Vector3>();
            for (int tries = 0; spots.Count < FishSpots && tries < 12000; tries++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = 10f + (float)rnd.NextDouble() * (Reach - 15f);
                float x = home.x + Mathf.Cos(a) * r, z = home.z + Mathf.Sin(a) * r, dry = -Island.Depth(x, z);
                // (With its feet in the water: the shore slopes gently.)
                if (Island.Out(x, z) > 1.1f || Island.WaterY(x, z) != Island.SeaY || dry < -0.55f || dry > 0.3f || !finder.Snap(new Vector3(x, 0f, z), 1.5f, out var p)) continue;
                if (spots.Exists(o => Flat(o - p) < 81f)) continue;
                for (int i = 0; i < 12; i++)
                {
                    float turn = i * Mathf.PI / 6f;
                    var at = p + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * 3.2f;
                    if (Island.Depth(at.x, at.z) < 0.4f || Island.WaterY(at.x, at.z) != Island.SeaY) continue;
                    at.y = Island.WaterY(at.x, at.z);
                    var go = new GameObject("fish").transform;
                    go.SetParent(transform, false);
                    go.position = at;
                    Village.Piece(go, "fish", FishMesh, CellAssets.part, new Color(1f, 0.6f, 0.25f));
                    go.gameObject.SetActive(false);
                    all.Add(new Worksite { work = Work.Fish, fish = go, stand = p, at = at, radius = 1.4f, middle = at, size = 1.3f });
                    spots.Add(p);
                    break;
                }
            }
        }

        public void Step(float dt, Camera cam)
        {
            clock += dt;
            food.Step(dt, cam);
            foreach (var s in all)
            {
                if (s.fish == null) continue;
                bool there = fishing && clock >= s.bareUntil;
                if (s.fish.gameObject.activeSelf != there) s.fish.gameObject.SetActive(there);
                if (there) s.fish.localRotation = Quaternion.Euler(0f, clock * 70f + s.at.x * 20f, 0f);
            }
            foreach (var s in all)
                if (s.work == Work.Shell && s.shell.gameObject.activeSelf != clock >= s.bareUntil) s.shell.gameObject.SetActive(clock >= s.bareUntil);
        }

        /// The place where a member stands to work at something. False if it can't get there.
        public bool Spot(Worksite s, Member m, out Vector3 spot)
        {
            // (At the thinking stone any side will do if something is in front of the way in.)
            if (s.stand.HasValue)
            {
                bool can = finder.Snap(s.stand.Value, 1.6f, out spot);
                if (can || s.work != Work.Think) return can;
            }
            var at = s.At;
            // On the side it comes from; builders spread out all round.
            float a = s.work == Work.Build || s.work == Work.Help ? m.seed * 1.7f : Mathf.Atan2(m.Position.z - at.z, m.Position.x - at.x);
            for (int i = 0; i < 6; i++)
            {
                float turn = a + (i + 1) / 2 * (i % 2 == 0 ? 1f : -1f) * 1.05f, r = s.radius + 0.75f + m.Radius * 0.5f;
                var p = at + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * r;
                if (finder.Snap(p, 1.6f, out spot)) return true;
            }
            spot = at;
            return false;
        }

        /// The nearest thing to the village for some kind of work that is ready and that nobody else is at.
        /// (A building is gone to however far off it is.)
        public Worksite Nearest(Work work, Member m, out Vector3 spot)
        {
            spot = default;
            foreach (var s in all)
                if (s.work == work && s.Ready(clock) && clock >= s.skipUntil && s.Free(m) && (work == Work.Build || Flat(s.At - home) < Reach * Reach) && Spot(s, m, out spot)) return s;
            return null;
        }

        /// The nearest other thing like this one that nobody is at (when several are sent to one tree).
        public Worksite Like(Worksite one, Member m, out Vector3 spot)
        {
            spot = default;
            Worksite best = null;
            float bestD = 30f * 30f;
            foreach (var s in all)
            {
                float d = Flat(s.At - one.At);
                if (s.work == one.work && d < bestD && s.Ready(clock) && s.Free(m) && Spot(s, m, out var p)) { best = s; bestD = d; spot = p; }
            }
            return best;
        }

        /// The work is done: what is taken is gone for a while. Most: as much as one can carry. Returns how much there was.
        public int Take(Worksite s, int most)
        {
            switch (s.work)
            {
                case Work.Fruit:
                    int got = 0;
                    while (got < most && (s.tree != null ? food.Pick(s.tree) : food.EatBerry(s.bush))) got++;
                    return got;
                case Work.Shell:
                    s.bareUntil = clock + ShellBack;
                    s.shell.gameObject.SetActive(false);
                    return most;
                case Work.Dropped:
                    all.Remove(s);
                    if (s.shell != null) CellAssets.Kill(s.shell.gameObject);
                    s.shell = null;
                    return s.much;
                case Work.Fish:
                    s.bareUntil = clock + FishBack;
                    s.fish.gameObject.SetActive(false);
                    return most;
                case Work.Garden:
                    int grew = Mathf.Min(most, Mathf.FloorToInt(s.building.crop));
                    s.building.crop -= grew;
                    return grew;
                default:
                    return most;
            }
        }

        /// What the pointer is on, or null.
        public Worksite Under(Ray ray)
        {
            float ground = LandCamera.GroundUnder(ray, out var hit) ? (hit - ray.origin).magnitude + 1.5f : 400f;
            Worksite best = null;
            float bestD = float.MaxValue;
            foreach (var s in all)
            {
                if (!s.Ready(clock)) continue;
                var middle = s.prey != null ? s.prey.Middle : s.middle;
                float along = Vector3.Dot(middle - ray.origin, ray.direction);
                if (along <= 0f || along > ground + s.size) continue;
                float off = (ray.GetPoint(along) - middle).magnitude;
                // (Small things far off are easier to hit than they look.)
                float r = Mathf.Max(s.prey != null ? Mathf.Max(s.prey.Radius, s.prey.Height * 0.5f) : s.size, along * 0.012f);
                if (off > r || along - r >= bestD) continue;
                bestD = along - r;
                best = s;
            }
            return best;
        }
    }
}

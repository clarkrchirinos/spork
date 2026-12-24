using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// (Saved by number: only ever add new ones at the end.)
    public enum BuildingKind { Hut, Store, Garden, Bridge, Thinking, Wall, Gathering, Hunting, Fishing, Feast }

    /// A building of a village: paid for when it is placed, then built up by the builders.
    public class Building
    {
        public BuildingKind kind;
        public Vector3 at;
        public float progress;
        public Transform model;
        public Worksite site;
        /// Which way it was turned (0..360; null: it looks at the fire by itself).
        public float? yaw;
        /// A garden: how much there is to pick, and the plants that show it.
        public float crop;
        public Transform plants;
        public int plantLevel = -1;
        /// One of the work huts: the things kept there, and how many ideas they are from.
        public Transform tools;
        public int toolCount;
        /// A bridge: its two ends (`at` is the one it is built from).
        public Vector3 far;
        /// A wall's gates (its `far` is a spot on the ring).
        public List<float> gates;
        public bool Done => progress >= 1f;
        /// It was broken: the wood it still takes before anybody can mend it.
        public int owed;
        /// How it stood before it was broken (null: it wasn't): until it is mended it leans over.
        public Quaternion? upright;
        /// Seconds since it was finished, while it still springs (below 0: not finished just now), and since the last dust.
        public float spring = -1f, dust;
        /// Which half of the building work has been heard (0: none yet).
        public int halfHeard;
    }

    /// The kinds of buildings, where they fit, and their (simple, until there are drawings) models.
    public class Buildings : MonoBehaviour
    {
        public struct Info
        {
            public string name, does;
            public int wood, stone, food;
            /// The most a village can have of it.
            public int most;
            public float radius, time;
            /// It can only be built once this has been thought of.
            public Idea idea;

            public (Good, int)[] Price => new[] { (Good.Wood, wood), (Good.Stone, stone), (Good.Food, food) }.Where(p => p.Item2 > 0).ToArray();
            public string Costs => Ideas.Words(Price);
        }

        public static readonly Info[] Kinds =
        {
            new Info { name = "Hut", does = "4 beds, and a shed for your goods", wood = 12, most = 99, radius = 3.1f, time = 24f },
            new Info { name = "Store", does = "keeps up to 100 of each thing, instead of 50", wood = 10, stone = 5, most = 1, radius = 2.6f, time = 30f },
            new Info { name = "Garden", does = "food grows in it", wood = 5, food = 10, most = 2, radius = 2.3f, time = 18f, idea = Idea.Garden },
            new Info { name = "Bridge", does = "over the lake", wood = 25, most = 1, radius = 1.5f, time = 45f, idea = Idea.Bridge },
            new Info { name = "Thinking stone", does = "to find ideas", stone = 5, most = 1, radius = ThinkingStone.Radius, time = 15f },
            // (A ring round everything: how wide it is depends on the village.)
            new Info { name = "Wall", does = "round the village", stone = 20, most = 1, radius = 0f, time = 50f, idea = Idea.Wall },
            new Info { name = "Gathering hut", does = "for gatherers, with their baskets and gardens", wood = 10, most = 1, radius = 2.5f, time = 26f },
            new Info { name = "Hunting hut", does = "for hunters, with their spears, slings and cooking", wood = 8, stone = 4, most = 1, radius = 2.5f, time = 26f },
            new Info { name = "Fishing hut", does = "for fishers, who bring fish from the sea", wood = 12, most = 1, radius = 2.6f, time = 26f },
            new Info { name = "Feast ground", does = "where strangers become friends", wood = 10, stone = 10, most = 1, radius = FeastGround.Radius, time = 34f },
        };

        /// The ring a wall is, or is going to be.
        public static VillageWall WallOf(Building b) => new VillageWall { at = b.at, radius = new Vector2(b.far.x - b.at.x, b.far.z - b.at.z).magnitude, gates = b.gates };
        VillageWall planned;
        /// How much can grow in a garden before it is picked, and how long each takes.
        public const float GardenFull = 12f, GrowTime = 12f;
        /// A bridge's width, how far above the water its ends are at least, and how long its model is before it is stretched.
        public const float BridgeWidth = 3.4f, BridgeDry = 0.7f, BridgeModel = 50f;
        public static Info Of(BuildingKind k)
        {
            var info = Kinds[(int)k];
            // (What is kept in these goes by what your tribe eats.)
            if (k == BuildingKind.Gathering && !TribeDiet.Plants) info.does = "for gatherers, who bring shells, with their baskets";
            else if (k == BuildingKind.Gathering && !TribeDiet.Meat) info.does = "for gatherers, with baskets, gardens and cooking";
            else if (k == BuildingKind.Hunting && !TribeDiet.Meat) info.does = "for hunters, with their spears and slings";
            return info;
        }

        /// How far from the fire they can be, and the room to walk between two of them.
        public const float Nearest = 8f, Farthest = 38f, Alley = 2.2f;
        const float Flat = 0.93f;

        TribeStageGame game;
        /// The kind being placed (null if none), its shadow, and whether it fits where the pointer is.
        public BuildingKind? placing;
        public bool fits;
        public Vector3 shadowAt;
        Transform shadow;
        public Transform ShadowModel => shadow;
        readonly List<Renderer> shadowParts = new List<Renderer>();

        public static readonly Color GoodColor = new Color(0.3f, 1f, 0.45f), BadColor = new Color(1f, 0.22f, 0.18f);

        public void Init(TribeStageGame g) => game = g;

        /// Straight over the middle of the lake, from the shore nearest to where one points to the one across from it: a is
        /// the end nearer to the village. False if that isn't by the lake.
        public bool Across(Vector3 at, out Vector3 a, out Vector3 b)
        {
            a = b = at;
            var lake = new Vector3(Island.LakeSpot.x, 0f, Island.LakeSpot.y);
            var way = new Vector3(at.x - lake.x, 0f, at.z - lake.z);
            if (way.magnitude > Island.LakeRadius * 1.9f) return false;
            way = way.sqrMagnitude < 1f ? Vector3.right : way.normalized;
            bool Shore(Vector3 dir, out Vector3 p)
            {
                p = lake;
                for (float r = 10f; r < Island.LakeRadius * 1.6f; r += 0.25f)
                {
                    p = lake + dir * r;
                    p.y = Island.Height(p.x, p.z);
                    if (p.y > Island.LakeY + BridgeDry) { p.y += 0.04f; return true; }
                }
                return false;
            }
            if (!Shore(way, out a) || !Shore(-way, out b)) return false;
            if ((b - game.home.at).sqrMagnitude < (a - game.home.at).sqrMagnitude) (a, b) = (b, a);
            return true;
        }

        bool BridgeFits(Vector3 at, out string why)
        {
            why = !Across(at, out var a, out var b) ? "Point at the lake: that is where a bridge goes." : !game.finder.Snap(a, 3f, out _) || !game.finder.Snap(b, 3f, out _) ? "Nobody can get to its ends." : null;
            for (float t = 0f; why == null && t <= 1f; t += 0.02f)
                if (game.island.InObstacle(Vector3.Lerp(a, b, t), BridgeWidth * 0.5f, out _)) why = "A tree or a rock is in the way. Turn it a little.";
            return why == null;
        }

        /// Why this kind can't be built at all yet, or null if it can.
        public string Locked(BuildingKind kind)
        {
            var v = game.home;
            if (!TribeDiet.Has(kind)) return kind == BuildingKind.Garden ? "Your tribe only eats meat." : "Your tribe only eats plants.";
            var idea = Of(kind).idea;
            if (idea == Idea.None || v.Uses(idea)) return null;
            return v.Knows(idea) && Ideas.HutOf(idea) is BuildingKind hut ? "Build a " + Of(hut).name.ToLowerInvariant() + " first." : "Nobody has thought of that yet.";
        }

        /// The things of all the ideas that belong in this hut lie at it. With a new one it gives a hop.
        public void LayTools(Building b)
        {
            var known = Ideas.In(b.kind).Where(game.home.Knows).ToList();
            if (known.Count == b.toolCount && b.tools != null) return;
            if (b.tools != null) { CellAssets.Kill(b.tools.gameObject); b.spring = 0f; }
            b.toolCount = known.Count;
            b.tools = new GameObject("tools").transform;
            b.tools.SetParent(b.model, false);
            WorkHuts.Tools(b.kind, b.tools, known.Contains);
        }

        /// Can this kind stand here? If not, says why.
        public bool Fits(BuildingKind kind, Vector3 at, out string why)
        {
            var v = game.home;
            var info = Of(kind);
            if ((why = Locked(kind)) != null) return false;
            if (v.buildings.FindAll(o => o.kind == kind).Count >= info.most) { why = Enough(kind); return false; }
            if (kind == BuildingKind.Bridge) return BridgeFits(at, out why);
            if (kind == BuildingKind.Wall)
            {
                why = (planned ??= VillageWall.Plan(v)) == null ? "The ground round your village is too rough for a wall." : null;
                return why == null;
            }
            float r = info.radius, d = new Vector2(at.x - v.at.x, at.z - v.at.z).magnitude;
            why = null;
            // (Nobody's place by the fire may be on the feast ground.)
            if (d < (kind == BuildingKind.Feast ? FeastGround.FromFire : Nearest)) why = "Too close to the fire.";
            else if (d > Farthest) why = "Too far from the fire.";
            else if (v.buildings.Find(b => b.kind == BuildingKind.Wall) is Building wall && Mathf.Abs(WallOf(wall).radius - d) < r + 1.8f) why = "Too close to the wall.";
            else if (v.buildings.Exists(b => new Vector2(b.at.x - at.x, b.at.z - at.z).magnitude < r + Of(b.kind).radius + Alley)) why = "Leave some room between buildings.";
            else if (game.island.InObstacle(new Vector3(at.x, Island.Height(at.x, at.z), at.z), r + 0.5f, out _)) why = "Something is in the way.";
            else
                for (int i = 0; i <= 8 && why == null; i++)
                {
                    float a = i * Mathf.PI / 4f, k = i == 8 ? 0f : r;
                    float x = at.x + Mathf.Cos(a) * k, z = at.z + Mathf.Sin(a) * k;
                    if (Island.Depth(x, z) > -0.25f) why = "Too wet here.";
                    else if (Island.Normal(x, z).y < Flat) why = "Too steep here.";
                }
            if (why == null && !game.finder.Snap(at, 2f, out _)) why = "Nobody can get there.";
            return why == null;
        }

        /// The nearest place to the fire where this kind fits, or null.
        public Vector3? Room(BuildingKind kind)
        {
            var c = game.home.at;
            for (float r = Nearest + 0.5f; r < Farthest; r += 1f)
                for (int i = 0; i < 16; i++)
                {
                    // On the side the view starts from first.
                    float a = (-40f + (i + 1) / 2 * (i % 2 == 0 ? 22.5f : -22.5f)) * Mathf.Deg2Rad, x = c.x + Mathf.Cos(a) * r, z = c.z + Mathf.Sin(a) * r;
                    var p = new Vector3(x, Island.Height(x, z), z);
                    if (Fits(kind, p, out _)) return p;
                }
            return null;
        }

        public static string Enough(BuildingKind kind) => (Of(kind).most == 1 ? "One " : "Two ") + Of(kind).name.ToLowerInvariant() + (Of(kind).most == 1 ? " is enough." : "s are enough.");

        /// Pays for it and puts its first posts down. Null if it doesn't fit or costs too much.
        public Building Place(BuildingKind kind, Vector3 at, float? turned = null)
        {
            if (!Fits(kind, at, out _) || !game.home.Pay(Of(kind).Price)) return null;
            if (kind == BuildingKind.Wall)
            {
                var ring = planned;
                planned = null;
                return Put(kind, ring.at, ring.at + Vector3.forward * ring.radius, 0f, ring.gates);
            }
            at.y = Island.Height(at.x, at.z);
            var far = at;
            if (kind == BuildingKind.Bridge) Across(at, out at, out far);
            return Put(kind, at, far, 0f, null, turned);
        }

        /// It stands there, built this far (a new one, or one from a saved game).
        public Building Put(BuildingKind kind, Vector3 at, Vector3 far, float progress, List<float> gates = null, float? turned = null)
        {
            var v = game.home;
            var info = Of(kind);
            bool bridge = kind == BuildingKind.Bridge;
            var b = new Building { kind = kind, at = at, far = far, progress = progress, gates = gates, yaw = Turns(kind) ? turned : null };
            bool wall = kind == BuildingKind.Wall;
            b.model = wall ? WallModel(WallOf(b), v.transform, v.Colour) : Model(kind, v.transform, v.Colour);
            b.model.SetPositionAndRotation(at, wall ? Quaternion.identity : bridge ? Quaternion.LookRotation(far - at) : b.yaw is float y ? Quaternion.Euler(0f, y, 0f) : Facing(kind, at));
            b.site = new Worksite { work = Work.Build, building = b, at = at, radius = info.radius, middle = at + Vector3.up * 1.2f, size = info.radius };
            if (wall)
            {
                // (Builders stand all along it. For the pointer it is the bit by the first gate.)
                var ring = WallOf(b);
                b.site.radius = ring.radius;
                b.site.size = 3f;
                float g = gates[0] + 6f / ring.radius;
                b.site.middle = at + new Vector3(Mathf.Cos(g), 0f, Mathf.Sin(g)) * ring.radius;
                b.site.middle.y = Island.Height(b.site.middle.x, b.site.middle.z) + 0.6f;
            }
            v.buildings.Add(b);
            game.sites.all.Insert(0, b.site);
            Show(b);
            if (bridge || wall) return b;
            // (Only the middle of the feast ground is in the way.)
            float solid = kind == BuildingKind.Feast ? FeastGround.Solid : info.radius;
            game.island.obstacles.Add(new Island.Obstacle { at = new Vector2(at.x, at.z), radius = solid, top = at.y + 4f, foot = at.y, model = b.model });
            game.finder.Changed(at, info.radius + 2f);
            // Whoever stood there steps aside.
            foreach (var m in game.everyone)
            {
                var d = new Vector2(m.Position.x - at.x, m.Position.z - at.z);
                if (d.magnitude > solid + m.Radius) continue;
                var side = (d.sqrMagnitude < 0.01f ? Vector2.right : d.normalized) * (solid + m.Radius + 0.3f);
                if (game.finder.Snap(at + new Vector3(side.x, 0f, side.y), 5f, out var p)) m.transform.position = p;
            }
            return b;
        }

        /// The door looks at the fire. (The tall stones behind the thinking stone never hide it from the usual view.)
        Quaternion Facing(BuildingKind kind, Vector3 at)
        {
            if (kind == BuildingKind.Thinking) return Quaternion.Euler(0f, 180f, 0f);
            var d = game.home.at - at;
            d.y = 0f;
            return d.sqrMagnitude < 0.01f ? Quaternion.identity : Quaternion.LookRotation(d);
        }

        /// A builder works on it for a moment. True if that finished it.
        public bool Raise(Building b, float secs)
        {
            if (b.Done) return false;
            game.sounds.Building(b);
            b.progress = Mathf.Min(1f, b.progress + secs / Of(b.kind).time);
            Show(b);
            var puffs = game.look.puffs;
            float r = Of(b.kind).radius;
            if (b.Done && b.kind != BuildingKind.Bridge && b.kind != BuildingKind.Wall)
            {
                // Done! It springs up, and dust rolls off all round.
                b.spring = 0f;
                puffs.Burst(b.at, r * 0.8f, 26, 2.6f, 1.2f, 0.8f, LandLook.Dust(b.at, 0.5f));
            }
            else if ((b.dust += secs) > 0.35f)
            {
                b.dust = 0f;
                float a = puffs.R(0f, 6.28f);
                if (b.kind == BuildingKind.Wall) r = WallOf(b).radius;
                var at = b.kind == BuildingKind.Bridge ? Vector3.Lerp(b.at, b.far, b.progress) + Vector3.up : b.at + new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * r;
                puffs.Add(at, new Vector3(puffs.R(-0.4f, 0.4f), 0.8f, puffs.R(-0.4f, 0.4f)), 0.9f, 0.2f, 0.65f, LandLook.Dust(b.at, 0.38f));
            }
            return b.Done;
        }

        /// How much of a broken hut still stands.
        public const float BrokenTo = 0.45f;

        /// A giant broke it: it has to be mended, for half of what it cost.
        public void Break(Building b)
        {
            if (!b.Done) return;
            b.progress = BrokenTo;
            b.owed = Of(b.kind).wood / 2;
            b.spring = -1f;
            b.halfHeard = 0;
            Lean(b);
            game.look.puffs.Burst(b.at, Of(b.kind).radius, 34, 3.2f, 1.4f, 0.9f, LandLook.Dust(b.at, 0.6f));
            game.home.Broke(b);
            game.hud.Event("The giant broke a hut! Your builders can mend it for " + b.owed + " wood.", 8f, true);
        }

        /// It stands there crooked from now on.
        public static void Lean(Building b)
        {
            b.upright = b.model.rotation;
            Show(b);
        }

        const float SpringTime = 0.8f;

        /// Those finished just now spring up and settle.
        public void Step(float dt)
        {
            if (game.home == null) return;
            foreach (var b in game.home.buildings)
            {
                if (b.spring < 0f) continue;
                b.spring += dt;
                float k = b.spring / SpringTime, wave = Mathf.Sin(b.spring * 17f) * Mathf.Exp(-5f * k) * (1f - Mathf.Min(1f, k));
                if (k >= 1f) { b.spring = -1f; b.model.localScale = Vector3.one; }
                else b.model.localScale = new Vector3(1f - wave * 0.09f, 1f + wave * 0.2f, 1f - wave * 0.09f);
            }
        }

        /// It grows out of the ground as it is built.
        static void Show(Building b)
        {
            float k = Mathf.SmoothStep(0f, 1f, b.progress);
            if (b.upright is Quaternion up)
            {
                // (Sunk in on one side; it comes up straight again as it is mended.)
                float left = Mathf.InverseLerp(1f, BrokenTo, b.progress);
                b.model.rotation = up * Quaternion.Euler(-9f * left, 0f, 17f * left);
                b.model.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.62f, left), 1f);
                if (b.Done) b.upright = null;
                return;
            }
            // (A bridge gets longer instead, from one shore to the other.)
            if (b.kind == BuildingKind.Bridge) { b.model.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.05f, 1f, b.progress) * (b.far - b.at).magnitude / BridgeModel); return; }
            // (A wall only gets higher.)
            if (b.kind == BuildingKind.Wall) { b.model.localScale = new Vector3(1f, Mathf.Lerp(0.35f, 1f, k), 1f); return; }
            b.model.localScale = new Vector3(Mathf.Lerp(0.85f, 1f, k), Mathf.Lerp(0.1f, 1f, k), Mathf.Lerp(0.85f, 1f, k));
        }

        /// Food grows in a garden, and the plants show how much there is.
        public void Grow(Building b, float dt)
        {
            b.crop = Mathf.Min(GardenFull, b.crop + dt / GrowTime);
            int level = Mathf.FloorToInt(b.crop / 3f);
            if (level == b.plantLevel) return;
            b.plantLevel = level;
            if (b.plants != null) CellAssets.Kill(b.plants.gameObject);
            b.plants = new GameObject("plants").transform;
            b.plants.SetParent(b.model, false);
            void Each(int upTo, System.Action<float, float, int> put)
            {
                for (int i = 0; i < 12; i++) if (i % 4 < upTo) put((i % 4 - 1.5f) * 0.85f, (i / 4 - 1) * 1f, i);
            }
            Village.Piece(b.plants, "leaves", MeshKit.Cached("garden leaves", m => Each(4, (x, z, i) =>
            {
                MeshKit.Cone(m, Up(x, 0.25f, z), 5, 0.05f, 0.75f, 0.03f);
                for (int k = 0; k < 4; k++) MeshKit.Sphere(m, Matrix4x4.Translate(new Vector3(x, 0.5f + k * 0.12f, z)) * Matrix4x4.Rotate(Quaternion.Euler(0f, k * 90f + i * 25f, 0f)) * MeshKit.TRS(new Vector3(0.18f, 0f, 0f), new Vector3(0f, 0f, 25f), new Vector3(0.2f, 0.03f, 0.09f)), 6, 4);
            })), CellAssets.part, new Color(0.36f, 0.68f, 0.5f));
            if (level > 0)
                Village.Piece(b.plants, "fruit", MeshKit.Cached("garden fruit " + level, m => Each(level, (x, z, i) =>
                {
                    for (int k = 0; k < 3; k++) MeshKit.Sphere(m, MeshKit.TRS(new Vector3(x + Mathf.Cos(k * 2.1f) * 0.15f, 0.72f + k * 0.13f, z + Mathf.Sin(k * 2.1f) * 0.15f), Vector3.zero, Vector3.one * 0.12f), 7, 5);
                })), CellAssets.part, JobWear.GoodColor(Good.Fruit));
        }

        // ---------- Placing ----------

        /// Which way the one being placed was turned (null: not turned, so it looks at the fire).
        public float? turned;
        static bool Turns(BuildingKind kind) => kind != BuildingKind.Wall && kind != BuildingKind.Bridge;
        /// Can the one being placed be turned with R?
        public bool CanTurn => placing.HasValue && Turns(placing.Value);

        public void Turn(float by)
        {
            if (!CanTurn) return;
            turned = Mathf.Repeat((turned ?? Facing(placing.Value, shadowAt).eulerAngles.y) + by, 360f);
            if (shadow != null) shadow.rotation = Quaternion.Euler(0f, turned.Value, 0f);
        }

        public void Begin(BuildingKind kind)
        {
            Cancel();
            placing = kind;
            turned = null;
            planned = null;
            if (kind == BuildingKind.Wall) planned = VillageWall.Plan(game.home);
            shadow = kind == BuildingKind.Wall ? WallModel(planned ?? new VillageWall { at = game.home.at, radius = VillageWall.Nearest }, transform, Color.white) : Model(kind, transform, Color.white);
            shadowParts.AddRange(shadow.GetComponentsInChildren<Renderer>());
            foreach (var r in shadowParts) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            shadow.gameObject.SetActive(false);
            fits = false;
        }

        public void Cancel()
        {
            placing = null;
            if (shadow != null) CellAssets.Kill(shadow.gameObject);
            shadow = null;
            shadowParts.Clear();
        }

        /// The pointer moved: the shadow follows it, green where it fits and red where it doesn't.
        public void Point(Vector2 screen)
        {
            if (!placing.HasValue) return;
            bool on = LandCamera.GroundUnder(game.view.Cam.ScreenPointToRay(screen), out shadowAt);
            // (A wall goes round the village wherever one points.)
            if (placing == BuildingKind.Wall) { on = true; shadowAt = game.home.at; }
            fits = on && Fits(placing.Value, shadowAt, out _);
            if (placing == BuildingKind.Bridge)
            {
                on &= Across(shadowAt, out var a, out var b);
                if (on)
                {
                    shadow.SetPositionAndRotation(a + Vector3.up * 0.05f, Quaternion.LookRotation(b - a));
                    shadow.localScale = new Vector3(1f, 1f, (b - a).magnitude / BridgeModel);
                }
            }
            else if (placing == BuildingKind.Wall) shadow.SetPositionAndRotation(shadowAt + Vector3.up * 0.05f, Quaternion.identity);
            else if (on) shadow.SetPositionAndRotation(shadowAt + Vector3.up * 0.05f, turned is float y ? Quaternion.Euler(0f, y, 0f) : Facing(placing.Value, shadowAt));
            shadow.gameObject.SetActive(on);
            if (!on) return;
            foreach (var r in shadowParts) CellAssets.Tint(r, fits ? GoodColor : BadColor);
        }

        /// A click while placing: puts it there, or says why not.
        public bool Drop()
        {
            if (!placing.HasValue) return false;
            var kind = placing.Value;
            if (!Fits(kind, shadowAt, out string why)) { game.hud.Toast(why, 2.5f); return false; }
            if (Place(kind, shadowAt, turned) == null) { game.hud.Toast("Not enough for a " + Of(kind).name.ToLowerInvariant() + ".", 2.5f); return false; }
            game.hud.Toast(game.home.CountOf(Job.Builder) > 0 ? "Your builders are on their way." : "Nobody is a builder. Give somebody that job, or send someone to help.", 4f);
            Cancel();
            return true;
        }

        // ---------- Models ----------

        internal static Transform WallModel(VillageWall ring, Transform parent, Color colour)
        {
            var root = new GameObject("wall").transform;
            root.SetParent(parent, false);
            ring.Model(root, colour);
            return root;
        }

        static readonly Color Leaves = new Color(0.86f, 0.66f, 0.34f);

        /// Something standing up: a post or a cone, from the ground upwards.
        static Matrix4x4 Up(float x, float y, float z, float lean = 0f, float turn = 0f) => MeshKit.TRS(new Vector3(x, y, z), new Vector3(-90f + lean, turn, 0f), Vector3.one);

        public static Transform Model(BuildingKind kind, Transform parent, Color colour)
        {
            var root = new GameObject(Of(kind).name.ToLowerInvariant()).transform;
            root.SetParent(parent, false);
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("tribe " + kind + " " + name, build), CellAssets.part, c);
            if (kind == BuildingKind.Hut)
            {
                StrangerHuts.HomeHut(root, colour);
            }
            else if (kind == BuildingKind.Thinking) StrangerHuts.StoneHut(root, colour);
            else if (WorkHuts.Is(kind)) WorkHuts.Model(kind, root, colour);
            else if (kind == BuildingKind.Feast) FeastGround.Model(root, colour);
            else if (kind == BuildingKind.Garden)
            {
                // Three beds of dark earth with a ring of stones and a few painted sticks round them.
                Piece("earth", new Color(0.3f, 0.2f, 0.2f), b => { for (int i = -1; i <= 1; i++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.02f, i), Vector3.zero, new Vector3(1.85f, 0.3f, 0.42f)), 14, 6, 0.05f, i + 3); });
                Piece("stones", Island.RockColor, b =>
                {
                    for (int i = 0; i < 22; i++) { float a = i * Mathf.PI / 11f; MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 2.2f, 0.08f, Mathf.Sin(a) * 2f), new Vector3(0f, i * 47f, 0f), new Vector3(0.26f, 0.2f, 0.22f)), 6, 4, 0.2f, i + 1); }
                });
                Piece("sticks", colour, b => { for (int i = 0; i < 6; i++) { float a = (i + 0.5f) * Mathf.PI / 3f; MeshKit.Cone(b, Up(Mathf.Cos(a) * 2.2f, 0f, Mathf.Sin(a) * 2f, 0f, i * 40f), 6, 0.07f, 1.1f, 0.04f); } });
            }
            else if (kind == BuildingKind.Bridge)
            {
                // Planks on posts, from here (z 0) to the other shore, with a rope along both sides.
                Piece("planks", new Color(0.7f, 0.5f, 0.34f), b =>
                {
                    int n = Mathf.RoundToInt(BridgeModel / 0.62f);
                    for (int i = 0; i < n; i++) MeshKit.Cone(b, MeshKit.TRS(new Vector3(-BridgeWidth * 0.52f + (i * 37 % 5 - 2) * 0.05f, -0.07f, (i + 0.5f) * BridgeModel / n), new Vector3(0f, 90f + (i * 53 % 7 - 3) * 0.6f, 0f), new Vector3(1f, 0.22f, 1f)), 6, 0.31f, BridgeWidth * 1.04f, 0.31f);
                });
                Piece("posts", Island.Bark, b =>
                {
                    for (int i = 0; i <= 10; i++) foreach (float x in new[] { -1f, 1f }) MeshKit.Cone(b, Up(x * BridgeWidth * 0.5f, i == 0 || i == 10 ? -0.6f : -3.4f, i * BridgeModel / 10f), 6, 0.13f, i == 0 || i == 10 ? 1.7f : 4.4f, 0.1f);
                });
                Piece("rope", colour, b =>
                {
                    for (int i = 0; i < 10; i++) foreach (float x in new[] { -1f, 1f }) MeshKit.Cone(b, MeshKit.TRS(new Vector3(x * BridgeWidth * 0.5f, 0.9f, i * BridgeModel / 10f), Vector3.zero, Vector3.one), 5, 0.05f, BridgeModel / 10f, 0.05f);
                });
            }
            else
            {
                // A floor on short legs under a wide leaf roof, open all round: what is stored can be seen.
                Piece("posts", Island.Bark, b =>
                {
                    foreach (float x in new[] { -1.7f, 1.7f }) foreach (float z in new[] { -1.4f, 1.4f }) MeshKit.Cone(b, Up(x, -0.4f, z), 7, 0.14f, 3f, 0.1f);
                });
                Piece("floor", new Color(0.62f, 0.44f, 0.32f), b =>
                {
                    for (int i = -4; i <= 4; i++) MeshKit.Cone(b, MeshKit.TRS(new Vector3(i * 0.44f, 0.32f, -1.65f), Vector3.zero, Vector3.one), 6, 0.23f, 3.3f, 0.23f);
                });
                Piece("roof", Leaves, b =>
                {
                    MeshKit.Cone(b, Up(0f, 2.35f, 0f, 0f, 45f), 8, 2.95f, 0.8f, 1.6f);
                    MeshKit.Cone(b, Up(0f, 2.95f, 0f), 8, 2f, 0.9f, 0.15f);
                });
                Piece("band", colour, b => MeshKit.Cone(b, Up(0f, 2.24f, 0f, 0f, 45f), 8, 2.98f, 0.16f, 2.98f));
            }
            return root;
        }
    }
}

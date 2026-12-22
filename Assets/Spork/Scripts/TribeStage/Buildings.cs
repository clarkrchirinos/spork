using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    public enum BuildingKind { Hut, Store }

    /// A building of a village: paid for when it is placed, then built up by the builders.
    public class Building
    {
        public BuildingKind kind;
        public Vector3 at;
        public float progress;
        public Transform model;
        public Worksite site;
        public bool Done => progress >= 1f;
    }

    /// The kinds of buildings, where they fit, and their (simple, until there are drawings) models.
    public class Buildings : MonoBehaviour
    {
        public struct Info
        {
            public string name, does;
            public int wood, stone;
            public float radius, time;
        }

        public static readonly Info[] Kinds =
        {
            new Info { name = "Hut", does = "4 beds", wood = 12, radius = 2.3f, time = 24f },
            new Info { name = "Store", does = "room for 100", wood = 10, stone = 5, radius = 2.6f, time = 30f },
        };
        public static Info Of(BuildingKind k) => Kinds[(int)k];

        /// How far from the fire they can be, and the room to walk between two of them.
        public const float Nearest = 8f, Farthest = 38f, Alley = 2.2f;
        const float Flat = 0.93f;

        TribeStageGame game;
        /// The kind being placed (null if none), its shadow, and whether it fits where the pointer is.
        public BuildingKind? placing;
        public bool fits;
        public Vector3 shadowAt;
        Transform shadow;
        readonly List<Renderer> shadowParts = new List<Renderer>();

        public static readonly Color GoodColor = new Color(0.3f, 1f, 0.45f), BadColor = new Color(1f, 0.22f, 0.18f);

        public void Init(TribeStageGame g) => game = g;

        /// Can this kind stand here? If not, says why.
        public bool Fits(BuildingKind kind, Vector3 at, out string why)
        {
            var v = game.home;
            float r = Of(kind).radius, d = new Vector2(at.x - v.at.x, at.z - v.at.z).magnitude;
            why = null;
            if (d < Nearest) why = "Too close to the fire.";
            else if (d > Farthest) why = "Too far from the fire.";
            else if (kind == BuildingKind.Store && v.buildings.Exists(b => b.kind == BuildingKind.Store)) why = "One store is enough.";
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

        /// Pays for it and puts its first posts down. Null if it doesn't fit or costs too much.
        public Building Place(BuildingKind kind, Vector3 at)
        {
            var v = game.home;
            var info = Of(kind);
            if (!Fits(kind, at, out _) || !v.Pay((Good.Wood, info.wood), (Good.Stone, info.stone))) return null;
            at.y = Island.Height(at.x, at.z);
            var b = new Building { kind = kind, at = at };
            b.model = Model(kind, v.transform, v.Colour);
            b.model.SetPositionAndRotation(at, Facing(at));
            b.site = new Worksite { work = Work.Build, building = b, at = at, radius = info.radius, middle = at + Vector3.up * 1.2f, size = info.radius };
            v.buildings.Add(b);
            game.sites.all.Insert(0, b.site);
            game.island.obstacles.Add(new Island.Obstacle { at = new Vector2(at.x, at.z), radius = info.radius, top = at.y + 4f, foot = at.y, model = b.model });
            game.finder.Changed(at, info.radius + 2f);
            // Whoever stood there steps aside.
            foreach (var m in game.everyone)
            {
                var d = new Vector2(m.Position.x - at.x, m.Position.z - at.z);
                if (d.magnitude > info.radius + m.Radius) continue;
                var side = (d.sqrMagnitude < 0.01f ? Vector2.right : d.normalized) * (info.radius + m.Radius + 0.3f);
                if (game.finder.Snap(at + new Vector3(side.x, 0f, side.y), 5f, out var p)) m.transform.position = p;
            }
            Show(b);
            return b;
        }

        /// The door looks at the fire.
        Quaternion Facing(Vector3 at)
        {
            var d = game.home.at - at;
            d.y = 0f;
            return d.sqrMagnitude < 0.01f ? Quaternion.identity : Quaternion.LookRotation(d);
        }

        /// A builder works on it for a moment. True if that finished it.
        public bool Raise(Building b, float secs)
        {
            if (b.Done) return false;
            b.progress = Mathf.Min(1f, b.progress + secs / Of(b.kind).time);
            Show(b);
            return b.Done;
        }

        /// It grows out of the ground as it is built.
        static void Show(Building b)
        {
            float k = Mathf.SmoothStep(0f, 1f, b.progress);
            b.model.localScale = new Vector3(Mathf.Lerp(0.85f, 1f, k), Mathf.Lerp(0.1f, 1f, k), Mathf.Lerp(0.85f, 1f, k));
        }

        // ---------- Placing ----------

        public void Begin(BuildingKind kind)
        {
            Cancel();
            placing = kind;
            shadow = Model(kind, transform, Color.white);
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
            shadow.gameObject.SetActive(on);
            fits = on && Fits(placing.Value, shadowAt, out _);
            if (!on) return;
            shadow.SetPositionAndRotation(shadowAt + Vector3.up * 0.05f, Facing(shadowAt));
            foreach (var r in shadowParts) CellAssets.Tint(r, fits ? GoodColor : BadColor);
        }

        /// A click while placing: puts it there, or says why not.
        public bool Drop()
        {
            if (!placing.HasValue) return false;
            var kind = placing.Value;
            if (!Fits(kind, shadowAt, out string why)) { game.hud.Toast(why, 2.5f); return false; }
            if (Place(kind, shadowAt) == null) { game.hud.Toast("Not enough for a " + Of(kind).name.ToLowerInvariant() + ".", 2.5f); return false; }
            game.hud.Toast(game.home.CountOf(Job.Builder) > 0 ? "Your builders are on their way." : "Nobody is a builder. Give somebody that job, or send someone to help.", 4f);
            Cancel();
            return true;
        }

        // ---------- Models ----------

        static readonly Color Clay = new Color(0.78f, 0.6f, 0.46f), Leaves = new Color(0.86f, 0.66f, 0.34f), Dark = new Color(0.16f, 0.1f, 0.1f);

        /// Something standing up: a post or a cone, from the ground upwards.
        static Matrix4x4 Up(float x, float y, float z, float lean = 0f, float turn = 0f) => MeshKit.TRS(new Vector3(x, y, z), new Vector3(-90f + lean, turn, 0f), Vector3.one);

        public static Transform Model(BuildingKind kind, Transform parent, Color colour)
        {
            var root = new GameObject(Of(kind).name.ToLowerInvariant()).transform;
            root.SetParent(parent, false);
            void Piece(string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("tribe " + kind + " " + name, build), CellAssets.part, c);
            if (kind == BuildingKind.Hut)
            {
                // A squat clay pot of a house, with three rings of leaves for a roof and a curled tip.
                Piece("wall", Clay, b => { MeshKit.Cone(b, Up(0f, -0.4f, 0f), 14, 1.75f, 1.1f, 2.05f); MeshKit.Cone(b, Up(0f, 0.7f, 0f), 14, 2.05f, 0.85f, 1.7f); });
                Piece("band", colour, b => MeshKit.Cone(b, Up(0f, 0.66f, 0f), 14, 2.09f, 0.22f, 2.07f));
                Piece("roof", Leaves, b =>
                {
                    MeshKit.Cone(b, Up(0f, 1.35f, 0f), 12, 2.45f, 0.95f, 1.35f);
                    MeshKit.Cone(b, Up(0f, 1.95f, 0f, 0f, 15f), 12, 1.75f, 0.9f, 0.75f);
                    MeshKit.Cone(b, Up(0f, 2.55f, 0f), 10, 1.1f, 0.9f, 0.22f);
                    MeshKit.Cone(b, Up(0f, 3.35f, 0f, 35f), 7, 0.24f, 0.6f, 0.05f);
                });
                Piece("door", Dark, b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.55f, 1.72f), Vector3.zero, new Vector3(0.62f, 0.85f, 0.32f)), 12, 8));
                Piece("posts", Island.Bark, b => { foreach (float x in new[] { -0.8f, 0.8f }) MeshKit.Cone(b, Up(x, -0.3f, 2f), 6, 0.11f, 1.75f, 0.09f); });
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

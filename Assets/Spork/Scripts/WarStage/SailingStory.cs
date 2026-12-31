using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.WarStage
{
    /// After the first gun: why there is a war. Long ago some of your people sailed away to other islands. In all those years each
    /// group changed, until they were tribes of their own. Now everyone gets a picture of your gun: two love it, two hate it.
    /// It plays on real beaches of your island, full size, but for the map in the middle. Holding any key skips it.
    /// (Its other half, at the end of the stage, is in Homecoming.cs.)
    public partial class SailingStory : MonoBehaviour
    {
        public enum Shot { Farewell, Sea, Map, Walls, Guns, Best, Village, News, GunsJoy, BestJoy, WallsNo, VillageNo, Fleet, Shore, Return, GunsEnd, BestEnd, WallsEnd, VillageEnd, Feast, Together }
        /// How long each of them is.
        static readonly float[] Lasts = { 5.6f, 4.4f, 4.4f, 3.7f, 3.3f, 3.3f, 3.3f, 5.2f, 3.4f, 3.4f, 3.4f, 3.4f, 4.2f, 4.4f, 5.8f, 3.9f, 3.9f, 3.6f, 3.6f, 7.5f, 5f };
        static readonly Shot[] Begins = Enumerable.Range(0, (int)Shot.Return).Select(i => (Shot)i).ToArray(), Ends = Enumerable.Range((int)Shot.Return, 7).Select(i => (Shot)i).ToArray();
        public static float At(Shot s) => (s >= Shot.Return ? Ends : Begins).TakeWhile(x => x != s).Sum(x => Lasts[(int)x]);
        public static float Over => Begins.Sum(x => Lasts[(int)x]);
        public static float EndsAfter => Ends.Sum(x => Lasts[(int)x]);
        const float High = 300f, Toy = 6.2f / 225f, Tall = 1.9f, Long = 3.3f, Dip = 0.22f;
        static readonly Vector3[] Spots = { Vector3.zero, new Vector3(-17f, 0f, 13f), new Vector3(4f, 0f, 21f), new Vector3(20f, 0f, 11f) };

        public float clock;
        public Shot shot;
        /// Rafts sail close by just now.
        public bool OnSea => !done && shot is Shot.Farewell or Shot.Sea or Shot.Fleet or Shot.Return;
        public Canvas canvas;
        public Text words;
        public HoldToSkip skip;
        Image fade;
        WarStageGame game;
        System.Action after;
        bool done;

        /// Somebody in it. Its place is in the beach it stands on: x to the right as you look out to sea, z towards the sea.
        public class Figure
        {
            public Transform root, gun;
            public CreatureBody body;
            public Vector3 at;
            public float yaw, size, phase;
            /// Is it singing for joy, and when did its mouth last open?
            public bool sings;
            public float sung = -99f;
            public CreatureLeg waves;
            public Transform[] arms = new Transform[2];
        }

        /// A beach where some of it plays.
        public class Set
        {
            public Vector3 shore, sea, right;
            public Transform root;
            public Transform hutThen, hutNow, flames;
            public Vector3 On(float x, float z) { var p = shore + right * x + sea * z; return new Vector3(p.x, Mathf.Max(Island.SeaY, Island.Height(p.x, p.z)), p.z); }
            public Quaternion Facing(float yaw) => Quaternion.LookRotation(sea) * Quaternion.Euler(0f, yaw, 0f);
        }

        /// Yours is the first; then the thick walls, the big guns, the best ones and the weak town.
        public readonly List<Set> sets = new List<Set>();
        /// What each tribe looked like as the years went by (the last: today, their chief), and those who live with it.
        public readonly List<Figure>[] years = new List<Figure>[5], crowd = new List<Figure>[5];
        public Figure ancestor, you;
        public readonly List<Figure> wavers = new List<Figure>(), settlers = new List<Figure>();
        public readonly List<Transform> rafts = new List<Transform>(), news = new List<Transform>(), fleet = new List<Transform>();
        public Transform picture;
        readonly string[] names = new string[5];
        readonly Color[] colours = new Color[5];
        readonly List<GameObject> hidden = new List<GameObject>();
        readonly List<(Transform dot, int isle, float k)> dots = new List<(Transform, int, float)>();
        readonly List<Transform> toyBoats = new List<Transform>();
        public readonly List<Transform> toyHuts = new List<Transform>();
        Transform map, sea;
        Material water;
        int changed = -1;
        float foam;
        void OnDestroy() => CellAssets.Kill(water);

        static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// Which of the tribes are for guns (the others hate violence).
        public static bool Loves(int tribe) => tribe is Kin.Guns or Kin.Best;
        /// (The weak town is the last here.)
        static int Of(int tribe) => tribe == 4 ? Kin.Village : tribe;

        public void Init(WarStageGame g, System.Action then)
        {
            game = g;
            after = then;
            var war = g.data.war;
            (names[0], colours[0]) = ("you", g.Colour);
            for (int i = 1; i < 4; i++) (names[i], colours[i]) = (war.isles[i - 1].tribe.name, TribeColours.All[Mathf.Clamp(war.isles[i - 1].colour, 0, TribeColours.All.Length - 1)]);
            (names[4], colours[4]) = (war.town.tribe.name, g.TownColour);
            FindBeaches();
            CellAssets.shareTints = true;
            try
            {
                if (ending) MakeHomecoming();
                else
                {
                    MakeHome();
                    for (int i = 1; i < 5; i++) MakeTribe(i, i == 4 ? war.town.tribe.hut : war.isles[i - 1].tribe.hut);
                    MakeFleet();
                }
            }
            finally { CellAssets.shareTints = false; }
            MakeMap();
            Island.Use(war.MapOf(war.at, g.data.map));
            MakeScreen();
            if (ending) MakeCard();
            Step(0f, false);
        }

        // ---------- The places ----------

        /// Five beaches, open, away from your village and from each other. Yours looks towards the evening sun.
        void FindBeaches()
        {
            var sun = -Flat(game.day.sun.transform.forward).normalized;
            var all = new List<(Vector3 at, float bad)>();
            foreach (var p in Boat.Beaches(game))
            {
                var inland = -Flat(p).normalized;
                float bad = 0f;
                for (int i = -2; i <= 2; i++)
                    for (float d = 3f; d < 16f; d += 3f)
                    {
                        var q = game.Ground(p + Quaternion.Euler(0f, i * 24f, 0f) * inland * d);
                        bad += (Island.Depth(q.x, q.z) > 0f ? 2f : 0f) + Mathf.Max(0f, Mathf.Abs(q.y - p.y - d * 0.09f) - 0.4f) * 1.2f;
                    }
                bad += Mathf.Max(0f, 45f - Flat(p - game.fireAt).magnitude) * 2f;
                // (At the end there are camps, and your boat.)
                if (game.boat != null) bad += Mathf.Max(0f, 26f - Flat(p - game.boat.beach).magnitude) * 3f;
                if (game.camps != null) foreach (var c in game.camps.all) bad += Mathf.Max(0f, 32f - Flat(p - c.at).magnitude) * 3f;
                all.Add((p, bad));
            }
            var spots = new List<Vector3>();
            for (float apart = 60f; spots.Count < 5 && apart > 2f; apart *= 0.7f)
            {
                spots.Clear();
                foreach (var (p, _) in all.OrderBy(a => a.bad - 9f * Vector3.Dot(Flat(a.at).normalized, sun))) { if (spots.Count == 0) spots.Add(p); }
                foreach (var (p, _) in all.OrderBy(a => a.bad)) if (spots.Count < 5 && spots.TrueForAll(s => Flat(s - p).magnitude > apart)) spots.Add(p);
            }
            while (spots.Count < 5) spots.Add(spots.Count > 0 ? spots[0] : game.finder.Landings(1)[0]);
            foreach (var p in spots)
            {
                var out_ = Flat(p).normalized;
                var s = new Set { shore = p, sea = out_, right = Vector3.Cross(Vector3.up, out_), root = new GameObject("beach").transform };
                s.root.SetParent(transform, false);
                sets.Add(s);
                // No trunk in the way; those further back stay.
                foreach (var o in game.island.obstacles)
                {
                    if (o.model == null || !o.model.gameObject.activeSelf) continue;
                    var d = new Vector3(o.at.x, 0f, o.at.y) - Flat(p);
                    float z = Vector3.Dot(d, s.sea), x = Vector3.Dot(d, s.right);
                    if (z < -15f - o.spread || z > 14f || Mathf.Abs(x) > 13f + o.spread) continue;
                    o.model.gameObject.SetActive(false);
                    hidden.Add(o.model.gameObject);
                }
            }
        }

        Figure Make(Set set, CreatureDesign design, int style, Color colour, bool chief, float x, float z, float yaw, GunDesign gun = null)
        {
            var f = new Figure { root = new GameObject("figure").transform, at = new Vector3(x, 0f, z), yaw = yaw, phase = (x * 1.7f + z * 0.9f) % 3f };
            f.root.SetParent(set.root, false);
            f.body = f.root.gameObject.AddComponent<CreatureBody>();
            f.body.Build(design);
            if (style >= 0) TribeDress.Put(f.body, style, colour);
            if (chief) Headdress.Put(f.body, colour, style);
            f.size = Mathf.Min(Tall / Mathf.Max(0.2f, f.body.Height), Long / Mathf.Max(0.2f, f.body.Length)) * (chief ? 1.1f : 0.92f + 0.12f * Mathf.Repeat(f.phase * 3.3f, 1f));
            f.root.localScale = Vector3.one * f.size;
            // What it waves with: an arm, or a front foot if it has two more.
            foreach (var p in design.parts)
                if (CreaturePartCatalog.Get(p.id)?.grab == true && f.body.PartModel(p.uid) is Transform model && model.Find("swing") is Transform swing)
                    f.arms[Mathf.DeltaAngle(0f, p.around) > 0f ? 0 : 1] = swing;
            if (f.arms[0] == null && design.LegPairs >= 2) f.waves = design.legs.Where(l => !l.Left).OrderByDescending(l => l.along).First();
            if (gun != null)
            {
                var on = f.body.Surface(0.62f, 62f, out var up);
                f.gun = new GameObject("gun").AddComponent<GunBody>().transform;
                f.gun.SetParent(f.body.Torso, false);
                f.gun.localPosition = on + up * 0.09f;
                f.gun.localScale = Vector3.one * (Soldier.GunSize / f.size);
                f.gun.GetComponent<GunBody>().Build(gun);
            }
            f.body.groundAt = q => Mathf.Max(Island.Height(q.x, q.z), -5f);
            return f;
        }

        void MakeHome()
        {
            var s = sets[0];
            var war = game.data.war;
            ancestor = Make(s, war.chief, TribeDress.Home, colours[0], true, -1.5f, -2.6f, 6f);
            wavers.Add(Make(s, war.chief, TribeDress.Home, colours[0], false, 1.4f, -1.7f, -8f));
            wavers.Add(Make(s, war.chief, TribeDress.Home, colours[0], false, -4.4f, -1.2f, 16f));
            wavers.Add(Make(s, war.chief, TribeDress.Home, colours[0], false, 4.2f, -3.2f, -14f));
            for (int i = 0; i < 3; i++)
            {
                rafts.Add(StrangerHuts.Raft(s.root, colours[0]));
                foreach (int k in new[] { 0, 3, 4 }) if (i < 2 || k > 0)
                {
                    var f = Make(s, war.chief, TribeDress.Home, colours[0], false, 0f, 0f, 180f);
                    f.at = StrangerHuts.Places[k] + new Vector3(0f, 0f, k == 0 ? -0.6f : 0f);
                    f.phase = i * 3 + k;
                    f.root.SetParent(rafts[i], false);
                    settlers.Add(f);
                }
            }
            you = Make(s, war.chief, TribeDress.Home, colours[0], true, 0f, -2.2f, 0f, war.Gun);
            // Your news goes out: a raft with a big picture of your gun.
            news.Add(News(s));
            picture = news[0].Find("board");
        }

        void MakeTribe(int i, int style)
        {
            var s = sets[i];
            var war = game.data.war;
            style = Mathf.Clamp(style, 0, 3);
            Transform Hut(string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(s.root, false);
                t.position = s.On(-6.2f, -9.5f) + Vector3.down * 0.12f;
                t.rotation = s.Facing(24f);
                return t;
            }
            s.hutThen = Hut("hut then");
            StrangerHuts.HomeHut(s.hutThen, colours[0]);
            s.hutNow = Hut("hut now");
            StrangerHuts.Hut(style, s.hutNow, colours[i]);
            Campfire(s);
            Bunting(s, colours[i]);

            years[i] = new List<Figure>();
            for (int k = 0; k < 4; k++)
            {
                var d = Kin.Of(war.chief, Of(i), colours[i], k / 3f);
                years[i].Add(Make(s, d, k < 2 ? TribeDress.Home : style, k < 2 ? colours[0] : colours[i], k == 3, 0f, -3.4f, 14f));
            }
            var now = years[i][3].body.design;
            crowd[i] = new List<Figure>();
            GunType gun = i == Kin.Guns ? GunType.Shotgun : GunType.Sniper;
            foreach (var (x, z, yaw) in new[] { (-3.2f, -4.4f, 30f), (3.3f, -4.6f, -22f), (-1.6f, -6.6f, 14f), (1.9f, -6.9f, -6f) })
                crowd[i].Add(Make(s, now, style, colours[i], false, x, z, yaw, Loves(i) ? GunDesign.Ready(crowd[i].Count % 2 == 0 ? gun : GunType.Pistol, colours[i]) : null));
            news.Add(News(s));
        }

        /// Their fire, on the beach: logs in a ring of stones.
        static void Campfire(Set s)
        {
            s.flames = Camps.FirePit(s.root);
            s.flames.parent.position = s.On(4.6f, -7.2f);
            s.flames.parent.localScale = Vector3.one * 1.25f;
        }

        /// A torch on a tall cane, with a woven cup for the fire. It stands on whatever is under it.
        static Transform Torch(Transform parent, Vector3 foot, out Transform flames)
        {
            var root = new GameObject("torch").transform;
            root.SetParent(parent, false);
            root.localPosition = foot;
            Camps.Part(root, "torch cane", new Color(0.76f, 0.6f, 0.34f), b =>
            {
                StrangerHuts.Stick(b, Vector3.down * 0.12f, Vector3.up * TorchHigh, 0.055f, 0.045f);
                // (The knots of the cane.)
                for (int i = 1; i < 5; i++) MeshKit.Cone(b, StrangerHuts.Up(0f, i * 0.36f, 0f), 10, 0.06f, 0.035f, 0.06f);
            });
            Camps.Part(root, "torch cup", new Color(0.5f, 0.32f, 0.2f), b => MeshKit.Cone(b, StrangerHuts.Up(0f, TorchHigh - 0.2f, 0f), 14, 0.06f, 0.4f, 0.19f));
            Camps.Part(root, "torch weave", new Color(0.88f, 0.72f, 0.44f), b =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float up = 0.03f + i * 0.12f, r = Mathf.Lerp(0.06f, 0.19f, up / 0.4f) + 0.008f;
                    int turn = i;
                    StrangerHuts.Bent(b, 40, 0.017f, k => StrangerHuts.Round(k * StrangerHuts.Whole, r + 0.008f * Mathf.Sin(k * StrangerHuts.Whole * 7f + turn * Mathf.PI), TorchHigh - 0.2f + up));
                }
                // (Tied to the cane below.)
                for (int i = 0; i < 3; i++) StrangerHuts.Bent(b, 16, 0.014f, k => StrangerHuts.Round(k * StrangerHuts.Whole, 0.058f, TorchHigh - 0.3f + i * 0.028f));
            });
            flames = Firelight.Flames(root);
            flames.localPosition = Vector3.up * (TorchHigh + 0.12f);
            return root;
        }
        public const float TorchHigh = 1.75f, TorchFire = 0.42f;

        /// A rope with little flags between two poles, behind them.
        static void Bunting(Set s, Color colour)
        {
            Vector3 a = s.On(-1.6f, -10.5f), b = s.On(7.4f, -9.4f);
            foreach (var p in new[] { a, b })
            {
                var pole = new GameObject("pole").transform;
                pole.SetParent(s.root, false);
                pole.position = p;
                Camps.Part(pole, "story pole", new Color(0.36f, 0.24f, 0.19f), m => StrangerHuts.Stick(m, Vector3.down * 0.5f, new Vector3(0f, 3.5f, 0f), 0.1f, 0.07f));
            }
            Trimmings.Bunting(s.root, a + Vector3.up * 3.3f, b + Vector3.up * 3.3f, colour);
        }

        Transform News(Set s)
        {
            var t = StrangerHuts.Raft(s.root, colours[0]);
            t.name = "news raft";
            var b = new GameObject("board").transform;
            b.SetParent(t, false);
            // (Before the sail, on two posts, so that it can be seen from the shore.)
            b.localPosition = new Vector3(0f, 2.05f, 0.9f);
            b.localScale = Vector3.one * 1.75f;
            Camps.Part(b, "story boards", new Color(0.5f, 0.32f, 0.22f), m =>
            {
                foreach (float x in new[] { -1f, 1f }) StrangerHuts.Stick(m, new Vector3(x * 0.72f, -1.1f, -0.08f), new Vector3(x * 0.72f, 0.66f, -0.08f), 0.055f, 0.05f);
                foreach (float x in new[] { -1f, 1f }) StrangerHuts.Stick(m, new Vector3(-1.14f, x * 0.55f, 0f), new Vector3(1.14f, x * 0.55f, 0f), 0.055f, 0.055f);
                foreach (float x in new[] { -1f, 1f }) StrangerHuts.Stick(m, new Vector3(x * 1.06f, -0.63f, 0f), new Vector3(x * 1.06f, 0.63f, 0f), 0.055f, 0.055f);
            });
            Camps.Part(b, "story cloth", new Color(0.98f, 0.92f, 0.78f), m => StrangerHuts.Sheet(m, 12, 6, (u, v) => new Vector3((u - 0.5f) * 2.1f, (0.5f - v) * 1.08f, 0.02f * Mathf.Sin(u * 9f))));
            var gun = new GameObject("picture").AddComponent<GunBody>();
            gun.transform.SetParent(b, false);
            gun.Build(game.data.war.Gun);
            // (Flat against the cloth, as big as it goes.)
            var box = new Bounds();
            bool any = false;
            foreach (var f in gun.GetComponentsInChildren<MeshFilter>())
            {
                var to = gun.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices) { var p = to.MultiplyPoint3x4(v); if (any) box.Encapsulate(p); else { box = new Bounds(p, Vector3.zero); any = true; } }
            }
            float big = Mathf.Min(1.75f / Mathf.Max(0.1f, box.size.z), 0.84f / Mathf.Max(0.1f, box.size.y));
            var turn = Quaternion.Euler(0f, 90f, 0f);
            gun.transform.localRotation = turn;
            gun.transform.localScale = new Vector3(big * 0.35f, big, big);
            gun.transform.localPosition = new Vector3(0f, 0f, 0.1f) - turn * Vector3.Scale(box.center, gun.transform.localScale);
            return t;
        }

        /// Six rafts of those who love guns, with torches.
        void MakeFleet()
        {
            for (int i = 0; i < 6; i++)
            {
                int tribe = i % 2 == 0 ? Kin.Best : Kin.Guns;
                var t = StrangerHuts.Raft(sets[0].root, colours[tribe]);
                t.name = "war raft";
                fleet.Add(t);
                for (int k = 0; k < (i < 3 ? 3 : 2); k++)
                {
                    var f = Make(sets[0], years[tribe][3].body.design, crowdStyle(tribe), colours[tribe], k == 0 && i < 2, 0f, 0f, 0f, GunDesign.Ready(tribe == Kin.Guns ? GunType.Shotgun : GunType.Sniper, colours[tribe]));
                    f.at = StrangerHuts.Places[new[] { 0, 3, 4 }[k]] + new Vector3(0f, 0f, k == 0 ? -0.4f : 0f);
                    f.phase = i + k * 1.3f;
                    f.root.SetParent(t, false);
                    aboard.Add(f);
                }
                foreach (float x in new[] { -2.2f, 2.2f })
                {
                    var torch = Torch(t, new Vector3(x, StrangerHuts.Deck, 2.6f), out var flames);
                    torches.Add((torch, flames));
                }
            }
            int crowdStyle(int tribe) => Mathf.Clamp(game.data.war.isles[tribe - 1].tribe.hut, 0, 3);
        }
        readonly List<Figure> aboard = new List<Figure>();
        public readonly List<(Transform torch, Transform flames)> torches = new List<(Transform, Transform)>();

        // ---------- The map ----------

        void MakeMap()
        {
            map = new GameObject("map").transform;
            map.SetParent(transform, false);
            map.localPosition = Vector3.up * High;
            sea = new GameObject("sea").transform;
            sea.SetParent(map, false);
            var mesh = new Mesh { name = "story sea", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-500f, 0f, -500f), new Vector3(-500f, 0f, 500f), new Vector3(500f, 0f, 500f), new Vector3(500f, 0f, -500f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            sea.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            sea.gameObject.AddComponent<MeshRenderer>().sharedMaterial = water = new Material(game.waterMaterial) { hideFlags = HideFlags.DontSave };
            water.SetColor("_BaseColor", new Color(0.03f, 0.28f, 0.5f));
            var war = game.data.war;
            for (int i = 0; i < Isles.Many; i++)
            {
                var land = FarLands.Of(war.MapOf(i, game.data.map));
                var t = new GameObject("toy island " + i).transform;
                t.SetParent(map, false);
                t.localPosition = Spots[i];
                t.localScale = Vector3.one * Toy;
                FarLands.Put(t, "ground", land.mesh, Color.white, 0f);
                FarLands.Put(t, "shore", land.shore, Color.white, 0f);
                var hut = new GameObject("toy hut").transform;
                hut.SetParent(map, false);
                hut.localPosition = Spots[i] + new Vector3(0f, land.At(0f, -70f), -70f) * Toy;
                hut.localRotation = Quaternion.Euler(0f, 200f, 0f);
                StrangerHuts.HomeHut(hut, colours[0]);
                toyHuts.Add(hut);
                if (i == 0) continue;
                toyBoats.Add(StrangerHuts.Raft(map, colours[0]));
                Way(i, out var a, out var b);
                int n = Mathf.RoundToInt((b - a).magnitude / 0.85f);
                for (int k = 1; k < n; k++)
                {
                    var d = new GameObject("dot").transform;
                    d.SetParent(map, false);
                    Village.Piece(d, "story dot", MeshKit.Cached("story dot", m => MeshKit.Sphere(m, MeshKit.TRS(Vector3.up * 0.03f, Vector3.zero, new Vector3(0.13f, 0.05f, 0.13f)), 10, 6)), CellAssets.part, new Color(1f, 0.97f, 0.86f));
                    d.localPosition = OnWay(i, k / (float)n);
                    d.localScale = Vector3.zero;
                    dots.Add((d, i, k / (float)n));
                }
            }
        }

        /// From shore to shore, bending a little.
        void Way(int isle, out Vector3 a, out Vector3 b)
        {
            var d = (Spots[isle] - Spots[0]).normalized;
            a = Spots[0] + d * 7.2f;
            b = Spots[isle] - d * 7.4f;
        }
        Vector3 OnWay(int isle, float k)
        {
            Way(isle, out var a, out var b);
            return Vector3.Lerp(a, b, k) + Vector3.Cross(Vector3.up, (b - a).normalized) * (1.1f * Mathf.Sin(k * Mathf.PI) * (isle == 2 ? -1f : 1f));
        }

        // ---------- The screen ----------

        void MakeScreen()
        {
            var host = new GameObject("Story screen");
            host.transform.SetParent(transform, false);
            canvas = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(canvas.transform, "Fade", Color.black, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            // Like at the pictures: dark above and below, the words in the dark.
            foreach (bool top in new[] { false, true })
            {
                var bar = UiKit.Box(canvas.transform, "Bar", Color.black, null);
                bar.raycastTarget = false;
                if (top) bar.rectTransform.Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-900f, -92f), new Vector2(900f, 400f));
                else bar.rectTransform.Place(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-900f, -400f), new Vector2(900f, 112f));
            }
            words = UiKit.Label(canvas.transform, "", 30, UiKit.Ink, TextAnchor.MiddleCenter);
            words.raycastTarget = false;
            words.rectTransform.Place(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(60f, 14f), new Vector2(-60f, 102f));
            skip = new HoldToSkip(canvas.transform);
            skip.Reset();
        }

        public string Saying => shot switch
        {
            Shot.Farewell or Shot.Sea => "Long ago, some of your people sailed away.",
            Shot.Map => "They found new islands, and stayed there.",
            Shot.Walls => $"Years went by, and they changed. These became the {names[1]}.",
            Shot.Guns => $"These became the {names[2]}.",
            Shot.Best => $"These became the {names[3]}.",
            Shot.Village => $"And these became the {names[4]}.",
            Shot.News => "Now you send everyone a picture of your gun.",
            Shot.GunsJoy => $"The {names[2]} love it!",
            Shot.BestJoy => $"The {names[3]} love it too. They all make guns!",
            Shot.WallsNo => $"The {names[1]} hate violence.",
            Shot.VillageNo => $"The {names[4]} hate it too.",
            Shot.Return => "The war is over. The lost families come home.",
            Shot.GunsEnd => $"The {names[2]} lay down their guns.",
            Shot.BestEnd => $"So do the {names[3]}.",
            Shot.WallsEnd => Friends(Kin.Walls) ? $"The {names[1]} wanted peace all along." : $"The {names[1]} fly your flag now.",
            Shot.VillageEnd => Friends(4) ? $"The {names[4]} are your friends again." : $"The {names[4]} fly your flag now.",
            Shot.Feast => "Tonight, everybody dances round one fire.",
            Shot.Together => "Four islands, and one big family again.",
            _ => "And that is how the war began.",
        };

        // ---------- Every moment ----------

        public void Step(float dt) => Step(dt, HoldToSkip.Holding);

        public void Step(float dt, bool holding)
        {
            if (done) return;
            clock += dt;
            if (ending)
            {
                if (!CardShowing && (skip.Step(dt, holding) || clock >= EndsAfter)) ShowCard();
                if (CardShowing) { Together(clock - At(Shot.Together), dt); return; }
            }
            else if (skip.Step(dt, holding) || clock >= Over) { Finish(); return; }
            float t = clock;
            var order = ending ? Ends : Begins;
            int n = 0;
            while (n < order.Length - 1 && t >= Lasts[(int)order[n]]) t -= Lasts[(int)order[n++]];
            shot = order[n];
            if (ending) ShowEnding(t, dt); else Show(t, dt);
            // Each line fades in and out; two shots with the same words keep them.
            float last = Lasts[(int)shot];
            bool same0 = shot is Shot.Sea or Shot.Shore, same1 = shot is Shot.Farewell or Shot.Fleet;
            float shows = Mathf.Min(same0 ? 1f : Part(t, 0.15f, 0.6f), same1 ? 1f : 1f - Part(t, last - 0.4f, last - 0.05f));
            words.text = Saying;
            words.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, shows);
            float dark = Mathf.Max(1f - Part(t, 0f, n == 0 ? 0.9f : Dip), shot == Shot.Together ? 0f : Part(t, last - (n == order.Length - 1 ? 0.9f : Dip), last - 0.02f));
            fade.color = new Color(0f, 0f, 0f, dark);
        }

        public void Finish()
        {
            if (done) return;
            done = true;
            canvas.enabled = false;
            foreach (var h in hidden) if (h != null) h.SetActive(true);
            hidden.Clear();
            game.look.puffs.Clear();
            Firelight.Dark();
            gameObject.SetActive(false);
            CellAssets.Kill(gameObject);
            after?.Invoke();
        }

        /// Somebody stands there: hop (how high), wave, dance; turn: further round.
        void Stand(Set s, Figure f, float dt, float hop = 0f, bool wave = false, float turn = 0f, Vector3? sees = null)
        {
            f.root.position = s.On(f.at.x, f.at.z) + Vector3.up * hop;
            f.root.rotation = s.Facing(f.yaw + turn);
            Move(f, dt, wave, sees);
        }

        /// On a raft, where its place is.
        void Aboard(Figure f, float dt, bool wave, float hop = 0f, Vector3? sees = null)
        {
            f.root.localPosition = f.at + Vector3.up * hop;
            f.root.localRotation = Quaternion.Euler(0f, f.yaw, 0f);
            f.body.groundAt = null;
            Move(f, dt, wave, sees);
        }

        void Move(Figure f, float dt, bool wave, Vector3? sees)
        {
            float t = clock * 7.5f + f.phase * 2f;
            f.body.lookAt = sees;
            f.body.lean = wave && f.waves != null ? new Vector3(-13f, 0f, 4f + 2f * Mathf.Sin(t)) : Vector3.zero;
            f.body.holds = null;
            if (wave && f.waves != null)
            {
                float reach = f.waves.Reach * f.size;
                var hip = f.body.LegJoints(f.waves.uid).hip;
                var up = hip + f.root.rotation * new Vector3(0.42f + 0.3f * Mathf.Sin(t), 0.72f, 0.3f) * reach * 0.95f;
                f.body.holds = l => l.uid == f.waves.uid ? (up, f.root.rotation * Quaternion.Euler(-75f, 0f, -25f * Mathf.Sin(t))) : ((Vector3, Quaternion)?)null;
            }
            // (Singing: its mouth opens again and again.)
            if (f.sings && clock - f.sung > 0.55f)
            {
                f.sung = clock + 0.1f * Mathf.Sin(f.phase * 5f);
                f.body.MouthVisual?.Act(clock + f.phase);
            }
            f.body.Tick(dt, 0f);
            f.body.Animate(clock + f.phase);
            if (f.arms[0] != null) f.arms[0].localRotation = wave ? Quaternion.Euler(-150f, 0f, 24f * Mathf.Sin(t)) : f.arms[0].localRotation;
        }

        /// A raft on the water before a beach (x beside, z out from the shore), its front this far round from the sea.
        void Float(Set s, Transform raft, float x, float z, float yaw, float rough = 1f)
        {
            float a = clock * 1.3f + x * 0.7f + z * 0.1f;
            var p = s.shore + s.right * x + s.sea * z;
            // (Never on the sand.)
            p.y = Mathf.Max(Island.SeaY + 0.1f + 0.1f * rough * Mathf.Sin(a * 1.3f), Island.Height(p.x, p.z) + 0.3f);
            raft.SetPositionAndRotation(p, s.Facing(yaw) * Quaternion.Euler(2.6f * rough * Mathf.Sin(a), 0f, 3.2f * rough * Mathf.Sin(a * 0.8f + 1f)));
        }

        /// White water behind a raft that sails.
        void Wake(Transform raft, float dt, float much = 1f)
        {
            var puffs = game.look.puffs;
            if (puffs.R(0f, 1f) > dt * 16f * much) return;
            foreach (float side in new[] { -1f, 1f })
                puffs.Add(raft.TransformPoint(new Vector3(side * puffs.R(1.4f, 2.6f), 0f, puffs.R(-3.8f, 3.2f))), raft.right * (side * puffs.R(0.5f, 1.4f)) + Vector3.up * puffs.R(0f, 0.35f), puffs.R(0.7f, 1.3f), 0.16f, 0.42f, new Color(0.95f, 0.99f, 1f, 0.42f), 0.3f);
        }

        void Look(Set s, Vector3 from, Vector3 at, float wide)
        {
            // (x and z on the beach; y above the ground or the water there.)
            var eye = s.On(from.x, from.z) + Vector3.up * from.y;
            var see = s.On(at.x, at.z) + Vector3.up * at.y;
            game.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(see - eye));
            game.cam.fieldOfView = wide;
        }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        void Light(float time)
        {
            game.day.time = Mathf.Repeat(time, 1f);
            game.day.Apply();
        }

        void Fire(Set s, float strength)
        {
            Firelight.Flicker(s.flames, clock, 0.75f);
            Firelight.Shine(s.flames.position + Vector3.up * 0.9f, 18f, Firelight.Colour.linear * (Mathf.Lerp(0.3f, 2.2f, game.day.Night) * strength * (1f + 0.09f * Mathf.Sin(clock * 9f))));
        }

        void Show(float t, float dt)
        {
            float last = Lasts[(int)shot], k = t / last, slow = Smooth(k);
            int beach = shot switch { Shot.Walls or Shot.WallsNo => 1, Shot.Guns or Shot.GunsJoy => 2, Shot.Best or Shot.BestJoy => 3, Shot.Village or Shot.VillageNo => 4, Shot.Map => -1, _ => 0 };
            for (int i = 0; i < sets.Count; i++) if (sets[i].root.gameObject.activeSelf != (i == beach)) sets[i].root.gameObject.SetActive(i == beach);
            if (map.gameObject.activeSelf != (beach < 0)) map.gameObject.SetActive(beach < 0);
            var home = sets[0];
            if (beach == 0)
            {
                bool then = shot is Shot.Farewell or Shot.Sea, war = shot is Shot.Fleet or Shot.Shore;
                foreach (var r in rafts) r.gameObject.SetActive(then);
                foreach (var r in fleet) r.gameObject.SetActive(war);
                ancestor.root.gameObject.SetActive(shot == Shot.Farewell);
                foreach (var w in wavers) w.root.gameObject.SetActive(shot is Shot.Farewell or Shot.Shore);
                you.root.gameObject.SetActive(shot is Shot.News or Shot.Shore);
                news[0].gameObject.SetActive(shot == Shot.News);
                Firelight.Shine(home.shore, 1f, Color.clear);
            }
            switch (shot)
            {
                case Shot.Farewell:
                {
                    Light(0.935f + 0.012f * k);
                    // They wave goodbye from the shore while the rafts get smaller.
                    Stand(home, ancestor, dt, 0f, true);
                    foreach (var w in wavers) Stand(home, w, dt, w == wavers[2] ? Mathf.Abs(Mathf.Sin(clock * 5f)) * 0.3f : 0f, w != wavers[2]);
                    for (int i = 0; i < rafts.Count; i++) { Float(home, rafts[i], new[] { -1.5f, 9f, -11f }[i], new[] { 9f, 13f, 16f }[i] + t * (1.5f + 0.35f * t), new[] { 0f, 8f, -9f }[i]); Wake(rafts[i], dt); }
                    foreach (var f in settlers) Aboard(f, dt, true);
                    Look(home, Vector3.Lerp(V(5.6f, 1.5f, -8.2f), V(3.4f, 3.4f, -10.4f), slow), Vector3.Lerp(V(-1.6f, 1.35f, 4f), V(-0.5f, 1.2f, 14f), slow), 48f);
                    break;
                }
                case Shot.Sea:
                {
                    Light(0.01f);
                    for (int i = 0; i < rafts.Count; i++) { Float(home, rafts[i], new[] { 0f, 11f, -10f }[i], new[] { 74f, 62f, 56f }[i] + t * 3.4f, new[] { 0f, 3f, -3f }[i], 1.6f); Wake(rafts[i], dt, 2f); }
                    foreach (var f in settlers) { f.yaw = 0f; Aboard(f, dt, false); f.yaw = 180f; }
                    // Close beside the first of them, low over the water; the islands ahead.
                    float z = 74f + t * 3.4f;
                    Look(home, Vector3.Lerp(V(6.8f, 1.5f, z + 5.6f), V(6.4f, 2.9f, z - 11.5f), slow), Vector3.Lerp(V(-0.6f, 2.1f, z), V(-1.6f, 2.2f, z + 8f), slow), 50f);
                    break;
                }
                case Shot.Map: Map(t, k); break;
                case Shot.Walls: case Shot.Guns: case Shot.Best: case Shot.Village: Change(beach, t, dt, k); break;
                case Shot.News:
                {
                    Light(0.99f);
                    float away = Smooth(Part(t, 2.1f, 6.5f));
                    Float(home, news[0], 2.6f, 5.4f + away * 24f, 180f * (1f - Smooth(away * 2.5f)), 0.6f);
                    if (away > 0f && away < 1f) Wake(news[0], dt);
                    Stand(home, you, dt, Mathf.Abs(Mathf.Sin(t * 5f)) * 0.42f * Part(t, 1.9f, 2.3f), t > 2.2f, 8f);
                    Aim(you, 0f);
                    // First the picture alone, then you before it.
                    float s = Smooth(Part(t, 1.1f, 2.8f));
                    var board = picture.position;
                    var eye = Vector3.Lerp(board - home.sea * 4.6f + home.right * 0.7f + Vector3.up * 0.1f, home.On(-3.4f, -9.4f) + Vector3.up * 2.3f, s);
                    var see = Vector3.Lerp(board, home.On(1.4f, 3f) + Vector3.up * 1.5f, s);
                    game.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(see - eye));
                    game.cam.fieldOfView = 46f;
                    break;
                }
                case Shot.GunsJoy: case Shot.BestJoy: Joy(beach, t, dt, slow); break;
                case Shot.WallsNo: case Shot.VillageNo: Refuse(beach, t, dt, slow); break;
                case Shot.Fleet:
                {
                    Light(0.585f);
                    Sail(dt, 58f - t * 3f);
                    Look(home, Vector3.Lerp(V(-5.5f, 1f, 39f), V(3.5f, 1.7f, 33f), slow), V(0f, 2.5f, 60f - t * 3f), 44f);
                    break;
                }
                default:
                {
                    Light(0.595f);
                    Sail(dt, 47f - t * 2.4f);
                    you.at = V(0f, 0f, -2.2f);
                    Stand(home, you, dt);
                    Aim(you, Smooth(Part(t, 0.7f, 1.3f)));
                    foreach (var w in wavers) Stand(home, w, dt);
                    Look(home, Vector3.Lerp(V(2.6f, 1.75f, -6.4f), V(3.3f, 3.5f, -10.6f), slow), Vector3.Lerp(V(-0.4f, 1.7f, 6f), V(-0.8f, 1.9f, 14f), slow), 46f);
                    break;
                }
            }
        }

        /// Its gun points a little up when it is glad or ready.
        static void Aim(Figure f, float up) { if (f.gun != null) f.gun.localRotation = Quaternion.Euler(Mathf.Lerp(14f, -16f, up), 0f, 0f); }

        void Sail(float dt, float z)
        {
            for (int i = 0; i < fleet.Count; i++) { Float(sets[0], fleet[i], new[] { 0f, 8.5f, -8.5f, 16.5f, -17f, 3f }[i], z + new[] { 0f, 5f, 6f, 12f, 13f, 17f }[i], 180f, 1.2f); Wake(fleet[i], dt, 1.4f); }
            foreach (var f in aboard) { Aboard(f, dt, false); Aim(f, 0.5f + 0.5f * Mathf.Sin(clock * 2f + f.phase)); }
            foreach (var (_, flames) in torches) { Firelight.Flicker(flames, clock, TorchFire); flames.rotation = Quaternion.identity; }
        }

        void Map(float t, float k)
        {
            Light(0.02f);
            for (int i = 0; i < toyBoats.Count; i++)
            {
                float on = Smooth(Part(t, 0.1f + i * 0.2f, 2.9f + i * 0.2f));
                var at = OnWay(i + 1, on);
                var way = OnWay(i + 1, Mathf.Min(1f, on + 0.02f)) - OnWay(i + 1, Mathf.Max(0f, on - 0.02f));
                toyBoats[i].localPosition = at + Vector3.up * (0.05f + 0.03f * Mathf.Sin(clock * 2.1f + i));
                toyBoats[i].localRotation = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, 4f * Mathf.Sin(clock * 1.5f + i));
                toyBoats[i].localScale = Vector3.one * 0.26f;
                // A hut stands there soon after.
                float up = Part(t, 3f + i * 0.2f, 3.35f + i * 0.2f);
                toyHuts[i + 1].localScale = Vector3.one * (0.42f * up * (1f + 0.35f * Mathf.Sin(up * Mathf.PI)));
            }
            toyHuts[0].localScale = Vector3.one * 0.42f;
            foreach (var (dot, isle, at) in dots) dot.localScale = Vector3.one * Part(Smooth(Part(t, 0.1f + (isle - 1) * 0.2f, 2.9f + (isle - 1) * 0.2f)), at, at + 0.03f);
            float s = Smooth(k);
            Vector3 eye = map.TransformPoint(Vector3.Lerp(V(-1f, 11f, -15f), V(1.5f, 20f, -17.5f), s)), see = map.TransformPoint(Vector3.Lerp(V(1f, 0f, 3f), V(1.5f, 0f, 8.6f), s));
            game.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(see - eye));
            game.cam.fieldOfView = 48f;
        }

        /// Three times they change, while the days race by.
        void Change(int i, float t, float dt, float k)
        {
            var s = sets[i];
            float first = shot == Shot.Walls ? 1.25f : 0.8f;
            int now = t < first ? 0 : t < first + 0.6f ? 1 : t < first + 1.2f ? 2 : 3;
            float since = t - (now == 0 ? -9f : first + (now - 1) * 0.6f);
            // (Three quick days, and it stands still at noon.)
            Light(Mathf.Repeat(0.3f + 2f * Smooth(Part(t, first - 0.6f, first + 1.4f)), 1f));
            Fire(s, 1f);
            news[i].gameObject.SetActive(false);
            for (int j = 0; j < 4; j++) if (years[i][j].root.gameObject.activeSelf != (j == now)) years[i][j].root.gameObject.SetActive(j == now);
            foreach (var c in crowd[i]) c.root.gameObject.SetActive(false);
            var f = years[i][now];
            f.at = V(0f, 0f, -3.4f);
            float pop = now == 0 ? 0f : Mathf.Exp(-7f * since) * Mathf.Cos(since * 19f);
            f.root.localScale = Vector3.Scale(Vector3.one * f.size, new Vector3(1f - 0.2f * pop, 1f + 0.3f * pop, 1f - 0.2f * pop));
            Stand(s, f, dt, now == 3 && since > 0.35f ? Mathf.Abs(Mathf.Sin((since - 0.35f) * 5f)) * 0.22f : 0f, false, 8f * Mathf.Sin(clock * 1.1f), game.cam.transform.position);
            if (now != changed)
            {
                changed = now;
                var puffs = game.look.puffs;
                if (now > 0)
                    for (int j = 0; j < 34; j++)
                    {
                        float a = j * 0.185f;
                        var way = s.right * Mathf.Cos(a) + s.sea * Mathf.Sin(a);
                        puffs.Add(f.root.position + way * 0.8f + Vector3.up * puffs.R(0.1f, 1.7f), way * puffs.R(0.8f, 2.6f) + Vector3.up * puffs.R(0.2f, 1.6f), puffs.R(0.4f, 0.8f), 0.2f, 0.38f, Color.Lerp(colours[0], colours[i], now / 3f) + new Color(0.12f, 0.12f, 0.12f, 0f), 0f, 0.35f);
                    }
            }
            // The hut changes with them.
            float hut = t - first - 0.9f;
            s.hutThen.gameObject.SetActive(hut < 0f);
            s.hutNow.gameObject.SetActive(hut >= 0f);
            if (hut >= 0f) { float wave = Mathf.Exp(-6f * hut) * Mathf.Cos(hut * 15f); s.hutNow.localScale = new Vector3(1f - 0.12f * wave, 1f + 0.22f * wave, 1f - 0.12f * wave); }
            // From the water's edge, going slowly round and nearer.
            Look(s, Vector3.Lerp(V(4.6f, 2f, 4.4f), V(2.4f, 1.95f, 2.8f), Smooth(k)), Vector3.Lerp(V(-1.1f, 1.45f, -4.5f), V(-0.7f, 1.2f, -3.8f), Smooth(k)), 46f);
        }

        /// All of a tribe on the beach, and your picture has come.
        void Here(int i)
        {
            var s = sets[i];
            changed = -1;
            s.hutThen.gameObject.SetActive(false);
            s.hutNow.gameObject.SetActive(true);
            s.hutNow.localScale = Vector3.one;
            for (int j = 0; j < 4; j++) years[i][j].root.gameObject.SetActive(j == 3);
            var chief = years[i][3];
            chief.at = V(0f, 0f, -2.6f);
            chief.root.localScale = Vector3.one * chief.size;
            foreach (var c in crowd[i]) c.root.gameObject.SetActive(true);
            news[i].gameObject.SetActive(true);
            Fire(s, 1f);
        }

        void Joy(int i, float t, float dt, float slow)
        {
            var s = sets[i];
            Light(0.02f);
            Here(i);
            Float(s, news[i], -5.6f, 5.6f, 205f, 0.5f);
            float glad = Part(t, 0.25f, 0.6f);
            if (t >= 0.4f && t - dt < 0.4f) game.noises.Play(Noise.Cheer);
            var chief = years[i][3];
            Stand(s, chief, dt, Mathf.Abs(Mathf.Sin(clock * 5.6f)) * 0.62f * glad, true, 12f * Mathf.Sin(clock * 3f));
            var puffs = game.look.puffs;
            for (int j = 0; j < crowd[i].Count; j++)
            {
                var f = crowd[i][j];
                Stand(s, f, dt, Mathf.Abs(Mathf.Sin(clock * 5.2f + j * 0.9f)) * 0.5f * glad, false, 10f * Mathf.Sin(clock * 4f + j));
                if (f.gun == null) continue;
                f.gun.localRotation = Quaternion.Euler(Mathf.Lerp(10f, -72f, glad), 0f, 0f);
                // They shoot into the air, one after the other.
                float beat = Mathf.Repeat(t - 0.7f - j * 0.24f, 0.96f);
                if (t < 0.7f || beat >= dt || dt <= 0f) continue;
                var gun = f.gun.GetComponent<GunBody>();
                Vector3 at = gun.muzzle.position, up = f.gun.forward;
                game.noises.Play(WarSounds.Of(gun.design.type), at, 0.4f);
                puffs.Add(at + up * 0.1f, up * 1.5f, 0.1f, 0.42f, 0.2f, new Color(1f, 0.86f, 0.45f, 1f), 0f, 1f);
                for (int n = 0; n < 6; n++) puffs.Add(at, up * puffs.R(5f, 10f) + Random.insideUnitSphere * 1.6f, puffs.R(0.3f, 0.6f), 0.05f, 0.015f, new Color(1f, 0.7f, 0.25f, 1f), 5f, 1f);
                for (int n = 0; n < 3; n++) puffs.Add(at + up * 0.2f, up * puffs.R(0.6f, 1.6f) + Vector3.up * 0.4f, puffs.R(0.8f, 1.3f), 0.12f, 0.5f, new Color(0.8f, 0.78f, 0.8f, 0.3f));
            }
            // Bits of coloured cloth in the air.
            for (foam += dt * 26f; foam > 1f; foam--)
                puffs.Add(s.On(puffs.R(-5f, 5f), puffs.R(-7f, 0f)) + Vector3.up * puffs.R(3.4f, 4.6f), new Vector3(puffs.R(-0.6f, 0.6f), puffs.R(-0.4f, 0.4f), puffs.R(-0.6f, 0.6f)), puffs.R(1.2f, 2f), 0.075f, 0.06f, puffs.R(0f, 1f) < 0.4f ? colours[i] : puffs.R(0f, 1f) < 0.5f ? new Color(1f, 0.84f, 0.3f) : Color.white, 1.4f, 0.8f);
            Look(s, Vector3.Lerp(V(4.4f, 1.8f, 4.4f), V(1.6f, 2.3f, 4.6f), slow), V(-0.5f, 1.75f, -4f), 52f);
        }

        void Refuse(int i, float t, float dt, float slow)
        {
            var s = sets[i];
            Light(0.03f);
            Here(i);
            // The raft is sent back.
            float back = Smooth(Part(t, 1.2f, 4.2f));
            Float(s, news[i], -4.4f, 6f + back * 13f, 200f + 60f * back, 0.6f);
            if (back > 0f && back < 1f) Wake(news[i], dt, 0.7f);
            var chief = years[i][3];
            float on = Part(t, 0.3f, 0.6f);
            Stand(s, chief, dt, 0f, false, Mathf.Sin(clock * 6.5f) * 30f * on);
            for (int j = 0; j < crowd[i].Count; j++)
            {
                var f = crowd[i][j];
                Stand(s, f, dt, 0f, false, Mathf.Sin(clock * 5.8f + j * 0.8f) * 26f * on);
                foreach (var e in f.body.eyes) e.frown = 1f;
            }
            foreach (var e in chief.body.eyes) e.frown = 1f;
            Look(s, Vector3.Lerp(V(3.2f, 1.9f, 4.4f), V(4.4f, 2.2f, 4f), slow), Vector3.Lerp(V(-0.7f, 1.35f, -3.6f), V(-1.4f, 1.3f, -2.4f), slow), 50f);
        }
    }
}

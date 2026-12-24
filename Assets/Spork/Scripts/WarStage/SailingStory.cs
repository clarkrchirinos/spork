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
    /// After the first gun: why there is a war. The four islands small as toys on the sea. Long ago boats sailed out from yours;
    /// years went by and they lost sight of each other; now everyone gets a picture of your gun. Two love it, two hate it.
    /// Holding any key skips it.
    public class SailingStory : MonoBehaviour
    {
        /// When each part begins, and when it is over.
        public const float Years = 7f, News = 14f, Cheer = 20f, Shake = 25.5f, End = 31f, Over = 35f;
        const float High = 300f, Toy = 6.2f / 225f;
        static readonly Vector3[] Spots = { Vector3.zero, new Vector3(-17f, 0f, 13f), new Vector3(4f, 0f, 21f), new Vector3(20f, 0f, 11f) };

        public float clock;
        public Canvas canvas;
        public Text words;
        public HoldToSkip skip;
        Image fade, panel;
        WarStageGame game;
        System.Action after;
        bool done;

        /// Somebody on one of the islands: yours, those of the three others, and the weak town's (the last).
        public class Figure { public Transform root; public CreatureBody body; public Vector3 at; public float yaw, hop, turn, tall; public GunBody gun; public string name; }
        public readonly List<Figure> figures = new List<Figure>();
        /// The boats of long ago, and those with the picture of your gun.
        public readonly List<Transform> boats = new List<Transform>(), news = new List<Transform>();
        readonly List<Transform> boards = new List<Transform>();
        readonly List<(Transform dot, int isle, float k)> dots = new List<(Transform, int, float)>();
        Transform sea;
        Material water;
        void OnDestroy() => CellAssets.Kill(water);

        static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));

        /// Which of the four are for guns (the others hate violence).
        public static bool Loves(int isle) => isle >= 2;

        public void Init(WarStageGame g, System.Action then)
        {
            game = g;
            after = then;
            transform.position = Vector3.up * High;
            var war = g.data.war;
            sea = new GameObject("sea").transform;
            sea.SetParent(transform, false);
            var mesh = new Mesh { name = "story sea", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-500f, 0f, -500f), new Vector3(-500f, 0f, 500f), new Vector3(500f, 0f, 500f), new Vector3(500f, 0f, -500f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            sea.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            sea.gameObject.AddComponent<MeshRenderer>().sharedMaterial = water = new Material(g.waterMaterial) { hideFlags = HideFlags.DontSave };
            water.SetColor("_BaseColor", new Color(0.03f, 0.28f, 0.5f));

            for (int i = 0; i < Isles.Many; i++)
            {
                var land = FarLands.Of(war.MapOf(i, g.data.map));
                var t = new GameObject("toy island " + i).transform;
                t.SetParent(transform, false);
                t.localPosition = Spots[i];
                var scaled = new GameObject("land").transform;
                scaled.SetParent(t, false);
                scaled.localScale = Vector3.one * Toy;
                FarLands.Put(scaled, "ground", land.mesh, Color.white, 0f);
                FarLands.Put(scaled, "shore", land.shore, Color.white, 0f);
                if (i == 0)
                {
                    Put(land, i, new Vector2(0.18f, -0.36f), war.chief, g.Colour, "You", -1, true);
                    Put(land, i, new Vector2(-0.42f, 0.3f), war.town.tribe.design, g.TownColour, war.town.tribe.name, Mathf.Clamp(war.town.tribe.hut, 0, 3), false);
                    continue;
                }
                var isle = war.isles[i - 1];
                Put(land, i, new Vector2(0f, -0.3f), isle.tribe.design, TribeColours.All[Mathf.Clamp(isle.colour, 0, TribeColours.All.Length - 1)], isle.tribe.name, Mathf.Clamp(isle.tribe.hut, 0, 3), false);
            }
            // (Yours, 1, 2, 3, and the weak town.)
            var weak = figures[1];
            figures.RemoveAt(1);
            figures.Add(weak);
            Island.Use(war.MapOf(war.at, g.data.map));

            for (int i = 1; i < Isles.Many; i++)
            {
                boats.Add(Boat("old boat", 0.2f, false));
                news.Add(Boat("news boat", 0.2f, true));
                Way(i, out var a, out var b);
                int n = Mathf.RoundToInt((b - a).magnitude / 0.85f);
                for (int k = 1; k < n; k++)
                {
                    var d = new GameObject("dot").transform;
                    d.SetParent(transform, false);
                    Village.Piece(d, "story dot", MeshKit.Cached("story dot", m => MeshKit.Sphere(m, MeshKit.TRS(Vector3.up * 0.03f, Vector3.zero, new Vector3(0.13f, 0.05f, 0.13f)), 10, 6)), CellAssets.part, new Color(1f, 0.97f, 0.86f));
                    d.localPosition = OnWay(i, k / (float)n);
                    d.localScale = Vector3.zero;
                    dots.Add((d, i, k / (float)n));
                }
            }
            MakeScreen();
            Pose();
        }

        /// One of them, with its hut, on a level place.
        void Put(FarLands.Land land, int isle, Vector2 around, CreatureDesign design, Color colour, string name, int hut, bool mine)
        {
            Vector3 Level(Vector2 near, float more)
            {
                var best = near * 225f;
                float least = float.MaxValue;
                for (int x = -4; x <= 4; x++)
                    for (int z = -4; z <= 4; z++)
                    {
                        var p = near * 225f + new Vector2(x, z) * 9f;
                        float h = land.At(p.x, p.y), bad = (Mathf.Abs(x) + Mathf.Abs(z)) * 0.35f + Mathf.Max(0f, 1.5f - h) * 9f + h * 0.12f;
                        foreach (var o in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down }) bad += Mathf.Abs(land.At(p.x + o.x * more, p.y + o.y * more) - h);
                        if (bad < least) (least, best) = (bad, p);
                    }
                return Spots[isle] + new Vector3(best.x, land.At(best.x, best.y), best.y) * Toy;
            }
            var at = Level(around, 22f);
            var home = new GameObject("toy hut").transform;
            home.SetParent(transform, false);
            home.localPosition = Level(around + new Vector2(isle == 0 && !mine ? -0.26f : 0.34f, 0.12f), 28f) + Vector3.down * 0.04f;
            home.localRotation = Quaternion.LookRotation(Vector3.back + Vector3.left * 0.5f);
            if (mine) StrangerHuts.HomeHut(home, colour); else StrangerHuts.Hut(hut, home, colour);
            home.localScale = Vector3.one * 0.3f;

            var f = new Figure { at = at, yaw = 180f, name = name, root = new GameObject("figure " + name).transform };
            f.root.SetParent(transform, false);
            f.body = f.root.gameObject.AddComponent<CreatureBody>();
            f.body.Build(design);
            if (mine) { Headdress.Put(f.body, colour, TribeDress.Home); TribeDress.Put(f.body, TribeDress.Home, colour); }
            f.root.localScale = Vector3.one * Mathf.Min(2.3f / Mathf.Max(0.2f, f.body.Height), 2.8f / Mathf.Max(0.2f, f.body.Length));
            f.tall = f.body.Height * f.root.localScale.x + (mine ? 0.75f : 0.35f);
            if (mine || isle > 0 && Loves(isle))
            {
                f.gun = new GameObject("toy gun").AddComponent<GunBody>();
                f.gun.transform.SetParent(transform, false);
                f.gun.Build(mine ? game.data.war.Gun : GunDesign.Ready(isle == 2 ? GunType.Shotgun : GunType.Sniper, colour));
            }
            figures.Add(f);
        }

        Transform Boat(string name, float scale, bool board)
        {
            var t = StrangerHuts.Raft(transform, game.Colour);
            t.name = name;
            t.localScale = Vector3.one * scale;
            if (!board) return t;
            // A big board with your gun on it, held up over the sail.
            var b = new GameObject("board").transform;
            b.SetParent(transform, false);
            Camps.Part(b, "story boards", new Color(0.55f, 0.37f, 0.26f), m =>
            {
                foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(m, new Vector3(s * 0.62f, -1.35f, 0.08f), new Vector3(s * 0.62f, 0.62f, 0.08f), 0.055f, 0.05f);
                foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(m, new Vector3(-1.12f, s * 0.54f, 0f), new Vector3(1.12f, s * 0.54f, 0f), 0.06f, 0.06f);
                foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(m, new Vector3(s * 1.05f, -0.62f, 0f), new Vector3(s * 1.05f, 0.62f, 0f), 0.06f, 0.06f);
            });
            Camps.Part(b, "story cloth", new Color(0.98f, 0.92f, 0.78f), m => StrangerHuts.Sheet(m, 6, 4, (u, v) => new Vector3((u - 0.5f) * 2.1f, (0.5f - v) * 1.08f, 0.03f * Mathf.Sin(u * 9f))));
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
            float big = Mathf.Min(1.8f / Mathf.Max(0.1f, box.size.z), 0.86f / Mathf.Max(0.1f, box.size.y));
            var turn = Quaternion.Euler(0f, 90f, 0f);
            gun.transform.localRotation = turn;
            gun.transform.localScale = new Vector3(big * 0.35f, big, big);
            gun.transform.localPosition = new Vector3(0f, 0f, -0.1f) - turn * Vector3.Scale(box.center, gun.transform.localScale);
            boards.Add(b);
            return t;
        }

        void MakeScreen()
        {
            var host = new GameObject("Story screen");
            host.transform.SetParent(transform, false);
            canvas = UiKit.MakeCanvas(host, 30);
            panel = UiKit.Box(canvas.transform, "Words", new Color(0.1f, 0.05f, 0.08f, 0.62f), UiKit.Round);
            panel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-430f, 44f), new Vector2(430f, 136f));
            panel.raycastTarget = false;
            words = UiKit.Label(panel.transform, "", 25, UiKit.Ink, TextAnchor.MiddleCenter);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.raycastTarget = false;
            words.rectTransform.Fill(14f);
            fade = UiKit.Box(canvas.transform, "Fade", Color.black, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            skip = new HoldToSkip(canvas.transform);
            skip.Reset();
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

        public string Saying
        {
            get
            {
                string N(int i) => figures[i].name;
                return clock < Years ? "Long ago, your people sailed out to other islands."
                    : clock < News ? "Years went by. They lost sight of each other, and each became a tribe of its own."
                    : clock < Cheer ? "Now you send everyone a picture of your gun."
                    : clock < Shake ? $"The {N(2)} and the {N(3)} love it! They make guns too."
                    : clock < End ? $"The {N(1)} and the {N(4)} hate violence. They want nothing to do with it."
                    : "And that is how the war began.";
            }
        }

        public void Step(float dt) => Step(dt, HoldToSkip.Holding);

        public void Step(float dt, bool holding)
        {
            if (done) return;
            clock += dt;
            if (skip.Step(dt, holding) || clock >= Over) { Finish(); return; }
            foreach (var f in figures) f.body.Tick(dt, 0f);
            Pose();
            if (clock > Cheer + 0.5f && clock < Shake + 1f && Mathf.Repeat(clock, 0.55f) < dt)
                foreach (int i in new[] { 2, 3 })
                {
                    var puffs = game.look.puffs;
                    var from = transform.TransformPoint(figures[i].at + Vector3.up * 3.2f);
                    for (int k = 0; k < 12; k++) puffs.Add(from, new Vector3(puffs.R(-1f, 1f), puffs.R(0.3f, 1.6f), puffs.R(-1f, 1f)) * 1.7f, puffs.R(0.7f, 1.2f), 0.07f, 0.04f, TribeColours.All[(k + i) % TribeColours.All.Length], 3f, 1f);
                }
        }

        public void Finish()
        {
            if (done) return;
            done = true;
            canvas.enabled = false;
            gameObject.SetActive(false);
            CellAssets.Kill(gameObject);
            after?.Invoke();
        }

        void Pose()
        {
            float t = clock;
            // The days go by: three of them while they lose each other.
            var day = game.day;
            day.time = Mathf.Repeat(WarStageGame.Morning + 3f * Smooth(Part(t, Years, News)), 1f);
            day.Apply();
            float bob(float a) => 0.05f + 0.035f * Mathf.Sin(t * 2.1f + a);

            for (int i = 0; i < boats.Count; i++)
            {
                Sail(boats[i], i + 1, Smooth(Part(t, 0.9f + i * 0.5f, 7.6f + i * 0.5f)), false, bob(i));
                // Long since fallen to pieces.
                boats[i].localScale = Vector3.one * (0.2f * (1f - Smooth(Part(t, Years + 3f, Years + 5f))));
                boats[i].gameObject.SetActive(t < Years + 5f);
                // The news: two come and stay, the third is sent back.
                bool on = t > News;
                float there = Smooth(Part(t, News + 0.4f + i * 0.25f, Cheer - 0.3f + i * 0.25f)), back = Loves(i + 1) ? 0f : Smooth(Part(t, Shake + 1.4f, End + 1.5f)) * 0.8f;
                news[i].gameObject.SetActive(on);
                boards[i].gameObject.SetActive(on);
                if (!on) continue;
                Sail(news[i], i + 1, there - back, back > 0f, bob(i + 4f));
                boards[i].localPosition = news[i].localPosition + new Vector3(0f, 1.95f, 0f);
                boards[i].localRotation = Quaternion.Euler(18f, 0f, 2.5f * Mathf.Sin(t * 1.7f + i));
                boards[i].localScale = Vector3.one * (0.95f * Smooth(Part(t, News, News + 0.8f)));
            }
            foreach (var (dot, isle, k) in dots)
            {
                float on = Part(Smooth(Part(t, 0.9f + (isle - 1) * 0.5f, 7.6f + (isle - 1) * 0.5f)), k, k + 0.03f);
                // (The line breaks up, here and there first.)
                float gone = Years + 1f + 4.5f * Mathf.Repeat(k * 37.7f + isle * 0.31f, 1f);
                dot.localScale = Vector3.one * (on * (1f - Smooth(Part(t, gone, gone + 0.6f))));
            }
            for (int i = 0; i < figures.Count; i++)
            {
                var f = figures[i];
                f.hop = f.turn = 0f;
                bool loves = i is 2 or 3, hates = i is 1 or 4;
                if (loves && t > Cheer - 0.2f) f.hop = Mathf.Abs(Mathf.Sin((t + i * 0.23f) * 5.2f)) * 0.6f;
                if (i == 0 && t > News && t < Cheer) f.hop = Mathf.Abs(Mathf.Sin(t * 4f)) * 0.22f;
                if (hates && t > Shake) f.turn = Mathf.Sin((t - Shake) * 6.5f) * 34f * Mathf.Clamp01((End + 0.8f - t) / 0.8f);
                f.root.localPosition = f.at + Vector3.up * f.hop;
                f.root.localRotation = Quaternion.Euler(0f, f.yaw + (i == 4 ? -24f : i == 1 ? -12f : 14f) + f.turn, 0f);
                f.body.Animate(0f);
                if (f.gun == null) continue;
                float held = i == 0 ? Smooth(Part(t, News - 0.6f, News + 0.1f)) : Smooth(Part(t, Cheer + 0.2f, Cheer + 0.8f));
                f.gun.gameObject.SetActive(held > 0f);
                var g = f.gun.transform;
                g.localPosition = f.at + Vector3.up * (f.tall + f.hop * 1.2f);
                g.localRotation = Quaternion.Euler(-12f + 8f * Mathf.Sin(t * 5f + i), 100f, 0f);
                g.localScale = Vector3.one * (3f * held);
            }

            // ---------- The view ----------
            (float at, Vector3 from, Vector3 to)[] views =
            {
                (0f, new Vector3(3.5f, 3.6f, -12.5f), new Vector3(0f, 1f, 0f)),
                (1.6f, new Vector3(3f, 4.2f, -13.5f), new Vector3(0f, 1f, 0.5f)),
                (7.5f, new Vector3(1.5f, 21f, -21f), new Vector3(1.5f, 0f, 8.5f)),
                (13.6f, new Vector3(1.5f, 23f, -22f), new Vector3(1.5f, 0f, 8.5f)),
                (15.6f, new Vector3(3.6f, 6.4f, -13f), new Vector3(1f, 1.2f, 2f)),
                (19.4f, new Vector3(9f, 11f, -6f), new Vector3(11f, 1f, 15f)),
                (21f, new Vector3(13.5f, 12f, -7.5f), new Vector3(13f, 0.5f, 14f)),
                (25f, new Vector3(13.8f, 11.2f, -6.5f), new Vector3(13f, 0.6f, 14f)),
                (27f, new Vector3(-8f, 9.5f, -11.5f), new Vector3(-8.5f, 0.4f, 7f)),
                (30.4f, new Vector3(-8.2f, 8.9f, -10.6f), new Vector3(-8.5f, 0.4f, 7f)),
                (33.5f, new Vector3(1.5f, 25f, -24f), new Vector3(1.5f, 0f, 8.5f)),
                (99f, new Vector3(1.5f, 27f, -26f), new Vector3(1.5f, 0f, 8.5f)),
            };
            int v = 0;
            while (v < views.Length - 2 && t >= views[v + 1].at) v++;
            float s = Smooth(Part(t, views[v].at, views[v + 1].at));
            Vector3 eye = transform.TransformPoint(Vector3.Lerp(views[v].from, views[v + 1].from, s)), see = transform.TransformPoint(Vector3.Lerp(views[v].to, views[v + 1].to, s));
            game.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(see - eye));
            game.cam.fieldOfView = 46f;

            // Each line fades in and out.
            float part = new[] { 0f, Years, News, Cheer, Shake, End, Over }.Last(a => a <= t), next = new[] { Years, News, Cheer, Shake, End, Over, 999f }.First(a => a > t);
            float shows = Mathf.Min(Part(t, part + 0.15f, part + 0.75f), 1f - Part(t, next - 0.45f, next - 0.05f));
            words.text = Saying;
            words.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, shows);
            panel.color = new Color(0.1f, 0.05f, 0.08f, 0.62f * shows);
            fade.color = new Color(0f, 0f, 0f, Mathf.Max(1f - Part(t, 0f, 0.9f), Part(t, Over - 1f, Over - 0.1f)));
        }

        void Sail(Transform boat, int isle, float k, bool home, float high)
        {
            var at = OnWay(isle, k);
            var way = OnWay(isle, Mathf.Min(1f, k + 0.02f)) - OnWay(isle, Mathf.Max(0f, k - 0.02f));
            boat.localPosition = at + Vector3.up * high;
            boat.localRotation = Quaternion.LookRotation(home ? -way : way) * Quaternion.Euler(2f * Mathf.Sin(clock * 1.9f + isle), 0f, 4f * Mathf.Sin(clock * 1.5f + isle));
        }
    }
}

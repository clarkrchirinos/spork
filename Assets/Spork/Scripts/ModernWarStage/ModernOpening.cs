using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.ModernWarStage
{
    /// How the modern war stage begins, many years after the first war. On the chief's workbench hands of four colours make a wheel,
    /// a kettle, and a little cart that drives off by itself. Outside, your village grows into a city year by year. In the evening the
    /// lookout rings the bell: far out on the sea there are twelve strange lights, each another colour. The chief looks at the little
    /// cart, at the bench, and at you. Any key held skips all of it.
    ///
    /// What grows here is your real city: afterwards its hall and its first two streets are there, whether it was skipped or not.
    public class ModernOpening : MonoBehaviour
    {
        public enum Shot { Wheel, Kettle, Cart, Years, Lights, Chief }
        public static readonly float[] Lasts = { 5.4f, 4.7f, 5.6f, 8f, 6.6f, 5f };
        public static float Whole => Lasts.Sum();
        /// The room is this high above the island; how tall and how long the chief is made for it.
        const float RoomHigh = 300f, ChiefTall = 1.35f, ChiefLong = 1.9f;
        /// When the kettle whistles, and when the little cart is let go.
        public const float Whistle = 2.3f, LetGo = 1.5f;
        const float Blink = 0.35f;
        /// In the evening: when the first light goes on, and how long until the next.
        const float FirstLight = 1.3f, EachLight = 0.27f;

        public Shot shot { get; private set; }
        public float clock { get; private set; }
        public Canvas canvas;
        public HoldToSkip skip;
        Image fade;
        Text words;
        ModernWarGame game;
        Action then;
        bool over;
        float all, wide, near, far;

        // The room.
        public PowderHut.Room room { get; private set; }
        Transform wheel, stand, kettle, lid, fire;
        Transform[] spokes;
        Vector3 spout;
        /// Four arms, each in the colours of one of the islands.
        public readonly Transform[] hands = new Transform[4];
        public readonly Color[] colours = new Color[4];
        public VehicleBody cart { get; private set; }
        CreatureBody chief;
        // Outside.
        readonly List<Streets.Street> streets = new List<Streets.Street>();
        readonly List<(Transform body, float gone, Vector3 at)> oldHuts = new List<(Transform, float, Vector3)>();
        int laid = -1;
        City City => game.city;
        // The lookout.
        CreatureBody lookout;
        Transform frame, bell;
        public readonly List<Transform> lights = new List<Transform>();
        readonly List<(float size, Color colour)> shine = new List<(float, Color)>();
        Vector3 coastAt, coastWay;
        int done;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        Puffs Puff => game.look.puffs;
        Vector3 At(Vector3 inRoom) => room.root.TransformPoint(inRoom);

        // ---------- Setting up ----------

        public void Init(ModernWarGame g, Action whenOver)
        {
            (game, then) = (g, whenOver);
            (wide, near, far) = (g.cam.fieldOfView, g.cam.nearClipPlane, g.cam.farClipPlane);
            var host = new GameObject("Opening screen");
            host.transform.SetParent(transform, false);
            canvas = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(canvas.transform, "Fade", Color.black, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            words = UiKit.Label(canvas.transform, "", 38, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            words.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-500f, 46f), new Vector2(500f, 96f));
            words.raycastTarget = false;
            words.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            skip = new HoldToSkip(canvas.transform);
            var war = game.data.war;
            colours[0] = game.Colour;
            for (int i = 1; i < 4; i++)
            {
                int c = war != null && war.isles.Count >= i ? war.isles[i - 1].colour : -1;
                colours[i] = c >= 0 && c < TribeColours.All.Length ? TribeColours.All[c] : TribeColours.All[(Array.IndexOf(TribeColours.All, game.Colour) + 2 * i + 8) % TribeColours.All.Length];
            }
            MakeRoom();
            MakeVillage();
            MakeLookout();
            Next(Shot.Wheel);
            // (What is still held from before counts only when it has been let go.)
            Step(0f, true);
        }

        void MakeRoom()
        {
            room = PowderHut.MakeRoom(transform, game.Colour);
            room.root.position = new Vector3(City.at.x, RoomHigh, City.at.z);
            foreach (var t in new[] { room.table, room.heap, room.rocks[0], room.rocks[1], room.bulb }) t.gameObject.SetActive(false);
            // (Nor the bed: the little cart lands there.)
            foreach (var n in new[] { "hides", "patches" }) if (room.root.Find(n) is Transform bed) bed.gameObject.SetActive(false);
            PowderHut.Paint(room.lamp, new Color(1.9f, 1f, 0.36f));
            OpeningProps.Bench(room.root, game.Colour);
            var on = Vector3.up * OpeningProps.BenchHigh;
            stand = OpeningProps.Stand(room.root);
            stand.localPosition = on;
            (wheel, spokes) = OpeningProps.Wheel(room.root, game.Colour);
            wheel.localPosition = on + Vector3.up * (OpeningProps.WheelBig + 0.06f);
            (kettle, lid, spout) = OpeningProps.Kettle(room.root);
            kettle.localPosition = on;
            fire = Firelight.Flames(room.root);
            fire.localPosition = on;
            var chiefly = game.data.war != null && game.data.war.version > 0 ? game.data.war.chief : game.data.creature;
            for (int i = 0; i < 4; i++)
            {
                var skin = i == 0 ? chiefly.bodyColor : Kin.Of(chiefly, Mathf.Min(i, 3), colours[i]).bodyColor;
                hands[i] = new GameObject("hand " + i).transform;
                hands[i].SetParent(room.root, false);
                Fist.Make(hands[i], skin);
                // (Long enough to reach out of the picture.)
                var arm = Fist.Arm(hands[i], skin, colours[i]).Find("skin");
                var more = Instantiate(arm.gameObject, arm.parent, false).transform;
                more.localPosition += Vector3.back * 0.62f;
                more.localScale = new Vector3(0.985f, 0.985f, 1f);
                foreach (var r in more.GetComponentsInChildren<Renderer>()) CellAssets.Tint(r, skin);
            }
            cart = new GameObject("little cart").AddComponent<VehicleBody>();
            cart.transform.SetParent(room.root, false);
            var d = new Design { name = "cart", main = game.Colour, body = 1 };
            d.Put("bigwheels"); d.Put("kettle", 0.3f);
            cart.Build(d);
            cartSize = 0.62f / Mathf.Max(1f, cart.Size.z * 2f);
            cart.transform.localScale = Vector3.one * cartSize;
            // The chief, behind the bench.
            var go = new GameObject("chief");
            go.transform.SetParent(room.root, false);
            chief = go.AddComponent<CreatureBody>();
            chief.Build(chiefly);
            Headdress.Put(chief, game.Colour, TribeDress.Home);
            TribeDress.Put(chief, TribeDress.Home, game.Colour);
            chief.groundAt = p => RoomHigh;
            go.transform.localScale = Vector3.one * Mathf.Min(ChiefTall / Mathf.Max(0.2f, chief.Height), ChiefLong / Mathf.Max(0.2f, chief.Skin.Length));
            // (Whoever is long stands further back, so that its front is at the bench.)
            go.transform.localPosition = V(0f, 0f, -OpeningProps.BenchDeep * 0.5f - 0.12f - Mathf.Max(0f, chief.HeadZ) * go.transform.localScale.x);
        }
        float cartSize;

        /// Two streets that there is room for, and a village of old huts that make way for them. (In a game that was left during the
        /// opening they may be there already.)
        void MakeVillage()
        {
            if (City.streets.all.Count > 0) streets.AddRange(City.streets.all);
            else
            {
                foreach (float turn in new[] { 205f, 145f, 225f, 165f, 125f, 245f, 185f, 265f, 105f, 285f, 45f, 315f })
                    foreach (float far_ in new[] { 32f, 26f, 21f })
                    {
                        if (streets.Count == 2) break;
                        var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                        var s = City.streets.Pull(City.streets.On(City.at + way * (Streets.Square - 1f)), City.streets.On(City.at + Quaternion.Euler(0f, turn + 9f, 0f) * Vector3.forward * far_));
                        if (s == null || s.from >= 0 || Streets.Long(s) < 9f || City.Wrong(s) != null) continue;
                        streets.Add(s);
                        City.streets.all.Add(s);
                        break;
                    }
                City.streets.all.Clear();
            }
            var home = new GameObject("old village").transform;
            home.SetParent(transform, false);
            var taken = new List<Vector3>();
            for (int i = 0; i < 90 && oldHuts.Count < 7; i++)
            {
                var p = City.streets.On(City.at + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (Streets.Square + 2.8f + i % 9 * 1.7f));
                if (game.world.Blocked(p, 2.6f) || game.world.Depth(p.x, p.z) > -0.4f || taken.Exists(q => (q - p).magnitude < 6.6f)) continue;
                if (City.buildings.Exists(b => (b.at - p).magnitude < b.Info.radius + (b.kind == CityKind.Hall ? 2.2f : 3.8f))) continue;
                taken.Add(p);
                var hut = new GameObject("hut of the village").transform;
                hut.SetParent(home, false);
                StrangerHuts.HomeHut(hut, game.Colour);
                hut.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(City.at - p, Vector3.up)));
                oldHuts.Add((hut, 0f, p));
            }
            // (Those in the way of the hall and of the streets go first.)
            float Way(Vector3 p) { float d = City.Hall != null ? (City.Hall.at - p).magnitude - 4f : 99f; foreach (var s in streets) foreach (var q in s.way) d = Mathf.Min(d, (q - p).magnitude); return d; }
            var order = oldHuts.OrderBy(h => Way(h.at)).ToList();
            oldHuts.Clear();
            for (int i = 0; i < order.Count; i++) oldHuts.Add((order[i].body, 0.55f + i * 0.72f, order[i].at));
        }

        /// Where the coast has the widest view over open water, and the twelve lights as far out as they can be seen from there.
        void MakeLookout()
        {
            var isle = game.world.Yours;
            float Open(Vector3 from, Vector3 way) { float d = 14f; while (d < 460f && game.world.Height(from.x + way.x * d, from.z + way.z * d) < -0.6f) d += 9f; return d; }
            float best = -1f;
            for (int i = 0; i < isle.coast.Length; i += 6)
            {
                var out_ = Vector3.ProjectOnPlane(isle.coast[i] - isle.at, Vector3.up).normalized;
                var p = isle.coast[i] - out_ * 5f;
                p.y = game.world.Height(p.x, p.z);
                if (p.y < 0.4f || p.y > 7f || game.world.Blocked(p, 1.6f) || game.world.Blocked(p - out_ * 5f, 1.2f)) continue;
                float sum = 0f;
                for (int k = -5; k <= 5; k++) { float o = Open(p, Quaternion.Euler(0f, k * 5f, 0f) * out_); sum += Mathf.Min(o, 330f) - (o < 90f ? 140f : 0f); }
                sum -= Mathf.Abs(game.world.Height(p.x - out_.x * 5f, p.z - out_.z * 5f) - p.y) * 60f;
                if (sum > best) (best, coastAt, coastWay) = (sum, p, out_);
            }
            if (best < 0f) { coastWay = Vector3.forward; coastAt = City.streets.On(isle.coast.OrderByDescending(p => p.z).First() - coastWay * 5f); }
            (frame, bell) = OpeningProps.Bell(transform, game.Colour);
            var side = Vector3.Cross(Vector3.up, coastWay);
            var at = coastAt + side * 2.6f;
            at.y = game.world.Height(at.x, at.z);
            // (Seen half from the side, so that one sees it swing.)
            frame.SetPositionAndRotation(at, Quaternion.LookRotation(Quaternion.Euler(0f, 38f, 0f) * coastWay));
            var go = new GameObject("lookout");
            go.transform.SetParent(transform, false);
            lookout = go.AddComponent<CreatureBody>();
            lookout.Build(game.data.creature);
            TribeDress.Put(lookout, TribeDress.Home, game.Colour);
            lookout.groundAt = p => game.world.Height(p.x, p.z);
            go.transform.localScale = Vector3.one * Mathf.Min(1f, 1.7f / Mathf.Max(0.2f, lookout.Height));
            var foot = at - side * 1.75f - coastWay * 0.5f;
            foot.y = game.world.Height(foot.x, foot.z);
            go.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(Quaternion.Euler(0f, 24f, 0f) * coastWay));

            int n = 0;
            foreach (var c in game.civs.all)
            {
                // Side by side, some nearer and some further off, but never behind an island.
                float turn = Mathf.Lerp(-34f, 7f, (n * 5 % 12 + 0.5f) / 12f) + (n % 3 - 1) * 1.1f;
                var way = Quaternion.Euler(0f, turn, 0f) * coastWay;
                float off = Mathf.Min(Open(coastAt, way) - 14f, 210f + 46f * (n * 7 % 5));
                var p = coastAt + way * Mathf.Max(30f, off);
                float size = 0.0068f * Mathf.Max(60f, off);
                var light = Glow("light of the " + c.Name, Color.Lerp(c.colour, Color.white, 0.12f) * 2.6f);
                p.y = 2.2f + size * (1.5f + n % 3 * 0.9f);
                light.position = p;
                lights.Add(light);
                shine.Add((size, c.colour));
                n++;
            }
        }

        Transform Glow(string name, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = name;
            CellAssets.Kill(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = CellAssets.glow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CellAssets.Tint(r, c);
            g.SetActive(false);
            return g.transform;
        }

        // ---------- Every moment ----------

        void Next(Shot s)
        {
            (shot, clock, done) = (s, 0f, 0);
            Puff.Clear();
            bool inside = s < Shot.Years || s == Shot.Chief;
            room.root.gameObject.SetActive(inside);
            Firelight.Dark();
            TribeStageGame.SetShadows(inside ? 40f : 180f);
            (game.cam.fieldOfView, game.cam.nearClipPlane, game.cam.farClipPlane) = inside ? (38f, 0.04f, 900f) : (44f, 0.3f, 2600f);
            foreach (var h in hands) h.gameObject.SetActive(s < Shot.Years);
            foreach (var t in new[] { wheel, stand }) t.gameObject.SetActive(s == Shot.Wheel);
            foreach (var t in new[] { kettle, fire }) t.gameObject.SetActive(s == Shot.Kettle);
            cart.gameObject.SetActive(s == Shot.Cart || s == Shot.Chief);
            chief.gameObject.SetActive(s == Shot.Chief);
            // (Nobody here knows yet that there are cities out there.)
            game.pretend.gameObject.SetActive(s != Shot.Lights);
            foreach (var t in new[] { frame, lookout.transform }) t.gameObject.SetActive(s == Shot.Lights);
            foreach (var h in oldHuts) h.body.gameObject.SetActive(s == Shot.Years && h.gone > 0f);
            if (!inside) { RenderSettings.fogStartDistance = 160f; RenderSettings.fogEndDistance = 900f; }
            words.text = s == Shot.Wheel ? "Many years later" : s == Shot.Years ? "Year after year" : "";
        }

        public void Step(float dt) => Step(dt, HoldToSkip.Holding);

        public void Step(float dt, bool held)
        {
            if (over) return;
            clock += dt;
            all += dt;
            if (skip.Step(dt, held)) { End(); return; }
            if (clock >= Lasts[(int)shot]) { if (shot == Shot.Chief) { End(); return; } Next(shot + 1); }
            switch (shot)
            {
                case Shot.Wheel: MakeWheel(dt); break;
                case Shot.Kettle: MakeKettle(dt); break;
                case Shot.Cart: MakeCart(dt); break;
                case Shot.Years: Years(dt); break;
                case Shot.Lights: Lights(dt); break;
                default: Chief(dt); break;
            }
            float t = clock, left = Lasts[(int)shot] - clock;
            // (Between the scenes on the bench it only blinks; otherwise it goes dark for a moment.)
            float first = shot == Shot.Wheel ? 1f : Blink, last = shot == Shot.Chief || shot == Shot.Cart || shot == Shot.Years || shot == Shot.Lights ? 0.6f : Blink;
            fade.color = new Color(0.02f, 0.015f, 0.02f, Mathf.Clamp01(Mathf.Max(1f - t / first, 1f - left / last)));
            words.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, Smooth(Part(t, 0.5f, 1.1f)) * (1f - Smooth(Part(t, 3f, 3.8f))));
            StepWorld(dt);
        }

        void StepWorld(float dt)
        {
            if (room.root.gameObject.activeSelf)
            {
                // The light of the lantern, and little of the sky's.
                game.day.Show(0.57f);
                RenderSettings.ambientSkyColor *= 0.55f;
                RenderSettings.ambientEquatorColor *= 0.55f;
                RenderSettings.ambientGroundColor *= 0.55f;
                room.lantern.localRotation = Quaternion.Euler(2.5f * Mathf.Sin(all * 1.3f), 0f, 2f * Mathf.Sin(all * 1.7f));
                Puff.Step(dt);
            }
            else game.StepLook(dt);
        }

        void Play(string sound, float loud = 0.5f, float pause = 0.1f) => game.sounds.War(sound, game.cam.transform.position, loud, pause);

        void Look(Vector3 from, Vector3 at) => game.cam.transform.SetPositionAndRotation(At(from), Quaternion.LookRotation(At(at) - At(from)));

        /// A hand is there, and its arm comes from this side.
        void Hand(int i, Vector3 at, Vector3 from)
        {
            hands[i].localPosition = at;
            hands[i].localRotation = Quaternion.LookRotation(-from.normalized, Vector3.up);
        }

        /// Where each arm comes from: two from the back, two from the front.
        static readonly Vector3[] Sides = { new Vector3(-0.9f, 0.42f, -0.42f), new Vector3(0.9f, 0.42f, -0.42f), new Vector3(-0.95f, 0.1f, 0.34f), new Vector3(0.95f, 0.1f, 0.34f) };
        static readonly Vector3[] Rests = { new Vector3(-0.42f, 0.36f, -0.2f), new Vector3(0.42f, 0.36f, -0.2f), new Vector3(-0.46f, 0.12f, 0.24f), new Vector3(0.46f, 0.12f, 0.24f) };
        static Vector3 On => Vector3.up * OpeningProps.BenchHigh;

        void Spark(Vector3 at, int many)
        {
            for (int k = 0; k < many; k++) Puff.Add(At(at), new Vector3(Puff.R(-1f, 1f), Puff.R(0.2f, 1.2f), Puff.R(-0.5f, 1f)) * 0.7f, Puff.R(0.2f, 0.4f), 0.012f, 0.004f, new Color(1f, 0.8f, 0.4f, 1f), 3f, 1f);
        }

        // ---------- On the bench ----------

        /// Every spoke is put in by the next hand; then one of them gives it a push.
        void MakeWheel(float dt)
        {
            float t = clock;
            const float from = 0.7f, each = 0.34f;
            var middle = wheel.localPosition;
            float push = from + each * OpeningProps.Spokes + 0.45f, since = Mathf.Max(0f, t - push);
            for (int i = 0; i < spokes.Length; i++)
            {
                float k = Part(t, from + each * i - 0.12f, from + each * i);
                bool there = k > 0f;
                if (spokes[i].gameObject.activeSelf != there) spokes[i].gameObject.SetActive(there);
                spokes[i].localScale = new Vector3(1f, Mathf.Max(0.05f, k), 1f);
                spokes[i].localPosition = spokes[i].localRotation * Vector3.up * (0.12f * (1f - k));
            }
            // (It stands still until all are in, and then runs fast.)
            float turned = since * 300f * Mathf.Exp(-since * 0.16f);
            wheel.localRotation = Quaternion.Euler(0f, 0f, turned);
            for (int h = 0; h < 4; h++)
            {
                var at = On + Rests[h] + V(0f, 0.02f * Mathf.Sin(all * 2f + h * 1.7f), 0f);
                for (int i = h; i < spokes.Length; i += 4)
                {
                    float d = t - (from + each * i);
                    float near_ = Mathf.Max(0f, 1f - Mathf.Abs(d) / (d < 0f ? 0.42f : 0.3f));
                    var rim = middle + Quaternion.Euler(0f, 0f, -i * 360f / OpeningProps.Spokes) * Vector3.up * 0.2f + V(0f, 0f, h < 2 ? -0.13f : 0.13f);
                    at = Vector3.Lerp(at, rim, Smooth(near_));
                }
                // The push.
                if (h == 3) at = Vector3.Lerp(at, middle + V(0.3f, Mathf.Lerp(-0.12f, 0.25f, Smooth(Part(t, push - 0.12f, push + 0.12f))), 0.1f), Smooth(Part(t, push - 0.45f, push - 0.15f)) * (1f - Smooth(Part(t, push + 0.1f, push + 0.5f))));
                if (since > 0.5f) at += V(0f, 0.05f * Mathf.Abs(Mathf.Sin((t + h * 0.21f) * 7f)) * Smooth(since - 0.5f), 0f);
                Hand(h, at, Sides[h]);
            }
            while (done < spokes.Length && t >= from + each * done)
            {
                Spark(middle + Quaternion.Euler(0f, 0f, -done * 360f / OpeningProps.Spokes) * Vector3.up * 0.23f + V(0f, 0f, 0.06f), 5);
                Play("Part", 0.45f);
                done++;
            }
            if (done == spokes.Length && t >= push) { done++; Play("Throw", 0.35f); }
            float near = Smooth(t / 5f);
            Look(Vector3.Lerp(V(0.34f, 1.5f, 1.72f), V(0.1f, 1.28f, 1.42f), near), middle + V(0f, -0.02f, 0f));
            Firelight.Shine(At(V(0.35f, 1.75f, 0.95f)), 6f, new Color(1f, 0.74f, 0.44f) * (2.1f + 0.08f * Mathf.Sin(all * 9f)));
        }

        /// The lid goes on, the fire is blown up, and it whistles: everybody jumps back.
        void MakeKettle(float dt)
        {
            float t = clock, loud = Smooth(Part(t, Whistle - 0.25f, Whistle + 0.15f)), shake = 0.012f * loud * Mathf.Sin(all * 61f);
            float down = Smooth(Part(t, 0.35f, 0.95f));
            kettle.localPosition = On + V(shake, 0f, 0f);
            kettle.localRotation = Quaternion.Euler(0f, 0f, 2.2f * loud * Mathf.Sin(all * 47f));
            lid.localPosition = V(0f, 0.44f + 0.32f * (1f - down) + 0.03f * loud * Mathf.Abs(Mathf.Sin(all * 33f)), 0f);
            lid.localRotation = Quaternion.Euler(9f * loud * Mathf.Sin(all * 39f), 0f, 0f);
            Firelight.Flicker(fire, all, 0.13f + 0.1f * Smooth(Part(t, 1f, 2f)));
            var handle = kettle.localPosition + V(0f, 0.545f + 0.32f * (1f - down), 0f);
            float away = Smooth(Part(t, Whistle, Whistle + 0.2f)), hop = Mathf.Abs(Mathf.Sin(Part(t, Whistle, Whistle + 0.45f) * Mathf.PI)) * 0.12f;
            for (int h = 0; h < 4; h++)
            {
                var at = On + Rests[h];
                if (h == 0) at = Vector3.Lerp(handle, at + V(0f, 0.12f, 0f), Smooth(Part(t, 1f, 1.5f)));
                // (Two put wood on the fire.)
                if (h >= 2) at = Vector3.Lerp(at, On + V(h == 2 ? -0.24f : 0.24f, 0.07f, 0.14f), Mathf.Abs(Mathf.Sin(Part(t, 0.4f + 0.5f * (h - 2), 1.6f + 0.5f * (h - 2)) * Mathf.PI)));
                if (h == 1) at = Vector3.Lerp(at, On + V(0.3f, 0.3f, -0.12f), Smooth(Part(t, 1.2f, 1.7f)) * (1f - away));
                at += Sides[h].normalized * 0.16f * away + V(0f, hop + 0.012f * Mathf.Sin(all * 2.2f + h), 0f);
                Hand(h, at, Sides[h]);
            }
            // Steam: a little, then a jet.
            var mouth = kettle.TransformPoint(spout);
            if (t > 1.2f && Puff.R(0f, 1f) < dt * Mathf.Lerp(6f, 55f, loud))
                Puff.Add(mouth, room.root.TransformDirection(V(0.75f, 1.05f, 0.05f)) * Mathf.Lerp(0.25f, 1.7f, loud) + new Vector3(Puff.R(-0.08f, 0.08f), 0f, Puff.R(-0.08f, 0.08f)), Mathf.Lerp(0.5f, 0.95f, loud), Mathf.Lerp(0.02f, 0.035f, loud), Mathf.Lerp(0.09f, 0.3f, loud), new Color(0.97f, 0.96f, 0.95f, Mathf.Lerp(0.5f, 0.85f, loud)), 0f, 0.45f);
            if (done == 0 && t > 0.95f) { done = 1; Play("Jar", 0.2f); }
            if (done == 1 && t >= Whistle - 0.2f) { done = 2; game.sounds.War("Fizz", game.cam.transform.position, 0.22f, 4f, "Kettle"); }
            float near = Smooth(t / 4.5f), wide_ = Smooth(Part(t, Whistle - 0.1f, Whistle + 0.5f));
            Look(Vector3.Lerp(V(-0.42f, 1.42f, 1.55f), V(-0.16f, 1.3f, 1.42f), near) + V(0f, 0.05f, 0.24f) * wide_ + V(shake * 0.3f, 0f, 0f), On + V(0.03f, Mathf.Lerp(0.27f, 0.36f, wide_), 0f));
            Firelight.Shine(At(On + V(0.1f, 0.55f, 0.6f)), 5f, new Color(1f, 0.66f, 0.34f) * (1.9f + 0.25f * Mathf.Sin(all * 13f) + 0.4f * loud));
        }

        /// The end of the bench, how high the mat on the floor is, how far the wheels are before and behind its middle, and how fast it falls.
        const float Edge = OpeningProps.BenchWide * 0.5f, Mat = 0.02f, Half = 0.26f, Pull = 6f;

        /// It begins to tip a little before its middle is there: its nose is heavy.
        const float Tips = Edge - 0.12f;

        /// So long after it began to tip: how far on it is, how high its lowest wheel, and how much its nose hangs down. It tips
        /// over the edge, lands on its front wheels, slaps down on the others, and rolls on a little.
        static (float x, float low, float nose) Falling(float t, float speed)
        {
            // (Its back wheels stay on the bench until they are over the edge, too.)
            float Nose(float s) => Mathf.Min(48f, Mathf.Asin(Mathf.Min(1f, Pull * 0.5f * s * s / Half)) * Mathf.Rad2Deg);
            float Low(float s) => OpeningProps.BenchHigh - Pull * 0.5f * s * s - Half * Mathf.Sin(Nose(s) * Mathf.Deg2Rad);
            float lands = 0f;
            while (Low(lands) > Mat) lands += 0.002f;
            if (t < lands) return (Tips + speed * t, Low(t), Nose(t));
            float on = t - lands, nose = on < 0.18f ? Nose(lands) * (1f - on * on / (0.18f * 0.18f)) : on < 0.42f ? 10f * Mathf.Sin((on - 0.18f) / 0.24f * Mathf.PI) : on < 0.56f ? 3f * Mathf.Sin((on - 0.42f) / 0.14f * Mathf.PI) : 0f;
            return (Tips + speed * lands + speed / 3.4f * (1f - Mathf.Exp(-3.4f * on)), Mat, nose);
        }

        /// Four hands hold it, and let go: it drives off by itself, and over the end of the bench.
        void MakeCart(float dt)
        {
            float t = clock, since = Mathf.Max(0f, t - LetGo);
            // (A little back, then faster and faster.)
            float gone = 0.34f * since * since, x = -0.5f + gone - 0.03f * Smooth(Part(t, LetGo - 0.45f, LetGo - 0.05f)) * (1f - Smooth(since * 3f));
            float off_ = LetGo + Mathf.Sqrt((Tips + 0.5f) / 0.34f), down = 0f;
            if (t < off_) Drive(x, dt, 1f);
            else
            {
                float low, nose;
                (x, low, nose) = Falling(t - off_, 0.68f * (off_ - LetGo));
                Drive(x, dt, 0f);
                // (It turns about the middle between its wheels.)
                cart.transform.localPosition = V(x, low + Half * Mathf.Sin(nose * Mathf.Deg2Rad), 0.02f);
                cart.transform.localRotation = Quaternion.Euler(nose, 90f, 0f);
                down = Mathf.Clamp01((OpeningProps.BenchHigh - low) / (OpeningProps.BenchHigh - Mat));
                if (done == 2 && low <= Mat)
                {
                    done = 3;
                    Play("Hitwood", 0.45f);
                    for (int k = 0; k < 14; k++) Puff.Add(At(V(x + Puff.R(-0.2f, 0.35f), 0.04f, Puff.R(-0.15f, 0.2f))), new Vector3(Puff.R(-0.5f, 0.7f), Puff.R(0.1f, 0.4f), Puff.R(-0.3f, 0.5f)), Puff.R(0.4f, 0.8f), 0.03f, 0.12f, new Color(0.8f, 0.68f, 0.54f, 0.5f), 0f, 0.5f);
                }
            }
            for (int h = 0; h < 4; h++)
            {
                var hold = On + V(-0.5f + (h % 2 == 0 ? -0.2f : 0.2f), h < 2 ? 0.2f : 0.13f, h < 2 ? -0.2f : 0.22f);
                float off = Smooth(Part(t, LetGo - 0.15f + 0.05f * h, LetGo + 0.35f + 0.05f * h));
                // Then they follow it, and at last they are all up in the air.
                // (The two in front keep out of the picture.)
                var after = On + Rests[h] + (h < 2 ? V(Mathf.Min(gone, 0.55f) * 0.6f - 0.25f, 0.1f, 0f) : V(h == 2 ? -0.42f : 0.5f, 0.02f, 0.12f));
                float glad = Smooth(Part(t, LetGo + 0.9f + 0.1f * h, LetGo + 1.3f + 0.1f * h));
                Hand(h, Vector3.Lerp(hold, after, off) + V(0f, glad * (0.1f + 0.07f * Mathf.Abs(Mathf.Sin(all * 8f + h))), 0f) + Sides[h].normalized * (h < 2 ? 0f : 1.3f * Smooth(Part(t, LetGo + 1.1f, LetGo + 1.9f))), Sides[h]);
            }
            Steam(dt, 1f);
            if (done == 0 && t >= LetGo - 0.1f) { done = 1; Play("Part", 0.4f); }
            if (done == 1 && t >= LetGo + 1.1f) { done = 2; Play("Cheer", 0.2f, 3f); }
            float follow = Mathf.Clamp(x + 0.12f, -0.4f, 1.75f);
            Look(V(follow * 0.55f + 0.3f, 1.2f, 1.62f), On + V(Mathf.Lerp(-0.3f, follow, Smooth(since)), 0.14f - 0.36f * down, 0f));
            Firelight.Shine(At(V(0.2f + Mathf.Max(0f, follow - 0.55f), 1.75f, 0.95f)), 6f, new Color(1f, 0.74f, 0.44f) * (2.1f + 0.08f * Mathf.Sin(all * 9f)));
        }

        float at_;
        /// The little cart is at this place on the bench, driving to the right.
        void Drive(float x, float dt, float shaking)
        {
            cart.Roll((x - at_) / cartSize);
            at_ = x;
            cart.transform.localPosition = On + V(x, 0.002f * Mathf.Abs(Mathf.Sin(all * 40f)) * shaking, 0.02f);
            cart.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            cart.Step(dt, 0f, all, shaking);
        }

        void Steam(float dt, float much)
        {
            if (cart.Chimney is Vector3 top && Puff.R(0f, 1f) < dt * 13f * much) Puff.Add(top, V(-0.06f, 0.32f, 0f), Puff.R(0.5f, 0.9f), 0.016f, 0.07f, new Color(0.95f, 0.93f, 0.91f, 0.6f), 0f, 0.35f);
        }

        // ---------- Outside ----------

        /// A year in each second: one hut after the other makes way, the hall rises, two streets grow, and in the end their lamps go on.
        void Years(float dt)
        {
            float t = clock, whole = Lasts[(int)Shot.Years];
            foreach (var (body, gone, at) in oldHuts)
            {
                float k = Part(t, gone, gone + 0.45f);
                if (k >= 1f && body.gameObject.activeSelf)
                {
                    body.gameObject.SetActive(false);
                    game.look.Land(at, 2.2f, 12f);
                }
                if (k <= 0f || k >= 1f) continue;
                body.localScale = new Vector3(1f + 0.15f * k, 1f - k * k, 1f + 0.15f * k);
                if (Puff.R(0f, 1f) < dt * 20f) game.look.Land(at + new Vector3(Puff.R(-1.5f, 1.5f), 0.3f, Puff.R(-1.5f, 1.5f)), 1f, 4f);
            }
            var hall = City.Hall;
            if (hall?.growth != null)
            {
                hall.grown = Mathf.Max(0.02f, Part(t, 1f, 5.6f)) * 0.999f;
                if (hall.growth.Show(hall.grown)) game.sounds.Part(hall.at);
            }
            // (The streets in a few pieces: each time one more is laid.)
            int step = Mathf.FloorToInt(Part(t, 1.6f, 5.4f) * 7f);
            if (step != laid) { laid = step; Pave(step / 7f); if (step > 0) game.sounds.Begin(City.at); }
            // Noon, a golden evening, and night.
            game.day.time = Mathf.Lerp(0.4f, 0.675f, Smooth(Part(t, 0.8f, whole - 1.2f)));
            game.day.Apply();
            float k_ = Smooth(t / whole);
            Outside(City.at + Vector3.up * 2.4f, Mathf.Lerp(-38f, 24f, k_), Mathf.Lerp(33f, 27f, k_), Mathf.Lerp(58f, 45f, k_));
        }

        /// So much of both streets is there.
        void Pave(float much)
        {
            var now = new List<Streets.Street>();
            foreach (var s in streets)
            {
                int n = Mathf.RoundToInt(s.way.Length * much);
                if (much >= 1f) now.Add(s);
                else if (n >= 4) now.Add(new Streets.Street { from = -1, at = s.at, way = s.way.Take(n).ToArray() });
            }
            City.Lay(now);
            game.Tell();
        }

        /// The view from outside, as the game has it.
        void Outside(Vector3 at, float yaw, float pitch, float distance)
        {
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            var p = at - turn * Vector3.forward * distance;
            p.y = Mathf.Max(p.y, game.world.Top(p.x, p.z) + 2f);
            game.cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(at - p));
            (game.view.focus, game.view.distance) = (at, distance);
        }

        /// The bell swings, and one light after the other goes on.
        void Lights(float dt)
        {
            float t = clock, whole = Lasts[(int)Shot.Lights];
            game.day.time = Mathf.Lerp(0.655f, 0.682f, t / whole);
            game.day.Apply();
            float rings = Smooth(Part(t, 0.3f, 0.7f)), swing = 24f * rings * Mathf.Sin(t * 5.6f) * Mathf.Lerp(1f, 0.35f, Part(t, 3.2f, 5.5f));
            bell.localRotation = Quaternion.Euler(swing, 0f, 0f);
            lookout.lean = new Vector3(-7f + 6f * rings * Mathf.Sin(t * 5.6f - 0.7f), 0f, 0f);
            lookout.armReach = 0.7f * rings;
            lookout.lookAt = coastAt + coastWay * 200f + Vector3.up * 6f;
            foreach (var e in lookout.eyes) e.wide = 20f * Smooth(Part(t, FirstLight, FirstLight + 0.5f));
            lookout.Tick(dt, 0f);
            lookout.Animate(all);
            for (int i = 0; i < lights.Count; i++)
            {
                float since = t - FirstLight - EachLight * i;
                bool on = since > 0f;
                if (lights[i].gameObject.activeSelf != on) lights[i].gameObject.SetActive(on);
                if (!on) continue;
                // (It pops up a little too large, settles, and flickers.)
                float big = (1f - Mathf.Exp(-since * 8f) * Mathf.Cos(since * 13f)) * (1f + 0.08f * Mathf.Sin(all * 6f + i * 2f)), size = shine[i].size;
                lights[i].localScale = Vector3.one * size * 2f * big;

                if (Puff.R(0f, 1f) < dt * 3.5f) Puff.Add(lights[i].position, Vector3.zero, 1.6f, size * 2.4f, size * 4.2f, new Color(shine[i].colour.r, shine[i].colour.g, shine[i].colour.b, 0.16f), 0f, 1f);
            }
            if (done == 0 && t >= 0.55f) { done = 1; Play("Alarm", 0.22f, 9f); }
            var side = Vector3.Cross(Vector3.up, coastWay);
            float k = Smooth(t / whole);
            var from = coastAt - coastWay * Mathf.Lerp(7.4f, 6.6f, k) - side * 0.5f;
            from.y = Mathf.Max(frame.position.y + Mathf.Lerp(1.9f, 2.1f, k), game.world.Height(from.x, from.z) + 0.9f);
            var to = from + coastWay * 60f - side * 4f + Vector3.up * Mathf.Lerp(1.5f, 0.5f, k);
            game.cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            (game.view.focus, game.view.distance) = (coastAt, 30f);
        }

        // ---------- The chief ----------

        /// It looks at the little cart that comes driving back, at the bench, and at you.
        void Chief(float dt)
        {
            float t = clock;
            float x = Mathf.Lerp(-0.85f, 0.12f, Smooth(Part(t, 0f, 1.5f)));
            if (t < dt * 1.5f) at_ = x;
            Drive(x, dt, 1f - Smooth(Part(t, 1.4f, 1.9f)));
            Steam(dt, 1f - 0.7f * Smooth(Part(t, 1.4f, 2f)));
            var eye = game.cam.transform.position;
            Vector3 toy = cart.transform.position + Vector3.up * 0.1f, bench = At(On + V(0.75f, 0f, 0.2f));
            float b = Smooth(Part(t, 1.9f, 2.2f)), you = Smooth(Part(t, 2.9f, 3.25f));
            chief.lookAt = Vector3.Lerp(Vector3.Lerp(toy, bench, b), eye, you);
            chief.nod = Mathf.Lerp(12f, -4f, you);
            chief.lean = new Vector3(0f, Mathf.Lerp(0f, 9f, b * (1f - you)), 5f * Mathf.Sin(Mathf.Clamp01(Part(t, 2.95f, 3.7f)) * Mathf.PI));
            chief.bounce = you > 0f ? Mathf.Clamp01(1f - (t - 3.2f) / 0.9f) : 0f;
            foreach (var e in chief.eyes)
            {
                e.wide = 14f * you;
                e.shut = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(t - 2.85f) / 0.1f), Mathf.Clamp01(1f - Mathf.Abs(t - 4.1f) / 0.1f));
            }
            chief.Tick(dt, 0f);
            chief.Animate(all);
            if (done == 0 && t >= 3.2f) { done = 1; Play("Idea", 0.35f, 2f); }
            float close = Smooth(Part(t, 1.4f, 4.6f));
            Look(Vector3.Lerp(V(0.55f, 1.42f, 2.35f), V(0.2f, 1.22f, 1.85f), close), Vector3.Lerp(On + V(0f, 0.22f, -0.1f), V(0f, 0.98f, -0.4f), close));
            Firelight.Shine(At(V(0.45f, 1.8f, 1.15f)), 7f, new Color(1f, 0.72f, 0.42f) * (2.2f + 0.08f * Mathf.Sin(all * 9f)));
        }

        // ---------- The end ----------

        /// Seen or skipped: the hall and both streets are there now, and everything is as it was before.
        void End()
        {
            if (over) return;
            over = true;
            if (City.Hall is City.Building hall) { hall.grown = 1f; hall.growth?.Show(1f); }
            City.Lay(streets.ToList());
            Puff.Clear();
            Firelight.Dark();
            game.pretend.gameObject.SetActive(true);
            (game.cam.fieldOfView, game.cam.nearClipPlane, game.cam.farClipPlane) = (wide, near, far);
            TribeStageGame.SetShadows(150f);
            then();
        }

        void OnDestroy() => OpeningProps.Clear(transform);
    }
}

using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// A visit to a planet, from pressing E over it until the ship is in space again: the dive through the clouds, setting down, the ramp, your
    /// creature's walk, and the way back.
    public class Visit : MonoBehaviour
    {
        public enum Part { Dive, Down, Open, Walk, Board, Close, Up, Away, Done }

        /// How long the parts take. (Diving goes on until the place stands.)
        const float DiveLeast = 1.15f, DownTakes = 1.5f, OpenTakes = 0.55f, CloseTakes = 0.5f, UpTakes = 1.35f, AwayTakes = 0.9f, From = 75f;
        /// How near the ramp one has to be to board, and with less air than this one wears a helmet.
        public const float BoardFrom = 7f, Breathes = 0.5f;
        /// How far the view opens, walking and through your creature's own eyes.
        const float Wide = 50f, WideEyes = 62f, MostPitch = 80f;

        public SpaceStageGame game;
        public PlanetPlan plan;
        public Part part;
        /// How long this part has gone on, and the whole visit.
        public float clock, whole;
        public Site site;
        public SiteSky sky;
        public LandPlayer player;
        public LandCamera cam;
        public LandLook look;
        /// All there is to do down there (null while the ship still dives).
        public Explore explore;
        public Transform helmet;
        /// Looking through your creature's own eyes (rolled the wheel all the way in).
        public bool eyes;
        public float pitch;
        /// You asked to board.
        public bool usePressed;
        /// (For the checks: the numbers at once, not on another core.)
        public static bool atOnce;

        Finish finish;
        Material cover;
        Transform coverCard, gear, ramp;
        /// The ship's lowest point under its own middle, how high the belly hangs over the ground, how long and wide the ship is.
        float low, clear, len, half;
        internal Vector3 up, shipAt;
        float rampLen, much, travel, stepped;
        bool wasInside, dustDone, walked;
        Vector3 lookFrom;
        readonly List<(Renderer r, ShadowCastingMode was)> bodies = new List<(Renderer, ShadowCastingMode)>();

        public bool Helmeted => plan.air < Breathes;
        public bool Landed => part >= Part.Open && part <= Part.Close;
        /// Near enough to go aboard.
        public bool CanBoard => part == Part.Walk && walked && (Flat(player.transform.position - site.rampFoot).magnitude < Mathf.Max(BoardFrom, site.rampFoot.z - Outside.z + 2f) || Flat(player.transform.position - site.rampTop).magnitude < 3f);
        /// How hard this planet pulls, against your own world (1).
        public static float Pull(PlanetPlan p) => p.pull < 0.5f ? Mathf.Lerp(0.26f, 1f, p.pull * 2f) : Mathf.Lerp(1f, 1.3f, p.pull * 2f - 1f);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);

        public static Visit Begin(SpaceStageGame g, PlanetPlan p)
        {
            var v = new GameObject("Visit to " + p.name).AddComponent<Visit>();
            (v.game, v.plan) = (g, p);
            v.site = Site.Begin(p.Copy(), atOnce);
            v.site.gameObject.SetActive(false);
            v.up = SiteSky.Up(p, g.flight.at);
            v.wasInside = g.view.wantInside;
            g.view.wantInside = false;
            v.Cover();
            // (It is loudest just when the ship sets down.)
            g.sounds.Once("Landing");
            return v;
        }

        /// Once, while the stage is still loading: draws a bit of all that a landing needs into a tiny picture, so that nothing has to be made
        /// ready during the first one, when the picture would stand still.
        public static void Ready(Camera c)
        {
            var root = new GameObject("getting ready").transform;
            root.SetPositionAndRotation(c.transform.position, c.transform.rotation);
            var (was, near, far) = (c.targetTexture, c.nearClipPlane, c.farClipPlane);
            var small = RenderTexture.GetTemporary(256, 144, 24);
            var kept = new List<Material>();
            var ball = MeshKit.CachedMesh("getting ready", () => { var w = new Works(); w.Ball(Vector3.zero, Vector3.one, 12, 8); return w.Build("getting ready"); });
            var look = LandLook.Make(c, null);
            look.transform.SetParent(root, true);
            var finish = Finish.On(c, Finish.Kind.Land);
            float shadows = TribeStageGame.SetShadows(130f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            c.targetTexture = small;
            (c.nearClipPlane, c.farClipPlane) = (0.12f, 2600f);
            void Show(string name, float x, System.Action<Material> set = null)
            {
                var m = new Material(Sea.Look(name)) { hideFlags = HideFlags.DontSave };
                set?.Invoke(m);
                kept.Add(m);
                var g = new GameObject(name);
                g.transform.SetParent(root, false);
                g.transform.localPosition = new Vector3(x, 0f, 9f);
                g.AddComponent<MeshFilter>().sharedMesh = ball;
                g.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
            Show("SiteGround", -4f);
            Show("SiteGround", -2f, m => m.SetFloat("_Things", 1f));
            Show("SiteWater", 0f);
            Show("SiteGlass", 2f);
            Show("SpaceGlow", 1f);
            Show("WarSparks", 1f);
            Show("Works", 4f);
            Show("SiteClouds", 0f, m => m.renderQueue = 2990);
            Show("SiteClouds", 0f, m => { m.SetFloat("_Cover", 1f); m.SetFloat("_Test", (float)CompareFunction.Always); m.renderQueue = 4500; });
            var sky = new Material(Sea.Look("SiteSky")) { hideFlags = HideFlags.DontSave };
            kept.Add(sky);
            var skyBefore = RenderSettings.skybox;
            RenderSettings.skybox = sky;
            c.clearFlags = CameraClearFlags.Skybox;
            look.puffs.Burst(root.position + root.forward * 8f, 1f, 6, 1f, 1f, 1f, Color.white);
            look.Step(0.01f, root.position, 1f);
            // (Without the haze, too, for planets without air.)
            for (int i = 0; i < 2; i++) { RenderSettings.fog = i == 0; c.Render(); }
            c.targetTexture = was;
            (c.nearClipPlane, c.farClipPlane, RenderSettings.skybox) = (near, far, skyBefore);
            TribeStageGame.SetShadows(shadows);
            RenderTexture.ReleaseTemporary(small);
            root.gameObject.SetActive(false);
            CellAssets.Kill(finish.gameObject);
            CellAssets.Kill(root.gameObject);
            foreach (var m in kept) CellAssets.Kill(m);
        }

        // ---------- The clouds ----------

        void Cover()
        {
            cover = new Material(Sea.Look("SiteClouds")) { name = "clouds going by", hideFlags = HideFlags.DontSave };
            // (Where there is no air it is the dust of the ground, blown up by the ship.)
            var pale = plan.cloud.a > 0.05f ? plan.cloud : Color.Lerp(plan.air > 0.05f ? plan.sky : plan.mid, Color.white, plan.air > 0.05f ? 0.45f : 0.1f);
            pale.a = 1f;
            cover.SetColor("_Pale", pale * 0.95f);
            cover.SetColor("_Dark", Color.Lerp(pale, plan.air > 0.05f ? plan.sky * 0.7f : plan.low, 0.6f));
            cover.SetFloat("_Cover", 1f);
            cover.SetFloat("_Test", (float)CompareFunction.Always);
            cover.renderQueue = 4500;
            coverCard = new GameObject("clouds going by").transform;
            coverCard.SetParent(transform, false);
            var m = MeshKit.CachedMesh("whole picture", () =>
            {
                var q = new Mesh { vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) }, uv = new Vector2[4], triangles = new[] { 0, 1, 2, 0, 2, 3 } };
                q.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
                return q;
            });
            coverCard.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            var r = coverCard.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = cover;
            r.shadowCastingMode = ShadowCastingMode.Off;
            // (Before the flames, too.)
            r.sortingOrder = 1000;
            ShowCover(0f, 0f, 1f);
        }

        /// How thick the clouds are (0..1); way: 1 one falls through them, -1 one rises.
        void ShowCover(float k, float dt, float way)
        {
            much = k;
            travel += dt * 2.1f;
            cover.SetFloat("_Much", k);
            cover.SetFloat("_Travel", travel);
            cover.SetVector("_Down", new Vector4(0.15f, way, 0f, 0f));
            if (coverCard.gameObject.activeSelf != k > 0.001f) coverCard.gameObject.SetActive(k > 0.001f);
        }
        public float Covered => much;

        // ---------- Down there ----------

        void Go(Part p) { (part, clock) = (p, 0f); }

        /// Space is put away, and the place on the planet takes its room.
        void Arrive()
        {
            game.Away(true);
            Set();
        }

        /// The place, the ship and your creature.
        void Set()
        {
            var c = game.cam;
            c.nearClipPlane = 0.12f;
            c.farClipPlane = 2600f;
            c.fieldOfView = Wide;
            c.clearFlags = CameraClearFlags.Skybox;
            site.gameObject.SetActive(true);
            sky = SiteSky.Make(plan, game.system.star, up, game.system.sunlight, c);
            sky.transform.SetParent(transform, false);
            finish = Finish.On(c, Finish.Kind.Land);
            finish.sky.air = sky.Haze;
            finish.sky.sunlight = sky.Sunlight;
            finish.sky.Whole();
            TribeStageGame.SetShadows(130f);
            Firelight.Dark();
            look = LandLook.Make(c, null);
            look.transform.SetParent(transform, false);
            look.ground = site.HeightAt;
            site.Tell();
            Stand();
            Creature();
            // (From the side and a little behind: the ship to the right, and whoever walks out in the middle.)
            lookFrom = new Vector3(half + 13f, 0f, -len * 0.5f - 9f);
            lookFrom.y = Mathf.Max(site.HeightAt(lookFrom.x, lookFrom.z) + 1.8f, shipAt.y + 3.6f);
            look.Step(0f, player.transform.position, 1f);
            explore.Arrive(look);
        }

        // ---------- The land changes while you are there ----------

        Site next;
        Explore nextThings;
        bool renew;
        /// How far the clouds are that hide it (0: none).
        float veil;
        /// The ground is about to be another one.
        public bool Renewing => renew || next != null || veil > 0f;
        /// The land has changed (water has come, it is green, a town stands): mist rises, and when it goes everything is as it is now.
        public void Renew()
        {
            renew = true;
            if (nextThings != null) CellAssets.Kill(nextThings.gameObject);
            if (next != null) CellAssets.Kill(next.gameObject);
            (next, nextThings) = (null, null);
        }

        void Renewal(float dt)
        {
            // (Not in the middle of a challenge, a talk, or before you are down.)
            bool may = walked && explore.dare == null && explore.faint <= 0f && !game.talk.On && !game.wake.IsOpen;
            if (renew && may) { renew = false; next = Site.Begin(plan.Copy(), atOnce); next.gameObject.SetActive(false); }
            if (next == null) { if (veil > 0f && !swapped) veil = 0f; if (veil > 0f) { veil = Mathf.Max(0f, veil - dt / 1.1f); ShowCover(Ease(veil), dt, -0.4f); } return; }
            bool ready = next.Raise(veil >= 1f ? 14f : 3f);
            if (veil < 1f)
            {
                if (!ready || !may && veil <= 0f) return;
                swapped = false;
                veil = Mathf.Min(1f, veil + dt / 0.7f);
                ShowCover(Ease(veil), dt, -0.4f);
                return;
            }
            ShowCover(1f, dt, -0.4f);
            if (!ready) return;
            if (nextThings == null) nextThings = Explore.Begin(this, next);
            if (!nextThings.Raise(14f)) return;
            // Nobody sees it: the old land goes, the new one stands there.
            var (was, turn, yaw, tilt, near, health, inEyes, gun) = (player.transform.position, player.transform.rotation, cam.yaw, cam.pitch, cam.distance, player.health, eyes, explore.arms.now);
            Eyes(false);
            var (s, x) = (next, nextThings);
            (next, nextThings) = (null, null);
            Tidy();
            (site, explore) = (s, x);
            Set();
            PutShip(0f, 0f);
            PutRamp(1f);
            player.gameObject.SetActive(true);
            player.transform.SetPositionAndRotation(Standing(was), turn);
            player.health = health;
            (cam.yaw, cam.pitch, cam.distance, cam.follow) = (yaw, tilt, near, true);
            cam.Snap();
            (aside, shoulder) = (Vector3.zero, 0f);
            Eyes(inEyes);
            explore.arms.now = gun;
            swapped = true;
        }
        bool swapped;

        /// The free spot nearest to where you stood.
        Vector3 Standing(Vector3 was)
        {
            for (int i = 0; i < 160; i++)
            {
                float r = i * 0.45f, a = i * 2.4f;
                var p = new Vector3(was.x + Mathf.Cos(a) * r, 0f, was.z + Mathf.Sin(a) * r);
                int c = Landforms.CellOf(p.x, p.z);
                if (Flat(p).magnitude > Landforms.Walk - 3f || !site.land.reached[c] || site.land.easy[c] || site.land.Depth(p.x, p.z) > 0.3f) continue;
                p.y = site.HeightAt(p.x, p.z);
                if (!site.Blocked(p + Vector3.up, 0.9f)) return p;
            }
            return Outside + Vector3.up * site.HeightAt(Outside.x, Outside.z);
        }

        /// A dry, even, free spot about so far from you, before you if that can be.
        public Vector2 FreeSpot(float far)
        {
            var you = player.transform.position;
            for (int i = 0; i < 90; i++)
            {
                float a = (cam.yaw + (i % 2 == 0 ? 1f : -1f) * i * 7f) * Mathf.Deg2Rad, r = far + i * 0.16f;
                var p = you + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                float off = Flat(p).magnitude;
                if (off < 21f || off > Landforms.Walk - 6f || site.land.Depth(p.x, p.z) > -0.3f || site.land.Normal(p.x, p.z, 1.2f).y < 0.8f) continue;
                p.y = site.land.Height(p.x, p.z);
                if (!site.Blocked(p + Vector3.up * 1.4f, 1.3f)) return new Vector2(p.x, p.z);
            }
            return new Vector2(24f, -12f);
        }

        /// The light and the air as they are now.
        public void Resky()
        {
            if (sky == null) return;
            sky.Again();
            finish.sky.air = sky.Haze;
            finish.sky.sunlight = sky.Sunlight;
            if (helmet == null || Helmeted) return;
            // Nobody needs it any more.
            bodies.RemoveAll(b => b.r == null || b.r.transform.IsChildOf(helmet));
            CellAssets.Kill(helmet.gameObject);
            helmet = null;
            look.puffs.Burst(Eye, 0.3f, 14, 1.4f, 0.9f, 0.4f, new Color(1f, 1f, 1f, 0.5f));
        }

        /// The ship on its legs, with its ramp.
        void Stand()
        {
            var ship = game.ship;
            ship.gameObject.SetActive(true);
            ship.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var room = new Bounds();
            bool any = false;
            foreach (var r in ship.GetComponentsInChildren<MeshRenderer>()) { if (!any) room = r.bounds; else room.Encapsulate(r.bounds); any = true; }
            (low, len, half) = (room.min.y, room.size.z, room.extents.x);
            float tall = Mathf.Max(1f, new[] { game.data.creature }.Select(TallOf).First());
            clear = Mathf.Clamp(tall * 1.1f + 0.7f, 2.5f, 4.2f);
            float ground = site.land.Height(0f, 0f);
            shipAt = new Vector3(0f, ground, 0f);

            var hullColour = game.space.ship.main;
            var metal = new Color(0.62f, 0.6f, 0.62f);
            gear = new GameObject("legs").transform;
            gear.SetParent(transform, false);
            float ax = Mathf.Min(half * 0.62f, len * 0.2f), az = len * 0.27f;
            var w = new Works();
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    Vector3 foot = new Vector3(ax * 1.45f * x, 0f, az * 1.12f * z), top = new Vector3(ax * 0.6f * x, clear + 1.3f, az * 0.8f * z), knee = Vector3.Lerp(foot, top, 0.45f);
                    w.Of(Craft.Kind.Iron, metal);
                    w.Rod(foot + Vector3.up * 0.15f, knee, 0.17f, 0.17f, 12);
                    w.Of(Craft.Kind.Painted, hullColour);
                    w.Rod(knee, top, 0.3f, 0.36f, 14);
                    w.Ball(knee, Vector3.one * 0.38f, 14, 9);
                    w.Of(Craft.Kind.Iron, metal * 0.7f);
                    w.Round(foot - Vector3.up * 0.25f, 20, (0f, 0.95f), (0.28f, 0.95f), (0.45f, 0.5f));
                    site.land.Add(new Landforms.Rock { at = new Vector2(foot.x, foot.z), radius = 0.8f, top = ground + 2.4f, foot = ground - 1f });
                }
            Piece("legs", gear, w);
            gear.position = shipAt;
            // The hull itself, for whoever jumps, and for the camera.
            for (int i = -2; i <= 2; i++) site.land.Add(new Landforms.Rock { at = new Vector2(0f, i * len * 0.19f), radius = Mathf.Min(half * 0.8f, len * 0.16f) * (1f - 0.1f * i * i), top = ground + clear + room.size.y * 0.8f, foot = ground + clear + 0.5f });

            // The ramp comes down behind, out of the belly.
            float slope = 0.5f, wide = Mathf.Clamp(tall * 1.1f, 2.2f, 4.2f), topZ = -len * 0.13f, topY = clear + 0.35f;
            rampLen = Mathf.Sqrt(topY * topY + topY * topY / (slope * slope));
            var foot_ = new Vector3(0f, ground, topZ - topY / slope);
            foot_.y = site.land.Height(foot_.x, foot_.z);
            (site.rampTop, site.rampFoot) = (new Vector3(0f, ground + topY, topZ), foot_);
            ramp = new GameObject("ramp").transform;
            ramp.SetParent(transform, false);
            ramp.position = site.rampTop;
            w = new Works();
            w.Of(Craft.Kind.Iron, metal);
            w.Box(new Vector3(0f, -0.2f, -rampLen * 0.5f), wide, 0.18f, rampLen);
            w.Of(Craft.Kind.Painted, hullColour);
            foreach (int x in new[] { -1, 1 }) w.Box(new Vector3(x * wide * 0.5f, -0.24f, -rampLen * 0.5f), 0.16f, 0.36f, rampLen);
            w.Of(Craft.Kind.Iron, metal * 0.75f);
            for (float d = 0.5f; d < rampLen - 0.2f; d += 0.55f) w.Box(new Vector3(0f, -0.03f, -d), wide * 0.86f, 0.05f, 0.09f);
            w.Of(Craft.Kind.Crystal, new Color(1f, 0.82f, 0.5f), true);
            foreach (int x in new[] { -1, 1 }) for (float d = 0.8f; d < rampLen; d += 1.4f) w.Ball(new Vector3(x * wide * 0.5f, 0.14f, -d), Vector3.one * 0.07f, 10, 7);
            Piece("ramp", ramp, w);
            ramp.gameObject.SetActive(false);
            PutShip(From, 0f);
        }

        static float TallOf(CreatureDesign d)
        {
            var b = new GameObject("measured").AddComponent<CreatureBody>();
            b.Build(d);
            float h = b.Height;
            CellAssets.Kill(b.gameObject);
            return h;
        }

        readonly List<Mesh> made = new List<Mesh>();
        void Piece(string name, Transform t, Works w)
        {
            var m = w.Build("visit " + name);
            made.Add(m);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
        }

        /// So high over its place, and leaning back this much.
        void PutShip(float high, float lean)
        {
            var at = shipAt + new Vector3(high * 0.12f, clear - low + high, -high * 0.55f);
            game.ship.transform.SetPositionAndRotation(at, Quaternion.Euler(-lean, 0f, lean * 0.3f));
            gear.SetPositionAndRotation(shipAt + new Vector3(high * 0.12f, high, -high * 0.55f), Quaternion.identity);
        }

        /// The ramp: 0 shut, 1 down.
        void PutRamp(float k)
        {
            ramp.gameObject.SetActive(k > 0.02f);
            var way = Quaternion.LookRotation(site.rampTop - site.rampFoot);
            ramp.rotation = Quaternion.Slerp(Quaternion.Euler(8f, 0f, 0f), way, k);
            site.rampWide = k > 0.95f ? Mathf.Clamp(ramp.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, 1f, 6f) : 0f;
        }

        void Creature()
        {
            var go = new GameObject("You");
            go.transform.SetParent(transform, false);
            var body = go.AddComponent<CreatureBody>();
            cam = game.cam.gameObject.AddComponent<LandCamera>();
            cam.ground = site;
            player = go.AddComponent<LandPlayer>();
            // (This stage reads the keys itself.)
            player.scripted = true;
            player.body = body;
            player.cam = cam;
            player.ground = site;
            player.pull = Pull(plan);
            player.Apply(game.data.creature);
            // (No leg reaches down a cliff.)
            body.groundAt = p => Mathf.Clamp(site.HeightAt(p.x, p.z), go.transform.position.y - 0.6f, go.transform.position.y + 0.6f);
            go.transform.SetPositionAndRotation(site.rampTop, Quaternion.Euler(0f, 180f, 0f));
            cam.Init(game.cam, go.transform, null);
            cam.follow = false;
            if (Helmeted) helmet = Helmet.Put(body, game.space.ship.main);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) bodies.Add((r, r.shadowCastingMode));
            go.SetActive(false);
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            whole += dt;
            switch (part)
            {
                case Part.Dive: Dive(dt); break;
                case Part.Down:
                {
                    float k = Mathf.Clamp01(clock / DownTakes);
                    // (Fast first, then softly.)
                    float high = From * (1f - k) * (1f - k) * (1f - k * 0.25f);
                    PutShip(high, 9f * Mathf.Sin(k * Mathf.PI));
                    ShowCover(1f - Ease(clock / 0.75f), dt, 1f);
                    Blow(high, dt);
                    Watch(dt);
                    if (k < 1f) break;
                    if (!dustDone) { dustDone = true; look.puffs.Burst(shipAt, len * 0.32f, 34, 7f, 1.5f, 1.7f, Dust(shipAt, 0.5f)); cam.Shake(0.4f); }
                    Go(Part.Open);
                    break;
                }
                case Part.Open:
                    PutShip(0f, 0f);
                    PutRamp(Ease(clock / OpenTakes));
                    Watch(dt);
                    if (clock < OpenTakes) break;
                    PutRamp(1f);
                    player.gameObject.SetActive(true);
                    player.transform.position = site.rampTop + Vector3.forward * -0.05f;
                    cam.yaw = Quaternion.LookRotation(Flat(LookTo - lookFrom)).eulerAngles.y;
                    cam.pitch = 14f;
                    Go(Part.Walk);
                    game.hud.Landed(this);
                    if (game.hull < 1f) game.hud.events.Add("While you are here your ship gets mended.", 7f);
                    (game.shield, game.hull) = (1f, 1f);
                    break;
                case Part.Walk:
                    if (veil >= 1f) LetGo();
                    Walk(dt);
                    if (part == Part.Walk) Renewal(dt); else if (veil > 0f && next == null) { veil = 0f; ShowCover(0f, 0f, 1f); }
                    break;
                case Part.Board: Board(dt); break;
                case Part.Close:
                    PutRamp(1f - Ease(clock / CloseTakes));
                    if (clock >= CloseTakes) { Go(Part.Up); look.puffs.Burst(shipAt, len * 0.3f, 30, 8f, 1.4f, 1.6f, Dust(shipAt, 0.5f)); }
                    break;
                case Part.Up:
                {
                    float k = Mathf.Clamp01(clock / UpTakes), high = From * 1.5f * k * k * (0.35f + 0.65f * k);
                    PutShip(high, 12f * k);
                    ShowCover(Ease((k - 0.45f) / 0.5f), dt, -1f);
                    Blow(high, dt);
                    // (The view looks after it.)
                    var to = game.ship.transform.position - game.cam.transform.position;
                    game.cam.transform.rotation = Quaternion.Slerp(game.cam.transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-4f * dt));
                    if (k < 1f) break;
                    Leave();
                    Go(Part.Away);
                    break;
                }
                case Part.Away:
                    ShowCover(1f - Ease(clock / AwayTakes), dt, -1f);
                    game.StepLook(dt);
                    if (clock >= AwayTakes) Go(Part.Done);
                    return;
            }
            if (look == null || part == Part.Away || part == Part.Done) return;
            explore.Step(dt);
            game.ship.Burn(part == Part.Down ? 0.9f : part == Part.Up ? 1f : 0f, whole, dt, game.cam, 1f);
            look.Step(dt, eyes || part == Part.Walk ? player.transform.position : game.cam.transform.position, 1f);
            sky.Step();
        }

        void Dive(float dt)
        {
            var f = game.flight;
            var away = (f.at - plan.at).normalized;
            float k = Ease(clock / DiveLeast), over = (f.at - plan.at).magnitude - plan.radius;
            // Its nose goes down, and it falls toward the ground, slower and slower for as long as it takes.
            var ahead = Vector3.ProjectOnPlane(f.Forward, away);
            if (ahead.sqrMagnitude < 0.01f) ahead = Vector3.ProjectOnPlane(f.Up, away);
            f.turn = Quaternion.Slerp(f.turn, Quaternion.LookRotation((ahead.normalized - away * 1.1f).normalized, away), 1f - Mathf.Exp(-3.5f * dt));
            f.bank = Mathf.Lerp(f.bank, 0f, 1f - Mathf.Exp(-4f * dt));
            f.at += (f.Forward * 0.5f - away) * Mathf.Min(Mathf.Max(0f, over - 34f) * 1.5f, 420f) * k * dt;
            f.speed = 300f;
            f.boosting = Mathf.Lerp(f.boosting, 0.35f, 1f - Mathf.Exp(-3f * dt));
            ShowCover(Ease((clock - 0.3f) / 0.75f), dt, 1f);
            game.StepLook(dt);
            // (While nothing else is to be seen there is time for it.)
            bool ready = site.Raise(clock > 1f ? 14f : 3f);
            if (ready && explore == null) explore = Explore.Begin(this, site);
            ready = ready && explore.Raise(atOnce || clock < 1f ? 6f : 14f);
            if (clock < DiveLeast || !ready) return;
            Arrive();
            Go(Part.Down);
        }

        Vector3 LookTo => shipAt + new Vector3(0f, clear + 0.6f, -len * 0.3f);
        /// Where it stops after walking out: free of the ship.
        Vector3 Outside => new Vector3(0f, 0f, Mathf.Min(site.rampFoot.z - 1.6f, -len * 0.5f - 2.5f));

        /// The view from beside the ship, while it comes down and opens.
        void Watch(float dt)
        {
            var c = game.cam.transform;
            float high = Mathf.Max(0f, game.ship.transform.position.y - shipAt.y - clear);
            var to = Vector3.Lerp(LookTo, game.ship.transform.position, Mathf.Clamp01(high / 26f) * 0.55f);
            var at = lookFrom + new Vector3(high * 0.1f, high * 0.16f, -high * 0.1f);
            c.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
        }

        Color Dust(Vector3 at, float thick)
        {
            var c = site.land.Ground(at.x, at.z, out _);
            c = Color.Lerp(c, new Color(0.95f, 0.92f, 0.9f), 0.3f);
            c.a = thick;
            return c;
        }

        /// The engines blow up dust under the ship.
        void Blow(float high, float dt)
        {
            if (high > 22f || (stepped -= dt) > 0f) return;
            stepped = 0.05f;
            for (int i = 0; i < 2; i++)
            {
                float a = look.puffs.R(0f, 6.283f), r = len * look.puffs.R(0.1f, 0.3f);
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var p = shipAt + o * r;
                look.puffs.Add(p + Vector3.up * 0.4f, o * look.puffs.R(6f, 12f) + Vector3.up * 0.8f, 1.3f, 0.8f, 3.2f, Dust(p, 0.34f * (1f - high / 22f)));
            }
        }

        // ---------- On foot ----------

        public void LetGo()
        {
            if (player == null) return;
            player.move = Vector2.zero;
            player.jumpHeld = player.sprintHeld = player.jumpPressed = usePressed = false;
            if (explore != null && explore.arms != null) explore.arms.held = explore.arms.pressed = false;
        }

        public void ReadInput()
        {
            if (part != Part.Walk) return;
            if (explore.Watching) { LetGo(); return; }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            player.move = Vector2.zero;
            player.jumpHeld = player.sprintHeld = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) player.move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) player.move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) player.move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) player.move.x -= 1f;
                player.jumpHeld = kb.spaceKey.isPressed;
                player.jumpPressed |= kb.spaceKey.wasPressedThisFrame;
                player.sprintHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                usePressed |= kb.eKey.wasPressedThisFrame;
                explore.scanPressed |= kb.fKey.wasPressedThisFrame;
                var digits = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key };
                for (int i = 0; i < digits.Length; i++) if (digits[i].wasPressedThisFrame && explore.CanAct) explore.arms.Take((Weapon)i);
            }
            explore.arms.held = false;
            if (mouse == null || Cursor.lockState != CursorLockMode.Locked) return;
            explore.arms.held = mouse.leftButton.isPressed;
            explore.arms.pressed |= mouse.leftButton.wasPressedThisFrame;
            Turn(mouse.delta.ReadValue());
            Zoom(mouse.scroll.ReadValue().y);
        }

        public void Turn(Vector2 by)
        {
            if (!eyes) { cam.Turn(by); return; }
            cam.yaw += by.x * LandCamera.MouseTurn;
            pitch = Mathf.Clamp(pitch - by.y * LandCamera.MouseTurn, -MostPitch, MostPitch);
        }

        /// The wheel: nearer and nearer, and all the way in you look through your creature's own eyes.
        public void Zoom(float scroll)
        {
            if (Mathf.Abs(scroll) < 0.01f) return;
            if (eyes) { if (scroll < 0f) Eyes(false); return; }
            if (scroll > 0f && cam.distance <= LandCamera.MinDistance * 1.001f) { Eyes(true); return; }
            cam.Zoom(scroll);
        }

        public void Eyes(bool on)
        {
            if (eyes == on) return;
            eyes = on;
            cam.follow = !on;
            if (on) pitch = Mathf.Clamp(cam.pitch * 0.5f, -20f, 20f);
            else { cam.pitch = Mathf.Clamp(pitch, LandCamera.MinPitch, 40f); cam.Snap(); }
            // (Its own body isn't in the way, but its shadow is there.)
            foreach (var (r, was) in bodies)
            {
                if (r == null) continue;
                if (was == ShadowCastingMode.Off) r.enabled = !on; else r.shadowCastingMode = on ? ShadowCastingMode.ShadowsOnly : was;
            }
        }
        public Vector3 Eye => player.transform.position + Vector3.up * Mathf.Clamp(player.body.Height * 0.85f, 1.15f, 2.4f);

        void Walk(float dt)
        {
            if (explore.Watching) LetGo();
            if (!walked)
            {
                // Down the ramp by itself; any key takes over.
                bool asked = player.move != Vector2.zero && clock > 0.4f || player.jumpPressed;
                if (!asked) { player.walkTo = Outside; player.jumpPressed = false; }
                if (asked || player.transform.position.z < Outside.z + 0.8f || clock > 3.5f) { walked = true; player.walkTo = null; cam.follow = true; }
            }
            var was = player.transform.position;
            if (explore.faint > 0f) LetGo();
            player.Step(dt);
            // (With a weapon in hand the view goes over its shoulder, so that one sees where it points.)
            game.cam.transform.position -= aside;
            aside = Vector3.zero;
            shoulder = Mathf.MoveTowards(shoulder, walked && !eyes && explore.arms.drawn ? 1f : 0f, dt * 3.5f);
            if (!walked)
            {
                // The view comes nearer to it meanwhile.
                float k = 1f - Mathf.Exp(-1.6f * dt);
                var c = game.cam.transform;
                c.position = Vector3.Lerp(c.position, cam.Wanted(), k);
                c.rotation = Quaternion.Slerp(c.rotation, Quaternion.LookRotation(cam.Focus - c.position), 1f - Mathf.Exp(-3f * dt));
            }
            else if (eyes)
            {
                var c = game.cam.transform;
                c.SetPositionAndRotation(Eye, Quaternion.Euler(pitch, cam.yaw, 0f));
                game.cam.fieldOfView = Mathf.Lerp(game.cam.fieldOfView, WideEyes, 1f - Mathf.Exp(-8f * dt));
            }
            else
            {
                if (game.cam.fieldOfView > Wide + LandCamera.RushWidth + LandCamera.GiantWidth * cam.wide + 1f) game.cam.fieldOfView = Wide;
                cam.rush = player.Sprinting ? 1f : 0f;
                cam.Step(dt);
                var c = game.cam.transform;
                float over = Mathf.Min(cam.creatureSize * 0.55f + 0.25f, (c.position - cam.Focus).magnitude * 0.3f) * Ease(shoulder);
                var to = c.right * over + Vector3.up * over * 0.45f;
                for (int i = 0; i < 4 && to != Vector3.zero && site.Blocked(c.position + to, 0.3f); i++) to = i == 3 ? Vector3.zero : to * 0.6f;
                aside = to;
                c.position += aside;
            }
            Feet(was);
            if (player.landed > 0f)
            {
                if (!eyes) cam.Dip(player.landed);
                if (player.landed > 3f && Dry) look.puffs.Burst(player.transform.position, player.Radius * 0.5f, 9, 1.6f, 0.8f, 0.4f, Dust(player.transform.position, 0.45f));
                player.landed = 0f;
            }
            look.Tread(player.transform.position, player.Radius);
            look.Keep(shipAt, 3f);
            if (site.AtTheEdge && player.velocity.sqrMagnitude > 0.5f) game.hud.TooFar();
            if (usePressed && Someone is Village.Local l)
            {
                usePressed = false;
                LetGo();
                if (explore.town.Yours) { game.harbor.Open(); return; }
                Eyes(false);
                explore.town.with = l;
                game.talk.Open(explore.town.who, true);
                return;
            }
            if (usePressed && CanBoard && explore.faint <= 0f && veil <= 0f) { Eyes(false); player.walkTo = null; Go(Part.Board); }
            usePressed = false;
        }

        /// Whoever stands before you and would talk (null: nobody).
        public Village.Local Someone => part == Part.Walk && walked && explore.town != null && explore.faint <= 0f && !game.talk.On ? explore.town.Near(player.transform.position) : null;

        Vector3 aside;
        float shoulder;
        bool Dry => site.land.Depth(player.transform.position.x, player.transform.position.z) < 0f;
        float walkedFar;
        /// Every few steps a little dust, or spray in shallow water.
        void Feet(Vector3 was)
        {
            var p = player.transform.position;
            if (!player.grounded) return;
            walkedFar += Flat(p - was).magnitude;
            if (walkedFar < (player.Sprinting ? 0.8f : 1.5f)) return;
            walkedFar = 0f;
            bool dry = Dry;
            var c = dry ? Dust(p, player.Sprinting ? 0.42f : 0.2f) : new Color(0.92f, 0.98f, 1f, 0.6f);
            // (With less pull it hangs longer.)
            for (int i = 0; i < (player.Sprinting || !dry ? 3 : 1); i++) look.puffs.Add(p + new Vector3(look.puffs.R(-0.2f, 0.2f), 0.1f, look.puffs.R(-0.2f, 0.2f)), new Vector3(look.puffs.R(-0.5f, 0.5f), look.puffs.R(0.4f, 1f), look.puffs.R(-0.5f, 0.5f)), 0.9f / Mathf.Sqrt(player.pull), 0.16f, 0.55f, c, dry ? 0.5f : 5f * player.pull);
        }

        void Board(float dt)
        {
            LetGo();
            // To the foot of the ramp, then up.
            var p = player.transform.position;
            bool onIt = Mathf.Abs(p.x) < site.rampWide * 0.4f && p.z > site.rampFoot.z - 0.8f;
            player.walkTo = onIt ? site.rampTop + Vector3.forward * 0.6f : site.rampFoot + Vector3.back * 0.5f;
            if (!onIt && Flat(p - player.walkTo.Value).magnitude < LandPlayer.ArriveGap + 0.1f) player.walkTo = site.rampTop + Vector3.forward * 0.6f;
            player.Step(dt);
            var c = game.cam.transform;
            float k = 1f - Mathf.Exp(-2.2f * dt);
            c.position = Vector3.Lerp(c.position, lookFrom, k);
            c.rotation = Quaternion.Slerp(c.rotation, Quaternion.LookRotation(Vector3.Lerp(cam.Focus, LookTo, 0.4f) - c.position), k * 1.4f);
            // (Whatever stands in its way: after a moment it is aboard.)
            if (p.z < site.rampTop.z - 1.1f && clock < 3f) return;
            player.gameObject.SetActive(false);
            Go(Part.Close);
        }

        // ---------- Back to space ----------

        void Leave()
        {
            Tidy();
            game.Away(false);
            game.Lift(plan, up);
            game.view.wantInside = wasInside;
            game.view.Snap();
            game.StepLook(0f);
        }

        /// Puts away all that belongs to the ground.
        void Tidy()
        {
            if (nextThings != null) CellAssets.Kill(nextThings.gameObject);
            if (next != null) CellAssets.Kill(next.gameObject);
            (next, nextThings) = (null, null);
            bodies.Clear();
            if (cam != null) CellAssets.Kill(cam);
            if (explore != null) CellAssets.Kill(explore.gameObject);
            explore = null;
            foreach (var g in new[] { finish != null ? finish.gameObject : null, look != null ? look.gameObject : null, sky != null ? sky.gameObject : null, site != null ? site.gameObject : null, player != null ? player.gameObject : null, gear != null ? gear.gameObject : null, ramp != null ? ramp.gameObject : null })
                if (g != null) CellAssets.Kill(g);
            foreach (var m in made) if (m != null) CellAssets.Kill(m);
            made.Clear();
            (finish, look, sky, site, player, gear, ramp, cam, helmet) = (null, null, null, null, null, null, null, null, null);
        }

        void OnDestroy()
        {
            Tidy();
            if (cover != null) CellAssets.Kill(cover);
        }
    }
}
